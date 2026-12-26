using System;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HalfAware
{
    /// <summary>
    /// 決まった段取りで動く人（冒頭の回想）。カットの秒を渡すと、その秒の置き場と姿勢になる（<see cref="Pose"/>）。
    ///
    /// **姿勢は秒だけで決まる。** 前のこまの状態を持たないので、エディタで撮った一枚と再生の同じ秒が同じ形になり、途中の秒から始めても崩れない。
    ///
    /// 組み立ては四段。
    /// 1. 道筋（<see cref="points"/>）を速さの段取り（<see cref="pace"/>）で進む
    /// 2. 動きのクリップ（<see cref="steps"/>）を混ぜて全身を置く。歩きと走りは進んだ距離で進めるので足が滑らない
    /// 3. しぐさ（<see cref="acts"/>）を上に重ねる。うなじを押さえる・膝をつく・倒れる・手をつなぐ
    /// 4. 膝や手をつく人は、いちばん低い所を床へ合わせる
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class StagedActor : MonoBehaviour
    {
        [Serializable]
        public struct Pace
        {
            [Tooltip("この秒に")] public float at;
            [Tooltip("この速さになる。m/s。前の段とのあいだは一様に替わる")] public float speed;
        }

        public enum Play
        {
            /// <summary>進んだ距離で進める（歩き・走り）</summary>
            Travel,
            /// <summary>秒で進めて輪にする（立ち）</summary>
            Loop,
            /// <summary>一度だけ進めて終わりの形で止める（モーションキャプチャーの転ぶ・立つ）</summary>
            Once,
        }

        [Serializable]
        public struct Step
        {
            [Tooltip("この秒から")] public float at;
            [Tooltip("clips の番号")] public int clip;
            public Play play;
            [Tooltip("前のクリップから移る秒")] public float fade;
            [Tooltip("速さの倍率。負なら後ろ向きに歩く")] public float rate;
            [Tooltip("始める所。0〜1 周期")] public float from;
        }

        public enum Kind
        {
            /// <summary>背を傾ける。a = 右・前・ひねり（度）</summary>
            Lean,
            /// <summary>首と頭を曲げる。a = 下・右・右へ傾げる（度）</summary>
            Head,
            /// <summary>首と頭を a の点へ向ける</summary>
            Watch,
            /// <summary>手をうなじへ当てる</summary>
            Nape,
            /// <summary>両手で頭を抱える</summary>
            Shield,
            /// <summary>手を a の点へ伸ばす。b = 指の向き、c = 甲の向き、d = 肘の向き</summary>
            Reach,
            /// <summary>膝をつく</summary>
            Kneel,
            /// <summary>体ごと倒れる。a.x = 前へ倒れる角（負で後ろ）、a.z = 横へ倒れる角（度）</summary>
            Fall,
            /// <summary>痛みで強ばる。短い間を置いて肩が上がり、背が縮む。a.x = 強さ（度）</summary>
            Tremble,
            /// <summary>口を開けて叫ぶ。a.x = 顎の開き（度）</summary>
            Cry,
            /// <summary>体ごと向きを変える。a.y = 右へ回る角（度）。b.x が 1 なら足を踏み替えて回る。b.y も 1 なら、右足を途中に一度着いて三歩で回る（回りながら流される人）</summary>
            Turn,
        }

        [Serializable]
        public struct Act
        {
            public Kind kind;
            [Tooltip("始まる秒と、なりきるまでの秒")] public float at, rise;
            [Tooltip("なりきってから保つ秒（0 で最後まで）と、戻る秒")] public float hold, fall;
            [Range(0f, 1f)] public float amount;
            [Tooltip("左の手")] public bool left;
            public Vector3 a, b, c, d;
            [Tooltip("指の曲げと親指の曲げ。ラジアン")] public float curl, grip;
            [Tooltip("曲げる前に、クリップの付けた指の曲がりと前のしぐさの曲げを伸ばす強さ。0 なら今の曲がりへ重ねる")] public float open;
            [Tooltip("親指を回して掛ける強さと、手から見た付け根の向きと先の向き（HandAim.Wrap）")] public float wrap;
            public Vector3 thumb, tip;
            [Tooltip("手のひらを見せたまま近づき、着く間際に手を返して握る。手の向きは体の外から見た向きで混ぜる。前腕から見た角で混ぜると、途中で手首が垂れる")] public bool steady;
            [Tooltip("a から d を測る座標。空なら舞台の座標")] public Transform space;
        }

        /// <summary>動かす体。同じ体を、カットごとの役（StagedActor）で使い回す</summary>
        [Serializable]
        public sealed class Rig
        {
            public Animator animator;
            [Tooltip("模型の根")]
            public Transform body;
            [Tooltip("模型の根の置き場。靴の裏が床に来る高さ")]
            public Vector3 seat;
            [Tooltip("模型の x を裏返してある（片割れ）")]
            public bool mirrored;
            public AnimationClip[] clips = new AnimationClip[0];
            [Tooltip("クリップの一周期で進む m。進まないクリップは 0")]
            public float[] strides = new float[0];
            [Tooltip("うなじの光。初めが暈、後が芯")]
            public Renderer[] napes = new Renderer[0];
            [Tooltip("顎のボーン（Bip01 MJaw）と、口を閉じた時の向き")]
            public Transform jaw;
            public Quaternion jawRest = Quaternion.identity;
        }

        /// <summary>一カットぶんの段取り</summary>
        [Serializable]
        public sealed class Part
        {
            [Tooltip("こまの頭のずらし。0〜1 こま")]
            public float lag;
            [Tooltip("置き場はこまに落とさず滑らかに運ぶ。目と一緒に動く本人と、手をつないでいる人")]
            public bool smooth;
            public Vector3[] points = new Vector3[0];
            public Pace[] pace = new Pace[0];
            [Tooltip("体の向き。度。道筋が一点だけの人と、向きを決めたい人（turnFixed）")]
            public float yaw;
            public bool turnFixed;
            [Tooltip("この秒から、体の向きを道筋ではなく yaw にする。走って来て止まり、Turn で向き直る人")]
            public float yawFrom = 1e6f;
            [Tooltip("この秒から、歩幅の向きを体の向きではなく進む向きに合わせる。体を斜めにして進む人")]
            public float strafeFrom = 1e6f;
            public Step[] steps = new Step[0];
            public Act[] acts = new Act[0];
            [Tooltip("いちばん低い所を床へ合わせる（膝をつく・倒れる人）")]
            public bool grounded;
            public Color napeCalm = new Color(0.25f, 0.78f, 1f);
            public Color napeBurnt = new Color(1f, 0.42f, 0.11f);
            [Tooltip("うなじの光が橙へ替わる秒。負なら頭から橙")]
            public float burntAt = 1e6f;
            [Tooltip("替わってから消えるまでの秒。0 で消えない")]
            public float burntFor;
        }

        [SerializeField] Rig rig = new Rig();
        [SerializeField] Part part = new Part();

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] inputs = new AnimationClipPlayable[0];
        HandAim leftHand, rightHand;
        bool found;
        Transform[] low = new Transform[0];
        float[] thick = new float[0];
        static MaterialPropertyBlock paint;
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        public Rig Model { get { return rig; } set { rig = value; } }
        public Part Script { get { return part; } set { part = value; } }

        /// <summary>うなじ。首のボーンから見た高さと奥行き。m（人の向きで測る）</summary>
        public static readonly Vector3 NapeOffset = new Vector3(0f, 0.045f, -0.085f);

        // ---- 道筋 ----------------------------------------------------------

        /// <summary>秒 t までに進んだ m。t が負なら後ろへ数える（カットの頭より前から動いている人）</summary>
        public static float Travelled(Pace[] pace, float t)
        {
            if (pace == null || pace.Length == 0) return 0f;
            return Sum(pace, t) - Sum(pace, 0f);
        }

        static float Sum(Pace[] pace, float t)
        {
            if (t <= pace[0].at) return (t - pace[0].at) * pace[0].speed;
            var sum = 0f;
            for (var i = 0; i + 1 < pace.Length; i++)
            {
                var span = pace[i + 1].at - pace[i].at;
                if (span <= 0f) continue;
                var u = Mathf.Min(t - pace[i].at, span);
                var end = Mathf.Lerp(pace[i].speed, pace[i + 1].speed, u / span);
                sum += (pace[i].speed + end) * 0.5f * u;
                if (t < pace[i + 1].at) return sum;
            }
            var last = pace[pace.Length - 1];
            return sum + (t - last.at) * last.speed;
        }

        /// <summary>折れ線 points の頭から far m の点と、その向き。端を越えたら最後の向きのまま先へ伸ばす</summary>
        public static Vector3 Along(Vector3[] points, float far, out Vector3 ahead)
        {
            ahead = Vector3.forward;
            if (points.Length == 0) return Vector3.zero;
            if (points.Length == 1) return points[0];
            for (var i = 0; ; i++)
            {
                var leg = points[i + 1] - points[i];
                var length = leg.magnitude;
                ahead = length > 1e-5f ? leg / length : ahead;
                if (far <= length || i + 2 >= points.Length) return points[i] + ahead * far;
                far -= length;
            }
        }

        /// <summary>しぐさの効き。0〜1</summary>
        public static float Weight(Act act, float t)
        {
            var up = act.rise > 0f ? Mathf.Clamp01((t - act.at) / act.rise) : t >= act.at ? 1f : 0f;
            var w = Mathf.SmoothStep(0f, 1f, up);
            if (act.hold > 0f)
            {
                var since = t - act.at - act.rise - act.hold;
                var down = act.fall > 0f ? Mathf.Clamp01(since / act.fall) : since >= 0f ? 1f : 0f;
                w *= 1f - Mathf.SmoothStep(0f, 1f, down);
            }
            return w * act.amount;
        }

        // ---- 一こま --------------------------------------------------------

        /// <summary>カットの秒 time の形にする。held が 0 以上なら、置き場と動きのクリップをその秒で止め、しぐさだけを進める</summary>
        public void Pose(float time, float held = -1f)
        {
            if (rig.animator == null || rig.body == null) return;
            var acting = PrologueBeats.Tick(time, part.lag);
            var going = held >= 0f ? held : time;
            var t = PrologueBeats.Tick(going, part.lag);
            var at = part.smooth ? going : t;
            var far = Travelled(part.pace, t);
            Vector3 ahead;
            var stepping = Stepping(acting);
            if (stepping >= 0) Plant(part.acts[stepping]);
            var place = Along(part.points, Travelled(part.pace, at), out ahead);
            var turn = part.yaw;
            if (!part.turnFixed && t < part.yawFrom && part.points.Length > 1)
            {
                // 折れ目で急に向かないよう、少し後ろと少し先の向きを混ぜる
                Vector3 back, next;
                Along(part.points, Mathf.Max(0f, far - 0.35f), out back);
                Along(part.points, far + 0.35f, out next);
                ahead = (back + next).normalized;
                if (ahead.sqrMagnitude > 1e-6f) turn = Mathf.Atan2(ahead.x, ahead.z) * Mathf.Rad2Deg;
            }
            transform.localPosition = place;
            transform.localRotation = Quaternion.Euler(0f, turn, 0f);
            Stand();
            Clips(t, far);
            Find();
            // 手は、背と首と体の向きが決まってから届かせる。先に届かせると、後の傾きで狙いから離れる
            // 体ごとの向き、背の傾き、首と膝の順に決める。傾きは一度に合わせて、腰と背へ分ける
            for (var i = 0; i < part.acts.Length; i++) if (Whole(part.acts[i].kind)) Do(part.acts[i], acting);
            var tense = 0f;
            for (var i = 0; i < part.acts.Length; i++)
                if (part.acts[i].kind == Kind.Tremble) tense += part.acts[i].a.x * Weight(part.acts[i], acting) * Spasm(acting, part.lag);
            Bend(acting, tense * SpasmLean);
            Shrug(tense * SpasmShrug, tense * SpasmHead);
            for (var i = 0; i < part.acts.Length; i++) if (!Handles(part.acts[i].kind) && !Whole(part.acts[i].kind)) Do(part.acts[i], acting);
            if (acting >= part.strafeFrom) Strafe(far);
            if (stepping >= 0) Tread((acting - part.acts[stepping].at) / part.acts[stepping].rise, part.acts[stepping].b.y > 0f);
            for (var i = 0; i < part.acts.Length; i++) if (Handles(part.acts[i].kind)) Do(part.acts[i], acting);
            if (part.grounded) Ground();
            Glow(acting);
        }

        // ---- 踏み替え ------------------------------------------------------

        /// <summary>回り始めの足（0 が左、1 が右）と、回り終わりの足</summary>
        readonly Vector3[] planted = new Vector3[2], landed = new Vector3[2], midway = new Vector3[2];
        readonly Quaternion[] plantedTurn = new Quaternion[2], landedTurn = new Quaternion[2], midwayTurn = new Quaternion[2];

        /// <summary>秒 t に、足を踏み替えて回っている向き直りの番号。無ければ -1</summary>
        int Stepping(float t)
        {
            for (var i = 0; i < part.acts.Length; i++)
            {
                var act = part.acts[i];
                if (act.kind == Kind.Turn && act.b.x > 0f && t > act.at && t < act.at + act.rise) return i;
            }
            return -1;
        }

        /// <summary>回り始めと途中と回り終わりの、両足の置き場を読む。姿勢は秒だけで決まるので、覚えておかずにその秒の形を作って読む</summary>
        void Plant(Act turn)
        {
            for (var k = 0; k < 3; k++)
            {
                Vector3 ahead;
                var share = k * 0.5f;
                var t = turn.at + turn.rise * share;
                var far = Travelled(part.pace, t);
                transform.localPosition = Along(part.points, far, out ahead);
                transform.localRotation = Quaternion.Euler(0f, part.yaw, 0f);
                Stand();
                Clips(t, far);
                if (k > 0)
                {
                    rig.body.rotation = transform.rotation * Quaternion.Euler(0f, turn.a.y * turn.amount * share, 0f);
                    if (t >= part.strafeFrom - 1e-3f) Strafe(far);
                }
                for (var i = 0; i < 2; i++)
                {
                    var foot = Bone(HumanBodyBones.LeftFoot + i);
                    if (foot == null) continue;
                    (k == 0 ? planted : k == 1 ? midway : landed)[i] = foot.position;
                    (k == 0 ? plantedTurn : k == 1 ? midwayTurn : landedTurn)[i] = foot.rotation;
                    if (k != 1) continue;
                    // 途中に着く足は、股の真下の床へ平らに置く。クリップの足は振り上げた途中の事があり、宙に着くと膝が深く曲がる
                    var hip = Bone(HumanBodyBones.LeftUpperLeg + i);
                    if (hip != null) midway[i] = new Vector3(hip.position.x, Mathf.Min(planted[0].y, planted[1].y), hip.position.z);
                    midwayTurn[i] = Quaternion.AngleAxis(turn.a.y * turn.amount * share, Vector3.up) * plantedTurn[i];
                }
            }
        }

        /// <summary>
        /// 向き直りの間、片足ずつ床に残す。u は 0〜1。右足が先に回り込み、着いてから左足が続く。
        /// three なら、右足を体の下へ一度着き、左足が続き、右足がもう一度出る。流される体より先に着く所まで一歩で出すと、脚が横へ蹴り上がる。
        /// 上げた足は、回り終わりの体に合う所へ着ける。着いた足をその時のクリップの足に合わせると、体が押し流される分だけ床を滑る
        /// </summary>
        void Tread(float u, bool three)
        {
            for (var i = 0; i < 2; i++)
            {
                Transform a = Bone(HumanBodyBones.LeftUpperLeg + i), b = Bone(HumanBodyBones.LeftLowerLeg + i), c = Bone(HumanBodyBones.LeftFoot + i);
                if (a == null || b == null || c == null) continue;
                float lift = i == 0 ? 0.5f : 0.05f, span = 0.45f;
                Vector3 from = planted[i], to = landed[i];
                Quaternion fromTurn = plantedTurn[i], toTurn = landedTurn[i];
                if (three)
                {
                    var again = i == 1 && u >= 0.68f;
                    lift = i == 0 ? 0.36f : again ? 0.68f : 0.04f;
                    span = 0.32f;
                    if (again) { from = midway[i]; fromTurn = midwayTurn[i]; }
                    else if (i == 1) { to = midway[i]; toTurn = midwayTurn[i]; }
                }
                var k = Mathf.Clamp01((u - lift) / span);
                var s = Mathf.SmoothStep(0f, 1f, k);
                var at = Vector3.Lerp(from, to, s) + Vector3.up * (0.08f * Mathf.Sin(k * Mathf.PI));
                ArmReach.Solve(a, b, c, at, a.position + rig.body.forward * 0.6f + Vector3.down * 0.3f, 1f, Quaternion.Slerp(fromTurn, toTurn, s));
            }
        }

        /// <summary>
        /// 足の運びを、体の根のまわりに進む向きへ回す。体を斜めにしたまま正面への歩幅で進むと、着いた足が横へ滑る。
        /// 前へ進むか後ろへ下がるかは、体の向きに近い方で決める
        /// </summary>
        void Strafe(float far)
        {
            Vector3 back, next;
            Along(part.points, Mathf.Max(0f, far - 0.35f), out back);
            Along(part.points, far + 0.35f, out next);
            var way = transform.parent != null ? transform.parent.TransformDirection(back + next) : back + next;
            var face = rig.body.forward;
            if (Vector3.Dot(way, face) < 0f) face = -face;
            var turn = Quaternion.AngleAxis(Mathf.Clamp(Vector3.SignedAngle(face, way, Vector3.up), -45f, 45f), Vector3.up);
            for (var i = 0; i < 2; i++)
            {
                Transform a = Bone(HumanBodyBones.LeftUpperLeg + i), b = Bone(HumanBodyBones.LeftLowerLeg + i), c = Bone(HumanBodyBones.LeftFoot + i);
                if (a == null || b == null || c == null) continue;
                var at = rig.body.position + turn * (c.position - rig.body.position);
                ArmReach.Solve(a, b, c, at, a.position + rig.body.forward * 0.6f + Vector3.down * 0.3f, 1f, c.rotation);
            }
        }

        /// <summary>体を役の置き場に立たせる。体は役の子ではない（同じ体をほかのカットの役も使う）</summary>
        void Stand()
        {
            rig.body.SetPositionAndRotation(transform.TransformPoint(rig.seat), transform.rotation);
            if (rig.jaw != null) rig.jaw.localRotation = rig.jawRest;
        }

        void Clips(float t, float far)
        {
            if (rig.clips.Length == 0 || part.steps.Length == 0) return;
            if (!graph.IsValid()) Open();
            if (!graph.IsValid()) return;
            for (var i = 0; i < inputs.Length; i++) mixer.SetInputWeight(i, 0f);
            // 後の段ほど上に重ねる
            var rest = 1f;
            for (var i = part.steps.Length - 1; i >= 0 && rest > 1e-4f; i--)
            {
                var s = part.steps[i];
                if (i > 0 && t < s.at) continue;
                var w = i == 0 || s.fade <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, (t - s.at) / s.fade);
                w *= rest;
                rest -= w;
                var clip = rig.clips[s.clip];
                if (clip == null) continue;
                var rate = s.rate == 0f ? 1f : s.rate;
                float when;
                if (s.play == Play.Travel)
                    when = Mathf.Repeat(s.from + Mathf.Sign(rate) * far / Mathf.Max(0.05f, rig.strides[s.clip]), 1f) * clip.length;
                else if (s.play == Play.Loop)
                    when = Mathf.Repeat(s.from * clip.length + (t - s.at) * rate, clip.length);
                else
                    when = Mathf.Clamp(s.from * clip.length + (t - s.at) * rate, 0f, clip.length - 1e-3f);
                // 同じ段のクリップを二度使えるよう、入力は段ごとに持つ
                mixer.SetInputWeight(i, w);
                inputs[i].SetTime(when);
            }
            graph.Evaluate(0f);
            Stand();
        }

        void Open()
        {
            rig.animator.applyRootMotion = false;
            // 画面の外の人にも姿勢を書かせる。書かれないこまがあると、しぐさだけが前のこまの上に重なっていく
            rig.animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(name + ".Staged");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Motion", rig.animator);
            mixer = AnimationMixerPlayable.Create(graph, part.steps.Length);
            inputs = new AnimationClipPlayable[part.steps.Length];
            for (var i = 0; i < part.steps.Length; i++)
            {
                inputs[i] = AnimationClipPlayable.Create(graph, rig.clips[part.steps[i].clip]);
                inputs[i].SetApplyFootIK(false);
                graph.Connect(inputs[i], 0, mixer, i);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        void Find()
        {
            if (found) return;
            found = true;
            leftHand = HandAim.Of(rig.animator, rig.mirrored, false);
            rightHand = HandAim.Of(rig.animator, !rig.mirrored, true);
            Bound();
            low = new[]
            {
                Bone(HumanBodyBones.LeftFoot), Bone(HumanBodyBones.RightFoot),
                Bone(HumanBodyBones.LeftToes), Bone(HumanBodyBones.RightToes),
                Bone(HumanBodyBones.LeftLowerLeg), Bone(HumanBodyBones.RightLowerLeg),
                Bone(HumanBodyBones.Hips), Bone(HumanBodyBones.Chest), Bone(HumanBodyBones.Head),
                Bone(HumanBodyBones.LeftUpperArm), Bone(HumanBodyBones.RightUpperArm),
            };
            // ボーンから皮までの厚み。足首・つま先・膝・腰・胸・頭・肩
            thick = new[] { 0.09f, 0.09f, 0.03f, 0.03f, 0.065f, 0.065f, 0.12f, 0.12f, 0.09f, 0.07f, 0.07f };
        }

        static bool Handles(Kind kind) { return kind == Kind.Reach || kind == Kind.Nape || kind == Kind.Shield; }

        Transform Bone(HumanBodyBones bone) { return rig.animator.GetBoneTransform(bone); }

        /// <summary>見た目の左右から腕のボーンを引く。裏返した模型は左右の名が逆</summary>
        Transform Arm(HumanBodyBones leftBone, bool left)
        {
            var useLeft = left != rig.mirrored;
            return Bone(useLeft ? leftBone : leftBone + 1);
        }

        void Do(Act act, float t)
        {
            var w = Weight(act, t);
            if (w <= 1e-4f) return;
            switch (act.kind)
            {
                case Kind.Head:
                    Nod(act.a.x * w, act.a.y * w, act.a.z * w);
                    break;
                case Kind.Watch:
                    Watch(Point(act, act.a), w);
                    break;
                case Kind.Nape:
                    Nape(act.left, Quick(act, t));
                    break;
                case Kind.Shield:
                    Shield(Quick(act, t));
                    break;
                case Kind.Reach:
                    Reach(act.left, Point(act, act.a), Way(act, act.b), Way(act, act.c), Way(act, act.d), act.curl, act.grip, w, act.open, act.wrap, act.thumb, act.tip, steady: act.steady);
                    break;
                case Kind.Kneel:
                    // カットの途中で膝をつく人は、立っている置き場から動かさない。頭からついている人は、膝をついた所が置き場
                    if (act.at > 0f) rig.body.position += rig.body.forward * KneelAhead;
                    Kneel(Mathf.Clamp01((t - act.at) / Mathf.Max(0.01f, act.rise)));
                    break;
                case Kind.Fall:
                    rig.body.rotation = transform.rotation * Quaternion.Euler(act.a.x * w, act.a.y * w, act.a.z * w);
                    // うつ伏せでは足の甲を寝かせる。立った足首のままだと、つま先が突っ張って腕立て伏せに見える
                    if (act.a.x > 0f)
                        foreach (var foot in new[] { Bone(HumanBodyBones.LeftFoot), Bone(HumanBodyBones.RightFoot) })
                            if (foot != null && foot.childCount > 0) Point(foot, foot.GetChild(0), -rig.body.up + rig.body.forward * 0.15f, w * Mathf.Clamp01(act.a.x / 80f));
                    break;
                case Kind.Cry:
                    // 叫びは息のたびに開きが替わる
                    if (rig.jaw != null)
                        rig.jaw.localRotation = rig.jawRest * PersonMotion.JawTurn(act.a.x * w * (0.72f + 0.28f * Mathf.Sin((t + part.lag * 3f) * 7f)));
                    break;
                case Kind.Turn:
                    rig.body.rotation *= Quaternion.Euler(0f, act.a.y * w, 0f);
                    break;
            }
        }

        Vector3 Point(Act act, Vector3 p)
        {
            var from = act.space != null ? act.space : transform.parent;
            return from != null ? from.TransformPoint(p) : p;
        }

        Vector3 Way(Act act, Vector3 v)
        {
            var from = act.space != null ? act.space : transform.parent;
            return from != null ? from.TransformDirection(v) : v;
        }

        void Nod(float down, float right, float tilt)
        {
            var neck = Bone(HumanBodyBones.Neck);
            var head = Bone(HumanBodyBones.Head);
            // この模型の鎖骨は首のボーンの子なので、首を回すと両肩が付いて来る。肩は元の所へ戻す
            var left = Bone(HumanBodyBones.LeftShoulder);
            var other = Bone(HumanBodyBones.RightShoulder);
            Vector3 leftAt = left != null ? left.position : default(Vector3), otherAt = other != null ? other.position : default(Vector3);
            Quaternion leftTurn = left != null ? left.rotation : default(Quaternion), otherTurn = other != null ? other.rotation : default(Quaternion);
            Spin(neck, down * 0.45f, right * 0.45f, tilt * 0.45f);
            if (left != null) left.SetPositionAndRotation(leftAt, leftTurn);
            if (other != null) other.SetPositionAndRotation(otherAt, otherTurn);
            Spin(head, down * 0.55f, right * 0.55f, tilt * 0.55f);
        }

        void Spin(Transform t, float down, float right, float tilt)
        {
            if (t == null) return;
            t.rotation = Quaternion.AngleAxis(right, rig.body.up) * Quaternion.AngleAxis(down, rig.body.right)
                * Quaternion.AngleAxis(-tilt, rig.body.forward) * t.rotation;
        }

        void Watch(Vector3 at, float w)
        {
            var head = Bone(HumanBodyBones.Head);
            if (head == null) return;
            var to = transform.InverseTransformDirection(at - head.position);
            var right = Mathf.Clamp(Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg, -82f, 82f);
            var down = Mathf.Clamp(-Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg, -40f, 45f);
            Nod(down * w, right * w, 0f);
        }

        /// <summary>頭へ上げる手の重み。出だしを速く、着く前を遅くする。なりきった後と戻りは <see cref="Weight"/> と同じ</summary>
        static float Quick(Act act, float t)
        {
            var u = act.rise > 0f ? (t - act.at) / act.rise : 1f;
            return u < 1f ? Mathf.Clamp01(u) * (1.1f - 0.1f * Mathf.Clamp01(u)) * act.amount : Weight(act, t);
        }

        /// <summary>手をうなじへ上げる時にすくめる肩。度</summary>
        const float NapeShrug = 9f;

        void Nape(bool left, float w)
        {
            var neck = Bone(HumanBodyBones.Neck);
            if (neck == null) return;
            var side = left ? -1f : 1f;
            Raise(left != rig.mirrored, NapeShrug * w);
            // 手首は首の横に来て、指が後ろへ回る。首は胸に付いて動くので、狙いも胸の傾きに付ける。
            // 肘は斜め前へ向け、体が前へ折れるほど内へ寄せる。真横へ開くと、頭の後ろで手を組んでくつろぐ形に見える
            var frame = tilt * rig.body.rotation;
            var bent = Mathf.Sin(Mathf.Min(90f, Vector3.Angle(frame * Vector3.up, rig.body.up)) * Mathf.Deg2Rad);
            var at = neck.position + frame * new Vector3(side * 0.10f, 0.07f + side * 0.01f, -0.03f);
            at = Clear(left, at, frame * new Vector3(-side * 0.3f, 1f, -0.2f));
            Reach(left, at, frame * new Vector3(-side * 0.75f, 0.1f, -0.55f), frame * new Vector3(0.5f * side, 0.15f, -0.85f),
                frame * new Vector3(side * Mathf.Lerp(0.6f, 0.35f, bent), 0.15f, 0.85f), 0.45f, 0.3f, w, fold: true);
        }

        /// <summary>肘を折りたためる限り。度。これより近い狙いは、腕が自分に重なる</summary>
        const float Elbow = 138f;

        /// <summary>肩に近すぎる狙い at を、肘が <see cref="Elbow"/> で届く所まで way の向きへ離す</summary>
        Vector3 Clear(bool left, Vector3 at, Vector3 way)
        {
            Transform upper = Arm(HumanBodyBones.LeftUpperArm, left), lower = Arm(HumanBodyBones.LeftLowerArm, left), end = Arm(HumanBodyBones.LeftHand, left);
            if (upper == null || lower == null || end == null) return at;
            float u = Vector3.Distance(upper.position, lower.position), l = Vector3.Distance(lower.position, end.position);
            var near2 = u * u + l * l + 2f * u * l * Mathf.Cos(Elbow * Mathf.Deg2Rad);
            var gap = at - upper.position;
            if (gap.sqrMagnitude >= near2) return at;
            way.Normalize();
            var k = Vector3.Dot(gap, way);
            return at + way * (-k + Mathf.Sqrt(k * k + near2 - gap.sqrMagnitude));
        }

        void Shield(float w)
        {
            var head = Bone(HumanBodyBones.Head);
            if (head == null) return;
            foreach (var left in new[] { true, false })
            {
                var side = left ? -1f : 1f;
                var at = head.position + rig.body.rotation * new Vector3(side * 0.11f, 0.11f, -0.03f);
                Reach(left, at, rig.body.rotation * new Vector3(-side * 0.6f, 0.8f, -0.4f), rig.body.rotation * new Vector3(side, 0.4f, 0f),
                    rig.body.rotation * new Vector3(side, -0.2f, 0.7f), 0.5f, 0.3f, w, fold: true);
            }
        }

        void Reach(bool left, Vector3 at, Vector3 fingers, Vector3 back, Vector3 pole, float curl, float grip, float w,
            float open = 0f, float wrap = 0f, Vector3 thumb = default(Vector3), Vector3 tip = default(Vector3), bool fold = false, bool steady = false)
        {
            var upper = Arm(HumanBodyBones.LeftUpperArm, left);
            var lower = Arm(HumanBodyBones.LeftLowerArm, left);
            var end = Arm(HumanBodyBones.LeftHand, left);
            if (upper == null || lower == null || end == null) return;
            var hand = left ? leftHand : rightHand;
            // 届いた形を先に解き、途中は肩・肘・手首の角を混ぜる。手の置き場を混ぜると、伸びた腕の肘の向きが定まらず一こまで跳ねる
            Quaternion keepUpper = upper.localRotation, keepLower = lower.localRotation, keepEnd = end.localRotation, was = end.rotation;
            // 頭へ上げる腕は、束ねた姿勢（腕を横へ伸ばした形）から解く。クリップの振りから解くと、腕を後ろへ振ったこまだけ
            // 上腕と前腕のひねりが反対へ回り、手首が一こまで裏返る
            fold &= unwinds && !rig.mirrored;
            if (fold) Unwind(left, upper, lower, end);
            ArmReach.Solve(upper, lower, end, at, upper.position + pole, 1f);
            var rest = Quaternion.Inverse(lower.rotation) * end.rotation;
            hand.Turn(fingers, back, 1f);
            if (!rig.mirrored) Ease(lower, end, fingers, back);
            Share(lower, end, rest);
            if (w < 1f)
            {
                Quaternion full = end.localRotation, done = end.rotation;
                if (fold)
                {
                    Quaternion doneUpper = Bent(upper, lower, end), doneLower = Crook(upper, lower, end);
                    upper.localRotation = keepUpper;
                    lower.localRotation = keepLower;
                    Rise(left, upper, lower, end, at, pole, doneUpper, doneLower, w);
                }
                else
                {
                    upper.localRotation = Quaternion.Slerp(keepUpper, upper.localRotation, w);
                    lower.localRotation = Quaternion.Slerp(keepLower, lower.localRotation, w);
                }
                if (steady) end.rotation = Quaternion.Slerp(was, done, w * w * w);
                else end.localRotation = Quaternion.Slerp(keepEnd, full, w);
            }
            // 腕より先に指を曲げると、宙で手がしおれて見える
            if (steady) w = w * w * w;
            hand.Open(w * open);
            hand.Curl(curl, grip, w);
            hand.Wrap(thumb, tip, w * wrap);
        }

        /// <summary>
        /// 頭へ上げる腕の途中の形。腕は今のクリップの形、at と pole は届いた所と肘を向ける所、doneUpper と doneLower は届いた形での
        /// 上腕と前腕のひねり（<see cref="Bent"/>・<see cref="Crook"/>）。
        /// 肘を先に畳み、手首は胸の前の近くから顔の横を通って1つの弧で上がる。肩・肘の角をそのまま混ぜると、前腕が横へ開いて拳が頭の横の上を回る。
        /// 肘を手首の向きと同じ速さで畳むと、伸びた腕を前へ突き出してから頭へ運ぶ形に見える
        /// </summary>
        void Rise(bool left, Transform upper, Transform lower, Transform end, Vector3 at, Vector3 pole, Quaternion doneUpper, Quaternion doneLower, float w)
        {
            var side = left ? -1f : 1f;
            var frame = tilt * rig.body.rotation;
            Vector3 shoulder = upper.position, elbow = lower.position, wrist = end.position;
            float a = Vector3.Distance(shoulder, elbow), b = Vector3.Distance(elbow, wrist);
            Vector3 from = wrist - shoulder, to = at - shoulder;
            var fold = Mathf.Lerp(Vector3.Angle(elbow - shoulder, wrist - elbow), Folded(a, b, to.magnitude), Mathf.Clamp01(w / FoldBy)) * Mathf.Deg2Rad;
            var far = Mathf.Sqrt(a * a + b * b + 2f * a * b * Mathf.Cos(fold));
            // 伸びきった腕は肘の向きが決まらないので、後ろの外へわずかに寄せておく
            var bow = Vector3.ProjectOnPlane(elbow - shoulder, from) + frame * new Vector3(side * 0.004f, 0f, -0.02f);
            var aim = shoulder + Bow(from, frame * new Vector3(side * -0.30f, 0.32f, 0.64f), to, Mathf.Pow(w, Trail)) * far;
            var hint = shoulder + Bow(bow, frame * new Vector3(side * 1.05f, -0.94f, 0.11f), pole, w);
            // 今のひねりは、寄せた後の肘の面から測る。寄せる前の面から測ると、伸びた腕が上げ始めの1こまで一度にひねられる
            Quaternion wasUpper = Quaternion.Inverse(Quaternion.LookRotation(elbow - shoulder, -bow)) * upper.rotation;
            Quaternion wasLower = Quaternion.Inverse(Quaternion.LookRotation(wrist - elbow, -bow)) * lower.rotation;
            var twist = Mathf.Pow(w, Untwist);
            ArmReach.Solve(upper, lower, end, aim, hint, 1f);
            // 上腕と前腕のひねりは、肘の曲がる面から見た角で混ぜる。腕の向きの最短の回転で混ぜると、
            // 途中で肘が裏へ曲がる形になって袖が裂ける
            Vector3 arm = lower.position - shoulder, fore = end.position - lower.position;
            upper.rotation = Quaternion.LookRotation(arm, fore) * Quaternion.Slerp(wasUpper, doneUpper, twist);
            lower.rotation = Quaternion.LookRotation(fore, -arm) * Quaternion.Slerp(wasLower, doneLower, twist);
        }

        /// <summary>肘の曲がる面から見た、上腕の向き</summary>
        static Quaternion Bent(Transform upper, Transform lower, Transform end)
        {
            return Quaternion.Inverse(Quaternion.LookRotation(lower.position - upper.position, end.position - lower.position)) * upper.rotation;
        }

        /// <summary>肘の曲がる面から見た、前腕の向き</summary>
        static Quaternion Crook(Transform upper, Transform lower, Transform end)
        {
            return Quaternion.Inverse(Quaternion.LookRotation(end.position - lower.position, upper.position - lower.position)) * lower.rotation;
        }

        /// <summary>頭へ上げる腕で、肘を畳みきる重みと、手首の向きの進み方の指数と、ひねりの進み方の指数。肘を先に畳んで、手を体の近くで上げる</summary>
        const float FoldBy = 0.60f, Trail = 1.81f, Untwist = 2.0f;

        /// <summary>長さ a と b の腕で far 離れた所へ届く時の、肘を畳む角。度。0 が伸びきった形</summary>
        static float Folded(float a, float b, float far)
        {
            return Mathf.Acos(Mathf.Clamp((far * far - a * a - b * b) / (2f * a * b), -1f, 1f)) * Mathf.Rad2Deg;
        }

        /// <summary>向き a から b へ、mid の側を通って回る途中の向き</summary>
        static Vector3 Bow(Vector3 a, Vector3 mid, Vector3 b, float k)
        {
            a.Normalize(); mid.Normalize(); b.Normalize();
            return Vector3.Slerp(Vector3.Slerp(a, mid, k), Vector3.Slerp(mid, b, k), k).normalized;
        }

        /// <summary>束ねた姿勢の、胸から見た上腕・上腕から見た前腕・前腕から見た手の向き。左、右の順</summary>
        readonly Quaternion[] bound = new Quaternion[6];
        bool unwinds;

        /// <summary>腕を束ねた姿勢に戻す。left は見た目の左右</summary>
        void Unwind(bool left, Transform upper, Transform lower, Transform end)
        {
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            if (!unwinds || chest == null) return;
            var i = left ? 0 : 3;
            upper.rotation = chest.rotation * bound[i];
            lower.localRotation = bound[i + 1];
            end.localRotation = bound[i + 2];
        }

        /// <summary>束ねた姿勢の腕の向きを、体のメッシュの bindposes から読む</summary>
        void Bound()
        {
            var smr = SkinPoint.BodyOf(rig.animator);
            var chest = Bone(HumanBodyBones.UpperChest) ?? Bone(HumanBodyBones.Chest);
            if (smr == null || smr.sharedMesh == null || chest == null) return;
            var c = Array.IndexOf(smr.bones, chest);
            var binds = smr.sharedMesh.bindposes;
            if (c < 0) return;
            for (var i = 0; i < 2; i++)
            {
                var upper = Bone(HumanBodyBones.LeftUpperArm + i);
                var u = Array.IndexOf(smr.bones, upper);
                var rest = ArmReach.RestOf(smr, upper, Bone(HumanBodyBones.LeftLowerArm + i), Bone(HumanBodyBones.LeftHand + i));
                if (u < 0 || !rest.valid) return;
                bound[i * 3] = binds[c].rotation * Quaternion.Inverse(binds[u].rotation);
                bound[i * 3 + 1] = rest.lower;
                bound[i * 3 + 2] = rest.hand;
            }
            unwinds = true;
        }

        /// <summary>手首を曲げられる限り。甲と手のひらの側、親指と小指の側。度</summary>
        const float WristBend = 60f, WristSide = 25f;

        /// <summary>前腕から見て手首が折れすぎる分だけ、手の向きを前腕の側へ戻す。手首の所は変えない</summary>
        static void Ease(Transform lower, Transform end, Vector3 fingers, Vector3 back)
        {
            var arm = (end.position - lower.position).normalized;
            fingers.Normalize();
            var up = Vector3.ProjectOnPlane(back, fingers).normalized;
            var side = Vector3.Cross(up, fingers);
            var across = Mathf.Asin(Mathf.Clamp(Vector3.Dot(arm, side), -1f, 1f)) * Mathf.Rad2Deg;
            var over = Mathf.Atan2(Vector3.Dot(arm, up), Vector3.Dot(arm, fingers)) * Mathf.Rad2Deg;
            end.rotation = Quaternion.AngleAxis(across - Mathf.Clamp(across, -WristSide, WristSide), up)
                * Quaternion.AngleAxis(Mathf.Clamp(over, -WristBend, WristBend) - over, side) * end.rotation;
        }

        /// <summary>
        /// 手首のひねりを前腕へ分ける。手だけを回すと手首の皮が絞られ、前腕の差込口が手と別の向きに残る。
        /// ひねりは、手を回す前の手首の形から数える
        /// </summary>
        static void Share(Transform lower, Transform end, Quaternion rest)
        {
            var axis = lower.InverseTransformPoint(end.position).normalized;
            var turn = Quaternion.Inverse(lower.rotation) * end.rotation * Quaternion.Inverse(rest);
            var along = Vector3.Dot(new Vector3(turn.x, turn.y, turn.z), axis);
            var angle = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(along, turn.w) * Mathf.Rad2Deg);
            var hold = end.rotation;
            lower.rotation = lower.rotation * Quaternion.AngleAxis(angle * 0.65f, axis);
            end.rotation = hold;
        }

        /// <summary>膝が床に着く所。膝をつくしぐさの秒に対する割合。残りで、腰が踵の方へ沈む</summary>
        const float KneesDown = 0.68f;

        /// <summary>立っている時の置き場を、膝をついた時より後ろへ離す m。足をその場に残して膝を前へ折ると、体はこれだけ前へ出る</summary>
        const float KneelAhead = 0.22f;

        /// <summary>膝が着いた時の腿の前への傾きと、膝が着くまでに上がる踵。度</summary>
        const float ThighAtLanding = 8f, HeelLift = 50f;

        /// <summary>膝をついた腿の向き。左右で少し変える</summary>
        static readonly Vector3[] Thighs = { new Vector3(-0.1f, -0.75f, 0.62f), new Vector3(0.1f, -0.85f, 0.5f) };

        /// <summary>
        /// 膝をつく。u は 0〜1。足をその場に残したまま膝を前へ折って腰を落とし（初めは遅く、後は速く）、
        /// 膝が着いてから腰を後ろへ沈めて足の甲を寝かせる。腿と脛の向きを混ぜて済ませると、体が板のまま倒れて足が後ろへ流れる
        /// </summary>
        void Kneel(float u)
        {
            var legs = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg };
            var a = new Transform[2];
            var b = new Transform[2];
            var c = new Transform[2];
            Vector3[] knee = new Vector3[2], down = new Vector3[2], stand = new Vector3[2];
            Quaternion[] flat = new Quaternion[2], still = new Quaternion[2];
            for (var i = 0; i < 2; i++)
            {
                a[i] = Bone(legs[i]);
                b[i] = Bone(legs[i] + 2);
                c[i] = Bone(legs[i] + 4);
                if (a[i] == null || b[i] == null || c[i] == null) return;
                Quaternion keepA = a[i].rotation, keepB = b[i].rotation;
                still[i] = c[i].rotation;
                stand[i] = c[i].position - a[i].position;
                var thigh = Thighs[i];
                if (rig.mirrored) thigh.x = -thigh.x;
                Point(a[i], b[i], rig.body.rotation * thigh, 1f);
                Point(b[i], c[i], rig.body.rotation * new Vector3(0f, -0.02f, -1f), 1f);
                var toe = c[i].childCount > 0 ? c[i].GetChild(0) : null;
                if (toe != null) Point(c[i], toe, rig.body.rotation * new Vector3(0f, -0.35f, -0.95f), 1f);
                knee[i] = b[i].position - a[i].position;
                down[i] = c[i].position - a[i].position;
                flat[i] = c[i].rotation;
                if (u >= 1f) continue;
                a[i].rotation = keepA;
                b[i].rotation = keepB;
                c[i].rotation = still[i];
            }
            if (u >= 1f) return;

            // 腰の道。前後（ahead）は膝をついた置き場から、上下（lift）は立った高さから測る
            var fwd = rig.body.forward;
            var up = Vector3.up;
            var mid = (knee[0] + knee[1]) * 0.5f;
            var reach = new Vector2(Vector3.Dot(mid, fwd), mid.y);
            var thighLong = reach.magnitude;
            const float kneeSkin = 0.065f;
            // 立った形の足首は床から 9 cm
            var tall = 0.09f - (stand[0].y + stand[1].y) * 0.5f;
            var fall = Mathf.Clamp01(u / KneesDown);
            var settle = Mathf.SmoothStep(0f, 1f, (u - KneesDown) / (1f - KneesDown));
            var lean = Mathf.Lerp(ThighAtLanding * Mathf.Deg2Rad, Mathf.Atan2(reach.x, -reach.y), settle);
            var ahead = reach.x - Mathf.Sin(lean) * thighLong;
            var lift = Mathf.Cos(lean) * thighLong + kneeSkin - tall;
            ahead = Mathf.Lerp(-KneelAhead, ahead, Mathf.Pow(fall, 1.4f));
            lift *= Mathf.Pow(fall, 1.9f);
            var before = new[] { a[0].position, a[1].position };
            rig.body.position += fwd * ahead + up * lift;
            for (var i = 0; i < 2; i++)
            {
                var floor = before[i].y - tall;
                var from = before[i] + stand[i] - fwd * KneelAhead;
                var to = before[i] + down[i];
                to.y = floor + 0.057f;
                var landed = to + up * 0.05f;
                var ankle = u < KneesDown ? Vector3.Lerp(from, landed, Mathf.SmoothStep(0f, 1f, fall)) : Vector3.Lerp(landed, to, settle);
                var raised = Quaternion.AngleAxis(HeelLift * Mathf.SmoothStep(0f, 1f, fall), rig.body.right) * still[i];
                ArmReach.Solve(a[i], b[i], c[i], ankle, a[i].position + knee[i] + fwd * 0.5f, 1f, Quaternion.Slerp(raised, flat[i], settle));
            }
        }

        static void Point(Transform bone, Transform child, Vector3 way, float w)
        {
            var goal = Quaternion.FromToRotation(child.position - bone.position, way) * bone.rotation;
            bone.rotation = Quaternion.Slerp(bone.rotation, goal, w);
        }

        // ---- 背の傾き ------------------------------------------------------

        /// <summary>胸で反る・横へ倒す角と、ひねる角の限り。度。これに近づくほど、残りを骨盤が受け持つ</summary>
        const float ChestBend = 30f, ChestTwist = 26f;

        /// <summary>傾きのしぐさが胸を回した分（世界の向き）。胸に付いて動く手の狙いに掛ける</summary>
        Quaternion tilt = Quaternion.identity;

        static bool Whole(Kind kind) { return kind == Kind.Fall || kind == Kind.Turn; }

        /// <summary>
        /// 傾きのしぐさを合わせて、腰と背へ分けて掛ける。forward は足す前かがみ（度）。
        /// この模型の腿は背のボーンの子なので、背を回すと脚が付いて来て、足が床を滑る。腿は傾ける前の所と向きへ戻す
        /// </summary>
        void Bend(float t, float forward)
        {
            var sum = new Vector3(0f, forward, 0f);
            var folded = 0f;
            for (var i = 0; i < part.acts.Length; i++)
            {
                var act = part.acts[i];
                if (act.kind == Kind.Lean) sum += act.a * Weight(act, t);
                else if (act.kind == Kind.Kneel || act.kind == Kind.Fall) folded = Mathf.Max(folded, Weight(act, t));
            }
            tilt = Quaternion.identity;
            if (sum.sqrMagnitude < 1e-6f) return;
            var left = Bone(HumanBodyBones.LeftUpperLeg);
            var right = Bone(HumanBodyBones.RightUpperLeg);
            var hips = Bone(HumanBodyBones.Hips);
            if (left == null || right == null || hips == null) return;
            Vector3 leftAt = left.position, rightAt = right.position;
            Quaternion leftTurn = left.rotation, rightTurn = right.rotation;

            // 前かがみの股関節と胸への分け方は、ほかの場面の人と同じにする。反る時は胸だけで反る
            float hinge = 0f, back = sum.y;
            if (sum.y > 0f) HipHinge.Split(sum.y, out hinge, out back);
            var onChest = new Vector3(Within(sum.x, ChestBend), Within(back, ChestBend), Within(sum.z, ChestTwist));
            // 骨盤は股の付け根を軸に倒す
            var pivot = (leftAt + rightAt) * 0.5f;
            var fold = Tilted(sum - onChest);
            hips.rotation = fold * hips.rotation;
            hips.position += pivot - (left.position + right.position) * 0.5f;
            var curl = Tilted(onChest * 0.5f);
            foreach (var bone in new[] { HumanBodyBones.Chest, HumanBodyBones.UpperChest })
            {
                var t0 = Bone(bone);
                if (t0 != null) t0.rotation = curl * t0.rotation;
            }
            tilt = curl * curl * fold;
            left.SetPositionAndRotation(leftAt, leftTurn);
            right.SetPositionAndRotation(rightAt, rightTurn);

            var standing = (1f - folded) * (1f - Mathf.Clamp01(Mathf.Abs(Travelled(part.pace, t + 0.1f) - Travelled(part.pace, t - 0.1f)) / 0.06f));
            if (standing > 1e-3f && !rig.mirrored) Balance(hips, HipHinge.BackMost * Mathf.Sin(sum.y * Mathf.Deg2Rad) * standing);
        }

        /// <summary>x = 右へ倒す、y = 前へ倒す、z = ひねる角（度）を、置き場の軸で回す向きにする</summary>
        Quaternion Tilted(Vector3 angles)
        {
            return Quaternion.AngleAxis(angles.y, transform.right) * Quaternion.AngleAxis(-angles.x, transform.forward) * Quaternion.AngleAxis(angles.z, transform.up);
        }

        /// <summary>limit へなだらかに頭打ちになる角。小さい角はそのまま通す</summary>
        static float Within(float angle, float limit)
        {
            var u = angle / limit;
            return angle / Mathf.Pow(1f + u * u * u * u, 0.25f);
        }

        /// <summary>足を床に残したまま、腰を back m だけ後ろへ引く</summary>
        void Balance(Transform hips, float back)
        {
            var legs = new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg };
            var feet = new Vector3[2];
            var turns = new Quaternion[2];
            var drop = 0f;
            for (var i = 0; i < 2; i++)
            {
                Transform a = Bone(legs[i]), b = Bone(legs[i] + 2), c = Bone(legs[i] + 4);
                if (a == null || b == null || c == null) return;
                feet[i] = c.position;
                turns[i] = c.rotation;
                var far = a.position - transform.forward * back - c.position;
                var reach = (Vector3.Distance(a.position, b.position) + Vector3.Distance(b.position, c.position)) * 0.998f;
                var flat = far.x * far.x + far.z * far.z;
                drop = Mathf.Max(drop, far.y - Mathf.Sqrt(Mathf.Max(0f, reach * reach - flat)));
            }
            hips.position -= transform.forward * back + Vector3.up * drop;
            for (var i = 0; i < 2; i++)
            {
                Transform a = Bone(legs[i]), b = Bone(legs[i] + 2), c = Bone(legs[i] + 4);
                ArmReach.Solve(a, b, c, feet[i], b.position + transform.forward * 0.6f, 1f, turns[i]);
            }
        }

        // ---- 強ばり --------------------------------------------------------

        /// <summary>強さ 1 度あたりの、背の前かがみ・肩の上がり・頭の引き。度</summary>
        const float SpasmLean = 1.8f, SpasmShrug = 3.6f, SpasmHead = -1.6f;

        /// <summary>
        /// 強ばりの入り具合。0〜1。0.75〜1.05 秒ごとに、2 こまで入って 4〜5 こまで抜ける。
        /// こまごとに向きの替わる揺れを背に掛けると、体に芯が無く見える
        /// </summary>
        public static float Spasm(float t, float seed)
        {
            // どの人も同じ秒に縮まないよう、数え始めを人ごとにずらす
            var from = -4f - Mathf.Repeat(seed * 5.3f, 1f) * 0.8f;
            for (var i = 0; i < 64; i++)
            {
                var span = 0.75f + 0.3f * Mathf.Repeat(Mathf.Sin(i * 12.9898f + seed * 78.233f) * 43758.547f, 1f);
                if (t >= from + span) { from += span; continue; }
                var since = Mathf.Max(0f, t - from);
                var into = Mathf.SmoothStep(0f, 1f, since / (2f / PrologueBeats.Fps));
                return into * (1f - Mathf.SmoothStep(0f, 1f, (since - 2f / PrologueBeats.Fps) / (4.5f / PrologueBeats.Fps)));
            }
            return 0f;
        }

        /// <summary>肩を up 度だけ上げ、頭を down 度だけ下げる（負で引く）</summary>
        void Shrug(float up, float down)
        {
            if (up <= 1e-3f) return;
            Raise(true, up);
            Raise(false, up);
            Nod(down, 0f, 0f);
        }

        /// <summary>片方の鎖骨を up 度だけ上げる。腕の向きは変えない。left はボーンの名の左右</summary>
        void Raise(bool left, float up)
        {
            var shoulder = Bone(left ? HumanBodyBones.LeftShoulder : HumanBodyBones.RightShoulder);
            var arm = Bone(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            if (shoulder == null || arm == null) return;
            var turn = arm.rotation;
            var axis = Vector3.Cross(arm.position - shoulder.position, rig.body.up);
            if (axis.sqrMagnitude < 1e-8f) return;
            shoulder.rotation = Quaternion.AngleAxis(up, axis) * shoulder.rotation;
            arm.rotation = turn;
        }

        void Ground()
        {
            var floor = transform.position.y;
            var gap = float.MaxValue;
            for (var i = 0; i < low.Length; i++)
                if (low[i] != null) gap = Mathf.Min(gap, low[i].position.y - thick[i] - floor);
            if (gap < 1e5f) rig.body.position -= Vector3.up * gap;
        }

        void Glow(float t)
        {
            if (rig.napes.Length == 0) return;
            if (paint == null) paint = new MaterialPropertyBlock();
            var burnt = t >= part.burntAt - 1e-3f;
            var c = burnt ? part.napeBurnt : part.napeCalm;
            if (burnt && part.burntFor > 0f) c *= Mathf.Clamp01(1f - (t - part.burntAt) / part.burntFor);
            for (var i = 0; i < rig.napes.Length; i++)
            {
                if (rig.napes[i] == null) continue;
                paint.SetColor(BaseColorId, c * (i == 0 ? 1f : 2f));
                rig.napes[i].SetPropertyBlock(paint);
            }
        }

        void OnDisable() { Close(); }
        void OnDestroy() { Close(); }

        /// <summary>動きの入れ物を捨てる。エディタで撮った後にも呼ぶ</summary>
        public void Close()
        {
            if (graph.IsValid()) graph.Destroy();
        }
    }
}
