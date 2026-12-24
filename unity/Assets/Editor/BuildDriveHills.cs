using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の朝の道の、畑の向こうに見える丘。
    ///
    /// 道と畑は 110 m 先で切れていて、その先は靄の色の空だった。道が曲がると畑の背が横へ動き、
    /// 後ろに立てた一本の木（<see cref="LoneTree"/>）の足元が空になって、木が宙に浮く。
    /// 目のまわりを一周する低い丘を二重に置いて、木をその上に立てる。
    ///
    /// 丘と木は <see cref="FarLand"/> の下に入れて、曲がりに合わせて一緒に回す
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>手前の丘の背までの距離。m。木（130〜165 m）のすぐ後ろ。靄（0.0058）で 3 分の 2 が霞む</summary>
        const float HillNear = 195f;

        /// <summary>奥の丘の背までの距離。m。8 割が霞んで、靄の中の薄い影になる</summary>
        const float HillFar = 285f;

        /// <summary>裾の高さ。m。畑の切れ目（110 m 先の高さ 0）を見下ろす角より下まで下げて、間に空を覗かせない</summary>
        const float HillToe = -6f;

        /// <summary>手前の丘の刻み。度</summary>
        const int HillStep = 3;

        /// <summary>木の立つ背の方位。度。木は 880 m 走るあいだに -26 度から -34 度へ動く</summary>
        const float HillKnoll = -32f;

        /// <summary>
        /// 丘の背の高さ。m。bearing は走り出しの正面を 0 とした方位（度。右が正）。
        /// 波はどれも一周で整数回なので、一回りしても継ぎ目が出ない。
        /// 手前の丘は、木の立つ所だけ木の足（<see cref="LoneTreeFoot"/>）が隠れない範囲で持ち上げる
        /// </summary>
        public static float Hill(float bearing, bool far)
        {
            var a = bearing * Mathf.Deg2Rad;
            if (far) return 17f + 3.8f * Mathf.Sin(3f * a + 2.6f) + 2.0f * Mathf.Sin(7f * a + 0.9f) + 0.8f * Mathf.Sin(17f * a + 1.7f);
            return 7.0f + 2.2f * Mathf.Sin(2f * a + 1.1f) + 1.4f * Mathf.Sin(5f * a + 0.4f) + 0.7f * Mathf.Sin(11f * a + 2.0f)
                + 6.6f * Bump(Mathf.DeltaAngle(HillKnoll, bearing) / 16f);
        }

        /// <summary>木の足が立つ所。m。gone は木が動いた距離（<see cref="LoneTreeCreep"/> を掛けた後）</summary>
        public static Vector3 TreeFoot(float gone)
        {
            return new Vector3(Lane(-LoneTreeAt), LoneTreeFoot, LoneTreeFrom - gone);
        }

        static void Hills(Transform holder)
        {
            // 手前の丘は、麦畑と牧草地を不揃いな幅で並べる。一色で一周させると、丘ではなく畑に巡らせた幕に見える
            var rnd = new System.Random(4107);
            var edges = new List<int> { 0 };
            while (edges[edges.Count - 1] < 360)
                edges.Add(Mathf.Min(360, edges[edges.Count - 1] + HillStep * (3 + rnd.Next(6))));
            var near = new[] { HillNear - 28f, HillNear - 19f, HillNear - 9f, HillNear };
            var share = new[] { 0f, 0.42f, 0.80f, 1f };
            var beyond = new[] { HillFar - 46f, HillFar - 22f, HillFar };
            var rise = new[] { 0f, 0.62f, 1f };

            System.Action<Bank, int> crop = (b, which) =>
            {
                b.Rooted = true;
                b.RootY = 0f;
                b.RootHigh = 1f;
                for (var i = 0; i + 1 < edges.Count; i++)
                    if (i % 2 == which) Slope(b, edges[i], edges[i + 1], HillStep, near, share, false);
                // 奥の丘は靄で色の差がほとんど消えるので、半周ずつに分けるだけにする
                for (var i = 0; i < 6; i++)
                    if (i % 2 != which) Slope(b, i * 60, i * 60 + 60, HillStep * 2, beyond, rise, true);
            };
            var wheat = Piece(holder, "HillWheat", Shape("HillWheat", FieldTexel, b => crop(b, 0)),
                Crop("HillWheat", "DriveField", false, new Color(0.400f, 0.300f, 0.135f), new Color(0.660f, 0.530f, 0.250f), 0.10f, 0.26f));
            var grass = Piece(holder, "HillGrass", Shape("HillGrass", FieldTexel, b => crop(b, 1)),
                Crop("HillGrass", "DriveField", false, new Color(0.200f, 0.215f, 0.095f), new Color(0.370f, 0.385f, 0.170f), 0.10f, 0.26f));
            // 畑の境の生け垣。背と中腹に途切れ途切れに走らせる。木（一本だけ立つ）と競わない低さに留める
            var hedge = Piece(holder, "HillHedge", Shape("HillHedge", 0.3f, b =>
            {
                for (var i = 0; i + 1 < edges.Count; i++)
                {
                    var row = i % 3 == 0 ? 3 : 2;
                    for (var a = edges[i]; a < edges[i + 1]; a += HillStep)
                    {
                        if (rnd.NextDouble() < 0.22) continue;
                        var from = OnHill(a, near[row], share[row], false);
                        var to = OnHill(a + HillStep, near[row], share[row], false);
                        var high = 1.3f + (float)rnd.NextDouble() * 1.3f;
                        b.Box((from + to) * 0.5f + Vector3.up * high * 0.35f, new Vector3((to - from).magnitude * 1.02f, high, 1.6f),
                            Quaternion.FromToRotation(Vector3.right, (to - from).normalized));
                    }
                }
            }), CityMat("CroftShade", new Color(0.085f, 0.095f, 0.072f), 0.08f));
            foreach (var t in new[] { wheat, grass, hedge })
            {
                var r = t.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>丘の斜面。方位 from〜to を step ごとに割り、裾（rows の頭）から背（rows の終わり）まで張る</summary>
        static void Slope(Bank b, int from, int to, int step, float[] rows, float[] share, bool far)
        {
            var wide = (to - from) / step + 1;
            var points = new Vector3[rows.Length * wide];
            var uv = new Vector2[points.Length];
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < wide; c++)
                {
                    var p = OnHill(from + c * step, rows[r], share[r], far);
                    points[r * wide + c] = p;
                    uv[r * wide + c] = new Vector2(p.x, p.z) * FieldTexel;
                }
            b.Sheet(points, uv, wide);
        }

        /// <summary>丘の上の一点。share は裾を 0、背を 1 とした高さの割合</summary>
        static Vector3 OnHill(float bearing, float radius, float share, bool far)
        {
            var a = bearing * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, Mathf.Lerp(HillToe, Hill(bearing, far), share), Mathf.Cos(a) * radius);
        }
    }
}
