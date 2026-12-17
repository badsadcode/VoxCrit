using System;
using System.Collections.Generic;

namespace VoxCrit.Util;

/// <summary>
/// Deterministic random generator (SplitMix64).
/// We never use System.Random: its algorithm differs between .NET, Mono (Unity) and future runtimes,
/// and a seed must give the same character everywhere.
/// </summary>
public sealed class Rng
{
    private ulong _state;

    public Rng(ulong seed) { _state = seed; }

    public ulong NextU64()
    {
        ulong z = (_state += 0x9E3779B97F4A7C15UL);
        z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
        z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
        return z ^ (z >> 31);
    }

    /// <summary>Uniform double in [0, 1).</summary>
    public double NextDouble() => (NextU64() >> 11) * (1.0 / 9007199254740992.0);

    public float Range(float min, float max) => min + (float)NextDouble() * (max - min);

    /// <summary>Uniform int in [0, count).</summary>
    public int Next(int count) => (int)(NextU64() % (ulong)count);

    public bool Chance(double p) => NextDouble() < p;

    public T Pick<T>(IReadOnlyList<T> items) => items[Next(items.Count)];

    /// <summary>Derives an independent seed from a base seed and an index (used for batches).</summary>
    public static ulong Derive(ulong seed, ulong index)
    {
        var r = new Rng(seed ^ (index * 0xD1B54A32D192ED03UL + 0x632BE59BD9B4E019UL));
        return r.NextU64();
    }
}
