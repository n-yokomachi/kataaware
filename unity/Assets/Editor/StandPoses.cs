using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 立ち方の部品。立ちの動きの頭の一こまで立たせた体を、片足に重心を移した脚や、ポケットに入れた手へ曲げる。
    /// 場面 4 の記憶の人（<c>BuildDive.FigurePosture</c>）と場面 2 の買い手（<see cref="BuildAlleyCrowd.Apply"/>）が使う。
    ///
    /// 模型は原点で +z を向いている前提。side は本人の左右ではなく x の正負で渡す（模型には左右のボーンが鏡に入った物がある）。
    /// 長さは肩から手首までの腕の長さに比べて決めるので、子どもにもそのまま使える
    /// </summary>
    public static class StandPoses
    {
        /// <summary>大人の腕の長さ（肩から手首まで、m）。下の寸法はこの腕での値</summary>
        const float AdultArm = 0.52f;

        /// <summary>x が side の側にあるのは、模型の左のボーンか</summary>
        static bool IsLeft(Animator an, float side)
        {
            return an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position.x * side > 0f;
        }

        static Transform Shoulder(Animator an, bool left) { return an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm); }
        static Transform Elbow(Animator an, bool left) { return an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm); }
        static Transform Hand(Animator an, bool left) { return an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand); }

        /// <summary>この体の寸法の比。腕の長さで見る</summary>
        static float Span(Animator an)
        {
            var arm = Vector3.Distance(Shoulder(an, true).position, Elbow(an, true).position) + Vector3.Distance(Elbow(an, true).position, Hand(an, true).position);
            return arm / AdultArm;
        }

        static void Turn(Animator an, HumanBodyBones bone, Vector3 axis, float degrees)
        {
            var t = an.GetBoneTransform(bone);
            if (t != null) t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        /// <summary>
        /// side の側の脚に重心を移す。支える足を腰の下へ寄せ、反対の足を外と前へ出して膝を緩める。
        /// 腰は支える側が高くなるよう tilt 度傾け、背骨で戻して肩を反対へ少し下げる。
        /// Rocketbox（Biped）は腿が背骨の一つ目の子なので、脚は背骨を曲げた後に足首の行き先へ解く。
        /// 根の位置は変えない
        /// </summary>
        public static void Weight(Animator an, float side, float tilt = 6f, float apart = 0.06f, float ahead = 0.08f, float toe = 16f)
        {
            var k = Span(an);
            var legs = new[]
            {
                new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot },
                new[] { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot },
            };
            var ankles = new Vector3[2];
            var feet = new Quaternion[2];
            for (var i = 0; i < 2; i++)
            {
                ankles[i] = an.GetBoneTransform(legs[i][2]).position;
                feet[i] = an.GetBoneTransform(legs[i][2]).rotation;
            }
            Turn(an, HumanBodyBones.Hips, Vector3.forward, side * tilt);
            Turn(an, HumanBodyBones.Spine, Vector3.forward, -side * tilt * 1.6f);
            for (var i = 0; i < 2; i++)
            {
                var s = ankles[i].x < 0f ? -1f : 1f;
                var bears = s * side > 0f;
                var at = ankles[i];
                at.x += bears ? -s * 0.035f * k : s * apart * k;
                if (!bears) at.z += ahead * k;
                var knee = at + new Vector3(bears ? 0f : s * 0.12f, 0.5f, 1.2f);
                ArmReach.Solve(an.GetBoneTransform(legs[i][0]), an.GetBoneTransform(legs[i][1]), an.GetBoneTransform(legs[i][2]), at, knee, 1f);
                an.GetBoneTransform(legs[i][2]).rotation = Quaternion.AngleAxis(bears ? 0f : s * toe, Vector3.up) * feet[i];
            }
        }

        /// <summary>
        /// 両足を肩の幅に開いて、膝は伸ばしたまま立つ。根の位置は変えない
        /// </summary>
        public static void Wide(Animator an, float apart = 0.05f)
        {
            var k = Span(an);
            foreach (var leg in new[]
            {
                new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot },
                new[] { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot },
            })
            {
                var foot = an.GetBoneTransform(leg[2]);
                var at = foot.position;
                var keep = foot.rotation;
                var s = at.x < 0f ? -1f : 1f;
                at.x += s * apart * k;
                ArmReach.Solve(an.GetBoneTransform(leg[0]), an.GetBoneTransform(leg[1]), foot, at, at + new Vector3(0f, 0.5f, 1.2f), 1f);
                foot.rotation = Quaternion.AngleAxis(s * 8f, Vector3.up) * keep;
            }
        }

        /// <summary>
        /// side の側の手をズボンのポケットへ入れる。手首は腿の付け根の外の布の面、指は布の中を下へ向けて、手首から先を布に隠す。
        /// 肘は外の後ろへ逃がす。
        ///
        /// 腿の太さと上着の形が人ごとに違うので、手首の置き場と指の向きは決め打ちにせず（高さだけは、肘が曲がって見える所に限る）、
        /// 外・斜め前・前・後ろから見て、布に隠れない手の皮の点と、布に隠れる前腕の皮の点の合わせていちばん少ない組を探す
        /// </summary>
        public static void Pocket(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var left = IsLeft(an, side);
            var hip = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg).position;
            float wide;
            Edge(an, skin, side, hip.y - 0.03f * k, 0.05f * k, hip.z + 0.02f * k, 0.06f * k, out wide);
            var pole = Shoulder(an, left).position + new Vector3(side * 0.55f, -0.30f, -0.45f) * k;
            var chain = new[] { Shoulder(an, left), Elbow(an, left), Hand(an, left) };
            var was = new[] { chain[0].rotation, chain[1].rotation, chain[2].rotation };

            // 布: 手の届く高さの、side の側の体の皮
            var cloth = new System.Collections.Generic.List<Vector3>();
            var bones = skin.bones;
            var weights = skin.sharedMesh.boneWeights;
            var hands = new System.Collections.Generic.List<int>();
            var fores = new System.Collections.Generic.List<int>();
            var tmp = new Mesh();
            var views = new[] { new Vector3(side, 0f, 0f), new Vector3(side, 0f, 1f).normalized, Vector3.forward, new Vector3(side, 0f, -1f).normalized };
            var best = float.MaxValue;
            Vector3 bestWrist = Vector3.zero, bestFingers = Vector3.down;
            try
            {
                skin.BakeMesh(tmp, true);
                var at = skin.transform.localToWorldMatrix;
                var v = tmp.vertices;
                var near = new System.Collections.Generic.HashSet<int>();
                for (var i = 0; i < v.Length; i++)
                {
                    var bone = bones[weights[i].boneIndex0];
                    if (bone.IsChildOf(chain[2])) { hands.Add(i); continue; }
                    if (bone.IsChildOf(chain[1])) { fores.Add(i); continue; }
                    if (bone.IsChildOf(chain[0])) continue;
                    var p = at.MultiplyPoint3x4(v[i]);
                    if (p.x * side < 0f || p.y > hip.y + 0.25f * k || p.y < hip.y - 0.30f * k) continue;
                    near.Add(i);
                }
                var tris = tmp.triangles;
                for (var i = 0; i < tris.Length; i += 3)
                {
                    if (!near.Contains(tris[i]) || !near.Contains(tris[i + 1]) || !near.Contains(tris[i + 2])) continue;
                    for (var q = 0; q < 3; q++) cloth.Add(at.MultiplyPoint3x4(v[tris[i + q]]));
                }
                foreach (var up in new[] { 0.08f, 0.06f, 0.04f })
                    foreach (var inset in new[] { 0.005f, 0.020f, 0.035f, 0.050f, 0.065f })
                        foreach (var ahead in new[] { 0f, 0.015f, 0.03f })
                            foreach (var tuck in new[] { 0.05f, 0.25f, 0.45f })
                                foreach (var reach in new[] { -0.05f, 0.15f, 0.35f })
                                {
                                    for (var i = 0; i < 3; i++) chain[i].rotation = was[i];
                                    var wrist = new Vector3(side * (wide - inset * k), hip.y + up * k, hip.z + ahead * k);
                                    var fingers = new Vector3(-side * tuck, -1f, reach);
                                    BodyPoser.Arm(an, left, wrist, pole, fingers, new Vector3(-side, -0.3f, 0f));
                                    skin.BakeMesh(tmp, true);
                                    v = tmp.vertices;
                                    var cost = Seen(v, at, hands, cloth, views, wrist, 0.015f * k, false, 1f, 0f, best);
                                    cost = Seen(v, at, fores, cloth, views, wrist, 0.04f * k, true, 0.4f, cost, best);
                                    if (cost >= best) continue;
                                    best = cost;
                                    bestWrist = wrist;
                                    bestFingers = fingers;
                                }
            }
            finally
            {
                Object.DestroyImmediate(tmp);
            }
            for (var i = 0; i < 3; i++) chain[i].rotation = was[i];
            BodyPoser.Arm(an, left, bestWrist, pole, bestFingers, new Vector3(-side, -0.3f, 0f));
        }

        /// <summary>
        /// 手首から margin より先の皮の点を views の側から見て、布に隠れていない（hidden なら隠れている）点の数に weight を掛けて sum へ加える。
        /// most を越えたら打ち切る
        /// </summary>
        static float Seen(Vector3[] v, Matrix4x4 at, System.Collections.Generic.List<int> of, System.Collections.Generic.List<Vector3> cloth, Vector3[] views, Vector3 wrist, float margin, bool hidden, float weight, float sum, float most)
        {
            foreach (var i in of)
            {
                var p = at.MultiplyPoint3x4(v[i]);
                if ((p - wrist).magnitude < margin) continue;
                foreach (var d in views)
                {
                    if (Covered(p, d, cloth) == hidden) sum += weight;
                    if (sum > most) return sum;
                }
            }
            return sum;
        }

        /// <summary>p から d の向きに布のポリゴンがあるか</summary>
        static bool Covered(Vector3 p, Vector3 d, System.Collections.Generic.List<Vector3> cloth)
        {
            for (var i = 0; i < cloth.Count; i += 3)
            {
                var e1 = cloth[i + 1] - cloth[i];
                var e2 = cloth[i + 2] - cloth[i];
                var h = Vector3.Cross(d, e2);
                var det = Vector3.Dot(e1, h);
                if (det > -1e-10f && det < 1e-10f) continue;
                var q = p - cloth[i];
                var a = Vector3.Dot(q, h) / det;
                if (a < 0f || a > 1f) continue;
                var c = Vector3.Cross(q, e1);
                var b = Vector3.Dot(d, c) / det;
                if (b < 0f || a + b > 1f) continue;
                if (Vector3.Dot(e2, c) / det > 0.001f) return true;
            }
            return false;
        }

        /// <summary>
        /// side の側の手を腰に当てる。手首を腰骨の上の外に、指を前の内へ向け、肘を真横へ張る
        /// </summary>
        public static void OnHip(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var left = IsLeft(an, side);
            var hips = an.GetBoneTransform(HumanBodyBones.Hips).position;
            var y = hips.y + 0.10f * k;
            float wide;
            Edge(an, skin, side, y, 0.03f * k, hips.z, 0.06f * k, out wide);
            var wrist = new Vector3(side * (wide + 0.035f * k), y + 0.01f * k, hips.z - 0.025f * k);
            var pole = Shoulder(an, left).position + new Vector3(side * 0.60f, -0.25f, -0.12f) * k;
            BodyPoser.Arm(an, left, wrist, pole, new Vector3(-side * 0.35f, -0.35f, 1f), new Vector3(-side, 0f, -0.35f));
        }

        /// <summary>
        /// side の側の腕を腹の前に回して、下ろした反対の腕の肘を軽く抱える。反対の腕は下ろしたまま
        /// </summary>
        public static void Across(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var left = IsLeft(an, side);
            var other = Elbow(an, !left).position;
            var y = other.y - 0.005f * k;
            var front = Front(skin, an, y, 0.05f * k, 0.10f * k);
            var wrist = new Vector3(-side * (Mathf.Abs(other.x) - 0.105f * k), y, Mathf.Max(front + 0.035f * k, other.z + 0.055f * k));
            var pole = Shoulder(an, left).position + new Vector3(side * 0.25f, -0.50f, 0.02f) * k;
            BodyPoser.Arm(an, left, wrist, pole, new Vector3(-side, 0f, -0.35f), new Vector3(0f, -0.15f, -1f));
        }

        /// <summary>
        /// 両手を体の前の低い所で重ねる。side の側の手が上（前）。手首は腿の付け根の少し上で、腹の皮の前
        /// </summary>
        public static void Folded(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var hip = (an.GetBoneTransform(HumanBodyBones.LeftUpperLeg).position + an.GetBoneTransform(HumanBodyBones.RightUpperLeg).position) * 0.5f;
            var y = hip.y + 0.06f * k;
            var front = Front(skin, an, y - 0.03f * k, 0.09f * k, 0.12f * k);
            foreach (var s in new[] { -side, side })
            {
                var left = IsLeft(an, s);
                var over = s == side;
                var wrist = new Vector3(s * 0.075f * k, y + (over ? 0.012f : 0f) * k, front + (over ? 0.052f : 0.022f) * k);
                var pole = Shoulder(an, left).position + new Vector3(s * 0.45f, -0.35f, -0.10f) * k;
                BodyPoser.Arm(an, left, wrist, pole, new Vector3(-s, -0.62f, 0.05f), new Vector3(0f, 0f, -1f));
            }
        }

        /// <summary>side の側の手を上着の前の合わせに添える。前腕を腹の前へ上げ、指で合わせを軽く押さえる</summary>
        public static void OnFront(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var left = IsLeft(an, side);
            var y = Elbow(an, left).position.y - 0.01f * k;
            var front = Front(skin, an, y, 0.05f * k, 0.12f * k);
            var wrist = new Vector3(side * 0.095f * k, y, front + 0.030f * k);
            var pole = Shoulder(an, left).position + new Vector3(side * 0.40f, -0.45f, -0.15f) * k;
            BodyPoser.Arm(an, left, wrist, pole, new Vector3(-side, 0.10f, 0f), new Vector3(0f, 0f, -1f));
        }

        /// <summary>side の側の手だけを腰の後ろへ回す</summary>
        public static void Behind(Animator an, SkinnedMeshRenderer skin, float side)
        {
            var k = Span(an);
            var left = IsLeft(an, side);
            var y = an.GetBoneTransform(HumanBodyBones.Hips).position.y + 0.12f * k;
            var back = -Front(skin, an, y, 0.05f * k, 0.15f * k, true);
            var pole = new Vector3(side * 0.45f, Elbow(an, left).position.y, back - 0.35f);
            BodyPoser.Arm(an, left, new Vector3(side * 0.05f, y, back - 0.05f), pole, new Vector3(-side * 0.6f, -0.6f, -0.2f), Vector3.forward);
        }

        /// <summary>
        /// 両腕を体の脇へ力を抜いて下ろす（子どもの立ち方）。front の側の腕を前へ、反対を少し後ろへ振り、肘の曲げと手首の向きも変える。
        /// 立ちの動きの腕の開きは体ごとに違うので、角度を加えずに、体の線（首から腰）からの向きで決める
        /// </summary>
        public static void Loose(Animator an, float front)
        {
            var down = (an.GetBoneTransform(HumanBodyBones.Hips).position - an.GetBoneTransform(HumanBodyBones.Neck).position).normalized;
            foreach (var s in new[] { -1f, 1f })
            {
                var left = IsLeft(an, s);
                var ahead = s == front;
                var upper = Shoulder(an, left);
                var lower = Elbow(an, left);
                var hand = Hand(an, left);
                // 上腕は外へ away 度、前へ swing 度。前腕はそこから前へ bend 度曲げて、わずかに内へ入れる
                var away = ahead ? 8f : 9.5f;
                var swing = ahead ? 7f : -4f;
                var bend = ahead ? 18f : 12f;
                var arm = Lean(down, s * away, swing);
                upper.rotation = Quaternion.FromToRotation(lower.position - upper.position, arm) * upper.rotation;
                var fore = Lean(down, s * (away - 4f), swing + bend);
                lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, fore) * lower.rotation;
                hand.rotation = Quaternion.AngleAxis(s * (ahead ? -14f : 6f), fore) * hand.rotation;
            }
        }

        /// <summary>下の向き down を、+x へ side 度、+z へ ahead 度だけ振った向き</summary>
        static Vector3 Lean(Vector3 down, float side, float ahead)
        {
            return Quaternion.AngleAxis(-ahead, Vector3.right) * Quaternion.AngleAxis(side, Vector3.forward) * down;
        }

        // ---- 体の面 ------------------------------------------------------------------

        /// <summary>
        /// 高さ y（±band）、前後 z（±deep）の、side の側の体の外の面（中心からの幅）。
        /// 腕と手の皮は体の面ではないので、いちばん重みの大きいボーンが腕の皮は除く
        /// </summary>
        static void Edge(Animator an, SkinnedMeshRenderer skin, float side, float y, float band, float z, float deep, out float wide)
        {
            wide = 0f;
            foreach (var p in Trunk(an, skin))
            {
                if (Mathf.Abs(p.y - y) > band || Mathf.Abs(p.z - z) > deep) continue;
                wide = Mathf.Max(wide, p.x * side);
            }
            if (wide <= 0f) wide = 0.15f * Span(an);
        }

        /// <summary>高さ y（±band）、中心から ±half の、体の前の面の z。back なら後ろの面の -z</summary>
        static float Front(SkinnedMeshRenderer skin, Animator an, float y, float band, float half, bool back = false)
        {
            var most = float.MinValue;
            foreach (var p in Trunk(an, skin))
            {
                if (Mathf.Abs(p.y - y) > band || Mathf.Abs(p.x) > half) continue;
                most = Mathf.Max(most, back ? -p.z : p.z);
            }
            return most > float.MinValue ? most : 0.12f * Span(an);
        }

        /// <summary>腕と手を除いた、皮の頂点の今の位置</summary>
        static System.Collections.Generic.List<Vector3> Trunk(Animator an, SkinnedMeshRenderer skin)
        {
            var list = new System.Collections.Generic.List<Vector3>();
            var bones = skin.bones;
            var limb = new bool[bones.Length];
            var arms = new[] { an.GetBoneTransform(HumanBodyBones.LeftUpperArm), an.GetBoneTransform(HumanBodyBones.RightUpperArm) };
            for (var i = 0; i < bones.Length; i++)
                limb[i] = bones[i] != null && (bones[i].IsChildOf(arms[0]) || bones[i].IsChildOf(arms[1]));
            var weights = skin.sharedMesh.boneWeights;
            var tmp = new Mesh();
            try
            {
                skin.BakeMesh(tmp, true);
                var at = skin.transform.localToWorldMatrix;
                var v = tmp.vertices;
                for (var i = 0; i < v.Length; i++)
                    if (!limb[weights[i].boneIndex0]) list.Add(at.MultiplyPoint3x4(v[i]));
            }
            finally
            {
                Object.DestroyImmediate(tmp);
            }
            return list;
        }
    }
}
