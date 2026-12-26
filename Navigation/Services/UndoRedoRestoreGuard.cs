// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Services;

using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using ktsu.Navigation.Contracts;

/// <summary>
/// Records which threads are applying an undo or redo through each undo/redo provider, so a
/// <c>NavigationChanged</c> handler that navigates any stack sharing that provider is not recorded as a new action
/// in the middle of the undo or redo.
/// </summary>
/// <remarks>
/// The record is kept per provider rather than per stack because stacks can share a provider, as
/// <see cref="NavigationStackFactory"/> does by default. A handler on one stack that navigates another would
/// otherwise register an action while the provider is still applying the first one, which clears the redo history
/// (#101). It is not generic, so stacks of different item types sharing a provider are covered too, and it holds
/// the provider weakly, so it never keeps one alive.
/// </remarks>
internal static class UndoRedoRestoreGuard
{
	private static readonly Lock Sync = new();

	[System.Diagnostics.CodeAnalysis.SuppressMessage("Style", "IDE0028:Collection initialization can be simplified", Justification = "A collection expression does not compile for ConditionalWeakTable on netstandard2.0.")]
	private static readonly ConditionalWeakTable<IUndoRedoProvider, Dictionary<int, int>> RestoringThreads = new();

	/// <summary>
	/// Marks the current thread as applying an undo or redo through <paramref name="provider"/>. Calls nest, and
	/// each must be matched by a call to <see cref="Exit"/>.
	/// </summary>
	/// <param name="provider">The provider the undo or redo belongs to</param>
	internal static void Enter(IUndoRedoProvider provider)
	{
		int thread = Environment.CurrentManagedThreadId;
		lock (Sync)
		{
			Dictionary<int, int> threads = RestoringThreads.GetValue(provider, static _ => []);
			threads[thread] = threads.GetValueOrDefault(thread) + 1;
		}
	}

	/// <summary>
	/// Undoes one call to <see cref="Enter"/> for the current thread.
	/// </summary>
	/// <param name="provider">The provider passed to <see cref="Enter"/></param>
	internal static void Exit(IUndoRedoProvider provider)
	{
		int thread = Environment.CurrentManagedThreadId;
		lock (Sync)
		{
			if (RestoringThreads.TryGetValue(provider, out Dictionary<int, int>? threads) && --threads[thread] == 0)
			{
				threads.Remove(thread);
			}
		}
	}

	/// <summary>
	/// Reports whether the current thread is applying an undo or redo through <paramref name="provider"/>.
	/// </summary>
	/// <param name="provider">The provider to ask about</param>
	/// <returns>True while an undo or redo of any stack on this provider is raising its events on this thread</returns>
	internal static bool IsRestoring(IUndoRedoProvider provider)
	{
		int thread = Environment.CurrentManagedThreadId;
		lock (Sync)
		{
			return RestoringThreads.TryGetValue(provider, out Dictionary<int, int>? threads) && threads.ContainsKey(thread);
		}
	}
}
