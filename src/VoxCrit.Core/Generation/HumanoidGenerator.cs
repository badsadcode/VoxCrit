using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Animation;
using VoxCrit.Meshing;
using VoxCrit.Rigging;
using VoxCrit.Spec;
using VoxCrit.Util;
using VoxCrit.Voxels;
using static VoxCrit.Rigging.HumanoidRig;

namespace VoxCrit.Generation;

/// <summary>
/// Builds a humanoid. Pipeline:
///   anatomy (smooth shapes) → voxelize with clothing/hair layers → painted details → shading
///   → greedy mesh → skeleton → slots and items → animations.
/// Coordinates while building are voxel units: x centred on 0, feet on y = 0, facing +Z.
/// </summary>
public static class HumanoidGenerator
{
    public static GeneratedCharacter Generate(ResolvedSpec spec)
    {
        var anatomy = Anatomy.From(spec);
        float s = spec.Height / spec.Resolution;
        var noise = new ValueNoise(spec.Seed * 0x9E3779B97F4A7C15UL + 1);

        var (layers, accessories) = Wardrobe.Build(spec, anatomy, s, noise);
        var materials = Voxelizer.Build(anatomy, layers, accessories, noise);
        Details.Apply(materials, spec, anatomy);
        var volume = Shading.Apply(materials, noise);

        var skeleton = new Skeleton();
        for (int i = 0; i < BoneNames.Length; i++)
            skeleton.Bones.Add(new Bone { Name = BoneNames[i], Parent = Parents[i], BindPosition = anatomy.Pivots[i] * s });

        var character = new GeneratedCharacter
        {
            Spec = spec,
            Anatomy = anatomy,
            VoxelSize = s,
            Skeleton = skeleton,
            Volume = volume,
            Palette = Shading.BuildPalette(spec),
            Body = GreedyMesher.Build(volume, s),
        };

        BuildSlots(character, materials, noise);

        foreach (var anim in spec.Animations)
            character.Clips.Add(anim switch
            {
                "idle" => ProceduralAnimations.Idle(character),
                "walk" => ProceduralAnimations.Walk(character),
                _ => throw new InvalidOperationException($"Unknown animation {anim}"),
            });

        return character;
    }

    private static void BuildSlots(GeneratedCharacter c, VoxelVolume materials, ValueNoise noise)
    {
        var a = c.Anatomy;
        float s = c.VoxelSize;
        var piv = a.Pivots;

        // Highest voxel above the head (hair included), for the head_top slot.
        float top = a.H;
        if (materials.TryGetBounds(out _, out var max)) top = max.Y + 1;

        // Back: just behind the upper chest.
        float backZ = -a.ChestRZ - 0.5f;
        foreach (var kv in materials.Cells)
            if (kv.Value.Bone == Chest && kv.Key.X >= -1 && kv.Key.X <= 0) backZ = Math.Min(backZ, kv.Key.Z - 0.5f);

        var defs = new List<(string Name, byte Bone, Vector3 Pos, Quaternion Rot)>
        {
            // Items point forward and a little down: a relaxed grip rather than pointing at someone.
            ("hand_r", RightHand, a.PalmCenter[1], Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f)),
            ("hand_l", LeftHand, a.PalmCenter[0], Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f)),
            // Sheathed across the back: grip over the left shoulder, blade down to the right hip.
            // (X +90° turns the item's +Z to point down, then Z -0.5 rad tilts it diagonally.)
            ("back", Chest, new Vector3(a.ShoulderHalfW * 0.4f, a.ShoulderY + 0.3f * a.HH, backZ),
                Quaternion.Concatenate(
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2),
                    Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.5f))),
            // Hip scabbards point down and slightly back.
            ("hip_l", Hips, new Vector3(a.HipHalfW + 0.5f, a.BeltY - 0.1f * a.HH, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.92f)),
            ("hip_r", Hips, new Vector3(-a.HipHalfW - 0.5f, a.BeltY - 0.1f * a.HH, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.92f)),
            ("head_top", Head, new Vector3(0, top, a.HeadCenter.Z), Quaternion.Identity),
        };

        var slots = new Dictionary<string, SlotInstance>();
        var order = new List<string>();
        foreach (var d in defs)
        {
            slots[d.Name] = new SlotInstance { Name = d.Name, Bone = d.Bone, LocalPosition = (d.Pos - piv[d.Bone]) * s, LocalRotation = d.Rot };
            order.Add(d.Name);
        }

        var customNames = new List<string>(c.Spec.CustomSlots.Keys);
        customNames.Sort(StringComparer.Ordinal);
        foreach (var name in customNames)
        {
            var def = c.Spec.CustomSlots[name];
            const float deg = MathF.PI / 180f;
            var e = def.EulerDegrees * deg;
            var rot = Quaternion.Concatenate(Quaternion.Concatenate(
                Quaternion.CreateFromAxisAngle(Vector3.UnitX, e.X),
                Quaternion.CreateFromAxisAngle(Vector3.UnitY, e.Y)),
                Quaternion.CreateFromAxisAngle(Vector3.UnitZ, e.Z));
            if (!slots.ContainsKey(name)) order.Add(name);
            slots[name] = new SlotInstance { Name = name, Bone = HumanoidRig.IndexOf(def.Bone), LocalPosition = def.OffsetMeters, LocalRotation = rot };
        }

        foreach (var eq in c.Spec.Equipment)
        {
            var slot = slots[eq.Slot];
            slot.Export = eq.Export;
            slot.ItemId = eq.Item;
            if (eq.Item != null) slot.ItemMesh = ItemLibrary.Build(eq.Item, s, noise);
            if (eq.Export == "merged" && slot.ItemMesh != null)
                c.Body.Append(slot.ItemMesh, slot.BindMatrix(c.Skeleton), (byte)slot.Bone);
        }

        foreach (var name in order) c.Slots.Add(slots[name]);
    }
}
