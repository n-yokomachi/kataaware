using UnityEngine;

namespace HalfAware
{
    /// <summary>立って待つ人が、右手を卓の上の点へ伸ばし、少し留めてから元の構えへ戻す動き。物は動かさず、つまむ所だけを返す</summary>
    public sealed partial class PersonMotion
    {
        /// <summary>手が届かない時に、上体を前へ倒す上限。度</summary>
        public const float TakeLean = 20f;
        /// <summary>伸ばす途中と戻す途中で、手を卓の縁より上へ持ち上げる長さ。m</summary>
        const float TakeLift = 0.05f;
        /// <summary>伸ばし切っても残す、肘の曲がりの余り</summary>
        const float TakeSlack = 0.97f;
        /// <summary>つまむ指が下を向く角。度</summary>
        const float TakeDip = 35f;
        /// <summary>戻した後に相手の目を見ているこま数</summary>
        const int TakeAfter = 12;
        /// <summary>人差し指と親指でつまむ指の形</summary>
        static readonly HandAim.Bends TakeGrip = new HandAim.Bends { joints = new Vector3(38f, 38f, 18f), thumb = new Vector3(0.35f, 0.55f, 0.75f), tip = new Vector3(0.1f, 0.35f, 0.93f) };

        Transform pinch;
        HandAim takeHand;
        ArmReach.Rest takeRest;
        Vector3 takePoint;
        float takeBow;
        int takeTick = NoBeat, takeGo, takeHold;

        /// <summary>手を伸ばした割合。0 で構えのまま、1 で点に届いている。0 から上がり、留める間は 1 で、0 へ下がる</summary>
        public float Taking { get; private set; }
        /// <summary>腕が届かずに手前で止まる時の、つまむ所から点までの長さ。m。届く時は 0</summary>
        public float TakeShort { get; private set; }
        /// <summary>手を伸ばしているか、留めているか。戻す間は含まない</summary>
        bool Reaching { get { return pinch != null && takeTick >= 0 && takeTick < takeGo + takeHold; } }

        /// <summary>
        /// 右手をワールドの点 point へ seconds 秒で伸ばし、hold 秒留めて、seconds 秒で元の構えへ戻す。返すのは親指と人差し指の間のつまむ所。
        /// 腕が届かない分は上体を <see cref="TakeLean"/> 度まで前へ倒し、それでも届かなければ手前で止める（<see cref="TakeShort"/>）。
        /// 左手は構えに残す。伏せてある人、座っている人、一度きりの動きの途中の人、腕か手のボーンが無い人は動かず、null を返す。
        /// 伸ばし始めてから戻り切るまでにもう一度呼ぶと、新しい点は取らずに今の動きを続け、同じ物を返す
        /// </summary>
        public Transform TakeFrom(Vector3 point, float seconds = 0.5f, float hold = 0.25f)
        {
            if (!isActiveAndEnabled || Sits || act != null) return null;
            if (takeTick >= 0) return pinch;
            if (body == null || talkArms.Length != 6 || talkArms[0] == null || talkArms[1] == null || talkArms[2] == null) return null;
            FindSight();
            takeHand = HandAim.Of(animator, true, body.lossyScale.x > 0f);
            if (!takeHand.Valid) return null;
            if (pinch == null)
            {
                pinch = new GameObject("Pinch") { hideFlags = HideFlags.DontSave }.transform;
                pinch.SetParent(talkArms[2], false);
                foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    takeRest = ArmReach.RestOf(skin, talkArms[0], talkArms[1], talkArms[2]);
                    if (takeRest.valid) break;
                }
            }
            takePoint = point;
            takeGo = Mathf.Max(1, Mathf.RoundToInt(seconds * Fps));
            takeHold = Mathf.Max(0, Mathf.RoundToInt(hold * Fps));
            takeTick = 0;
            Taking = 0f;
            Measure();
            faceUntil = Mathf.Max(faceUntil, talkClock + takeGo * 2 + takeHold + TakeAfter);
            return pinch;
        }

        void DropTake()
        {
            takeTick = NoBeat;
            Taking = TakeShort = 0f;
        }

