// 濡れた路面に映る看板と窓と灯り。路地裏の通りと中庭に 1 枚ずつ置く（BuildAlleyWet）。
//
// **映り込みのために場面をもう一度描かない。** 光る物だけを、路面の高さで上下に返した mesh にして地面の下に置く。
// 水面を覗いた目の先には、ちょうどその位置に灯りが見える。人や壁は映らないが、夜の濡れた道で見えるのは灯りの方。
//
// 板は地面の下にあるので、そのまま描くと路面に隠れる。画素ごとに、目から板へ向かう線が路面を横切る点を求め、
// 深度にはその点の値を書く。路面が見えている所にだけ出て、手前に立つ人や箱には隠れる。
//
// 路面の荒さは、横切る点の場所ごとに決めた乱れで読む位置をずらして出す。
// 乾きかけの路面は縦に長く伸びた光の筋に、水たまりは看板の形が読める映り込みになる（_Puddles の R）。
// 雨の当たる所（_Puddles の G）の水たまりには、雨粒の輪が広がる
Shader "HalfAware/WetMirror"
{
    Properties
    {
        _BaseMap ("看板の絵を並べたアトラス。4×3", 2D) = "black" {}
        _Puddles ("水たまりの地図。R は縁で 0.5、内側ほど 1。G は雨の当たる所", 2D) = "black" {}
        _Region ("地図の範囲。x の始まり・z の始まり・幅・奥行き。m", Vector) = (0, 0, 1, 1)
        _Ground ("車道の高さ・歩道の高さ・車道の半幅。m", Vector) = (0, 0, 1000, 0)
        _Water ("水たまりの映り込み。真上から見たとき・浅い角度で見たとき", Vector) = (0.30, 1.0, 0, 0)
        _Damp ("濡れた路面の映り込み。真上から見たとき・浅い角度で見たとき", Vector) = (0.04, 0.55, 0, 0)
        _Rough ("面の傾きの乱れ。濡れた路面・水たまり・雨粒の輪", Vector) = (0.085, 0.006, 0.055, 0)
        _Grain ("路面の粒の細かさ。1 m あたり", Float) = 22
        _Rate ("水面の動きの刻み。1 秒あたり", Float) = 10
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "WetMirror"
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_Puddles);
            SAMPLER(sampler_Puddles);

            CBUFFER_START(UnityPerMaterial)
                float4 _Region;
                float4 _Ground;
                float4 _Water;
                float4 _Damp;
                float4 _Rough;
                float _Grain;
                float _Rate;
            CBUFFER_END

            #define SHAPE_SOLID 0.0
            #define SHAPE_BILLBOARD 1.0
            #define TAPS 4

            struct Attributes
            {
                float3 positionOS : POSITION;
                // 灯りの中心からの位置。m。y は上が正（返す前の向き）
                float2 local : TEXCOORD0;
                // 半分の幅・半分の高さ・目の方へ向く物なら 1・アトラスの升（絵が無ければ -1）
                float4 shape : TEXCOORD1;
                // 色と強さ。線形
                float4 tint : TEXCOORD2;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 local : TEXCOORD1;
                nointerpolation float4 shape : TEXCOORD2;
                nointerpolation float3 tint : TEXCOORD3;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS);
                if (v.shape.z > 0.5)
                {
                    // 電球と街灯は幅の細い箱なので、どこから見ても同じ太さに映るよう目の方へ向ける
                    float2 to = _WorldSpaceCameraPos.xz - p.xz;
                    to *= rcp(max(length(to), 1e-3));
                    p += float3(to.y, 0.0, -to.x) * v.local.x;
                    p.y -= v.local.y;
                }
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.local = v.local;
                o.shape = v.shape;
                o.tint = v.tint.rgb;
                return o;
            }

            float Hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            float2 Hash2(float2 p)
            {
                float3 q = frac(p.xyx * float3(0.1031, 0.1030, 0.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.xx + q.yz) * q.zy);
            }

            // 雨粒の輪がつくる面の傾き。升ごとに時期をずらして、1 粒ずつ落ちては広がって消える
            float2 Rings(float2 at, float time, float size, float salt)
            {
                float2 cell = floor(at / size);
                float clock = time * 1.3 + Hash(cell + salt) * 7.0;
                float drop = floor(clock);
                float age = clock - drop;
                float2 centre = (Hash2(cell + salt + drop * 13.7) - 0.5) * 0.36;
                float2 d = (frac(at / size) - 0.5 - centre) * size;
                float far = length(d);
                float front = age * size * 0.42;
                float across = (far - front) / (size * 0.075);
                float wave = across * exp(-across * across) * (1.0 - age) * (1.0 - age) * 2.3;
                return d / max(far, 1e-3) * wave;
            }

            // 幅 2*half の帯が、画素の幅 foot のうちどれだけを覆うか
            float Cover(float at, float extent, float foot)
            {
                float lo = max(at - foot * 0.5, -extent);
                float hi = min(at + foot * 0.5, extent);
                return saturate((hi - lo) / foot);
            }

            half4 Frag(Varyings i, out float depth : SV_Depth) : SV_Target
            {
                float3 eye = _WorldSpaceCameraPos;
                float3 toward = i.positionWS - eye;

                // 目から灯りへ向かう線が、路面を横切る点
                float level = _Ground.x;
                float3 at = eye + toward * ((level - eye.y) / toward.y);
                if (abs(at.x) > _Ground.z)
                {
                    level = _Ground.y;
                    at = eye + toward * ((level - eye.y) / toward.y);
                }
                float2 uv = (at.xz - _Region.xy) / _Region.zw;
                clip(float4(uv, 1.0 - uv));

                // 路面に貼りついた物（白線や縁石の蓋）より上、人の足より下の深度にする
                float3 view = normalize(eye - at);
                float4 clipAt = TransformWorldToHClip(at + float3(0.0, 0.03, 0.0) + view * 0.03);
                depth = clipAt.z / clipAt.w;
                #if !UNITY_REVERSED_Z
                    depth = depth * 0.5 + 0.5;
                #endif

                half2 map = SAMPLE_TEXTURE2D_LOD(_Puddles, sampler_Puddles, uv, 0).rg;
                float water = smoothstep(0.47, 0.56, map.r);
                float damp = smoothstep(0.02, 0.48, map.r);

                // 面が荒れていると、浅い角度で見たとき縦に長く伸びる
                float below = length(i.positionWS - at);
                float slant = view.y;
                float2 across = float2(view.z, -view.x) * rcp(max(length(view.xz), 1e-3));
                float2 along = view.xz * rcp(max(length(view.xz), 1e-3));

                float tick = floor(_Time.y * _Rate) / max(_Rate, 1.0);
                float2 slope = 0.0;
                if (water > 0.0)
                {
                    float2 swell = sin(at.xz * float2(5.1, 6.7) + tick * float2(1.7, 2.3) + at.zx * 3.1);
                    slope = swell * _Rough.y;
                    slope += (Rings(at.xz, tick, 0.62, 3.0) + Rings(at.xz + 0.31, tick, 0.38, 11.0)) * _Rough.z * map.g;
                    slope *= water;
                }
                float2 lean = float2(dot(slope, across), dot(slope, along));
                float rough = lerp(_Rough.x * lerp(1.0, 0.6, damp), _Rough.y * 0.5, water);

                float2 foot = max(fwidth(i.local), 1e-3);
                // 浅い角度では画素が縦に長い。縦の幅に合わせて絵を縮めると、横まで縮んで看板の字が潰れるので、
                // 水たまりでは縦を TAPS 個に割って 1 つずつ読む。濡れた路面は乱れが大きく、割ると粒が立つので割らない
                float2 part = float2(foot.x, foot.y * lerp(1.0, 1.0 / TAPS, water));
                float2 grain = floor(at.xz * _Grain);
                half3 sum = 0.0;
                for (int k = 0; k < TAPS; k++)
                {
                    // 和が山なりに散るよう、二つの乱れを重ねる
                    float2 r = Hash2(grain + k * 37.0) + Hash2(grain + k * 37.0 + 19.0) - 1.0;
                    float2 bend = lean + r * rough;
                    float2 p = i.local + float2(bend.x * slant, bend.y) * 2.0 * below;
                    float cover = Cover(p.x, i.shape.x, foot.x) * Cover(p.y, i.shape.y, foot.y);
                    if (i.shape.w >= 0.0)
                    {
                        float2 q = p + float2(0.0, ((k + 0.5) / TAPS - 0.5) * foot.y * water);
                        q = clamp(q / i.shape.xy * 0.5 + 0.5, 0.01, 0.99);
                        float2 cell = float2(fmod(i.shape.w, 4.0), floor(i.shape.w / 4.0));
                        float lod = log2(max(max(part.x / i.shape.x, part.y / i.shape.y) * 64.0, 1.0));
                        sum += SAMPLE_TEXTURE2D_LOD(_BaseMap, sampler_BaseMap, (cell + q) / float2(4.0, 3.0), min(lod, 3.0)).rgb * cover;
                    }
                    else sum += cover;
                }
                half3 c = sum * (1.0 / TAPS) * i.tint;

                // 浅い角度ほどよく映る
                float graze = pow(saturate(1.0 - slant), 5.0);
                c *= lerp(lerp(_Damp.x, _Damp.y, graze) * lerp(0.7, 1.0, damp), lerp(_Water.x, _Water.y, graze), water);

                // 霧は灯りを減らすだけで、霧の色は重ねない（RoadGlow と同じ）
                float d = length(toward);
                #if defined(FOG_EXP2)
                    c *= exp2(-(unity_FogParams.x * d) * (unity_FogParams.x * d));
                #elif defined(FOG_EXP)
                    c *= exp2(-unity_FogParams.y * d);
                #endif
                return half4(c, 0.0);
            }
            ENDHLSL
        }
    }

    Fallback Off
}
