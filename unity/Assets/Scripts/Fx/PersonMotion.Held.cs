using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 腕を組む・手を前で組むなど、胸から上を据えた形で立つ人（路地の買い手）の、話す時の身振り。
    /// 据えた形は胸から上のボーンを絶対の向きで書くので、息も手の身振りも消えて頭だけが動く。
    /// 形を崩さないように、胸を少し起こし、両腕を左右の軸で一緒に回して、組んだ手を持ち上げて戻す
    /// </summary>
    public sealed partial class PersonMotion
    {
        /// <summary>胸を起こす度と、組んだ手を持ち上げる長さ（m）、腕を回す度の上限</summary>
        public const float HeldChest = 2.5f, HeldRise = 0.03f, HeldMost = 9f;
        /// <summary>前腕が体の前を横切っている（腕組み）とみなす、前腕の向きの左右の成分</summary>
        const float HeldAcross = 0.6f;
        /// <summary><see cref="handArm"/> の値。両腕を一緒に動かす</summary>
        const int HeldArms = -3;

        /// <summary>胸から上を据えた形で立っているか。頭を組み立てで渡していない人だけ</summary>
        bool Holds
        {
            get
            {
                if (head != null || Sits || body == null || pose < 0 || poseWeight < 1f || talkSkull == null || talkArms.Length != 6 || carried.Length > 0) return false;
                return System.Array.IndexOf(posed, talkSkull) >= 0 && System.Array.IndexOf(posed, talkArms[0]) >= 0 && System.Array.IndexOf(posed, talkArms[3]) >= 0;
            }
        }

        /// <summary>
        /// 据えた形が消した息、頭の揺れ、重心の移りを、形の効きの分だけ掛け直す。
        /// 掛け直さないと、話していない間は瞬きのほかに何も動かず、固まって見える。
        /// 組んだ腕は胸に付いて動くので、手は離れない
        /// </summary>
        void HeldLife()
        {
            if (pose < 0 || poseWeight <= 0f || body == null || act != null || carried.Length > 0 || Sits) return;
            if (lifeHips == null || talkSkull == null || talkArms.Length != 6) return;
            if (System.Array.IndexOf(posed, talkSkull) < 0 || System.Array.IndexOf(posed, talkArms[0]) < 0 || System.Array.IndexOf(posed, talkArms[3]) < 0) return;
            var w = alive * life * MovedShare * poseWeight;
            if (w <= 0f) return;
            if (swaying) Swaying(w * (shifted.Length > 0 ? 1f - shift : 1f));
            Breathing(w);
        }

        void HeldTalk()
        {
            var t = talkClock - handStart;
            if (handArm != HeldArms || t < 0 || t >= HandUp + handHold + HandBack || act != null || !Holds) return;
            var w = Beat(t <= HandUp ? t : Mathf.Max(HandUp, t - handHold), HandUp, HandBack) * alive;
            var right = body.right;
            Tilt(posed[0], -HeldChest * w, right);
            // 腕組みは前腕と手が互いの腕に挟まれているので肩から、手を前で組む人は肘から回す
            var fore = (talkArms[2].position - talkArms[1].position).normalized;
            var from = Mathf.Abs(Vector3.Dot(fore, right)) > HeldAcross ? 0 : 1;
            var pivot = (talkArms[from].position + talkArms[from + 3].position) * 0.5f;
            var hands = (talkArms[2].position + talkArms[5].position) * 0.5f;
            var ahead = Vector3.Dot(hands - pivot, body.forward);
            var turn = HeldTurn(ahead / Mathf.Max(1e-3f, Mathf.Abs(body.lossyScale.y))) * w;
            Tilt(talkArms[from], -turn, right);
            Tilt(talkArms[from + 3], -turn, right);
        }

        /// <summary>回す所から前へ ahead m の所にある手を、<see cref="HeldRise"/> だけ持ち上げる度</summary>
        public static float HeldTurn(float ahead)
        {
            if (ahead <= HeldRise) return HeldMost;
            return Mathf.Min(HeldMost, Mathf.Asin(HeldRise / ahead) * Mathf.Rad2Deg);
        }
    }
}
