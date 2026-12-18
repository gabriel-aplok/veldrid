using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Veldrid;

/// <summary>
/// Internal debug text overlay drawn over the swapchain before it is presented.
/// </summary>
public sealed class DebugTextOverlay : IDisposable
{
    private const int GlyphWidth = 8;
    private const int GlyphHeight = 8;
    private const int CellWidth = 8;
    private const int CellHeight = 10;
    private const int AtlasColumns = 16;
    private const int AtlasRows = 6;
    private const int AtlasWidth = AtlasColumns * GlyphWidth;
    private const int AtlasHeight = AtlasRows * GlyphHeight;
    private const int FirstChar = 32;
    private const int LastChar = 126;
    private const int GlyphCount = LastChar - FirstChar + 1;
    private const int WhiteGlyphX = 15 * GlyphWidth;
    private const int WhiteGlyphY = 5 * GlyphHeight;
    private const int DefaultTargetWidth = 640;
    private const int DefaultTargetHeight = 480;
    private const int InitialVertexCapacity = 4096;

    private static readonly RgbaByte[] s_palette =
    {
        new RgbaByte(0, 0, 0, 255),
        new RgbaByte(0, 0, 170, 255),
        new RgbaByte(0, 170, 0, 255),
        new RgbaByte(0, 170, 170, 255),
        new RgbaByte(170, 0, 0, 255),
        new RgbaByte(170, 0, 170, 255),
        new RgbaByte(170, 85, 0, 255),
        new RgbaByte(170, 170, 170, 255),
        new RgbaByte(85, 85, 85, 255),
        new RgbaByte(85, 85, 255, 255),
        new RgbaByte(85, 255, 85, 255),
        new RgbaByte(85, 255, 255, 255),
        new RgbaByte(255, 85, 85, 255),
        new RgbaByte(255, 85, 255, 255),
        new RgbaByte(255, 255, 85, 255),
        new RgbaByte(255, 255, 255, 255),
    };

    private static readonly Lazy<byte[]> s_fontAtlas = new Lazy<byte[]>(BuildFontAtlas);

    private readonly GraphicsDevice _gd;
    private readonly List<DebugImage> _activeImages = new List<DebugImage>();
    private readonly Dictionary<(int Width, int Height), Stack<DebugImage>> _imagePool
        = new Dictionary<(int, int), Stack<DebugImage>>();
    private readonly List<DebugImage> _allImages = new List<DebugImage>();
    private readonly List<DebugImageBatch> _imageBatches = new List<DebugImageBatch>();

    private DebugCell[] _cells = Array.Empty<DebugCell>();
    private int _columns;
    private int _rows;
    private int _scale = 1;
    private System.Numerics.Vector2 _padding;
    private bool _enabled;
    private bool _explicitlyConfigured;
    private bool _disposed;

    private DebugTextVertex[] _vertices = Array.Empty<DebugTextVertex>();
    private int _vertexCount;
    private DeviceBuffer _vertexBuffer;
    private CommandList _commandList;
    private Texture _fontTexture;
    private TextureView _fontTextureView;
    private ResourceLayout _resourceLayout;
    private ResourceSet _fontResourceSet;
    private Shader _vertexShader;
    private Shader _fragmentShader;
    private Pipeline _pipeline;
    private OutputDescription _pipelineOutput;
    private bool _pipelineCreated;

    /// <summary>
    /// Enables or disables drawing of the debug text overlay without clearing its contents.
    /// </summary>
    public bool Enabled
    {
        get => _enabled;
        set
        {
            _enabled = value;
            _explicitlyConfigured = true;
        }
    }

    /// <summary>
    /// Size of the debug text grid in characters.
    /// </summary>
    public int Columns
    {
        get
        {
            EnsureGridForTarget();
            return _columns;
        }
    }

    /// <summary>
    /// Size of the debug text grid in rows.
    /// </summary>
    public int Rows
    {
        get
        {
            EnsureGridForTarget();
            return _rows;
        }
    }

