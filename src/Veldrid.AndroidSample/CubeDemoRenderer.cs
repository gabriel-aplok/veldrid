using System.IO;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Veldrid.Windowing;

namespace Veldrid.AndroidSample;

internal sealed class CubeDemoRenderer
{
    private const int CubeVertexCount = 24;
    private const int CubeIndexCount = 36;
    private const int FloorTiles = 11;
    private const int FloorCubeCount = FloorTiles * FloorTiles;
    private const int InnerCubeCount = 5;
    private const int RingACount = 10;
    private const int RingBCount = 16;
    private const int RingCCount = 22;
    private const int SceneCubeCount = 1 + InnerCubeCount + RingACount + RingBCount + RingCCount;
    private const int TotalCubeCount = FloorCubeCount + SceneCubeCount;
    private const float FloorY = -1.85f;
    private const float FieldOfView = 0.95f;
    private const float MinDistance = 3.6f;
    private const float MaxDistance = 14f;
    private const float MinPitch = 0.08f;
    private const float MaxPitch = 1.15f;

    private static readonly Vector3 LightDirection = Vector3.Normalize(new Vector3(0.45f, -0.85f, 0.55f));

    private static readonly Vector3[] s_cubePositions =
    {
        new(-0.5f, 0.5f, -0.5f), new(0.5f, 0.5f, -0.5f), new(0.5f, 0.5f, 0.5f), new(-0.5f, 0.5f, 0.5f),
        new(-0.5f, -0.5f, 0.5f), new(0.5f, -0.5f, 0.5f), new(0.5f, -0.5f, -0.5f), new(-0.5f, -0.5f, -0.5f),
        new(-0.5f, 0.5f, -0.5f), new(-0.5f, 0.5f, 0.5f), new(-0.5f, -0.5f, 0.5f), new(-0.5f, -0.5f, -0.5f),
        new(0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, -0.5f), new(0.5f, -0.5f, -0.5f), new(0.5f, -0.5f, 0.5f),
        new(0.5f, 0.5f, -0.5f), new(-0.5f, 0.5f, -0.5f), new(-0.5f, -0.5f, -0.5f), new(0.5f, -0.5f, -0.5f),
        new(-0.5f, 0.5f, 0.5f), new(0.5f, 0.5f, 0.5f), new(0.5f, -0.5f, 0.5f), new(-0.5f, -0.5f, 0.5f),
    };

    private static readonly Vector3[] s_cubeNormals =
    {
        new(0, 1, 0), new(0, 1, 0), new(0, 1, 0), new(0, 1, 0),
        new(0, -1, 0), new(0, -1, 0), new(0, -1, 0), new(0, -1, 0),
        new(-1, 0, 0), new(-1, 0, 0), new(-1, 0, 0), new(-1, 0, 0),
        new(1, 0, 0), new(1, 0, 0), new(1, 0, 0), new(1, 0, 0),
        new(0, 0, -1), new(0, 0, -1), new(0, 0, -1), new(0, 0, -1),
        new(0, 0, 1), new(0, 0, 1), new(0, 0, 1), new(0, 0, 1),
    };

    private static readonly ushort[] s_cubeIndices =
    {
        0, 1, 2, 0, 2, 3,
        4, 5, 6, 4, 6, 7,
        8, 9, 10, 8, 10, 11,
        12, 13, 14, 12, 14, 15,
        16, 17, 18, 16, 18, 19,
        20, 21, 22, 20, 22, 23,
    };

    private static readonly Palette[] s_palettes =
    {
        new Palette(
            new Vector4(0.08f, 0.72f, 1.0f, 1f),
            new Vector4(1.0f, 0.20f, 0.62f, 1f),
            new Vector4(1.0f, 0.78f, 0.16f, 1f),
            new Vector4(0.22f, 0.92f, 0.62f, 1f),
            new Vector4(0.55f, 0.32f, 1.0f, 1f),
            new Vector4(0.018f, 0.025f, 0.055f, 1f),
            new Vector4(0.055f, 0.075f, 0.14f, 1f)),
        new Palette(
            new Vector4(1.0f, 0.35f, 0.16f, 1f),
            new Vector4(1.0f, 0.62f, 0.22f, 1f),
            new Vector4(0.95f, 0.20f, 0.42f, 1f),
            new Vector4(0.66f, 0.24f, 0.92f, 1f),
            new Vector4(1.0f, 0.82f, 0.45f, 1f),
            new Vector4(0.05f, 0.022f, 0.032f, 1f),
            new Vector4(0.15f, 0.065f, 0.065f, 1f)),
        new Palette(
            new Vector4(0.10f, 0.85f, 0.72f, 1f),
            new Vector4(0.20f, 0.55f, 1.0f, 1f),
            new Vector4(0.42f, 0.90f, 0.32f, 1f),
            new Vector4(0.86f, 0.95f, 0.26f, 1f),
            new Vector4(0.12f, 0.40f, 0.72f, 1f),
            new Vector4(0.012f, 0.038f, 0.045f, 1f),
            new Vector4(0.035f, 0.10f, 0.11f, 1f)),
    };

