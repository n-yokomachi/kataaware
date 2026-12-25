// 店の中（ShopInside.cs）。灯りを受けず、絵 × 頂点カラー × _BaseColor で塗り、霧に沈める。
//
// **店の中には灯りを置かない。** 路地裏の一度に見える灯りは上限の手前で、店の数だけ増やせない。
// 吊り灯りと天井の灯りの当たり方は、組み立ての時に頂点カラーへ焼いてある（2 で割った値の平方根なので、二乗して戻す）。
//
// 頂点カラーの α は動かさない割合。1 は止まった物で、人だけが足元から頭へ 1 を下回り、下回ったぶんだけゆっくり揺れる。
// 動きは人物（PersonMotion）と同じく 1 秒 12 こまで刻む
Shader "HalfAware/ShopInside"
{
    Properties
    {
        _BaseMap ("絵", 2D) = "white" {}
        [HDR] _BaseColor ("店の明るさ", Color) = (1, 1, 1, 1)
        _Sway ("人の揺れの幅（m）", Float) = 0.10
        _Cutoff ("抜く境", Range(0, 1)) = 0.4
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            float _Sway;
            half _Cutoff;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
        };

        float3 Swayed(Attributes v)
        {
            float3 p = TransformObjectToWorld(v.positionOS.xyz);
            float much = (1.0 - v.color.a) * _Sway;
            float t = floor(_Time.y * 12.0) / 12.0;
            // 隣の人と揃わないよう、立つ所で遅らせる。体の幅の中では遅れがほとんど変わらない
            float late = dot(p.xz, float2(1.9, 1.3));
            p.x += much * sin(t * 0.9 + late);
            p.z += much * sin(t * 0.63 + late * 1.7);
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "ShopInside"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 color : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(Swayed(v));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.color = v.color.rgb * v.color.rgb * 2.0h;
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half4 t = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                clip(t.a - _Cutoff);
                return half4(MixFog(t.rgb * i.color * _BaseColor.rgb, i.fog), 1.0h);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(Swayed(v));
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                return o;
            }

            half Frag(Varyings i) : SV_Target
            {
                clip(SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).a - _Cutoff);
                return i.positionCS.z;
            }
            ENDHLSL
        }
    }

    Fallback Off
}
