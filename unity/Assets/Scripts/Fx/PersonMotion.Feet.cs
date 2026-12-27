using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace HalfAware
{
    /// <summary>
    /// 足の固定。止まる・歩き出す・その場で向きを変える・一度きりの動きに入る時と出る時に、着いた足を床に留めて踏み替える。
    ///
    /// 動きをこまで替えると、足の場所も一こまで替わって床を滑る。替わり目では見えていた足の世界の場所を掴み、
    /// 立ちへ移る時は一歩ずつ持ち上げて運び、歩きへ移る時はその足が前へ出る番に放す。
    /// 替わり目が済んだ足は動きのままに戻すので、歩き続けている人と立ち続けている人の絵は変わらない。
    /// 座った人と、足首を付け直す模型（<see cref="feet"/>）には掛けない
    /// </summary>
    public sealed partial class PersonMotion
    {
        /// <summary>立っている人が一こまで向きを変える上限。度</summary>
        public const float StandTurnPerTick = 12f;
        /// <summary>頭が体より先に向くこま数と、その角の上限。度</summary>
        public const int LeadTicks = 2;
        public const float LeadMost = 30f;
        /// <summary>踏み替えずに寄せてよいずれ。m と度</summary>
        public const float SettleGap = 0.03f, SettleTurn = 10f;
        /// <summary>向きを変えている途中で踏み替えるずれ。m と度</summary>
        const float TurnGap = 0.1f, TurnTurn = 30f;
        /// <summary>一歩で足首を持ち上げる高さ。m</summary>
        const float StepLift = 0.035f;
        /// <summary>一歩のこま数。近い所と遠い所</summary>
        const int StepShort = 2, StepLong = 3;
        /// <summary>立ちの足が一こまでこれより動いたら掴む。m と度</summary>
        const float SlipGap = 0.012f, SlipTurn = 4f;
        /// <summary>歩きの着いた足が一こまでこれより滑るなら掴む。m</summary>
        const float WalkSlip = 0.02f;
        /// <summary>見えている足が一こまでこれより動いていたら、着いていないとみなす。m</summary>
        const float AirGap = 0.03f;
        /// <summary>留めた足へ届かせるために腰を下げる上限。m</summary>
        const float DropMost = 0.08f;
        /// <summary>歩きと立ちで、腰が一こまに上がってよい m。止まった時に、低い腰が立ちの高さへ跳ねないようにする</summary>
        const float RiseMost = 0.05f;
        /// <summary>着いた足のかかとを上げてつま先で支える上限と、体に対してねじれてよい上限。度</summary>
        const float HeelMost = 50f, TwistMost = 36f;
        /// <summary>着けた足のつま先が床より下へ出てよい深さと、着けた足首の床からの低さの限り。m</summary>
        const float ToeUnder = 0.01f, AnkleLow = 0.06f;
        /// <summary>動きのままの歩きの足のつま先が、床より下へ出てよい深さ。m</summary>
        const float ToeDeep = 0.035f;
        /// <summary>かかとを上げ始める、腰を下げる量。m</summary>
        const float HeelFrom = 0.02f;
        /// <summary>一度きりの動きに入ってから、もう一方の足が着くのを待つこま数の上限</summary>
        const int ActWait = 4;
        /// <summary>もう一方のつま先よりこれだけ高い足は浮いている。m</summary>
        const float HighGap = 0.05f;
        /// <summary>足を早く着けるために、一こまで余分に進める周期の上限</summary>
        const float HurryMost = 0.08f;
        /// <summary>留めた足がこれだけ届かなくなったら、もう一方をすぐ着ける。m</summary>
        const float ReachSoon = 0.02f;
        /// <summary>歩きながら曲がって、留めた足が動きの足より横へこれだけ外れたら、もう一方を急いで着ける。m と、一こまで進める周期</summary>
        const float StrayMost = 0.12f, StrayHurry = 0.22f;
        /// <summary>歩き出しでこれより大きく回るなら、小さく踏み替えながら回り、残りがこれより小さくなってから足を前へ出す。度</summary>
        const float SpinFrom = 60f, SpinTo = 25f;
        /// <summary>踏み替えながら回る間の、一こまで向きを変える上限。度</summary>
        const float SpinPerTick = 22f;
        /// <summary>踏み替えながら回る間に、留めた足が次のこまで体よりこれだけ後ろへ残るなら、残りの向きは歩きながら回す。m</summary>
        const float SpinBack = 0.45f;
        /// <summary>回りながら前へ出す足を、着いている足よりこれだけ外側に通す。m</summary>
        const float SpinClear = 0.02f;
        /// <summary>踏み替える先が体より前へ出てよい上限。立ちの高さの腰から脚が届く所まで。m</summary>
        const float SpinFore = 0.26f;
        /// <summary>後ろの足を放す最初のこまに、歩きの一こま分のうちどれだけ運ぶか</summary>
        const float SpinPush = 0.1f;
        /// <summary>立ちの形へ寄り切るのを待つこま数</summary>
        const int WaitMost = 12;
        /// <summary>一こまでこれより離れたら、演出が人を別の所へ移したとみなす。m</summary>
        const float FarGap = 0.8f;

        enum Sole
        {
            /// <summary>動きのまま</summary>
            Free,
            /// <summary>世界の場所に留める</summary>
            Held,
            /// <summary>持ち上げて立ちの置き場へ運ぶ</summary>
            Step,
            /// <summary>歩きの、前へ出る番のあいだに動きへ戻す</summary>
            Swing,
            /// <summary>何こまかで動きへ寄せる</summary>
            Ease,
            /// <summary>浮いていた足。姿勢の移り（<see cref="Melt"/>）に任せる</summary>
            Loose,
        }

        struct FootHold
        {
            public Sole how;
            /// <summary>留めた所か、運び始め・寄せ始めの所</summary>
            public Vector3 at;
            public Quaternion turn;
            public int done, span, wait;
            /// <summary>運ぶ先での体の向き</summary>
            public float yaw;
            /// <summary>掴んだ時の根の高さ。段を上がった後も、着いた足は元の床で見る</summary>
            public float floor;
            /// <summary>放し始めた時の、着くまでの周期</summary>
            public float left;
            /// <summary>回って歩き出す一歩で運ぶ足か。一歩目は立ちの置き場へ着け、次の足は遅れずに前へ出す</summary>
            public bool spun;
            /// <summary>前のこまに見えていた所と、一こまで動いた m</summary>
            public Vector3 was;
            public Quaternion wasTurn;
            public float pace;
            /// <summary>今と前のこまの、動きのままの足</summary>
            public Vector3 aim, wasAim;
            public Quaternion aimTurn;
        }

        enum Footwork { Stand, Walk, Run, Act }

        /// <summary>歩きの一周期の中で、左足が最も後ろ・横に並ぶ・最も前の位相と、右足の同じ三つ</summary>
        struct Paces { public float backL, passL, foreL, backR, passR, foreR; }

        static readonly Dictionary<AnimationClip, Paces> Cycles = new Dictionary<AnimationClip, Paces>();
        /// <summary>歩きの一周期を読む細かさ</summary>
        const int PaceSamples = 48;

        Paces paces;
        bool paced;
        readonly FootHold[] soles = new FootHold[2];
        bool footed;
        Footwork work;
        /// <summary>足をまだ進めていないこま数。<see cref="Refresh"/> の置き直しでは 0</summary>
        int footTicks;
        /// <summary>体が向こうとしている向き。度</summary>
        float turnTo;
        /// <summary>頭が体より先に向いている角と、体が待ったこま数</summary>
        float headLead;
        int leadWait;
        /// <summary>前のこまの体と根の場所、体の向き。一度きりの動きの間は、体を据えたまま根だけが進む</summary>
        Vector3 bodyWas, rootWas;
        float yawWas;
        /// <summary>前のこまの腰の高さ。体の置き場から</summary>
        float hipWas;
        /// <summary>次のこままでに早める歩きの周期</summary>
        float skip;
        /// <summary>立ちの形での両足首。模型の根から見た場所と向き</summary>
        bool rested;
        readonly Vector3[] restAt = new Vector3[2];
        readonly Quaternion[] restTurn = new Quaternion[2];

        /// <summary>足を留める人か</summary>
        bool Steps { get { return !seated && feet.Length == 0 && lifeLegs.Length == 6 && body != null && shift <= 0f; } }

        Footwork Working { get { return act != null ? Footwork.Act : gait == Gait.Stand ? Footwork.Stand : gait == Gait.Run ? Footwork.Run : Footwork.Walk; } }

        /// <summary>頭から流し直す時に忘れる。歩きの周期は動きごとに一度だけ読む</summary>
        void FreshFeet()
        {
            footed = rested = paced = spinning = false;
            skip = 0f;
            footTicks = 0;
            headLead = 0f;
            greeting = false;
            paceMost = 0f;
            leadWait = 0;
            turnTo = transform.eulerAngles.y;
            if (walk == null || !graph.IsValid() || !Steps) return;
            if (!Cycles.TryGetValue(walk, out paces))
            {
                paces = ReadPaces();
                Cycles[walk] = paces;
            }
            paced = true;
        }

        /// <summary>歩きだけを流して、左右の足首の前後の差が最も開く位相と、並ぶ位相を読む</summary>
        Paces ReadPaces()
        {
            var gap = new float[PaceSamples];
            int most = 0, least = 0;
            for (var i = 0; i < PaceSamples; i++)
            {
                Set(0, idle, 0f, 0f);
                Set(1, walk, 1f, walk.length * i / PaceSamples);
                Set(2, run, 0f, 0f);
                graph.Evaluate(0f);
                gap[i] = body.InverseTransformPoint(lifeLegs[2].position).z - body.InverseTransformPoint(lifeLegs[5].position).z;
                if (gap[i] > gap[most]) most = i;
                if (gap[i] < gap[least]) least = i;
            }
            float up = least, down = most;
            for (var i = least; i != most; i = (i + 1) % PaceSamples) if (gap[i] < 0f) up = i;
            for (var i = most; i != least; i = (i + 1) % PaceSamples) if (gap[i] > 0f) down = i;
            const float one = 1f / PaceSamples;
            return new Paces { backL = least * one, passL = up * one, foreL = most * one, backR = most * one, passR = down * one, foreR = least * one };
        }

        /// <summary>歩きで前へ出る番か。left は着くまでの周期</summary>
        bool Swinging(int side, out float left)
        {
            float back = side == 0 ? paces.backL : paces.backR, fore = side == 0 ? paces.foreL : paces.foreR;
            var whole = Mathf.Repeat(fore - back, 1f);
            var gone = Mathf.Repeat(phase - back, 1f);
            left = whole - gone;
            return gone < whole;
        }

        /// <summary>立ちから歩き出す時の周期。進む向きの後ろにある足が、もう一方と並んで前へ出る所から始める</summary>
        void Depart()
        {
            if (!paced || !footed) return;
            var go = moved;
            go.y = 0f;
            var ahead = Vector3.Dot(soles[0].was - soles[1].was, go.normalized);
            phase = ahead <= 0f ? paces.passL : paces.passR;
        }

        /// <summary>このこまで進んだ歩きの周期</summary>
        float pacing;

        /// <summary>向きを変えずに後ろや横へ小さく下がっている途中か（<see cref="HalfAware.Mover.Backing"/>）</summary>
        bool backing;
        /// <summary>向きを変えずに動く人（<see cref="KeepFacing"/>）の、続く二こまずつをならした一こまの動き。新しい方と古い方</summary>
        Vector3 glide, glideWas, glideRaw;
        /// <summary>向きを変えずに動く間、一歩ごとに腰が支える足の側へ寄る幅と、両足が着く間に下がる幅。m</summary>
        const float SwayAside = 0.018f, SwayDrop = 0.02f;
        /// <summary>一こまにこれより速く動く間だけ寄せる。m</summary>
        const float SwayFrom = 0.015f;
        /// <summary>腰の寄せの今の値。体の右への m と、下への m</summary>
        Vector2 sway;

        /// <summary>向きを変えずに動く速さを取る。止まっていたら忘れる</summary>
        void Glide(int n)
        {
            var raw = moved / n;
            raw.y = 0f;
            glideWas = glide;
            glide = raw.sqrMagnitude > 1e-8f ? (raw + (glideRaw.sqrMagnitude > 0f ? glideRaw : raw)) * 0.5f : Vector3.zero;
            glideRaw = raw.sqrMagnitude > 1e-8f ? raw : Vector3.zero;
        }

        /// <summary>この先 ticks こまで根が進む見込み。速さの変わり方が続くとみて、止まる所を越えない</summary>
        Vector3 Coasting(float ticks)
        {
            float now = glide.magnitude, change = now - glideWas.magnitude;
            var sum = 0f;
            for (var t = 1f; t < ticks + 1f; t += 1f) sum += Mathf.Max(0f, now + Mathf.Min(0f, change) * t) * Mathf.Min(1f, ticks + 1f - t);
            return glide.normalized * sum;
        }

        /// <summary>向きを変えずに踏み替える間の、腰の寄せと上下</summary>
        void Sway(int n, float scale)
        {
            var want = Vector2.zero;
            // 体を少し寄せるだけで足を運ばない間は、腰も動かさない
            if (backing && KeepFacing && glide.magnitude > SwayFrom * scale)
            {
                want.y = SwayDrop;
                for (var i = 0; i < 2; i++)
                {
                    if (soles[i].how != Sole.Step) continue;
                    // 運ぶ足の反対の、支える足の側へ
                    want.x = Mathf.Sign(Vector3.Dot(soles[1 - i].at - soles[i].at, body.right)) * SwayAside;
                    want.y = soles[i].done + n < soles[i].span ? 0f : SwayDrop;
                }
            }
            if (n > 0) sway = new Vector2(Mathf.MoveTowards(sway.x, want.x, 0.012f * n), Mathf.MoveTowards(sway.y, want.y, 0.014f * n));
            if (sway == Vector2.zero) return;
            // 動きのままの足は腰に付いて沈むので、先に留める
            for (var i = 0; i < 2; i++) if (soles[i].how == Sole.Free) Begin(i, Sole.Held);
            lifeHips.position += (body.right * sway.x - body.up * sway.y) * scale;
        }
        /// <summary>下がる間に踏み替える足を、着いてから何こま後の体に合う所へ着けるか</summary>
        const float BackAhead = 1.5f;

        /// <summary>歩き出しに大きく回っている途中か。回り始めてから足を運んだか</summary>
        bool spinning, stepped;

        /// <summary>立った所から大きく向きを変えて歩き出す時は、向き切る手前まで歩きの周期を両足の並ぶ所で待たせる</summary>
        void Spin()
        {
            var left = Mathf.Abs(Mathf.DeltaAngle(heldYaw, turnTo));
            var was = spinning;
            if (gait != Gait.Walk || act != null || !Steps || !paced || !footed) spinning = false;
            else if (!was) spinning = work == Footwork.Stand && Mathf.Abs(Mathf.DeltaAngle(yawWas, turnTo)) > SpinFrom;
            // 運んでいる足が着くまでは、歩きへ移らない。後ろの足が残り過ぎるなら、向き切る前でも移る
            else spinning = Lifted(0) || Lifted(1) || (left > SpinTo && !(stepped && Behind() > SpinBack));
            if (!was) stepped = false;
            if (spinning) phase = paces.passL;
            else if (was && gait == Gait.Walk)
            {
                Depart();
                var rear = phase == paces.passL ? 0 : 1;
                soles[rear].spun = soles[rear].how == Sole.Held;
            }
            if (!spinning && gait != Gait.Stand && !(soles[0].how == Sole.Step && soles[0].spun) && !(soles[1].how == Sole.Step && soles[1].spun)) rested = false;
        }

        /// <summary>このこまでは着かない、運んでいる途中の足か</summary>
        bool Lifted(int i) { return soles[i].how == Sole.Step && soles[i].done + footTicks < soles[i].span; }

        /// <summary>留めた足のうち後ろの方が、次のこまで進む向きに体より何 m 遅れるか。縮尺で割った値</summary>
        float Behind()
        {
            var go = moved;
            go.y = 0f;
            var next = go.magnitude;
            go.Normalize();
            var here = Vector3.Dot(transform.position, go) + next;
            return (here - Mathf.Min(Vector3.Dot(soles[0].was, go), Vector3.Dot(soles[1].was, go))) / Mathf.Abs(body.lossyScale.y);
        }

        /// <summary>
        /// 立っている人が一こまに回る角。ふだんは <see cref="StandTurnPerTick"/>。
        /// **根を少しずつ回している演出では、根の速さに合わせる。** 手の行き先は根の向きで決めてあるので、体が遅れると物に届かない
        /// </summary>
        float standRate = StandTurnPerTick;
        /// <summary>根に合わせて急いで回っている。一歩を短くし、着いた足はつま先を軸に回して、足の着くのを待たずに体を回す</summary>
        bool Quick { get { return standRate > StandTurnPerTick; } }
        /// <summary>急いで回る時に、着いた足がつま先を軸に回って余分に許す角。度</summary>
        const float QuickTwist = 30f;
        /// <summary>前のこまの根の向き</summary>
        float towardWas;
        /// <summary>一こまにこれより大きく回った根は、少しずつ回しているのではなく、向きを一度に替えたとみなす。度</summary>
        const float TurnSnap = 30f;
        /// <summary>根に合わせて回る時の、根の速さに対する割合と上限（度）。待った分を取り戻す</summary>
        const float FollowGain = 1.5f, FollowMost = 28f;

        /// <summary>
        /// 動いている人が、残り gap 度の時に一こまに体を回す角。歩いている人は止まり際をゆるめる。
        /// 後ろへ歩き出す人はゆるめない。体が進む向きへ追い付く前に足が運ばれて、脚が交差する
        /// </summary>
        float OnTheMove(float gap)
        {
            return Steps && gait == Gait.Walk && act == null ? Mathf.Min(WalkTurnPerTick, Mathf.Abs(gap) * 0.5f + 4f) : TurnPerTick;
        }

        /// <summary>体を toward へ回す。立っている人は頭が先に向き、体は遅れてゆっくり回る</summary>
        void TurnTo(float toward, int n)
        {
            turnTo = toward;
            var own = Mathf.Abs(Mathf.DeltaAngle(towardWas, toward)) / Mathf.Max(1, n);
            towardWas = toward;
            var gap = Mathf.DeltaAngle(heldYaw, toward);
            if (Mathf.Abs(gap) < 1f) standRate = StandTurnPerTick;
            if (Unhurried) standRate = StandTurnPerTick;
            else if (own < TurnSnap && own * FollowGain > StandTurnPerTick)
            {
                standRate = Mathf.Max(standRate, Mathf.Min(FollowMost, own * FollowGain));
                // 根がもう回り始めているので、頭が先に向くのを待たない
                leadWait = LeadTicks + 1;
            }
            var most = Greet(gap) ? GreetMost : LeadMost;
            if (gait != Gait.Stand || act != null || !Steps)
            {
                var ahead = greeting ? Mathf.Clamp(Mathf.DeltaAngle(heldYaw, transform.eulerAngles.y), -most, most) : 0f;
                leadWait = 0;
                var was = heldYaw;
                heldYaw = Mathf.MoveTowardsAngle(heldYaw, toward, (spinning ? SpinPerTick : OnTheMove(gap)) * n);
                Lead(ahead, Mathf.DeltaAngle(was, heldYaw), GreetMost, n);
                return;
            }
            if (Mathf.Abs(gap) < 1f) leadWait = 0;
            else leadWait += n;
            // 小さな向き直りは待たない
            var from = heldYaw;
            if (Mathf.Abs(gap) < SettleTurn || leadWait > LeadTicks)
                heldYaw = Mathf.MoveTowardsAngle(heldYaw, toward, Mathf.Min(standRate * n, Twist(gap)));
            Lead(Mathf.Clamp(Mathf.DeltaAngle(heldYaw, toward), -most, most), Mathf.DeltaAngle(from, heldYaw), Mathf.Max(most, Mathf.Abs(headLead)), n);
        }

        /// <summary>
        /// 頭が体より先に向く角を want へ寄せる。体がこのこまに swung 度回ったので、頭の世界での向きが
        /// <see cref="GazePerTick"/> より速く変わらないように留める。most は体と頭のずれの上限
        /// </summary>
        void Lead(float want, float swung, float most, int n)
        {
            var next = Mathf.MoveTowards(headLead, want, GazePerTick * n);
            var step = Mathf.Clamp(swung + next - headLead, -GazePerTick * n, GazePerTick * n);
            headLead = Mathf.Clamp(headLead + step - swung, -most, most);
        }

        /// <summary>
        /// 組み立てで頭を渡していない人（路地の買い手）が、体の向き直りより先に頭だけを相手へ向ける度と、そうする体のずれの下限。
        /// 視線（<see cref="Gaze"/>）を持たないので、止まってすぐ話すと横を向いたまま声が出る
        /// </summary>
        public const float GreetMost = 60f, GreetFrom = 30f;
        /// <summary>歩きがいちばん速かった時のこの割合まで緩んだら、止まる所とみなす</summary>
        const float GreetSlow = 0.7f;
        bool greeting;
        float paceMost, paceNow;

        /// <summary>体のずれ gap を残したまま、頭を先に相手へ向けるか。止まる少し前から、体が向き終わるまで</summary>
        bool Greet(float gap)
        {
            if (head != null || act != null || !Steps) return greeting = false;
            if (gait == Gait.Stand)
            {
                paceMost = 0f;
                if (Mathf.Abs(gap) < 1f) greeting = false;
                else if (Speaking && Mathf.Abs(gap) > GreetFrom) greeting = true;
                return greeting;
            }
            paceMost = Mathf.Max(paceMost, paceNow);
            // 歩き出しの遅いこまでは振り返らない
            greeting = paceMost > Natural * 0.6f && paceNow < paceMost * GreetSlow
                && Mathf.Abs(Mathf.DeltaAngle(heldYaw, transform.eulerAngles.y)) > GreetFrom;
            return greeting;
        }

        /// <summary>留めた足のつま先を残したまま、体が gap の側へあと何度回ってよいか</summary>
        float Twist(float gap)
        {
            if (!footed || !rested) return 360f;
            var side = Mathf.Sign(gap);
            var most = 360f;
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how != Sole.Held) continue;
                var arm = ToeArm(i);
                Vector3 rest = Quaternion.Euler(0f, heldYaw, 0f) * restTurn[i] * arm, now = soles[i].wasTurn * arm;
                rest.y = now.y = 0f;
                most = Mathf.Min(most, TwistMost + (Quick ? QuickTwist : 0f) - side * Vector3.SignedAngle(now, rest, Vector3.up));
            }
            return Mathf.Max(0f, most);
        }

        /// <summary>立ちの形での両足首を読む。立ち方（<see cref="stance"/>）を戻し切った形で読むので、戻す途中でも運ぶ先が決まる</summary>
        void ReadRest()
        {
            Set(0, idle, 1f, idle != null ? Mathf.Repeat(idleTime, idle.length) : 0f);
            Set(1, walk, 0f, 0f);
            Set(2, run, 0f, 0f);
            if (acting.IsValid()) mixer.SetInputWeight(3, 0f);
            graph.Evaluate(0f);
            Shape(stance ? 1f : LetGo() ? 1f - letGo : 1f);
            for (var i = 0; i < 2; i++)
            {
                var foot = lifeLegs[i * 3 + 2];
                restAt[i] = body.InverseTransformPoint(foot.position);
                restTurn[i] = Quaternion.Inverse(body.rotation) * foot.rotation;
            }
            rested = true;
        }

        /// <summary>立ちの置き場。体が yaw を向いた時の、足首の世界の場所と向き</summary>
        void RestOf(int side, float yaw, out Vector3 at, out Quaternion turn)
        {
            var frame = Quaternion.Euler(0f, yaw, 0f);
            at = body.position + frame * Vector3.Scale(body.lossyScale, restAt[side]);
            turn = frame * restTurn[side];
        }

        /// <summary>姿勢の移りを掛ける前の足を取っておき、先に向く頭を回す。視線で主を見ている人の頭は視線に任せる</summary>
        void Aim()
        {
            if (!living || !Steps) return;
            for (var i = 0; i < 2; i++)
            {
                soles[i].wasAim = soles[i].aim;
                soles[i].aim = lifeLegs[i * 3 + 2].position;
                soles[i].aimTurn = lifeLegs[i * 3 + 2].rotation;
            }
            if (headLead == 0f || (attends && gaze != null)) return;
            if (neck != null) Tilt(neck, headLead * NeckShare, body.up);
            if (lifeHead != null) Tilt(lifeHead, headLead * (neck != null ? 1f - NeckShare : 1f), body.up);
        }

        /// <summary>腕組みのように頭まで決めた形（<see cref="Pose"/>）は、先に向けた頭を体の向きへ戻す。戻した分だけもう一度向ける</summary>
        void AimPosed()
        {
            if (!living || !Steps || headLead == 0f || pose < 0 || poseWeight <= 0f || lifeHead == null) return;
            if (Among(posed, lifeHead)) Tilt(lifeHead, headLead * poseWeight, body.up);
        }

        /// <summary>足を今の留め方で置く。姿勢の移りが脚を動かした後に掛ける</summary>
        void Footing()
        {
            if (!living) return;
            if (!Steps) { footed = false; return; }
            var n = footTicks;
            footTicks = 0;
            var scale = Mathf.Abs(body.lossyScale.y);
            var now = Working;
            if (!footed || (transform.position - rootWas).magnitude > FarGap * Mathf.Max(1, n))
            {
                footed = true;
                for (var i = 0; i < 2; i++) soles[i].how = Sole.Free;
                work = now;
                rested = false;
                Seen(0);
                return;
            }
            // こまを進めない置き直しでは、留めた所だけを守る
            if (n > 0)
            {
                if (now != work) Change(now, scale);
                else
                    switch (now)
                    {
                        case Footwork.Stand: Standing(n, scale); break;
                        case Footwork.Walk: Walking(n, scale); break;
                        case Footwork.Run: Dashing(n, scale); break;
                        default: Performing(n, scale); break;
                    }
                work = now;
            }

            Sway(n, scale);
            var melting = blend > 0 && blend <= blendFor;
            if (soles[0].how == Sole.Free && soles[1].how == Sole.Free && !melting) { Seen(n); return; }
            if (soles[0].how == Sole.Loose && soles[1].how == Sole.Loose && melting) { Seen(n); return; }
            var up = body.up;
            float drop = 0f;
            var at = new FootGoal[2];
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how == Sole.Loose && !melting) soles[i].how = Sole.Free;
                at[i] = Goal(i, n, scale);
                var over = Beyond(i * 3, at[i].at, up);
                if (over > DropMost * scale && soles[i].how == Sole.Held)
                {
                    // 届かない所に留めたままにしない
                    if (now != Footwork.Stand) Begin(i, Sole.Ease, StepLong);
                    // もう一方が着くまでは、かかとを上げてつま先で支える
                    else if (soles[1 - i].how != Sole.Step) Lift(i, scale);
                    at[i] = Goal(i, n, scale);
                    over = Beyond(i * 3, at[i].at, up);
                }
                if (now == Footwork.Walk && soles[i].how != Sole.Held)
                {
                    OnFloor(i, ref at[i].at, ref at[i].turn, body.position.y, ToeDeep, scale);
                    over = Beyond(i * 3, at[i].at, up);
                }
                drop = Mathf.Max(drop, over);
            }
            drop = Mathf.Min(drop, DropMost * scale);
            if (now == Footwork.Stand || now == Footwork.Walk)
                drop = Mathf.Max(drop, Vector3.Dot(lifeHips.position - body.position, up) - hipWas - RiseMost * scale * n);
            if (drop > 0f) lifeHips.position -= up * drop;
            for (var i = 0; i < 2; i++) Plant(lifeLegs[i * 3], lifeLegs[i * 3 + 1], lifeLegs[i * 3 + 2], at[i].at, at[i].turn, -body.right);
            Seen(n);
        }

        /// <summary>
        /// 演出がこまの後で背や腰を動かした時に、足をこのこまの置き場へ戻す。腰を落とした分は膝が曲がる。
        /// 掛けないと、腰に付いた足が床を滑って沈む。演出は骨を動かしたこまごとに、腕を掛ける前に呼ぶ
        /// </summary>
        public void Reground()
        {
            if (body == null || lifeLegs.Length != 6 || !Steps || !footed) return;
            var up = body.up;
            var over = 0f;
            for (var i = 0; i < 2; i++) over = Mathf.Max(over, Beyond(i * 3, soles[i].was, up));
            if (over > 0f) lifeHips.position -= up * over;
            for (var i = 0; i < 2; i++) Plant(lifeLegs[i * 3], lifeLegs[i * 3 + 1], lifeLegs[i * 3 + 2], soles[i].was, soles[i].wasTurn, -body.right);
        }

        /// <summary>
        /// 手をつないで動く人（<see cref="Led"/>）の体は、こまの間も根に付いて動く。足はこのこまの置き場に留める。
        /// 留めないと、着いた足まで体に運ばれて床を滑る。腰を落とすのは <see cref="DropMost"/> まで
        /// </summary>
        void Regrip()
        {
            if (lifeLegs.Length != 6 || !Steps || !footed || act != null || (transform.position - shownRoot).sqrMagnitude < 1e-8f) return;
            var up = body.up;
            var over = 0f;
            for (var i = 0; i < 2; i++) over = Mathf.Max(over, Beyond(i * 3, soles[i].was, up));
            var low = DropMost * Mathf.Abs(body.lossyScale.y) - regripped;
            over = Mathf.Min(over, low);
            if (over > 0f) { lifeHips.position -= up * over; regripped += over; }
            for (var i = 0; i < 2; i++) Plant(lifeLegs[i * 3], lifeLegs[i * 3 + 1], lifeLegs[i * 3 + 2], soles[i].was, soles[i].wasTurn, -body.right);
        }
        /// <summary>このこまの間に <see cref="Regrip"/> で腰を落とした長さ</summary>
        float regripped;

        // ---- 座る・立つ -------------------------------------------------------------

        /// <summary>座る・立つの移り（<see cref="Shift"/>）の中で、左右の足を運ぶ所。0〜1</summary>
        static readonly Vector2[] ShiftSteps = { new Vector2(0.03f, 0.25f), new Vector2(0.3f, 0.55f) };
        /// <summary>足を運ぶ間に、腰を足の方へ出す割合</summary>
        const float ShiftHips = 0.5f;

        /// <summary>移る前と移り終えた形での、両足首の世界の場所と向き</summary>
        readonly FootGoal[] stood = new FootGoal[2], sat = new FootGoal[2];
        Quaternion[] unshifted = new Quaternion[0];

        /// <summary>移る前と移り終えた形の両足首を読む。ボーンの向きは元へ戻す</summary>
        void ReadShift()
        {
            // 体の置き場（座面の高さ）も移りの途中なので、両端での高さへ直す
            var now = SeatNow;
            Vector3 back = transform.TransformVector(seat - now), on = transform.TransformVector(shiftSeat - now);
            if (unshifted.Length != shifted.Length) unshifted = new Quaternion[shifted.Length];
            for (var i = 0; i < shifted.Length; i++) unshifted[i] = shifted[i] != null ? shifted[i].localRotation : Quaternion.identity;
            for (var i = 0; i < 2; i++) stood[i] = new FootGoal { at = lifeLegs[i * 3 + 2].position + back, turn = lifeLegs[i * 3 + 2].rotation };
            ToShift(1f);
            for (var i = 0; i < 2; i++) sat[i] = new FootGoal { at = lifeLegs[i * 3 + 2].position + on, turn = lifeLegs[i * 3 + 2].rotation };
            for (var i = 0; i < shifted.Length; i++) if (shifted[i] != null) shifted[i].localRotation = unshifted[i];
        }

        /// <summary>移りの途中で、足を床に滑らせずに左右の順で運ぶ。腰は足の方へ出てから戻る</summary>
        void StepShift()
        {
            var up = body.up;
            var scale = Mathf.Abs(body.lossyScale.y);
            var ahead = (sat[0].at - stood[0].at + sat[1].at - stood[1].at) * 0.5f;
            ahead -= up * Vector3.Dot(ahead, up);
            lifeHips.position += ahead * (ShiftHips * Mathf.Sin(Mathf.PI * shift));
            var goal = new FootGoal[2];
            var over = 0f;
            for (var i = 0; i < 2; i++)
            {
                var k = Mathf.InverseLerp(ShiftSteps[i].x, ShiftSteps[i].y, shift);
                var lift = Flat(sat[i].at - stood[i].at) > SettleGap * scale ? Mathf.Sin(Mathf.PI * k) * StepLift * scale : 0f;
                goal[i].at = Vector3.Lerp(stood[i].at, sat[i].at, k) + up * lift;
                goal[i].turn = Quaternion.Slerp(stood[i].turn, sat[i].turn, k);
                over = Mathf.Max(over, Beyond(i * 3, goal[i].at, up));
            }
            if (over > 0f) lifeHips.position -= up * over;
            for (var i = 0; i < 2; i++) Plant(lifeLegs[i * 3], lifeLegs[i * 3 + 1], lifeLegs[i * 3 + 2], goal[i].at, goal[i].turn, -body.right);
        }

        struct FootGoal { public Vector3 at; public Quaternion turn; }

        /// <summary>見えている足を取っておく</summary>
        void Seen(int n)
        {
            for (var i = 0; i < 2; i++)
            {
                var foot = lifeLegs[i * 3 + 2];
                if (n > 0) soles[i].pace = Vector3.Distance(foot.position, soles[i].was) / n;
                else if (!rested) soles[i].pace = 0f;
                soles[i].was = foot.position;
                soles[i].wasTurn = foot.rotation;
            }
            // 早める分は、左右の足を同じ周期で置き終えてから進める
            phase = Mathf.Repeat(phase + skip, 1f);
            skip = 0f;
            bodyWas = body.position;
            hipWas = Vector3.Dot(lifeHips.position - body.position, body.up);
            rootWas = transform.position;
            yawWas = heldYaw;
        }

        void Begin(int i, Sole how, int span = 0)
        {
            soles[i].how = how;
            soles[i].floor = body.position.y;
            soles[i].at = soles[i].was;
            soles[i].turn = soles[i].wasTurn;
            soles[i].done = 0;
            soles[i].wait = 0;
            soles[i].span = span;
            soles[i].spun = false;
        }

        /// <summary>立ったまま回る時に、踏み出す足を着ける向き。体が頭を待っている間は、待つ分だけ手前にする</summary>
        float StepYaw { get { return Mathf.MoveTowardsAngle(heldYaw, turnTo, standRate * (StepLong + 3 - Mathf.Max(0, LeadTicks + 1 - leadWait))); } }

        /// <summary>下がる途中の足の置き場を、体より先へずらす分。left は着くまでのこま数</summary>
        Vector3 Leading(float left)
        {
            if (!backing) return Vector3.zero;
            if (KeepFacing) return Coasting(left + BackAhead);
            if (Mover == null) return Vector3.zero;
            var go = body.position - bodyWas;
            go.y = 0f;
            var rest = mover.Remaining;
            rest.y = 0f;
            return Vector3.ClampMagnitude(rest.normalized * (go.magnitude * (left + BackAhead)), rest.magnitude);
        }

        /// <summary>向きを変えずに動く人が、一こまにこれより速く動く間は、一歩を短い間で運ぶ。m</summary>
        const float BriskFrom = 0.06f;
        bool Brisk { get { return backing && KeepFacing && glide.magnitude > BriskFrom * Mathf.Abs(body.lossyScale.y); } }

        /// <summary>立ちの置き場へ一歩を踏み出す。体が回っている途中なら、着く頃の少し先の向きへ</summary>
        void Lift(int i, float scale)
        {
            Begin(i, Sole.Step, Quick || Brisk ? StepShort : StepLong);
            soles[i].yaw = StepYaw;
            Vector3 to;
            Quaternion turn;
            RestOf(i, soles[i].yaw, out to, out turn);
            to += Leading(soles[i].span);
            if (Flat(to - soles[i].at) < TurnGap * scale && Quaternion.Angle(turn, soles[i].turn) < TurnTurn) soles[i].span = StepShort;
        }

        /// <summary>留めた足を、その場で床へ平らに着ける</summary>
        void RestOn(int i)
        {
            Vector3 to;
            Quaternion turn;
            RestOf(i, heldYaw, out to, out turn);
            soles[i].at.y = to.y;
            soles[i].turn = turn;
        }

        static float Flat(Vector3 gap) { return new Vector2(gap.x, gap.z).magnitude; }

        /// <summary>立ち・歩き・走り・一度きりの動きが替わった最初のこま</summary>
        void Change(Footwork now, float scale)
        {
            // 回って歩き出す一歩目は、立っていた時の置き場からすぐ踏み出す
            if (now != Footwork.Stand && !spinning) rested = false;
            float toeL = ToeWas(0), toeR = ToeWas(1);
            var lifted = false;
            for (var i = 0; i < 2; i++)
            {
                var air = soles[i].pace > AirGap * scale || (i == 0 ? toeL - toeR : toeR - toeL) > HighGap * scale;
                if (now == Footwork.Stand)
                {
                    // 両足とも浮いていたら、低い方はその場に着けて体を支える
                    var other = soles[1 - i];
                    var lower = soles[i].was.y < other.was.y || (soles[i].was.y == other.was.y && i == 0);
                    // 両足を一緒に運ぶと、体ごと床を滑って見える
                    if (air && !lifted && (other.pace <= AirGap * scale || !lower)) { Lift(i, scale); lifted = true; }
                    else Begin(i, Sole.Held);
                    if (air && soles[i].how == Sole.Held && rested) RestOn(i);
                }
                else if (now == Footwork.Run || (now == Footwork.Walk && work == Footwork.Run))
                {
                    if (now == Footwork.Run) runFor = 0;
                    if (now == Footwork.Run && Grounded(i, soles[i].was) && Grounded(i, soles[i].aim)) Begin(i, Sole.Held);
                    else if (soles[i].how != Sole.Free) Begin(i, Sole.Ease, StepShort);
                }
                else Begin(i, air ? Sole.Loose : Sole.Held);
            }
            if (now == Footwork.Walk) Walking(1, scale);
        }

        /// <summary>
        /// 着く番を早めた足は、まだつま先が下を向いた形で留まることがある。床より下へ出たつま先を、足首を軸に床まで起こす
        /// </summary>
        void OnFloor(int i, ref Vector3 at, ref Quaternion turn, float floor, float most, float scale)
        {
            var arm = turn * ToeArm(i);
            if (at.y + arm.y >= floor - most * scale) return;
            // 足首も低ければ、足ごと上げる
            var ankle = floor + AnkleLow * scale;
            if (at.y < ankle) at.y = ankle;
            var flat = arm;
            flat.y = 0f;
            var down = Mathf.Clamp(floor - at.y, -arm.magnitude * 0.95f, 0f);
            var to = flat.normalized * Mathf.Sqrt(arm.sqrMagnitude - down * down) + Vector3.up * down;
            turn = Quaternion.FromToRotation(arm, to) * turn;
        }

        /// <summary>動きのままなら、着いた足が前のこまからずれる m。足首とつま先の、ずれの小さい方</summary>
        float Slip(int i)
        {
            var arm = ToeArm(i);
            return Mathf.Min(Flat(soles[i].aim - soles[i].was), Flat(soles[i].aim + soles[i].aimTurn * arm - soles[i].was - soles[i].wasTurn * arm));
        }

        /// <summary>走り出しで着いた足を留めるこま数と、立ちの高さからこれだけ上までの足首を着いているとみなす高さ。m</summary>
        const int RunHolds = 6;
        const float RunLow = 0.015f;
        /// <summary>かかとの上がった足を放す、つま先の高さ。かかとが上がってもつま先が床にある間は、つま先を軸に留めておく。m</summary>
        const float RunToe = 0.03f;
        int runFor;

        /// <summary>足首が立ちの高さまで下りているか。立ちの形をまだ読んでいなければ false</summary>
        bool Grounded(int i, Vector3 ankle)
        {
            return restAt[i].y > 0f && Vector3.Dot(ankle - body.position, body.up) < (restAt[i].y + RunLow) * Mathf.Abs(body.lossyScale.y);
        }

        /// <summary>
        /// 走り出しは、歩幅が開き切るまで動きの足が体より遅く後ろへ下がり、着いた足が前へ滑る。蹴り上げるまで床に留める。
        /// 走りの速さに乗った後は動きのままにする
        /// </summary>
        void Dashing(int n, float scale)
        {
            runFor += n;
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how == Sole.Held)
                {
                    // かかとから着いてつま先がまだ上がっているこまでは放さない
                    if (!Grounded(i, soles[i].aim) && (soles[i].aim + soles[i].aimTurn * ToeArm(i)).y - body.position.y > RunToe * scale) Begin(i, Sole.Free);
                }
                else if (runFor <= RunHolds && Grounded(i, soles[i].aim) && Grounded(i, soles[i].was)) Begin(i, Sole.Held);
            }
        }

        void Walking(int n, float scale)
        {
            if (!paced)
            {
                for (var i = 0; i < 2; i++) if (soles[i].how == Sole.Held) Begin(i, Sole.Ease, StepLong);
                return;
            }
            if (spinning)
            {
                Spinning(scale);
                return;
            }
            var swerve = Mathf.Abs(Mathf.DeltaAngle(yawWas, heldYaw)) > SlipTurn * n;
            var bend = Mathf.Abs(Ahead) > SlipTurn;
            for (var i = 0; i < 2; i++)
            {
                float left;
                var swing = Swinging(i, out left);
                switch (soles[i].how)
                {
                    case Sole.Held:
                    case Sole.Step:
                        if (!swing) { Hurry(i, n); break; }
                        if (soles[i].how == Sole.Step && soles[i].spun) break;
                        var spun = soles[i].spun;
                        Begin(i, Sole.Swing);
                        soles[i].left = left + (spun ? pacing * SpinPush : 1f / PaceSamples);
                        soles[i].spun = spun;
                        break;
                    case Sole.Swing:
                        // 曲がる途中では、この先の向きへ着けた所に留める
                        if (!swing && (bend || swerve))
                        {
                            Begin(i, Sole.Held);
                            Landing(i, out soles[i].at, out soles[i].turn);
                            OnFloor(i, ref soles[i].at, ref soles[i].turn, soles[i].floor, ToeUnder, scale);
                        }
                        else if (!swing) soles[i].how = Sole.Free;
                        // 横へ開いたまま残った足は、早く体の下へ運ぶ。周期が早く進む分、支える足は留めておく
                        else if (!soles[i].spun && Mathf.Abs(Vector3.Dot(soles[i].at - soles[i].aim, body.right)) > StrayMost * scale)
                        {
                            skip = Mathf.Max(skip, Mathf.Min(StrayHurry * 0.5f * n, left));
                            if (soles[1 - i].how == Sole.Free) Begin(1 - i, Sole.Held);
                        }
                        break;
                    case Sole.Free:
                        if (swing && bend)
                        {
                            Begin(i, Sole.Swing);
                            soles[i].left = left + 1f / PaceSamples;
                            break;
                        }
                        // 曲がる間は体と一緒に着いた足が回り、緩める間は歩幅が縮んで着いた足が引き戻される。どちらも留める
                        if (!swing && (swerve || Slip(i) > WalkSlip * scale * n))
                        {
                            Begin(i, Sole.Held);
                            // まだ浮いているうちに着く番が来たら、着いた形で留める
                            if (soles[i].at.y > soles[i].aim.y + WalkSlip * scale)
                            {
                                soles[i].at.y = soles[i].aim.y;
                                soles[i].turn = soles[i].aimTurn;
                                OnFloor(i, ref soles[i].at, ref soles[i].turn, soles[i].floor, ToeUnder, scale);
                            }
                        }
                        break;
                }
            }
        }

        /// <summary>体の下へ、左右の足を交互に踏み替える。踏み替える先は、着く頃の体の場所と向きに合わせる</summary>
        void Spinning(float scale)
        {
            for (var i = 0; i < 2; i++) if (soles[i].how != Sole.Held && soles[i].how != Sole.Step) Begin(i, Sole.Held);
            if (!rested || soles[0].how == Sole.Step || soles[1].how == Sole.Step) return;
            if (Mathf.Abs(Mathf.DeltaAngle(heldYaw, turnTo)) <= SpinTo) return;
            float left = SpinGap(0), right = SpinGap(1);
            var pick = left > right ? 0 : 1;
            // 一歩目は回る側の足から。反対の足から運ぶと、脚が前で大きく交差する
            if (!stepped)
            {
                var turn = Mathf.DeltaAngle(heldYaw, turnTo);
                pick = Vector3.Dot(soles[1].at - soles[0].at, body.right) * turn > 0f ? 1 : 0;
            }
            stepped = true;
            Begin(pick, Sole.Step, StepShort);
            soles[pick].spun = true;
        }

        /// <summary>踏み替える先</summary>
        void SpinGoal(int i, out Vector3 at, out Quaternion turn)
        {
            RestOf(i, Mathf.MoveTowardsAngle(heldYaw, turnTo, SpinPerTick * StepShort), out at, out turn);
            var go = body.position - bodyWas;
            go.y = 0f;
            at += go * StepShort;
            var fore = Vector3.Dot(at - body.position, go.normalized) - SpinFore * Mathf.Abs(body.lossyScale.y);
            if (fore > 0f) at -= go.normalized * fore;
        }

        float SpinGap(int i)
        {
            Vector3 at;
            Quaternion turn;
            SpinGoal(i, out at, out turn);
            return Flat(at - soles[i].at) / TurnGap + Quaternion.Angle(turn, soles[i].turn) / TurnTurn;
        }

        /// <summary>歩きながら曲がる時に、体がこの先の何こまかで回る角。運んでいる足は、回った後の体に合う所へ着ける</summary>
        float Ahead
        {
            get
            {
                var gap = Mathf.DeltaAngle(heldYaw, turnTo);
                return Mathf.Clamp(gap, -OnTheMove(gap) * 2f, OnTheMove(gap) * 2f);
            }
        }

        /// <summary>曲がった後などで体が留めた足より先へ行くか、体の回りで足が横へ外れたら、もう一方の足を早く着ける。回って歩き出す一歩は初めから急いでいるので早めない</summary>
        void Hurry(int i, int n)
        {
            float left;
            if (!Swinging(1 - i, out left) || soles[1 - i].spun) return;
            var side = Mathf.Abs(Vector3.Dot(soles[i].at - soles[i].aim, body.right)) / Mathf.Abs(body.lossyScale.y);
            var over = Beyond(i * 3, soles[i].at, body.up) / Mathf.Abs(body.lossyScale.y);
            // 遠くへ残した足ほど早く。次のこまで届かなくなりそうなら、もう一方をすぐ着ける
            var most = over > ReachSoon && Vector3.Dot(soles[i].at - body.position, body.forward) < 0f ? 1f : side > StrayMost ? StrayHurry * Mathf.Min(2f, side / StrayMost) : over > 0f ? HurryMost : 0f;
            skip = Mathf.Max(skip, Mathf.Min(most * n, left));
        }

        void Standing(int n, float scale)
        {
            var turning = Mathf.Abs(Mathf.DeltaAngle(heldYaw, turnTo)) > 0.5f;
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how == Sole.Free && (Vector3.Distance(soles[i].aim, soles[i].was) > SlipGap * scale * n || Quaternion.Angle(soles[i].aimTurn, soles[i].wasTurn) > SlipTurn * n))
                    Begin(i, Sole.Held);
                if (soles[i].how == Sole.Swing) Begin(i, Sole.Held);
            }
            if (!rested) return;
            int pick = -1;
            var worst = 0f;
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how != Sole.Held) continue;
                Vector3 to;
                Quaternion turn;
                RestOf(i, turning ? StepYaw : turnTo, out to, out turn);
                to += Leading(StepLong);
                float gap = Flat(to - soles[i].at) / scale, twist = Quaternion.Angle(turn, soles[i].turn);
                if (turning || backing ? gap > TurnGap || twist > TurnTurn : gap > SettleGap || twist > SettleTurn || Mathf.Abs(to.y - soles[i].at.y) > SettleGap * scale)
                {
                    var need = gap / TurnGap + twist / TurnTurn;
                    if (need > worst) { worst = need; pick = i; }
                    continue;
                }
                if (turning || backing) continue;
                // 立ちの形がまだ戻り切っていなければ、そこへ来るまで留めて待つ
                var near = Vector3.Distance(soles[i].aim, soles[i].at) < SettleGap * 1.2f * scale && Quaternion.Angle(soles[i].aimTurn, soles[i].turn) < SettleTurn * 1.2f;
                soles[i].wait += n;
                if ((near || soles[i].wait > WaitMost) && soles[1 - i].how != Sole.Ease) Begin(i, Sole.Ease, StepShort);
            }
            if (pick >= 0 && soles[1 - pick].how != Sole.Step) Lift(pick, scale);
        }

        void Performing(int n, float scale)
        {
            for (var i = 0; i < 2; i++)
            {
                if (soles[i].how != Sole.Held) continue;
                // もう一方が着くまでは、体を支えている足を放さない
                var other = soles[1 - i];
                if (soles[i].wait < ActWait && other.how != Sole.Held && (other.how != Sole.Free || Vector3.Distance(other.aim, other.wasAim) > AirGap * scale * n)) { soles[i].wait += n; continue; }
                if (Vector3.Distance(soles[i].aim, soles[i].wasAim) > AirGap * scale * n) Begin(i, Sole.Ease, StepLong);
                else if (Vector3.Distance(soles[i].aim, soles[i].at) < SettleGap * scale) Begin(i, Sole.Ease, StepShort);
                else if (soles[1 - i].how != Sole.Step) Begin(i, Sole.Step, StepLong);
            }
        }

        /// <summary>足首から見たつま先。つま先のボーンが無ければ足首</summary>
        Vector3 ToeArm(int i)
        {
            var foot = lifeLegs[i * 3 + 2];
            return foot.childCount > 0 ? Quaternion.Inverse(foot.rotation) * (foot.GetChild(0).position - foot.position) : Vector3.zero;
        }

        /// <summary>前のこまに見えていたつま先の高さ</summary>
        float ToeWas(int i) { return (soles[i].was + soles[i].wasTurn * ToeArm(i)).y; }

        /// <summary>体が大きく回ったら、着いた足もつま先を軸に回す。脚がねじれたままにならない</summary>
        void Follow(int i)
        {
            var twist = soles[i].aimTurn * Quaternion.Inverse(soles[i].turn);
            var yaw = Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(twist.y, twist.w) * Mathf.Rad2Deg);
            if (Mathf.Abs(yaw) <= TwistMost) return;
            var arm = ToeArm(i);
            var toe = soles[i].at + soles[i].turn * arm;
            soles[i].turn = Quaternion.AngleAxis(yaw - Mathf.Sign(yaw) * TwistMost, Vector3.up) * soles[i].turn;
            soles[i].at = toe - soles[i].turn * arm;
        }

        /// <summary>
        /// 歩きの着いた足は、向きだけを留めて、かかとから着いて平らになりつま先で蹴る傾きは動きに合わせる。
        /// かかとが上がるまでは足首を、上がったらつま先を軸にする
        /// </summary>
        void Roll(int i, float scale)
        {
            var arm = ToeArm(i);
            var twist = soles[i].aimTurn * Quaternion.Inverse(soles[i].turn);
            var turn = Quaternion.AngleAxis(-Mathf.DeltaAngle(0f, 2f * Mathf.Atan2(twist.y, twist.w) * Mathf.Rad2Deg), Vector3.up) * soles[i].aimTurn;
            var rise = (soles[i].aim.y - body.position.y) - (soles[i].wasAim.y - bodyWas.y);
            var toe = soles[i].at + soles[i].turn * arm;
            if (rise > WalkSlip * 0.25f * scale) soles[i].at = toe - turn * arm;
            else soles[i].at.y += rise;
            soles[i].turn = turn;
            OnFloor(i, ref soles[i].at, ref soles[i].turn, soles[i].floor, ToeDeep, scale);
        }

        /// <summary>体が先へ行って脚が届かない時は、つま先を床に残してかかとを上げる</summary>
        void Heel(int i, ref FootGoal goal, float scale)
        {
            var arm = ToeArm(i);
            var toe = goal.at + goal.turn * arm;
            var ahead = toe - goal.at;
            ahead.y = 0f;
            if (ahead.sqrMagnitude < 1e-6f) return;
            var axis = Vector3.Cross(Vector3.up, ahead.normalized);
            var flat = goal.turn;
            for (var a = 0f; a <= HeelMost && Beyond(i * 3, goal.at, body.up) > HeelFrom * scale; a += 5f)
            {
                goal.turn = Quaternion.AngleAxis(a, axis) * flat;
                goal.at = toe - goal.turn * arm;
            }
        }

        /// <summary>前へ運ぶ足の着く所。曲がる途中なら、この先の向きへ回した所</summary>
        void Landing(int i, out Vector3 at, out Quaternion turn)
        {
            var round = Quaternion.AngleAxis(Ahead, Vector3.up);
            at = body.position + round * (soles[i].aim - body.position);
            turn = round * soles[i].aimTurn;
        }

        /// <summary>このこまの足の置き場。運び終えた足は次の留め方へ移す</summary>
        FootGoal Goal(int i, int n, float scale)
        {
            var made = new FootGoal { at = soles[i].aim, turn = soles[i].aimTurn };
            switch (soles[i].how)
            {
                case Sole.Held:
                    if (n > 0 && (Working == Footwork.Walk && !spinning || Working == Footwork.Run)) Roll(i, scale);
                    Follow(i);
                    made.at = soles[i].at;
                    made.turn = soles[i].turn;
                    if (Working != Footwork.Stand || backing) Heel(i, ref made, scale);
                    break;
                case Sole.Loose:
                    made.at = lifeLegs[i * 3 + 2].position;
                    made.turn = lifeLegs[i * 3 + 2].rotation;
                    break;
                case Sole.Step:
                {
                    if (Working == Footwork.Stand)
                        if (rested) RestOf(i, soles[i].yaw, out made.at, out made.turn);
                    if (soles[i].spun && rested) SpinGoal(i, out made.at, out made.turn);
                    soles[i].done += n;
                    if (Working == Footwork.Stand) made.at += Leading(Mathf.Max(0, soles[i].span - soles[i].done));
                    var s = Mathf.Clamp01(soles[i].done / (float)Mathf.Max(1, soles[i].span));
                    Vector3 to = made.at;
                    var turn = made.turn;
                    made.at = Vector3.Lerp(soles[i].at, to, s) + body.up * (Mathf.Sin(Mathf.PI * s) * StepLift * scale);
                    made.turn = Quaternion.Slerp(soles[i].turn, turn, s);
                    if (s < 1f) break;
                    soles[i].how = Working == Footwork.Stand || soles[i].spun ? Sole.Held : Sole.Free;
                    soles[i].at = to;
                    soles[i].turn = turn;
                    soles[i].wait = 0;
                    soles[i].spun = false;
                    break;
                }
                case Sole.Swing:
                {
                    float left;
                    Swinging(i, out left);
                    var s = 1f - Mathf.Clamp01(left / Mathf.Max(1e-3f, soles[i].left));
                    var from = soles[i].at;
                    Vector3 to;
                    Landing(i, out to, out made.turn);
                    // 回って歩き出す時は体がもう先へ行っているので、初めから同じ速さで運ぶ
                    var go = soles[i].spun ? s : Mathf.SmoothStep(0f, 1f, s);
                    made.at = Vector3.Lerp(from, to, go);
                    // 横のずれは、前へ出すより先に戻す
                    if (!soles[i].spun) made.at += body.right * (Vector3.Dot(from - to, body.right) * (go - Mathf.Clamp01(s * 2.5f)));
                    else
                    {
                        // 体が回る分だけ左右が入れ替わるので、着いている足と交差しない側を通す
                        var side = body.right * Mathf.Sign((restAt[i].x - restAt[1 - i].x) * body.lossyScale.x);
                        made.at += side * Mathf.Max(0f, SpinClear * scale - Vector3.Dot(made.at - soles[1 - i].at, side));
                    }
                    // 前へ運ぶより先に持ち上げる
                    made.at.y = Mathf.Lerp(from.y, to.y, Mathf.Clamp01(s * 3f));
                    made.turn = Quaternion.Slerp(soles[i].turn, made.turn, s);
                    break;
                }
                case Sole.Ease:
                {
                    soles[i].done += n;
                    var s = Mathf.Clamp01(soles[i].done / (float)Mathf.Max(1, soles[i].span));
                    made.at = Vector3.Lerp(soles[i].at, made.at, s);
                    // 歩きの途中で届かなくなった足は、床を擦らせずに持ち上げて戻す
                    if (Working == Footwork.Walk && soles[i].span == StepLong) made.at += body.up * (Mathf.Sin(Mathf.PI * s) * StepLift * scale);
                    made.turn = Quaternion.Slerp(soles[i].turn, made.turn, s);
                    if (s >= 1f) soles[i].how = Sole.Free;
                    break;
                }
            }
            return made;
        }
    }
}
