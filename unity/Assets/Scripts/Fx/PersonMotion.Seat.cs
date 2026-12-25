using UnityEngine;

namespace HalfAware
{
    /// <summary>座って話す人の手と、足元が揺れた時の上体の傾き</summary>
    public sealed partial class PersonMotion
    {
        /// <summary>座った人が身振りで前腕を上げる度、手首を返す度、上腕を前へ出す度</summary>
        public const float SeatForearm = 21f, SeatWrist = 35f, SeatUpperArm = 4f;
        /// <summary>一回の話の中で座った人が身振りを打つ割合。立つ人のように重心や足は動かないので、立つ人（<see cref="HandShare"/>）より多くする</summary>
        public const float SeatShare = 0.9f;
        /// <summary>座った人が手を上げたまま保つこまの幅</summary>
        public const int SeatHoldLeast = 6, SeatHoldMost = 14;
        /// <summary>身振りを打ってよい座った腕。上腕が真下から離れてよい度と、前腕が真下から離れている幅。度</summary>
        public const float SeatUpperHang = 60f, SeatForeLeast = 40f, SeatForeMost = 115f;
        /// <summary>揺れで傾けきるまでの秒と、そこから戻るまでの秒</summary>
        public const float JoltIn = 0.25f, JoltOut = 0.8f;

        /// <summary>頭を渡していない人の、傾ける頭。話す・うなずく時だけ使う</summary>
        Transform talkSkull;
        Vector3 joltAxis;
        float jolted;

        /// <summary>肘掛けか腿に載せた腕か。持ち物のある腕と、演出が形を掛けた腕は使わない</summary>
        bool Rests(Transform upper, Transform lower, Transform hand)
        {
            if (upper == null || lower == null || hand == null) return false;
            var down = -body.up;
            var fore = Vector3.Angle(hand.position - lower.position, down);
            if (Vector3.Angle(lower.position - upper.position, down) > SeatUpperHang || fore < SeatForeLeast || fore > SeatForeMost) return false;
            if (Among(carriers, hand) || Among(ladenArms, upper)) return false;
            if (pose >= 0 && poseWeight > 0f && Among(posed, upper)) return false;
            return shift <= 0f || Moved || !Among(shifted, upper);
        }

        /// <summary>もう一つの構えへ移り切ってから、息と首の動きが戻るまでのこま</summary>
        const float MovedTicks = 6f;
        /// <summary>もう一つの構えへ移り切ったこま。<see cref="lifeClock"/> のこま</summary>
        int movedAt;

        /// <summary>もう一つの構えへ移り切っているか</summary>
        bool Moved { get { return shift >= 1f && shifted.Length > 0 && body != null; } }

        /// <summary>移り切った後に、息と首の動きを戻す割合。移っている間は構えの方が消していくので 1</summary>
        float MovedShare
        {
            get
            {
                if (!Moved) return 1f;
                movedAt = Mathf.Min(movedAt, lifeClock);
                return Mathf.Clamp01((lifeClock - movedAt) / MovedTicks);
            }
        }

        /// <summary>いま座っているか。立って始まり、後から椅子に掛けた人も含む</summary>
        bool Sits
        {
            get
            {
                if (!Moved) return seated;
                return lifeLegs.Length == 6 && Vector3.Angle(lifeLegs[1].position - lifeLegs[0].position, -body.up) > 45f;
            }
        }

        /// <summary>座った人の身振り。載せた手を前腕ごと持ち上げ、手首を外へ返す。腕を下ろした向きへは回さないので、腿や肘掛けへ入らない</summary>
        void SeatTalk(float w, float tap)
        {
            Transform upper = talkArms[handArm * 3], lower = talkArms[handArm * 3 + 1], hand = talkArms[handArm * 3 + 2];
            var up = body.up;
            Tilt(upper, -SeatUpperArm * w * alive, body.right);
            var fore = hand.position - lower.position;
            var lift = Vector3.Cross(fore, up);
            if (lift.sqrMagnitude < 1e-8f) return;
            Tilt(lower, (SeatForearm * w - TalkTap * tap) * alive, lift.normalized);
            // 右の手は外へ返すと前腕まわりに負へ回る
            var side = Vector3.Dot(upper.position - body.position, body.right) < 0f ? -1f : 1f;
            Tilt(hand, -side * SeatWrist * w * alive, (hand.position - lower.position).normalized);
        }

        /// <summary>足元が toward（ワールド）の方へ揺れた時の、上体の傾き。度。足は床に留まる。0 で戻る</summary>
        public void Jolt(float degrees, Vector3 toward)
        {
            toward.y = 0f;
            jolted = degrees;
            if (toward.sqrMagnitude > 1e-6f) joltAxis = Vector3.Cross(Vector3.up, toward.normalized);
        }

        /// <summary>揺れの傾きの割合。t は揺れ始めからの秒</summary>
        public static float JoltShare(float t)
        {
            if (t <= 0f) return 0f;
            return t < JoltIn ? Mathf.SmoothStep(0f, 1f, t / JoltIn) : 1f - Mathf.SmoothStep(0f, 1f, (t - JoltIn) / JoltOut);
        }

        void Jolting()
        {
            if (Mathf.Abs(jolted) > 1e-3f) Tilt(talkSpine, jolted, joltAxis);
        }
    }
}
