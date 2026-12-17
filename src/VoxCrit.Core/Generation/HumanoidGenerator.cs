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
/// Builds a humanoid: voxels (each bound to one bone), skeleton, joint caps, slots, items and animations.
/// Coordinates while building are integer voxel cells, x centred on 0, feet on y = 0, facing +Z.
/// </summary>
public static class HumanoidGenerator
{
    public static GeneratedCharacter Generate(ResolvedSpec spec)
    {
        var L = BodyLayout.From(spec);
        float s = spec.Height / L.H;
        var vol = new VoxelVolume();
        var pivots = new Vector3[BoneNames.Length]; // voxel units

        int tz0 = VMath.CenteredStart(L.TorsoD), tz1 = tz0 + L.TorsoD;
        int hw = L.TorsoW / 2;

        // ---- Torso ----
        int y = L.HipY;
        vol.FillBox(-hw, y, tz0, hw, y + L.PelvisH, tz1, PaletteSlot.Pants, Hips);
        if (L.PelvisH >= 2) vol.FillBox(-hw, y + L.PelvisH - 1, tz0, hw, y + L.PelvisH, tz1, PaletteSlot.Belt, Hips);
        pivots[Hips] = new Vector3(0, y, Mid(tz0, L.TorsoD));
        y += L.PelvisH;
        vol.FillBox(-hw, y, tz0, hw, y + L.SpineH, tz1, PaletteSlot.Shirt, Spine);
        pivots[Spine] = new Vector3(0, y, Mid(tz0, L.TorsoD));
        y += L.SpineH;
        vol.FillBox(-hw, y, tz0, hw, y + L.ChestH, tz1, PaletteSlot.Shirt, Chest);
        pivots[Chest] = new Vector3(0, y, Mid(tz0, L.TorsoD));

        // ---- Neck & head ----
        int nz0 = VMath.CenteredStart(L.NeckD);
        if (L.NeckH > 0)
            vol.FillBox(-L.NeckW / 2, L.NeckY, nz0, L.NeckW / 2, L.NeckY + L.NeckH, nz0 + L.NeckD, PaletteSlot.Skin, Neck);
        pivots[Neck] = new Vector3(0, L.NeckY, Mid(nz0, L.NeckD));
        int hz0 = VMath.CenteredStart(L.HeadD);
        pivots[Head] = new Vector3(0, L.HeadY, Mid(nz0, L.NeckD));
        BuildHead(vol, spec, L, hz0);

        // ---- Legs ----
        int lz0 = VMath.CenteredStart(L.LegD);
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 0; // character's left is +X
            int x0 = left ? L.LegGap / 2 : -L.LegGap / 2 - L.LegW, x1 = x0 + L.LegW;
            float cx = (x0 + x1) / 2f, cz = Mid(lz0, L.LegD);
            byte up = left ? LeftUpperLeg : RightUpperLeg, low = left ? LeftLowerLeg : RightLowerLeg, foot = left ? LeftFoot : RightFoot;
            int kneeY = L.FootH + L.LowerLegH;
            vol.FillBox(x0, kneeY, lz0, x1, L.LegH, lz0 + L.LegD, PaletteSlot.Pants, up);
            vol.FillBox(x0, L.FootH, lz0, x1, kneeY, lz0 + L.LegD, PaletteSlot.Pants, low);
            vol.FillBox(x0, 0, lz0, x1, L.FootH, lz0 + L.FootLen, PaletteSlot.Shoes, foot);
            pivots[up] = new Vector3(cx, L.LegH, cz);
            pivots[low] = new Vector3(cx, kneeY, cz);
            pivots[foot] = new Vector3(cx, L.FootH, cz);
        }

        // ---- Arms ----
        int az0 = VMath.CenteredStart(L.ArmD);
        for (int side = 0; side < 2; side++)
        {
            bool left = side == 0;
            int x0 = left ? hw : -hw - L.ArmW, x1 = x0 + L.ArmW;
            float cx = (x0 + x1) / 2f, cz = Mid(az0, L.ArmD);
            byte up = left ? LeftUpperArm : RightUpperArm, low = left ? LeftLowerArm : RightLowerArm, hand = left ? LeftHand : RightHand;
            int elbowY = L.ShoulderY - L.UpperArmH, wristY = elbowY - L.LowerArmH;
            byte lowColor = spec.Sleeves == "long" ? PaletteSlot.Shirt : PaletteSlot.Skin;
            vol.FillBox(x0, elbowY, az0, x1, L.ShoulderY, az0 + L.ArmD, PaletteSlot.Shirt, up);
            vol.FillBox(x0, wristY, az0, x1, elbowY, az0 + L.ArmD, lowColor, low);
            vol.FillBox(x0, wristY - L.HandH, az0, x1, wristY, az0 + L.ArmD, PaletteSlot.Skin, hand);
            pivots[up] = new Vector3(cx, L.ShoulderY - 0.5f * Math.Min(L.ArmW, 2), cz);
            pivots[low] = new Vector3(cx, elbowY, cz);
            pivots[hand] = new Vector3(cx, wristY, cz);
        }

