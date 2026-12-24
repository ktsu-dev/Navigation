// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Test;

using System.Security.AccessControl;
using System.Security.Principal;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using ktsu.Navigation.Contracts;
using ktsu.Navigation.Models;
using ktsu.Navigation.Services;

[TestClass]
public class JsonFilePersistenceProviderTests
{
	private string? _filePath;

	[TestInitialize]
	public void Setup() => _filePath = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}.json");

	[TestCleanup]
	public void Cleanup()
	{
		if (File.Exists(_filePath))
		{
			RestoreReadAccess(_filePath!);
		}

		if (File.Exists(_filePath))
		{
			File.Delete(_filePath);
		}
	}

	[TestMethod]
	public async Task SaveThenLoad_IntoNewNavigation_RestoresCurrentAndStacks()
	{
		// Arrange
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		navigation.NavigateTo(new NavigationItem("b", "B"));
		navigation.NavigateTo(new NavigationItem("c", "C"));
		navigation.GoBack();
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Act
		Navigation<NavigationItem> restored = new(null, provider);
		bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		Assert.AreEqual(3, restored.Count);
		Assert.AreEqual("b", restored.Current?.Id);
		Assert.AreEqual("B", restored.Current?.DisplayName);
		Assert.AreEqual("a", string.Join(",", restored.GetBackStack().Select(item => item.Id)));
		Assert.AreEqual("c", string.Join(",", restored.GetForwardStack().Select(item => item.Id)));
	}

	[TestMethod]
	public async Task ConcurrentFirstSaves_ToNewFile_BothSucceed()
	{
		// Two saves that both find no state file used to race on File.Move, and the loser threw
		// "already exists". Loop, because the window is narrow
		string directory = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}");
		try
		{
			for (int i = 0; i < 200; i++)
			{
				string filePath = Path.Combine(directory, $"state-{i}.json");
				JsonFilePersistenceProvider<NavigationItem> provider = new(filePath);
				Navigation<NavigationItem> first = new(null, provider);
				first.NavigateTo(new NavigationItem("a", "A"));
				Navigation<NavigationItem> second = new(null, provider);
				second.NavigateTo(new NavigationItem("b", "B"));

				await Task.WhenAll(
					Task.Run(() => first.SaveStateAsync()),
					Task.Run(() => second.SaveStateAsync())).ConfigureAwait(false);

				Navigation<NavigationItem> restored = new(null, provider);
				Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false), $"iteration {i}");
				Assert.IsTrue(restored.Current?.Id is "a" or "b", $"iteration {i}");
				Assert.IsEmpty(Directory.GetFiles(directory, $"state-{i}.json.*.tmp"), $"iteration {i}");
			}
		}
		finally
		{
			if (Directory.Exists(directory))
			{
				Directory.Delete(directory, recursive: true);
			}
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_RacingClearSavedStateAsync_NeverThrowsAndLeavesAWholeFile()
	{
		// Arrange: a clear could delete the state file between a save's existence check and its use of
		// the file, when copying the file's mode or swapping the new state in, and the save threw
		// FileNotFoundException. Either the save or the clear may win; the save must not throw.
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!, RaceJsonOptions);
		NavigationItem[] items = [new NavigationItem("a", "A")];
		NavigationState<NavigationItem> state = new(items, 0);
		await provider.SaveStateAsync(state).ConfigureAwait(false);

		using CancellationTokenSource stop = new(TimeSpan.FromSeconds(2));
		int saves = 0;

		// Act
		Task saving = Task.Run(async () =>
		{
			while (!stop.IsCancellationRequested)
			{
				await provider.SaveStateAsync(state).ConfigureAwait(false);
				saves++;
			}
		});
		Task clearing = Task.Run(async () =>
		{
			while (!stop.IsCancellationRequested)
			{
				await provider.ClearSavedStateAsync().ConfigureAwait(false);
			}
		});
		// Windows refuses to replace or delete a file another handle has open, so a raw reader there
		// would make saves and clears fail for reasons of its own
		Task reading = OperatingSystem.IsWindows() ? Task.CompletedTask : Task.Run(() =>
		{
			while (!stop.IsCancellationRequested)
			{
				string json;
				try
				{
					json = File.ReadAllText(_filePath!);
				}
				catch (FileNotFoundException)
				{
					continue;
				}

				// Whenever the file is there, it holds a whole save
				Assert.IsNotNull(JsonSerializer.Deserialize<NavigationState<NavigationItem>>(json, RaceJsonOptions));
			}
		});

		await Task.WhenAll(saving, clearing, reading).ConfigureAwait(false);

		// Assert
		Assert.IsGreaterThan(0, saves);
		Assert.IsEmpty(GetTemporaryFiles());
		await provider.SaveStateAsync(state).ConfigureAwait(false);
		Assert.IsNotNull(await provider.LoadStateAsync().ConfigureAwait(false));
	}

	private static readonly JsonSerializerOptions RaceJsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

	private string[] GetTemporaryFiles() =>
		Directory.GetFiles(Path.GetDirectoryName(_filePath!)!, $"{Path.GetFileName(_filePath!)}.*.tmp");

	[TestMethod]
	public async Task SaveStateAsync_Cancelled_KeepsThePreviousSaveLoadable()
	{
		// Arrange: a good save, then a second save large enough to still be writing when cancelled
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		navigation.NavigateTo(new NavigationItem("b", "B"));
		await navigation.SaveStateAsync().ConfigureAwait(false);

		for (int i = 0; i < 100_000; i++)
		{
			navigation.NavigateTo(new NavigationItem($"p{i}", $"Page {i}"));
		}

		// Act: serialization runs before the first await, so cancelling as soon as the call returns
		// lands in the middle of the file write
		using CancellationTokenSource cancellation = new();
		Task save = navigation.SaveStateAsync(cancellation.Token);
		await cancellation.CancelAsync().ConfigureAwait(false);

		try
		{
			await save.ConfigureAwait(false);
			Assert.Inconclusive("The save finished before it could be cancelled, so there is nothing to check.");
		}
		catch (OperationCanceledException)
		{
			// Expected: the save was cancelled mid-write, which is the case under test
		}

		// Assert
		Navigation<NavigationItem> restored = new(null, provider);
		Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false), "The previous save was destroyed by the cancelled one.");
		Assert.AreEqual(2, restored.Count);
		Assert.AreEqual("b", restored.Current?.Id);
		Assert.IsEmpty(GetTemporaryFiles());
	}

	[TestMethod]
	public async Task SaveStateAsync_OverAnExistingSave_ReplacesItAndLeavesNoTemporaryFile()
	{
		// Arrange
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		await navigation.SaveStateAsync().ConfigureAwait(false);
		navigation.NavigateTo(new NavigationItem("b", "B"));

		// Act
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Assert
		Navigation<NavigationItem> restored = new(null, provider);
		Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false));
		Assert.AreEqual("b", restored.Current?.Id);
		Assert.AreEqual(2, restored.Count);
		Assert.IsEmpty(GetTemporaryFiles());
	}

	/// <summary>
	/// A state file name long enough that its name plus the temporary file's suffix passed the
	/// 255-byte limit failed to save with PathTooLongException naming the temporary file
	/// (ktsu-dev/Navigation#111).
	/// </summary>
	[TestMethod]
	public async Task SaveStateAsync_WithALongFileName_Saves()
	{
		// Arrange: 245 bytes, within every file system's limit, with multi-byte characters at the end
		// so the shortened name must not split one
		string directory = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		try
		{
			string name = new string('s', 225) + "ééééé" + ".json";
			string filePath = Path.Combine(directory, name);
			JsonFilePersistenceProvider<NavigationItem> provider = new(filePath);
			Navigation<NavigationItem> navigation = new(null, provider);
			navigation.NavigateTo(new NavigationItem("a", "A"));
			await navigation.SaveStateAsync().ConfigureAwait(false);
			navigation.NavigateTo(new NavigationItem("b", "B"));

			// Act
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Assert
			Navigation<NavigationItem> restored = new(null, provider);
			Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false));
			Assert.AreEqual("b", restored.Current?.Id);
			CollectionAssert.AreEqual(new[] { filePath }, Directory.GetFiles(directory), "Saving left a temporary file behind.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	/// <summary>
	/// A pre-provisioned state file the user may write, in a directory where they may not create
	/// files, saved in place before the temporary-file swap and then failed with
	/// UnauthorizedAccessException naming the temporary file (ktsu-dev/Navigation#111).
	/// </summary>
	[TestMethod]
	public async Task SaveStateAsync_WritableFileInAReadOnlyDirectory_SavesInPlace()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("Unix directory modes do not apply on Windows.");
			return;
		}

		// Arrange
		string directory = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		string filePath = Path.Combine(directory, "state.json");
		const UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
		try
		{
			JsonFilePersistenceProvider<NavigationItem> provider = new(filePath);
			Navigation<NavigationItem> navigation = new(null, provider);
			navigation.NavigateTo(new NavigationItem("a", "A"));
			await navigation.SaveStateAsync().ConfigureAwait(false);
			File.SetUnixFileMode(filePath, ownerOnly);
			File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserExecute);

			string probe = Path.Combine(directory, "probe");
			try
			{
				using (File.Create(probe))
				{
				}

				File.Delete(probe);
				Assert.Inconclusive("The test process can create files in a read-only directory, for example because it runs as root.");
				return;
			}
			catch (UnauthorizedAccessException)
			{
				// The directory refuses new files, as the test needs
			}

			navigation.NavigateTo(new NavigationItem("b", "B"));

			// Act
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Assert
			Navigation<NavigationItem> restored = new(null, provider);
			Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false));
			Assert.AreEqual("b", restored.Current?.Id);
			Assert.AreEqual(ownerOnly, File.GetUnixFileMode(filePath), "Saving in place changed the state file's mode.");
			CollectionAssert.AreEqual(new[] { filePath }, Directory.GetFiles(directory));
		}
		finally
		{
			File.SetUnixFileMode(directory, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_OverARestrictedSave_KeepsItsPermissions()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("Unix file modes do not apply on Windows.");
			return;
		}

		// Arrange
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		await navigation.SaveStateAsync().ConfigureAwait(false);
		const UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
		File.SetUnixFileMode(_filePath!, ownerOnly);
		navigation.NavigateTo(new NavigationItem("b", "B"));

		// Act
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Assert
		Assert.AreEqual(ownerOnly, File.GetUnixFileMode(_filePath!), "Saving made a 0600 state file readable by others.");
		Navigation<NavigationItem> restored = new(null, provider);
		Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false));
		Assert.AreEqual("b", restored.Current?.Id);
		Assert.IsEmpty(GetTemporaryFiles());
	}

	[TestMethod]
	public async Task SaveStateAsync_ThroughASymlink_KeepsTheLinkAndWritesItsTarget()
	{
		// Arrange
		string directory = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		try
		{
			string target = Path.Combine(directory, "real.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			try
			{
				File.CreateSymbolicLink(link, "real.json");
			}
			catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
			{
				Assert.Inconclusive($"This process cannot create a symbolic link: {ex.Message}");
			}

			JsonFilePersistenceProvider<NavigationItem> provider = new(link);
			Navigation<NavigationItem> navigation = new(null, provider);
			navigation.NavigateTo(new NavigationItem("a", "A"));

			// Act
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Saving replaced the symbolic link with a regular file.");
			Navigation<NavigationItem> restored = new(null, new JsonFilePersistenceProvider<NavigationItem>(target));
			Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false), "The link's target did not receive the new state.");
			Assert.AreEqual("a", restored.Current?.Id);
			Assert.HasCount(2, Directory.GetFiles(directory), "A temporary file was left behind.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task ClearSavedStateAsync_ThroughASymlink_DeletesTheTargetAndKeepsTheLink()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string target = Path.Combine(directory, "real.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			CreateSymbolicLinkOrSkip(link, "real.json");

			JsonFilePersistenceProvider<NavigationItem> provider = new(link);
			Navigation<NavigationItem> navigation = new(null, provider);
			navigation.NavigateTo(new NavigationItem("a", "A"));
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Act
			await provider.ClearSavedStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Clearing deleted the symbolic link instead of the state it points at.");
			Assert.IsFalse(File.Exists(target), "Clearing left the old state in the link's target.");
			Assert.IsFalse(await provider.HasSavedStateAsync().ConfigureAwait(false));
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_AfterClearingThroughASymlink_WritesTheTargetAndKeepsTheLink()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string target = Path.Combine(directory, "real.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			CreateSymbolicLinkOrSkip(link, "real.json");

			JsonFilePersistenceProvider<NavigationItem> provider = new(link);
			Navigation<NavigationItem> navigation = new(null, provider);
			navigation.NavigateTo(new NavigationItem("a", "A"));
			await navigation.SaveStateAsync().ConfigureAwait(false);
			await provider.ClearSavedStateAsync().ConfigureAwait(false);
			navigation.NavigateTo(new NavigationItem("b", "B"));

			// Act
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Saving after a clear replaced the symbolic link with a regular file.");
			Navigation<NavigationItem> restored = new(null, new JsonFilePersistenceProvider<NavigationItem>(target));
			Assert.IsTrue(await restored.LoadStateAsync().ConfigureAwait(false), "The link's target did not receive the new state.");
			Assert.AreEqual("b", restored.Current?.Id);
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task HasAndLoad_ThroughADanglingSymlink_ReportNoSavedState()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string link = Path.Combine(directory, "state.json");
			CreateSymbolicLinkOrSkip(link, Path.Combine("dotfiles", "state.json"));
			JsonFilePersistenceProvider<NavigationItem> provider = new(link);

			// Act
			bool hasSavedState = await provider.HasSavedStateAsync().ConfigureAwait(false);
			INavigationState<NavigationItem>? loaded = await provider.LoadStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsFalse(hasSavedState, "A link whose target does not exist yet was reported as saved state.");
			Assert.IsNull(loaded);
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	private static string CreateTemporaryDirectory()
	{
		string directory = Path.Combine(Path.GetTempPath(), $"navigation-{Guid.NewGuid():N}");
		Directory.CreateDirectory(directory);
		return directory;
	}

	private static void CreateSymbolicLinkOrSkip(string link, string pathToTarget)
	{
		try
		{
			File.CreateSymbolicLink(link, pathToTarget);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Assert.Inconclusive($"This process cannot create a symbolic link: {ex.Message}");
		}
	}

	[TestMethod]
	public async Task LoadStateAsync_UnreadableData_ReturnsNull()
	{
		// Arrange
		await File.WriteAllTextAsync(_filePath!, """{"items":[{"id":"a","displayName":"A"}],"currentIndex":5}""").ConfigureAwait(false);
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);

		// Act & Assert
		Assert.IsNull(await provider.LoadStateAsync().ConfigureAwait(false));
	}

	[TestMethod]
	public async Task LoadStateAsync_ItemTypeWithUnboundConstructorParameter_ReturnsFalseInsteadOfThrowing()
	{
		// Arrange
		string document = Path.GetTempFileName();
		try
		{
			JsonFilePersistenceProvider<UnboundConstructorItem> provider = new(_filePath!);
			Navigation<UnboundConstructorItem> navigation = new(null, provider);
			navigation.NavigateTo(new UnboundConstructorItem(document, "Doc"));
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Act
			Navigation<UnboundConstructorItem> restored = new(null, provider);
			bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsTrue(await provider.HasSavedStateAsync().ConfigureAwait(false));
			Assert.IsFalse(loaded);
			Assert.IsNull(restored.Current);
		}
		finally
		{
			File.Delete(document);
		}
	}

	[TestMethod]
	public async Task LoadStateAsync_InterfaceItemType_ReturnsNullInsteadOfThrowing()
	{
		// Arrange
		JsonFilePersistenceProvider<INavigationItem> provider = new(_filePath!);
		Navigation<INavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Act & Assert
		Assert.IsNull(await provider.LoadStateAsync().ConfigureAwait(false));
	}

	[TestMethod]
	public async Task SaveStateAsync_SubclassItemWithoutPolymorphism_ThrowsNamingTheTypeAndKeepsTheLastSave()
	{
		// Arrange: a good save, then a subclass item whose FilePath JSON would drop
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		await navigation.SaveStateAsync().ConfigureAwait(false);
		string lastSave = await File.ReadAllTextAsync(_filePath!).ConfigureAwait(false);
		navigation.NavigateTo(new DocumentPageItem("b", "B") { FilePath = "/docs/b.txt" });

		// Act
		NotSupportedException exception = await Assert.ThrowsExactlyAsync<NotSupportedException>(() => navigation.SaveStateAsync()).ConfigureAwait(false);

		// Assert
		Assert.Contains(typeof(DocumentPageItem).FullName!, exception.Message);
		Assert.AreEqual(lastSave, await File.ReadAllTextAsync(_filePath!).ConfigureAwait(false));
	}

	[TestMethod]
	public async Task SaveThenLoad_SubclassItemWithPolymorphismConfigured_RoundTripsItsTypeAndProperties()
	{
		// Arrange
		JsonSerializerOptions options = new()
		{
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
			TypeInfoResolver = new DefaultJsonTypeInfoResolver
			{
				Modifiers =
				{
					typeInfo =>
					{
						if (typeInfo.Type == typeof(NavigationItem))
						{
							typeInfo.PolymorphismOptions = new JsonPolymorphismOptions
							{
								DerivedTypes = { new JsonDerivedType(typeof(DocumentPageItem), "document") },
							};
						}
					},
				},
			},
		};
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!, options);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));
		navigation.NavigateTo(new DocumentPageItem("b", "B") { FilePath = "/docs/b.txt" });
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Act
		Navigation<NavigationItem> restored = new(null, provider);
		bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		Assert.IsExactInstanceOfType<NavigationItem>(restored.GetHistory()[0]);
		DocumentPageItem current = Assert.IsExactInstanceOfType<DocumentPageItem>(restored.Current);
		Assert.AreEqual("/docs/b.txt", current.FilePath);
	}

	[TestMethod]
	public async Task SaveThenLoad_ReadmeCustomItem_RoundTrips()
	{
		// Arrange
		string document = Path.GetTempFileName();
		try
		{
			JsonFilePersistenceProvider<ReadmeDocumentItem> provider = new(_filePath!);
			Navigation<ReadmeDocumentItem> navigation = new(null, provider);
			navigation.NavigateTo(new ReadmeDocumentItem(document, "My Document"));
			await navigation.SaveStateAsync().ConfigureAwait(false);

			// Act
			Navigation<ReadmeDocumentItem> restored = new(null, provider);
			bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

			// Assert
			Assert.IsTrue(loaded);
			Assert.AreEqual(document, restored.Current?.Id);
			Assert.AreEqual("My Document", restored.Current?.DisplayName);
			Assert.AreEqual(document, ((JsonElement)restored.Current!.Metadata["FilePath"]).GetString());
		}
		finally
		{
			File.Delete(document);
		}
	}

	[TestMethod]
	public void NavigationItem_JsonRoundTrip_KeepsCreatedAtAndMetadata()
	{
		// Arrange
		string json = """{"Id":"x","DisplayName":"X","CreatedAt":"2020-01-01T00:00:00Z","Metadata":{"k":"v"}}""";

		// Act
		NavigationItem item = JsonSerializer.Deserialize<NavigationItem>(json)!;

		// Assert
		Assert.AreEqual(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), item.CreatedAt);
		Assert.HasCount(1, item.Metadata);
		Assert.AreEqual("v", ((JsonElement)item.Metadata["k"]).GetString());
	}

	[TestMethod]
	public async Task LoadStateAsync_KeepsSavedStateCreatedAt()
	{
		// Arrange
		await File.WriteAllTextAsync(_filePath!, """{"items":[{"id":"a","displayName":"A"}],"currentIndex":0,"createdAt":"2020-01-01T00:00:00Z"}""").ConfigureAwait(false);
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);

		// Act
		INavigationState<NavigationItem>? state = await provider.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsNotNull(state);
		Assert.AreEqual(new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc), state.CreatedAt);
	}

	[TestMethod]
	public async Task SaveThenLoad_KeepsStateCreatedAt()
	{
		// Arrange
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		List<NavigationItem> items = [new NavigationItem("a", "A")];
		NavigationState<NavigationItem> saved = new(items, 0);
		await provider.SaveStateAsync(saved).ConfigureAwait(false);
		await Task.Delay(50).ConfigureAwait(false);

		// Act
		INavigationState<NavigationItem>? loaded = await provider.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsNotNull(loaded);
		Assert.AreEqual(saved.CreatedAt, loaded.CreatedAt);
	}

	[TestMethod]
	public async Task SaveThenLoad_KeepsItemCreatedAtAndMetadata()
	{
		// Arrange
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		NavigationItem item = new("a", "A");
		item.SetMetadata("scroll", 42);
		navigation.NavigateTo(item);
		await navigation.SaveStateAsync().ConfigureAwait(false);

		// Act
		Navigation<NavigationItem> restored = new(null, provider);
		bool loaded = await restored.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsTrue(loaded);
		NavigationItem current = restored.Current!;
		Assert.AreEqual(item.CreatedAt, current.CreatedAt);
		Assert.HasCount(1, current.Metadata);
		Assert.AreEqual(42, ((JsonElement)current.Metadata["scroll"]).GetInt32());
	}

	[TestMethod]
	public async Task LoadStateAsync_NullItem_ReturnsFalseAndLeavesStackUnchanged()
	{
		// Arrange
		await File.WriteAllTextAsync(_filePath!, """{"items":[null],"currentIndex":0}""").ConfigureAwait(false);
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));

		// Act
		bool loaded = await navigation.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsFalse(loaded);
		Assert.AreEqual(1, navigation.Count);
		Assert.AreEqual("a", navigation.Current?.Id);
	}

	[TestMethod]
	public async Task LoadStateAsync_UnreadableFile_ReturnsNull()
	{
		// Arrange
		await File.WriteAllTextAsync(_filePath!, """{"items":[{"id":"a","displayName":"A"}],"currentIndex":0}""").ConfigureAwait(false);
		RevokeReadAccess(_filePath!);
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);

		// Act
		INavigationState<NavigationItem>? state = await provider.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsNull(state);
	}

	[TestMethod]
	public async Task NavigationLoadStateAsync_UnreadableFile_ReportsNoStateLoaded()
	{
		// Arrange
		await File.WriteAllTextAsync(_filePath!, """{"items":[{"id":"x","displayName":"X"}],"currentIndex":0}""").ConfigureAwait(false);
		RevokeReadAccess(_filePath!);
		JsonFilePersistenceProvider<NavigationItem> provider = new(_filePath!);
		Navigation<NavigationItem> navigation = new(null, provider);
		navigation.NavigateTo(new NavigationItem("a", "A"));

		// Act
		bool loaded = await navigation.LoadStateAsync().ConfigureAwait(false);

		// Assert
		Assert.IsFalse(loaded);
		Assert.AreEqual(1, navigation.Count);
		Assert.AreEqual("a", navigation.Current?.Id);
	}

	/// <summary>
	/// Makes a file unreadable by the current process: a deny-read ACL on Windows, mode 000 elsewhere.
	/// Marks the test inconclusive when the process can read the file anyway, as root can.
	/// </summary>
	private static void RevokeReadAccess(string path)
	{
		if (OperatingSystem.IsWindows())
		{
			FileInfo file = new(path);
			FileSecurity security = file.GetAccessControl();
			security.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny));
			file.SetAccessControl(security);
		}
		else
		{
			File.SetUnixFileMode(path, UnixFileMode.None);
		}

		try
		{
			using FileStream stream = File.OpenRead(path);
		}
		catch (UnauthorizedAccessException)
		{
			return;
		}

		Assert.Inconclusive("The test process can read a file it has no read permission on, for example because it runs as root.");
	}

	private static void RestoreReadAccess(string path)
	{
		if (OperatingSystem.IsWindows())
		{
			FileInfo file = new(path);
			FileSecurity security = file.GetAccessControl();
			security.RemoveAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.ReadData, AccessControlType.Deny));
			file.SetAccessControl(security);
		}
		else
		{
			File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		}
	}
}

