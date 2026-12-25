using UnityEngine;

namespace HalfAware
{
    /// <summary>手の置き所。どれも世界の値。pole は肘を寄せる向き（肩から）</summary>
    public struct HandHold
    {
        public Vector3 wrist;
        public Vector3 fingers;
        public Vector3 back;
        public Vector3 pole;
        /// <summary>四本の指と親指の曲げ。付け根の角度のおおよそのラジアン（<see cref="HandAim.Curl"/>）</summary>
        public float curl;
        public float grip;
        /// <summary>曲げる前に、動きの付けた指の曲がりを伸ばす強さ。0 なら今の曲がりへ重ねる（<see cref="HandAim.Open"/>）</summary>
        public float open;
        /// <summary>親指を回して掛ける強さと、手から見た付け根の向きと先の向き（<see cref="HandAim.Wrap"/>）。0 なら grip だけで曲げる</summary>
        public float wrap;
        public Vector3 thumb, tip;

        /// <summary>手首から手のひらの真ん中までと、手の芯から手のひらの面まで。m</summary>
        public const float PalmAhead = 0.085f, PalmDeep = 0.022f;

        /// <summary>手のひらの真ん中が palm に当たる置き所。fingers は指の向き、back は手の甲の向き</summary>
        public static HandHold Palm(Vector3 palm, Vector3 fingers, Vector3 back, Vector3 pole, float curl, float grip)
        {
            fingers = fingers.normalized;
            back = Vector3.ProjectOnPlane(back, fingers).normalized;
            return new HandHold { wrist = palm - fingers * PalmAhead + back * PalmDeep, fingers = fingers, back = back, pole = pole, curl = curl, grip = grip };
        }

        /// <summary>手のひらの真ん中</summary>
        public Vector3 PalmPoint { get { return wrist + fingers * PalmAhead - back * PalmDeep; } }

        public static HandHold Lerp(HandHold a, HandHold b, float k)
        {
            var turn = Quaternion.Slerp(Quaternion.LookRotation(a.fingers, a.back), Quaternion.LookRotation(b.fingers, b.back), k);
            return new HandHold
            {
                wrist = Vector3.Lerp(a.wrist, b.wrist, k),
                fingers = turn * Vector3.forward,
                back = turn * Vector3.up,
                pole = Vector3.Slerp(a.pole, b.pole, k),
                curl = Mathf.Lerp(a.curl, b.curl, k),
                grip = Mathf.Lerp(a.grip, b.grip, k),
                open = Mathf.Lerp(a.open, b.open, k),
                wrap = Mathf.Lerp(a.wrap, b.wrap, k),
                // 片方だけが親指を掛ける時は、その向きのまま強さだけを変える
                thumb = a.wrap <= 0f ? b.thumb : b.wrap <= 0f ? a.thumb : Vector3.Lerp(a.thumb, b.thumb, k),
                tip = a.wrap <= 0f ? b.tip : b.wrap <= 0f ? a.tip : Vector3.Lerp(a.tip, b.tip, k),
            };
        }
    }

    /// <summary>
    /// 動きの置いた骨の上から、片腕を狙った置き所（<see cref="HandHold"/>）へ寄せる。上腕と前腕は <see cref="ArmReach"/>、手の向きと指は <see cref="HandAim"/>。
    ///
    /// 今の骨の形に重ねて回すので、**骨が置き直された後に一度だけ**掛ける（<see cref="PersonMotion"/> の人はこま（<see cref="PersonMotion.Ticks"/>）が替わった時、
    /// 座った形（<see cref="SeatedPose"/>）の人は毎フレーム）。
    ///
    /// 左右は見た目で呼ぶ。根の x を裏返した模型（片割れ）では骨の名の左右が逆になるので、組み立てる時に入れ替える
    /// </summary>
    public sealed class HandGuide
    {
        readonly Transform upper, lower, hand;
        readonly HandAim aim;
        readonly ArmReach.Rest rest;

        public HandGuide(Animator an, bool right)
        {
            var mirrored = an.transform.lossyScale.x < 0f;
            var bone = right != mirrored;
            upper = an.GetBoneTransform(bone ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm);
            lower = an.GetBoneTransform(bone ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm);
            hand = an.GetBoneTransform(bone ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand);
            aim = HandAim.Of(an, bone, right);
            rest = ArmReach.RestOf(SkinPoint.BodyOf(an), upper, lower, hand);
        }

        /// <summary>手の骨</summary>
        public Transform Hand { get { return hand; } }

        /// <summary>今の手のひらの真ん中と、指の向き、甲の向き</summary>
        public void Read(out Vector3 palm, out Vector3 fingers, out Vector3 back)
        {
            aim.Read(out fingers, out back);
            palm = hand.position + fingers * HandHold.PalmAhead - back * HandHold.PalmDeep;
        }

