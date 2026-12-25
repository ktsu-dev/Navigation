// Copyright (c) 2023-2026 ktsu-dev contributors

[assembly: Microsoft.VisualStudio.TestTools.UnitTesting.Parallelize(Scope = Microsoft.VisualStudio.TestTools.UnitTesting.ExecutionScope.MethodLevel)]

namespace ktsu.Navigation.Test;

using ktsu.Navigation.Contracts;
using ktsu.Navigation.Models;
using ktsu.Navigation.Services;

[TestClass]
public class NavigationStackTests
{
	private static readonly string[] OneEventPerNavigation = ["NavigateTo ->a", "NavigateTo a->b", "GoBack b->a"];

	private Navigation<NavigationItem>? _navigation;
	private SimpleUndoRedoProvider? _undoRedoProvider;
	private InMemoryPersistenceProvider<NavigationItem>? _persistenceProvider;

	[TestInitialize]
	public void Setup()
	{
		_undoRedoProvider = new SimpleUndoRedoProvider();
		_persistenceProvider = new InMemoryPersistenceProvider<NavigationItem>();
		_navigation = new Navigation<NavigationItem>(_undoRedoProvider, _persistenceProvider);
	}

	[TestMethod]
	public void NavigationStack_InitialState_IsEmpty()
	{
		// Arrange & Act
		// Setup already creates the navigation stack

		// Assert
		Assert.IsNull(_navigation!.Current);
		Assert.IsFalse(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
		Assert.AreEqual(0, _navigation.Count);
	}

	[TestMethod]
	public void NavigateTo_SingleItem_SetsCurrent()
	{
		// Arrange
		NavigationItem item = new("1", "First Item");

		// Act
		_navigation!.NavigateTo(item);

		// Assert
		Assert.AreEqual(item, _navigation.Current);
		Assert.IsFalse(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
		Assert.AreEqual(1, _navigation.Count);
	}

	[TestMethod]
	public void NavigateTo_MultipleItems_AllowsBackNavigation()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");

		// Act
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);

		// Assert
		Assert.AreEqual(item2, _navigation.Current);
		Assert.IsTrue(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
		Assert.AreEqual(2, _navigation.Count);
	}

	[TestMethod]
	public void GoBack_WithHistory_NavigatesToPrevious()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);

		// Act
		NavigationItem? result = _navigation.GoBack();

