using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 手の向きと指の曲げを、指の指す向きと手の甲の向きで決める。
    /// 手のボーンの軸はモデルごとに違うので、軸ではなく指の付け根の位置から今の向きを測る。
    /// 裏返したモデル（片割れ）でも位置から測るので、right には見た目の右手かどうかを渡す
    /// </summary>
    public struct HandAim
    {
        public Transform hand;
        public Transform[] roots;
        public Transform[][] joints;
        public Transform[] thumb;
        public bool right;

        static readonly HumanBodyBones[] LeftFingers =
        {
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftMiddleProximal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftLittleProximal,
        };

        /// <summary>boneRight はボーンの名の左右、right は見た目の左右</summary>
        public static HandAim Of(Animator an, bool boneRight, bool right)
        {
            var shift = boneRight ? (int)HumanBodyBones.RightIndexProximal - (int)HumanBodyBones.LeftIndexProximal : 0;
            var a = new HandAim { right = right };
            a.hand = an.GetBoneTransform(boneRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            a.roots = new Transform[4];
            a.joints = new Transform[4][];
            for (var i = 0; i < 4; i++)
            {
                a.joints[i] = new Transform[3];
                for (var k = 0; k < 3; k++) a.joints[i][k] = an.GetBoneTransform((HumanBodyBones)((int)LeftFingers[i] + shift + k));
                a.roots[i] = a.joints[i][0];
            }
            a.thumb = new Transform[3];
            for (var k = 0; k < 3; k++) a.thumb[k] = an.GetBoneTransform((HumanBodyBones)((int)HumanBodyBones.LeftThumbProximal + shift + k));
            return a;
        }

        public bool Valid { get { return hand != null && roots != null && roots[0] != null && roots[1] != null && roots[3] != null; } }

        /// <summary>今の指の向きと手の甲の向き</summary>
        public void Read(out Vector3 fingers, out Vector3 back)
        {
            fingers = (roots[1].position - hand.position).normalized;
            var across = roots[0].position - roots[3].position;
            back = Vector3.Cross(fingers, across).normalized;
            if (right) back = -back;
        }

        /// <summary>指が fingers を指し、甲が back を向くように手を回す</summary>
        public void Turn(Vector3 fingers, Vector3 back, float weight)
        {
            if (!Valid || weight <= 0f) return;
            Vector3 f, b;
            Read(out f, out b);
            if (fingers.sqrMagnitude < 1e-6f || Vector3.Cross(fingers, back).sqrMagnitude < 1e-6f) return;
            var goal = Quaternion.LookRotation(fingers, back) * Quaternion.Inverse(Quaternion.LookRotation(f, b)) * hand.rotation;
            hand.rotation = Quaternion.Slerp(hand.rotation, goal, weight);
        }

        /// <summary>
        /// 曲がっている指を、手のひらの面に沿ってまっすぐ伸ばす。指どうしの開きは残す。
        /// <see cref="Curl"/> は今の曲がりへ重ねるので、立ちの動きで軽く握っている手を開いて見せる時に先に掛ける
        /// </summary>
        public void Open(float weight)
        {
            if (!Valid || weight <= 0f) return;
            Vector3 f, b;
            Read(out f, out b);
            for (var i = 0; i < 4; i++)
            {
                var turn = Quaternion.identity;
                for (var k = 0; k < 3; k++)
                {
                    var j = joints[i][k];
                    if (j == null) break;
                    if (k < 2)
                    {
                        if (joints[i][k + 1] == null) break;
                        var along = joints[i][k + 1].position - j.position;
                        var flat = Vector3.ProjectOnPlane(along, b);
                        if (flat.sqrMagnitude < 1e-10f) break;
                        turn = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(along, flat), weight);
                    }
                    // 先の節には先の点が無いので、中の節を伸ばした分だけ同じように伸ばす
                    j.rotation = turn * j.rotation;
                }
            }
        }

        /// <summary>指を手のひらの側へ曲げる。curl と grip（親指）は付け根の角度のおおよそのラジアン</summary>
        public void Curl(float curl, float grip, float weight)
        {
            if (!Valid || weight <= 0f) return;
            Vector3 f, b;
            Read(out f, out b);
            // 指の先が手のひら（-back）へ倒れる軸
            var axis = Vector3.Cross(f, -b).normalized;
            for (var i = 0; i < 4; i++)
                for (var k = 0; k < 3; k++)
                    Bend(joints[i][k], axis, curl * (1f + (i - 1) * 0.08f) * (k == 0 ? 0.9f : k == 1 ? 1.2f : 0.8f), weight);
            for (var k = 0; k < 3; k++) Bend(thumb[k], axis, grip * (k == 0 ? 0.4f : 0.6f), weight);
        }

        /// <summary>握る指の形。joints は四本の指の付け根・中・先の節を曲げる角（度）、thumb と tip は <see cref="Wrap"/> の二つの向き</summary>
        [System.Serializable]
        public struct Bends
        {
            public Vector3 joints, thumb, tip;
        }

        /// <summary>指を伸ばしてから、bends の角に曲げて親指を掛ける。立ちの動きの指の曲がりに左右されない</summary>
        public void Shape(Bends bends, float weight)
        {
            Open(weight);
            Hook(0, bends.joints, weight);
            Wrap(bends.thumb, bends.tip, weight);
        }

        /// <summary>人差し指を伸ばし、ほかの三本を折って、親指を中指の脇へ寄せる</summary>
        public void Point(float weight)
        {
            Open(weight);
            Hook(1, new Vector3(75f, 85f, 50f), weight);
            Wrap(new Vector3(0.35f, 0.70f, 0.60f), new Vector3(-0.35f, 0.75f, 0.55f), weight);
        }

        /// <summary>from 番目の指（0 が人差し指）から先を、付け根・中・先の節の角（度）だけ手のひらの側へ曲げる</summary>
        void Hook(int from, Vector3 degrees, float weight)
        {
            if (!Valid || weight <= 0f) return;
            Vector3 f, b;
            Read(out f, out b);
            var axis = Vector3.Cross(f, -b).normalized;
            for (var i = from; i < 4; i++)
                for (var k = 0; k < 3; k++) Bend(joints[i][k], axis, degrees[k] * Mathf.Deg2Rad, weight);
        }

        /// <summary>
        /// 親指を、相手の手や物へ回して掛ける。first は付け根から先の節まで、tip は先の節の向きで、どちらも手から見た値
        /// （x が親指の側、y が手のひらの側、z が指の向き）。
        /// <see cref="Curl"/> の親指は四本の指と同じ軸で倒れるだけなので、握り合う手では外へ伸びたまま残る
        /// </summary>
        public void Wrap(Vector3 first, Vector3 tip, float weight)
        {
            if (!Valid || weight <= 0f || thumb[0] == null || thumb[1] == null || thumb[2] == null) return;
            Vector3 f, b;
            Read(out f, out b);
            var side = Vector3.ProjectOnPlane(roots[0].position - roots[3].position, f).normalized;
            var goal = (side * first.x - b * first.y + f * first.z).normalized;
            var end = (side * tip.x - b * tip.y + f * tip.z).normalized;
            // 付け根は手のひらの肉の中にあるので、半分だけ寄せる
            Swing(thumb[0], thumb[1].position - thumb[0].position, goal, weight * 0.5f);
            Swing(thumb[1], thumb[2].position - thumb[1].position, goal, weight);
            // 先の節には先の点が無いので、手前の節と同じ向きに伸びているとみなす
            Swing(thumb[2], thumb[2].position - thumb[1].position, end, weight);
        }

        static void Swing(Transform t, Vector3 along, Vector3 goal, float weight)
        {
            if (along.sqrMagnitude < 1e-10f) return;
            t.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(along, goal), weight) * t.rotation;
        }

        static void Bend(Transform t, Vector3 axis, float radians, float weight)
        {
            if (t == null) return;
            t.rotation = Quaternion.AngleAxis(radians * Mathf.Rad2Deg * weight, axis) * t.rotation;
        }
    }
}
