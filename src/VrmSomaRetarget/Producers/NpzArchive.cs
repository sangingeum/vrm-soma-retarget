using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using VrmSomaRetarget.Canonical;

namespace VrmSomaRetarget.Producers;

/// <summary>
/// One array read from a NumPy <c>.npy</c> entry of an <c>.npz</c> archive: its name, dtype
/// string, shape and little-endian data. Converters return copies as <see cref="float"/>,
/// <see cref="int"/> or <see cref="bool"/> arrays.
/// </summary>
public sealed class NpyArray
{
    /// <summary>Largest number of elements one entry may hold (a guard against a zip bomb).</summary>
    public const int MaxElements = 16 * 1024 * 1024;

    private readonly byte[] _data;
    private readonly int _elementSize;

    internal NpyArray(string name, string dtype, int[] shape, byte[] data, int elementSize)
    {
        Name = name;
        Dtype = dtype;
        Shape = shape;
        _data = data;
        _elementSize = elementSize;
    }

    /// <summary>Entry name without the <c>.npy</c> suffix.</summary>
    public string Name { get; }

    /// <summary>The NumPy dtype string, e.g. <c>&lt;f4</c> (little-endian float32) or <c>|b1</c> (bool).</summary>
    public string Dtype { get; }

    /// <summary>Array shape, outermost dimension first.</summary>
    public int[] Shape { get; }

    /// <summary>Number of elements (the product of <see cref="Shape"/>).</summary>
    public int Length => _elementSize == 0 ? 0 : _data.Length / _elementSize;

    /// <summary>Whether the array is little-endian 32-bit float.</summary>
    public bool IsFloat32 => Dtype is "<f4" or "f4";

    /// <summary>Whether the array is little-endian 32-bit signed integer.</summary>
    public bool IsInt32 => Dtype is "<i4" or "i4";

    /// <summary>Whether the array is a NumPy bool (<c>|b1</c>).</summary>
    public bool IsBool => Dtype is "|b1" or "b1";

    /// <summary>Returns the elements as <see cref="float"/> values (float32, float64, int32, int64, bool or uint8 input).</summary>
    public float[] AsFloat32()
    {
        var values = new float[Length];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = ReadFloat(i);
        }

        return values;
    }

    /// <summary>Returns the elements as <see cref="int"/> values (int32, int64, float or bool input, truncated toward zero).</summary>
    public int[] AsInt32()
    {
        var values = new int[Length];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = ReadInt(i);
        }

        return values;
    }

    /// <summary>Returns the elements as <see cref="bool"/> values (bool input; numeric input is true when non-zero).</summary>
    public bool[] AsBool()
    {
        var values = new bool[Length];
        for (var i = 0; i < values.Length; i++)
        {
            values[i] = IsBool ? _data[i] != 0 : ReadFloat(i) != 0f;
        }

        return values;
    }

    private float ReadFloat(int index)
    {
        var span = _data.AsSpan(index * _elementSize, _elementSize);
        return Dtype switch
        {
            "<f4" or "f4" => BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span)),
            "<f8" or "f8" => (float)BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(span)),
            "<i4" or "i4" => BinaryPrimitives.ReadInt32LittleEndian(span),
            "<i8" or "i8" => BinaryPrimitives.ReadInt64LittleEndian(span),
            "|b1" or "b1" => _data[index] != 0 ? 1f : 0f,
            "|u1" or "u1" => _data[index],
            _ => throw new InvalidOperationException($"The array {Name} has dtype {Dtype}, which has no float conversion."),
        };
    }

    private int ReadInt(int index)
    {
        var span = _data.AsSpan(index * _elementSize, _elementSize);
        return Dtype switch
        {
            "<i4" or "i4" => BinaryPrimitives.ReadInt32LittleEndian(span),
            "<i8" or "i8" => (int)BinaryPrimitives.ReadInt64LittleEndian(span),
            "<f4" or "f4" => (int)BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(span)),
            "<f8" or "f8" => (int)BitConverter.Int64BitsToDouble(BinaryPrimitives.ReadInt64LittleEndian(span)),
            "|b1" or "b1" => _data[index] != 0 ? 1 : 0,
            "|u1" or "u1" => _data[index],
            _ => throw new InvalidOperationException($"The array {Name} has dtype {Dtype}, which has no integer conversion."),
        };
    }
}

