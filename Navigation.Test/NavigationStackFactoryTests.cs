// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Test;

using ktsu.Navigation.Contracts;
using ktsu.Navigation.Models;
using ktsu.Navigation.Services;

/// <summary>
/// The factory overloads that take a persistence provider return a stack whose persistence can be used through
/// the returned interface, without a downcast to <see cref="Navigation{T}"/> (ktsu-dev/Navigation#76)
/// </summary>
[TestClass]
public class NavigationStackFactoryTests
{
	[TestMethod]
	public async Task CreateNavigationStack_WithPersistenceProvider_SavesAndLoadsWithoutCast()
	{
		// Arrange
		InMemoryPersistenceProvider<NavigationItem> persistence = new();
		IPersistentNavigation<NavigationItem> saved = new NavigationStackFactory().CreateNavigationStack<NavigationItem>(persistence);
		saved.NavigateTo(new NavigationItem("a", "A"));
		saved.NavigateTo(new NavigationItem("b", "B"));
		saved.GoBack();

		// Act
		await saved.SaveStateAsync().ConfigureAwait(false);
		IPersistentNavigation<NavigationItem> loaded = new NavigationStackFactory().CreateNavigationStack<NavigationItem>(persistence);
		bool wasLoaded = await loaded.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(wasLoaded);
		Assert.AreEqual(2, loaded.Count);
		Assert.AreEqual("a", loaded.Current?.Id);
		Assert.IsTrue(loaded.CanGoForward);
	}

	[TestMethod]
	public async Task CreateNavigationStack_WithBothProviders_ReturnsPersistentNavigation()
	{
		// Arrange
		InMemoryPersistenceProvider<NavigationItem> persistence = new();
		IPersistentNavigation<NavigationItem> navigation = new NavigationStackFactory()
			.CreateNavigationStack<NavigationItem>(new SimpleUndoRedoProvider(), persistence);
		navigation.NavigateTo(new NavigationItem("a", "A"));

		// Act
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(await persistence.HasSavedStateAsync().ConfigureAwait(false));
	}

	[TestMethod]
	public async Task CreateNavigationStack_FromServiceProvider_ReturnsPersistentNavigation()
	{
		// Arrange
		InMemoryPersistenceProvider<NavigationItem> persistence = new();
		NavigationStackFactory factory = new(serviceProvider: type => type == typeof(IPersistenceProvider<NavigationItem>) ? persistence : null);
		IPersistentNavigation<NavigationItem> navigation = factory.CreateNavigationStack<NavigationItem>();
		navigation.NavigateTo(new NavigationItem("a", "A"));

		// Act
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(await persistence.HasSavedStateAsync().ConfigureAwait(false));
	}
}
