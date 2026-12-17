using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Rigging;
using VoxCrit.Voxels;

namespace VoxCrit.Generation;

/// <summary>What a layer gets to know about a point when deciding whether it covers it.</summary>
public struct Probe
{
    /// <summary>Cell centre (voxel units).</summary>
    public Vector3 P;
    /// <summary>Bone of the nearest body shape.</summary>
    public byte Bone;
    /// <summary>0..1 along that shape's segment (e.g. shoulder = 0, elbow = 1 for the upper arm).</summary>
    public float Along;
    /// <summary>Signed distance to the body surface (negative inside).</summary>
    public float Depth;
}

/// <summary>
/// A layer that wraps the body: clothing, hair, beards. For each point it returns the layer's thickness
/// there in voxels, or a negative value where it doesn't cover. Thickness 0 = painted on the skin.
/// </summary>
public sealed class Layer
{
    public string Name = "";
    public byte Material;
    public Func<Probe, float> Thickness = _ => -1;
    /// <summary>Optional per-point material (e.g. boot soles, cuffs); defaults to <see cref="Material"/>.</summary>
    public Func<Probe, byte>? MaterialAt;

    public Layer(string name, byte material, Func<Probe, float> thickness)
    { Name = name; Material = material; Thickness = thickness; }
}

/// <summary>
/// Samples body shapes, layers and accessories into voxels. Only the x &gt;= 0 half is computed;
/// the other half is its mirror image (with left/right bones swapped), so the body is exactly symmetric.
/// </summary>
public static class Voxelizer
{
    public static VoxelVolume Build(Anatomy anatomy, IReadOnlyList<Layer> layersOutermostFirst,
        IReadOnlyList<Shape> accessories, ValueNoise noise)
    {
        var vol = new VoxelVolume();
        var body = anatomy.Body;
        float maxThick = 3f;
        float margin = maxThick + anatomy.Blend + 1f;

        // Bounds of everything (voxel units).
        var lo = new Vector3(float.MaxValue); var hi = new Vector3(float.MinValue);
        var shapeLo = new Vector3[body.Count]; var shapeHi = new Vector3[body.Count];
        for (int i = 0; i < body.Count; i++)
        {
            (shapeLo[i], shapeHi[i]) = Bounds(body[i]);
            lo = Vector3.Min(lo, shapeLo[i]); hi = Vector3.Max(hi, shapeHi[i]);
            shapeLo[i] -= new Vector3(margin); shapeHi[i] += new Vector3(margin);
        }
        foreach (var acc in accessories)
        {
            var (a, b) = Bounds(acc);
            lo = Vector3.Min(lo, a - new Vector3(acc.Noise)); hi = Vector3.Max(hi, b + new Vector3(acc.Noise));
        }
        lo -= new Vector3(maxThick + 1); hi += new Vector3(maxThick + 1);

        int x1 = (int)MathF.Ceiling(hi.X);
        int y0 = 0, y1 = (int)MathF.Ceiling(hi.Y);
        int z0 = (int)MathF.Floor(lo.Z), z1 = (int)MathF.Ceiling(hi.Z);

        for (int x = 0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                for (int z = z0; z <= z1; z++)
                {
                    var p = new Vector3(x + 0.5f, y + 0.5f, z + 0.5f);

                    // Accessories first: they sit on top of everything (beards over shirts, buckles over belts).
                    Shape? acc = null;
                    foreach (var a in accessories)
                        if (a.Distance(p, noise) <= 0) { acc = a; break; }
                    if (acc != null) { Put(vol, x, y, z, acc.Material, acc.Bone); continue; }

                    // Body field: smooth union for the surface, nearest raw shape for bone and material.
                    float field = float.MaxValue, nearest = float.MaxValue;
                    int nearestIdx = -1;
                    for (int i = 0; i < body.Count; i++)
                    {
                        if (p.X < shapeLo[i].X || p.Y < shapeLo[i].Y || p.Z < shapeLo[i].Z ||
                            p.X > shapeHi[i].X || p.Y > shapeHi[i].Y || p.Z > shapeHi[i].Z) continue;
                        float d = body[i].Distance(p, noise);
                        field = field == float.MaxValue ? d : Shape.SmoothMin(field, d, anatomy.Blend);
                        if (d < nearest) { nearest = d; nearestIdx = i; }
                    }
                    if (nearestIdx < 0 || field > maxThick) continue;

                    var shape = body[nearestIdx];
                    byte bone = shape.Torso ? anatomy.TorsoBone(p.Y) : shape.Bone;
                    float along = shape.Torso
                        ? Math.Clamp((p.Y - anatomy.HipY) / (anatomy.ShoulderY - anatomy.HipY), 0f, 1f)
                        : shape.Along(p);
                    var probe = new Probe { P = p, Bone = bone, Along = along, Depth = field };

                    byte material = Mat.Empty;
                    foreach (var layer in layersOutermostFirst)
                    {
                        float t = layer.Thickness(probe);
                        if (t < 0 || field > t) continue;
                        material = layer.MaterialAt?.Invoke(probe) ?? layer.Material;
                        break;
                    }
                    if (material == Mat.Empty && field <= 0) material = shape.Material;
                    if (material != Mat.Empty) Put(vol, x, y, z, material, bone);
                }
        return vol;
    }

    private static void Put(VoxelVolume vol, int x, int y, int z, byte material, byte bone)
    {
        vol.Set(x, y, z, material, bone);
        vol.Set(-x - 1, y, z, material, MirrorBone(bone));
    }

    public static byte MirrorBone(byte bone) => bone switch
    {
        HumanoidRig.LeftUpperArm => HumanoidRig.RightUpperArm, HumanoidRig.RightUpperArm => HumanoidRig.LeftUpperArm,
        HumanoidRig.LeftLowerArm => HumanoidRig.RightLowerArm, HumanoidRig.RightLowerArm => HumanoidRig.LeftLowerArm,
        HumanoidRig.LeftHand => HumanoidRig.RightHand, HumanoidRig.RightHand => HumanoidRig.LeftHand,
        HumanoidRig.LeftUpperLeg => HumanoidRig.RightUpperLeg, HumanoidRig.RightUpperLeg => HumanoidRig.LeftUpperLeg,
        HumanoidRig.LeftLowerLeg => HumanoidRig.RightLowerLeg, HumanoidRig.RightLowerLeg => HumanoidRig.LeftLowerLeg,
        HumanoidRig.LeftFoot => HumanoidRig.RightFoot, HumanoidRig.RightFoot => HumanoidRig.LeftFoot,
        _ => bone,
    };

    private static (Vector3, Vector3) Bounds(Shape s)
    {
        switch (s.Type)
        {
            case Shape.Kind.Sphere:
                return (s.A - new Vector3(s.R1), s.A + new Vector3(s.R1));
            case Shape.Kind.RoundCone:
                float r = Math.Max(s.R1, s.R2);
                return (Vector3.Min(s.A, s.B) - new Vector3(r), Vector3.Max(s.A, s.B) + new Vector3(r));
            default:
                float e = s.Rotation == Quaternion.Identity ? 0 : 1;
                var h = e == 0 ? s.Half : new Vector3(s.Half.Length());
                return (s.Center - h, s.Center + h);
        }
    }
}
