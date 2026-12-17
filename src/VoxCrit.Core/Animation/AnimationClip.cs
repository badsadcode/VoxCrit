using System;
using System.Numerics;
using VoxCrit.Rigging;

namespace VoxCrit.Animation;

/// <summary>
/// A baked, looping clip: per-bone local rotations sampled at fixed times, plus the Hips translation.
/// Exported to glTF with LINEAR interpolation. The last key equals the first so loops are seamless.
/// </summary>
public sealed class AnimationClip
{
    public string Name = "";
    public float Duration;
    public float[] Times = Array.Empty<float>();
    /// <summary>[bone][key] local rotation. A null entry means the bone stays at rest.</summary>
    public Quaternion[]?[] Rotations = Array.Empty<Quaternion[]?>();
    /// <summary>[key] absolute local translation of the Hips (root) bone.</summary>
    public Vector3[] HipsTranslation = Array.Empty<Vector3>();
    public bool Loop = true;
    /// <summary>For locomotion: ground speed (m/s) at which the feet don't slide. 0 for in-place clips.</summary>
    public float SpeedMetersPerSecond;

    /// <summary>Samples local rotations and translations at time t (seconds, wrapped for loops).</summary>
    public (Quaternion[] Rotations, Vector3[] Translations) Sample(Skeleton skeleton, float t)
    {
        var (rot, tr) = skeleton.BindPose();
        if (Times.Length == 0) return (rot, tr);
        if (Loop && Duration > 0) { t %= Duration; if (t < 0) t += Duration; }
        t = Math.Max(Times[0], Math.Min(Times[Times.Length - 1], t));

        int k = 0;
        while (k < Times.Length - 2 && Times[k + 1] < t) k++;
        float span = Times[k + 1] - Times[k];
        float a = span > 0 ? (t - Times[k]) / span : 0;

        for (int b = 0; b < Rotations.Length; b++)
        {
            var keys = Rotations[b];
            if (keys != null) rot[b] = Quaternion.Slerp(keys[k], keys[k + 1], a);
        }
        if (HipsTranslation.Length > 0) tr[0] = Vector3.Lerp(HipsTranslation[k], HipsTranslation[k + 1], a);
        return (rot, tr);
    }
}
