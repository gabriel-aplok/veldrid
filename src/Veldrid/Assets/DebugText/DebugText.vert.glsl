#version 330 core

in vec2 Position;
in vec2 TexCoord;
in vec4 Color;

out vec2 texCoord;
out vec4 color;

void main()
{
    gl_Position = vec4(Position, 0.0, 1.0);
    texCoord = TexCoord;
    color = Color;
}
