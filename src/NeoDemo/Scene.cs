using ImGuiNET;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Veldrid.NeoDemo.Objects;
using Veldrid.Utilities;
using Veldrid.Windowing;

namespace Veldrid.NeoDemo;

public class Scene
{
    private readonly Octree<CullRenderable> _octree
        = new Octree<CullRenderable>(new BoundingBox(Vector3.One * -50, Vector3.One * 50), 2);

    private readonly List<Renderable> _freeRenderables = new List<Renderable>();
    private readonly List<IUpdateable> _updateables = new List<IUpdateable>();

    private readonly ConcurrentDictionary<RenderPasses, Func<CullRenderable, bool>> _filters
        = new ConcurrentDictionary<RenderPasses, Func<CullRenderable, bool>>(new RenderPassesComparer());

    internal MirrorMesh MirrorMesh { get; set; } = new MirrorMesh();

    private readonly Camera _camera;

    public Camera Camera => _camera;

    public bool ThreadedRendering { get; set; } = false;

    float _lScale = 1f;
    float _rScale = 1f;
    float _tScale = 1f;
    float _bScale = 1f;
    float _nScale = 4f;
    float _fScale = 4f;

    float _nearCascadeLimit = 100;
    float _midCascadeLimit = 300;
    float _farCascadeLimit;

    public Scene(GraphicsDevice gd, IWindow window)
    {
        _camera = new Camera(gd, window);
        _farCascadeLimit = _camera.FarDistance;
        _updateables.Add(_camera);
    }

    public void AddRenderable(Renderable r)
    {
        if (r is CullRenderable cr)
        {
            _octree.AddItem(cr.BoundingBox, cr);
        }
        else
        {
            _freeRenderables.Add(r);
        }

        _shadowMapsDirty = true;
        _reflectionMapDirty = true;
    }

    public void AddUpdateable(IUpdateable updateable)
    {
        Debug.Assert(updateable != null);
        _updateables.Add(updateable);
    }

    public void Update(float deltaSeconds)
    {
        foreach (IUpdateable updateable in _updateables)
        {
            updateable.Update(deltaSeconds);
        }
    }

    private bool _shadowMapsDirty = true;
    private Matrix4x4 _lastShadowCameraView;
    private Matrix4x4 _lastShadowCameraProjection;
    private Vector3 _lastShadowLightDirection;
    private uint _lastShadowMapSize;
    private bool _lastShadowDepthZeroToOne;
    private float _lastShadowNearLimit;
    private float _lastShadowMidLimit;
    private float _lastShadowFarLimit;
    private bool _reflectionMapDirty = true;
    private Matrix4x4 _lastReflectionCameraView;
    private Matrix4x4 _lastReflectionCameraProjection;
    private Plane _lastReflectionPlane;
    private Vector3 _lastReflectionLightDirection;
    private RgbaFloat _lastReflectionLightColor;

    public void InvalidateShadowMaps()
    {
        _shadowMapsDirty = true;
    }

    public void InvalidateReflectionMap()
    {
        _reflectionMapDirty = true;
    }

    public void RenderAllStages(GraphicsDevice gd, CommandList cl, SceneContext sc)
    {
        if (ThreadedRendering)
        {
            RenderAllMultiThreaded(gd, cl, sc);
        }
        else
        {
            RenderAllSingleThread(gd, cl, sc);
        }
    }

