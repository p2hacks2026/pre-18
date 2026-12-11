// 噴水の水用トゥーンシェーダー（URP）
// ・水面：波紋の輪が外へ広がり、水面がゆらゆら上下する
// ・こぼれる水：白いしまが上から下へ流れる
// ・てっぺんの吹き上がる水：ぷくぷく伸び縮みする
// 時間で動くだけなので、スクリプトはいらない
Shader "Plaza/ToonWater"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.35, 0.75, 1, 1)
        _FoamColor ("Foam Color（白い波の色）", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color", Color) = (0.75, 0.8, 0.95, 1)
        _RippleScale ("Ripple Scale（波紋の細かさ）", Float) = 2.2
        _RippleSpeed ("Ripple Speed（波紋の速さ）", Float) = 0.6
        _FlowScale ("Flow Scale（流れのしまの細かさ）", Float) = 4
        _FlowSpeed ("Flow Speed（流れる速さ）", Float) = 2.5
        _WaveHeight ("Wave Height（水面のゆれ）", Range(0, 0.05)) = 0.015
        _JetHeight ("Jet Height（吹き上がる水の根元の高さ m）", Float) = 3.0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _FoamColor;
            float4 _ShadeColor;
            float _RippleScale;
            float _RippleSpeed;
            float _FlowScale;
            float _FlowSpeed;
            float _WaveHeight;
            float _JetHeight;
        CBUFFER_END

        // 水を動かす（ワールド座標で、パーツの原点からの位置を使う）
        float3 MoveWater(float3 positionWS, float3 normalWS, float3 originWS)
        {
            float3 local = positionWS - originWS;
            float t = _Time.y;
            // 上を向いた水面だけ上下にゆらす
            float up = step(0.7, normalWS.y);
            local.y += sin(length(local.xz) * 8.0 - t * 3.0) * _WaveHeight * up;
            // てっぺんの水をぷくぷく伸び縮みさせる
            if (local.y > _JetHeight)
            {
                float s = 1.0 + 0.15 * sin(t * 7.0);
                local.y = _JetHeight + (local.y - _JetHeight) * s;
                local.xz *= 2.0 - s;
            }
            return originWS + local;
        }
        ENDHLSL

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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 originWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = MoveWater(TransformObjectToWorld(input.positionOS.xyz), normalWS, originWS);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.normalWS = normalWS;
                o.originWS = originWS;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 local = input.positionWS - input.originWS;
                float t = _Time.y;
                float angle = atan2(local.z, local.x);

                // 水面：外へ広がる波紋の輪（少しゆがませる）
                float ring = frac(length(local.xz) * _RippleScale - t * _RippleSpeed + sin(angle * 5.0 + t) * 0.08);
                float ripple = step(0.86, ring);
                // こぼれる水：上から下へ流れるしま
                float flow = step(0.72, frac(local.y * _FlowScale + t * _FlowSpeed + sin(angle * 3.0) * 0.4));
                float up = step(0.7, n.y);
                float foam = lerp(flow, ripple, up);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float ndl = dot(n, light.direction) * 0.5 + 0.5;
                float lit = step(0.45, ndl * lerp(0.5, 1.0, light.shadowAttenuation));

                float3 color = lerp(_BaseColor.rgb, _FoamColor.rgb, foam * 0.85);
                color *= lerp(_ShadeColor.rgb, 1.0, lit);
                color += _BaseColor.rgb * saturate(SampleSH(n)) * 0.1;

                // キラッと光る点
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float spec = step(0.97, saturate(dot(reflect(-light.direction, n), v)));
                color += spec * 0.6;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 positionWS = MoveWater(TransformObjectToWorld(input.positionOS.xyz), normalWS, originWS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDir = normalize(_LightPosition - positionWS);
            #else
                float3 lightDir = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                float3 originWS = TransformObjectToWorld(float3(0, 0, 0));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return TransformWorldToHClip(MoveWater(TransformObjectToWorld(input.positionOS.xyz), normalWS, originWS));
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
