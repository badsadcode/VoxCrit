using System.Collections.Generic;

namespace VoxCrit.Voxels;

public readonly struct Voxel
{
    public readonly byte Color; // palette index, 0 = empty
    public readonly byte Bone;  // skeleton bone index the voxel is rigidly bound to

    public Voxel(byte color, byte bone) { Color = color; Bone = bone; }
}

/// <summary>
/// Sparse voxel volume used while building a character. Coordinates are integer voxel cells;
/// cell (x,y,z) covers [x,x+1] x [y,y+1] x [z,z+1] in voxel units. Characters are built with x
/// centred on 0, feet at y = 0 and the face pointing to +Z (glTF forward).
/// </summary>
public sealed class VoxelVolume
{
    private readonly Dictionary<(int, int, int), Voxel> _cells = new();

    public int Count => _cells.Count;

    public IEnumerable<KeyValuePair<(int X, int Y, int Z), Voxel>> Cells
    {
        get { foreach (var kv in _cells) yield return new KeyValuePair<(int, int, int), Voxel>(kv.Key, kv.Value); }
    }

    public void Set(int x, int y, int z, byte color, byte bone)
    {
        if (color == PaletteSlot.Empty) _cells.Remove((x, y, z));
        else _cells[(x, y, z)] = new Voxel(color, bone);
    }

    public bool TryGet(int x, int y, int z, out Voxel voxel) => _cells.TryGetValue((x, y, z), out voxel);

    public bool Has(int x, int y, int z) => _cells.ContainsKey((x, y, z));

    public void Remove(int x, int y, int z) => _cells.Remove((x, y, z));

    /// <summary>Fills the half-open box [x0,x1) x [y0,y1) x [z0,z1).</summary>
    public void FillBox(int x0, int y0, int z0, int x1, int y1, int z1, byte color, byte bone)
    {
        for (int x = x0; x < x1; x++)
            for (int y = y0; y < y1; y++)
                for (int z = z0; z < z1; z++)
                    Set(x, y, z, color, bone);
    }

    /// <summary>Changes the colour of an existing voxel, keeping its bone. No-op on empty cells.</summary>
    public void Recolor(int x, int y, int z, byte color)
    {
        if (_cells.TryGetValue((x, y, z), out var v)) _cells[(x, y, z)] = new Voxel(color, v.Bone);
    }

    /// <summary>Sets a voxel only if the cell is empty.</summary>
    public bool SetIfEmpty(int x, int y, int z, byte color, byte bone)
    {
        if (_cells.ContainsKey((x, y, z))) return false;
        Set(x, y, z, color, bone);
        return true;
    }

    public bool TryGetBounds(out (int X, int Y, int Z) min, out (int X, int Y, int Z) max)
    {
        min = (int.MaxValue, int.MaxValue, int.MaxValue);
        max = (int.MinValue, int.MinValue, int.MinValue);
        if (_cells.Count == 0) return false;
        foreach (var k in _cells.Keys)
        {
            if (k.Item1 < min.X) min.X = k.Item1; if (k.Item1 > max.X) max.X = k.Item1;
            if (k.Item2 < min.Y) min.Y = k.Item2; if (k.Item2 > max.Y) max.Y = k.Item2;
            if (k.Item3 < min.Z) min.Z = k.Item3; if (k.Item3 > max.Z) max.Z = k.Item3;
        }
        return true;
    }
}
