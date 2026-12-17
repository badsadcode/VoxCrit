using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Spec;
using VoxCrit.Util;
using VoxCrit.Voxels;
using static VoxCrit.Rigging.HumanoidRig;

namespace VoxCrit.Generation;

/// <summary>
/// The body as smooth shapes, in voxel units (1 = one voxel), feet at y = 0, facing +Z, x centred on 0.
/// Proportions are measured in "heads" (HH = head height) so the same sliders work at every resolution.
/// The rest pose is an A-pose: arms angled down and out, legs straight.
///
/// Reference proportions: stylized, about 4.5 heads tall, oversized hands and feet.
/// </summary>
public sealed class Anatomy
{
    public const float ArmAngleDegrees = 24f;

    public float H;        // total height (top of head) in voxels
    public float HH;       // head height
    public float U;        // body unit (height / 4.4): body widths and clothing details use this
    public float HeadW, HeadD;
    public float ShoulderY, HipY, BeltY, KneeY, AnkleY, FootH, FootLen;
    public float ShoulderHalfW, WaistHalfW, HipHalfW, HipJointX;
    public float ChestY, ChestRZ, TorsoFrontAtBelt;
    public float ArmR, UpperArmLen, LowerArmLen, HandLen;
    public float EyeY, NoseBottomY, MouthY;
    public Vector3 HeadCenter;          // centre of the cranium
    public Vector3 ArmDirLeft;          // unit vector shoulder -> wrist, left arm
    public float BustY, BustR;

    /// <summary>Joint pivots per bone (voxel units).</summary>
    public Vector3[] Pivots = new Vector3[BoneNames.Length];
    /// <summary>Palm centre per side (0 = left, 1 = right).</summary>
    public Vector3[] PalmCenter = new Vector3[2];

    /// <summary>Skin-material shapes that make up the body (blended with a smooth union).</summary>
    public List<Shape> Body = new();
    /// <summary>Blend distance for the smooth union.</summary>
    public float Blend;

