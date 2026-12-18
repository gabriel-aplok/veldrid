#version 330 core

uniform sampler2D SourceTexture;

in vec2 texCoord;
in vec4 color;

out vec4 outputColor;

void main()
{
    outputColor = color * texture(SourceTexture, texCoord);
}
