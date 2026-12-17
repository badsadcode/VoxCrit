using System;
using VoxCrit.Spec;
using VoxCrit.Util;
using VoxCrit.Voxels;
using static VoxCrit.Rigging.HumanoidRig;

namespace VoxCrit.Generation;

/// <summary>
/// Details painted or stamped onto the finished volume: facial features, belt buckle, pouches.
/// Everything here is applied symmetrically (cell x and its mirror -x-1).
/// </summary>
public static class Details
{
    public static void Apply(VoxelVolume vol, ResolvedSpec r, Anatomy a)
    {
        PaintFace(vol, r, a);
        if (r.Outfit != "base") Buckle(vol, a);
        if (r.Outfit == "adventurer") Pouches(vol, a);
    }

    private static int Cell(float v) => (int)MathF.Floor(v);

    /// <summary>Front-most voxel of a bone in column (x, y), or null.</summary>
    private static int? FrontZ(VoxelVolume vol, int x, int y, byte? bone, int zMin = -64, int zMax = 64)
    {
        for (int z = zMax; z >= zMin; z--)
            if (vol.TryGet(x, y, z, out var v) && (bone == null || v.Bone == bone)) return z;
        return null;
    }

    private static void PaintPair(VoxelVolume vol, int x, int y, byte material, bool protrude = false)
    {
        foreach (int cx in new[] { x, -x - 1 })
        {
            var z = FrontZ(vol, cx, y, Head);
            if (z == null) continue;
            if (protrude) vol.Set(cx, y, z.Value + 1, material, Head);
            else vol.Recolor(cx, y, z.Value, material);
        }
    }

    private static void PaintFace(VoxelVolume vol, ResolvedSpec r, Anatomy a)
    {
        float hh = a.HH;
        int pupilW = VMath.Max(1, VMath.R(hh * 0.1f));
        int whiteW = pupilW;
        int eyeH = VMath.Max(1, VMath.R(hh * 0.17f));
        int eyeW = pupilW + whiteW;
        // Inner edge of the left eye; at least one cell from the centre so the eyes never touch.
        int ex = VMath.Max(1, VMath.R(a.HeadW * 0.22f - eyeW / 2f));
        int eyeTop = Cell(a.EyeY + eyeH / 2f);

        for (int dy = 0; dy < eyeH; dy++)
            for (int dx = 0; dx < eyeW; dx++)
                PaintPair(vol, ex + dx, eyeTop - dy, dx < pupilW ? Mat.Pupil : Mat.EyeWhite);

        // Brows: a row above the eyes, sticking out a little on detailed heads.
        bool protrude = r.Resolution >= 32;
        // Never closer than one cell to the centre, so the two brows can't join into one band.
        for (int dx = 0; dx < eyeW + (r.Resolution >= 24 ? 1 : 0); dx++)
            if (ex + dx >= 1) PaintPair(vol, ex + dx, eyeTop + 1, Mat.Brow, protrude);

        // Mouth (hidden by full beards).
        if (r.Beard != "full" && r.Resolution >= 16)
        {
            int my = Cell(a.MouthY);
            int mw = VMath.Max(1, VMath.R(a.HeadW * 0.13f));
            for (int x = 0; x < mw; x++) PaintPair(vol, x, my, Mat.Mouth);
        }
    }

    private static void Buckle(VoxelVolume vol, Anatomy a)
    {
        float hh = a.U; // body unit
        int bw = VMath.Max(1, VMath.R(0.13f * hh));
        int bh = VMath.Max(0, VMath.R(0.06f * hh));
        int by = Cell(a.BeltY);
        for (int y = by - bh; y <= by + bh; y++)
            for (int x = 0; x < bw; x++)
            {
                bool hole = bw >= 2 && bh >= 1 && x < bw - 1 && y == by;
                foreach (int cx in new[] { x, -x - 1 })
                {
                    var z = FrontZ(vol, cx, y, null);
                    if (z == null || !vol.TryGet(cx, y, z.Value, out var v)) continue;
                    if (hole) vol.Recolor(cx, y, z.Value, Mat.Belt);
                    else vol.Set(cx, y, z.Value + 1, Mat.Buckle, v.Bone);
                }
            }
    }

    private static void Pouches(VoxelVolume vol, Anatomy a)
    {
        float hh = a.U; // body unit
        int pw = VMath.Max(1, VMath.R(0.28f * hh));
        int ph = VMath.Max(1, VMath.R(0.3f * hh));
        int depth = VMath.Max(1, VMath.R(0.1f * hh));
        int x0 = VMath.Max(1, VMath.R(a.HipHalfW * 0.42f));
        int top = Cell(a.BeltY);
        for (int y = top - ph; y < top; y++)
            for (int x = x0; x < x0 + pw; x++)
                foreach (int cx in new[] { x, -x - 1 })
                {
                    var z = FrontZ(vol, cx, y, null);
                    if (z == null) continue;
                    // Always bound to the hips, even where a thigh is the front-most surface: a pouch must not
                    // swing with the leg. (A thigh swinging forward may clip into it slightly.)
                    bool button = y == top - 2 && x == x0 + pw / 2 && pw >= 3;
                    for (int k = 1; k <= depth; k++)
                        vol.Set(cx, y, z.Value + k, button && k == depth ? Mat.Buckle : Mat.Leather, Hips);
                }
    }
}
