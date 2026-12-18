using System;
using System.Text;
using Veldrid.SPIRV;

namespace Veldrid.Slang;

public static class ResourceFactoryExtensions
{
    public static Shader[] CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription vertexShaderDescription,
        ShaderDescription fragmentShaderDescription)
    {
        return CreateFromSlang(
            factory,
            vertexShaderDescription,
            fragmentShaderDescription,
            new CrossCompileOptions(),
            SlangCompileOptions.Default);
    }

    public static Shader[] CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription vertexShaderDescription,
        ShaderDescription fragmentShaderDescription,
        CrossCompileOptions options)
    {
        return CreateFromSlang(
            factory,
            vertexShaderDescription,
            fragmentShaderDescription,
            options,
            SlangCompileOptions.Default);
    }

    public static Shader[] CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription vertexShaderDescription,
        ShaderDescription fragmentShaderDescription,
        CrossCompileOptions options,
        SlangCompileOptions slangOptions)
    {
        bool preserveEntryPoint = factory.BackendType == GraphicsBackend.Vulkan;
        ShaderDescription vertex = CompileShader(vertexShaderDescription, slangOptions, preserveEntryPoint);
        ShaderDescription fragment = CompileShader(fragmentShaderDescription, slangOptions, preserveEntryPoint);
        return factory.CreateFromSpirv(vertex, fragment, options);
    }

    public static Shader CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription computeShaderDescription)
    {
        return CreateFromSlang(
            factory,
            computeShaderDescription,
            new CrossCompileOptions(),
            SlangCompileOptions.Default);
    }

    public static Shader CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription computeShaderDescription,
        CrossCompileOptions options)
    {
        return CreateFromSlang(
            factory,
            computeShaderDescription,
            options,
            SlangCompileOptions.Default);
    }

    public static Shader CreateFromSlang(
        this ResourceFactory factory,
        ShaderDescription computeShaderDescription,
        CrossCompileOptions options,
        SlangCompileOptions slangOptions)
    {
        bool preserveEntryPoint = factory.BackendType == GraphicsBackend.Vulkan;
        ShaderDescription compute = CompileShader(computeShaderDescription, slangOptions, preserveEntryPoint);
        return factory.CreateFromSpirv(compute, options);
    }

    private static ShaderDescription CompileShader(
        ShaderDescription description,
        SlangCompileOptions slangOptions,
        bool preserveEntryPoint)
    {
        string entryPoint = preserveEntryPoint ? description.EntryPoint : "main";
        if (HasSpirvHeader(description.ShaderBytes))
        {
            return preserveEntryPoint
                ? description
                : new ShaderDescription(description.Stage, description.ShaderBytes, entryPoint, description.Debug);
        }

        SlangCompileOptions effectiveOptions = slangOptions ?? SlangCompileOptions.Default;
        if (description.Debug && !effectiveOptions.Debug)
        {
            effectiveOptions = effectiveOptions.Clone();
            effectiveOptions.Debug = true;
        }

        string source = Encoding.UTF8.GetString(description.ShaderBytes);
        byte[] spirv = SlangCompilation.CompileToSpirv(
            source,
            description.Stage,
            description.EntryPoint,
            effectiveOptions);
        return new ShaderDescription(description.Stage, spirv, entryPoint, description.Debug);
    }

    private static bool HasSpirvHeader(byte[] bytes)
    {
        return bytes != null
            && bytes.Length >= 4
            && bytes[0] == 0x03
            && bytes[1] == 0x02
            && bytes[2] == 0x23
            && bytes[3] == 0x07;
    }
}
