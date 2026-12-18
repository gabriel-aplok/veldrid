using System;

namespace Veldrid.StbImage;

internal sealed class MipLevel
{
    public byte[] Data { get; }
    public int Width { get; }
    public int Height { get; }

    public MipLevel(byte[] data, int width, int height)
    {
        Data = data;
        Width = width;
        Height = height;
    }
}

internal static class MipmapHelper
{
    private const int BytesPerPixel = 4;

    public static int ComputeMipLevels(int width, int height)
    {
        int levels = 1;
        while (width > 1 || height > 1)
        {
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
            levels++;
        }
        return levels;
    }

    public static MipLevel DownscaleToMaxDimension(byte[] pixels, int width, int height, uint maxDimension)
    {
        MipLevel level = new MipLevel(pixels, width, height);
        while (maxDimension > 0 && ((uint)level.Width > maxDimension || (uint)level.Height > maxDimension))
        {
            level = Downsample(level);
        }
        return level;
    }

    public static MipLevel[] GenerateMipmaps(byte[] pixels, int width, int height)
    {
        MipLevel[] levels = new MipLevel[ComputeMipLevels(width, height)];
        levels[0] = new MipLevel(pixels, width, height);
        for (int i = 1; i < levels.Length; i++)
        {
            MipLevel previous = levels[i - 1];
            levels[i] = Downsample(previous);
        }
        return levels;
    }

    private static MipLevel Downsample(MipLevel source)
    {
        int width = Math.Max(1, source.Width / 2);
        int height = Math.Max(1, source.Height / 2);
        byte[] data = new byte[width * height * BytesPerPixel];

        for (int y = 0; y < height; y++)
        {
            int sy0 = Math.Min(source.Height - 1, y * 2);
            int sy1 = Math.Min(source.Height - 1, y * 2 + 1);
            for (int x = 0; x < width; x++)
            {
                int sx0 = Math.Min(source.Width - 1, x * 2);
                int sx1 = Math.Min(source.Width - 1, x * 2 + 1);

                int p00 = (sy0 * source.Width + sx0) * BytesPerPixel;
                int p10 = (sy0 * source.Width + sx1) * BytesPerPixel;
                int p01 = (sy1 * source.Width + sx0) * BytesPerPixel;
                int p11 = (sy1 * source.Width + sx1) * BytesPerPixel;
                int destination = (y * width + x) * BytesPerPixel;

                for (int channel = 0; channel < BytesPerPixel; channel++)
                {
                    int sum = source.Data[p00 + channel]
                        + source.Data[p10 + channel]
                        + source.Data[p01 + channel]
                        + source.Data[p11 + channel];
                    data[destination + channel] = (byte)((sum + 2) / 4);
                }
            }
        }

        return new MipLevel(data, width, height);
    }
}
