// ルームミラーの鏡面。後ろの窓の外を式で描く。値は RearGlass.cs が渡す。
//
// 下から、座席の背と頭当ての影、後ろの窓の中の道と地面、空。街灯は左右の列が消失点へ去っていく。
// 鏡は下を向いているので、映る半分は座席になる（独白の「角度が悪くて、自分の顔は映らない」）。
// 光は受けない。夜でも窓の外だけが淡く見え、車内は影のまま残る
Shader "HalfAware/RearGlass"
{
    Properties
    {
        _Sky ("空", Color) = (0.10, 0.10, 0.12, 1)
        _Ground ("地面", Color) = (0.05, 0.05, 0.06, 1)
        // 灯りの色。リニア。xyz のみ
        _Hue ("灯りの色", Vector) = (0, 0, 0, 0)
        // 進んだ余り・間隔・道の真ん中からの距離・目からの高さ。どれも m
        _Row ("灯りの列", Vector) = (0, 36, 3.4, 5.2)
        _Wet ("路面の筋", Range(0, 1)) = 0
        // 鏡が返す光の割合。防眩の鏡は暗い
        _Return ("返す割合", Range(0, 1)) = 0.72
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "RearGlass"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Sky;
                half4 _Ground;
                float4 _Hue;
                float4 _Row;
                half _Wet;
                half _Return;
            CBUFFER_END

            // 鏡の縦横の比（0.286 × 0.082 m）
            #define ASPECT 3.49

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                return o;
            }

            // 角の丸い四角の中なら 1
            half Slab(float2 p, float2 centre, float2 size, float corner)
            {
                float2 q = abs(p - centre) - size + corner;
                float d = length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - corner;
                return 1.0 - smoothstep(-0.006, 0.006, d);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 縦を 1、横を ASPECT とする座標。消失点は窓の真ん中より少し上
                float2 p = float2((i.uv.x - 0.5) * ASPECT, i.uv.y);
                float2 q = p - float2(0.0, 0.66);

                half3 col = q.y > 0.0 ? _Sky.rgb : _Ground.rgb;
                // 道は消失点から手前（下）へ広がる
                half road = step(abs(q.x), -q.y * 1.5);
                col = lerp(col, _Ground.rgb * 0.62, road);
                // 地平は空へ霞む
                col = lerp(col, _Sky.rgb, 0.7 * exp(-abs(q.y) * 22.0));

                half3 glow = 0;
                for (int k = 0; k < 5; k++)
                {
                    float away = _Row.x + k * _Row.y + 7.0;
                    float2 at = float2(_Row.z, _Row.w * 0.55) * 3.4 / away;
                    float wide = max(0.030, 0.55 / away);
                    float2 d = float2(abs(q.x) - at.x, q.y - at.y);
                    float gain = 1.0 / (1.0 + away * 0.012);
                    glow += gain * exp(-dot(d, d) / (wide * wide));
                    // 濡れた路面に縦へ伸びた映り
                    float2 e = float2(d.x / wide, (q.y + at.y * 0.8) / (wide * 3.5));
                    glow += gain * _Wet * 0.4 * exp(-dot(e, e));
                }
                col += glow * _Hue.rgb;

                // 後ろの窓の外だけを残し、窓枠と座席は影にする
                half pane = Slab(p, float2(0.0, 0.68), float2(1.36, 0.27), 0.07);
                half seat = max(Slab(p, float2(-0.78, 0.18), float2(0.52, 0.30), 0.08), Slab(p, float2(0.78, 0.18), float2(0.52, 0.30), 0.08));
                half head = max(Slab(p, float2(-0.78, 0.55), float2(0.20, 0.10), 0.06), Slab(p, float2(0.78, 0.55), float2(0.20, 0.10), 0.06));
                half3 room = _Sky.rgb * 0.035;
                col = lerp(room, col, pane);
                col = lerp(col, _Sky.rgb * 0.060, seat);
                col = lerp(col, _Sky.rgb * 0.045, head);
                return half4(col * _Return, 1.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
