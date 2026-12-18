@echo off
@setlocal

dotnet restore src\Veldrid.slnx

set UseStableVersions=true

dotnet pack -c Release src\Veldrid\Veldrid.csproj
dotnet pack -c Release src\Veldrid.SPIRV\Veldrid.SPIRV.csproj
dotnet pack -c Release src\Veldrid.Slang\Veldrid.Slang.csproj
dotnet pack -c Release src\Veldrid.Utilities\Veldrid.Utilities.csproj
dotnet pack -c Release src\Veldrid.ImGui\Veldrid.ImGui.csproj
dotnet pack -c Release src\Veldrid.StbImage\Veldrid.StbImage.csproj
dotnet pack -c Release src\Veldrid.Windowing\Veldrid.Windowing.csproj
dotnet pack -c Release src\Veldrid.Hosting\Veldrid.Hosting.csproj
dotnet pack -c Release src\Veldrid.SDL3\Veldrid.SDL3.csproj
dotnet pack -c Release src\Veldrid.SDL3.Android\Veldrid.SDL3.Android.csproj
dotnet pack -c Release src\Veldrid.VirtualReality\Veldrid.VirtualReality.csproj
dotnet pack -c Release src\Veldrid.RenderDoc\Veldrid.RenderDoc.csproj
