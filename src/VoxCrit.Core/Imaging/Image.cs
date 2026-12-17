using System;
using VoxCrit.Voxels;

namespace VoxCrit.Imaging;

/// <summary>Simple RGBA8 image.</summary>
public sealed class Image
{
    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }

    public Image(int width, int height, Rgba fill = default)
    {
        Width = width; Height = height; Pixels = new byte[width * height * 4];
        for (int i = 0; i < width * height; i++)
        {
            Pixels[i * 4] = fill.R; Pixels[i * 4 + 1] = fill.G; Pixels[i * 4 + 2] = fill.B; Pixels[i * 4 + 3] = fill.A;
        }
    }

    public void Blit(Image src, int dx, int dy)
    {
        for (int y = 0; y < src.Height; y++)
        {
            int ty = dy + y;
            if (ty < 0 || ty >= Height) continue;
            for (int x = 0; x < src.Width; x++)
            {
                int tx = dx + x;
                if (tx < 0 || tx >= Width) continue;
                Buffer.BlockCopy(src.Pixels, (y * src.Width + x) * 4, Pixels, (ty * Width + tx) * 4, 4);
            }
        }
    }

    /// <summary>Box-filter downsample by an integer factor.</summary>
    public Image Downsample(int factor)
    {
        var dst = new Image(Width / factor, Height / factor);
        int n = factor * factor;
        for (int y = 0; y < dst.Height; y++)
            for (int x = 0; x < dst.Width; x++)
            {
                int r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < factor; sy++)
                    for (int sx = 0; sx < factor; sx++)
                    {
                        int i = ((y * factor + sy) * Width + x * factor + sx) * 4;
                        r += Pixels[i]; g += Pixels[i + 1]; b += Pixels[i + 2]; a += Pixels[i + 3];
                    }
                int o = (y * dst.Width + x) * 4;
                dst.Pixels[o] = (byte)(r / n); dst.Pixels[o + 1] = (byte)(g / n); dst.Pixels[o + 2] = (byte)(b / n); dst.Pixels[o + 3] = (byte)(a / n);
            }
        return dst;
    }

    public byte[] ToPng() => PngWriter.Encode(Width, Height, Pixels);
}
