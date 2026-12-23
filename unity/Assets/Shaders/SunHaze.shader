// 靄の中の日。空の内側に巻いた筒に描き、背景の色と雲の上へ加算する。
//
// 朝靄の帯の空はカメラの塗り潰しの一色と雲の板でできていて、どちらを向いても同じ白だった。
// 靄は日の方ほど明るく日の色に光るので、その分をここで加える。広い光は畑の靄（Wheat.shader）と同じ式で、
// 畑が靄に溶けていく先と空が同じ色で繋がる。日の円は靄を透かした淡い円で、縁のまわりに狭い光を付ける。
// 稜線や木や家は先に深度を書いているので、日はその後ろに隠れる
Shader "HalfAware/SunHaze"
{
    Properties
    {
        // どれもリニアの値。空へそのまま加える
        _SunHaze ("広い光", Vector) = (0, 0, 0, 0)
        _Core ("日のまわりの狭い光", Vector) = (0, 0, 0, 0)
        _Disc ("日の円", Vector) = (0, 0, 0, 0)
        // 円の半径。度。本物の 0.27 度では 1 画素になる
        _Size ("円の半径。度", Range(0.2, 3)) = 1.1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-40" }

        Pass
        {
            Name "SunHaze"
            Blend One One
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
                float disc = smoothstep(edge - (1.0 - edge) * 0.35, edge + (1.0 - edge) * 0.35, d);
                float3 col = _SunHaze.rgb * HaSunward(look, sun) + _Core.rgb * pow(d, 110.0) + _Disc.rgb * disc;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
