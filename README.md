# Veldrid

Veldrid is a low-level graphics and compute library for .NET. It provides one API for Direct3D 11, Vulkan, OpenGL, and OpenGL ES across desktop and Android.

This fork targets .NET 10, uses Silk.NET for native bindings, and removes the Metal backend. On macOS, use Vulkan through MoltenVK.

## Backends

- Direct3D 11
- Vulkan
- OpenGL 3
- OpenGL ES 3

## About this fork

I wanted the Silk.NET migration without renaming the whole library. NeoVeldrid is the main reference for the binding and project layout. This fork keeps the `Veldrid` package and namespace names so existing code needs fewer changes.

The fork targets .NET 10, removes the Metal backend, and adds a headless AOT sample, allocation tests, benchmarks, `Veldrid.StbImage`, and Vulkan and OpenGL ES support on Android.

## Build

You need the .NET 10 SDK.

```powershell
dotnet build src\Veldrid.slnx -c Debug
```

## Test

Run the Direct3D 11 tests with:

```powershell
dotnet test src\Veldrid.Tests\Veldrid.Tests.csproj --filter "Backend=D3D11"
```

## Run the sample

```powershell
dotnet run --project src\NeoDemo\NeoDemo.csproj
```

## Windowing and hosting

`Veldrid.Windowing` defines `IWindow`, `IWindowSystem`, window options, events, and input snapshots without a window backend dependency. It covers touch and multi-touch input, pen input, text input methods, screen keyboard state, safe area, display scale, display orientation, and lifecycle events.

`Veldrid.SDL3` implements the window API with SDL3 and supports light, dark, or system themes. On Windows, `WindowTheme.Dark` sets the dark title bar.

`WindowOptions` includes fullscreen mode, orientation, immersive mode, and safe area handling. `Veldrid.SDL3.Android` provides managed `SDLActivity` support through `SDL3-CS.Android`. Extend `Sdl3AndroidActivity` in Android activities.

`Veldrid.Hosting` creates a window and graphics device for Direct3D 11, Vulkan, OpenGL, or OpenGL ES and works with any window backend.

```csharp
using Veldrid;
using Veldrid.Hosting;
using Veldrid.SDL3;
using Veldrid.Windowing;

using Sdl3WindowSystem windowSystem = new Sdl3WindowSystem();
using VeldridHost host = VeldridHost.Create(
    windowSystem,
    new WindowOptions
    {
        Title = "My App",
        Theme = WindowTheme.Dark
    },
    new GraphicsDeviceOptions(),
    GraphicsBackend.Direct3D11);

IWindow window = host.Window;
GraphicsDevice gd = host.GraphicsDevice;
```

`Veldrid.SDL2` and `Veldrid.StartupUtilities` are removed. Use `Veldrid.Windowing`, `Veldrid.SDL3`, and `Veldrid.Hosting` instead.

## Backend selection

By default all backends are compiled: `D3D11+Vulkan+OpenGL`. Set `VeldridBackends` to compile only what a build needs. `OpenGL` also enables OpenGL ES.

```powershell
dotnet build src\NeoDemo\NeoDemo.csproj -p:VeldridBackends=D3D11
dotnet build src\NeoDemo\NeoDemo.csproj -p:VeldridBackends=Vulkan+OpenGL
```

Custom backend builds use separate `bin` output and `bin\obj` paths, so they do not overwrite the default full build. Pass `-p:VeldridBackends=Vulkan+OpenGL` when you build the Android sample to omit Direct3D 11 and DXGI from the APK.

## Image loading

`Veldrid.StbImage` loads PNG, JPEG, BMP, TGA, PSD, GIF, and HDR images with StbImageSharp. It creates Veldrid 2D textures and cubemap textures. Path-based textures load on demand and release CPU mip data after upload, then reload from disk when a new device needs them. `StbImageTexture` and `DdsTexture` share `ITextureDataSource` and support `MaxTextureSize`. `DdsTexture` loads compressed DX10 DDS textures, including BC7 and BC1 through BC5, with their mip chains.