/// <summary>
/// A read-only view of a NumPy <c>.npz</c> archive (a zip of <c>.npy</c> entries). Reading is
/// total: a malformed archive or entry is reported as an error <see cref="Diagnostic"/> and never
/// throws. Only little-endian, C-ordered numeric arrays and booleans are supported.
/// </summary>
public sealed class NpzArchive
{
    private const int MaxEntryBytes = 64 * 1024 * 1024;
    private static readonly byte[] Magic = { 0x93, (byte)'N', (byte)'U', (byte)'M', (byte)'P', (byte)'Y' };

    private readonly Dictionary<string, NpyArray> _arrays;
    private readonly List<Diagnostic> _diagnostics;

    private NpzArchive(Dictionary<string, NpyArray> arrays, List<Diagnostic> diagnostics, string? name)
    {
        _arrays = arrays;
        _diagnostics = diagnostics;
        Name = name;
    }

    /// <summary>Optional name of the archive (a file name or a label), used in diagnostic messages.</summary>
    public string? Name { get; }

    /// <summary>True when the zip container and every <c>.npy</c> entry parsed without an error.</summary>
    public bool IsValid => _diagnostics.All(d => d.Severity != DiagnosticSeverity.Error) && _arrays.Count > 0;

    /// <summary>Diagnostics raised while reading the archive.</summary>
    public IReadOnlyList<Diagnostic> Diagnostics => _diagnostics;

    /// <summary>The array names in archive order (without the <c>.npy</c> suffix).</summary>
    public IReadOnlyList<string> Names { get; private set; } = Array.Empty<string>();

    /// <summary>Reads the archive from a file on disk.</summary>
    public static NpzArchive ReadFile(string path)
    {
        Guard.NotNull(path);
        return Read(File.ReadAllBytes(path), Path.GetFileName(path));
    }

