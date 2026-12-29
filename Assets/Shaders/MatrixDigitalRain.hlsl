TEXTURE2D(_GlyphAtlas); SAMPLER(sampler_GlyphAtlas);

float Hash(float2 p)
{
    float3 v = frac(float3(p.x, p.y, p.x) * .1031);
    v += dot(v, v.yzx + 33.33);
    return frac((v.x + v.y) * v.z);
}

// x = green emittance, y = white-hot leading strokes. Derivatives must be
// taken before hashing the atlas cell, or unrelated symbols bleed together.
half2 Rain(float2 uv, float seed, float density, half bed)
{
    float phase = _Style.w;
    float glitch = (_Flags.x > 4.5 ? _Style.z : 0) + _Pulse.y * .28;
    if (glitch > .001)
    {
        float strip = Hash(float2(floor(uv.y * .38), floor(phase * 2.4)));
        uv.x += glitch * smoothstep(.72, 1, strip) * (strip - .84) * 9;
    }
    float footprint = max(fwidth(uv.x), fwidth(uv.y));
    float2 cell = floor(uv);
    float2 local = frac(uv);
    float column = Hash(float2(cell.x, seed));
    float tempo = Hash(float2(cell.x + 19.3, seed + 3.8));
    float period = lerp(14, 33, tempo);
    float offset = (cell.y + phase * lerp(.75, 2.5, tempo)) / period + column;
    float behind = frac(offset) * period;
    half trail = saturate(1 - behind / (period * lerp(.16, .94, _Rain.w)));
    trail *= trail;
    half head = 1 - smoothstep(.35, 1.65, behind);
    half visible = smoothstep(0, .035, density - column + .02) * saturate(density * 20);
    float frame = floor(phase * (.23 + .28 * tempo) + column * 7 + cell.y * .073);
    float rune = Hash(cell + float2(frame * .37 + seed, frame));
    float index = floor(rune * 96);
    float2 atlas = (float2(fmod(index, 16), floor(index / 16)) + local * .94 + .03) / float2(16, 6);
    float lod = clamp(log2(max(.01, footprint * 28)), 0, 3.35);
    half ink = SAMPLE_TEXTURE2D_LOD(_GlyphAtlas, sampler_GlyphAtlas, atlas, lod).r;
    half halo = 0;
    [branch] if (_Flags.w > .66 && _Style.x > .01)
        halo = SAMPLE_TEXTURE2D_LOD(_GlyphAtlas, sampler_GlyphAtlas, atlas, min(lod + 1.65, 3.45)).r;
    half detail = 1 - smoothstep(.25, .92, footprint);
    half core = (ink + halo * _Style.x * .58) * detail;
    half intensity = visible * lerp(.64, 1, frac(rune * 17));
    half energy = core * (bed + trail * .82 + head * .56);
    // Faint soft streak down the middle of bright columns; survives minification.
    half ribbon = saturate(1 - abs(local.x - .5) * 1.9);
    energy += _Style.x * (trail * .06 + head * .13) * lerp(.4, ribbon, detail);
    return half2(energy, ink * detail * head) * intensity;
}