    private readonly Vertex[] _vertices = new Vertex[TotalCubeCount * CubeVertexCount];
    private readonly ushort[] _indices = new ushort[TotalCubeCount * CubeIndexCount];

    private DeviceBuffer _vertexBuffer = null!;
    private DeviceBuffer _indexBuffer = null!;
    private DeviceBuffer _uniformBuffer = null!;
    private ResourceLayout _resourceLayout = null!;
    private ResourceSet _resourceSet = null!;
    private Shader _vertexShader = null!;
    private Shader _fragmentShader = null!;
    private Pipeline _pipeline = null!;

    private SceneUniforms _uniforms;
    private RgbaFloat _clearColor;
    private float _depthClear;

    private float _time;
    private float _pulse;
    private float _timeSinceTouch = 10f;
    private float _yaw = 0.65f;
    private float _pitch = 0.50f;
    private float _distance = 7.2f;
    private int _paletteIndex;

    private int _previousTouchCount;
    private Vector2 _lastTouchPosition;
    private Vector2 _tapStartPosition;
    private long _tapStartMilliseconds;
    private ulong _tapTouchId;
    private bool _tapTracking;
    private bool _tapCandidate;
    private float _previousPinchDistance;

    public CubeDemoRenderer()
    {
        BuildFloorAndIndices();
    }

    public void CreateDeviceObjects(GraphicsDevice gd)
    {
        ResourceFactory factory = gd.ResourceFactory;

        _vertexBuffer = factory.CreateBuffer(new BufferDescription(
            (uint)(_vertices.Length * Unsafe.SizeOf<Vertex>()),
            BufferUsage.VertexBuffer));
        gd.UpdateBuffer(_vertexBuffer, 0, _vertices);

        _indexBuffer = factory.CreateBuffer(new BufferDescription(
            (uint)(_indices.Length * sizeof(ushort)),
            BufferUsage.IndexBuffer));
        gd.UpdateBuffer(_indexBuffer, 0, _indices);

        _uniformBuffer = factory.CreateBuffer(new BufferDescription(
            (uint)Unsafe.SizeOf<SceneUniforms>(),
            BufferUsage.UniformBuffer));

        _resourceLayout = factory.CreateResourceLayout(new ResourceLayoutDescription(
            new ResourceLayoutElementDescription("Scene", ResourceKind.UniformBuffer, ShaderStages.Vertex | ShaderStages.Fragment)));
        _resourceSet = factory.CreateResourceSet(new ResourceSetDescription(_resourceLayout, _uniformBuffer));

        Shader[] shaders = CreateShaders(gd, factory);
        _vertexShader = shaders[0];
        _fragmentShader = shaders[1];

        VertexLayoutDescription vertexLayout = new VertexLayoutDescription(
            (uint)Unsafe.SizeOf<Vertex>(),
            new VertexElementDescription("Position", VertexElementSemantic.Position, VertexElementFormat.Float3, 0),
            new VertexElementDescription("Normal", VertexElementSemantic.Normal, VertexElementFormat.Float3, 12),
            new VertexElementDescription("Color", VertexElementSemantic.Color, VertexElementFormat.Float4, 24));

        GraphicsPipelineDescription pipelineDescription = new GraphicsPipelineDescription(
            BlendStateDescription.SingleOverrideBlend,
            gd.IsDepthRangeZeroToOne
                ? DepthStencilStateDescription.DepthOnlyGreaterEqual
                : DepthStencilStateDescription.DepthOnlyLessEqual,
            RasterizerStateDescription.CullNone,
            PrimitiveTopology.TriangleList,
            new ShaderSetDescription(new[] { vertexLayout }, shaders),
            new[] { _resourceLayout },
            gd.MainSwapchain.Framebuffer.OutputDescription);

        _pipeline = factory.CreateGraphicsPipeline(ref pipelineDescription);
    }

    public void DestroyDeviceObjects()
    {
        _pipeline?.Dispose();
        _resourceSet?.Dispose();
        _resourceLayout?.Dispose();
        _vertexShader?.Dispose();
        _fragmentShader?.Dispose();
        _uniformBuffer?.Dispose();
        _indexBuffer?.Dispose();
        _vertexBuffer?.Dispose();
    }

