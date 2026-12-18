using System;
using System.IO;

namespace Veldrid.StbImage;

public sealed class StbImageCubemapTexture
{
    private const int FaceCount = 6;

    private readonly StbImageTexture[] _faces;
    private uint _width;
    private uint _height;
    private uint _mipLevels;

    public uint Width => _width != 0 ? _width : _faces[0].Width;
    public uint Height => _height != 0 ? _height : _faces[0].Height;
    public PixelFormat Format => _faces[0].Format;
    public uint PixelSizeInBytes => 4;
    public uint MipLevels => _mipLevels != 0 ? _mipLevels : _faces[0].MipLevels;
    public StbImageTexture this[int face] => _faces[face];

    public StbImageCubemapTexture(
        string positiveXPath,
        string negativeXPath,
        string positiveYPath,
        string negativeYPath,
        string positiveZPath,
        string negativeZPath,
        bool mipmap = true,
        bool srgb = false,
        uint maxTextureSize = 0)
        : this(
            CreateTexture(positiveXPath, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeXPath, mipmap, srgb, maxTextureSize),
            CreateTexture(positiveYPath, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeYPath, mipmap, srgb, maxTextureSize),
            CreateTexture(positiveZPath, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeZPath, mipmap, srgb, maxTextureSize))
    {
    }

    public StbImageCubemapTexture(
        Stream positiveXStream,
        Stream negativeXStream,
        Stream positiveYStream,
        Stream negativeYStream,
        Stream positiveZStream,
        Stream negativeZStream,
        bool mipmap = true,
        bool srgb = false,
        uint maxTextureSize = 0)
        : this(
            CreateTexture(positiveXStream, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeXStream, mipmap, srgb, maxTextureSize),
            CreateTexture(positiveYStream, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeYStream, mipmap, srgb, maxTextureSize),
            CreateTexture(positiveZStream, mipmap, srgb, maxTextureSize),
            CreateTexture(negativeZStream, mipmap, srgb, maxTextureSize))
    {
    }

    private StbImageCubemapTexture(StbImageTexture positiveX, StbImageTexture negativeX, StbImageTexture positiveY,
        StbImageTexture negativeY, StbImageTexture positiveZ, StbImageTexture negativeZ)
    {
        _faces = [positiveX, negativeX, positiveY, negativeY, positiveZ, negativeZ];
    }

    public unsafe Texture CreateDeviceTexture(GraphicsDevice gd, ResourceFactory factory)
    {
        uint width = _faces[0].Width;
        uint height = _faces[0].Height;
        uint mipLevels = _faces[0].MipLevels;
        _width = width;
        _height = height;
        _mipLevels = mipLevels;

        Texture texture = factory.CreateTexture(TextureDescription.Texture2D(
            width,
            height,
            mipLevels,
            1,
            Format,
            TextureUsage.Sampled | TextureUsage.Cubemap));

        try
        {
            for (uint face = 0; face < FaceCount; face++)
            {
                StbImageTexture faceTexture = _faces[face];
                if (faceTexture.Width != width || faceTexture.Height != height || faceTexture.MipLevels != mipLevels)
                {
                    throw new ArgumentException("Cubemap faces must have the same dimensions.");
                }

                for (uint level = 0; level < mipLevels; level++)
                {
                    MipLevel mip = faceTexture.GetMipLevel(level);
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
                            face);
                    }
                }

                faceTexture.ReleaseCpuData();
            }
        }
        catch
        {
            texture.Dispose();
            throw;
        }
        finally
        {
            for (int i = 0; i < FaceCount; i++)
            {
                _faces[i].ReleaseCpuData();
            }
        }

        return texture;
    }

    private static StbImageTexture CreateTexture(string path, bool mipmap, bool srgb, uint maxTextureSize)
    {
        return new StbImageTexture(path, mipmap, srgb, maxTextureSize);
    }

    private static StbImageTexture CreateTexture(Stream stream, bool mipmap, bool srgb, uint maxTextureSize)
    {
        return new StbImageTexture(stream, mipmap, srgb, maxTextureSize);
    }
}
