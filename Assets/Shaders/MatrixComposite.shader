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
            #include "MatrixWorldProjection.hlsl"
            #include "MatrixEdgeDetection.hlsl"
            #include "MatrixDigitalRain.hlsl"

            float4 _Flags, _Surface, _Rain, _Style, _Tint, _Pulse;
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
                float3 surfacePosition = origin + direction * 3;
                float depthEdge = 0;
                bool depth = false;
                if (_Flags.z > .5) depth = ProjectSurface(origin, direction, eye, surfacePosition, depthEdge);
                half2 rgb = 0;
                if (_Flags.y > .5) rgb = RgbEdges(surfacePosition, eye, _Surface.z, _Surface.w, _Flags.w);
                float distanceToSurface = depth ? length(surfacePosition - origin) : 3;
                float range = lerp(2, 14, _Style.y);
                half attenuation = 1 - smoothstep(range * .7, range, distanceToSurface);
                float3 normal = depth ? abs(cross(ddx(surfacePosition), ddy(surfacePosition))) : float3(0,0,1);
                normal /= max(.000001, normal.x + normal.y + normal.z);
                float glyphScale = lerp(34, 7, _Rain.y);
                float2 wall = float2(normal.x > normal.z ? surfacePosition.z : surfacePosition.x, surfacePosition.y);
                float2 horizontal = surfacePosition.xz + float2(surfacePosition.y * 1.37, 0);
                float2 coordinate = depth ? lerp(wall, horizontal, smoothstep(.42, .62, normal.y)) * glyphScale :
                    direction.xy / max(.25, abs(direction.z)) * 24;
                float glitch = (_Flags.x > 4.5 ? _Style.z : 0) + _Pulse.y * .45;
                coordinate.x += glitch * sin(floor(coordinate.y * .4) * 21 + floor(_Style.w * 1.7)) * .52;
                half code = Rain(coordinate, _Style.w, _Rain.z, _Rain.w, glitch) * _Rain.x * attenuation;
                half edge = max(rgb.x, depthEdge) * attenuation;
                half scan = _Pulse.x * (1 - smoothstep(.12, .43, length(i.ndc)));
                half gain = 1 + .65 * _Style.x;
                half baseAlpha = lerp(.14, .75, _Surface.y) * (1 - .63 * _Surface.x);
                half light = (code * .67 + edge * .8) * gain + scan * (.14 + edge * .35);
                if (_Flags.x > 1.5 && _Flags.x < 2.5) { light *= 1.25; baseAlpha += .13; }
                if (_Flags.x > 2.5 && _Flags.x < 3.5) light = edge * gain + scan * .2;
                if (_Flags.x > 3.5 && _Flags.x < 4.5)
                    light = depth ? exp(-distanceToSurface * .62) * .72 + edge * .33 : edge * .55;
                half3 color = _Tint.rgb * (saturate(light) + rgb.y * .12 * _Surface.x);
                color += half3(.35,.8,.55) * saturate(light - .85);
                return half4(saturate(color) * lerp(.3, 1, _Surface.y), min(.79, baseAlpha + light * .18));
            }
            ENDHLSL
        }
    }
}

