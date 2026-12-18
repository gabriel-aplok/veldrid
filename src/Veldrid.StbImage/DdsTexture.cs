using System;
using System.Buffers.Binary;
using System.IO;

namespace Veldrid.StbImage;

public sealed class DdsTexture : ITextureDataSource
{
    private const uint DdsMagic = 0x20534444;
    private const uint FourCcDx10 = 0x30315844;
    private const uint DdsHeaderSize = 124;
    private const uint PixelFormatSize = 32;
    private const uint ResourceDimensionTexture2D = 3;
    private const uint CubemapFlag = 0x4;
    private const int DdsHeaderBytes = 128;
    private const int Dx10HeaderBytes = 20;

    private readonly string _sourcePath;
    private readonly bool _mipmap;
    private readonly bool _srgb;

    private MipLevel[] _levels;
    private uint _width;
    private uint _height;
    private uint _mipLevels;
    private uint _maxTextureSize;
    private PixelFormat _format;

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

    public PixelFormat Format
    {
        get
        {
            EnsureDataLoaded();
            return _format;
        }
    }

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

            _maxTextureSize = value;
            _levels = null;
            _width = 0;
            _height = 0;
            _mipLevels = 0;
        }
    }

    public DdsTexture(string path, bool mipmap = true, bool srgb = false, uint maxTextureSize = 0)
    {
        if (string.IsNullOrEmpty(path))
        {
            throw new ArgumentException("DDS path must not be empty.", nameof(path));
        }

        _sourcePath = path;
        _mipmap = mipmap;
        _srgb = srgb;
        _maxTextureSize = maxTextureSize;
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
            _format,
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
        _levels = null;
    }

    private void EnsureDataLoaded()
    {
        if (_levels != null)
        {
            return;
        }

        LoadLevels();
    }

    private void LoadLevels()
    {
        byte[] fileData = File.ReadAllBytes(_sourcePath);
        if (fileData.Length < DdsHeaderBytes + Dx10HeaderBytes)
        {
            throw new VeldridException("DDS file is truncated.");
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(0, 4)) != DdsMagic)
        {
            throw new VeldridException("The file is not a DDS image.");
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(4, 4)) != DdsHeaderSize
            || BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(76, 4)) != PixelFormatSize)
        {
            throw new VeldridException("The DDS header is invalid.");
        }
        if (BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(84, 4)) != FourCcDx10)
        {
            throw new VeldridException("Only DX10 DDS files are supported.");
        }

        uint height = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(12, 4));
        uint width = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(16, 4));
        uint mipMapCount = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(28, 4));
        uint dxgiFormat = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(128, 4));
        uint resourceDimension = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(132, 4));
        uint miscFlag = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(136, 4));
        uint arraySize = BinaryPrimitives.ReadUInt32LittleEndian(fileData.AsSpan(140, 4));

        if (width == 0 || height == 0)
        {
            throw new VeldridException("The DDS image has invalid dimensions.");
        }
        if (resourceDimension != ResourceDimensionTexture2D || arraySize != 1 || (miscFlag & CubemapFlag) != 0)
        {
            throw new VeldridException("Only single 2D DDS textures are supported.");
        }

        PixelFormat baseFormat = MapFormat(dxgiFormat);
        uint blockSize = GetBlockSize(baseFormat);
        int mipCount = (int)Math.Max(1u, mipMapCount);
        MipLevel[] allLevels = new MipLevel[mipCount];
        int offset = DdsHeaderBytes + Dx10HeaderBytes;
        uint levelWidth = width;
        uint levelHeight = height;

        for (int i = 0; i < mipCount; i++)
        {
            uint dataSize = GetLevelSize(levelWidth, levelHeight, blockSize);
            if (dataSize > fileData.Length - offset)
            {
                throw new VeldridException("DDS file is truncated.");
            }

            byte[] data = new byte[dataSize];
            Buffer.BlockCopy(fileData, offset, data, 0, (int)dataSize);
            offset += (int)dataSize;
            allLevels[i] = new MipLevel(data, (int)levelWidth, (int)levelHeight);
            levelWidth = Math.Max(1u, levelWidth / 2);
            levelHeight = Math.Max(1u, levelHeight / 2);
        }

        int startLevel = 0;
        while (_maxTextureSize > 0
            && ((uint)allLevels[startLevel].Width > _maxTextureSize || (uint)allLevels[startLevel].Height > _maxTextureSize))
        {
            if (startLevel == allLevels.Length - 1)
            {
                throw new VeldridException("DDS mip chain does not contain a level within MaxTextureSize.");
            }
            startLevel++;
        }

        MipLevel[] selectedLevels = new MipLevel[allLevels.Length - startLevel];
        Array.Copy(allLevels, startLevel, selectedLevels, 0, selectedLevels.Length);
        if (!_mipmap && selectedLevels.Length > 1)
        {
            selectedLevels = [selectedLevels[0]];
        }

        _levels = selectedLevels;
        _width = (uint)selectedLevels[0].Width;
        _height = (uint)selectedLevels[0].Height;
        _mipLevels = (uint)selectedLevels.Length;
        _format = _srgb ? ToSrgb(baseFormat) : baseFormat;
    }

    private int ValidateMipLevel(uint mipLevel)
    {
        if (mipLevel >= _mipLevels)
        {
            throw new ArgumentOutOfRangeException(nameof(mipLevel));
        }
        return (int)mipLevel;
    }

    private static PixelFormat MapFormat(uint dxgiFormat)
    {
        return dxgiFormat switch
        {
            71 or 72 => PixelFormat.BC1_Rgba_UNorm,
            74 or 75 => PixelFormat.BC2_UNorm,
            77 or 78 => PixelFormat.BC3_UNorm,
            80 => PixelFormat.BC4_UNorm,
            81 => PixelFormat.BC4_SNorm,
            83 => PixelFormat.BC5_UNorm,
            84 => PixelFormat.BC5_SNorm,
            98 or 99 => PixelFormat.BC7_UNorm,
            _ => throw new VeldridException($"Unsupported DDS DXGI format {dxgiFormat}.")
        };
    }

    private static PixelFormat ToSrgb(PixelFormat format)
    {
        return format switch
        {
            PixelFormat.BC1_Rgba_UNorm => PixelFormat.BC1_Rgba_UNorm_SRgb,
            PixelFormat.BC2_UNorm => PixelFormat.BC2_UNorm_SRgb,
            PixelFormat.BC3_UNorm => PixelFormat.BC3_UNorm_SRgb,
            PixelFormat.BC7_UNorm => PixelFormat.BC7_UNorm_SRgb,
            _ => format
        };
    }

    private static uint GetBlockSize(PixelFormat format)
    {
        return format switch
        {
            PixelFormat.BC1_Rgba_UNorm or PixelFormat.BC4_UNorm or PixelFormat.BC4_SNorm => 8,
            PixelFormat.BC2_UNorm or PixelFormat.BC3_UNorm or PixelFormat.BC5_UNorm or PixelFormat.BC5_SNorm or PixelFormat.BC7_UNorm => 16,
            _ => throw new VeldridException($"Unsupported DDS pixel format {format}.")
        };
    }

    private static uint GetLevelSize(uint width, uint height, uint blockSize)
    {
        uint blocksWide = (width + 3) / 4;
        uint blocksHigh = (height + 3) / 4;
        return blocksWide * blocksHigh * blockSize;
    }
}
