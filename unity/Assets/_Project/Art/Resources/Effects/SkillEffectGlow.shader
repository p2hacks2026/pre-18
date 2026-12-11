// 担当：るか。エフェクト本体の光。模様（ノイズ）が流れる。画像は使わない。
Shader "P2Hacks/SkillEffectGlow"
{
    Properties
    {
        _Color ("Color", Color) = (1,1,1,1)
        _Intensity ("Intensity", Float) = 1
        _Fade ("Fade", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (1=加算)", Float) = 1
        _Soft ("Soft (+中央が濃い / -ふちが濃い)", Float) = 0
        _Edge ("Line Edge", Float) = 0
        _Noise ("Noise", Float) = 0
        _NoiseScale ("Noise Scale", Vector) = (8,4,0,0)
        _Scroll ("Scroll", Vector) = (0,0,0,0)
        _Wobble ("Wobble", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Color;
                float4 _NoiseScale;
                float4 _Scroll;
                float _Intensity, _Fade, _DstBlend, _Soft, _Edge, _Noise, _Wobble;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 normalWS : TEXCOORD1; float3 viewWS : TEXCOORD2; };

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // 横方向は period で一周する（筒や球のつなぎ目が出ないように）
            float Value(float2 p, float period)
            {
                float2 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float x0 = i.x - period * floor(i.x / period);
                float x1 = (i.x + 1.0) - period * floor((i.x + 1.0) / period);
                return lerp(lerp(Hash(float2(x0, i.y)), Hash(float2(x1, i.y)), f.x),
                            lerp(Hash(float2(x0, i.y + 1.0)), Hash(float2(x1, i.y + 1.0)), f.x), f.y);
            }

            float Pattern(float2 uv)
            {
                float period = max(1.0, floor(_NoiseScale.x));
                float2 p = uv * float2(period, _NoiseScale.y) - _Scroll.xy * _Time.y;
                return Value(p, period) * 0.65 + Value(p * 2.0, period * 2.0) * 0.35;
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 position = v.positionOS.xyz;
                if (_Wobble != 0) position += v.normalOS * _Wobble * (Pattern(v.uv) - 0.5);
                VertexPositionInputs p = GetVertexPositionInputs(position);
                o.positionCS = p.positionCS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.viewWS = GetWorldSpaceViewDir(p.positionWS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float a = _Color.a;
                if (_Soft != 0)
                {
                    float facing = saturate(dot(normalize(i.normalWS), normalize(i.viewWS)));
                    a *= pow(_Soft > 0 ? facing : 1.0 - facing, abs(_Soft));
                }
                if (_Edge > 0) a *= pow(saturate(1.0 - abs(i.uv.y * 2.0 - 1.0)), _Edge);
                if (_Noise > 0) a *= lerp(1.0, smoothstep(0.3, 0.7, Pattern(i.uv)) * 1.8, _Noise);
                return half4(_Color.rgb * _Intensity, saturate(a * _Fade));
            }
            ENDHLSL
        }
    }
}
