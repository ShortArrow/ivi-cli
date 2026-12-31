using System.IO.Abstractions;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace IviCli.Infrastructure.IO;

/// <summary>
/// Replaces one file by another in one step: whoever opens the target finds
/// the old file or the new one, and never none.
/// </summary>
/// <remarks>
/// <see cref="File.Move(string, string, bool)"/> does this on Unix. On Windows
/// it is refused while anybody has the target open, so any reader could keep a
/// change from being written, and <see cref="File.Replace(string, string, string)"/>
/// leaves a moment without the target. The rename with POSIX semantics has
/// neither fault; a volume that lacks it falls back to the move.
/// </remarks>
internal static class FileReplacement
{
    private const uint DeleteAccess = 0x00010000;
    private const uint OpenExisting = 3;
    private const int FileRenameInfoEx = 22;
    private const int ReplaceIfExists = 0x1;
    private const int PosixSemantics = 0x2;

    /// <summary>Moves <paramref name="source"/> over <paramref name="target"/>.</summary>
    public static void Replace(IFileSystem fs, string source, string target)
    {
        var onDisk = fs is FileSystem;
        if (onDisk && OperatingSystem.IsWindows() && TryRenameOverOpenFile(source, target))
        {
            return;
        }
        fs.File.Move(source, target, overwrite: true);
    }

    private static bool TryRenameOverOpenFile(string source, string target)
    {
        using var file = CreateFileW(
            Path.GetFullPath(source),
            DeleteAccess,
            FileShare.ReadWrite | FileShare.Delete,
            IntPtr.Zero,
            OpenExisting,
            0,
            IntPtr.Zero
        );
        if (file.IsInvalid)
        {
            return false;
        }
        var rename = RenameInfo(Path.GetFullPath(target));
        return SetFileInformationByHandle(file, FileRenameInfoEx, rename, rename.Length);
    }

    /// <summary>
    /// Lays out FILE_RENAME_INFO: flags, padding to pointer size, a null root
    /// directory, the length of the name in bytes, the name and its NUL.
    /// </summary>
    private static byte[] RenameInfo(string target)
    {
        var name = Encoding.Unicode.GetBytes(target);
        var lengthOffset = 2 * IntPtr.Size;
        var nameOffset = lengthOffset + sizeof(int);
        var info = new byte[nameOffset + name.Length + sizeof(char)];
        BitConverter.TryWriteBytes(info, ReplaceIfExists | PosixSemantics);
        BitConverter.TryWriteBytes(info.AsSpan(lengthOffset), name.Length);
        name.CopyTo(info, nameOffset);
        return info;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(
        string name,
        uint access,
        FileShare share,
        IntPtr security,
        uint disposition,
        uint flags,
        IntPtr template
    );

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetFileInformationByHandle(
        SafeFileHandle file,
        int informationClass,
        byte[] information,
        int length
    );
}
