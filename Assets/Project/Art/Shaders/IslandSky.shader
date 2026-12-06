// Dawn sky with drifting procedural clouds and an open sea horizon. Driven by IslandSky.cs.
Shader "SilentSignal/Island Sky"
{
    Properties
    {
        [IntRange] _CloudOctaves ("Cloud detail", Range(0, 6)) = 5
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "IslandSkyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _CloudOctaves;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 dir : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.dir = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 col = SS_SkyColor(i.dir, (int)_CloudOctaves);
                // Tiny dither to stop banding in the smooth gradient.
                col += (SS_Hash12(i.positionCS.xy) - 0.5) / 255.0;
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
