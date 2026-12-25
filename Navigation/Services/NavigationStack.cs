// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Services;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ktsu.Navigation.Contracts;
using ktsu.Navigation.Models;

/// <summary>
/// A navigation stack implementation that supports undo/redo and persistence
/// </summary>
/// <typeparam name="T">The type of navigation items in the stack</typeparam>
/// <remarks>
/// Initializes a new instance of the <see cref="Navigation{T}"/> class.
/// Every read and write of the history and current index happens under one private lock, so the stack can
/// be used from several threads. <see cref="NavigationChanged"/> is raised after the lock is released, and so is
/// the undo/redo provider's <c>StateChanged</c>, which the provider raises when an action is registered: a handler
/// for either can read the stack from another thread without waiting on the lock. Only another change to this
/// stack waits until the action has been registered.
/// </remarks>
/// <param name="undoRedoProvider">Optional undo/redo provider</param>
/// <param name="persistenceProvider">Optional persistence provider</param>
public class Navigation<T>(IUndoRedoProvider? undoRedoProvider = null, IPersistenceProvider<T>? persistenceProvider = null) : IPersistentNavigation<T> where T : class, INavigationItem
{
	private readonly List<T> _items = [];
	private int _currentIndex = -1;
	private readonly Lock _sync = new();

	/// <summary>
	/// Held from a change to the stack until its undo action has been registered, so actions reach the provider in the
	/// order the changes were made, without holding <see cref="_sync"/> while the provider raises its events. Always
	/// taken before <see cref="_sync"/>, never while holding it.
	/// </summary>
	private readonly Lock _registerSync = new();

	/// <summary>
	/// The threads raising <see cref="NavigationChanged"/> from an undo or redo of this stack, with how deeply each is
	/// nested, so a handler that navigates in response is not recorded as a new action in the middle of the undo or
	/// redo. Guarded by <see cref="_sync"/>.
	/// </summary>
	private readonly Dictionary<int, int> _restoringThreads = [];

	/// <inheritdoc />
	public T? Current
	{
		get
		{
			lock (_sync)
			{
				return CurrentUnlocked;
			}
		}
	}

	/// <inheritdoc />
	public bool CanGoBack
	{
		get
		{
			lock (_sync)
			{
				return _currentIndex > 0;
			}
		}
	}

	/// <inheritdoc />
	public bool CanGoForward
	{
		get
		{
			lock (_sync)
			{
				return _currentIndex < _items.Count - 1;
			}
		}
	}

	/// <inheritdoc />
	public int Count
	{
		get
		{
			lock (_sync)
			{
				return _items.Count;
			}
		}
	}

	private T? CurrentUnlocked => _currentIndex >= 0 && _currentIndex < _items.Count ? _items[_currentIndex] : default;

	/// <inheritdoc />
	public event EventHandler<NavigationEventArgs<T>>? NavigationChanged;

	/// <inheritdoc />
	public void NavigateTo(T item)
	{
		Ensure.NotNull(item);

		T? previousItem;
		lock (_registerSync)
		{
			NavigateToAction<T>? action;
			lock (_sync)
			{
				previousItem = CurrentUnlocked;
				int beforeIndex = _currentIndex;
				List<T>? beforeItems = SnapshotForUndo();

				// Remove any forward history when navigating to a new item
				if (_currentIndex < _items.Count - 1)
				{
					_items.RemoveRange(_currentIndex + 1, _items.Count - _currentIndex - 1);
				}

				_items.Add(item);
				_currentIndex = _items.Count - 1;

				action = CreateUndoAction(beforeItems, beforeIndex, $"Navigate to {item.DisplayName}");
			}

			RegisterUndo(action);
		}

		OnNavigationChanged(NavigationType.NavigateTo, previousItem, item);
	}

	/// <inheritdoc />
	public T? GoBack()
	{
		T? previousItem;
		T? currentItem;
		lock (_registerSync)
		{
			NavigateToAction<T>? action;
			lock (_sync)
			{
				if (_currentIndex <= 0)
				{
					return default;
				}

				previousItem = CurrentUnlocked;
				int beforeIndex = _currentIndex;
				List<T>? beforeItems = SnapshotForUndo();
				_currentIndex--;
				currentItem = CurrentUnlocked;

				action = CreateUndoAction(beforeItems, beforeIndex, $"Go back to {currentItem?.DisplayName}");
			}

			RegisterUndo(action);
		}

		OnNavigationChanged(NavigationType.GoBack, previousItem, currentItem);
		return currentItem;
	}

