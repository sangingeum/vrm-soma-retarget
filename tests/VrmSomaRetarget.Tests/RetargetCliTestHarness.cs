using System.Text.Json;

namespace VrmSomaRetarget.Tests;

/// <summary>Shared helpers for the command-line tests: an isolated output directory and an in-process run.</summary>
internal sealed class CliTestHarness : IDisposable
{
    public CliTestHarness()
    {
        Root = Path.Combine(Path.GetTempPath(), "retarget-cli-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string PathOf(string name) => Path.Combine(Root, name);

    public static (int Exit, string Stdout, string Stderr) Run(params string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var exit = RetargetCli.Program.Run(args, stdout, stderr);
        return (exit, stdout.ToString(), stderr.ToString());
    }

    public static string ProducerFixture(string fileName)
        => System.IO.Path.Combine(AppContext.BaseDirectory, "fixtures", "producers", fileName);

    public static string DemoClip(string fileName)
        => System.IO.Path.Combine(AppContext.BaseDirectory, "demo-clips", fileName);

    public static string Vrm(string fileName) => TestPaths.Fixture(fileName);

    public static JsonDocument ReadReport(string path)
    {
        Assert.True(File.Exists(path), "report was not written: " + path);
        return JsonDocument.Parse(File.ReadAllBytes(path));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
