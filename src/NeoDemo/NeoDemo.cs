using ImGuiNET;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Numerics;
using Veldrid.StbImage;
using Veldrid.Hosting;
using Veldrid.NeoDemo.Objects;
using Veldrid.SDL3;
using Veldrid.Utilities;
using Veldrid.Windowing;

namespace Veldrid.NeoDemo;

public class NeoDemo
{
    private readonly Sdl3WindowSystem _windowSystem = new();
    private IWindow _window;
    private GraphicsDevice _gd;
    private Scene _scene;
    private readonly ImGuiRenderable _igRenderable;
    private readonly SceneContext _sc = new SceneContext();
    private bool _windowResized;
    private RenderOrderKeyComparer _renderOrderKeyComparer = new RenderOrderKeyComparer();
    private bool _recreateWindow = true;
    private GraphicsBackend? _pendingBackend;
    private bool _pendingForceRecreateWindow;
    private int _pendingRefreshCount;

    private static double _desiredFrameLengthSeconds = 1.0 / 60.0;
    private static bool _limitFrameRate = false;
    private static FrameTimeAverager _fta = new FrameTimeAverager(0.666);
    private CommandList _frameCommands;

    private event Action<int, int> _resizeHandled;

    private readonly string[] _msaaOptions = new string[] { "Off", "2x", "4x", "8x", "16x", "32x" };
    private int _msaaOption = 0;
    private bool _colorRedMask = true;
    private bool _colorGreenMask = true;
    private bool _colorBlueMask = true;
    private bool _colorAlphaMask = true;
    private TextureSampleCount? _newSampleCount;
    private ColorWriteMask? _newMask;

    private readonly Dictionary<string, ITextureDataSource> _textures = new Dictionary<string, ITextureDataSource>();
    private readonly List<SponzaBatch> _sponzaBatches = new();
    private bool _colorSrgb = true;
    private FullScreenQuad _fsq;
    public static RenderDoc _renderDoc;
    private bool _showImguiDemo;
    private bool _showDebugText;
    private ImGuiTheme _imguiTheme = ImGuiTheme.Default;
    private QualityPreset _qualityPreset = QualityPreset.High;
    private QualityPreset? _pendingQualityPreset;

    public NeoDemo()
    {
        WindowOptions windowOptions = new WindowOptions
        {
            X = 50,
            Y = 50,
            Width = 960,
            Height = 540,
            InitialState = WindowState.Normal,
            Title = "Veldrid NeoDemo",
            Theme = WindowTheme.Dark
        };
        GraphicsDeviceOptions gdOptions = new GraphicsDeviceOptions(false, null, true, ResourceBindingModel.Improved, true, true, _colorSrgb);
#if DEBUG
        gdOptions.Debug = true;
#endif
        string backendEnv = Environment.GetEnvironmentVariable("VELDRID_BACKEND");
        GraphicsBackend backend = string.IsNullOrEmpty(backendEnv)
            ? GraphicsDevice.GetPlatformDefaultBackend()
            : backendEnv.ToLowerInvariant() switch
            {
                "d3d11" or "direct3d11" => GraphicsBackend.Direct3D11,
                "vulkan" or "vk" => GraphicsBackend.Vulkan,
                "opengl" or "gl" => GraphicsBackend.OpenGL,
                "opengles" or "gles" => GraphicsBackend.OpenGLES,
                _ => throw new InvalidOperationException($"Unknown VELDRID_BACKEND: '{backendEnv}'")
            };
        _window = _windowSystem.CreateWindow(windowOptions with { GraphicsBackend = backend });
        _gd = GraphicsDeviceHost.Create(_window, gdOptions, backend);
        _showDebugText = Environment.GetEnvironmentVariable("VELDRID_DEBUG_TEXT") == "1";
        _window.Resized += () => _windowResized = true;

        _scene = new Scene(_gd, _window);

        _sc.SetCurrentScene(_scene);

        _igRenderable = new ImGuiRenderable(_window.Width, _window.Height);
        _resizeHandled += (w, h) => _igRenderable.WindowResized(w, h);
        _scene.AddRenderable(_igRenderable);
        _scene.AddUpdateable(_igRenderable);

        Skybox skybox = Skybox.LoadDefaultSkybox();
        _scene.AddRenderable(skybox);

        AddSponzaAtriumObjects();
        _sc.Camera.Position = new Vector3(-80, 25, -4.3f);
        _sc.Camera.Yaw = -MathF.PI / 2;
        _sc.Camera.Pitch = -MathF.PI / 9;

        ShadowmapDrawer texDrawIndexeder = new ShadowmapDrawer(() => _window, () => _sc.NearShadowMapView);
        _resizeHandled += (w, h) => texDrawIndexeder.OnWindowResized();
        texDrawIndexeder.Position = new Vector2(10, 25);
        _scene.AddRenderable(texDrawIndexeder);

        ShadowmapDrawer texDrawIndexeder2 = new ShadowmapDrawer(() => _window, () => _sc.MidShadowMapView);
        _resizeHandled += (w, h) => texDrawIndexeder2.OnWindowResized();
        texDrawIndexeder2.Position = new Vector2(20 + texDrawIndexeder2.Size.X, 25);
        _scene.AddRenderable(texDrawIndexeder2);

        ShadowmapDrawer texDrawIndexeder3 = new ShadowmapDrawer(() => _window, () => _sc.FarShadowMapView);
        _resizeHandled += (w, h) => texDrawIndexeder3.OnWindowResized();
        texDrawIndexeder3.Position = new Vector2(30 + (texDrawIndexeder3.Size.X * 2), 25);
        _scene.AddRenderable(texDrawIndexeder3);

        ShadowmapDrawer reflectionTexDrawer = new ShadowmapDrawer(() => _window, () => _sc.ReflectionColorView);
        _resizeHandled += (w, h) => reflectionTexDrawer.OnWindowResized();
        reflectionTexDrawer.Position = new Vector2(40 + (reflectionTexDrawer.Size.X * 3), 25);
        _scene.AddRenderable(reflectionTexDrawer);

        ScreenDuplicator duplicator = new ScreenDuplicator();
        _scene.AddRenderable(duplicator);

        _fsq = new FullScreenQuad();
        _scene.AddRenderable(_fsq);

        CreateAllObjects();
        ImGuiThemeApplier.Apply(_imguiTheme);
    }

