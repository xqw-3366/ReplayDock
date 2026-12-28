using System.IO;
using Microsoft.VisualBasic.FileIO;

namespace ReplayDock;

public static class ClipDeletion
{
    // Accept only current-library files. Never use paths read from sidecar metadata.
    public static void MoveToRecycleBin(string path, string libraryFolder)
    {
        string full = System.IO.Path.GetFullPath(path);
        if (!string.Equals(System.IO.Path.GetDirectoryName(full), System.IO.Path.GetFullPath(libraryFolder).TrimEnd(System.IO.Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase) ||
            !System.IO.Path.GetFileName(full).StartsWith("ReplayDock_", StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(System.IO.Path.GetExtension(full), ".mp4", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("只能删除当前录像库中的回放片段。");
        if (!File.Exists(full)) return;
        FileSystem.DeleteFile(full, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin, UICancelOption.ThrowException);
    }
}
