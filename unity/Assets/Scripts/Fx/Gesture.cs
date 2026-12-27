using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 記憶の中の人の、台詞の合図で一度だけする仕草。形（<see cref="PersonMotion.Pose"/>）を掛けるか、
    /// もう一つの構え（<see cref="PersonMotion.Shift"/>、座る・立つ）へ移る。音を添えられる（戸を叩く音）。
    ///
    /// **会話を閉じた後に目を引く動き**（設計書 3.2 節の 5）。通りすがりの人は会話を全部終えた後に板が出るので、
    /// その時に一つ動いて目を引く。イヤホンを耳に押し込む、新聞を畳んで立つ、戸を叩く。
    ///
    /// <see cref="Mover"/>・<see cref="Handed"/> と同じく自分の時計を持たない。出た行数と記憶の時計を DiveDirector から渡してもらう。
    /// 合図の行が出た時刻を覚えて、そこから数える
    /// </summary>
    public sealed class Gesture : MonoBehaviour
    {
        [Tooltip("何行目の台詞が出たら数え始めるか。これだけの行数が出たら。0 なら記憶の頭から")]
        [SerializeField] int cue;
        [Tooltip("記憶の時計でこの秒より前には数え始めない（歩いてきて着く前に戸を叩かない）")]
        [SerializeField] float notBefore;
        [Tooltip("合図から動き出すまでの秒")]
        [SerializeField] float at;
        [Tooltip("形や構えへ移りきるまでの秒")]
        [SerializeField] float rise = 0.5f;
        [Tooltip("移りきってから戻り始めるまでの秒。0 以下なら戻らない")]
        [SerializeField] float hold;
        [Tooltip("掛ける形の番号（PersonMotion の poses の並び）。-1 なら形を掛けない")]
        [SerializeField] int pose = -1;
        [Tooltip("もう一つの構えへ移る（座る・立つ）")]
        [SerializeField] bool shifts;
        [Tooltip("添える音。無ければ鳴らさない")]
        [SerializeField] AudioClip sound;
        [Tooltip("音を鳴らす秒（合図から）。打つ回数ぶん、gap 秒ずつずらして鳴らす")]
        [SerializeField] float soundAt;
        [SerializeField] int strikes = 1;
        [SerializeField] float gap = 0.35f;
        [SerializeField] float volume = 0.5f;
        [Tooltip("形へ移りきった後に、手を引いて打ち直す回数（戸を叩く）。0 なら打たない")]
        [SerializeField] int raps;
        [Tooltip("最初に打つ秒（合図から）と、打つ間の秒。音の中の打つ時刻に合わせる")]
        [SerializeField] float rapAt;
        [SerializeField] float rapGap = 0.37f;
        [Tooltip("打つ前に手を引く深さ。形の効きから引く割合")]
        [SerializeField] float rapDepth = 0.2f;
        [Tooltip("この行数が出たら戻り始める。0 なら秒（hold）で戻る")]
        [SerializeField] int until;
        [Tooltip("until の行を待たず、会話が終わって主が歩けるようになったら戻る")]
        [SerializeField] bool lets;
        [Tooltip("合図が来たら、主の目からこの距離（m、上から見て）の所へ寄る。もっと近ければそこまで下がる。0 なら動かない")]
        [SerializeField] float near;
        [Tooltip("合図が来ても、主の目がこの人の頭へこの度の内まで向くのを待ってから動き出す。0 なら待たない")]
        [SerializeField] float seen;

        /// <summary>目が向かなくても動き出すまでの、合図からの秒</summary>
        public const float SeenWait = 2.5f;
        /// <summary>目が向かないまま動き出した時に、形を保って待つ秒の上限</summary>
        public const float SeenKeep = 12f;

        /// <summary>打つ前に手を引き始める秒。人のこま（<see cref="PersonMotion.Tick"/>）二つより少し長くして、引いたこまが必ず一つ入るようにする</summary>
        public const float RapBack = 0.2f;

        PersonMotion motion;
        AudioSource source;
        /// <summary>合図が来た記憶の時計の秒。まだなら負</summary>
        float started = -1f;
        /// <summary>前に置いた時の合図からの秒。音を一度だけ鳴らすのに使う</summary>
        float last = -1f;
        bool quiet;
        /// <summary>戻り始めた時の、合図からの秒。まだなら負</summary>
        float ended = -1f;
        /// <summary>合図の行が出た記憶の時計の秒。まだなら負</summary>
        float called = -1f;
        /// <summary>目が向いた時の、動き出しの基準からの秒。まだなら負</summary>
        float met = -1f;
        GesturePart part;
        /// <summary>寄る線。決まっていなければ paced は負</summary>
        Vector3 paceFrom, paceTo;
        float paced = -1f;
        /// <summary>寄った後に自分の線（<see cref="Mover"/>）を動き出した時の、合図からの秒。まだなら負</summary>
        float leaving = -1f;
        Mover mover;
        bool wasMoving;
        /// <summary>寄った分を、動き出してから線の上へ戻す秒</summary>
        const float LeaveSeconds = 1.6f;

        /// <summary>寄る速さ。m/s</summary>
        public const float Pace = 0.8f;
        /// <summary>寄る道のりの両端で速さを上げ下げする割合（<see cref="Mover.Brisk"/> の edge）</summary>
        public const float PaceEdge = 0.3f;
        /// <summary>寄る途中のいちばん速い所の速さ。m/s。両端で速さを上げ下げするので <see cref="Pace"/> より速い</summary>
        public const float PaceTop = Pace / (1f - PaceEdge);
        /// <summary>着く前に手を出し始める秒</summary>
        const float PaceLead = 0.3f;
        /// <summary>near より近くても、この差までは下がらない。m</summary>
        const float Close = 0.05f;
        /// <summary>下がる先が空いているかを見る体の太さ（半径）。m</summary>
        const float Girth = 0.2f;
        static readonly float[] Sides = { 0f, 30f, -30f, 60f, -60f, 90f, -90f };
        /// <summary>主に近すぎて下がる</summary>
        bool backs;
        /// <summary>寄った所から離れて、もう立ち位置に触らない</summary>
        bool gone;

        public int Cue { get { return cue; } }
        public float At { get { return at; } }
        public float Rise { get { return rise; } }
        public float Hold { get { return hold; } }
        public int PoseIndex { get { return pose; } }
        public bool Shifts { get { return shifts; } }
        public AudioClip Sound { get { return sound; } }

        /// <summary>移りきった所を過ぎたか。手を出しきってから物を手に現す（<see cref="Handed"/>）</summary>
        public bool Reached { get { return started >= 0f && last >= Rest + rise; } }

        /// <summary>動き出す秒。寄る人は、着く少し前まで手を出さない</summary>
        float Rest { get { return near > 0f ? Mathf.Max(at, paced - PaceLead) : at; } }
        /// <summary>この行数で戻り始める。0 なら秒で戻る</summary>
        public int Until { get { return until; } }
        public float Near { get { return near; } }

        /// <summary>
        /// 寄る速さへ掛ける倍。寄り始めた時の値で着くまでの秒が決まる。主に近すぎて下がる時には掛けない。
        /// 聞いた会話が流れている間は DiveDirector が 1 より大きくする
        /// </summary>
        public float Hurry { get; set; } = 1f;

        /// <summary>
        /// 出た行の数が spoken の時に、cue の行がもう出ていて、until の行がまだ出ていないか。until が 0 以下なら、cue の行から後はずっと true。
        /// 行の数だけで見る。秒（hold）で戻る分と、会話が終わって戻る分（lets）は見ない
        /// </summary>
        public static bool Lasting(int spoken, int cue, int until)
        {
            return spoken >= cue && (until <= 0 || spoken < until);
        }

        /// <summary>出た行の数が spoken の時に、この仕草の合図の行が出ていて、終わりの行がまだ出ていないか（<see cref="Lasting"/>）</summary>
        public bool Lasts(int spoken)
        {
            return Lasting(spoken, cue, until);
        }

        /// <summary>
        /// 合図の行は出たが、主のそばへ寄って手を出しきるまでの途中か。出た行数は spoken。寄らない仕草（near が 0）は false。
        /// 行が秒で流れる間（場面 4 の聞いた会話）は、これが false になるまで次の行を出さない。待たないと、相手が歩いて来る途中で受け渡しの行になる
        /// </summary>
        public bool Coming(int spoken)
        {
            return near > 0f && Lasts(spoken) && !Reached;
        }

        void OnEnable()
        {
            started = -1f;
            last = -1f;
            ended = paced = called = met = -1f;
            backs = gone = false;
            quiet = false;
            if (part == null) part = GetComponent<GesturePart>();
            if (part != null) part.Clear();
            if (motion == null) motion = GetComponent<PersonMotion>();
            leaving = -1f;
            // 頭から掛かっている形（座って始まる人）は、合図の前の姿を一こまも見せない
            Apply(cue <= 0 && until > 0 ? 1f : 0f);
        }

        /// <summary>
        /// 合図からの秒 t での効き。動き出す前は 0、rise 秒で 1 へ上がり、hold が正なら hold 秒の後に rise 秒で 0 へ戻る
        /// </summary>
        public static float Weight(float t, float at, float rise, float hold)
        {
            if (t < at) return 0f;
            var up = rise > 0f ? Mathf.Clamp01((t - at) / rise) : 1f;
            if (hold <= 0f) return Mathf.SmoothStep(0f, 1f, up);
            var down = t - at - rise - hold;
            if (down <= 0f) return Mathf.SmoothStep(0f, 1f, up);
            return Mathf.SmoothStep(0f, 1f, 1f - Mathf.Clamp01(rise > 0f ? down / rise : 1f));
        }

        /// <summary>
        /// 戸を叩く手の引き。0〜1。count 回、first 秒から gap 秒おきに打つ。打つ時刻の <see cref="RapBack"/> 秒前から引き始め、
        /// 打つ時刻に 0 へ戻る。引くのはゆっくり、打つのは速い
        /// </summary>
        public static float Rap(float t, float first, float gap, int count)
        {
            for (var k = 0; k < count; k++)
            {
                var u = (t - (first + k * gap) + RapBack) / RapBack;
                if (u <= 0f || u >= 1f) continue;
                return u < 0.6f ? Mathf.SmoothStep(0f, 1f, u / 0.6f) : 1f - Mathf.SmoothStep(0f, 1f, (u - 0.6f) / 0.4f);
            }
            return 0f;
        }

        /// <summary>合図から since 秒たち、主の目と頭への向きの差が off 度の時に、まだ動き出さずに待つか</summary>
        bool Waits(float since, float off)
        {
            return since < 0f || off > seen && since < SeenWait;
        }

        /// <summary>
        /// 形を保つ秒。met は目が向いた秒で、まだなら負。up は形へ移りきる秒。
        /// 移りきった後に目が向いたら、そこから hold 秒は保つ
        /// </summary>
        public static float Stay(float met, float up, float hold)
        {
            return met < 0f ? SeenKeep : Mathf.Min(SeenKeep, Mathf.Max(0f, met - up) + hold);
        }

        /// <summary>主の目の向きと、この人の頭への向きの差。度。目を渡されていなければ 0</summary>
        float Off()
        {
            if (motion == null) motion = GetComponent<PersonMotion>();
            var eye = motion != null ? motion.Watched : null;
            return eye == null ? 0f : Vector3.Angle(eye.forward, motion.HeadAt - eye.position);
        }

        /// <summary>音を鳴らす k 打目の秒（合図から）</summary>
        public float Strike(int k)
        {
            return soundAt + k * gap;
        }

        /// <summary>
        /// 出た行数 spoken と記憶の時計 clock を渡して置き直す。
        /// silent なら音を鳴らさずに今の所まで進める（思い出した時。もう鳴ったはずの音をやり直さない）
        /// </summary>
        public void Show(int spoken, float clock, bool silent = false)
        {
            if (started < 0f)
            {
                if (spoken < cue) { Apply(0f); return; }
                if (seen > 0f && !silent)
                {
                    if (called < 0f) called = Mathf.Max(clock, notBefore);
                    if (!Waits(clock - called, Off())) started = clock;
                    if (started < 0f) { Apply(0f); return; }
                }
                else started = Mathf.Max(clock, notBefore);
            }
            var t = clock - started;
            if (seen > 0f && met < 0f && (silent || Off() <= seen)) met = t;
            if (t < 0f) { Apply(0f); return; }
            if (near > 0f) Approach(t);
            var w = Weight(t, Rest, rise, until > 0 ? 0f : seen > 0f ? Stay(met, Rest + rise, hold) : hold) * (1f - rapDepth * Rap(t, rapAt, rapGap, raps));
            if (until > 0 && (spoken >= until || ended >= 0f || lets && t > Rest + rise && HandInHand.Free(motion)))
            {
                if (ended < 0f) ended = t;
                w *= 1f - Weight(t, ended, rise, 0f);
            }
            Apply(w);
            if (part == null) part = GetComponent<GesturePart>();
            if (part != null) part.Place(spoken, clock, w, Reached ? t - Rest - rise : -1f);
            if (silent) quiet = true;
            Ring(t, quiet);
            quiet = false;
            last = t;
        }

        /// <summary>思い出した時に合図の時刻を当てる。合図の行がもう出ていて、時刻が分からなければ終わった所から</summary>
        public void Resume(int spoken, float clock)
        {
            if (spoken < cue) return;
            started = clock - (at + rise + Mathf.Max(0f, hold) + rise + Strike(Mathf.Max(1, strikes)) + 1f);
            last = clock - started;
            met = 0f;
            if (until > 0 && spoken >= until) ended = 0f;
        }

        /// <summary>
        /// 主のそばへ寄る。行き先は合図の時の主の目の所から決め、いまの所と主を結ぶ線の上で止まる。
        /// Mover が置いた所の上から毎回置き直すので、Mover の後に呼ばれる
        /// </summary>
        void Approach(float t)
        {
            if (motion == null) motion = GetComponent<PersonMotion>();
            // 主と手をつないで歩き出したら、寄った所は忘れて並ぶ所（HandInHand）に任せる
            if (motion != null && motion.Led)
            {
                gone = paced >= 0f;
                return;
            }
            if (gone) return;
            var eye = motion != null ? motion.Watched : null;
            if (paced < 0f)
            {
                if (eye == null) return;
                mover = GetComponent<Mover>();
                wasMoving = mover != null && mover.Started;
                paceFrom = transform.position;
                var away = paceFrom - eye.position;
                away.y = 0f;
                var far = away.magnitude;
                backs = far < near - Close;
                paceTo = far > near ? paceFrom - away * ((far - near) / far) : backs ? Room(eye.position, paceFrom, away) : paceFrom;
                paced = Vector3.Distance(paceFrom, paceTo) / (backs ? Pace : Pace * Mathf.Max(1f, Hurry));
            }
            if (mover != null && !wasMoving && mover.Started)
            {
                // 自分の線を歩き出した。寄った分は歩きながら戻す
                if (leaving < 0f) leaving = t;
                transform.position += (paceTo - paceFrom) * (1f - Mathf.SmoothStep(0f, 1f, (t - leaving) / LeaveSeconds));
                return;
            }
            // 下がる間は向きを変えずに、足を踏み替える
            if (backs) motion.KeepFacing = t < paced + PaceLead;
            transform.position = Vector3.Lerp(paceFrom, paceTo, paced > 0f ? Mover.Brisk(t / paced, PaceEdge) : 1f);
            if (eye == null) return;
            var face = eye.position - paceTo;
            face.y = 0f;
            if (face.sqrMagnitude > 1e-4f) transform.rotation = Quaternion.LookRotation(face);
        }

        /// <summary>
        /// 主から near m 離れた、立てる所。まっすぐ後ろが塞がっていれば、主のまわりを左右へずらして探す。
        /// どこも塞がっていれば、まっすぐ後ろの当たる手前まで
        /// </summary>
        Vector3 Room(Vector3 eye, Vector3 from, Vector3 away)
        {
            var back = away.sqrMagnitude > 1e-4f ? away.normalized : transform.forward * -1f;
            var ground = new Vector3(eye.x, from.y, eye.z);
            var best = from;
            foreach (var turn in Sides)
            {
                var to = ground + Quaternion.Euler(0f, turn, 0f) * back * near;
                var way = to - from;
                var free = way.magnitude;
                foreach (var hit in Physics.SphereCastAll(from + Vector3.up * 0.5f, Girth, way.normalized, way.magnitude, ~0, QueryTriggerInteraction.Ignore))
                    // 初めから重なっている物（自分と主）は距離が 0 で返る
                    if (hit.distance > 0f && !hit.transform.IsChildOf(transform)) free = Mathf.Min(free, hit.distance);
                if (free >= way.magnitude) return to;
                if (turn == 0f) best = from + way.normalized * free;
            }
            return best;
        }

        void Apply(float w)
        {
            // エディタで撮る時は OnEnable が回らないので、ここで引く
            if (motion == null) motion = GetComponent<PersonMotion>();
            if (motion == null) return;
            // 仕草を二つ持つ人では、効いていない方がもう一方の形を外さない
            if (pose >= 0 && w > 0f) motion.Pose(pose, w);
            else if (pose >= 0 && motion.PoseIndex == pose) motion.Pose(-1, 0f);
            if (shifts) motion.Shift(w);
        }

        void Ring(float t, bool silent)
        {
            if (sound == null || !Application.isPlaying) return;
            for (var k = 0; k < strikes; k++)
            {
                var s = Strike(k);
                if (last >= s || t < s) continue;
                if (silent) continue;
                if (source == null)
                {
                    source = gameObject.AddComponent<AudioSource>();
                    source.playOnAwake = false;
                    source.spatialBlend = 1f;
                    source.minDistance = 1.5f;
                    source.maxDistance = 25f;
                    source.rolloffMode = AudioRolloffMode.Linear;
                }
                source.PlayOneShot(sound, volume);
            }
        }
    }
}
