// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Services;

using System;
using System.IO;
#if !NET7_0_OR_GREATER
using System.Runtime.InteropServices;
#endif
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ktsu.Navigation.Contracts;
using ktsu.Navigation.Models;

/// <summary>
/// A JSON file-based persistence provider for navigation state
/// </summary>
/// <typeparam name="T">The type of navigation items</typeparam>
public class JsonFilePersistenceProvider<T> : IPersistenceProvider<T> where T : class, INavigationItem
{
	private readonly string _filePath;
	private readonly JsonSerializerOptions _jsonOptions;

	/// <summary>
	/// Initializes a new instance of the <see cref="JsonFilePersistenceProvider{T}"/> class
	/// </summary>
	/// <param name="filePath">The file path to store the navigation state</param>
	/// <param name="jsonOptions">Optional JSON serializer options</param>
	public JsonFilePersistenceProvider(string filePath, JsonSerializerOptions? jsonOptions = null)
	{
		if (string.IsNullOrWhiteSpace(filePath))
		{
			throw new ArgumentException("File path cannot be null or whitespace.", nameof(filePath));
		}

		_filePath = filePath;
		_jsonOptions = jsonOptions ?? new JsonSerializerOptions
		{
			WriteIndented = true,
			PropertyNamingPolicy = JsonNamingPolicy.CamelCase
		};
	}

	/// <inheritdoc />
	/// <exception cref="NotSupportedException">
	/// An item is a subclass of <typeparamref name="T"/> and the JSON options configure no polymorphism for
	/// <typeparamref name="T"/>, so its type and the properties it adds would not be saved.
	/// </exception>
	public async Task SaveStateAsync(INavigationState<T> state, CancellationToken cancellationToken = default)
	{
		Ensure.NotNull(state);
		EnsureItemsKeepTheirType(state);

		// A state path that is a symbolic link, for example into a dotfiles repository, is saved
		// through: the new state goes to the link's final target and the link stays. Swapping the
		// temporary file in at the link's own path would replace the link with a regular file.
		string targetPath = ResolveFinalTarget(_filePath);

		string? directory = Path.GetDirectoryName(targetPath);
		if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
		{
			Directory.CreateDirectory(directory);
		}

		string json = JsonSerializer.Serialize(state, _jsonOptions);
		byte[] bytes = Utf8NoBom.GetBytes(json);

		// Writing over the live file truncates it first, so a cancelled token, a crash or a full disk
		// part way through the write destroyed the last good save. Write the new state next to it and
		// swap it in only once it is complete and on disk.
		string tempPath = GetTemporaryPath(targetPath, directory);
		try
		{
			bool created;
			using (FileStream? stream = TryCreateTemporaryFile(tempPath, targetPath))
			{
				created = stream is not null;
				if (stream is not null)
				{
					await stream.WriteAsync(bytes.AsMemory(), cancellationToken).ConfigureAwait(false);
					await stream.FlushAsync(cancellationToken).ConfigureAwait(false);

					// There is no asynchronous way to flush through the OS cache, and without it a power loss
					// just after the swap below can still leave an empty file behind the new name
#pragma warning disable CA1849 // Call async methods when in an async method
					stream.Flush(flushToDisk: true);
#pragma warning restore CA1849
				}
			}

			if (!created)
			{
				await WriteInPlaceAsync(targetPath, bytes, cancellationToken).ConfigureAwait(false);
				return;
			}

			cancellationToken.ThrowIfCancellationRequested();

			SwapIntoPlace(tempPath, targetPath);
		}
		catch
		{
			TryDelete(tempPath);
			throw;
		}
	}

	private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

	/// <summary>The longest file name, in UTF-8 bytes, that every supported file system accepts.</summary>
	private const int MaxFileNameBytes = 255;

