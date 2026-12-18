using System.Text;
using Veldrid.Slang;
using Xunit;

namespace Veldrid.Tests
{
    public class SlangTests
    {
        private const string Source = """
struct VSInput
{
    float2 Position : POSITION;
};

[shader("vertex")]
float4 VSMain(VSInput input) : SV_POSITION
{
    return float4(input.Position, 0, 1);
}

[shader("fragment")]
float4 PSMain() : SV_TARGET
{
    return float4(1, 0, 0, 1);
}
""";

        [Fact]
        public void CompileToSpirvReturnsSpirvHeader()
        {
            byte[] bytes = SlangCompilation.CompileToSpirv(Source, ShaderStages.Vertex, "VSMain");

            Assert.True(bytes.Length > 4);
            Assert.Equal(0x03, bytes[0]);
            Assert.Equal(0x02, bytes[1]);
            Assert.Equal(0x23, bytes[2]);
            Assert.Equal(0x07, bytes[3]);
        }

        [Fact]
        public void InvalidSourceThrowsSlangCompilationException()
        {
            Assert.Throws<SlangCompilationException>(
                () => SlangCompilation.CompileToSpirv("this is not slang", ShaderStages.Vertex, "VSMain"));
        }

        [Fact]
        public void CompileWithOptionsSupportsMacrosAndDebug()
        {
            string source = """
#ifndef TEST_VALUE
#error TEST_VALUE is missing
#endif
[shader("compute")]
[numthreads(1, 1, 1)]
void CSMain()
{
}
""";
            SlangCompileOptions options = new SlangCompileOptions
            {
                Macros = { ["TEST_VALUE"] = "1" },
                Debug = true,
                OptimizationLevel = 0,
                RowMajorMatrixLayout = true,
            };

            byte[] bytes = SlangCompilation.CompileToSpirv(source, ShaderStages.Compute, "CSMain", options);

            Assert.True(bytes.Length > 4);
            Assert.Equal(0x03, bytes[0]);
            Assert.Equal(0x02, bytes[1]);
        }

        [Fact]
        [Trait("Backend", "D3D11")]
        public void CreateFromSlangShadersOnD3D11()
        {
            using GraphicsDevice gd = TestUtils.CreateD3D11Device();
            Shader[] shaders = gd.ResourceFactory.CreateFromSlang(
                new ShaderDescription(ShaderStages.Vertex, Encoding.UTF8.GetBytes(Source), "VSMain"),
                new ShaderDescription(ShaderStages.Fragment, Encoding.UTF8.GetBytes(Source), "PSMain"));

            try
            {
                Assert.Equal(2, shaders.Length);
                Assert.NotNull(shaders[0]);
                Assert.NotNull(shaders[1]);
            }
            finally
            {
                shaders[0]?.Dispose();
                shaders[1]?.Dispose();
            }
        }
    }
}
