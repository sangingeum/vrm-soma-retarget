using System.Text.Json.Nodes;

namespace VrmSomaRetarget.Tests;

/// <summary>
/// glTF matrix nodes are stored column-major for column vectors while System.Numerics is
/// row-major for row vectors, so the sixteen values pass straight through. A node graph written
/// with TRS and the same graph written with equivalent matrices must load to the same skeleton.
/// </summary>
public class MatrixNodeTests
{
    [Fact]
    public void MatrixEncodedNodes_Load_TheSameSkeleton_AsTrs()
    {
        var fixtureBytes = File.ReadAllBytes(TestPaths.Fixture("humanis-default.vrm"));
        var originalJson = SyntheticGlb.ReadGlbJson(fixtureBytes, out var bin);

        // Every node of the real fixture: TRS rewritten as the equivalent column-major matrix.
        var matrixJson = (JsonObject)originalJson.DeepClone();
        RewriteTrsAsMatrices(matrixJson);
        var matrixModel = VrmAdapter.Read(SyntheticGlb.Build(matrixJson, bin));
        Assert.True(matrixModel.IsValid, string.Join(Environment.NewLine, matrixModel.Diagnostics));
        AssertSameSkeleton(TestRigs.DefaultSkeleton, matrixModel.Skeleton!, "fixture TRS rewritten as matrix");

        // The same rewrite when one non-humanoid intermediate node carries a non-uniform scale.
        var trsJson = (JsonObject)originalJson.DeepClone();
        var adjusted = trsJson["nodes"]!.AsArray()[48]!.AsObject();
        adjusted["scale"] = new JsonArray(1.5f, 2.0f, 0.75f);
        var scaledMatrixJson = (JsonObject)trsJson.DeepClone();
        RewriteTrsAsMatrices(scaledMatrixJson);

        var trsModel = VrmAdapter.Read(SyntheticGlb.Build(trsJson, bin));
        var scaledMatrixModel = VrmAdapter.Read(SyntheticGlb.Build(scaledMatrixJson, bin));
        Assert.True(trsModel.IsValid, string.Join(Environment.NewLine, trsModel.Diagnostics));
        Assert.True(scaledMatrixModel.IsValid, string.Join(Environment.NewLine, scaledMatrixModel.Diagnostics));
        AssertSameSkeleton(trsModel.Skeleton!, scaledMatrixModel.Skeleton!, "TRS with non-uniform scale versus matrix");
    }

    private static void RewriteTrsAsMatrices(JsonObject json)
    {
        foreach (var item in json["nodes"]!.AsArray())
        {
            var node = item!.AsObject();
            var translation = ReadVector(node, "translation", Vector3.Zero);
            var rotation = QuaternionMath.Normalize(ReadQuaternion(node, "rotation", Quaternion.Identity));
            var scale = ReadVector(node, "scale", Vector3.One);
            var local = Matrix4x4.CreateScale(scale)
                * Matrix4x4.CreateFromQuaternion(rotation)
                * Matrix4x4.CreateTranslation(translation);

            node.Remove("translation");
            node.Remove("rotation");
            node.Remove("scale");
            node["matrix"] = new JsonArray(
                local.M11, local.M12, local.M13, local.M14,
                local.M21, local.M22, local.M23, local.M24,
                local.M31, local.M32, local.M33, local.M34,
                local.M41, local.M42, local.M43, local.M44);
        }
    }

    private static Vector3 ReadVector(JsonObject node, string property, Vector3 fallback)
    {
        if (!node.TryGetPropertyValue(property, out var item) || item is not JsonArray array || array.Count < 3)
        {
            return fallback;
        }

        return new Vector3(array[0]!.GetValue<float>(), array[1]!.GetValue<float>(), array[2]!.GetValue<float>());
    }

    private static Quaternion ReadQuaternion(JsonObject node, string property, Quaternion fallback)
    {
        if (!node.TryGetPropertyValue(property, out var item) || item is not JsonArray array || array.Count < 4)
        {
            return fallback;
        }

        return new Quaternion(
            array[0]!.GetValue<float>(),
            array[1]!.GetValue<float>(),
            array[2]!.GetValue<float>(),
            array[3]!.GetValue<float>());
    }

    private static void AssertSameSkeleton(Skeleton expected, Skeleton actual, string because)
    {
        Assert.Equal(expected.Count, actual.Count);
        for (var i = 0; i < expected.Count; i++)
        {
            Assert.Equal(expected.SemanticOf(i), actual.SemanticOf(i));
            AssertMath.VectorNear(
                expected.RestPosition(i), actual.RestPosition(i), 1e-5f, $"{because}: rest position of {expected.SemanticOf(i)}");
            AssertMath.QuaternionNear(
                expected.RestWorldRotation(i), actual.RestWorldRotation(i), 1e-5f, $"{because}: rest rotation of {expected.SemanticOf(i)}");
        }
    }
}