	/// <summary>
	/// Names the temporary file a save writes before swapping it in: the state file's name, a random
	/// part and <c>.tmp</c>, in the state file's directory.
	/// </summary>
	/// <remarks>
	/// The state file's name is shortened as far as needed for the whole name to fit in
	/// <see cref="MaxFileNameBytes"/>. Otherwise a state file whose own name was valid failed to save
	/// with a <see cref="PathTooLongException"/> naming a file the caller never asked for
	/// (ktsu-dev/Navigation#111). The limit is counted in UTF-8 bytes, as Linux and macOS count it,
	/// which is never fewer than the UTF-16 units Windows counts.
	/// </remarks>
	private static string GetTemporaryPath(string targetPath, string? directory)
	{
		string suffix = $".{Guid.NewGuid():N}.tmp";
		string name = Path.GetFileName(targetPath);
		int budget = MaxFileNameBytes - suffix.Length;

		if (Utf8NoBom.GetByteCount(name) > budget)
		{
			int length = 0;
			int bytes = 0;
			while (length < name.Length)
			{
				int width = char.IsHighSurrogate(name[length]) && length + 1 < name.Length ? 2 : 1;
				int widthBytes = Utf8NoBom.GetByteCount(name.ToCharArray(length, width));
				if (bytes + widthBytes > budget)
				{
					break;
				}

				bytes += widthBytes;
				length += width;
			}

			name = name[..length];
		}

		return string.IsNullOrEmpty(directory) ? name + suffix : Path.Join(directory, name + suffix);
	}

	/// <summary>
	/// Creates the temporary file, or returns <see langword="null"/> when none can be created next to
	/// the state file.
	/// </summary>
	/// <remarks>
	/// Nothing has been written at that point. A directory the caller may not create files in, such as
	/// one holding a pre-provisioned state file in a root-owned folder, or a path with no room for a
	/// second name, saved in place before the swap was added, so the caller keeps saving there
	/// (ktsu-dev/Navigation#111).
	/// </remarks>
	private static FileStream? TryCreateTemporaryFile(string tempPath, string targetPath)
	{
		try
		{
			return CreateTemporaryFile(tempPath, targetPath);
		}
		catch (Exception ex) when (ex is UnauthorizedAccessException or PathTooLongException)
		{
			TryDelete(tempPath);
			return null;
		}
	}

