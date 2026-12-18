using System;
using System.Diagnostics;
using System.IO;
using Veldrid;
using Veldrid.Hosting;
using Veldrid.SDL3;
using Veldrid.Utilities;
using Veldrid.Windowing;

namespace Veldrid.Benchmarks
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            string backendName = args.Length > 0 ? args[0].ToLowerInvariant() : "d3d11";
            int iterations = args.Length > 1 && int.TryParse(args[1], out int parsed) ? parsed : 200;
            if (iterations <= 0)
            {
                Console.Error.WriteLine("Iterations must be positive.");
                return 1;
            }

            if (backendName == "sdl-snapshot")
            {
                RunSnapshotBenchmark(iterations);
                return 0;
            }

            if (backendName == "obj-mtl")
            {
                RunObjMtlBenchmark(iterations);
                return 0;
            }

            IWindow window = null;
            GraphicsDevice gd;
            try
            {
                switch (backendName)
                {
                    case "d3d11":
                        gd = GraphicsDevice.CreateD3D11(new GraphicsDeviceOptions(false));
                        break;
                    case "vulkan":
                        gd = GraphicsDevice.CreateVulkan(new GraphicsDeviceOptions(false));
                        break;
                    case "opengl":
                    case "opengles":
                        GraphicsBackend backend = backendName == "opengl" ? GraphicsBackend.OpenGL : GraphicsBackend.OpenGLES;
                        using (Sdl3WindowSystem windowSystem = new Sdl3WindowSystem())
                        {
                            window = windowSystem.CreateWindow(new WindowOptions
                            {
                                Width = 320,
                                Height = 240,
                                InitialState = WindowState.Hidden,
                                GraphicsBackend = backend
                            });
                        }
                        gd = GraphicsDeviceHost.Create(
                            window,
                            new GraphicsDeviceOptions(false, PixelFormat.R16_UNorm, false),
                            backend);
                        break;
                    default:
                        Console.Error.WriteLine($"Unknown backend '{backendName}'. Use d3d11, vulkan, opengl, or opengles.");
                        return 1;
                }
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }

            try
            {
                Run(gd, iterations);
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
                window?.Close();
            }
        }

        private static void Run(GraphicsDevice gd, int iterations)
        {
            Console.WriteLine($"Backend: {gd.BackendType}, iterations: {iterations}");

            byte[] data = new byte[4096];
            for (int i = 0; i < data.Length; i++)
            {
                data[i] = (byte)i;
            }

            DeviceBuffer buffer = gd.ResourceFactory.CreateBuffer(new BufferDescription(4096, BufferUsage.Staging));
            Texture colorTarget = gd.ResourceFactory.CreateTexture(
                TextureDescription.Texture2D(256, 256, 1, 1, PixelFormat.R32_G32_B32_A32_Float, TextureUsage.RenderTarget));
            Framebuffer fb = gd.ResourceFactory.CreateFramebuffer(new FramebufferDescription(null, colorTarget));
            CommandList cl = gd.ResourceFactory.CreateCommandList();

            try
            {
                int updateFrame = 0;
                Measure("UpdateBuffer", iterations, () =>
                {
                    gd.UpdateBuffer(buffer, 0, data.AsSpan());
                    if (++updateFrame % 16 == 0)
                    {
                        gd.WaitForIdle();
                    }
                });
                gd.WaitForIdle();
                Measure("MapRead", iterations, () =>
                {
                    MappedResourceView<byte> view = gd.Map<byte>(buffer, MapMode.Read);
                    _ = view[0];
                    gd.Unmap(buffer);
                });
                int emptyFrame = 0;
                Measure("SubmitEmpty", iterations, () =>
                {
                    cl.Begin();
                    cl.End();
                    gd.SubmitCommands(cl);
                    if (++emptyFrame % 16 == 0)
                    {
                        gd.WaitForIdle();
                    }
                });
                gd.WaitForIdle();

                int fbFrame = 0;
                Measure("SubmitFramebuffer", iterations, () =>
                {
                    cl.Begin();
                    cl.SetFramebuffer(fb);
                    cl.End();
                    gd.SubmitCommands(cl);
                    if (++fbFrame % 16 == 0)
                    {
                        gd.WaitForIdle();
                    }
                });
                gd.WaitForIdle();

                int submitFrame = 0;
                Measure("RecordSubmitClear", iterations, () =>
                {
                    cl.Begin();
                    cl.SetFramebuffer(fb);
                    cl.ClearColorTarget(0, RgbaFloat.CornflowerBlue);
                    cl.End();
                    gd.SubmitCommands(cl);
                    if (++submitFrame % 16 == 0)
                    {
                        gd.WaitForIdle();
                    }
                });
                gd.WaitForIdle();

                if (gd.MainSwapchain != null)
                {
                    Framebuffer mainFb = gd.MainSwapchain.Framebuffer;
                    Measure("SwapchainFrame", iterations, () =>
                    {
                        cl.Begin();
                        cl.SetFramebuffer(mainFb);
                        cl.ClearColorTarget(0, RgbaFloat.Black);
                        cl.End();
                        gd.SubmitCommands(cl);
                        gd.SwapBuffers();
                    });
                    gd.WaitForIdle();
                }
            }
            finally
            {
                cl.Dispose();
                fb.Dispose();
                colorTarget.Dispose();
                buffer.Dispose();
            }
        }

        private static void RunSnapshotBenchmark(int iterations)
        {
            WindowInputSnapshot source = new WindowInputSnapshot();
            for (int i = 0; i < 10; i++)
            {
                source.AddKeyEvent(new KeyEvent(Key.A, true, ModifierKeys.None));
                source.AddMouseEvent(new MouseEvent(MouseButton.Left, true));
                source.AddKeyChar('a');
            }

            WindowInputSnapshot destination = new WindowInputSnapshot();
            Console.WriteLine($"Backend: window snapshot copy, iterations: {iterations}");
            Measure("SnapshotCopyTo", iterations, () => source.CopyTo(destination));
        }

        private static void RunObjMtlBenchmark(int iterations)
        {
            string objPath = FindDemoAsset("sponza.obj");
            string mtlPath = FindDemoAsset("sponza.mtl");
            Console.WriteLine($"Backend: OBJ/MTL parse, iterations: {iterations}");
            using (FileStream stream = File.OpenRead(objPath))
            {
                ObjFile file = new ObjParser().Parse(stream);
                int faces = 0;
                foreach (ObjFile.MeshGroup group in file.MeshGroups)
                {
                    faces += group.Faces.Length;
                }

                Console.WriteLine(
                    $"ObjFile: {file.Positions.Length} positions, {file.Normals.Length} normals, {file.TexCoords.Length} texcoords, {file.MeshGroups.Length} groups, {faces} faces.");
            }

            Measure("ObjParse", iterations, () =>
            {
                using FileStream stream = File.OpenRead(objPath);
                _ = new ObjParser().Parse(stream);
            });
            Measure("MtlParse", iterations, () =>
            {
                using FileStream stream = File.OpenRead(mtlPath);
                _ = new MtlParser().Parse(stream);
            });
        }

        private static string FindDemoAsset(string fileName)
        {
            DirectoryInfo dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "src", "NeoDemo", "Assets", "Models", "SponzaAtrium", fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }

                dir = dir.Parent;
            }

            throw new FileNotFoundException($"Could not find demo asset '{fileName}'.");
        }

        private static void Measure(string name, int iterations, Action action)
        {
            int warmup = iterations < 20 ? 10 : 64;
            for (int i = 0; i < warmup; i++)
            {
                action();
            }

            GC.Collect();
            GC.WaitForPendingFinalizers();
            long allocatedBefore = GC.GetAllocatedBytesForCurrentThread();
            Stopwatch stopwatch = Stopwatch.StartNew();
            for (int i = 0; i < iterations; i++)
            {
                action();
            }
            stopwatch.Stop();
            long allocated = GC.GetAllocatedBytesForCurrentThread() - allocatedBefore;

            Console.WriteLine(
                $"{name}: {stopwatch.Elapsed.TotalMilliseconds / iterations:F3} ms/op, {allocated / (double)iterations:F1} B/op");
        }
    }
}
