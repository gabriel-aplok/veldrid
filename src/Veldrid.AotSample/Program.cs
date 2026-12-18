using System;
using Veldrid;

namespace Veldrid.AotSample
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string backendName = args.Length > 0 ? args[0].ToLowerInvariant() : "d3d11";
            GraphicsDeviceOptions options = new GraphicsDeviceOptions(false);
            GraphicsDevice gd = backendName switch
            {
                "d3d11" => GraphicsDevice.CreateD3D11(options),
                "vulkan" => GraphicsDevice.CreateVulkan(options),
                _ => throw new ArgumentException($"Unknown backend '{backendName}'. Use d3d11 or vulkan."),
            };

            try
            {
                GraphicsBackend backend = gd.BackendType;
                DeviceBuffer buffer = gd.ResourceFactory.CreateBuffer(
                    new BufferDescription(256, BufferUsage.Staging));
                try
                {
                    byte[] expected = new byte[256];
                    for (int i = 0; i < expected.Length; i++)
                    {
                        expected[i] = (byte)i;
                    }

                    gd.UpdateBuffer(buffer, 0, expected);

                    MappedResourceView<byte> view = gd.Map<byte>(buffer, MapMode.Read);
                    for (int i = 0; i < expected.Length; i++)
                    {
                        if (view[i] != expected[i])
                        {
                            throw new InvalidOperationException(
                                $"Buffer data mismatch at index {i}: expected {expected[i]}, got {view[i]}.");
                        }
                    }
                    gd.Unmap(buffer);
                }
                finally
                {
                    buffer.Dispose();
                }

                gd.WaitForIdle();
                Console.WriteLine($"Headless AOT sample passed on {backend}.");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
            finally
            {
                gd.Dispose();
            }
        }
    }
}
