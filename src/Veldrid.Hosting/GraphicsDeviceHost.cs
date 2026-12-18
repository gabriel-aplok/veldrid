using System;
using Veldrid.OpenGL;
using Veldrid.Windowing;

namespace Veldrid.Hosting;

public static class GraphicsDeviceHost
{
    public static GraphicsDevice Create(IWindow window, GraphicsDeviceOptions options, GraphicsBackend backend)
    {
        if (window is null)
        {
            throw new ArgumentNullException(nameof(window));
        }

        switch (backend)
        {
            case GraphicsBackend.Direct3D11:
#if !EXCLUDE_D3D11_BACKEND
                return GraphicsDevice.CreateD3D11(options, CreateSwapchainDescription(window, options));
#else
                throw new VeldridException("D3D11 support has not been included in this configuration of Veldrid");
#endif
            case GraphicsBackend.Vulkan:
#if !EXCLUDE_VULKAN_BACKEND
                return GraphicsDevice.CreateVulkan(options, CreateSwapchainDescription(window, options));
#else
                throw new VeldridException("Vulkan support has not been included in this configuration of Veldrid");
#endif
            case GraphicsBackend.OpenGL:
#if !EXCLUDE_OPENGL_BACKEND
                return CreateOpenGLDevice(window, options, backend);
#else
                throw new VeldridException("OpenGL support has not been included in this configuration of Veldrid");
#endif
            case GraphicsBackend.OpenGLES:
#if !EXCLUDE_OPENGL_BACKEND
                if (OperatingSystem.IsAndroid())
                {
                    return GraphicsDevice.CreateOpenGLES(options, CreateSwapchainDescription(window, options));
                }

                return CreateOpenGLDevice(window, options, backend);
#else
                throw new VeldridException("OpenGL support has not been included in this configuration of Veldrid");
#endif
            default:
                throw new VeldridException("Invalid GraphicsBackend: " + backend);
        }
    }

    private static SwapchainDescription CreateSwapchainDescription(IWindow window, GraphicsDeviceOptions options)
    {
        return new SwapchainDescription(
            window.SwapchainSource,
            (uint)window.Width,
            (uint)window.Height,
            options.SwapchainDepthFormat,
            options.SyncToVerticalBlank,
            options.SwapchainSrgbFormat);
    }

#if !EXCLUDE_OPENGL_BACKEND
    private static GraphicsDevice CreateOpenGLDevice(IWindow window, GraphicsDeviceOptions options, GraphicsBackend backend)
    {
        OpenGLPlatformInfo platformInfo = window.CreateOpenGLPlatformInfo(options, backend);
        try
        {
            return GraphicsDevice.CreateOpenGL(
                options,
                platformInfo,
                (uint)window.Width,
                (uint)window.Height);
        }
        catch
        {
            platformInfo.DeleteContext(platformInfo.OpenGLContextHandle);
            throw;
        }
    }
#endif
}