    /// <summary>
    /// Integer scale factor for text and image quads.
    /// </summary>
    public int Scale
    {
        get => _scale;
        set
        {
            int newScale = Math.Max(1, value);
            if (_scale == newScale)
            {
                return;
            }

            _scale = newScale;
            ResizeGrid(GetTargetWidth(), GetTargetHeight());
        }
    }

    /// <summary>
    /// Padding in output pixels around the text grid and image content.
    /// X is applied to the left and right edges, Y to the top and bottom edges.
    /// </summary>
    public System.Numerics.Vector2 Padding
    {
        get => _padding;
        set
        {
            System.Numerics.Vector2 newPadding = new System.Numerics.Vector2(
                Math.Max(0f, value.X),
                Math.Max(0f, value.Y));
            if (_padding == newPadding)
            {
                return;
            }

            _padding = newPadding;
            ResizeGrid(GetTargetWidth(), GetTargetHeight());
        }
    }

    internal DebugTextOverlay(GraphicsDevice gd)
    {
        _gd = gd ?? throw new ArgumentNullException(nameof(gd));
    }

    /// <summary>
    /// Clears debug text and images. The attribute is the default background color for all cells.
    /// </summary>
    public void Clear(byte attr = 0)
    {
        AutoEnable();
        EnsureGridForTarget();
        Array.Fill(_cells, new DebugCell((byte)' ', attr));
        ReleaseActiveImages();
    }

    /// <summary>
    /// Draws plain text at character-grid coordinates.
    /// </summary>
    public void Print(int x, int y, byte attr, string text)
    {
        if (text == null)
        {
            throw new ArgumentNullException(nameof(text));
        }

        WriteText(x, y, attr, text);
    }

    /// <summary>
    /// Draws interpolated text at character-grid coordinates.
    /// </summary>
    public void Print(int x, int y, byte attr, ref DefaultInterpolatedStringHandler handler)
    {
        WriteText(x, y, attr, handler.ToStringAndClear());
    }

    /// <summary>
    /// Draws formatted text at character-grid coordinates.
    /// </summary>
    public void Printf(int x, int y, byte attr, string format, params object[] args)
    {
        if (format == null)
        {
            throw new ArgumentNullException(nameof(format));
        }

        WriteText(x, y, attr, string.Format(CultureInfo.InvariantCulture, format, args));
    }

    /// <summary>
    /// Draws an RGBA8 image at overlay pixel coordinates. The image remains until Clear is called.
    /// </summary>
    public void Image(int x, int y, int width, int height, ReadOnlySpan<RgbaByte> pixels, int pitch = 0)
    {
        if (width <= 0 || height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Image dimensions must be positive.");
        }

        int sourcePitch = pitch == 0 ? width : pitch;
        if (sourcePitch < width)
        {
            throw new ArgumentOutOfRangeException(nameof(pitch), "Image pitch must be at least the image width.");
        }

        long requiredPixels = (long)(height - 1) * sourcePitch + width;
        if (pixels.Length < requiredPixels)
        {
            throw new ArgumentException("Image pixel data is incomplete.", nameof(pixels));
        }

        AutoEnable();
        DebugImage image = null;
        for (int i = 0; i < _activeImages.Count; i++)
        {
            DebugImage existing = _activeImages[i];
            if (existing.X == x && existing.Y == y && existing.Width == width && existing.Height == height)
            {
                image = existing;
                break;
            }
        }

        if (image == null)
        {
            image = AcquireImage(width, height);
            image.X = x;
            image.Y = y;
            _activeImages.Add(image);
        }

        byte[] destination = image.Pixels;
        int destinationOffset = 0;
        for (int row = 0; row < height; row++)
        {
            int sourceOffset = row * sourcePitch;
            for (int col = 0; col < width; col++)
            {
                RgbaByte color = pixels[sourceOffset + col];
                destination[destinationOffset++] = color.R;
                destination[destinationOffset++] = color.G;
                destination[destinationOffset++] = color.B;
                destination[destinationOffset++] = color.A;
            }
        }

        image.Dirty = true;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _pipeline?.Dispose();
        _fontResourceSet?.Dispose();
        _resourceLayout?.Dispose();
        _fontTextureView?.Dispose();
        _fontTexture?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _commandList?.Dispose();
        _vertexBuffer?.Dispose();

        for (int i = 0; i < _allImages.Count; i++)
        {
            DebugImage image = _allImages[i];
            image.ResourceSet?.Dispose();
            image.View?.Dispose();
            image.Texture?.Dispose();
        }

        _allImages.Clear();
        _activeImages.Clear();
        _imagePool.Clear();
        _imageBatches.Clear();
    }

