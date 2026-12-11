// ステージのライトの光の筋（URP）。PlazaStageLights が作る円すいに使う
// ・足し算で光る（重なるほど明るい）。根もとが明るく、先へ行くほど消える
// ・円すいのふちはぼかす（板っぽく見えないように）
// ・色は PlazaStageLights が _Color で 1 本ずつ変える
Shader "Plaza/StageBeam"
{
    Properties
    {
        _Color ("Color（光の色）", Color) = (1, 1, 1, 1)
        _Intensity ("Intensity（明るさ）", Range(0, 3)) = 0.7
        _Fade ("Fade（先の消え方。大きいほど早く消える）", Range(0.2, 4)) = 1.4
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent+10" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Beam"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float _Intensity;
                float _Fade;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
                float along : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings o;
                float3 p = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p);
                o.along = input.uv.y;                    // 0 = 根もと、1 = 先
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float facing = abs(dot(normalize(input.normalWS), normalize(input.viewWS)));
                float edge = pow(saturate(facing), 1.6);                  // ふちをぼかす
                float fade = pow(saturate(1.0 - input.along), _Fade);     // 先へ行くほど消える
                float3 c = _Color.rgb * _Intensity * edge * fade * (0.35 + 0.65 * fade);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
    FallBack Off
}
