using ReplayDock.Core;
using static ReplayDock.Core.Mp4;

int passed = ColorMetadataTests.Run() + await Regression.RunAsync();
void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); passed++; }
Check(Atoms(Box("test", Words(1, 2)))[0].Size == 16, "box round trip");
try { Atoms(new byte[] { 0, 0, 0, 7, 116, 101, 115, 116 }); Check(false, "reject invalid atom"); } catch (InvalidDataException) { Check(true, "reject invalid atom"); }
using (var empty = new ReplayBuffer(60, 1024 * 1024)) { try { empty.Snapshot(30); Check(false, "empty snapshot"); } catch (InvalidOperationException) { Check(true, "empty snapshot"); } }
if (args.Length > 0)
{
    byte[] input = File.ReadAllBytes(args[0]);
    using var ring = new ReplayBuffer(4, 16 * 1024 * 1024);
    for (int p = 0; p < input.Length; p += 127) ring.Write(input, p, Math.Min(127, input.Length - p));
    Check(ring.Stats.Seconds > 0 && ring.Stats.Seconds <= 4.1, "time bounded ring");
    Check(ring.Stats.VideoFrames < ring.Stats.TotalVideoFrames, "old frames evicted");
    var shot = ring.Snapshot(2);
    var videoTrack = shot.Samples.GroupBy(x => x.Track).OrderBy(x => x.Key).First();
    Check(videoTrack.First().Key, "export starts at key frame");
    Check(shot.Duration > 0 && shot.Duration <= 2.001, "export excludes earlier video");
    string output = args.Length > 1 ? args[1] : Path.Combine(Path.GetTempPath(), "replaydock-test.mp4");
    await Mp4Exporter.SaveAsync(shot, output);
    var saved = File.ReadAllBytes(output);
    Check(Atoms(saved).Select(x => x.Type).SequenceEqual(new[] { "ftyp", "moov", "mdat" }), "ordinary fast-start MP4");
    ring.Clear(); Check(ring.Stats.Bytes == 0 && ring.Stats.VideoFrames == 0, "session clear");
    using var tiny = new ReplayBuffer(60, 128 * 1024); tiny.Write(input, 0, input.Length);
    Check(tiny.Stats.Bytes <= 128 * 1024, "memory ceiling");
}
Console.WriteLine($"{passed} checks passed");