    internal void Render(Swapchain swapchain)
    {
        if (_disposed || !_enabled || swapchain == null)
        {
            return;
        }

        uint width = swapchain.Framebuffer.Width;
        uint height = swapchain.Framebuffer.Height;
        if (width == 0 || height == 0)
        {
            return;
        }

        EnsureGrid((int)width, (int)height);
        BuildVertices((int)width, (int)height);
        if (_vertexCount == 0)
        {
            return;
        }

        EnsureDeviceResources(swapchain.Framebuffer.OutputDescription);
        EnsureImageResources();
        EnsureVertexBuffer();

        _commandList.Begin();
        _commandList.UpdateBuffer(_vertexBuffer, 0, new ReadOnlySpan<DebugTextVertex>(_vertices, 0, _vertexCount));
        _commandList.SetFramebuffer(swapchain.Framebuffer);
        _commandList.SetViewport(0, new Viewport(0, 0, width, height, 0, 1));
        _commandList.SetScissorRect(0, 0, 0, width, height);
        _commandList.SetPipeline(_pipeline);
        _commandList.SetVertexBuffer(0, _vertexBuffer);

        int textVertexCount = _vertexCount;
        if (_imageBatches.Count > 0)
        {
            textVertexCount = _imageBatches[0].VertexStart;
        }

        if (textVertexCount > 0)
        {
            _commandList.SetGraphicsResourceSet(0, _fontResourceSet);
            _commandList.Draw((uint)textVertexCount, 1, 0, 0);
        }

        for (int i = 0; i < _imageBatches.Count; i++)
        {
            DebugImageBatch batch = _imageBatches[i];
            _commandList.SetGraphicsResourceSet(0, batch.Image.ResourceSet);
            _commandList.Draw((uint)batch.VertexCount, 1, (uint)batch.VertexStart, 0);
        }

        _commandList.End();
        _gd.SubmitCommands(_commandList);
    }

    private void WriteText(int x, int y, byte attr, string text)
    {
        AutoEnable();
        EnsureGridForTarget();
        int startX = x;
        for (int i = 0; i < text.Length; i++)
        {
            char character = text[i];
            if (character == '\r')
            {
                continue;
            }
            if (character == '\n')
            {
                x = startX;
                y++;
                continue;
            }

            if (x >= 0 && x < _columns && y >= 0 && y < _rows)
            {
                byte packed = character >= FirstChar && character <= LastChar ? (byte)character : (byte)'?';
                _cells[y * _columns + x] = new DebugCell(packed, attr);
            }
            x++;
        }
    }

    private void AutoEnable()
    {
        if (!_explicitlyConfigured)
        {
            _enabled = true;
        }
    }

    private int GetTargetWidth()
    {
        Framebuffer framebuffer = _gd.MainSwapchain?.Framebuffer;
        return framebuffer != null ? (int)framebuffer.Width : DefaultTargetWidth;
    }

    private int GetTargetHeight()
    {
        Framebuffer framebuffer = _gd.MainSwapchain?.Framebuffer;
        return framebuffer != null ? (int)framebuffer.Height : DefaultTargetHeight;
    }

    private void EnsureGridForTarget()
    {
        EnsureGrid(GetTargetWidth(), GetTargetHeight());
    }