/// <summary>The README's custom item before it gained a JSON constructor: <c>filePath</c> binds to no property.</summary>
public class DocumentPageItem(string id, string displayName) : NavigationItem(id, displayName)
{
	public string FilePath { get; set; } = "";
}

public class UnboundConstructorItem : INavigationItem
{
	private readonly Dictionary<string, object> _metadata = [];

	public UnboundConstructorItem(string filePath, string displayName)
	{
		Id = filePath;
		DisplayName = displayName;
		CreatedAt = DateTime.UtcNow;
		SetMetadata("FilePath", filePath);
		SetMetadata("FileSize", new FileInfo(filePath).Length);
	}

	public string Id { get; }
	public string DisplayName { get; set; }
	public DateTime CreatedAt { get; }
	public IReadOnlyDictionary<string, object> Metadata => _metadata.AsReadOnly();
	public void SetMetadata(string key, object value) => _metadata[key] = value;
	public bool RemoveMetadata(string key) => _metadata.Remove(key);
}

/// <summary>The custom item exactly as the README shows it.</summary>
public class ReadmeDocumentItem : INavigationItem
{
	private readonly Dictionary<string, object> _metadata = [];

	public ReadmeDocumentItem(string filePath, string displayName)
		: this(filePath, displayName, DateTime.UtcNow, null)
	{
		SetMetadata("FilePath", filePath);
		SetMetadata("FileSize", new FileInfo(filePath).Length);
	}

	[System.Text.Json.Serialization.JsonConstructor]
	public ReadmeDocumentItem(string id, string displayName, DateTime createdAt, IReadOnlyDictionary<string, object>? metadata)
	{
		Id = id;
		DisplayName = displayName;
		CreatedAt = createdAt;
		foreach (KeyValuePair<string, object> entry in metadata ?? new Dictionary<string, object>())
		{
			_metadata[entry.Key] = entry.Value;
		}
	}

	public string Id { get; }
	public string DisplayName { get; set; }
	public DateTime CreatedAt { get; }
	public IReadOnlyDictionary<string, object> Metadata => _metadata.AsReadOnly();
	public void SetMetadata(string key, object value) => _metadata[key] = value;
	public bool RemoveMetadata(string key) => _metadata.Remove(key);
}
