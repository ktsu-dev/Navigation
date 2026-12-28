// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Services;

using System;
using System.Collections.Generic;
using System.Linq;
using ktsu.Navigation.Contracts;
using ktsu.UndoRedo;
using ktsu.UndoRedo.Core.Services;
using ktsu.UndoRedo.Models;

/// <summary>
/// An undo/redo provider backed by <c>ktsu.UndoRedo</c>'s <see cref="UndoRedoService"/>.
/// </summary>
/// <remarks>
/// This is an adapter: <see cref="IUndoRedoProvider"/> stays the contract navigation stacks are
/// written against, and the history itself is kept by <see cref="UndoRedoService"/>.
/// <para>
/// An action that throws from <see cref="Undo"/> or <see cref="Redo"/> stays where it was, and the
/// exception propagates. <see cref="UndoRedoService"/> moves past a command before running it, so on
/// its own a failed undo would leave the action on the redo stack as though it had been undone. The
/// adapter moves it back without running it again.
/// </para>
/// <para>
/// One provider can be shared by several stacks on several threads, as <see cref="NavigationStackFactory"/>
/// shares its default provider. The history is changed only under a lock, but an action's
/// <see cref="IUndoableAction.Undo"/> or <see cref="IUndoableAction.Execute"/> runs after the lock is released:
/// it takes its stack's lock, and a stack calls <see cref="RegisterAction"/> while holding its own locks, so
/// running it under this one could deadlock.
/// </para>
/// </remarks>
public class SimpleUndoRedoProvider : IUndoRedoProvider
{
	private readonly UndoRedoService _service;

	/// <summary>
	/// Guards <see cref="_service"/>, which is not thread-safe on its own (ktsu-dev/Navigation#89)
	/// </summary>
	private readonly Lock _sync = new();

	/// <summary>
	/// Initializes a new instance of the <see cref="SimpleUndoRedoProvider"/> class
	/// </summary>
	/// <param name="maxHistorySize">The maximum number of actions to keep in history</param>
	public SimpleUndoRedoProvider(int maxHistorySize = 100)
	{
		if (maxHistorySize <= 0)
		{
			throw new ArgumentException("Max history size must be greater than zero.", nameof(maxHistorySize));
		}

		// Navigation actions are never merged, and navigating to a change is this library's job rather
		// than the history's, so both are switched off.
		UndoRedoOptions options = new(MaxStackSize: maxHistorySize, AutoMergeCommands: false, EnableNavigation: false);
		_service = new UndoRedoService(new StackManager(), new SaveBoundaryManager(), new CommandMerger(), options);
	}

	/// <inheritdoc />
	public bool CanUndo
	{
		get
		{
			lock (_sync)
			{
				return _service.CanUndo;
			}
		}
	}

	/// <inheritdoc />
	public bool CanRedo
	{
		get
		{
			lock (_sync)
			{
				return _service.CanRedo;
			}
		}
	}

	/// <inheritdoc />
	public event EventHandler? StateChanged;

	/// <inheritdoc />
	public void RegisterAction(IUndoableAction action, string description)
	{
		Ensure.NotNull(action);

		lock (_sync)
		{
			_service.Execute(new RegisteredAction(action, description));
		}

		OnStateChanged();
	}

	/// <inheritdoc />
	public bool Undo()
	{
		RegisteredAction current;
		lock (_sync)
		{
			if (!_service.CanUndo)
			{
				return false;
			}

			// Move the position without running the action, which runs below once the lock is released
			current = (RegisteredAction)_service.Commands[_service.CurrentPosition];
			current.SkipNextUndo();
			_service.Undo();
		}

		try
		{
			current.Action.Undo();
		}
		catch
		{
			lock (_sync)
			{
				// Put the action back without running it again, unless another thread has already moved the history
				// on, for example by registering an action that dropped it from the redo stack
				if (_service.CanRedo && ReferenceEquals(_service.Commands[_service.CurrentPosition + 1], current))
				{
					current.SkipNextExecute();
					_service.Redo();
				}
			}

			throw;
		}

		OnStateChanged();
		return true;
	}

