using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Spec;
using VoxCrit.Voxels;

namespace VoxCrit.Generation;

/// <summary>
/// Turns material ids into final palette colours. Each material gets an 8-step ramp, and every voxel
/// picks a step from: baked ambient occlusion (crevices darker, edges lighter), undersides darker, and a
/// per-material wear pattern (blotchy cloth, streaky hair, clean skin). This is the hand-painted look.
/// </summary>
public static class Shading
{
    private static readonly float[] Ramp = { 0.52f, 0.63f, 0.74f, 0.87f, 1f, 0.1f, 0.2f, 0.32f };

    public static Palette BuildPalette(ResolvedSpec r)
    {
        var p = new Palette();
        for (int i = 0; i < 256; i++) p.Colors[i] = new Rgba(255, 0, 255); // unused = loud magenta
        var leather = Rgba.FromHex("#6b4a2f");
        var bases = new Dictionary<byte, Rgba>
        {
            [Mat.Skin] = r.Skin,
            [Mat.Blush] = Rgba.Mix(r.Skin, Rgba.FromHex("#d8706a"), 0.28f),
            [Mat.Hair] = r.HairColor,
            [Mat.Brow] = r.HairColor.Scale(0.7f),
            [Mat.Stubble] = Rgba.Mix(r.Skin, r.HairColor, 0.4f),
            [Mat.Pupil] = r.Eyes,
            [Mat.EyeWhite] = Rgba.FromHex("#eeeae0"),
            [Mat.Mouth] = r.Skin.Scale(0.55f),
            [Mat.Shirt] = r.Shirt,
            [Mat.Pants] = r.Pants,
            [Mat.Shoes] = r.Shoes,
            [Mat.Sole] = r.Shoes.Scale(0.5f),
            [Mat.Belt] = Rgba.FromHex("#45301f"),
            [Mat.Buckle] = Rgba.FromHex("#b9b3a4"),
            [Mat.Jacket] = r.Jacket,
            [Mat.Underwear] = Rgba.FromHex("#55585e"),
            [Mat.Metal] = Rgba.FromHex("#c8ccd2"),
            [Mat.MetalDark] = Rgba.FromHex("#7d838c"),
            [Mat.Gold] = Rgba.FromHex("#d4a937"),
            [Mat.Leather] = leather,
            [Mat.Wood] = Rgba.FromHex("#7a5230"),
            [Mat.Glove] = Rgba.FromHex("#4a3527"),
        };
        foreach (var kv in bases)
            for (int s = 0; s < Mat.Shades; s++)
                p[Mat.PaletteIndex(kv.Key, s)] = Shade(kv.Value, s);
        return p;
    }

    private static Rgba Shade(Rgba c, int step)
    {
        if (step <= Mat.BaseShade)
        {
            // Darker shades lean slightly warm/saturated, like painted shadows.
            var d = c.Scale(Ramp[step]);
            return step == Mat.BaseShade ? c : Rgba.Mix(d, new Rgba((byte)Math.Min(255, d.R + 6), d.G, (byte)Math.Max(0, d.B - 4)), 0.5f);
        }
        return Rgba.Mix(c, new Rgba(255, 250, 235), Ramp[step]);
    }

    /// <summary>Replaces material ids with palette indices (material * 8 + shade).</summary>
    public static VoxelVolume Apply(VoxelVolume materials, ValueNoise noise)
    {
        var shaded = new VoxelVolume();
        foreach (var kv in materials.Cells)
        {
            var (x, y, z) = kv.Key;
            byte m = kv.Value.Color;
            var look = Mat.LookOf(m);
            int shade = Mat.BaseShade;
            if (!look.Flat)
            {
                int open = 0;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                            if ((dx | dy | dz) != 0 && !materials.Has(x + dx, y + dy, z + dz)) open++;
                if (open <= 3) shade -= m == Mat.Skin ? 1 : 2; // skin stays soft
                else if (open <= 6) shade -= 1;
                else if (open >= 14) shade += 1;
                // Real overhangs only (chin, belly, cuffs): two empty cells below. A single step on a diagonal
                // limb is not an overhang, and darkening every step would draw stripes.
                if (!materials.Has(x, y - 1, z) && !materials.Has(x, y - 2, z) && materials.Has(x, y + 1, z)) shade -= 1;

                if (look.Wear > 0)
                {
                    var p = new Vector3(x, y, z);
                    float blotch = look.Streaks
                        ? noise.Sample(new Vector3(p.X / 0.9f, p.Y / (look.WearScale * 3f), p.Z / 0.9f) + new Vector3(m * 17))
                        : noise.Sample(p / look.WearScale + new Vector3(m * 17));
                    float speck = noise.Hash(x, y, z * 31 + m);
                    float v = (0.8f * blotch + 0.2f * speck - 0.5f) * 2f * look.Wear;
                    shade += (int)MathF.Round(v);
                }
            }
            shaded.Set(x, y, z, Mat.PaletteIndex(m, shade), kv.Value.Bone);
        }
        return shaded;
    }
}
