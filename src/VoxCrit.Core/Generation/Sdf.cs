using System;
using System.Numerics;

namespace VoxCrit.Generation;

/// <summary>
/// Signed distance shapes (negative inside), in voxel units. Bodies are built from these and then
/// sampled at voxel centres, which gives rounded, organic silhouettes at any resolution.
/// Formulas after Inigo Quilez (https://iquilezles.org/articles/distfunctions/).
/// </summary>
public sealed class Shape
{
    public enum Kind { Sphere, RoundCone, Ellipsoid, RoundBox }

    public Kind Type;
    public Vector3 A, B;              // sphere centre = A; cone from A to B
    public float R1, R2;              // radii (cone), R1 = sphere radius
    public Vector3 Center, Half;      // ellipsoid radii / box half extents
    public float Rounding;
    public Quaternion Rotation = Quaternion.Identity; // box/ellipsoid orientation (local -> world)
    /// <summary>Wobble added to the surface from 3D noise (0 = smooth). Used for hair clumps.</summary>
    public float Noise, NoiseScale = 2f;

    // What the shape is part of.
    public byte Bone;
    /// <summary>Torso shapes pick their bone from height (Hips / Spine / Chest).</summary>
    public bool Torso;
    public byte Material = Voxels.Mat.Skin;
    /// <summary>Segment used to measure "how far along this limb" (0..1) for clothing coverage.</summary>
    public Vector3 SegA, SegB;

    public static Shape Sphere(Vector3 c, float r, byte bone) =>
        new() { Type = Kind.Sphere, A = c, R1 = r, Bone = bone, SegA = c, SegB = c };

    public static Shape Cone(Vector3 a, Vector3 b, float r1, float r2, byte bone) =>
        new() { Type = Kind.RoundCone, A = a, B = b, R1 = r1, R2 = r2, Bone = bone, SegA = a, SegB = b };

    public static Shape Ellipsoid(Vector3 c, Vector3 radii, byte bone) =>
        new() { Type = Kind.Ellipsoid, Center = c, Half = radii, Bone = bone, SegA = c, SegB = c };

    public static Shape Box(Vector3 c, Vector3 half, float rounding, byte bone) =>
        new() { Type = Kind.RoundBox, Center = c, Half = half, Rounding = rounding, Bone = bone, SegA = c, SegB = c };

    public Shape WithSegment(Vector3 a, Vector3 b) { SegA = a; SegB = b; return this; }
    public Shape WithMaterial(byte m) { Material = m; return this; }
    public Shape WithRotation(Quaternion q) { Rotation = q; return this; }
    public Shape WithNoise(float amount, float scale) { Noise = amount; NoiseScale = scale; return this; }
    public Shape AsTorso() { Torso = true; return this; }

    public float Distance(Vector3 p, ValueNoise? noise = null)
    {
        float d = Type switch
        {
            Kind.Sphere => (p - A).Length() - R1,
            Kind.RoundCone => RoundCone(p, A, B, R1, R2),
            Kind.Ellipsoid => Ellipsoid(Local(p), Half),
            Kind.RoundBox => RoundBox(Local(p), Half, Rounding),
            _ => float.MaxValue,
        };
        if (Noise != 0 && noise != null) d -= (noise.Sample(p / NoiseScale) - 0.5f) * 2f * Noise;
        return d;
    }

    /// <summary>Position along the shape's segment, 0..1.</summary>
    public float Along(Vector3 p)
    {
        var ab = SegB - SegA;
        float l2 = ab.LengthSquared();
        if (l2 < 1e-6f) return 0.5f;
        return Math.Clamp(Vector3.Dot(p - SegA, ab) / l2, 0f, 1f);
    }

    private Vector3 Local(Vector3 p)
    {
        var d = p - Center;
        return Rotation == Quaternion.Identity ? d : Vector3.Transform(d, Quaternion.Conjugate(Rotation));
    }

    private static float RoundCone(Vector3 p, Vector3 a, Vector3 b, float r1, float r2)
    {
        var ba = b - a;
        float l2 = Vector3.Dot(ba, ba);
        if (l2 < 1e-6f) return (p - a).Length() - Math.Max(r1, r2);
        float rr = r1 - r2, a2 = l2 - rr * rr, il2 = 1f / l2;
        var pa = p - a;
        float y = Vector3.Dot(pa, ba), z = y - l2;
        float x2 = (pa * l2 - ba * y).LengthSquared();
        float y2 = y * y * l2, z2 = z * z * l2;
        float k = Math.Sign(rr) * rr * rr * x2;
        if (Math.Sign(z) * a2 * z2 > k) return MathF.Sqrt(x2 + z2) * il2 - r2;
        if (Math.Sign(y) * a2 * y2 < k) return MathF.Sqrt(x2 + y2) * il2 - r1;
        return (MathF.Sqrt(x2 * a2 * il2) + y * rr) * il2 - r1;
    }

    private static float Ellipsoid(Vector3 p, Vector3 r)
    {
        float k0 = (p / r).Length();
        float k1 = (p / (r * r)).Length();
        return k1 < 1e-6f ? -Math.Min(r.X, Math.Min(r.Y, r.Z)) : k0 * (k0 - 1f) / k1;
    }

    private static float RoundBox(Vector3 p, Vector3 b, float r)
    {
        r = Math.Min(r, Math.Min(b.X, Math.Min(b.Y, b.Z)));
        var q = Vector3.Abs(p) - b + new Vector3(r);
        return Vector3.Max(q, Vector3.Zero).Length() + Math.Min(Math.Max(q.X, Math.Max(q.Y, q.Z)), 0f) - r;
    }

    /// <summary>Polynomial smooth minimum: blends shapes together over distance k.</summary>
    public static float SmoothMin(float a, float b, float k)
    {
        if (k <= 0) return Math.Min(a, b);
        float h = Math.Max(k - Math.Abs(a - b), 0f) / k;
        return Math.Min(a, b) - h * h * k * 0.25f;
    }
}
