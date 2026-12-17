using System.Collections.Generic;
using System.Numerics;

namespace VoxCrit.Rigging;

public sealed class Bone
{
    public string Name = "";
    public int Parent = -1;
    /// <summary>Pivot in model space (metres) in the bind pose. Bind rotations are identity.</summary>
    public Vector3 BindPosition;
}

/// <summary>
/// Bones ordered so that every parent comes before its children.
/// In the bind pose all bone rotations are identity: a bone's local translation is simply
/// its pivot minus its parent's pivot. That keeps exports trivially portable between engines.
/// </summary>
public sealed class Skeleton
{
    public List<Bone> Bones { get; } = new();

    public int IndexOf(string name)
    {
        for (int i = 0; i < Bones.Count; i++) if (Bones[i].Name == name) return i;
        return -1;
    }

    public Vector3 LocalBindTranslation(int i)
    {
        var b = Bones[i];
        return b.Parent < 0 ? b.BindPosition : b.BindPosition - Bones[b.Parent].BindPosition;
    }

    /// <summary>
    /// Model-space bone matrices for a pose given local rotations and local translations
    /// (System.Numerics row-vector convention: v' = v * M).
    /// </summary>
    public Matrix4x4[] ComputeWorld(Quaternion[] localRotations, Vector3[] localTranslations)
    {
        var world = new Matrix4x4[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
        {
            var local = Matrix4x4.CreateFromQuaternion(localRotations[i]) * Matrix4x4.CreateTranslation(localTranslations[i]);
            world[i] = Bones[i].Parent < 0 ? local : local * world[Bones[i].Parent];
        }
        return world;
    }

    /// <summary>Skinning matrices: inverse bind (translation by -pivot) followed by the posed bone.</summary>
    public Matrix4x4[] ComputeSkinning(Matrix4x4[] world)
    {
        var skin = new Matrix4x4[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
            skin[i] = Matrix4x4.CreateTranslation(-Bones[i].BindPosition) * world[i];
        return skin;
    }

    public (Quaternion[] Rotations, Vector3[] Translations) BindPose()
    {
        var rot = new Quaternion[Bones.Count];
        var tr = new Vector3[Bones.Count];
        for (int i = 0; i < Bones.Count; i++) { rot[i] = Quaternion.Identity; tr[i] = LocalBindTranslation(i); }
        return (rot, tr);
    }
}
