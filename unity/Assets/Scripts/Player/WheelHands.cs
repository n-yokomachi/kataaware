using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面8のハンドルを回す。ハンドルを握った両手も輪に付けて動かす。
    ///
    /// ハンドル（<see cref="WheelName"/>）は車体と別の物。原点は輪の真ん中にあってローカルのzは柱の軸に沿う。<see cref="Angle"/> の分だけzまわりに回す。
    /// <see cref="SeatedPose"/> がハンドルに手を乗せた形（輪の9時と3時を握った形）を当てた後にこの部品が動く。握った所を輪と一緒に回した先へ手を届かせる。
    /// 腕の曲げ方は煙草の右手（<see cref="SmokeArm"/>）と同じ <see cref="ArmReach"/> を使う。指は握った形のまま手に付いて回る。
    /// 腕組みの帯では手を動かさない。ハンドルだけを回す。
    /// シーンのファイルには入れない。<see cref="DriveDirector"/> が再生中に主人公の体へ付ける（エンディングでは <see cref="EndingDriver"/>）
    /// </summary>
    [DefaultExecutionOrder(23)]
    public sealed class WheelHands : MonoBehaviour
    {
        /// <summary>車の下にあるハンドルの名。組み立て（BuildDrive）もこの定数を使う</summary>
        public const string WheelName = "SteeringWheel";

        struct Arm
        {
            public Transform upper;
            public Transform lower;
            public Transform hand;
            public ArmReach.Rest rest;
            public bool Valid { get { return upper != null && lower != null && hand != null; } }
        }

        SeatedPose pose;
        Transform wheel;
        Quaternion still = Quaternion.identity;
        Arm left;
        Arm right;
        bool bound;

        /// <summary>ハンドルを回す角。度。正が右（運転席から見て右回り）</summary>
        public float Angle { get; set; }

        /// <summary>
        /// 主人公の体 pose に付けてハンドル wheel を回せるようにする。体が人の形でない時やハンドルが無い時は何も付けずnullを返す
        /// </summary>
        public static WheelHands On(SeatedPose pose, Transform wheel)
        {
            if (pose == null || wheel == null) return null;
            var hands = pose.GetComponent<WheelHands>();
            if (hands == null) hands = pose.gameObject.AddComponent<WheelHands>();
            return hands.Bind(pose, wheel) ? hands : null;
        }

        /// <summary>ボーンを探す。エディタで撮る時にも呼ぶ。揃わなければfalse</summary>
        public bool Bind(SeatedPose pose, Transform wheel)
        {
            bound = false;
            var an = pose != null ? pose.Animator : null;
            if (an == null || !an.isHuman || wheel == null) return false;
            this.pose = pose;
            this.wheel = wheel;
            still = wheel.localRotation;
            var skin = SkinPoint.BodyOf(an);
            left = Find(an, skin, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand);
            right = Find(an, skin, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand);
            bound = left.Valid && right.Valid;
            return bound;
        }

        static Arm Find(Animator an, SkinnedMeshRenderer skin, HumanBodyBones upper, HumanBodyBones lower, HumanBodyBones hand)
        {
            var arm = new Arm
            {
                upper = an.GetBoneTransform(upper),
                lower = an.GetBoneTransform(lower),
                hand = an.GetBoneTransform(hand),
            };
            if (arm.Valid) arm.rest = ArmReach.RestOf(skin, arm.upper, arm.lower, arm.hand);
            return arm;
        }

        void LateUpdate()
        {
            Apply();
        }

        void OnDisable()
        {
            if (bound && wheel != null) wheel.localRotation = still;
        }

        /// <summary>今の <see cref="Angle"/> の形にする。エディタで撮る時に座った形を当てた後で呼ぶ</summary>
        public void Apply()
        {
            if (!bound || wheel == null) return;
            // 手は回す前の輪を握った形で当ててある。握った所を輪の軸まわりに同じ角だけ回した先が手の行き先になる
            var frame = wheel.parent != null ? wheel.parent.rotation * still : still;
            var spin = frame * Turn(Angle) * Quaternion.Inverse(frame);
            wheel.localRotation = still * Turn(Angle);
            if (!pose.Seated || !pose.UseAlternate) return;
            Reach(left, spin);
            Reach(right, spin);
        }

        /// <summary>片方の手を握った所へ届かせる</summary>
        void Reach(Arm arm, Quaternion spin)
        {
            Vector3 at;
            Quaternion turn;
            Carry(wheel.position, spin, arm.hand.position, arm.hand.rotation, out at, out turn);
            float forearm, wrist;
            ArmReach.Twists(arm.lower, arm.hand, arm.rest, out forearm, out wrist);
            // 肘は握った形の肘の側へ出す
            ArmReach.Solve(arm.upper, arm.lower, arm.hand, at, arm.lower.position, 1f, turn);
            ArmReach.UntwistFrom(arm.lower, arm.hand, arm.rest, forearm, wrist, ArmReach.TwistShare);
        }

        /// <summary>ハンドルのローカルの向きを angle 度だけ回す分。ローカルのzは運転席から奥へ向く。そのため正の角は運転席から見て右回りになる</summary>
        public static Quaternion Turn(float angle)
        {
            return Quaternion.Euler(0f, 0f, -angle);
        }

        /// <summary>輪の真ん中 hub を軸に spin だけ回した時に輪を握った手が来る位置と向き</summary>
        public static void Carry(Vector3 hub, Quaternion spin, Vector3 handPosition, Quaternion handRotation, out Vector3 position, out Quaternion rotation)
        {
            position = hub + spin * (handPosition - hub);
            rotation = spin * handRotation;
        }
    }
}
