using System.Buffers.Binary;
using System.Text.Json;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// Reads float accessors out of a glTF binary buffer. Only tightly packed or strided
/// <c>FLOAT</c> (componentType 5126) accessors are supported, which is what animation sampler
/// inputs and outputs use; sparse accessors and other component types are reported as errors.
/// Malformed values are reported as errors and never throw.
/// </summary>
internal static class GltfAccessors
{
    public static float[]? ReadFloats(JsonElement root, byte[] bin, int accessorIndex, int components, out string? error)
    {
        error = null;
        if (root.ValueKind != JsonValueKind.Object
            || !root.TryGetProperty("accessors", out var accessors) || accessors.ValueKind != JsonValueKind.Array
            || accessorIndex < 0 || accessorIndex >= accessors.GetArrayLength())
        {
            error = $"accessor {accessorIndex} does not exist";
            return null;
        }

        var accessor = accessors[accessorIndex];
        if (accessor.ValueKind != JsonValueKind.Object)
        {
            error = $"accessor {accessorIndex} is not an object";
            return null;
        }

        if (!TryReadInt(accessor, "bufferView", out var bufferViewIndex))
        {
            error = $"accessor {accessorIndex} has no integer bufferView";
            return null;
        }

        if (!root.TryGetProperty("bufferViews", out var bufferViews) || bufferViews.ValueKind != JsonValueKind.Array)
        {
            error = "the file has no bufferViews";
            return null;
        }

        if (bufferViewIndex < 0 || bufferViewIndex >= bufferViews.GetArrayLength())
        {
            error = $"accessor {accessorIndex} references bufferView {bufferViewIndex}, which does not exist";
            return null;
        }

        var bufferView = bufferViews[bufferViewIndex];
        if (bufferView.ValueKind != JsonValueKind.Object)
        {
            error = $"bufferView {bufferViewIndex} is not an object";
            return null;
        }

        var componentType = 0;
        if (accessor.TryGetProperty("componentType", out _) && !TryReadInt(accessor, "componentType", out componentType))
        {
            error = $"accessor {accessorIndex} has a non-integer componentType";
            return null;
        }

        if (componentType != 5126)
        {
            error = $"accessor {accessorIndex} has componentType {componentType}; only FLOAT (5126) is supported";
            return null;
        }

        var count = 0;
        if (accessor.TryGetProperty("count", out _) && !TryReadInt(accessor, "count", out count))
        {
            error = $"accessor {accessorIndex} has a non-integer count";
            return null;
        }

        var accessorOffset = 0;
        if (accessor.TryGetProperty("byteOffset", out _) && !TryReadInt(accessor, "byteOffset", out accessorOffset))
        {
            error = $"accessor {accessorIndex} has a non-integer byteOffset";
            return null;
        }

        var viewOffset = 0;
        if (bufferView.TryGetProperty("byteOffset", out _) && !TryReadInt(bufferView, "byteOffset", out viewOffset))
        {
            error = $"bufferView {bufferViewIndex} has a non-integer byteOffset";
            return null;
        }

        var stride = components * 4;
        if (bufferView.TryGetProperty("byteStride", out _) && !TryReadInt(bufferView, "byteStride", out stride))
        {
            error = $"bufferView {bufferViewIndex} has a non-integer byteStride";
            return null;
        }

        if (components <= 0 || count < 0 || accessorOffset < 0 || viewOffset < 0)
        {
            error = $"accessor {accessorIndex} has a negative count or offset";
            return null;
        }

        if (stride < components * 4)
        {
            error = $"bufferView {bufferViewIndex} has a byteStride of {stride}, smaller than {components * 4}";
            return null;
        }

        var total = (long)count * components;
        if (total > int.MaxValue)
        {
            error = $"accessor {accessorIndex} is too large";
            return null;
        }

        var start = (long)viewOffset + accessorOffset;
        if (count > 0)
        {
            var lastByte = start + (long)(count - 1) * stride + components * 4;
            if (lastByte > bin.Length)
            {
                error = $"accessor {accessorIndex} reads past the end of the BIN chunk";
                return null;
            }
        }

        var result = new float[(int)total];
        for (var i = 0; i < count; i++)
        {
            for (var k = 0; k < components; k++)
            {
                var offset = start + (long)i * stride + k * 4;
                if (offset < 0 || offset + 4 > bin.Length)
                {
                    error = $"accessor {accessorIndex} reads past the end of the BIN chunk";
                    return null;
                }

                result[i * components + k] = BitConverter.Int32BitsToSingle(BinaryPrimitives.ReadInt32LittleEndian(bin.AsSpan((int)offset)));
            }
        }

        return result;
    }

    private static bool TryReadInt(JsonElement element, string property, out int value)
    {
        value = 0;
        return element.TryGetProperty(property, out var propertyElement)
            && propertyElement.ValueKind == JsonValueKind.Number
            && propertyElement.TryGetInt32(out value);
    }
}
