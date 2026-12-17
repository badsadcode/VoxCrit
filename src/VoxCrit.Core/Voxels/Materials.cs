namespace VoxCrit.Voxels;

/// <summary>
/// Materials. While a character is being built, voxels store a material id. The shading pass then
/// picks one of 8 shades per material (dark to light), and the final voxel colour is the palette index
/// <c>material * 8 + shade</c>. So the 256-entry palette holds 31 materials x 8 shades.
/// </summary>
public static class Mat
{
    public const byte Empty = 0;
    public const byte Skin = 1;
    public const byte Hair = 2;
    public const byte Pupil = 3;
    public const byte EyeWhite = 4;
    public const byte Mouth = 5;
    public const byte Brow = 6;
    public const byte Shirt = 7;
    public const byte Pants = 8;
    public const byte Shoes = 9;
    public const byte Sole = 10;
    public const byte Belt = 11;
    public const byte Buckle = 12;
    public const byte Jacket = 13;
    public const byte Underwear = 14;
    public const byte Metal = 15;
    public const byte MetalDark = 16;
    public const byte Gold = 17;
    public const byte Leather = 18;
    public const byte Wood = 19;
    public const byte Stubble = 20;
    public const byte Blush = 21;
    public const byte Glove = 22;

    public const int Count = 23;
    public const int Shades = 8;
    /// <summary>The shade a material gets before lighting and wear are applied.</summary>
    public const int BaseShade = 4;

    public static byte PaletteIndex(byte material, int shade) =>
        (byte)(material * Shades + (shade < 0 ? 0 : shade >= Shades ? Shades - 1 : shade));

    public static byte MaterialOf(byte paletteIndex) => (byte)(paletteIndex / Shades);

    /// <summary>How a material reacts to the shading pass.</summary>
    public readonly struct Look
    {
        /// <summary>Random shade variation (0 = clean, 2 = very worn/mottled).</summary>
        public readonly float Wear;
        /// <summary>Scale of the wear pattern in voxels (small = speckled, large = blotchy).</summary>
        public readonly float WearScale;
        /// <summary>Flat materials (eyes, mouth) ignore lighting so features stay crisp.</summary>
        public readonly bool Flat;
        /// <summary>Vertical streaks (hair strands).</summary>
        public readonly bool Streaks;

        public Look(float wear, float wearScale, bool flat = false, bool streaks = false)
        { Wear = wear; WearScale = wearScale; Flat = flat; Streaks = streaks; }
    }

    public static Look LookOf(byte material) => material switch
    {
        Skin => new Look(0.2f, 4f),
        Blush => new Look(0.3f, 3f),
        Hair => new Look(1.4f, 1.5f, streaks: true),
        Brow => new Look(0f, 1f),
        Pupil or EyeWhite or Mouth => new Look(0f, 1f, flat: true),
        Shirt or Underwear => new Look(0.5f, 3f),
        Pants => new Look(0.6f, 3f),
        Jacket => new Look(0.75f, 3f),
        Shoes or Glove or Leather or Belt => new Look(1.1f, 1.5f),
        Sole => new Look(0.5f, 2f),
        Metal or MetalDark or Gold or Buckle => new Look(0.6f, 1.5f),
        Wood => new Look(1.2f, 1.2f, streaks: true),
        Stubble => new Look(1.2f, 1f),
        _ => new Look(0.5f, 2f),
    };
}
