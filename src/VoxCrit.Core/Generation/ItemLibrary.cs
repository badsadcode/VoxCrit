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
    public static MeshData Build(string itemId, float voxelSize, ValueNoise noise)
    {
        switch (itemId)
        {
            case "sword": return Sword(voxelSize, noise);
            default: throw new ArgumentException($"Unknown item '{itemId}'");
        }
    }

    private static int Odd(int n) => (n & 1) == 1 ? n : n + 1;

    private static MeshData Sword(float s, ValueNoise noise)
    {
        var v = new VoxelVolume();
        int blade = VMath.Max(2, VMath.R(0.75f / s));
        int grip = VMath.Max(1, VMath.R(0.16f / s));
        int bladeW = Odd(VMath.Max(1, VMath.R(0.1f / s))); // chunky, readable at game-camera distance
        int guardW = Odd(VMath.Max(3, VMath.R(0.3f / s)));
        int halfBlade = bladeW / 2, halfGuard = guardW / 2;

        v.Set(0, 0, -1, Mat.Gold, 0); // pommel
        for (int z = 0; z < grip; z++) v.Set(0, 0, z, Mat.Leather, 0);
        // Grip, guard and pommel are 3 voxels thick on detailed characters so they don't vanish in the fist.
        int t = s < 0.06f ? 1 : 0;
        for (int x = -t; x <= t; x++)
        {
            for (int y = -halfGuard; y <= halfGuard; y++) v.Set(x, y, grip, Mat.MetalDark, 0);
            v.Set(x, 0, -1, Mat.Gold, 0);
        }
        int z0 = grip + 1;
        for (int z = z0; z < z0 + blade; z++)
        {
            bool tip = z == z0 + blade - 1 && bladeW >= 3;
            int hw = tip ? halfBlade - 1 : halfBlade;
            for (int y = -hw; y <= hw; y++)
            {
                bool fuller = bladeW >= 5 && y == 0 && z < z0 + blade - 2;
                v.Set(0, y, z, fuller ? Mat.MetalDark : Mat.Metal, 0);
            }
        }
        // Centre the grip on the origin.
        return GreedyMesher.Build(Shading.Apply(v, noise), s, new Vector3(-0.5f, -0.5f, -grip / 2f));
    }
}
