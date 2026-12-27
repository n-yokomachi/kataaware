// ルームミラーと扉の鏡の鏡面。後ろの窓の外を式で描く。値は RearGlass.cs が渡す。
//
// 下から、座席の背と頭当ての影、後ろの窓の中の道と地面、空。街灯は左右の列が消失点へ去っていく。
// 道の破線、街灯が路面に落とす光、地面のむらも、走った距離に合わせて後ろへ流れる。
// 市街では、道の両脇に建物の影が立ち、色の違う看板が並んで去っていく。森と並木では、枝が道を覆う。
// 鏡は下を向いているので、映る半分は座席になる（独白の「角度が悪くて、自分の顔は映らない」）。
// 扉の鏡（_View の w が 0）には窓枠と座席を描かず、内側の縁に自分の車の脇腹を描く。
// 光は受けない。夜でも窓の外だけが淡く見え、車内は影のまま残る
Shader "HalfAware/RearGlass"
{
    Properties
    {
        _Sky ("空", Color) = (0.10, 0.10, 0.12, 1)
        _Ground ("地面", Color) = (0.05, 0.05, 0.06, 1)
        // 道の色。a は、脇の地面から寄せた灰色と置き換える割合
        _Road ("道", Color) = (0, 0, 0, 0)
        // 道に覆いかぶさる木立の色。a 0 で、木立は無い
        _Trees ("木立", Color) = (0, 0, 0, 0)
        // 灯りの色。リニア。xyz のみ
        _Hue ("灯りの色", Vector) = (0, 0, 0, 0)
        // 進んだ余り・間隔・道の真ん中からの距離・目からの高さ。どれも m
        _Row ("灯りの列", Vector) = (0, 36, 3.4, 5.2)
        _Wet ("路面の筋", Range(0, 1)) = 0
        // 濃さ・破線の位置・道の左の端の実線の位置。位置は車の芯から右へ m。濃さ 0 で引かない
        _Lines ("白線", Vector) = (0, 1.75, -1.57, 0)
        // 進んだ余り（8 つ分で一回り。路面の破線とむらもこれで流す）・間隔・道の真ん中からの距離・明るさ。明るさ 0 で看板も建物も無い
        _Signs ("看板の列", Vector) = (0, 12, 8, 0)
        // 鏡が返す光の割合。防眩の鏡は暗い
        _Return ("返す割合", Range(0, 1)) = 0.72
        // 鏡の横の縦に対する比・消失点の横（縦を 1 とした長さ。0 が真ん中）・消失点の縦・車内を描くか
        _View ("見え方", Vector) = (3.49, 0, 0.66, 1)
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
                half4 _Road;
                half4 _Trees;
                float4 _Hue;
                float4 _Row;
                float4 _Signs;
                float4 _Lines;
                float4 _View;
                half _Wet;
                half _Return;
            CBUFFER_END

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

            // 路面の上の、目からの高さと奥行きの縮み方を掛けた値。消失点から下へ y の所は、後ろ GroundFar / y m
            static const float GroundFar = 4.4;
            // 目の高さ。m
            static const float EyeHigh = 1.2;
            // 扉の鏡の、車の芯からの隔たり。m
            static const float WingOut = 1.02;

            // 木立の、道の真ん中からの隔たりと、枝の高さ（目から上へ）。m
            static const float2 TreeAt = float2(3.2, 5.0);
            // 幹の、道の真ん中からの隔たりと太さの半分。m
            static const float2 TrunkAt = float2(2.7, 0.22);
            // 幹の間隔。m。96 を割り切る数
            static const float TrunkStep = 8.0;

            // 後ろへ流れるむら。-1〜1。size m ごとの升で、並びは _Signs.x が一回りする 96 m で繰り返す（size は 96 を割り切る数）
            float Patches(float along, float across, float size)
            {
                float cell = floor(along / size);
                cell -= 96.0 / size * floor(cell * size / 96.0);
                return frac(sin(cell * 12.9898 + floor(across) * 78.233 + 1.7) * 43758.5453) * 2.0 - 1.0;
            }

            // 路面の上の白線。at は鏡の真下から右へ m。1 画素より細くしない
            half Line(float2 q, float drop, float at, float pixel)
            {
                return saturate(1.5 - abs(q.x - drop * at / EyeHigh) / max(pixel, drop * 0.05));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                // 縦を 1、横を _View.x とする座標。消失点は窓の真ん中より少し上
                float2 p = float2((i.uv.x - 0.5) * _View.x, i.uv.y);
                float2 q = p - _View.yz;
                float2 pixel = fwidth(p);

                half3 col = q.y > 0.0 ? _Sky.rgb : _Ground.rgb;
                // 道は消失点から手前（下）へ広がる
                half road = step(abs(q.x), -q.y * 1.5);
                // 路面は脇の地面の色をほとんど引き継がない。土の道は _Road が色を持つ
                half3 tar = lerp(dot(_Ground.rgb, half3(0.30, 0.59, 0.11)).xxx, _Ground.rgb, 0.35) * 0.62;
                tar = lerp(tar, _Road.rgb, _Road.a);
                col = lerp(col, tar, road);
                // 地面と路面のむら。車が進む分だけ後ろへ流す。1 画素に升が 1 つ以上入る遠くでは消す
                float drop = max(-q.y, 1e-3);
                float back = GroundFar / drop;
                float along = _Signs.x - back;
                float blur = back * pixel.y / drop;
                half below = step(q.y, 0.0);
                // 街灯の無い夜は暗くて濃淡が読めないので、むらを強める
                half dark = 1.0 - saturate(dot(_Sky.rgb, half3(0.30, 0.59, 0.11)) * 4.0);
                half lamps = saturate(dot(_Hue.rgb, half3(0.30, 0.59, 0.11)) * 4.0);
                half moon = dark * (1.0 - lamps);
                col *= 1.0 + below * lerp(lerp(0.55, 0.36, road), 0.75, moon) * Patches(along, q.x / drop * 1.6, 2.0) * saturate(1.5 - blur / 1.4);
                // 道に覆いかぶさる木立。両脇の幹の列と頭上の枝を筒の内側と見なし、葉の濃淡を後ろへ流す。消失点には向こうの空が残る
                float deep = 3.4 / max(length(q / TreeAt), 1e-3);
                half leaf = 1.0 + 0.45 * Patches(_Signs.x - deep, (abs(q.x) + q.y) * deep * 0.2, 6.0) * saturate(1.5 - deep * pixel.y / max(abs(q.x), q.y) / 4.0);
                // 出口の縁は葉の形で切る。なだらかに消すと、道の奥に光の玉が浮いて見える
                float mouth = 70.0 + 22.0 * Patches(q.x * 16.0 + 48.0, 3.0, 1.0);
                half grove = _Trees.a * (1.0 - below) * saturate((mouth - deep) / 6.0);
                col = lerp(col, _Trees.rgb * leaf, grove);
                // 地平は空へ霞む。木立の陰は空が見えないので霞みが薄い
                col = lerp(col, _Sky.rgb, 0.7 * exp(-abs(q.y) * 22.0) * (1.0 - 0.75 * max(grove, below * _Trees.a)));

                // 木立の幹。TrunkStep m ごとに道の両脇へ立ち、後ろへ去りながら細くなる。左右は半分ずらす
                for (int t = 8; t >= 0; t--)
                {
                    float gone = (frac(_Signs.x / TrunkStep + (q.x > 0.0 ? 0.0 : 0.5)) + t) * TrunkStep + 5.0;
                    float2 stem = float2(TrunkAt.x, TrunkAt.y) * 3.4 / gone;
                    half bark = step(abs(abs(q.x) - stem.x), max(stem.y, 0.55 * pixel.x)) * step(-EyeHigh * 3.4 / gone, q.y);
                    col = lerp(col, lerp(_Trees.rgb * 0.30, _Sky.rgb, 0.35 * saturate(gone / 80.0)), bark * _Trees.a);
                }

                // 扉の鏡は窓の外の景色と隣り合う。夜は空も地面も外と同じ暗さで鏡の面が見分けられないので、灯りのほかを沈め、
                // 去っていく街灯が照らした靄を、空・濡れた道・道の脇の順に薄く重ねる。面の全部が外より少し明るく、地平で段が付く
                half door = step(_View.w, 0.5);
                half night = door * dark;
                // 街灯の無い夜（エンディングの月夜）は手前の窓に雨が無く、暗い空の色のままでは鏡が黒い板に見えるので、月の明るさまで上げる。
                // 地面と道の色を渡された帯は、月の下での色が入っているので空だけを上げ、ルームミラーの空も同じ明るさに揃える
                col *= lerp(1.0, lerp(lerp(2.5, 1.0, below * _Road.a), 0.30, lamps), dark * lerp(_Road.a * (1.0 - lamps), 1.0, door));
                half3 haze = lerp(dot(_Hue.rgb, half3(0.30, 0.59, 0.11)).xxx, _Hue.rgb, 0.5);
                col += haze * (night * (q.y > 0.0 ? 0.010 + 0.026 * exp(-q.y * 3.0) : lerp(0.005, 0.009, road)));

                // 街灯が路面に落とす光。灯りの真下を通るたびに手前へ出て、後ろへ去る
                half pool = 0;
                for (int m = -1; m < 3; m++)
                {
                    float past = (back - _Row.x - m * _Row.y - 7.0) / 5.0;
                    pool += exp(-past * past);
                }
                pool *= below * exp(-back / 45.0);
                col += haze * (pool * lerp(0.014, 0.045, road));
                // 舗装の道の白線。破線は 4 m 引いて 8 m 空ける（実際の刻みのままでは、粗い画面で 1 本に潰れる）
                float dash = along / 12.0;
                dash = lerp(step(frac(dash), 0.333), 0.333, saturate(blur / 6.0));
                float wing = _View.w > 0.5 ? 0.0 : (_View.y < 0.0 ? WingOut : -WingOut);
                half mark = max(Line(q, drop, _Lines.y - wing, pixel.x) * dash, 0.6 * Line(q, drop, _Lines.z - wing, pixel.x));
                // 街灯の無い夜は、月明かりの空の色を返す
                col += mark * _Lines.x * below * (haze * (0.065 + 0.120 * pool) + (0.10 + 4.0 * moon) * _Sky.rgb);

                // 市街の建物。道の両脇の壁の頭は、消失点から斜め上へ延びる
                half town = step(1e-3, _Signs.w);
                half wall = town * step(0.10, abs(q.x)) * step(q.y, (abs(q.x) - 0.02) * 1.15) * step(-abs(q.x) * 0.30, q.y);
                col = lerp(col, _Ground.rgb * lerp(0.45, 0.135, night) + haze * (0.005 * night), wall);

                half3 glow = 0;
                for (int n = 0; n < 6; n++)
                {
                    // 看板ごとの番号。車が進むほど遠ざかるので、番号は走った距離から引く
                    float turn = floor(_Signs.x / _Signs.y) - n + (q.x > 0.0 ? 3.0 : 0.0);
                    turn = turn - 8.0 * floor(turn / 8.0);
                    float pick = frac(sin(turn * 12.9898 + 4.1) * 43758.5453);
                    float away = frac(_Signs.x / _Signs.y) * _Signs.y + n * _Signs.y + 6.0;
                    float2 at = float2(_Signs.z, 0.4 + pick * 2.6) * 3.4 / away;
                    float2 size = float2(0.55 + 0.5 * frac(pick * 7.0), 0.22 + 0.5 * frac(pick * 13.0)) * 3.4 / away;
                    half lit = Slab(float2(abs(q.x), q.y), at, max(size, 0.012), 0.01);
                    half3 hue = pick < 0.34 ? half3(1.0, 0.16, 0.42) : pick < 0.62 ? half3(0.10, 0.62, 0.80) : half3(1.0, 0.55, 0.20);
                    glow += lit * hue * _Signs.w / (1.0 + away * 0.02);
                }
                col += glow;

                glow = 0;
                for (int k = 0; k < 5; k++)
                {
                    float away = _Row.x + k * _Row.y + 7.0;
                    float2 at = float2(_Row.z, _Row.w * 0.55) * 3.4 / away;
                    float wide = max(0.030, lerp(0.55, 1.1, door) / away);
                    float2 d = float2(abs(q.x) - at.x, q.y - at.y);
                    // 遠い灯りまで同じ明るさだと、消失点のまわりに止まった光が並んで見える。扉の鏡は幅が狭く、近い灯りが縁の外に出るので、早く暗くする
                    float gain = lerp(1.8 * exp(-away / 45.0), 2.6 * exp(-away / 32.0), door);
                    glow += gain * exp(-dot(d, d) / (wide * wide));
                    // 濡れた路面に縦へ伸びた映り
                    float2 e = float2(d.x / wide, (q.y + at.y * 0.8) / (wide * 3.5));
                    glow += gain * _Wet * 0.4 * exp(-dot(e, e));
                }
                col += glow * _Hue.rgb;

                if (door > 0.5)
                {
                    // 扉の鏡。消失点を寄せた側の縁に、自分の車の脇腹が後ろへ細くなって映る
                    float inner = (_View.y < 0.0 ? i.uv.x : 1.0 - i.uv.x) * _View.x;
                    half flank = step(inner, 0.050 + max(0.0, -q.y) * 0.16) * step(q.y, 0.14);
                    half3 paint = lerp(_Ground.rgb, _Sky.rgb, 0.60) * (q.y > 0.0 ? 0.16 : 0.28) + haze * (0.003 * night);
                    col = lerp(col, paint, flank);

                    // 夜は、計器の灯りを受けた細い縁で囲む。筐の縁は街灯が当たる間しか見えず、灯りだけが窓の外に浮いて見える。
                    // 計器は車の内側の下にあるので、内と下の縁ほど明るい
                    float2 size = float2(_View.x, 1.0) * 0.5;
                    half face = Slab(p, float2(0.0, 0.5), size - 0.004, 0.10);
                    // 粗い画面では鏡の幅が 20 画素ほどしか無いので、縁の太さは 1 画素を下回らせない
                    float thick = max(0.030, 1.15 * max(pixel.x, pixel.y));
                    half rim = face - Slab(p, float2(0.0, 0.5), size - 0.004 - thick, 0.10 - thick * 0.6);
                    half toward = 1.0 - 0.20 * inner / _View.x - 0.25 * i.uv.y;
                    col = lerp(col, half3(0.105, 0.078, 0.052) * (toward * lerp(0.4, 1.0, lamps)), rim * night);
                    // 角の外は筐の影
                    col *= lerp(1.0, face, night);
                    return half4(col * _Return, 1.0);
                }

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
