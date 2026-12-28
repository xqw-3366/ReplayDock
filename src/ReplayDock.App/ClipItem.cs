using System.ComponentModel;
using System.Windows.Media;
using ReplayDock.Core;

namespace ReplayDock;

public sealed class ClipItem(ClipInfo info, string thumbnailPath) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    public ClipInfo Info { get; private set; } = info;
    public string ThumbnailPath { get; } = thumbnailPath;
    public string Path => Info.Path;
    public string Title => Info.Title;
    public string Detail => Info.Detail;
    public string FileName => Info.FileName;
    public long Bytes => Info.Bytes;
    public ImageSource? Thumbnail { get; private set; }
    public string PreviewHint { get; private set; } = "正在读取预览";
    public bool PreviewLoaded { get; private set; }
    public void CompletePreview(ImageSource? image, double seconds)
    {
        Thumbnail = image; PreviewHint = image == null ? "预览暂不可用" : ""; PreviewLoaded = true;
        if (Info.Seconds <= 0 && seconds > 0) Info = Info with { Seconds = seconds };
        PropertyChanged?.Invoke(this, new(null));
    }
}
