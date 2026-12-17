using System.Collections.Generic;

namespace VoxCrit.Spec;

/// <summary>Allowed values for the spec. Adding a part variant starts here.</summary>
public static class Catalog
{
    public static readonly string[] Species = { "human" };
    public static readonly string[] Heads = { "box", "round", "long" };
    public static readonly string[] Hair = { "bald", "short", "messy", "long", "ponytail", "bun", "mohawk" };
    public static readonly string[] Beards = { "none", "stubble", "short", "full", "mustache" };
    public static readonly string[] Sleeves = { "short", "long" };
    public static readonly string[] Noses = { "small", "button", "big" };
    public static readonly string[] Outfits = { "base", "casual", "adventurer" };
    public static readonly string[] Animations = { "idle", "walk" };
    public static readonly string[] ExportModes = { "node", "mesh", "node+mesh", "merged" };
    public static readonly string[] Items = { "sword" };

    public const int MinResolution = 8;
    public const int MaxResolution = 64;
    public const int DefaultResolution = 40;

    // Curated colours: random characters pick from these, so randomize gives plausible people,
    // not RGB noise.
    public static readonly string[] SkinTones =
        { "#ffdbac", "#f1c27d", "#e0ac69", "#c68642", "#a0674b", "#8d5524", "#5c3a21" };
    public static readonly string[] HairColors =
        { "#1a1a1a", "#2c1b10", "#4a2f1b", "#7b4a26", "#b5813e", "#e3c16f", "#8c8c8c", "#a8341f" };
    public static readonly string[] EyeColors = { "#1a1a1a", "#2b3a55", "#3b2a1a", "#2f4a2f" };
    public static readonly string[] ShirtColors =
        { "#3b6ea5", "#6b8e23", "#8b2e2e", "#c9a227", "#5e4b8b", "#d9d4c7", "#2f4f4f", "#b85c38", "#cfc6b0", "#8a8f96" };
    public static readonly string[] PantsColors =
        { "#4b3a2a", "#3e3a44", "#5a5a5a", "#3d4f2f", "#6b4f3a", "#283048", "#4a4038" };
    public static readonly string[] ShoeColors = { "#4a3222", "#3a2a1e", "#2a2a2c", "#5a3a22", "#6b4a2f" };
    public static readonly string[] JacketColors =
        { "#5b6b3a", "#4a5a2c", "#6b4a2f", "#2f5a5a", "#2d3b5c", "#7a3e24", "#6e6a5a", "#3c3c44" };

    private static readonly string[] NameStart = { "Bro", "Al", "Ka", "Mi", "Tor", "El", "Ru", "Sa", "Gre", "Vo", "Lu", "Da", "Fen", "Hil", "Jo", "Ma" };
    private static readonly string[] NameEnd = { "m", "dric", "ra", "lo", "vin", "na", "sk", "da", "th", "ric", "wen", "ko", "bert", "ia", "rn", "gus" };

    public static string RandomName(Util.Rng rng) => rng.Pick(NameStart) + rng.Pick(NameEnd);

    public static bool Contains(IReadOnlyList<string> list, string? value)
    {
        if (value == null) return false;
        foreach (var s in list) if (s == value) return true;
        return false;
    }
}
