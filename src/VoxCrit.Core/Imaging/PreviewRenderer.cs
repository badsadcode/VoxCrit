using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Generation;
using VoxCrit.Meshing;
using VoxCrit.Voxels;

namespace VoxCrit.Imaging;

public sealed class PreviewOptions
{
    /// <summary>Size in pixels of one view cell (square).</summary>
    public int CellSize = 256;
    /// <summary>Views as columns: front, back, side, left, right, threequarter (or "34").</summary>
    public IReadOnlyList<string> Views = new[] { "front", "threequarter", "side" };
    /// <summary>Animation to sample; null renders the bind pose.</summary>
    public string? Animation;
    /// <summary>Number of evenly spaced frames (rows) over one loop of the animation.</summary>
    public int Frames = 1;
    public Rgba Background = new(43, 47, 54);
    public int Supersample = 2;
}

/// <summary>
/// CPU software renderer for previews: orthographic, flat-shaded, with a silhouette outline.
/// Exists so the CLI (and AI agents driving it) can look at results without a GPU or an engine.
/// Uses exactly the exported mesh, skinning and animation data, so what you see is what ships.
/// </summary>
public static class PreviewRenderer
{
    public static readonly string[] ViewNames = { "front", "back", "side", "left", "right", "threequarter", "34" };

    public static Image Render(GeneratedCharacter c, PreviewOptions o)
    {
        var clip = o.Animation == null ? null : c.Clips.Find(x => x.Name == o.Animation)
            ?? throw new ArgumentException($"Character has no animation '{o.Animation}'");
        int frames = clip == null ? 1 : Math.Max(1, o.Frames);
        var sheet = new Image(o.Views.Count * o.CellSize, frames * o.CellSize, o.Background);

        // Fixed framing from the bind pose so frames line up.
        var bindTris = Pose(c, null, 0);
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        foreach (var t in bindTris) foreach (var p in t.P) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        float extent = Math.Max(max.Y - min.Y, Math.Max(max.X - min.X, max.Z - min.Z)) * 1.18f;
        var center = (min + max) / 2;

        for (int f = 0; f < frames; f++)
        {
            float time = clip == null ? 0 : clip.Duration * f / frames;
            var tris = clip == null ? bindTris : Pose(c, clip, time);
            for (int v = 0; v < o.Views.Count; v++)
            {
                var cell = RenderCell(tris, c.Palette, o, o.Views[v], extent, center);
                sheet.Blit(cell, v * o.CellSize, f * o.CellSize);
            }
        }
        return sheet;
    }

    private struct Tri
    {
        public Vector3[] P;
        public Vector3 N;
        public byte Color;
    }

    private static List<Tri> Pose(GeneratedCharacter c, Animation.AnimationClip? clip, float time)
    {
        var (rot, tr) = clip == null ? c.Skeleton.BindPose() : clip.Sample(c.Skeleton, time);
        var world = c.Skeleton.ComputeWorld(rot, tr);
        var skin = c.Skeleton.ComputeSkinning(world);
        var tris = new List<Tri>();

        AddMesh(tris, c.Body, i => skin[c.Body.Joints[i]]);
        foreach (var slot in c.Slots)
        {
            if (!slot.ExportsItemMesh) continue;
            var m = Matrix4x4.CreateFromQuaternion(slot.LocalRotation) * Matrix4x4.CreateTranslation(slot.LocalPosition) * world[slot.Bone];
            AddMesh(tris, slot.ItemMesh!, _ => m);
        }
        return tris;
    }

    private static void AddMesh(List<Tri> tris, MeshData mesh, Func<int, Matrix4x4> matrixOf)
    {
        for (int t = 0; t < mesh.Indices.Count; t += 3)
        {
            int a = mesh.Indices[t], b = mesh.Indices[t + 1], d = mesh.Indices[t + 2];
            var m = matrixOf(a);
            tris.Add(new Tri
            {
                P = new[] { Vector3.Transform(mesh.Positions[a], m), Vector3.Transform(mesh.Positions[b], m), Vector3.Transform(mesh.Positions[d], m) },
                N = Vector3.Normalize(Vector3.TransformNormal(mesh.Normals[a], m)),
                Color = Palette.IndexOfUv(mesh.Uvs[a]),
            });
        }
    }

