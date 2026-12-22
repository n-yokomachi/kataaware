using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// ワンピース（<see cref="RocketboxDress"/>）の上に羽織る、オリーブ色の綿のシャツ。原作の「白いワンピースにオリーブ色のシャツを羽織った女性」（場面 6 の過去の主人公）。
    /// 前のボタンは留めず、開き（<see cref="Open"/>）からワンピースの胸元と腰が見える。
    /// - 胴: ワンピースの胴と同じ型を値の面で切り、ワンピースの面より外（<see cref="Clear"/> 以上）へ出した面。胸から下は体に沿わせず、まっすぐ落とす
    /// - 裾: 腰の切り替えから腰骨の下（<see cref="TailDrop"/>）まで垂れる、前の開いた筒。ワンピースのスカートと同じボーンの重みの付き方にし、その面より外に置く
    /// - 袖: 肩から肘の下（前腕の <see cref="SleeveEnd"/>）まで。袖口は厚く折り返す
    /// - 襟: 襟ぐりに沿って立ち、外へ折れる。前の端は尖らせる
    /// 面はワンピースと同じ面の組に入れ、絵はワンピースの袖の場所（右上）に描く（羽織る人はワンピースの袖を作らない）
    /// </summary>
    public static class RocketboxOverShirt
    {
        /// <summary>シャツの色（sRGB）。オリーブ</summary>
        public static readonly Color Cloth = new Color(0.42f, 0.44f, 0.25f);

        /// <summary>胴を型から外へ出す量、型から離しておく最小の量、ワンピースの面から離しておく最小の量（m）</summary>
        const float Offset = 0.015f, Min = 0.011f, Clear = 0.008f;
        /// <summary>前の端を外へ浮かせる量と、浮かせる幅（m）</summary>
        const float EdgeLift = 0.007f, EdgeWide = 0.05f;
        /// <summary>裾の下がり（腰の切り替えから m）、脇の裾の上がり、スカートの面から離す量</summary>
        public const float TailDrop = 0.215f;
        const float TailNotch = 0.03f, TailGap = 0.014f;
        /// <summary>袖の付け根（上腕の割合）と袖口（前腕の割合）、腕とのゆとり、折り返しの長さ（袖の割合）と厚み</summary>
        const float SleeveStart = 0.05f, CapT = 0.16f;
        public const float SleeveEnd = 0.36f;
        const float SleeveEase = 0.013f, Cuff = 0.17f, CuffThick = 0.006f;
        const int TailRings = 10, TailCols = 60, SleeveRings = 18, SleeveSegs = 24, CollarCols = 36, CollarRows = 5;

        // 絵の中の置き場（右上の四分の一）
        const float BodyU0 = 0.505f, BodyU = 0.27f, BodyV0 = 0.565f, SleeveU0 = 0.82f, CollarV0 = 0.51f, CollarV1 = 0.55f;

        /// <summary>前の開きの半分の幅（m）。襟元で狭く、裾へ広がる</summary>
        static float Open(RocketboxDress.Frame f, float y)
        {
            return y > f.waistY
                ? Mathf.Lerp(0.064f, 0.048f, Mathf.InverseLerp(f.waistY, f.neckY - 0.02f, y))
                : Mathf.Lerp(0.064f, 0.105f, Mathf.InverseLerp(f.waistY, f.waistY - TailDrop, y));
        }

        /// <summary>前の端の、開きの幅から外へのずれ（m）。端の頂点をこの線に揃え、胴と裾の端を一本につなぐ</summary>
        const float EdgeOut = 0.010f;

        /// <summary>前の開きの外が正の値（m）。体の後ろの側は常に正</summary>
        public static float Front(RocketboxDress.Frame f, Vector3 p)
        {
            return Mathf.Max(Mathf.Abs(p.x) - Open(f, p.y), f.zc - p.z);
        }

        static float Neck(RocketboxDress.Frame f, Vector3 p) { return RocketboxDress.Neck(f, p) - 0.004f; }

        /// <summary>腕の上の位置。上腕は 0〜1、前腕は 1〜2（それぞれの長さの割合）。perp は軸からの距離</summary>
        static float ArmAt(RocketboxDress.Frame f, Vector3 p, int side, out float perp)
        {
            var s = f.shoulder[side];
            var e = f.elbow[side];
            var h = f.hand[side];
            var a = (e - s).normalized;
            var b = (h - e).normalized;
            var fore = Vector3.Dot(p - e, (a + b).normalized) > 0f;
            var from = fore ? e : s;
            var dir = fore ? b : a;
            var along = Vector3.Dot(p - from, dir);
            perp = (p - from - dir * along).magnitude;
            return fore ? 1f + along / (h - e).magnitude : along / (e - s).magnitude;
        }

        static bool Outward(RocketboxDress.Frame f, Vector3 p, int side, float by)
        {
            return (p.x - f.shoulder[side].x) * Mathf.Sign(f.shoulder[side].x) > by;
        }

        /// <summary>体の人の面のうち、袖口より先の前腕と手だけを残す。袖の中へ 4 cm 重ねる</summary>
        public static int[] KeepArms(RocketboxDress.Frame f, int[] tris, Vector3[] w)
        {
            var kept = new List<int>();
            for (var t = 0; t < tris.Length; t += 3)
            {
                var c = (w[tris[t]] + w[tris[t + 1]] + w[tris[t + 2]]) / 3f;
                for (var side = 0; side < 2; side++)
                {
                    float perp;
                    if (!Outward(f, c, side, 0.02f)) continue;
                    var at = ArmAt(f, c, side, out perp);
                    if (at < 1f + SleeveEnd - 0.04f / (f.hand[side] - f.elbow[side]).magnitude) continue;
                    if (perp > 0.10f && at < 1.9f) continue;
                    kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]);
                    break;
                }
            }
            return kept.ToArray();
        }

        /// <summary>
        /// シャツを verts などへ加え、ポリゴンを outTris へ加える。dressPos・dressTris はワンピースの胴とスカートの表の面、
        /// skirtPos はスカートの輪（輪 × 向き。輪の閉じ目を含む）、legs はスカートのボーンの重みの付き方（高さと向きから）。加えたポリゴン数を返す
        /// </summary>
        public static int Build(RocketboxDress.Frame f, int[] templ, Vector3[] bw, Vector3[] bn, BoneWeight[] bwts, Matrix4x4 toLocal,
            Vector3[] dressPos, int[] dressTris, Vector3[,] skirtPos, Func<float, float, BoneWeight> legs,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            var before = outTris.Count;
            var dress = new RocketboxCompose.Surface(dressPos, dressTris);

            // ---- 胴 ----
            var arm = new Dictionary<int, int>();
            foreach (var kv in f.bone)
                if (kv.Key.Contains("UpperArm") || kv.Key.Contains("Forearm") || kv.Key.Contains("Hand") || kv.Key.Contains("Finger"))
                    arm[kv.Value] = kv.Key.Contains(" L ") ? 0 : 1;
            int headBone;
            f.bone.TryGetValue("Bip01 Head", out headBone);
            var g = new Dictionary<int, float>();
            var nsum = new Dictionary<long, Vector3>();
            foreach (var i in new HashSet<int>(templ))
            {
                var p = bw[i];
                var v = Mathf.Min(Neck(f, p), Mathf.Min(p.y - (f.waistY - 0.012f), Front(f, p)));
                int own;
                if (!arm.TryGetValue(bwts[i].boneIndex0, out own)) own = -1;
                for (var side = 0; side < 2; side++)
                {
                    float t, perp;
                    if (f.Arm(p, side, out t, out perp) || own == side) v = Mathf.Min(v, (CapT - t) * f.UpperArmLength(side));
                }
                if (bwts[i].boneIndex0 == headBone && bwts[i].weight0 > 0.5f) v = Mathf.Min(v, -0.001f);
                g[i] = v;
                var k = RocketboxDress.Key(p);
                Vector3 s;
                nsum.TryGetValue(k, out s);
                nsum[k] = s + bn[i];
            }
            Func<Vector3, Vector3> welded = p => { Vector3 s; return nsum.TryGetValue(RocketboxDress.Key(p), out s) ? s.normalized : Vector3.up; };
            var start = verts.Count;
            var pos = new List<Vector3>();
            var wts = new List<BoneWeight>();
            var rim = new List<Vector3>();
            var hem = new List<int>();
            var tris = new List<int>();
            Func<Vector3, Vector3, BoneWeight, int> put = (p, n, w) =>
            {
                var q = p + n * Offset;
                pos.Add(q);
                wts.Add(w);
                return RocketboxDress.Add(verts, norms, uvs, weights, toLocal, q, n, BodyUv(f, q), w);
            };
            var map = new Dictionary<int, int>();
            var edge = new Dictionary<long, int>();
            Func<int, int> orig = i =>
            {
                int o;
                if (!map.TryGetValue(i, out o)) map[i] = o = put(bw[i], welded(bw[i]), bwts[i]);
                return o;
            };
            Func<int, int, int> cut = (i, j) =>
            {
                var key = RocketboxJacket.EdgeKey(i, j);
                int o;
                if (edge.TryGetValue(key, out o)) return o;
                var t = g[i] / (g[i] - g[j]);
                var p = Vector3.Lerp(bw[i], bw[j], t);
                var n = Vector3.Lerp(welded(bw[i]), welded(bw[j]), t).normalized;
                edge[key] = o = put(p, n, RocketboxDress.Mix(bwts[i], bwts[j], t));
                if (Mathf.Abs(Neck(f, p)) < 0.004f) rim.Add(p + n * Offset);
                if (Mathf.Abs(Front(f, p)) < 0.004f && p.z > f.zc + 0.01f) hem.Add(pos.Count - 1);
                return o;
            };
            for (var t = 0; t < templ.Length; t += 3)
            {
                var poly = new List<int>();
                for (var e = 0; e < 3; e++)
                {
                    int a = templ[t + e], b = templ[t + (e + 1) % 3];
                    if (g[a] >= 0f) poly.Add(orig(a));
                    if ((g[a] >= 0f) != (g[b] >= 0f)) poly.Add(cut(a, b));
                }
                for (var k = 1; k + 1 < poly.Count; k++) { tris.Add(poly[0]); tris.Add(poly[k]); tris.Add(poly[k + 1]); }
            }
            RocketboxGardenWear.Smooth(start, verts.Count, tris, pos, templ, bw, toLocal, verts, norms, Min);
            var under = Under(f, skirtPos);
            Hang(f, pos, under);
            var edges = new HashSet<int>(hem);
            for (var i = 0; i < pos.Count; i++)
            {
                var p = pos[i];
                var flat = new Vector3(p.x, 0f, p.z - f.zc).normalized;
                if (p.z > f.zc) p += flat * EdgeLift * RocketboxPaint.Smooth(EdgeWide, 0f, Front(f, p));
                p = Outside(dress, p, Clear);
                // 端の線は EdgeOut だけ外にあるので、端の近くの頂点も順に外へ詰める（詰めないと端の外の頂点が端を追い越して、縁が波打った）
                var d = edges.Contains(i) ? 0f : Mathf.Abs(p.x) - Open(f, p.y);
                if (p.z > f.zc && d < 0.05f) p.x = Mathf.Sign(p.x) * (Open(f, p.y) + Mathf.Lerp(EdgeOut, 0.05f, Mathf.Max(0f, d) / 0.05f));
                pos[i] = p;
                verts[start + i] = toLocal.MultiplyPoint3x4(p);
                uvs[start + i] = BodyUv(f, p);
            }
            Renormal(start, pos, tris, toLocal, norms);
            var shirtTris = new int[tris.Count];
            for (var i = 0; i < tris.Count; i++) shirtTris[i] = tris[i] - start;
            // 巻きを法線の側へ揃える（襟を面の外へ出すときに、表の側が要る）
            for (var t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = pos[shirtTris[t]], b = pos[shirtTris[t + 1]], c = pos[shirtTris[t + 2]];
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), toLocal.inverse.MultiplyVector(norms[tris[t]])) >= 0f) continue;
                var x = shirtTris[t + 1];
                shirtTris[t + 1] = shirtTris[t + 2];
                shirtTris[t + 2] = x;
            }
            RocketboxGardenWear.Wrap(tris, uvs, verts, norms, weights, BodyU);
            outTris.AddRange(tris);

            // ---- 裾、袖、襟 ----
            var tail = new List<int>();
            var bodice = new RocketboxCompose.Surface(pos.ToArray(), shirtTris);
            Tail(f, bodice, pos, wts, under, legs, toLocal, verts, norms, uvs, weights, tail);
            RocketboxGardenWear.Wrap(tail, uvs, verts, norms, weights, BodyU);
            outTris.AddRange(tail);
            for (var side = 0; side < 2; side++) Sleeve(f, side, bodice, bw, templ, pos, wts, toLocal, verts, norms, uvs, weights, outTris);
            Collar(f, rim, bodice, pos, wts, toLocal, verts, norms, uvs, weights, outTris);
            return (outTris.Count - before) / 3;
        }

        /// <summary>面の外へ gap 以上離す。近くに面が無ければ動かさない</summary>
        static Vector3 Outside(RocketboxCompose.Surface s, Vector3 p, float gap)
        {
            for (var k = 0; k < 3; k++)
            {
                Vector3 q, n;
                var d = s.Signed(p, 0.05f, out q, out n);
                if (float.IsNaN(d) || d >= gap) break;
                p += n * (gap - d);
            }
            return p;
        }

        /// <summary>スカートの、その高さと向き（0〜1。0 が真後ろ）の半径（前後の輪の大きい方）を返す関数</summary>
        static Func<float, float, float> Under(RocketboxDress.Frame f, Vector3[,] skirt)
        {
            int rings = skirt.GetLength(0), segs = skirt.GetLength(1) - 1;
            return (y, turn) =>
            {
                var r = 0f;
                var k0 = Mathf.FloorToInt(Mathf.Repeat(turn, 1f) * segs) % segs;
                for (var j = 0; j + 1 < rings; j++)
                {
                    if (skirt[j, 0].y < y - 0.03f || skirt[j + 1, 0].y > y + 0.03f) continue;
                    for (var e = 0; e < 4; e++)
                    {
                        var q = skirt[j + e % 2, k0 + e / 2];
                        r = Mathf.Max(r, new Vector2(q.x, q.z - f.zc).magnitude);
                    }
                }
                return r;
            };
        }

        /// <summary>
        /// 胸から下をまっすぐ落とす。向きごとの半径を上の高さから持ち越し、下へは少しずつしか細らせない。
        /// 腰の下の裾はスカートの外に広がるので、腰でくびれて段にならないよう、裾の半径から上へもなだらかに広げておく
        /// </summary>
        static void Hang(RocketboxDress.Frame f, List<Vector3> pos, Func<float, float, float> under)
        {
            const int segs = 48;
            const float step = 0.01f, taper = 0.0009f, flare = 0.0032f;
            var top = f.shoulder[0].y - 0.12f;
            var n = Mathf.CeilToInt((top - (f.waistY - 0.03f)) / step) + 1;
            var r = new float[n, segs];
            Func<Vector3, float> col = p => Mathf.Repeat((Mathf.Atan2(p.x, p.z - f.zc) + Mathf.PI) / (2f * Mathf.PI), 1f) * segs;
            foreach (var p in pos)
            {
                var j = Mathf.RoundToInt((top - p.y) / step);
                if (j < 0 || j >= n) continue;
                var k = Mathf.RoundToInt(col(p)) % segs;
                r[j, k] = Mathf.Max(r[j, k], new Vector2(p.x, p.z - f.zc).magnitude);
            }
            for (var j = 1; j < n; j++)
                for (var k = 0; k < segs; k++) r[j, k] = Mathf.Max(r[j, k], r[j - 1, k] - taper);
            for (var k = 0; k < segs; k++) r[n - 1, k] = Mathf.Max(r[n - 1, k], under(f.waistY - 0.045f, k / (float)segs) + TailGap * 0.7f);
            for (var j = n - 2; j >= 0; j--)
                for (var k = 0; k < segs; k++) r[j, k] = Mathf.Max(r[j, k], r[j + 1, k] - flare);
            for (var pass = 0; pass < 3; pass++)
                for (var j = 0; j < n; j++)
                {
                    var row = new float[segs];
                    for (var k = 0; k < segs; k++)
                    {
                        float a = r[j, (k + segs - 1) % segs], b = r[j, k], c = r[j, (k + 1) % segs];
                        row[k] = b <= 0f ? Mathf.Max(a, c) : (a <= 0f || c <= 0f ? b : (a + 2f * b + c) * 0.25f);
                    }
                    for (var k = 0; k < segs; k++) r[j, k] = row[k];
                }
            for (var i = 0; i < pos.Count; i++)
            {
                var p = pos[i];
                var y = (top - p.y) / step;
                if (y <= 0f) continue;
                var j = Mathf.Min(n - 1, Mathf.FloorToInt(y));
                var u = col(p);
                var k = Mathf.FloorToInt(u) % segs;
                var want = Mathf.Lerp(r[j, k], r[j, (k + 1) % segs], u - Mathf.Floor(u));
                var flat = new Vector2(p.x, p.z - f.zc);
                var have = flat.magnitude;
                if (want <= have || have < 1e-4f) continue;
                flat *= Mathf.Lerp(have, want, Mathf.Clamp01(y / 6f)) / have;
                pos[i] = new Vector3(flat.x, p.y, f.zc + flat.y);
            }
        }

        /// <summary>法線を面の形から付け直す。同じ所の頂点はまとめる。向きは元の法線の側</summary>
        static void Renormal(int start, List<Vector3> pos, List<int> tris, Matrix4x4 toLocal, List<Vector3> norms)
        {
            var sum = new Dictionary<long, Vector3>();
            var back = toLocal.inverse;
            for (var t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = pos[tris[t] - start], b = pos[tris[t + 1] - start], c = pos[tris[t + 2] - start];
                var n = Vector3.Cross(b - a, c - a);
                if (Vector3.Dot(n, back.MultiplyVector(norms[tris[t]])) < 0f) n = -n;
                foreach (var p in new[] { a, b, c })
                {
                    Vector3 s;
                    sum.TryGetValue(RocketboxDress.Key(p), out s);
                    sum[RocketboxDress.Key(p)] = s + n;
                }
            }
            for (var i = 0; i < pos.Count; i++)
            {
                Vector3 s;
                if (sum.TryGetValue(RocketboxDress.Key(pos[i]), out s) && s.sqrMagnitude > 1e-14f)
                    norms[start + i] = toLocal.MultiplyVector(s.normalized).normalized;
            }
        }

        static void Tail(RocketboxDress.Frame f, RocketboxCompose.Surface bodice, List<Vector3> pos, List<BoneWeight> wts, Func<float, float, float> under, Func<float, float, BoneWeight> legs,
            Matrix4x4 toLocal, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            const int segs = 72;
            var top = f.waistY + 0.012f;
            Func<float, float> column = th => Mathf.Repeat((th + Mathf.PI) / (2f * Mathf.PI), 1f) * segs;
            // 上の縁: 胴の、その高さの向きごとの半径
            var rTop = new float[segs];
            foreach (var p in pos)
            {
                if (Mathf.Abs(p.y - top) > 0.022f) continue;
                var k = Mathf.RoundToInt(column(Mathf.Atan2(p.x, p.z - f.zc))) % segs;
                rTop[k] = Mathf.Max(rTop[k], new Vector2(p.x, p.z - f.zc).magnitude);
            }
            for (var pass = 0; pass < segs; pass++)
                for (var k = 0; k < segs; k++)
                    if (rTop[k] <= 0f) rTop[k] = Mathf.Max(rTop[(k + segs - 1) % segs], rTop[(k + 1) % segs]);
            rTop = RocketboxGardenWear.Even(rTop);
            var radius = new float[TailRings + 1, segs];
            for (var j = 0; j <= TailRings; j++)
                for (var k = 0; k < segs; k++)
                {
                    var y = Mathf.Lerp(top, f.waistY - TailDrop, j / (float)TailRings);
                    radius[j, k] = Mathf.Max(rTop[k] + 0.0015f, j > 0 ? Mathf.Max(radius[j - 1, k], under(y, k / (float)segs) + TailGap) : 0f);
                }
            Func<int, float, float> around = (j, th) =>
            {
                var u = column(th);
                var k = Mathf.FloorToInt(u) % segs;
                return Mathf.Lerp(radius[j, k], radius[j, (k + 1) % segs], u - Mathf.Floor(u));
            };
            var p2 = new Vector3[TailRings + 1, TailCols + 1];
            for (var j = 0; j <= TailRings; j++)
                for (var c = 0; c <= TailCols; c++)
                {
                    var v = j / (float)TailRings;
                    // 前の開きの分だけ、前の真ん中をあける
                    var y0 = Mathf.Lerp(top, f.waistY - TailDrop, v);
                    var gap = 0.4f;
                    for (var e = 0; e < 4; e++) gap = Mathf.Asin(Mathf.Clamp01((Open(f, y0) + EdgeOut) / around(j, gap)));
                    var th = Mathf.Lerp(gap, 2f * Mathf.PI - gap, c / (float)TailCols);
                    var y = y0 + v * TailNotch * Mathf.Pow(Mathf.Abs(Mathf.Sin(th)), 6f);
                    var r = around(j, th) + 0.004f * v * Mathf.Pow(Mathf.Sin(3f * th), 2f);
                    p2[j, c] = RocketboxGardenWear.Seat(bodice, new Vector3(Mathf.Sin(th) * r, y, f.zc + Mathf.Cos(th) * r), v);
                }
            Grid(p2, (j, c) => new Vector3(p2[j, c].x, 0f, p2[j, c].z - f.zc),
                (j, c) => BodyUv(f, p2[j, c]),
                (j, c) =>
                {
                    var p = p2[j, c];
                    var w = legs(p.y, Mathf.Atan2(p.x, p.z - f.zc));
                    var v = j / (float)TailRings;
                    // 胴と重なる所（上の 1 割）は胴と同じ重み。違えると、ワンピースの腰帯の下の縁が裾の外へ出た
                    if (v >= 0.4f) return w;
                    var near = RocketboxDress.Nearest(pos, p);
                    return near >= 0 ? RocketboxDress.Mix(wts[near], w, Mathf.InverseLerp(0.12f, 0.4f, v)) : w;
                }, toLocal, verts, norms, uvs, weights, outTris);
        }

        static void Sleeve(RocketboxDress.Frame f, int side, RocketboxCompose.Surface bodice, Vector3[] bw, int[] templ, List<Vector3> pos, List<BoneWeight> wts, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            var s = f.shoulder[side];
            var e = f.elbow[side];
            var h = f.hand[side];
            var la = (e - s).magnitude;
            var lb = (h - e).magnitude;
            var a = (e - s) / la;
            var b = (h - e) / lb;
            var total = (1f - SleeveStart) * la + SleeveEnd * lb;
            Func<float, float> at = u => { var d = SleeveStart * la + u * total; return d <= la ? d / la : 1f + (d - la) / lb; };
            Func<float, Vector3> core = t => t <= 1f ? s + a * (t * la) : e + b * ((t - 1f) * lb);
            // 軸の向き。肘の前後 6 cm で上腕から前腕へ回す
            Func<float, Vector3> axis = t => Vector3.Slerp(a, b, RocketboxPaint.Smooth(1f - 0.06f / la, 1f + 0.06f / lb, t)).normalized;
            var chest = new Vector3(0f, s.y - 0.05f, s.z) - s;
            Func<Vector3, Vector3> innerOf = ax => Vector3.ProjectOnPlane(chest, ax).normalized;

            var r = new float[SleeveRings + 1, SleeveSegs];
            foreach (var i in new HashSet<int>(templ))
            {
                float perp;
                if (!Outward(f, bw[i], side, -0.02f)) continue;
                var t = ArmAt(f, bw[i], side, out perp);
                if (perp > 0.085f || t < SleeveStart - 0.04f || t > 1f + SleeveEnd + 0.08f) continue;
                var ax = axis(t);
                var inner = innerOf(ax);
                var v = Vector3.ProjectOnPlane(bw[i] - core(t), ax);
                var k = Mathf.RoundToInt((Mathf.Atan2(Vector3.Dot(v, Vector3.Cross(ax, inner)), Vector3.Dot(v, inner)) + Mathf.PI) / (2f * Mathf.PI) * SleeveSegs) % SleeveSegs;
                for (var j = 0; j <= SleeveRings; j++)
                    if (Mathf.Abs(t - at(j / (float)SleeveRings)) < 0.07f) r[j, k] = Mathf.Max(r[j, k], perp);
            }
            for (var j = 0; j <= SleeveRings; j++)
            {
                for (var pass = 0; pass < SleeveSegs; pass++)
                    for (var k = 0; k < SleeveSegs; k++)
                        if (r[j, k] <= 0f) r[j, k] = Mathf.Max(r[j, (k + SleeveSegs - 1) % SleeveSegs], r[j, (k + 1) % SleeveSegs]);
                var sm = new float[SleeveSegs];
                for (var k = 0; k < SleeveSegs; k++) sm[k] = Mathf.Max(r[j, k], (r[j, (k + SleeveSegs - 1) % SleeveSegs] + r[j, k] + r[j, (k + 1) % SleeveSegs]) / 3f);
                for (var k = 0; k < SleeveSegs; k++) r[j, k] = j > 0 ? Mathf.Max(sm[k], r[j - 1, k] - 0.0015f) : sm[k];
            }
            int upper, fore;
            f.bone.TryGetValue(side == 0 ? "Bip01 L UpperArm" : "Bip01 R UpperArm", out upper);
            f.bone.TryGetValue(side == 0 ? "Bip01 L Forearm" : "Bip01 R Forearm", out fore);
            // 最後の輪は、折り返しの口の厚みを内へ返す
            var p2 = new Vector3[SleeveRings + 2, SleeveSegs + 1];
            for (var j = 0; j <= SleeveRings + 1; j++)
                for (var k = 0; k <= SleeveSegs; k++)
                {
                    var jj = Mathf.Min(j, SleeveRings);
                    var u = jj / (float)SleeveRings;
                    var t = at(u);
                    var ang = k % SleeveSegs / (float)SleeveSegs * 2f * Mathf.PI - Mathf.PI;
                    var ax = axis(t);
                    var inner = innerOf(ax);
                    var dir = Mathf.Cos(ang) * inner + Mathf.Sin(ang) * Vector3.Cross(ax, inner);
                    var ease = SleeveEase * (0.75f + 0.25f * (0.5f - 0.5f * Mathf.Cos(ang)));
                    // 二の腕の途中と肘の上に、布の余りの緩い波
                    ease += 0.002f * Mathf.Sin(u * 21f + 2f * ang) * RocketboxPaint.Smooth(0.15f, 0.3f, u) * RocketboxPaint.Smooth(1f - Cuff, 0.6f, u);
                    var thick = u > 1f - Cuff ? CuffThick : 0f;
                    if (j > SleeveRings) thick = -0.004f;
                    // 前腕の側は袖の半分より先なので、付け根だけが胴へ寄る
                    p2[j, k] = RocketboxGardenWear.Seat(bodice, core(t) + dir * (r[jj, k % SleeveSegs] + ease + thick), u * 1.8f);
                }
            Grid(p2, (j, k) => p2[j, k] - core(at(Mathf.Min(j, SleeveRings) / (float)SleeveRings)),
                (j, k) => new Vector2(SleeveU0 + (0.995f - SleeveU0) * k / SleeveSegs, 1f - 0.49f * Mathf.Min(1f, j / (float)SleeveRings)),
                (j, k) =>
                {
                    var t = at(Mathf.Min(j, SleeveRings) / (float)SleeveRings);
                    var w = RocketboxDress.Mix(new BoneWeight { boneIndex0 = upper, weight0 = 1f }, new BoneWeight { boneIndex0 = fore, weight0 = 1f },
                        RocketboxPaint.Smooth(1f - 0.05f / la, 1f + 0.05f / lb, t));
                    if (t >= 0.24f) return w;
                    var near = RocketboxDress.Nearest(pos, p2[j, k]);
                    return near >= 0 ? RocketboxDress.Mix(wts[near], w, Mathf.InverseLerp(SleeveStart, 0.24f, t)) : w;
                }, toLocal, verts, norms, uvs, weights, outTris);
        }

        /// <summary>襟。襟ぐりの縁（rim）に沿って前の右から後ろを回って前の左へ。立ってから外へ折れ、肩の面の上に載る</summary>
        static void Collar(RocketboxDress.Frame f, List<Vector3> rim, RocketboxCompose.Surface shirt, List<Vector3> pos, List<BoneWeight> wts, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            if (rim.Count < 8) return;
            Func<Vector3, float> turn = p => Mathf.Repeat(Mathf.Atan2(p.x, p.z - f.neckZ), 2f * Mathf.PI);
            rim.Sort((x, y) => turn(x).CompareTo(turn(y)));
            float from = turn(rim[0]), to = turn(rim[rim.Count - 1]);
            var line = new Vector3[CollarCols + 1];
            for (var c = 0; c <= CollarCols; c++)
            {
                var th = Mathf.Lerp(from, to, c / (float)CollarCols);
                var k = 0;
                while (k < rim.Count - 2 && turn(rim[k + 1]) < th) k++;
                line[c] = Vector3.Lerp(rim[k], rim[k + 1], Mathf.InverseLerp(turn(rim[k]), turn(rim[k + 1]), th));
            }
            for (var pass = 0; pass < 4; pass++)
            {
                var next = (Vector3[])line.Clone();
                for (var c = 1; c < CollarCols; c++) next[c] = (line[c - 1] + line[c] * 2f + line[c + 1]) * 0.25f;
                line = next;
            }
            // 断面: 上がりと外への出（m）。立ち、折り、葉の中ほど、葉の縁
            var up = new[] { -0.006f, 0.022f, 0.027f, 0.010f, -0.012f };
            var away = new[] { 0f, 0.001f, 0.008f, 0.022f, 0.036f };
            var p2 = new Vector3[CollarRows, CollarCols + 1];
            for (var c = 0; c <= CollarCols; c++)
            {
                var o = new Vector3(line[c].x, 0f, line[c].z - f.neckZ).normalized;
                // 前の端は葉を下と外へ伸ばして尖らせ、立ちを低くする
                var end = RocketboxPaint.Smooth(0.16f, 0f, Mathf.Min(c, CollarCols - c) / (float)CollarCols);
                var side = Vector3.right * Mathf.Sign(line[c].x);
                for (var j = 0; j < CollarRows; j++)
                {
                    var leaf = Mathf.Max(0, j - 2) * 0.5f;
                    var p = line[c] + Vector3.up * (up[j] * (j < 3 ? 1f - 0.55f * end : 1f) - 0.026f * leaf * end) + o * (away[j] * (1f - 0.35f * end)) + side * (0.018f * leaf * end);
                    p2[j, c] = j >= 2 ? Outside(shirt, p, j == 2 ? 0.010f : 0.007f) : p;
                }
            }
            Grid(p2, (j, c) => new Vector3(line[c].x, 0f, line[c].z - f.neckZ) + Vector3.up * 0.05f,
                (j, c) => new Vector2(BodyU0 + BodyU * c / CollarCols, Mathf.Lerp(CollarV0, CollarV1, j / (CollarRows - 1f))),
                (j, c) => wts[Mathf.Max(0, RocketboxDress.Nearest(pos, line[c]))],
                toLocal, verts, norms, uvs, weights, outTris, CollarRows - 1);
        }

        /// <summary>
        /// 輪 × 列の格子を面にする。法線は格子の隣から出し、outward の側へ向ける。
        /// judge が 0 以上なら、向きはその輪だけで決めて列の全部へ同じに掛ける（立って折れる襟は、輪ごとに外の向きが変わる）
        /// </summary>
        static void Grid(Vector3[,] p, Func<int, int, Vector3> outward, Func<int, int, Vector2> uv, Func<int, int, BoneWeight> weight, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris, int judge = -1)
        {
            int rows = p.GetLength(0), cols = p.GetLength(1);
            var closed = (p[0, 0] - p[0, cols - 1]).sqrMagnitude < 1e-10f;
            Func<int, int, Vector3> normal = (j, c) =>
            {
                var du = p[Mathf.Min(j + 1, rows - 1), c] - p[Mathf.Max(j - 1, 0), c];
                var c0 = c > 0 ? c - 1 : closed ? cols - 2 : 0;
                var c1 = c < cols - 1 ? c + 1 : closed ? 1 : c;
                return Vector3.Cross(du, p[j, c1] - p[j, c0]).normalized;
            };
            var id = new int[rows, cols];
            for (var j = 0; j < rows; j++)
                for (var c = 0; c < cols; c++)
                {
                    var n = normal(j, c);
                    var at = judge >= 0 ? judge : j;
                    if (Vector3.Dot(normal(at, c), outward(at, c)) < 0f) n = -n;
                    id[j, c] = RocketboxDress.Add(verts, norms, uvs, weights, toLocal, p[j, c], n, uv(j, c), weight(j, c));
                }
            for (var j = 0; j + 1 < rows; j++)
                for (var c = 0; c + 1 < cols; c++)
                {
                    outTris.Add(id[j, c]); outTris.Add(id[j + 1, c]); outTris.Add(id[j + 1, c + 1]);
                    outTris.Add(id[j, c]); outTris.Add(id[j + 1, c + 1]); outTris.Add(id[j, c + 1]);
                }
        }

        /// <summary>胴と裾の UV。向きの 0（真後ろ）と 1 のつなぎ目は <see cref="RocketboxGardenWear.Wrap"/> が写しで直す</summary>
        static Vector2 BodyUv(RocketboxDress.Frame f, Vector3 p)
        {
            var v = Mathf.InverseLerp(f.waistY - TailDrop - 0.02f, f.neckY + 0.04f, p.y);
            return new Vector2(BodyU0 + BodyU * (Mathf.Atan2(p.x, p.z - f.zc) + Mathf.PI) / (2f * Mathf.PI), Mathf.Lerp(BodyV0, 1f, v));
        }

        /// <summary>
        /// 絵の一画素の、色に掛ける明るさ（u と v は絵の右上の四分の一の中）。p は束ねた姿勢の位置、on は面のある画素か。
        /// 縫い目・前立て・ボタン・裾の縫い線・袖口の折り返しを、320×180 で潰れないよう太めに描く
        /// </summary>
        public static float Shade(RocketboxDress.Frame f, bool on, Vector3 p, float u, float v)
        {
            if (!on) return 1f;
            var shade = 1f;
            if (u >= SleeveU0 - 0.01f)
            {
                // 袖: 付け根の縫い目、折り返しの上の縁の陰、折り返しは布の裏で少し明るい
                var along = (1f - v) / 0.49f;
                shade *= 1f - 0.20f * RocketboxPaint.Smooth(0.03f, 0f, along);
                shade *= 1f - 0.30f * RocketboxPaint.Smooth(0.03f, 0f, Mathf.Abs(along - (1f - Cuff)));
                if (along > 1f - Cuff) shade *= 1.12f;
                shade *= 1f - 0.22f * RocketboxPaint.Smooth(0.02f, 0f, 1f - along);
                return shade * (1f + 0.05f * Mathf.Sin(along * 23f + u * 60f));
            }
            if (v < BodyV0 - 0.008f)
            {
                // 襟: 立ちは陰、葉は少し明るく、縁に縫い線
                var j = Mathf.InverseLerp(CollarV0, CollarV1, v);
                return (j < 0.45f ? 0.80f : 1.06f) * (1f - 0.18f * RocketboxPaint.Smooth(0.10f, 0.03f, Mathf.Abs(j - 0.88f)));
            }
            var th = Mathf.Atan2(p.x, p.z - f.zc);
            var r = new Vector2(p.x, p.z - f.zc).magnitude;
            var seam = Mathf.Min(Mathf.Abs(Mathf.DeltaAngle(th * Mathf.Rad2Deg, 90f)), Mathf.Abs(Mathf.DeltaAngle(th * Mathf.Rad2Deg, -90f))) * Mathf.Deg2Rad * r;
            shade *= 1f - 0.16f * RocketboxPaint.Smooth(0.004f, 0.001f, seam);
            if (p.z > f.zc)
            {
                // 前の端: 縁の陰、2.6 cm 内の前立ての縫い線、本人の左の前立てにボタン（7.5 cm おき）
                var d = Front(f, p);
                shade *= 1f - 0.20f * RocketboxPaint.Smooth(0.005f, 0f, d);
                shade *= 1f - 0.20f * RocketboxPaint.Smooth(0.003f, 0.001f, Mathf.Abs(d - 0.026f));
                if (p.x < 0f)
                {
                    var cy = f.neckY - 0.06f - Mathf.Round((f.neckY - 0.06f - p.y) / 0.075f) * 0.075f;
                    shade *= 1f + 0.55f * RocketboxPaint.Smooth(0.0065f, 0.0045f, new Vector2(d - 0.013f, p.y - cy).magnitude);
                }
                // 胸の貼り付けポケット（左右）の縁
                var pocket = new Vector2(Mathf.Abs(p.x) - 0.095f, p.y - (f.neckY - 0.17f));
                var box = Mathf.Max(Mathf.Abs(pocket.x) - 0.034f, Mathf.Abs(pocket.y) - 0.040f);
                shade *= 1f - 0.18f * RocketboxPaint.Smooth(0.003f, 0.001f, Mathf.Abs(box));
            }
            // 肩の縫い目
            if (Mathf.Abs(p.x) > 0.06f && p.y > f.neckY - 0.10f)
                shade *= 1f - 0.16f * RocketboxPaint.Smooth(0.004f, 0.001f, Mathf.Abs(p.z - (f.neckZ + 0.012f)));
            // 裾: 縁の陰と縫い線。腰より下は垂れた布の緩いしわ
            var hem = p.y - (f.waistY - TailDrop + TailNotch * Mathf.Pow(Mathf.Abs(Mathf.Sin(th)), 6f));
            shade *= 1f - 0.20f * RocketboxPaint.Smooth(0.007f, 0f, hem);
            shade *= 1f - 0.16f * RocketboxPaint.Smooth(0.003f, 0.001f, Mathf.Abs(hem - 0.018f));
            shade *= 1f + 0.07f * Mathf.Sin(6f * th + 9f * p.y) * RocketboxPaint.Smooth(f.waistY + 0.08f, f.waistY - 0.10f, p.y);
            return shade;
        }
    }
}
