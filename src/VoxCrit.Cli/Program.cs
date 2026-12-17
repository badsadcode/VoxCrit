using System.Text.Json;
using VoxCrit;
using VoxCrit.Generation;
using VoxCrit.Imaging;
using VoxCrit.Spec;
using VoxCrit.Util;

namespace VoxCrit.Cli;

/// <summary>
/// voxcrit command line. Designed to be driven by people and AI agents alike:
/// specs are JSON (or "-" for stdin), every command can print a JSON summary with --json,
/// and "preview" renders PNGs so an agent can look at what it made.
/// Exit codes: 0 ok, 1 invalid spec, 2 usage error.
/// </summary>
public static class Program
{
    private const string Usage = """
        VoxCrit 0.1.0 - procedural voxel characters, game-ready GLB.

        Usage:
          voxcrit generate <spec.json|-> [-o out.glb] [--preview out.png] [--resolved out.json] [--json]
          voxcrit random   [--count N] [--seed S] [--resolution R] [-o dir] [--no-preview] [--json]
          voxcrit preview  <spec.json|-> [-o out.png] [--views front,threequarter,side]
                           [--anim walk] [--frames 6] [--size 256]
          voxcrit validate <spec.json|->
          voxcrit schema   [-o character.schema.json]

        Common options:
          --seed S         override the spec's seed
          --resolution R   override the spec's resolution (8-64)

        Views: front, back, side, left, right, threequarter (34)
        """;