        /// <summary>
        /// 置き所の手首が、腕の届く所からどれだけ外にあるか。m。負なら余っている。
        /// 伸ばしきった腕は棒に見えるので、腕の長さの 95 % を届く所とみなす
        /// </summary>
        public float Short(HandHold to)
        {
            if (upper == null || lower == null || hand == null) return 0f;
            var length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            return Vector3.Distance(upper.position, to.wrist) - length * 0.95f;
        }

        /// <summary>置き所へ weight（0〜1）だけ寄せる</summary>
        public void Apply(HandHold to, float weight)
        {
            if (weight <= 0f || upper == null || lower == null || hand == null) return;
            float forearm, wrist;
            ArmReach.Twists(lower, hand, rest, out forearm, out wrist);
            ArmReach.Solve(upper, lower, hand, to.wrist, upper.position + to.pole, weight);
            aim.Turn(to.fingers, to.back, weight);
            ArmReach.UntwistFrom(lower, hand, rest, forearm, wrist, ArmReach.TwistShare);
            aim.Open(weight * to.open);
            aim.Curl(to.curl, to.grip, weight);
            aim.Wrap(to.thumb, to.tip, weight * to.wrap);
        }

        Quaternion upperWas, lowerWas, handWas;
        bool calmed;

        /// <summary>
        /// 腕が一こまで回る角を抑える。frame は体の向き、upperMost・lowerMost・handMost は上腕（体から見て）・前腕・手首の上限（度）。
        /// 置き所が一こまで遠くへ替わっても、腕は何こまかかけて追いつく。追いついていれば true。
        /// 腕を寄せ終えた後に、こまごとに一度だけ呼ぶ
        /// </summary>
        public bool Calm(Quaternion frame, float upperMost, float lowerMost, float handMost)
        {
            if (upper == null || lower == null || hand == null) return true;
            var back = Quaternion.Inverse(frame);
            var there = true;
            if (calmed)
            {
                Quaternion u = back * upper.rotation, l = lower.localRotation, h = hand.localRotation;
                there = Quaternion.Angle(upperWas, u) <= upperMost && Quaternion.Angle(lowerWas, l) <= lowerMost && Quaternion.Angle(handWas, h) <= handMost;
                if (!there)
                {
                    upper.rotation = frame * Quaternion.RotateTowards(upperWas, u, upperMost);
                    lower.localRotation = Quaternion.RotateTowards(lowerWas, l, lowerMost);
                    hand.localRotation = Quaternion.RotateTowards(handWas, h, handMost);
                }
            }
            upperWas = back * upper.rotation;
            lowerWas = lower.localRotation;
            handWas = hand.localRotation;
            calmed = true;
            return there;
        }

        /// <summary>次の <see cref="Calm"/> は前の形に縛られない。画が切り替わって、離れた形へ一度に移る時に呼ぶ</summary>
        public void Forget() { calmed = false; }

        /// <summary>肩（上腕の付け根）の今の所と、伸ばしきらずに届く長さ（<see cref="Short"/> と同じ、腕の 95 %）</summary>
        public Vector3 Shoulder { get { return upper.position; } }
        public float Span { get { return (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)) * 0.95f; } }

        /// <summary>
        /// 歩く動きの腕の振りを、share（0〜1）だけ弱める。上腕の前後の振れと肘の曲がりを、体の脇に下げた形へ寄せる。
        /// ahead は体の前の向き。数歩しか歩かない所で動きのまま振ると、前腕が水平近くまで上がって腕を広げて見える
        /// </summary>
        public void Soften(Vector3 ahead, float share) { Soften(upper, lower, hand, ahead, share); }

        /// <summary><see cref="Soften(Vector3, float)"/> の中身。骨だけで動かす</summary>
        public static void Soften(Transform upper, Transform lower, Transform hand, Vector3 ahead, float share)
        {
            if (share <= 0f || upper == null || lower == null || hand == null) return;
            var arm = (lower.position - upper.position).normalized;
            var across = Vector3.Cross(Vector3.up, ahead);
            var swing = Mathf.Atan2(Vector3.Dot(arm, ahead), -arm.y) * Mathf.Rad2Deg;
            upper.rotation = Quaternion.AngleAxis(swing * share, across) * upper.rotation;
            arm = (lower.position - upper.position).normalized;
            var fore = (hand.position - lower.position).normalized;
            var bent = Vector3.Angle(arm, fore) - ElbowRest;
            if (bent > 0f) lower.rotation = Quaternion.FromToRotation(fore, Vector3.RotateTowards(fore, arm, bent * share * Mathf.Deg2Rad, 0f)) * lower.rotation;
        }

        /// <summary>下げた腕の、肘の自然な曲がり。度</summary>
        const float ElbowRest = 8f;

        /// <summary>前かがみ（axis まわりに degrees 度）で一緒に傾いた腕を、肩から戻す</summary>
        public void Hang(Vector3 axis, float degrees)
        {
            if (upper != null) upper.rotation = Quaternion.AngleAxis(-degrees, axis) * upper.rotation;
        }
    }
}