    private void EnsureGrid(int width, int height)
    {
        int cellWidth = CellWidth * _scale;
        int cellHeight = CellHeight * _scale;
        int usableWidth = Math.Max(1, width - (int)MathF.Round(_padding.X * 2f));
        int usableHeight = Math.Max(1, height - (int)MathF.Round(_padding.Y * 2f));
        int columns = Math.Max(1, usableWidth / cellWidth);
        int rows = Math.Max(1, usableHeight / cellHeight);
        if (columns == _columns && rows == _rows)
        {
            return;
        }

        ResizeGrid(width, height);
    }

    private void ResizeGrid(int width, int height)
    {
        int usableWidth = Math.Max(1, width - (int)MathF.Round(_padding.X * 2f));
        int usableHeight = Math.Max(1, height - (int)MathF.Round(_padding.Y * 2f));
        int columns = Math.Max(1, usableWidth / (CellWidth * _scale));
        int rows = Math.Max(1, usableHeight / (CellHeight * _scale));
        DebugCell[] newCells = new DebugCell[columns * rows];
        Array.Fill(newCells, new DebugCell((byte)' ', 0));

        int copyColumns = Math.Min(_columns, columns);
        int copyRows = Math.Min(_rows, rows);
        for (int row = 0; row < copyRows; row++)
        {
            Array.Copy(_cells, row * _columns, newCells, row * columns, copyColumns);
        }

        _cells = newCells;
        _columns = columns;
        _rows = rows;
    }

    private void BuildVertices(int width, int height)
    {
        _vertexCount = 0;
        _imageBatches.Clear();
        int originX = (int)MathF.Round(_padding.X);
        int originY = (int)MathF.Round(_padding.Y);

        for (int y = 0; y < _rows; y++)
        {
            int rowOffset = y * _columns;
            for (int x = 0; x < _columns; x++)
            {
                DebugCell cell = _cells[rowOffset + x];
                byte foreground = (byte)(cell.Attribute & 0x0f);
                byte background = (byte)((cell.Attribute >> 4) & 0x0f);
                int pixelX = originX + x * CellWidth * _scale;
                int pixelY = originY + y * CellHeight * _scale;

                if (background != 0)
                {
                    AddQuad(
                        pixelX,
                        pixelY,
                        pixelX + CellWidth * _scale,
                        pixelY + CellHeight * _scale,
                        (WhiteGlyphX + 0.25f) / AtlasWidth,
                        (WhiteGlyphY + 0.25f) / AtlasHeight,
                        (WhiteGlyphX + 0.75f) / AtlasWidth,
                        (WhiteGlyphY + 0.75f) / AtlasHeight,
                        s_palette[background],
                        width,
                        height);
                }

                if (cell.Character > (byte)' ')
                {
                    int glyphIndex = Math.Clamp(cell.Character - FirstChar, 0, GlyphCount - 1);
                    int glyphX = (glyphIndex % AtlasColumns) * GlyphWidth;
                    int glyphY = (glyphIndex / AtlasColumns) * GlyphHeight;
                    int glyphPixelY = pixelY + _scale;
                    AddQuad(
                        pixelX,
                        glyphPixelY,
                        pixelX + GlyphWidth * _scale,
                        glyphPixelY + GlyphHeight * _scale,
                        glyphX / (float)AtlasWidth,
                        glyphY / (float)AtlasHeight,
                        (glyphX + GlyphWidth) / (float)AtlasWidth,
                        (glyphY + GlyphHeight) / (float)AtlasHeight,
                        s_palette[foreground],
                        width,
                        height);
                }
            }
        }

        for (int i = 0; i < _activeImages.Count; i++)
        {
            DebugImage image = _activeImages[i];
            int vertexStart = _vertexCount;
            AddImageQuad(image, width, height);
            _imageBatches.Add(new DebugImageBatch(vertexStart, _vertexCount - vertexStart, image));
        }
    }

