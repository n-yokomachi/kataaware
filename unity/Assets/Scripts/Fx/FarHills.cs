using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面8の朝の道の、畑の向こうの丘の形と、その上に立つ一本の木の置き場。形を組むのは BuildDrive（Hills と LoneTree）。
    /// 数をここに置くのは、木の足が丘に付いているかをテストで確認するため
    /// </summary>
    public static class FarHills
    {
        /// <summary>手前の丘の背までの距離。m。木（130〜165 m）のすぐ後ろ。靄（0.0058）で 3 分の 2 が霞む</summary>
        public const float Near = 195f;

        /// <summary>奥の丘の背までの距離。m。8 割が霞んで、靄の中の薄い影になる</summary>
        public const float Far = 285f;

        /// <summary>木の立つ背の方位。度。木は 880 m 走るあいだに -26 度から -34 度へ動く</summary>
        const float Knoll = -32f;

        /// <summary>道の中心から木までの距離。m。左側</summary>
        public const float TreeAcross = 72f;

        /// <summary>木の足の高さ。m</summary>
        public const float TreeFoot = 8f;

        /// <summary>木が出てくる z。m</summary>
        public const float TreeFrom = 148f;

        /// <summary>
        /// 丘の背の高さ。m。bearing は走り出しの正面を 0 とした方位（度。右が正）。
        /// 波はどれも一周で整数回なので、一回りしても継ぎ目が出ない。
        /// 手前の丘は、木の立つ所だけ持ち上げて、木の足より背が高く見えるようにする
        /// </summary>
        public static float Height(float bearing, bool far)
        {
            var a = bearing * Mathf.Deg2Rad;
            if (far) return 17f + 3.8f * Mathf.Sin(3f * a + 2.6f) + 2.0f * Mathf.Sin(7f * a + 0.9f) + 0.8f * Mathf.Sin(17f * a + 1.7f);
            var off = Mathf.DeltaAngle(Knoll, bearing) / 16f;
            return 7.0f + 2.2f * Mathf.Sin(2f * a + 1.1f) + 1.4f * Mathf.Sin(5f * a + 0.4f) + 0.7f * Mathf.Sin(11f * a + 2.0f)
                + 6.6f * Mathf.Exp(-off * off);
        }
    }
}
