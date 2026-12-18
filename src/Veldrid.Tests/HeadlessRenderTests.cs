using Xunit;

namespace Veldrid.Tests
{
    public abstract class HeadlessRenderTestBase<T> : GraphicsDeviceTestBase<T> where T : GraphicsDeviceCreator
    {
        [Fact]
        public void ClearColor_Offscreen_Succeeds()
        {
            const uint size = 64;
            Texture colorTarget = RF.CreateTexture(
                TextureDescription.Texture2D(size, size, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.RenderTarget));
            Framebuffer fb = RF.CreateFramebuffer(new FramebufferDescription(null, colorTarget));
            Texture staging = RF.CreateTexture(
                TextureDescription.Texture2D(size, size, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.Staging));

            CommandList cl = RF.CreateCommandList();
            cl.Begin();
            cl.SetFramebuffer(fb);
            cl.ClearColorTarget(0, RgbaFloat.CornflowerBlue);
            cl.End();
            GD.SubmitCommands(cl);
            GD.WaitForIdle();

            cl.Begin();
            cl.CopyTexture(
                colorTarget, 0, 0, 0, 0, 0,
                staging, 0, 0, 0, 0, 0,
                size, size, 1, 1);
            cl.End();
            GD.SubmitCommands(cl);
            GD.WaitForIdle();

            MappedResourceView<RgbaFloat> view = GD.Map<RgbaFloat>(staging, MapMode.Read);
            for (int i = 0; i < view.Count; i++)
            {
                Assert.Equal(RgbaFloat.CornflowerBlue, view[i]);
            }
            GD.Unmap(staging);
        }
    }

#if TEST_OPENGL
    [Trait("Backend", "OpenGL")]
    public class OpenGLHeadlessRenderTests : HeadlessRenderTestBase<OpenGLDeviceCreator> { }
#endif
#if TEST_OPENGLES
    [Trait("Backend", "OpenGLES")]
    public class OpenGLESHeadlessRenderTests : HeadlessRenderTestBase<OpenGLESDeviceCreator> { }
#endif
#if TEST_VULKAN
    [Trait("Backend", "Vulkan")]
    public class VulkanHeadlessRenderTests : HeadlessRenderTestBase<VulkanDeviceCreator> { }
#endif
#if TEST_D3D11
    [Trait("Backend", "D3D11")]
    public class D3D11HeadlessRenderTests : HeadlessRenderTestBase<D3D11DeviceCreator> { }
#endif
}