    public static int Main(string[] args)
    {
        try
        {
            if (args.Length == 0 || args[0] is "help" or "--help" or "-h") { Console.WriteLine(Usage); return args.Length == 0 ? 2 : 0; }
            if (args[0] is "--version" or "version") { Console.WriteLine("voxcrit 0.1.0"); return 0; }
            var a = new Args(args.Skip(1).ToArray());
            return args[0] switch
            {
                "generate" => Generate(a),
                "random" => Random(a),
                "preview" => Preview(a),
                "validate" => Validate(a),
                "schema" => Schema(a),
                _ => throw new UsageException($"Unknown command '{args[0]}'."),
            };
        }
        catch (SpecException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
        catch (UsageException ex)
        {
            Console.Error.WriteLine(ex.Message);
            Console.Error.WriteLine("Run 'voxcrit help' for usage.");
            return 2;
        }
    }

    // ------------------------------------------------------------------ commands

    private static int Generate(Args a)
    {
        var spec = LoadSpec(a);
        var resolved = SpecResolver.Resolve(spec);
        var character = VoxCritGenerator.Generate(resolved);
        var outPath = a.Option("-o", "--out") ?? Slug(resolved.Name) + ".glb";
        WriteFile(outPath, VoxCritGenerator.ToGlb(character));

        var previewPath = a.Option("--preview");
        if (previewPath != null) WriteFile(previewPath, VoxCritGenerator.Preview(character).ToPng());
        var resolvedPath = a.Option("--resolved");
        if (resolvedPath != null) WriteFile(resolvedPath, System.Text.Encoding.UTF8.GetBytes(SpecJson.Serialize(resolved.ToSpec())));
        a.EnsureAllUsed();

        Report(a, new[] { Summary(character, outPath, previewPath, resolvedPath) });
        return 0;
    }

    private static int Random(Args a)
    {
        int count = a.IntOption("--count") ?? 10;
        if (count < 1 || count > 1000) throw new UsageException("--count must be between 1 and 1000.");
        ulong seed = a.ULongOption("--seed") ?? (ulong)DateTime.UtcNow.Ticks;
        int? resolution = a.IntOption("--resolution");
        string dir = a.Option("-o", "--out") ?? "voxcrit_random";
        bool preview = !a.Flag("--no-preview");
        a.EnsureAllUsed();

        Directory.CreateDirectory(dir);
        var summaries = new List<Dictionary<string, object?>>();
        var thumbs = new List<Image>();
        for (int i = 0; i < count; i++)
        {
            var spec = new CharacterSpec { Seed = Rng.Derive(seed, (ulong)i), Resolution = resolution };
            var resolved = SpecResolver.Resolve(spec);
            var character = VoxCritGenerator.Generate(resolved);
            string baseName = Path.Combine(dir, $"{i:D3}_{Slug(resolved.Name)}");
            WriteFile(baseName + ".glb", VoxCritGenerator.ToGlb(character));
            // Save the fully resolved spec: edit it and run 'generate' to tweak a character you like.
            WriteFile(baseName + ".json", System.Text.Encoding.UTF8.GetBytes(SpecJson.Serialize(resolved.ToSpec())));
            if (preview)
                thumbs.Add(VoxCritGenerator.Preview(character, new PreviewOptions { Views = new[] { "threequarter" }, CellSize = 192 }));
            summaries.Add(Summary(character, baseName + ".glb", null, baseName + ".json"));
        }

        if (preview)
        {
            int cols = Math.Min(10, count), rows = (count + cols - 1) / cols, cell = 192;
            var sheet = new Image(cols * cell, rows * cell, new Voxels.Rgba(43, 47, 54));
            for (int i = 0; i < thumbs.Count; i++) sheet.Blit(thumbs[i], (i % cols) * cell, (i / cols) * cell);
            WriteFile(Path.Combine(dir, "sheet.png"), sheet.ToPng());
        }

        if (a.Json) Report(a, summaries);
        else
        {
            Console.WriteLine($"Generated {count} characters in '{dir}' (batch seed {seed}).");
            if (preview) Console.WriteLine($"Contact sheet: {Path.Combine(dir, "sheet.png")}");
        }
        return 0;
    }

    private static int Preview(Args a)
    {
        var spec = LoadSpec(a);
        var character = VoxCritGenerator.Generate(spec);
        var options = new PreviewOptions
        {
            CellSize = a.IntOption("--size") ?? 256,
            Animation = a.Option("--anim"),
            Frames = a.IntOption("--frames") ?? 6,
        };
        var views = a.Option("--views");
        if (views != null) options.Views = views.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var v in options.Views)
            if (!PreviewRenderer.ViewNames.Contains(v)) throw new UsageException($"Unknown view '{v}'.");
        if (options.Animation != null && !character.Clips.Exists(c => c.Name == options.Animation))
            throw new UsageException($"Unknown animation '{options.Animation}' (available: {string.Join(", ", character.Clips.Select(c => c.Name))}).");
        if (options.CellSize < 32 || options.CellSize > 2048) throw new UsageException("--size must be between 32 and 2048.");
        var outPath = a.Option("-o", "--out") ?? Slug(character.Spec.Name) + ".png";
        a.EnsureAllUsed();

        WriteFile(outPath, VoxCritGenerator.Preview(character, options).ToPng());
        Console.WriteLine($"Wrote {outPath}");
        return 0;
    }

    private static int Validate(Args a)
    {
        var spec = LoadSpec(a);
        a.EnsureAllUsed();
        var r = SpecResolver.Resolve(spec);
        Console.WriteLine($"OK: '{r.Name}' ({r.Species}, resolution {r.Resolution}, seed {r.Seed})");
        return 0;
    }

    private static int Schema(Args a)
    {
        var outPath = a.Option("-o", "--out");
        a.EnsureAllUsed();
        if (outPath == null) Console.WriteLine(SpecJson.Schema());
        else WriteFile(outPath, System.Text.Encoding.UTF8.GetBytes(SpecJson.Schema()));
        return 0;
    }

    // ------------------------------------------------------------------ helpers

    private static CharacterSpec LoadSpec(Args a)
    {
        var path = a.Positional() ?? throw new UsageException("Missing spec file (use '-' to read from stdin).");
        string json;
        if (path == "-") json = Console.In.ReadToEnd();
        else if (!File.Exists(path)) throw new UsageException($"Spec file not found: {path}");
        else json = File.ReadAllText(path);
        var spec = SpecJson.Parse(json);
        var seed = a.ULongOption("--seed");
        if (seed.HasValue) spec.Seed = seed;
        var res = a.IntOption("--resolution");
        if (res.HasValue) spec.Resolution = res;
        return spec;
    }

