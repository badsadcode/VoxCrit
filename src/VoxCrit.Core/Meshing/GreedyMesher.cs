using System.Numerics;
using VoxCrit.Voxels;

namespace VoxCrit.Meshing;

/// <summary>
/// Greedy mesher: merges coplanar faces of the same colour and bone into large quads.
///
/// A face is emitted when the neighbouring cell is empty OR belongs to a different bone. Faces between
/// bones are hidden while the character stands still, but close the segment ends when limbs bend.
/// </summary>
public static class GreedyMesher
{
    /// <param name="volume">Voxels to mesh.</param>
    /// <param name="voxelSize">Size of one voxel in metres.</param>
    /// <param name="offset">Offset in voxel units added before scaling (e.g. to centre an item's grip).</param>
    public static MeshData Build(VoxelVolume volume, float voxelSize, Vector3 offset = default)
    {
        var mesh = new MeshData();
        if (!volume.TryGetBounds(out var min, out var max)) return mesh;

        int sx = max.X - min.X + 1, sy = max.Y - min.Y + 1, sz = max.Z - min.Z + 1;
        var dims = new[] { sx, sy, sz };
        var keys = new int[sx * sy * sz]; // 0 = empty, else ((bone << 8) | colour) + 1
        foreach (var kv in volume.Cells)
        {
            var (x, y, z) = kv.Key;
            keys[Idx(x - min.X, y - min.Y, z - min.Z)] = ((kv.Value.Bone << 8) | kv.Value.Color) + 1;
        }

        int Idx(int x, int y, int z) => x + sx * (y + sy * z);
        int KeyAt(int[] p) =>
            p[0] < 0 || p[1] < 0 || p[2] < 0 || p[0] >= sx || p[1] >= sy || p[2] >= sz ? 0 : keys[Idx(p[0], p[1], p[2])];

        var origin = new Vector3(min.X, min.Y, min.Z) + offset;
        var pos = new int[3];
        var nb = new int[3];

        for (int d = 0; d < 3; d++)
        {
            int u = (d + 1) % 3, v = (d + 2) % 3;
            int du = dims[u], dv = dims[v];
            var mask = new int[du * dv];

            for (int sign = -1; sign <= 1; sign += 2)
            {
                var normal = Vector3.Zero;
                if (d == 0) normal.X = sign; else if (d == 1) normal.Y = sign; else normal.Z = sign;

                for (int slice = 0; slice < dims[d]; slice++)
                {
                    // Build the face mask for this slice.
                    for (int j = 0; j < dv; j++)
                        for (int i = 0; i < du; i++)
                        {
                            pos[d] = slice; pos[u] = i; pos[v] = j;
                            int k = KeyAt(pos);
                            int m = 0;
                            if (k != 0)
                            {
                                nb[0] = pos[0]; nb[1] = pos[1]; nb[2] = pos[2]; nb[d] += sign;
                                int n = KeyAt(nb);
                                if (n == 0 || (n - 1) >> 8 != (k - 1) >> 8) m = k;
                            }
                            mask[i + j * du] = m;
                        }

                    // Greedy merge rectangles of identical keys.
                    for (int j = 0; j < dv; j++)
                        for (int i = 0; i < du;)
                        {
                            int k = mask[i + j * du];
                            if (k == 0) { i++; continue; }
                            int w = 1;
                            while (i + w < du && mask[i + w + j * du] == k) w++;
                            int h = 1;
                            bool grow = true;
                            while (j + h < dv && grow)
                            {
                                for (int t = 0; t < w; t++)
                                    if (mask[i + t + (j + h) * du] != k) { grow = false; break; }
                                if (grow) h++;
                            }
                            for (int y = 0; y < h; y++)
                                for (int x = 0; x < w; x++) mask[i + x + (j + y) * du] = 0;

                            EmitQuad(mesh, d, u, v, sign, slice, i, j, w, h, k - 1, origin, voxelSize, normal);
                            i += w;
                        }
                }
            }
        }
        return mesh;
    }

    private static void EmitQuad(MeshData mesh, int d, int u, int v, int sign, int slice, int i, int j, int w, int h,
        int key, Vector3 origin, float s, Vector3 normal)
    {
        byte color = (byte)(key & 0xFF), bone = (byte)(key >> 8);
        float plane = sign > 0 ? slice + 1 : slice;

        Vector3 P(float a, float b)
        {
            var p = new float[3];
            p[d] = plane; p[u] = a; p[v] = b;
            return (new Vector3(p[0], p[1], p[2]) + origin) * s;
        }

        var c00 = P(i, j); var c10 = P(i + w, j); var c11 = P(i + w, j + h); var c01 = P(i, j + h);
        var uv = Palette.UvOf(color);
        // e_u x e_v = e_d for cyclic (d,u,v), so this order is CCW seen from +d.
        if (sign > 0) mesh.AddQuad(c00, c10, c11, c01, normal, uv, bone);
        else mesh.AddQuad(c00, c01, c11, c10, normal, uv, bone);
    }

    /// <summary>Adds an axis-aligned box (in voxel units) as 6 quads bound to one bone. Used for joint caps.</summary>
    public static void AddBox(MeshData mesh, Vector3 minVox, Vector3 maxVox, float s, byte color, byte bone)
    {
        var uv = Palette.UvOf(color);
        Vector3 a = minVox * s, b = maxVox * s;
        Vector3 V(float x, float y, float z) => new(x, y, z);
        // +X
        mesh.AddQuad(V(b.X, a.Y, a.Z), V(b.X, b.Y, a.Z), V(b.X, b.Y, b.Z), V(b.X, a.Y, b.Z), Vector3.UnitX, uv, bone);
        // -X
        mesh.AddQuad(V(a.X, a.Y, a.Z), V(a.X, a.Y, b.Z), V(a.X, b.Y, b.Z), V(a.X, b.Y, a.Z), -Vector3.UnitX, uv, bone);
        // +Y
        mesh.AddQuad(V(a.X, b.Y, a.Z), V(a.X, b.Y, b.Z), V(b.X, b.Y, b.Z), V(b.X, b.Y, a.Z), Vector3.UnitY, uv, bone);
        // -Y
        mesh.AddQuad(V(a.X, a.Y, a.Z), V(b.X, a.Y, a.Z), V(b.X, a.Y, b.Z), V(a.X, a.Y, b.Z), -Vector3.UnitY, uv, bone);
        // +Z
        mesh.AddQuad(V(a.X, a.Y, b.Z), V(b.X, a.Y, b.Z), V(b.X, b.Y, b.Z), V(a.X, b.Y, b.Z), Vector3.UnitZ, uv, bone);
        // -Z
        mesh.AddQuad(V(a.X, a.Y, a.Z), V(a.X, b.Y, a.Z), V(b.X, b.Y, a.Z), V(b.X, a.Y, a.Z), -Vector3.UnitZ, uv, bone);
    }
}