    private void AddSponzaAtriumObjects()
    {
        ObjParser parser = new ObjParser();
        using (FileStream objStream = File.OpenRead(AssetHelper.GetPath("Models/SponzaAtrium/sponza.obj")))
        {
            ObjFile atriumFile = parser.Parse(objStream);
            MtlFile atriumMtls;
            using (FileStream mtlStream = File.OpenRead(AssetHelper.GetPath("Models/SponzaAtrium/sponza.mtl")))
            {
                atriumMtls = new MtlParser().Parse(mtlStream);
            }

            Vector3 scale = new Vector3(0.1f);
            Dictionary<(ITextureDataSource, ITextureDataSource, MaterialPropsAndBuffer), SponzaBatch> openBatches = new();
            for (int groupIndex = 0; groupIndex < atriumFile.MeshGroups.Length; groupIndex++)
            {
                ObjFile.MeshGroup group = atriumFile.MeshGroups[groupIndex];
                ConstructedMeshInfo mesh = atriumFile.GetMesh(group);
                MaterialDefinition materialDef = atriumMtls.Definitions[mesh.MaterialName];
                ITextureDataSource overrideTextureData = null;
                ITextureDataSource alphaTexture = null;
                MaterialPropsAndBuffer materialProps = CommonMaterials.Brick;
                if (materialDef.DiffuseTexture != null)
                {
                    string texturePath = AssetHelper.GetPath("Models/SponzaAtrium/" + materialDef.DiffuseTexture);
                    overrideTextureData = LoadTexture(texturePath, true);
                }
                if (materialDef.AlphaMap != null)
                {
                    string texturePath = AssetHelper.GetPath("Models/SponzaAtrium/" + materialDef.AlphaMap);
                    alphaTexture = LoadTexture(texturePath, false);
                }
                if (materialDef.Name.Contains("vase"))
                {
                    materialProps = CommonMaterials.Vase;
                }
                if (group.Name == "sponza_117")
                {
                    MirrorMesh.Plane = Plane.CreateFromVertices(
                        atriumFile.Positions[group.Faces[0].Vertex0.PositionIndex] * scale.X,
                        atriumFile.Positions[group.Faces[0].Vertex1.PositionIndex] * scale.Y,
                        atriumFile.Positions[group.Faces[0].Vertex2.PositionIndex] * scale.Z);
                    materialProps = CommonMaterials.Reflective;
                }

                var batchKey = (overrideTextureData, alphaTexture, materialProps);
                if (!openBatches.TryGetValue(batchKey, out SponzaBatch batch)
                    || batch.VertexCount + mesh.Vertices.Length > ushort.MaxValue + 1)
                {
                    batch = new SponzaBatch(
                        overrideTextureData,
                        alphaTexture,
                        materialProps,
                        $"SponzaBatch_{_sponzaBatches.Count}");
                    openBatches[batchKey] = batch;
                    _sponzaBatches.Add(batch);
                }

                batch.GroupIndices.Add(groupIndex);
                batch.InitialMeshes.Add(mesh);
                batch.VertexCount += mesh.Vertices.Length;
            }
        }

        Vector3 batchScale = new Vector3(0.1f);
        foreach (SponzaBatch batch in _sponzaBatches)
        {
            SimpleMeshDataProvider combinedMesh = CombineMeshes(batch.InitialMeshes);
            batch.InitialMeshes = null;
            batch.MeshData = new ReloadableMeshData(combinedMesh);
            AddTexturedMesh(
                batch.MeshData,
                batch.Texture,
                batch.AlphaTexture,
                batch.MaterialProps,
                Vector3.Zero,
                Quaternion.Identity,
                batchScale,
                batch.Name);
        }
    }

