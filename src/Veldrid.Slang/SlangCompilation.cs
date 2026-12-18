using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Slangc.NET;

namespace Veldrid.Slang;

public static class SlangCompilation
{
    private static readonly object s_nativeLock = new object();
    private static bool s_nativeInitialized;

    public static byte[] CompileToSpirv(
        string source,
        ShaderStages stage,
        string entryPoint,
        SlangCompileOptions options = null)
    {
        return Compile(source, "spirv", stage, entryPoint, options);
    }

    public static byte[] CompileFileToSpirv(
        string sourcePath,
        ShaderStages stage,
        string entryPoint,
        SlangCompileOptions options = null)
    {
        return CompileFile(sourcePath, "spirv", stage, entryPoint, options);
    }

    public static byte[] Compile(
        string source,
        string target,
        ShaderStages stage,
        string entryPoint,
        SlangCompileOptions options = null)
    {
        EnsureNativeLibraries();
        string[] args = BuildArguments(null, target, stage, entryPoint, options);
        try
        {
            return SlangCompiler.Compile(source, args);
        }
        catch (Exception ex)
        {
            throw new SlangCompilationException(
                $"Failed to compile Slang shader for stage {stage}, entry point '{entryPoint}', target '{target}': {ex.Message}",
                ex);
        }
    }

    public static byte[] CompileFile(
        string sourcePath,
        string target,
        ShaderStages stage,
        string entryPoint,
        SlangCompileOptions options = null)
    {
        if (string.IsNullOrEmpty(sourcePath))
        {
            throw new ArgumentException("A Slang source path is required.", nameof(sourcePath));
        }

        EnsureNativeLibraries();
        string[] args = BuildArguments(sourcePath, target, stage, entryPoint, options);
        try
        {
            return SlangCompiler.Compile(args);
        }
        catch (Exception ex)
        {
            throw new SlangCompilationException(
                $"Failed to compile Slang shader '{sourcePath}' for stage {stage}, entry point '{entryPoint}', target '{target}': {ex.Message}",
                ex);
        }
    }

    private static string[] BuildArguments(
        string sourcePath,
        string target,
        ShaderStages stage,
        string entryPoint,
        SlangCompileOptions options)
    {
        if (string.IsNullOrEmpty(target))
        {
            throw new ArgumentException("A Slang target is required.", nameof(target));
        }
        if (string.IsNullOrEmpty(entryPoint))
        {
            throw new ArgumentException("A shader entry point is required.", nameof(entryPoint));
        }

        options ??= SlangCompileOptions.Default;
        List<string> args = new List<string>();
        if (!string.IsNullOrEmpty(sourcePath))
        {
            args.Add(sourcePath);
        }

        args.Add("-entry");
        args.Add(entryPoint);
        args.Add("-stage");
        args.Add(GetStageName(stage));
        args.Add("-target");
        args.Add(target);
        args.Add("-O" + Math.Clamp(options.OptimizationLevel, 0, 3).ToString());

        if (options.Debug)
        {
            args.Add("-g");
        }
        if (options.RowMajorMatrixLayout)
        {
            args.Add("-matrix-layout-row-major");
        }

        if (options.IncludePaths != null)
        {
            foreach (string includePath in options.IncludePaths)
            {
                if (!string.IsNullOrEmpty(includePath))
                {
                    args.Add("-I");
                    args.Add(includePath);
                }
            }
        }

        if (options.Macros != null)
        {
            foreach (KeyValuePair<string, string> macro in options.Macros)
            {
                args.Add("-D");
                args.Add(string.IsNullOrEmpty(macro.Value) ? macro.Key : macro.Key + "=" + macro.Value);
            }
        }

        if (options.ExtraArguments != null)
        {
            args.AddRange(options.ExtraArguments.Where(a => !string.IsNullOrEmpty(a)));
        }

        return args.ToArray();
    }

    private static string GetStageName(ShaderStages stage)
    {
        switch (stage)
        {
            case ShaderStages.Vertex:
                return "vertex";
            case ShaderStages.Geometry:
                return "geometry";
            case ShaderStages.TessellationControl:
                return "hull";
            case ShaderStages.TessellationEvaluation:
                return "domain";
            case ShaderStages.Fragment:
                return "fragment";
            case ShaderStages.Compute:
                return "compute";
            default:
                throw new SlangCompilationException($"Unsupported Slang shader stage: {stage}");
        }
    }

    private static void EnsureNativeLibraries()
    {
        if (s_nativeInitialized)
        {
            return;
        }

        lock (s_nativeLock)
        {
            if (s_nativeInitialized)
            {
                return;
            }

            string rid = GetRuntimeIdentifier();
            string pattern;
            if (OperatingSystem.IsWindows())
            {
                pattern = "slang-glslang*.dll";
            }
            else if (OperatingSystem.IsMacOS())
            {
                pattern = "libslang-glslang*.dylib";
            }
            else
            {
                pattern = "libslang-glslang*.so";
            }

            string nativeDirectory = Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native");
            string[] searchDirectories = { nativeDirectory, AppContext.BaseDirectory };
            foreach (string directory in searchDirectories)
            {
                if (!Directory.Exists(directory))
                {
                    continue;
                }

                string companion = Directory.EnumerateFiles(directory, pattern).FirstOrDefault();
                if (companion != null)
                {
                    NativeLibrary.Load(companion);
                    break;
                }
            }

            s_nativeInitialized = true;
        }
    }

    private static string GetRuntimeIdentifier()
    {
        bool arm64 = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
        if (OperatingSystem.IsWindows())
        {
            return arm64 ? "win-arm64" : "win-x64";
        }
        if (OperatingSystem.IsMacOS())
        {
            return arm64 ? "osx-arm64" : "osx-x64";
        }
        return arm64 ? "linux-arm64" : "linux-x64";
    }
}
