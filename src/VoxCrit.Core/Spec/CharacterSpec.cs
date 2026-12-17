using System.Collections.Generic;

namespace VoxCrit.Spec;

/// <summary>
/// The character recipe as written by a person or an AI. Every field is optional: anything left out
/// is filled in deterministically from <see cref="Seed"/> by <see cref="SpecResolver"/>.
/// The GUI edits this document; the CLI executes it. Serialized as camelCase JSON.
/// </summary>
public sealed class CharacterSpec
{
    public string? Name { get; set; }
    public string? Species { get; set; }
    public ulong? Seed { get; set; }

    /// <summary>Body height in voxels (excluding hair). This is the "style" knob: 8 = chunky, 48 = detailed.</summary>
    public int? Resolution { get; set; }

    public BodySpec? Body { get; set; }
    public PartsSpec? Parts { get; set; }
    public PaletteSpec? Palette { get; set; }
    public List<string>? Animations { get; set; }

    /// <summary>Slot name → what goes in it and how it is exported.</summary>
    public Dictionary<string, EquipmentSpec>? Equipment { get; set; }

    /// <summary>Extra user-defined slots, added to (or overriding) the defaults.</summary>
    public Dictionary<string, SlotSpec>? Slots { get; set; }
}

public sealed class BodySpec
{
    /// <summary>Height in metres, feet to top of head (excluding hair).</summary>
    public float? Height { get; set; }
    /// <summary>0 = slim, 1 = broad.</summary>
    public float? Build { get; set; }
    /// <summary>0 = realistic head size, 1 = chibi.</summary>
    public float? HeadSize { get; set; }

    // Shape sliders, all 0..1. Together they cover slim, heavy, athletic and curvy bodies.
    public float? Shoulders { get; set; }
    public float? Chest { get; set; }
    public float? Waist { get; set; }
    public float? Hips { get; set; }
    public float? Belly { get; set; }
    public float? Muscle { get; set; }
    public float? Bust { get; set; }
}

public sealed class PartsSpec
{
    public string? Head { get; set; }
    public string? Hair { get; set; }
    public string? Beard { get; set; }
    public string? Sleeves { get; set; }
    public string? Nose { get; set; }
    /// <summary>"base" (underwear), "casual" or "adventurer".</summary>
    public string? Outfit { get; set; }
}

public sealed class PaletteSpec
{
    public string? Skin { get; set; }
    public string? Hair { get; set; }
    public string? Eyes { get; set; }
    public string? Shirt { get; set; }
    public string? Pants { get; set; }
    public string? Shoes { get; set; }
    public string? Jacket { get; set; }
}

public sealed class EquipmentSpec
{
    /// <summary>Item id from the item library, or null for an empty slot.</summary>
    public string? Item { get; set; }
    /// <summary>"node", "mesh", "node+mesh" or "merged". Default "node+mesh".</summary>
    public string? Export { get; set; }
}

public sealed class SlotSpec
{
    /// <summary>Bone the slot is attached to, e.g. "Chest".</summary>
    public string? Bone { get; set; }
    /// <summary>Offset from the bone's pivot in metres [x, y, z].</summary>
    public float[]? Offset { get; set; }
    /// <summary>Euler rotation in degrees [x, y, z], applied X then Y then Z.</summary>
    public float[]? Rotation { get; set; }
}