    public void Update(GraphicsDevice gd, float deltaSeconds, WindowInputSnapshot snapshot, int width, int height)
    {
        float dt = Math.Clamp(deltaSeconds, 0f, 0.05f);
        _time += dt;
        _pulse = MathF.Max(0f, _pulse - dt * 2.5f);
        _timeSinceTouch += dt;

        HandleTouch(snapshot, width, height);

        if (_timeSinceTouch > 2.5f)
        {
            _yaw += dt * 0.10f;
        }

        BuildSceneCubes();
        UpdateCameraUniforms(gd, width, height);
    }

    public void Render(GraphicsDevice gd, CommandList cl)
    {
        gd.UpdateBuffer(_vertexBuffer, 0, _vertices);
        gd.UpdateBuffer(_uniformBuffer, 0, ref _uniforms);

        cl.Begin();
        cl.SetFramebuffer(gd.MainSwapchain.Framebuffer);
        cl.ClearColorTarget(0, _clearColor);
        cl.ClearDepthStencil(_depthClear);
        cl.SetPipeline(_pipeline);
        cl.SetGraphicsResourceSet(0, _resourceSet);
        cl.SetVertexBuffer(0, _vertexBuffer);
        cl.SetIndexBuffer(_indexBuffer, IndexFormat.UInt16);
        cl.DrawIndexed((uint)_indices.Length, 1, 0, 0, 0);
        cl.End();

        gd.SubmitCommands(cl);
        gd.SwapBuffers();
    }

    private void HandleTouch(WindowInputSnapshot snapshot, int width, int height)
    {
        HandleTapEvents(snapshot);

        IReadOnlyList<TouchPoint> touches = snapshot.ActiveTouches;
        int count = touches.Count;

        if (count == 0)
        {
            _previousPinchDistance = 0f;
        }
        else
        {
            _timeSinceTouch = 0f;
            if (count == 1)
            {
                Vector2 position = touches[0].Position;
                if (_previousTouchCount == 1)
                {
                    Vector2 delta = position - _lastTouchPosition;
                    float sensitivity = 2.6f / Math.Max(1, height);
                    _yaw -= delta.X * sensitivity;
                    _pitch = Math.Clamp(_pitch - delta.Y * sensitivity, MinPitch, MaxPitch);
                }
                _lastTouchPosition = position;
                _previousPinchDistance = 0f;
            }
            else
            {
                float pinch = Vector2.Distance(touches[0].Position, touches[1].Position);
                if (_previousTouchCount >= 2 && _previousPinchDistance > 1f)
                {
                    _distance = Math.Clamp(_distance * (_previousPinchDistance / pinch), MinDistance, MaxDistance);
                }
                _previousPinchDistance = pinch;
            }
        }

        _previousTouchCount = count;
    }

    private void HandleTapEvents(WindowInputSnapshot snapshot)
    {
        foreach (TouchEvent touchEvent in snapshot.TouchEvents)
        {
            TouchPoint point = touchEvent.Point;
            switch (touchEvent.Phase)
            {
                case TouchPhase.Began:
                    if (!_tapTracking)
                    {
                        _tapTracking = true;
                        _tapCandidate = true;
                        _tapTouchId = point.Id;
                        _tapStartPosition = point.Position;
                        _tapStartMilliseconds = Environment.TickCount64;
                    }
                    else
                    {
                        _tapCandidate = false;
                    }
                    break;
                case TouchPhase.Moved:
                    if (_tapTracking && point.Id == _tapTouchId
                        && (point.Position - _tapStartPosition).Length() > 24f)
                    {
                        _tapCandidate = false;
                    }
                    break;
                case TouchPhase.Ended:
                    if (_tapTracking && point.Id == _tapTouchId)
                    {
                        if (_tapCandidate && Environment.TickCount64 - _tapStartMilliseconds < 450)
                        {
                            _paletteIndex = (_paletteIndex + 1) % s_palettes.Length;
                            _pulse = 1f;
                        }
                        _tapTracking = false;
                        _tapCandidate = false;
                    }
                    break;
                case TouchPhase.Cancelled:
                    if (_tapTracking && point.Id == _tapTouchId)
                    {
                        _tapTracking = false;
                        _tapCandidate = false;
                    }
                    break;
            }
        }
    }

