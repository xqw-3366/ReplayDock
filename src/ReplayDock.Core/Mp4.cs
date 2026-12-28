using System.Buffers.Binary;
using System.Text;

namespace ReplayDock.Core;

/// <summary>Small, bounded ISO BMFF reader/writer for Media Foundation H.264/AAC output.</summary>
public static class Mp4
{
    public readonly record struct Atom(string Type, int Offset, int Size, int Header)
    { public int Payload => Offset + Header; public int End => Offset + Size; }
    public static uint U32(byte[] b, int p) => BinaryPrimitives.ReadUInt32BigEndian(b.AsSpan(p, 4));
    public static ulong U64(byte[] b, int p) => BinaryPrimitives.ReadUInt64BigEndian(b.AsSpan(p, 8));
    public static void Put32(byte[] b, int p, uint v) => BinaryPrimitives.WriteUInt32BigEndian(b.AsSpan(p, 4), v);
    public static void Put64(byte[] b, int p, ulong v) => BinaryPrimitives.WriteUInt64BigEndian(b.AsSpan(p, 8), v);
    public static List<Atom> Atoms(byte[] b, int from = 0, int? to = null)
    {
        var end = to ?? b.Length; var result = new List<Atom>();
        while (from < end)
        {
            if (end - from < 8) throw new InvalidDataException("Incomplete MP4 box header.");
            ulong n = U32(b, from); int header = 8;
            if (n == 1) { if (end - from < 16) throw new InvalidDataException(); n = U64(b, from + 8); header = 16; }
            if (n == 0) n = (ulong)(end - from);
            if (n < (ulong)header || n > (ulong)(end - from)) throw new InvalidDataException("Invalid MP4 box length.");
            result.Add(new(Encoding.ASCII.GetString(b, from + 4, 4), from, checked((int)n), header));
            from += checked((int)n);
        }
        return result;
    }
    public static byte[] Slice(byte[] b, Atom a) => b.AsSpan(a.Offset, a.Size).ToArray();
    public static byte[] Box(string type, params byte[][] data)
    {
        var b = new byte[checked(8 + data.Sum(x => x.Length))]; Put32(b, 0, (uint)b.Length);
        Encoding.ASCII.GetBytes(type).CopyTo(b, 4); int at = 8;
        foreach (var part in data) { part.CopyTo(b, at); at += part.Length; }
        return b;
    }
    public static byte[] Words(params uint[] words)
    { var b = new byte[words.Length * 4]; for (int i = 0; i < words.Length; i++) Put32(b, i * 4, words[i]); return b; }
    public static byte[] Table(string type, IEnumerable<uint[]> rows)
    { var a = rows.ToArray(); return Box(type, Words(0, (uint)a.Length), Words(a.SelectMany(x => x).ToArray())); }
}
