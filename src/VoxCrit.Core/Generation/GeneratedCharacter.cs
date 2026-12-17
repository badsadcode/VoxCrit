using System.Collections.Generic;
using System.Numerics;
using VoxCrit.Animation;
using VoxCrit.Meshing;
using VoxCrit.Rigging;
using VoxCrit.Spec;
using VoxCrit.Voxels;

namespace VoxCrit.Generation;

/// <summary>Everything an exporter or renderer needs. Engine-agnostic, in metres, Y up, facing +Z.</summary>
public sealed class GeneratedCharacter
{
    public ResolvedSpec Spec = null!;
    public BodyLayout Layout = null!;
    public float VoxelSize;
    public Skeleton Skeleton = null!;
    public VoxelVolume Volume = null!;
    public Palette Palette = null!;
    /// <summary>Body mesh, rigidly skinned. Contains items exported in "merged" mode.</summary>
    public MeshData Body = null!;
    public List<SlotInstance> Slots = new();
    public List<AnimationClip> Clips = new();
}

public sealed class SlotInstance
{
    public string Name = "";
    public int Bone;
    /// <summary>Slot transform relative to its bone's pivot (metres).</summary>
    public Vector3 LocalPosition;
    public Quaternion LocalRotation = Quaternion.Identity;
    /// <summary>"node", "mesh", "node+mesh" or "merged".</summary>
    public string Export = "node";
    public string? ItemId;
    /// <summary>Item mesh in slot space (null when the slot is empty).</summary>
    public MeshData? ItemMesh;

    public bool ExportsNode => Export == "node" || Export == "node+mesh";
    public bool ExportsItemMesh => ItemMesh != null && (Export == "mesh" || Export == "node+mesh");

    /// <summary>Slot transform in model space for the bind pose.</summary>
    public Matrix4x4 BindMatrix(Skeleton skeleton) =>
        Matrix4x4.CreateFromQuaternion(LocalRotation) *
        Matrix4x4.CreateTranslation(LocalPosition + skeleton.Bones[Bone].BindPosition);
}
