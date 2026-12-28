using ReplayDock.Core;
using static ReplayDock.Core.Mp4;

static class Regression
{
    public static async Task<int> RunAsync()
    {
        int passed = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); passed++; }
        var temp = Path.Combine(Path.GetTempPath(), "ReplayDock.Tests." + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(temp);
        try
        {
            byte[] fixture = Synthetic.Movie();
            foreach (int chunk in new[] { 1, 7, 127, 8192 })
            {
                using var partial = new ReplayBuffer(4, 16 * 1048576);
                for (int p = 0; p < fixture.Length; p += chunk) partial.Write(fixture, p, Math.Min(chunk, fixture.Length - p));
                Check(partial.Failure == null && partial.Stats.TotalVideoFrames == 240, "split stream chunk " + chunk);
            }
            using var ring = new ReplayBuffer(4, 16 * 1048576); ring.Write(fixture, 0, fixture.Length);
            Check(ring.Stats.Seconds > 0 && ring.Stats.Seconds <= 4.001, "synthetic time bounded ring");
            Check(ring.Stats.VideoFrames < ring.Stats.TotalVideoFrames, "synthetic old frames evicted");
            var shot = ring.Snapshot(2);
            Check(shot.Samples.First().Key, "synthetic key frame start");
            Check(shot.Duration > 0 && shot.Duration <= 2.001 && shot.StartSeconds >= 6, "known timeline snapshot interval");
            Check(shot.Samples.All(x => x.DecodeTime / (double)shot.Scales[x.Track] >= shot.StartSeconds && x.Duration > 0), "positive durations inside interval");
            var output = Path.Combine(temp, "export.mp4"); await Mp4Exporter.SaveAsync(shot, output); var saved = File.ReadAllBytes(output);
            Check(Atoms(saved).Select(x => x.Type).SequenceEqual(new[] { "ftyp", "moov", "mdat" }), "synthetic fast-start layout");
            var moov = Atoms(saved).Single(x => x.Type == "moov"); var parts = Atoms(saved, moov.Payload, moov.End); var mv = parts.Single(x => x.Type == "mvhd");
            uint scale = U32(saved, mv.Payload + 12);
            Check(Math.Abs(U32(saved, mv.Payload + 16) / (double)scale - shot.Duration) < .002, "mvhd duration offset");
            var tr = parts.Single(x => x.Type == "trak"); var tp = Atoms(saved, tr.Payload, tr.End); var tk = tp.Single(x => x.Type == "tkhd");
            Check(U32(saved, tk.Payload + 12) == 1, "track ID preserved");
            Check(Math.Abs(U32(saved, tk.Payload + 20) / (double)scale - shot.Duration) < .002, "tkhd duration offset");
            var md = tp.Single(x => x.Type == "mdia"); var mh = Atoms(saved, md.Payload, md.End).Single(x => x.Type == "mdhd");
            Check(U32(saved, mh.Payload + 16) == shot.Samples.Sum(x => (long)x.Duration), "mdhd duration offset");
            try { await Mp4Exporter.SaveAsync(shot, output); throw new Exception("overwrite expected to fail"); } catch (IOException) { Check(File.ReadAllBytes(output).SequenceEqual(saved), "existing file never overwritten"); }
            using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
            try { await Mp4Exporter.SaveAsync(shot, output + ".cancel", cancelled.Token); throw new Exception("cancel expected"); } catch (OperationCanceledException) { Check(!File.Exists(output + ".cancel") && !Directory.EnumerateFiles(temp, "*.partial").Any(), "cancel cleans partial file"); }
            long len = ring.Length; ring.Seek(0, SeekOrigin.Begin); ring.Write(new byte[64], 0, 64); ring.Seek(0, SeekOrigin.End);
            Check(ring.Length == len && ring.Stats.TotalVideoFrames == 240 && ring.Failure == null, "MF final header rewrite is safe");
            ring.Clear(); Check(ring.Stats.Bytes == 0 && ring.Stats.VideoFrames == 0, "synthetic session clear");
            using var tiny = new ReplayBuffer(60, 128 * 1024); tiny.Write(fixture, 0, fixture.Length); Check(tiny.Stats.Bytes <= 128 * 1024, "synthetic encoded memory ceiling");
            using (var invalid = new ReplayBuffer(60, 1048576)) { invalid.Write(new byte[] { 0, 0, 0, 7, 0, 0, 0, 0 }, 0, 8); Check(invalid.Failure != null, "malformed native stream recorded without callback exception"); }
            var prefs = new Preferences { BufferSeconds = 30, SaveSeconds = 300, Quality = "bad", MemoryMiB = -1, HotkeyKey = 0, OutputFolder = "relative" }; prefs.Validate();
            Check(prefs.SaveSeconds == 30 && prefs.MemoryMiB == 256 && prefs.Quality == "1080p30" && Path.IsPathFullyQualified(prefs.OutputFolder), "settings validation");
            var store = new PreferencesStore(Path.Combine(temp, "settings")); store.Save(prefs); Check(store.Load().SaveSeconds == 30 && !File.Exists(Path.Combine(store.DirectoryPath, "settings.json.tmp")), "atomic settings round trip");
            File.WriteAllText(Path.Combine(store.DirectoryPath, "settings.json"), "broken"); store.Load(); Check(store.LoadWarning != null && File.ReadAllText(Path.Combine(store.DirectoryPath, "settings.json")) == "broken", "corrupt settings retained");
            string lib = Path.Combine(temp, "library"); Directory.CreateDirectory(lib); File.WriteAllText(Path.Combine(lib, "other.mp4"), "x"); File.WriteAllText(Path.Combine(lib, "ReplayDock_test.mp4"), "x");
            var library = new ClipLibrary(Path.Combine(temp, "central"));
            Check(library.Read(lib).Count == 1, "library only lists own prefix");
            try { ClipLibrary.CheckSpace(lib, 1, 0); throw new Exception("quota expected"); } catch (IOException) { Check(true, "quota blocks new save"); }
            Check(Directory.GetFiles(lib).Length == 2, "quota never deletes files");
            var defaults = new Preferences();
            Check(defaults.BufferSeconds == 180 && defaults.SaveSeconds == 180 && defaults.HotkeyModifiers == 3 && defaults.HotkeyKey == 0x58 && defaults.SystemAudio && defaults.MicrophoneEnabled && defaults.MicrophoneVolume == 100 && defaults.MicrophoneNoiseSuppression, "new defaults: 180s, Ctrl Alt X, dual audio, 100 percent and basic gate");
            defaults.MicrophoneVolume = 900; defaults.Validate(); Check(defaults.MicrophoneVolume == 200, "mic gain upper clamp");
            defaults.MicrophoneVolume = -1; defaults.Validate(); Check(defaults.MicrophoneVolume == 0, "mic gain lower clamp");
            foreach (var gesture in new[] { (3, 0x58), (6, 0x4b), (1, 0x70), (10, 0x25), (2, 0xba) })
                Check(HotkeyGesture.IsValid(gesture.Item1, gesture.Item2), "custom gesture allowed " + HotkeyGesture.Format(gesture.Item1, gesture.Item2));
            foreach (var gesture in new[] { (0, 0x58), (4, 0x58), (16, 0x58), (3, 0x11), (3, 0) })
                Check(!HotkeyGesture.IsValid(gesture.Item1, gesture.Item2), "unsafe gesture rejected " + gesture);
            var gate = new MicrophoneNoiseGate();
            for (int i = 0; i < 120; i++) gate.Update(.001, .01);
            Check(gate.Gain is > .124 and < .13, "quiet microphone attenuated about 18dB");
            Check(gate.Update(.04, .01) == 1, "speech peak opens gate immediately");
            for (int i = 0; i < 20; i++) gate.Update(.001, .01);
            Check(gate.Gain == 1, "short gaps preserve voice");
            var beforeBad = gate.Gain; gate.Update(double.NaN, .01); gate.Update(.1, -1);
            Check(gate.Gain == beforeBad, "invalid gate input ignored");
            var clipPath = Path.Combine(lib, "ReplayDock_test.mp4");
            var oldClip = new ClipInfo("untrusted-outside.mp4", DateTime.Now, 12, 900, "720p30");
            File.WriteAllText(clipPath + ".json", System.Text.Json.JsonSerializer.Serialize(oldClip));
            var imported = library.Read(lib).Single();
            Check(imported.Path == clipPath && imported.Bytes == 1 && imported.Seconds == 12 && !File.Exists(clipPath + ".json"), "legacy sidecar imports actual path and removes only after index commit");
            Check(new ClipLibrary(Path.Combine(temp, "central")).Read(lib).Single().Seconds == 12, "central metadata survives restart");
            string thumb = library.Metadata.ThumbnailPath(new FileInfo(clipPath));
            Check(thumb.StartsWith(library.Metadata.CacheDirectory) && !Directory.EnumerateFiles(lib, "*.json").Any(), "metadata and thumbnail paths stay out of recordings folder");
            File.WriteAllText(clipPath + ".json", System.Text.Json.JsonSerializer.Serialize(oldClip));
            using (var held = new FileStream(Path.Combine(library.Metadata.CacheDirectory, "index.json"), FileMode.Open, FileAccess.Read, FileShare.None))
                Check(library.Read(lib).Count == 1 && File.Exists(clipPath + ".json"), "failed central commit retains legacy sidecar");
            library.Read(lib);
            try { library.Forget(imported, thumb); throw new Exception("forget should reject existing video"); } catch (InvalidOperationException) { Check(File.Exists(clipPath), "metadata removal never deletes a live video"); }
            File.WriteAllText(clipPath, "changed");
            Check(library.Metadata.Get(new FileInfo(clipPath)) == null && thumb != library.Metadata.ThumbnailPath(new FileInfo(clipPath)), "changed file invalidates metadata and preview fingerprint");
            File.Delete(clipPath); library.Forget(imported, thumb);
            Check(library.Read(lib).Count == 0, "forget clears missing clip without touching unrelated MP4");
            var savedClip = await library.SaveAsync(shot, new Preferences { OutputFolder = lib });
            Check(File.Exists(savedClip.Path) && !File.Exists(savedClip.Path + ".json") && new ClipLibrary(Path.Combine(temp, "central")).Read(lib).Single().Seconds > 0, "real exporter saves MP4 plus centralized metadata only");
            var oldSettings = new Preferences { BufferSeconds = 60, SaveSeconds = 30, MicrophoneEnabled = false, HotkeyKey = 114 };
            store.Save(oldSettings); var kept = store.Load();
            Check(kept.BufferSeconds == 60 && kept.SaveSeconds == 30 && !kept.MicrophoneEnabled && kept.HotkeyKey == 114, "existing user choices remain intact");
            return passed;
        }
        finally { Directory.Delete(temp, true); }
    }
}