        // ---- Skeleton ----
        var skeleton = new Skeleton();
        for (int i = 0; i < BoneNames.Length; i++)
            skeleton.Bones.Add(new Bone { Name = BoneNames[i], Parent = Parents[i], BindPosition = pivots[i] * s });

        // ---- Mesh + joint caps ----
        var body = GreedyMesher.Build(vol, s);
        AddJointCaps(body, vol, L, s);

        var palette = BuildPalette(spec);

        var character = new GeneratedCharacter
        {
            Spec = spec, Layout = L, VoxelSize = s, Skeleton = skeleton, Volume = vol, Palette = palette, Body = body,
        };

        BuildSlots(character, pivots, hz0, tz0);

        foreach (var anim in spec.Animations)
            character.Clips.Add(anim switch
            {
                "idle" => ProceduralAnimations.Idle(character),
                "walk" => ProceduralAnimations.Walk(character),
                _ => throw new InvalidOperationException($"Unknown animation {anim}"),
            });

        return character;
    }

    private static float Mid(int start, int size) => start + size / 2f;

    // ------------------------------------------------------------------ head, face, hair

    private static void BuildHead(VoxelVolume vol, ResolvedSpec spec, BodyLayout L, int hz0)
    {
        int x0 = -L.HeadW / 2, x1 = L.HeadW / 2, y0 = L.HeadY, y1 = L.HeadY + L.HeadH, z0 = hz0, z1 = hz0 + L.HeadD;
        vol.FillBox(x0, y0, z0, x1, y1, z1, PaletteSlot.Skin, Head);

        if (spec.Head == "round" && L.HeadH >= 4 && L.HeadW >= 4)
        {
            // Shave the four vertical edges, and the top ring on bigger heads.
            for (int yy = y0; yy < y1; yy++)
            {
                vol.Remove(x0, yy, z0); vol.Remove(x1 - 1, yy, z0);
                vol.Remove(x0, yy, z1 - 1); vol.Remove(x1 - 1, yy, z1 - 1);
            }
            if (L.HeadH >= 6)
            {
                for (int xx = x0; xx < x1; xx++) { vol.Remove(xx, y1 - 1, z0); vol.Remove(xx, y1 - 1, z1 - 1); }
                for (int zz = z0; zz < z1; zz++) { vol.Remove(x0, y1 - 1, zz); vol.Remove(x1 - 1, y1 - 1, zz); }
            }
        }

        int eyeSize = VMath.Max(1, VMath.R(L.HeadH / 8f));
        int eyeY = y0 + VMath.Min(L.HeadH - 1, VMath.R(L.HeadH * 0.45f));
        if (eyeY + eyeSize > y1) eyeY = y1 - eyeSize;

        BuildHair(vol, spec, L, x0, x1, y0, y1, z0, z1, eyeY + eyeSize);
        BuildBeard(vol, spec, L, x0, x1, y0, z0, z1, eyeY);

        // Eyes (after hair, so a fringe never hides them).
        // Wide heads get a white + pupil pair, which reads on every skin tone. Narrow heads only have room
        // for one voxel per eye; if it would vanish against the skin, it is drawn light instead.
        bool sclera = L.HeadW >= 6;
        int eyeW = sclera ? eyeSize * 2 : eyeSize;
        int ex = VMath.Max(sclera ? 1 : 0, VMath.R(L.HeadW * 0.25f - eyeW / 2f));
        bool rounded = spec.Head == "round" && L.HeadH >= 4 && L.HeadW >= 4;
        int faceRight = rounded ? x1 - 1 : x1; // round heads have shaved corners: keep eyes off them
        if (ex + eyeW > faceRight) ex = VMath.Max(0, faceRight - eyeW);
        byte pupil = !sclera && Contrast(spec.Eyes, spec.Skin) < 0.25f ? PaletteSlot.EyeWhite : PaletteSlot.Eyes;
        for (int dy = 0; dy < eyeSize; dy++)
            for (int dx = 0; dx < eyeW; dx++)
            {
                byte c = sclera && dx >= eyeSize ? PaletteSlot.EyeWhite : pupil; // pupil inside, white outside
                ForceFace(vol, ex + dx, eyeY + dy, z1 - 1, c);
                ForceFace(vol, -ex - 1 - dx, eyeY + dy, z1 - 1, c);
            }

        // Nose and mouth on detailed heads.
        if (L.H >= 24 && L.HeadH >= 5)
        {
            int noseY = VMath.Max(y0, eyeY - 1);
            vol.SetIfEmpty(-1, noseY, z1, PaletteSlot.Skin, Head);
            vol.SetIfEmpty(0, noseY, z1, PaletteSlot.Skin, Head);
        }
        if (L.HeadH >= 8 && spec.Beard != "full")
        {
            int mouthY = y0 + VMath.R(L.HeadH * 0.18f);
            vol.Recolor(-1, mouthY, z1 - 1, PaletteSlot.Mouth);
            vol.Recolor(0, mouthY, z1 - 1, PaletteSlot.Mouth);
        }
    }

    private static float Luma(Rgba c) => (0.2126f * c.R + 0.7152f * c.G + 0.0722f * c.B) / 255f;
    private static float Contrast(Rgba a, Rgba b) => Math.Abs(Luma(a) - Luma(b));

    /// <summary>Recolours a front-face cell; if the shaved round head left it empty, fills it.</summary>
    private static void ForceFace(VoxelVolume vol, int x, int y, int z, byte color)
    {
        if (vol.Has(x, y, z)) vol.Recolor(x, y, z, color);
        else vol.Set(x, y, z, color, Head);
    }

    private static void BuildHair(VoxelVolume vol, ResolvedSpec spec, BodyLayout L,
        int x0, int x1, int y0, int y1, int z0, int z1, int aboveEyesY)
    {
        if (spec.Hair == "bald") return;
        int fringe = VMath.Max(1, VMath.R(L.HeadH * 0.2f));
        bool addTop = L.H >= 12;

        if (spec.Hair == "mohawk")
        {
            int mw = VMath.Max(1, L.HeadW / 4);
            int mh = VMath.Max(1, VMath.R(L.HeadH * 0.3f));
            for (int x = -mw; x < mw; x++)
                for (int z = z0; z < z1; z++)
                {
                    vol.Recolor(x, y1 - 1, z, PaletteSlot.Hair);
                    for (int k = 0; k < mh; k++) vol.Set(x, y1 + k, z, PaletteSlot.Hair, Head);
                }
            return;
        }

        // short & long share a cap.
        for (int x = x0; x < x1; x++)
            for (int z = z0; z < z1; z++)
            {
                for (int yy = y1 - fringe; yy < y1; yy++) vol.Recolor(x, yy, z, PaletteSlot.Hair);
                // Sides and back down to eye level.
                bool sideOrBack = x == x0 || x == x1 - 1 || z == z0;
                if (sideOrBack)
                    for (int yy = Math.Min(aboveEyesY, y1 - 1); yy < y1; yy++) vol.Recolor(x, yy, z, PaletteSlot.Hair);
                if (addTop && vol.Has(x, y1 - 1, z)) vol.Set(x, y1, z, PaletteSlot.Hair, Head);
            }
        // Back of the head is hair from mid-height up.
        for (int x = x0; x < x1; x++)
            for (int yy = y0 + L.HeadH / 2; yy < y1; yy++) vol.Recolor(x, yy, z0, PaletteSlot.Hair);

        if (spec.Hair == "long")
        {
            // Whole back and sides, plus a layer hanging down behind the neck.
            for (int x = x0; x < x1; x++)
                for (int yy = y0; yy < y1; yy++) vol.Recolor(x, yy, z0, PaletteSlot.Hair);
            for (int z = z0; z < z1 - 1; z++)
                for (int yy = y0 + 1; yy < y1; yy++) { vol.Recolor(x0, yy, z, PaletteSlot.Hair); vol.Recolor(x1 - 1, yy, z, PaletteSlot.Hair); }
            int hangTo = y0 - L.NeckH - VMath.Max(1, VMath.R(L.TorsoH * 0.3f));
            for (int x = x0; x < x1; x++)
                for (int yy = hangTo; yy < y1; yy++) vol.SetIfEmpty(x, yy, z0 - 1, PaletteSlot.Hair, Head);
        }
    }

    private static void BuildBeard(VoxelVolume vol, ResolvedSpec spec, BodyLayout L, int x0, int x1, int y0, int z0, int z1, int eyeY)
    {
        if (spec.Beard == "none" || L.HeadH < 4) return;
        int rows = VMath.Max(1, Math.Min(eyeY - y0 - 1, VMath.R(L.HeadH * (spec.Beard == "full" ? 0.4f : 0.3f))));
        byte color = spec.Beard == "full" ? PaletteSlot.Hair : PaletteSlot.Stubble;
        for (int yy = y0; yy < y0 + rows; yy++)
        {
            for (int x = x0; x < x1; x++) vol.Recolor(x, yy, z1 - 1, color);
            for (int z = z0 + L.HeadD / 2; z < z1; z++) { vol.Recolor(x0, yy, z, color); vol.Recolor(x1 - 1, yy, z, color); }
        }
        if (spec.Beard == "full")
        {
            int len = VMath.Max(1, VMath.R(L.HeadH * 0.2f));
            for (int x = x0 + 1; x < x1 - 1; x++)
                for (int k = 1; k <= len; k++)
                    vol.SetIfEmpty(x, y0 - k, z1 - 1, PaletteSlot.Hair, Head);
        }
    }

    // ------------------------------------------------------------------ joint caps

    /// <summary>
    /// Rigid voxel limbs open wedge-shaped gaps when they bend. A joint cap is a box owned by the child
    /// bone that extends from the joint into the parent's volume: hidden while straight, it swings out
    /// and fills the gap when bent. Caps are inset slightly so they never z-fight the parent's surface.
    /// </summary>
    private static void AddJointCaps(MeshData mesh, VoxelVolume vol, BodyLayout L, float s)
    {
        const float inset = 0.04f;
        void CapUp(byte child, int jointY, int parentLen)
        {
            // Child hangs below the joint; the cap extends upwards into the parent.
            if (!FootprintAt(vol, child, jointY - 1, out var min, out var max, out var color)) return;
            int h = VMath.Max(1, Math.Min(parentLen - 1, VMath.R(Math.Min(max.X - min.X, max.Z - min.Z) / 2f)));
            if (parentLen <= 1) h = 1;
            GreedyMesher.AddBox(mesh,
                new Vector3(min.X + inset, jointY, min.Z + inset),
                new Vector3(max.X - inset, jointY + h, max.Z - inset), s, color, child);
        }

        int kneeY = L.FootH + L.LowerLegH;
        int elbowY = L.ShoulderY - L.UpperArmH, wristY = elbowY - L.LowerArmH;
        CapUp(LeftUpperLeg, L.HipY, L.PelvisH); CapUp(RightUpperLeg, L.HipY, L.PelvisH);
        CapUp(LeftLowerLeg, kneeY, L.UpperLegH); CapUp(RightLowerLeg, kneeY, L.UpperLegH);
        CapUp(LeftLowerArm, elbowY, L.UpperArmH); CapUp(RightLowerArm, elbowY, L.UpperArmH);
        CapUp(LeftHand, wristY, L.LowerArmH); CapUp(RightHand, wristY, L.LowerArmH);
    }

    private static bool FootprintAt(VoxelVolume vol, byte bone, int y, out Vector3 min, out Vector3 max, out byte color)
    {
        min = new Vector3(float.MaxValue); max = new Vector3(float.MinValue); color = 0;
        var counts = new Dictionary<byte, int>();
        foreach (var kv in vol.Cells)
        {
            if (kv.Key.Y != y || kv.Value.Bone != bone) continue;
            min = Vector3.Min(min, new Vector3(kv.Key.X, y, kv.Key.Z));
            max = Vector3.Max(max, new Vector3(kv.Key.X + 1, y + 1, kv.Key.Z + 1));
            counts.TryGetValue(kv.Value.Color, out var c); counts[kv.Value.Color] = c + 1;
        }
        int best = -1;
        foreach (var kv in counts) if (kv.Value > best || (kv.Value == best && kv.Key < color)) { best = kv.Value; color = kv.Key; }
        return best > 0;
    }

    // ------------------------------------------------------------------ palette & slots

    private static Palette BuildPalette(ResolvedSpec r)
    {
        var p = new Palette();
        for (int i = 0; i < 256; i++) p.Colors[i] = new Rgba(255, 0, 255); // unused = loud magenta
        p[PaletteSlot.Skin] = r.Skin;
        p[PaletteSlot.Hair] = r.HairColor;
        p[PaletteSlot.Eyes] = r.Eyes;
        p[PaletteSlot.Shirt] = r.Shirt;
        p[PaletteSlot.Pants] = r.Pants;
        p[PaletteSlot.Shoes] = r.Shoes;
        p[PaletteSlot.Belt] = r.Pants.Scale(0.55f);
        p[PaletteSlot.Mouth] = r.Skin.Scale(0.62f);
        p[PaletteSlot.Stubble] = Rgba.Mix(r.Skin, r.HairColor, 0.45f);
        p[PaletteSlot.Metal] = Rgba.FromHex("#c8ccd2");
        p[PaletteSlot.MetalDark] = Rgba.FromHex("#7d838c");
        p[PaletteSlot.Gold] = Rgba.FromHex("#d4a937");
        p[PaletteSlot.Leather] = Rgba.FromHex("#5a3b24");
        p[PaletteSlot.Wood] = Rgba.FromHex("#7a5230");
        p[PaletteSlot.EyeWhite] = Rgba.FromHex("#eeeae0");
        return p;
    }

    private static void BuildSlots(GeneratedCharacter c, Vector3[] pivots, int hz0, int tz0)
    {
        var L = c.Layout;
        float s = c.VoxelSize;
        int hw = L.TorsoW / 2;
        int wristY = L.ShoulderY - L.UpperArmH - L.LowerArmH;
        float handCy = wristY - L.HandH / 2f;
        float topY = L.TopY + (c.Spec.Hair == "bald" ? 0 : (c.Spec.Hair == "mohawk" ? VMath.Max(1, VMath.R(L.HeadH * 0.3f)) : (L.H >= 12 ? 1 : 0)));

        // Default slots, placed from the layout (voxel units, model space).
        var defs = new List<(string Name, byte Bone, Vector3 Pos, Quaternion Rot)>
        {
            // Items point forward and a little down: a relaxed grip rather than pointing at someone.
            ("hand_r", RightHand, new Vector3(pivots[RightHand].X, handCy, pivots[RightHand].Z), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f)),
            ("hand_l", LeftHand, new Vector3(pivots[LeftHand].X, handCy, pivots[LeftHand].Z), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 0.6f)),
            // Sheathed across the back: grip over the left shoulder, blade down to the right hip.
            // (X +90° turns the item's +Z to point down, then Z -0.5 rad tilts it diagonally.)
            ("back", Chest, new Vector3(hw * 0.5f, L.ShoulderY + 0.5f, tz0 - 0.5f),
                Quaternion.Concatenate(
                    Quaternion.CreateFromAxisAngle(Vector3.UnitX, MathF.PI / 2),
                    Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -0.5f))),
            // Hip scabbards point down and slightly back.
            ("hip_l", Hips, new Vector3(hw + 0.5f, L.HipY + L.PelvisH / 2f, pivots[Hips].Z), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.92f)),
            ("hip_r", Hips, new Vector3(-hw - 0.5f, L.HipY + L.PelvisH / 2f, pivots[Hips].Z), Quaternion.CreateFromAxisAngle(Vector3.UnitX, 1.92f)),
            ("head_top", Head, new Vector3(0, topY, hz0 + L.HeadD / 2f), Quaternion.Identity),
        };

        var slots = new Dictionary<string, SlotInstance>();
        var order = new List<string>();
        foreach (var d in defs)
        {
            slots[d.Name] = new SlotInstance
            {
                Name = d.Name, Bone = d.Bone, LocalPosition = (d.Pos - pivots[d.Bone]) * s, LocalRotation = d.Rot,
            };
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
            slots[name] = new SlotInstance
            {
                Name = name, Bone = HumanoidRig.IndexOf(def.Bone), LocalPosition = def.OffsetMeters, LocalRotation = rot,
            };
        }

        foreach (var eq in c.Spec.Equipment)
        {
            var slot = slots[eq.Slot];
            slot.Export = eq.Export;
            slot.ItemId = eq.Item;
            if (eq.Item != null) slot.ItemMesh = ItemLibrary.Build(eq.Item, s);
            if (eq.Export == "merged" && slot.ItemMesh != null)
                c.Body.Append(slot.ItemMesh, slot.BindMatrix(c.Skeleton), (byte)slot.Bone);
        }

        foreach (var name in order) c.Slots.Add(slots[name]);
    }
}