		// Assert
		Assert.AreEqual(item1, result);
		Assert.AreEqual(item1, _navigation.Current);
		Assert.IsFalse(_navigation.CanGoBack);
		Assert.IsTrue(_navigation.CanGoForward);
	}

	[TestMethod]
	public void GoForward_WithForwardHistory_NavigatesToNext()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);
		_navigation.GoBack();

		// Act
		NavigationItem? result = _navigation.GoForward();

		// Assert
		Assert.AreEqual(item2, result);
		Assert.AreEqual(item2, _navigation.Current);
		Assert.IsTrue(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
	}

	[TestMethod]
	public void NavigateTo_ClearsForwardHistory()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		NavigationItem item3 = new("3", "Third Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);
		_navigation.GoBack();

		// Act
		_navigation.NavigateTo(item3);

		// Assert
		Assert.AreEqual(item3, _navigation.Current);
		Assert.IsTrue(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
		Assert.AreEqual(2, _navigation.Count);
	}

	[TestMethod]
	public void Clear_RemovesAllItems()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);

		// Act
		_navigation.Clear();

		// Assert
		Assert.IsNull(_navigation.Current);
		Assert.IsFalse(_navigation.CanGoBack);
		Assert.IsFalse(_navigation.CanGoForward);
		Assert.AreEqual(0, _navigation.Count);
	}

	[TestMethod]
	public void NavigationChanged_RaisedOnNavigation()
	{
		// Arrange
		bool eventRaised = false;
		NavigationEventArgs<NavigationItem>? eventArgs = null;
		_navigation!.NavigationChanged += (sender, e) =>
		{
			eventRaised = true;
			eventArgs = e;
		};
		NavigationItem item = new("1", "First Item");

		// Act
		_navigation.NavigateTo(item);

		// Assert
		Assert.IsTrue(eventRaised);
		Assert.IsNotNull(eventArgs);
		Assert.AreEqual(NavigationType.NavigateTo, eventArgs.NavigationType);
		Assert.IsNull(eventArgs.PreviousItem);
		Assert.AreEqual(item, eventArgs.CurrentItem);
	}

	[TestMethod]
	public void UndoRedo_WithUndoRedoProvider_WorksCorrectly()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		_navigation!.NavigateTo(item1);

		// Act
		_navigation.NavigateTo(item2);
		_undoRedoProvider!.Undo();

		// Assert
		Assert.AreEqual(item1, _navigation.Current);
		Assert.IsTrue(_undoRedoProvider.CanRedo);

		// Act - Redo
		_undoRedoProvider.Redo();

		// Assert
		Assert.AreEqual(item2, _navigation.Current);
	}

	[TestMethod]
	public void GetBackStack_ReturnsCorrectItems()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		NavigationItem item3 = new("3", "Third Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);
		_navigation.NavigateTo(item3);

		// Act
		IReadOnlyList<NavigationItem> backStack = _navigation.GetBackStack();

		// Assert
		Assert.HasCount(2, backStack);
		Assert.AreEqual(item1, backStack[0]);
		Assert.AreEqual(item2, backStack[1]);
	}

	[TestMethod]
	public void GetForwardStack_ReturnsCorrectItems()
	{
		// Arrange
		NavigationItem item1 = new("1", "First Item");
		NavigationItem item2 = new("2", "Second Item");
		NavigationItem item3 = new("3", "Third Item");
		_navigation!.NavigateTo(item1);
		_navigation.NavigateTo(item2);
		_navigation.NavigateTo(item3);
		_navigation.GoBack();
		_navigation.GoBack();

		// Act
		IReadOnlyList<NavigationItem> forwardStack = _navigation.GetForwardStack();

		// Assert
		Assert.HasCount(2, forwardStack);
		Assert.AreEqual(item2, forwardStack[0]);
		Assert.AreEqual(item3, forwardStack[1]);
	}

	[TestMethod]
	public async Task SaveThenLoad_CurrentPageRepeatedInHistory_RestoresPosition()
	{
		// Arrange
		_navigation!.NavigateTo(new NavigationItem("home", "Home"));
		_navigation.NavigateTo(new NavigationItem("about", "About"));
		_navigation.NavigateTo(new NavigationItem("home", "Home"));
		await _navigation.SaveStateAsync().ConfigureAwait(false);

		// Act
		Navigation<NavigationItem> restored = new(null, _persistenceProvider);
		bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		Assert.IsTrue(restored.CanGoBack);
		Assert.IsFalse(restored.CanGoForward);
		Assert.AreEqual("home,about", string.Join(",", restored.GetBackStack().Select(item => item.Id)));
	}

	[TestMethod]
	public async Task LoadStateAsync_RaisesOneNavigateToEventFromThePreviousPage()
	{
		// Arrange
		Navigation<NavigationItem> saved = new(null, _persistenceProvider);
		saved.NavigateTo(new NavigationItem("x", "X"));
		await saved.SaveStateAsync().ConfigureAwait(false);

		NavigationItem previous = new("a", "A");
		_navigation!.NavigateTo(previous);
		List<NavigationEventArgs<NavigationItem>> events = [];
		_navigation.NavigationChanged += (sender, e) => events.Add(e);

		// Act
		bool loaded = await _navigation.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		Assert.HasCount(1, events);
		Assert.AreEqual(NavigationType.NavigateTo, events[0].NavigationType);
		Assert.AreEqual(previous, events[0].PreviousItem);
		Assert.AreEqual("x", events[0].CurrentItem?.Id);
	}

	[TestMethod]
	public void Undo_AfterGoBack_UndoesTheGoBackAndKeepsHistory()
	{
		// Arrange
		NavigateToABC();
		_navigation!.GoBack();
		_navigation.GoBack();

		// Act
		_undoRedoProvider!.Undo();

		// Assert
		AssertStack("A,B,C", "B");

		// Act - Redo
		_undoRedoProvider.Redo();

		// Assert
		AssertStack("A,B,C", "A");
	}

	[TestMethod]
	public void Undo_AfterGoForward_UndoesTheGoForward()
	{
		// Arrange
		NavigateToABC();
		_navigation!.GoBack();
		_navigation.GoBack();
		_navigation.GoForward();

		// Act
		_undoRedoProvider!.Undo();

		// Assert
		AssertStack("A,B,C", "A");
	}

	[TestMethod]
	public void Undo_AfterClear_RestoresClearedHistory()
	{
		// Arrange
		NavigateToABC();
		_navigation!.Clear();
		Assert.IsTrue(_undoRedoProvider!.CanUndo);

		// Act
		_undoRedoProvider.Undo();

		// Assert
		AssertStack("A,B,C", "C");

		// Act - Redo
		_undoRedoProvider.Redo();

		// Assert
		Assert.AreEqual(0, _navigation.Count);
		Assert.IsNull(_navigation.Current);
	}

	[TestMethod]
	public void Clear_OnEmptyStack_RecordsNothing()
	{
		// Act
		_navigation!.Clear();

		// Assert
		Assert.IsFalse(_undoRedoProvider!.CanUndo);
	}

	[TestMethod]
	public async Task Undo_AfterLoadStateAsync_RestoresPreLoadState()
	{
		// Arrange
		Navigation<NavigationItem> saver = new(null, _persistenceProvider);
		saver.NavigateTo(new NavigationItem("X", "X"));
		saver.NavigateTo(new NavigationItem("Y", "Y"));
		await saver.SaveStateAsync().ConfigureAwait(false);
		_navigation!.NavigateTo(new NavigationItem("A", "A"));
		_navigation.NavigateTo(new NavigationItem("B", "B"));
		Assert.IsTrue(await _navigation.LoadStateAsync().ConfigureAwait(false));
		AssertStack("X,Y", "Y");

		// Act
		_undoRedoProvider!.Undo();

		// Assert
		AssertStack("A,B", "B");

		// Act - Redo
		_undoRedoProvider.Redo();

		// Assert
		AssertStack("X,Y", "Y");
	}

	[TestMethod]
	public async Task LoadStateAsync_OfTheCurrentStack_RecordsNoUndoAndRaisesNoEvent()
	{
		// Arrange
		NavigationItem a = new("A", "A");
		NavigationItem b = new("B", "B");
		_navigation!.NavigateTo(a);
		_navigation.NavigateTo(b);
		await _navigation.SaveStateAsync().ConfigureAwait(false);
		List<NavigationEventArgs<NavigationItem>> events = [];
		_navigation.NavigationChanged += (sender, e) => events.Add(e);

		// Act
		bool loaded = await _navigation.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		Assert.IsEmpty(events);
		AssertStack("A,B", "B");

		// The first undo goes back to A, not through a step that changes nothing
		Assert.IsTrue(_undoRedoProvider!.Undo());
		AssertStack("A", "A");
		Assert.HasCount(1, events);
		Assert.AreSame(b, events[0].PreviousItem);
		Assert.AreSame(a, events[0].CurrentItem);
	}

	[TestMethod]
	public void GoBack_WithoutUndoProvider_StillNavigates()
	{
		// Arrange
		Navigation<NavigationItem> navigation = new();
		navigation.NavigateTo(new NavigationItem("A", "A"));
		navigation.NavigateTo(new NavigationItem("B", "B"));

		// Act
		NavigationItem? current = navigation.GoBack();

		// Assert
		Assert.AreEqual("A", current?.Id);
	}

	[TestMethod]
	public void NavigateTo_FromManyThreads_KeepsEveryItemAndAValidCurrent()
	{
		// Act
		Parallel.For(0, 2000, i => _navigation!.NavigateTo(new NavigationItem("p" + i, "P" + i)));

		// Assert
		IReadOnlyList<NavigationItem> history = _navigation!.GetHistory();
		Assert.AreEqual(2000, history.Count);
		Assert.AreEqual(2000, history.Select(item => item.Id).Distinct().Count());
		Assert.AreSame(history[^1], _navigation.Current);
		Assert.AreEqual(1999, _navigation.GetBackStack().Count);
		Assert.IsFalse(_navigation.CanGoForward);
	}

	[TestMethod]
	public void Undo_WithAHandlerThatRedirects_KeepsTheRedoHistoryAndRunsOut()
	{
		// Arrange: navigating to login redirects to home, as a route guard would
		NavigationItem home = new("home", "Home");
		_navigation!.NavigationChanged += (_, e) =>
		{
			if (e.CurrentItem?.Id == "login")
			{
				_navigation.NavigateTo(home);
			}
		};
		_navigation.NavigateTo(new NavigationItem("login", "Login"));
		_navigation.NavigateTo(new NavigationItem("settings", "Settings"));
		AssertStack("login,home,settings", "settings");

		// Act & Assert: the first undo leaves settings on the redo stack
		Assert.IsTrue(_undoRedoProvider!.Undo());
		AssertStack("login,home", "home");
		Assert.IsTrue(_undoRedoProvider.CanRedo);

		// The second undo lands on login and is redirected, which must not clear the redo history
		Assert.IsTrue(_undoRedoProvider.Undo());
		AssertStack("login,home", "home");
		Assert.IsTrue(_undoRedoProvider.CanRedo);

		Assert.IsTrue(_undoRedoProvider.Undo());
		AssertStack(string.Empty, null);
		Assert.IsFalse(_undoRedoProvider.CanUndo);
		Assert.IsFalse(_undoRedoProvider.Undo());

		// Redoing through the redirect gets back to settings
		while (_undoRedoProvider.Redo())
		{
			// Each Redo() moves one entry forward; keep going until the redo stack is empty
		}

		AssertStack("login,home,settings", "settings");
	}

	[TestMethod]
	public void Redo_WithAHandlerThatRedirects_KeepsTheRestOfTheRedoHistory()
	{
		// Arrange: a handler that only starts redirecting after the history is built
		NavigateToABC();
		NavigationItem home = new("home", "Home");
		bool redirect = false;
		_navigation!.NavigationChanged += (_, e) =>
		{
			if (redirect && e.CurrentItem?.Id == "B")
			{
				_navigation.NavigateTo(home);
			}
		};
		_undoRedoProvider!.Undo();
		_undoRedoProvider.Undo();
		AssertStack("A", "A");
		redirect = true;

		// Act: redoing to B is redirected to home
		Assert.IsTrue(_undoRedoProvider.Redo());

		// Assert: the redirect happened, but C is still there to redo
		AssertStack("A,B,home", "home");
		Assert.IsTrue(_undoRedoProvider.CanRedo);
		Assert.IsTrue(_undoRedoProvider.Redo());
		AssertStack("A,B,C", "C");
		Assert.IsFalse(_undoRedoProvider.CanRedo);
	}

	[TestMethod]
	public void Undo_WhenAHandlerThrows_LeavesTheStackAndTheHistoryInAgreement()
	{
		// Arrange: a handler that throws once, on the first navigation after the history is built
		NavigateToABC();
		bool throwOnce = true;
		_navigation!.NavigationChanged += (_, _) =>
		{
			if (throwOnce)
			{
				throwOnce = false;
				throw new InvalidOperationException("handler failed");
			}
		};

		// Act
		Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider!.Undo());

		// Assert: the undo did not happen, so the stack is still at C with C's navigation still to undo
		AssertStack("A,B,C", "C");
		Assert.HasCount(3, _undoRedoProvider!.GetUndoStack());
		Assert.IsFalse(_undoRedoProvider.CanRedo);

		// And the next undo goes back to B, as the first one should have
		Assert.IsTrue(_undoRedoProvider.Undo());
		AssertStack("A,B", "B");
		Assert.IsTrue(_undoRedoProvider.CanRedo);
	}

	[TestMethod]
	public void Redo_WhenAHandlerThrows_LeavesTheStackAndTheHistoryInAgreement()
	{
		// Arrange: undo to B, then a handler that throws once on the redo
		NavigateToABC();
		Assert.IsTrue(_undoRedoProvider!.Undo());
		AssertStack("A,B", "B");
		bool throwOnce = true;
		_navigation!.NavigationChanged += (_, _) =>
		{
			if (throwOnce)
			{
				throwOnce = false;
				throw new InvalidOperationException("handler failed");
			}
		};

		// Act
		Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider.Redo());

		// Assert: the redo did not happen, so the stack is still at B with C still to redo
		AssertStack("A,B", "B");
		Assert.HasCount(2, _undoRedoProvider.GetUndoStack());
		Assert.IsTrue(_undoRedoProvider.CanRedo);

		// And the next redo goes forward to C, as the first one should have
		Assert.IsTrue(_undoRedoProvider.Redo());
		AssertStack("A,B,C", "C");
		Assert.IsFalse(_undoRedoProvider.CanRedo);
	}

	[TestMethod]
	public void Undo_WhenAHandlerThrows_TellsEarlierHandlersTheStackWentBack()
	{
		// Arrange: a subscriber mirrors the current page, and a later handler throws once
		NavigateToABC();
		string? shown = _navigation!.Current?.Id;
		_navigation.NavigationChanged += (_, e) => shown = e.CurrentItem?.Id;
		bool throwOnce = true;
		_navigation.NavigationChanged += (_, _) =>
		{
			if (throwOnce)
			{
				throwOnce = false;
				throw new InvalidOperationException("handler failed");
			}
		};

		// Act
		InvalidOperationException thrown = Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider!.Undo());

		// Assert: the original exception propagates, and the subscriber is back on the page the stack is on
		Assert.AreEqual("handler failed", thrown.Message);
		AssertStack("A,B,C", "C");
		Assert.AreEqual(_navigation.Current?.Id, shown);
	}

	[TestMethod]
	public void Redo_WhenAHandlerThrows_TellsEarlierHandlersTheStackWentBack()
	{
		// Arrange: undo to B, then a subscriber that mirrors the current page and a later handler that throws once
		NavigateToABC();
		Assert.IsTrue(_undoRedoProvider!.Undo());
		string? shown = _navigation!.Current?.Id;
		_navigation.NavigationChanged += (_, e) => shown = e.CurrentItem?.Id;
		bool throwOnce = true;
		_navigation.NavigationChanged += (_, _) =>
		{
			if (throwOnce)
			{
				throwOnce = false;
				throw new InvalidOperationException("handler failed");
			}
		};

		// Act
		Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider.Redo());

		// Assert: the subscriber is back on B with the stack, and the next GoBack keeps them together
		AssertStack("A,B", "B");
		Assert.AreEqual("B", shown);
		Assert.IsNotNull(_navigation.GoBack());
		Assert.AreEqual(_navigation.Current?.Id, shown);
	}

	[TestMethod]
	public void Undo_WhenAHandlerThrowsAfterAnotherRedirected_TellsHandlersTheStackWentBack()
	{
		// Arrange: undoing to B is redirected to home by one handler, and a later handler throws once
		NavigateToABC();
		NavigationItem home = new("home", "Home");
		string? shown = _navigation!.Current?.Id;
		_navigation.NavigationChanged += (_, e) => shown = e.CurrentItem?.Id;
		bool redirected = false;
		_navigation.NavigationChanged += (_, e) =>
		{
			if (!redirected && e.CurrentItem?.Id == "B")
			{
				redirected = true;
				_navigation.NavigateTo(home);
			}
		};
		bool throwOnce = true;
		_navigation.NavigationChanged += (_, _) =>
		{
			if (throwOnce)
			{
				throwOnce = false;
				throw new InvalidOperationException("handler failed");
			}
		};

		// Act
		Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider!.Undo());

		// Assert: the redirect was rolled back with the undo, and the subscriber was told
		Assert.IsTrue(redirected);
		AssertStack("A,B,C", "C");
		Assert.AreEqual("C", shown);
	}

	[TestMethod]
	public void Undo_WhenTheRollbackNoticeAlsoThrows_StillPropagatesTheOriginalException()
	{
		// Arrange: a handler that throws on every event
		NavigateToABC();
		int calls = 0;
		_navigation!.NavigationChanged += (_, _) =>
		{
			calls++;
			throw new InvalidOperationException($"handler failed {calls}");
		};

		// Act
		InvalidOperationException thrown = Assert.ThrowsExactly<InvalidOperationException>(() => _undoRedoProvider!.Undo());

		// Assert: the handler heard the undo and its rollback, and the undo's exception is the one reported
		Assert.AreEqual("handler failed 1", thrown.Message);
		Assert.AreEqual(2, calls);
		AssertStack("A,B,C", "C");
	}

	[TestMethod]
	public void Undo_WithAHandlerThatNavigatesASiblingStackOnTheSameProvider_KeepsTheRedoHistory()
	{
		// Arrange: a detail pane follows the master's selection, and both stacks share the factory's provider (#101)
		NavigationStackFactory factory = new(_undoRedoProvider!);
		INavigation<NavigationItem> master = factory.CreateNavigationStack<NavigationItem>();
		INavigation<NavigationItem> detail = factory.CreateNavigationStack<NavigationItem>();
		master.NavigationChanged += (_, e) =>
		{
			if (e.CurrentItem != null)
			{
				detail.NavigateTo(new NavigationItem("d-" + e.CurrentItem.Id, "D " + e.CurrentItem.Id));
			}
		};
		master.NavigateTo(new NavigationItem("a", "A"));
		master.NavigateTo(new NavigationItem("b", "B"));
		master.NavigateTo(new NavigationItem("c", "C"));
		Assert.HasCount(6, _undoRedoProvider!.GetUndoStack());

		// Act: undo the detail navigation, then the master's own, whose handler navigates the detail stack
		Assert.IsTrue(_undoRedoProvider.Undo());
		Assert.IsTrue(_undoRedoProvider.Undo());

		// Assert: the detail navigation made during the undo is not recorded, so nothing is lost from the redo stack
		Assert.AreEqual("b", master.Current?.Id);
		Assert.HasCount(4, _undoRedoProvider.GetUndoStack());
		Assert.HasCount(2, _undoRedoProvider.GetRedoStack());

		while (_undoRedoProvider.Redo())
		{
			// Each Redo() moves one entry forward; keep going until the redo stack is empty
		}

		Assert.AreEqual("c", master.Current?.Id);
	}

	[TestMethod]
	public void Undo_WithAHandlerThatNavigatesASiblingStackOfAnotherItemType_KeepsTheRedoHistory()
	{
		// Arrange: the guard is per provider, so it holds across stacks whose item types differ
		Navigation<DocumentPageItem> detail = new(_undoRedoProvider);
		_navigation!.NavigationChanged += (_, e) =>
		{
			if (e.CurrentItem != null)
			{
				detail.NavigateTo(new DocumentPageItem("d-" + e.CurrentItem.Id, "D " + e.CurrentItem.Id));
			}
		};
		_navigation.NavigateTo(new NavigationItem("a", "A"));
		_navigation.NavigateTo(new NavigationItem("b", "B"));

		// Act
		Assert.IsTrue(_undoRedoProvider!.Undo());
		Assert.IsTrue(_undoRedoProvider.Undo());

		// Assert
		Assert.AreEqual("a", _navigation.Current?.Id);
		Assert.HasCount(2, _undoRedoProvider.GetRedoStack());
	}

	[TestMethod]
	public void NavigateTo_OnAStackWithAnotherProvider_DuringAnUndo_IsStillRecorded()
	{
		// Arrange: a stack on its own provider is not part of the undo being applied
		SimpleUndoRedoProvider otherProvider = new();
		Navigation<NavigationItem> other = new(otherProvider);
		_navigation!.NavigationChanged += (_, e) =>
		{
			if (e.CurrentItem != null)
			{
				other.NavigateTo(new NavigationItem("o-" + e.CurrentItem.Id, "O " + e.CurrentItem.Id));
			}
		};
		_navigation.NavigateTo(new NavigationItem("a", "A"));
		_navigation.NavigateTo(new NavigationItem("b", "B"));

		// Act
		Assert.IsTrue(_undoRedoProvider!.Undo());

		// Assert
		Assert.HasCount(3, otherProvider.GetUndoStack());
	}

	[TestMethod]
	public void NavigateTo_FromAHandlerOutsideUndo_IsStillRecorded()
	{
		// Arrange
		NavigationItem home = new("home", "Home");
		_navigation!.NavigationChanged += (_, e) =>
		{
			if (e.NavigationType == NavigationType.NavigateTo && e.CurrentItem?.Id == "login")
			{
				_navigation.NavigateTo(home);
			}
		};

		// Act
		_navigation.NavigateTo(new NavigationItem("login", "Login"));

		// Assert: both navigations are undoable, one at a time
		Assert.HasCount(2, _undoRedoProvider!.GetUndoStack());
	}

	[TestMethod]
	public void FromNavigationStack_WhileAnotherThreadNavigatesAndClears_PairsTheHistoryWithItsOwnCurrentIndex()
	{
		// Arrange: no undo provider, so the writer changes the stack as fast as it can
		Navigation<NavigationItem> navigation = new();
		using CancellationTokenSource stop = new();
		Task writer = Task.Run(() =>
		{
			int i = 0;
			while (!stop.IsCancellationRequested)
			{
				navigation.NavigateTo(new NavigationItem("p" + i, "P" + i));
				navigation.NavigateTo(new NavigationItem("q" + i, "Q" + i));
				navigation.Clear();
				i++;
			}
		});

		// Act & Assert: the writer only ever navigates forward from the end, so the current item is always the last
		try
		{
			for (int i = 0; i < 100_000; i++)
			{
				NavigationState<NavigationItem> state = NavigationState<NavigationItem>.FromNavigationStack(navigation);
				Assert.AreEqual(state.Items.Count - 1, state.CurrentIndex);
			}
		}
		finally
		{
			stop.Cancel();
			writer.Wait();
		}
	}

	[TestMethod]
	public void NavigationChanged_WithAProviderThatExecutesOnRegister_IsRaisedOncePerNavigation()
	{
		// Arrange: a provider shaped like a command system that runs each command as it records it
		ExecuteOnRegisterProvider provider = new();
		Navigation<NavigationItem> navigation = new(provider);
		List<string> events = [];
		navigation.NavigationChanged += (_, e) => events.Add($"{e.NavigationType} {e.PreviousItem?.Id}->{e.CurrentItem?.Id}");

		// Act
		navigation.NavigateTo(new NavigationItem("a", "A"));
		navigation.NavigateTo(new NavigationItem("b", "B"));
		navigation.GoBack();

		// Assert
		CollectionAssert.AreEqual(OneEventPerNavigation, events, string.Join("; ", events));
		Assert.AreEqual(3, provider.Registered);
		Assert.AreEqual("a", navigation.Current?.Id);
	}

	private sealed class ExecuteOnRegisterProvider : IUndoRedoProvider
	{
		public int Registered { get; private set; }

		public bool CanUndo => false;

		public bool CanRedo => false;

		public event EventHandler? StateChanged;

		public void RegisterAction(IUndoableAction action, string description)
		{
			action.Execute();
			Registered++;
			StateChanged?.Invoke(this, EventArgs.Empty);
		}

		public bool Undo() => false;

		public bool Redo() => false;

		public void Clear()
		{
		}
	}

	private void NavigateToABC()
	{
		_navigation!.NavigateTo(new NavigationItem("A", "A"));
		_navigation.NavigateTo(new NavigationItem("B", "B"));
		_navigation.NavigateTo(new NavigationItem("C", "C"));
	}

	private void AssertStack(string expectedIds, string? expectedCurrentId)
	{
		Assert.AreEqual(expectedIds, string.Join(",", _navigation!.GetHistory().Select(item => item.Id)));
		Assert.AreEqual(expectedCurrentId, _navigation.Current?.Id);
	}
}
