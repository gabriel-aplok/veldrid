using System;
using Xunit;

namespace Veldrid.Tests
{
    internal static class AllocationTestUtils
    {
        public static double MeasureAllocatedBytesPerOp(int iterations, Action action)
        {
            for (int i = 0; i < 20; i++)
            {
                action();
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < iterations; i++)
            {
                action();
            }

            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
            return allocated / (double)iterations;
        }
    }

    public abstract class AllocationTestBase<T> : GraphicsDeviceTestBase<T> where T : GraphicsDeviceCreator
    {
        private readonly DeviceBuffer _buffer;
        private readonly byte[] _data;
        private readonly Texture _colorTarget;
        private readonly Framebuffer _framebuffer;
        private readonly CommandList _commandList;
        private readonly Texture _sampledTexture;
        private readonly RgbaFloat[] _textureData;
        private readonly ResourceLayout _resourceLayout;
        private readonly ResourceSet _resourceSet;
        private readonly Pipeline _pipeline;

        protected AllocationTestBase()
        {
            _buffer = RF.CreateBuffer(new BufferDescription(4096, BufferUsage.Staging));
            _data = new byte[4096];
            for (int i = 0; i < _data.Length; i++)
            {
                _data[i] = (byte)i;
            }

            _colorTarget = RF.CreateTexture(
                TextureDescription.Texture2D(256, 256, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.RenderTarget));
            _framebuffer = RF.CreateFramebuffer(new FramebufferDescription(null, _colorTarget));
            _commandList = RF.CreateCommandList();

            _sampledTexture = RF.CreateTexture(
                TextureDescription.Texture2D(4, 4, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.Sampled));
            _textureData = new RgbaFloat[16];
            for (int i = 0; i < _textureData.Length; i++)
            {
                _textureData[i] = RgbaFloat.Pink;
            }
            GD.UpdateTexture(_sampledTexture, _textureData, 0, 0, 0, 4, 4, 1, 0, 0);

            _resourceLayout = RF.CreateResourceLayout(new ResourceLayoutDescription(
                new ResourceLayoutElementDescription("Tex", ResourceKind.TextureReadOnly, ShaderStages.Fragment),
                new ResourceLayoutElementDescription("Smp", ResourceKind.Sampler, ShaderStages.Fragment)));
            _resourceSet = RF.CreateResourceSet(new ResourceSetDescription(
                _resourceLayout, _sampledTexture, GD.PointSampler));

            ShaderSetDescription shaderSet = new ShaderSetDescription(
                Array.Empty<VertexLayoutDescription>(),
                TestShaders.LoadVertexFragment(RF, "FullScreenTriSampleTexture"));
            GraphicsPipelineDescription gpd = new GraphicsPipelineDescription(
                BlendStateDescription.SingleOverrideBlend,
                DepthStencilStateDescription.Disabled,
                RasterizerStateDescription.CullNone,
                PrimitiveTopology.TriangleList,
                shaderSet,
                _resourceLayout,
                _framebuffer.OutputDescription);
            _pipeline = RF.CreateGraphicsPipeline(ref gpd);
        }

        [Fact]
        public void UpdateBuffer_AllocationsBounded()
        {
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(
                200, () => GD.UpdateBuffer(_buffer, 0, _data.AsSpan()));
            Assert.True(allocatedPerOp < 1024, $"UpdateBuffer allocated {allocatedPerOp:F1} B/op.");
        }

        [Fact]
        public void MapRead_AllocationsBounded()
        {
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(200, () =>
            {
                MappedResourceView<byte> view = GD.Map<byte>(_buffer, MapMode.Read);
                _ = view[0];
                GD.Unmap(_buffer);
            });
            Assert.True(allocatedPerOp < 1024, $"MapRead allocated {allocatedPerOp:F1} B/op.");
        }

        [Fact]
        public void UpdateTexture_AllocationsBounded()
        {
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(
                200, () => GD.UpdateTexture(_sampledTexture, _textureData, 0, 0, 0, 4, 4, 1, 0, 0));
            Assert.True(allocatedPerOp < 1024, $"UpdateTexture allocated {allocatedPerOp:F1} B/op.");
        }

