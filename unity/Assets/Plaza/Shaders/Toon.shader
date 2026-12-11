// 広場のパーツ用トゥーンシェーダー（URP）
// ・光の当たる所と影を 2 色にパキッと分ける
// ・ふちに黒い線（アウトライン）を描く
Shader "Plaza/Toon"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (1, 1, 1, 1)
        _BaseMap ("Base Map", 2D) = "white" {}
        _ShadeColor ("Shade Color（影の色。かける色）", Color) = (0.68, 0.64, 0.84, 1)
        _ShadeStep ("Shade Step（影になる境目）", Range(0, 1)) = 0.45
        _ShadeSoftness ("Shade Softness（境目のぼかし）", Range(0.001, 0.3)) = 0.02
        _RimColor ("Rim Color（ふちの光）", Color) = (1, 1, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.2
        [HDR] _EmissionColor ("Emission（自分で光る色）", Color) = (0, 0, 0, 1)
        _OutlineColor ("Outline Color（線の色）", Color) = (0.18, 0.12, 0.12, 1)
        _OutlineWidth ("Outline Width（線の太さ）", Range(0, 0.2)) = 0.08
        _WindSway ("Wind Sway（風でゆれる量。木の葉など）", Range(0, 2)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseColor;
            float4 _BaseMap_ST;
            float4 _ShadeColor;
            float _ShadeStep;
            float _ShadeSoftness;
            float4 _RimColor;
            float _RimStrength;
            float4 _EmissionColor;
            float4 _OutlineColor;
            float _OutlineWidth;
            float _WindSway;
        CBUFFER_END

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        // 風（PlazaWind スクリプトが入れる。xy = 向き(x,z)、z = 強さ、w = 突風。無くても少しゆれる）
        float4 _PlazaWind;

        // パーツの根元から高い所ほど大きく、風の向きにゆらす
        float3 ApplyWind(float3 positionWS)
        {
            if (_WindSway <= 0) return positionWS;
            float3 origin = UNITY_MATRIX_M._m03_m13_m23;
            float h = max(positionWS.y - origin.y, 0);
            float2 dir = dot(_PlazaWind.xy, _PlazaWind.xy) > 0.0001 ? normalize(_PlazaWind.xy) : float2(0.96, 0.29);
            float strength = 0.4 + _PlazaWind.z + _PlazaWind.w;
            float t = _Time.y;
            float sway = (sin(t * 1.6 + dot(origin.xz, float2(0.37, 0.23))) * 0.6 + 0.5) * strength;
            float flutter = sin(t * 4.3 + positionWS.x * 2.0 + positionWS.z * 1.7) * 0.15;
            float amount = _WindSway * 0.012 * h * h;
            positionWS.xz += dir * amount * sway + float2(flutter, -flutter) * amount * 0.4;
            return positionWS;
        }
        ENDHLSL

        // ---- 色を塗る ----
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
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz));
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));

                // 光の当たり具合を 0〜1 にして、境目で 2 色に分ける
                float ndl = dot(n, light.direction) * 0.5 + 0.5;
                float lit = smoothstep(_ShadeStep - _ShadeSoftness, _ShadeStep + _ShadeSoftness,
                                       ndl * lerp(0.4, 1.0, light.shadowAttenuation));

                float3 albedo = (SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor).rgb;
                // ライトの強さでは色を変えず、ライトの色味だけ少し写す（強いライトでも色が飛ばない）
                float3 tint = light.color / max(max(light.color.r, light.color.g), max(light.color.b, 0.001));
                float3 color = albedo * lerp(_ShadeColor.rgb, 1.0, lit) * lerp(1.0, tint, 0.3);
                color += albedo * saturate(SampleSH(n)) * 0.1;

                // ふちの光（輪郭の内側を少し明るく）
                float3 v = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float rim = step(0.72, 1.0 - saturate(dot(n, v)));
                color += _RimColor.rgb * rim * _RimStrength * lit;

                color += _EmissionColor.rgb;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        // ---- ふちの線（裏返した少し大きい形を線の色で塗る） ----
        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float fogFactor : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                // カメラから遠いほど太くして、画面上の太さをそろえる
                float dist = distance(positionWS, GetCameraPositionWS());
                positionWS += normalWS * _OutlineWidth * clamp(dist, 2.0, 30.0) * 0.1;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, input.fogFactor), 1);
            }
            ENDHLSL
        }

        // ---- 影を落とす ----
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
                float3 positionWS = ApplyWind(TransformObjectToWorld(input.positionOS.xyz));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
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

        // ---- 奥行きだけ書く（SSAO などが使う） ----
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            float4 vert(float4 positionOS : POSITION) : SV_POSITION
            {
                return TransformWorldToHClip(ApplyWind(TransformObjectToWorld(positionOS.xyz)));
            }

            half4 frag() : SV_Target { return 0; }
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

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(ApplyWind(TransformObjectToWorld(input.positionOS.xyz)));
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