	/// <summary>
	/// Writes the state over the state file itself, for when no temporary file can be created next to
	/// it. This is how every save worked before the swap was added: the file keeps its mode, but a save
	/// interrupted part way leaves it incomplete.
	/// </summary>
	private static async Task WriteInPlaceAsync(string targetPath, byte[] bytes, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();

		using FileStream stream = new(targetPath, FileMode.Create, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
		await stream.WriteAsync(bytes.AsMemory(), cancellationToken).ConfigureAwait(false);
		await stream.FlushAsync(cancellationToken).ConfigureAwait(false);
#pragma warning disable CA1849 // Call async methods when in an async method
		stream.Flush(flushToDisk: true);
#pragma warning restore CA1849
	}

	/// <summary>
	/// Moves a complete temporary file over the state file, whether or not the state file exists yet.
	/// Two saves can both find no state file. Whichever moves second must replace the first one's file
	/// rather than fail with "already exists", so the last writer wins as it does once the file exists.
	/// </summary>
	/// <remarks>
	/// Swaps to one file, and <see cref="ClearSavedStateAsync"/>, are serialized within the process.
	/// Windows refuses a rename onto a file that another save is replacing at that moment ("Access to the
	/// path is denied"), and without the lock the existence check below could also go stale before the
	/// move. Another process can still delete the file in between, so a replace that finds the file gone
	/// falls back to a move.
	/// </remarks>
	private static void SwapIntoPlace(string tempPath, string filePath)
	{
		lock (StateFileLocks.For(filePath))
		{
			SwapIntoPlaceUnlocked(tempPath, filePath);
		}
	}

	private static void SwapIntoPlaceUnlocked(string tempPath, string filePath)
	{
		if (File.Exists(filePath) && TryReplace(tempPath, filePath))
		{
			return;
		}

#if NETCOREAPP3_0_OR_GREATER
		File.Move(tempPath, filePath, overwrite: true);
#else
		try
		{
			File.Move(tempPath, filePath);
		}
		catch (IOException) when (File.Exists(filePath))
		{
			// Another save created the file after the check above
			if (!TryReplace(tempPath, filePath))
			{
				// ...and something deleted it again before the replace
				File.Move(tempPath, filePath);
			}
		}
#endif
	}

	/// <summary>
	/// Replaces <paramref name="filePath"/> with <paramref name="tempPath"/>, unless the file has been
	/// deleted since the caller found it (ktsu-dev/Navigation#127).
	/// </summary>
	/// <returns><see langword="false"/> if <paramref name="filePath"/> no longer exists, so nothing was moved</returns>
	private static bool TryReplace(string tempPath, string filePath)
	{
		try
		{
			File.Replace(tempPath, filePath, destinationBackupFileName: null);
			return true;
		}
		catch (FileNotFoundException) when (!File.Exists(filePath) && File.Exists(tempPath))
		{
			return false;
		}
	}

	/// <summary>
	/// Refuses a state holding an item that JSON would save as the base <typeparamref name="T"/>
	/// </summary>
	/// <param name="state">The state about to be saved</param>
	/// <remarks>
	/// System.Text.Json writes each item as the declared <typeparamref name="T"/>, so without polymorphism a
	/// subclass's own properties were dropped and the item came back as a plain <typeparamref name="T"/>, with
	/// nothing reporting the loss. An interface or abstract <typeparamref name="T"/> is left alone: its saved
	/// state cannot be loaded back in any case, and <see cref="LoadStateAsync"/> reports that by returning null.
	/// </remarks>
	private void EnsureItemsKeepTheirType(INavigationState<T> state)
	{
		Type declaredType = typeof(T);
		if (declaredType.IsInterface || declaredType.IsAbstract)
		{
			return;
		}

		foreach (T item in state.Items)
		{
			Type? itemType = item?.GetType();
			if (itemType is null || itemType == declaredType)
			{
				continue;
			}

			if (_jsonOptions.GetTypeInfo(declaredType).PolymorphismOptions is null)
			{
				throw new NotSupportedException(
					$"Cannot save a navigation item of type '{itemType.FullName}' as '{declaredType.FullName}': JSON would "
					+ $"save it as a plain '{declaredType.Name}', losing its type and the properties it adds. Configure "
					+ $"polymorphism for '{declaredType.Name}' in the JSON options (a JsonDerivedType for '{itemType.Name}'), "
					+ $"or use a navigation stack of '{itemType.Name}'.");
			}

			return;
		}
	}

	private static string ResolveFinalTarget(string path)
	{
#if NET6_0_OR_GREATER
		FileInfo file = new(path);

		// LinkTarget is null both for a regular file and for a path that does not exist yet, where
		// ResolveLinkTarget would throw instead
		if (file.LinkTarget is null)
		{
			return path;
		}

		return file.ResolveLinkTarget(returnFinalTarget: true)?.FullName ?? path;
#else
		return NativeMethods.ResolveFinalTarget(path);
#endif
	}

	/// <summary>
	/// Creates the file the new state is written to before it replaces <paramref name="targetPath"/>.
	/// The swap renames it over the target, so the saved file has the temporary file's mode. On Unix
	/// that would be the umask default, which turned a state file restricted to 0600 into 0644 on
	/// the next save. The temporary file therefore takes the target's mode, from creation onward so
	/// that the new state is never readable by more users than the old one was.
	/// </summary>
	private static FileStream CreateTemporaryFile(string tempPath, string targetPath)
	{
#if NET7_0_OR_GREATER
		if (!OperatingSystem.IsWindows() && TryGetUnixFileMode(targetPath, out UnixFileMode mode))
		{
			FileStream stream = new(tempPath, new FileStreamOptions
			{
				Mode = FileMode.CreateNew,
				Access = FileAccess.Write,
				Share = FileShare.None,
				BufferSize = 4096,
				Options = FileOptions.Asynchronous,
				UnixCreateMode = mode,
			});

			// UnixCreateMode is masked by the umask, so set the mode exactly once the file exists
			try
			{
				File.SetUnixFileMode(tempPath, mode);
			}
			catch
			{
				stream.Dispose();
				throw;
			}

			return stream;
		}
#else
		// No UnixFileMode on the netstandard assets (ktsu-dev/Navigation#129). Copying the target
		// gives the temporary file its mode from creation onward, and the new state then replaces
		// the copied bytes.
		if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows) && TryCopyFile(targetPath, tempPath))
		{
			return new FileStream(tempPath, FileMode.Truncate, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
		}
#endif
		return new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, bufferSize: 4096, useAsync: true);
	}

