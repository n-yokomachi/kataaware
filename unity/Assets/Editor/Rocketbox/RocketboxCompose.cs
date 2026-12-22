using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// 頭の人の頭・髪・まつ毛・目の玉と、体の人の体（服・手・靴）を一つのメッシュにする（<see cref="RocketboxPerson.Compose"/>）。
    /// Rocketbox の女性は骨の並びと束ねた姿勢が同じなので、頭の人の頂点の骨の重みを、骨の名前で体の人の骨の番号へ付け替えるだけで載る。
    ///
    /// 頭の面（頭の人の面の組 1）は顔・頭皮・首・胸の上までを含み、服の襟ぐりと胸の形は人によって違う。そこで束ねた姿勢で次を直す。
    /// 直すのは首元から下（目の高さから 11 cm 下で 0、17 cm 下で全部）と、服の襟ぐりの縁から 5 cm 以内（2 cm 以内で全部）。
    /// - 体の人が肌を見せていた所（一番近い体の人の肌の点が、肌の面の縁でなく中にある）では、頭の人の肌を体の人の肌の面へ寄せる。
    ///   襟ぐりの縁が肌から浮いたり（隙間から服の内側が見える）、肌に埋もれたりしないようにする
    /// - 体の人では服の下になる所（一番近い体の人の肌の点が面の縁にある）では、頭の人の肌を服の面の 3 mm 内側へ置く
    /// - 髪（透けの面の房と、頭の面で髪と見なした所）が服の面の 4 mm 外に出ていなければ、服の面の外へ押し出す
    /// - 頭の人の肌が届かない胸元（体の人の襟ぐりの方が深い所）は、体の人の肌の三角で埋める。
    ///   その三角は 0.7 mm 内側へ下げ（頭の人の肌と重なる所で頭の人の肌が勝つように）、UV は一番近い頭の人の頂点のものを使う
    /// 骨の重みは変えない。首元の肌も長い髪も背骨（Spine1・Spine2）に付いているので、立ちと歩きでも服との間は大きく変わらない
    /// </summary>
    public static class RocketboxCompose
    {
        /// <summary>頭の人の首元の肌を、体の人の肌へ寄せ始める所と寄せ切る所（目の高さから下へ m）</summary>
        const float SnapFrom = 0.11f, SnapTo = 0.17f;
        /// <summary>体の人の肌の面を探す範囲（m）</summary>
        const float SkinReach = 0.04f;
        const float SkinUnder = 0.003f, HairOver = 0.004f;

        [MenuItem("HalfAware/Rocketbox/Build the composite meshes")]
        public static void Menu()
        {
            foreach (var who in RocketboxPerson.All) if (who.IsComposite) Debug.Log(BuildMesh(who));
        }

        /// <summary>組み合わせたメッシュを作って who.CompositeMesh に書く。直した量を返す</summary>
        public static string BuildMesh(RocketboxPerson who)
        {
            if (!who.IsComposite) throw new ArgumentException("頭と体が同じ人: " + who);
            if (who.IsHairSwap) return RocketboxHairSwap.BuildMesh(who);
            var bodySmr = Smr(who.BodyFrom.Model);
            var headSmr = Smr(who.HeadFrom.Model);
            var bm = bodySmr.sharedMesh;
            var hm = headSmr.sharedMesh;
            var bodySub = Slot(bodySmr, who.BodyFrom.BodySlot);
            var bodySkinSub = Slot(bodySmr, who.BodyFrom.HeadSlot);
            var headSub = Slot(headSmr, who.HeadFrom.HeadSlot);
            var hairSub = Slot(headSmr, who.HeadFrom.HairSlot);

            // 骨の番号を名前で付け替える
            var index = new Dictionary<string, int>();
            for (var i = 0; i < bodySmr.bones.Length; i++) index[bodySmr.bones[i].name] = i;
            var remap = new int[headSmr.bones.Length];
            for (var i = 0; i < remap.Length; i++)
            {
                int j;
                if (!index.TryGetValue(headSmr.bones[i].name, out j)) throw new InvalidOperationException("体の人に無い骨: " + headSmr.bones[i].name);
                remap[i] = j;
            }

            var bodyToWorld = bodySmr.transform.localToWorldMatrix;
            var headToWorld = headSmr.transform.localToWorldMatrix;
            var worldToBody = bodySmr.transform.worldToLocalMatrix;
            var bv = bm.vertices;
            var hv = hm.vertices;
            var bw = World(bv, bodyToWorld);
            // 華奢にする（体の人の頂点を骨の軸へ寄せる。長さは変えない）
            string slimNote = null;
            if (who.Slim)
            {
                bw = Slim(who, bodySmr, bw, bm.boneWeights, out slimNote);
                for (var i = 0; i < bv.Length; i++) bv[i] = worldToBody.MultiplyPoint3x4(bw[i]);
            }
            var hw = World(hv, headToWorld);
            // 首も細くするときは、頭の人の頂点にも同じ手を掛ける（首の骨に付いた頂点だけが動く。体の人の首元と揃う）
            if (who.Slim && who.SlimNeck < 1f)
            {
                string headSlim;
                hw = Slim(who, headSmr, hw, hm.boneWeights, out headSlim, true);
            }

            var bodyClothes = new Surface(bw, bm.GetTriangles(bodySub));
            var bodySkin = new Surface(bw, bm.GetTriangles(bodySkinSub));
            // 体の人の肌の面の縁（服との継ぎ目と、面の他の縁）と、服の襟ぐりの縁（肌に接していた服の頂点）
            var skinEdges = new List<Vector3[]>();
            foreach (var e in BoundaryEdges(bm.GetTriangles(bodySkinSub))) skinEdges.Add(new[] { bw[e[0]], bw[e[1]] });
            var neckline = new List<Vector3>();
            foreach (var i in Boundary(bm.GetTriangles(bodySub)))
            {
                Vector3 q0, n0;
                if (bodySkin.Closest(bw[i], 0.01f, out q0, out n0) <= 0.003f) neckline.Add(bw[i]);
            }

            // 頭の人の髪と見なす頂点（頭の面の髪の所と、透けの面のまつ毛以外）
            var maps = BuildRocketboxProtagonist.Maps.Get(who.HeadFrom, 512);
            int n;
            var headTex = BuildRocketboxProtagonist.ToColors(RocketboxTextures.ReadPng(who.HeadFrom.HeadSrc, out n, out n));
            var paint = RocketboxPaint.Head(headTex, maps.Head, maps.Anchors, who.HeadFrom.Look(), false, who.IrisUv, who.IrisRadius);
            var huv = hm.uv;
            var a = maps.Anchors;
            var eyeY = (a.eyeL.y + a.eyeR.y) * 0.5f;

            var moved = (Vector3[])hw.Clone();
            var headVerts = Used(hm.GetTriangles(headSub));
            var hairVerts = Used(hm.GetTriangles(hairSub));
            int snapped = 0, pushedIn = 0, pushedOut = 0, hairInside = 0;
            float maxSnap = 0f, maxIn = 0f, maxOut = 0f, worstHair = 0f;

            foreach (var i in headVerts)
            {
                var p = hw[i];
                var hair = HairAt(paint, huv[i]) > 0.5f;
                if (hair)
                {
                    PushOut(ref moved[i], bodyClothes, ref pushedOut, ref maxOut, ref hairInside, ref worstHair);
                    continue;
                }
                if (p.y > eyeY - 0.08f) continue;
                // 一から作るワンピースの人: 首の付け根は服の襟ぐりが覆うので、体の人の肌へ寄せない（体の人の頭の面の髪の殻へ寄せると、首の両脇に塊が出た）
                if (who.MadeDress) continue;
                var wh = RocketboxPaint.Smooth(eyeY - SnapFrom, eyeY - SnapTo, p.y);
                var near = float.MaxValue;
                foreach (var e in neckline) near = Mathf.Min(near, Vector3.Distance(e, p));
                var w = Mathf.Max(wh, RocketboxPaint.Smooth(0.05f, 0.02f, near));
                if (w <= 0f) continue;
                Vector3 q, nrm;
                var d = bodySkin.Closest(p, SkinReach, out q, out nrm);
                if (!float.IsInfinity(d) && EdgeDistance(q, skinEdges) > 0.0003f)
                {
                    // 体の人が肌を見せていた所: 体の人の肌の面へ
                    moved[i] = Vector3.Lerp(p, q, w);
                    snapped++;
                    maxSnap = Mathf.Max(maxSnap, d * w);
                    continue;
                }
                // 体の人では服の下になる所: 服の面の 3 mm 内側へ
                var s = bodyClothes.Signed(p, 0.08f, out q, out nrm);
                if (float.IsNaN(s)) continue;
                moved[i] = Vector3.Lerp(p, p - nrm * (s + SkinUnder), w);
                pushedIn++;
                maxIn = Mathf.Max(maxIn, Mathf.Abs(s + SkinUnder) * w);
            }
            foreach (var i in hairVerts)
            {
                var p = hw[i];
                if (Vector3.Distance(p, a.eyeL) < 0.035f || Vector3.Distance(p, a.eyeR) < 0.035f) continue;
                PushOut(ref moved[i], bodyClothes, ref pushedOut, ref maxOut, ref hairInside, ref worstHair);
            }

            // メッシュを組む
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var bNorm = bm.normals;
            var hNorm = hm.normals;
            var bUv = bm.uv;
            var bWeights = bm.boneWeights;
            var hWeights = hm.boneWeights;
            var bodyAll = bm.GetTriangles(bodySub);
            int[] legsOut = null, dressOut = null;
            string legsNote = null, dressNote = null;
            if (who.LegsFrom != null)
            {
                bodyAll = Above(bodyAll, bw, who.LegsCut);
                legsOut = Legs(who, bodySmr, bw, bodyAll, verts, norms, uvs, weights, out legsNote);
            }
            if (who.MadeDress)
            {
                // 一から作るワンピース: 体の人の体の面と頭の面（首から下）を型にする。体の人の面は、袖口より先の腕と手だけを残す
                var templ = new List<int>(bm.GetTriangles(bodySub));
                templ.AddRange(bm.GetTriangles(bodySkinSub));
                var bnw = new Vector3[bNorm.Length];
                for (var i = 0; i < bnw.Length; i++) bnw[i] = bodyToWorld.MultiplyVector(bNorm[i]).normalized;
                // 片割れはブラウスと長いスカート（RocketboxGardenWear）。形の作り方はワンピースと同じ。場面 6 の女性はワンピースにシャツを羽織る
                dressOut = who.GardenWear
                    ? RocketboxGardenWear.Build(bodySmr, templ.ToArray(), bw, bnw, bWeights, verts, norms, uvs, weights, out dressNote)
                    : RocketboxDress.Build(bodySmr, templ.ToArray(), bw, bnw, bWeights, verts, norms, uvs, weights, out dressNote, who.OverShirt);
                bodyAll = who.GardenWear
                    ? RocketboxGardenWear.KeepArms(RocketboxDress.Frame.Of(bodySmr), bodyAll, bw)
                    : who.OverShirt
                    ? RocketboxOverShirt.KeepArms(RocketboxDress.Frame.Of(bodySmr), bodyAll, bw)
                    : RocketboxDress.KeepArms(RocketboxDress.Frame.Of(bodySmr), bodyAll, bw);
            }
            var bodyTris = Pack(bodyAll, i => bv[i], i => bNorm[i], i => bUv[i], i => bWeights[i], verts, norms, uvs, weights);
            Func<int, BoneWeight> hwOf = i =>
            {
                var w = hWeights[i];
                w.boneIndex0 = remap[w.boneIndex0];
                w.boneIndex1 = remap[w.boneIndex1];
                w.boneIndex2 = remap[w.boneIndex2];
                w.boneIndex3 = remap[w.boneIndex3];
                return w;
            };
            // 頭の人の頂点は、直した世界の位置を体の人のメッシュの中へ戻す（二つの SkinnedMeshRenderer は同じ置き方）
            var headLocal = new Vector3[hv.Length];
            for (var i = 0; i < hv.Length; i++) headLocal[i] = worldToBody.MultiplyPoint3x4(moved[i]);
            // 胸元を体の人の頭の面で作るとき（RocketboxPerson.ChestFromBody）は、頭の人の頭の面のうち首の付け根より下を除く
            var chestCut = a.head.y - RocketboxHairSwap.ChestCut;
            var headAllTris = hm.GetTriangles(headSub);
            if (who.ChestFromBody)
            {
                var keepTris = new List<int>();
                for (var t = 0; t < headAllTris.Length; t += 3)
                {
                    if ((moved[headAllTris[t]].y + moved[headAllTris[t + 1]].y + moved[headAllTris[t + 2]].y) / 3f < chestCut) continue;
                    keepTris.Add(headAllTris[t]);
                    keepTris.Add(headAllTris[t + 1]);
                    keepTris.Add(headAllTris[t + 2]);
                }
                headAllTris = keepTris.ToArray();
            }
            // 一から作るワンピースの人: 頭の人の面のうち、襟ぐりより 5 mm 下（服の下）と、首より外の肩の面を除く
            // （14 の頭の面は肩の上まで続き、18 の肩より高いので、首の両脇に肌の塊が服の外へ出た）
            if (who.MadeDress)
            {
                var df = RocketboxDress.Frame.Of(bodySmr);
                Func<Vector3, bool> under = at => who.GardenWear ? RocketboxGardenWear.UnderDress(df, at) : RocketboxDress.UnderDress(df, at);
                var keepTris = new List<int>();
                for (var t = 0; t < headAllTris.Length; t += 3)
                {
                    Vector3 h0 = moved[headAllTris[t]], h1 = moved[headAllTris[t + 1]], h2 = moved[headAllTris[t + 2]];
                    // 胸元（首の太さの内の前側）は、三つの頂点がどれも服の下のポリゴンだけを除く。重心だけで決めると、
                    // 襟ぐりをまたぐポリゴンが抜けて、肌の下の縁が鋸の歯になり、隙間から服の背中の裏が見えた
                    var c = (h0 + h1 + h2) / 3f;
                    var front = c.z > df.neckZ + 0.03f && Mathf.Abs(c.x) < 0.075f;
                    if (front ? under(h0) && under(h1) && under(h2) : under(c)) continue;
                    keepTris.Add(headAllTris[t]);
                    keepTris.Add(headAllTris[t + 1]);
                    keepTris.Add(headAllTris[t + 2]);
                }
                headAllTris = keepTris.ToArray();
            }
            var headTris = Pack(headAllTris, i => headLocal[i], i => worldToBody.MultiplyVector(headToWorld.MultiplyVector(hNorm[i])).normalized, i => huv[i], hwOf, verts, norms, uvs, weights);

            // 胸元（ChestFromBody）: 体の人の頭の面のうち、首の付け根から 1.5 cm 上より下の三角を体の人の UV のまま使う。重なる帯は 1 mm 内側へ
            int[] chestTris = null;
            if (who.ChestFromBody)
            {
                var bodyHead = bm.GetTriangles(bodySkinSub);
                var list = new List<int>();
                for (var t = 0; t < bodyHead.Length; t += 3)
                {
                    var cp = (bw[bodyHead[t]] + bw[bodyHead[t + 1]] + bw[bodyHead[t + 2]]) / 3f;
                    if (cp.y > chestCut + RocketboxHairSwap.ChestOverlap) continue;
                    var cu = (bUv[bodyHead[t]] + bUv[bodyHead[t + 1]] + bUv[bodyHead[t + 2]]) / 3f;
                    if (who.BodyFrom.DropFromHead != null && who.BodyFrom.DropFromHead(cu, cp)) continue;
                    list.Add(bodyHead[t]);
                    list.Add(bodyHead[t + 1]);
                    list.Add(bodyHead[t + 2]);
                }
                // 体の面の縁に載る頂点は下げない（下げると肩の上の体の面との間に割れができ、背景が点と線で覗いた）
                var bodyEdge = new HashSet<long>();
                foreach (var e in BoundaryEdges(bm.GetTriangles(bodySub))) { bodyEdge.Add(PosKey(bw[e[0]])); bodyEdge.Add(PosKey(bw[e[1]])); }
                chestTris = Pack(list.ToArray(), i => worldToBody.MultiplyPoint3x4(bw[i] - bNormWorld(bodyToWorld, bNorm[i]) * (bw[i].y > chestCut - 0.005f && !bodyEdge.Contains(PosKey(bw[i])) ? 0.001f : 0f)),
                    i => bNorm[i], i => bUv[i], i => bWeights[i], verts, norms, uvs, weights);
            }

            // 胸元の埋め: 体の人の肌の三角のうち、頭の人の肌から離れている前側の所
            var headSurface = new Surface(moved, hm.GetTriangles(headSub));
            var skinTris = bm.GetTriangles(bodySkinSub);
            var neckZ = maps.Anchors.head.z;
            var patch = new List<int>();
            for (var t = 0; t < skinTris.Length; t += 3)
            {
                Vector3 v0 = bw[skinTris[t]], v1 = bw[skinTris[t + 1]], v2 = bw[skinTris[t + 2]];
                var c = (v0 + v1 + v2) / 3f;
                if (who.ChestFromBody || who.MadeDress || c.y > eyeY - 0.12f || c.z < neckZ + 0.03f) continue;
                // 三角の頂点・辺の中点・重心のどこかが頭の人の肌から 1.2 mm より離れていれば、覆われていない所がある
                var open = false;
                foreach (var pt in new[] { v0, v1, v2, (v0 + v1) * 0.5f, (v1 + v2) * 0.5f, (v2 + v0) * 0.5f, c })
                {
                    Vector3 q1, n1;
                    if (headSurface.Closest(pt, 0.02f, out q1, out n1) > 0.0012f) { open = true; break; }
                }
                if (!open) continue;
                patch.Add(skinTris[t]);
                patch.Add(skinTris[t + 1]);
                patch.Add(skinTris[t + 2]);
            }
            var headIdx = new List<int>(headVerts);
            Func<int, Vector2> patchUv = i =>
            {
                var best = float.MaxValue;
                var uv = Vector2.zero;
                foreach (var h in headIdx)
                {
                    var d = (moved[h] - bw[i]).sqrMagnitude;
                    if (d < best && HairAt(paint, huv[h]) <= 0.5f) { best = d; uv = huv[h]; }
                }
                return uv;
            };
            var patchTris = Pack(patch.ToArray(), i => worldToBody.MultiplyPoint3x4(bw[i] - bNormWorld(bodyToWorld, bNorm[i]) * 0.0007f), i => bNorm[i], patchUv, i => bWeights[i], verts, norms, uvs, weights);
            var headAll = new int[headTris.Length + patchTris.Length];
            headTris.CopyTo(headAll, 0);
            patchTris.CopyTo(headAll, headTris.Length);
            headTris = headAll;
            var hairTris = Pack(hm.GetTriangles(hairSub), i => headLocal[i], i => worldToBody.MultiplyVector(headToWorld.MultiplyVector(hNorm[i])).normalized, i => huv[i], hwOf, verts, norms, uvs, weights);

            var mesh = new Mesh { name = who.Name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.boneWeights = weights.ToArray();
            // 華奢で頂点を動かした所へ、骨も同じだけ動かす（束ねた姿勢を骨の動いた先で取り直す）
            var slimBones = who.Slim ? SlimBones(who, bodySmr) : new Dictionary<string, Vector3>();
            mesh.bindposes = ShiftBind(bm.bindposes, bodySmr, slimBones);
            mesh.subMeshCount = 3 + (chestTris != null ? 1 : 0) + (legsOut != null ? 1 : 0) + (dressOut != null ? 1 : 0);
            mesh.SetTriangles(bodyTris, 0);
            mesh.SetTriangles(headTris, 1);
            mesh.SetTriangles(hairTris, 2);
            var nextSub = 3;
            if (chestTris != null) mesh.SetTriangles(chestTris, nextSub++);
            if (legsOut != null) mesh.SetTriangles(legsOut, nextSub++);
            if (dressOut != null) mesh.SetTriangles(dressOut, nextSub++);
            mesh.RecalculateBounds();
            Save(mesh, who.CompositeMesh);
            var avatarNote = who.Slim ? BuildAvatar(who, slimBones) : null;

            var finalWorld = World(verts.ToArray(), bodyToWorld);
            var seam = SeamGap(bw, bm.GetTriangles(bodySub), bodySkin, new Surface(finalWorld, headTris));
            return string.Format(CultureInfo.InvariantCulture,
                "{0}: 頂点 {1}・三角 {2}（体 {3}・頭 {4}・髪 {5}）\n" +
                "首元の肌を体の人の肌へ寄せた頂点 {6}（最大 {7:0.0} mm）、服の 3 mm 内側へ置いた頂点 {8}（最大 {9:0.0} mm 動かした）\n" +
                "髪が服の面の {13:0} mm 内に入っていた頂点 {10}（一番深い所 {11:0.0} mm）→ 押し出した頂点 {12}（最大 {14:0.0} mm）\n" +
                "胸元を体の人の肌の三角で埋めた数 {17}\n{15}\n書いた所: {16}",
                who, verts.Count, (bodyTris.Length + headTris.Length + hairTris.Length) / 3, bodyTris.Length / 3, headTris.Length / 3, hairTris.Length / 3,
                snapped, maxSnap * 1000f, pushedIn, maxIn * 1000f, hairInside, worstHair * 1000f, pushedOut, HairOver * 1000f, maxOut * 1000f,
                seam, who.CompositeMesh, patch.Count / 3) + (legsNote != null ? "\n" + legsNote : "") + (dressNote != null ? "\n" + dressNote : "")
                + (slimNote != null ? "\n" + slimNote : "") + (avatarNote != null ? "\n" + avatarNote : "");
        }

        /// <summary>
        /// 華奢で頂点を動かした所に合わせて、骨も同じだけ動かす量（束ねた姿勢の世界のずれ。骨の名前ごと）。
        /// 手と指の頂点は手の骨のまわりに HandScale 倍へ縮め、鎖骨と腕と手は ShoulderIn だけ体の側へ寄せている（<see cref="Slim"/>）。
        /// 骨を動かさないと、指の関節が肌の折れ目から 1 cm 余りずれ（手のひらの向きにも 1 cm 余り）、指や肘を曲げると
        /// 肌が関節の外で折れて、尖ったり潰れたりする。骨の軸へ寄せるだけの手入れ（腕・脚・首の細め）は、骨の上の点を動かさない。
        /// 胴の細め（前後の真ん中へ寄せる）は背骨を 1〜2 mm 動かすだけなので、骨は動かさない
        /// </summary>
        public static Dictionary<string, Vector3> SlimBones(RocketboxPerson who, SkinnedMeshRenderer smr)
        {
            var moves = new Dictionary<string, Vector3>();
            var byName = new Dictionary<string, Transform>();
            foreach (var t in smr.transform.root.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
            foreach (var t in byName.Values)
            {
                var n = t.name;
                var sideSign = n.Contains(" L ") ? -1f : n.Contains(" R ") ? 1f : 0f;
                if (sideSign == 0f) continue;
                var side = sideSign < 0f ? "L" : "R";
                var p = t.position;
                var q = p;
                if (n.EndsWith(" Hand") || n.Contains(" Finger"))
                {
                    Transform hand;
                    if (byName.TryGetValue("Bip01 " + side + " Hand", out hand)) q = hand.position + (p - hand.position) * who.HandScale;
                }
                else if (who.SlimLegs && (n.EndsWith(" Foot") || n.Contains(" Toe")))
                {
                    Transform foot;
                    if (byName.TryGetValue("Bip01 " + side + " Foot", out foot)) q = new Vector3(foot.position.x + (p.x - foot.position.x) * who.SlimWrist, p.y, p.z);
                }
                if (n.Contains("Clavicle") || n.Contains("Arm") || n.EndsWith(" Forearm") || n.EndsWith(" Hand") || n.Contains(" Finger"))
                    q.x -= sideSign * who.ShoulderIn * (n.Contains("Clavicle") ? 0.6f : 1f);
                if ((q - p).sqrMagnitude > 1e-12f) moves[n] = q - p;
            }
            return moves;
        }

        /// <summary>骨を束ねた姿勢の世界で moves だけ動かしたときの、束ねた姿勢（mesh の中から骨の中への行列）</summary>
        static Matrix4x4[] ShiftBind(Matrix4x4[] bind, SkinnedMeshRenderer smr, Dictionary<string, Vector3> moves)
        {
            var o = (Matrix4x4[])bind.Clone();
            var l2w = smr.transform.localToWorldMatrix;
            var w2l = smr.transform.worldToLocalMatrix;
            var bones = smr.bones;
            for (var i = 0; i < bones.Length && i < o.Length; i++)
            {
                Vector3 d;
                if (bones[i] != null && moves.TryGetValue(bones[i].name, out d))
                    o[i] = bind[i] * w2l * Matrix4x4.Translate(-d) * l2w;
            }
            return o;
        }

        /// <summary>
        /// 骨を moves だけ動かした Humanoid の骨組みを作って who.SlimAvatar に書く。
        /// Humanoid の動きは骨の位置を骨組みの値へ戻すので、動かした骨の位置は骨組みの側に持たせる
        /// （組み立てで骨を動かすだけだと、立ちの動きを当てた途端に元の位置へ戻る）
        /// </summary>
        public static string BuildAvatar(RocketboxPerson who, Dictionary<string, Vector3> moves)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(who.Model);
            var baseAnimator = src != null ? src.GetComponent<Animator>() : null;
            if (baseAnimator == null || baseAnimator.avatar == null) return "骨組みを作れない（模型に Humanoid の骨組みが無い）: " + who.Model;
            // 動かす量を、親から見た位置のずれへ直す（束ねた姿勢の世界のずれを、親の向きで読む）。
            // 骨組みの基の姿勢（取り込みで決めた T の字）は束ねた姿勢と腕の向きが違うので、世界のずれのままでは足せない
            var byName = new Dictionary<string, Transform>();
            foreach (var t in src.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
            var local = new Dictionary<string, Vector3>();
            foreach (var kv in moves)
            {
                Transform t;
                if (!byName.TryGetValue(kv.Key, out t) || t.parent == null) continue;
                Vector3 parentMove;
                if (!moves.TryGetValue(t.parent.name, out parentMove)) parentMove = Vector3.zero;
                local[kv.Key] = t.parent.InverseTransformVector(kv.Value - parentMove);
            }
            var hd = baseAnimator.avatar.humanDescription;
            var sk = hd.skeleton;
            // 指の骨の基の向きから、束ねた姿勢（メッシュを作った姿勢）に対するひねり（骨の長さの軸まわり）を除く。
            // 取り込みの骨組みでは指の基の向きが束ねた姿勢からひねれていて（中指 16°、薬指 17°、小指 34°、親指 92°）、
            // 筋肉の値 0 の指がひねれた形になり、指の付け根の肌がねじれて伸びた。曲げと開きは元の骨組みのまま残す
            var bindLocal = BindLocalRotations(src.GetComponentInChildren<SkinnedMeshRenderer>());
            var names = new Dictionary<string, Transform>();
            foreach (var t in src.GetComponentsInChildren<Transform>(true)) names[t.name] = t;
            var turned = 0;
            for (var k = 0; k < sk.Length; k++)
            {
                Vector3 d;
                if (local.TryGetValue(sk[k].name, out d)) sk[k].position += d;
                Quaternion q;
                Transform bone;
                if (!sk[k].name.Contains(" Finger") || !bindLocal.TryGetValue(sk[k].name, out q) || !names.TryGetValue(sk[k].name, out bone)) continue;
                // 骨の長さの軸（骨の枠で見た向き）。子が無い末節は、親から自分への向きと同じ軸
                var along = bone.childCount > 0 ? bone.GetChild(0).localPosition.normalized : bone.localPosition.normalized;
                var rel = Quaternion.Inverse(q) * sk[k].rotation;
                var p = Vector3.Project(new Vector3(rel.x, rel.y, rel.z), along);
                var twist = new Quaternion(p.x, p.y, p.z, rel.w);
                var m = Mathf.Sqrt(twist.x * twist.x + twist.y * twist.y + twist.z * twist.z + twist.w * twist.w);
                if (m < 1e-9f) continue;
                twist = new Quaternion(twist.x / m, twist.y / m, twist.z / m, twist.w / m);
                sk[k].rotation = q * (rel * Quaternion.Inverse(twist));
                turned++;
            }
            hd.skeleton = sk;
            var go = (GameObject)Object.Instantiate(src);
            try
            {
                // 写しの骨を、骨組みの基の姿勢（動かした位置）に揃えてから組む
                var inst = new Dictionary<string, Transform>();
                foreach (var t in go.GetComponentsInChildren<Transform>(true)) inst[t.name] = t;
                foreach (var bone in sk)
                {
                    Transform t;
                    if (!inst.TryGetValue(bone.name, out t) || t == go.transform) continue;
                    t.localPosition = bone.position;
                    t.localRotation = bone.rotation;
                    t.localScale = bone.scale;
                }
                var avatar = AvatarBuilder.BuildHumanAvatar(go, hd);
                if (avatar == null || !avatar.isValid || !avatar.isHuman) return "骨組みを作れない（AvatarBuilder が失敗した）: " + who.Name;
                avatar.name = System.IO.Path.GetFileNameWithoutExtension(who.SlimAvatar);
                var old = AssetDatabase.LoadAssetAtPath<Avatar>(who.SlimAvatar);
                if (old != null)
                {
                    // 同じ GUID のまま中身を差し替える。場面の Animator が指したままになる
                    EditorUtility.CopySerialized(avatar, old);
                    Object.DestroyImmediate(avatar);
                    EditorUtility.SetDirty(old);
                }
                else AssetDatabase.CreateAsset(avatar, who.SlimAvatar);
                AssetDatabase.SaveAssets();
                return string.Format(CultureInfo.InvariantCulture, "骨組み: 華奢に合わせて {0} 本の骨を動かし、指の骨 {2} 本の基の向きからひねりを除いた Humanoid の骨組みを書いた: {1}", local.Count, who.SlimAvatar, turned);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>骨ごとの、束ねた姿勢での親から見た向き（bindposes から読む）</summary>
        static Dictionary<string, Quaternion> BindLocalRotations(SkinnedMeshRenderer smr)
        {
            var map = new Dictionary<string, Quaternion>();
            if (smr == null) return map;
            var bones = smr.bones;
            var bind = smr.sharedMesh.bindposes;
            var world = new Dictionary<Transform, Quaternion>();
            var l2w = smr.transform.localToWorldMatrix;
            for (var i = 0; i < bones.Length && i < bind.Length; i++)
                if (bones[i] != null) world[bones[i]] = (l2w * bind[i].inverse).rotation;
            foreach (var kv in world)
            {
                Quaternion parent;
                if (kv.Key.parent == null || !world.TryGetValue(kv.Key.parent, out parent)) continue;
                map[kv.Key.name] = Quaternion.Inverse(parent) * kv.Value;
            }
            return map;
        }

        static int Depth(Transform t)
        {
            var d = 0;
            while (t.parent != null) { t = t.parent; d++; }
            return d;
        }

        /// <summary>位置の 0.2 mm ごとの鍵（UV の継ぎ目で分かれた同じ位置の頂点を一つに見る）</summary>
        static long PosKey(Vector3 p)
        {
            return ((long)Mathf.RoundToInt(p.x * 5000f) + 100000) * 10000000000L + ((long)Mathf.RoundToInt(p.y * 5000f) + 100000) * 100000L + (Mathf.RoundToInt(p.z * 5000f) + 50000);
        }

        /// <summary>
        /// 華奢にする（<see cref="RocketboxPerson.Slim"/>）。頂点を、付いている骨ごとの変形の重み付きの和へ動かす（束ねた姿勢の世界の位置）:
        /// - 腕（上腕・前腕）と脚（腿・脛）: 骨の軸（骨から子の骨への線）へ SlimLimb の割合で寄せる。前腕と脛は先ほど細く（手首と足首は SlimWrist 倍をさらに掛ける）。
        ///   <see cref="RocketboxPerson.SlimLegs"/> が偽なら脚と足には掛けず、胴の華奢も腰から腿の付け根へ向けて 1 倍へ戻す
        /// - 手と指: 手の骨のまわりに HandScale 倍
        /// - 足: 足首の骨のまわりに横だけ SlimWrist 倍
        /// - 胴（腰・背骨）: 左右を SlimTorso 倍、前後はその半分だけ細く（胴の前後の真ん中のまわり。胸が平たくならないように）
        /// - 鎖骨と腕と手: ShoulderIn だけ体の側へ（肩幅を狭める）
        /// - 首: 首の骨の軸へ、付け根で SlimNeck、頭の付け根で 1 倍（顔との継ぎ目は動かさない）。neckOnly なら首だけ（頭の人の頂点に掛ける）
        /// 頭は動かさない
        /// </summary>
        public static Vector3[] Slim(RocketboxPerson who, SkinnedMeshRenderer smr, Vector3[] w, BoneWeight[] bwts, out string note, bool neckOnly = false)
        {
            var bones = smr.bones;
            var byName = new Dictionary<string, Transform>();
            foreach (var t in smr.transform.root.GetComponentsInChildren<Transform>(true)) byName[t.name] = t;
            Func<string, Vector3> at = n => { Transform t; return byName.TryGetValue(n, out t) ? t.position : Vector3.zero; };
            // 胴の前後の真ん中（高さ 1 cm ごと）
            var torso = new HashSet<string> { "Bip01 Pelvis", "Bip01 Spine", "Bip01 Spine1", "Bip01 Spine2" };
            var zMin = new Dictionary<int, float>();
            var zMax = new Dictionary<int, float>();
            for (var i = 0; i < w.Length; i++)
            {
                if (!torso.Contains(bones[bwts[i].boneIndex0].name) || bwts[i].weight0 < 0.6f) continue;
                if (Mathf.Abs(w[i].x) > 0.12f) continue;
                var k = Mathf.RoundToInt(w[i].y * 100f);
                float a;
                zMin[k] = zMin.TryGetValue(k, out a) ? Mathf.Min(a, w[i].z) : w[i].z;
                zMax[k] = zMax.TryGetValue(k, out a) ? Mathf.Max(a, w[i].z) : w[i].z;
            }
            Func<float, float> zc = y =>
            {
                var k = Mathf.RoundToInt(y * 100f);
                for (var d = 0; d < 20; d++)
                    foreach (var kk in new[] { k - d, k + d })
                        if (zMin.ContainsKey(kk)) return (zMin[kk] + zMax[kk]) * 0.5f;
                return 0f;
            };
            // 下半身に掛けないときの、胴の華奢を 1 倍へ戻す高さ（腿の付け根から腰まで）
            var hipY = at("Bip01 Pelvis").y;
            var waistY = at("Bip01 Spine").y;
            var o = new Vector3[w.Length];
            int moved = 0;
            float maxMove = 0f;
            for (var i = 0; i < w.Length; i++)
            {
                var p = w[i];
                var sum = Vector3.zero;
                var ws = 0f;
                var bw = bwts[i];
                var ids = new[] { bw.boneIndex0, bw.boneIndex1, bw.boneIndex2, bw.boneIndex3 };
                var wts = new[] { bw.weight0, bw.weight1, bw.weight2, bw.weight3 };
                for (var e = 0; e < 4; e++)
                {
                    if (wts[e] <= 0f) continue;
                    var n = bones[ids[e]].name;
                    var q = p;
                    var sideSign = n.Contains(" L ") ? -1f : n.Contains(" R ") ? 1f : 0f;
                    Func<string, string, float, float, Vector3> limb = (from, to, s0, s1) =>
                    {
                        var a0 = at(from);
                        var a1 = at(to);
                        var ax = a1 - a0;
                        var len2 = Mathf.Max(1e-6f, ax.sqrMagnitude);
                        var t = Mathf.Clamp01(Vector3.Dot(p - a0, ax) / len2);
                        var c = a0 + ax * t;
                        var sc = Mathf.Lerp(s0, s1, t);
                        return c + (p - c) * sc;
                    };
                    var side = sideSign < 0f ? "L" : "R";
                    if (n == "Bip01 Neck") q = limb(n, "Bip01 Head", who.SlimNeck, 1f);
                    else if (neckOnly) q = p;
                    else if (!who.SlimLegs && (n.EndsWith(" Thigh") || n.EndsWith(" Calf") || n.EndsWith(" Foot") || n.Contains(" Toe"))) q = p;
                    else if (n.EndsWith(" Thigh")) q = limb(n, "Bip01 " + side + " Calf", who.SlimLimb, who.SlimLimb);
                    else if (n.EndsWith(" Calf")) q = limb(n, "Bip01 " + side + " Foot", who.SlimLimb, who.SlimLimb * who.SlimWrist);
                    else if (n.EndsWith(" Foot") || n.Contains(" Toe"))
                    {
                        var f0 = at("Bip01 " + side + " Foot");
                        q = new Vector3(f0.x + (p.x - f0.x) * who.SlimWrist, p.y, p.z);
                    }
                    else if (n.EndsWith(" UpperArm")) q = limb(n, "Bip01 " + side + " Forearm", who.SlimLimb, who.SlimLimb);
                    else if (n.EndsWith(" Forearm")) q = limb(n, "Bip01 " + side + " Hand", who.SlimLimb, who.SlimLimb * who.SlimWrist);
                    else if (n.EndsWith(" Hand") || n.Contains(" Finger"))
                    {
                        var h0 = at("Bip01 " + side + " Hand");
                        q = h0 + (p - h0) * who.HandScale;
                    }
                    else if (torso.Contains(n))
                    {
                        var z0 = zc(p.y);
                        var st = who.SlimLegs ? who.SlimTorso
                            : Mathf.Lerp(1f, who.SlimTorso, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(hipY, waistY, p.y)));
                        q = new Vector3(p.x * st, p.y, z0 + (p.z - z0) * Mathf.Lerp(1f, st, 0.5f));
                    }
                    // 肩幅: 鎖骨・腕・手を体の側へ（前腕の骨の名前は Forearm で、Arm を含まない。前は前腕だけ寄せ忘れて、肘と手首で腕が横にずれていた）
                    if (!neckOnly && sideSign != 0f && (n.Contains("Clavicle") || n.Contains("Arm") || n.EndsWith(" Forearm") || n.EndsWith(" Hand") || n.Contains(" Finger")))
                        q.x -= sideSign * who.ShoulderIn * (n.Contains("Clavicle") ? 0.6f : 1f);
                    sum += q * wts[e];
                    ws += wts[e];
                }
                o[i] = ws > 0f ? sum / ws : p;
                var dm = (o[i] - p).magnitude;
                if (dm > 1e-5f) { moved++; maxMove = Mathf.Max(maxMove, dm); }
            }
            note = string.Format(CultureInfo.InvariantCulture, "華奢: 腕と脚 {0:0.00} 倍、手首と足首 さらに {1:0.00} 倍、胴 左右 {2:0.00} 倍・前後 {3:0.00} 倍、手 {4:0.00} 倍、肩幅 {5:0.0} cm 狭める、首の付け根 {8:0.00} 倍{9}（動かした頂点 {6}、最大 {7:0.0} mm）",
                who.SlimLimb, who.SlimWrist, who.SlimTorso, Mathf.Lerp(1f, who.SlimTorso, 0.5f), who.HandScale, who.ShoulderIn * 200f, moved, maxMove * 1000f, who.SlimNeck,
                who.SlimLegs ? "" : string.Format(CultureInfo.InvariantCulture, "。下半身は掛けない（胴は高さ {0:0.00} から {1:0.00} で 1 倍へ戻す）", waistY, hipY));
            return o;
        }

        /// <summary>重心が cut より上の三角だけ</summary>
        static int[] Above(int[] tris, Vector3[] w, float cut)
        {
            var kept = new List<int>();
            for (var t = 0; t < tris.Length; t += 3)
                if ((w[tris[t]].y + w[tris[t + 1]].y + w[tris[t + 2]].y) / 3f >= cut) { kept.Add(tris[t]); kept.Add(tris[t + 1]); kept.Add(tris[t + 2]); }
            return kept.ToArray();
        }

        /// <summary>
        /// 腰（who.LegsCut）から下を、LegsFrom の人の体の面から借りる（女大 10 の長衣の下半分とサンダル）。
        /// 借りるのは、重心が継ぐ高さ + 3 cm より下で、腕・手・鎖骨に付いた頂点を含まない三角（長衣の肩掛けと手を除く）。
        /// 長衣は腰より太いので、腰の周へ細める: 継ぐ高さでの体の人の服の周（向きごと）の 2 mm 内側へ、継ぐ高さから <see cref="SkirtTaper"/> 下までで
        /// 寄せる量を 1 から 0 へ減らす（腰から裾へ広がる形になる）。継ぐ高さより上の重なる帯は、全部寄せて上の服の内側に隠す
        /// </summary>
        static int[] Legs(RocketboxPerson who, SkinnedMeshRenderer bodySmr, Vector3[] bw, int[] upperTris, List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights, out string note)
        {
            var cut = who.LegsCut;
            var legsSmr = Smr(who.LegsFrom.Model);
            var lm = legsSmr.sharedMesh;
            var lw = World(lm.vertices, legsSmr.transform.localToWorldMatrix);
            if (who.Slim)
            {
                string legsSlim;
                lw = Slim(who, legsSmr, lw, lm.boneWeights, out legsSlim);
            }
            var lwts = lm.boneWeights;
            var bones = legsSmr.bones;
            Func<int, bool> armish = i =>
            {
                var n = bones[lwts[i].boneIndex0].name;
                return n.Contains("Arm") || n.Contains("Hand") || n.Contains("Finger") || n.Contains("Clavicle");
            };
            var legAll = lm.GetTriangles(Slot(legsSmr, who.LegsFrom.BodySlot));
            var luv0 = lm.uv;
            var legTris = new List<int>();
            for (var t = 0; t < legAll.Length; t += 3)
            {
                int i0 = legAll[t], i1 = legAll[t + 1], i2 = legAll[t + 2];
                if ((lw[i0].y + lw[i1].y + lw[i2].y) / 3f >= cut + 0.03f) continue;
                if (armish(i0) || armish(i1) || armish(i2)) continue;
                if (who.LegsFrom.LegsKeep != null && !who.LegsFrom.LegsKeep((luv0[i0] + luv0[i1] + luv0[i2]) / 3f, (lw[i0] + lw[i1] + lw[i2]) / 3f)) continue;
                legTris.Add(i0); legTris.Add(i1); legTris.Add(i2);
            }
            // 体の人の服の、継ぐ高さの周（腰の真ん中のまわりの向き 10° ごとの一番外の半径）
            var zc = 0f;
            var cnt = 0;
            foreach (var i in new HashSet<int>(upperTris))
                if (Mathf.Abs(bw[i].y - cut) < 0.03f) { zc += bw[i].z; cnt++; }
            zc = cnt > 0 ? zc / cnt : 0f;
            var ring = new float[36];
            foreach (var i in new HashSet<int>(upperTris))
            {
                var p = bw[i];
                if (Mathf.Abs(p.y - cut) > 0.03f) continue;
                var r = new Vector2(p.x, p.z - zc);
                if (r.magnitude > 0.30f) continue;
                var k = ((int)Mathf.Floor((Mathf.Atan2(r.y, r.x) * Mathf.Rad2Deg + 360f) / 10f)) % 36;
                ring[k] = Mathf.Max(ring[k], r.magnitude);
            }
            // 抜けた向きは、となりの向きから埋める
            for (var pass = 0; pass < 36; pass++)
                for (var k = 0; k < 36; k++)
                    if (ring[k] <= 0f) ring[k] = Mathf.Max(ring[(k + 35) % 36], ring[(k + 1) % 36]);
            var moved = (Vector3[])lw.Clone();
            int pulled = 0;
            float maxPull = 0f;
            // 一から作るワンピースの人は細めない（膝から下を借りるだけ）
            if (!who.MadeDress)
            foreach (var i in new HashSet<int>(legTris))
            {
                var p = lw[i];
                var w = RocketboxPaint.Smooth(cut - SkirtTaper, cut, p.y);
                if (w <= 0f) continue;
                var r = new Vector2(p.x, p.z - zc);
                var a = (Mathf.Atan2(r.y, r.x) * Mathf.Rad2Deg + 360f) / 10f;
                var k0 = ((int)Mathf.Floor(a)) % 36;
                var target = Mathf.Lerp(ring[k0], ring[(k0 + 1) % 36], a - Mathf.Floor(a)) - 0.002f;
                var len = r.magnitude;
                if (len <= target || len < 1e-4f) continue;
                var nl = Mathf.Lerp(len, target, w);
                var q = r * (nl / len);
                moved[i] = new Vector3(q.x, p.y, q.y + zc);
                pulled++;
                maxPull = Mathf.Max(maxPull, len - nl);
            }
            var toLocal = bodySmr.transform.worldToLocalMatrix;
            var ln = lm.normals;
            var luv = lm.uv;
            var remap = new int[bones.Length];
            var index = new Dictionary<string, int>();
            for (var i = 0; i < bodySmr.bones.Length; i++) index[bodySmr.bones[i].name] = i;
            for (var i = 0; i < bones.Length; i++) remap[i] = index[bones[i].name];
            // 左右の脚の骨の入れ替え（SkirtJoin）
            var mirror = new int[bones.Length];
            var byName = new Dictionary<string, int>();
            for (var i = 0; i < bones.Length; i++) byName[bones[i].name] = i;
            for (var i = 0; i < bones.Length; i++)
            {
                var n = bones[i].name;
                var m = n.Contains(" L ") ? n.Replace(" L ", " R ") : n.Contains(" R ") ? n.Replace(" R ", " L ") : n;
                int j;
                mirror[i] = byName.TryGetValue(m, out j) ? j : i;
            }
            var join = who.LegsFrom.SkirtJoin;
            int joined = 0;
            Func<int, BoneWeight> re = i =>
            {
                var w = lwts[i];
                var mix = join > 0f && lw[i].y > 0.15f ? 0.5f * RocketboxPaint.Smooth(join, 0f, Mathf.Abs(lw[i].x)) : 0f;
                if (mix > 0.001f)
                {
                    // 元の重みと、左右を入れ替えた重みを混ぜ、大きい四つを取る
                    var acc = new Dictionary<int, float>();
                    Action<int, float> add = (b, v) => { if (v <= 0f) return; float o; acc.TryGetValue(b, out o); acc[b] = o + v; };
                    add(w.boneIndex0, w.weight0 * (1f - mix)); add(w.boneIndex1, w.weight1 * (1f - mix)); add(w.boneIndex2, w.weight2 * (1f - mix)); add(w.boneIndex3, w.weight3 * (1f - mix));
                    add(mirror[w.boneIndex0], w.weight0 * mix); add(mirror[w.boneIndex1], w.weight1 * mix); add(mirror[w.boneIndex2], w.weight2 * mix); add(mirror[w.boneIndex3], w.weight3 * mix);
                    var list = new List<KeyValuePair<int, float>>(acc);
                    list.Sort((x, y) => y.Value.CompareTo(x.Value));
                    var sum = 0f;
                    for (var k = 0; k < list.Count && k < 4; k++) sum += list[k].Value;
                    var nw = new BoneWeight();
                    if (list.Count > 0) { nw.boneIndex0 = list[0].Key; nw.weight0 = list[0].Value / sum; }
                    if (list.Count > 1) { nw.boneIndex1 = list[1].Key; nw.weight1 = list[1].Value / sum; }
                    if (list.Count > 2) { nw.boneIndex2 = list[2].Key; nw.weight2 = list[2].Value / sum; }
                    if (list.Count > 3) { nw.boneIndex3 = list[3].Key; nw.weight3 = list[3].Value / sum; }
                    w = nw;
                    joined++;
                }
                w.boneIndex0 = remap[w.boneIndex0];
                w.boneIndex1 = remap[w.boneIndex1];
                w.boneIndex2 = remap[w.boneIndex2];
                w.boneIndex3 = remap[w.boneIndex3];
                return w;
            };
            var toW = legsSmr.transform.localToWorldMatrix;
            var outTris = Pack(legTris.ToArray(), i => toLocal.MultiplyPoint3x4(moved[i]), i => toLocal.MultiplyVector(toW.MultiplyVector(ln[i])).normalized, i => luv[i], re, verts, norms, uvs, weights);
            var rMean = 0f;
            foreach (var r in ring) rMean += r;
            note = string.Format(CultureInfo.InvariantCulture, "腰から下: {0} の三角 {1}（継ぐ高さ {2:0.00} m）、腰の周（平均の半径 {3:0.0} cm）へ細めた頂点 {4}（最大 {5:0.0} cm、{6:0} cm 下までで 0 へ）、真ん中で両脚に付け直した頂点 {7}",
                who.LegsFrom, legTris.Count / 3, cut, rMean / 36f * 100f, pulled, maxPull * 100f, SkirtTaper * 100f, joined);
            return outTris;
        }

        /// <summary>腰から借りるスカートを腰の周へ細める帯の長さ（m）</summary>
        const float SkirtTaper = 0.25f;

        /// <summary>
        /// 顔の人の首元の肌を、体の人（顔の人と別の人）に合わせる（<see cref="BuildMesh"/> の頭の載せ替えと同じ直し。顔と髪も別の人から取るときに使う）。
        /// skinVerts は顔の人の頭の面のうち髪でない頂点。直した世界の位置を返す
        /// </summary>
        public static Vector3[] FitNeck(RocketboxPerson body, Vector3[] headWorld, IEnumerable<int> skinVerts, float eyeY, out string note)
        {
            var bodySmr = Smr(body.Model);
            var bm = bodySmr.sharedMesh;
            var bw = World(bm.vertices, bodySmr.transform.localToWorldMatrix);
            var bodyClothes = new Surface(bw, bm.GetTriangles(Slot(bodySmr, body.BodySlot)));
            var bodySkinTris = bm.GetTriangles(Slot(bodySmr, body.HeadSlot));
            var bodySkin = new Surface(bw, bodySkinTris);
            var skinEdges = new List<Vector3[]>();
            foreach (var e in BoundaryEdges(bodySkinTris)) skinEdges.Add(new[] { bw[e[0]], bw[e[1]] });
            var neckline = new List<Vector3>();
            foreach (var i in Boundary(bm.GetTriangles(Slot(bodySmr, body.BodySlot))))
            {
                Vector3 q0, n0;
                if (bodySkin.Closest(bw[i], 0.01f, out q0, out n0) <= 0.003f) neckline.Add(bw[i]);
            }
            var moved = (Vector3[])headWorld.Clone();
            int snapped = 0, pushedIn = 0;
            float maxSnap = 0f, maxIn = 0f;
            foreach (var i in skinVerts)
            {
                var p = headWorld[i];
                if (p.y > eyeY - 0.08f) continue;
                var wh = RocketboxPaint.Smooth(eyeY - SnapFrom, eyeY - SnapTo, p.y);
                var near = float.MaxValue;
                foreach (var e in neckline) near = Mathf.Min(near, Vector3.Distance(e, p));
                var w = Mathf.Max(wh, RocketboxPaint.Smooth(0.05f, 0.02f, near));
                if (w <= 0f) continue;
                Vector3 q, nrm;
                var d = bodySkin.Closest(p, SkinReach, out q, out nrm);
                if (!float.IsInfinity(d) && EdgeDistance(q, skinEdges) > 0.0003f)
                {
                    moved[i] = Vector3.Lerp(p, q, w);
                    snapped++;
                    maxSnap = Mathf.Max(maxSnap, d * w);
                    continue;
                }
                var s = bodyClothes.Signed(p, 0.08f, out q, out nrm);
                if (float.IsNaN(s)) continue;
                moved[i] = Vector3.Lerp(p, p - nrm * (s + SkinUnder), w);
                pushedIn++;
                maxIn = Mathf.Max(maxIn, Mathf.Abs(s + SkinUnder) * w);
            }
            note = string.Format(CultureInfo.InvariantCulture, "首元の肌を体の人の肌へ寄せた頂点 {0}（最大 {1:0.0} mm）、服の 3 mm 内側へ置いた頂点 {2}（最大 {3:0.0} mm 動かした）",
                snapped, maxSnap * 1000f, pushedIn, maxIn * 1000f);
            return moved;
        }

        /// <summary>
        /// 胸元の埋め: 体の人の肌の三角のうち、載せた顔の人の肌（headSurface）から離れている前側の物（体の人のメッシュの三角の番号）。
        /// 体の人の襟ぐりの方が深く、顔の人の肌が届かない所
        /// </summary>
        public static List<int> ChestPatch(RocketboxPerson body, Surface headSurface, float eyeY, float neckZ, List<Vector3[]> headEdges = null, bool backing = false)
        {
            var bodySmr = Smr(body.Model);
            var bm = bodySmr.sharedMesh;
            var bw = World(bm.vertices, bodySmr.transform.localToWorldMatrix);
            var skinTris = bm.GetTriangles(Slot(bodySmr, body.HeadSlot));
            var patch = new List<int>();
            for (var t = 0; t < skinTris.Length; t += 3)
            {
                Vector3 v0 = bw[skinTris[t]], v1 = bw[skinTris[t + 1]], v2 = bw[skinTris[t + 2]];
                var c = (v0 + v1 + v2) / 3f;
                if (c.y > eyeY - 0.12f || c.z < neckZ + 0.03f) continue;
                // 前を向く三角だけ（体の人の頭の面には胸元の内側を向く三角もあり、それを埋めに入れると裏向きで描かれず、背景が点になって覗いた）
                if (Vector3.Cross(v1 - v0, v2 - v0).normalized.z < 0.2f) continue;
                // backing: 覆われている所も全部入れて、顔の人の肌の縁の細い隙間の裏打ちにする（隙間から体の中の暗がりが点になって見えたため）
                var open = backing;
                foreach (var pt in new[] { v0, v1, v2, (v0 + v1) * 0.5f, (v1 + v2) * 0.5f, (v2 + v0) * 0.5f, c })
                {
                    Vector3 q1, n1;
                    // 顔の人の肌の縁の上に一番近い点があるなら、そこは縁の外（覆われていない）。縁の近くの三角も埋めに入れて、縁の隙間を塞ぐ
                    if (headSurface.Closest(pt, 0.02f, out q1, out n1) > 0.0012f || (headEdges != null && EdgeDistance(q1, headEdges) <= 0.0003f)) { open = true; break; }
                }
                if (!open) continue;
                patch.Add(skinTris[t]);
                patch.Add(skinTris[t + 1]);
                patch.Add(skinTris[t + 2]);
            }
            return patch;
        }

        static Vector3 bNormWorld(Matrix4x4 toWorld, Vector3 n)
        {
            return toWorld.MultiplyVector(n).normalized;
        }

        static void PushOut(ref Vector3 p, Surface clothes, ref int pushed, ref float maxOut, ref int inside, ref float worst)
        {
            Vector3 q, nrm;
            var s = clothes.Signed(p, 0.05f, out q, out nrm);
            if (float.IsNaN(s) || s >= HairOver) return;
            if (s < 0f)
            {
                inside++;
                worst = Mathf.Max(worst, -s);
            }
            p = p + nrm * (HairOver - s);
            pushed++;
            maxOut = Mathf.Max(maxOut, HairOver - s);
        }

        /// <summary>
        /// 首の継ぎ目の測り。体の人の服の縁のうち、もともと体の人の肌に接していた頂点（肌から 3 mm 以内）について、
        /// 載せた頭の人の肌の面までの距離を測る。正は縁が肌から浮く（段差）、負は縁が肌の下に埋もれる（肌が突き抜ける）
        /// </summary>
        public static string SeamGap(Vector3[] bodyWorld, int[] clothesTris, Surface ownSkin, Surface newSkin)
        {
            var edge = Boundary(clothesTris);
            var ds = new List<float>();
            foreach (var i in edge)
            {
                var p = bodyWorld[i];
                Vector3 q, nrm;
                if (ownSkin.Closest(p, 0.01f, out q, out nrm) > 0.003f) continue;
                var s = newSkin.Signed(p, 0.03f, out q, out nrm);
                if (float.IsNaN(s)) continue;
                ds.Add(s);
            }
            if (ds.Count == 0) return "首の継ぎ目: 測れる縁が無い";
            ds.Sort();
            float sum = 0f, abs = 0f;
            int over2 = 0, under1 = 0;
            foreach (var d in ds)
            {
                sum += d;
                abs += Mathf.Abs(d);
                if (d > 0.002f) over2++;
                if (d < -0.001f) under1++;
            }
            return string.Format(CultureInfo.InvariantCulture,
                "首の継ぎ目（服の縁 {0} 頂点 → 頭の人の肌）: 平均 {1:+0.0;-0.0} mm、絶対値の平均 {2:0.0} mm、範囲 {3:+0.0;-0.0}〜{4:+0.0;-0.0} mm、2 mm より浮く {5}、1 mm より埋もれる {6}",
                ds.Count, sum / ds.Count * 1000f, abs / ds.Count * 1000f, ds[0] * 1000f, ds[ds.Count - 1] * 1000f, over2, under1);
        }

        /// <summary>
        /// 立ちや歩きの一こまで、髪が服に入り込んでいないかを測る（her は組み立てた人、骨を動かした後）。
        /// 髪の頂点（面の組 2 と、面の組 1 のうち髪の所）のうち服の面の内側にある数と、一番深い所
        /// </summary>
        public static string HairInside(GameObject her, RocketboxPerson who)
        {
            var smr = her.GetComponentInChildren<SkinnedMeshRenderer>();
            var baked = new Mesh();
            try
            {
                smr.BakeMesh(baked, true);
                var w = World(baked.vertices, smr.transform.localToWorldMatrix);
                var clothes = new Surface(w, smr.sharedMesh.GetTriangles(0));
                var maps = BuildRocketboxProtagonist.Maps.Get(who.HeadFrom, 512);
                int n;
                var headTex = BuildRocketboxProtagonist.ToColors(RocketboxTextures.ReadPng(who.HeadSrc, out n, out n));
                var paint = RocketboxPaint.Head(headTex, maps.Head, maps.Anchors, who.Look(), false, who.IrisUv, who.IrisRadius);
                // 顔と髪が別の人なら、髪は面の組 2（殻）と 3（房）で、どちらも全部が髪
                var hairSubs = who.IsHairSwap ? new[] { 2, 3 } : new[] { 1, 2 };
                var uv = smr.sharedMesh.uv;
                var eyes = new List<Vector3>();
                foreach (var t in her.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Bip01 LEye" || t.name == "Bip01 REye") eyes.Add(t.position);
                int count = 0, inside = 0;
                float worst = 0f;
                var seen = new HashSet<int>();
                foreach (var sub in hairSubs)
                    foreach (var i in smr.sharedMesh.GetTriangles(sub))
                    {
                        if (!seen.Add(i)) continue;
                        if (!who.IsHairSwap && sub == 1 && HairAt(paint, uv[i]) <= 0.5f) continue;
                        var lash = false;
                        foreach (var e in eyes) if (Vector3.Distance(w[i], e) < 0.035f) lash = true;
                        if (lash) continue;
                        count++;
                        Vector3 q, nrm;
                        var s = clothes.Signed(w[i], 0.05f, out q, out nrm);
                        if (float.IsNaN(s) || s >= 0f) continue;
                        inside++;
                        worst = Mathf.Max(worst, -s);
                    }
                return string.Format(CultureInfo.InvariantCulture, "髪の頂点 {0} のうち服の内側 {1}（一番深い所 {2:0.0} mm）", count, inside, worst * 1000f);
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
        }

        // ---- 道具 -------------------------------------------------------------

        static float HairAt(RocketboxPaint.HeadResult r, Vector2 uv)
        {
            var n = r.N;
            var x = Mathf.Clamp((int)(uv.x * n), 0, n - 1);
            var y = Mathf.Clamp((int)(uv.y * n), 0, n - 1);
            return r.Hair[y * n + x];
        }

        static SkinnedMeshRenderer Smr(string model)
        {
            var go = AssetDatabase.LoadAssetAtPath<GameObject>(model);
            if (go == null) throw new InvalidOperationException("模型が無い: " + model);
            return go.GetComponentInChildren<SkinnedMeshRenderer>();
        }

        static int Slot(SkinnedMeshRenderer smr, string name)
        {
            var ms = smr.sharedMaterials;
            for (var i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == name) return i;
            throw new InvalidOperationException("面の組が無い: " + name);
        }

        static Vector3[] World(Vector3[] v, Matrix4x4 m)
        {
            var o = new Vector3[v.Length];
            for (var i = 0; i < v.Length; i++) o[i] = m.MultiplyPoint3x4(v[i]);
            return o;
        }

        static HashSet<int> Used(int[] tris) { return new HashSet<int>(tris); }

        static int[] Pack(int[] tris, Func<int, Vector3> pos, Func<int, Vector3> nrm, Func<int, Vector2> uv, Func<int, BoneWeight> bw,
            List<Vector3> verts, List<Vector3> norms, List<Vector2> uvs, List<BoneWeight> weights)
        {
            var map = new Dictionary<int, int>();
            var o = new int[tris.Length];
            for (var k = 0; k < tris.Length; k++)
            {
                var i = tris[k];
                int j;
                if (!map.TryGetValue(i, out j))
                {
                    j = verts.Count;
                    map[i] = j;
                    verts.Add(pos(i));
                    norms.Add(nrm(i));
                    uvs.Add(uv(i));
                    weights.Add(bw(i));
                }
                o[k] = j;
            }
            return o;
        }

        /// <summary>面の縁の辺（一つの三角にしか使われない辺）の両端の組</summary>
        static List<int[]> BoundaryEdges(int[] tris)
        {
            var cnt = new Dictionary<long, int>();
            for (var t = 0; t < tris.Length; t += 3)
                for (var e = 0; e < 3; e++)
                {
                    int a = tris[t + e], b = tris[t + (e + 1) % 3];
                    var k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int c;
                    cnt.TryGetValue(k, out c);
                    cnt[k] = c + 1;
                }
            var o = new List<int[]>();
            foreach (var kv in cnt) if (kv.Value == 1) o.Add(new[] { (int)(kv.Key >> 32), (int)(kv.Key & 0xffffffff) });
            return o;
        }

        static float EdgeDistance(Vector3 q, List<Vector3[]> edges)
        {
            var best = float.MaxValue;
            foreach (var e in edges)
            {
                var ab = e[1] - e[0];
                var t = Mathf.Clamp01(Vector3.Dot(q - e[0], ab) / Mathf.Max(1e-12f, ab.sqrMagnitude));
                best = Mathf.Min(best, Vector3.Distance(q, e[0] + ab * t));
            }
            return best;
        }

        static List<int> Boundary(int[] tris)
        {
            var cnt = new Dictionary<long, int>();
            for (var t = 0; t < tris.Length; t += 3)
                for (var e = 0; e < 3; e++)
                {
                    int a = tris[t + e], b = tris[t + (e + 1) % 3];
                    var k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    int c;
                    cnt.TryGetValue(k, out c);
                    cnt[k] = c + 1;
                }
            var s = new HashSet<int>();
            foreach (var kv in cnt)
                if (kv.Value == 1)
                {
                    s.Add((int)(kv.Key >> 32));
                    s.Add((int)(kv.Key & 0xffffffff));
                }
            return new List<int>(s);
        }

        public static void Save(Mesh mesh, string path)
        {
            var dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(dir))
            {
                var parent = System.IO.Path.GetDirectoryName(dir).Replace('\\', '/');
                AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(dir));
            }
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null)
            {
                // 置き場の GUID を保つため、今のアセットへ中身を移す（CopySerialized では描かれなくなった）
                old.Clear();
                old.SetVertices(mesh.vertices);
                old.SetNormals(mesh.normals);
                old.SetUVs(0, mesh.uv);
                old.boneWeights = mesh.boneWeights;
                old.bindposes = mesh.bindposes;
                old.subMeshCount = mesh.subMeshCount;
                for (var i = 0; i < mesh.subMeshCount; i++) old.SetTriangles(mesh.GetTriangles(i), i);
                old.RecalculateBounds();
                old.name = mesh.name;
                Object.DestroyImmediate(mesh);
                EditorUtility.SetDirty(old);
            }
            else AssetDatabase.CreateAsset(mesh, path);
            AssetDatabase.SaveAssets();
        }

        /// <summary>三角の面。近い三角を粗い升目で引き、一番近い点と、その三角の表の向きを返す</summary>
        public sealed class Surface
        {
            const float Cell = 0.03f;
            readonly Vector3[] v;
            readonly int[] t;
            readonly Dictionary<long, List<int>> grid = new Dictionary<long, List<int>>();

            public Surface(Vector3[] verts, int[] tris)
            {
                v = verts;
                t = tris;
                for (var k = 0; k < tris.Length; k += 3)
                {
                    Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                    // 面積の無いポリゴンは、一番近い点の計算が NaN になるので入れない
                    if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-20f) continue;
                    var lo = Vector3.Min(a, Vector3.Min(b, c));
                    var hi = Vector3.Max(a, Vector3.Max(b, c));
                    for (var x = Mathf.FloorToInt(lo.x / Cell); x <= Mathf.FloorToInt(hi.x / Cell); x++)
                        for (var y = Mathf.FloorToInt(lo.y / Cell); y <= Mathf.FloorToInt(hi.y / Cell); y++)
                            for (var z = Mathf.FloorToInt(lo.z / Cell); z <= Mathf.FloorToInt(hi.z / Cell); z++)
                            {
                                var key = Key(x, y, z);
                                List<int> l;
                                if (!grid.TryGetValue(key, out l)) grid[key] = l = new List<int>();
                                l.Add(k);
                            }
                }
            }

            static long Key(int x, int y, int z) { return ((long)(x + 100000) << 40) ^ ((long)(y + 100000) << 20) ^ (long)(z + 100000); }

            /// <summary>reach より近くに三角が無ければ正の無限大</summary>
            public float Closest(Vector3 p, float reach, out Vector3 q, out Vector3 nrm)
            {
                int tri;
                return Closest(p, reach, out q, out nrm, out tri);
            }

            /// <summary>tri は一番近い三角の、三角の並びの中の先頭の番号（無ければ -1）</summary>
            public float Closest(Vector3 p, float reach, out Vector3 q, out Vector3 nrm, out int tri)
            {
                return Closest(p, reach, out q, out nrm, out tri, null);
            }

            /// <summary>accept が表の向きを受け入れる三角だけから探す（null なら全部）</summary>
            public float Closest(Vector3 p, float reach, out Vector3 q, out Vector3 nrm, out int tri, Func<Vector3, bool> accept)
            {
                q = p;
                nrm = Vector3.up;
                tri = -1;
                var best = float.PositiveInfinity;
                var seen = new HashSet<int>();
                int x0 = Mathf.FloorToInt((p.x - reach) / Cell), x1 = Mathf.FloorToInt((p.x + reach) / Cell);
                int y0 = Mathf.FloorToInt((p.y - reach) / Cell), y1 = Mathf.FloorToInt((p.y + reach) / Cell);
                int z0 = Mathf.FloorToInt((p.z - reach) / Cell), z1 = Mathf.FloorToInt((p.z + reach) / Cell);
                for (var x = x0; x <= x1; x++)
                    for (var y = y0; y <= y1; y++)
                        for (var z = z0; z <= z1; z++)
                        {
                            List<int> l;
                            if (!grid.TryGetValue(Key(x, y, z), out l)) continue;
                            foreach (var k in l)
                            {
                                if (!seen.Add(k)) continue;
                                Vector3 a = v[t[k]], b = v[t[k + 1]], c = v[t[k + 2]];
                                var cp = ClosestOnTriangle(p, a, b, c);
                                var d = (cp - p).magnitude;
                                if (d >= best || d > reach) continue;
                                var fn = Vector3.Cross(b - a, c - a).normalized;
                                if (accept != null && !accept(fn)) continue;
                                best = d;
                                q = cp;
                                nrm = fn;
                                tri = k;
                            }
                        }
                return best;
            }

            /// <summary>表の向きで符号を付けた距離（外が正）。reach より近くに三角が無ければ NaN</summary>
            public float Signed(Vector3 p, float reach, out Vector3 q, out Vector3 nrm)
            {
                var d = Closest(p, reach, out q, out nrm);
                if (float.IsInfinity(d)) return float.NaN;
                return Vector3.Dot(p - q, nrm) >= 0f ? d : -d;
            }
        }

        static Vector3 ClosestOnTriangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
        {
            var ab = b - a;
            var ac = c - a;
            var ap = p - a;
            float d1 = Vector3.Dot(ab, ap), d2 = Vector3.Dot(ac, ap);
            if (d1 <= 0f && d2 <= 0f) return a;
            var bp = p - b;
            float d3 = Vector3.Dot(ab, bp), d4 = Vector3.Dot(ac, bp);
            if (d3 >= 0f && d4 <= d3) return b;
            var vc = d1 * d4 - d3 * d2;
            if (vc <= 0f && d1 >= 0f && d3 <= 0f) return a + ab * (d1 / (d1 - d3));
            var cp = p - c;
            float d5 = Vector3.Dot(ab, cp), d6 = Vector3.Dot(ac, cp);
            if (d6 >= 0f && d5 <= d6) return c;
            var vb = d5 * d2 - d1 * d6;
            if (vb <= 0f && d2 >= 0f && d6 <= 0f) return a + ac * (d2 / (d2 - d6));
            var va = d3 * d6 - d5 * d4;
            if (va <= 0f && (d4 - d3) >= 0f && (d5 - d6) >= 0f) return b + (c - b) * ((d4 - d3) / ((d4 - d3) + (d5 - d6)));
            var den = 1f / (va + vb + vc);
            return a + ab * (vb * den) + ac * (vc * den);
        }
    }
}
