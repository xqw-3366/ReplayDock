using System.Buffers.Binary;
using ReplayDock.Core;
using static ReplayDock.Core.Mp4;

static class ColorMetadataTests
{
    public static int Run()
    {
        int passed = 0;
        void Check(bool ok, string name) { if (!ok) throw new Exception(name); Console.WriteLine("PASS " + name); passed++; }
        byte[] config = Convert.FromHexString("0164001fffe1001a6764001fac2b402802dd8088000003000800000301e06d04423501000468ce3c30");
        var visualHeader = new byte[78];
        BinaryPrimitives.WriteUInt16BigEndian(visualHeader.AsSpan(24, 2), 1280);
        BinaryPrimitives.WriteUInt16BigEndian(visualHeader.AsSpan(26, 2), 720);
        byte[] Description(byte[] avcc, params byte[][] extras) => Box("stsd", Words(0, 1), Box("avc1", new[] { visualHeader, Box("avcC", avcc) }.Concat(extras).ToArray()));
        var source = Description(config, Box("btrt", Words(0, 3000000, 3000000)));
        var original = source.ToArray(); var patched = SdrColorMetadata.Apply(source);
        var entry = Atoms(patched, 16).Single(); var children = Atoms(patched, entry.Payload + 78, entry.End);
        var colr = children.Single(x => x.Type == "colr");
        Check(patched.Length == source.Length + 19 && patched.Length == U32(patched, 0), "SDR color box and lengths");
        Check(patched.AsSpan(colr.Payload, 11).SequenceEqual(new byte[] { 0x6e, 0x63, 0x6c, 0x78, 0, 1, 0, 1, 0, 1, 0 }), "BT709 limited nclx values");
        Check(Slice(patched, children.Single(x => x.Type == "avcC")).SequenceEqual(Box("avcC", config)), "encoded parameter sets unchanged");
        Check(Slice(patched, children.Single(x => x.Type == "btrt")).SequenceEqual(Box("btrt", Words(0, 3000000, 3000000))), "unrelated sample metadata preserved");
        Check(source.SequenceEqual(original), "metadata input never mutated");
        Check(SdrColorMetadata.Apply(patched).SequenceEqual(patched), "color patch idempotent");
        foreach (byte[] explicitColor in new[] { Box("colr", [0x72,0x49,0x43,0x43,1,2,3]), Box("colr", [0x6e,0x63,0x6c,0x78,0,9,0,16,0,9,0x80]) })
        {
            var present = Description(config, explicitColor);
            Check(SdrColorMetadata.Apply(present).SequenceEqual(present), "existing ICC/HDR metadata retained");
        }
        var audio = Box("stsd", Words(0, 1), Box("mp4a", new byte[28]));
        Check(SdrColorMetadata.Apply(audio).SequenceEqual(audio), "audio sample entry unchanged");
        foreach (byte[] bad in new[] { new byte[7], Description([1,2,3]), Description(config[..10]), Box("stsd", Words(0, 2), Box("avc1", new byte[78])) })
            Check(SdrColorMetadata.Apply(bad).SequenceEqual(bad), "unknown or truncated metadata retained");
        var explicitVui = Description(ConfigWithSignal(true));
        Check(SdrColorMetadata.Apply(explicitVui).SequenceEqual(explicitVui), "explicit H264 full-range VUI takes precedence");
        var noSignal = Description(ConfigWithSignal(false));
        Check(SdrColorMetadata.Apply(noSignal).Length == noSignal.Length + 19, "baseline SPS without signal supported");
        BinaryPrimitives.WriteUInt16BigEndian(visualHeader.AsSpan(24, 2), 640);
        BinaryPrimitives.WriteUInt16BigEndian(visualHeader.AsSpan(26, 2), 480);
        var sd = Description(config);
        Check(SdrColorMetadata.Apply(sd).SequenceEqual(sd), "unverified SD color interpretation never relabeled");
        return passed;
    }

    private static byte[] ConfigWithSignal(bool signal)
    {
        // Baseline SPS: frame/POC sizes, ref frames, dimensions, frame/crop flags.
        var bits = new List<int>();
        void Write(int n, int count) { for (int i = count - 1; i >= 0; i--) bits.Add((n >> i) & 1); }
        void Ue(int n) { int v = n + 1, count = 0; for (int a = v; a > 1; a >>= 1) count++; Write(0, count); Write(v, count + 1); }
        Write(66,8); Write(0,8); Write(30,8); Ue(0); Ue(0); Ue(0); Ue(0); Ue(1); Write(0,1); Ue(39); Ue(29); Write(1,1); Write(1,1); Write(0,1);
        Write(1,1); Write(0,1); Write(0,1); Write(signal ? 1 : 0,1);
        if (signal) { Write(5,3); Write(1,1); Write(0,1); }
        Write(0,6); Write(1,1); while (bits.Count % 8 != 0) bits.Add(0);
        var sps = new byte[1 + bits.Count / 8]; sps[0] = 0x67;
        for (int i = 0; i < bits.Count; i++) sps[1 + i / 8] |= (byte)(bits[i] << (7 - i % 8));
        var result = new byte[6 + 2 + sps.Length + 1 + 2 + 4];
        new byte[] { 1,66,0,30,0xff,0xe1 }.CopyTo(result,0);
        BinaryPrimitives.WriteUInt16BigEndian(result.AsSpan(6,2), (ushort)sps.Length); sps.CopyTo(result,8);
        int p = 8 + sps.Length; result[p++] = 1; result[p++] = 0; result[p++] = 4;
        Convert.FromHexString("68ee3cb0").CopyTo(result,p); return result;
    }
}
