TEXTURE2D(_GlyphAtlas); SAMPLER(sampler_GlyphAtlas);

float Hash(float2 p)
{
    float3 v = frac(float3(p.x, p.y, p.x) * .1031);
    v += dot(v, v.yzx + 33.33);
    return frac((v.x + v.y) * v.z);
}

half Rain(float2 coordinate, float phase, float density, float trail, float glitch)
{
    float2 cell = floor(coordinate);
    float2 local = frac(coordinate);
    float column = Hash(float2(cell.x, 7.23));
    float position = frac((cell.y + phase * lerp(.7, 2.8, column)) / lerp(9, 24, column) + column);
    float tail = pow(saturate(1 - position / lerp(.13, .87, trail)), 1.5);
    float frame = floor(phase * lerp(.65, 1.8, column) + column * 15);
    float glyph = floor(Hash(cell + float2(frame * .19, frame + glitch)) * 96);
    float2 atlas = (float2(fmod(glyph, 16), floor(glyph / 16)) + local) / float2(16, 6);
    half ink = SAMPLE_TEXTURE2D(_GlyphAtlas, sampler_GlyphAtlas, atlas).r;
    return ink * tail * step(column, density) * lerp(.35, 1, column) * (position < .05 ? 1.65 : 1);
}
