using System;
using Veldrid.Hosting;
using Veldrid.SDL3;
using Veldrid.Utilities;
using Veldrid.Windowing;

namespace Veldrid.Tests
{
    public static class TestUtils
    {
        public static GraphicsDevice CreateVulkanDevice()
        {
            return GraphicsDevice.CreateVulkan(new GraphicsDeviceOptions(true));
        }

        public static void CreateVulkanDeviceWithSwapchain(out IWindow window, out GraphicsDevice gd)
        {
            (window, gd) = CreateDeviceWithSwapchain(GraphicsBackend.Vulkan);
        }

        private static (IWindow Window, GraphicsDevice Device) CreateDeviceWithSwapchain(GraphicsBackend backend)
        {
            using Sdl3WindowSystem windowSystem = new Sdl3WindowSystem();
            IWindow window = windowSystem.CreateWindow(new WindowOptions
            {
                Width = 200,
                Height = 200,
                InitialState = WindowState.Hidden,
                Resizable = false,
                GraphicsBackend = backend
            });

            GraphicsDeviceOptions options = new GraphicsDeviceOptions(true, PixelFormat.R16_UNorm, false);
            try
            {
                return (window, GraphicsDeviceHost.Create(window, options, backend));
            }
            catch
            {
                window.Dispose();
                throw;
            }
        }

        public static GraphicsDevice CreateD3D11Device()
        {
            return GraphicsDevice.CreateD3D11(new GraphicsDeviceOptions(true));
        }

        public static void CreateD3D11DeviceWithSwapchain(out IWindow window, out GraphicsDevice gd)
        {
            (window, gd) = CreateDeviceWithSwapchain(GraphicsBackend.Direct3D11);
        }

        internal static void CreateOpenGLDevice(out IWindow window, out GraphicsDevice gd)
        {
            (window, gd) = CreateDeviceWithSwapchain(GraphicsBackend.OpenGL);
        }

        internal static void CreateOpenGLESDevice(out IWindow window, out GraphicsDevice gd)
        {
            (window, gd) = CreateDeviceWithSwapchain(GraphicsBackend.OpenGLES);
        }
    }

    public abstract class GraphicsDeviceTestBase<T> : IDisposable where T : GraphicsDeviceCreator
    {
        private readonly IWindow _window;
        private readonly GraphicsDevice _gd;
        private readonly DisposeCollectorResourceFactory _factory;
        private readonly RenderDoc _renderDoc;

        public GraphicsDevice GD => _gd;
        public ResourceFactory RF => _factory;
        public IWindow Window => _window;
        public RenderDoc RenderDoc => _renderDoc;

        public GraphicsDeviceTestBase()
        {
            if (Environment.GetEnvironmentVariable("VELDRID_TESTS_ENABLE_RENDERDOC") == "1"
                && RenderDoc.Load(out _renderDoc))
            {
                _renderDoc.APIValidation = true;
                _renderDoc.DebugOutputMute = false;
            }
            Activator.CreateInstance<T>().CreateGraphicsDevice(out _window, out _gd);
            _factory = new DisposeCollectorResourceFactory(_gd.ResourceFactory);
        }

        protected DeviceBuffer GetReadback(DeviceBuffer buffer)
        {
            DeviceBuffer readback;
            if ((buffer.Usage & BufferUsage.Staging) != 0)
            {
                readback = buffer;
            }
            else
            {
                readback = RF.CreateBuffer(new BufferDescription(buffer.SizeInBytes, BufferUsage.Staging));
                CommandList cl = RF.CreateCommandList();
                cl.Begin();
                cl.CopyBuffer(buffer, 0, readback, 0, buffer.SizeInBytes);
                cl.End();
                GD.SubmitCommands(cl);
                GD.WaitForIdle();
            }

            return readback;
        }

        protected Texture GetReadback(Texture texture)
        {
            if ((texture.Usage & TextureUsage.Staging) != 0)
            {
                return texture;
            }
            else
            {
                uint layers = texture.ArrayLayers;
                if ((texture.Usage & TextureUsage.Cubemap) != 0)
                {
                    layers *= 6;
                }
                TextureDescription desc = new TextureDescription(
                    texture.Width, texture.Height, texture.Depth,
                    texture.MipLevels, layers,
                    texture.Format,
                    TextureUsage.Staging, texture.Type);
                Texture readback = RF.CreateTexture(ref desc);
                CommandList cl = RF.CreateCommandList();
                cl.Begin();
                cl.CopyTexture(texture, readback);
                cl.End();
                GD.SubmitCommands(cl);
                GD.WaitForIdle();
                return readback;
            }
        }

        public void Dispose()
        {
            GD.WaitForIdle();
            _factory.DisposeCollector.DisposeAll();
            GD.Dispose();
            _window?.Close();
        }
    }

    public interface GraphicsDeviceCreator
    {
        void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd);
    }

    public class VulkanDeviceCreator : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            window = null;
            gd = TestUtils.CreateVulkanDevice();
        }
    }

    public class VulkanDeviceCreatorWithMainSwapchain : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            TestUtils.CreateVulkanDeviceWithSwapchain(out window, out gd);
        }
    }

    public class D3D11DeviceCreator : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            window = null;
            gd = TestUtils.CreateD3D11Device();
        }
    }

    public class D3D11DeviceCreatorWithMainSwapchain : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            TestUtils.CreateD3D11DeviceWithSwapchain(out window, out gd);
        }
    }

    public class OpenGLDeviceCreator : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            TestUtils.CreateOpenGLDevice(out window, out gd);
        }
    }

    public class OpenGLESDeviceCreator : GraphicsDeviceCreator
    {
        public void CreateGraphicsDevice(out IWindow window, out GraphicsDevice gd)
        {
            TestUtils.CreateOpenGLESDevice(out window, out gd);
        }
    }
}
