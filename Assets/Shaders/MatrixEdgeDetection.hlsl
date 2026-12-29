TEXTURE2D(_LeftRgb); SAMPLER(sampler_LeftRgb);
TEXTURE2D(_RightRgb); SAMPLER(sampler_RightRgb);
float4x4 _LeftView, _RightView;
float4 _LeftLens, _RightLens, _LeftPixel, _RightPixel;

half Luma(float2 uv, uint eye)
{
    half3 rgb = eye == 0 ? SAMPLE_TEXTURE2D(_LeftRgb, sampler_LeftRgb, uv).rgb :
        SAMPLE_TEXTURE2D(_RightRgb, sampler_RightRgb, uv).rgb;
    return dot(rgb, half3(.2126, .7152, .0722));
}

half3 RgbEdges(float3 surfacePosition, uint eye, float thickness, float threshold, float quality)
{
    float3 p = eye == 0 ? mul(_LeftView, float4(surfacePosition, 1)).xyz : mul(_RightView, float4(surfacePosition, 1)).xyz;
    float4 lens = eye == 0 ? _LeftLens : _RightLens;
    float2 uv = p.xy / max(.01, p.z) * lens.xy + lens.zw;
    float valid = smoothstep(.005, .07, min(min(uv.x, uv.y), 1 - max(uv.x, uv.y))) * step(.01, p.z);
    float2 d = (eye == 0 ? _LeftPixel.xy : _RightPixel.xy) * lerp(.65, 2.8, thickness);
    half a = Luma(uv - float2(d.x, 0), eye);
    half b = Luma(uv + float2(d.x, 0), eye);
    half c = Luma(uv - float2(0, d.y), eye);
    half e = Luma(uv + float2(0, d.y), eye);
    half2 gradient = half2(b - a, e - c);
    if (quality > .66)
    {
        half nw = Luma(uv + float2(-d.x, d.y), eye);
        half ne = Luma(uv + d, eye);
        half sw = Luma(uv - d, eye);
        half se = Luma(uv + float2(d.x, -d.y), eye);
        gradient = (gradient * 2 + half2(ne + se - nw - sw, ne + nw - se - sw)) * .25;
    }
    half brightness = sqrt(saturate((a + b + c + e) * .25));
    half contrast = length(gradient) / (.38 + brightness);
    half edge = smoothstep(lerp(.19, .016, threshold), lerp(.42, .12, threshold), contrast);
    return half3(edge * valid, brightness * valid, valid);
}

