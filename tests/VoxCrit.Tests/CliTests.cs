namespace VoxCrit.Tests;

// The CLI writes to the shared Console; keep these tests sequential.
[Collection("cli")]
public class CliTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("voxcrit-test").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    private string P(string name) => Path.Combine(_dir, name);

    [Fact]
    public void Generate_writes_glb_preview_and_resolved_spec()
    {
        File.WriteAllText(P("a.json"), """{ "name": "Test Dummy", "seed": 3, "resolution": 16 }""");
        int code = Cli.Program.Main(new[] { "generate", P("a.json"), "-o", P("a.glb"), "--preview", P("a.png"), "--resolved", P("r.json") });
        Assert.Equal(0, code);
        Assert.True(new FileInfo(P("a.glb")).Length > 1000);
        Assert.True(new FileInfo(P("a.png")).Length > 100);
        Assert.Contains("\"hair\"", File.ReadAllText(P("r.json")));
    }

    [Fact]
    public void Random_writes_a_batch_and_a_contact_sheet()
    {
        int code = Cli.Program.Main(new[] { "random", "--count", "3", "--seed", "1", "--resolution", "12", "-o", P("batch") });
        Assert.Equal(0, code);
        Assert.Equal(3, Directory.GetFiles(P("batch"), "*.glb").Length);
        Assert.Equal(3, Directory.GetFiles(P("batch"), "*.json").Length);
        Assert.True(File.Exists(P("batch/sheet.png")));
    }

    [Fact]
    public void Preview_renders_an_animation_strip()
    {
        File.WriteAllText(P("a.json"), """{ "seed": 3 }""");
        Assert.Equal(0, Cli.Program.Main(new[] { "preview", P("a.json"), "--anim", "walk", "--frames", "3", "--views", "side", "--size", "64", "-o", P("w.png") }));
        Assert.True(File.Exists(P("w.png")));
    }

    [Fact]
    public void Invalid_spec_exits_with_1_and_bad_usage_with_2()
    {
        File.WriteAllText(P("bad.json"), """{ "resolution": 1000 }""");
        Assert.Equal(1, Cli.Program.Main(new[] { "validate", P("bad.json") }));
        Assert.Equal(2, Cli.Program.Main(new[] { "generate", P("missing.json") }));
        Assert.Equal(2, Cli.Program.Main(new[] { "frobnicate" }));
        Assert.Equal(2, Cli.Program.Main(new[] { "random", "--sneaky" }));
    }
}
