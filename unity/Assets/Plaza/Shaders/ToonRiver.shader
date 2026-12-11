// 川の水のトゥーンシェーダー（URP）。PlazaRoad の「川」で使う
// ・点を置いた順（はじめ → おわり）に、白い流れの線が進む
// ・まん中は濃い色、岸に近い所は明るい色。岸には白い泡
// 川の横の位置（左はし -1 〜 右はし 1）は、道ツールが UV2 に入れる
Shader "Plaza/ToonRiver"
{
    Properties
    {
        _DeepColor ("Deep Color（まん中の色）", Color) = (0.20, 0.58, 0.92, 1)
        _ShallowColor ("Shallow Color（岸よりの色）", Color) = (0.42, 0.82, 0.96, 1)
        _FoamColor ("Foam Color（泡と流れの線）", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color（影の色）", Color) = (0.70, 0.75, 0.92, 1)
        _FlowSpeed ("Flow Speed（流れる速さ）", Float) = 0.8
        _FlowScale ("Flow Scale（流れの線の細かさ）", Float) = 1.5
        _FoamWidth ("Foam Width（岸の泡の太さ）", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float4 _FoamColor;
                float4 _ShadeColor;
                float _FlowSpeed;
                float _FlowScale;
                float _FoamWidth;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD1;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                float across : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = input.uv;
                o.across = input.uv2.x;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float along = input.uv.y;          // 流れの方向の距離（2m で 1）
                float a = abs(input.across);       // 0 = まん中、1 = 岸

                // まん中ほど速く流れる
                float speed = _FlowSpeed * (1.2 - a * 0.6);
                float wobble = sin(along * 2.1 + input.across * 3.0 + t * 0.7) * 0.15;

                float3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, step(0.55, a + wobble * 0.3));

                // 流れの線：短い白い線がずれながら下流へ進む
                float lane = floor((input.across + 1.0) * 3.0);
                float dash = frac(along * _FlowScale - t * speed + lane * 0.37 + wobble);
                float flow = step(0.82, dash) * step(abs(frac((input.across + 1.0) * 3.0) - 0.5), 0.18);

                // 岸の泡（ゆらゆら太さが変わる）
                float foam = step(1.0 - _FoamWidth * (1.0 + sin(along * 3.0 - t * 2.0) * 0.4), a);

                color = lerp(color, _FoamColor.rgb, saturate(flow * 0.8 + foam));

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                color *= lerp(_ShadeColor.rgb, 1.0, step(0.5, light.shadowAttenuation));
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