	/// <inheritdoc />
	public T? GoForward()
	{
		T? previousItem;
		T? currentItem;
		lock (_registerSync)
		{
			NavigateToAction<T>? action;
			lock (_sync)
			{
				if (_currentIndex >= _items.Count - 1)
				{
					return default;
				}

				previousItem = CurrentUnlocked;
				int beforeIndex = _currentIndex;
				List<T>? beforeItems = SnapshotForUndo();
				_currentIndex++;
				currentItem = CurrentUnlocked;

				action = CreateUndoAction(beforeItems, beforeIndex, $"Go forward to {currentItem?.DisplayName}");
			}

			RegisterUndo(action);
		}

		OnNavigationChanged(NavigationType.GoForward, previousItem, currentItem);
		return currentItem;
	}

	/// <inheritdoc />
	public void Clear()
	{
		T? previousItem;
		lock (_registerSync)
		{
			NavigateToAction<T>? action;
			lock (_sync)
			{
				previousItem = CurrentUnlocked;
				int beforeIndex = _currentIndex;
				List<T>? beforeItems = _items.Count > 0 ? SnapshotForUndo() : null;
				_items.Clear();
				_currentIndex = -1;

				action = CreateUndoAction(beforeItems, beforeIndex, "Clear navigation history");
			}

			RegisterUndo(action);
		}

		OnNavigationChanged(NavigationType.Clear, previousItem, default);
	}

	/// <inheritdoc />
	/// <remarks>Returns a copy, so a navigation on another thread cannot change it while it is enumerated.</remarks>
	public IReadOnlyList<T> GetHistory()
	{
		lock (_sync)
		{
			return _items.ToList().AsReadOnly();
		}
	}

	/// <inheritdoc />
	public IReadOnlyList<T> GetBackStack()
	{
		lock (_sync)
		{
			return _items.Take(_currentIndex).ToList().AsReadOnly();
		}
	}

	/// <inheritdoc />
	public IReadOnlyList<T> GetForwardStack()
	{
		lock (_sync)
		{
			return _currentIndex < _items.Count - 1
				? _items.Skip(_currentIndex + 1).ToList().AsReadOnly()
				: new List<T>().AsReadOnly();
		}
	}

