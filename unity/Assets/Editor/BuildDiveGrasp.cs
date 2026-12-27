using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 胴を横から握って持つ物。指を曲げた手の皮から測って、手のひらと指の間に物の胴を収める。
    ///
    /// 手から見た向きは、指の向き・手のひらの向き・親指の向きの三つで持つ。物の長さは親指の向きに沿うので、
    /// 手のひらを内へ向けて指を前へ出すと物が立つ
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>指が物へ入ってよい深さ。m</summary>
        const float GraspSink = 0.003f;

        /// <summary>物を握った手の、物の芯と三つの向き。人の根の座</summary>
        struct Grasp
        {
            public Vector3 centre, fingers, palm, up;
            /// <summary>物に沿わせた指の形</summary>
            public HandAim.Bends bends;
            public Quaternion Turn { get { return Quaternion.LookRotation(fingers, up); } }
        }

        /// <summary>手の皮の頂点の、どの部分か</summary>
        enum Part { Palm, Finger, Thumb }

        /// <summary>
        /// 右手に物の胴を握らせて、芯と指の形を決める。section は胴の切り口で、x が手のひらの向き、y が指の向き。
        /// low から high は、握った手の真ん中から測った胴の下と上。
        ///
        /// 胴を手のひらに当ててから、四本の指と親指を、胴へ <see cref="GraspSink"/> より深く入らずにいちばん近く沿う所まで閉じる。
        /// 胴の芯を四本の指の付け根からどれだけ手首の側へ寄せるかは、指と親指がいちばん沿う長さを探す
        /// </summary>
        static Grasp Seat(Transform who, Vector2[] section, float low, float high)
        {
            var an = who.GetComponentInChildren<Animator>(true);
            var hand = HandAim.Of(an, Hand(who, true) == HumanBodyBones.RightHand, true);
            var kept = new List<KeyValuePair<Transform, Quaternion>>();
            foreach (var t in hand.hand.GetComponentsInChildren<Transform>(true)) kept.Add(new KeyValuePair<Transform, Quaternion>(t, t.localRotation));
            try
            {
                var bends = new HandAim.Bends { thumb = Aside(0f, 0.9f), tip = Aside(0f, 0.9f) };
                hand.Shape(bends, 1f);
                Vector3 f, away;
                hand.Read(out f, out away);
                f = who.InverseTransformDirection(f).normalized;
                var palm = -who.InverseTransformDirection(away).normalized;
                Vector3 index = who.InverseTransformPoint(hand.roots[0].position), little = who.InverseTransformPoint(hand.roots[3].position);
                var up = Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(index - little, f), palm).normalized;
                var at = who.InverseTransformPoint(hand.hand.position);
                at += up * Vector3.Dot((index + little) * 0.5f - at, up);
                System.Func<Vector3, Vector2> flat = p => new Vector2(Vector3.Dot(p - at, palm), Vector3.Dot(p - at, f));
                System.Func<Part, List<Vector2>> skin = part =>
                {
                    var all = new List<Vector2>();
                    foreach (var p in HandSkin(who, hand, part))
                    {
                        var h = Vector3.Dot(p - at, up);
                        if (h > low && h < high) all.Add(flat(p));
                    }
                    return all;
                };
                // 手のひらに当てる
                var root = flat((index + little) * 0.5f).y;
                var flesh = skin(Part.Palm);
                var seat = Vector2.zero;
                // 指ごとの節の点が、胴の面からどれだけ離れているか
                System.Func<Transform[], float> gap = row =>
                {
                    var sum = 0f;
                    var last = row[2].position + (row[2].position - row[1].position).normalized * 0.02f;
                    foreach (var p in new[] { row[1].position, row[2].position, last })
                        sum += Mathf.Abs(Inside(flat(who.InverseTransformPoint(p)), section, seat) + 0.009f);
                    return sum;
                };
                Grasp grasp = default(Grasp);
                var least = float.MaxValue;
                var open = bends;
                for (var back = 0f; back <= 0.05f; back += 0.006f)
                {
                    seat = new Vector2(0f, root - back);
                    while (seat.x < 0.15f && Deepest(flesh, section, seat) > GraspSink) seat.x += 0.001f;
                    var held = open;
                    var best = float.MaxValue;
                    var closed = open;
                    for (var a = 20f; a <= 95f; a += 7.5f)
                        for (var m = 5f; m <= 75f; m += 10f)
                            for (var e = 5f; e <= 50f; e += 15f)
                            {
                                var tried = open;
                                tried.joints = new Vector3(a, m, e);
                                hand.Shape(tried, 1f);
                                var cost = gap(hand.joints[1]) + gap(hand.joints[2]);
                                if (cost >= best || Deepest(skin(Part.Finger), section, seat) > GraspSink) continue;
                                best = cost;
                                closed = tried;
                            }
                    var fingersOff = best;
                    best = float.MaxValue;
                    // 親指は手のひらの側へ向ける。反らせると、四本の指と並んで外へ突き出る
                    for (var a = -40f; a <= 60f; a += 10f)
                        for (var e = 0f; e <= 60f; e += 20f)
                        {
                            var tried = closed;
                            tried.thumb = Aside(a, 0.35f);
                            tried.tip = Aside(Mathf.Min(a + e, 80f), 0.15f);
                            hand.Shape(tried, 1f);
                            var cost = gap(hand.thumb) + Mathf.Max(0f, Deepest(skin(Part.Thumb), section, seat) - GraspSink) * 200f;
                            if (cost >= best) continue;
                            best = cost;
                            held = tried;
                        }
                    if (fingersOff + best >= least) continue;
                    least = fingersOff + best;
                    bends = held;
                    grasp.centre = seat;
                }
                seat = grasp.centre;
                hand.Shape(bends, 1f);
                Debug.Log(string.Format("{0} が握る物の芯: 手のひらの側へ {1:0.000} m、指の側へ {2:0.000} m、入る深さ 手のひら {3:0.0000} 指 {4:0.0000} 親指 {5:0.0000} m、指の節 {6}、親指 {7} {8}",
                    who.name, seat.x, seat.y, Deepest(flesh, section, seat), Deepest(skin(Part.Finger), section, seat), Deepest(skin(Part.Thumb), section, seat),
                    bends.joints, bends.thumb, bends.tip));
                return new Grasp { centre = at + palm * seat.x + f * seat.y, fingers = f, palm = palm, up = up, bends = bends };
            }
            finally
            {
                foreach (var t in kept) t.Key.localRotation = t.Value;
            }
        }

        /// <summary>親指の向き。degrees は手のひらの向きから指の向きへ回した角、side は親指の側への傾き</summary>
        static Vector3 Aside(float degrees, float side)
        {
            var a = degrees * Mathf.Deg2Rad;
            return new Vector3(side, Mathf.Cos(a), Mathf.Sin(a)).normalized;
        }

        /// <summary>at に置いた凸の切り口の、面から内への深さ。外なら負</summary>
        static float Inside(Vector2 p, Vector2[] section, Vector2 at)
        {
            var inside = float.MaxValue;
            for (var i = 0; i < section.Length; i++)
            {
                Vector2 a = section[i], along = section[(i + 1) % section.Length] - a;
                // 切り口は左回りなので、辺の左が内
                var q = p - at - a;
                inside = Mathf.Min(inside, (along.x * q.y - along.y * q.x) / along.magnitude);
            }
            return inside;
        }

        /// <summary>点の集まりのうち、at に置いた凸の切り口へいちばん深く入った点の深さ。どれも外なら 0 以下</summary>
        static float Deepest(List<Vector2> points, Vector2[] section, Vector2 at)
        {
            var most = -1f;
            foreach (var p in points) most = Mathf.Max(most, Inside(p, section, at));
            return most;
        }

        /// <summary>手の一部の皮の頂点を、人の根の座で</summary>
        static List<Vector3> HandSkin(Transform who, HandAim hand, Part part)
        {
            var smr = BuildDiveCast.Body(who.Find("Figure").gameObject);
            var mine = new HashSet<int>();
            for (var i = 0; i < smr.bones.Length; i++)
            {
                var b = smr.bones[i];
                if (b == null || !b.IsChildOf(hand.hand)) continue;
                var is4 = System.Array.Exists(hand.roots, r => b.IsChildOf(r));
                if (part == (is4 ? Part.Finger : b.IsChildOf(hand.thumb[0]) ? Part.Thumb : Part.Palm)) mine.Add(i);
            }
            var weights = smr.sharedMesh.boneWeights;
            var skin = FigureSkin(who);
            var all = new List<Vector3>();
            for (var i = 0; i < skin.Length && i < weights.Length; i++) if (mine.Contains(weights[i].boneIndex0)) all.Add(skin[i]);
            return all;
        }

        /// <summary>見せている間は、その形に指を曲げて持たせる</summary>
        static void Grips(Transform who, Transform item, HandAim.Bends bends)
        {
            if (bends.joints == Vector3.zero) throw new System.InvalidOperationException("握る指の形が無い: " + who.name);
            var so = new SerializedObject(item.GetComponent<Handed>());
            so.FindProperty("holder").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.FindProperty("fingers.joints").vector3Value = bends.joints;
            so.FindProperty("fingers.thumb").vector3Value = bends.thumb;
            so.FindProperty("fingers.tip").vector3Value = bends.tip;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>下の輪と上の輪をつなぐ側面。面の表は外</summary>
        static void Loft(Bank b, Vector3[] low, Vector3[] high)
        {
            var mid = Vector3.zero;
            for (var i = 0; i < low.Length; i++) mid += (low[i] + high[i]) / (low.Length * 2);
            for (var i = 0; i < low.Length; i++)
            {
                var n = (i + 1) % low.Length;
                Face(b, low[i], low[n], high[n], high[i], mid);
            }
        }

        /// <summary>輪をふさぐ面。centre の反対を表にする</summary>
        static void Lid(Bank b, Vector3[] ring, Vector3 centre)
        {
            for (var i = 1; i + 1 < ring.Length; i += 2) Face(b, ring[0], ring[i], ring[i + 1], ring[(i + 2) % ring.Length], centre);
        }

        static void Face(Bank b, Vector3 p, Vector3 q, Vector3 r, Vector3 s, Vector3 centre)
        {
            if (Vector3.Dot(Vector3.Cross(q - p, r - p), (p + q + r + s) * 0.25f - centre) >= 0f) b.Quad(p, q, r, s);
            else b.Quad(s, r, q, p);
        }

        /// <summary>
        /// 餌の袋を持たせる。胴を横から握り、折った口が手の上に出る。
        /// 口をつまんで提げると、手の下の袋が台詞の窓に隠れる。
        /// <paramref name="arrives"/> なら合図で現れ、切れば合図で消える（<see cref="Handed"/>）。記憶 10・11 のカルラの手から孫の手へ渡る
        /// </summary>
        static void FeedBag(Transform who, int cue, bool arrives)
        {
            var bends = default(HandAim.Bends);
            var item = Prop(who, "FeedBag", true, "FeedPaper", cue, arrives, (b, w, k, s) =>
            {
                float wide = 0.090f * k, deep = 0.042f * k, low = -0.045f * k, high = 0.060f * k;
                Vector2 h = new Vector2(wide, deep) * 0.5f;
                var g = Seat(who, new[] { new Vector2(-h.x, -h.y), new Vector2(h.x, -h.y), new Vector2(h.x, h.y), new Vector2(-h.x, h.y) }, low, high);
                bends = g.bends;
                System.Func<float, float, float, Vector3[]> ring = (y, x, z) => new[]
                {
                    g.centre + g.up * y - g.palm * x - g.fingers * z, g.centre + g.up * y + g.palm * x - g.fingers * z,
                    g.centre + g.up * y + g.palm * x + g.fingers * z, g.centre + g.up * y - g.palm * x + g.fingers * z,
                };
                var foot = ring(low, h.x, h.y);
                var shoulder = ring(high, h.x, h.y);
                Loft(b, foot, shoulder);
                Lid(b, foot, g.centre);
                // 口へすぼめて、折って留めた帯。帯をすぼめた口より少し広くして、正面からも折り口に見せる
                Loft(b, shoulder, ring(high + 0.028f * k, h.x * 0.74f, 0.007f * k));
                b.Box(g.centre + g.up * (high + 0.038f * k), new Vector3(wide * 0.86f, 0.024f * k, 0.020f * k), g.Turn);
            });
            Grips(who, item, bends);
        }

        /// <summary>
        /// 水筒。八角の筒で、直径 7 cm、高さ 20 cm。上の 3 cm は白い蓋。胴を握る（記憶 1 の母）
        /// </summary>
        static void Bottle(Transform who, int cue)
        {
            const float Radius = 0.0365f, Low = -0.090f, High = 0.080f, Top = 0.110f;
            Mesh cap = null;
            var bends = default(HandAim.Bends);
            var item = Prop(who, "Bottle", true, "Bottle", cue, false, (b, w, k, s) =>
            {
                var section = new Vector2[8];
                for (var i = 0; i < 8; i++)
                {
                    var a = Mathf.PI * 2f * (i + 0.5f) / 8f;
                    section[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Radius;
                }
                var g = Seat(who, section, Low, High);
                bends = g.bends;
                System.Func<float, float, Vector3[]> ring = (y, size) =>
                    System.Array.ConvertAll(section, p => g.centre + g.up * y + (g.palm * p.x + g.fingers * p.y) * size);
                Vector3[] foot = ring(Low, 1f), neck = ring(High, 1f);
                Loft(b, foot, neck);
                Lid(b, foot, g.centre);
                cap = Shape("BottleCap" + Stamp(g.centre), 0.5f, c =>
                {
                    Vector3[] rim = ring(High, 1.04f), top = ring(Top, 0.90f);
                    Loft(c, rim, top);
                    Lid(c, top, g.centre);
                    Lid(c, rim, g.centre + g.up * Top);
                });
            });
            Piece(item, "Cap", cap, Mat("Stone"));
            item.GetComponent<Handed>().Show(0);
            Grips(who, item, bends);
        }
    }
}