        [Fact]
        public void RecordBindAndDraw_AllocationsBounded()
        {
            int frame = 0;
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(200, () =>
            {
                _commandList.Begin();
                _commandList.SetFramebuffer(_framebuffer);
                _commandList.SetPipeline(_pipeline);
                _commandList.SetGraphicsResourceSet(0, _resourceSet);
                _commandList.Draw(3);
                _commandList.End();
                GD.SubmitCommands(_commandList);
                if (++frame % 16 == 0)
                {
                    GD.WaitForIdle();
                }
            });
            GD.WaitForIdle();
            Assert.True(allocatedPerOp < 4096, $"RecordBindAndDraw allocated {allocatedPerOp:F1} B/op.");
        }

        [Fact]
        public void RecordSubmitClear_AllocationsBounded()
        {
            int frame = 0;
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(200, () =>
            {
                _commandList.Begin();
                _commandList.SetFramebuffer(_framebuffer);
                _commandList.ClearColorTarget(0, RgbaFloat.CornflowerBlue);
                _commandList.End();
                GD.SubmitCommands(_commandList);
                if (++frame % 16 == 0)
                {
                    GD.WaitForIdle();
                }
            });
            GD.WaitForIdle();
            Assert.True(allocatedPerOp < 4096, $"RecordSubmitClear allocated {allocatedPerOp:F1} B/op.");
        }
    }

    public abstract class SwapchainAllocationTestBase<T> : GraphicsDeviceTestBase<T> where T : GraphicsDeviceCreator
    {
        private readonly CommandList _commandList;

        protected SwapchainAllocationTestBase()
        {
            _commandList = RF.CreateCommandList();
        }

        [Fact]
        public void SwapchainFrame_AllocationsBounded()
        {
            Assert.NotNull(GD.MainSwapchain);
            int frame = 0;
            double allocatedPerOp = AllocationTestUtils.MeasureAllocatedBytesPerOp(100, () =>
            {
                _commandList.Begin();
                _commandList.SetFramebuffer(GD.MainSwapchain.Framebuffer);
                _commandList.ClearColorTarget(0, RgbaFloat.Black);
                _commandList.End();
                GD.SubmitCommands(_commandList);
                GD.SwapBuffers();
                if (++frame % 8 == 0)
                {
                    GD.WaitForIdle();
                }
            });
            GD.WaitForIdle();
            Assert.True(allocatedPerOp < 4096, $"SwapchainFrame allocated {allocatedPerOp:F1} B/op.");
        }
    }

#if TEST_OPENGL
    [Trait("Backend", "OpenGL")]
    public class OpenGLAllocationTests : AllocationTestBase<OpenGLDeviceCreator> { }
    [Trait("Backend", "OpenGL")]
    public class OpenGLSwapchainAllocationTests : SwapchainAllocationTestBase<OpenGLDeviceCreator> { }
#endif
#if TEST_OPENGLES
    [Trait("Backend", "OpenGLES")]
    public class OpenGLESAllocationTests : AllocationTestBase<OpenGLESDeviceCreator> { }
#endif
#if TEST_VULKAN
    [Trait("Backend", "Vulkan")]
    public class VulkanAllocationTests : AllocationTestBase<VulkanDeviceCreator> { }
    [Trait("Backend", "Vulkan")]
    public class VulkanSwapchainAllocationTests : SwapchainAllocationTestBase<VulkanDeviceCreatorWithMainSwapchain> { }
#endif
#if TEST_D3D11
    [Trait("Backend", "D3D11")]
    public class D3D11AllocationTests : AllocationTestBase<D3D11DeviceCreator> { }
    [Trait("Backend", "D3D11")]
    public class D3D11SwapchainAllocationTests : SwapchainAllocationTestBase<D3D11DeviceCreatorWithMainSwapchain> { }
#endif
}
