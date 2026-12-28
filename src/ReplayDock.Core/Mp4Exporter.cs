using static ReplayDock.Core.Mp4;

namespace ReplayDock.Core;

/// <summary>Remuxes encoded samples into a normal fast-start MP4. No video re-encoding.</summary>
public static class Mp4Exporter
{
    public static async Task SaveAsync(ReplaySnapshot snapshot, string path, CancellationToken token = default)
    {
        var groups = snapshot.Samples.GroupBy(x => x.Track).OrderBy(x => x.Key).ToDictionary(g => g.Key, g => g.ToArray());
        var offsets = groups.ToDictionary(x => x.Key, x => new uint[x.Value.Length]);
        var header = Movie(snapshot, groups, offsets); long at = snapshot.FileType.Length + header.Length + 8L;
        foreach (var (id, samples) in groups) for (int i = 0; i < samples.Length; i++) { offsets[id][i] = checked((uint)at); at += samples[i].Data.Length; }
        if (at > uint.MaxValue) throw new InvalidOperationException("单个片段超过 4 GiB。请降低码率或缩短回放。");
        header = Movie(snapshot, groups, offsets);
        string partial = path + "." + Guid.NewGuid().ToString("N") + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        try
        {
            await using (var f = new FileStream(partial, FileMode.CreateNew, FileAccess.Write, FileShare.None, 65536, true))
            {
                await f.WriteAsync(snapshot.FileType, token); await f.WriteAsync(header, token);
                var mdat = Box("mdat"); Put32(mdat, 0, checked((uint)(at - snapshot.FileType.Length - header.Length))); await f.WriteAsync(mdat, token);
                foreach (var a in groups.Values) foreach (var s in a) await f.WriteAsync(s.Data, token);
                await f.FlushAsync(token); f.Flush(true);
            }
            File.Move(partial, path, false);
        }
        catch { try { File.Delete(partial); } catch (IOException) { } throw; }
    }
    private static byte[] Movie(ReplaySnapshot s, Dictionary<uint, ReplaySample[]> groups, Dictionary<uint, uint[]> offsets)
    {
        var b = s.Movie; var children = Atoms(b, 8); var mv = children.Single(x => x.Type == "mvhd");
        uint scale = U32(b, mv.Payload + (b[mv.Payload] == 1 ? 20 : 12));
        byte[] Modify(Atom a, uint? track = null)
        {
            if (a.Type == "trak")
            {
                var tk = Atoms(b, a.Payload, a.End).Single(x => x.Type == "tkhd"); uint id = U32(b, tk.Payload + (b[tk.Payload] == 1 ? 20 : 12));
                if (!groups.ContainsKey(id)) return [];
                return Box("trak", Atoms(b, a.Payload, a.End).Where(x => x.Type != "edts").Select(x => Modify(x, id)).Append(Edit(s, id, groups[id], scale)).ToArray());
            }
            if (a.Type is "mdia" or "minf") return Box(a.Type, Atoms(b, a.Payload, a.End).Select(x => Modify(x, track)).ToArray());
            if (a.Type == "stbl")
            {
                var samples = groups[track!.Value]; var stsd = SdrColorMetadata.Apply(Slice(b, Atoms(b, a.Payload, a.End).Single(x => x.Type == "stsd")));
                var tables = new List<byte[]> { stsd, Table("stts", Runs(samples.Select(x => x.Duration))), Table("stsc", [new uint[] { 1, 1, 1 }]), Box("stsz", Words(0, 0, (uint)samples.Length), Words(samples.Select(x => (uint)x.Data.Length).ToArray())), Table("stco", offsets[track.Value].Select(x => new uint[] { x })) };
                var keys = samples.Select((x, i) => (x, i)).Where(x => x.x.Key).Select(x => new uint[] { (uint)x.i + 1 });
                // Audio samples are all sync; stss is unnecessary for that track.
                if (samples.Any(x => !x.Key)) tables.Add(Table("stss", keys));
                if (samples.Any(x => x.Composition != 0)) { var ctts = Table("ctts", Runs(samples.Select(x => unchecked((uint)x.Composition)))); ctts[8] = 1; tables.Add(ctts); }
                return Box("stbl", tables.ToArray());
            }
            var copy = Slice(b, a);
            if (a.Type is "mvhd" or "tkhd" or "mdhd")
            {
                bool v1 = copy[8] == 1; int p; ulong duration;
                if (a.Type == "tkhd") { p = v1 ? 36 : 28; duration = (ulong)Math.Ceiling(s.Duration * scale); }
                else { p = v1 ? 32 : 24; duration = a.Type == "mvhd" ? (ulong)Math.Ceiling(s.Duration * scale) : (ulong)groups[track!.Value].Sum(x => (long)x.Duration); }
                if (v1) Put64(copy, p, duration); else Put32(copy, p, checked((uint)duration));
            }
            return copy;
        }
        return Box("moov", children.Where(x => x.Type != "mvex").Select(x => Modify(x)).ToArray());
    }
    private static byte[] Edit(ReplaySnapshot s, uint id, ReplaySample[] samples, uint movieScale)
    {
        double delay = Math.Max(0, samples[0].DecodeTime / (double)s.Scales[id] - s.StartSeconds);
        uint empty = (uint)Math.Round(delay * movieScale);
        uint duration = checked((uint)Math.Round(samples.Sum(x => (long)x.Duration) / (double)s.Scales[id] * movieScale));
        var rows = new List<uint[]>(); if (empty > 0) rows.Add([empty, uint.MaxValue, 0x10000]); rows.Add([duration, 0, 0x10000]);
        return Box("edts", Table("elst", rows));
    }
    private static IEnumerable<uint[]> Runs(IEnumerable<uint> values)
    {
        uint? last = null; uint count = 0; foreach (uint v in values) { if (last.HasValue && v != last) { yield return [count, last.Value]; count = 0; } last = v; count++; }
        if (last.HasValue) yield return [count, last.Value];
    }
}
