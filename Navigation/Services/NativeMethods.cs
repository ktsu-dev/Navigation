// Copyright (c) 2023-2026 ktsu-dev contributors

namespace ktsu.Navigation.Services;

#if !NET6_0_OR_GREATER
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

/// <summary>
/// What the netstandard assets need from the C library to follow a symbolic link, which
/// <c>FileSystemInfo.LinkTarget</c> does on net6.0 and later (ktsu-dev/Navigation#129)
/// </summary>
internal static class NativeMethods
{
	/// <summary>
	/// More links than this in one chain is a loop. Linux gives up at 40 (<c>MAXSYMLINKS</c>).
	/// </summary>
	private const int MaxLinkHops = 40;

	[DllImport("libc", EntryPoint = "readlink", SetLastError = true)]
	[DefaultDllImportSearchPaths(DllImportSearchPath.SafeDirectories)]
	private static extern IntPtr ReadLink(byte[] path, byte[] buffer, IntPtr bufferSize);

	/// <summary>
	/// Follows <paramref name="path"/> through every symbolic link to the file it finally names, as
	/// <c>FileInfo.ResolveLinkTarget(returnFinalTarget: true)</c> does on net6.0 and later.
	/// </summary>
	/// <returns>
	/// <paramref name="path"/> itself when it is not a symbolic link, when the links loop, on Windows,
	/// or where the C library cannot be called
	/// </returns>
	internal static string ResolveFinalTarget(string path)
	{
		if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
		{
			return path;
		}

		string current = path;
		for (int hop = 0; hop < MaxLinkHops; hop++)
		{
			string? linkTarget = TryReadLink(current);
			if (linkTarget is null)
			{
				return hop == 0 ? path : current;
			}

			// A relative link target is relative to the directory holding the link
			string directory = Path.GetDirectoryName(Path.GetFullPath(current)) ?? string.Empty;
			current = Path.GetFullPath(Path.Combine(directory, linkTarget));
		}

		// A loop: saving at the path itself fails as it would writing through the links
		return path;
	}

	/// <returns>What the symbolic link at <paramref name="path"/> holds, or null when it is not one</returns>
	private static string? TryReadLink(string path)
	{
		byte[] encodedPath = Encoding.UTF8.GetBytes(path + '\0');
		byte[] buffer = new byte[4096];
		try
		{
			while (true)
			{
				long length = ReadLink(encodedPath, buffer, new IntPtr(buffer.Length)).ToInt64();
				if (length < 0)
				{
					// EINVAL: not a link. ENOENT: nothing there yet.
					return null;
				}

				if (length < buffer.Length)
				{
					return Encoding.UTF8.GetString(buffer, 0, (int)length);
				}

				// The link holds more than the buffer, so readlink truncated it
				buffer = new byte[buffer.Length * 2];
			}
		}
		catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
		{
			return null;
		}
	}
}
#endif