    private void BuildFloorAndIndices()
    {
        int vertexIndex = 0;
        for (int z = 0; z < FloorTiles; z++)
        {
            for (int x = 0; x < FloorTiles; x++)
            {
                float centeredX = x - (FloorTiles - 1) * 0.5f;
                float centeredZ = z - (FloorTiles - 1) * 0.5f;
                Vector4 color = ((x + z) & 1) == 0
                    ? new Vector4(0.070f, 0.095f, 0.16f, 1f)
                    : new Vector4(0.110f, 0.15f, 0.24f, 1f);
                AddCube(
                    ref vertexIndex,
                    new Vector3(centeredX * 1.15f, FloorY, centeredZ * 1.15f),
                    Quaternion.Identity,
                    new Vector3(1.06f, 0.12f, 1.06f),
                    color);
            }
        }

        int indexOffset = 0;
        for (int cube = 0; cube < TotalCubeCount; cube++)
        {
            ushort baseVertex = (ushort)(cube * CubeVertexCount);
            for (int i = 0; i < CubeIndexCount; i++)
            {
                _indices[indexOffset++] = (ushort)(baseVertex + s_cubeIndices[i]);
            }
        }
    }

    private void BuildSceneCubes()
    {
        Palette palette = s_palettes[_paletteIndex];
        Vector4[] colors = palette.Colors;
        int vertexIndex = FloorCubeCount * CubeVertexCount;
        float pulseScale = 1f + _pulse * 0.22f;

        Vector3 centerPosition = new Vector3(0f, 0.45f + MathF.Sin(_time * 1.4f) * 0.10f, 0f);
        Quaternion centerRotation = Quaternion.CreateFromYawPitchRoll(_time * 0.65f, _time * 0.25f, _time * 0.35f);
        AddCube(ref vertexIndex, centerPosition, centerRotation, new Vector3(1.35f * pulseScale), colors[0]);

        for (int i = 0; i < InnerCubeCount; i++)
        {
            float angle = _time * 0.85f + i * MathF.Tau / InnerCubeCount;
            float radius = 1.35f + 0.15f * MathF.Sin(_time * 1.7f + i);
            float y = 0.45f + MathF.Sin(_time * 2.0f + i * 1.3f) * 0.35f;
            Vector3 position = new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(angle + _time * 1.4f, _time * 0.9f, _time * 0.6f);
            float size = (0.22f + 0.05f * MathF.Sin(_time * 2.6f + i)) * pulseScale;
            AddCube(ref vertexIndex, position, rotation, new Vector3(size), colors[(i + 1) % colors.Length]);
        }

        for (int i = 0; i < RingACount; i++)
        {
            float angle = _time * 0.36f + i * MathF.Tau / RingACount;
            float radius = 2.45f + 0.12f * MathF.Sin(_time * 1.3f + i * 0.8f);
            float y = 0.60f + MathF.Sin(_time * 1.5f + i * 0.9f) * 0.35f;
            Vector3 position = new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(angle * 1.7f + _time * 0.8f, _time * 0.7f, _time * 0.45f);
            float size = (0.46f + 0.07f * MathF.Sin(_time * 2.2f + i * 0.7f)) * pulseScale;
            AddCube(ref vertexIndex, position, rotation, new Vector3(size), colors[i % colors.Length]);
        }

        for (int i = 0; i < RingBCount; i++)
        {
            float angle = -_time * 0.24f + i * MathF.Tau / RingBCount;
            float radius = 3.85f + 0.18f * MathF.Sin(_time * 0.9f + i * 0.6f);
            float y = 1.0f + MathF.Sin(_time * 1.1f + i * 0.7f) * 0.50f;
            Vector3 position = new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(angle * 1.3f - _time * 0.7f, _time * 0.55f, _time * 0.35f);
            float size = (0.32f + 0.05f * MathF.Sin(_time * 2.0f + i * 0.5f)) * pulseScale;
            AddCube(ref vertexIndex, position, rotation, new Vector3(size), colors[(i + 2) % colors.Length]);
        }

        for (int i = 0; i < RingCCount; i++)
        {
            float angle = _time * 0.16f + i * MathF.Tau / RingCCount;
            float radius = 5.10f + 0.22f * MathF.Sin(_time * 0.7f + i * 0.5f);
            float y = 0.25f + MathF.Sin(_time * 0.85f + i * 0.55f) * 0.95f;
            Vector3 position = new Vector3(MathF.Cos(angle) * radius, y, MathF.Sin(angle) * radius);
            Quaternion rotation = Quaternion.CreateFromYawPitchRoll(angle * 1.1f + _time * 0.6f, _time * 0.45f, _time * 0.30f);
            float size = (0.25f + 0.04f * MathF.Sin(_time * 1.9f + i * 0.45f)) * pulseScale;
            AddCube(ref vertexIndex, position, rotation, new Vector3(size), colors[(i + 3) % colors.Length]);
        }
    }

