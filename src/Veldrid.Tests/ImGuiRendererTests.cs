using Xunit;

namespace Veldrid.Tests
{
#if TEST_D3D11
    [Trait("Backend", "D3D11")]
    public class D3D11ImGuiRendererTests : GraphicsDeviceTestBase<D3D11DeviceCreatorWithMainSwapchain>
    {
        [Fact]
        public void RecreateFontDeviceTexture_DuringFrame_DoesNotThrow()
        {
            using ImGuiRenderer renderer = new ImGuiRenderer(
                GD,
                GD.MainSwapchain.Framebuffer.OutputDescription,
                100,
                100);

            renderer.RecreateFontDeviceTexture(GD);

            CommandList cl = RF.CreateCommandList();
            cl.Begin();
            renderer.Render(GD, cl);
            cl.End();
            cl.Dispose();
        }
    }
#endif
}
