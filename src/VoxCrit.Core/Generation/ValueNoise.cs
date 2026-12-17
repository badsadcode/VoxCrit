using System;
using System.Numerics;

namespace VoxCrit.Generation;

/// <summary>Deterministic, seeded 3D value noise (no System.Random, same result on every runtime).</summary>
public sealed class ValueNoise
{
    private readonly uint _seed;

    public ValueNoise(ulong seed) { _seed = (uint)(seed ^ (seed >> 32)); }

    /// <summary>Hash of an integer lattice point, in [0, 1).</summary>
    public float Hash(int x, int y, int z)
    {
        unchecked
        {
            uint h = _seed;
            h ^= (uint)x * 0x8DA6B343u; h = (h << 13) | (h >> 19);
            h ^= (uint)y * 0xD8163841u; h = (h << 13) | (h >> 19);
            h ^= (uint)z * 0xCB1AB31Fu;
            h ^= h >> 16; h *= 0x7FEB352Du; h ^= h >> 15; h *= 0x846CA68Bu; h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    /// <summary>Smooth noise in [0, 1).</summary>
    public float Sample(Vector3 p)
    {
        int x0 = (int)MathF.Floor(p.X), y0 = (int)MathF.Floor(p.Y), z0 = (int)MathF.Floor(p.Z);
        float fx = S(p.X - x0), fy = S(p.Y - y0), fz = S(p.Z - z0);
        float L(float a, float b, float t) => a + (b - a) * t;
        float c00 = L(Hash(x0, y0, z0), Hash(x0 + 1, y0, z0), fx);
        float c10 = L(Hash(x0, y0 + 1, z0), Hash(x0 + 1, y0 + 1, z0), fx);
        float c01 = L(Hash(x0, y0, z0 + 1), Hash(x0 + 1, y0, z0 + 1), fx);
        float c11 = L(Hash(x0, y0 + 1, z0 + 1), Hash(x0 + 1, y0 + 1, z0 + 1), fx);
        return L(L(c00, c10, fy), L(c01, c11, fy), fz);
    }

    private static float S(float t) => t * t * (3 - 2 * t);
}
