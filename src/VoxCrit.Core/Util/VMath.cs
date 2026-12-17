using System;

namespace VoxCrit.Util;

/// <summary>Small math helpers. Rounding is always "half away from zero" so layouts don't depend on banker's rounding.</summary>
public static class VMath
{
    public static int R(float x) => (int)Math.Round(x, MidpointRounding.AwayFromZero);
    public static int RoundUpEven(int n) => (n & 1) == 0 ? n : n + 1;
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Clamp01(float x) => x < 0 ? 0 : (x > 1 ? 1 : x);
    public static int Max(int a, int b) => a > b ? a : b;
    public static int Min(int a, int b) => a < b ? a : b;
    /// <summary>Start of a span of <paramref name="size"/> voxels centred on 0 (odd sizes lean towards +).</summary>
    public static int CenteredStart(int size) => -(size / 2);
}