    private static Image RenderCell(List<Tri> tris, Palette palette, PreviewOptions o, string view, float extent, Vector3 center)
    {
        int ss = Math.Max(1, o.Supersample);
        int size = o.CellSize * ss;
        var (yaw, pitch) = view switch
        {
            "front" => (0f, 8f),
            "back" => (180f, 8f),
            "side" or "left" => (90f, 8f),
            "right" => (-90f, 8f),
            "threequarter" or "34" => (35f, 18f),
            _ => throw new ArgumentException($"Unknown view '{view}' (use: {string.Join(", ", ViewNames)})"),
        };
        const float deg = MathF.PI / 180f;
        var viewM = Matrix4x4.CreateTranslation(-center) *
                    Matrix4x4.CreateRotationY(-yaw * deg) *
                    Matrix4x4.CreateRotationX(pitch * deg);
        float scale = size / extent;
        var light = Vector3.Normalize(new Vector3(-0.35f, 0.65f, 0.68f));

        var color = new Image(size, size, o.Background);
        var depth = new float[size * size];
        for (int i = 0; i < depth.Length; i++) depth[i] = float.NegativeInfinity;

        var sp = new Vector3[3];
        foreach (var t in tris)
        {
            var n = Vector3.Normalize(Vector3.TransformNormal(t.N, viewM));
            if (n.Z <= 1e-4f) continue; // back-facing
            for (int k = 0; k < 3; k++)
            {
                var v = Vector3.Transform(t.P[k], viewM);
                sp[k] = new Vector3(size / 2f + v.X * scale, size / 2f - v.Y * scale, v.Z);
            }
            float shade = 0.45f + 0.55f * Math.Max(0, Vector3.Dot(n, light));
            var baseCol = palette[t.Color].ToVector3() * shade;
            byte r = ToByte(baseCol.X), g = ToByte(baseCol.Y), b = ToByte(baseCol.Z);

            float area = Edge(sp[0], sp[1], sp[2]);
            if (Math.Abs(area) < 1e-6f) continue;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(sp[0].X, Math.Min(sp[1].X, sp[2].X))));
            int x1 = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(sp[0].X, Math.Max(sp[1].X, sp[2].X))));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(sp[0].Y, Math.Min(sp[1].Y, sp[2].Y))));
            int y1 = Math.Min(size - 1, (int)Math.Ceiling(Math.Max(sp[0].Y, Math.Max(sp[1].Y, sp[2].Y))));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    var p = new Vector3(x + 0.5f, y + 0.5f, 0);
                    float w0 = Edge(sp[1], sp[2], p) / area, w1 = Edge(sp[2], sp[0], p) / area, w2 = 1 - w0 - w1;
                    if (w0 < 0 || w1 < 0 || w2 < 0) continue;
                    float z = w0 * sp[0].Z + w1 * sp[1].Z + w2 * sp[2].Z;
                    int idx = y * size + x;
                    if (z <= depth[idx]) continue;
                    depth[idx] = z;
                    color.Pixels[idx * 4] = r; color.Pixels[idx * 4 + 1] = g; color.Pixels[idx * 4 + 2] = b; color.Pixels[idx * 4 + 3] = 255;
                }
        }

        // Silhouette outline: covered pixels next to background get darkened.
        int thick = ss;
        var outlined = (byte[])color.Pixels.Clone();
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                int idx = y * size + x;
                if (float.IsNegativeInfinity(depth[idx])) continue;
                bool edge = false;
                for (int dy = -thick; dy <= thick && !edge; dy++)
                    for (int dx = -thick; dx <= thick && !edge; dx++)
                    {
                        int nx = x + dx, ny = y + dy;
                        if (nx < 0 || ny < 0 || nx >= size || ny >= size || float.IsNegativeInfinity(depth[ny * size + nx])) edge = true;
                    }
                if (edge)
                    for (int k = 0; k < 3; k++) outlined[idx * 4 + k] = (byte)(color.Pixels[idx * 4 + k] * 0.35f);
            }
        Buffer.BlockCopy(outlined, 0, color.Pixels, 0, outlined.Length);
        return ss > 1 ? color.Downsample(ss) : color;
    }

    private static float Edge(Vector3 a, Vector3 b, Vector3 p) => (b.X - a.X) * (p.Y - a.Y) - (b.Y - a.Y) * (p.X - a.X);

    private static byte ToByte(float v) => (byte)Math.Max(0, Math.Min(255, (int)(v * 255 + 0.5f)));
}