## Debug text overlay

Every `GraphicsDevice` has an internal debug text overlay. It works on Direct3D 11, Vulkan, OpenGL, and OpenGL ES. The first write auto-enables it. The overlay is drawn over the swapchain before `SwapBuffers` presents the frame.

```csharp
gd.DebugText.Scale = 2;
gd.DebugText.Padding = new Vector2(16, 24);
gd.DebugText.Clear();
gd.DebugText.Print(0, 0, 0x0f, $"FPS: {fps:0.0}");
gd.DebugText.Printf(0, 1, 0x4f, "Touch: {0}", touches);
gd.DebugText.Image(8, 32, width, height, pixels);
```

`Scale` resizes text and image quads. `Padding` adds output-pixel margins around the text grid and image origin. Padding X applies to left and right edges. Padding Y applies to top and bottom edges. Text coordinates use an 8x10 character grid, scaled by `Scale`. Attributes use VGA text colors: the upper nibble is the background and the lower nibble is the foreground. `0x0f` is white text on a transparent background. Background nibble `0` is transparent. `Enabled = false` hides the overlay without clearing it.

The embedded 8x8 font is derived from public-domain `font8x8_basic` by Daniel Hepper.

## Shader compilation

`Veldrid.SPIRV` cross-compiles SPIR-V bytecode to HLSL, GLSL, ESSL, and MSL with the SPIRV-Cross native library. It also compiles GLSL source to SPIR-V with shaderc. The project is in `src/Veldrid.SPIRV`.

`Veldrid.Slang` compiles Slang shader source with Slangc.NET and sends the SPIR-V code to `Veldrid.SPIRV` for Direct3D 11, OpenGL, and OpenGL ES.

Use `CreateFromSlang` for Slang shader source:

```csharp
using System.Text;
using Veldrid;
using Veldrid.Slang;

byte[] source = Encoding.UTF8.GetBytes(slangSource);
Shader[] shaders = factory.CreateFromSlang(
    new ShaderDescription(ShaderStages.Vertex, source, "VSMain"),
    new ShaderDescription(ShaderStages.Fragment, source, "PSMain"));
```

`SlangCompilation.CompileToSpirv` compiles one entry point directly. `SlangCompileOptions` sets include paths, macros, optimization, debug information, row-major matrix layout, and extra compiler arguments.

## Android sample

The Android sample uses `VeldridHost`, `Veldrid.SDL3`, and `Sdl3AndroidActivity`. It renders an animated procedural cube scene. Drag to orbit, pinch to zoom, and tap to change the color palette. Vulkan uses the SDL3 Android native window. OpenGL ES uses the SDL3 window and Veldrid's EGL path. The sample handles touch input, lifecycle events, and device recreation after resume.

It renders with Vulkan by default. Pass `--es backend opengl` in the activity launch intent to use OpenGL ES.

Install the .NET Android workload:

```powershell
dotnet workload install android
```

Build the APK with your JDK and Android SDK paths:

```powershell
dotnet build src\Veldrid.AndroidSample\Veldrid.AndroidSample.csproj -c Debug -p:VeldridBackends=Vulkan+OpenGL -p:EmbedAssembliesIntoApk=true -p:JavaSdkDirectory=<JDK> -p:AndroidSdkDirectory=<SDK>
```

Install the APK on a connected device:

```powershell
adb install --no-incremental bin\Debug\Veldrid.AndroidSample-Vulkan-OpenGL\net10.0-android\dev.veldrid.sample-Signed.apk
```

Start the sample with Vulkan:

```powershell
adb shell monkey -p dev.veldrid.sample -c android.intent.category.LAUNCHER 1
```

Use `am start` with `--es backend opengl` on the resolved activity component to select OpenGL ES.

## Documentation

The local documentation site starts at `docs/index.html`. The original API guide is at https://mellinoe.github.io/veldrid-docs/.

Veldrid uses the MIT license. See `LICENSE`.
