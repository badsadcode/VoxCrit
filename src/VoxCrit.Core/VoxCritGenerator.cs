using VoxCrit.Export;
using VoxCrit.Generation;
using VoxCrit.Imaging;
using VoxCrit.Spec;

namespace VoxCrit;

/// <summary>Entry point: spec → character → files.</summary>
public static class VoxCritGenerator
{
    public static GeneratedCharacter Generate(CharacterSpec spec) => Generate(SpecResolver.Resolve(spec));

    public static GeneratedCharacter Generate(ResolvedSpec spec) => spec.Species switch
    {
        "human" => HumanoidGenerator.Generate(spec),
        _ => throw new SpecException(new[] { $"species '{spec.Species}' is not supported yet" }),
    };

    public static byte[] ToGlb(GeneratedCharacter character) => GlbExporter.Export(character);

    public static Image Preview(GeneratedCharacter character, PreviewOptions? options = null) =>
        PreviewRenderer.Render(character, options ?? new PreviewOptions());
}
