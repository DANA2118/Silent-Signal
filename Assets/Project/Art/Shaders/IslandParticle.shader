// Soft, lit, alpha-blended particles for surf spray and sea mist. Fades where it meets geometry (soft particles)
// and near the camera, and takes the colour of the sun and sky so it never glows unnaturally.
Shader "SilentSignal/Island Particle"
{
    Properties
    {
        _MainTex ("Texture", 2D) = "white" {}
        _SoftDistance ("Soft distance (m)", Float) = 1.5
        _NearFade ("Near camera fade (m)", Float) = 2.0
        _SunScatter ("Sun scatter", Float) = 0.6
        _LayerFade ("Thin layer (fade when seen from above)", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float _SoftDistance, _NearFade, _SunScatter, _LayerFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0;
                float4 screenPos : TEXCOORD1; float3 positionWS : TEXCOORD2; float fog : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.screenPos = ComputeScreenPos(o.positionCS);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;
                float2 uv = i.screenPos.xy / i.screenPos.w;
                float scene = LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
                float self = LinearEyeDepth(i.positionCS.z, _ZBufferParams);
                tex.a *= saturate((scene - self) / _SoftDistance);
                tex.a *= saturate((self - 0.3) / _NearFade);

                Light sun = GetMainLight();
                float3 V = normalize(_WorldSpaceCameraPos - i.positionWS);
                // A thin mist layer is only visible looking across it, not straight down through it.
                tex.a *= lerp(1.0, pow(saturate(1.0 - abs(V.y)), 3.0), _LayerFade);
                float forward = pow(saturate(dot(-V, sun.direction)), 4.0) * _SunScatter;
                float3 light = sun.color * (0.55 + forward) + SampleSH(float3(0, 1, 0));
                float3 col = tex.rgb * light;
                col = MixFog(col, i.fog);
                return half4(col, tex.a);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
