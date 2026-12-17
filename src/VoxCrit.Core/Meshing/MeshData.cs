using System.Collections.Generic;
using System.Numerics;

namespace VoxCrit.Meshing;

/// <summary>
/// Triangle mesh with one bone per vertex (rigid skinning). Colours come from the palette texture via UVs.
/// </summary>
public sealed class MeshData
{
    public List<Vector3> Positions { get; } = new();
    public List<Vector3> Normals { get; } = new();
    public List<Vector2> Uvs { get; } = new();
    public List<byte> Joints { get; } = new();
    public List<int> Indices { get; } = new();

    public int VertexCount => Positions.Count;
    public int TriangleCount => Indices.Count / 3;

    public void AddQuad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Vector2 uv, byte joint)
    {
        int i = Positions.Count;
        Positions.Add(a); Positions.Add(b); Positions.Add(c); Positions.Add(d);
        for (int k = 0; k < 4; k++) { Normals.Add(normal); Uvs.Add(uv); Joints.Add(joint); }
        // CCW when seen from the side the normal points to (glTF front faces).
        Indices.Add(i); Indices.Add(i + 1); Indices.Add(i + 2);
        Indices.Add(i); Indices.Add(i + 2); Indices.Add(i + 3);
    }

    /// <summary>Appends another mesh transformed by <paramref name="transform"/>, binding every vertex to <paramref name="joint"/>.</summary>
    public void Append(MeshData other, Matrix4x4 transform, byte joint)
    {
        int baseIndex = Positions.Count;
        for (int i = 0; i < other.VertexCount; i++)
        {
            Positions.Add(Vector3.Transform(other.Positions[i], transform));
            Normals.Add(Vector3.Normalize(Vector3.TransformNormal(other.Normals[i], transform)));
            Uvs.Add(other.Uvs[i]);
            Joints.Add(joint);
        }
        foreach (var idx in other.Indices) Indices.Add(baseIndex + idx);
    }

    public (Vector3 Min, Vector3 Max) Bounds()
    {
        var min = new Vector3(float.MaxValue); var max = new Vector3(float.MinValue);
        foreach (var p in Positions) { min = Vector3.Min(min, p); max = Vector3.Max(max, p); }
        return (min, max);
    }
}
