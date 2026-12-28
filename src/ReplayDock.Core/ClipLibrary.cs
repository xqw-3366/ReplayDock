using System.Text.Json;

namespace ReplayDock.Core;

public sealed record ClipInfo(string Path, DateTime CreatedAt, double Seconds, long Bytes, string Quality)
{
    public string FileName => System.IO.Path.GetFileName(Path);
    public string Title => CreatedAt.ToString("MM月dd日 HH:mm:ss");
    public string Detail => (Seconds > 0 ? $"{Seconds:0.0} 秒  ·  " : "") + $"{Bytes / 1048576d:0.0} MB  ·  MP4";
}

public sealed class ClipLibrary(string dataDirectory)
{
    public ClipMetadataStore Metadata { get; } = new(dataDirectory);
    public List<ClipInfo> Read(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        return new DirectoryInfo(folder).EnumerateFiles("ReplayDock_*.mp4", SearchOption.TopDirectoryOnly).OrderByDescending(x => x.CreationTimeUtc).Select(f =>
        {
            var cached = Metadata.Get(f);
            string legacy = f.FullName + ".json";
            if (File.Exists(legacy))
            {
                try
                {
                    var meta = JsonSerializer.Deserialize<ClipInfo>(File.ReadAllText(legacy));
                    if (meta != null && double.IsFinite(meta.Seconds) && meta.Seconds >= 0)
                    {
                        var imported = cached ?? meta with { Path = f.FullName, Bytes = f.Length };
                        Metadata.Put(imported); // Delete old sidecar only AFTER durable import.
                        File.Delete(legacy); return imported;
                    }
                }
                catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException) { }
            }
            if (cached != null) return cached;
            return new ClipInfo(f.FullName, f.CreationTime, 0, f.Length, "");
        }).ToList();
    }
    public static void CheckSpace(string folder, long expectedBytes, int limitGiB)
    {
        Directory.CreateDirectory(folder);
        long used = new DirectoryInfo(folder).EnumerateFiles("ReplayDock_*.mp4").Sum(x => x.Length);
        if (used + expectedBytes > limitGiB * 1024L * 1024 * 1024) throw new IOException("录像库达到空间上限。请先转存录像或在设置里提高上限。已保存的录像不会被自动删除。");
        var root = Path.GetPathRoot(Path.GetFullPath(folder));
        if (root != null && new DriveInfo(root).AvailableFreeSpace < expectedBytes + 256L * 1024 * 1024) throw new IOException("磁盘可用空间不足。请更换保存位置，至少预留片段大小加 256 MB。");
    }
    public async Task<ClipInfo> SaveAsync(ReplaySnapshot shot, Preferences p, CancellationToken token = default)
    {
        CheckSpace(p.OutputFolder, shot.Samples.Sum(x => (long)x.Data.Length) + 1048576, p.LibraryLimitGiB);
        var now = DateTime.Now; var name = "ReplayDock_" + now.ToString("yyyyMMdd_HHmmss_fff") + "_" + Guid.NewGuid().ToString("N")[..4] + ".mp4";
        var path = Path.Combine(p.OutputFolder, name); await Mp4Exporter.SaveAsync(shot, path, token);
        var clip = new ClipInfo(path, now, shot.Duration, new FileInfo(path).Length, p.Quality);
        // A metadata failure must not turn a successfully saved video into a failed-save report.
        try { Metadata.Put(clip); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return clip;
    }
    public void Forget(ClipInfo clip, string thumbnailPath)
    {
        if (File.Exists(clip.Path)) throw new InvalidOperationException("视频仍在磁盘上，不能清除它的资料。");
        Metadata.Remove(clip.Path);
        // Only remove the exact app-cache thumbnail supplied by our own fingerprint.
        var root = Path.GetFullPath(Path.Combine(Metadata.CacheDirectory, "thumbnails")) + Path.DirectorySeparatorChar;
        if (Path.GetFullPath(thumbnailPath).StartsWith(root, StringComparison.OrdinalIgnoreCase))
            try { File.Delete(thumbnailPath); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        try { File.Delete(clip.Path + ".json"); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
