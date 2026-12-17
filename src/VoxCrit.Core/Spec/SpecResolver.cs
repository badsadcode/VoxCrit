using System;
using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Rigging;
using VoxCrit.Util;
using VoxCrit.Voxels;

namespace VoxCrit.Spec;

public sealed class SpecException : Exception
{
    public IReadOnlyList<string> Errors { get; }

    public SpecException(IReadOnlyList<string> errors)
        : base("Invalid character spec:\n  - " + string.Join("\n  - ", errors)) { Errors = errors; }
}

/// <summary>
/// Turns a (possibly partial) <see cref="CharacterSpec"/> into a <see cref="ResolvedSpec"/>.
///
/// Determinism rule: every random value is drawn in a fixed order, whether or not the spec
/// overrides it. So pinning one field (say, hair colour) never changes any other field for the same seed.
/// </summary>
public static class SpecResolver
{
    public static ResolvedSpec Resolve(CharacterSpec spec)
    {
        var errors = new List<string>();
        var r = new ResolvedSpec();

        r.Seed = spec.Seed ?? 1;
        var rng = new Rng(r.Seed);

        // ---- Random draws, always in this order (append new draws at the end only!) ----
        // Seed format v2 (VoxCrit 0.2). Characters from 0.1 seeds look different in 0.2.
        string rName = Catalog.RandomName(rng);
        // Body frame: a hidden draw that keeps the shape sliders coherent (broad shoulders + narrow hips,
        // or the reverse). Each slider can still be overridden on its own.
        double frameRoll = rng.NextDouble();
        int frame = frameRoll < 0.45 ? 0 : frameRoll < 0.9 ? 1 : 2; // 0 = masculine, 1 = feminine, 2 = in between
        float F(float mascMin, float mascMax, float femMin, float femMax, float midMin, float midMax)
        {
            float t = rng.Range(0f, 1f);
            return frame switch
            {
                0 => VMath.Lerp(mascMin, mascMax, t),
                1 => VMath.Lerp(femMin, femMax, t),
                _ => VMath.Lerp(midMin, midMax, t),
            };
        }
        float rHeight = F(1.68f, 1.95f, 1.55f, 1.80f, 1.60f, 1.85f);
        float rBuild = (rng.Range(0f, 1f) + rng.Range(0f, 1f)) * 0.5f;
        float rHeadSize = rng.Range(0.25f, 0.6f);
        float rShoulders = F(0.45f, 0.95f, 0.1f, 0.45f, 0.3f, 0.6f);
        float rChest = F(0.3f, 0.8f, 0.2f, 0.5f, 0.3f, 0.6f);
        float rWaist = F(0.4f, 0.8f, 0.05f, 0.4f, 0.3f, 0.6f);
        float rHips = F(0.15f, 0.45f, 0.55f, 0.95f, 0.35f, 0.65f);
        float rBelly = rng.Chance(0.25) ? rng.Range(0.35f, 0.9f) : rng.Range(0f, 0.15f);
        float rMuscle = F(0f, 0.8f, 0f, 0.5f, 0f, 0.6f);
        float rBust = F(0f, 0f, 0.3f, 0.8f, 0f, 0.2f);
        string rHead = rng.Pick(Catalog.Heads);
        string rHair = PickWeighted(rng, Catalog.Hair, frame switch
        {
            0 => new[] { 1.5f, 4f, 3f, 1.5f, 0.7f, 0.3f, 0.5f },
            1 => new[] { 0.2f, 2f, 2f, 4f, 3f, 2f, 0.3f },
            _ => new[] { 0.8f, 3f, 3f, 2.5f, 1.5f, 1f, 0.5f },
        });
        string rBeard = PickWeighted(rng, Catalog.Beards, frame == 0
            ? new[] { 4f, 2f, 2f, 1.5f, 1f }
            : new[] { 1f, 0f, 0f, 0f, 0f });
        string rSleeves = rng.Pick(Catalog.Sleeves);
        string rNose = rng.Pick(Catalog.Noses);
        string rOutfit = rng.Chance(0.5) ? "casual" : "adventurer";
        string rSkin = rng.Pick(Catalog.SkinTones);
        string rHairCol = rng.Pick(Catalog.HairColors);
        string rEyes = rng.Pick(Catalog.EyeColors);
        string rShirt = rng.Pick(Catalog.ShirtColors);
        string rPants = rng.Pick(Catalog.PantsColors);
        string rShoes = rng.Pick(Catalog.ShoeColors);
        string rJacket = rng.Pick(Catalog.JacketColors);
        double rArmed = rng.NextDouble();
        // ---------------------------------------------------------------------------------

        r.Name = string.IsNullOrWhiteSpace(spec.Name) ? rName : spec.Name!.Trim();

        r.Species = spec.Species ?? "human";
        if (!Catalog.Contains(Catalog.Species, r.Species))
            errors.Add($"species '{r.Species}' is not supported yet (available: {string.Join(", ", Catalog.Species)})");

        r.Resolution = spec.Resolution ?? Catalog.DefaultResolution;
        if (r.Resolution < Catalog.MinResolution || r.Resolution > Catalog.MaxResolution)
            errors.Add($"resolution must be between {Catalog.MinResolution} and {Catalog.MaxResolution}, got {r.Resolution}");

        var body = spec.Body ?? new BodySpec();
        r.Height = body.Height ?? rHeight;
        if (r.Height < 0.3f || r.Height > 5f) errors.Add($"body.height must be between 0.3 and 5 metres, got {r.Height}");
        r.Build = body.Build ?? rBuild;
        if (r.Build < 0 || r.Build > 1) errors.Add($"body.build must be between 0 and 1, got {r.Build}");
        r.HeadSize = Slider(body.HeadSize, rHeadSize, "body.headSize", errors);
        r.Shoulders = Slider(body.Shoulders, rShoulders, "body.shoulders", errors);
        r.Chest = Slider(body.Chest, rChest, "body.chest", errors);
        r.Waist = Slider(body.Waist, rWaist, "body.waist", errors);
        r.Hips = Slider(body.Hips, rHips, "body.hips", errors);
        r.Belly = Slider(body.Belly, rBelly, "body.belly", errors);
        r.Muscle = Slider(body.Muscle, rMuscle, "body.muscle", errors);
        r.Bust = Slider(body.Bust, rBust, "body.bust", errors);

        var parts = spec.Parts ?? new PartsSpec();
        r.Head = CheckChoice(parts.Head ?? rHead, Catalog.Heads, "parts.head", errors);
        r.Hair = CheckChoice(parts.Hair ?? rHair, Catalog.Hair, "parts.hair", errors);
        r.Beard = CheckChoice(parts.Beard ?? rBeard, Catalog.Beards, "parts.beard", errors);
        r.Sleeves = CheckChoice(parts.Sleeves ?? rSleeves, Catalog.Sleeves, "parts.sleeves", errors);
        r.Nose = CheckChoice(parts.Nose ?? rNose, Catalog.Noses, "parts.nose", errors);
        r.Outfit = CheckChoice(parts.Outfit ?? rOutfit, Catalog.Outfits, "parts.outfit", errors);

        var pal = spec.Palette ?? new PaletteSpec();
        r.Skin = CheckColor(pal.Skin ?? rSkin, "palette.skin", errors);
        r.HairColor = CheckColor(pal.Hair ?? rHairCol, "palette.hair", errors);
        r.Eyes = CheckColor(pal.Eyes ?? rEyes, "palette.eyes", errors);
        r.Shirt = CheckColor(pal.Shirt ?? rShirt, "palette.shirt", errors);
        r.Pants = CheckColor(pal.Pants ?? rPants, "palette.pants", errors);
        r.Shoes = CheckColor(pal.Shoes ?? rShoes, "palette.shoes", errors);
        r.Jacket = CheckColor(pal.Jacket ?? rJacket, "palette.jacket", errors);

        r.Animations = spec.Animations != null ? new List<string>(spec.Animations) : new List<string>(Catalog.Animations);
        foreach (var a in r.Animations)
            if (!Catalog.Contains(Catalog.Animations, a))
                errors.Add($"animation '{a}' is not available (available: {string.Join(", ", Catalog.Animations)})");

        // Custom slots first, so equipment can refer to them.
        if (spec.Slots != null)
        {
            foreach (var kv in spec.Slots)
            {
                var s = kv.Value ?? new SlotSpec();
                if (string.IsNullOrWhiteSpace(kv.Key)) { errors.Add("slots: slot names must not be empty"); continue; }
                if (s.Bone == null || HumanoidRig.IndexOf(s.Bone) < 0)
                {
                    errors.Add($"slots.{kv.Key}.bone '{s.Bone}' is not a bone (bones: {string.Join(", ", HumanoidRig.BoneNames)})");
                    continue;
                }
                var off = ReadVec(s.Offset, $"slots.{kv.Key}.offset", errors);
                var rot = ReadVec(s.Rotation, $"slots.{kv.Key}.rotation", errors);
                r.CustomSlots[kv.Key] = new ResolvedSlotDef { Bone = s.Bone, OffsetMeters = off, EulerDegrees = rot };
            }
        }

        if (spec.Equipment != null)
        {
            var keys = new List<string>(spec.Equipment.Keys);
            keys.Sort(StringComparer.Ordinal);
            foreach (var slot in keys)
            {
                var e = spec.Equipment[slot] ?? new EquipmentSpec();
                if (!SlotCatalog.IsKnownSlot(slot, r.CustomSlots))
                    errors.Add($"equipment: unknown slot '{slot}' (default slots: {string.Join(", ", SlotCatalog.DefaultSlotNames)}; add your own under \"slots\")");
                if (e.Item != null && !Catalog.Contains(Catalog.Items, e.Item))
                    errors.Add($"equipment.{slot}.item '{e.Item}' is not in the item library (available: {string.Join(", ", Catalog.Items)})");
                var export = e.Export ?? "node+mesh";
                if (!Catalog.Contains(Catalog.ExportModes, export))
                    errors.Add($"equipment.{slot}.export '{export}' is invalid (use: {string.Join(", ", Catalog.ExportModes)})");
                r.Equipment.Add(new ResolvedEquipment { Slot = slot, Item = e.Item, Export = export });
            }
        }
        else
        {
            // Unspecified equipment: some randomly generated characters carry a sword.
            if (rArmed < 0.35) r.Equipment.Add(new ResolvedEquipment { Slot = "hand_r", Item = "sword" });
            else if (rArmed < 0.5) r.Equipment.Add(new ResolvedEquipment { Slot = "back", Item = "sword" });
        }

        if (errors.Count > 0) throw new SpecException(errors);
        return r;
    }

