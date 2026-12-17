using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Spec;
using VoxCrit.Voxels;
using static VoxCrit.Rigging.HumanoidRig;

namespace VoxCrit.Generation;

/// <summary>
/// Hair, beards and clothing. Layers wrap the body as shells (thickness given in metres, so a jacket is
/// as thick as a jacket at every resolution); accessories are extra solid shapes (ponytails, full beards).
/// </summary>
public static class Wardrobe
{
    public static (List<Layer> LayersOutermostFirst, List<Shape> Accessories) Build(
        ResolvedSpec r, Anatomy a, float voxelSize, ValueNoise noise)
    {
        var layers = new List<Layer>();
        var acc = new List<Shape>();
        float hh = a.HH;
        float M(float metres) => metres / voxelSize; // metres -> voxels
        float N(Vector3 p, float scale) => noise.Sample(p / Math.Max(0.5f, scale));

        // ------------------------------------------------------------------ face hair
        var hc = a.HeadCenter;
        float halfD = a.HeadD / 2;
        float Front(Vector3 p) => Math.Clamp((p.Z - hc.Z) / halfD, -1f, 1f);

        if (r.Beard != "none")
        {
            float top = r.Beard == "full" ? a.NoseBottomY - 0.03f * hh : a.MouthY + 0.08f * hh;
            if (r.Beard == "stubble" || r.Beard == "short" || r.Beard == "full")
            {
                bool paint = r.Beard == "stubble";
                float baseT = r.Beard == "full" ? 0.14f * hh : 0.06f * hh;
                float varT = r.Beard == "full" ? 0.2f * hh : 0.1f * hh;
                layers.Add(new Layer("beard", paint ? Mat.Stubble : Mat.Hair, pr =>
                {
                    if (pr.Bone != Head || pr.P.Y > top || Front(pr.P) < -0.15f) return -1;
                    return paint ? 0 : baseT + varT * N(pr.P, 0.2f * hh);
                }));
            }
            if (r.Beard == "full")
                acc.Add(Shape.Ellipsoid(new Vector3(0, a.H - 1.1f * hh, a.HeadD * 0.28f), new Vector3(a.HeadW * 0.34f, 0.3f * hh, 0.22f * hh), Head)
                    .WithMaterial(Mat.Hair).WithNoise(0.12f * hh, 0.22f * hh));
            if (r.Beard == "full" || r.Beard == "mustache")
                acc.Add(Shape.Box(new Vector3(0, a.NoseBottomY - 0.06f * hh, halfD + 0.03f * hh),
                        new Vector3(0.24f * hh, Math.Max(0.55f, 0.06f * hh), Math.Max(0.5f, 0.07f * hh)), 0.03f * hh, Head)
                    .WithMaterial(Mat.Hair));
        }

        // ------------------------------------------------------------------ hair
        if (r.Hair != "bald")
        {
            bool isLong = r.Hair == "long";
            float side = isLong ? -0.45f * hh : -0.12f * hh;
            float back = isLong ? -0.5f * hh : -0.38f * hh;
            float frontLine = (a.EyeY - hc.Y) + 0.3f * hh;
            var (baseT, varT, scale) = r.Hair switch
            {
                "messy" => (0.08f, 0.16f, 0.17f),
                "ponytail" or "bun" => (0.07f, 0.06f, 0.25f),
                "mohawk" => (0.42f, 0.12f, 0.2f),
                _ => (0.06f, 0.08f, 0.24f),
            };
            float mohawkHalf = Math.Max(0.6f, 0.13f * a.HeadW);
            layers.Add(new Layer("hair", Mat.Hair, pr =>
            {
                if (pr.Bone != Head) return -1;
                var q = pr.P - hc;
                if (r.Hair == "mohawk" && (Math.Abs(q.X) > mohawkHalf || q.Y < -0.2f * hh)) return -1;
                float f = Front(pr.P);
                float fringe = (N(pr.P, 0.15f * hh) - 0.5f) * 0.14f * hh; // jagged bangs
                float line = f >= 0
                    ? Lerp(side, frontLine + fringe, SmoothStep(0.15f, 0.65f, f))
                    : Lerp(side, back, SmoothStep(0.1f, 0.6f, -f));
                if (q.Y < line) return -1;
                // Lie flatter over the forehead so the fringe never hides the face.
                float flatten = 1f - 0.6f * SmoothStep(0.3f, 0.9f, f);
                return (baseT + varT * N(pr.P, scale * hh)) * hh * flatten;
            }));

            if (isLong)
                acc.Add(Shape.Box(new Vector3(0, a.H - 0.8f * hh, -halfD - 0.02f * hh), new Vector3(a.HeadW * 0.5f, 0.5f * hh, 0.13f * hh), 0.1f * hh, Head)
                    .WithMaterial(Mat.Hair).WithNoise(0.1f * hh, 0.25f * hh));
            if (r.Hair == "ponytail")
                acc.Add(Shape.Cone(new Vector3(0, a.H - 0.28f * hh, -halfD - 0.02f * hh), new Vector3(0, a.H - 1.1f * hh, -halfD - 0.3f * hh),
                    0.16f * hh, 0.09f * hh, Head).WithMaterial(Mat.Hair).WithNoise(0.05f * hh, 0.2f * hh));
            if (r.Hair == "bun")
                acc.Add(Shape.Sphere(new Vector3(0, a.H - 0.02f * hh, -0.3f * hh), 0.24f * hh, Head)
                    .WithMaterial(Mat.Hair).WithNoise(0.05f * hh, 0.2f * hh));
        }

        float u = a.U;
        // ------------------------------------------------------------------ clothing
        static bool Torso(byte b) => b == Hips || b == Spine || b == Chest;
        static bool Either(byte b, byte l, byte rr) => b == l || b == rr;
        bool adventurer = r.Outfit == "adventurer";
        bool baseOutfit = r.Outfit == "base";
        float soleTop = Math.Max(1f, a.FootH * 0.3f);

        if (adventurer)
        {
            float open = a.ShoulderHalfW * 0.16f;
            float neckOpen = Math.Max(0.6f, 0.12f * u);
            layers.Add(new Layer("jacket", Mat.Jacket, pr =>
            {
                bool front = pr.P.Z > 0;
                float wrinkle = (N(pr.P, 0.3f * u) - 0.5f) * M(0.012f);
                if (pr.Bone == Neck)
                    return pr.Along < 0.5f && !(front && Math.Abs(pr.P.X) < neckOpen) ? M(0.075f) : -1; // collar
                if (Torso(pr.Bone))
                {
                    if (pr.P.Y < a.BeltY - 0.4f * u) return -1;
                    if (front && Math.Abs(pr.P.X) < open) return -1; // open front shows the shirt
                    return M(0.045f) + wrinkle;
                }
                if (Either(pr.Bone, LeftUpperArm, RightUpperArm)) return M(0.04f) + wrinkle;
                if (Either(pr.Bone, LeftLowerArm, RightLowerArm))
                    return pr.Along > 0.82f ? -1 : pr.Along > 0.73f ? M(0.075f) : M(0.035f) + wrinkle; // rolled cuff
                return -1;
            }));
            layers.Add(new Layer("gloves", Mat.Glove, pr =>
            {
                if (Either(pr.Bone, LeftHand, RightHand)) return pr.Along < 0.6f ? M(0.015f) : -1; // fingerless
                if (Either(pr.Bone, LeftLowerArm, RightLowerArm) && pr.Along > 0.9f) return M(0.035f);
                return -1;
            }));
        }

        if (!baseOutfit)
        {
            float beltHalf = Math.Max(0.5f, 0.07f * u);
            layers.Add(new Layer("belt", Mat.Belt, pr => Torso(pr.Bone) && Math.Abs(pr.P.Y - a.BeltY) <= beltHalf ? M(0.045f) : -1));

            float shoeTop = adventurer ? 0.6f : 0.9f;
            layers.Add(new Layer(adventurer ? "boots" : "shoes", Mat.Shoes, pr =>
            {
                if (Either(pr.Bone, LeftFoot, RightFoot)) return M(adventurer ? 0.04f : 0.025f);
                if (Either(pr.Bone, LeftLowerLeg, RightLowerLeg) && pr.Along >= shoeTop)
                    return adventurer && pr.Along < shoeTop + 0.07f ? M(0.075f) : M(adventurer ? 0.04f : 0.025f);
                return -1;
            }) { MaterialAt = pr => pr.P.Y < soleTop ? Mat.Sole : Mat.Shoes });

            float pantsEnd = adventurer ? 0.62f : 0.93f;
            layers.Add(new Layer("pants", Mat.Pants, pr =>
            {
                if (Torso(pr.Bone)) return pr.P.Y <= a.BeltY + 0.05f * u ? M(0.028f) : -1;
                if (Either(pr.Bone, LeftUpperLeg, RightUpperLeg)) return M(0.028f);
                if (Either(pr.Bone, LeftLowerLeg, RightLowerLeg) && pr.Along <= pantsEnd)
                    return !adventurer && pr.Along > pantsEnd - 0.07f ? M(0.045f) : M(0.028f); // hem
                return -1;
            }));

            bool longSleeves = adventurer || r.Sleeves == "long";
            layers.Add(new Layer("shirt", Mat.Shirt, pr =>
            {
                if (Torso(pr.Bone)) return pr.P.Y > a.BeltY - 0.1f * u ? M(0.02f) : -1;
                if (Either(pr.Bone, LeftUpperArm, RightUpperArm))
                {
                    if (longSleeves) return M(0.02f);
                    return pr.Along > 0.6f ? -1 : pr.Along > 0.5f ? M(0.045f) : M(0.025f); // short sleeve with hem
                }
                if (longSleeves && Either(pr.Bone, LeftLowerArm, RightLowerArm) && pr.Along <= 0.93f)
                    return pr.Along > 0.85f ? M(0.04f) : M(0.02f);
                return -1;
            }));
        }
        else
        {
            layers.Add(new Layer("underwear", Mat.Underwear, pr =>
            {
                if (pr.Bone == Hips && pr.P.Y < a.BeltY) return 0; // painted on, no bulk
                if (Either(pr.Bone, LeftUpperLeg, RightUpperLeg) && pr.Along < 0.3f) return 0;
                if (r.Bust > 0.05f && Torso(pr.Bone) && pr.P.Y - a.BustY <= a.BustR * 0.55f && a.BustY - pr.P.Y <= a.BustR * 0.8f) return 0;
                return -1;
            }));
        }

        return (layers, acc);
    }

    private static float Lerp(float a, float b, float t) => a + (b - a) * t;

    private static float SmoothStep(float e0, float e1, float x)
    {
        float t = Math.Clamp((x - e0) / (e1 - e0), 0f, 1f);
        return t * t * (3 - 2 * t);
    }
}
