using System;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Veldrid.SPIRV
{
    internal static unsafe partial class VeldridSpirvNative
    {
        private const string LibName = "libveldrid-spirv";

        static VeldridSpirvNative()
        {
            NativeLibrary.SetDllImportResolver(typeof(VeldridSpirvNative).Assembly, Resolve);
        }

        [LibraryImport(LibName)]
        [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
        public static partial CompilationResult* CrossCompile(CrossCompileInfo* info);

        [LibraryImport(LibName)]
        [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
        public static partial CompilationResult* CompileGlslToSpirv(GlslCompileInfo* info);

        [LibraryImport(LibName)]
        [UnmanagedCallConv(CallConvs = new[] { typeof(CallConvCdecl) })]
        public static partial void FreeResult(CompilationResult* result);

        private static nint Resolve(string libraryName, Assembly assembly, DllImportSearchPath? searchPath)
        {
            if (!string.Equals(libraryName, LibName, StringComparison.Ordinal))
            {
                return 0;
            }

            string fileName = GetLibraryFileName();
            string rid = GetRuntimeIdentifier();
            string[] candidates =
            {
                Path.Combine(AppContext.BaseDirectory, "runtimes", rid, "native", fileName),
                Path.Combine(AppContext.BaseDirectory, fileName),
            };

            foreach (string candidate in candidates)
            {
                if (File.Exists(candidate) && NativeLibrary.TryLoad(candidate, out nint handle))
                {
                    return handle;
                }
            }

            return 0;
        }

        private static string GetRuntimeIdentifier()
        {
            bool arm64 = RuntimeInformation.ProcessArchitecture == Architecture.Arm64;
            if (OperatingSystem.IsWindows())
            {
                if (RuntimeInformation.ProcessArchitecture == Architecture.X86)
                {
                    return "win-x86";
                }
                return arm64 ? "win-arm64" : "win-x64";
            }
            if (OperatingSystem.IsMacOS())
            {
                return arm64 ? "osx-arm64" : "osx-x64";
            }
            return arm64 ? "linux-arm64" : "linux-x64";
        }

        private static string GetLibraryFileName()
        {
            if (OperatingSystem.IsWindows())
            {
                return "libveldrid-spirv.dll";
            }
            if (OperatingSystem.IsMacOS())
            {
                return "libveldrid-spirv.dylib";
            }
            return "libveldrid-spirv.so";
        }
    }
}
