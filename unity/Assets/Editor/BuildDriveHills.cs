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
    /// 背の高さは <see cref="FarHills"/>。丘と木は <see cref="FarLand"/> の下に入れて、曲がりに合わせて一緒に回す
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>裾の高さ。m。畑の切れ目（110 m 先の高さ 0）を見下ろす角より下まで下げて、間に空を覗かせない</summary>
        const float HillToe = -6f;

        /// <summary>手前の丘の刻み。度</summary>
        const int HillStep = 3;

        static void Hills(Transform holder)
        {
            // 手前の丘は、麦畑と牧草地を不揃いな幅で並べる。一色で一周させると、丘ではなく畑に巡らせた幕に見える
            var rnd = new System.Random(4107);
            var edges = new List<int> { 0 };
            while (edges[edges.Count - 1] < 360)
                edges.Add(Mathf.Min(360, edges[edges.Count - 1] + HillStep * (4 + rnd.Next(6))));
            // 一周の終わりの狭い区切りは隣へまとめる。区切りの数は、継ぎ目で同じ畑が隣り合わないように偶数にする
            if (edges[edges.Count - 1] - edges[edges.Count - 2] < 12) edges.RemoveAt(edges.Count - 2);
            if (edges.Count % 2 == 0) edges.RemoveAt(edges.Count / 2);
            var lean = Leans(edges, rnd);
            var near = new[] { FarHills.Near - 28f, FarHills.Near - 19f, FarHills.Near - 9f, FarHills.Near };
            var share = new[] { 0f, 0.42f, 0.80f, 1f };

            System.Action<Bank, int> crop = (b, which) =>
            {
                b.Rooted = true;
                b.RootY = 0f;
                b.RootHigh = 1f;
                for (var i = 0; i + 1 < edges.Count; i++)
                    if (i % 2 == which) Slope(b, edges[i], edges[i + 1], lean[i], lean[i + 1], HillStep, near, share, false);
            };
            var wheat = Piece(holder, "HillWheat", Shape("HillWheat", FieldTexel, b => crop(b, 0)),
                Crop("HillWheat", "DriveField", false, new Color(0.400f, 0.300f, 0.135f), new Color(0.660f, 0.530f, 0.250f), 0.10f, 0.26f));
            // 牧草地は枯れかけた黄緑。青みの濃い緑だと、靄を通した時に麦だけが四角く浮いて、建物の壁に見える
            var grass = Piece(holder, "HillGrass", Shape("HillGrass", FieldTexel, b => crop(b, 1)),
                Crop("HillGrass", "DriveField", false, new Color(0.300f, 0.275f, 0.125f), new Color(0.537f, 0.485f, 0.225f), 0.10f, 0.26f));
            // 畑の境の生け垣。境に沿って斜面を斜めに上がる茂みと、背に途切れ途切れに立つ茂み。
            // 長い箱を並べると、丘の背に載った黒い板に見えるので、短い茂みに切って高さを散らす。木（一本だけ立つ）と競わない低さに留める
            var hedge = Piece(holder, "HillHedge", Shape("HillHedge", 0.3f, b =>
            {
                const int Up = 8;
                for (var i = 0; i + 1 < edges.Count; i++)
                {
                    for (var k = 0; k < Up; k++)
                    {
                        if (rnd.NextDouble() < 0.25) continue;
                        Bush(b, edges[i], lean[i], 0.25f + 0.75f * k / Up, 0.25f + 0.75f * (k + 1) / Up, near, share, 1.1f + (float)rnd.NextDouble() * 1.2f);
                    }
                    if (i % 3 != 0) continue;
                    for (var a = edges[i] + lean[i]; a < edges[i + 1] + lean[i + 1] - 2f; a += 1.5f)
                    {
                        if (rnd.NextDouble() < 0.4) continue;
                        Tuft(b, OnHill(a, FarHills.Near, 1f, false), OnHill(a + 0.8f + (float)rnd.NextDouble(), FarHills.Near, 1f, false),
                            0.9f + (float)rnd.NextDouble() * 1.5f);
                    }
                }
            }), CityMat("CroftShade", new Color(0.085f, 0.095f, 0.072f), 0.08f));
            // 奥の丘は一色の灰みの緑。手前の丘と同じ麦と草の色にすると、背の境が消えて二つの丘が一枚の面に見え、
            // 間に立つ村の入口の塔（240 m 先。足元は手前の丘に隠れる）が、面の途中から宙に浮いて見えた
            var beyond = new[] { FarHills.Far - 46f, FarHills.Far - 22f, FarHills.Far };
            var rise = new[] { 0f, 0.62f, 1f };
            var back = Piece(holder, "HillFar", Shape("HillFar", FieldTexel, b =>
            {
                b.Rooted = true;
                b.RootY = 0f;
                b.RootHigh = 1f;
                Slope(b, 0, 360, 0f, 0f, HillStep * 2, beyond, rise, true);
            }), Crop("HillFar", "DriveField", false, new Color(0.330f, 0.335f, 0.290f), new Color(0.470f, 0.480f, 0.420f), 0.10f, 0.26f));
            foreach (var t in new[] { wheat, grass, hedge, back })
            {
                var r = t.GetComponent<MeshRenderer>();
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
        }

        /// <summary>
        /// 畑の境ごとの傾き。度。裾から背までのあいだに境が横へずれる角で、右が正。
        /// まっすぐ立てた境は、道の突き当たりで四角い壁の縁に見える。隣の境と交わらない所まで抑え、頭と終わりは同じ境なので揃える
        /// </summary>
        static float[] Leans(List<int> edges, System.Random rnd)
        {
            const float Narrow = 5f;
            var lean = new float[edges.Count];
            var last = edges.Count - 1;
            for (var i = 0; i < last; i++) lean[i] = (7f + (float)rnd.NextDouble() * 9f) * (rnd.NextDouble() < 0.6 ? 1f : -1f);
            lean[last] = lean[0];
            // 境の間が Narrow より狭まる所は、右の境を右へ寄せる。最後の境は頭と揃えたまま動かせないので、終わりから左の境を寄せて締める
            for (var i = 0; i + 1 < last; i++) lean[i + 1] = Mathf.Max(lean[i + 1], lean[i] - (edges[i + 1] - edges[i] - Narrow));
            for (var i = last - 1; i > 0; i--) lean[i] = Mathf.Min(lean[i], lean[i + 1] + (edges[i + 1] - edges[i] - Narrow));
            return lean;
        }

        /// <summary>
        /// 丘の斜面。方位 from〜to を step ごとに割り、裾（rows の頭）から背（rows の終わり）まで張る。
        /// 左の縁は背までに leanFrom、右の縁は leanTo だけ横へずらす。隣の区切りと同じ傾きを渡せば、間は空かない
        /// </summary>
        static void Slope(Bank b, int from, int to, float leanFrom, float leanTo, int step, float[] rows, float[] share, bool far)
        {
            var wide = (to - from) / step + 1;
            var points = new Vector3[rows.Length * wide];
            var uv = new Vector2[points.Length];
            for (var r = 0; r < rows.Length; r++)
                for (var c = 0; c < wide; c++)
                {
                    var slid = Mathf.Lerp(leanFrom, leanTo, c / (wide - 1f)) * share[r];
                    var p = OnHill(from + c * step + slid, rows[r], share[r], far);
                    points[r * wide + c] = p;
                    uv[r * wide + c] = new Vector2(p.x, p.z) * FieldTexel;
                }
            b.Sheet(points, uv, wide);
        }

        /// <summary>畑の境に沿う茂み。境は方位 edge から背までに lean だけ横へずれる。low〜high は裾を 0、背を 1 とした高さの割合</summary>
        static void Bush(Bank b, float edge, float lean, float low, float high, float[] rows, float[] share, float tall)
        {
            Tuft(b, OnHill(edge + lean * low, Across(low, rows, share), low, false), OnHill(edge + lean * high, Across(high, rows, share), high, false), tall);
        }

        /// <summary>高さの割合 at の所の、目からの距離。m</summary>
        static float Across(float at, float[] rows, float[] share)
        {
            for (var r = 0; r + 1 < rows.Length; r++)
                if (at <= share[r + 1]) return Mathf.Lerp(rows[r], rows[r + 1], Mathf.InverseLerp(share[r], share[r + 1], at));
            return rows[rows.Length - 1];
        }

        /// <summary>from から to へ渡る茂み一つ</summary>
        static void Tuft(Bank b, Vector3 from, Vector3 to, float tall)
        {
            b.Box((from + to) * 0.5f + Vector3.up * tall * 0.35f, new Vector3((to - from).magnitude * 1.02f, tall, 1.6f),
                Quaternion.FromToRotation(Vector3.right, (to - from).normalized));
        }

        /// <summary>丘の上の一点。share は裾を 0、背を 1 とした高さの割合</summary>
        static Vector3 OnHill(float bearing, float radius, float share, bool far)
        {
            var a = bearing * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * radius, Mathf.Lerp(HillToe, FarHills.Height(bearing, far), share), Mathf.Cos(a) * radius);
        }
    }
}
