using System;
using System.Globalization;
using System.Numerics;

namespace VoxCrit.Voxels;

public struct Rgba : IEquatable<Rgba>
{
    public byte R, G, B, A;

    public Rgba(byte r, byte g, byte b, byte a = 255) { R = r; G = g; B = b; A = a; }

    /// <summary>Parses "#rrggbb" or "rrggbb".</summary>
    public static bool TryParseHex(string? text, out Rgba color)
    {
        color = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var s = text!.Trim().TrimStart('#');
        if (s.Length != 6) return false;
        if (!uint.TryParse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v)) return false;
        color = new Rgba((byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }

    public static Rgba FromHex(string text) =>
        TryParseHex(text, out var c) ? c : throw new FormatException($"Invalid colour '{text}', expected #rrggbb.");

    public string ToHex() => $"#{R:x2}{G:x2}{B:x2}";

    public Rgba Scale(float f) => new(Sat(R * f), Sat(G * f), Sat(B * f), A);

    public static Rgba Mix(Rgba a, Rgba b, float t) =>
        new(Sat(a.R + (b.R - a.R) * t), Sat(a.G + (b.G - a.G) * t), Sat(a.B + (b.B - a.B) * t));

    public Vector3 ToVector3() => new(R / 255f, G / 255f, B / 255f);

    private static byte Sat(float v) => (byte)(v < 0 ? 0 : v > 255 ? 255 : (int)Math.Round(v));

    public bool Equals(Rgba o) => R == o.R && G == o.G && B == o.B && A == o.A;
    public override bool Equals(object? obj) => obj is Rgba o && Equals(o);
    public override int GetHashCode() => (R << 24) | (G << 16) | (B << 8) | A;
    public override string ToString() => ToHex();
}

public sealed class Palette
{
    public const int Size = 16; // 16 x 16 texels

    public Rgba[] Colors { get; } = new Rgba[256];

    public Rgba this[byte index]
    {
        get => Colors[index];
        set => Colors[index] = value;
    }

    /// <summary>UV of the texel centre for a palette index (glTF UV origin is top-left).</summary>
    public static Vector2 UvOf(byte index)
    {
        int col = index % Size, row = index / Size;
        return new Vector2((col + 0.5f) / Size, (row + 0.5f) / Size);
    }

    /// <summary>Palette index from a UV produced by <see cref="UvOf"/>.</summary>
    public static byte IndexOfUv(Vector2 uv)
    {
        int col = (int)(uv.X * Size), row = (int)(uv.Y * Size);
        return (byte)(row * Size + col);
    }

    /// <summary>RGBA pixels of the 16x16 palette image, row-major from the top.</summary>
    public byte[] ToRgbaPixels()
    {
        var px = new byte[256 * 4];
        for (int i = 0; i < 256; i++)
        {
            var c = Colors[i];
            px[i * 4] = c.R; px[i * 4 + 1] = c.G; px[i * 4 + 2] = c.B; px[i * 4 + 3] = 255;
        }
        return px;
    }
}
