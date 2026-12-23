using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 煙草を吸っている間だけ右手を口元へ運ぶ（場面5と場面7の長押しの一服）。
    /// 吸い始めると肘掛けに置いた右手が煙草を人差し指と中指の間へ持ち替えて目の前へ上がる。吸い終えると肘掛けへ戻る。
    ///
    /// 手の行き先は目のカメラから見た位置で決める。本物の唇の位置へ手を置くとカメラの視野の下に外れて何も映らない。
    /// 煙草の唇の側の端が画面の下の縁に掛かる所まで手を前へ出す。煙草と挟んだ指が画面に入る。
    /// 見回すと口も一緒に動くので行き先は目の向きに付いていく。目の向きより少し遅れて付いていく。遅れが無いと手が画面に貼り付いた絵に見える。
    /// 付いていく角には上限がある（<see cref="Mouth"/>）。上限が無いと下を向いた時に手が胸へ入る。真横を向いた時は腕が顔を横切る。
    ///
    /// 腕の曲げ方はジャックを抜き挿しする腕（<see cref="JackPull"/>）と同じ<see cref="ArmReach"/>を使う。
    /// <see cref="SeatedPose"/>が座った形を当てた後に右腕と右手の指だけを曲げる。
    /// 指の形と煙草を挟む所は<see cref="SmokeArmPose"/>から読む。場面1のモニターの映り込み（<see cref="MirrorSmoking"/>）と同じ持ち方になる。
    /// シーンのファイルには入れない。<see cref="SmokeInput.Open"/>が再生中に主人公の体へ付ける
    /// </summary>
    [DefaultExecutionOrder(24)]
    public sealed class SmokeArm : MonoBehaviour
    {
        /// <summary>口元へ運んだ時の煙草の唇の側の端。目から見た右・上・前（m）</summary>
        public static readonly Vector3 LipsEnd = new Vector3(0.012f, -0.1f, 0.15f);
        /// <summary>口元へ運んだ時の煙草の向き。唇の側の端から火の先へ。目から見た右・上・前</summary>
        public static readonly Vector3 LipsOut = new Vector3(0.2f, 0.35f, 1f);
        /// <summary>指の向きを真上から左へ倒す角。度</summary>
        public const float FingerTilt = 60f;
        /// <summary>肘を向ける所。右の上腕の付け根から見た体の右・上・前（m）</summary>
        public static readonly Vector3 ElbowPole = new Vector3(0.22f, -0.35f, 0.12f);
        /// <summary>上げる時と下ろす時に動きをならす秒。値の2倍ほどの秒で9割まで動く</summary>
        public const float RaiseTime = 0.19f;
        public const float LowerTime = 0.34f;
        /// <summary>端に着いたとみなす残り。手の道のりは0.6mほどなので着く時の動きは0.3mmに収まる</summary>
        public const float Settle = 0.0005f;
        /// <summary>煙草を持ち替え終える所。上がり具合がここに届くまでに指の形と煙草の位置を替え終える</summary>
        public const float GripBy = 0.6f;
        /// <summary>目の向きへ付いていく遅れ。秒</summary>
        public const float FollowTime = 0.09f;
        /// <summary>手が目の向きに付いていく角の上限。体の正面から左右と上と下。度</summary>
        public const float YawReach = 40f;
        public const float UpReach = 30f;
        public const float DownReach = 25f;

        Cigarette cigarette;
        SeatedPose pose;
        Transform eye;
        Transform held;
        Transform body;
        Transform upper;
        Transform lower;
        Transform hand;
        Transform[] fingers;
        SmokeArmPose shape;
        ArmReach.Rest rest;
        /// <summary>手のボーンから見た煙草を挟む向き。前が煙草の火の先で上が指の向き</summary>
        Quaternion grip;
        /// <summary>組み立てた時の煙草の位置と向き。親の指のボーンから見た値</summary>
        Vector3 heldPosition;
        Quaternion heldRotation;
        bool bound;
        bool moved;
        float weight;
        float speed;
        /// <summary>口元の位置と向き。目の親から見た値。目に遅れて付いていく</summary>
        Vector3 at;
        Quaternion turn = Quaternion.identity;

        /// <summary>手の上がり具合。0は肘掛けで1は口元。動作確認から読む</summary>
        public float Weight { get { return weight; } }

        /// <summary>煙草の唇の側の端を運ぼうとした所。世界の位置。最後に手を上げた形にした時の値。動作確認から読む</summary>
        public Vector3 LipsAt { get; private set; }

        /// <summary>
        /// heldを挟んでいる主人公の体に付ける。cigaretteを吸っている間だけ右手を上げさせる。
        /// 体や形のアセットが無ければ何もしない
        /// </summary>
        public static void Follow(Cigarette cigarette, GameObject held)
        {
            if (cigarette == null || held == null) return;
            var pose = held.GetComponentInParent<SeatedPose>(true);
            var player = held.GetComponentInParent<PlayerController>(true);
            if (pose == null || player == null) return;
            var arm = pose.GetComponent<SmokeArm>();
            if (arm == null) arm = pose.gameObject.AddComponent<SmokeArm>();
            if (arm.Bind(pose, player.Eye, held.transform)) arm.cigarette = cigarette;
        }

        /// <summary>ボーンと形のアセットを探す。エディタで撮る時にも呼ぶ。揃わなければfalse</summary>
        public bool Bind(SeatedPose pose, Transform eye, Transform held)
        {
            if (bound && this.held == held) return true;
            Lower();
            bound = false;
            shape = Resources.Load<SmokeArmPose>(SmokeArmPose.Path);
            var an = pose != null ? pose.Animator : null;
            if (shape == null || an == null || !an.isHuman || eye == null || held == null) return false;
            upper = an.GetBoneTransform(HumanBodyBones.RightUpperArm);
            lower = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            hand = an.GetBoneTransform(HumanBodyBones.RightHand);
            var middle = an.GetBoneTransform(HumanBodyBones.RightMiddleProximal);
            if (upper == null || lower == null || hand == null || middle == null) return false;
            this.pose = pose;
            this.eye = eye;
            this.held = held;
            body = pose.transform;
            rest = ArmReach.RestOf(SkinPoint.BodyOf(an), upper, lower, hand);
            var axis = shape.HoldTurn * Vector3.up;
            var finger = Quaternion.Inverse(hand.rotation) * (middle.position - hand.position);
            grip = Quaternion.LookRotation(axis, Vector3.ProjectOnPlane(finger, axis));
            var bones = shape.Fingers;
            fingers = new Transform[bones.Length];
            for (var i = 0; i < bones.Length; i++) fingers[i] = an.GetBoneTransform(bones[i].bone);
            heldPosition = held.localPosition;
            heldRotation = held.localRotation;
            Track(1f);
            bound = true;
            return true;
        }

        void LateUpdate()
        {
            if (!bound || held == null) return;
            var raise = pose.Seated && cigarette != null && cigarette.Drawing;
            if (!pose.Seated || (!raise && weight <= 0f))
            {
                Lower();
                return;
            }
            var dt = Time.deltaTime;
            // 上げ始める時は口元を目にそのまま重ねる。遅れて付いていくのは上げている間だけ
            Track(weight > 0f ? Catch(dt) : 1f);
            weight = Ease(weight, ref speed, raise, dt);
            Apply(weight);
        }

        void OnDisable()
        {
            Lower();
        }

        /// <summary>今の目の向きで上がり具合weightの形にする。エディタで撮る時に座った形を当てた後で呼ぶ</summary>
        public void Pose(float weight)
        {
            if (!bound) return;
            Track(1f);
            Apply(weight);
        }

        /// <summary>口元を目へ割合kだけ近づける。1なら目にそのまま重ねる</summary>
        void Track(float k)
        {
            at = Vector3.Lerp(at, eye.localPosition, k);
            turn = Quaternion.Slerp(turn, Mouth(eye.localRotation), k);
        }

        void Apply(float weight)
        {
            if (weight <= 0f)
            {
                Lower();
                return;
            }
            var change = Grip(weight);
            var bones = shape.Fingers;
            for (var i = 0; i < fingers.Length; i++)
                if (fingers[i] != null) fingers[i].localRotation = Quaternion.Slerp(fingers[i].localRotation, bones[i].rotation, change);

            var seat = eye.parent;
            var origin = seat != null ? seat.TransformPoint(at) : at;
            var mouth = seat != null ? seat.rotation * turn : turn;
            var outward = mouth * LipsOut.normalized;
            var fingerUp = Quaternion.AngleAxis(FingerTilt, mouth * Vector3.forward) * (mouth * Vector3.up);
            LipsAt = origin + mouth * LipsEnd;
            Vector3 handPosition;
            Quaternion handRotation;
            ArmReach.HandFor(LipsAt + outward * shape.FromEnd,
                Quaternion.LookRotation(outward, Vector3.ProjectOnPlane(fingerUp, outward)), shape.Hold, grip, out handPosition, out handRotation);
            var pole = upper.position + body.right * ElbowPole.x + body.up * ElbowPole.y + body.forward * ElbowPole.z;
            ArmReach.Move(upper, lower, hand, handPosition, handRotation, pole, weight);
            ArmReach.Untwist(lower, hand, rest, ArmReach.TwistShare);

            // 煙草は人差し指のボーンの子。組み立てた時の位置から指の間に挟んだ位置へ移す。
            // 向きは煙草の軸を倒す分だけ移す。軸のまわりの回りは見えない。向きをそのまま混ぜると見えない回りの分まで動いて途中で煙草が大きく振れる
            var parent = held.parent;
            var builtPosition = parent != null ? parent.TransformPoint(heldPosition) : heldPosition;
            var builtRotation = parent != null ? parent.rotation * heldRotation : heldRotation;
            var lean = Quaternion.FromToRotation(builtRotation * Vector3.up, hand.rotation * shape.HoldTurn * Vector3.up);
            held.SetPositionAndRotation(
                Vector3.Lerp(builtPosition, hand.position + hand.rotation * shape.Hold, change),
                Quaternion.Slerp(Quaternion.identity, lean, change) * builtRotation);
            moved = true;
        }

        /// <summary>手を下ろした状態にする。煙草を組み立てた時の位置と向きへ戻す。腕と指は座った形が毎フレーム当てる</summary>
        void Lower()
        {
            weight = 0f;
            speed = 0f;
            if (!moved || held == null) return;
            held.localPosition = heldPosition;
            held.localRotation = heldRotation;
            moved = false;
        }

        /// <summary>
        /// 上がり具合を1フレーム進める。raiseなら1へ近づける。そうでなければ0へ近づける。端のすぐ手前まで来たら端に着ける。
        /// speedは近づける速さ。呼ぶ側が持ち続ける
        /// </summary>
        public static float Ease(float weight, ref float speed, bool raise, float dt)
        {
            var goal = raise ? 1f : 0f;
            if (dt <= 0f) return weight;
            var next = Mathf.SmoothDamp(weight, goal, ref speed, raise ? RaiseTime : LowerTime, Mathf.Infinity, dt);
            if (Mathf.Abs(goal - next) > Settle) return Mathf.Clamp01(next);
            speed = 0f;
            return goal;
        }

        /// <summary>上がり具合weightの時に煙草を持ち替えた割合。<see cref="GripBy"/>で持ち替え終える</summary>
        public static float Grip(float weight)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(weight / GripBy));
        }

        /// <summary>dt秒の間に口元を目へ近づける割合</summary>
        public static float Catch(float dt)
        {
            return dt <= 0f ? 0f : 1f - Mathf.Exp(-dt / FollowTime);
        }

        /// <summary>
        /// 口元の向き。目の向きeyeを左右と上下の角に分けて上限に収める。どちらも体の正面から見た向きで傾きは持たない
        /// </summary>
        public static Quaternion Mouth(Quaternion eye)
        {
            var angles = Gaze.Angles(Vector3.zero, eye * Vector3.forward);
            return Quaternion.Euler(Mathf.Clamp(angles.y, -UpReach, DownReach), Mathf.Clamp(angles.x, -YawReach, YawReach), 0f);
        }
    }
}
