// 担当：るか。粒（丸い光と、十字のきらめき）。画像は使わない。
Shader "P2Hacks/SkillEffectParticle"
{
    Properties
    {
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend (1=加算)", Float) = 1
        _Star ("Star", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" }
        Pass
        {
            Blend SrcAlpha [_DstBlend]
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _DstBlend, _Star;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv * 2.0 - 1.0;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = abs(i.uv);
                float dot0 = pow(saturate(1.0 - length(i.uv)), 1.3);
                float star = pow(saturate(1.0 - (p.x * 7.0 + p.y)), 2.0) + pow(saturate(1.0 - (p.y * 7.0 + p.x)), 2.0);
                return half4(i.color.rgb, i.color.a * saturate(dot0 * 1.6 + star * _Star));
            }
            ENDHLSL
        }
    }
}
