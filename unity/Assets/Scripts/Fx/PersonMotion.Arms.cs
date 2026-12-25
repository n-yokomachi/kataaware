using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 歩く人の腕の振り。動きのまま振ると、肘の伸びた腕が前へ突き出て見える人がいる。前へ振る角を抑え、前へ出た時は肘を軽く曲げる。
    /// 歩き出す時と止まる時は、腕だけ数こまかけて次の形へ移す
    /// </summary>
    public sealed partial class PersonMotion
    {
        /// <summary>前と後ろへ振る角の上限と、抑え始める角。体の縦の線から測る。度</summary>
        public const float SwingAhead = 21f, SwingBehind = 26f, SwingEasy = 10f;
        /// <summary>前へ振り切った時の肘の曲げの下と上。度</summary>
        public const float ElbowAheadLeast = 18f, ElbowAheadMost = 28f;
        /// <summary>止まる時と歩き出す時に、腕を次の形へ移すこま</summary>
        public const int ArmRestTicks = 5, ArmStartTicks = 3;

        /// <summary>歩いている間に上腕が1こまで回る上限。度。動きの継ぎ目で腕が跳ねない</summary>
        public const float ArmTurnPerTick = 22f;

        readonly Transform[] swingArms = new Transform[6];
        readonly Quaternion[] armsWere = new Quaternion[4], armsFrom = new Quaternion[4];
        Animator swingOf;
        int armsTick = -9, armsLeft, armsSpan = 1;
        bool armsWalked;

        /// <summary>前後へ振った角 angle（前が正。度）を、上限の手前からなだらかに抑えた角</summary>
        public static float SwingOf(float angle)
        {
            var most = angle > 0f ? SwingAhead : SwingBehind;
            var size = Mathf.Abs(angle);
            if (size <= SwingEasy) return angle;
            var room = most - SwingEasy;
            return Mathf.Sign(angle) * (SwingEasy + room * (1f - Mathf.Exp((SwingEasy - size) / room)));
        }

        /// <summary>上腕が前へ swing 度ある時の肘の曲げ。今の曲げ bend を、前へ出ているほど狭い範囲へ収める</summary>
        public static float ElbowOf(float bend, float swing)
        {
            var k = Mathf.Clamp01(swing / (SwingAhead * 0.8f));
            return Mathf.Clamp(bend, Mathf.Lerp(0f, ElbowAheadLeast, k), Mathf.Lerp(150f, ElbowAheadMost, k));
        }

        void Swinging()
        {
            if (body == null || animator == null) return;
            if (swingOf != animator)
            {
                swingOf = animator;
                swingArms[0] = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                swingArms[1] = animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
                swingArms[2] = animator.GetBoneTransform(HumanBodyBones.RightHand);
                swingArms[3] = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                swingArms[4] = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm);
                swingArms[5] = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            }
            var walks = gait == Gait.Walk && act == null;
            var follows = ticks == armsTick + 1 && act == null;
            if (!follows) armsLeft = 0;
            else if (walks != armsWalked && gait != Gait.Run)
            {
                armsSpan = (walks ? ArmStartTicks : ArmRestTicks) + 1;
                armsLeft = armsSpan;
                for (var i = 0; i < 4; i++) armsFrom[i] = armsWere[i];
            }
            if (armsLeft > 0) armsLeft = Mathf.Max(0, armsLeft - Mathf.Max(1, turnTicks));
            for (var i = 0; i < 2; i++)
            {
                Transform upper = swingArms[i * 3], lower = swingArms[i * 3 + 1], hand = swingArms[i * 3 + 2];
                if (upper == null || lower == null || hand == null || Among(carriers, hand) || System.Array.IndexOf(held, upper) >= 0) continue;
                if (walks) Swing(upper, lower, hand, 1f - running);
                if (armsLeft > 0)
                {
                    var k = Mathf.SmoothStep(0f, 1f, 1f - armsLeft / (float)armsSpan);
                    upper.localRotation = Quaternion.Slerp(armsFrom[i * 2], upper.localRotation, k);
                    lower.localRotation = Quaternion.Slerp(armsFrom[i * 2 + 1], lower.localRotation, k);
                }
                else if (walks && follows) upper.localRotation = Quaternion.RotateTowards(armsWere[i * 2], upper.localRotation, ArmTurnPerTick * Mathf.Max(1, turnTicks));
                armsWere[i * 2] = upper.localRotation;
                armsWere[i * 2 + 1] = lower.localRotation;
            }
            armsTick = ticks;
            armsWalked = walks;
        }

        void Swing(Transform upper, Transform lower, Transform hand, float weight)
        {
            if (weight <= 0f) return;
            Vector3 ahead = body.forward, across = Vector3.Cross(Vector3.up, ahead);
            var arm = lower.position - upper.position;
            var swing = Mathf.Atan2(Vector3.Dot(arm, ahead), -arm.y) * Mathf.Rad2Deg;
            // 上げた腕は振りではない
            if (Mathf.Abs(swing) > 80f) return;
            var kept = Mathf.Lerp(swing, SwingOf(swing), weight);
            Tilt(upper, swing - kept, across);
            arm = (lower.position - upper.position).normalized;
            var fore = (hand.position - lower.position).normalized;
            var bend = Vector3.Angle(arm, fore);
            var want = Mathf.Lerp(bend, ElbowOf(bend, kept), weight);
            if (Mathf.Abs(want - bend) < 0.01f) return;
            // 伸びた肘は曲がる面が決まらないので、前へ寄せて決める
            var axis = Vector3.Cross(arm, fore + ahead * 0.15f).normalized;
            lower.rotation = Quaternion.FromToRotation(fore, Quaternion.AngleAxis(want, axis) * arm) * lower.rotation;
        }
    }
}
