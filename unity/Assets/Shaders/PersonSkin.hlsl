#ifndef HALFAWARE_PERSON_SKIN_INCLUDED
#define HALFAWARE_PERSON_SKIN_INCLUDED

// 人物の頂点の位置と法線の読み取り。Person.shader のすべてのパスがここだけを通る。
// 頂点の動かし方を変えるときは、この関数だけを差し替える（影と深さが本体からずれないように）
struct PersonVertex
{
    float3 positionWS;
    float3 normalWS;
};

PersonVertex ReadPersonVertex(float3 positionOS, float3 normalOS)
{
    PersonVertex o;
    o.positionWS = TransformObjectToWorld(positionOS);
    o.normalWS = TransformObjectToWorldNormal(normalOS);
    return o;
}

#endif
