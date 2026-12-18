using StbImageSharp;
using System;
using System.IO;

namespace Veldrid.StbImage;

public sealed class StbImageTexture : ITextureDataSource
{
    private readonly string _sourcePath;
    private readonly bool _mipmap;

    private MipLevel[] _levels;
    private uint _width;
    private uint _height;
    private uint _mipLevels;
    private uint _maxTextureSize;

    public uint Width
    {
        get
        {
            EnsureDataLoaded();
            return _width;
        }
    }

    public uint Height
    {
        get
        {
            EnsureDataLoaded();
            return _height;
        }
    }

    public PixelFormat Format { get; }
    public uint PixelSizeInBytes => 4;

    public uint MipLevels
    {
        get
        {
            EnsureDataLoaded();
            return _mipLevels;
        }
    }

    public bool HasCpuData => _levels != null;

    public uint MaxTextureSize
    {
        get => _maxTextureSize;
        set
        {
            if (_maxTextureSize == value)
            {
                return;
            }
            if (_sourcePath == null)
            {
                throw new InvalidOperationException("MaxTextureSize cannot change after loading from a stream.");
            }

            _maxTextureSize = value;
            _levels = null;
            _width = 0;
            _height = 0;
            _mipLevels = 0;
        }
    }

    public StbImageTexture(string path, bool mipmap = true, bool srgb = false, uint maxTextureSize = 0)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new ArgumentException("Image path must not be empty.", nameof(path));
        }

        _sourcePath = path;
        _mipmap = mipmap;
        _maxTextureSize = maxTextureSize;
        Format = srgb ? PixelFormat.R8_G8_B8_A8_UNorm_SRgb : PixelFormat.R8_G8_B8_A8_UNorm;
    }

    public StbImageTexture(Stream stream, bool mipmap = true, bool srgb = false, uint maxTextureSize = 0)
    {
        _mipmap = mipmap;
        _maxTextureSize = maxTextureSize;
        Format = srgb ? PixelFormat.R8_G8_B8_A8_UNorm_SRgb : PixelFormat.R8_G8_B8_A8_UNorm;
        LoadLevels(LoadImage(stream));
    }

    public ReadOnlySpan<byte> GetPixelData(uint mipLevel)
    {
        EnsureDataLoaded();
        return _levels[ValidateMipLevel(mipLevel)].Data;
    }

    public unsafe Texture CreateDeviceTexture(GraphicsDevice gd, ResourceFactory factory)
    {
        EnsureDataLoaded();

        Texture texture = factory.CreateTexture(TextureDescription.Texture2D(
            _width,
            _height,
            _mipLevels,
            1,
            Format,
            TextureUsage.Sampled));

        try
        {
            for (uint level = 0; level < _mipLevels; level++)
            {
                MipLevel mip = _levels[level];
                fixed (byte* data = mip.Data)
                {
                    gd.UpdateTexture(
                        texture,
                        (IntPtr)data,
                        (uint)mip.Data.Length,
                        0, 0, 0,
                        (uint)mip.Width,
                        (uint)mip.Height,
                        1,
                        level,
                        0);
                }
            }
        }
        catch
        {
            texture.Dispose();
            throw;
        }

        ReleaseCpuData();
        return texture;
    }

    public void ReleaseCpuData()
    {
        if (_sourcePath != null)
        {
            _levels = null;
        }
    }

    internal MipLevel GetMipLevel(uint mipLevel)
    {
        EnsureDataLoaded();
        return _levels[ValidateMipLevel(mipLevel)];
    }

    private void EnsureDataLoaded()
    {
        if (_levels != null)
        {
            return;
        }

        if (_sourcePath == null)
        {
            throw new InvalidOperationException("Texture data cannot be reloaded because the source is a stream.");
        }

        LoadLevels(LoadImage(_sourcePath));
    }

    private void LoadLevels(ImageResult image)
    {
        ValidateImage(image);
        MipLevel baseLevel = MipmapHelper.DownscaleToMaxDimension(image.Data, image.Width, image.Height, _maxTextureSize);
        _width = (uint)baseLevel.Width;
        _height = (uint)baseLevel.Height;
        _levels = _mipmap
            ? MipmapHelper.GenerateMipmaps(baseLevel.Data, baseLevel.Width, baseLevel.Height)
            : [baseLevel];
        _mipLevels = (uint)_levels.Length;
    }

    private int ValidateMipLevel(uint mipLevel)
    {
        if (mipLevel >= _mipLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(mipLevel));
        }
        return (int)mipLevel;
    }

    internal static ImageResult LoadImage(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return LoadImage(stream);
    }

    internal static ImageResult LoadImage(Stream stream)
    {
        ImageResult image = ImageResult.FromStream(stream, ColorComponents.RedGreenBlueAlpha);
        ValidateImage(image);
        return image;
    }

    private static void ValidateImage(ImageResult image)
    {
        if (image.Width <= 0 || image.Height <= 0)
        {
            throw new VeldridException("The image has invalid dimensions.");
        }
        if (image.Data == null || image.Data.Length < image.Width * image.Height * 4)
        {
            throw new VeldridException("The image pixel data is incomplete.");
        }
    }
}
