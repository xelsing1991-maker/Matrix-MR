float4x4 _DepthToWorld[2], _WorldToDepth[2];
TEXTURE2D_ARRAY_FLOAT(_EnvironmentDepthTexture);
SAMPLER(sampler_EnvironmentDepthTexture);
float4 _EnvironmentDepthTexture_TexelSize;

float DepthAt(float2 uv, uint eye)
{
    return SAMPLE_TEXTURE2D_ARRAY_LOD(_EnvironmentDepthTexture, sampler_EnvironmentDepthTexture, uv, eye, 0).r;
}

float3 Reconstruct(float2 uv, float raw, uint eye)
{
    float4 world = mul(_DepthToWorld[eye], float4(uv * 2 - 1, raw * 2 - 1, 1));
    return world.xyz / max(.0001, world.w);
}

bool ProjectSurface(float3 origin, float3 direction, uint eye, out float3 position, out float3 normal, out half edge)
{
    normal = float3(0,0,1);
    position = origin + direction * 3;
    edge = 0;
    float distanceAlongRay = 3;
    float2 uv = 0;
    float raw = 1;
    [unroll] for (int iteration = 0; iteration < 2; iteration++)
    {
        float4 clip = mul(_WorldToDepth[eye], float4(origin + direction * distanceAlongRay, 1));
        uv = clip.xy / max(.001, clip.w) * .5 + .5;
        if (min(uv.x, uv.y) < .01 || max(uv.x, uv.y) > .99 || clip.w <= 0) return false;
        raw = DepthAt(uv, eye);
        if (raw <= .001 || raw >= .99995) return false;
        position = Reconstruct(uv, raw, eye);
        distanceAlongRay = dot(position - origin, direction);
        if (distanceAlongRay < .2 || distanceAlongRay > 16) return false;
    }

    // Use real depth neighbours: adjacent screen pixels often sample the same texel.
    float2 delta = max(_EnvironmentDepthTexture_TexelSize.xy, .0035);
    float2 u = uv + float2(delta.x, 0);
    float2 v = uv + float2(0, delta.y);
    float right = DepthAt(u, eye);
    float up = DepthAt(v, eye);
    float3 dx = Reconstruct(u, right, eye) - position;
    float3 dy = Reconstruct(v, up, eye) - position;
    float jump = max(abs(dot(dx, direction)), abs(dot(dy, direction)));
    edge = smoothstep(.025, .09, jump / max(.65, distanceAlongRay));
    float3 n = abs(cross(dx, dy));
    normal = n * rsqrt(max(dot(n, n), 1e-14));
    position = origin + direction * distanceAlongRay;
    return true;
}

// Exit from inside a world-locked box. The two eyes share the same bounds.
float3 RoomHit(float3 origin, float3 ray, float3 bounds, out float3 normal)
{
    float3 side = step(0, ray) * 2 - 1;
    float3 d = (bounds - origin * side) / max(abs(ray), .00001);
    float t = min(d.x, min(d.y, d.z));
    normal = step(d, t);
    return origin + ray * max(t, .01);
}

float2 SurfaceUV(float3 p, float3 normal)
{
    if (normal.y > .7) return p.xz;
    return float2(normal.x > normal.z ? p.z : p.x, p.y);
}
