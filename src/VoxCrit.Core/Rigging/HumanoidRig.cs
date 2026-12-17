namespace VoxCrit.Rigging;

/// <summary>
/// The humanoid skeleton. Bone names match Unity's HumanBodyBones, so Unity's humanoid avatar
/// auto-mapping picks them up without a manual mapping step.
/// Conventions: Y up, character faces +Z, character's left is +X, 1 unit = 1 metre.
/// </summary>
public static class HumanoidRig
{
    public const byte Hips = 0, Spine = 1, Chest = 2, Neck = 3, Head = 4,
        LeftUpperArm = 5, LeftLowerArm = 6, LeftHand = 7,
        RightUpperArm = 8, RightLowerArm = 9, RightHand = 10,
        LeftUpperLeg = 11, LeftLowerLeg = 12, LeftFoot = 13,
        RightUpperLeg = 14, RightLowerLeg = 15, RightFoot = 16;

    public static readonly string[] BoneNames =
    {
        "Hips", "Spine", "Chest", "Neck", "Head",
        "LeftUpperArm", "LeftLowerArm", "LeftHand",
        "RightUpperArm", "RightLowerArm", "RightHand",
        "LeftUpperLeg", "LeftLowerLeg", "LeftFoot",
        "RightUpperLeg", "RightLowerLeg", "RightFoot",
    };

    public static readonly int[] Parents =
    {
        -1, Hips, Spine, Chest, Neck,
        Chest, LeftUpperArm, LeftLowerArm,
        Chest, RightUpperArm, RightLowerArm,
        Hips, LeftUpperLeg, LeftLowerLeg,
        Hips, RightUpperLeg, RightLowerLeg,
    };

    public static int IndexOf(string name)
    {
        for (int i = 0; i < BoneNames.Length; i++) if (BoneNames[i] == name) return i;
        return -1;
    }
}
