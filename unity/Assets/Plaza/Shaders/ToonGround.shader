// 島の地面のトゥーンシェーダー（URP）
// 頂点の色で塗り分ける（R = 砂、G = 森の地面、B = 海の浜）。坂が急な所は岩（高さでしま模様）
// 値は頂点のあいだでなめらかにつながるので、草と砂の境目が曲線になる
Shader "Plaza/ToonGround"
{
    Properties
    {
        _GrassColor ("Grass（草）", Color) = (0.52, 0.85, 0.34, 1)
        [IntRange] _GrassPattern ("Grass Pattern（草の柄 0なし 1ふさ 2まだら 3しま 4小花 5まぜ 6三角 7三角ざらざら 8三つ葉 9濃淡三角 10三角まだら 11千鳥 12上下交互 13少し回す 14大小交互 15三角の花 16斜め列 17ゆらぎ千鳥 18同じ傾き 19むれ 20大1小2 21流れ 22色のかたまり）", Range(0, 22)) = 9
        _PatternScale ("Pattern Scale（柄の大きさ）", Range(0.3, 3)) = 1
        _GrassDark ("Grass Dark（柄の濃い緑）", Color) = (0.42, 0.74, 0.30, 1)
        _GrassLight ("Grass Light（柄の明るい緑）", Color) = (0.62, 0.91, 0.42, 1)
        _PatternDensity ("Pattern Density（三角・三つ葉の多さ）", Range(0.5, 2.5)) = 1.6
        _YellowColor ("Yellow（黄色の三角）", Color) = (0.97, 0.88, 0.36, 1)
        _RedColor ("Red（赤の三角）", Color) = (0.93, 0.42, 0.36, 1)
        _YellowRatio ("Yellow Ratio（黄色の割合）", Range(0, 0.6)) = 0.12
        _RedRatio ("Red Ratio（赤の割合）", Range(0, 0.6)) = 0.05
        _FlowerColor ("Flower（小花の色）", Color) = (1, 1, 1, 1)
        _FlowerCenter ("Flower Center（小花のまん中）", Color) = (1, 0.82, 0.25, 1)
        _SandColor ("Sand（砂）", Color) = (0.99, 0.88, 0.62, 1)
        _WetSandColor ("Wet Sand（濡れた砂）", Color) = (0.86, 0.70, 0.50, 1)
        _WetLevel ("Wet Level（濡れはじめる高さ m。海面は -0.4）", Float) = -0.16
        _WetWave ("Wet Wave（濡れた境目が寄せては返す幅 m）", Range(0, 0.15)) = 0.05
        _SandGrain ("Sand Grain（砂粒の強さ）", Range(0, 1)) = 0.6
        _StarfishAmount ("Starfish Amount（ヒトデの多さ）", Range(0, 1)) = 0.35
        _StarfishSize ("Starfish Size（ヒトデの大きさ m）", Range(0.05, 0.5)) = 0.2
        _ForestColor ("Forest Floor（崖の上の地面）", Color) = (0.36, 0.66, 0.32, 1)
        _RockColor ("Rock（岩）", Color) = (0.74, 0.62, 0.55, 1)
        _RockDarkColor ("Rock Dark（岩のしま）", Color) = (0.60, 0.48, 0.44, 1)
        _RockSlope ("Rock Slope（岩になる急さ。小さいほど岩が少ない）", Range(0.3, 0.95)) = 0.78
        _EdgeWobble ("Edge Wobble（境目のくねくね）", Range(0, 0.3)) = 0.08
        _ShadeColor ("Shade Color（影の色）", Color) = (0.68, 0.64, 0.84, 1)
        _ShadeStep ("Shade Step", Range(0, 1)) = 0.45
        _ShadeSoftness ("Shade Softness", Range(0.001, 0.3)) = 0.02
        _OutlineColor ("Outline Color", Color) = (0.18, 0.12, 0.12, 1)
        _OutlineWidth ("Outline Width", Range(0, 0.2)) = 0.03
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _GrassColor;
            float _GrassPattern;
            float _PatternScale;
            float4 _GrassDark;
            float4 _GrassLight;
            float _PatternDensity;
            float4 _YellowColor;
            float4 _RedColor;
            float _YellowRatio;
            float _RedRatio;
            float4 _FlowerColor;
            float4 _FlowerCenter;
            float4 _SandColor;
            float4 _WetSandColor;
            float _WetLevel;
            float _WetWave;
            float _SandGrain;
            float _StarfishAmount;
            float _StarfishSize;
            float4 _ForestColor;
            float4 _RockColor;
            float4 _RockDarkColor;
            float _RockSlope;
            float _EdgeWobble;
            float4 _ShadeColor;
            float _ShadeStep;
            float _ShadeSoftness;
            float4 _OutlineColor;
            float _OutlineWidth;
        CBUFFER_END

        // ---- 草の柄（地面の上から見た位置 p で決める。画像は使わない） ----
        float2 Hash2(float2 p)
        {
            p = float2(dot(p, float2(127.1, 311.7)), dot(p, float2(269.5, 183.3)));
            return frac(sin(p) * 43758.5453);
        }
        float ValueNoise(float2 p)
        {
            float2 i = floor(p), f = frac(p);
            float2 u = f * f * (3 - 2 * f);
            return lerp(lerp(Hash2(i).x, Hash2(i + float2(1, 0)).x, u.x),
                        lerp(Hash2(i + float2(0, 1)).x, Hash2(i + 1).x, u.x), u.y);
        }
        float SegDist(float2 p, float2 a, float2 b)
        {
            float2 pa = p - a, ba = b - a;
            return length(pa - ba * saturate(dot(pa, ba) / dot(ba, ba)));
        }
        // 草のふさ（3 本の葉の形）。cell = 並べる間隔 m
        float Tufts(float2 p, float cell, float density)
        {
            float2 g = floor(p / cell), f = frac(p / cell);
            float mark = 0;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y);
                float2 h = Hash2(g + o);
                if (frac(h.x * 7.31 + h.y * 3.17) > density) continue;
                float2 q = (f - o - (0.2 + 0.6 * h)) * cell / 0.45;      // ふさ 1 つ = 0.45m
                float d = min(SegDist(q, float2(-0.2, -0.3), float2(-0.45, 0.35)),
                          min(SegDist(q, float2(0.0, -0.3), float2(0.0, 0.55)),
                              SegDist(q, float2(0.2, -0.3), float2(0.45, 0.35))));
                mark = max(mark, step(d, 0.09));
            }
            return mark;
        }
        // 小花（5 枚の花びら）。戻り値 x = 花びら、y = まん中
        float2 Flowers(float2 p, float cell, float density)
        {
            float2 g = floor(p / cell), f = frac(p / cell);
            float2 mark = 0;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y);
                float2 h = Hash2(g + o + 17.0);
                if (frac(h.x * 5.13 + h.y * 9.71) > density) continue;
                float2 q = (f - o - (0.2 + 0.6 * h)) * cell;
                float r = length(q), a = atan2(q.y, q.x) + h.x * 6.28;
                mark.x = max(mark.x, step(r, 0.15 * (0.7 + 0.3 * cos(5 * a))));
                mark.y = max(mark.y, step(r, 0.05));
            }
            return mark;
        }
        // 三角（正三角形。r = 辺の長さの半分）までの距離。中はマイナス
        float SdTri(float2 p, float r)
        {
            const float k = 1.7320508;
            p.x = abs(p.x) - r;
            p.y = p.y + r / k;
            if (p.x + k * p.y > 0) p = float2(p.x - k * p.y, -k * p.x - p.y) * 0.5;
            p.x -= clamp(p.x, -2 * r, 0);
            return -length(p) * sign(p.y);
        }
        // 小さな形をばらばらの向きでちらす。shape 0 = 三角、1 = 三つ葉。戻り値 x = 形の中か、y = 形ごとの乱数
        float2 Scatter(float2 p, float cell, float density, float size, int shape)
        {
            float2 g = floor(p / cell), f = frac(p / cell);
            float2 res = 0;
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y);
                float2 h = Hash2(g + o + 5.0), h2 = Hash2(g + o + 31.0);
                if (h2.x > density) continue;
                float2 q = (f - o - (0.15 + 0.7 * h)) * cell;
                float a = h2.y * 6.2832, s = sin(a), c = cos(a);
                q = float2(c * q.x - s * q.y, s * q.x + c * q.y);
                float sz = size * (0.7 + 0.6 * frac(h.x * 13.7));
                float d;
                if (shape == 0) d = SdTri(q, sz * 0.5);
                else
                {
                    d = 1e5;
                    for (int k = 0; k < 3; k++)
                    {
                        float ang = k * 2.0944 + 1.5708;
                        d = min(d, length(q - float2(cos(ang), sin(ang)) * sz * 0.3) - sz * 0.28);
                    }
                }
                if (d < 0) res = float2(1, frac(h.y * 17.3));
            }
            return res;
        }

        // 規則ただしく並べた三角。shift = 段ごとのずらし（0.5 で千鳥、0.25 で斜めの列）
        // mode：0 上向き、1 上下交互、2 少しずつ回す、3 大小交互、4 三角 4 つの花
        // 戻り値 x = 三角の中か、y = 色のリズム（列と段から決める）
        float2 Lattice(float2 p, float2 cell, float shift, float size, int mode)
        {
            float row = floor(p.y / cell.y);
            float off = frac(row * shift) * cell.x;
            float col = floor((p.x - off) / cell.x);
            float2 q = p - float2((col + 0.5) * cell.x + off, (row + 0.5) * cell.y);
            float tone = (fmod(abs(col * 2 + row * 3), 9) + 0.5) / 9;
            float odd = fmod(abs(col + row), 2);
            float d;
            if (mode == 4)
            {
                d = 1e5;
                for (int k = 0; k < 4; k++)                    // 上下左右を向いた小さな三角 4 つ（花の形）
                {
                    float ang = k * 1.5708 + 1.5708;
                    float2 r = q - float2(cos(ang), sin(ang)) * size * 0.3;
                    float a = ang - 1.5708, s = sin(a), c = cos(a);
                    d = min(d, SdTri(float2(c * r.x + s * r.y, -s * r.x + c * r.y), size * 0.18));
                }
            }
            else
            {
                float a = 0, sz = size;
                if (mode == 1 && odd > 0.5) a = 3.14159;
                if (mode == 2) a = (Hash2(float2(col, row)).x - 0.5) * 0.5;
                if (mode == 3 && odd > 0.5) sz *= 0.55;
                float s = sin(a), c = cos(a);
                d = SdTri(float2(c * q.x + s * q.y, -s * q.x + c * q.y), sz * 0.5);
            }
            return float2(step(d, 0), tone);
        }

        // 規則とゆらぎのあいだ（アシンメトリ）。格子に並べてから、位置・向き・大きさを少しずつずらす
        // jitter = 位置のずれ、tilt = みんな同じ向きに傾ける角度、rotJit / sizeJit = 向き・大きさのばらつき
        // mode：0 ふつう、1 大きい三角＋右上に小さい三角 2 つ、2 むれ（ある所に集まる）、3 流れ（向きがゆっくり変わる）、4 色のかたまり
        float2 Semi(float2 p, float2 cell, float shift, float jitter, float tilt, float rotJit, float sizeJit, float size, int mode)
        {
            float2 res = 0;
            float row0 = floor(p.y / cell.y);
            for (int y = -1; y <= 1; y++)
            {
                float row = row0 + y;
                float off = frac(row * shift) * cell.x;
                float col0 = floor((p.x - off) / cell.x);
                for (int x = -1; x <= 1; x++)
                {
                    float col = col0 + x;
                    float2 h = Hash2(float2(col, row) + 3.7), h2 = Hash2(float2(col, row) + 51.3);
                    float2 center = float2((col + 0.5) * cell.x + off, (row + 0.5) * cell.y) + (h - 0.5) * jitter * cell;
                    if (mode == 2 && ValueNoise(center * 0.4) + (h.x - 0.5) * 0.3 < 0.42) continue;
                    float sz = size * (1 + (h2.x - 0.5) * 2 * sizeJit);
                    float a = tilt + (h2.y - 0.5) * 2 * rotJit;
                    if (mode == 3) a = tilt + (ValueNoise(center * 0.35) - 0.5) * 2.2;
                    float2 q = p - center;
                    float s = sin(a), c = cos(a);
                    float2 r = float2(c * q.x + s * q.y, -s * q.x + c * q.y);
                    float d = SdTri(r, sz * 0.5);
                    if (mode == 1)
                        d = min(d, min(SdTri(r - float2(sz * 0.85, sz * 0.35), sz * 0.22),
                                       SdTri(r - float2(sz * 0.55, -sz * 0.55), sz * 0.17)));
                    float tone = frac(h.y * 17.3 + h2.x * 3.1);
                    if (mode == 4) tone = saturate((ValueNoise(center * 0.3) - 0.3) * 2) + step(0.5, h.x) * 0.5;
                    if (d < 0) res = float2(1, tone);
                }
            }
            return res;
        }

        // ---- 浜 ----
        // 5 本足の星（ヒトデ）までの距離。r = 足の長さ、rf = 足の太さ（小さいほど細い）
        float SdStar5(float2 p, float r, float rf)
        {
            const float2 k1 = float2(0.809016994, -0.587785252);
            const float2 k2 = float2(-k1.x, k1.y);
            p.x = abs(p.x);
            p -= 2.0 * max(dot(k1, p), 0.0) * k1;
            p -= 2.0 * max(dot(k2, p), 0.0) * k2;
            p.x = abs(p.x);
            p.y -= r;
            float2 ba = rf * float2(-k1.y, k1.x) - float2(0, 1);
            float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
            return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
        }

        // 砂の色：海に近い（低い）ほど濡れて濃くなる。砂粒とヒトデも描く。h = 島の原点からの高さ
        float3 SandPattern(float2 p, float h, float viewDist, float seaBeach)
        {
            float t = _Time.y;
            float fine = saturate(1 - (viewDist - 20) / 25);

            // 濡れた砂：2 段階。境目は波に合わせてゆっくり上がったり下がったりする
            float level = _WetLevel + sin(t * 0.7 + p.x * 0.08 + p.y * 0.05) * _WetWave;
            float3 c = _SandColor.rgb;
            c = lerp(c, lerp(_SandColor.rgb, _WetSandColor.rgb, 0.45), step(h, level + 0.08));
            c = lerp(c, _WetSandColor.rgb, step(h, level));
            float edge = step(abs(h - level), 0.006);                     // 波が引いたあとの白い線
            c = lerp(c, float3(1, 1, 1), edge * 0.5);

            // 砂粒：細かい点を明るく・暗く
            float2 g = floor(p / 0.05);
            float2 hg = Hash2(g + 91.0);
            float2 gp = frac(p / 0.05) - 0.3 - hg * 0.4;
            float dot1 = step(length(gp), 0.26) * step(0.4, hg.x);
            c *= 1 + (hg.y > 0.45 ? 0.12 : -0.16) * dot1 * _SandGrain * fine;

            // ヒトデ：ばらばらに、ときどき（水の中と、濡れすぎた所には置かない）
            float cell = 1.8;
            float2 sg = floor(p / cell), sf = frac(p / cell);
            for (int y = -1; y <= 1; y++)
            for (int x = -1; x <= 1; x++)
            {
                float2 o = float2(x, y);
                float2 hh = Hash2(sg + o + 47.0), h2 = Hash2(sg + o + 83.0);
                if (h2.x > _StarfishAmount * step(0.5, seaBeach)) continue;   // ヒトデは海の浜だけ
                float2 q = (sf - o - (0.15 + 0.7 * hh)) * cell;
                float a = h2.y * 6.2832, s = sin(a), co = cos(a);
                q = float2(co * q.x + s * q.y, -s * q.x + co * q.y);
                float size = _StarfishSize * (0.8 + 0.4 * hh.x);
                float d = SdStar5(q, size, 0.55) - 0.015;                  // 少し丸くする
                float3 star = c * 1.06;                                     // 砂と同じ色（少しだけ明るく）
                float inside = step(d, 0) * step(-0.35, h) * fine;
                c = lerp(c, c * 0.8, inside * step(-0.015, d));               // ふちを少し濃く
                c = lerp(c, star, inside * step(d, -0.015));
                c = lerp(c, star * 1.04, inside * step(length(q), size * 0.18)); // まん中をふくらんだように明るく
            }
            return c;
        }

        // 形ごとの乱数で、ときどき赤や黄色にする
        float3 Accent(float3 baseColor, float tone)
        {
            if (tone < _RedRatio) return _RedColor.rgb;
            if (tone < _RedRatio + _YellowRatio) return _YellowColor.rgb;
            return baseColor;
        }

        float3 GrassPattern(float3 grass, float2 p, float viewDist)
        {
            int kind = (int)_GrassPattern;
            if (kind == 0) return grass;
            p /= _PatternScale;
            float fine = saturate(1 - (viewDist - 25) / 30);              // 遠くの細かい柄はうすくして、ちらつきを防ぐ
            float3 c = grass;
            if (kind == 2 || kind == 5)                                    // まだら
            {
                float n = ValueNoise(p * 0.15) * 0.65 + ValueNoise(p * 0.45) * 0.35;
                c = lerp(c, _GrassDark.rgb, step(0.62, n));
                c = lerp(c, _GrassLight.rgb, step(n, 0.33));
            }
            if (kind == 3)                                                 // しま（芝刈りのあと）
            {
                float s = frac((p.x + sin(p.y * 0.15) * 0.8) / 3.0);
                c = lerp(_GrassLight.rgb, grass, step(0.5, s));
            }
            if (kind == 1 || kind == 5)                                    // ふさ
                c = lerp(c, _GrassDark.rgb, Tufts(p, kind == 1 ? 1.1 : 1.5, kind == 1 ? 0.75 : 0.45) * fine);
            if (kind == 4 || kind == 5)                                    // 小花
            {
                float2 fl = Flowers(p, kind == 4 ? 1.0 : 1.6, kind == 4 ? 0.55 : 0.35) * fine;
                c = lerp(c, _FlowerColor.rgb, fl.x);
                c = lerp(c, _FlowerCenter.rgb, fl.y);
            }
            if (kind == 10)                                                // 三角＋うすいまだら
            {
                float n = ValueNoise(p * 0.15) * 0.65 + ValueNoise(p * 0.45) * 0.35;
                c = lerp(c, lerp(grass, _GrassDark.rgb, 0.6), step(0.62, n));
            }
            float dens = 1.0 / _PatternDensity;                            // 多いほど、並べる間隔をつめる
            if (kind == 6 || kind == 7 || kind == 10)                      // 三角ちらし
            {
                float2 s = Scatter(p, 0.5 * dens, 0.8, 0.24, 0);
                c = lerp(c, Accent(_GrassLight.rgb, s.y), s.x * fine);
            }
            if (kind == 8)                                                 // 三つ葉
            {
                float2 s = Scatter(p, 0.55 * dens, 0.7, 0.3, 1);
                c = lerp(c, Accent(_GrassLight.rgb, s.y), s.x * fine);
            }
            if (kind == 9)                                                 // 明るい三角と濃い三角
            {
                float2 s = Scatter(p, 0.45 * dens, 0.85, 0.24, 0);
                float3 tri = frac(s.y * 7.31) < 0.5 ? _GrassLight.rgb : lerp(grass, _GrassDark.rgb, 0.7);
                c = lerp(c, Accent(tri, s.y), s.x * fine);
            }
            if (kind >= 11 && kind <= 16)                                  // 規則ただしい三角
            {
                float2 k2 = 1.4 / _PatternDensity;
                float2 s = kind == 11 ? Lattice(p, float2(0.5, 0.45) * k2, 0.5, 0.24, 0)
                         : kind == 12 ? Lattice(p, float2(0.32, 0.45) * k2, 0.0, 0.26, 1)
                         : kind == 13 ? Lattice(p, float2(0.5, 0.43) * k2, 0.5, 0.24, 2)
                         : kind == 14 ? Lattice(p, float2(0.45, 0.45) * k2, 0.5, 0.28, 3)
                         : kind == 15 ? Lattice(p, float2(0.8, 0.7) * k2, 0.5, 0.5, 4)
                         :              Lattice(p, float2(0.5, 0.42) * k2, 0.25, 0.22, 0);
                c = lerp(c, Accent(_GrassLight.rgb, s.y), s.x * fine);
            }
            if (kind >= 17 && kind <= 22)                                  // 規則＋ゆらぎ
            {
                float k3 = 1.4 / _PatternDensity;
                float2 s = kind == 17 ? Semi(p, float2(0.5, 0.45) * k3, 0.5, 0.35, 0.0, 0.35, 0.2, 0.24, 0)
                         : kind == 18 ? Semi(p, float2(0.48, 0.42) * k3, 0.618, 0.2, 0.26, 0.12, 0.25, 0.24, 0)
                         : kind == 19 ? Semi(p, float2(0.4, 0.36) * k3, 0.5, 0.5, 0.0, 0.5, 0.3, 0.22, 2)
                         : kind == 20 ? Semi(p, float2(0.75, 0.65) * k3, 0.5, 0.3, 0.2, 0.15, 0.15, 0.26, 1)
                         : kind == 21 ? Semi(p, float2(0.45, 0.4) * k3, 0.5, 0.3, 0.0, 0.0, 0.2, 0.24, 3)
                         :              Semi(p, float2(0.5, 0.45) * k3, 0.5, 0.35, 0.0, 0.35, 0.2, 0.24, 4);
                c = lerp(c, Accent(_GrassLight.rgb, s.y), s.x * fine);
            }
            if (kind == 7)                                                 // ざらざら（細かい点の明るさのばらつき）
                c *= 1 + (Hash2(floor(p / 0.05)).x - 0.5) * 0.1 * fine;
            return c;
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
                float4 color : COLOR;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 color : TEXCOORD2;
                float fogFactor : TEXCOORD3;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.color = input.color;
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float3 n = normalize(input.normalWS);
                float3 p = input.positionWS;
                float wobble = (sin(p.x * 1.3 + p.z * 0.4) * sin(p.z * 1.1 - p.x * 0.3)) * _EdgeWobble;

                float3 grassPat = GrassPattern(_GrassColor.rgb, p.xz, distance(p, GetCameraPositionWS()));
                float3 albedo = grassPat;
                float3 forestPat = saturate(_ForestColor.rgb + (grassPat - _GrassColor.rgb) * 0.85);   // 森の地面も同じ柄（濃い緑にずらす）
                float height = p.y - UNITY_MATRIX_M._m13;                       // 島の原点からの高さ
                float3 sand = SandPattern(p.xz, height, distance(p, GetCameraPositionWS()), input.color.b);
                albedo = lerp(albedo, sand, step(0.5, input.color.r + wobble));
                albedo = lerp(albedo, forestPat, step(0.5, input.color.g + wobble));
                float rockStripe = step(0.5, frac(p.y / 3.2 + sin(p.x * 0.3) * 0.08));
                float3 rock = lerp(_RockColor.rgb, _RockDarkColor.rgb, rockStripe);
                albedo = lerp(albedo, rock, step(n.y, _RockSlope));

                Light light = GetMainLight(TransformWorldToShadowCoord(p));
                float ndl = dot(n, light.direction) * 0.5 + 0.5;
                float lit = smoothstep(_ShadeStep - _ShadeSoftness, _ShadeStep + _ShadeSoftness,
                                       ndl * lerp(0.4, 1.0, light.shadowAttenuation));
                float3 tint = light.color / max(max(light.color.r, light.color.g), max(light.color.b, 0.001));
                float3 color = albedo * lerp(_ShadeColor.rgb, 1.0, lit) * lerp(1.0, tint, 0.3);
                color += albedo * saturate(SampleSH(n)) * 0.1;
                color = MixFog(color, input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float fogFactor : TEXCOORD0; };

            Varyings vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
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

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };

            float4 vert(Attributes input) : SV_POSITION
            {
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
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

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float4 positionOS : POSITION) : SV_POSITION { return TransformObjectToHClip(positionOS.xyz); }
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
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes input)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return o;
            }
            half4 frag(Varyings input) : SV_Target { return half4(normalize(input.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
