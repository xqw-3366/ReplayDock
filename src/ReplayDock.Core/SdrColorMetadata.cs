using System.Buffers.Binary;
using static ReplayDock.Core.Mp4;

namespace ReplayDock.Core;

/// <summary>Labels this recorder's SDR NV12 output; never changes encoded samples.
/// Preserves explicit metadata. Does not tone-map HDR or support arbitrary MP4s.</summary>
public static class SdrColorMetadata
{
    public static byte[] Apply(byte[] stsd)
    {
        try
        {
            var roots = Atoms(stsd);
            if (roots.Count != 1) return stsd;
            var root = roots[0];
            if (root.Type != "stsd" || root.Payload + 8 > root.End) return stsd;
            var entries = Atoms(stsd, root.Payload + 8, root.End);
            if (U32(stsd, root.Payload + 4) != entries.Count) return stsd;
            bool changed = false;
            var output = new List<byte[]> { stsd.AsSpan(root.Payload, 8).ToArray() };
            foreach (var entry in entries)
            {
                var bytes = Slice(stsd, entry);
                if (entry.Type == "avc1" && entry.Size >= entry.Header + 78 && IsSupportedHd(stsd, entry.Payload))
                {
                    var children = Atoms(stsd, entry.Payload + 78, entry.End);
                    var configs = children.Where(x => x.Type == "avcC").ToArray();
                    if (!children.Any(x => x.Type == "colr") && configs.Length == 1 && HasNoColorSignal(stsd.AsSpan(configs[0].Payload, configs[0].Size - configs[0].Header)))
                    {
                        // nclx: BT.709 primaries, transfer, matrix; limited/video range.
                        byte[] colr = Box("colr", [0x6e, 0x63, 0x6c, 0x78, 0, 1, 0, 1, 0, 1, 0]);
                        bytes = Box("avc1", stsd.AsSpan(entry.Payload, entry.Size - entry.Header).ToArray(), colr);
                        changed = true;
                    }
                }
                output.Add(bytes);
            }
            return changed ? Box("stsd", output.ToArray()) : stsd;
        }
        catch (Exception e) when (e is InvalidDataException or ArgumentOutOfRangeException or OverflowException)
        { return stsd; } // Unknown metadata is preserved, never guessed.
    }

    private static bool IsSupportedHd(byte[] data, int payload)
    {
        int width = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(payload + 24, 2));
        int height = BinaryPrimitives.ReadUInt16BigEndian(data.AsSpan(payload + 26, 2));
        // Only the recorder's HD presets were verified. SD converters can use BT.601.
        return (width == 1280 && height == 720) || (width == 1920 && height == 1080);
    }
    private static bool HasNoColorSignal(ReadOnlySpan<byte> avcc)
    {
        if (avcc.Length < 7 || avcc[0] != 1) return false;
        int count = avcc[5] & 31, at = 6;
        if (count == 0) return false;
        for (int i = 0; i < count; i++)
        {
            if (at + 2 > avcc.Length) return false;
            int size = BinaryPrimitives.ReadUInt16BigEndian(avcc.Slice(at, 2)); at += 2;
            if (size == 0 || size > avcc.Length - at || !SpsHasNoColorSignal(avcc.Slice(at, size))) return false;
            at += size;
        }
        if (at >= avcc.Length) return false;
        int ppsCount = avcc[at++];
        if (ppsCount == 0) return false;
        for (int i = 0; i < ppsCount; i++)
        {
            if (at + 2 > avcc.Length) return false;
            int size = BinaryPrimitives.ReadUInt16BigEndian(avcc.Slice(at, 2)); at += 2;
            if (size == 0 || size > avcc.Length - at || (avcc[at] & 31) != 8) return false;
            at += size;
        }
        return true;
    }

    private static bool SpsHasNoColorSignal(ReadOnlySpan<byte> nal)
    {
        if (nal.Length < 4 || nal.Length > 65535 || (nal[0] & 0x9f) != 7) return false;
        var rbsp = new List<byte>(nal.Length); int zeros = 0;
        for (int i = 1; i < nal.Length; i++)
        {
            byte b = nal[i];
            if (zeros == 2 && b == 3)
            {
                if (i + 1 >= nal.Length || nal[i + 1] > 3) return false;
                zeros = 0; continue;
            }
            rbsp.Add(b); zeros = b == 0 ? zeros + 1 : 0;
        }
        var bits = new Bits(rbsp.ToArray());
        int profile = bits.Read(8); bits.Read(16); bits.Ue(31);
        if (profile is 100 or 110 or 122 or 244 or 44 or 83 or 86 or 118 or 128 or 138 or 139 or 134 or 135)
        {
            int chroma = bits.Ue(3); if (chroma == 3) bits.Read(1);
            bits.Ue(6); bits.Ue(6); bits.Read(1);
            if (bits.Read(1) != 0)
                for (int i = 0; i < (chroma == 3 ? 12 : 8); i++)
                    if (bits.Read(1) != 0)
                    {
                        int last = 8, next = 8;
                        for (int j = 0; j < (i < 6 ? 16 : 64); j++)
                        {
                            if (next != 0) { int code = bits.Ue(65535); int delta = (code & 1) != 0 ? (code + 1) / 2 : -code / 2; next = (last + delta % 256 + 256) % 256; }
                            last = next == 0 ? last : next;
                        }
                    }
        }
        else if (profile is not (66 or 77 or 88)) return false;
        bits.Ue(12); int poc = bits.Ue(2);
        if (poc == 0) bits.Ue(12);
        else if (poc == 1)
        {
            bits.Read(1); bits.Ue(); bits.Ue(); int cycles = bits.Ue(255);
            for (int i = 0; i < cycles; i++) bits.Ue();
        }
        bits.Ue(65535); bits.Read(1); bits.Ue(65535); bits.Ue(65535);
        if (bits.Read(1) == 0) bits.Read(1);
        bits.Read(1);
        if (bits.Read(1) != 0) for (int i = 0; i < 4; i++) bits.Ue(65535);
        if (bits.Read(1) == 0) return true;
        if (bits.Read(1) != 0 && bits.Read(8) == 255) bits.Read(32);
        if (bits.Read(1) != 0) bits.Read(1);
        return bits.Read(1) == 0; // Any video signal declaration takes precedence.
    }

    private sealed class Bits(byte[] bytes)
    {
        private int position;
        public int Read(int count)
        {
            if (count < 0 || count > 32 || count > bytes.Length * 8 - position) throw new InvalidDataException();
            uint n = 0;
            for (int i = 0; i < count; i++, position++) n = (n << 1) | (uint)((bytes[position / 8] >> (7 - position % 8)) & 1);
            return unchecked((int)n);
        }
        public int Ue(int maximum = int.MaxValue)
        {
            int zeros = 0;
            while (Read(1) == 0) if (++zeros > 30) throw new InvalidDataException();
            long n = (1L << zeros) - 1 + (uint)Read(zeros);
            if (n > maximum) throw new InvalidDataException();
            return (int)n;
        }
    }
}
