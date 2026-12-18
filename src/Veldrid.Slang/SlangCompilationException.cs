using System;

namespace Veldrid.Slang;

public class SlangCompilationException : VeldridException
{
    public SlangCompilationException(string message) : base(message)
    {
    }

    public SlangCompilationException(string message, Exception innerException) : base(message, innerException)
    {
    }
}
