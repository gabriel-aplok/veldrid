#version 450

layout(set = 0, binding = 0) uniform texture2D SourceTexture;
layout(set = 0, binding = 1) uniform sampler SourceSampler;

layout(location = 0) in vec2 fsin_TexCoord;
layout(location = 1) in vec4 fsin_Color;

layout(location = 0) out vec4 OutputColor;

void main()
{
    OutputColor = fsin_Color * texture(sampler2D(SourceTexture, SourceSampler), fsin_TexCoord);
}
