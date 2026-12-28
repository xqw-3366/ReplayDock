using static ReplayDock.Core.Mp4;

namespace ReplayDock.Core;

public sealed record ReplaySample(uint Track, ulong DecodeTime, uint Duration, int Composition, bool Key, byte[] Data);
public sealed record ReplaySnapshot(byte[] Movie, byte[] FileType, IReadOnlyList<ReplaySample> Samples, double Duration, double StartSeconds, IReadOnlyDictionary<uint, uint> Scales);
public sealed record BufferStats(double Seconds, long Bytes, int VideoFrames, long TotalVideoFrames);

/// <summary>Consumes a sequential fragmented MP4 stream; keeps encoded samples in bounded memory.</summary>
public sealed class ReplayBuffer : Stream
{
    private sealed class Track(uint id, uint scale, bool video)
    {
        public uint Id = id, Scale = scale, DefaultDuration, DefaultSize, DefaultFlags;
        public bool Video = video; public ulong Next;
        public readonly Queue<ReplaySample> Samples = new();
    }
    private sealed record SampleSpec(uint Track, ulong Time, uint Duration, int Composition, bool Key, long Offset, uint Size);
    private readonly object gate = new();
    private readonly Dictionary<uint, Track> tracks = new();
    private readonly List<SampleSpec> specs = [];
    private readonly MemoryStream pending = new();
    private byte[]? movie, fileType;
    private long position, length, parsed, bytes, totalFrames;
    private int cursor;
    private bool closed;
    private readonly double seconds;
    private readonly long limit;
    public string? Failure { get; private set; }
    public ReplayBuffer(double seconds, long limit)
    { if (seconds <= 0 || limit < 1024) throw new ArgumentOutOfRangeException(); this.seconds = seconds; this.limit = limit; }
    public BufferStats Stats
    {
        get { lock (gate) { var v = tracks.Values.FirstOrDefault(x => x.Video); return new(v is { Samples.Count: > 0 } ? (v.Samples.Last().DecodeTime + v.Samples.Last().Duration - v.Samples.Peek().DecodeTime) / (double)v.Scale : 0, bytes, v?.Samples.Count ?? 0, totalFrames); } }
    }
    public override void Write(byte[] buffer, int offset, int count)
    {
        lock (gate)
        {
            if (closed) return;
            // MF seeks back to patch the completed file header on Stop. This is a
            // live sample sink, not a file: acknowledge those overwrites without
            // feeding old header bytes to the append-only fragment parser.
            int overwritten = (int)Math.Min(count, Math.Max(0, length - position));
            offset += overwritten; count -= overwritten; position += overwritten;
            if (count == 0) return;
            position += count; length = Math.Max(length, position);
            if (Failure != null) return;
            try
            {
                if (pending.Length - cursor + count > 64L * 1024 * 1024) throw new InvalidDataException("Single fragment exceeds 64 MiB.");
                pending.Position = pending.Length; pending.Write(buffer, offset, count);
                var raw = pending.GetBuffer();
                while (pending.Length - cursor >= 8)
                {
                    ulong n = U32(raw, cursor); int header = 8;
                    if (n == 1) { if (pending.Length - cursor < 16) break; n = U64(raw, cursor + 8); header = 16; }
                    if (n < (ulong)header || n > 64L * 1024 * 1024) throw new InvalidDataException("Unsupported MP4 fragment size.");
                    if ((ulong)(pending.Length - cursor) < n) break;
                    var box = raw.AsSpan(cursor, (int)n).ToArray();
                    Consume(box, parsed); cursor += (int)n; parsed += (int)n;
                }
                if (cursor > 0)
                {
                    int left = (int)pending.Length - cursor; Buffer.BlockCopy(raw, cursor, raw, 0, left); pending.SetLength(left); cursor = 0;
                }
            }
            // Exceptions must never escape a native IStream callback. The UI
            // observes Failure, stops recording and reports the error.
            catch (Exception e) when (e is InvalidDataException or ArgumentException or OverflowException or InvalidOperationException or KeyNotFoundException or IndexOutOfRangeException) { Failure = e.Message; }
        }
    }
    private void Consume(byte[] b, long origin)
    {
        var a = Atoms(b)[0];
        switch (a.Type)
        {
            case "ftyp": fileType = b; break;
            case "moov": movie = b; ReadMovie(b); break;
            case "moof": ReadFragment(b, origin); break;
            case "mdat":
                if (specs.Count == 0) throw new InvalidDataException("Media arrived without a fragment.");
                foreach (var s in specs)
                {
                    long at = s.Offset - origin;
                    if (at < a.Header || s.Size > b.Length || at > b.Length - s.Size) throw new InvalidDataException("Sample points outside media data.");
                    var t = tracks[s.Track];
                    t.Samples.Enqueue(new(s.Track, s.Time, s.Duration, s.Composition, s.Key, b.AsSpan((int)at, (int)s.Size).ToArray()));
                    bytes += s.Size; if (t.Video) totalFrames++;
                }
                specs.Clear(); Trim(); break;
        }
    }
    private void ReadMovie(byte[] b)
    {
        foreach (var a in Atoms(b, 8))
        {
            if (a.Type == "trak")
            {
                var tk = Atoms(b, a.Payload, a.End); var h = tk.Single(x => x.Type == "tkhd"); var md = tk.Single(x => x.Type == "mdia");
                uint id = U32(b, h.Payload + (b[h.Payload] == 1 ? 20 : 12));
                var media = Atoms(b, md.Payload, md.End); var mh = media.Single(x => x.Type == "mdhd"); var hd = media.Single(x => x.Type == "hdlr");
                uint scale = U32(b, mh.Payload + (b[mh.Payload] == 1 ? 20 : 12));
                if (scale == 0) throw new InvalidDataException("Zero track timescale.");
                tracks[id] = new(id, scale, System.Text.Encoding.ASCII.GetString(b, hd.Payload + 8, 4) == "vide");
            }
        }
        foreach (var mvex in Atoms(b, 8).Where(x => x.Type == "mvex"))
            foreach (var a in Atoms(b, mvex.Payload, mvex.End).Where(x => x.Type == "trex"))
            { var t = tracks[U32(b, a.Payload + 4)]; t.DefaultDuration = U32(b, a.Payload + 12); t.DefaultSize = U32(b, a.Payload + 16); t.DefaultFlags = U32(b, a.Payload + 20); }
    }
    private void ReadFragment(byte[] b, long origin)
    {
        if (specs.Count > 0) throw new InvalidDataException("Missing mdat.");
        foreach (var traf in Atoms(b, 8).Where(x => x.Type == "traf"))
        {
            var list = Atoms(b, traf.Payload, traf.End); var th = list.Single(x => x.Type == "tfhd");
            uint flags = U32(b, th.Payload) & 0xffffff; var t = tracks[U32(b, th.Payload + 4)]; int p = th.Payload + 8;
            long baseAt = origin;
            if ((flags & 1) != 0) { baseAt = checked((long)U64(b, p)); p += 8; }
            if ((flags & 2) != 0) p += 4;
            uint dur = t.DefaultDuration, size = t.DefaultSize, sampleFlags = t.DefaultFlags;
            if ((flags & 8) != 0) { dur = U32(b, p); p += 4; }
            if ((flags & 16) != 0) { size = U32(b, p); p += 4; }
            if ((flags & 32) != 0) sampleFlags = U32(b, p);
            var tfdt = list.FirstOrDefault(x => x.Type == "tfdt");
            if (tfdt.Size > 0) t.Next = b[tfdt.Payload] == 1 ? U64(b, tfdt.Payload + 4) : U32(b, tfdt.Payload + 4);
            long dataAt = baseAt;
            foreach (var run in list.Where(x => x.Type == "trun"))
            {
                uint rf = U32(b, run.Payload) & 0xffffff, count = U32(b, run.Payload + 4); p = run.Payload + 8;
                if (count > 100000) throw new InvalidDataException("Invalid sample count.");
                if ((rf & 1) != 0) { dataAt = baseAt + unchecked((int)U32(b, p)); p += 4; }
                uint first = sampleFlags; if ((rf & 4) != 0) { first = U32(b, p); p += 4; }
                for (int i = 0; i < count; i++)
                {
                    uint d = dur, sz = size, fl = i == 0 ? first : sampleFlags; int cts = 0;
                    if ((rf & 256) != 0) { d = U32(b, p); p += 4; }
                    if ((rf & 512) != 0) { sz = U32(b, p); p += 4; }
                    if ((rf & 1024) != 0) { fl = U32(b, p); p += 4; }
                    if ((rf & 2048) != 0) { cts = checked((int)(b[run.Payload] == 1 ? unchecked((int)U32(b, p)) : (long)U32(b, p))); p += 4; }
                    if (p > run.End || sz == 0 || sz > 64 * 1024 * 1024 || d == 0) throw new InvalidDataException("Invalid encoded sample.");
                    specs.Add(new(t.Id, t.Next, d, cts, (fl & 0x10000) == 0, dataAt, sz));
                    dataAt += sz; t.Next += d;
                }
            }
        }
    }
    private void Drop(Track t) { bytes -= t.Samples.Dequeue().Data.Length; }
    private void Trim()
    {
        var v = tracks.Values.FirstOrDefault(x => x.Video); if (v is null || v.Samples.Count == 0) return;
        double end = (v.Samples.Last().DecodeTime + v.Samples.Last().Duration) / (double)v.Scale;
        foreach (var t in tracks.Values) while (t.Samples.Count > 0 && t.Samples.Peek().DecodeTime / (double)t.Scale < end - seconds) Drop(t);
        while (v.Samples.Count > 0 && !v.Samples.Peek().Key) Drop(v);
        while (bytes > limit)
        {
            var t = tracks.Values.Where(x => x.Samples.Count > 0).MinBy(x => x.Samples.Peek().DecodeTime / (double)x.Scale);
            if (t is null) break; Drop(t);
        }
        while (v.Samples.Count > 0 && !v.Samples.Peek().Key) Drop(v);
        if (v.Samples.Count > 0)
        { double start = v.Samples.Peek().DecodeTime / (double)v.Scale; foreach (var t in tracks.Values.Where(x => !x.Video)) while (t.Samples.Count > 0 && t.Samples.Peek().DecodeTime / (double)t.Scale < start) Drop(t); }
    }
    public ReplaySnapshot Snapshot(double tailSeconds)
    {
        lock (gate)
        {
            if (Failure is not null) throw new InvalidOperationException(Failure);
            var v = tracks.Values.SingleOrDefault(x => x.Video);
            if (movie is null || fileType is null || v is null || v.Samples.Count == 0) throw new InvalidOperationException("缓存尚未就绪，请等待几秒。");
            var video = v.Samples.ToArray(); double end = (video[^1].DecodeTime + video[^1].Duration) / (double)v.Scale;
            var first = video.FirstOrDefault(x => x.Key && x.DecodeTime / (double)v.Scale >= end - tailSeconds);
            if (first is null) throw new InvalidOperationException("正在等待可独立播放的关键帧，请稍后保存。");
            double start = first.DecodeTime / (double)v.Scale;
            var samples = tracks.Values.SelectMany(t => t.Samples.Where(x => x.DecodeTime / (double)t.Scale >= start && (x.DecodeTime + x.Duration) / (double)t.Scale <= end + .000001)).ToArray();
            return new(movie, fileType, samples, end - start, start, tracks.ToDictionary(x => x.Key, x => x.Value.Scale));
        }
    }
    public void Clear() { lock (gate) { foreach (var t in tracks.Values) t.Samples.Clear(); bytes = 0; } }
    public override bool CanRead => false; public override bool CanSeek => true; public override bool CanWrite => !closed;
    public override long Length { get { lock (gate) return length; } }
    public override long Position { get { lock (gate) return position; } set { lock (gate) { if (value < 0) throw new ArgumentOutOfRangeException(nameof(value)); position = value; } } }
    public override long Seek(long offset, SeekOrigin origin) { lock (gate) { long p = origin switch { SeekOrigin.Begin => offset, SeekOrigin.Current => position + offset, SeekOrigin.End => length + offset, _ => -1 }; Position = p; return p; } }
    public override void Flush() { }
    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();
    public override void SetLength(long value) { if (value != position) throw new NotSupportedException(); }
    protected override void Dispose(bool disposing) { lock (gate) { closed = true; Clear(); pending.Dispose(); } base.Dispose(disposing); }
}
