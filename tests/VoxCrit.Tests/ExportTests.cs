using System.Text.Json;
using VoxCrit.Spec;

namespace VoxCrit.Tests;

public class ExportTests
{
    private static byte[] Glb(string json) => VoxCritGenerator.ToGlb(VoxCritGenerator.Generate(SpecJson.Parse(json)));

    [Fact]
    public void Export_is_deterministic()
    {
        const string spec = """{ "seed": 77, "resolution": 32 }""";
        Assert.Equal(Glb(spec), Glb(spec));
    }

    [Fact]
    public void Glb_has_skin_animations_material_and_valid_accessors()
    {
        using var doc = GlbReader.Json(Glb("""{ "seed": 1 }"""));
        var root = doc.RootElement;
        Assert.Equal("2.0", root.GetProperty("asset").GetProperty("version").GetString());

        var skin = root.GetProperty("skins")[0];
        Assert.Equal(17, skin.GetProperty("joints").GetArrayLength());

        var anims = root.GetProperty("animations").EnumerateArray().Select(a => a.GetProperty("name").GetString()).ToList();
        Assert.Equal(new[] { "idle", "walk" }, anims);

        // The skinned mesh must be a scene root (its parent transform would be ignored).
        var sceneRoots = root.GetProperty("scenes")[0].GetProperty("nodes").EnumerateArray().Select(n => n.GetInt32()).ToList();
        var nodes = root.GetProperty("nodes");
        int bodyNode = Enumerable.Range(0, nodes.GetArrayLength()).Single(i => nodes[i].GetProperty("name").GetString() == "Body");
        Assert.Contains(bodyNode, sceneRoots);

        // Every accessor fits inside its buffer view.
        var views = root.GetProperty("bufferViews");
        foreach (var acc in root.GetProperty("accessors").EnumerateArray())
        {
            var view = views[acc.GetProperty("bufferView").GetInt32()];
            int comps = acc.GetProperty("type").GetString() switch { "SCALAR" => 1, "VEC2" => 2, "VEC3" => 3, "VEC4" => 4, "MAT4" => 16, _ => 0 };
            int size = acc.GetProperty("componentType").GetInt32() switch { 5121 => 1, 5123 => 2, _ => 4 };
            Assert.True(acc.GetProperty("count").GetInt32() * comps * size <= view.GetProperty("byteLength").GetInt32());
        }

        var sampler = root.GetProperty("samplers")[0];
        Assert.Equal(9728, sampler.GetProperty("magFilter").GetInt32()); // NEAREST
        Assert.True(root.GetProperty("scenes")[0].GetProperty("extras").GetProperty("voxcrit").TryGetProperty("spec", out _));
    }

    [Fact]
    public void Every_default_slot_is_exported_as_an_empty_node()
    {
        using var doc = GlbReader.Json(Glb("""{ "seed": 1, "equipment": {} }"""));
        var names = GlbReader.NodeNames(doc);
        foreach (var slot in Rigging.SlotCatalog.DefaultSlotNames) Assert.Contains("Slot_" + slot, names);
        Assert.DoesNotContain(names, n => n.StartsWith("Item_"));
    }

    [Theory]
    [InlineData("node", true, false)]
    [InlineData("mesh", false, true)]
    [InlineData("node+mesh", true, true)]
    [InlineData("merged", false, false)]
    public void Export_modes_produce_the_right_nodes(string mode, bool slotNode, bool itemNode)
    {
        var json = $$"""{ "seed": 1, "equipment": { "hand_r": { "item": "sword", "export": "{{mode}}" } } }""";
        using var doc = GlbReader.Json(Glb(json));
        var names = GlbReader.NodeNames(doc);
        Assert.Equal(slotNode, names.Contains("Slot_hand_r"));
        Assert.Equal(itemNode, names.Contains("Item_sword@hand_r"));
        int meshes = doc.RootElement.GetProperty("meshes").GetArrayLength();
        Assert.Equal(itemNode ? 2 : 1, meshes);
    }

    [Fact]
    public void Merged_items_end_up_in_the_body_mesh()
    {
        var plain = VoxCritGenerator.Generate(SpecJson.Parse("""{ "seed": 1, "equipment": {} }"""));
        var merged = VoxCritGenerator.Generate(SpecJson.Parse("""{ "seed": 1, "equipment": { "back": { "item": "sword", "export": "merged" } } }"""));
        Assert.True(merged.Body.TriangleCount > plain.Body.TriangleCount);
        Assert.Contains((byte)Rigging.HumanoidRig.Chest, merged.Body.Joints);
    }

    [Fact]
    public void Item_under_slot_node_has_no_extra_transform()
    {
        using var doc = GlbReader.Json(Glb("""{ "seed": 1, "equipment": { "hand_r": { "item": "sword", "export": "node+mesh" } } }"""));
        var item = doc.RootElement.GetProperty("nodes").EnumerateArray().Single(n => n.GetProperty("name").GetString() == "Item_sword@hand_r");
        Assert.False(item.TryGetProperty("translation", out _));
        Assert.False(item.TryGetProperty("rotation", out _));
    }

    [Fact]
    public void Png_encoder_writes_a_valid_header()
    {
        var png = Imaging.PngWriter.Encode(2, 3, new byte[2 * 3 * 4]);
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47 }, png.Take(4));
        Assert.Equal(2, (png[16] << 24) | (png[17] << 16) | (png[18] << 8) | png[19]);
        Assert.Equal(3, (png[20] << 24) | (png[21] << 16) | (png[22] << 8) | png[23]);
    }
}
