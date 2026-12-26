using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 煙草を吸っている間だけ右手を口元へ運ぶ（場面5と場面7の長押しの一服）。
    /// 吸い始めると肘掛けに置いた右手が煙草を人差し指と中指の間へ持ち替えて目の前へ上がる。吸い終えると肘掛けへ戻る。
    ///
    /// 手の行き先は目のカメラから見た位置で決める。本物の唇の位置へ手を運ぶとカメラの視野の下に外れて何も映らない。
    /// 煙草の唇の側の端が画面の下の縁に掛かる所まで手を前へ出す。煙草と挟んだ指が画面に入る（<see cref="Carry"/>）。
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
        /// <summary>手の運び方。位置と向きはどれも目から見た右・上・前（m）</summary>
        public struct Carry
        {
            /// <summary>口元へ運んだ時の煙草の唇の側の端</summary>
            public Vector3 lips;
            /// <summary>口元へ運んだ時の煙草の向き。唇の側の端から火の先へ</summary>
            public Vector3 outward;
            /// <summary>指の向きを真上から左へ倒す角。度</summary>
            public float tilt;
            /// <summary>画面へ入る所が口元からどれだけ離れているか。ここから口元へ、目に近づきながら運ぶ</summary>
            public Vector3 away;
            /// <summary>肘掛けから口元まで上げきる秒</summary>
            public float raise;
            /// <summary>下ろしきる秒</summary>
            public float lower;
        }

        /// <summary>
        /// 今の運び方。手は右下の隅から画面に入り、指を左上へ向けて手のひらで口を覆う形で、画面の下の真ん中に止まる。
        /// 長押しから煙を吸い始めるまで（<see cref="SmokeHold.Lift"/>）に、煙草の端が止まる所のすぐ手前まで来る秒にする
        /// </summary>
        public static Carry Now = new Carry
        {
            lips = new Vector3(0f, -0.0733f, 0.12f), outward = new Vector3(-0.1f, 0.62f, 1f), tilt = 37f,
            away = new Vector3(0.13f, -0.04f, 0.12f), raise = 0.47f, lower = 0.45f
        };
        /// <summary>肘を向ける所。右の上腕の付け根から見た体の右・上・前（m）。肘は肩より下げて胸の前へ出す。脇へ寄せると上腕が胸に入る。外へ張ると手首が深く折れる</summary>
        public static readonly Vector3 ElbowPole = new Vector3(0.17f, -0.476f, 0.062f);
        /// <summary>
        /// 手の向きが目の向きに付いていく割合。上下と左右。位置は全部付いていく。
        /// 向きも全部付いていくと、下を向いた時に手首が 100 度近く折れる
        /// </summary>
        public const float PitchShare = 0.2f, YawShare = 0.22f;
        /// <summary>
        /// 上がり具合がここに届くまでに、肘掛けから<see cref="Carry.away"/>の側へ腕を運び終え、手を口元の向きへ回し終える。
        /// 場面7は右手を見下ろしたまま上げるので、手を短い間に回すと手のひらが一瞬で裏返って見える
        /// </summary>
        public const float OffBy = 0.7f;
        /// <summary>上がり具合がここを過ぎてから、口元へ近づき始める</summary>
        public const float NearFrom = 0.1f;
        /// <summary>吸い込む間に手が顔へ寄る長さ（m）と、寄る速さを決める秒。止めたままだと手が画面に貼り付いた絵に見える</summary>
        public const float SipDepth = 0.0045f;
        public const float SipTime = 0.6f;
        /// <summary>途中で上げ下げを変えた時に、進む速さを入れ替える秒</summary>
        public const float TurnTime = 0.05f;
        /// <summary>煙草を持ち替え終える所。上がり具合がここに届くまでに指の形と煙草の位置を替え終える</summary>
        public const float GripBy = 0.35f;
        /// <summary>目の向きへ付いていく遅れ。秒</summary>
        public const float FollowTime = 0.03f;
        /// <summary>手が目の向きに付いていく角の上限。体の正面から左右と上と下。度</summary>
        public const float YawReach = 40f;
        public const float UpReach = 30f;
        public const float DownReach = 40f;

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
        /// <summary>右の手首のジャックから出ているケーブル。無ければnull</summary>
        Cable cable;
        bool bound;
        bool moved;
        float weight;
        float speed;
        /// <summary>吸い込んで顔へ寄った割合</summary>
        float sip;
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
            cable = null;
            foreach (var c in FindObjectsByType<Cable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.EndsOn(lower)) cable = c;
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
            sip = Mathf.Lerp(raise && weight >= 1f ? 1f : 0f, sip, Mathf.Exp(-dt / SipTime));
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
            var facing = seat != null ? seat.rotation * Held(turn) : Held(turn);
            var outward = facing * Now.outward.normalized;
            var fingerUp = Quaternion.AngleAxis(Now.tilt, facing * Vector3.forward) * (facing * Vector3.up);
            // 肘掛けから離れる動きと口元へ近づく動きを重ねる。1本の直線で運ぶと、手は画面の下の縁から急に出て、途中が写らない
            var off = Mathf.Clamp01(weight / OffBy);
            off = Mathf.Lerp(off, Mathf.SmoothStep(0f, 1f, off), 0.5f);
            // 近づく速さは画面に入った時がいちばん速く、着くまで一様に落ちる
            var far = 1f - Mathf.Clamp01((weight - NearFrom) / (1f - NearFrom));
            far *= far;
            LipsAt = origin + mouth * (Now.lips + Vector3.back * (SipDepth * sip));
            Vector3 handPosition;
            Quaternion handRotation;
            ArmReach.HandFor(LipsAt + outward * shape.FromEnd,
                Quaternion.LookRotation(outward, Vector3.ProjectOnPlane(fingerUp, outward)), shape.Hold, grip, out handPosition, out handRotation);
            // 手の向きは、肘掛けの向きから口元の向きへ、腕を運ぶのと同じ割合でまっすぐ回す。
            // 手首の角の間で混ぜると、腕が上がる分と手首が曲がる分が重なる所で、手のひらが一度に回る。
            // 途中の置き場ごとに口元の向きを保たせると、腕が上がり切る前の前腕と合わず、手首が直角に折れる
            Vector3 from = hand.position, elbow = lower.position;
            var turned = Quaternion.Slerp(hand.rotation, handRotation, off);
            // 回している途中の手でも、煙草の唇の側の端が同じ道を通る所へ手を運ぶ
            var reach = LipsAt - turned * (Quaternion.Inverse(handRotation) * (LipsAt - handPosition));
            var pole = upper.position + body.right * ElbowPole.x + body.up * ElbowPole.y + body.forward * ElbowPole.z;
            ArmReach.Solve(upper, lower, hand, Vector3.Lerp(from, reach + mouth * (Now.away * far), off), Vector3.Lerp(elbow, pole, off), 1f, turned);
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
            // 口元の手から椅子へ真っ直ぐ張ると、ケーブルが目の前を横切る
            if (cable != null) cable.Hang = off;
            moved = true;
        }

        /// <summary>手を下ろした状態にする。煙草を組み立てた時の位置と向きへ戻す。腕と指は座った形が毎フレーム当てる</summary>
        void Lower()
        {
            weight = 0f;
            speed = 0f;
            sip = 0f;
            if (!moved || held == null) return;
            held.localPosition = heldPosition;
            held.localRotation = heldRotation;
            if (cable != null) cable.Hang = 0f;
            moved = false;
        }

        /// <summary>
        /// 上がり具合を1フレーム進める。raiseなら1へ近づける。そうでなければ0へ近づける。進む速さは一定で、出だしと止まり際は手の道（<see cref="Apply"/>）でゆるめる。
        /// speedは近づける速さ。呼ぶ側が持ち続ける
        /// </summary>
        public static float Ease(float weight, ref float speed, bool raise, float dt)
        {
            if (dt <= 0f) return weight;
            var goal = raise ? 1f : 0f;
            var pace = raise ? 1f / Now.raise : -1f / Now.lower;
            if (weight <= 0f || weight >= 1f) speed = pace;
            for (var left = dt; left > 1e-6f;)
            {
                var step = Mathf.Min(left, 1f / 240f);
                left -= step;
                speed = Mathf.MoveTowards(speed, pace, 2f * Mathf.Abs(pace) * step / TurnTime);
                weight = Mathf.Clamp01(weight + speed * step);
                if (weight != goal) continue;
                speed = 0f;
                return goal;
            }
            return weight;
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

        /// <summary>口元の向きが mouth の時の手の向き</summary>
        public static Quaternion Held(Quaternion mouth)
        {
            var angles = Gaze.Angles(Vector3.zero, mouth * Vector3.forward);
            return Quaternion.Euler(angles.y * PitchShare, angles.x * YawShare, 0f);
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
