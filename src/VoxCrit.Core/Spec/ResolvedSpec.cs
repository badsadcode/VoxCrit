using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Voxels;

namespace VoxCrit.Spec;

/// <summary>A fully specified character: every choice made, every value validated.</summary>
public sealed class ResolvedSpec
{
    public string Name = "";
    public string Species = "human";
    public ulong Seed;
    public int Resolution;

    public float Height;
    public float Build;
    public float HeadSize;
    public float Shoulders, Chest, Waist, Hips, Belly, Muscle, Bust;

    public string Head = "box";
    public string Hair = "short";
    public string Beard = "none";
    public string Sleeves = "short";
    public string Nose = "button";
    public string Outfit = "casual";

    public Rgba Skin, HairColor, Eyes, Shirt, Pants, Shoes, Jacket;

    public List<string> Animations = new();
    public List<ResolvedEquipment> Equipment = new();
    public Dictionary<string, ResolvedSlotDef> CustomSlots = new();

    /// <summary>Converts back to a spec where every field is explicit (useful to save what "random" produced).</summary>
    public CharacterSpec ToSpec()
    {
        var spec = new CharacterSpec
        {
            Name = Name,
            Species = Species,
            Seed = Seed,
            Resolution = Resolution,
            Body = new BodySpec
            {
                Height = Height, Build = Build, HeadSize = HeadSize, Shoulders = Shoulders, Chest = Chest,
                Waist = Waist, Hips = Hips, Belly = Belly, Muscle = Muscle, Bust = Bust,
            },
            Parts = new PartsSpec { Head = Head, Hair = Hair, Beard = Beard, Sleeves = Sleeves, Nose = Nose, Outfit = Outfit },
            Palette = new PaletteSpec
            {
                Skin = Skin.ToHex(), Hair = HairColor.ToHex(), Eyes = Eyes.ToHex(),
                Shirt = Shirt.ToHex(), Pants = Pants.ToHex(), Shoes = Shoes.ToHex(), Jacket = Jacket.ToHex(),
            },
            Animations = new List<string>(Animations),
            Equipment = new Dictionary<string, EquipmentSpec>(),
        };
        foreach (var e in Equipment)
            spec.Equipment[e.Slot] = new EquipmentSpec { Item = e.Item, Export = e.Export };
        if (CustomSlots.Count > 0)
        {
            spec.Slots = new Dictionary<string, SlotSpec>();
            foreach (var kv in CustomSlots)
            {
                var d = kv.Value;
                spec.Slots[kv.Key] = new SlotSpec
                {
                    Bone = d.Bone,
                    Offset = new[] { d.OffsetMeters.X, d.OffsetMeters.Y, d.OffsetMeters.Z },
                    Rotation = new[] { d.EulerDegrees.X, d.EulerDegrees.Y, d.EulerDegrees.Z },
                };
            }
        }
        return spec;
    }
}

public sealed class ResolvedEquipment
{
    public string Slot = "";
    public string? Item;
    public string Export = "node+mesh";
}

public sealed class ResolvedSlotDef
{
    public string Bone = "";
    public Vector3 OffsetMeters;
    public Vector3 EulerDegrees;
}
