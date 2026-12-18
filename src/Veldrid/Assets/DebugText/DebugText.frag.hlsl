struct PS_INPUT
{
    float4 Position : SV_POSITION;
    float2 TexCoord : TEXCOORD0;
    float4 Color : COLOR0;
};

Texture2D SourceTexture : register(t0);
sampler SourceSampler : register(s0);

float4 FS(PS_INPUT input) : SV_Target
{
    return input.Color * SourceTexture.Sample(SourceSampler, input.TexCoord);
}
