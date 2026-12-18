using System.IO;
using System.Text;
using Veldrid.SPIRV;
using Xunit;

namespace Veldrid.Tests
{
    public class SpirvTests
    {
        [Fact]
        public void SpirvReflectionLoadsFromJson()
        {
            const string serializedJson =
@"{
  ""VertexElements"": [],
  ""ResourceLayouts"": [
    {
      ""Elements"": [
        {
          ""Name"": ""vdspv_0_0"",
          ""Kind"": ""TextureReadOnly"",
          ""Stages"": ""Fragment"",
          ""Options"": ""None""
        },
        {
          ""Name"": ""vdspv_0_1"",
          ""Kind"": ""Sampler"",
          ""Stages"": ""Fragment"",
          ""Options"": ""None""
        }
      ]
    },
    {
      ""Elements"": [
        {
          ""Name"": ""vdspv_1_0"",
          ""Kind"": ""UniformBuffer"",
          ""Stages"": ""Fragment"",
          ""Options"": ""None""
        }
      ]
    }
  ]
}";
            using MemoryStream stream = new MemoryStream(Encoding.UTF8.GetBytes(serializedJson));
            SpirvReflection reflection = SpirvReflection.LoadFromJson(stream);

            Assert.Empty(reflection.VertexElements);
            Assert.Equal(2, reflection.ResourceLayouts.Length);
            Assert.Equal(2, reflection.ResourceLayouts[0].Elements.Length);
            Assert.Single(reflection.ResourceLayouts[1].Elements);
            Assert.Equal("vdspv_0_0", reflection.ResourceLayouts[0].Elements[0].Name);
            Assert.Equal(ResourceKind.TextureReadOnly, reflection.ResourceLayouts[0].Elements[0].Kind);
        }

        [Fact]
        public void SpirvReflectionRejectsInvalidEnum()
        {
            byte[] bytes = Encoding.UTF8.GetBytes("{\"VertexElements\":[],\"ResourceLayouts\":[{\"Elements\":[{\"Kind\":\"Unknown\"}]}]}");
            using MemoryStream stream = new MemoryStream(bytes);

            Assert.Throws<SpirvCompilationException>(() => SpirvReflection.LoadFromJson(stream));
        }
    }
}
