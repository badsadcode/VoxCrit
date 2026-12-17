using System;
using System.Numerics;
using VoxCrit.Generation;
using static VoxCrit.Rigging.HumanoidRig;

namespace VoxCrit.Animation;

/// <summary>
/// Animations generated from the body's proportions, so a short-legged character gets a shorter
/// stride instead of a stretched copy of someone else's walk.
///
/// The bind pose is an A-pose; both clips first lower the arms towards the body (<see cref="ArmsDown"/>).
///
/// Angle conventions (bind pose has identity rotations, legs point straight down):
///   rotation about +X by a positive angle swings a hanging limb BACKWARDS (towards -Z);
///   rotation about +X by a positive angle tips an upright bone FORWARDS (towards +Z).
/// </summary>
public static class ProceduralAnimations
{
    private const int KeysPerSecond = 30;

    /// <summary>How far the arms come down from the A-pose (radians); they end ~8° away from the body.</summary>
    private static readonly float ArmsDown = (Anatomy.ArmAngleDegrees - 8f) * MathF.PI / 180f;

    public static AnimationClip Idle(GeneratedCharacter c)
    {
        const float duration = 3f;
        return Bake(c, "idle", duration, 0f, phase =>
        {
            float w = 2 * MathF.PI * phase; // one breath per loop
            var pose = new Pose(c);
            pose.Rot[Chest] = RotX(0.025f * MathF.Sin(w));
            pose.Rot[Spine] = RotX(0.01f * MathF.Sin(w));
            pose.Rot[Neck] = RotX(-0.02f * MathF.Sin(w));
            pose.Rot[Head] = RotY(0.06f * MathF.Sin(w * 1 + 1.3f)); // a slow glance; integer harmonic keeps the loop seamless
            float sway = 0.03f * MathF.Sin(w);
            pose.Rot[LeftUpperArm] = Mul(RotZ(-ArmsDown), RotX(sway));
            pose.Rot[RightUpperArm] = Mul(RotZ(ArmsDown), RotX(-sway));
            pose.Rot[LeftLowerArm] = RotX(-0.08f);
            pose.Rot[RightLowerArm] = RotX(-0.08f);
            pose.HipsOffset = new Vector3(0, -0.006f * c.Spec.Height * (1 - MathF.Cos(w)) * 0.5f, 0);
            return pose;
        });
    }

    public static AnimationClip Walk(GeneratedCharacter c)
    {
        float legLen = c.Anatomy.HipY * c.VoxelSize; // hip joint to sole
        const float legSwing = 0.45f;           // radians, thigh amplitude
        const float knee = 0.75f, armSwing = 0.4f;

        // A full cycle (two steps) covers ~4 * L * sin(A). Pick the duration so ground speed
        // scales with leg length (about 1.4 m/s for a 0.9 m leg).
        float cycleDistance = 4f * legLen * MathF.Sin(legSwing);
        float speed = 1.4f * MathF.Sqrt(legLen / 0.9f);
        float duration = MathF.Max(0.6f, cycleDistance / speed);

        return Bake(c, "walk", duration, cycleDistance / duration, phase =>
        {
            float w = 2 * MathF.PI * phase;
            float sinW = MathF.Sin(w), cosW = MathF.Cos(w);
            var pose = new Pose(c);

            // Legs: left leg forward when sin > 0 (negative X rotation = forward).
            float thighL = -legSwing * sinW, thighR = legSwing * sinW;
            // The knee bends most while the leg swings forward (cos > 0 for the left leg).
            float kneeL = 0.08f + knee * MathF.Max(0, cosW);
            float kneeR = 0.08f + knee * MathF.Max(0, -cosW);
            pose.Rot[LeftUpperLeg] = RotX(thighL);
            pose.Rot[RightUpperLeg] = RotX(thighR);
            pose.Rot[LeftLowerLeg] = RotX(kneeL);
            pose.Rot[RightLowerLeg] = RotX(kneeR);
            // Keep the feet roughly flat on the ground.
            pose.Rot[LeftFoot] = RotX(-(thighL + kneeL) * 0.8f);
            pose.Rot[RightFoot] = RotX(-(thighR + kneeR) * 0.8f);

            // Pelvis drops when the legs are spread so the stance foot stays on the ground.
            float stanceAngle = MathF.Max(MathF.Abs(thighL), MathF.Abs(thighR));
            float drop = legLen * (1 - MathF.Cos(stanceAngle));
            pose.HipsOffset = new Vector3(0, -drop, 0);
            pose.Rot[Hips] = RotY(-0.08f * sinW);
            pose.Rot[Spine] = Mul(RotX(0.04f), RotY(0.06f * sinW));
            pose.Rot[Chest] = RotY(0.06f * sinW);
            pose.Rot[Head] = RotY(0.04f * sinW); // keep looking ahead
            pose.Rot[Neck] = RotX(-0.04f);

            // Arms counter-swing; elbows bend more when the arm is in front.
            float armL = armSwing * sinW, armR = -armSwing * sinW;
            pose.Rot[LeftUpperArm] = Mul(RotZ(-ArmsDown), RotX(armL));
            pose.Rot[RightUpperArm] = Mul(RotZ(ArmsDown), RotX(armR));
            pose.Rot[LeftLowerArm] = RotX(-(0.15f + 0.35f * MathF.Max(0, -sinW)));
            pose.Rot[RightLowerArm] = RotX(-(0.15f + 0.35f * MathF.Max(0, sinW)));
            return pose;
        });
    }

