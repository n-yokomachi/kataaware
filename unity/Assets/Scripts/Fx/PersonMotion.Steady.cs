using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 物を両手で運ぶ人の歩き。両手を物に付けたまま普段の歩幅で歩くと、腕の振りの代わりに肩の線が左右へ大きく回り、
    /// 物と体が別々に動いて見える。肩の線の回りを弱め、歩幅を詰める
    /// </summary>
    public sealed partial class PersonMotion
    {
        /// <summary>肩の線の回りのうち、1 の時に残す割合と、歩幅の度合いの上限</summary>
        public const float SteadyTurn = 0.2f, SteadyReach = 0.5f;
        /// <summary>歩きへ入る・歩きから戻る時に、抑え方を替えきるまでのこま</summary>
        const int SteadyTicks = 3;

        /// <summary>
        /// 物を両手で運ぶ間の歩きの抑え方。0 で普段の歩き、1 で肩の線の回りを <see cref="SteadyTurn"/> まで弱め、
        /// 歩幅を <see cref="SteadyReach"/> までに詰める。進む速さは根が決めるので変わらず、歩数で合わせる
        /// </summary>
        public float Steady { get; set; }

        /// <summary>頭の所。組み立てで頭を渡していない人は、立った人の頭の高さ</summary>
        public Vector3 HeadAt { get { return head != null ? head.position : transform.position + Vector3.up * 1.5f; } }

        float steadied;
        Transform chest, shoulderLeft, shoulderRight;

        float SteadyMost(float reach)
        {
            return Mathf.Min(reach, Mathf.Lerp(1f, SteadyReach, Mathf.Clamp01(Steady)));
        }

        /// <summary>体の向きを変えずに、上体を左右へひねる角。度。右が正。手を引きながら振り返る人のため（<see cref="HandInHand"/>）</summary>
        public float LookBack { get; set; }
        /// <summary>1こまでひねる上限。度</summary>
        const float TwistPerTick = 7f;
        float twisted;
        /// <summary>いまひねっている角。度。<see cref="LookBack"/> へこまごとに追いつく</summary>
        public float LookedBack { get { return twisted; } }
        /// <summary>
        /// <see cref="LookBack"/> でひねる間、脚を元の向きに残す。この骨組みでは腿が背骨の子なので、背をひねると脚も一緒に回る。
        /// 立って歩く人は足を留め直すので目立たないが、腰掛けた人は膝が横へ振れてスカートが跳ねる
        /// </summary>
        public bool LegsStay { get; set; }

        /// <summary>
        /// 歩きや体の向きはそのままに、後ろの人を振り返る角。度。右が正。胸に <see cref="BackChest"/>、残りを首と頭に掛ける。
        /// 真後ろの人は <see cref="Gaze"/> の向けられる範囲の外なので、出ていく人が振り返る時に使う（<see cref="LooksBack"/>）
        /// </summary>
        public float TurnBack { get; set; }
        /// <summary>振り返る角のうち胸に掛ける割合と、1こまで回す上限の度</summary>
        const float BackChest = 0.4f, BackPerTick = 15f;
        float turnedBack;

        void Twisting()
        {
            turnedBack = Mathf.MoveTowards(turnedBack, TurnBack, turnTicks * BackPerTick);
            if (Mathf.Abs(turnedBack) > 1e-3f)
            {
                Tilt(talkSpine, turnedBack * BackChest, Vector3.up);
                Tilt(neck, turnedBack * (1f - BackChest) * NeckShare, Vector3.up);
                Tilt(head, turnedBack * (1f - BackChest) * (neck != null ? 1f - NeckShare : 1f), Vector3.up);
            }
            twisted = Mathf.MoveTowards(twisted, LookBack, turnTicks * TwistPerTick);
            if (Mathf.Abs(twisted) <= 1e-3f) return;
            if (!LegsStay || lifeLegs.Length != 6)
            {
                Tilt(talkSpine, twisted, Vector3.up);
                return;
            }
            Transform left = lifeLegs[0], right = lifeLegs[3];
            Vector3 leftAt = left.position, rightAt = right.position;
            Quaternion leftTurn = left.rotation, rightTurn = right.rotation;
            Tilt(talkSpine, twisted, Vector3.up);
            left.SetPositionAndRotation(leftAt, leftTurn);
            right.SetPositionAndRotation(rightAt, rightTurn);
        }

        /// <summary>歩いている間だけ、肩の線の回りを胸で戻す。腕と頭は胸に付いて動く</summary>
        void Steadying()
        {
            var goal = gait == Gait.Walk && act == null ? Mathf.Clamp01(Steady) : 0f;
            steadied = Mathf.MoveTowards(steadied, goal, turnTicks / (float)SteadyTicks);
            if (steadied <= 0f || body == null || animator == null) return;
            if (chest == null)
            {
                chest = animator.GetBoneTransform(HumanBodyBones.Chest) ?? animator.GetBoneTransform(HumanBodyBones.Spine);
                shoulderLeft = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                shoulderRight = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
            if (chest == null || shoulderLeft == null || shoulderRight == null) return;
            var line = body.InverseTransformVector(shoulderRight.position - shoulderLeft.position);
            // 体の左右を裏返した模型では、ボーンの左右も逆になる
            if (line.x < 0f) line = -line;
            var yaw = Mathf.Atan2(-line.z, line.x) * Mathf.Rad2Deg;
            if (body.lossyScale.x < 0f) yaw = -yaw;
            chest.rotation = Quaternion.AngleAxis(-yaw * (1f - SteadyTurn) * steadied, Vector3.up) * chest.rotation;
        }
    }
}
