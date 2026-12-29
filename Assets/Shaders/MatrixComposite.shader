Shader "MatrixMR/Composite"
{
    Properties { _GlyphAtlas("Glyph atlas", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-20" "RenderType"="Transparent" }
        Pass
        {
            Cull Off ZWrite Off ZTest Always
            Blend One OneMinusSrcAlpha, One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            float4 _Flags, _Surface, _Rain, _Style, _Tint, _Pulse, _Room, _Gaze, _ScanOrigin;
            #include "MatrixWorldProjection.hlsl"
            #include "MatrixEdgeDetection.hlsl"
            #include "MatrixDigitalRain.hlsl"
            #include "MatrixChamber.hlsl"

            struct Attributes { float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 ndc : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes v)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.ndc = v.uv * 2 - 1;
                o.position = float4(o.ndc, .5, 1);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                uint eye = 0;
                #if defined(USING_STEREO_MATRICES)
                eye = unity_StereoEyeIndex;
                #endif
                float3 origin = GetCameraPositionWS();
                float4 world = mul(UNITY_MATRIX_I_VP, float4(i.ndc, .52, 1));
                float3 direction = normalize(world.xyz / world.w - origin);
                float scale = lerp(32, 6, _Rain.y);
                bool vr = _Room.w > .5;
                bool neo = _Flags.x > 1.5 && _Flags.x < 2.5;
                bool wire = _Flags.x > 2.5 && _Flags.x < 3.5;
                bool distanceView = _Flags.x > 3.5 && _Flags.x < 4.5;
                bool depth = false;
                half2 code = 0;
                half edge = 0, shading = 0, coverage = 0;
                float metres = 0;

                [branch] if (vr)
                {
                    code = Chamber(origin - _Room.xyz, direction, scale, edge, metres);
                    shading = (.013 + edge * .04) * _Surface.x;
                }
                else
                {
                    float3 p = origin + direction * 3, n = float3(0,0,1);
                    half contour = 0;
                    if (_Flags.z > .5) depth = ProjectSurface(origin, direction, eye, p, n, contour);
                    if (!depth)
                    {
                        contour = 0;
                        p = RoomHit(origin - _Room.xyz, direction, float3(3.6, 3.2, 3.6), n) + _Room.xyz;
                    }
                    metres = length(p - origin);
                    half3 camera = 0;
                    if (_Flags.y > .5) camera = RgbEdges(depth ? p : origin + direction * 3,
                        eye, _Surface.z, _Surface.w, _Flags.w);
                    coverage = camera.z;
                    float range = lerp(2, 14, _Style.y);
                    half attenuation = 1 - smoothstep(range * .67, range, metres);
                    edge = max(camera.x, contour * .74) * lerp(.22, 1, attenuation);
                    half form = saturate(camera.y * .76 + .14 * n.y + edge * .65);
                    shading = (.005 + camera.y * camera.y * (neo ? .32 : .18)) * _Surface.x;
                    [branch] if (!wire && !distanceView)
                    {
                        float2 uv = SurfaceUV(p - _Room.xyz, n) * scale;
                        half bed = neo ? .105 + form * .48 : .035 + form * .085;
                        code = Rain(uv, 7.23, _Rain.z, bed);
                        code *= attenuation * (neo ? .68 + form * .97 : .75 + form * .42);
                    }
                }

                float3 hit = origin + direction * metres;
                half centre = _Pulse.x * smoothstep(.91, .997, dot(direction, _Gaze.xyz));
                float delta = abs(length(hit - _ScanOrigin.xyz) - _Pulse.z);
                half wave = (1 - smoothstep(.02, .38, delta)) * _Pulse.w;
                half scan = max(centre * .72, wave);
                half glow = _Style.x;
                half outline = edge * (.42 + glow * .39);
                half power = _Rain.x * (neo ? 1.37 : 1);
                half light = shading + outline + power * code.x;
                half hot = power * code.y + edge * edge * (neo ? .19 : .06);
                if (wire)
                {
                    light = shading * .35 + edge * (.95 + glow * .55);
                    hot = edge * edge * .32;
                }
                if (distanceView)
                {
                    half bands = 1 - smoothstep(.012, .064, abs(frac(metres * 2 + .5) - .5));
                    light = edge * .55;
                    if (depth || vr) light += exp2(-metres * .63) * (.53 + bands * .28);
                    else light += shading;
                    hot = edge * .15;
                }
                light += scan * (.058 + edge * .38 + light * .5);
                hot += scan * (.05 + edge * .32);
                half3 color = _Tint.rgb * (light / (1 + light * .38));
                color += lerp(_Tint.rgb, half3(.88, 1, .95), .84) * saturate(hot);
                half fade = 1 - _Pulse.y * .45;
                if (vr) return half4(saturate(color) * (.13 + .87 * _Surface.y) * fade, 1);
                // Keep native passthrough visible in the blind areas of the RGB cameras.
                half opacity = neo ? lerp(.57, .995, coverage) : (.76 - .44 * _Surface.x);
                half amount = _Surface.y * fade;
                half alpha = saturate(opacity * amount + saturate(light) * .24 * amount);
                return half4(saturate(color) * amount, alpha);
            }
            ENDHLSL
        }
    }
}