    private static SimpleMeshDataProvider CombineMeshes(List<ConstructedMeshInfo> meshes)
    {
        int vertexCount = 0;
        int indexCount = 0;
        foreach (ConstructedMeshInfo mesh in meshes)
        {
            vertexCount += mesh.Vertices.Length;
            indexCount += mesh.Indices.Length;
        }

        VertexPositionNormalTexture[] vertices = new VertexPositionNormalTexture[vertexCount];
        ushort[] indices = new ushort[indexCount];
        int vertexOffset = 0;
        int indexOffset = 0;
        foreach (ConstructedMeshInfo mesh in meshes)
        {
            Array.Copy(mesh.Vertices, 0, vertices, vertexOffset, mesh.Vertices.Length);
            foreach (ushort index in mesh.Indices)
            {
                int combinedIndex = vertexOffset + index;
                if (combinedIndex > ushort.MaxValue)
                {
                    throw new InvalidOperationException("Combined mesh exceeds the 16-bit index range.");
                }
                indices[indexOffset++] = (ushort)combinedIndex;
            }
            vertexOffset += mesh.Vertices.Length;
        }

        return new SimpleMeshDataProvider(vertices, indices);
    }

    private ITextureDataSource LoadTexture(string texturePath, bool mipmap) // Plz don't call this with the same texturePath and different mipmap values.
    {
        if (!_textures.TryGetValue(texturePath, out ITextureDataSource tex))
        {
            string ddsPath = Path.ChangeExtension(texturePath, ".dds");
            bool useCompressed = File.Exists(ddsPath)
                && _gd.GetPixelFormatSupport(PixelFormat.BC7_UNorm_SRgb, TextureType.Texture2D, TextureUsage.Sampled);
            tex = useCompressed
                ? new DdsTexture(ddsPath, mipmap, true)
                : new StbImageTexture(texturePath, mipmap, true);
            _textures.Add(texturePath, tex);
        }

        return tex;
    }

    private void AddTexturedMesh(
        MeshData meshData,
        ITextureDataSource texData,
        ITextureDataSource alphaTexData,
        MaterialPropsAndBuffer materialProps,
        Vector3 position,
        Quaternion rotation,
        Vector3 scale,
        string name)
    {
        TexturedMesh mesh = new TexturedMesh(name, meshData, texData, alphaTexData, materialProps ?? CommonMaterials.Brick);
        mesh.Transform.Position = position;
        mesh.Transform.Rotation = rotation;
        mesh.Transform.Scale = scale;
        _scene.AddRenderable(mesh);
    }

