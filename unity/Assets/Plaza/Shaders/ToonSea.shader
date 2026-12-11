// 海と湖のトゥーンシェーダー（URP）
// ・水面が大きくうねる
// ・岸に近いほど明るい色になり、波打ち際に白い泡の線が寄せては返す
// ・水面にキラキラの線が流れる
// ・（湖など）「〜」の波の線が、風の向きへ流れながら、のびて現れ、ちぢんで消える
// ・（湖など）風の向きに、小さなさざ波の印が流れる（Tools > Plaza > 風を置く の風に合わせる）
// 岸への近さは、Blender で頂点の色（赤）に入れてある（1 = 波打ち際、0 = 沖）。スクリプトはいらない。
Shader "Plaza/ToonSea"
{
    Properties
    {
        _DeepColor ("Deep Color（沖の色）", Color) = (0.16, 0.52, 0.90, 1)
        _ShallowColor ("Shallow Color（浅い所の色）", Color) = (0.38, 0.84, 0.95, 1)
        _FoamColor ("Foam Color（泡の色）", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade Color（影の色）", Color) = (0.70, 0.75, 0.92, 1)
        _WaveHeight ("Wave Height（うねりの高さ m）", Range(0, 0.5)) = 0.12
        _WaveSpeed ("Wave Speed（うねりの速さ）", Float) = 1
        _FoamSpeed ("Foam Speed（泡が寄せる速さ）", Float) = 0.35
        _FoamLines ("Foam Lines（泡の線の数）", Float) = 2.5
        _Sparkle ("Sparkle（キラキラの量）", Range(0, 1)) = 0.5
        _Ripples ("Ripples（波の線の量。0 = なし）", Range(0, 1)) = 0
        _RippleSize ("Ripple Size（波の線の間かく m）", Range(1, 8)) = 3.5
        _RippleColor ("Ripple Color（波の線の色）", Color) = (0.86, 0.97, 1, 1)
        _Wavelets ("Wavelets（風のさざ波の量。0 = なし）", Range(0, 1)) = 0
        _Alpha ("Alpha（水の濃さ。1 = 透けない。岸の近くはもっと透ける）", Range(0, 1)) = 1
        [HideInInspector] _SrcBlend ("", Float) = 1
        [HideInInspector] _DstBlend ("", Float) = 0
        [HideInInspector] _ZWrite ("", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _DeepColor;
            float4 _ShallowColor;
            float4 _FoamColor;
            float4 _ShadeColor;
            float _WaveHeight;
            float _WaveSpeed;
            float _FoamSpeed;
            float _FoamLines;
            float _Sparkle;
            float _Ripples;
            float _RippleSize;
            float4 _RippleColor;
            float _Wavelets;
            float _Alpha;
        CBUFFER_END
        float4 _PlazaWind;   // 風（PlazaWind.cs が入れる。xy = 向き、z = 強さ、w = 突風）

        // うねり（岸の近くは小さくして、砂浜からはみ出さないようにする）
        float3 MoveSea(float3 positionWS, float shore)
        {
            float t = _Time.y * _WaveSpeed;
            float w = sin(positionWS.x * 0.25 + t) * cos(positionWS.z * 0.2 + t * 0.8)
                    + 0.5 * sin((positionWS.x + positionWS.z) * 0.45 - t * 1.3);
            positionWS.y += w * _WaveHeight * (1.0 - shore * 0.85);
            return positionWS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend]     // 湖は半透明（取り込みで設定）。海は不透明のまま
            ZWrite [_ZWrite]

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
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float shore : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = MoveSea(TransformObjectToWorld(input.positionOS.xyz), input.color.r);
                o.positionCS = TransformWorldToHClip(positionWS);
                o.positionWS = positionWS;
                o.shore = input.color.r;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float2 SeaHash2(float2 p)
            {
                p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
                return frac(sin(p) * 43758.5453);
            }

            // 波の線：「〜」の形の短い線が、風の向きへゆっくり流れる。のびて現れ、ちぢんで消える
            //         2 本ずつ（長い線と、少し後ろの短い線）で、マンガの波のように見せる
            float WaveLines(float2 p, float t)
            {
                float2 dir = _PlazaWind.xy;
                if (dot(dir, dir) > 1e-4) dir = normalize(dir); else dir = float2(0.8, 0.6);
                float2 side = float2(-dir.y, dir.x);
                float2 cellSize = float2(_RippleSize * 1.5, _RippleSize * 0.85);
                float2 q = float2(dot(p, side), dot(p, dir) - t * 0.22) / cellSize;
                q.x += floor(q.y) * 0.5;                                     // 段ごとに半分ずらす（並びがそろわないように）
                float2 id = floor(q);
                float2 h = SeaHash2(id + 1.3);
                float tt = t / (3.2 + h.x * 2.0) + h.y * 9.0;
                float life = frac(tt);                                       // 0 → 1 で 1 回
                float alive = step(SeaHash2(id + floor(tt) * 13.7).x, 0.5 * _Ripples);
                float2 g = (frac(q) - 0.5) * cellSize;                       // ます目の中の位置 m（x = 横、y = 風の向き）
                g.y -= (h.y - 0.5) * cellSize.y * 0.35;
                g.x -= (h.x - 0.5) * cellSize.x * 0.25 + (life - 0.5) * cellSize.x * 0.12;
                float grow = sin(life * PI);                                 // のびて、ちぢむ
                float halfLen = cellSize.x * 0.3 * grow;
                float k = 2.0 * PI / (cellSize.x * 0.6);                    // 線 1 本で 1 回うねる（〜）
                float wave = 0.13 * sin(g.x * k + t * 1.6 + h.x * 6.0);
                float w = 0.03 + 0.015 * grow;                              // 線の太さ m
                float line1 = step(abs(g.y - wave), w) * step(abs(g.x), halfLen);
                float wave2 = 0.1 * sin((g.x + 0.3) * k + t * 1.6 + h.x * 6.0);
                float line2 = step(abs(g.y + 0.3 - wave2), w * 0.8) * step(abs(g.x + 0.25), halfLen * 0.5);
                return saturate(line1 + line2) * alive;
            }
            // 風のさざ波：風の向きに流れる小さなアーチの印。ときどき消えては現れる
            float Wavelets(float2 p, float t)
            {
                float2 dir = _PlazaWind.xy;
                float strength = 0.5;
                if (dot(dir, dir) > 1e-4) { dir = normalize(dir); strength = saturate(_PlazaWind.z) * (0.7 + 0.3 * _PlazaWind.w); }
                else dir = float2(0.8, 0.6);
                float2 side = float2(-dir.y, dir.x);
                float2 cellSize = float2(1.5, 1.0);
                float2 q = float2(dot(p, side), dot(p, dir) - t * (0.3 + 0.6 * strength)) / cellSize;
                float2 id = floor(q);
                float2 h = SeaHash2(id + 3.7);
                float2 g = (frac(q) - 0.5 - (h - 0.5) * 0.35) * cellSize;   // ます目の中の位置 m
                float blink = step(frac(t * 0.22 + h.x * 5.0), 0.65);       // ときどき消える
                float on = step(h.y, (0.25 + 0.35 * strength) * _Wavelets) * blink;
                float arch = g.y - (0.08 - 0.9 * g.x * g.x);                  // へ の字の小さなアーチ
                return step(abs(arch), 0.02) * step(abs(g.x), 0.28) * on;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float t = _Time.y;
                float2 p = input.positionWS.xz;
                float wobble = sin(p.x * 0.7 + t * 0.9) * 0.04 + sin(p.y * 0.9 - t * 0.7) * 0.04;
                float shore = saturate(input.shore + wobble);

                // 色：沖 → 浅い所（2 段階にパキッと分ける）
                float3 color = lerp(_DeepColor.rgb, _ShallowColor.rgb, step(0.45, shore));

                // 波打ち際の泡：いつも白い帯 ＋ 沖から寄せてくる線
                float edge = step(0.9, shore);
                float lines = step(0.86, frac(shore * _FoamLines - t * _FoamSpeed)) * step(0.3, shore);
                float foam = saturate(edge + lines);

                // キラキラ：水面を流れる短い線
                float glint = sin(p.x * 0.9 + sin(p.y * 0.35 + t * 0.6) * 2.0 + t * 1.2) * sin(p.y * 1.7 - t * 0.5);
                float sparkle = step(0.93, glint) * _Sparkle * (1.0 - foam);

                // 波紋とさざ波（遠くはちらつくので消す。泡の上には出さない）
                float near = saturate(1.0 - (distance(input.positionWS, GetCameraPositionWS()) - 25.0) / 15.0);
                float rip = 0;
                if (_Ripples > 0) rip = WaveLines(p, t);
                if (_Wavelets > 0) rip = max(rip, Wavelets(p, t) * 0.8);
                rip *= near * (1.0 - foam) * step(shore, 0.85);

                color = lerp(color, _FoamColor.rgb, foam);
                color = lerp(color, _RippleColor.rgb, rip * 0.85);
                color = lerp(color, _FoamColor.rgb, sparkle * 0.7);

                // 崖や木の影を受ける
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                color *= lerp(_ShadeColor.rgb, 1.0, step(0.5, light.shadowAttenuation));
                color += _ShallowColor.rgb * saturate(SampleSH(float3(0, 1, 0))) * 0.05;

                color = MixFog(color, input.fogFactor);
                // 透け具合：岸の近くほど透けて、泡・波紋・キラキラは白くはっきり
                float alpha = _Alpha * lerp(1.0, 0.6, saturate(input.shore));
                alpha = max(alpha, max(foam, max(rip, sparkle)));
                return half4(color, alpha);
            }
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
                float4 color : COLOR;
            };

            float4 vert(Attributes input) : SV_POSITION
            {
                return TransformWorldToHClip(MoveSea(TransformObjectToWorld(input.positionOS.xyz), input.color.r));
            }

            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
