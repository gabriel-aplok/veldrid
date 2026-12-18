#version 450

layout(set = 0, binding = 0) uniform Scene
{
    mat4 ViewProjection;
    vec4 CameraPosition;
    vec4 LightDirection;
    vec4 FogColor;
};

layout(location = 0) in vec3 vNormal;
layout(location = 1) in vec4 vColor;
layout(location = 2) in vec3 vWorldPosition;

layout(location = 0) out vec4 OutputColor;

void main()
{
    vec3 normal = normalize(vNormal);
    vec3 viewDirection = normalize(CameraPosition.xyz - vWorldPosition);
    vec3 lightDirection = normalize(-LightDirection.xyz);
    float diffuse = max(dot(normal, lightDirection), 0.0);
    float hemisphere = 0.5 + 0.5 * normal.y;
    vec3 ambient = mix(vec3(0.09, 0.11, 0.18), vec3(0.28, 0.32, 0.42), hemisphere);
    vec3 halfVector = normalize(lightDirection + viewDirection);
    float specular = pow(max(dot(normal, halfVector), 0.0), 48.0) * 0.65;
    float rim = pow(1.0 - max(dot(normal, viewDirection), 0.0), 3.0) * 0.45;
    vec3 color = vColor.rgb * (ambient + diffuse * vec3(1.0, 0.94, 0.84) * 1.25);
    color += vec3(1.0, 0.96, 0.88) * specular;
    color += vec3(0.22, 0.50, 1.0) * rim;
    float fog = clamp((length(vWorldPosition - CameraPosition.xyz) - 8.0) / 16.0, 0.0, 1.0);
    color = mix(color, FogColor.rgb, fog * 0.55);
    OutputColor = vec4(color, 1.0);
}
