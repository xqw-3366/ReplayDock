using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ReplayDock.Core;

public sealed record ClipMetadata(ClipInfo Clip, long LastWriteTicks);

/// <summary>Rebuildable local index. Paths are never taken as deletion targets.</summary>
public sealed class ClipMetadataStore
{
    private readonly object sync = new();
    private readonly string index;
    private Dictionary<string, ClipMetadata> entries = new(StringComparer.OrdinalIgnoreCase);
    public string CacheDirectory { get; }
    public ClipMetadataStore(string dataDirectory)
    {
        CacheDirectory = Path.Combine(dataDirectory, "library"); index = Path.Combine(CacheDirectory, "index.json");
        try { if (File.Exists(index)) entries = new(JsonSerializer.Deserialize<Dictionary<string, ClipMetadata>>(File.ReadAllText(index)) ?? [], StringComparer.OrdinalIgnoreCase); }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException or ArgumentException)
        {
            // Keep a damaged index for diagnosis, then rebuild from videos.
            try { if (File.Exists(index)) File.Copy(index, index + ".damaged-" + DateTime.UtcNow.Ticks, false); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }
    private static string Key(string path) => Path.GetFullPath(path).ToUpperInvariant();
    public ClipInfo? Get(FileInfo file)
    {
        lock (sync)
            return entries.TryGetValue(Key(file.FullName), out var entry) && entry?.Clip != null && double.IsFinite(entry.Clip.Seconds) && entry.Clip.Seconds >= 0 && entry.Clip.Bytes == file.Length && entry.LastWriteTicks == file.LastWriteTimeUtc.Ticks
                ? entry.Clip with { Path = file.FullName } : null;
    }
    public void Put(ClipInfo clip)
    {
        var file = new FileInfo(clip.Path);
        var entry = new ClipMetadata(clip with { Path = file.FullName, Bytes = file.Length }, file.LastWriteTimeUtc.Ticks);
        lock (sync)
        {
            var next = new Dictionary<string, ClipMetadata>(entries, StringComparer.OrdinalIgnoreCase) { [Key(file.FullName)] = entry };
            Commit(next); entries = next;
        }
    }
    public void Remove(string path)
    {
        lock (sync) { var next = new Dictionary<string, ClipMetadata>(entries, StringComparer.OrdinalIgnoreCase); next.Remove(Key(path)); Commit(next); entries = next; }
    }
    private void Commit(Dictionary<string, ClipMetadata> next)
    {
        Directory.CreateDirectory(CacheDirectory); string tmp = index + ".tmp";
        try { File.WriteAllText(tmp, JsonSerializer.Serialize(next, Preferences.JsonOptions)); File.Move(tmp, index, true); }
        finally { try { File.Delete(tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    }
    public static string Fingerprint(FileInfo file) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
        Key(file.FullName) + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks))).ToLowerInvariant();
    public string ThumbnailPath(FileInfo file) => Path.Combine(CacheDirectory, "thumbnails", Fingerprint(file) + ".jpg");
}
