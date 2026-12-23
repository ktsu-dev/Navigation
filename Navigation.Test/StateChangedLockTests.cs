// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Test;

using ktsu.Navigation.Models;
using ktsu.Navigation.Services;

/// <summary>
/// The undo/redo provider's StateChanged handlers run without the stack's lock held (#90)
/// </summary>
[TestClass]
public class StateChangedLockTests
{
	private static readonly TimeSpan ReadTimeout = TimeSpan.FromSeconds(5);

	private static NavigationItem Item(string id) => new(id, id.ToUpperInvariant());

	/// <summary>
	/// Subscribes a StateChanged handler that reads the stack from another thread and waits for the read, and
	/// counts the reads that did not finish in time
	/// </summary>
	private static StrongBox<int> CountBlockedReads(SimpleUndoRedoProvider provider, Navigation<NavigationItem> navigation)
	{
		StrongBox<int> blocked = new(0);
		provider.StateChanged += (_, _) =>
		{
			if (!Task.Run(() => navigation.CanGoBack).Wait(ReadTimeout))
			{
				blocked.Value++;
			}
		};
		return blocked;
	}

	[TestMethod]
	public void StateChangedHandler_ReadingTheStackFromAnotherThread_DuringNavigateTo_DoesNotBlock()
	{
		SimpleUndoRedoProvider provider = new();
		Navigation<NavigationItem> navigation = new(provider);
		StrongBox<int> blocked = CountBlockedReads(provider, navigation);

		navigation.NavigateTo(Item("a"));

		Assert.AreEqual(0, blocked.Value);
	}

	[TestMethod]
	public async Task StateChangedHandler_ReadingTheStackFromAnotherThread_DuringEveryChange_DoesNotBlock()
	{
		SimpleUndoRedoProvider provider = new();
		InMemoryPersistenceProvider<NavigationItem> persistence = new();
		Navigation<NavigationItem> navigation = new(provider, persistence);
		navigation.NavigateTo(Item("a"));
		navigation.NavigateTo(Item("b"));
		await navigation.SaveStateAsync().ConfigureAwait(false);
		navigation.NavigateTo(Item("c"));
		StrongBox<int> blocked = CountBlockedReads(provider, navigation);

		navigation.GoBack();
		navigation.GoForward();
		navigation.Clear();
		Assert.IsTrue(await navigation.LoadStateAsync().ConfigureAwait(false));

		Assert.AreEqual(0, blocked.Value, "GoBack, GoForward, Clear and LoadStateAsync each raise StateChanged without the lock");
	}

	[TestMethod]
	public async Task ConcurrentNavigations_AreRegisteredInTheOrderTheyWereMade()
	{
		const int threads = 8;
		const int perThread = 50;
		SimpleUndoRedoProvider provider = new(threads * perThread);
		Navigation<NavigationItem> navigation = new(provider);

		await Task.WhenAll(Enumerable.Range(0, threads).Select(t => Task.Run(() =>
		{
			for (int i = 0; i < perThread; i++)
			{
				navigation.NavigateTo(Item($"t{t}-{i}"));
			}
		}))).ConfigureAwait(false);

		List<NavigationItem> history = [.. navigation.GetHistory()];
		Assert.HasCount(threads * perThread, history);

		// Each undo steps back exactly one navigation, so the actions reached the provider in the order the
		// navigations changed the stack
		for (int expected = history.Count - 1; expected >= 0; expected--)
		{
			Assert.IsTrue(provider.Undo());
			Assert.AreEqual(expected, navigation.Count);
			Assert.AreSame(expected > 0 ? history[expected - 1] : null, navigation.Current);
		}
	}
}

/// <summary>
/// A boxed value a test's handlers change
/// </summary>
internal sealed class StrongBox<T>(T value)
{
	public T Value { get; set; } = value;
}
