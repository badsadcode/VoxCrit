using VoxCrit.Spec;

namespace VoxCrit.Tests;

public class SpecTests
{
    [Fact]
    public void Same_seed_resolves_to_same_character()
    {
        var a = SpecResolver.Resolve(new CharacterSpec { Seed = 123 });
        var b = SpecResolver.Resolve(new CharacterSpec { Seed = 123 });
        Assert.Equal(SpecJson.Serialize(a.ToSpec()), SpecJson.Serialize(b.ToSpec()));
    }

    [Fact]
    public void Different_seeds_differ()
    {
        var names = Enumerable.Range(0, 20).Select(i => SpecJson.Serialize(SpecResolver.Resolve(new CharacterSpec { Seed = (ulong)i }).ToSpec()));
        Assert.Equal(20, names.Distinct().Count());
    }

    [Fact]
    public void Pinning_one_field_does_not_change_the_others()
    {
        var free = SpecResolver.Resolve(new CharacterSpec { Seed = 99 });
        var pinned = SpecResolver.Resolve(new CharacterSpec { Seed = 99, Palette = new PaletteSpec { Hair = "#00ff00" } });
        Assert.Equal("#00ff00", pinned.HairColor.ToHex());
        Assert.Equal(free.Skin, pinned.Skin);
        Assert.Equal(free.Hair, pinned.Hair);
        Assert.Equal(free.Height, pinned.Height);
        Assert.Equal(free.Name, pinned.Name);
    }

    [Fact]
    public void Resolved_spec_round_trips_through_json()
    {
        var r = SpecResolver.Resolve(new CharacterSpec { Seed = 5 });
        var again = SpecResolver.Resolve(SpecJson.Parse(SpecJson.Serialize(r.ToSpec())));
        Assert.Equal(SpecJson.Serialize(r.ToSpec()), SpecJson.Serialize(again.ToSpec()));
    }

    [Fact]
    public void Invalid_spec_lists_every_problem()
    {
        var spec = SpecJson.Parse("""
            {
              "resolution": 3,
              "parts": { "hair": "afro-mullet" },
              "palette": { "skin": "pink" },
              "equipment": { "tail": { "item": "sword" }, "hand_r": { "item": "banana", "export": "glue" } }
            }
            """);
        var ex = Assert.Throws<SpecException>(() => SpecResolver.Resolve(spec));
        Assert.Contains(ex.Errors, e => e.Contains("resolution"));
        Assert.Contains(ex.Errors, e => e.Contains("parts.hair"));
        Assert.Contains(ex.Errors, e => e.Contains("palette.skin"));
        Assert.Contains(ex.Errors, e => e.Contains("unknown slot 'tail'"));
        Assert.Contains(ex.Errors, e => e.Contains("banana"));
        Assert.Contains(ex.Errors, e => e.Contains("glue"));
    }

    [Fact]
    public void Custom_slots_are_accepted_for_equipment()
    {
        var spec = SpecJson.Parse("""
            { "seed": 1, "slots": { "tail": { "bone": "Hips", "offset": [0, 0, -0.2] } },
              "equipment": { "tail": { "item": "sword", "export": "mesh" } } }
            """);
        var r = SpecResolver.Resolve(spec);
        Assert.True(r.CustomSlots.ContainsKey("tail"));
    }

    [Fact]
    public void Json_accepts_comments_and_trailing_commas()
    {
        var spec = SpecJson.Parse("""
            {
              // a comment
              "seed": 3,
            }
            """);
        Assert.Equal(3UL, spec.Seed);
    }

    [Fact]
    public void Schema_is_embedded_and_valid_json()
    {
        using var doc = System.Text.Json.JsonDocument.Parse(SpecJson.Schema());
        Assert.Equal("VoxCrit character spec", doc.RootElement.GetProperty("title").GetString());
    }
}
