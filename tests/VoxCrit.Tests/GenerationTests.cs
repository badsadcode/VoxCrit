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
    public void Body_shape_and_materials_are_mirror_symmetric(ulong seed)
    {
        // Shades differ on purpose (wear is asymmetric); shape and materials must not.
        var c = Make(seed, 32);
        foreach (var kv in c.Volume.Cells)
        {
            var (x, y, z) = kv.Key;
            Assert.True(c.Volume.TryGet(-x - 1, y, z, out var mirror), $"no mirror for ({x},{y},{z})");
            Assert.Equal(Voxels.Mat.MaterialOf(kv.Value.Color), Voxels.Mat.MaterialOf(mirror.Color));
            Assert.Equal(Generation.Voxelizer.MirrorBone(kv.Value.Bone), mirror.Bone);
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
    public void Greedy_meshing_merges_faces()
    {
        var c = Make(8, 48);
        int exposedFaces = 0;
        foreach (var kv in c.Volume.Cells)
        {
            var (x, y, z) = kv.Key;
            foreach (var (dx, dy, dz) in new[] { (1, 0, 0), (-1, 0, 0), (0, 1, 0), (0, -1, 0), (0, 0, 1), (0, 0, -1) })
                if (!c.Volume.TryGet(x + dx, y + dy, z + dz, out var n) || n.Bone != kv.Value.Bone) exposedFaces++;
        }
        // One quad (2 triangles) per exposed face would be naive; merging must do clearly better.
        Assert.True(c.Body.TriangleCount < exposedFaces * 2 * 0.8, $"{c.Body.TriangleCount} triangles for {exposedFaces} faces");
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

    private static Generation.GeneratedCharacter Body(string parts, string body) =>
        VoxCritGenerator.Generate(SpecJson.Parse($$"""{ "seed": 1, "resolution": 40, "equipment": {}, "parts": {{parts}}, "body": {{body}} }"""));

    private static bool HasMaterial(Generation.GeneratedCharacter c, byte material) =>
        c.Volume.Cells.Any(kv => Voxels.Mat.MaterialOf(kv.Value.Color) == material);

    [Fact]
    public void Outfits_put_the_right_materials_on()
    {
        var bare = Body("""{ "outfit": "base" }""", "{}");
        var casual = Body("""{ "outfit": "casual" }""", "{}");
        var adventurer = Body("""{ "outfit": "adventurer" }""", "{}");
        Assert.True(HasMaterial(bare, Voxels.Mat.Underwear));
        Assert.False(HasMaterial(bare, Voxels.Mat.Shirt));
        Assert.True(HasMaterial(casual, Voxels.Mat.Shirt), "casual shirt");
        Assert.True(HasMaterial(casual, Voxels.Mat.Pants), "casual pants");
        Assert.True(HasMaterial(casual, Voxels.Mat.Buckle), "casual buckle");
        Assert.False(HasMaterial(casual, Voxels.Mat.Jacket));
        Assert.True(HasMaterial(adventurer, Voxels.Mat.Jacket), "jacket");
        Assert.True(HasMaterial(adventurer, Voxels.Mat.Glove), "gloves");
        Assert.True(HasMaterial(adventurer, Voxels.Mat.Leather), "pouches");
        Assert.True(HasMaterial(adventurer, Voxels.Mat.Shirt)); // visible through the open front
    }

    [Fact]
    public void Body_sliders_change_the_silhouette()
    {
        float Depth(string body)
        {
            // Depth of the belly region (spine bone), not the whole body: feet stick out further.
            var c = Body("""{ "outfit": "base", "hair": "bald", "beard": "none" }""", body);
            var zs = c.Volume.Cells.Where(kv => kv.Value.Bone == HumanoidRig.Spine).Select(kv => kv.Key.Z).ToList();
            return zs.Max() - zs.Min();
        }
        float Width(string body)
        {
            var c = Body("""{ "outfit": "base", "hair": "bald", "beard": "none" }""", body);
            // Pelvis plus thighs at hip-joint height (the outer hip voxels belong to the thighs).
            var xs = c.Volume.Cells.Where(kv => kv.Key.Y == (int)c.Anatomy.HipY &&
                    (kv.Value.Bone == HumanoidRig.Hips || kv.Value.Bone == HumanoidRig.LeftUpperLeg || kv.Value.Bone == HumanoidRig.RightUpperLeg))
                .Select(kv => kv.Key.X).ToList();
            return xs.Max() - xs.Min();
        }
        Assert.True(Depth("""{ "belly": 0.9 }""") > Depth("""{ "belly": 0 }"""));
        Assert.True(Width("""{ "hips": 1 }""") > Width("""{ "hips": 0 }"""));
    }

    public static IEnumerable<object[]> AllParts()
    {
        foreach (var hair in Catalog.Hair)
            foreach (var beard in Catalog.Beards)
                yield return new object[] { hair, beard };
    }

    [Theory]
    [MemberData(nameof(AllParts))]
    public void Every_hair_and_beard_combination_generates(string hair, string beard)
    {
        foreach (var res in new[] { 8, 40 })
        {
            var c = VoxCritGenerator.Generate(new CharacterSpec { Seed = 9, Resolution = res, Parts = new PartsSpec { Hair = hair, Beard = beard } });
            Assert.True(c.Body.TriangleCount > 0);
            if (hair != "bald" && res == 40) Assert.True(HasMaterial(c, Voxels.Mat.Hair));
        }
    }

    [Theory]
    [InlineData(8)] [InlineData(16)] [InlineData(40)] [InlineData(64)]
    public void Both_hands_and_feet_exist_at_every_resolution(int resolution)
    {
        var c = Make(3, resolution);
        foreach (var bone in new[] { HumanoidRig.LeftHand, HumanoidRig.RightHand, HumanoidRig.LeftFoot, HumanoidRig.RightFoot })
            Assert.Contains(c.Volume.Cells, kv => kv.Value.Bone == bone);
    }
}
