using System.Buffers.Binary;
using System.Text.Json;

namespace VrmSomaRetarget.Vrm;

/// <summary>
/// Reads float accessors out of a glTF binary buffer. Only tightly packed or strided
/// <c>FLOAT</c> (componentType 5126) accessors are supported, which is what animation sampler
/// inputs and outputs use; sparse accessors and other component types are reported as errors.
/// </summary>
internal static class GltfAccessors
{
    public static float[]? ReadFloats(JsonElement root, byte[] bin, int accessorIndex, int components, out string? error)
    {
        error = null;
        if (!root.TryGetProperty("accessors", out var accessors) || accessors.ValueKind != JsonValueKind.Array
            || accessorIndex < 0 || accessorIndex >= accessors.GetArrayLength())
        {
            error = $"accessor {accessorIndex} does not exist";
            return null;
        }

        var accessor = accessors[accessorIndex];
        if (!accessor.TryGetProperty("bufferView", out var bufferViewElement) || bufferViewElement.ValueKind != JsonValueKind.Number)
        {
            error = $"accessor {accessorIndex} has no bufferView";
            return null;
        }

        if (!root.TryGetProperty("bufferViews", out var bufferViews) || bufferViews.ValueKind != JsonValueKind.Array)
        {
            error = "the file has no bufferViews";
            return null;
        }

        var bufferViewIndex = bufferViewElement.GetInt32();
        if (bufferViewIndex < 0 || bufferViewIndex >= bufferViews.GetArrayLength())
        {
            error = $"accessor {accessorIndex} references bufferView {bufferViewIndex}, which does not exist";
            return null;
        }

        var bufferView = bufferViews[bufferViewIndex];
        var componentType = accessor.TryGetProperty("componentType", out var componentTypeElement) ? componentTypeElement.GetInt32() : 0;
        if (componentType != 5126)
        {
            error = $"accessor {accessorIndex} has componentType {componentType}; only FLOAT (5126) is supported";
            return null;
        }

        var count = accessor.TryGetProperty("count", out var countElement) ? countElement.GetInt32() : 0;
        var acccessorOffset = accessor.TryGetProperty("byteOffset", out var accessorOffsetElement) ? accessorOffsetElement.GetInt32() : 0;
        var viewOffset = bufferView.TryGetProperty("byteOffset", out var viewOffsetElement) ? viewOffsetElement.GetInt32() : 0;
        var stride = bufferView.TryGetProperty("byteStride", out var strideElement) ? strideElement.GetInt32() : components * 4;
        if (stride < components * 4)
        {
            error = $"bufferView {bufferViewIndex} has a byteStride of {stride}, smaller than {components * 4}";
            return null;
        }

        var result = new float[count * components];
        var start = (long)viewOffset + acccessorOffset;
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

                result[i * components + k] = BinaryPrimitives.ReadSingleLittleEndian(bin.AsSpan((int)offset));
            }
        }

        return result;
    }
}
