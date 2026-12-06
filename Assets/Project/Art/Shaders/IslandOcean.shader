// Open ocean for the island. Gerstner swell (same maths as OceanSurface.cs, so floating objects match),
// a baked shore-depth map that calms the waves in the shallows, refraction, depth colour, sky reflection,
// sun glitter and shore / crest foam. Driven by OceanSurface.cs.
Shader "SilentSignal/Island Ocean"
{
    Properties
    {
        _ShallowColor ("Shallow colour", Color) = (0.10, 0.45, 0.45, 1)
        _DeepColor ("Deep colour", Color) = (0.01, 0.07, 0.12, 1)
        _ScatterColor ("Wave scatter colour", Color) = (0.10, 0.45, 0.40, 1)
        _Clarity ("Clarity (m)", Float) = 3.0
        _DepthFade ("Depth fade (m)", Float) = 9.0
        _RefractStrength ("Refraction", Float) = 0.035
        _Smoothness ("Smoothness", Range(0, 1)) = 0.94
        _NormalTex ("Detail normals", 2D) = "bump" {}
        _NormalTiling ("Detail tiling (m)", Vector) = (14, 41, 0, 0)
        _NormalStrength ("Detail strength", Range(0, 2)) = 0.55
        _FoamColor ("Foam colour", Color) = (0.92, 0.95, 0.96, 1)
        _ShoreFoamDepth ("Shore foam depth (m)", Float) = 1.6
        _CrestFoam ("Crest foam", Range(0, 2)) = 0.6
        _ShoreTex ("Shore depth map", 2D) = "black" {}
        _ShoreRect ("Shore rect (minX, minZ, 1/sizeX, 1/sizeZ)", Vector) = (0, 0, 0, 0)
        _WaveShallowDepth ("Waves calm above depth (m)", Float) = 6
        _WaveFadeDistance ("Wave fade distance (m)", Float) = 1800
        _WaveA ("Wave A (dirX, dirZ, steepness, length)", Vector) = (1, 0.3, 0.12, 60)
        _WaveB ("Wave B", Vector) = (0.7, 1, 0.10, 31)
        _WaveC ("Wave C", Vector) = (-0.4, 1, 0.08, 18)
        _WaveD ("Wave D", Vector) = (1, -0.6, 0.06, 9)
        _WaveTime ("Wave time", Float) = 0
        _Breaker ("Shore breakers (height m, depth frequency, speed, swash)", Vector) = (0.32, 1.9, 1.15, 1)
    }

    SubShader
    {
        Tags { "Queue" = "Transparent-10" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "OceanForward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "IslandSkyCommon.hlsl"

            TEXTURE2D(_NormalTex); SAMPLER(sampler_NormalTex);
            TEXTURE2D(_ShoreTex);  SAMPLER(sampler_ShoreTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor, _DeepColor, _ScatterColor, _FoamColor;
                float _Clarity, _DepthFade, _RefractStrength, _Smoothness, _NormalStrength;
                float4 _NormalTiling, _NormalTex_ST;
                float _ShoreFoamDepth, _CrestFoam;
                float4 _ShoreTex_ST, _ShoreRect;
                float _WaveShallowDepth, _WaveFadeDistance;
                float4 _WaveA, _WaveB, _WaveC, _WaveD;
                float _WaveTime;
                float4 _Breaker;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
                float4 screenPos  : TEXCOORD2;
                float3 waveInfo   : TEXCOORD3; // x height/amplitude, y water depth at rest, z wave attenuation
                float  fogCoord   : TEXCOORD4;
                float2 shoreInfo  : TEXCOORD5; // x breaker crest (0..1), y breaker strength
            };

            // Signed water depth in metres (negative = land above the sea). Outside the map = open sea.
            float ShoreDepth(float2 xz)
            {
                float2 uv = (xz - _ShoreRect.xy) * _ShoreRect.zw;
                if (_ShoreRect.z <= 0 || any(uv < 0) || any(uv > 1)) return 60.0;
                return SAMPLE_TEXTURE2D_LOD(_ShoreTex, sampler_ShoreTex, uv, 0).r;
            }

            void Gerstner(float4 wave, float atten, float2 xz, inout float3 offset, inout float3 tangent, inout float3 binormal)
            {
                float steep = wave.z * atten;
                float k = 2.0 * PI / wave.w;
                float c = sqrt(9.8 / k);
                float2 d = normalize(wave.xy);
                float f = k * (dot(d, xz) - c * _WaveTime);
                float a = steep / k;
                float s, co; sincos(f, s, co);
                offset += float3(d.x * a * co, a * s, d.y * a * co);
                tangent += float3(-d.x * d.x * steep * s, d.x * steep * co, -d.x * d.y * steep * s);
                binormal += float3(-d.x * d.y * steep * s, d.y * steep * co, -d.y * d.y * steep * s);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 ws = TransformObjectToWorld(v.positionOS.xyz);
                float depth = ShoreDepth(ws.xz);
                float dist = distance(ws.xz, _WorldSpaceCameraPos.xz);
                float atten = saturate(depth / _WaveShallowDepth) * 0.85 + 0.15;
                atten *= saturate(1.0 - dist / _WaveFadeDistance);
                atten *= saturate(depth * 0.8); // open-sea swell dies out on the shelf; only the breakers reach the sand

                float3 offset = 0, tangent = float3(1, 0, 0), binormal = float3(0, 0, 1);
                Gerstner(_WaveA, atten, ws.xz, offset, tangent, binormal);
                Gerstner(_WaveB, atten, ws.xz, offset, tangent, binormal);
                Gerstner(_WaveC, atten, ws.xz, offset, tangent, binormal);
                Gerstner(_WaveD, atten, ws.xz, offset, tangent, binormal);
                // ---- shore breakers: swells that run up every beach along the depth contours, steepen
                // in the shallows and wash up the sand (the water level near the waterline rises and falls).
                float bx = ShoreDepth(ws.xz + float2(1, 0)) - depth;
                float bz = ShoreDepth(ws.xz + float2(0, 1)) - depth;
                float along = SS_ValueNoise(ws.xz * 0.018 + _WaveTime * 0.02);
                float phase = depth * _Breaker.y - _WaveTime * _Breaker.z + along * 2.2;
                float sw = sin(phase) * 0.5 + 0.5;
                float wave = sw * sw * sw;
                float env = smoothstep(5.0, 1.2, depth) * saturate(depth * 1.2 + 1.4) * (0.55 + along * 0.6);
                env *= saturate(1.0 - dist / 600.0);
                float breakH = _Breaker.x * env * _Breaker.w;
                offset.y += breakH * wave;
                float dWave = breakH * 3.0 * sw * sw * 0.5 * cos(phase) * _Breaker.y;
                tangent.y += dWave * bx;
                binormal.y += dWave * bz;
                ws += offset;

                o.positionWS = ws;
                o.normalWS = normalize(cross(binormal, tangent));
                o.positionCS = TransformWorldToHClip(ws);
                o.screenPos = ComputeScreenPos(o.positionCS);
                float maxAmp = _WaveA.z * _WaveA.w / (2 * PI) + _WaveB.z * _WaveB.w / (2 * PI);
                o.waveInfo = float3(offset.y / max(maxAmp, 0.01), depth, atten);
                o.fogCoord = ComputeFogFactor(o.positionCS.z);
                o.shoreInfo = float2(wave, env);
                return o;
            }

            float3 DetailNormal(float2 xz, float t)
            {
                float2 uv1 = xz / _NormalTiling.x + float2(0.021, 0.013) * t;
                float2 uv2 = xz / _NormalTiling.y + float2(-0.011, 0.017) * t;
                float4 a = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv1);
                float4 b = SAMPLE_TEXTURE2D(_NormalTex, sampler_NormalTex, uv2);
                float2 n = (a.rg * 2 - 1) + (b.rg * 2 - 1);
                return float3(n.x, 0, n.y);
            }

            half4 frag(Varyings i, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                float distToCam = distance(_WorldSpaceCameraPos, i.positionWS);

                // Detail normals fade out with distance to avoid shimmering.
                float detailFade = saturate(1.0 - distToCam / 220.0) * _NormalStrength;
                float3 N = normalize(i.normalWS + DetailNormal(i.positionWS.xz, _WaveTime) * detailFade);
                // Far water averages out (many ripples per pixel): blend towards flat so it does not shimmer.
                N = normalize(lerp(N, float3(0, 1, 0), saturate(distToCam / 900.0) * 0.6));
                if (!frontFace) N = -N;

                // ---- depth below the surface, and refraction
                float2 screenUV = i.screenPos.xy / i.screenPos.w;
                float surfaceEye = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float waterDepth = max(sceneEye - surfaceEye, 0);

                float2 refractUV = screenUV + N.xz * _RefractStrength * saturate(waterDepth / 2.0);
                float refractEye = LinearEyeDepth(SampleSceneDepth(refractUV), _ZBufferParams);
                if (refractEye < surfaceEye) { refractUV = screenUV; refractEye = sceneEye; }
                float refractDepth = max(refractEye - surfaceEye, 0);
                float3 below = SampleSceneColor(refractUV);

                // ---- light
                float4 shadowCoord = TransformWorldToShadowCoord(i.positionWS);
                Light sun = GetMainLight(shadowCoord);
                float shadow = lerp(0.55, 1.0, sun.shadowAttenuation);
                float3 L = sun.direction;
                float3 ambient = SampleSH(N);

                // ---- water body: scattered colour fading to deep blue with depth
                float t = exp(-refractDepth / _DepthFade);
                float3 bodyColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, t);
                float3 lightIn = sun.color * shadow * saturate(L.y * 0.6 + 0.4) + ambient;
                bodyColor *= lightIn;
                float clarity = exp(-refractDepth / _Clarity);
                bodyColor = lerp(bodyColor, below * lerp(float3(0.75, 0.95, 0.92), 1, clarity), clarity);

                // Light passing through wave crests, seen against the sun.
                float crest = saturate(i.waveInfo.x);
                float scatter = pow(saturate(dot(V, -L) * 0.5 + 0.5), 3.0) * crest;
                bodyColor += _ScatterColor.rgb * sun.color * scatter * 0.6 * shadow;

                // ---- reflection of the same sky the player sees
                float3 R = reflect(-V, N);
                R.y = abs(R.y);
                int octaves = distToCam < 250 ? 4 : 2;
                float3 reflection = SS_SkyColor(R, octaves);
                // Rough water blurs the reflection: pull it towards the sky colour straight above the reflection.
                float3 soft = SS_SkyColor(normalize(float3(R.x, max(R.y, 0.05) + 0.25, R.z)), 0);
                reflection = lerp(reflection, soft, 0.35);
                float NdotV = saturate(dot(N, V));
                float fresnel = 0.02 + 0.98 * pow(1.0 - NdotV, 5.0);
                fresnel = lerp(fresnel, 1.0, saturate(distToCam / 2500.0)); // grazing far water mirrors the sky

                // ---- sun glitter
                float3 H = normalize(L + V);
                float specPower = exp2(10 * _Smoothness + 1);
                float spec = pow(saturate(dot(N, H)), specPower) * (specPower + 8) / (8 * PI);
                float3 specular = sun.color * spec * sun.shadowAttenuation * 0.35;

                // A thin sheet of water running up the sand is clear and only faintly reflective.
                float thin = saturate(waterDepth / 0.45);
                fresnel *= lerp(0.25, 1.0, thin);
                specular *= lerp(0.3, 1.0, thin);
                float3 col = lerp(bodyColor, reflection, fresnel) + specular;

                // ---- foam: where the sea meets the rocks, and on steep crests
                float t2 = _WaveTime;
                float foamNoise = SS_Fbm(i.positionWS.xz * 0.35 + float2(t2 * 0.07, -t2 * 0.05), 3);
                // Shore foam, three kinds:
                //  - a thin bright line where the water's edge touches the ground (scene depth, so it hugs rocks too),
                //  - white water on each breaker crest in the surf zone,
                //  - faint lace left on the wash as it slides back down the sand.
                float mapDepth = i.waveInfo.y;
                float lace = saturate(foamNoise * 2.2 - 0.6 + SS_ValueNoise(i.positionWS.xz * 1.7) * 0.6);
                float edge = saturate(1.0 - waterDepth / (0.12 * _ShoreFoamDepth + 0.04));
                float shoreFoam = edge * lerp(0.45, 1.0, lace);
                float surfZone = smoothstep(0.15, 0.6, mapDepth) * saturate(1.0 - mapDepth / 2.4);
                float breaking = smoothstep(0.7, 0.95, i.shoreInfo.x) * i.shoreInfo.y * surfZone;
                shoreFoam = max(shoreFoam, saturate(breaking * 1.5 - (1.0 - lace) * 0.8));
                float wash = (1.0 - saturate(mapDepth * 2.0 + 1.0)) * (1.0 - i.shoreInfo.x) * i.shoreInfo.y;
                shoreFoam = max(shoreFoam, lace * lace * wash * 0.45);
                float crestFoam = saturate((crest - 0.55) * 2.5) * saturate(foamNoise * 1.7 - 0.45) * _CrestFoam * i.waveInfo.z;
                float foam = saturate(max(shoreFoam, crestFoam));
                float3 foamLit = _FoamColor.rgb * 0.85 * (sun.color * shadow * saturate(dot(i.normalWS, L) * 0.5 + 0.5) + ambient);
                col = lerp(col, foamLit, foam);

                col = MixFog(col, i.fogCoord);
                float alpha = saturate(waterDepth / 0.35 + foam) * saturate(waterDepth / 0.03);
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