	/// <inheritdoc />
	public bool Redo()
	{
		RegisteredAction next;
		lock (_sync)
		{
			if (!_service.CanRedo)
			{
				return false;
			}

			// Move the position without running the action, which runs below once the lock is released
			next = (RegisteredAction)_service.Commands[_service.CurrentPosition + 1];
			next.SkipNextExecute();
			_service.Redo();
		}

		try
		{
			next.Action.Execute();
		}
		catch
		{
			lock (_sync)
			{
				// Put the action back without undoing it, unless another thread has already moved the history on
				if (_service.CanUndo && ReferenceEquals(_service.Commands[_service.CurrentPosition], next))
				{
					next.SkipNextUndo();
					_service.Undo();
				}
			}

			throw;
		}

		OnStateChanged();
		return true;
	}

	/// <inheritdoc />
	public void Clear()
	{
		lock (_sync)
		{
			_service.Clear();
		}

		OnStateChanged();
	}

	/// <summary>
	/// Gets the current undo stack for debugging or inspection
	/// </summary>
	/// <returns>A read-only list of undoable actions, ending with the one the next undo would run</returns>
	public IReadOnlyList<IUndoableAction> GetUndoStack()
	{
		lock (_sync)
		{
			return _service.Commands
				.Take(_service.CurrentPosition + 1)
				.Select(Unwrap)
				.ToList()
				.AsReadOnly();
		}
	}

	/// <summary>
	/// Gets the current redo stack for debugging or inspection
	/// </summary>
	/// <returns>A read-only list of undoable actions, ending with the one the next redo would run</returns>
	public IReadOnlyList<IUndoableAction> GetRedoStack()
	{
		lock (_sync)
		{
			return _service.Commands
				.Skip(_service.CurrentPosition + 1)
				.Reverse()
				.Select(Unwrap)
				.ToList()
				.AsReadOnly();
		}
	}

	/// <summary>
	/// Raises the state changed event
	/// </summary>
	protected virtual void OnStateChanged() => StateChanged?.Invoke(this, EventArgs.Empty);

	private static IUndoableAction Unwrap(ICommand command) => ((RegisteredAction)command).Action;

	/// <summary>
	/// Presents an <see cref="IUndoableAction"/> to the history as a command.
	/// </summary>
	/// <remarks>
	/// <see cref="UndoRedoService.Execute(ICommand)"/> runs a command as it records it, but an action
	/// reaches <see cref="RegisterAction"/> after its caller has already done the work, so the first
	/// <see cref="Execute"/> is skipped. The same switch lets a failed undo or redo move the history's
	/// position back without running the action a second time.
	/// </remarks>
	/// <param name="action">The action being recorded.</param>
	/// <param name="description">The description it was registered with.</param>
	private sealed class RegisteredAction(IUndoableAction action, string description) : ICommand
	{
		private bool _skipNextExecute = true;
		private bool _skipNextUndo;

		public IUndoableAction Action { get; } = action;

		public string Description { get; } = description;

		public string? NavigationContext => null;

		public ChangeMetadata Metadata { get; } = new(ChangeType.Custom, [], DateTimeOffset.UtcNow);

		public void SkipNextExecute() => _skipNextExecute = true;

		public void SkipNextUndo() => _skipNextUndo = true;

		public void Execute()
		{
			if (_skipNextExecute)
			{
				_skipNextExecute = false;
				return;
			}

			Action.Execute();
		}

		public void Undo()
		{
			if (_skipNextUndo)
			{
				_skipNextUndo = false;
				return;
			}

			Action.Undo();
		}

		public bool CanMergeWith(ICommand other) => false;

		public ICommand MergeWith(ICommand other) =>
			throw new NotSupportedException("Navigation actions are never merged.");
	}
}