    private void AddImageQuad(DebugImage image, int width, int height)
    {
        int originX = (int)MathF.Round(_padding.X);
        int originY = (int)MathF.Round(_padding.Y);
        int pixelX = originX + image.X * _scale;
        int pixelY = originY + image.Y * _scale;
        int pixelWidth = image.Width * _scale;
        int pixelHeight = image.Height * _scale;
        AddQuad(
            pixelX,
            pixelY,
            pixelX + pixelWidth,
            pixelY + pixelHeight,
            0f,
            0f,
            1f,
            1f,
            new RgbaByte(255, 255, 255, 255),
            width,
            height);
    }

    private void AddQuad(
        int x0,
        int y0,
        int x1,
        int y1,
        float uLeft,
        float vTopEdge,
        float uRight,
        float vBottomEdge,
        RgbaByte color,
        int width,
        int height)
    {
        float ndcX0 = x0 / (float)width * 2f - 1f;
        float ndcX1 = x1 / (float)width * 2f - 1f;
        float ndcY0 = _gd.IsClipSpaceYInverted
            ? y0 / (float)height * 2f - 1f
            : 1f - y0 / (float)height * 2f;
        float ndcY1 = _gd.IsClipSpaceYInverted
            ? y1 / (float)height * 2f - 1f
            : 1f - y1 / (float)height * 2f;

        AddVertex(ndcX0, ndcY0, uLeft, vTopEdge, color);
        AddVertex(ndcX1, ndcY0, uRight, vTopEdge, color);
        AddVertex(ndcX1, ndcY1, uRight, vBottomEdge, color);
        AddVertex(ndcX0, ndcY0, uLeft, vTopEdge, color);
        AddVertex(ndcX1, ndcY1, uRight, vBottomEdge, color);
        AddVertex(ndcX0, ndcY1, uLeft, vBottomEdge, color);
    }

    private void AddVertex(float x, float y, float u, float v, RgbaByte color)
    {
        EnsureVertexCapacity(_vertexCount + 1);
        _vertices[_vertexCount++] = new DebugTextVertex
        {
            Position = new System.Numerics.Vector2(x, y),
            TexCoord = new System.Numerics.Vector2(u, v),
            Color = color
        };
    }

    private void EnsureVertexCapacity(int required)
    {
        if (_vertices.Length >= required)
        {
            return;
        }

        int newCapacity = Math.Max(required, Math.Max(InitialVertexCapacity, _vertices.Length * 2));
        Array.Resize(ref _vertices, newCapacity);
    }

    private void EnsureDeviceResources(OutputDescription output)
    {
        ResourceFactory factory = _gd.ResourceFactory;
        if (_resourceLayout == null)
        {
            _resourceLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
                new ResourceLayoutElementDescription("SourceTexture", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
                new ResourceLayoutElementDescription("SourceSampler", ResourceKind.Sampler, ShaderStages.Fragment)));

            _fontTexture = factory.CreateTexture(TextureDescription.Texture2D(
                AtlasWidth,
                AtlasHeight,
                1,
                1,
                PixelFormat.R8_G8_B8_A8_UNorm,
                TextureUsage.Sampled));
            _fontTexture.Name = "Debug Text Font Texture";
            _gd.UpdateTexture(_fontTexture, s_fontAtlas.Value, 0, 0, 0, AtlasWidth, AtlasHeight, 1, 0, 0);
            _fontTextureView = factory.CreateTextureView(_fontTexture);
            _fontResourceSet = factory.CreateResourceSet(new ResourceSetDescription(
                _resourceLayout,
                _fontTextureView,
                _gd.PointSampler));

            CreateShaders(factory);
            _commandList = factory.CreateCommandList();
            _commandList.Name = "Debug Text Overlay Command List";
        }

