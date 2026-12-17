using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VoxCrit.Spec;

/// <summary>JSON (de)serialization for character specs.</summary>
public static class SpecJson
{
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static CharacterSpec Parse(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<CharacterSpec>(json, Options) ?? new CharacterSpec();
        }
        catch (JsonException ex)
        {
            throw new SpecException(new[] { $"JSON error: {ex.Message}" });
        }
    }

    public static string Serialize(CharacterSpec spec) => JsonSerializer.Serialize(spec, Options);

    /// <summary>The JSON Schema for character specs (draft 2020-12).</summary>
    public static string Schema()
    {
        using var s = typeof(SpecJson).Assembly.GetManifestResourceStream("VoxCrit.character.schema.json")!;
        using var reader = new StreamReader(s);
        return reader.ReadToEnd();
    }
}