    private static Dictionary<string, object?> Summary(GeneratedCharacter c, string glb, string? preview, string? resolved) => new()
    {
        ["name"] = c.Spec.Name,
        ["seed"] = c.Spec.Seed,
        ["resolution"] = c.Spec.Resolution,
        ["glb"] = glb,
        ["preview"] = preview,
        ["resolvedSpec"] = resolved,
        ["voxels"] = c.Volume.Count,
        ["triangles"] = c.Body.TriangleCount + c.Slots.Where(s => s.ExportsItemMesh).Sum(s => s.ItemMesh!.TriangleCount),
        ["bones"] = c.Skeleton.Bones.Count,
        ["animations"] = c.Clips.Select(x => x.Name).ToArray(),
        ["slots"] = c.Slots.Select(s => new Dictionary<string, object?> { ["name"] = s.Name, ["bone"] = c.Skeleton.Bones[s.Bone].Name, ["item"] = s.ItemId, ["export"] = s.Export }).ToArray(),
    };

    private static void Report(Args a, IEnumerable<Dictionary<string, object?>> summaries)
    {
        if (a.Json)
        {
            Console.WriteLine(JsonSerializer.Serialize(summaries, new JsonSerializerOptions { WriteIndented = true }));
            return;
        }
        foreach (var s in summaries)
        {
            Console.WriteLine($"{s["name"]}: {s["glb"]} ({s["triangles"]} triangles, {s["bones"]} bones, animations: {string.Join(", ", (string[])s["animations"]!)})");
            if (s["preview"] != null) Console.WriteLine($"  preview: {s["preview"]}");
            if (s["resolvedSpec"] != null) Console.WriteLine($"  resolved spec: {s["resolvedSpec"]}");
        }
    }

    private static void WriteFile(string path, byte[] bytes)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        File.WriteAllBytes(path, bytes);
    }

    private static string Slug(string name)
    {
        var chars = name.ToLowerInvariant().Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray();
        var s = new string(chars).Trim('_');
        return s.Length == 0 ? "character" : s;
    }
}

public sealed class UsageException(string message) : Exception(message);

/// <summary>Tiny argument parser: one positional, "--name value" options and flags. Unknown options are errors.</summary>
internal sealed class Args
{
    private readonly List<string> _items;
    private readonly HashSet<int> _used = new();

    public Args(string[] args) { _items = args.ToList(); Json = Flag("--json"); }

    public bool Json { get; }

    public bool Flag(string name)
    {
        int i = _items.IndexOf(name);
        if (i < 0) return false;
        _used.Add(i);
        return true;
    }

    public string? Option(params string[] names)
    {
        foreach (var name in names)
        {
            int i = _items.IndexOf(name);
            if (i < 0) continue;
            if (i + 1 >= _items.Count) throw new UsageException($"Option {name} needs a value.");
            _used.Add(i); _used.Add(i + 1);
            return _items[i + 1];
        }
        return null;
    }

    public int? IntOption(string name)
    {
        var v = Option(name);
        if (v == null) return null;
        return int.TryParse(v, out var n) ? n : throw new UsageException($"{name} expects an integer, got '{v}'.");
    }

    public ulong? ULongOption(string name)
    {
        var v = Option(name);
        if (v == null) return null;
        return ulong.TryParse(v, out var n) ? n : throw new UsageException($"{name} expects a non-negative integer, got '{v}'.");
    }

    public string? Positional()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_used.Contains(i)) continue;
            var s = _items[i];
            if (s.StartsWith("--") || (s.StartsWith('-') && s != "-")) { i++; continue; } // skip option and its value
            _used.Add(i);
            return s;
        }
        return null;
    }

    public void EnsureAllUsed()
    {
        for (int i = 0; i < _items.Count; i++)
            if (!_used.Contains(i)) throw new UsageException($"Unexpected argument '{_items[i]}'.");
    }
}
