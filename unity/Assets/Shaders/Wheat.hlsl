// 麦と畑の地の共通の部分（値・靄・遠さの均し・風の揺れ）。Wheat.shader と、影だけを落とす WheatShade.shader が使う。
// 片方だけ揺れ方を変えると、道に落ちる影が穂とずれて動く
#ifndef HALFAWARE_WHEAT
#define HALFAWARE_WHEAT

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _TipColor;
    half _DetailDeep;
    half _DetailFade;
    half _FarFill;
    float _FarFrom;
    float _FarTo;
    half _FarGroundGain;
    half _FarCropGain;
    half _Cutoff;
    half _Wrap;
    half _Glow;
    half _Canopy;
    float _Rooted;
    half _GroundHigh;
    float _SwayAmp;
    float _SwayFlutter;
    float _SwayAcross;
    float _SwayAlong;
    float _SwayRate;
    float _SwayFlutterRate;
    float _SwayHigh;
    float _SwaySide;
    float _SwayShift;
    float _GustDeep;
    float _GustAcross;
    float _GustAlong;
    float _GustRate;
    float _GustSlant;
    float _GustRoll;
    float _RollAcross;
    float _RollRate;
    half _ShadeDeep;
    half4 _MistColor;
    float _MistDeep;
    float _MistTop;
    float4 _SunHaze;
    half _Through;
CBUFFER_END

// 地面に溜まる朝靄。0〜1。世界の高さと目からの距離で決まる。
//
// 高さの落とし方を二乗ではなく両端を寝かせた形にしてあるのは、層の上端に
// 水平の切れ目を出さないため。畑は丘を持つので、切れ目が出ると
// 靄の面が丘を横切る一本の線になって、雲海に浮かぶ島に見える
float Misting(float3 world, float eye)
{
    float lay = saturate(1.0 - world.y / max(_MistTop, 1e-3));
    lay = lay * lay * (3.0 - 2.0 * lay);
    // **距離は二乗で効かせる。** 一乗だと 20 m 先の株にもう 2 割の白が乗り、
    // 手前の畑から黄金色が抜けて生成りの布になる。原作は靄と黄金色を
    // 同時に書いているので、どちらも捨てられない。二乗にすると手前は
    // ほとんど素通しのまま、40 m あたりから急に白が溜まりはじめる
    float t = _MistDeep * eye;
    float far = 1.0 - exp(-t * t);
    return saturate(lay * far);
}

// 目からの遠さ。0〜1。穂 1 本が 1 画素を割るところから均しはじめる。
// 端を寝かせるのは、均しの始まる距離に輪の形の継ぎ目を出さないため
float Farness(float eye)
{
    float f = saturate((eye - _FarFrom) / max(_FarTo - _FarFrom, 1e-3));
    return f * f * (3.0 - 2.0 * f);
}

// 遠くで α へ足す量。**根元だけ埋めて穂先は埋めない。**
// 一様に足すと札の上端まで通って、遠景の稜線が長方形の縁になる。
// 根元（v 0）から v 0.8 のあたりまでで 0 へ落とすと、
// 畑は詰まったまま、空との境だけが穂先の凸凹で毛羽立つ
float Filling(float far, float v)
{
    return _FarFill * far * saturate(1.0 - v * 1.25);
}

// 根からの高さの重み。根は動かさない。
// 二乗するのは、真っ直ぐ倒れるのではなく穂先ほど大きく撓ませるため
float SwayWeight(float up)
{
    float w = saturate(up / max(_SwayHigh, 1e-4));
    return w * w;
}

// 風のむら。-1〜1。長い波で、畑を塊ごとに撫でていく。
//
// **二つの波を足す。** 一つめは斜めの短い波（およそ 19 m）。z 方向の波長は
// 区切りの長さ 20 m を割り切らないと継ぎ目で途切れるので、これ以上は伸ばせない。
// 二つめは z を持たない長い波（およそ 71 m）で、道と平行な帯が畑を横切って
// 外へ渡っていく。**風が渡って見えるのはこちら。** z を持たないので継ぎ目に出ない。
// 取り分は足して 1。越えると穂先が WheatWind.Reach より遠くへ振れ、
// 見直しが轍への倒れ込みを見逃す。数は WheatWind と揃えてある
float Gusting(float3 p)
{
    float t = _Time.y + _SwayShift;
    return _GustSlant * sin(p.x * _GustAcross + p.z * _GustAlong + t * _GustRate)
        + _GustRoll * sin(p.x * _GustAcross * _RollAcross + t * _GustRate * _RollRate);
}

// 位相は区切りの中の座標から取る。世界の座標から取ると、区切りが手前へ流れる
// ぶんだけ位相が動いて、なびくのではなく細かく震えて見える。
//
// 高さは頂点の y ではなく uv1 に持たせた「根からの高さ」で測る。
// 畑は起伏を持つので、丘の上の株は y が丸ごと持ち上がる。y で測ると
// 株ぜんたいが穂先の重みになり、撓むかわりに横へ滑る
float3 Sway(float3 p, float up)
{
    float phase = p.x * _SwayAcross + p.z * _SwayAlong;
    float t = _Time.y + _SwayShift;
    float slow = phase + t * _SwayRate;
    float quick = phase * 2.0 + t * _SwayFlutterRate;
    float w = SwayWeight(up);
    // むらは振れ幅そのものに掛ける。別の揺れとして足すと、
    // 塊でなびくのではなく二つの波が重なって細かく震えて見える
    float amp = _SwayAmp * (1.0 + _GustDeep * Gusting(p));
    p.x += (sin(slow) + sin(quick) * _SwayFlutter) * amp * w;
    p.z += cos(slow) * amp * _SwaySide * w;
    return p;
}

#endif
