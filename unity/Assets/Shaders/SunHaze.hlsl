// 日の方の靄が、どれだけ日の色に光るか。空（SunHaze.shader）と畑（Wheat.shader）が同じ式を使う。
// 式が違うと、畑が靄に溶けていく先と空の境に色の線が出る
#ifndef HALFAWARE_SUN_HAZE
#define HALFAWARE_SUN_HAZE

// look は見る向き、sun は日のある向き（どちらも長さ 1）。日の方で 1、30 度外れて 0.5、60 度外れて 0.03
float HaSunward(float3 look, float3 sun)
{
    float d = saturate(dot(look, sun));
    float q = d * d;
    return q * q * d;
}

// 日の方の靄。glow.rgb は加わる光、glow.w は元の空気の色を覆い隠す割合。
// 覆わずに加えるだけだと、青い空に橙が乗って、日のまわりが桃色や藤色になる
float3 HaSunlit(float3 air, float4 glow, float sunward)
{
    return air * (1.0 - glow.w * sunward) + glow.rgb * sunward;
}

#endif
