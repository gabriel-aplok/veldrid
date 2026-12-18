using Veldrid;

namespace Veldrid.StbImage;

public interface ITextureDataSource
{
    uint Width { get; }
    uint Height { get; }
    PixelFormat Format { get; }
    uint MipLevels { get; }
    uint MaxTextureSize { get; set; }
    Texture CreateDeviceTexture(GraphicsDevice gd, ResourceFactory factory);
}
