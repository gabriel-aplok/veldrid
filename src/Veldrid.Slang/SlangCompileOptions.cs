using System;
using System.Collections.Generic;

namespace Veldrid.Slang;

public sealed class SlangCompileOptions
{
    public static SlangCompileOptions Default { get; } = new SlangCompileOptions();

    public string[] IncludePaths { get; set; } = Array.Empty<string>();
    public Dictionary<string, string> Macros { get; set; } = new Dictionary<string, string>();
    public bool RowMajorMatrixLayout { get; set; }
    public bool Debug { get; set; }
    public int OptimizationLevel { get; set; } = 3;
    public string[] ExtraArguments { get; set; } = Array.Empty<string>();

    internal SlangCompileOptions Clone()
    {
        return new SlangCompileOptions
        {
            IncludePaths = (string[])IncludePaths.Clone(),
            Macros = new Dictionary<string, string>(Macros),
            RowMajorMatrixLayout = RowMajorMatrixLayout,
            Debug = Debug,
            OptimizationLevel = OptimizationLevel,
            ExtraArguments = (string[])ExtraArguments.Clone(),
        };
    }
}