    private static float Slider(float? value, float random, string field, List<string> errors)
    {
        float v = value ?? random;
        if (v < 0 || v > 1) errors.Add($"{field} must be between 0 and 1, got {v}");
        return v;
    }

    private static string PickWeighted(Rng rng, string[] items, float[] weights)
    {
        float total = 0; foreach (var w in weights) total += w;
        float x = rng.Range(0, total);
        for (int i = 0; i < items.Length; i++) { x -= weights[i]; if (x < 0) return items[i]; }
        return items[items.Length - 1];
    }

    private static string CheckChoice(string value, string[] allowed, string field, List<string> errors)
    {
        if (!Catalog.Contains(allowed, value))
            errors.Add($"{field} '{value}' is invalid (use: {string.Join(", ", allowed)})");
        return value;
    }

    private static Rgba CheckColor(string value, string field, List<string> errors)
    {
        if (Rgba.TryParseHex(value, out var c)) return c;
        errors.Add($"{field} '{value}' is not a #rrggbb colour");
        return default;
    }

    private static Vector3 ReadVec(float[]? v, string field, List<string> errors)
    {
        if (v == null) return Vector3.Zero;
        if (v.Length != 3) { errors.Add($"{field} must have 3 numbers"); return Vector3.Zero; }
        return new Vector3(v[0], v[1], v[2]);
    }
}
