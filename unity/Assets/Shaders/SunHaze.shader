// 靄の中の日。空の内側に巻いた筒に描き、背景の色と雲の上へ重ねる。
//
// 朝靄の帯の空はカメラの塗り潰しの一色と雲の板でできていて、どちらを向いても同じ白だった。
// 靄は日の方ほど明るく日の色に光るので、その分をここで重ねる。広い光は畑の靄（Wheat.shader）と同じ式で、
// 畑が靄に溶けていく先と空が同じ色で繋がる。日の円は靄を透かした淡い円で、縁のまわりに狭い光を付ける。
// 稜線や木や家は先に深度を書いているので、日はその後ろに隠れる。
//
// 空の地平に近い所は、地上の霧と同じ色へ寄せる（_Haze）。空はカメラの塗り潰しの一色なので、
// 寄せないと天頂から地平まで同じ色が続き、霧に溶けた遠い丘との境に色の段が出る
Shader "HalfAware/SunHaze"
{
    Properties
    {
        // どれもリニアの値。広い光の w は、後ろの空を覆い隠す割合
        _SunHaze ("広い光", Vector) = (0, 0, 0, 0)
        _Core ("日のまわりの狭い光", Vector) = (0, 0, 0, 0)
        _Disc ("日の円", Vector) = (0, 0, 0, 0)
        // 円の半径。度。本物の 0.27 度では 1 画素になる
        _Size ("円の半径。度", Range(0.2, 3)) = 1.1
        // rgb は地平の色（リニア）。w は仰角の正弦に掛ける減りの速さで、0 なら寄せない
        _Haze ("地平の色と、上への減りの速さ", Vector) = (0, 0, 0, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" }

        Pass
        {
            Name "SunHaze"
            Blend One OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "SunHaze.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _SunHaze;
                float4 _Core;
                float4 _Disc;
                float4 _Haze;
                float _Size;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                // いちばん奥に描く。カメラの奥行き（エンディングは 400 m）で切られず、遠い稜線の後ろにも回る
            #if UNITY_REVERSED_Z
                o.positionCS.z = o.positionCS.w * 1e-6;
            #else
                o.positionCS.z = o.positionCS.w * (1.0 - 1e-6);
            #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 look = normalize(i.positionWS - _WorldSpaceCameraPos);
                float3 sun = _MainLightPosition.xyz;
                float d = saturate(dot(look, sun));
                float edge = cos(radians(_Size));
                float3 orb = _Disc.rgb * smoothstep(edge - (1.0 - edge) * 0.35, edge + (1.0 - edge) * 0.35, d);
                float3 ring = _Core.rgb * pow(d, 110.0);
                float toward = HaSunward(look, sun);
                // 空（描いてある色）を、地平の色へ寄せてから日の方の靄で覆う。係数を一つにまとめて、残す割合を α で渡す
                float lay = _Haze.w > 0.0 ? exp(-max(look.y, 0.0) * _Haze.w) : 0.0;
                float3 air = HaSunlit(_Haze.rgb * lay, _SunHaze, toward);
                float left = (1.0 - lay) * (1.0 - _SunHaze.w * toward);
                return half4(air + ring + orb, 1.0 - left);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
