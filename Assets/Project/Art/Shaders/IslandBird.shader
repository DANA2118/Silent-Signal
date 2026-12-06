// Seagull: vertex-coloured, wings flap in the vertex shader (uv.x = 0 at the shoulder, 1 at the wing tip).
// Per-bird values come from a MaterialPropertyBlock set by SeaBirds.cs.
Shader "SilentSignal/Island Bird"
{
    Properties
    {
        _Flap ("Flap (angle, amplitude, dihedral, span)", Vector) = (0, 0.5, 0.1, 0.7)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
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

            CBUFFER_START(UnityPerMaterial)
                float4 _Flap;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float4 color : COLOR; float fog : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = v.positionOS.xyz;
                float w = v.uv.x;
                // The wing bends: inner part follows the stroke, the tip lags and travels further.
                float stroke = sin(_Flap.x) * _Flap.y;
                float tipLag = sin(_Flap.x - 0.7) * _Flap.y;
                float lift = (stroke * w + (tipLag - stroke) * w * w * 0.6) * _Flap.w + _Flap.z * w * _Flap.w;
                p.y += lift;
                p.x *= 1.0 - abs(lift) * 0.25 * w; // wings shorten slightly as they rise
                o.positionCS = TransformObjectToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(front ? i.normalWS : -i.normalWS);
                Light sun = GetMainLight();
                float wrap = saturate(dot(n, sun.direction) * 0.6 + 0.4);
                // Light through thin wing feathers when seen against the sun.
                float3 col = i.color.rgb * (sun.color * wrap + SampleSH(n) * 1.1);
                col = MixFog(col, i.fog);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