    /// <summary>Reads the archive from its bytes. A malformed archive yields an invalid result with an error diagnostic.</summary>
    public static NpzArchive Read(byte[] npzBytes, string? name = null)
    {
        Guard.NotNull(npzBytes);
        var arrays = new Dictionary<string, NpyArray>(StringComparer.Ordinal);
        var diagnostics = new List<Diagnostic>();
        var archive = new NpzArchive(arrays, diagnostics, name);
        var subject = name is null ? "The archive" : $"The archive {name}";

        try
        {
            using var stream = new MemoryStream(npzBytes, writable: false);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false);
            var ordered = new List<string>();
            foreach (var entry in zip.Entries)
            {
                if (!entry.Name.EndsWith(".npy", StringComparison.Ordinal))
                {
                    continue;
                }

                var arrayName = entry.Name[..^4];
                if (entry.Length > MaxEntryBytes)
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.NpzUnreadableArray,
                        DiagnosticSeverity.Error,
                        $"{subject}: the entry {arrayName} is {entry.Length} bytes, larger than the {MaxEntryBytes} byte limit."));
                    continue;
                }

                using var entryStream = entry.Open();
                using var buffer = new MemoryStream();
                entryStream.CopyTo(buffer);
                if (!TryParseNpy(arrayName, buffer.ToArray(), out var array, out var error))
                {
                    diagnostics.Add(new Diagnostic(
                        DiagnosticCodes.NpzUnreadableArray,
                        DiagnosticSeverity.Error,
                        $"{subject}: the entry {arrayName} is not a readable .npy array: {error}."));
                    continue;
                }

                ordered.Add(arrayName);
                arrays[arrayName] = array!;
            }

            archive.Names = ordered;
            if (ordered.Count == 0 && diagnostics.All(d => d.Severity != DiagnosticSeverity.Error))
            {
                diagnostics.Add(new Diagnostic(
                    DiagnosticCodes.NpzInvalidArchive,
                    DiagnosticSeverity.Error,
                    $"{subject} holds no .npy arrays."));
            }
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or NotSupportedException or ArgumentException)
        {
            arrays.Clear();
            archive.Names = Array.Empty<string>();
            diagnostics.Add(new Diagnostic(
                DiagnosticCodes.NpzInvalidArchive,
                DiagnosticSeverity.Error,
                $"{subject} is not a readable .npz archive: {exception.Message}"));
        }

        return archive;
    }

    /// <summary>Looks up one array by name (without the <c>.npy</c> suffix).</summary>
    public bool TryGet(string name, out NpyArray array)
    {
        Guard.NotNull(name);
        if (_arrays.TryGetValue(name, out var found))
        {
            array = found;
            return true;
        }

        array = null!;
        return false;
    }

    private static bool TryParseNpy(string name, byte[] bytes, out NpyArray? array, out string error)
    {
        array = null;
        error = string.Empty;
        if (bytes.Length < 10 || !bytes.AsSpan(0, Magic.Length).SequenceEqual(Magic))
        {
            error = "missing the 0x93NUMPY magic";
            return false;
        }

        var major = bytes[6];
        int headerLength;
        int headerStart;
        if (major == 1)
        {
            headerLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(8, 2));
            headerStart = 10;
        }
        else if (major is 2 or 3)
        {
            if (bytes.Length < 12)
            {
                error = "truncated header length";
                return false;
            }

            headerLength = (int)BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(8, 4));
            headerStart = 12;
        }
        else
        {
            error = $"unsupported .npy version {major}.{bytes[7]}";
            return false;
        }

        if (headerLength < 0 || headerStart + headerLength > bytes.Length)
        {
            error = "header length past the end of the entry";
            return false;
        }

        var header = Encoding.UTF8.GetString(bytes, headerStart, headerLength);
        if (!TryReadHeaderValue(header, "descr", out var descr)
            || !TryReadHeaderValue(header, "fortran_order", out var fortran)
            || !TryReadHeaderValue(header, "shape", out var shapeText))
        {
            error = "header dictionary without descr, fortran_order or shape";
            return false;
        }

        if (!string.Equals(fortran, "False", StringComparison.OrdinalIgnoreCase))
        {
            error = "Fortran-ordered arrays are not supported";
            return false;
        }

        if (descr.StartsWith('>'))
        {
            error = $"big-endian dtype {descr} is not supported";
            return false;
        }

        var elementSize = descr switch
        {
            "<f4" or "f4" => 4,
            "<f8" or "f8" => 8,
            "<i4" or "i4" => 4,
            "<i8" or "i8" => 8,
            "|b1" or "b1" or "|u1" or "u1" => 1,
            _ => 0,
        };
        if (elementSize == 0)
        {
            error = $"unsupported dtype {descr}";
            return false;
        }

        if (!TryParseShape(shapeText, out var shape))
        {
            error = $"unreadable shape {shapeText}";
            return false;
        }

        long count = 1;
        foreach (var dimension in shape)
        {
            if (dimension < 0)
            {
                error = "negative shape dimension";
                return false;
            }

            count *= dimension;
            if (count > NpyArray.MaxElements)
            {
                error = $"more than {NpyArray.MaxElements} elements";
                return false;
            }
        }

        var dataStart = headerStart + headerLength;
        var dataLength = checked((int)(count * elementSize));
        if (dataLength < 0 || dataStart + dataLength > bytes.Length)
        {
            error = "data shorter than the shape requires";
            return false;
        }

        var data = new byte[dataLength];
        Array.Copy(bytes, dataStart, data, 0, dataLength);
        array = new NpyArray(name, descr, shape, data, elementSize);
        return true;
    }

    private static bool TryReadHeaderValue(string header, string key, out string value)
    {
        value = string.Empty;
        var marker = $"'{key}':";
        var index = header.IndexOf(marker, StringComparison.Ordinal);
        if (index < 0)
        {
            return false;
        }

        var rest = header[(index + marker.Length)..].TrimStart();
        if (rest.Length == 0)
        {
            return false;
        }

        if (rest[0] == '\'' || rest[0] == '"')
        {
            var quote = rest[0];
            var end = rest.IndexOf(quote, 1);
            if (end < 0)
            {
                return false;
            }

            value = rest[1..end];
            return true;
        }

        if (rest[0] == '(')
        {
            var end = rest.IndexOf(')');
            if (end < 0)
            {
                return false;
            }

            value = rest[..(end + 1)];
            return true;
        }

        var comma = rest.IndexOfAny(new[] { ',', '}' });
        value = (comma < 0 ? rest : rest[..comma]).Trim();
        return value.Length > 0;
    }

    private static bool TryParseShape(string text, out int[] shape)
    {
        shape = Array.Empty<int>();
        var trimmed = text.Trim();
        if (trimmed.Length < 2 || trimmed[0] != '(' || trimmed[^1] != ')')
        {
            return false;
        }

        var inner = trimmed[1..^1].Trim();
        if (inner.Length == 0)
        {
            return true;
        }

        var rawParts = inner.Split(new[] { ',' });
        var parts = new List<string>(rawParts.Length);
        foreach (var rawPart in rawParts)
        {
            var trimmedPart = rawPart.Trim();
            if (trimmedPart.Length > 0)
            {
                parts.Add(trimmedPart);
            }
        }

        var dimensions = new int[parts.Count];
        for (var i = 0; i < parts.Count; i++)
        {
            if (!int.TryParse(parts[i], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out dimensions[i]) || dimensions[i] < 0)
            {
                return false;
            }
        }

        shape = dimensions;
        return true;
    }
}
