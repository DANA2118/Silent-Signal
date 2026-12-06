// Skin for the survivor (first-person hands and body). URP physically based lighting, plus what makes skin read
// as skin:
//  - subsurface scattering: light bleeds past the shadow edge as a warm red (wrap lighting), and thin parts
//    (fingers, ears, the edge of the hand against the sun) glow red when back-lit;
//  - per-pixel shine from the model's glossiness map instead of one plastic value;
//  - fine pores and skin grain, fading out with distance so they never shimmer;
//  - injuries from SkinWounds: cuts sunk into the skin, raised swollen edges, glossy blood (mask alpha), dull dry dirt;
//  - wetness from the sea, drying over time (SkinWounds lowers _Wetness).
Shader "SilentSignal/Survivor Skin"
{
    Properties
    {
        _BaseMap ("Albedo", 2D) = "white" {}
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Strength", Float) = 1
        [Toggle] _FlipGreen ("Normal Map Is DirectX (flip green)", Float) = 0
        _GlossMap ("Glossiness", 2D) = "grey" {}
        _Smoothness ("Smoothness Scale", Range(0, 1.5)) = 0.95
        _WoundMask ("Wound Mask", 2D) = "black" {}
        _WoundBump ("Wound Depth", Range(0, 4)) = 0.8
        _SSSColor ("Scatter Colour", Color) = (0.9, 0.26, 0.14, 1)
        _SSSWrap ("Scatter Wrap", Range(0, 1)) = 0.5
        _SSSStrength ("Scatter Strength", Range(0, 2)) = 0.5
        _Transmission ("Back-light Glow", Range(0, 2)) = 0.3
        _PoreScale ("Pore Scale", Float) = 1400
        _PoreStrength ("Pore Strength", Range(0, 1)) = 0.35
        _Wetness ("Wetness", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            float _BumpScale, _FlipGreen, _Smoothness, _WoundBump, _SSSWrap, _SSSStrength, _Transmission, _PoreScale, _PoreStrength, _Wetness;
            float4 _SSSColor;
            float4 _WoundMask_TexelSize;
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
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
            TEXTURE2D(_GlossMap); SAMPLER(sampler_GlossMap);
            TEXTURE2D(_WoundMask); SAMPLER(sampler_WoundMask);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float4 tangentWS : TEXCOORD3;
                float fog : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            // Cellular-ish pores: small dimples on a jittered grid.
            float Pores(float2 uv)
            {
                float2 c = floor(uv), f = frac(uv);
                float d = 1;
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    float2 g = float2(x, y);
                    float2 o = float2(Hash(c + g), Hash(c + g + 17.3)) * 0.8 + 0.1;
                    d = min(d, length(g + o - f));
                }
                return saturate(d * 1.6);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                float3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).rgb;
                float3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, uv), _BumpScale);
                nTS.y *= _FlipGreen > 0.5 ? -1 : 1;
                float gloss = SAMPLE_TEXTURE2D(_GlossMap, sampler_GlossMap, uv).r;
                float4 wound = SAMPLE_TEXTURE2D(_WoundMask, sampler_WoundMask, uv);

                // Wounds as relief: cuts sink in, grazes and swelling lift a little. Height gradient in UV space.
                float2 t = _WoundMask_TexelSize.xy * 1.5;
                float hC = -wound.r + wound.g * 0.35;
                float4 wx = SAMPLE_TEXTURE2D(_WoundMask, sampler_WoundMask, uv + float2(t.x, 0));
                float4 wy = SAMPLE_TEXTURE2D(_WoundMask, sampler_WoundMask, uv + float2(0, t.y));
                float2 grad = float2((-wx.r + wx.g * 0.35) - hC, (-wy.r + wy.g * 0.35) - hC);
                nTS.xy -= grad * _WoundBump;

                // Pores, faded by how many of them fit in a pixel (no shimmer at a distance).
                float2 puv = uv * _PoreScale;
                float fade = saturate(1.5 - length(fwidth(puv)) * 1.2);
                if (fade > 0.01)
                {
                    float e = 0.15;
                    float p0 = Pores(puv), px = Pores(puv + float2(e, 0)), py = Pores(puv + float2(0, e));
                    nTS.xy += float2(px - p0, py - p0) / e * 0.05 * _PoreStrength * fade * (1 - wound.r);
                }
                nTS = normalize(nTS);

                float3 bit = cross(i.normalWS, i.tangentWS.xyz) * i.tangentWS.w;
                float3 N = normalize(mul(nTS, float3x3(i.tangentWS.xyz, bit, i.normalWS)));
                float3 V = GetWorldSpaceNormalizeViewDir(i.positionWS);

                // Shine: the model's map, a damp film from the sea, glossy fresh blood, dull dirt.
                float smooth = gloss * _Smoothness;
                smooth = lerp(smooth, 0.72, _Wetness * 0.45 * (1 - wound.b));
                smooth = lerp(smooth, 0.78, wound.r * 0.6);
                // Blood: tacky and glossy where it's thick.
                smooth = lerp(smooth, 0.82, wound.a * 0.7);
                smooth *= 1 - wound.b * 0.55;
                // Wet skin is a touch darker.
                albedo *= lerp(1.0, 0.88, _Wetness * 0.5);

                InputData input = (InputData)0;
                input.positionWS = i.positionWS;
                input.positionCS = i.positionCS;
                input.normalWS = N;
                input.viewDirectionWS = V;
                input.shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                input.fogCoord = i.fog;
                input.bakedGI = SampleSH(N);
                input.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.positionCS);
                input.shadowMask = half4(1, 1, 1, 1);

                SurfaceData s = (SurfaceData)0;
                s.albedo = albedo;
                s.metallic = 0;
                s.specular = 0;
                s.smoothness = saturate(smooth);
                s.normalTS = nTS;
                s.occlusion = 1 - wound.r * 0.3;
                s.alpha = 1;

                half4 col = UniversalFragmentPBR(input, s);

                // Subsurface scattering for the sun: warm light past the terminator, and a red glow through thin
                // parts when the sun is behind them.
                Light sun = GetMainLight(input.shadowCoord);
                float ndl = dot(N, sun.direction);
                float wrap = saturate((ndl + _SSSWrap) / (1 + _SSSWrap)) - saturate(ndl);
                float shadow = lerp(sun.shadowAttenuation, 1, 0.25);
                float3 scatter = _SSSColor.rgb * wrap * _SSSStrength;
                float back = pow(saturate(dot(V, -normalize(sun.direction + N * 0.35))), 4);
                float edge = pow(1 - saturate(dot(N, V)), 2);
                scatter += _SSSColor.rgb * back * (0.35 + edge) * _Transmission;
                col.rgb += albedo * scatter * sun.color * sun.distanceAttenuation * shadow;

                col.rgb = MixFog(col.rgb, i.fog);
                return half4(col.rgb, 1);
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
    Fallback "Universal Render Pipeline/Lit"
}
