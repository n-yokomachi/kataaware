using System.Collections;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 5 の段の進行。潜ってきた眩暈を保ったまま明ける。煙草を取る操作で火を点けて押している間だけ吸う。吸っている間だけ眩暈が薄れる。
    /// 吸い終えて独白を出したら、モニターで「最後の一人を探す」を開く。
    ///
    /// **眩暈は時間で減らさない。** 明けた濃さ（場面 4 で `切断` が押せるようになってから渡った人数で決める。<see cref="Depth"/>）のまま保ち、見回しは許す。
    /// 明けて <see cref="pinAfter"/> 秒で煙草（灰皿の脇の箱）を開く。調べると箱から一本取る音が鳴って煙草の 1 ページ（RestScript）が出る。
    /// そのページを送ると場面1と同じジッポが鳴って火が点く。そこから先は自動では吸わない。調べる操作の長押しを受ける（<see cref="SmokeInput"/>）。
    /// 眩暈は吸った長さの合計に比例して <see cref="afterBlow"/> の割合まで下がる。離している間は濃さを保つ。
    /// 合計が <see cref="puffsToClear"/> 口に届いた一口を吐き終えたら時刻表の一服と同じ間（<see cref="SmokeBeats.TailSeconds"/> と <see cref="afterSmoke"/> の合計）で0にして独白を出す。
    /// 吸っている間も見回しはできる（調べた煙草へ目を向ける間だけ SceneFlow が預かる）。調べる操作は止める。
    /// 部屋の空気の音は大きめで始め、眩暈の濃さに合わせてふだんの大きさへ戻す（<see cref="RoomTone.Boost"/>）。
    ///
    /// **座位の仕度をここで掛ける。** <see cref="SceneFlow"/> が座位を組むのは
    /// <c>standAfter</c> が入っているときだけで、場面 5 は立ち上がらないので空にしてある。
    /// <c>CanMove</c> も <c>EyeHeight</c> も <see cref="SeatedPose.Seated"/> も直列化されないから、
    /// 掛けないと座ったはずの体で立って歩ける。
    ///
    /// **眩暈も SceneFlow ではなくここが掛ける。** SceneFlow の <c>ReleaseDaze</c> は
    /// <c>dazeUntil</c> が空だと最初の Update で自分の秒数に上書きしてしまい、
    /// 何人渡ってきたかが消える。組み立ては SceneFlow の daze を繋がない。
    ///
    /// **モニター**はリスト 2 枚を読ませてから「潜る」の二択を出す（文面は RestScript）。調べたところで画面の文字を流し、
    /// 「はい」か、二択を閉じたところで止める。「はい」の後の 1 ページを送って場面を閉じる所で、潜る音（<see cref="DiveSound"/>）を鳴らして庭（場面 6）へ。
    ///
    /// **思い出した時**（<see cref="ISceneMemory"/>）は、吸い終わった後ならモニターを開いた形、吸う前なら眩暈を保って煙草を開く形から始める。
    /// 煙草を調べてから独白が出るまでは残さない（<see cref="Settled"/>）。途中まで薄れた眩暈から始まることは無い
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class RestDirector : MonoBehaviour, ISceneMemory
    {
        /// <summary>停止に加える余裕。停止が先に切れて、吸っている途中で調べられるのを防ぐ</summary>
        public const float FreezeMargin = 0.25f;

        [SerializeField] SceneFlow flow;
        [SerializeField] DazeVolume daze;
        [Tooltip("火を点けて一服する一連。場面 1 と同じ仕組みを使い回す")]
        [SerializeField] Cigarette cigarette;
        [Tooltip("右手の指に挟んだ煙草。一服が始まる所で出し、そのまま持っている（場面 7 は吸いさしを持って始まる）")]
        [SerializeField] GameObject heldCigarette;
        [Tooltip("座位の姿勢。挿さったまま戻るので、頭から掛ける")]
        [SerializeField] SeatedPose pose;
        [Tooltip("吸い終わってから開く対象。モニター")]
        [SerializeField] GameObject diveItem;
        [Tooltip("明けてから開く対象。煙草の箱")]
        [SerializeField] GameObject cigaretteItem;
        [Tooltip("この id を調べたら一服する")]
        [SerializeField] string cigaretteId = RoomIds.Cigarette;
        [Tooltip("モニターの画面。最後の一人を探す間だけ文字を流す")]
        [SerializeField] TerminalScreen screen;
        [Tooltip("自室の空気の音。眩暈の濃さに合わせて大きくする")]
        [SerializeField] RoomTone tone;

        [Header("音")]
        [Tooltip("箱から一本取る音を鳴らす口元の音源")]
        [SerializeField] AudioSource voice;
        [Tooltip("箱から一本取る音（PackPull.wav）。場面 1 と同じ")]
        [SerializeField] AudioClip packPull;
        [Tooltip("潜る音。ジャックを挿す音（JackPlug.wav）")]
        [SerializeField] AudioClip plug;
        [Tooltip("潜る音に重ねる、データが飛ぶ音（SignalGlitch.wav）。頭だけ鳴らす")]
        [SerializeField] AudioClip glitch;

        [Header("椅子")]
        [Tooltip("座っているときの目線の高さ")]
        [SerializeField] float seatEyeHeight = 1.1f;

        [Header("眩暈")]
        [Tooltip("明けてから煙草を開くまで。秒")]
        [SerializeField] float pinAfter = 1.5f;
        [Tooltip("必要な長さを吸い終えたときの濃さ。明けた濃さに対する割合。ほぼ消える所")]
        [SerializeField, Range(0f, 1f)] float afterBlow = 0.15f;
        [Tooltip("明けた濃さのとき、部屋の空気の音をふだんの何倍にするかから 1 を引いた値")]
        [SerializeField] float toneBoost = 0.6f;

        [Header("煙草")]
        [Tooltip("何口分で眩暈が消えるか。一口は最長まで吸った長さで数える")]
        [SerializeField] float puffsToClear = 1.5f;
        [Tooltip("吐き終わってSmokeBeats.TailSeconds秒おいた後に独白が出るまで。秒")]
        [SerializeField] float afterSmoke = 0.8f;
        [Tooltip("吸い終わってから言う独白。本文は WriteRestScript が持ち、組み立てが書き込む")]
        [SerializeField] string[] afterSmokeLines = new string[0];

        /// <summary>場面 4 で `切断` が押せるようになってからこれだけ渡ると、いちばん濃くなる</summary>
        public const int DeepSpan = 8;
        /// <summary>いちばん薄い明け。場面 4 を通らずに始めた時もこれ</summary>
        public const float Shallow = 0.6f;
        /// <summary>いちばん濃い明け</summary>
        public const float Deepest = 0.85f;

        readonly SmokeInput input = new SmokeInput();
        bool smoking;
        bool resumed;
        bool scrolling;
        bool diving;
        bool sounded;
        float depth;

        /// <summary>もう吸い終わったか。動作確認から読む</summary>
        public bool Smoked { get; private set; }

        /// <summary>吸っている最中か。動作確認から読む</summary>
        public bool Smoking { get { return smoking; } }

        /// <summary>明けた時の眩暈の濃さ。動作確認から読む</summary>
        public float Deep { get { return depth; } }

        /// <summary>
        /// 押し続けた時に火を点け始めてから独白が出るまでの長さ。秒。吸う長さは操作で決まるので離している間があればその分だけ延びる。
        /// 動作確認から読む
        /// </summary>
        public float SmokeSeconds { get { return SmokeBeats.Total(0) + SmokeHold.Span(puffsToClear) + SmokeBeats.TailSeconds + afterSmoke; } }

        /// <summary>heldがtrueの間は煙草をふかす操作を押したままにする。実際の入力の代わりに動作確認から呼ぶ</summary>
        public void HoldInteract(bool held) { input.Forced = held; }

        /// <summary>
        /// 明けた時の眩暈の濃さ。場面 4 から来たなら、`切断` が押せるようになってから渡った人数 hops（<see cref="DiveHandoff.Hops"/>）で決める。
        /// 押せるようになってすぐ切断した時は <see cref="Shallow"/>、<see cref="DeepSpan"/> 人渡ると <see cref="Deepest"/>。場面 4 を通らずに始めた時は Shallow
        /// </summary>
        public static float Depth(bool fromDive, int hops)
        {
            if (!fromDive) return Shallow;
            return Mathf.Lerp(Shallow, Deepest, Mathf.Clamp01((float)hops / DeepSpan));
        }

        void Awake()
        {
            // Web: 潜る音はどれも先読みしない設定。読み替えの直前に鳴らすので、頭で展開を始めておく
            SoundLoad.Warm(packPull, plug, glitch);
        }

        IEnumerator Start()
        {
            if (flow == null)
            {
                Debug.LogError("RestDirector: flow が未接続", this);
                yield break;
            }
            Seat();
            // 思い出した時は、吸い終わった後なら眩暈も一服も出さない（Restore がモニターを開いてある）
            if (resumed && Smoked) yield break;
            depth = Depth(DiveHandoff.FromDive, DiveHandoff.Hops);
            if (daze != null) daze.Hold(depth, depth);
            if (diveItem != null) diveItem.SetActive(false);
            if (cigaretteItem != null) cigaretteItem.SetActive(false);
            if (heldCigarette != null) heldCigarette.SetActive(false);
            if (pinAfter > 0f) yield return new WaitForSeconds(pinAfter);
            if (flow.Completed || Smoked) yield break;
            if (cigaretteItem != null) cigaretteItem.SetActive(true);
        }

        void OnEnable()
        {
            if (flow == null) return;
            flow.Examining += Examining;
            flow.Examined += Examined;
        }

        void OnDisable()
        {
            if (flow != null)
            {
                flow.Examining -= Examining;
                flow.Examined -= Examined;
            }
            StopAllCoroutines();
            smoking = false;
            // 止めたコルーチンの finally は走らない。吸っている途中で消えた時も、手のまわりを薄める円を残さない
            if (daze != null) daze.Unfocus();
            if (flow != null) flow.ActionPrompt = null;
            if (cigarette != null) cigarette.Stop();
            if (tone != null) tone.Boost = 1f;
        }

        void Update()
        {
            // 部屋の空気の音は眩暈の濃さに付いていく。吸い終えた後はふだんの大きさ
            if (tone != null) tone.Boost = 1f + toneBoost * (depth > 0f && daze != null ? Mathf.Clamp01(daze.Blur / depth) : 0f);
            // モニターの二択を「いいえ」で閉じたら、流していた文字を止める
            if (scrolling && flow != null && !flow.Talking && !flow.Choosing) Scroll(false);
            // 「はい」の後の 1 ページを送り、場面を閉じ始めたところで潜る音。次の場面を読んでも鳴り残る
            if (diving && !sounded && flow != null && flow.Completed)
            {
                sounded = true;
                DiveSound.Play(plug, glitch);
            }
        }

        /// <summary>モニターを調べたその時（二択より前）。端末が一人を探す間、画面の文字を流す</summary>
        void Examining(IInteractable item)
        {
            if (item != null && item.Id == ConnectIds.Dive) Scroll(true);
        }

        /// <summary>
        /// 煙草を取った、またはモニターの「潜る」で「はい」を選んだ。行き先は庭（場面 6）。SceneFlow が次に読む村（nextScene）を、
        /// 朝の村（場面 9）ではなく夕方の庭の記憶として開くよう、印を立てる（<see cref="GardenHandoff"/>）
        /// </summary>
        void Examined(IInteractable item)
        {
            if (item == null) return;
            if (item.Id == cigaretteId)
            {
                if (!smoking && !Smoked) StartCoroutine(Smoke());
                return;
            }
            if (item.Id != ConnectIds.Dive) return;
            GardenHandoff.Pending = true;
            Scroll(false);
            diving = true;
        }

        void Scroll(bool on)
        {
            scrolling = on;
            if (screen != null) screen.Scroll(on);
        }

        /// <summary>挿さったまま椅子に戻る。歩かず、体は据えて首だけ振る</summary>
        void Seat()
        {
            var player = flow.Player;
            if (player == null) return;
            player.CanMove = false;
            player.CanLook = true;
            player.EyeHeight = seatEyeHeight;
            player.HeadYawLimit = HeadTurn.DefaultLimit;
            if (pose != null) pose.Seated = true;
        }

        /// <summary>
        /// 箱から一本取り、煙草の 1 ページを送ってから火を点け、押している間だけ吸って独白が出るまで。調べる操作は毎フレーム止め直す（ひとつの長い停止にすると先に切れる）。
        /// ページを読んでいる間は止めない（止めると送れない）。見回しは止めない。ページを読む間は SceneFlow が箱へ目を向けて預かる
        /// </summary>
        IEnumerator Smoke()
        {
            smoking = true;
            try
            {
                var took = Time.time;
                var known = -1f;
                var pulling = SoundLoad.Seconds(packPull, ref known);
                if (voice != null && packPull != null) voice.PlayOneShot(packPull);
                flow.Freeze(PlayerController.FaceSeconds + FreezeMargin);
                // ページを送り、箱の音も鳴り終わる所でジッポが鳴り出すように、火を点け始める
                var lightAt = took + SmokeBeats.LightAfterPack(pulling);
                while (flow.Talking || Time.time < lightAt)
                {
                    if (flow.Completed) yield break;
                    if (!flow.Talking) flow.Freeze(FreezeMargin);
                    yield return null;
                }
                if (flow.Completed) yield break;
                // 時刻表はジッポと火が移る所までを使う。0服なら自動では吸わない
                if (cigarette != null) cigarette.Light(0);
                // 火を点け始める所で指に煙草を持たせる
                if (heldCigarette != null) heldCigarette.SetActive(true);
                yield return Until(Time.time + SmokeBeats.Total(0));
                if (cigarette != null)
                {
                    // 時刻表はフレームごとに加えて進むので終わるのがわずかに遅れることがある
                    while (cigarette.Smoking)
                    {
                        if (flow.Completed) yield break;
                        flow.Freeze(FreezeMargin);
                        yield return null;
                    }
                    var need = SmokeHold.Need(puffsToClear);
                    input.Open(cigarette, heldCigarette);
                    while (true)
                    {
                        if (flow.Completed) yield break;
                        flow.Freeze(FreezeMargin);
                        // 眩暈は吸っている間だけ下げる。離している間は今の濃さで保つ
                        var level = SmokeHold.Daze(depth, afterBlow, cigarette.Drawn, need);
                        if (daze != null) daze.Hold(level, level);
                        Sharpen();
                        var enough = SmokeHold.Enough(cigarette.Drawn, need);
                        if (enough && !cigarette.Breathing) break;
                        input.Step(flow, cigarette, !enough);
                        yield return null;
                    }
                    input.Close(flow, cigarette);
                }
                // 吐き終わってから独白までの間で0にする。間の長さは時刻表で進む一服と同じにする
                var wait = SmokeBeats.TailSeconds + afterSmoke;
                Ease(0f, wait);
                yield return Until(Time.time + wait);
                if (flow.Completed) yield break;
            }
            finally
            {
                smoking = false;
                input.Close(flow, cigarette);
                if (daze != null) daze.Unfocus();
            }
            Smoked = true;
            if (daze != null) daze.Clear();
            flow.Say(afterSmokeLines);
            // 独白を出してから開く。吸っている最中にピンが浮いていると、手が塞がっているのに調べられるように見える
            if (diveItem != null) diveItem.SetActive(true);
        }

        /// <summary>
        /// 口元へ上げている手のまわりだけ、眩暈のぼかしと二重像を薄める。二重像は画面の幅の 2% ずれて重なるので、
        /// 目の近くの細い煙草では 2 本持っているように見える。部屋の側の眩暈は変えない
        /// </summary>
        void Sharpen()
        {
            var lens = Camera.main;
            if (daze == null || lens == null || heldCigarette == null) return;
            if (arm == null) arm = heldCigarette.GetComponentInParent<SmokeArm>();
            var up = arm != null ? Mathf.SmoothStep(0f, 1f, arm.Weight / ClearBy) : 0f;
            var view = lens.WorldToViewportPoint(heldCigarette.transform.position);
            if (up <= 0f || view.z <= 0f) { daze.Unfocus(); return; }
            daze.Focus(view, Vector2.one * DazeVolume.Apparent(HandRadius, view.z, lens.fieldOfView), lens.aspect, up);
        }

        /// <summary>眩暈を薄める円の半径。煙草と、挟んだ指が入る。m</summary>
        const float HandRadius = 0.06f;
        /// <summary>手の上がり具合がここまで来たら、円の内の眩暈を消し切る。遅いと、上げる途中の煙草が 2 本に見える</summary>
        const float ClearBy = 0.2f;
        SmokeArm arm;

        /// <summary>at まで待つ。その間は調べる操作を止める</summary>
        IEnumerator Until(float at)
        {
            while (Time.time < at)
            {
                if (flow.Completed) yield break;
                flow.Freeze(FreezeMargin);
                yield return null;
            }
        }

        void Ease(float to, float seconds)
        {
            if (daze != null) daze.Ease(to, to, seconds);
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        /// <summary>残す形。吸い終わったか</summary>
        [System.Serializable]
        public sealed class Memo
        {
            public bool smoked;
        }

        public string MemoryKey { get { return "rest.smoke"; } }

        /// <summary>吸っている間は残さない</summary>
        public bool Settled { get { return !smoking; } }

        public string Capture()
        {
            return JsonUtility.ToJson(new Memo { smoked = Smoked });
        }

        /// <summary>
        /// 吸い終わった後なら、眩暈を消してモニターを開いた形にする。吸う前なら、明けと同じく眩暈を保って煙草を開く（Start）。
        /// 煙草が調べ済みの印に無くても吸い終えた形を残していれば（煙草を対象にする前のセーブ）、煙草を済んだことにする。済ませないと場面が閉じない
        /// </summary>
        public void Restore(string data)
        {
            resumed = true;
            var memo = string.IsNullOrEmpty(data) ? null : JsonUtility.FromJson<Memo>(data);
            var done = flow != null && flow.Progress != null ? flow.Progress.Done : null;
            // 残した形が読めなければ、前の作り（手動のセーブは吸い終わった後にしか中身を持たない）と読む
            Smoked = memo == null || memo.smoked || (done != null && done.Contains(cigaretteId));
            if (Smoked && done != null && !done.Contains(cigaretteId)) done.Add(cigaretteId);
            if (Smoked && daze != null) daze.Clear();
            if (diveItem != null) diveItem.SetActive(Smoked);
            if (cigaretteItem != null) cigaretteItem.SetActive(Smoked);
            if (heldCigarette != null) heldCigarette.SetActive(Smoked);
        }
    }
}
