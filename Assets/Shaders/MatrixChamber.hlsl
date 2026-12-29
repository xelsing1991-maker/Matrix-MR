// The gallery, floor reflections and floating veil all use the same eye ray.
// No camera textures or device depth are needed for this path.
half GridLine(float2 p, float width)
{
    float2 d = abs(frac(p + .5) - .5);
    float2 aa = max(fwidth(p), .0005);
    float2 lineMask = (1 - smoothstep(width, width + aa, d)) * saturate(1 - aa * 2);
    return max(lineMask.x, lineMask.y);
}

half2 Chamber(float3 origin, float3 direction, float scale, out half architecture, out float distanceToWall)
{
    float3 bounds = float3(5, 3.2, 8);
    float3 normal;
    float3 p = RoomHit(origin, direction, bounds, normal);
    distanceToWall = length(p - origin);
    float2 uv = SurfaceUV(p, normal);
    float2 panel = uv * float2(.625, .3125);
    float spine = abs(frac(panel.x + .5) - .5);
    half rib = 1 - smoothstep(.015, .068, spine);
    half grid = GridLine(panel, .0028);
    float glow = _Style.x;
    float2 glyphUV = uv * scale;
    float seed = normal.x > .5 ? 43.8 : 13.7;

    // Mirror the walls across the floor; upper panels carry finer code.
    if (normal.y > .5)
    {
        float2 wallDist = (bounds.xz - origin.xz * sign(direction.xz)) / max(abs(direction.xz), .0001);
        float t = min(wallDist.x, wallDist.y);
        float3 mirror = origin + direction * t;
        mirror.y = -2 * bounds.y - mirror.y;
        bool side = wallDist.x < wallDist.y;
        float2 reflected = float2(side ? mirror.z : mirror.x, mirror.y);
        float2 ripple = float2(.12 * sin(p.z * 57 + _Style.w), 0);
        glyphUV = p.y < 0 ? reflected * scale + ripple : uv * scale * 1.24;
        seed = p.y < 0 ? (side ? 43.8 : 13.7) : 26.1;
    }

    half2 farCode = Rain(glyphUV, seed, _Rain.z, .16);
    half2 veil = 0;
    half frame = 0;
    [branch] if (_Flags.w > .32)
    {
        float3 nearNormal;
        float3 nearPoint = RoomHit(origin, direction, float3(2.35, 3.2, 3.85), nearNormal);
        float2 sheet = SurfaceUV(nearPoint, nearNormal);
        float edge = abs(frac(sheet.x * .58 + .5) - .5);
        half fade = (1 - nearNormal.y) * smoothstep(0, .48, nearPoint.y + bounds.y)
                    * smoothstep(.42, 1.15, length(nearPoint - origin));
        half slats = 1 - smoothstep(.10, .31, edge);
        veil = Rain(sheet * scale * .73, 72.62, _Rain.z * .79, .035)
                * fade * lerp(.32, 1, slats);
        frame = fade * (1 - smoothstep(.002, .012, edge)) * .26;
    }
    half stripes = grid * .28 + rib * (.026 + .05 * glow);
    if (normal.y > .5)
    {
        float2 floorUV = p.xz * 1.25;
        half seams = GridLine(floorUV, .003);
        float rail = abs(abs(p.x) - 1.6);
        half guides = (1 - smoothstep(.005, .026, rail)) * .35 + glow * .05 * (1 - smoothstep(.02, .25, rail));
        stripes = seams * .065 + grid * .14 + guides;
        farCode *= p.y < 0 ? lerp(.04, .5, pow(1 - abs(direction.y), 2)) : .26;
    }
    else
    {
        farCode *= lerp(.56, 1.25, 1 - smoothstep(.07, .42, spine));
    }
    half fog = 1 - smoothstep(2, 6 + _Style.y * 11, distanceToWall);
    architecture = stripes * (.24 + fog * .76) + frame;
    return farCode * (.23 + .66 * fog) + veil * (.36 + .64 * _Style.y);
}