    // ------------------------------------------------------------------ helpers

    private sealed class Pose
    {
        public readonly Quaternion[] Rot;
        public Vector3 HipsOffset;

        public Pose(GeneratedCharacter c)
        {
            Rot = new Quaternion[c.Skeleton.Bones.Count];
            for (int i = 0; i < Rot.Length; i++) Rot[i] = Quaternion.Identity;
        }
    }

    private static AnimationClip Bake(GeneratedCharacter c, string name, float duration, float speed, Func<float, Pose> poseAt)
    {
        int keys = Math.Max(2, (int)Math.Round(duration * KeysPerSecond)) + 1;
        int bones = c.Skeleton.Bones.Count;
        var clip = new AnimationClip
        {
            Name = name, Duration = duration, Times = new float[keys],
            Rotations = new Quaternion[]?[bones], HipsTranslation = new Vector3[keys],
            SpeedMetersPerSecond = speed,
        };
        var animated = new bool[bones];
        var samples = new Pose[keys];
        for (int k = 0; k < keys; k++)
        {
            float phase = k == keys - 1 ? 0f : (float)k / (keys - 1); // last key == first key
            clip.Times[k] = duration * k / (keys - 1);
            samples[k] = poseAt(phase);
            for (int b = 0; b < bones; b++) if (samples[k].Rot[b] != Quaternion.Identity) animated[b] = true;
            clip.HipsTranslation[k] = c.Skeleton.LocalBindTranslation(0) + samples[k].HipsOffset;
        }
        for (int b = 0; b < bones; b++)
        {
            if (!animated[b]) continue;
            var arr = new Quaternion[keys];
            for (int k = 0; k < keys; k++)
            {
                var q = Quaternion.Normalize(samples[k].Rot[b]);
                // Keep consecutive keys in the same hemisphere so LINEAR interpolation takes the short path.
                if (k > 0 && Quaternion.Dot(arr[k - 1], q) < 0) q = -q;
                arr[k] = q;
            }
            clip.Rotations[b] = arr;
        }
        return clip;
    }

    private static Quaternion RotX(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitX, a);
    private static Quaternion RotY(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitY, a);
    private static Quaternion RotZ(float a) => Quaternion.CreateFromAxisAngle(Vector3.UnitZ, a);
    /// <summary>Apply a, then b.</summary>
    private static Quaternion Mul(Quaternion a, Quaternion b) => Quaternion.Concatenate(a, b);
}
