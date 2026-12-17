using System.Numerics;
using VoxCrit.Rigging;
using VoxCrit.Spec;

namespace VoxCrit.Tests;

public class GenerationTests
{
    private static Generation.GeneratedCharacter Make(ulong seed, int? resolution = null, string? hair = null, string? beard = null) =>
        VoxCritGenerator.Generate(new CharacterSpec
        {
            Seed = seed, Resolution = resolution,
            Parts = hair == null && beard == null ? null : new PartsSpec { Hair = hair, Beard = beard },
        });

    [Theory]
    [InlineData(8)] [InlineData(12)] [InlineData(16)] [InlineData(24)] [InlineData(32)] [InlineData(48)] [InlineData(64)]
    public void Body_height_matches_spec_at_every_resolution(int resolution)
    {
        var c = Make(11, resolution, hair: "bald", beard: "none");
        var (min, max) = c.Body.Bounds();
        Assert.Equal(0f, min.Y, 3);                                   // feet on the ground
        Assert.InRange(max.Y, c.Spec.Height - c.VoxelSize * 0.01f, c.Spec.Height + c.VoxelSize * 1.01f);
    }

    [Theory]
    [InlineData(1)] [InlineData(2)] [InlineData(3)] [InlineData(4)] [InlineData(5)]
    public void Body_is_mirror_symmetric(ulong seed)
    {
        var c = Make(seed, 24);
        foreach (var kv in c.Volume.Cells)
        {
            var (x, y, z) = kv.Key;
            Assert.True(c.Volume.TryGet(-x - 1, y, z, out var mirror), $"no mirror for ({x},{y},{z})");
            Assert.Equal(kv.Value.Color, mirror.Color);
        }
    }

    [Fact]
    public void Every_vertex_is_bound_to_a_valid_bone()
    {
        var c = Make(8, 32);
        Assert.All(c.Body.Joints, j => Assert.InRange(j, 0, c.Skeleton.Bones.Count - 1));
        Assert.Equal(c.Body.VertexCount, c.Body.Joints.Count);
        Assert.Equal(0, c.Body.Indices.Count % 3);
    }

    [Fact]
    public void Greedy_meshing_beats_one_quad_per_face_by_a_wide_margin()
    {
        var c = Make(8, 48);
        int naiveUpperBound = c.Volume.Count * 6 * 2;
        Assert.True(c.Body.TriangleCount * 4 < naiveUpperBound, $"{c.Body.TriangleCount} triangles for {c.Volume.Count} voxels");
    }

    [Fact]
    public void Skeleton_uses_unity_humanoid_names_and_parents_come_first()
    {
        var c = Make(1);
        Assert.Equal(HumanoidRig.BoneNames, c.Skeleton.Bones.Select(b => b.Name));
        for (int i = 0; i < c.Skeleton.Bones.Count; i++) Assert.True(c.Skeleton.Bones[i].Parent < i);
    }

    [Fact]
    public void Animation_loops_are_seamless()
    {
        var c = Make(2);
        foreach (var clip in c.Clips)
        {
            foreach (var keys in clip.Rotations.Where(k => k != null))
                Assert.True(Quaternion.Dot(keys![0], keys[^1]) > 0.99999f, clip.Name);
            Assert.Equal(clip.HipsTranslation[0], clip.HipsTranslation[^1]);
        }
    }

    [Theory]
    [InlineData(8)] [InlineData(24)] [InlineData(48)]
    public void Walk_keeps_a_foot_on_the_ground(int resolution)
    {
        var c = Make(4, resolution);
        var walk = c.Clips.Single(x => x.Name == "walk");
        Assert.True(walk.SpeedMetersPerSecond > 0.5f && walk.SpeedMetersPerSecond < 3f);
        int[] feet = { HumanoidRig.LeftFoot, HumanoidRig.RightFoot };
        for (int f = 0; f < 24; f++)
        {
            var (rot, tr) = walk.Sample(c.Skeleton, walk.Duration * f / 24);
            var skin = c.Skeleton.ComputeSkinning(c.Skeleton.ComputeWorld(rot, tr));
            float lowest = float.MaxValue;
            for (int i = 0; i < c.Body.VertexCount; i++)
                if (feet.Contains(c.Body.Joints[i]))
                    lowest = Math.Min(lowest, Vector3.Transform(c.Body.Positions[i], skin[c.Body.Joints[i]]).Y);
            // Lowest foot point stays within a few centimetres of the floor: no floating, no sinking.
            Assert.InRange(lowest, -0.05f * c.Spec.Height, 0.05f * c.Spec.Height);
        }
    }

    [Fact]
    public void Items_scale_with_the_character_not_the_resolution()
    {
        float Length(int res)
        {
            var c = VoxCritGenerator.Generate(new CharacterSpec { Seed = 1, Resolution = res, Equipment = new() { ["hand_r"] = new EquipmentSpec { Item = "sword" } } });
            var (min, max) = c.Slots.Single(s => s.Name == "hand_r").ItemMesh!.Bounds();
            return max.Z - min.Z;
        }
        Assert.InRange(Length(16), 0.8f, 1.3f);
        Assert.InRange(Length(48), 0.8f, 1.1f);
    }
}