	/// <summary>
	/// Saves the current navigation state using the persistence provider
	/// </summary>
	/// <param name="cancellationToken">A cancellation token</param>
	/// <returns>A task representing the asynchronous save operation</returns>
	public async Task SaveStateAsync(CancellationToken cancellationToken = default)
	{
		if (persistenceProvider == null)
		{
			return;
		}

		NavigationState<T> state = Snapshot();

		await persistenceProvider.SaveStateAsync(state, cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// Captures the history and current index in one step, so a navigation on another thread cannot land between them
	/// </summary>
	/// <returns>A navigation state whose current index is valid for its items</returns>
	internal NavigationState<T> Snapshot()
	{
		lock (_sync)
		{
			return new NavigationState<T>([.. _items], _currentIndex);
		}
	}

	/// <summary>
	/// Loads navigation state using the persistence provider
	/// </summary>
	/// <param name="cancellationToken">A cancellation token</param>
	/// <returns>
	/// A task whose result is true if a state was loaded, or false if there was none or it was invalid, in which
	/// case the stack is left unchanged
	/// </returns>
	/// <remarks>
	/// The state is checked here rather than trusted, because a custom <see cref="IPersistenceProvider{T}"/> can
	/// return any <see cref="INavigationState{T}"/>, not only one built by <see cref="NavigationState{T}"/>'s
	/// validating constructor.
	/// </remarks>
	public async Task<bool> LoadStateAsync(CancellationToken cancellationToken = default)
	{
		if (persistenceProvider == null)
		{
			return false;
		}

		INavigationState<T>? state = await persistenceProvider.LoadStateAsync(cancellationToken).ConfigureAwait(false);
		if (state?.Items == null)
		{
			return false;
		}

		// Copied once, so the items checked are the items restored
		List<T> items = [.. state.Items];
		int currentIndex = state.CurrentIndex;
		if (!IsValidState(items, currentIndex))
		{
			return false;
		}

		T? previousItem;
		T? currentItem;
		lock (_registerSync)
		{
			NavigateToAction<T>? action;
			lock (_sync)
			{
				// A load that matches the stack changes nothing, so it records no undo step that would itself do
				// nothing and raises no event from the current page to itself. Items are compared by reference, as
				// RestoreState compares them
				if (currentIndex == _currentIndex && IsSameItems(items))
				{
					return true;
				}

				previousItem = CurrentUnlocked;
				int beforeIndex = _currentIndex;
				List<T>? beforeItems = SnapshotForUndo();

				// Replace the stack directly rather than through the public Clear(), so a load raises a single
				// NavigateTo event from the page that was current before it, not a Clear followed by a NavigateTo.
				ReplaceItems(items, currentIndex);
				currentItem = CurrentUnlocked;

				action = CreateUndoAction(beforeItems, beforeIndex, "Load navigation state");
			}

			RegisterUndo(action);
		}

		OnNavigationChanged(NavigationType.NavigateTo, previousItem, currentItem);
		return true;
	}

	/// <summary>
	/// Reports whether a loaded state describes a stack this class could have produced
	/// </summary>
	/// <param name="items">The loaded items</param>
	/// <param name="currentIndex">The loaded current index</param>
	/// <returns>
	/// True if no item is null and the current index names one of the items, or is -1 with no items
	/// </returns>
	private static bool IsValidState(List<T> items, int currentIndex) =>
		!items.Exists(item => item is null)
		&& currentIndex >= -1
		&& currentIndex < items.Count
		&& (currentIndex >= 0 || items.Count == 0);

	/// <summary>
	/// Restores the navigation stack to a specific state (used by undo/redo operations)
	/// </summary>
	/// <param name="items">The items to restore</param>
	/// <param name="currentIndex">The current index to restore</param>
	/// <remarks>
	/// If a <see cref="NavigationChanged"/> handler throws, the stack goes back to the state it had before the
	/// restore and the exception propagates. The undo/redo provider treats an action that throws as one that
	/// changed nothing, so leaving the restored state in place would put the stack and its history out of step.
	/// If the rollback leaves the current item different from the one the handlers were last told about, it raises
	/// <see cref="NavigationChanged"/> once more, from that item to the one the stack went back to. An exception
	/// from that second event is not propagated, so the caller still sees the handler's original exception.
	/// </remarks>
	internal void RestoreState(IEnumerable<T> items, int currentIndex)
	{
		T? previousItem;
		T? currentItem;
		List<T> beforeItems;
		int beforeIndex;
		lock (_sync)
		{
			List<T> restored = [.. items];

			// A provider that executes an action as it registers it re-applies a change that is already in place.
			// Raising NavigationChanged for that would report the navigation twice, so a restore that changes
			// nothing changes nothing. Items are compared by reference, because items with the same Id compare equal
			// while their other properties can still differ
			if (currentIndex == _currentIndex && IsSameItems(restored))
			{
				return;
			}

			previousItem = CurrentUnlocked;
			beforeItems = [.. _items];
			beforeIndex = _currentIndex;
			ReplaceItems(restored, currentIndex);
			currentItem = CurrentUnlocked;
		}

		// A handler that redirects here would otherwise register an action while the provider is still applying
		// this one, which clears the redo history and leaves an undo entry that only re-applies the redirect
		int thread = Environment.CurrentManagedThreadId;
		lock (_sync)
		{
			_restoringThreads[thread] = _restoringThreads.GetValueOrDefault(thread) + 1;
		}

		try
		{
			OnNavigationChanged(NavigationType.NavigateTo, previousItem, currentItem);
		}
		catch
		{
			// The handlers that ran before the one that threw were told about the restore, and about any redirect
			// a handler made during it. Tell them the stack went back, so a subscriber that mirrors the current
			// item doesn't stay on a page the stack is no longer on
			T? shownItem;
			T? rolledBackItem;
			lock (_sync)
			{
				shownItem = CurrentUnlocked;
				ReplaceItems(beforeItems, beforeIndex);
				rolledBackItem = CurrentUnlocked;
			}

			if (!ReferenceEquals(shownItem, rolledBackItem))
			{
				RaiseRollbackNotice(shownItem, rolledBackItem);
			}

			throw;
		}
		finally
		{
			lock (_sync)
			{
				if (--_restoringThreads[thread] == 0)
				{
					_restoringThreads.Remove(thread);
				}
			}
		}
	}

	/// <summary>
	/// Raises <see cref="NavigationChanged"/> for a restore that was rolled back. The exception that caused the
	/// rollback is the one the caller sees, so an exception from this event's own handlers is not propagated
	/// </summary>
	/// <param name="previousItem">The item the handlers were last told about</param>
	/// <param name="currentItem">The item the stack went back to</param>
	[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1031:Do not catch general exception types", Justification = "The exception that caused the rollback must be the one that propagates")]
	private void RaiseRollbackNotice(T? previousItem, T? currentItem)
	{
		try
		{
			OnNavigationChanged(NavigationType.NavigateTo, previousItem, currentItem);
		}
		catch (Exception ex) when (ex is not OutOfMemoryException)
		{
			Trace.TraceWarning($"A NavigationChanged handler threw while being told an undo or redo was rolled back: {ex}");
		}
	}

	/// <summary>
	/// Reports whether the stack already holds exactly these item instances, in this order; the caller holds the lock
	/// </summary>
	/// <param name="items">The items to compare with</param>
	/// <returns>True if every item is the same instance as the stack's item at that position</returns>
	private bool IsSameItems(List<T> items)
	{
		if (items.Count != _items.Count)
		{
			return false;
		}

		for (int i = 0; i < items.Count; i++)
		{
			if (!ReferenceEquals(items[i], _items[i]))
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>
	/// Replaces the items and current index; the caller holds the lock
	/// </summary>
	/// <param name="items">The items to restore</param>
	/// <param name="currentIndex">The current index to restore</param>
	private void ReplaceItems(IEnumerable<T> items, int currentIndex)
	{
		_items.Clear();
		_items.AddRange(items);
		_currentIndex = currentIndex;
	}

	/// <summary>
	/// Copies the stack's items so the change about to be made can be undone, or returns null when
	/// there is no undo/redo provider to record it with
	/// </summary>
	/// <returns>A copy of the items, or null</returns>
	private List<T>? SnapshotForUndo() => undoRedoProvider != null ? [.. _items] : null;

	/// <summary>
	/// Builds the undoable action for the change just made, so an undo restores exactly the stack the change started
	/// from instead of an older snapshot; the caller holds <see cref="_sync"/>
	/// </summary>
	/// <param name="beforeItems">The items before the change, from <see cref="SnapshotForUndo"/>; null records nothing</param>
	/// <param name="beforeIndex">The current index before the change</param>
	/// <param name="description">A description of the change</param>
	/// <returns>
	/// The action, or null when there is nothing to record, including a change made by a
	/// <see cref="NavigationChanged"/> handler while this stack is restoring an undo or redo
	/// </returns>
	private NavigateToAction<T>? CreateUndoAction(List<T>? beforeItems, int beforeIndex, string description) =>
		undoRedoProvider == null || beforeItems == null || _restoringThreads.ContainsKey(Environment.CurrentManagedThreadId)
			? null
			: new(this, beforeIndex, beforeItems, _currentIndex, [.. _items], description);

	/// <summary>
	/// Registers an action built by <see cref="CreateUndoAction"/> with the provider
	/// </summary>
	/// <param name="action">The action, or null to record nothing</param>
	/// <remarks>
	/// Called holding <see cref="_registerSync"/> but not <see cref="_sync"/>, so actions reach the provider in the
	/// order the changes were made while the provider's <c>StateChanged</c> handlers can still read the stack from
	/// another thread.
	/// </remarks>
	private void RegisterUndo(NavigateToAction<T>? action)
	{
		if (action != null)
		{
			undoRedoProvider?.RegisterAction(action, action.Description);
		}
	}

	/// <summary>
	/// Raises the navigation changed event
	/// </summary>
	/// <param name="navigationType">The type of navigation</param>
	/// <param name="previousItem">The previous item</param>
	/// <param name="currentItem">The current item</param>
	protected virtual void OnNavigationChanged(NavigationType navigationType, T? previousItem, T? currentItem) => NavigationChanged?.Invoke(this, new NavigationEventArgs<T>(navigationType, previousItem, currentItem));
}
