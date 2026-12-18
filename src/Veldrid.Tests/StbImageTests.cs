using System;
using System.IO;
using Veldrid.StbImage;
using Xunit;

namespace Veldrid.Tests
{
    public class StbImageTests
    {
        private static string TestImagePath => Path.Combine(AppContext.BaseDirectory, "StbImageTest.png");
        private static string TestDdsPath => Path.Combine(AppContext.BaseDirectory, "StbImageTest.dds");

        [Fact]
        public void LoadsImageAndGeneratesMipmaps()
        {
            StbImageTexture texture = new StbImageTexture(TestImagePath, true, true);

            Assert.True(texture.Width > 0);
            Assert.True(texture.Height > 0);
            Assert.Equal(PixelFormat.R8_G8_B8_A8_UNorm_SRgb, texture.Format);
            Assert.True(texture.MipLevels > 1);
            Assert.Equal((int)(texture.Width * texture.Height * 4), texture.GetPixelData(0).Length);
        }

        [Fact]
        public void LoadsStreamWithoutMipmaps()
        {
            using FileStream stream = File.OpenRead(TestImagePath);
            StbImageTexture texture = new StbImageTexture(stream, false);

            Assert.Equal(1u, texture.MipLevels);
            Assert.Equal(PixelFormat.R8_G8_B8_A8_UNorm, texture.Format);
        }

        [Fact]
        public void DownscalesToMaxTextureSize()
        {
            StbImageTexture texture = new StbImageTexture(TestImagePath, true, true, 256);

            Assert.Equal(256u, texture.Width);
            Assert.Equal(256u, texture.Height);
            Assert.Equal(9u, texture.MipLevels);

            texture.MaxTextureSize = 128;

            Assert.False(texture.HasCpuData);
            Assert.Equal(128u, texture.Width);
            Assert.Equal(128u, texture.Height);
            Assert.Equal(8u, texture.MipLevels);
        }

        [Fact]
        public void LoadsCompressedDdsTexture()
        {
            DdsTexture texture = new DdsTexture(TestDdsPath, true, true);

            Assert.Equal(64u, texture.Width);
            Assert.Equal(64u, texture.Height);
            Assert.Equal(PixelFormat.BC7_UNorm_SRgb, texture.Format);
            Assert.Equal(7u, texture.MipLevels);
            Assert.Equal(4096, texture.GetPixelData(0).Length);

            texture.MaxTextureSize = 32;

            Assert.False(texture.HasCpuData);
            Assert.Equal(32u, texture.Width);
            Assert.Equal(32u, texture.Height);
            Assert.Equal(6u, texture.MipLevels);
        }

        [Fact]
        [Trait("Backend", "D3D11")]
        public void CreatesCompressedDdsDeviceTexture()
        {
            using GraphicsDevice gd = TestUtils.CreateD3D11Device();
            if (!gd.GetPixelFormatSupport(PixelFormat.BC7_UNorm_SRgb, TextureType.Texture2D, TextureUsage.Sampled))
            {
                return;
            }

            DdsTexture texture = new DdsTexture(TestDdsPath, true, true);
            using Texture first = texture.CreateDeviceTexture(gd, gd.ResourceFactory);
            Assert.Equal(PixelFormat.BC7_UNorm_SRgb, first.Format);
            Assert.False(texture.HasCpuData);

            using Texture second = texture.CreateDeviceTexture(gd, gd.ResourceFactory);
            Assert.Equal(first.Width, second.Width);
            Assert.Equal(first.Height, second.Height);
            Assert.Equal(first.MipLevels, second.MipLevels);
        }

        [Fact]
        [Trait("Backend", "D3D11")]
        public void ReleasesCpuDataAfterUploadAndReloads()
        {
            StbImageTexture texture = new StbImageTexture(TestImagePath, true, true);
            using GraphicsDevice gd = TestUtils.CreateD3D11Device();

            using Texture first = texture.CreateDeviceTexture(gd, gd.ResourceFactory);
            Assert.False(texture.HasCpuData);

            using Texture second = texture.CreateDeviceTexture(gd, gd.ResourceFactory);
            Assert.Equal(first.Width, second.Width);
            Assert.Equal(first.Height, second.Height);
            Assert.False(texture.HasCpuData);
        }

        [Fact]
        [Trait("Backend", "D3D11")]
        public void CreatesCubemapDeviceTexture()
        {
            using GraphicsDevice gd = TestUtils.CreateD3D11Device();
            StbImageCubemapTexture cubemap = new StbImageCubemapTexture(
                TestImagePath,
                TestImagePath,
                TestImagePath,
                TestImagePath,
                TestImagePath,
                TestImagePath,
                false);

            using Texture texture = cubemap.CreateDeviceTexture(gd, gd.ResourceFactory);

            Assert.Equal(TextureType.Texture2D, texture.Type);
            Assert.True((texture.Usage & TextureUsage.Cubemap) != 0);
            Assert.Equal(cubemap.Width, texture.Width);
        }
    }
}