    public static Anatomy From(ResolvedSpec r)
    {
        var a = new Anatomy();
        float H = a.H = r.Resolution;
        float headsTall = VMath.Lerp(6.0f, 3.4f, r.HeadSize); // 0.4 → ~5 heads (+ hair): matches the concept sheets
        float hh = a.HH = H / headsTall;
        // Body unit: body widths scale with height, NOT head size, so headSize only changes the head.
        float u = a.U = H / 4.4f;
        float build = r.Build, muscle = r.Muscle;
        // Radii never drop below ~half a voxel, or thin limbs would vanish at low resolutions.
        float Min(float v) => Math.Max(v, 0.55f);

        a.Blend = Math.Max(0.5f, 0.08f * u);

        // ---------- vertical landmarks ----------
        a.FootH = Math.Max(1f, 0.045f * H);
        float neckLen = 0.26f * hh;
        a.ShoulderY = H - hh - neckLen;
        a.HipY = 0.6f * (H - hh);
        a.AnkleY = a.FootH * 0.85f;
        a.KneeY = a.AnkleY + 0.48f * (a.HipY - a.AnkleY);
        float torsoSpan = a.ShoulderY - a.HipY;
        a.BeltY = a.HipY + 0.18f * torsoSpan;

        // ---------- widths ----------
        a.ShoulderHalfW = u * VMath.Lerp(0.72f, 1.0f, r.Shoulders) * (0.95f + 0.15f * build) * (1f + 0.08f * muscle);
        a.WaistHalfW = a.ShoulderHalfW * VMath.Lerp(0.45f, 0.75f, r.Waist);
        a.HipHalfW = u * VMath.Lerp(0.48f, 0.8f, r.Hips) * (0.9f + 0.2f * build);
        a.HipJointX = a.HipHalfW * 0.48f;

        // ---------- head ----------
        float longHead = r.Head == "long" ? 0.88f : 1f;
        a.HeadW = 0.92f * hh * longHead;
        a.HeadD = 0.9f * hh;
        a.HeadCenter = new Vector3(0, H - 0.5f * hh, 0);
        a.EyeY = H - 0.47f * hh;
        float rounding = r.Head switch { "round" => 0.32f, "long" => 0.2f, _ => 0.14f } * hh;
        a.Body.Add(Shape.Box(a.HeadCenter, new Vector3(a.HeadW / 2, 0.5f * hh, a.HeadD / 2), rounding, Head));
        float jawDrop = r.Head == "long" ? 0.9f : 0.8f;
        a.Body.Add(Shape.Box(new Vector3(0, H - jawDrop * hh, 0.05f * hh), new Vector3(a.HeadW * 0.4f, 0.2f * hh, a.HeadD * 0.42f), 0.12f * hh, Head));
        // Ears.
        foreach (float sx in new[] { 1f, -1f })
            a.Body.Add(Shape.Box(new Vector3(sx * a.HeadW / 2, H - 0.52f * hh, -0.05f * hh), new Vector3(0.08f * hh, 0.13f * hh, 0.09f * hh), 0.04f * hh, Head));
        // Nose.
        var (nw, nh, nd) = r.Nose switch
        {
            "small" => (0.14f, 0.14f, 0.09f),
            "big" => (0.26f, 0.24f, 0.17f),
            _ => (0.2f, 0.17f, 0.12f),
        };
        float noseCy = a.EyeY - 0.2f * hh;
        a.NoseBottomY = noseCy - nh * hh / 2;
        a.MouthY = a.NoseBottomY - 0.13f * hh;
        a.Body.Add(Shape.Box(new Vector3(0, noseCy, a.HeadD / 2 + nd * hh / 2 - 0.05f * hh), new Vector3(nw, nh, nd) * hh / 2, 0.05f * hh, Head)
            .WithMaterial(Mat.Blush));

        // ---------- neck ----------
        float neckR = Min(u * 0.17f * (0.9f + 0.3f * muscle + 0.1f * build));
        var neckBase = new Vector3(0, a.ShoulderY - 0.15f * hh, -0.03f * hh);
        var neckTop = new Vector3(0, H - 0.75f * hh, -0.05f * hh);
        a.Body.Add(Shape.Cone(neckBase, neckTop, neckR * 1.05f, neckR, Neck));

        // ---------- torso (bone chosen by height) ----------
        a.ChestRZ = u * VMath.Lerp(0.29f, 0.4f, r.Chest) * (1f + 0.1f * muscle);
        a.ChestY = a.ShoulderY - 0.4f * u;
        a.Body.Add(Shape.Ellipsoid(new Vector3(0, a.ChestY, 0.02f * u), new Vector3(a.ShoulderHalfW * 0.88f, 0.48f * u, a.ChestRZ), Chest).AsTorso());
        a.Body.Add(Shape.Ellipsoid(new Vector3(0, a.ShoulderY - 0.08f * u, -0.03f * u), new Vector3(a.ShoulderHalfW * 0.6f, 0.2f * u, a.ChestRZ * 0.75f), Chest).AsTorso());
        float waistCy = (a.HipY + a.ChestY) / 2;
        float waistRZ = u * 0.29f;
        a.Body.Add(Shape.Ellipsoid(new Vector3(0, waistCy, 0), new Vector3(a.WaistHalfW, (a.ChestY - a.HipY) * 0.6f, waistRZ), Spine).AsTorso());
        a.Body.Add(Shape.Ellipsoid(new Vector3(0, a.HipY + 0.05f * u, -0.02f * u), new Vector3(a.HipHalfW, 0.42f * u, u * 0.32f), Hips).AsTorso());
        float glute = 0.8f + 0.4f * r.Hips;
        foreach (float sx in new[] { 1f, -1f })
            a.Body.Add(Shape.Ellipsoid(new Vector3(sx * a.HipHalfW * 0.45f, a.HipY - 0.05f * u, -0.2f * u), new Vector3(0.32f, 0.32f, 0.25f) * u * glute, Hips).AsTorso());
        if (r.Belly > 0.05f)
            a.Body.Add(Shape.Ellipsoid(new Vector3(0, waistCy - 0.12f * u, 0.24f * u * r.Belly),
                new Vector3(a.WaistHalfW * (0.85f + 0.25f * r.Belly), 0.55f * u * (0.7f + 0.5f * r.Belly), u * (0.3f + 0.3f * r.Belly)), Spine).AsTorso());
        a.TorsoFrontAtBelt = Math.Max(waistRZ, u * 0.36f) + (r.Belly > 0.05f ? u * 0.2f * r.Belly : 0);
        if (r.Bust > 0.05f)
        {
            a.BustR = u * 0.27f * MathF.Pow(r.Bust, 0.7f);
            a.BustY = a.ChestY - 0.12f * u;
            foreach (float sx in new[] { 1f, -1f })
                a.Body.Add(Shape.Ellipsoid(new Vector3(sx * a.ShoulderHalfW * 0.4f, a.BustY, a.ChestRZ * 0.55f), new Vector3(1f, 0.9f, 0.85f) * a.BustR, Chest).AsTorso());
        }

        a.Pivots[Hips] = new Vector3(0, a.HipY, 0);
        a.Pivots[Spine] = new Vector3(0, a.HipY + 0.28f * torsoSpan, 0);
        a.Pivots[Chest] = new Vector3(0, a.HipY + 0.6f * torsoSpan, 0);
        a.Pivots[Neck] = neckBase;
        a.Pivots[Head] = new Vector3(0, H - 0.9f * hh, -0.04f * hh);

        // ---------- arms (A-pose) ----------
        a.ArmR = Min(u * VMath.Lerp(0.17f, 0.23f, build) * (1f + 0.25f * muscle));
        a.UpperArmLen = 0.165f * H;
        a.LowerArmLen = 0.14f * H;
        a.HandLen = 0.12f * H;
        float ang = ArmAngleDegrees * MathF.PI / 180f;
        a.ArmDirLeft = new Vector3(MathF.Sin(ang), -MathF.Cos(ang), 0);
        for (int side = 0; side < 2; side++)
        {
            float sx = side == 0 ? 1 : -1;
            var dir = new Vector3(a.ArmDirLeft.X * sx, a.ArmDirLeft.Y, 0);
            byte up = side == 0 ? LeftUpperArm : RightUpperArm, low = side == 0 ? LeftLowerArm : RightLowerArm, hand = side == 0 ? LeftHand : RightHand;
            var shoulder = new Vector3(sx * (a.ShoulderHalfW - a.ArmR * 0.55f), a.ShoulderY - a.ArmR * 1.1f - 0.03f * u, 0);
            var elbow = shoulder + dir * a.UpperArmLen;
            var wrist = elbow + dir * a.LowerArmLen;
            a.Pivots[up] = shoulder; a.Pivots[low] = elbow; a.Pivots[hand] = wrist;

            float r0 = a.ArmR * (1f + 0.15f * muscle);
            a.Body.Add(Shape.Sphere(shoulder, a.ArmR * 1.1f * (1f + 0.2f * muscle), up).WithSegment(shoulder, elbow)); // deltoid / ball joint
            a.Body.Add(Shape.Cone(shoulder, elbow, r0, Min(a.ArmR * 0.82f), up));
            a.Body.Add(Shape.Cone(elbow, wrist, Min(a.ArmR * 0.88f * (1f + 0.1f * muscle)), Min(a.ArmR * 0.68f), low));

            // Oversized mitten hand with a thumb. Local Y runs along the arm (towards the fingers).
            var handRot = Quaternion.CreateFromAxisAngle(Vector3.UnitZ, sx * ang);
            var tip = wrist + dir * a.HandLen;
            var palm = wrist + dir * (a.HandLen * 0.5f);
            a.PalmCenter[side] = palm;
            var half = new Vector3(Math.Max(0.55f, u * 0.13f), a.HandLen * 0.5f, Math.Max(0.65f, u * 0.2f));
            a.Body.Add(Shape.Box(palm, half, Math.Min(half.X, half.Z) * 0.7f, hand).WithRotation(handRot).WithSegment(wrist, tip));
            var thumbA = wrist + dir * (a.HandLen * 0.2f) + new Vector3(0, 0, half.Z * 0.7f);
            var thumbB = wrist + dir * (a.HandLen * 0.55f) + new Vector3(-sx * half.X * 0.3f, 0, half.Z * 1.25f);
            a.Body.Add(Shape.Cone(thumbA, thumbB, Min(half.X * 0.85f), Min(half.X * 0.7f), hand).WithSegment(wrist, tip));
        }

        // ---------- legs ----------
        float thighR = Min(u * VMath.Lerp(0.32f, 0.4f, build) * (1f + 0.15f * muscle) * (0.9f + 0.2f * r.Hips));
        float kneeR = Min(thighR * 0.66f), ankleR = Min(kneeR * 0.68f);
        a.FootLen = 0.15f * H;
        float footHalfW = Math.Max(0.6f, u * 0.15f * (0.9f + 0.2f * build));
        for (int side = 0; side < 2; side++)
        {
            float sx = side == 0 ? 1 : -1;
            byte up = side == 0 ? LeftUpperLeg : RightUpperLeg, low = side == 0 ? LeftLowerLeg : RightLowerLeg, foot = side == 0 ? LeftFoot : RightFoot;
            var hip = new Vector3(sx * a.HipJointX, a.HipY, 0);
            var knee = new Vector3(sx * a.HipJointX, a.KneeY, 0);
            var ankle = new Vector3(sx * a.HipJointX, a.AnkleY, 0);
            a.Pivots[up] = hip; a.Pivots[low] = knee; a.Pivots[foot] = ankle;
            a.Body.Add(Shape.Cone(hip, knee, thighR, kneeR, up));
            a.Body.Add(Shape.Cone(knee, ankle, kneeR, ankleR, low));
            // Calf muscle.
            var calfC = knee + (ankle - knee) * 0.3f + new Vector3(0, 0, -kneeR * 0.35f);
            a.Body.Add(Shape.Ellipsoid(calfC, new Vector3(kneeR * 0.9f, (a.KneeY - a.AnkleY) * 0.3f, kneeR * 0.95f) * (1f + 0.15f * muscle), low)
                .WithSegment(knee, ankle));
            // Oversized foot: from a little behind the ankle to the toes. Bottom sits exactly on y = 0.
            float fh = a.FootH * 1.15f;
            var footC = new Vector3(sx * a.HipJointX, fh / 2, a.FootLen * 0.25f);
            a.Body.Add(Shape.Box(footC, new Vector3(footHalfW, fh / 2, a.FootLen / 2), Math.Min(footHalfW, fh / 2) * 0.6f, foot)
                .WithSegment(new Vector3(footC.X, 0, -a.FootLen * 0.25f), new Vector3(footC.X, 0, a.FootLen * 0.75f)));
        }

        return a;
    }

    /// <summary>Which torso bone owns a point at height y.</summary>
    public byte TorsoBone(float y) => y < Pivots[Spine].Y ? Hips : y < Pivots[Chest].Y ? Spine : Chest;
}
