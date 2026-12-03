float4x4 _DepthToWorld[2], _WorldToDepth[2];
TEXTURE2D_ARRAY_FLOAT(_EnvironmentDepthTexture);
SAMPLER(sampler_EnvironmentDepthTexture);
float4 _EnvironmentDepthTexture_TexelSize;

float DepthAt(float2 uv, uint eye)
{
    return SAMPLE_TEXTURE2D_ARRAY(_EnvironmentDepthTexture, sampler_EnvironmentDepthTexture, uv, eye).r;
}

bool ProjectSurface(float3 origin, float3 direction, uint eye, out float3 surfacePosition, out float depthEdge)
{
    surfacePosition = origin + direction * 3;
    depthEdge = 0;
    float z = 3;
    float2 uv = 0;
    float raw = 1;
    [unroll] for (int iteration = 0; iteration < 2; iteration++)
    {
        float4 clip = mul(_WorldToDepth[eye], float4(origin + direction * z, 1));
        uv = clip.xy / max(.001, clip.w) * .5 + .5;
        if (min(uv.x, uv.y) < .005 || max(uv.x, uv.y) > .995 || clip.w <= 0) return false;
        raw = DepthAt(uv, eye);
        if (raw <= .001 || raw >= .99995) return false;
        float4 world = mul(_DepthToWorld[eye], float4(uv * 2 - 1, raw * 2 - 1, 1));
        if (abs(world.w) < .001) return false;
        surfacePosition = world.xyz / world.w;
        z = dot(surfacePosition - origin, direction);
        if (z < .2 || z > 16) return false;
    }
    float2 texel = max(_EnvironmentDepthTexture_TexelSize.xy, .002);
    float right = DepthAt(uv + float2(texel.x, 0), eye);
    float up = DepthAt(uv + float2(0, texel.y), eye);
    depthEdge = saturate(max(abs(raw - right), abs(raw - up)) * 65);
    return true;
}

