using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// Builds small <c>.npz</c> archives in memory for tests: little-endian <c>.npy</c> v1.0 entries
/// for float32, int32 and bool arrays in C order, zipped the way <c>np.savez</c> writes them.
/// </summary>
internal sealed class NpzBuilder
{
    private readonly List<(string Name, byte[] Entry)> _entries = new();

    public NpzBuilder AddFloat32(string name, float[] values, params int[] shape)
    {
        var data = new byte[values.Length * 4];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(i * 4, 4), values[i]);
        }

        return Add(name, "<f4", shape, data);
    }

    public NpzBuilder AddInt32(string name, int[] values, params int[] shape)
    {
        var data = new byte[values.Length * 4];
        for (var i = 0; i < values.Length; i++)
        {
            BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(i * 4, 4), values[i]);
        }

        return Add(name, "<i4", shape, data);
    }

    public NpzBuilder AddBool(string name, bool[] values, params int[] shape)
    {
        var data = new byte[values.Length];
        for (var i = 0; i < values.Length; i++)
        {
            data[i] = values[i] ? (byte)1 : (byte)0;
        }

        return Add(name, "|b1", shape, data);
    }

    public byte[] Build()
    {
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, entry) in _entries)
            {
                var zipEntry = zip.CreateEntry(name + ".npy", CompressionLevel.Optimal);
                using var output = zipEntry.Open();
                output.Write(entry, 0, entry.Length);
            }
        }

        return stream.ToArray();
    }

    /// <summary>Adds an entry whose <c>.npy</c> bytes are written verbatim (to test malformed entries).</summary>
    public NpzBuilder AddRaw(string name, byte[] entry)
    {
        _entries.Add((name, entry));
        return this;
    }

    private NpzBuilder Add(string name, string descr, int[] shape, byte[] data)
    {
        _entries.Add((name, NpyEntry(descr, shape, data)));
        return this;
    }

    private static byte[] NpyEntry(string descr, int[] shape, byte[] data)
    {
        var shapeText = shape.Length switch
        {
            0 => "()",
            1 => $"({shape[0]},)",
            _ => "(" + string.Join(", ", shape) + ")",
        };
        var header = Encoding.ASCII.GetBytes($"{{'descr': '{descr}', 'fortran_order': False, 'shape': {shapeText}, }}");
        var preamble = 10;
        var unpadded = preamble + header.Length + 1; // header and a trailing newline
        var padding = (64 - (unpadded % 64)) % 64;
        var entry = new byte[preamble + header.Length + padding + 1 + data.Length];
        entry[0] = 0x93;
        entry[1] = (byte)'N';
        entry[2] = (byte)'U';
        entry[3] = (byte)'M';
        entry[4] = (byte)'P';
        entry[5] = (byte)'Y';
        entry[6] = 1;
        entry[7] = 0;
        BinaryPrimitives.WriteUInt16LittleEndian(entry.AsSpan(8, 2), (ushort)(header.Length + padding + 1));
        Array.Copy(header, 0, entry, preamble, header.Length);
        entry[preamble + header.Length + padding] = (byte)'\n';
        Array.Copy(data, 0, entry, preamble + header.Length + padding + 1, data.Length);
        return entry;
    }
}
