#version 450

layout(set = 0, binding = 0) uniform Scene
{
    mat4 ViewProjection;
    vec4 CameraPosition;
    vec4 LightDirection;
    vec4 FogColor;
};

layout(location = 0) in vec3 Position;
layout(location = 1) in vec3 Normal;
layout(location = 2) in vec4 Color;

layout(location = 0) out vec3 vNormal;
layout(location = 1) out vec4 vColor;
layout(location = 2) out vec3 vWorldPosition;

void main()
{
    vNormal = Normal;
    vColor = Color;
    vWorldPosition = Position;
    gl_Position = ViewProjection * vec4(Position, 1.0);
}