    private void RenderAllSingleThread(GraphicsDevice gd, CommandList cl, SceneContext sc)
    {
        float depthClear = gd.IsDepthRangeZeroToOne ? 0f : 1f;
        Matrix4x4 cameraProj = Camera.ProjectionMatrix;
        Vector4 nearLimitCS = Vector4.Transform(new Vector3(0, 0, -_nearCascadeLimit), cameraProj);
        Vector4 midLimitCS = Vector4.Transform(new Vector3(0, 0, -_midCascadeLimit), cameraProj);
        Vector4 farLimitCS = Vector4.Transform(new Vector3(0, 0, -_farCascadeLimit), cameraProj);

        cl.UpdateBuffer(sc.DepthLimitsBuffer, 0, new DepthCascadeLimits
        {
            NearLimit = nearLimitCS.Z,
            MidLimit = midLimitCS.Z,
            FarLimit = farLimitCS.Z
        });

        cl.UpdateBuffer(sc.LightInfoBuffer, 0, sc.DirectionalLight.GetInfo());

        Vector3 lightPos = sc.DirectionalLight.Transform.Position - sc.DirectionalLight.Direction * 1000f;
        bool renderShadowMaps = ShouldRenderShadowMaps(gd, sc);
        if (renderShadowMaps)
        {
            // Near
            cl.PushDebugGroup("Shadow Map - Near Cascade");
            Matrix4x4 viewProj0 = UpdateDirectionalLightMatrices(
                gd,
                sc,
                Camera.NearDistance,
                _nearCascadeLimit,
                sc.ShadowMapTexture.Width,
                out BoundingFrustum lightFrustum);
            cl.UpdateBuffer(sc.LightViewProjectionBuffer0, 0, ref viewProj0);
            cl.SetFramebuffer(sc.NearShadowMapFramebuffer);
            cl.SetFullViewports();
            cl.ClearDepthStencil(depthClear);
            Render(gd, cl, sc, RenderPasses.ShadowMapNear, lightFrustum, lightPos, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
            cl.PopDebugGroup();

            // Mid
            cl.PushDebugGroup("Shadow Map - Mid Cascade");
            Matrix4x4 viewProj1 = UpdateDirectionalLightMatrices(
                gd,
                sc,
                _nearCascadeLimit,
                _midCascadeLimit,
                sc.ShadowMapTexture.Width,
                out lightFrustum);
            cl.UpdateBuffer(sc.LightViewProjectionBuffer1, 0, ref viewProj1);
            cl.SetFramebuffer(sc.MidShadowMapFramebuffer);
            cl.SetFullViewports();
            cl.ClearDepthStencil(depthClear);
            Render(gd, cl, sc, RenderPasses.ShadowMapMid, lightFrustum, lightPos, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
            cl.PopDebugGroup();

            // Far
            cl.PushDebugGroup("Shadow Map - Far Cascade");
            Matrix4x4 viewProj2 = UpdateDirectionalLightMatrices(
                gd,
                sc,
                _midCascadeLimit,
                _farCascadeLimit,
                sc.ShadowMapTexture.Width,
                out lightFrustum);
            cl.UpdateBuffer(sc.LightViewProjectionBuffer2, 0, ref viewProj2);
            cl.SetFramebuffer(sc.FarShadowMapFramebuffer);
            cl.SetFullViewports();
            cl.ClearDepthStencil(depthClear);
            Render(gd, cl, sc, RenderPasses.ShadowMapFar, lightFrustum, lightPos, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
            cl.PopDebugGroup();

            RecordShadowMapState(gd, sc);
        }

        // Reflections
        if (ShouldRenderReflectionMap(sc, renderShadowMaps))
        {
            cl.PushDebugGroup("Planar Reflection Map");
            cl.SetFramebuffer(sc.ReflectionFramebuffer);
            float reflectionWidth = sc.ReflectionFramebuffer.Width;
            float reflectionHeight = sc.ReflectionFramebuffer.Height;
            cl.SetViewport(0, new Viewport(0, 0, reflectionWidth, reflectionHeight, 0, 1));
            cl.SetFullViewports();
            cl.SetFullScissorRects();
            cl.ClearColorTarget(0, RgbaFloat.Black);
            cl.ClearDepthStencil(depthClear);

            // Render reflected scene.
            Matrix4x4 planeReflectionMatrix = Matrix4x4.CreateReflection(MirrorMesh.Plane);
            CameraInfo camInfo = new CameraInfo();
            camInfo.CameraLookDirection = Vector3.Normalize(Vector3.Reflect(_camera.LookDirection, MirrorMesh.Plane.Normal));
            camInfo.CameraPosition_WorldSpace = Vector3.Transform(_camera.Position, planeReflectionMatrix);
            cl.UpdateBuffer(sc.CameraInfoBuffer, 0, ref camInfo);

            Matrix4x4 view = sc.Camera.ViewMatrix;
            view = planeReflectionMatrix * view;
            cl.UpdateBuffer(sc.ViewMatrixBuffer, 0, view);

            Matrix4x4 projection = _camera.ProjectionMatrix;
            cl.UpdateBuffer(sc.ReflectionViewProjBuffer, 0, view * projection);

            BoundingFrustum reflectionFrustum = new BoundingFrustum(view * projection);
            Render(gd, cl, sc, RenderPasses.ReflectionMap, reflectionFrustum, _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);

            cl.GenerateMipmaps(sc.ReflectionColorTexture);
            cl.PopDebugGroup();
            RecordReflectionMapState(sc);
        }

        // Main scene
        cl.PushDebugGroup("Main Scene Pass");
        cl.SetFramebuffer(sc.MainSceneFramebuffer);
        float fbWidth = sc.MainSceneFramebuffer.Width;
        float fbHeight = sc.MainSceneFramebuffer.Height;
        cl.SetViewport(0, new Viewport(0, 0, fbWidth, fbHeight, 0, 1));
        cl.SetFullViewports();
        cl.SetFullScissorRects();
        cl.ClearColorTarget(0, RgbaFloat.Black);
        cl.ClearDepthStencil(depthClear);
        sc.UpdateCameraBuffers(cl); // Re-set because reflection step changed it.
        BoundingFrustum cameraFrustum = new BoundingFrustum(_camera.ViewMatrix * _camera.ProjectionMatrix);
        Render(gd, cl, sc, RenderPasses.Standard, cameraFrustum, _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
        cl.PopDebugGroup();
        cl.PushDebugGroup("Transparent Pass");
        Render(gd, cl, sc, RenderPasses.AlphaBlend, cameraFrustum, _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
        cl.PopDebugGroup();
        cl.PushDebugGroup("Overlay");
        Render(gd, cl, sc, RenderPasses.Overlay, cameraFrustum, _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
        cl.PopDebugGroup();

        if (sc.MainSceneColorTexture.SampleCount != TextureSampleCount.Count1)
        {
            cl.ResolveTexture(sc.MainSceneColorTexture, sc.MainSceneResolvedColorTexture);
        }

        if (sc.UseDuplicator)
        {
            cl.PushDebugGroup("Duplicator");
            cl.SetFramebuffer(sc.DuplicatorFramebuffer);
            fbWidth = sc.DuplicatorFramebuffer.Width;
            fbHeight = sc.DuplicatorFramebuffer.Height;
            cl.SetFullViewports();
            Render(gd, cl, sc, RenderPasses.Duplicator, new BoundingFrustum(), _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
            cl.PopDebugGroup();
        }

        cl.PushDebugGroup("Swapchain Pass");
        cl.SetFramebuffer(gd.SwapchainFramebuffer);
        fbWidth = gd.SwapchainFramebuffer.Width;
        fbHeight = gd.SwapchainFramebuffer.Height;
        cl.SetFullViewports();
        Render(gd, cl, sc, RenderPasses.SwapchainOutput, new BoundingFrustum(), _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
        cl.PopDebugGroup();

        cl.End();

        _resourceUpdateCL.Begin();
        foreach (Renderable renderable in _allPerFrameRenderablesSet)
        {
            renderable.UpdatePerFrameResources(gd, _resourceUpdateCL, sc);
        }
        _resourceUpdateCL.End();

        gd.SubmitCommands(_resourceUpdateCL);
        gd.SubmitCommands(cl);
    }

    private void RenderAllMultiThreaded(GraphicsDevice gd, CommandList cl, SceneContext sc)
    {
        float depthClear = gd.IsDepthRangeZeroToOne ? 0f : 1f;
        Matrix4x4 cameraProj = Camera.ProjectionMatrix;
        Vector4 nearLimitCS = Vector4.Transform(new Vector3(0, 0, -_nearCascadeLimit), cameraProj);
        Vector4 midLimitCS = Vector4.Transform(new Vector3(0, 0, -_midCascadeLimit), cameraProj);
        Vector4 farLimitCS = Vector4.Transform(new Vector3(0, 0, -_farCascadeLimit), cameraProj);
        Vector3 lightPos = sc.DirectionalLight.Transform.Position - sc.DirectionalLight.Direction * 1000f;
        bool renderShadowMaps = ShouldRenderShadowMaps(gd, sc);

        _resourceUpdateCL.Begin();
        List<CommandList> commandLists = new List<CommandList>(5);
        CommandList CreateCommandList()
        {
            CommandList commandList = gd.ResourceFactory.CreateCommandList();
            commandList.Begin();
            commandLists.Add(commandList);
            return commandList;
        }

        _resourceUpdateCL.UpdateBuffer(sc.DepthLimitsBuffer, 0, new DepthCascadeLimits
        {
            NearLimit = nearLimitCS.Z,
            MidLimit = midLimitCS.Z,
            FarLimit = farLimitCS.Z
        });

        _resourceUpdateCL.UpdateBuffer(sc.LightInfoBuffer, 0, sc.DirectionalLight.GetInfo());

        _allPerFrameRenderablesSet.Clear();

        bool renderReflectionMap = ShouldRenderReflectionMap(sc, renderShadowMaps);
        CommandList reflectionAndMainCL = CreateCommandList();
        void RenderReflectionAndMain()
        {
            if (renderReflectionMap)
            {
                // Reflections
                reflectionAndMainCL.SetFramebuffer(sc.ReflectionFramebuffer);
                float reflectionWidth = sc.ReflectionFramebuffer.Width;
                float reflectionHeight = sc.ReflectionFramebuffer.Height;
                reflectionAndMainCL.SetViewport(0, new Viewport(0, 0, reflectionWidth, reflectionHeight, 0, 1));
                reflectionAndMainCL.SetFullViewports();
                reflectionAndMainCL.SetFullScissorRects();
                reflectionAndMainCL.ClearColorTarget(0, RgbaFloat.Black);
                reflectionAndMainCL.ClearDepthStencil(depthClear);

                // Render reflected scene.
                Matrix4x4 planeReflectionMatrix = Matrix4x4.CreateReflection(MirrorMesh.Plane);
                CameraInfo camInfo = new CameraInfo();
                camInfo.CameraLookDirection = Vector3.Normalize(Vector3.Reflect(_camera.LookDirection, MirrorMesh.Plane.Normal));
                camInfo.CameraPosition_WorldSpace = Vector3.Transform(_camera.Position, planeReflectionMatrix);
                reflectionAndMainCL.UpdateBuffer(sc.CameraInfoBuffer, 0, ref camInfo);

                Matrix4x4 view = sc.Camera.ViewMatrix;
                view = planeReflectionMatrix * view;
                reflectionAndMainCL.UpdateBuffer(sc.ViewMatrixBuffer, 0, view);

                Matrix4x4 projection = _camera.ProjectionMatrix;
                reflectionAndMainCL.UpdateBuffer(sc.ReflectionViewProjBuffer, 0, view * projection);

                BoundingFrustum reflectionFrustum = new BoundingFrustum(view * projection);
                Render(gd, reflectionAndMainCL, sc, RenderPasses.ReflectionMap, reflectionFrustum, _camera.Position, _renderQueues[3], _cullableStage[3], _renderableStage[3], null, true);

                reflectionAndMainCL.GenerateMipmaps(sc.ReflectionColorTexture);
            }

            // Main scene
            reflectionAndMainCL.SetFramebuffer(sc.MainSceneFramebuffer);
            float scWidth = sc.MainSceneFramebuffer.Width;
            float scHeight = sc.MainSceneFramebuffer.Height;
            reflectionAndMainCL.SetViewport(0, new Viewport(0, 0, scWidth, scHeight, 0, 1));
            reflectionAndMainCL.SetScissorRect(0, 0, 0, (uint)scWidth, (uint)scHeight);
            reflectionAndMainCL.ClearColorTarget(0, RgbaFloat.Black);
            reflectionAndMainCL.ClearDepthStencil(depthClear);
            sc.UpdateCameraBuffers(reflectionAndMainCL);
            BoundingFrustum cameraFrustum = new BoundingFrustum(_camera.ViewMatrix * _camera.ProjectionMatrix);
            Render(gd, reflectionAndMainCL, sc, RenderPasses.Standard, cameraFrustum, _camera.Position, _renderQueues[3], _cullableStage[3], _renderableStage[3], null, true);
            Render(gd, reflectionAndMainCL, sc, RenderPasses.AlphaBlend, cameraFrustum, _camera.Position, _renderQueues[3], _cullableStage[3], _renderableStage[3], null, true);
            Render(gd, reflectionAndMainCL, sc, RenderPasses.Overlay, cameraFrustum, _camera.Position, _renderQueues[3], _cullableStage[3], _renderableStage[3], null, true);
        }

        Task[] tasks;
        if (renderShadowMaps)
        {
            CommandList nearCL = CreateCommandList();
            CommandList midCL = CreateCommandList();
            CommandList farCL = CreateCommandList();
            tasks = new Task[4]
            {
                Task.Run(() =>
                {
                    // Near
                    Matrix4x4 viewProj0 = UpdateDirectionalLightMatrices(
                        gd,
                        sc,
                        Camera.NearDistance,
                        _nearCascadeLimit,
                        sc.ShadowMapTexture.Width,
                        out BoundingFrustum lightFrustum0);
                    nearCL.UpdateBuffer(sc.LightViewProjectionBuffer0, 0, ref viewProj0);

                    nearCL.SetFramebuffer(sc.NearShadowMapFramebuffer);
                    nearCL.SetViewport(0, new Viewport(0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height, 0, 1));
                    nearCL.SetScissorRect(0, 0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height);
                    nearCL.ClearDepthStencil(depthClear);
                    Render(gd, nearCL, sc, RenderPasses.ShadowMapNear, lightFrustum0, lightPos, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, true);
                }),
                Task.Run(() =>
                {
                    // Mid
                    Matrix4x4 viewProj1 = UpdateDirectionalLightMatrices(
                        gd,
                        sc,
                        _nearCascadeLimit,
                        _midCascadeLimit,
                        sc.ShadowMapTexture.Width,
                        out var lightFrustum1);
                    midCL.UpdateBuffer(sc.LightViewProjectionBuffer1, 0, ref viewProj1);

                    midCL.SetFramebuffer(sc.MidShadowMapFramebuffer);
                    midCL.SetViewport(0, new Viewport(0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height, 0, 1));
                    midCL.SetScissorRect(0, 0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height);
                    midCL.ClearDepthStencil(depthClear);
                    Render(gd, midCL, sc, RenderPasses.ShadowMapMid, lightFrustum1, lightPos, _renderQueues[1], _cullableStage[1], _renderableStage[1], null, true);
                }),
                Task.Run(() =>
                {
                    // Far
                    Matrix4x4 viewProj2 = UpdateDirectionalLightMatrices(
                        gd,
                        sc,
                        _midCascadeLimit,
                        _farCascadeLimit,
                        sc.ShadowMapTexture.Width,
                        out var lightFrustum2);
                    farCL.UpdateBuffer(sc.LightViewProjectionBuffer2, 0, ref viewProj2);

                    farCL.SetFramebuffer(sc.FarShadowMapFramebuffer);
                    farCL.SetViewport(0, new Viewport(0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height, 0, 1));
                    farCL.SetScissorRect(0, 0, 0, sc.ShadowMapTexture.Width, sc.ShadowMapTexture.Height);
                    farCL.ClearDepthStencil(depthClear);
                    Render(gd, farCL, sc, RenderPasses.ShadowMapFar, lightFrustum2, lightPos, _renderQueues[2], _cullableStage[2], _renderableStage[2], null, true);
                }),
                Task.Run(RenderReflectionAndMain)
            };
        }
        else
        {
            tasks = new Task[] { Task.Run(RenderReflectionAndMain) };
        }

        Task.WaitAll(tasks);

        if (renderShadowMaps)
        {
            RecordShadowMapState(gd, sc);
        }
        if (renderReflectionMap)
        {
            RecordReflectionMapState(sc);
        }

        foreach (Renderable renderable in _allPerFrameRenderablesSet)
        {
            renderable.UpdatePerFrameResources(gd, _resourceUpdateCL, sc);
        }
        _resourceUpdateCL.End();
        gd.SubmitCommands(_resourceUpdateCL);

        foreach (CommandList commandList in commandLists)
        {
            commandList.End();
            gd.SubmitCommands(commandList);
            commandList.Dispose();
        }

        if (sc.MainSceneColorTexture.SampleCount != TextureSampleCount.Count1)
        {
            cl.ResolveTexture(sc.MainSceneColorTexture, sc.MainSceneResolvedColorTexture);
        }

        if (sc.UseDuplicator)
        {
            cl.SetFramebuffer(sc.DuplicatorFramebuffer);
            uint duplicatorWidth = sc.DuplicatorFramebuffer.Width;
            uint duplicatorHeight = sc.DuplicatorFramebuffer.Height;
            cl.SetViewport(0, new Viewport(0, 0, duplicatorWidth, duplicatorHeight, 0, 1));
            cl.SetViewport(1, new Viewport(0, 0, duplicatorWidth, duplicatorHeight, 0, 1));
            cl.SetScissorRect(0, 0, 0, duplicatorWidth, duplicatorHeight);
            cl.SetScissorRect(1, 0, 0, duplicatorWidth, duplicatorHeight);
            Render(gd, cl, sc, RenderPasses.Duplicator, new BoundingFrustum(), _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);
        }

        cl.SetFramebuffer(gd.SwapchainFramebuffer);
        uint fbWidth = gd.SwapchainFramebuffer.Width;
        uint fbHeight = gd.SwapchainFramebuffer.Height;
        cl.SetViewport(0, new Viewport(0, 0, fbWidth, fbHeight, 0, 1));
        cl.SetScissorRect(0, 0, 0, fbWidth, fbHeight);
        Render(gd, cl, sc, RenderPasses.SwapchainOutput, new BoundingFrustum(), _camera.Position, _renderQueues[0], _cullableStage[0], _renderableStage[0], null, false);

        cl.End();
        gd.SubmitCommands(cl);
    }

    private bool ShouldRenderShadowMaps(GraphicsDevice gd, SceneContext sc)
    {
        if (_shadowMapsDirty)
        {
            return true;
        }

        return !_lastShadowCameraView.Equals(_camera.ViewMatrix)
            || !_lastShadowCameraProjection.Equals(_camera.ProjectionMatrix)
            || _lastShadowLightDirection != sc.DirectionalLight.Direction
            || _lastShadowMapSize != sc.ShadowMapTexture.Width
            || _lastShadowDepthZeroToOne != gd.IsDepthRangeZeroToOne
            || _lastShadowNearLimit != _nearCascadeLimit
            || _lastShadowMidLimit != _midCascadeLimit
            || _lastShadowFarLimit != _farCascadeLimit;
    }

    private void RecordShadowMapState(GraphicsDevice gd, SceneContext sc)
    {
        _lastShadowCameraView = _camera.ViewMatrix;
        _lastShadowCameraProjection = _camera.ProjectionMatrix;
        _lastShadowLightDirection = sc.DirectionalLight.Direction;
        _lastShadowMapSize = sc.ShadowMapTexture.Width;
        _lastShadowDepthZeroToOne = gd.IsDepthRangeZeroToOne;
        _lastShadowNearLimit = _nearCascadeLimit;
        _lastShadowMidLimit = _midCascadeLimit;
        _lastShadowFarLimit = _farCascadeLimit;
        _shadowMapsDirty = false;
    }

    private bool ShouldRenderReflectionMap(SceneContext sc, bool shadowMapsChanged)
    {
        if (_reflectionMapDirty || shadowMapsChanged)
        {
            return true;
        }

        return !_lastReflectionCameraView.Equals(_camera.ViewMatrix)
            || !_lastReflectionCameraProjection.Equals(_camera.ProjectionMatrix)
            || !_lastReflectionPlane.Equals(MirrorMesh.Plane)
            || _lastReflectionLightDirection != sc.DirectionalLight.Direction
            || _lastReflectionLightColor != sc.DirectionalLight.Color;
    }

    private void RecordReflectionMapState(SceneContext sc)
    {
        _lastReflectionCameraView = _camera.ViewMatrix;
        _lastReflectionCameraProjection = _camera.ProjectionMatrix;
        _lastReflectionPlane = MirrorMesh.Plane;
        _lastReflectionLightDirection = sc.DirectionalLight.Direction;
        _lastReflectionLightColor = sc.DirectionalLight.Color;
        _reflectionMapDirty = false;
    }

    private Matrix4x4 UpdateDirectionalLightMatrices(
        GraphicsDevice gd,
        SceneContext sc,
        float near,
        float far,
        uint shadowMapWidth,
        out BoundingFrustum lightFrustum)
    {
        Vector3 lightDir = sc.DirectionalLight.Direction;
        Vector3 viewDir = sc.Camera.LookDirection;
        Vector3 viewPos = sc.Camera.Position;
        Vector3 unitY = Vector3.UnitY;
        FrustumCorners cameraCorners;

        if (gd.IsDepthRangeZeroToOne)
        {
            FrustumHelpers.ComputePerspectiveFrustumCorners(
                ref viewPos,
                ref viewDir,
                ref unitY,
                sc.Camera.FieldOfView,
                far,
                near,
                sc.Camera.AspectRatio,
                out cameraCorners);
        }
        else
        {
            FrustumHelpers.ComputePerspectiveFrustumCorners(
                ref viewPos,
                ref viewDir,
                ref unitY,
                sc.Camera.FieldOfView,
                near,
                far,
                sc.Camera.AspectRatio,
                out cameraCorners);
        }

        // Approach used: http://alextardif.com/ShadowMapping.html

        Vector3 frustumCenter = Vector3.Zero;
        frustumCenter += cameraCorners.NearTopLeft;
        frustumCenter += cameraCorners.NearTopRight;
        frustumCenter += cameraCorners.NearBottomLeft;
        frustumCenter += cameraCorners.NearBottomRight;
        frustumCenter += cameraCorners.FarTopLeft;
        frustumCenter += cameraCorners.FarTopRight;
        frustumCenter += cameraCorners.FarBottomLeft;
        frustumCenter += cameraCorners.FarBottomRight;
        frustumCenter /= 8f;

        float radius = (cameraCorners.NearTopLeft - cameraCorners.FarBottomRight).Length() / 2.0f;
        float texelsPerUnit = shadowMapWidth / (radius * 2.0f);

        Matrix4x4 scalar = Matrix4x4.CreateScale(texelsPerUnit, texelsPerUnit, texelsPerUnit);

        Vector3 baseLookAt = -lightDir;

        Matrix4x4 lookat = Matrix4x4.CreateLookAt(Vector3.Zero, baseLookAt, Vector3.UnitY);
        lookat = scalar * lookat;
        Matrix4x4.Invert(lookat, out Matrix4x4 lookatInv);

        frustumCenter = Vector3.Transform(frustumCenter, lookat);
        frustumCenter.X = (int)frustumCenter.X;
        frustumCenter.Y = (int)frustumCenter.Y;
        frustumCenter = Vector3.Transform(frustumCenter, lookatInv);

        Vector3 lightPos = frustumCenter - (lightDir * radius * 2f);

        Matrix4x4 lightView = Matrix4x4.CreateLookAt(lightPos, frustumCenter, Vector3.UnitY);

        Matrix4x4 lightProjection = Util.CreateOrtho(
            gd,
            gd.IsDepthRangeZeroToOne,
            -radius * _lScale,
            radius * _rScale,
            -radius * _bScale,
            radius * _tScale,
            -radius * _nScale,
            radius * _fScale);

        Matrix4x4 viewProjectionMatrix = lightView * lightProjection;

        lightFrustum = new BoundingFrustum(viewProjectionMatrix);
        return viewProjectionMatrix;
    }

    public void Render(
        GraphicsDevice gd,
        CommandList rc,
        SceneContext sc,
        RenderPasses pass,
        BoundingFrustum frustum,
        Vector3 viewPosition,
        RenderQueue renderQueue,
        List<CullRenderable> cullRenderableList,
        List<Renderable> renderableList,
        Comparer<RenderItemIndex> comparer,
        bool threaded)
    {
        renderQueue.Clear();

        cullRenderableList.Clear();
        CollectVisibleObjects(ref frustum, pass, cullRenderableList);
        renderQueue.AddRange(cullRenderableList, viewPosition);

        renderableList.Clear();
        CollectFreeObjects(pass, renderableList);
        renderQueue.AddRange(renderableList, viewPosition);

        if (comparer == null)
        {
            renderQueue.Sort();
        }
        else
        {
            renderQueue.Sort(comparer);
        }

        foreach (Renderable renderable in renderQueue)
        {
            renderable.Render(gd, rc, sc, pass);
        }

        if (threaded)
        {
            lock (_allPerFrameRenderablesSet)
            {
                foreach (CullRenderable thing in cullRenderableList) { _allPerFrameRenderablesSet.Add(thing); }
                foreach (Renderable thing in renderableList) { _allPerFrameRenderablesSet.Add(thing); }
            }
        }
        else
        {
            foreach (CullRenderable thing in cullRenderableList) { _allPerFrameRenderablesSet.Add(thing); }
            foreach (Renderable thing in renderableList) { _allPerFrameRenderablesSet.Add(thing); }
        }
    }

    private readonly HashSet<Renderable> _allPerFrameRenderablesSet = new HashSet<Renderable>();
    private readonly RenderQueue[] _renderQueues = Enumerable.Range(0, 4).Select(i => new RenderQueue()).ToArray();
    private readonly List<CullRenderable>[] _cullableStage = Enumerable.Range(0, 4).Select(i => new List<CullRenderable>()).ToArray();
    private readonly List<Renderable>[] _renderableStage = Enumerable.Range(0, 4).Select(i => new List<Renderable>()).ToArray();

    private void CollectVisibleObjects(
        ref BoundingFrustum frustum,
        RenderPasses renderPass,
        List<CullRenderable> renderables)
    {
        _octree.GetContainedObjects(frustum, renderables, GetFilter(renderPass));
    }

    private void CollectFreeObjects(RenderPasses renderPass, List<Renderable> renderables)
    {
        foreach (Renderable r in _freeRenderables)
        {
            if ((r.RenderPasses & renderPass) != 0)
            {
                renderables.Add(r);
            }
        }
    }

    private static Func<RenderPasses, Func<CullRenderable, bool>> s_createFilterFunc = rp => CreateFilter(rp);
    private CommandList _resourceUpdateCL;

    private Func<CullRenderable, bool> GetFilter(RenderPasses passes)
    {
        return _filters.GetOrAdd(passes, s_createFilterFunc);
    }

    private static Func<CullRenderable, bool> CreateFilter(RenderPasses rp)
    {
        // This cannot be inlined into GetFilter -- a Roslyn bug causes copious allocations.
        // https://github.com/dotnet/roslyn/issues/22589
        return cr => (cr.RenderPasses & rp) == rp;
    }

    internal void DestroyAllDeviceObjects()
    {
        _cullableStage[0].Clear();
        _octree.GetAllContainedObjects(_cullableStage[0]);
        foreach (CullRenderable cr in _cullableStage[0])
        {
            cr.DestroyDeviceObjects();
        }
        foreach (Renderable r in _freeRenderables)
        {
            r.DestroyDeviceObjects();
        }

        _resourceUpdateCL.Dispose();
    }

    internal void CreateAllDeviceObjects(GraphicsDevice gd, CommandList cl, SceneContext sc)
    {
        _cullableStage[0].Clear();
        _octree.GetAllContainedObjects(_cullableStage[0]);
        foreach (CullRenderable cr in _cullableStage[0])
        {
            cr.CreateDeviceObjects(gd, cl, sc);
        }
        foreach (Renderable r in _freeRenderables)
        {
            r.CreateDeviceObjects(gd, cl, sc);
        }

        _resourceUpdateCL = gd.ResourceFactory.CreateCommandList();
        _resourceUpdateCL.Name = "Scene Resource Update Command List";
        _shadowMapsDirty = true;
        _reflectionMapDirty = true;
    }

    private class RenderPassesComparer : IEqualityComparer<RenderPasses>
    {
        public bool Equals(RenderPasses x, RenderPasses y) => x == y;
        public int GetHashCode(RenderPasses obj) => ((byte)obj).GetHashCode();
    }
}
