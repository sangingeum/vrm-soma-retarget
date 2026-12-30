using System.Buffers.Binary;
using System.Text.Json;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// The GLB container: a 12-byte header (<c>glTF</c>, version 2, total length), a JSON chunk and
/// an optional BIN chunk. Reading and writing are done here so the rest of the adapter only
/// sees the parsed JSON and the binary buffer.
/// </summary>
internal sealed class GlbFile
{
    public const uint Magic = 0x46546C67;     // "glTF" little-endian
    public const uint ChunkJson = 0x4E4F534A; // "JSON" little-endian
    public const uint ChunkBin = 0x004E4942;  // "BIN\0" little-endian

    private GlbFile(byte[] jsonBytes, byte[] bin)
    {
        JsonBytes = jsonBytes;
        Bin = bin;
    }

    /// <summary>The JSON chunk, with chunk padding trimmed.</summary>
    public byte[] JsonBytes { get; }

    /// <summary>The BIN chunk, or an empty array when the file has none.</summary>
    public byte[] Bin { get; }

    /// <summary>Parses the GLB container. Returns false with a reason when the bytes are not a GLB.</summary>
    public static bool TryRead(byte[] bytes, out GlbFile? file, out string? error)
    {
        file = null;
        error = null;
        if (bytes.Length < 20)
        {
            error = "the file is shorter than a GLB header and one chunk";
            return false;
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(0)) != Magic)
        {
            error = "the magic bytes are not 'glTF'";
            return false;
        }

        var version = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(4));
        if (version != 2)
        {
            error = $"unsupported GLB version {version}";
            return false;
        }

        var declaredLength = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8));
        if (declaredLength < 20 || declaredLength > (uint)bytes.Length)
        {
            error = $"the declared length ({declaredLength}) does not match the file size ({bytes.Length})";
            return false;
        }

        byte[]? json = null;
        byte[]? bin = null;
        var total = (int)declaredLength;
        var offset = 12;
        while (offset + 8 <= total)
        {
            var chunkLength = (long)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset));
            var chunkType = BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(offset + 4));
            offset += 8;
            if (chunkLength < 0 || offset + chunkLength > total)
            {
                error = "a chunk length exceeds the file size";
                return false;
            }

            var data = bytes.AsSpan(offset, (int)chunkLength);
            if (chunkType == ChunkJson && json is null)
            {
                json = TrimPadding(data).ToArray();
            }
            else if (chunkType == ChunkBin && bin is null)
            {
                bin = data.ToArray();
            }

            offset = (offset + (int)chunkLength + 3) & ~3;
        }

        if (json is null)
        {
            error = "the GLB has no JSON chunk";
            return false;
        }

        file = new GlbFile(json, bin ?? Array.Empty<byte>());
        return true;
    }
    private static readonly System.Text.UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    /// <summary>
    /// Validates the JSON chunk as strict UTF-8 and parses it into a <see cref="JsonDocument"/>.
    /// Throws <see cref="System.Text.DecoderFallbackException"/> on invalid UTF-8 bytes and
    /// <see cref="JsonException"/> on malformed JSON.
    /// </summary>
    public JsonDocument ParseJson()
    {
        _ = StrictUtf8.GetCharCount(JsonBytes);
        return JsonDocument.Parse(JsonBytes);
    }
    /// <summary>Writes a GLB container from a JSON payload and a binary payload.</summary>
    public static byte[] Write(byte[] json, byte[] bin)
    {
        var jsonPadded = Pad(json, (byte)' ');
        var binPadded = Pad(bin, 0);
        var total = 12 + 8 + jsonPadded.Length + (binPadded.Length > 0 ? 8 + binPadded.Length : 0);
        var result = new byte[total];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0), Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8), (uint)total);
        var offset = 12;
        WriteChunk(result, ref offset, ChunkJson, jsonPadded);
        if (binPadded.Length > 0)
        {
            WriteChunk(result, ref offset, ChunkBin, binPadded);
        }

        return result;
    }

    private static void WriteChunk(byte[] target, ref int offset, uint type, byte[] data)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(offset), (uint)data.Length);
        BinaryPrimitives.WriteUInt32LittleEndian(target.AsSpan(offset + 4), type);
        data.CopyTo(target, offset + 8);
        offset += 8 + data.Length;
    }

    private static ReadOnlySpan<byte> TrimPadding(ReadOnlySpan<byte> data)
    {
        var end = data.Length;
        while (end > 0 && (data[end - 1] == 0 || data[end - 1] == (byte)' '))
        {
            end--;
        }

        return data[..end];
    }

    private static byte[] Pad(byte[] data, byte pad)
    {
        var remainder = data.Length % 4;
        if (remainder == 0)
        {
            return data;
        }

        var padded = new byte[data.Length + (4 - remainder)];
        data.CopyTo(padded, 0);
        for (var i = data.Length; i < padded.Length; i++)
        {
            padded[i] = pad;
        }

        return padded;
    }
}