#if NET7_0_OR_GREATER
	/// <summary>
	/// Reads the mode of an existing state file. A state file deleted after the existence check, for
	/// example by <see cref="ClearSavedStateAsync"/>, has no mode to keep, as if it had never existed
	/// (ktsu-dev/Navigation#127).
	/// </summary>
	[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
	private static bool TryGetUnixFileMode(string path, out UnixFileMode mode)
	{
		mode = default;
		if (!File.Exists(path))
		{
			return false;
		}

		try
		{
			mode = File.GetUnixFileMode(path);
			return true;
		}
		catch (FileNotFoundException)
		{
			return false;
		}
	}
#endif

#if !NET7_0_OR_GREATER
	/// <summary>
	/// Copies an existing state file, mode included. A state file deleted after the existence check,
	/// for example by <see cref="ClearSavedStateAsync"/>, has no mode to keep, as if it had never
	/// existed (ktsu-dev/Navigation#127).
	/// </summary>
	private static bool TryCopyFile(string sourcePath, string destinationPath)
	{
		if (!File.Exists(sourcePath))
		{
			return false;
		}

		try
		{
			File.Copy(sourcePath, destinationPath, overwrite: false);
			return true;
		}
		catch (FileNotFoundException) when (!File.Exists(sourcePath))
		{
			return false;
		}
	}
#endif

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (IOException)
		{
			// Best effort: a leftover temporary file never replaces the saved state
		}
		catch (UnauthorizedAccessException)
		{
			// Best effort, as above
		}
	}

	/// <inheritdoc />
	public async Task<INavigationState<T>?> LoadStateAsync(CancellationToken cancellationToken = default)
	{
		// Read the state a symbolic link points at, as SaveStateAsync writes it. A link whose target
		// does not exist yet (a fresh dotfiles checkout) holds no state.
		string targetPath = ResolveFinalTarget(_filePath);
		if (!File.Exists(targetPath))
		{
			return null;
		}

		try
		{
			string json = await File.ReadAllTextAsync(targetPath, cancellationToken).ConfigureAwait(false);
			return JsonSerializer.Deserialize<NavigationState<T>>(json, _jsonOptions);
		}
		catch (JsonException)
		{
			// If deserialization fails, return null
			return null;
		}
		catch (IOException)
		{
			// If file read fails, return null
			return null;
		}
		catch (UnauthorizedAccessException)
		{
			// If the file exists but cannot be read (permissions, ACLs), degrade the same way as other read failures
			return null;
		}
		catch (ArgumentException)
		{
			// If the saved state is invalid (for example, a current index outside the items), return null
			return null;
		}
		catch (Exception ex) when (ex is NotSupportedException or InvalidOperationException)
		{
			// System.Text.Json saves some item types it cannot construct again: an interface or abstract T,
			// or a constructor whose parameters don't match properties. Degrade the same way, rather than
			// throwing on every start-up until the state file is deleted
			return null;
		}
	}

	/// <inheritdoc />
	public Task<bool> HasSavedStateAsync(CancellationToken cancellationToken = default) => Task.FromResult(File.Exists(ResolveFinalTarget(_filePath)));

	/// <inheritdoc />
	public Task ClearSavedStateAsync(CancellationToken cancellationToken = default)
	{
		// Deleting a symbolic link's own path removed the link and left the old state in its target,
		// so the next save wrote a regular file the linked location never saw. Delete the state the
		// link points at, and keep the link.
		string targetPath = ResolveFinalTarget(_filePath);

		// Under the swap's lock, so a clear in this process cannot land between a save's existence
		// check and its replace (ktsu-dev/Navigation#127)
		lock (StateFileLocks.For(targetPath))
		{
			if (File.Exists(targetPath))
			{
				File.Delete(targetPath);
			}
		}

		return Task.CompletedTask;
	}
}