    private void AddCube(ref int vertexIndex, Vector3 position, Quaternion rotation, Vector3 scale, Vector4 color)
    {
        for (int i = 0; i < CubeVertexCount; i++)
        {
            Vector3 localPosition = s_cubePositions[i] * scale;
            Vector3 worldPosition = Vector3.Transform(localPosition, rotation) + position;
            Vector3 normal = Vector3.Normalize(Vector3.Transform(s_cubeNormals[i], rotation));
            _vertices[vertexIndex++] = new Vertex
            {
                Position = worldPosition,
                Normal = normal,
                Color = color
            };
        }
    }

    private void UpdateCameraUniforms(GraphicsDevice gd, int width, int height)
    {
        float aspect = MathF.Max(1f, width) / MathF.Max(1f, height);
        Matrix4x4 projection = gd.IsDepthRangeZeroToOne
            ? CreatePerspective(FieldOfView, aspect, 80f, 0.2f)
            : CreatePerspective(FieldOfView, aspect, 0.2f, 80f);
        if (gd.IsClipSpaceYInverted)
        {
            projection.M22 = -projection.M22;
        }

        float cosPitch = MathF.Cos(_pitch);
        Vector3 target = new Vector3(0f, 0.4f, 0f);
        Vector3 eye = target + new Vector3(
            MathF.Sin(_yaw) * cosPitch,
            MathF.Sin(_pitch),
            MathF.Cos(_yaw) * cosPitch) * _distance;
        Matrix4x4 view = Matrix4x4.CreateLookAt(eye, target, Vector3.UnitY);
        Palette palette = s_palettes[_paletteIndex];

        _uniforms = new SceneUniforms
        {
            ViewProjection = view * projection,
            CameraPosition = new Vector4(eye, 1f),
            LightDirection = new Vector4(LightDirection, 0f),
            FogColor = palette.Fog
        };
        _clearColor = new RgbaFloat(palette.Background.X, palette.Background.Y, palette.Background.Z, 1f);
        _depthClear = gd.IsDepthRangeZeroToOne ? 0f : 1f;
    }

    private static Matrix4x4 CreatePerspective(float fov, float aspectRatio, float near, float far)
    {
        float yScale = 1f / MathF.Tan(fov * 0.5f);
        float xScale = yScale / aspectRatio;
        float negFarRange = float.IsPositiveInfinity(far) ? -1f : far / (near - far);
        Matrix4x4 result = default;
        result.M11 = xScale;
        result.M22 = yScale;
        result.M33 = negFarRange;
        result.M34 = -1f;
        result.M43 = near * negFarRange;
        return result;
    }

    private static Shader[] CreateShaders(GraphicsDevice gd, ResourceFactory factory)
    {
        if (gd.BackendType == GraphicsBackend.Vulkan)
        {
            return new[]
            {
                factory.CreateShader(new ShaderDescription(ShaderStages.Vertex, LoadEmbeddedBytes("Cube.vert.spv"), "main")),
                factory.CreateShader(new ShaderDescription(ShaderStages.Fragment, LoadEmbeddedBytes("Cube.frag.spv"), "main"))
            };
        }

        return new[]
        {
            factory.CreateShader(new ShaderDescription(ShaderStages.Vertex, LoadEmbeddedBytes("Cube.gles.vert"), "main")),
            factory.CreateShader(new ShaderDescription(ShaderStages.Fragment, LoadEmbeddedBytes("Cube.gles.frag"), "main"))
        };
    }

    private static byte[] LoadEmbeddedBytes(string name)
    {
        Assembly assembly = typeof(CubeDemoRenderer).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"Missing embedded resource: {name}");
        using MemoryStream memoryStream = new MemoryStream();
        stream.CopyTo(memoryStream);
        return memoryStream.ToArray();
    }

    private readonly struct Palette
    {
        public Vector4[] Colors { get; }
        public Vector4 Background { get; }
        public Vector4 Fog { get; }

        public Palette(Vector4 c0, Vector4 c1, Vector4 c2, Vector4 c3, Vector4 c4, Vector4 background, Vector4 fog)
        {
            Colors = new[] { c0, c1, c2, c3, c4 };
            Background = background;
            Fog = fog;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Vertex
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Vector4 Color;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SceneUniforms
    {
        public Matrix4x4 ViewProjection;
        public Vector4 CameraPosition;
        public Vector4 LightDirection;
        public Vector4 FogColor;
    }
}
