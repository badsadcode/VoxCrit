using System;
using System.Numerics;
using VoxCrit.Meshing;
using VoxCrit.Util;
using VoxCrit.Voxels;

namespace VoxCrit.Generation;

/// <summary>
/// Procedural items. Items are generated in metres and voxelized at the character's voxel size,
/// so a sword stays sword-sized (and readable) at every resolution.
///
/// Item convention: origin = centre of the grip, the item points along +Z, its "up" is +Y.
/// </summary>
public static class ItemLibrary
{
    public static MeshData Build(string itemId, float voxelSize)
    {
        switch (itemId)
        {
            case "sword": return Sword(voxelSize);
            default: throw new ArgumentException($"Unknown item '{itemId}'");
        }
    }

    private static int Odd(int n) => (n & 1) == 1 ? n : n + 1;

    private static MeshData Sword(float s)
    {
        var v = new VoxelVolume();
        int blade = VMath.Max(2, VMath.R(0.75f / s));
        int grip = VMath.Max(1, VMath.R(0.14f / s));
        int bladeW = Odd(VMath.Max(1, VMath.R(0.06f / s)));
        int guardW = Odd(VMath.Max(3, VMath.R(0.22f / s)));
        int halfBlade = bladeW / 2, halfGuard = guardW / 2;

        v.Set(0, 0, -1, PaletteSlot.Gold, 0); // pommel
        for (int z = 0; z < grip; z++) v.Set(0, 0, z, PaletteSlot.Leather, 0);
        for (int y = -halfGuard; y <= halfGuard; y++) v.Set(0, y, grip, PaletteSlot.MetalDark, 0);
        int z0 = grip + 1;
        for (int z = z0; z < z0 + blade; z++)
        {
            bool tip = z == z0 + blade - 1 && bladeW >= 3;
            int hw = tip ? halfBlade - 1 : halfBlade;
            for (int y = -hw; y <= hw; y++)
            {
                bool fuller = bladeW >= 5 && y == 0 && z < z0 + blade - 2;
                v.Set(0, y, z, fuller ? PaletteSlot.MetalDark : PaletteSlot.Metal, 0);
            }
        }
        // Centre the grip on the origin.
        return GreedyMesher.Build(v, s, new Vector3(-0.5f, -0.5f, -grip / 2f));
    }
}