        if (!_pipelineCreated || !_pipelineOutput.Equals(output))
        {
            _pipeline?.Dispose();
            GraphicsPipelineDescription pipelineDescription = new GraphicsPipelineDescription(
                BlendStateDescription.SingleAlphaBlend,
                new DepthStencilStateDescription(false, false, ComparisonKind.Always),
                new RasterizerStateDescription(FaceCullMode.None, PolygonFillMode.Solid, FrontFace.Clockwise, true, false),
                PrimitiveTopology.TriangleList,
                new ShaderSetDescription(
                    new[]
                    {
                        new VertexLayoutDescription(
                            (uint)Unsafe.SizeOf<DebugTextVertex>(),
                            new VertexElementDescription("Position", VertexElementSemantic.Position, VertexElementFormat.Float2, 0),
                            new VertexElementDescription("TexCoord", VertexElementSemantic.TextureCoordinate, VertexElementFormat.Float2, 8),
                            new VertexElementDescription("Color", VertexElementSemantic.Color, VertexElementFormat.Byte4_Norm, 16))
                    },
                    new[] { _vertexShader, _fragmentShader }),
                new[] { _resourceLayout },
                output);
            _pipeline = factory.CreateGraphicsPipeline(ref pipelineDescription);
            _pipelineOutput = output;
            _pipelineCreated = true;
        }
    }

    private void CreateShaders(ResourceFactory factory)
    {
        string vertexResource;
        string fragmentResource;
        string vertexEntryPoint;
        string fragmentEntryPoint;

        switch (_gd.BackendType)
        {
            case GraphicsBackend.Direct3D11:
                vertexResource = "DebugText.vert.hlsl";
                fragmentResource = "DebugText.frag.hlsl";
                vertexEntryPoint = "VS";
                fragmentEntryPoint = "FS";
                break;
            case GraphicsBackend.Vulkan:
                vertexResource = "DebugText.vert.spv";
                fragmentResource = "DebugText.frag.spv";
                vertexEntryPoint = "main";
                fragmentEntryPoint = "main";
                break;
            case GraphicsBackend.OpenGL:
                vertexResource = "DebugText.vert.glsl";
                fragmentResource = "DebugText.frag.glsl";
                vertexEntryPoint = "main";
                fragmentEntryPoint = "main";
                break;
            case GraphicsBackend.OpenGLES:
                vertexResource = "DebugText.vert.glsles";
                fragmentResource = "DebugText.frag.glsles";
                vertexEntryPoint = "main";
                fragmentEntryPoint = "main";
                break;
            default:
                throw new VeldridException($"Unsupported backend for debug text: {_gd.BackendType}.");
        }

        _vertexShader = factory.CreateShader(new ShaderDescription(
            ShaderStages.Vertex,
            LoadEmbeddedResource(vertexResource),
            vertexEntryPoint));
        _fragmentShader = factory.CreateShader(new ShaderDescription(
            ShaderStages.Fragment,
            LoadEmbeddedResource(fragmentResource),
            fragmentEntryPoint));
    }

    private void EnsureImageResources()
    {
        for (int i = 0; i < _activeImages.Count; i++)
        {
            DebugImage image = _activeImages[i];
            if (image.Texture == null)
            {
                image.Texture = _gd.ResourceFactory.CreateTexture(TextureDescription.Texture2D(
                    (uint)image.Width,
                    (uint)image.Height,
                    1,
                    1,
                    PixelFormat.R8_G8_B8_A8_UNorm,
                    TextureUsage.Sampled));
                image.Texture.Name = "Debug Text Image Texture";
                image.View = _gd.ResourceFactory.CreateTextureView(image.Texture);
                image.ResourceSet = _gd.ResourceFactory.CreateResourceSet(new ResourceSetDescription(
                    _resourceLayout,
                    image.View,
                    _gd.PointSampler));
            }

            if (image.Dirty)
            {
                _gd.UpdateTexture(
                    image.Texture,
                    image.Pixels,
                    0,
                    0,
                    0,
                    (uint)image.Width,
                    (uint)image.Height,
                    1,
                    0,
                    0);
                image.Dirty = false;
            }
        }
    }

    private void EnsureVertexBuffer()
    {
        uint requiredSize = (uint)(_vertexCount * Unsafe.SizeOf<DebugTextVertex>());
        if (_vertexBuffer != null && _vertexBuffer.SizeInBytes >= requiredSize)
        {
            return;
        }

        _vertexBuffer?.Dispose();
        _vertexBuffer = _gd.ResourceFactory.CreateBuffer(new BufferDescription(
            requiredSize,
            BufferUsage.VertexBuffer | BufferUsage.Dynamic));
        _vertexBuffer.Name = "Debug Text Vertex Buffer";
    }

    private DebugImage AcquireImage(int width, int height)
    {
        (int, int) key = (width, height);
        if (_imagePool.TryGetValue(key, out Stack<DebugImage> pool) && pool.Count > 0)
        {
            return pool.Pop();
        }

        byte[] pixels = new byte[width * height * 4];
        DebugImage image = new DebugImage(width, height, pixels);
        _allImages.Add(image);
        return image;
    }

    private void ReleaseActiveImages()
    {
        for (int i = 0; i < _activeImages.Count; i++)
        {
            DebugImage image = _activeImages[i];
            (int, int) key = (image.Width, image.Height);
            if (!_imagePool.TryGetValue(key, out Stack<DebugImage> pool))
            {
                pool = new Stack<DebugImage>();
                _imagePool.Add(key, pool);
            }
            pool.Push(image);
        }
        _activeImages.Clear();
    }

    private static byte[] LoadEmbeddedResource(string name)
    {
        Assembly assembly = typeof(DebugTextOverlay).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded resource: {name}");
        using MemoryStream memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    }

    private static byte[] BuildFontAtlas()
    {
        byte[] glyphs = LoadEmbeddedResource("DebugText.Font8x8.bin");
        byte[] atlas = new byte[AtlasWidth * AtlasHeight * 4];
        for (int glyph = 0; glyph < GlyphCount; glyph++)
        {
            int glyphX = (glyph % AtlasColumns) * GlyphWidth;
            int glyphY = (glyph / AtlasColumns) * GlyphHeight;
            for (int row = 0; row < GlyphHeight; row++)
            {
                byte bits = glyphs[glyph * GlyphHeight + row];
                for (int col = 0; col < GlyphWidth; col++)
                {
                    if ((bits & (1 << col)) == 0)
                    {
                        continue;
                    }

                    int pixelX = glyphX + col;
                    int pixelY = glyphY + row;
                    int offset = (pixelY * AtlasWidth + pixelX) * 4;
                    atlas[offset] = 255;
                    atlas[offset + 1] = 255;
                    atlas[offset + 2] = 255;
                    atlas[offset + 3] = 255;
                }
            }
        }

        int whiteOffset = (WhiteGlyphY * AtlasWidth + WhiteGlyphX) * 4;
        atlas[whiteOffset] = 255;
        atlas[whiteOffset + 1] = 255;
        atlas[whiteOffset + 2] = 255;
        atlas[whiteOffset + 3] = 255;
        return atlas;
    }

    private readonly struct DebugCell
    {
        public readonly byte Character;
        public readonly byte Attribute;

        public DebugCell(byte character, byte attribute)
        {
            Character = character;
            Attribute = attribute;
        }
    }

    private readonly struct DebugImageBatch
    {
        public readonly int VertexStart;
        public readonly int VertexCount;
        public readonly DebugImage Image;

        public DebugImageBatch(int vertexStart, int vertexCount, DebugImage image)
        {
            VertexStart = vertexStart;
            VertexCount = vertexCount;
            Image = image;
        }
    }

    private sealed class DebugImage
    {
        public int X;
        public int Y;
        public int Width { get; }
        public int Height { get; }
        public byte[] Pixels { get; }
        public Texture Texture;
        public TextureView View;
        public ResourceSet ResourceSet;
        public bool Dirty;

        public DebugImage(int width, int height, byte[] pixels)
        {
            Width = width;
            Height = height;
            Pixels = pixels;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DebugTextVertex
    {
        public System.Numerics.Vector2 Position;
        public System.Numerics.Vector2 TexCoord;
        public RgbaByte Color;
    }
}