        void TickTake(int n)
        {
            if (takeTick < 0) return;
            // 一度に何こまも進んでも、届いたこまを飛ばさない
            takeTick = takeTick < takeGo ? Mathf.Min(takeTick + n, takeGo) : takeTick + n;
            var back = takeTick - takeGo - takeHold;
            Taking = Mathf.SmoothStep(0f, 1f, back <= 0 ? takeTick / (float)takeGo : 1f - back / (float)takeGo);
            if (back >= takeGo) takeTick = NoBeat;
        }

        /// <summary>伸ばし切った形を一度組んで、上体を倒す角と、点まで届かない長さを決める。ボーンは元へ戻す</summary>
        void Measure()
        {
            var bones = body.GetComponentsInChildren<Transform>(true);
            var was = System.Array.ConvertAll(bones, t => t.localRotation);
            for (takeBow = 0f; ; takeBow += 1f)
            {
                TakeShort = Extend(1f);
                for (var i = 0; i < bones.Length; i++) bones[i].localRotation = was[i];
                if (TakeShort <= 0f || takeBow >= TakeLean) break;
            }
        }

        /// <summary>伸ばす動きを、置いたばかりの構えへ重ねる</summary>
        void Take()
        {
            if (takeTick >= 0 && Taking > 0f) Extend(Taking);
        }

        /// <summary>w の割合だけ手を伸ばす。返すのは、伸ばし切った時に点まで届かない長さ</summary>
        float Extend(float w)
        {
            Transform upper = talkArms[0], lower = talkArms[1], hand = talkArms[2];
            // このボーンの組みでは腿が Spine の子なので、上体を倒した後に脚を元の形へ戻す
            var legs = lifeLegs.Length == 6;
            Vector3 leftAt = Vector3.zero, rightAt = Vector3.zero;
            Quaternion leftTurn = Quaternion.identity, rightTurn = Quaternion.identity;
            if (legs)
            {
                lifeLegs[0].GetPositionAndRotation(out leftAt, out leftTurn);
                lifeLegs[3].GetPositionAndRotation(out rightAt, out rightTurn);
            }
            ArmReach.Lean(animator, body, 0f, takeBow, 0f, w);
            if (legs)
            {
                lifeLegs[0].SetPositionAndRotation(leftAt, leftTurn);
                lifeLegs[3].SetPositionAndRotation(rightAt, rightTurn);
            }

            float fore, wrist;
            ArmReach.Twists(lower, hand, takeRest, out fore, out wrist);
            takeHand.Shape(TakeGrip, w);
            pinch.position = Between();

            // 手の向きは、肩から点への水平の向きに、指を下げた形
            var side = body.right * Mathf.Sign(body.lossyScale.x);
            var ahead = Vector3.ProjectOnPlane(takePoint - upper.position, Vector3.up).normalized;
            var across = Vector3.Cross(Vector3.up, ahead);
            var dip = Quaternion.AngleAxis(TakeDip, across);
            var start = hand.rotation;
            takeHand.Turn(dip * ahead, dip * Vector3.up, 1f);
            var turn = hand.rotation;
            var to = takePoint - (pinch.position - hand.position);
            hand.rotation = start;

            var far = to - upper.position;
            var most = (Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position)) * TakeSlack;
            var left = Mathf.Max(0f, far.magnitude - most);
            if (left > 0f) to -= far.normalized * left;
            var pole = upper.position + side * 0.25f - Vector3.up * 0.4f - ahead * 0.1f;
            ArmReach.Move(upper, lower, hand, to, turn, pole, w, TakeLift);
            ArmReach.UntwistFrom(lower, hand, takeRest, fore, wrist, ArmReach.TwistShare);
            return left;
        }

        /// <summary>親指の先と人差し指の先の間</summary>
        Vector3 Between()
        {
            Transform thumb = takeHand.thumb[2] != null ? takeHand.thumb[2] : takeHand.hand, finger = takeHand.joints[0][2] != null ? takeHand.joints[0][2] : takeHand.roots[0];
            var tips = 0.5f * (Tip(takeHand.thumb[1], thumb) + Tip(takeHand.joints[0][1], finger));
            return tips;
        }

        /// <summary>先の節には先の点が無いので、手前の節と同じ向きへ、その 8 割だけ伸びているとみなす</summary>
        static Vector3 Tip(Transform from, Transform last)
        {
            return from != null ? last.position + (last.position - from.position) * 0.8f : last.position;
        }
    }
}
