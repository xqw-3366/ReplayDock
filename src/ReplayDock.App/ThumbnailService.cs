using System.IO;
using System.Windows.Media.Imaging;
using Windows.Storage;
using Windows.Storage.FileProperties;
using Windows.Storage.Streams;

namespace ReplayDock;

/// <summary>Windows video thumbnails. No bundled decoder, uploads or video edits.</summary>
public sealed class ThumbnailService
{
    private readonly SemaphoreSlim slots = new(2, 2);
    public async Task<(BitmapSource? Image, double Seconds)> LoadAsync(ClipItem item, CancellationToken token)
    {
        await slots.WaitAsync(token);
        try
        {
            token.ThrowIfCancellationRequested();
            byte[]? bytes = null; double seconds = item.Info.Seconds;
            if (File.Exists(item.ThumbnailPath))
            {
                try { bytes = await File.ReadAllBytesAsync(item.ThumbnailPath, token); return (Decode(bytes), seconds); }
                catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException) { }
            }
            var file = await StorageFile.GetFileFromPathAsync(item.Path).AsTask(token);
            if (seconds <= 0) seconds = (await file.Properties.GetVideoPropertiesAsync().AsTask(token)).Duration.TotalSeconds;
            using var thumbnail = await file.GetThumbnailAsync(ThumbnailMode.VideosView, 320, ThumbnailOptions.UseCurrentScale).AsTask(token);
            if (thumbnail == null || thumbnail.Type != ThumbnailType.Image || thumbnail.Size == 0 || thumbnail.Size > 8 * 1024 * 1024) return (null, seconds);
            using (var reader = new DataReader(thumbnail))
            {
                uint count = (uint)thumbnail.Size;
                uint loaded = await reader.LoadAsync(count).AsTask(token);
                bytes = new byte[loaded]; reader.ReadBytes(bytes);
            }
            token.ThrowIfCancellationRequested();
            var image = Decode(bytes);
            try
            {
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(item.ThumbnailPath)!);
                using var memory = new MemoryStream();
                var encoder = new JpegBitmapEncoder { QualityLevel = 85 }; encoder.Frames.Add(BitmapFrame.Create(image)); encoder.Save(memory);
                string tmp = item.ThumbnailPath + ".tmp-" + Guid.NewGuid().ToString("N");
                try { await File.WriteAllBytesAsync(tmp, memory.ToArray(), token); token.ThrowIfCancellationRequested(); File.Move(tmp, item.ThumbnailPath, true); }
                finally { if (File.Exists(tmp)) File.Delete(tmp); }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { App.Log(e); }
            return (image, seconds);
        }
        finally { slots.Release(); }
    }
    private static BitmapImage Decode(byte[] bytes)
    {
        using var stream = new MemoryStream(bytes);
        var image = new BitmapImage(); image.BeginInit(); image.CacheOption = BitmapCacheOption.OnLoad; image.DecodePixelWidth = 320; image.StreamSource = stream; image.EndInit(); image.Freeze(); return image;
    }
}
