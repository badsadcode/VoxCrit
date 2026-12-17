using System.Collections.Generic;
using VoxCrit.Spec;

namespace VoxCrit.Rigging;

/// <summary>
/// Attachment slots. The default set is placed from the body layout (so it fits every proportion);
/// specs can add their own slots with a bone, offset and rotation.
/// </summary>
public static class SlotCatalog
{
    public static readonly string[] DefaultSlotNames =
        { "hand_r", "hand_l", "back", "hip_l", "hip_r", "head_top" };

    public static bool IsKnownSlot(string name, IReadOnlyDictionary<string, ResolvedSlotDef> custom)
    {
        if (custom.ContainsKey(name)) return true;
        foreach (var s in DefaultSlotNames) if (s == name) return true;
        return false;
    }
}
