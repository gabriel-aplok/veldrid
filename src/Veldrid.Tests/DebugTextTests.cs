using System.Numerics;
using Xunit;

namespace Veldrid.Tests
{
#if TEST_D3D11
    [Trait("Backend", "D3D11")]
    public class D3D11DebugTextTests : GraphicsDeviceTestBase<D3D11DeviceCreatorWithMainSwapchain>
    {
        [Fact]
        public void PrintsAndSwaps()
        {
            DebugTextOverlay overlay = GD.DebugText;

            Assert.False(overlay.Enabled);

            overlay.Clear();
            Assert.True(overlay.Enabled);
            overlay.Print(0, 0, 0x0f, $"FPS: {60:0.0}");
            overlay.Printf(0, 1, 0x4f, "Touch: {0}", 2);
            overlay.Image(0, 24, 2, 2, new RgbaByte[]
            {
                new RgbaByte(255, 0, 0, 255),
                new RgbaByte(0, 255, 0, 255),
                new RgbaByte(0, 0, 255, 255),
                new RgbaByte(255, 255, 255, 255)
            });

            Assert.True(overlay.Columns > 0);
            Assert.True(overlay.Rows > 0);

            GD.SwapBuffers();
        }

        [Fact]
        public void PaddingAndScaleChangeGrid()
        {
            DebugTextOverlay overlay = GD.DebugText;
            overlay.Clear();
            int columns = overlay.Columns;
            int rows = overlay.Rows;

            overlay.Scale = 2;
            Assert.True(overlay.Columns < columns);
            Assert.True(overlay.Rows < rows);

            int scaledColumns = overlay.Columns;
            overlay.Padding = new Vector2(100f, 80f);
            Assert.True(overlay.Columns < scaledColumns);
            Assert.True(overlay.Rows < rows);
        }

        [Fact]
        public void DisabledHidesWithoutClearing()
        {
            DebugTextOverlay overlay = GD.DebugText;
            overlay.Print(0, 0, 0x0f, "Hidden");
            Assert.True(overlay.Enabled);

            overlay.Enabled = false;
            GD.SwapBuffers();
            Assert.False(overlay.Enabled);

            overlay.Enabled = true;
            GD.SwapBuffers();
            Assert.True(overlay.Enabled);
        }
    }
#endif
}
