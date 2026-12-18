#version 300 es
precision highp float;

layout(std140) uniform Scene
{
    mat4 ViewProjection;
    vec4 CameraPosition;
    vec4 LightDirection;
    vec4 FogColor;
};

in vec3 Position;
in vec3 Normal;
in vec4 Color;

out vec3 vNormal;
out vec4 vColor;
out vec3 vWorldPosition;

void main()
{
    vNormal = Normal;
    vColor = Color;
    vWorldPosition = Position;
    vec4 clipPosition = ViewProjection * vec4(Position, 1.0);
    clipPosition.z = clipPosition.z * 2.0 - clipPosition.w;
    gl_Position = clipPosition;
}
