using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 片割れの服を一から作る（既存の服の形は使わない。水を撒く女性のワンピース <see cref="RocketboxDress"/> と同じ作り方）。
    /// 白いワンピースの女性と色で取り違えないよう、淡い青灰のブラウスと紺の長いスカートにする。
    /// - ブラウス（<see cref="Shirt"/>。下ではシャツと呼ぶ）: 亜麻の半袖。小さな開いた襟と、襟の V の下から腰までの前立てがある。裾はスカートの中へ入れる
    ///   - 胴: 体の人（女大 18）の肌と服の面を型にして、数 mm 外へ出した面。V の襟ぐり・腰の切り替え・袖の付け根で、ポリゴンを値の面で切る。ボーンの付き方は型の頂点のまま
    ///   - 腰のたるみ: 腰の切り替えの上 <see cref="BlouseTop"/> の布を外へ膨らませ、ウエストバンドの内へすぼめる（<see cref="Blouse"/>）
    ///   - 袖: 上腕のまわりの筒。長さは上腕の <see cref="SleeveT1"/>。袖口へ少し広がる。袖口は折り返しの帯
    ///   - 襟: 襟ぐりの縁から立ち上がって折り返し、胴の面に寝る（<see cref="Collar"/>）
    /// - スカート（<see cref="Skirt"/>）: ウエストバンドと、そこから、くるぶしの少し上の裾（<see cref="HemY"/>）へ広がる筒。紺。
    ///   縦のひだは幅と深さが不揃いで、谷が鋭く山が丸い（<see cref="PleatAt"/>。絵も同じひだで描く）。
    ///   ボーンはワンピースのスカートと同じく、腰のボーンを中心に脚のボーンを裾へ向けて混ぜる
    /// 形はどれも束ねた姿勢（体の人の骨のまま）で作る。骨の位置は <see cref="RocketboxDress.Frame"/> を使う
    /// </summary>
    public static class RocketboxGardenWear
    {
        // ---- 形の値（m、割合） ----
        /// <summary>襟ぐり: 首の付け根から下へ。前の V の底・横・後ろ（後ろは付け根の上まで。うなじと襟の間を抜けさせない）と、V の左右の幅の半分</summary>
        public const float NeckDropFront = 0.065f, NeckDropSide = 0.016f, NeckDropBack = -0.028f, NeckVHalf = 0.066f;
        /// <summary>胴の面を型から外へ出す量（亜麻のブラウス。ワンピースよりゆったり）</summary>
        public const float BodiceOffset = 0.007f;
        public const float BodiceMin = 0.003f;
        /// <summary>胴の面が上腕を覆う長さ（上腕の長さの割合。袖の付け根の下に隠れる）</summary>
        public const float CapT = 0.16f;
        /// <summary>袖の付け根と袖口（上腕の長さの割合）。半袖</summary>
        public const float SleeveT0 = 0.05f, SleeveT1 = 0.58f;
        /// <summary>袖と腕の間の付け根での隙間、袖口での隙間、袖口の折り返しの帯（袖の長さの割合）と厚み</summary>
        public const float SleeveBase = 0.007f, SleeveHemEase = 0.014f, SleeveCuff = 0.16f, CuffThick = 0.002f;
        /// <summary>胴の下の縁（腰の切り替えからの下がり）。ウエストバンドの内に隠れる</summary>
        const float BodiceHem = 0.012f;
        /// <summary>腰のたるみ: 膨らみの始まる高さと一番膨らむ高さ（腰の切り替えから上へ）、体から外へ出る量（前と後ろ、脇）</summary>
        public const float BlouseTop = 0.060f, BlousePeak = 0.025f, BlouseFront = 0.018f, BlouseSide = 0.010f;
        /// <summary>腰のたるみが、ウエストバンドの表より外へ出る量の下限（前と後ろ、脇）</summary>
        public const float BlouseOver = 0.010f, BlouseOverSide = 0.004f;
        /// <summary>胸の一番出た所から腰のたるみへ布をまっすぐ落とした面まで、胸の下のくぼみを埋める割合（前と斜め前だけ）</summary>
        public const float ChestDrape = 0.6f;
        /// <summary>ウエストバンド: 上の縁の高さ（腰の切り替えから上へ）、高さ、体から外へ出る量、スカートの本体より外へ出る厚み</summary>
        public const float BandTop = 0.010f, BandHeight = 0.035f, BandEase = 0.006f, BandThick = 0.002f;
        /// <summary>バンドのすぐ下で、ギャザーの分だけ外へ出る量と、出切るまでの長さ</summary>
        public const float GatherOut = 0.012f, GatherDrop = 0.03f;
        /// <summary>スカートの裾の平均の高さと半径（腰の真ん中から）</summary>
        public const float HemY = 0.075f, HemR = 0.26f;
        /// <summary>ひだの数、腰と裾での深さ（山から谷まで）、裾の高さの波の振れ幅</summary>
        public const int Pleats = 14;
        public const float PleatWaist = 0.004f, PleatHem = 0.025f, HemWave = 0.006f;
        /// <summary>襟: 首の後ろと横の幅、前の先の幅、外の縁が胴から浮く量、立ち上がりの高さ</summary>
        public const float CollarWidth = 0.032f, CollarPoint = 0.045f, CollarLift = 0.004f, CollarStand = 0.012f;
        /// <summary>スカートの裾で脚の骨に付ける割合（残りは腰の骨）</summary>
        public const float LegShare = 0.85f;
        const int PleatSegs = 8, SkirtSegs = Pleats * PleatSegs, SleeveRings = 8, SleeveSegs = 24;
        const float NeckRadius = RocketboxDress.NeckRadius, NeckMarginFront = 0.12f, NeckMarginSide = 0.02f, NeckMarginBack = 0.03f;

        /// <summary>ブラウスの色（sRGB）。淡い青灰の亜麻</summary>
        public static readonly Color Shirt = new Color(0.64f, 0.71f, 0.76f);
        /// <summary>スカートの色（sRGB）。紺</summary>
        public static readonly Color Skirt = new Color(0.15f, 0.20f, 0.35f);

        /// <summary>襟ぐりの内側（服が覆う側）が正の値（m）。前は V</summary>
        public static float Neck(RocketboxDress.Frame f, Vector3 p)
        {
            var dz = p.z - f.neckZ;
            var th = Mathf.Atan2(p.x, dz);
            var c = Mathf.Cos(th);
            var vee = NeckDropSide + (NeckDropFront - NeckDropSide) * Mathf.Max(0f, 1f - Mathf.Abs(p.x) / NeckVHalf);
            var drop = c >= 0f ? Mathf.Lerp(NeckDropSide, vee, Mathf.Sqrt(c)) : Mathf.Lerp(NeckDropSide, NeckDropBack, Mathf.Sqrt(-c));
            var margin = c >= 0f ? Mathf.Lerp(NeckMarginSide, NeckMarginFront, c * c) : Mathf.Lerp(NeckMarginSide, NeckMarginBack, c * c);
            var radial = new Vector2(p.x, dz).magnitude - (NeckRadius + margin);
            return Mathf.Max((f.neckY - drop) - p.y, p.y < f.neckY + 0.03f ? radial : -1f);
        }

        static float Keep(RocketboxDress.Frame f, Vector3 p, int armSide)
        {
            var g = Neck(f, p);
            g = Mathf.Min(g, p.y - (f.waistY - BodiceHem));
            for (var side = 0; side < 2; side++)
            {
                float t, perp;
                if (f.Arm(p, side, out t, out perp) || armSide == side) g = Mathf.Min(g, (CapT - t) * f.UpperArmLength(side));
            }
            return g;
        }

        /// <summary>頭の人の面で、服の下に隠れる所（襟ぐりより前は 5 mm、後ろは 3 cm 内）</summary>
        public static bool UnderDress(RocketboxDress.Frame f, Vector3 p)
        {
            var back = RocketboxPaint.Smooth(0.2f, -0.4f, Mathf.Cos(Mathf.Atan2(p.x, p.z - f.neckZ)));
            return Neck(f, p) > Mathf.Lerp(0.005f, 0.03f, back);
        }

        /// <summary>体の人の面のうち、服の外に出る所（袖口より先の腕と手）だけを残す。袖の中へ 7 cm 重ねる（腕を伸ばすと、浅い重なりでは袖口から切り口がのぞく）</summary>
        public static int[] KeepArms(RocketboxDress.Frame f, int[] tris, Vector3[] w)
        {
            var kept = new List<int>();
            for (var t = 0; t < tris.Length; t += 3)
            {
                var c = (w[tris[t]] + w[tris[t + 1]] + w[tris[t + 2]]) / 3f;
                var keep = false;
                for (var side = 0; side < 2; side++)
                {
                    var s = f.shoulder[side];
                    var a = (f.elbow[side] - s).normalized;
                    var at = Vector3.Dot(c - s, a) / f.UpperArmLength(side);
                    var perp = ((c - s) - a * Vector3.Dot(c - s, a)).magnitude;
                    var outward = (c.x - s.x) * Mathf.Sign(s.x);
                    if (outward > 0.02f && at > SleeveT1 - 0.07f / f.UpperArmLength(side) && (perp < 0.10f || at > 1f)) keep = true;
                }
                if (keep) { kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]); }
            }
            return kept.ToArray();
        }

        /// <summary>
        /// シャツとスカートのメッシュを作り、verts などへ足して三角の並びを返す（体の人のメッシュの中の位置で）。
        /// templ は型にする体の人の三角（体の面と頭の面）、bw・bn・bwts は体の人の頂点の束ねた姿勢の世界の位置・法線と骨の重み
        /// </summary>
        public static int[] Build(SkinnedMeshRenderer bodySmr, int[] templ, Vector3[] bw, Vector3[] bn, BoneWeight[] bwts,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, out string note)
        {
            var f = RocketboxDress.Frame.Of(bodySmr);
            var toLocal = bodySmr.transform.worldToLocalMatrix;
            var outTris = new List<int>();

            // ---- 胴: 型の三角を値の面で切り、外へ出す ----
            var armBones = new Dictionary<int, int>();
            foreach (var kv in f.bone)
            {
                var n = kv.Key;
                if (!(n.Contains("UpperArm") || n.Contains("Forearm") || n.Contains("Hand") || n.Contains("Finger"))) continue;
                armBones[kv.Value] = n.Contains(" L ") ? 0 : 1;
            }
            // 腰のたるみは型の頂点の間隔より細かい形なので、腰のまわりのポリゴンを先に分ける
            Refine(f, armBones, ref templ, ref bw, ref bn, ref bwts);
            int headBone;
            f.bone.TryGetValue("Bip01 Head", out headBone);
            var g = new Dictionary<int, float>();
            foreach (var i in new HashSet<int>(templ))
            {
                int side;
                g[i] = Keep(f, bw[i], armBones.TryGetValue(bwts[i].boneIndex0, out side) ? side : -1);
                if (bwts[i].boneIndex0 == headBone && bwts[i].weight0 > 0.5f) g[i] = Mathf.Min(g[i], -0.001f);
            }
            var nsum = new Dictionary<long, Vector3>();
            foreach (var i in g.Keys)
            {
                var k = RocketboxDress.Key(bw[i]);
                Vector3 s;
                nsum.TryGetValue(k, out s);
                nsum[k] = s + bn[i];
            }
            Func<Vector3, Vector3> welded = p => { Vector3 s; return nsum.TryGetValue(RocketboxDress.Key(p), out s) ? s.normalized : Vector3.up; };
            var bodiceStart = verts.Count;
            var map = new Dictionary<int, int>();
            var edgeMap = new Dictionary<long, int>();
            var bodPos = new List<Vector3>();
            var bodW = new List<BoneWeight>();
            Func<int, int> orig = i =>
            {
                int o;
                if (map.TryGetValue(i, out o)) return o;
                var n = welded(bw[i]);
                o = RocketboxDress.Add(verts, norms, uvs, weights, toLocal, bw[i] + n * BodiceOffset, n, ShirtUv(f, bw[i]), bwts[i]);
                bodPos.Add(bw[i] + n * BodiceOffset);
                bodW.Add(bwts[i]);
                map[i] = o;
                return o;
            };
            Func<int, int, int> cut = (i, j) =>
            {
                var key = i < j ? ((long)i << 32) | (uint)j : ((long)j << 32) | (uint)i;
                int o;
                if (edgeMap.TryGetValue(key, out o)) return o;
                var t = g[i] / (g[i] - g[j]);
                var p = Vector3.Lerp(bw[i], bw[j], t);
                var n = Vector3.Lerp(welded(bw[i]), welded(bw[j]), t).normalized;
                var w = RocketboxDress.Mix(bwts[i], bwts[j], t);
                o = RocketboxDress.Add(verts, norms, uvs, weights, toLocal, p + n * BodiceOffset, n, ShirtUv(f, p), w);
                bodPos.Add(p + n * BodiceOffset);
                bodW.Add(w);
                edgeMap[key] = o;
                return o;
            };
            int kept = 0, clipped = 0;
            for (var t = 0; t < templ.Length; t += 3)
            {
                var ids = new[] { templ[t], templ[t + 1], templ[t + 2] };
                var inside = 0;
                foreach (var i in ids) if (g[i] >= 0f) inside++;
                if (inside == 0) continue;
                if (inside == 3)
                {
                    outTris.Add(orig(ids[0])); outTris.Add(orig(ids[1])); outTris.Add(orig(ids[2]));
                    kept++;
                    continue;
                }
                var poly = new List<int>();
                for (var e = 0; e < 3; e++)
                {
                    int a = ids[e], b = ids[(e + 1) % 3];
                    if (g[a] >= 0f) poly.Add(orig(a));
                    if ((g[a] >= 0f) != (g[b] >= 0f)) poly.Add(cut(a, b));
                }
                for (var k = 1; k + 1 < poly.Count; k++) { outTris.Add(poly[0]); outTris.Add(poly[k]); outTris.Add(poly[k + 1]); }
                clipped++;
            }
            var bodiceVerts = verts.Count - bodiceStart;
            Smooth(bodiceStart, verts.Count, outTris, bodPos, templ, bw, toLocal, verts, norms);
            var waist = Waist.Of(f, bw, templ, bwts);
            Blouse(f, waist, bodiceStart, outTris, bodPos, toLocal, verts, norms);
            // UV は、ならして膨らませた後の形から決める（型の形で決めると、胸のあいだで絵がゆがんだ）
            for (var i = 0; i < bodPos.Count; i++) uvs[bodiceStart + i] = ShirtUv(f, bodPos[i]);
            EvenWeights(bodiceStart, outTris, bodPos, bodW, weights);
            var neckline = Neckline(bodiceStart, outTris, bodPos);
            Wrap(outTris, uvs, verts, norms, weights, ShirtU);

            // ---- 袖 ----
            var sleeveTris = 0;
            var toWorld = toLocal.inverse;
            var made = new Vector3[verts.Count];
            for (var i = 0; i < made.Length; i++) made[i] = toWorld.MultiplyPoint3x4(verts[i]);
            var bodice = new RocketboxCompose.Surface(made, outTris.ToArray());
            for (var side = 0; side < 2; side++) sleeveTris += Sleeve(f, side, bodice, bw, bwts, armBones, templ, bodPos, bodW, toLocal, verts, norms, uvs, weights, outTris);

            TuckCap(f, bodiceStart, bodPos.Count, toLocal, verts);

            var collarTris = Collar(f, neckline, bodice, bodPos, bodW, toLocal, verts, norms, uvs, weights, outTris);

            // ---- スカートとウエストバンド ----
            var skirtTris = SkirtTube(f, waist, bodPos, bodW, toLocal, verts, norms, uvs, weights, outTris);

            // 表の三角の巻きを法線の向きに揃え、裏の布を内へ下げて足す（ワンピースと同じ）
            for (var t = 0; t < outTris.Count; t += 3)
            {
                int i0 = outTris[t], i1 = outTris[t + 1], i2 = outTris[t + 2];
                var fn = Vector3.Cross(verts[i1] - verts[i0], verts[i2] - verts[i0]);
                if (Vector3.Dot(fn, norms[i0] + norms[i1] + norms[i2]) >= 0f) continue;
                outTris[t + 1] = i2;
                outTris[t + 2] = i1;
            }
            var lining = new Dictionary<int, int>();
            var front = outTris.Count;
            for (var t = 0; t < front; t += 3)
            {
                var ids = new int[3];
                for (var e = 0; e < 3; e++)
                {
                    var i = outTris[t + e];
                    int c;
                    if (!lining.TryGetValue(i, out c))
                    {
                        verts.Add(verts[i] - norms[i] * LiningGap);
                        norms.Add(-norms[i]);
                        // ブラウスの裏は絵の陰の色の帯から取る。表と同じ絵だと、上を向いた袖口の裏に日が当たって表より白く見えた。
                        // スカートの裏は、座った形へ作り直す時に UV で列を見分けるので、表と同じ UV のままにする（紺なので白くは見えない）
                        uvs.Add(LiningUv(uvs[i]));
                        weights.Add(weights[i]);
                        c = verts.Count - 1;
                        lining[i] = c;
                    }
                    ids[e] = c;
                }
                outTris.Add(ids[0]); outTris.Add(ids[2]); outTris.Add(ids[1]);
            }

            note = string.Format(CultureInfo.InvariantCulture,
                "シャツとスカート: 胴 {0} 頂点（型の三角をそのまま {1}、切った {2}。襟ぐりは首の付け根の {3:0.0}/{4:0.0}/{5:0.0} cm 下、腰の切り替え {6:0.000} m）、" +
                "袖 {7} ポリゴン（上腕の {8:0.00}〜{9:0.00}）、襟 {10}、スカートとウエストバンド {11}（ひだ {12} 本、裾 {13:0.00} m、半径 {14:0.00} m）、裏の布も合わせて {15}",
                bodiceVerts, kept, clipped, NeckDropFront * 100f, NeckDropSide * 100f, NeckDropBack * 100f, f.waistY,
                sleeveTris, SleeveT0, SleeveT1, collarTris, skirtTris, Pleats, HemY, HemR, outTris.Count / 3);
            return outTris.ToArray();
        }

        /// <summary>背中の真ん中をまたぐ胴のポリゴンの、小さい側の頂点を写して右へずらす（UV が 0 と 1 でつながる所）。wide は胴の UV の幅</summary>
        internal static void Wrap(List<int> outTris, List<Vector2> uvs, List<Vector3> verts, List<Vector3> norms, List<BoneWeight> weights, float wide)
        {
            var copy = new Dictionary<int, int>();
            for (var t = 0; t < outTris.Count; t += 3)
            {
                float lo = float.MaxValue, hi = float.MinValue;
                for (var e = 0; e < 3; e++) { var u = uvs[outTris[t + e]].x; lo = Mathf.Min(lo, u); hi = Mathf.Max(hi, u); }
                if (hi - lo < wide * 0.5f) continue;
                for (var e = 0; e < 3; e++)
                {
                    var i = outTris[t + e];
                    if (uvs[i].x >= hi - wide * 0.5f) continue;
                    int c;
                    if (!copy.TryGetValue(i, out c))
                    {
                        verts.Add(verts[i]);
                        norms.Add(norms[i]);
                        uvs.Add(new Vector2(uvs[i].x + wide, uvs[i].y));
                        weights.Add(weights[i]);
                        c = verts.Count - 1;
                        copy[i] = c;
                    }
                    outTris[t + e] = c;
                }
            }
        }

        /// <summary>輪の半径の向きごとの凹凸をならす。頂点の有無で決まる向きごとの最大は、一つおきに尖る</summary>
        internal static float[] Even(float[] r)
        {
            var o = (float[])r.Clone();
            for (var pass = 0; pass < 6; pass++)
            {
                var p = (float[])o.Clone();
                for (var k = 0; k < o.Length; k++) o[k] = (p[(k + o.Length - 1) % o.Length] + p[k] * 2f + p[(k + 1) % o.Length]) * 0.25f;
            }
            return o;
        }

        /// <summary>
        /// 袖と裾の付け根の点を胴の面へ寄せる。付け根の輪は胴の面のすぐ外、長さの三割で元の筒へ戻す。
        /// 寄せないと、肩の丸みの一番太い所で測った輪が肩から浮き、袖の上の縁が段になって見えた
        /// </summary>
        internal static Vector3 Seat(RocketboxCompose.Surface bodice, Vector3 p, float u)
        {
            Vector3 q, n;
            if (u >= 0.3f || float.IsInfinity(bodice.Closest(p, 0.06f, out q, out n))) return p;
            var on = q + (p - q).normalized * 0.002f;
            return Vector3.Lerp(on, p, RocketboxPaint.Smooth(0f, 0.3f, u));
        }

        /// <summary>型の段をならす（ワンピースの胴と同じ手順。縁は動かさず、型の面から BodiceMin より内へ入れない）</summary>
        internal static void Smooth(int start, int end, List<int> tris, List<Vector3> bodPos, int[] templ, Vector3[] bw, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, float min = BodiceMin)
        {
            var count = end - start;
            var rep = new int[count];
            var byKey = new Dictionary<long, int>();
            for (var i = 0; i < count; i++)
            {
                var k = RocketboxDress.Key(bodPos[i]);
                int r;
                if (!byKey.TryGetValue(k, out r)) { r = i; byKey[k] = i; }
                rep[i] = r;
            }
            var nb = new Dictionary<int, HashSet<int>>();
            var edgeCount = new Dictionary<long, int>();
            for (var t = 0; t < tris.Count; t += 3)
            {
                var ids = new[] { tris[t] - start, tris[t + 1] - start, tris[t + 2] - start };
                if (ids[0] < 0 || ids[0] >= count || ids[1] < 0 || ids[1] >= count || ids[2] < 0 || ids[2] >= count) continue;
                for (var e = 0; e < 3; e++)
                {
                    int a = rep[ids[e]], b = rep[ids[(e + 1) % 3]];
                    if (a == b) continue;
                    HashSet<int> s;
                    if (!nb.TryGetValue(a, out s)) nb[a] = s = new HashSet<int>();
                    s.Add(b);
                    if (!nb.TryGetValue(b, out s)) nb[b] = s = new HashSet<int>();
                    s.Add(a);
                    var key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int c;
                    edgeCount.TryGetValue(key, out c);
                    edgeCount[key] = c + 1;
                }
            }
            var border = new HashSet<int>();
            foreach (var kv in edgeCount)
                if (kv.Value == 1) { border.Add((int)(kv.Key >> 32)); border.Add((int)(kv.Key & 0xffffffff)); }
            var pos = new Vector3[count];
            for (var i = 0; i < count; i++) pos[i] = bodPos[rep[i]];
            var surf = new RocketboxCompose.Surface(bw, templ);
            for (var it = 0; it < 30; it++)
            {
                var next = (Vector3[])pos.Clone();
                foreach (var kv in nb)
                {
                    if (border.Contains(kv.Key)) continue;
                    var avg = Vector3.zero;
                    foreach (var j in kv.Value) avg += pos[j];
                    avg /= kv.Value.Count;
                    var p = Vector3.Lerp(pos[kv.Key], avg, 0.5f);
                    Vector3 q, n;
                    var d = surf.Signed(p, 0.03f, out q, out n);
                    if (!float.IsNaN(d) && d < min) p += n * (min - d);
                    next[kv.Key] = p;
                }
                pos = next;
            }
            for (var i = 0; i < count; i++)
            {
                var p = pos[rep[i]];
                bodPos[i] = p;
                verts[start + i] = toLocal.MultiplyPoint3x4(p);
            }
            var acc = new Vector3[count];
            for (var t = 0; t < tris.Count; t += 3)
            {
                var ids = new[] { tris[t] - start, tris[t + 1] - start, tris[t + 2] - start };
                if (ids[0] < 0 || ids[0] >= count || ids[1] < 0 || ids[1] >= count || ids[2] < 0 || ids[2] >= count) continue;
                var fn = Vector3.Cross(pos[rep[ids[1]]] - pos[rep[ids[0]]], pos[rep[ids[2]]] - pos[rep[ids[0]]]);
                var old = toLocal.inverse.MultiplyVector(norms[start + ids[0]]);
                if (Vector3.Dot(fn, old) < 0f) fn = -fn;
                foreach (var id in ids) acc[rep[id]] += fn;
            }
            for (var i = 0; i < count; i++)
            {
                var n = acc[rep[i]];
                if (n.sqrMagnitude < 1e-12f) continue;
                norms[start + i] = toLocal.MultiplyVector(n.normalized).normalized;
            }
        }

        /// <summary>まっすぐな半袖。上腕のまわりの筒で、腕の太さに SleeveBase のゆとりを足す。袖口は折り返しの帯で CuffThick だけ厚い</summary>
        static int Sleeve(RocketboxDress.Frame f, int side, RocketboxCompose.Surface bodice, Vector3[] bw, BoneWeight[] bwts, Dictionary<int, int> armBones, int[] templ, List<Vector3> bodPos, List<BoneWeight> bodW, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            var s = f.shoulder[side];
            var len = f.UpperArmLength(side);
            var a = (f.elbow[side] - s) / len;
            var chest = new Vector3(0f, s.y - 0.05f, s.z);
            var inner = Vector3.ProjectOnPlane(chest - s, a).normalized;
            var side2 = Vector3.Cross(a, inner).normalized;
            var rRing = new float[SleeveRings + 1, SleeveSegs];
            // 腕のボーンに付いた面だけで測る。脇の胴の頂点を拾うと、袖が風船のように張り出した。
            // 上腕の途中は頂点がまばらなので、面の上の点を拾う
            const int fine = 8;
            for (var tri = 0; tri < templ.Length; tri += 3)
            for (var m = 0; m < (fine + 1) * (fine + 1); m++)
            {
                int i0 = templ[tri], i1 = templ[tri + 1], i2 = templ[tri + 2];
                if (!armBones.ContainsKey(bwts[i0].boneIndex0) || !armBones.ContainsKey(bwts[i1].boneIndex0) || !armBones.ContainsKey(bwts[i2].boneIndex0)) break;
                int b1 = m % (fine + 1), b2 = m / (fine + 1);
                if (b1 + b2 > fine) continue;
                var p = bw[i0] + (bw[i1] - bw[i0]) * (b1 / (float)fine) + (bw[i2] - bw[i0]) * (b2 / (float)fine);
                float t, perp;
                if (!f.Arm(p, side, out t, out perp) || t < SleeveT0 - 0.04f || t > SleeveT1 + 0.05f) continue;
                var v = Vector3.ProjectOnPlane(p - s, a);
                var ang = Mathf.Atan2(Vector3.Dot(v, side2), Vector3.Dot(v, inner));
                var k = ((int)Mathf.Round((ang + Mathf.PI) / (2f * Mathf.PI) * SleeveSegs)) % SleeveSegs;
                for (var j = 0; j <= SleeveRings; j++)
                    if (Mathf.Abs(t - Mathf.Lerp(SleeveT0, SleeveT1, j / (float)SleeveRings)) < 0.04f) rRing[j, k] = Mathf.Max(rRing[j, k], perp);
            }
            for (var j = 0; j <= SleeveRings; j++)
            {
                for (var pass = 0; pass < SleeveSegs; pass++)
                    for (var k = 0; k < SleeveSegs; k++)
                        if (rRing[j, k] <= 0f) rRing[j, k] = Mathf.Max(rRing[j, (k + SleeveSegs - 1) % SleeveSegs], rRing[j, (k + 1) % SleeveSegs]);
                var sm = new float[SleeveSegs];
                for (var k = 0; k < SleeveSegs; k++) sm[k] = Mathf.Max(rRing[j, k], (rRing[j, (k + SleeveSegs - 1) % SleeveSegs] + rRing[j, k] + rRing[j, (k + 1) % SleeveSegs]) / 3f);
                // 袖口へ向けては腕に沿って細くなる
                for (var k = 0; k < SleeveSegs; k++) rRing[j, k] = sm[k];
            }
            int upper;
            f.bone.TryGetValue(side == 0 ? "Bip01 L UpperArm" : "Bip01 R UpperArm", out upper);
            var grid = new int[SleeveRings + 1, SleeveSegs + 1];
            var pos = new Vector3[SleeveRings + 1, SleeveSegs + 1];
            for (var j = 0; j <= SleeveRings; j++)
            {
                var u = j / (float)SleeveRings;
                var t = Mathf.Lerp(SleeveT0, SleeveT1, u);
                for (var k = 0; k <= SleeveSegs; k++)
                {
                    var kk = k % SleeveSegs;
                    var ang = kk / (float)SleeveSegs * 2f * Mathf.PI - Mathf.PI;
                    var dir = Mathf.Cos(ang) * inner + Mathf.Sin(ang) * side2;
                    // 外の側は少し余らせる（綿の袖が腕から離れて垂れる）
                    var outer = 0.5f - 0.5f * Mathf.Cos(ang);
                    var cuff = u > 1f - SleeveCuff ? CuffThick : 0f;
                    var r = rRing[j, kk] + Mathf.Lerp(SleeveBase, SleeveHemEase, u) * (0.7f + 0.3f * outer) + cuff;
                    pos[j, k] = Seat(bodice, s + a * (t * len) + dir * r, u);
                }
            }
            for (var j = 0; j <= SleeveRings; j++)
                for (var k = 0; k <= SleeveSegs; k++)
                {
                    var p = pos[j, k];
                    var du = pos[Mathf.Min(j + 1, SleeveRings), k] - pos[Mathf.Max(j - 1, 0), k];
                    var dv = pos[j, (k + 1) % (SleeveSegs + 1)] - pos[j, (k + SleeveSegs) % (SleeveSegs + 1)];
                    var n = Vector3.Cross(du, dv).normalized;
                    var radial = Vector3.ProjectOnPlane(p - s, a);
                    if (Vector3.Dot(n, radial) < 0f) n = -n;
                    var bwv = new BoneWeight { boneIndex0 = upper, weight0 = 1f };
                    var u = j / (float)SleeveRings;
                    if (u < 0.3f)
                    {
                        var near = RocketboxDress.Nearest(bodPos, p);
                        if (near >= 0) bwv = RocketboxDress.Mix(bodW[near], bwv, Mathf.Clamp01(u / 0.3f));
                    }
                    grid[j, k] = RocketboxDress.Add(verts, norms, uvs, weights, toLocal, p, n,
                        new Vector2(Mathf.Lerp(RightU, 1f, k / (float)SleeveSegs), Mathf.Lerp(1f, SleeveV, u)), bwv);
                }
            var tris = 0;
            for (var j = 0; j < SleeveRings; j++)
                for (var k = 0; k < SleeveSegs; k++)
                {
                    outTris.Add(grid[j, k]); outTris.Add(grid[j + 1, k]); outTris.Add(grid[j + 1, k + 1]);
                    outTris.Add(grid[j, k]); outTris.Add(grid[j + 1, k + 1]); outTris.Add(grid[j, k + 1]);
                    tris += 2;
                }
            return tris;
        }

        // ---- 腰のまわり -----------------------------------------------------------

        /// <summary>腰のまわりのポリゴンを、辺の真ん中で分けて細かくする。分けるかどうかは辺の位置だけで決めるので、となりのポリゴンと隙間ができない</summary>
        static void Refine(RocketboxDress.Frame f, Dictionary<int, int> armBones, ref int[] templ, ref Vector3[] bw, ref Vector3[] bn, ref BoneWeight[] bwts)
        {
            var v = new List<Vector3>(bw);
            var n = new List<Vector3>(bn);
            var w = new List<BoneWeight>(bwts);
            var tris = new List<int>(templ);
            for (var pass = 0; pass < 4; pass++)
            {
                var mids = new Dictionary<long, int>();
                Func<int, int, int> mid = (a, b) =>
                {
                    if (armBones.ContainsKey(w[a].boneIndex0) && armBones.ContainsKey(w[b].boneIndex0)) return -1;
                    var p = (v[a] + v[b]) * 0.5f;
                    var h = p.y - f.waistY;
                    if (h < -0.03f || h > BlouseTop + 0.015f) return -1;
                    if ((v[a] - v[b]).magnitude < (h < 0.035f ? 0.009f : 0.018f)) return -1;
                    var key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int o;
                    if (mids.TryGetValue(key, out o)) return o;
                    v.Add(p);
                    n.Add((n[a] + n[b]).normalized);
                    w.Add(RocketboxDress.Mix(w[a], w[b], 0.5f));
                    return mids[key] = v.Count - 1;
                };
                var next = new List<int>();
                Action<int, int, int> put = (a, b, c) => { next.Add(a); next.Add(b); next.Add(c); };
                for (var t = 0; t < tris.Count; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    int ab = mid(a, b), bc = mid(b, c), ca = mid(c, a);
                    var cuts = (ab >= 0 ? 1 : 0) + (bc >= 0 ? 1 : 0) + (ca >= 0 ? 1 : 0);
                    if (cuts == 0) { put(a, b, c); continue; }
                    if (cuts == 3) { put(a, ab, ca); put(ab, b, bc); put(ca, bc, c); put(ab, bc, ca); continue; }
                    // 一つだけ切る辺か、一つだけ切らない辺が ab に来るよう回す
                    while (cuts == 1 ? ab < 0 : ab >= 0)
                    {
                        int a0 = a, ab0 = ab;
                        a = b; b = c; c = a0;
                        ab = bc; bc = ca; ca = ab0;
                    }
                    if (cuts == 1) { put(a, ab, c); put(ab, b, c); }
                    else { put(c, ca, bc); put(a, b, bc); put(a, bc, ca); }
                }
                if (next.Count == tris.Count) break;
                tris = next;
            }
            templ = tris.ToArray();
            bw = v.ToArray();
            bn = n.ToArray();
            bwts = w.ToArray();
        }

        /// <summary>腰から下の体の太さと、そこから決めるウエストバンドの半径（向きごと）</summary>
        sealed class Waist
        {
            const int Bins = 144;
            readonly List<Vector3> at = new List<Vector3>();
            RocketboxDress.Frame f;
            float[] top, bottom;

            public static Waist Of(RocketboxDress.Frame f, Vector3[] bw, int[] templ, BoneWeight[] bwts)
            {
                var o = new Waist { f = f };
                var hip = new HashSet<int>();
                foreach (var n in new[] { "Bip01 Pelvis", "Bip01 Spine", "Bip01 Spine1", "Bip01 Spine2", "Bip01 L Thigh", "Bip01 R Thigh", "Bip01 L Calf", "Bip01 R Calf" })
                {
                    int b;
                    if (f.bone.TryGetValue(n, out b)) hip.Add(b);
                }
                // 脚は頂点がまばらなので、面の上の点を拾う。x は向き、y は高さ、z は半径
                const int fine = 6;
                for (var t = 0; t < templ.Length; t += 3)
                {
                    int i0 = templ[t], i1 = templ[t + 1], i2 = templ[t + 2];
                    if (!hip.Contains(bwts[i0].boneIndex0) || !hip.Contains(bwts[i1].boneIndex0) || !hip.Contains(bwts[i2].boneIndex0)) continue;
                    if (Mathf.Min(bw[i0].y, Mathf.Min(bw[i1].y, bw[i2].y)) > f.waistY + 0.05f) continue;
                    for (var a = 0; a <= fine; a++)
                        for (var b = 0; a + b <= fine; b++)
                        {
                            var p = bw[i0] + (bw[i1] - bw[i0]) * (a / (float)fine) + (bw[i2] - bw[i0]) * (b / (float)fine);
                            var r = new Vector2(p.x, p.z - f.zc).magnitude;
                            if (r < 0.35f) o.at.Add(new Vector3(Mathf.Atan2(p.x, p.z - f.zc), p.y, r));
                        }
                }
                o.top = o.Body(f.waistY - 0.005f, f.waistY + 0.020f);
                o.bottom = o.Body(f.waistY - 0.035f, f.waistY - 0.010f);
                return o;
            }

            /// <summary>高さ y0〜y1 の体の太さ（向きごと）。布は尻の谷間へ沈まずに渡るので、向きのまわりで膨らませてからならし、谷を埋める</summary>
            public float[] Body(float y0, float y1)
            {
                var r = new float[Bins];
                foreach (var p in at)
                    if (p.y >= y0 && p.y <= y1) { var k = Bin(p.x); r[k] = Mathf.Max(r[k], p.z); }
                for (var pass = 0; pass < Bins; pass++)
                {
                    var had = (float[])r.Clone();
                    var open = false;
                    for (var k = 0; k < Bins; k++)
                        if (had[k] <= 0f) { r[k] = Mathf.Max(had[(k + Bins - 1) % Bins], had[(k + 1) % Bins]); open = true; }
                    if (!open) break;
                }
                var wide = new float[Bins];
                for (var k = 0; k < Bins; k++)
                    for (var d = -5; d <= 5; d++) wide[k] = Mathf.Max(wide[k], r[(k + d + Bins) % Bins]);
                return Even(wide);
            }

            static int Bin(float th) { return ((int)Mathf.Round((th + Mathf.PI) / (2f * Mathf.PI) * Bins)) % Bins; }

            public static float At(float[] r, float th)
            {
                var x = Mathf.Repeat((th + Mathf.PI) / (2f * Mathf.PI), 1f) * Bins;
                var k = Mathf.FloorToInt(x) % Bins;
                return Mathf.Lerp(r[k], r[(k + 1) % Bins], x - Mathf.Floor(x));
            }

            /// <summary>ウエストバンドの表の半径</summary>
            public float Band(float th, float y)
            {
                return Mathf.Lerp(At(top, th), At(bottom, th), Mathf.InverseLerp(f.waistY + BandTop, f.waistY + BandTop - BandHeight, y)) + BandEase;
            }
        }

        /// <summary>腰のたるみの、向きごとの大きさの割合（0.65〜1）。いつも同じ形になる</summary>
        static float BlouseShare(float th)
        {
            return 0.825f + 0.175f * (0.5f * Mathf.Sin(5f * th + 0.9f) + 0.3f * Mathf.Sin(8f * th + 2.3f) + 0.2f * Mathf.Sin(13f * th + 4.1f));
        }

        /// <summary>胸の一番出た所の、向きごとの半径（x）と高さ（y）。布は胸のあいだへ沈まずに渡る</summary>
        static Vector2[] Chest(RocketboxDress.Frame f, int start, List<int> tris, List<Vector3> bodPos)
        {
            const int bins = 72, fine = 6;
            var r = new float[bins];
            var at = new float[bins];
            for (var t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = bodPos[tris[t] - start], b = bodPos[tris[t + 1] - start], c = bodPos[tris[t + 2] - start];
                for (var m = 0; m <= fine; m++)
                    for (var n = 0; m + n <= fine; n++)
                    {
                        var p = a + (b - a) * (m / (float)fine) + (c - a) * (n / (float)fine);
                        if (p.y < f.neckY - 0.25f || p.y > f.neckY - 0.10f || p.z < f.zc) continue;
                        var k = Mathf.RoundToInt((Mathf.Atan2(p.x, p.z - f.zc) + Mathf.PI) / (2f * Mathf.PI) * bins) % bins;
                        var far = new Vector2(p.x, p.z - f.zc).magnitude;
                        if (far > r[k]) { r[k] = far; at[k] = p.y; }
                    }
            }
            for (var k = 0; k < bins; k++) if (at[k] == 0f) at[k] = f.neckY - 0.17f;
            var wide = new float[bins];
            for (var k = 0; k < bins; k++)
                for (var d = -2; d <= 2; d++) wide[k] = Mathf.Max(wide[k], r[(k + d + bins) % bins]);
            wide = Even(wide);
            at = Even(at);
            var o = new Vector2[bins];
            for (var k = 0; k < bins; k++) o[k] = new Vector2(wide[k], at[k]);
            return o;
        }

        /// <summary>胸の下のくぼみを埋め、腰の切り替えの上の布を外へ膨らませ、その下をウエストバンドの内へすぼめる。胴の下の縁はバンドの内に隠れる</summary>
        static void Blouse(RocketboxDress.Frame f, Waist waist, int start, List<int> tris, List<Vector3> bodPos, Matrix4x4 toLocal, List<Vector3> verts, List<Vector3> norms)
        {
            var moved = new HashSet<long>();
            var chest = Chest(f, start, tris, bodPos);
            var limit = 0f;
            for (var i = 0; i < bodPos.Count; i++)
            {
                var p = bodPos[i];
                var h = p.y - f.waistY;
                var th = Mathf.Atan2(p.x, p.z - f.zc);
                var c = Mathf.Cos(th);
                var x = Mathf.Repeat((th + Mathf.PI) / (2f * Mathf.PI), 1f) * chest.Length;
                var apex = Vector2.Lerp(chest[Mathf.FloorToInt(x) % chest.Length], chest[(Mathf.FloorToInt(x) + 1) % chest.Length], x - Mathf.Floor(x));
                var front = RocketboxPaint.Smooth(0.25f, 0.65f, c);
                if (h > BlouseTop && (front <= 0f || p.y > apex.y)) continue;
                var r = new Vector2(p.x, p.z - f.zc).magnitude;
                var band = waist.Band(th, p.y);
                var inside = band - 0.005f;
                // 胴の面は型からすでに BodiceOffset だけ外にある。体がくびれている向きでも、膨らみはバンドの表より外へかぶさる
                var share = BlouseShare(th);
                var full = Mathf.Max(r + Mathf.Lerp(BlouseSide, BlouseFront, c * c) * share - BodiceOffset * 0.5f, band + Mathf.Lerp(BlouseOverSide, BlouseOver, c * c) * share);
                // 胸の一番出た所から腰のたるみへ、まっすぐ落ちる面
                var low = band + BlouseOver * share;
                var straight = Mathf.Lerp(low, apex.x, Mathf.InverseLerp(BlousePeak, apex.y - f.waistY, h));
                var draped = r + Mathf.Max(0f, straight - r) * ChestDrape * front;
                if (h <= BandTop - 0.002f) r = inside;
                else if (h < BlousePeak)
                {
                    var q = Mathf.InverseLerp(BlousePeak, BandTop - 0.002f, h);
                    r = Mathf.Lerp(inside, full, Mathf.Sqrt(1f - q * q));
                }
                else r = Mathf.Lerp(full, draped, RocketboxPaint.Smooth(BlousePeak, BlouseTop, h));
                p = new Vector3(Mathf.Sin(th) * r, p.y, f.zc + c * r);
                bodPos[i] = p;
                verts[start + i] = toLocal.MultiplyPoint3x4(p);
                moved.Add(RocketboxDress.Key(p));
                limit = Mathf.Max(limit, p.y);
            }
            // 動かした所の法線を面の形から出し直す
            var sum = new Dictionary<long, Vector3>();
            for (var t = 0; t < tris.Count; t += 3)
            {
                Vector3 a = bodPos[tris[t] - start], b = bodPos[tris[t + 1] - start], c = bodPos[tris[t + 2] - start];
                if (Mathf.Min(a.y, Mathf.Min(b.y, c.y)) > limit) continue;
                var n = Vector3.Cross(b - a, c - a);
                var m = (a + b + c) / 3f;
                if (n.x * m.x + n.z * (m.z - f.zc) < 0f) n = -n;
                foreach (var p in new[] { a, b, c })
                {
                    var k = RocketboxDress.Key(p);
                    if (!moved.Contains(k)) continue;
                    Vector3 s;
                    sum.TryGetValue(k, out s);
                    sum[k] = s + n;
                }
            }
            for (var i = 0; i < bodPos.Count; i++)
            {
                Vector3 s;
                if (sum.TryGetValue(RocketboxDress.Key(bodPos[i]), out s) && s.sqrMagnitude > 1e-16f) norms[start + i] = toLocal.MultiplyVector(s.normalized).normalized;
            }
        }

        /// <summary>
        /// 胴の頂点のボーンの重みを、となりとならす。型の体の重みは背骨のボーンの境で段になり、
        /// 上体をひねって傾けると、まっすぐな前立てがその段で折れて見えた
        /// </summary>
        static void EvenWeights(int start, List<int> tris, List<Vector3> bodPos, List<BoneWeight> bodW, List<BoneWeight> weights)
        {
            var rep = new int[bodPos.Count];
            var byKey = new Dictionary<long, int>();
            for (var i = 0; i < rep.Length; i++)
            {
                var k = RocketboxDress.Key(bodPos[i]);
                int r;
                if (!byKey.TryGetValue(k, out r)) { r = i; byKey[k] = i; }
                rep[i] = r;
            }
            var near = new Dictionary<int, HashSet<int>>();
            for (var t = 0; t < tris.Count; t++)
            {
                int a = rep[tris[t] - start], b = rep[tris[t - t % 3 + (t + 1) % 3] - start];
                if (a == b) continue;
                HashSet<int> s;
                if (!near.TryGetValue(a, out s)) near[a] = s = new HashSet<int>();
                s.Add(b);
                if (!near.TryGetValue(b, out s)) near[b] = s = new HashSet<int>();
                s.Add(a);
            }
            for (var pass = 0; pass < 10; pass++)
            {
                var old = bodW.ToArray();
                foreach (var kv in near)
                {
                    var sum = new Dictionary<int, float>();
                    Action<BoneWeight, float> add = (w, share) =>
                    {
                        float o;
                        sum.TryGetValue(w.boneIndex0, out o); sum[w.boneIndex0] = o + w.weight0 * share;
                        sum.TryGetValue(w.boneIndex1, out o); sum[w.boneIndex1] = o + w.weight1 * share;
                        sum.TryGetValue(w.boneIndex2, out o); sum[w.boneIndex2] = o + w.weight2 * share;
                        sum.TryGetValue(w.boneIndex3, out o); sum[w.boneIndex3] = o + w.weight3 * share;
                    };
                    add(old[kv.Key], 0.5f);
                    foreach (var j in kv.Value) add(old[j], 0.5f / kv.Value.Count);
                    var ids = new int[sum.Count];
                    var ws = new float[sum.Count];
                    sum.Keys.CopyTo(ids, 0);
                    sum.Values.CopyTo(ws, 0);
                    bodW[kv.Key] = RocketboxDress.Top4(ids, ws);
                }
            }
            for (var i = 0; i < rep.Length; i++)
            {
                bodW[i] = bodW[rep[i]];
                weights[start + i] = bodW[i];
            }
        }

        /// <summary>袖の付け根の下に隠れる胴の端を、腕の芯へ 4 mm 寄せる。寄せないと、腕を動かしたときに袖の面から点になってのぞく</summary>
        static void TuckCap(RocketboxDress.Frame f, int start, int count, Matrix4x4 toLocal, List<Vector3> verts)
        {
            var toWorld = toLocal.inverse;
            for (var i = start; i < start + count; i++)
            {
                var p = toWorld.MultiplyPoint3x4(verts[i]);
                for (var side = 0; side < 2; side++)
                {
                    float t, perp;
                    if (!f.Arm(p, side, out t, out perp) || t < SleeveT0) continue;
                    var s = f.shoulder[side];
                    var a = (f.elbow[side] - s).normalized;
                    var radial = Vector3.ProjectOnPlane(p - s, a);
                    p -= radial.normalized * Mathf.Min(0.004f * RocketboxPaint.Smooth(SleeveT0 + 0.05f, SleeveT0 + 0.09f, t), radial.magnitude * 0.5f);
                    verts[i] = toLocal.MultiplyPoint3x4(p);
                }
            }
        }

        // ---- 襟 -----------------------------------------------------------------

        /// <summary>胴の襟ぐりの縁を、V の底から +x の側へ一回りする点の並びで返す</summary>
        static List<Vector3> Neckline(int start, List<int> tris, List<Vector3> bodPos)
        {
            var at = new Dictionary<long, Vector3>();
            var edges = new Dictionary<(long, long), int>();
            for (var t = 0; t < tris.Count; t += 3)
                for (var e = 0; e < 3; e++)
                {
                    Vector3 p = bodPos[tris[t + e] - start], q = bodPos[tris[t + (e + 1) % 3] - start];
                    long a = RocketboxDress.Key(p), b = RocketboxDress.Key(q);
                    at[a] = p;
                    at[b] = q;
                    if (a == b) continue;
                    var key = a < b ? (a, b) : (b, a);
                    int c;
                    edges.TryGetValue(key, out c);
                    edges[key] = c + 1;
                }
            var next = new Dictionary<long, List<long>>();
            Action<long, long> link = (a, b) => { List<long> l; if (!next.TryGetValue(a, out l)) next[a] = l = new List<long>(); l.Add(b); };
            foreach (var kv in edges)
                if (kv.Value == 1) { link(kv.Key.Item1, kv.Key.Item2); link(kv.Key.Item2, kv.Key.Item1); }
            List<Vector3> best = null;
            var high = float.MinValue;
            var seen = new HashSet<long>();
            foreach (var first in next.Keys)
            {
                if (seen.Contains(first)) continue;
                var loop = new List<Vector3>();
                var k = first;
                while (true)
                {
                    seen.Add(k);
                    loop.Add(at[k]);
                    var found = false;
                    foreach (var o in next[k]) if (!seen.Contains(o)) { k = o; found = true; break; }
                    if (!found) break;
                }
                if (loop.Count < 12) continue;
                var y = 0f;
                foreach (var p in loop) y += p.y / loop.Count;
                if (y > high) { high = y; best = loop; }
            }
            if (best == null) throw new InvalidOperationException("襟ぐりの縁が見つからない");
            var low = 0;
            for (var i = 1; i < best.Count; i++) if (best[i].y < best[low].y) low = i;
            var ring = new List<Vector3>();
            for (var i = 0; i < best.Count; i++) ring.Add(best[(low + i) % best.Count]);
            if (ring[ring.Count / 4].x < 0f) { ring.Reverse(); ring.Insert(0, ring[ring.Count - 1]); ring.RemoveAt(ring.Count - 1); }
            return ring;
        }

        const int CollarSegs = 44;

        /// <summary>小さな開いた襟。襟ぐりの縁から立ち上がり、折り返して胴の面に寝る。前の端は V の底の少し上で終わり、先が尖る</summary>
        static int Collar(RocketboxDress.Frame f, List<Vector3> ring, RocketboxCompose.Surface bodice, List<Vector3> bodPos, List<BoneWeight> bodW, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            const float gap = 0.020f;
            const int rows = 5;
            var length = 0f;
            var along = new List<float> { 0f };
            for (var i = 0; i < ring.Count; i++) { length += (ring[(i + 1) % ring.Count] - ring[i]).magnitude; along.Add(length); }
            Func<float, Vector3> on = d =>
            {
                var i = 0;
                while (i < ring.Count - 1 && along[i + 1] < d) i++;
                return Vector3.Lerp(ring[i], ring[(i + 1) % ring.Count], Mathf.InverseLerp(along[i], along[i + 1], d));
            };
            var c = new Vector3[CollarSegs + 1];
            for (var i = 0; i <= CollarSegs; i++) c[i] = on(Mathf.Lerp(gap, length - gap, i / (float)CollarSegs));
            for (var pass = 0; pass < 5; pass++)
            {
                var o = (Vector3[])c.Clone();
                for (var i = 1; i < CollarSegs; i++) c[i] = (o[i - 1] + o[i] * 2f + o[i + 1]) * 0.25f;
            }
            Func<Vector3, float, Vector3> lay = (p, lift) =>
            {
                Vector3 q, n;
                if (float.IsInfinity(bodice.Closest(p, 0.06f, out q, out n))) return p;
                return q + Outward(f, q, n) * lift;
            };
            // 布の落ちる向き。襟ぐりの V と横のつなぎ目で折れるので、向きもならす（ならさないと外の縁が欠けて見えた）
            var fall = new Vector3[CollarSegs + 1];
            var up = new Vector3[CollarSegs + 1];
            var run = new Vector3[CollarSegs + 1];
            for (var i = 0; i <= CollarSegs; i++)
            {
                run[i] = (c[Mathf.Min(i + 1, CollarSegs)] - c[Mathf.Max(i - 1, 0)]).normalized;
                Vector3 q, n;
                bodice.Closest(c[i], 0.06f, out q, out n);
                up[i] = Outward(f, q, n);
                fall[i] = Vector3.Cross(run[i], up[i]).normalized;
                if (Neck(f, c[i] + fall[i] * 0.015f) < Neck(f, c[i] - fall[i] * 0.015f)) fall[i] = -fall[i];
            }
            Action<Vector3[], int> even = (a, passes) =>
            {
                for (var pass = 0; pass < passes; pass++)
                {
                    var o = (Vector3[])a.Clone();
                    for (var i = 1; i < CollarSegs; i++) a[i] = (o[i - 1] + o[i] * 2f + o[i + 1]).normalized;
                }
            };
            even(fall, 24);
            even(up, 4);
            var pos = new Vector3[rows, CollarSegs + 1];
            for (var i = 0; i <= CollarSegs; i++)
            {
                var end = Mathf.Min(i, CollarSegs - i) / (float)CollarSegs * (length - 2f * gap);
                var width = Mathf.Lerp(CollarPoint, CollarWidth, RocketboxPaint.Smooth(0f, 0.05f, end));
                var stand = CollarStand * RocketboxPaint.Smooth(-0.01f, 0.07f, end);
                var ahead = (i * 2 < CollarSegs ? -run[i] : run[i]) * (0.014f * (1f - RocketboxPaint.Smooth(0f, 0.045f, end)));
                pos[0, i] = c[i] - up[i] * 0.001f;
                pos[1, i] = c[i] + (Vector3.up * 0.75f - fall[i] * 0.25f) * stand + up[i] * 0.003f;
                pos[2, i] = lay(c[i] + fall[i] * (width * 0.22f) + ahead * 0.22f, 0.004f + stand * 0.35f);
                pos[3, i] = lay(c[i] + fall[i] * (width * 0.6f) + ahead * 0.6f, 0.007f);
                pos[4, i] = lay(c[i] + fall[i] * width + ahead, CollarLift);
            }
            // 外の縁をならして、胴の面に置き直す。前の先の角は残す
            for (var pass = 0; pass < 12; pass++)
                for (var j = 3; j < rows; j++)
                {
                    var o = new Vector3[CollarSegs + 1];
                    for (var i = 0; i <= CollarSegs; i++) o[i] = pos[j, i];
                    for (var i = 2; i < CollarSegs - 1; i++) pos[j, i] = (o[i - 1] + o[i] * 2f + o[i + 1]) * 0.25f;
                }
            for (var i = 0; i <= CollarSegs; i++)
            {
                pos[3, i] = lay(pos[3, i], 0.007f);
                pos[4, i] = lay(pos[4, i], CollarLift);
            }
            for (var pass = 0; pass < 3; pass++)
                for (var j = 3; j < rows; j++)
                {
                    var o = new Vector3[CollarSegs + 1];
                    for (var i = 0; i <= CollarSegs; i++) o[i] = pos[j, i];
                    for (var i = 2; i < CollarSegs - 1; i++) pos[j, i] = (o[i - 1] + o[i] * 2f + o[i + 1]) * 0.25f;
                }
            Func<Vector3, Vector3> fromNeck = p => new Vector3(p.x, 0f, p.z - f.neckZ).normalized;
            return Grid(pos, (j, i) => j == 0 ? fromNeck(pos[j, i]) : j == 1 ? Vector3.up + fromNeck(pos[j, i]) : Outward(f, pos[j, i], Vector3.zero),
                (j, i) => new Vector2(Mathf.Lerp(RightU, 1f, i / (float)CollarSegs), Mathf.Lerp(CollarV0, CollarV1, j / (float)(rows - 1))),
                (j, i) => bodW[RocketboxDress.Nearest(bodPos, pos[j, i])],
                false, toLocal, verts, norms, uvs, weights, outTris);
        }

        /// <summary>胴の面の法線 n を外へ向ける（n が 0 なら、胴の芯から外への向きを返す）</summary>
        static Vector3 Outward(RocketboxDress.Frame f, Vector3 p, Vector3 n)
        {
            var away = p - new Vector3(p.x * 0.5f, f.neckY - 0.12f, f.neckZ);
            if (n == Vector3.zero) return away.normalized;
            return Vector3.Dot(n, away) < 0f ? -n : n;
        }

        /// <summary>格子に並べた点から面を作る。法線は点の並びから出し、hint の向きへ揃える。closed なら最後の列は最初の列と同じ所にある</summary>
        static int Grid(Vector3[,] pos, Func<int, int, Vector3> hint, Func<int, int, Vector2> uv, Func<int, int, BoneWeight> weight, bool closed, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            int rows = pos.GetLength(0) - 1, cols = pos.GetLength(1) - 1;
            var id = new int[rows + 1, cols + 1];
            for (var j = 0; j <= rows; j++)
                for (var k = 0; k <= cols; k++)
                {
                    var du = pos[Mathf.Min(j + 1, rows), k] - pos[Mathf.Max(j - 1, 0), k];
                    var dv = closed ? pos[j, k == cols ? 1 : k + 1] - pos[j, k == 0 ? cols - 1 : k - 1] : pos[j, Mathf.Min(k + 1, cols)] - pos[j, Mathf.Max(k - 1, 0)];
                    var n = Vector3.Cross(du, dv).normalized;
                    if (Vector3.Dot(n, hint(j, k)) < 0f) n = -n;
                    id[j, k] = RocketboxDress.Add(verts, norms, uvs, weights, toLocal, pos[j, k], n, uv(j, k), weight(j, k));
                }
            for (var j = 0; j < rows; j++)
                for (var k = 0; k < cols; k++)
                {
                    outTris.Add(id[j, k]); outTris.Add(id[j + 1, k]); outTris.Add(id[j + 1, k + 1]);
                    outTris.Add(id[j, k]); outTris.Add(id[j + 1, k + 1]); outTris.Add(id[j, k + 1]);
                }
            return rows * cols * 2;
        }

        // ---- スカート --------------------------------------------------------------

        static float[] pleatEdge, pleatDepth;

        static void PreparePleats()
        {
            if (pleatEdge != null) return;
            var edge = new float[Pleats + 1];
            var depth = new float[Pleats];
            for (var i = 0; i < Pleats; i++)
            {
                edge[i + 1] = edge[i] + Mathf.Lerp(0.65f, 1.35f, Hash(i * 7 + 3, 11));
                depth[i] = Mathf.Lerp(0.7f, 1.3f, Hash(i * 5 + 1, 29));
            }
            for (var i = 1; i <= Pleats; i++) edge[i] /= edge[Pleats] > 0f && i < Pleats ? edge[Pleats] : 1f;
            edge[Pleats] = 1f;
            pleatDepth = depth;
            pleatEdge = edge;
        }

        const float PleatRound = 0.7f;

        /// <summary>ひだの山の高さの平均。山をこの値だけ下げると、ひだを入れても半径の平均が変わらない</summary>
        const float PleatMean = 0.70f;

        /// <summary>
        /// 向き th のひだ。山の高さ（谷 0、山 1。谷は鋭く山は丸い）を返す。t はひだの中の位置（谷から次の谷まで 0〜1）、deep はそのひだの深さの割合（0.7〜1.3）。
        /// ひだの幅と深さは決まった乱数で、いつも同じ形になる
        /// </summary>
        public static float PleatAt(float th, out float t, out float deep)
        {
            PreparePleats();
            var x = Mathf.Repeat((th + Mathf.PI) / (2f * Mathf.PI), 1f);
            var i = 0;
            while (i < Pleats - 1 && pleatEdge[i + 1] <= x) i++;
            t = Mathf.InverseLerp(pleatEdge[i], pleatEdge[i + 1], x);
            // 谷ではとなりのひだとつながる深さにする
            var other = pleatDepth[(t < 0.5f ? i + Pleats - 1 : i + 1) % Pleats];
            deep = Mathf.Lerp((pleatDepth[i] + other) * 0.5f, pleatDepth[i], RocketboxPaint.Smooth(0f, 0.5f, Mathf.Min(t, 1f - t)));
            return Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * t)), PleatRound);
        }

        /// <summary>スカートの筒とウエストバンド。スカートの上の縁はバンドの内に隠れる</summary>
        static int SkirtTube(RocketboxDress.Frame f, Waist waist, List<Vector3> bodPos, List<BoneWeight> bodW, Matrix4x4 toLocal,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, List<int> outTris)
        {
            PreparePleats();
            // 縦の列。ひだの谷に必ず列が来るように、ひだごとに同じ数で分ける
            var turn = new float[SkirtSegs + 1];
            for (var k = 0; k <= SkirtSegs; k++)
            {
                var i = Mathf.Min(k / PleatSegs, Pleats - 1);
                turn[k] = Mathf.Lerp(pleatEdge[i], pleatEdge[i + 1], (k - i * PleatSegs) / (float)PleatSegs);
            }
            Func<int, float> angle = k => turn[k % SkirtSegs] * 2f * Mathf.PI - Mathf.PI;
            var yTop = f.waistY + 0.012f;
            var bandLow = f.waistY + BandTop - BandHeight;
            var ringY = new List<float> { bandLow + 0.012f, bandLow, bandLow - 0.010f, bandLow - 0.022f, bandLow - 0.040f, bandLow - 0.070f };
            const int down = 13;
            var from = ringY[ringY.Count - 1];
            for (var j = 1; j <= down; j++) ringY.Add(Mathf.Lerp(from, HemY, j / (float)down));

            int pel, lt, rt, lc, rc;
            f.bone.TryGetValue("Bip01 Pelvis", out pel);
            f.bone.TryGetValue("Bip01 L Thigh", out lt);
            f.bone.TryGetValue("Bip01 R Thigh", out rt);
            f.bone.TryGetValue("Bip01 L Calf", out lc);
            f.bone.TryGetValue("Bip01 R Calf", out rc);
            var total = yTop - HemY;
            Func<float, float, BoneWeight> legWeight = (y, th) =>
            {
                var s = Mathf.Clamp01((yTop - y) / total);
                var wp = Mathf.Lerp(1f, 1f - LegShare, RocketboxPaint.Smooth(0f, 0.6f, s));
                var legs = 1f - wp;
                var sl = RocketboxPaint.Smooth(0.45f, -0.45f, Mathf.Sin(th));
                var calf = 0.5f * RocketboxPaint.Smooth(f.kneeY + 0.05f, f.kneeY - 0.20f, y);
                return RocketboxDress.Top4(new[] { pel, lt, rt, lc, rc }, new[] { wp, legs * sl * (1f - calf), legs * (1f - sl) * (1f - calf), legs * sl * calf, legs * (1f - sl) * calf });
            };
            // バンドは胴の一番近い頂点と同じ付き方にして、胴と一緒に曲げる。違えると、背を曲げた時に胴の縁がバンドから出る
            var waistW = new BoneWeight[SkirtSegs + 1];
            for (var k = 0; k <= SkirtSegs; k++)
            {
                var th = angle(k);
                var r = waist.Band(th, f.waistY);
                waistW[k] = bodW[RocketboxDress.Nearest(bodPos, new Vector3(Mathf.Sin(th) * r, f.waistY - 0.004f, f.zc + Mathf.Cos(th) * r))];
            }

            var pos = new Vector3[ringY.Count, SkirtSegs + 1];
            for (var j = 0; j < ringY.Count; j++)
            {
                var y = ringY[j];
                var body = waist.Body(y - 0.025f, y + 0.025f);
                var u = Mathf.Clamp01((bandLow - y) / (bandLow - HemY));
                var depth = Mathf.Lerp(PleatWaist, PleatHem, Mathf.Pow(u, 0.8f));
                // 腰まわりは体に近く沿わせ、下は歩く脚の分だけ離す
                var clear = Mathf.Lerp(0.006f, 0.02f, RocketboxPaint.Smooth(f.kneeY + 0.15f, f.kneeY, y));
                for (var k = 0; k <= SkirtSegs; k++)
                {
                    var th = angle(k);
                    float t, deep;
                    var ridge = PleatAt(th, out t, out deep);
                    if (k % PleatSegs == 0) ridge = 0f;
                    var top = waist.Band(th, bandLow) - BandThick;
                    float r;
                    if (j == 0) r = top - 0.002f;
                    else
                    {
                        r = top + GatherOut * RocketboxPaint.Smooth(0f, GatherDrop, bandLow - y) + (HemR + 0.005f - top - GatherOut) * Mathf.Pow(u, 0.85f);
                        // 体からの離れは谷の所で測る
                        if (j > 1) r = Mathf.Max(r, Waist.At(body, th) + clear + depth * deep * PleatMean);
                        r += depth * deep * (ridge - PleatMean) * (j == 1 ? 0.3f : 1f);
                    }
                    var wave = HemWave * Mathf.Pow(u, 4f) * (ridge * 2f - 1f);
                    pos[j, k] = new Vector3(Mathf.Sin(th) * r, y + wave, f.zc + Mathf.Cos(th) * r);
                }
            }
            Func<Vector3, Vector3> away = p => new Vector3(p.x, 0f, p.z - f.zc);
            // UV の高さは裾の波を除いた輪の高さで決める（座った形の道具が段を UV の値で分ける）
            var tris = Grid(pos, (j, k) => away(pos[j, k]),
                (j, k) => new Vector2(turn[k], 0.5f * (1f - Mathf.Clamp01((yTop - ringY[j]) / total))),
                (j, k) => RocketboxDress.Mix(waistW[k], legWeight(ringY[j], angle(k)), RocketboxPaint.Smooth(bandLow, bandLow - 0.08f, ringY[j])),
                true, toLocal, verts, norms, uvs, weights, outTris);

            // ウエストバンド。上と下の縁は内へ折り込んで厚みを見せる
            var bandY = new[] { BandTop - 0.004f, BandTop, BandTop - 0.003f, BandTop - BandHeight + 0.003f, BandTop - BandHeight, BandTop - BandHeight + 0.003f };
            var bandIn = new[] { 0.004f, 0.0015f, 0f, 0f, 0.001f, 0.004f };
            var bandAt = new[] { 0f, 0.06f, 0.14f, 0.86f, 0.94f, 1f };
            var band = new Vector3[bandY.Length, SkirtSegs + 1];
            for (var j = 0; j < bandY.Length; j++)
                for (var k = 0; k <= SkirtSegs; k++)
                {
                    var th = angle(k);
                    var r = waist.Band(th, f.waistY + bandY[j]) - bandIn[j];
                    band[j, k] = new Vector3(Mathf.Sin(th) * r, f.waistY + bandY[j], f.zc + Mathf.Cos(th) * r);
                }
            tris += Grid(band, (j, k) => away(band[j, k]),
                (j, k) => new Vector2(turn[k] * 0.98f, Mathf.Lerp(BandV1, BandV0, bandAt[j])), (j, k) => waistW[k],
                true, toLocal, verts, norms, uvs, weights, outTris);
            return tris;
        }

        // ---- 布の絵の置き方（UV） ------------------------------------------------------
        // 下の半分がスカート。上の半分は、下の縁にウエストバンド、左に胴、右の上に袖（左右で同じ絵）、右の下に襟

        const float BandV0 = 0.508f, BandV1 = 0.540f, ShirtV = 0.555f, CollarV0 = 0.560f, CollarV1 = 0.660f, SleeveV = 0.680f, RightU = 0.72f;

        /// <summary>シャツの胴の UV: 腰の真ん中のまわりの向きと、胴の下の縁から首の付け根までの高さ</summary>
        static Vector2 ShirtUv(RocketboxDress.Frame f, Vector3 p)
        {
            var v = Mathf.InverseLerp(f.waistY - BodiceHem - 0.002f, f.neckY + 0.03f, p.y);
            // 向きの 0（真後ろ）と 1 のつなぎ目は Wrap が写しで直す
            var u = (Mathf.Atan2(p.x, p.z - f.zc) + Mathf.PI) / (2f * Mathf.PI);
            return new Vector2(ShirtU * u, Mathf.Lerp(ShirtV, 1f, v));
        }

        const float ShirtU = 0.68f;

        /// <summary>UV がスカートの布なら、ウエストバンドの下の縁からの下がり（m）。バンドとブラウスは 0</summary>
        public static float WaistDown(RocketboxDress.Frame f, Vector2 uv)
        {
            if (uv.y >= 0.5f) return 0f;
            var y = Mathf.Lerp(HemY, f.waistY + 0.012f, uv.y * 2f);
            return Mathf.Max(0f, f.waistY + BandTop - BandHeight - y);
        }

        const float LiningGap = 0.0008f;

        /// <summary>
        /// ブラウスの裏の布が使う陰の色の帯（襟の絵と袖の絵のあいだ。左の半分が胴と襟、右の半分が袖）と、布の色に掛ける明るさ（リニア）。
        /// 腕を上げると袖口の裏は上を向いて日をまともに受けるので、胴と襟の裏より暗くする
        /// </summary>
        const float LiningV0 = 0.664f, LiningV1 = 0.676f, LiningBody = 0.3f, LiningSleeve = 0.17f;

        /// <summary>裏の布の UV。uv は表の UV。スカートとウエストバンドは表と同じ</summary>
        static Vector2 LiningUv(Vector2 uv)
        {
            var part = PartAt(uv.x, uv.y);
            if (part == Part.Skirt || part == Part.Band) return uv;
            return new Vector2(Mathf.Lerp(RightU, 1f, part == Part.Sleeve ? 0.75f : 0.25f), (LiningV0 + LiningV1) * 0.5f);
        }

        // ---- 布の絵 -------------------------------------------------------------

        /// <summary>
        /// シャツとスカートの絵を描く（n×n）。組み合わせたメッシュの服の面の組（一番後ろ）を UV に並べ、画素ごとの束ねた姿勢の位置から描く。
        /// 320×180 と 32 段の量子化で消えないよう、線は太く、明暗の差は量子化の 2 段より大きくする:
        /// - 布の地: 画素ごとの細かい粒と、糸のむら、大きなむら（綿の平織り）
        /// - シャツ: 前立てとボタン、ウエストバンドから斜めに上がるしわ、腰のたるみの陰、胸の下と脇の下の陰、襟の落とす陰、縫い目、袖口の折り返しとしわ
        /// - スカート: ウエストバンドとボタン、バンドの下のギャザー、形と同じひだの陰（<see cref="PleatAt"/>）、裾の縫い線
        /// </summary>
        public static Color[] Paint(RocketboxPerson who, int n, out string note)
        {
            var bodySmr = AssetDatabase.LoadAssetAtPath<GameObject>(who.BodyFrom.Model).GetComponentInChildren<SkinnedMeshRenderer>();
            var f = RocketboxDress.Frame.Of(bodySmr);
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(who.CompositeMesh);
            if (mesh == null) throw new InvalidOperationException("組み合わせたメッシュが無い: " + who.CompositeMesh);
            var M = bodySmr.transform.localToWorldMatrix;
            var lv = mesh.vertices;
            var wv = new Vector3[lv.Length];
            for (var i = 0; i < lv.Length; i++) wv[i] = M.MultiplyPoint3x4(lv[i]);
            var uv = mesh.uv;
            var tris = mesh.GetTriangles(mesh.subMeshCount - 1);
            var s = RocketboxPaint.Surface.Of(wv, uv, tris, n);
            var collarEdge = CollarEdge(wv, uv, tris);
            var px = new Color[n * n];
            Func<Color, Vector3> lin = c => new Vector3(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b));
            var shirt = lin(Shirt);
            var skirt = lin(Skirt);
            var k512 = 512f / n;
            int onCount = 0;
            for (var y = 0; y < n; y++)
                for (var x = 0; x < n; x++)
                {
                    var i = y * n + x;
                    var u = (x + 0.5f) / n;
                    var v = (y + 0.5f) / n;
                    var part = PartAt(u, v);
                    // 布の地（平織り: 縦横の糸のむら）
                    var shade = 1f;
                    shade += (Hash(x, y) - 0.5f) * 0.05f;
                    shade += (Noise(x * 0.5f * k512, y * 0.05f * k512) - 0.5f) * 0.05f;
                    shade += (Noise(x * 0.05f * k512 + 50f, y * 0.5f * k512) - 0.5f) * 0.04f;
                    shade += (Noise(x * 0.02f * k512 + 11f, y * 0.02f * k512 + 7f) - 0.5f) * 0.05f;
                    if (u > RightU && v > LiningV0 && v < LiningV1) shade = u > (RightU + 1f) * 0.5f ? LiningSleeve : LiningBody;
                    else if (s.On[i])
                    {
                        onCount++;
                        var p = s.P[i];
                        switch (part)
                        {
                            case Part.Skirt: shade *= SkirtShade(f, p); break;
                            case Part.Band: shade *= BandShade(f, p, v); break;
                            case Part.Body: shade *= BodyShade(f, p, collarEdge); break;
                            case Part.Sleeve: shade *= SleeveShade(f, p, u); break;
                            default: shade *= CollarShade(u, v); break;
                        }
                    }
                    var col = (part == Part.Skirt || part == Part.Band ? skirt : shirt) * shade;
                    px[i] = new Color(Mathf.LinearToGammaSpace(Mathf.Clamp01(col.x)), Mathf.LinearToGammaSpace(Mathf.Clamp01(col.y)), Mathf.LinearToGammaSpace(Mathf.Clamp01(col.z)), 1f);
                }
            note = string.Format(CultureInfo.InvariantCulture, "シャツとスカートの絵: {0}×{0}、布の画素 {1}、シャツ {2}、スカート {3}", n, onCount, Shirt, Skirt);
            return px;
        }

        enum Part { Skirt, Band, Body, Sleeve, Collar }

        static Part PartAt(float u, float v)
        {
            if (v < 0.5f) return Part.Skirt;
            if (v < (BandV1 + ShirtV) * 0.5f) return Part.Band;
            if (u < (ShirtU + RightU) * 0.5f + 0.01f) return Part.Body;
            return v < (CollarV1 + SleeveV) * 0.5f ? Part.Collar : Part.Sleeve;
        }

        /// <summary>芯から width までを depth だけ暗くする線</summary>
        static float Line(float distance, float width, float depth)
        {
            return 1f - depth * RocketboxPaint.Smooth(width, width * 0.3f, Mathf.Abs(distance));
        }

        static float SkirtShade(RocketboxDress.Frame f, Vector3 p)
        {
            var th = Mathf.Atan2(p.x, p.z - f.zc);
            var r = new Vector2(p.x, p.z - f.zc).magnitude;
            var down = f.waistY + BandTop - BandHeight - p.y;
            var u = Mathf.Clamp01(down / (f.waistY + BandTop - BandHeight - HemY));
            // 形と同じひだ。谷は狭く暗く、山は広く明るい。裾へ向けて強く
            float t, deep;
            var ridge = PleatAt(th, out t, out deep);
            var fold = Mathf.Lerp(0.60f, 1.5f, RocketboxPaint.Smooth(0.15f, 1f, ridge)) * Mathf.Lerp(1.08f, 0.92f, t);
            var shade = Mathf.Lerp(1f, fold, Mathf.Lerp(0.55f, 1f, Mathf.Pow(u, 0.6f)) * Mathf.Clamp(deep, 0.8f, 1.1f));
            // ウエストバンドの下のギャザー。10 cm で消える
            var gather = Mathf.Sin(th * 41f + 1.3f * Mathf.Sin(th * 7f)) * 0.7f + Mathf.Sin(th * 67f + 0.7f) * 0.3f;
            shade *= 1f + 0.18f * gather * RocketboxPaint.Smooth(0.10f, 0.02f, down);
            shade *= 1f - 0.30f * RocketboxPaint.Smooth(0.012f, 0f, down);
            // 裾: 縁の陰と、2.5 cm 上の縫い線
            var hem = p.y - HemY - HemWave * (ridge * 2f - 1f);
            shade *= 1f - 0.30f * RocketboxPaint.Smooth(0.012f, 0.002f, hem);
            shade *= 1f - 0.25f * RocketboxPaint.Smooth(0.004f, 0.0012f, Mathf.Abs(hem - 0.025f)) * Dash(th * r, 0.010f);
            return shade;
        }

        static float BandShade(RocketboxDress.Frame f, Vector3 p, float v)
        {
            var at = Mathf.InverseLerp(BandV0, BandV1, v);
            var shade = 0.80f * Line(at - 0.14f, 0.10f, 0.35f) * Line(at - 0.86f, 0.10f, 0.25f);
            shade *= 1f + 0.25f * RocketboxPaint.Smooth(0.25f, 0f, Mathf.Abs(at - 0.55f));
            // 前の左寄りのボタン（模型は裏返して使うので、x の正の側が本人の左になる）
            if (p.z > f.zc)
            {
                var d = new Vector2(p.x - 0.035f, p.y - (f.waistY + BandTop - BandHeight * 0.5f)).magnitude;
                shade *= 1f - 0.5f * RocketboxPaint.Smooth(0.010f, 0.008f, d);
                shade *= 1f + 5f * RocketboxPaint.Smooth(0.0075f, 0.0055f, d);
            }
            return shade;
        }

        static float BodyShade(RocketboxDress.Frame f, Vector3 p, List<Vector3> collarEdge)
        {
            var th = Mathf.Atan2(p.x, p.z - f.zc);
            var r = new Vector2(p.x, p.z - f.zc).magnitude;
            var c = Mathf.Cos(th);
            var up = p.y - f.waistY;
            var under = f.neckY - p.y;
            var shade = 1f;
            // 胸の下の柔らかい陰（前だけ）と、胸の上の明るい所
            var chest = RocketboxPaint.Smooth(0.45f, 0.85f, c);
            shade *= 1f - 0.15f * chest * Bell(under - 0.245f, 0.045f);
            shade *= 1f + 0.06f * chest * Bell(under - 0.16f, 0.04f);
            // 脇の下の陰
            shade *= 1f - 0.22f * RocketboxPaint.Smooth(0.55f, 0.15f, Mathf.Abs(c)) * RocketboxPaint.Smooth(0.30f, 0.19f, under) * RocketboxPaint.Smooth(0.10f, 0.17f, under);
            // 腰のたるみ: バンドのすぐ上は暗く、膨らみの上は明るい。細かいギャザーは 5 cm で消える
            var fromBand = up - BandTop;
            shade *= 1f - 0.30f * RocketboxPaint.Smooth(0.015f, 0.003f, fromBand);
            shade *= 1f + 0.08f * Bell(fromBand - 0.024f, 0.010f);
            shade *= 1f + 0.09f * (Mathf.Sin(th * 33f + 1.7f * Mathf.Sin(th * 5f)) * 0.7f + Mathf.Sin(th * 53f) * 0.3f) * RocketboxPaint.Smooth(0.055f, 0.012f, fromBand);
            // バンドから斜めに上がる引きつれのしわ
            foreach (var w in Creases()) shade *= w.Shade(th, fromBand - 0.004f, r);
            // 前立てとボタン
            var low = f.neckY - NeckDropFront;
            if (p.z > f.zc && c > 0.8f && p.y < low + 0.015f)
            {
                var ax = Mathf.Abs(p.x);
                shade *= Line(ax - 0.012f, 0.0042f, 0.42f);
                shade *= 1f + 0.05f * RocketboxPaint.Smooth(0.011f, 0.009f, ax);
                for (var b = 0; b < Buttons; b++)
                {
                    var cy = Mathf.Lerp(low - 0.022f, f.waistY + 0.048f, b / (float)(Buttons - 1));
                    var d = new Vector2(p.x, p.y - cy).magnitude;
                    shade *= 1f - 0.45f * RocketboxPaint.Smooth(0.0085f, 0.0065f, d);
                    shade *= 1f + 1.2f * RocketboxPaint.Smooth(0.0058f, 0.0042f, d);
                }
            }
            // 縫い目: 脇と肩
            var side = Mathf.Min(Mathf.Abs(Wrap(th - Mathf.PI * 0.5f)), Mathf.Abs(Wrap(th + Mathf.PI * 0.5f))) * r;
            shade *= Line(side, 0.004f, 0.18f);
            if (Mathf.Abs(p.x) > 0.06f && under < 0.10f) shade *= Line(p.z - (f.neckZ + 0.012f), 0.004f, 0.18f);
            // 襟の外の縁が落とす陰
            if (under < NeckDropFront + 0.08f)
            {
                var d = float.MaxValue;
                for (var k = 0; k + 1 < collarEdge.Count; k++)
                {
                    var a = collarEdge[k];
                    var ab = collarEdge[k + 1] - a;
                    var t = ab.sqrMagnitude < 1e-12f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude);
                    d = Mathf.Min(d, (p - a - ab * t).magnitude);
                }
                shade *= 1f - 0.34f * RocketboxPaint.Smooth(0.011f, 0.004f, d);
            }
            return shade;
        }

        static float SleeveShade(RocketboxDress.Frame f, Vector3 p, float u)
        {
            var side = p.x < 0f ? 0 : 1;
            float t, perp;
            f.Arm(p, side, out t, out perp);
            var len = f.UpperArmLength(side);
            var root = (t - SleeveT0) * len;
            var hem = (SleeveT1 - t) * len;
            var cuff = SleeveCuff * (SleeveT1 - SleeveT0) * len;
            // 付け根の縫い目、袖口の折り返しの縁とその上の陰
            var shade = Line(root, 0.006f, 0.18f);
            shade *= Line(hem - cuff, 0.004f, 0.28f);
            shade *= 1f + 0.07f * RocketboxPaint.Smooth(cuff, cuff * 0.6f, hem);
            shade *= 1f - 0.22f * RocketboxPaint.Smooth(0.005f, 0.001f, hem);
            // 腕のまわりの向き。0 と 1 が体の側、0.5 が外の側
            var turn = Mathf.InverseLerp(RightU, 1f, u);
            shade *= 1f - 0.12f * RocketboxPaint.Smooth(0.22f, 0.05f, Mathf.Min(turn, 1f - turn));
            // 袖口の折り返しから斜めに上がるしわ
            foreach (var w in SleeveCreases) shade *= w.Shade(turn * 2f * Mathf.PI - Mathf.PI, hem - cuff - 0.003f, 0.055f);
            return shade;
        }

        static float CollarShade(float u, float v)
        {
            var at = Mathf.InverseLerp(CollarV0, CollarV1, v);
            // 立ち上がりの内は陰、折り返しの上の面は少し明るい。外の縁の近くに縫い線
            var shade = Mathf.Lerp(0.72f, 1.10f, RocketboxPaint.Smooth(0.12f, 0.32f, at));
            shade *= Line(at - 0.86f, 0.05f, 0.14f);
            var end = Mathf.Min(u - RightU, 1f - u) / (1f - RightU);
            shade *= Line(end - 0.012f, 0.008f, 0.14f);
            return shade;
        }

        const int Buttons = 5;

        /// <summary>0 を中心に、width で消える山</summary>
        static float Bell(float x, float width) { return RocketboxPaint.Smooth(width, 0f, Mathf.Abs(x)); }

        /// <summary>
        /// 布のしわの一本。下の端（向き at）から高さ rise まで、向きを lean だけずらしながら上がる。
        /// 芯は暗く、片側の縁は明るい。上の端へ向けて消える
        /// </summary>
        struct Crease
        {
            public float at, rise, lean, bend, width;

            public float Shade(float th, float h, float r)
            {
                if (h < -0.004f || h > rise) return 1f;
                var q = Mathf.Clamp01(h / rise);
                var d = Wrap(th - at - lean * q - bend * Mathf.Sin(Mathf.PI * q)) * r;
                if (Mathf.Abs(d) > width * 3f) return 1f;
                var strength = RocketboxPaint.Smooth(1f, 0.35f, q);
                var lit = d - Mathf.Sign(lean) * width * 1.4f;
                return Line(d, width, 0.36f * strength) * (1f + 0.16f * strength * RocketboxPaint.Smooth(width, 0f, Mathf.Abs(lit)));
            }
        }

        static Crease[] creases;

        /// <summary>胴のしわ。前と後ろに 6 本ずつ。左右の対称を崩した決まった並び</summary>
        static Crease[] Creases()
        {
            if (creases != null) return creases;
            var o = new List<Crease>();
            for (var back = 0; back < 2; back++)
                for (var k = 0; k < 6; k++)
                {
                    var h0 = Hash(k * 3 + back * 17 + 1, 41);
                    var h1 = Hash(k * 5 + back * 23 + 2, 43);
                    var h2 = Hash(k * 7 + back * 29 + 3, 47);
                    // -62〜62 度に散らし、真ん中（前立て）は空ける
                    var side = k < 3 ? -1f : 1f;
                    var from = side * (16f + 21f * (k < 3 ? 2 - k : k - 3) + 12f * (h0 - 0.5f));
                    o.Add(new Crease
                    {
                        at = Wrap((from + back * 180f) * Mathf.Deg2Rad),
                        rise = Mathf.Lerp(0.08f, 0.17f, h1),
                        // 脇へ開く。逆へ傾けると、となりと組んで山形の模様に見える
                        lean = side * Mathf.Lerp(8f, 30f, h0) * Mathf.Deg2Rad,
                        bend = (h2 - 0.5f) * 10f * Mathf.Deg2Rad,
                        width = Mathf.Lerp(0.0055f, 0.0080f, h1),
                    });
                }
            return creases = o.ToArray();
        }

        static readonly Crease[] SleeveCreases =
        {
            new Crease { at = -1.2f, rise = 0.060f, lean = 0.75f, bend = 0.10f, width = 0.0055f },
            new Crease { at = 1.3f, rise = 0.048f, lean = 0.55f, bend = -0.08f, width = 0.0050f },
        };

        /// <summary>襟の外の縁の点の並び（前の端も含む）。縁の下の胴に陰を描くのに使う</summary>
        static List<Vector3> CollarEdge(Vector3[] at, Vector2[] uv, int[] tris)
        {
            var points = new SortedDictionary<float, Vector3>();
            // 襟の格子の縁を一筆で並べる: 前の端を上から下へ、外の縁を端から端へ、反対の前の端を下から上へ
            for (var t = 0; t < tris.Length / 2; t++)
            {
                var i = tris[t];
                var q = uv[i];
                if (PartAt(Mathf.Min(q.x, 0.999f), q.y) != Part.Collar) continue;
                var u = Mathf.InverseLerp(RightU, 1f, q.x);
                var v = Mathf.InverseLerp(CollarV0, CollarV1, q.y);
                if (v > 0.999f) points[1f + u] = at[i];
                else if (u < 0.001f) points[v] = at[i];
                else if (u > 0.999f) points[3f - v] = at[i];
            }
            return new List<Vector3>(points.Values);
        }

        /// <summary>1024 で描いて 512 へ縮めた絵</summary>
        public static Color[] PaintSmall(RocketboxPerson who, out string note)
        {
            var big = Paint(who, 1024, out note);
            var c32 = new Color32[big.Length];
            for (var i = 0; i < big.Length; i++) c32[i] = big[i];
            var small = RocketboxTextures.Downsample(c32, 1024, 1024, 512, false);
            var o = new Color[small.Length];
            for (var i = 0; i < small.Length; i++) o[i] = small[i];
            note += "（1024 で描いて 512 へ縮めた）";
            return o;
        }

        /// <summary>仕上げの段のマテリアル: 布の絵（ワンピースと同じ面の組の名 Dress）</summary>
        public static Material Textured(Texture tex)
        {
            return BuildRocketboxProtagonist.Lit("Dress", tex, 0.06f, false);
        }

        static float Dash(float along, float period)
        {
            var k = Mathf.Repeat(along / period, 1f);
            return k < 0.55f ? 1f : 0.25f;
        }

        static float Wrap(float a)
        {
            while (a > Mathf.PI) a -= 2f * Mathf.PI;
            while (a < -Mathf.PI) a += 2f * Mathf.PI;
            return a;
        }

        static float Hash(int x, int y)
        {
            unchecked
            {
                var h = x * 374761393 + y * 668265263;
                h = (h ^ (h >> 13)) * 1274126177;
                return ((h ^ (h >> 16)) & 0xffff) / 65535f;
            }
        }

        static float Noise(float x, float y)
        {
            var x0 = Mathf.FloorToInt(x);
            var y0 = Mathf.FloorToInt(y);
            float tx = x - x0, ty = y - y0;
            tx = tx * tx * (3f - 2f * tx);
            ty = ty * ty * (3f - 2f * ty);
            var a = Mathf.Lerp(Hash(x0, y0), Hash(x0 + 1, y0), tx);
            var b = Mathf.Lerp(Hash(x0, y0 + 1), Hash(x0 + 1, y0 + 1), tx);
            return Mathf.Lerp(a, b, ty);
        }
    }
}
