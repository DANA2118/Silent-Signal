// Ground the island scan is missing: the beach running into the sea, the seabed and the rock faces under the
// scan's cropped edges. Procedural (no textures): wet and dry sand near the waterline, pebbles, dark rock on
// steep faces and weed-stained rock below the tide line. Blends in colour with the scan's own rock.
Shader "SilentSignal/Island Shore"
{
    Properties
    {
        _SandColor ("Dry sand", Color) = (0.58, 0.54, 0.46, 1)
        _WetSandColor ("Wet sand", Color) = (0.31, 0.29, 0.25, 1)
        _RockColor ("Rock", Color) = (0.34, 0.33, 0.31, 1)
        _DarkRockColor ("Rock below the tide", Color) = (0.17, 0.18, 0.15, 1)
        _SeaLevel ("Sea level", Float) = 0
        _SandHeight ("Sand reaches (m above sea)", Float) = 3.2
        _WetBand ("Wet band (m)", Float) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _SandColor, _WetSandColor, _RockColor, _DarkRockColor;
            float _SeaLevel, _SandHeight, _WetBand;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "IslandSkyCommon.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // Cheap triplanar value-noise so steep faces do not stretch.
            float Tri(float3 p, float3 n, float scale, int oct)
            {
                float3 w = pow(abs(n), 4); w /= (w.x + w.y + w.z);
                return SS_Fbm(p.zy * scale, oct) * w.x + SS_Fbm(p.xz * scale, oct) * w.y + SS_Fbm(p.xy * scale, oct) * w.z;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 p = i.positionWS;
                float h = p.y - _SeaLevel;
                float slope = 1.0 - saturate(n.y);
                float dist = distance(_WorldSpaceCameraPos, p);
                int oct = dist < 60 ? 4 : 2;

                float big = Tri(p, n, 0.08, 2);
                float fine = Tri(p, n, 1.7, oct);
                float grain = SS_ValueNoise(p.xz * 9.0);

                // Sand on gentle ground near the sea, rock on steep faces and higher up.
                float sandMask = saturate((_SandHeight + big * 1.5 - h) / 1.2) * saturate((0.42 - slope + big * 0.15) * 5.0);
                float wet = saturate((_WetBand - h + fine * 0.25) / 0.5);
                float3 sand = lerp(_SandColor.rgb, _WetSandColor.rgb, wet) * (0.86 + fine * 0.22 + grain * 0.06);
                // Pebbles strewn along the upper beach.
                float pebble = step(0.82, SS_ValueNoise(p.xz * 2.3 + 17.0)) * saturate((h - 0.3) * 2.0);
                sand = lerp(sand, _RockColor.rgb * (0.7 + grain * 0.4), pebble * 0.6);

                float strata = sin(p.y * 2.1 + big * 6.0) * 0.5 + 0.5;
                float3 rock = _RockColor.rgb * (0.7 + fine * 0.45 + strata * 0.12) * lerp(0.85, 1.1, big);
                float tide = saturate((0.9 - h) / 1.4);
                rock = lerp(rock, _DarkRockColor.rgb * (0.8 + fine * 0.4), tide);
                float3 albedo = lerp(rock, sand, sandMask);
                // Deeper seabed: darker, blue-green.
                albedo *= lerp(1.0, 0.55, saturate(-h / 12.0));
                float smooth = lerp(0.12, 0.55, wet * sandMask) + tide * (1 - sandMask) * 0.35;

                n = normalize(n + float3(fine - 0.5, 0, big - 0.5) * 0.18 * saturate(1 - dist / 80));

                float4 shadowCoord = TransformWorldToShadowCoord(p);
                Light sun = GetMainLight(shadowCoord);
                float ao = 1.0;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                    AmbientOcclusionFactor aof = GetScreenSpaceAmbientOcclusion(suv);
                    ao = aof.indirectAmbientOcclusion;
                #endif
                float3 V = normalize(_WorldSpaceCameraPos - p);
                float ndl = saturate(dot(n, sun.direction));
                float3 H = normalize(sun.direction + V);
                float sp = pow(saturate(dot(n, H)), lerp(8, 90, smooth)) * smooth * 0.6;
                float3 col = albedo * (sun.color * sun.shadowAttenuation * ndl + SampleSH(n) * ao)
                           + sun.color * sun.shadowAttenuation * sp * ndl;
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            float4 vert(A v) : SV_POSITION
            {
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float3 nws = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 dir = normalize(_LightPosition - ws);
                #else
                    float3 dir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(ws, nws, dir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                return cs;
            }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
            half frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 n : TEXCOORD0; };
            V vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.n = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 frag(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.n), 0); }
            ENDHLSL
        }
    }
    Fallback Off
}
