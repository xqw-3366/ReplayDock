using ReplayDock.Core;
using static ReplayDock.Core.Mp4;
using System.Text;

// Structural fixture, not a real codec bitstream. Decoder tests use real captures.
static class Synthetic
{
    public static byte[] Movie(int frames = 240)
    {
        var ftyp = Box("ftyp", Encoding.ASCII.GetBytes("isom"), Words(0), Encoding.ASCII.GetBytes("isommp42"));
        var moov = Box("moov", Box("mvhd", Words(0, 0, 0, 1000, 0, 0, 0, 0)),
            Box("trak", Box("tkhd", Words(7, 0, 0, 1, 0, 0, 0, 0, 0)),
                Box("mdia", Box("mdhd", Words(0, 0, 0, 30000, 0, 0)), Box("hdlr", Words(0, 0), Encoding.ASCII.GetBytes("vide"), Words(0, 0, 0)),
                    Box("minf", Box("stbl", Box("stsd", Words(0, 0)))))),
            Box("mvex", Box("trex", Words(0, 1, 1, 1000, 4096, 0))));
        using var stream = new MemoryStream(); stream.Write(ftyp); stream.Write(moov);
        for (int start = 0; start < frames; start += 10)
        {
            int count = Math.Min(10, frames - start);
            byte[] Fragment(uint offset) => Box("moof", Box("mfhd", Words(0, (uint)(start / 10 + 1))),
                Box("traf", Box("tfhd", Words(0x20018, 1, 1000, 4096)), Box("tfdt", Words(0, (uint)(start * 1000))),
                    Box("trun", Words(0x401, (uint)count, offset), Words(Enumerable.Range(start, count).Select(i => i % 30 == 0 ? 0u : 0x10000u).ToArray()))));
            var fragment = Fragment(0); stream.Write(Fragment((uint)fragment.Length + 8)); stream.Write(Box("mdat", new byte[count * 4096]));
        }
        return stream.ToArray();
    }
}
