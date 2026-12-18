using System.Runtime.InteropServices;

namespace Veldrid.SPIRV
{
    internal static class Util
    {
        internal static unsafe string GetString(byte* data, uint length)
        {
            if (data == null)
            {
                return null;
            }

            return Marshal.PtrToStringUTF8((nint)data, (int)length);
        }

        internal static bool HasSpirvHeader(byte[] bytes)
        {
            return bytes != null
                && bytes.Length > 4
                && bytes[0] == 0x03
                && bytes[1] == 0x02
                && bytes[2] == 0x23
                && bytes[3] == 0x07;
        }
    }
}
