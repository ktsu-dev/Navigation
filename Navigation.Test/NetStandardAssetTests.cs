// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Test;

using System.Reflection;
using System.Runtime.Loader;

/// <summary>
/// Saves through the netstandard2.1 asset the package ships, which Mono, Unity, .NET Framework and
/// net5–7 consumers resolve. The rest of the suite runs only the net10.0 build, so a fix compiled
/// behind <c>#if NET6_0_OR_GREATER</c> or <c>#if NET7_0_OR_GREATER</c> looked done there while the
/// netstandard asset kept the bug (ktsu-dev/Navigation#129).
/// </summary>
[TestClass]
public sealed class NetStandardAssetTests
{
	[TestMethod]
	public async Task SaveStateAsync_OverARestrictedSave_KeepsItsPermissions()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("Unix file modes do not apply on Windows.");
			return;
		}

		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string path = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(path, "{}").ConfigureAwait(false);
			const UnixFileMode ownerOnly = UnixFileMode.UserRead | UnixFileMode.UserWrite;
			File.SetUnixFileMode(path, ownerOnly);
			NetStandardProvider provider = new(path);

			// Act
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Assert
			Assert.AreEqual(ownerOnly, File.GetUnixFileMode(path), "Saving made a 0600 state file readable by others.");
			Assert.Contains("\"a\"", await File.ReadAllTextAsync(path).ConfigureAwait(false), "The new state was not saved.");
			Assert.HasCount(1, Directory.GetFiles(directory), "A temporary file was left behind.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_ThroughASymlink_KeepsTheLinkAndWritesItsTarget()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string target = Path.Combine(directory, "real.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			CreateSymbolicLinkOrSkip(link, "real.json");
			NetStandardProvider provider = new(link);

			// Act
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Saving replaced the symbolic link with a regular file.");
			Assert.Contains("\"a\"", await File.ReadAllTextAsync(target).ConfigureAwait(false), "The link's target did not receive the new state.");
			Assert.HasCount(2, Directory.GetFiles(directory), "A temporary file was left behind.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_ThroughAChainOfSymlinksInAnotherDirectory_WritesTheFinalTarget()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string dotfiles = Directory.CreateDirectory(Path.Combine(directory, "dotfiles")).FullName;
			string target = Path.Combine(dotfiles, "real.json");
			string middle = Path.Combine(dotfiles, "middle.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			CreateSymbolicLinkOrSkip(middle, "real.json");
			CreateSymbolicLinkOrSkip(link, Path.Combine("dotfiles", "middle.json"));
			NetStandardProvider provider = new(link);

			// Act
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Saving replaced the first link with a regular file.");
			Assert.IsNotNull(new FileInfo(middle).LinkTarget, "Saving replaced the second link with a regular file.");
			Assert.Contains("\"a\"", await File.ReadAllTextAsync(target).ConfigureAwait(false), "The final target did not receive the new state.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_ThroughALinkLongerThanTheFirstReadBuffer_WritesItsTarget()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string nested = Directory.CreateDirectory(Path.Combine(directory, new string('d', 120), new string('e', 120), new string('f', 120))).FullName;
			string target = Path.Combine(nested, "real.json");
			string link = Path.Combine(directory, "state.json");
			await File.WriteAllTextAsync(target, "{}").ConfigureAwait(false);
			CreateSymbolicLinkOrSkip(link, target);
			NetStandardProvider provider = new(link);

			// Act
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Saving replaced the symbolic link with a regular file.");
			Assert.Contains("\"a\"", await File.ReadAllTextAsync(target).ConfigureAwait(false), "The link's target did not receive the new state.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_ThroughLinksThatLoop_FailsAndKeepsTheLinks()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string first = Path.Combine(directory, "state.json");
			string second = Path.Combine(directory, "other.json");
			CreateSymbolicLinkOrSkip(first, "other.json");
			CreateSymbolicLinkOrSkip(second, "state.json");
			NetStandardProvider provider = new(first);

			// Act
			Exception? failure = null;
			try
			{
				await provider.SaveAsync("a").ConfigureAwait(false);
			}
			catch (IOException ex)
			{
				failure = ex;
			}

			// Assert
			Assert.IsNotNull(failure, "Saving through links that loop did not fail as writing through them would.");
			Assert.IsNotNull(new FileInfo(first).LinkTarget, "Saving replaced the first link.");
			Assert.IsNotNull(new FileInfo(second).LinkTarget, "Saving replaced the second link.");
			Assert.HasCount(2, Directory.GetFileSystemEntries(directory), "A temporary file was left behind.");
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
			NetStandardProvider provider = new(link);
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Act
			await provider.ClearAsync().ConfigureAwait(false);

			// Assert
			Assert.IsNotNull(new FileInfo(link).LinkTarget, "Clearing deleted the symbolic link instead of the state it points at.");
			Assert.IsFalse(File.Exists(target), "Clearing left the old state in the link's target.");
		}
		finally
		{
			Directory.Delete(directory, recursive: true);
		}
	}

	[TestMethod]
	public async Task SaveStateAsync_NewFile_IsCreated()
	{
		// Arrange
		string directory = CreateTemporaryDirectory();
		try
		{
			string path = Path.Combine(directory, "state.json");
			NetStandardProvider provider = new(path);

			// Act
			await provider.SaveAsync("a").ConfigureAwait(false);

			// Assert
			Assert.Contains("\"a\"", await File.ReadAllTextAsync(path).ConfigureAwait(false));
			Assert.HasCount(1, Directory.GetFiles(directory), "A temporary file was left behind.");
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
		if (OperatingSystem.IsWindows())
		{
			Assert.Inconclusive("The netstandard assets follow a symbolic link only on Unix: there is no Windows API for it they can call.");
		}

		try
		{
			File.CreateSymbolicLink(link, pathToTarget);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
			Assert.Inconclusive($"This process cannot create a symbolic link: {ex.Message}");
		}
	}

	/// <summary>
	/// A <c>JsonFilePersistenceProvider&lt;NavigationItem&gt;</c> and a navigation stack from the
	/// netstandard2.1 asset, driven by reflection since its types are not the ones this project compiles against
	/// </summary>
	private sealed class NetStandardProvider
	{
		private static readonly Lazy<Assembly> Asset = new(LoadAsset);

		private readonly object _provider;
		private readonly object _navigation;
		private readonly Type _itemType;

		public NetStandardProvider(string path)
		{
			Assembly asset = Asset.Value;
			_itemType = asset.GetType("ktsu.Navigation.Models.NavigationItem", throwOnError: true)!;
			Type providerType = asset.GetType("ktsu.Navigation.Services.JsonFilePersistenceProvider`1", throwOnError: true)!.MakeGenericType(_itemType);
			Type navigationType = asset.GetType("ktsu.Navigation.Services.Navigation`1", throwOnError: true)!.MakeGenericType(_itemType);
			_provider = Activator.CreateInstance(providerType, path, null)!;
			_navigation = Activator.CreateInstance(navigationType, null, _provider)!;
		}

		public Task SaveAsync(string id)
		{
			object item = Activator.CreateInstance(_itemType, id, id.ToUpperInvariant())!;
			_navigation.GetType().GetMethod("NavigateTo")!.Invoke(_navigation, [item]);
			return (Task)_navigation.GetType().GetMethod("SaveStateAsync")!.Invoke(_navigation, [CancellationToken.None])!;
		}

		public Task ClearAsync() =>
			(Task)_provider.GetType().GetMethod("ClearSavedStateAsync")!.Invoke(_provider, [CancellationToken.None])!;

		private static Assembly LoadAsset()
		{
			string path = Path.Combine(AppContext.BaseDirectory, "netstandard2.1", "ktsu.Navigation.dll");
			Assert.IsTrue(File.Exists(path), $"The netstandard2.1 asset was not copied next to the tests: {path}");

			// Its own context, beside the net10.0 build this project references; dependencies come from the default context
			AssemblyLoadContext context = new("ktsu.Navigation netstandard2.1");
			Assembly asset = context.LoadFromAssemblyPath(path);
			Assert.AreEqual(".NETStandard,Version=v2.1", asset.GetCustomAttribute<System.Runtime.Versioning.TargetFrameworkAttribute>()?.FrameworkName);
			return asset;
		}
	}
}
