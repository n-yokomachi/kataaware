using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 道の区切りを横へ歪める形を回転と拡大の組へ分ける。場面8の朝の道の曲がりが使う。
    ///
    /// 歪みは前へ1m進むごとに右へ k mずらす形。(x, z) を (x + k * z, z) へ写す。
    /// 区切りの手前の端と奥の端は横へ動くだけで向きも幅も変わらないので隣の区切りと端がぴったり合う。
    /// Transform はこの形を1つでは持てない。親に回転と不均等な拡大を持たせて子に回転を持たせると合わせた形がこの歪みになる
    /// </summary>
    public static class RoadSkew
    {
        /// <summary>
        /// k の歪みを分ける。outer は親の y 軸まわりの回転（度）、scale は親の拡大、inner は子の y 軸まわりの回転（度）。
        /// 親の回転・親の拡大・子の回転をこの順で重ねると歪みになる。k が0なら重ねた形は元のままになる
        /// </summary>
        public static void Split(float k, out float outer, out Vector3 scale, out float inner)
        {
            var half = Mathf.Atan(k * 0.5f) * Mathf.Rad2Deg * 0.5f;
            var wide = Mathf.Sqrt(1f + k * k * 0.25f);
            outer = half - 45f;
            scale = new Vector3(wide + k * 0.5f, 1f, wide - k * 0.5f);
            inner = half + 45f;
        }
    }
}