    public void Run()
    {
        long previousFrameTicks = 0;
        Stopwatch sw = new Stopwatch();
        sw.Start();
        while (_window.Exists)
        {
            long currentFrameTicks = sw.ElapsedTicks;
            double deltaSeconds = (currentFrameTicks - previousFrameTicks) / (double)Stopwatch.Frequency;

            while (_limitFrameRate && deltaSeconds < _desiredFrameLengthSeconds)
            {
                currentFrameTicks = sw.ElapsedTicks;
                deltaSeconds = (currentFrameTicks - previousFrameTicks) / (double)Stopwatch.Frequency;
            }

            previousFrameTicks = currentFrameTicks;

            InputSnapshot snapshot = _window.PumpEvents();
            InputTracker.UpdateFrameInput(snapshot, _window);
            Update((float)deltaSeconds);
            if (!_window.Exists)
            {
                break;
            }

            Draw();
            ApplyPendingDeviceActions();
        }

        DestroyAllObjects();
        _gd.Dispose();
        _window.Close();
        _windowSystem.Dispose();
    }

    private void Update(float deltaSeconds)
    {
        _fta.AddTime(deltaSeconds);
        _scene.Update(deltaSeconds);

        if (ImGui.BeginMainMenuBar())
        {
            if (ImGui.BeginMenu("Settings"))
            {
                if (ImGui.BeginMenu("Quality"))
                {
                    if (ImGui.MenuItem("Low", string.Empty, _qualityPreset == QualityPreset.Low))
                    {
                        _pendingQualityPreset = QualityPreset.Low;
                    }
                    if (ImGui.MenuItem("Medium", string.Empty, _qualityPreset == QualityPreset.Medium))
                    {
                        _pendingQualityPreset = QualityPreset.Medium;
                    }
                    if (ImGui.MenuItem("High", string.Empty, _qualityPreset == QualityPreset.High))
                    {
                        _pendingQualityPreset = QualityPreset.High;
                    }
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Theme"))
                {
                    if (ImGui.MenuItem("ImGui Default", string.Empty, _imguiTheme == ImGuiTheme.Default))
                    {
                        _imguiTheme = ImGuiTheme.Default;
                        ImGuiThemeApplier.Apply(_imguiTheme);
                    }
                    if (ImGui.MenuItem("Veldrid", string.Empty, _imguiTheme == ImGuiTheme.Veldrid))
                    {
                        _imguiTheme = ImGuiTheme.Veldrid;
                        ImGuiThemeApplier.Apply(_imguiTheme);
                    }
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Graphics Backend"))
                {

                    if (ImGui.MenuItem("Vulkan", string.Empty, _gd.BackendType == GraphicsBackend.Vulkan, GraphicsDevice.IsBackendSupported(GraphicsBackend.Vulkan)))
                    {
                        QueueBackendChange(GraphicsBackend.Vulkan, false);
                    }
                    if (ImGui.MenuItem("OpenGL", string.Empty, _gd.BackendType == GraphicsBackend.OpenGL, GraphicsDevice.IsBackendSupported(GraphicsBackend.OpenGL)))
                    {
                        QueueBackendChange(GraphicsBackend.OpenGL, false);
                    }
                    if (ImGui.MenuItem("OpenGL ES", string.Empty, _gd.BackendType == GraphicsBackend.OpenGLES, GraphicsDevice.IsBackendSupported(GraphicsBackend.OpenGLES)))
                    {
                        QueueBackendChange(GraphicsBackend.OpenGLES, false);
                    }
                    if (ImGui.MenuItem("Direct3D 11", string.Empty, _gd.BackendType == GraphicsBackend.Direct3D11, GraphicsDevice.IsBackendSupported(GraphicsBackend.Direct3D11)))
                    {
                        QueueBackendChange(GraphicsBackend.Direct3D11, false);
                    }
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("MSAA"))
                {
                    if (ImGui.Combo("MSAA", ref _msaaOption, _msaaOptions, _msaaOptions.Length))
                    {
                        ChangeMsaa(_msaaOption);
                    }

                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Color mask"))
                {
                    if (ImGui.Checkbox("Red", ref _colorRedMask)) UpdateColorMask();
                    if (ImGui.Checkbox("Green", ref _colorGreenMask)) UpdateColorMask();
                    if (ImGui.Checkbox("Blue", ref _colorBlueMask)) UpdateColorMask();
                    if (ImGui.Checkbox("Alpha", ref _colorAlphaMask)) UpdateColorMask();

                    ImGui.EndMenu();
                }
                bool threadedRendering = _scene.ThreadedRendering;
                if (ImGui.MenuItem("Render with multiple threads", string.Empty, threadedRendering, true))
                {
                    _scene.ThreadedRendering = !_scene.ThreadedRendering;
                }
                bool tinted = _fsq.UseMultipleRenderTargets;
                if (ImGui.MenuItem("Tinted output", string.Empty, tinted, true))
                {
                    _fsq.UseMultipleRenderTargets = !tinted;
                    _sc.UseDuplicator = !tinted;
                }

                ImGui.EndMenu();
            }
            if (ImGui.BeginMenu("Window"))
            {
                bool isFullscreen = _window.WindowState == WindowState.BorderlessFullScreen;
                if (ImGui.MenuItem("Fullscreen", "F11", isFullscreen, true))
                {
                    ToggleFullscreenState();
                }
                if (ImGui.MenuItem("Always Recreate Window", string.Empty, _recreateWindow, true))
                {
                    _recreateWindow = !_recreateWindow;
                }
                if (ImGui.IsItemHovered())
                {
                    ImGui.SetTooltip(
                        "Causes a new OS window to be created whenever the graphics backend is switched. This is much safer, and is the default.");
                }
                if (ImGui.MenuItem("sRGB Swapchain Format", string.Empty, _colorSrgb, true))
                {
                    _colorSrgb = !_colorSrgb;
                    QueueBackendChange(_gd.BackendType, false);
                }
                bool vsync = _gd.SyncToVerticalBlank;
                if (ImGui.MenuItem("VSync", string.Empty, vsync, true))
                {
                    _gd.SyncToVerticalBlank = !_gd.SyncToVerticalBlank;
                }
                bool resizable = _window.Resizable;
                if (ImGui.MenuItem("Resizable Window", string.Empty, resizable))
                {
                    _window.Resizable = !_window.Resizable;
                }
                bool bordered = _window.BorderVisible;
                if (ImGui.MenuItem("Visible Window Border", string.Empty, bordered))
                {
                    _window.BorderVisible = !_window.BorderVisible;
                }

                ImGui.EndMenu();
            }
            if (ImGui.BeginMenu("Materials"))
            {
                if (ImGui.BeginMenu("Brick"))
                {
                    DrawIndexedMaterialMenu(CommonMaterials.Brick);
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Vase"))
                {
                    DrawIndexedMaterialMenu(CommonMaterials.Vase);
                    ImGui.EndMenu();
                }
                if (ImGui.BeginMenu("Reflective"))
                {
                    DrawIndexedMaterialMenu(CommonMaterials.Reflective);
                    ImGui.EndMenu();
                }

                ImGui.EndMenu();
            }
            if (ImGui.BeginMenu("Debug"))
            {
                if (ImGui.MenuItem("Refresh Device Objects"))
                {
                    _pendingRefreshCount += 1;
                }
                if (ImGui.MenuItem("Refresh Device Objects (10 times)"))
                {
                    _pendingRefreshCount += 10;
                }
                if (ImGui.MenuItem("Refresh Device Objects (100 times)"))
                {
                    _pendingRefreshCount += 100;
                }
                if (ImGui.MenuItem("Show ImGui Demo", string.Empty, _showImguiDemo, true))
                {
                    _showImguiDemo = !_showImguiDemo;
                }
                if (ImGui.MenuItem("Show Debug Text", string.Empty, _showDebugText, true))
                {
                    _showDebugText = !_showDebugText;
                    _gd.DebugText.Enabled = _showDebugText;
                }

                ImGui.EndMenu();
            }

            if (ImGui.BeginMenu("RenderDoc"))
            {
                if (_renderDoc == null)
                {
                    if (ImGui.MenuItem("Load"))
                    {
                        if (RenderDoc.Load(out _renderDoc))
                        {
                            QueueBackendChange(_gd.BackendType, forceRecreateWindow: true);
                        }
                    }
                }
                else
                {
                    if (ImGui.MenuItem("Trigger Capture"))
                    {
                        _renderDoc.TriggerCapture();
                    }
                    if (ImGui.BeginMenu("Options"))
                    {
                        bool allowVsync = _renderDoc.AllowVSync;
                        if (ImGui.Checkbox("Allow VSync", ref allowVsync))
                        {
                            _renderDoc.AllowVSync = allowVsync;
                        }
                        bool validation = _renderDoc.APIValidation;
                        if (ImGui.Checkbox("API Validation", ref validation))
                        {
                            _renderDoc.APIValidation = validation;
                        }
                        int delayForDebugger = (int)_renderDoc.DelayForDebugger;
                        if (ImGui.InputInt("Debugger Delay", ref delayForDebugger))
                        {
                            delayForDebugger = Math.Clamp(delayForDebugger, 0, int.MaxValue);
                            _renderDoc.DelayForDebugger = (uint)delayForDebugger;
                        }
                        bool verifyBufferAccess = _renderDoc.VerifyBufferAccess;
                        if (ImGui.Checkbox("Verify Buffer Access", ref verifyBufferAccess))
                        {
                            _renderDoc.VerifyBufferAccess = verifyBufferAccess;
                        }
                        bool overlayEnabled = _renderDoc.OverlayEnabled;
                        if (ImGui.Checkbox("Overlay Visible", ref overlayEnabled))
                        {
                            _renderDoc.OverlayEnabled = overlayEnabled;
                        }
                        bool overlayFrameRate = _renderDoc.OverlayFrameRate;
                        if (ImGui.Checkbox("Overlay Frame Rate", ref overlayFrameRate))
                        {
                            _renderDoc.OverlayFrameRate = overlayFrameRate;
                        }
                        bool overlayFrameNumber = _renderDoc.OverlayFrameNumber;
                        if (ImGui.Checkbox("Overlay Frame Number", ref overlayFrameNumber))
                        {
                            _renderDoc.OverlayFrameNumber = overlayFrameNumber;
                        }
                        bool overlayCaptureList = _renderDoc.OverlayCaptureList;
                        if (ImGui.Checkbox("Overlay Capture List", ref overlayCaptureList))
                        {
                            _renderDoc.OverlayCaptureList = overlayCaptureList;
                        }
                        ImGui.EndMenu();
                    }
                    if (ImGui.MenuItem("Launch Replay UI"))
                    {
                        _renderDoc.LaunchReplayUI();
                    }
                }
                ImGui.EndMenu();
            }

            ImGui.Text(_fta.CurrentAverageFramesPerSecond.ToString("000.0 fps / ") + _fta.CurrentAverageFrameTimeMilliseconds.ToString("#00.00 ms"));

            ImGui.EndMainMenuBar();
        }

        if (InputTracker.GetKeyDown(Key.F11))
        {
            ToggleFullscreenState();
        }

        if (InputTracker.GetKeyDown(Key.Keypad6))
        {
            _window.X += 10;
        }
        if (InputTracker.GetKeyDown(Key.Keypad4))
        {
            _window.X -= 10;
        }
        if (InputTracker.GetKeyDown(Key.Keypad8))
        {
            _window.Y += 10;
        }
        if (InputTracker.GetKeyDown(Key.Keypad2))
        {
            _window.Y -= 10;
        }

        _window.Title = $"NeoDemo ({_gd.DeviceName}, {_gd.BackendType.ToString()})";

        if (_showImguiDemo)
        {
            ImGui.ShowDemoWindow(ref _showImguiDemo);
        }
    }

    private void ChangeMsaa(int msaaOption)
    {
        TextureSampleCount sampleCount = (TextureSampleCount)msaaOption;
        _newSampleCount = sampleCount;
    }

    private void UpdateColorMask()
    {
        ColorWriteMask mask = ColorWriteMask.None;

        if (_colorRedMask) mask |= ColorWriteMask.Red;
        if (_colorGreenMask) mask |= ColorWriteMask.Green;
        if (_colorBlueMask) mask |= ColorWriteMask.Blue;
        if (_colorAlphaMask) mask |= ColorWriteMask.Alpha;

        _newMask = mask;
    }

    private void RefreshDeviceObjects(int numTimes)
    {
        Stopwatch sw = Stopwatch.StartNew();
        for (int i = 0; i < numTimes; i++)
        {
            DestroyAllObjects();
            CreateAllObjects();
        }
        sw.Stop();
        Console.WriteLine($"Refreshing resources {numTimes} times took {sw.Elapsed.TotalSeconds} seconds.");
    }

    private void DrawIndexedMaterialMenu(MaterialPropsAndBuffer propsAndBuffer)
    {
        MaterialProperties props = propsAndBuffer.Properties;
        float intensity = props.SpecularIntensity.X;
        float reflectivity = props.Reflectivity;
        if (ImGui.SliderFloat("Intensity", ref intensity, 0f, 10f, intensity.ToString())
            | ImGui.SliderFloat("Power", ref props.SpecularPower, 0f, 1000f, props.SpecularPower.ToString())
            | ImGui.SliderFloat("Reflectivity", ref props.Reflectivity, 0f, 1f, props.Reflectivity.ToString()))
        {
            props.SpecularIntensity = new Vector3(intensity);
            propsAndBuffer.Properties = props;
        }
    }

    private void ToggleFullscreenState()
    {
        bool isFullscreen = _window.WindowState == WindowState.BorderlessFullScreen;
        _window.WindowState = isFullscreen ? WindowState.Normal : WindowState.BorderlessFullScreen;
    }

    private void Draw()
    {
        Debug.Assert(_window.Exists);
        int width = _window.Width;
        int height = _window.Height;

        if (_windowResized)
        {
            _windowResized = false;

            _gd.ResizeMainWindow((uint)width, (uint)height);
            _scene.Camera.WindowResized(width, height);
            _resizeHandled?.Invoke(width, height);
            CommandList cl = _gd.ResourceFactory.CreateCommandList();
            cl.Begin();
            _sc.RecreateWindowSizedResources(_gd, cl);
            cl.End();
            _gd.SubmitCommands(cl);
            cl.Dispose();
        }

        _frameCommands.Begin();

        CommonMaterials.FlushAll(_frameCommands);

        _scene.RenderAllStages(_gd, _frameCommands, _sc);
        if (_showDebugText)
        {
            DebugTextOverlay debugText = _gd.DebugText;
            debugText.Scale = 1;
            debugText.Padding = new Vector2(10, 132);
            debugText.Clear();
            debugText.Print(0, 0, 0x0f, $"Veldrid {_gd.BackendType} | {_fta.CurrentAverageFramesPerSecond:0} FPS | {width}x{height}");
            debugText.Print(0, 1, 0x0b, "Debug Text Overlay");
        }
        _gd.SwapBuffers();
    }

    private void QueueBackendChange(GraphicsBackend backend, bool forceRecreateWindow)
    {
        _pendingBackend = backend;
        _pendingForceRecreateWindow = forceRecreateWindow;
    }

    private void ApplyPendingDeviceActions()
    {
        bool resourcesChanged = false;

        if (_newSampleCount != null)
        {
            _sc.MainSceneSampleCount = _newSampleCount.Value;
            _newSampleCount = null;
            resourcesChanged = true;
        }

        if (_newMask != null)
        {
            _sc.MainSceneMask = _newMask.Value;
            _newMask = null;
            resourcesChanged = true;
        }

        if (_pendingQualityPreset != null)
        {
            QualityPreset preset = _pendingQualityPreset.Value;
            _pendingQualityPreset = null;
            if (preset != _qualityPreset)
            {
                ApplyQualityPreset(preset);
                resourcesChanged = false;
            }
        }

        if (_pendingBackend != null)
        {
            GraphicsBackend backend = _pendingBackend.Value;
            bool forceRecreateWindow = _pendingForceRecreateWindow;
            _pendingBackend = null;
            _pendingForceRecreateWindow = false;
            ChangeBackend(backend, forceRecreateWindow);
            resourcesChanged = false;
        }

        if (_pendingRefreshCount > 0)
        {
            int refreshCount = _pendingRefreshCount;
            _pendingRefreshCount = 0;
            RefreshDeviceObjects(refreshCount);
            resourcesChanged = false;
        }

        if (resourcesChanged)
        {
            DestroyAllObjects();
            CreateAllObjects();
        }
    }

    private void ApplyQualityPreset(QualityPreset preset)
    {
        _qualityPreset = preset;
        (uint shadowMapSize, uint reflectionMapSize, uint maxTextureSize) = preset switch
        {
            QualityPreset.Low => (512u, 512u, 512u),
            QualityPreset.Medium => (1024u, 1024u, 1024u),
            QualityPreset.High => (1024u, 1024u, 0u),
            _ => throw new ArgumentOutOfRangeException(nameof(preset))
        };

        _sc.ShadowMapSize = shadowMapSize;
        _sc.ReflectionMapSize = reflectionMapSize;
        foreach (ITextureDataSource texture in _textures.Values)
        {
            texture.MaxTextureSize = maxTextureSize;
        }

        DestroyAllObjects();
        CreateAllObjects();
    }

    private void ChangeBackend(GraphicsBackend backend, bool forceRecreateWindow)
    {
        DestroyAllObjects();
        bool syncToVBlank = _gd.SyncToVerticalBlank;
        _gd.Dispose();

        if (_recreateWindow || forceRecreateWindow)
        {

            WindowOptions windowOptions = new WindowOptions
            {
                X = _window.X,
                Y = _window.Y,
                Width = _window.Width,
                Height = _window.Height,
                InitialState = _window.WindowState,
                Title = "Veldrid NeoDemo",
                Theme = WindowTheme.Dark,
                Resizable = _window.Resizable,
                BorderVisible = _window.BorderVisible,
                GraphicsBackend = backend
            };

            _window.Close();

            _window = _windowSystem.CreateWindow(windowOptions);
            _window.Resized += () => _windowResized = true;
        }

        GraphicsDeviceOptions gdOptions = new GraphicsDeviceOptions(false, null, syncToVBlank, ResourceBindingModel.Improved, true, true, _colorSrgb);
#if DEBUG
        gdOptions.Debug = true;
#endif
        _gd = GraphicsDeviceHost.Create(_window, gdOptions, backend);

        _scene.Camera.UpdateBackend(_gd, _window);

        CreateAllObjects();
    }

    private void DestroyAllObjects()
    {
        _gd.WaitForIdle();
        _frameCommands.Dispose();
        _sc.DestroyDeviceObjects();
        _scene.DestroyAllDeviceObjects();
        CommonMaterials.DestroyAllDeviceObjects();
        StaticResourceCache.DestroyAllDeviceObjects();
        _gd.WaitForIdle();
    }

    private void CreateAllObjects()
    {
        EnsureSponzaMeshDataLoaded();
        _frameCommands = _gd.ResourceFactory.CreateCommandList();
        _frameCommands.Name = "Frame Commands List";
        CommandList initCL = _gd.ResourceFactory.CreateCommandList();
        initCL.Name = "Recreation Initialization Command List";
        initCL.Begin();
        _sc.CreateDeviceObjects(_gd, initCL, _sc);
        CommonMaterials.CreateAllDeviceObjects(_gd, initCL, _sc);
        _scene.CreateAllDeviceObjects(_gd, initCL, _sc);
        initCL.End();
        _gd.SubmitCommands(initCL);
        initCL.Dispose();
    }

    private enum QualityPreset
    {
        Low,
        Medium,
        High
    }

    private sealed class SponzaBatch
    {
        public ITextureDataSource Texture { get; }
        public ITextureDataSource AlphaTexture { get; }
        public MaterialPropsAndBuffer MaterialProps { get; }
        public string Name { get; }
        public List<int> GroupIndices { get; } = new List<int>();
        public List<ConstructedMeshInfo> InitialMeshes { get; set; } = new List<ConstructedMeshInfo>();
        public int VertexCount { get; set; }
        public ReloadableMeshData MeshData { get; set; }

        public SponzaBatch(
            ITextureDataSource texture,
            ITextureDataSource alphaTexture,
            MaterialPropsAndBuffer materialProps,
            string name)
        {
            Texture = texture;
            AlphaTexture = alphaTexture;
            MaterialProps = materialProps;
            Name = name;
        }
    }

    private void EnsureSponzaMeshDataLoaded()
    {
        bool needsReload = false;
        foreach (SponzaBatch batch in _sponzaBatches)
        {
            if (!batch.MeshData.HasCpuData)
            {
                needsReload = true;
                break;
            }
        }

        if (!needsReload)
        {
            return;
        }

        ObjParser parser = new ObjParser();
        ObjFile objFile;
        using (FileStream objStream = File.OpenRead(AssetHelper.GetPath("Models/SponzaAtrium/sponza.obj")))
        {
            objFile = parser.Parse(objStream);
        }

        foreach (SponzaBatch batch in _sponzaBatches)
        {
            if (!batch.MeshData.HasCpuData)
            {
                List<ConstructedMeshInfo> meshes = new List<ConstructedMeshInfo>(batch.GroupIndices.Count);
                foreach (int groupIndex in batch.GroupIndices)
                {
                    meshes.Add(objFile.GetMesh(objFile.MeshGroups[groupIndex]));
                }
                batch.MeshData.SetMeshData(CombineMeshes(meshes));
            }
        }
    }
}
