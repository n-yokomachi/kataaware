using System.Collections;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 7（自室・気づき）の段の進行（シナリオ設計 11 節、作り込みの設計 6 節）。庭の記憶が途切れた次のフレームに、夜の自室の椅子で戻る。
    /// 座ったまま、ジャックは手首に挿さったまま、モニターは灯ったまま（場面 5 と同じ形）。右手には場面 5 で点けた吸いさしの煙草があり、指先から一筋の煙が立っている。
    ///
    /// **眩暈を出さない。** ほかの記憶から戻った時は必ずぼやけと二重像が出るが、ここだけ出さない。一瞬も出さない。
    /// 組み立て（BuildNotice）は SceneFlow に眩暈を繋がず、黒からの明けも 0 秒にする（庭が途切れた次のフレームに部屋が映る）。
    ///
    /// **始まりは冒頭の 1 ページと煙草。** 明けたところで冒頭の 1 ページ（<see cref="openingLines"/>）を出し（場面 1 の冒頭と同じ出し方）、
    /// 同時に煙草（<see cref="NoticeIds.Smoke"/>）を開く（ピンはページを送ってから立つ）。調べると煙草の 1 ページが出る。送ると場面5と同じ
    /// 長押しの操作（<see cref="SmokeInput"/>）を一口だけ受ける。吐き終わったところで違和感が無いことに気づく独白を出し、曲を入れ、モニターを開く。
    /// 場面 5 では吸うと薄れた眩暈が、ここでは最初から無い。その差を独白より先に渡す。
    /// 指先の煙は、モニター（アクセスログ）を読み終えたところで細くして止める（場面 1 と同じ）。
    ///
    /// 座る・立つは SceneFlow の standAfter（<see cref="NoticeIds.Jack"/>）が受け持つ。抜くしぐさは場面 1 の <see cref="JackPull"/> がそのまま動く。
    /// 立ち上がりきったら、コートハンガーの方へ目を向け直す（<see cref="turnSeconds"/>）。次のピンが真後ろにあって見えないため。
    /// ここが受け持つのは、煙草と独白、モニターを開くこと、立った後の向き直し、コートハンガーのジャケットを取って着ること。
    /// ドアは場面 1 と同じく SceneFlow の二択・出がけの音・暗転で、ガレージ（場面 8）へ切り替わる
    ///
    /// **曲**（音楽の設計書 5 節、<see cref="MusicCue.Notice"/>）は、ふかすまでは無音のまま置き、気づく独白が出る所からフェードインする。
    /// ドアの二択で「はい」を選んだ所から消し始め、出がけの音と黒のまま待つ間（<see cref="SceneFlow.ExitSeconds"/>）で消しきる。場面 8 へは持ち越さない
    ///
    /// **思い出した時**（<see cref="ISceneMemory"/>）は、煙草を調べ済みなら気づいた後（モニターを開いた形）から始め、まだなら煙を立てた頭の形から始める。
    /// ジャックを抜いたか（<see cref="JackPull"/> と SceneFlow の立ち上がり）とジャケットを着たか（ここ）は、調べ済みの印から戻す
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class NoticeDirector : MonoBehaviour, ISceneMemory
    {
        /// <summary>停止に足す余裕。停止が先に切れて、演出の途中で調べられるのを防ぐ</summary>
        public const float FreezeMargin = 0.25f;

        [SerializeField] SceneFlow flow;
        [Tooltip("気づく独白を出したところで開く対象。モニター（アクセスログ）")]
        [SerializeField] GameObject logItem;

        [Header("冒頭")]
        [Tooltip("明けてから冒頭の 1 ページを出すまで。秒")]
        [SerializeField] float openingAfter = 0.5f;
        [Tooltip("明けたところで出す 1 ページ。本文は WriteNoticeScript が持ち、組み立てが書き込む")]
        [SerializeField] string[] openingLines = new string[0];
        [Tooltip("冒頭の 1 ページと一緒に開く対象。煙草")]
        [SerializeField] GameObject smokeItem;

        [Header("煙草をふかして気づく")]
        [Tooltip("吸いさしの煙草の音と煙。場面 1・5 と同じ仕組み")]
        [SerializeField] Cigarette cigarette;
        [Tooltip("右手の指に挟んだ吸いさしの煙草。最初から持っていて、指先の煙が止まりきった所で消す")]
        [SerializeField] GameObject heldCigarette;
        [Tooltip("この id を調べたら一度だけふかす")]
        [SerializeField] string smokeId = NoticeIds.Smoke;
        [Tooltip("吐き終わってから気づく独白を出すまで。秒")]
        [SerializeField] float afterPuff = 0.4f;
        [Tooltip("戻った時の違和感が無いことに気づく独白。本文は WriteNoticeScript が持ち、組み立てが書き込む")]
        [SerializeField] string[] noticeLines = new string[0];
        [Tooltip("この id を済ませて文を読み終えたら、指先の煙を止める")]
        [SerializeField] string logId = NoticeIds.Log;
        [Tooltip("指先の煙を細くして止めるのにかける秒。出ていた粒はその後も寿命まで流れる")]
        [SerializeField] float snuffSeconds = 4f;

        [Header("立った後に向き直す")]
        [Tooltip("ジャックを抜いて立ち上がりきったら、ここへ目を向け直す。コートハンガーの対象")]
        [SerializeField] Transform turnTo;
        [Tooltip("向き直すのにかける秒。速いと酔う")]
        [SerializeField] float turnSeconds = 1.2f;

        [Header("ジャケットを取って着る")]
        [Tooltip("この id を調べたら、コートハンガーのジャケットを取って着る")]
        [SerializeField] string coatId = NoticeIds.Coat;
        [Tooltip("この id を調べたら（二択で「はい」を選んだら）、曲を消し始める")]
        [SerializeField] string doorId = NoticeIds.Door;
        [Tooltip("体に付けたジャケット。頭では脱いでいて、着る音の終わりの少し前に着せる")]
        [SerializeField] Garment garment;
        [Tooltip("コートハンガーに掛けたジャケット（場面 3 で掛けた物）。着せたところで消す")]
        [SerializeField] GameObject hung;
        [Tooltip("着る音を鳴らす口元の音源")]
        [SerializeField] AudioSource voice;
        [Tooltip("着る音")]
        [SerializeField] AudioClip jacketOn;
        [Tooltip("音の終わりから、着せ替えるまでさかのぼる秒")]
        [SerializeField] float swapBeforeEnd = 0.6f;

        readonly SmokeInput input = new SmokeInput();
        bool puffing;
        bool smoldering;
        bool turned;
        bool turning;
        bool dressing;
        bool resumed;

        /// <summary>気づく独白を出したか（モニターを開いたか）。動作確認から読む</summary>
        public bool Noticed { get; private set; }

        /// <summary>煙草を調べてから気づく独白が出るまでの間か。長押しの操作を待っている間も含む。動作確認から読む</summary>
        public bool Puffing { get { return puffing; } }

        /// <summary>heldがtrueの間は煙草をふかす操作を押したままにする。実際の入力の代わりに動作確認から呼ぶ</summary>
        public void HoldInteract(bool held) { input.Forced = held; }

        /// <summary>指先から煙が立っているか。動作確認から読む</summary>
        public bool Smoldering { get { return smoldering; } }

        /// <summary>ジャケットを着ている最中か。動作確認から読む</summary>
        public bool Dressing { get { return dressing; } }

        /// <summary>立った後に向き直したか（向き直している最中も含む）。動作確認から読む</summary>
        public bool Turned { get { return turned; } }

        void OnEnable()
        {
            if (flow == null)
            {
                Debug.LogError("NoticeDirector: flow が未接続", this);
                enabled = false;
                return;
            }
            // 場面 3 でコートハンガーに掛けたまま。Garment.Worn は直列化されるが、組み立てと食い違っても頭はこの形
            if (garment != null) garment.Worn = false;
            if (hung != null) hung.SetActive(true);
            // 気づく独白を出すまでは伏せておく。煙草は冒頭の 1 ページと一緒に開く
            if (logItem != null) logItem.SetActive(false);
            if (smokeItem != null) smokeItem.SetActive(false);
            flow.Examined += OnExamined;
        }

        void OnDisable()
        {
            if (flow != null)
            {
                flow.Examined -= OnExamined;
                // 着ている途中で止められたら、足を戻す（finally は走らない）
                if (dressing && flow.Player != null) flow.Player.CanMove = true;
                if (turning && flow.Player != null) flow.Player.FreeLook(this);
            }
            StopAllCoroutines();
            input.Close(flow, cigarette);
            puffing = false;
            turning = false;
            dressing = false;
        }

        /// <summary>指先から煙を立てた形で始め、少し置いて冒頭の 1 ページを出す。思い出した時は Restore が形を決めてある</summary>
        IEnumerator Start()
        {
            if (flow == null || resumed) yield break;
            // 記憶の中で右上に出ていた行を出す。思い出した時は出さない
            LingerRow.Begin(flow);
            Smolder();
            if (openingAfter > 0f) yield return new WaitForSeconds(openingAfter);
            if (flow.Completed) yield break;
            if (openingLines != null && openingLines.Length > 0) flow.Say(openingLines);
            if (smokeItem != null) smokeItem.SetActive(true);
        }

        void Update()
        {
            if (flow == null || flow.Progress == null) return;
            var done = flow.Progress.Done;
            // モニターを読み終えたら、指先の煙を細くして止める
            if (smoldering && done.Contains(logId) && !flow.Talking && !flow.Choosing)
            {
                smoldering = false;
                if (cigarette != null) cigarette.Snuff(snuffSeconds);
                StartCoroutine(PutOut());
            }
            // ジャックを抜いて立ち上がりきったら、コートハンガーの方へ向き直す
            var player = flow.Player;
            if (!turned && player != null && done.Contains(NoticeIds.Jack) && player.CanMove && !flow.Frozen && !flow.Talking)
            {
                turned = true;
                if (turnTo != null) StartCoroutine(Turn(player));
            }
        }

        /// <summary>右手の指に吸いさしを持たせ、指先から一筋の煙を立てる。音は鳴らさない</summary>
        void Smolder()
        {
            if (heldCigarette != null) heldCigarette.SetActive(true);
            if (cigarette == null) return;
            cigarette.Smolder(Fingertip());
            smoldering = true;
        }

        /// <summary>煙が細くなりきった所で、指の煙草を消す</summary>
        IEnumerator PutOut()
        {
            if (snuffSeconds > 0f) yield return new WaitForSeconds(snuffSeconds);
            // 煙は煙草の子に立っているので、煙草ごとは切らない。出ていた粒は寿命まで流れる。形だけを消す
            if (heldCigarette != null)
                foreach (var r in heldCigarette.GetComponentsInChildren<MeshRenderer>(true)) r.enabled = false;
        }

        /// <summary>
        /// 一筋の煙を出す所。指に挟んだ煙草の火の先。煙草が無ければ、場面 1（<see cref="RoomIntroDirector"/>）と同じく
        /// 肘掛けに置いた右手の人差し指の中の骨、それも無ければ右手、それも無ければ null（口元から）
        /// </summary>
        Transform Fingertip()
        {
            // 指に挟んだ煙草があれば、その火の先から
            var tip = heldCigarette != null ? heldCigarette.transform.Find(SmokePuffs.TipName) : null;
            if (tip != null) return tip;
            var player = flow != null ? flow.Player : null;
            var pose = player != null ? player.GetComponentInChildren<SeatedPose>(true) : null;
            var animator = pose != null ? pose.Animator : null;
            if (animator == null || !animator.isHuman) return null;
            var bone = animator.GetBoneTransform(HumanBodyBones.RightIndexIntermediate);
            return bone != null ? bone : animator.GetBoneTransform(HumanBodyBones.RightHand);
        }

        void OnExamined(IInteractable item)
        {
            if (item == null) return;
            if (item.Id == smokeId && !puffing && !Noticed) StartCoroutine(PuffAndNotice());
            if (item.Id == coatId && !dressing) StartCoroutine(PutOn());
            // ドアの二択で「はい」を選んだ（Examined は「はい」の後に来る）。出がけの音と黒のまま待つ間で曲を消しきり、場面 8 へ持ち越さない
            if (item.Id == doorId) MusicBed.FadeOut(flow.ExitSeconds);
        }

        /// <summary>
        /// 煙草の 1 ページを送ってから長押しで一口だけ吸わせ、吐き終わってから気づく。一口の長さは操作で決まる。眩暈も部屋の音も変えない。
        /// 操作を待つ間とふかす間は調べる操作を止める
        /// （ページを読む間は止めない。止めると送れない）。見回しは、ページを読む間だけ SceneFlow が煙草へ目を向けて預かる
        /// </summary>
        IEnumerator PuffAndNotice()
        {
            puffing = true;
            try
            {
                flow.Freeze(PlayerController.FaceSeconds + FreezeMargin);
                while (flow.Talking)
                {
                    if (flow.Completed) yield break;
                    yield return null;
                }
                if (cigarette != null)
                {
                    input.Open(cigarette, heldCigarette);
                    var begun = false;
                    while (true)
                    {
                        if (flow.Completed) yield break;
                        flow.Freeze(FreezeMargin);
                        if (cigarette.Breathing) begun = true;
                        else if (begun) break;
                        input.Step(flow, cigarette, !begun);
                        yield return null;
                    }
                    input.Close(flow, cigarette);
                }
                var until = Time.time + afterPuff;
                while (Time.time < until)
                {
                    if (flow.Completed) yield break;
                    flow.Freeze(FreezeMargin);
                    yield return null;
                }
            }
            finally
            {
                puffing = false;
                input.Close(flow, cigarette);
            }
            Notice();
        }

        /// <summary>気づく独白を積み、モニターを開く。独白を送っている間は SceneFlow が調べる操作を受け付けない</summary>
        void Notice()
        {
            Noticed = true;
            if (noticeLines != null && noticeLines.Length > 0) flow.Say(noticeLines);
            if (logItem != null) logItem.SetActive(true);
            // 気づく独白が出る所から、曲をフェードインする。ふかすまでは無音のまま
            MusicBed.Play(MusicCue.Notice);
        }

        /// <summary>立ち上がった後、コートハンガーの方へ目を向け直す。向けている間は見回しを預かる</summary>
        IEnumerator Turn(PlayerController player)
        {
            turning = true;
            player.HoldLook(this);
            try
            {
                player.Face(turnTo.position, turnSeconds);
                var until = Time.time + turnSeconds + 0.1f;
                while (Time.time < until && player.Facing) yield return null;
            }
            finally
            {
                turning = false;
                player.FreeLook(this);
            }
        }

        /// <summary>
        /// コートハンガーのジャケットを取って着る。着る音を鳴らし、音の終わりの少し前に、ハンガーのジャケットを消して体へ着せる
        /// （取る・着る動きは作らない。場面 3 で掛けたのと同じ扱い）。鳴り終わるまでほかを調べさせず、足も止める。見回しは止めない
        /// </summary>
        IEnumerator PutOn()
        {
            var player = flow.Player;
            dressing = true;
            if (player != null) player.CanMove = false;
            try
            {
                // Web では、鳴らす時に読み込み始めると鳴り出しが展開の後へ延び、着る音と着せ替えがずれる。
                // 展開を待ってから鳴らす。待つ間も止めておく。エディタとスタンドアロンでは待たない（SoundLoad）
                if (!SoundLoad.Ready(jacketOn)) yield return SoundLoad.Wait(jacketOn, () => flow.Freeze(FreezeMargin));
                var beats = new JacketBeats(jacketOn != null ? jacketOn.length : 0f, swapBeforeEnd);
                if (voice != null && jacketOn != null) voice.PlayOneShot(jacketOn);
                var on = false;
                for (var t = 0f; t < beats.Sound; t += Time.deltaTime)
                {
                    flow.Freeze(FreezeMargin);
                    if (!on && beats.WornPuttingOn(t))
                    {
                        on = true;
                        Dress();
                    }
                    yield return null;
                }
                if (!on) Dress();
            }
            finally
            {
                dressing = false;
                if (player != null) player.CanMove = true;
            }
        }

        /// <summary>ハンガーのジャケットを消し、体へ着せる</summary>
        void Dress()
        {
            if (hung != null) hung.SetActive(false);
            if (garment != null) garment.Worn = true;
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        public string MemoryKey { get { return "notice.steps"; } }

        /// <summary>ふかしている間と、向き直している間と、着ている間は残さない</summary>
        public bool Settled { get { return !puffing && !turning && !dressing; } }

        /// <summary>どこまで来たかは調べ済みの印から決まるので、自分では残さない</summary>
        public string Capture() { return null; }

        /// <summary>
        /// 冒頭の 1 ページは出さない。煙草を調べ済みなら、独白を出さずにモニターを開いた形にする（独白を読み終えるまでは残さない）。
        /// ログを調べ済みの印があって煙草の印が無ければ（煙草を対象にする前のセーブ）、煙草を済んだことにする。済ませないと場面が閉じない。
        /// 煙はモニターを済ませるまで立てておく。ジャケットを調べ済みなら、音も無しに着た形へ置く。
        /// ジャックを抜いた形は <see cref="JackPull"/> と SceneFlow が戻す。抜いた後なら向き直しは済んだものとする
        /// </summary>
        public void Restore(string data)
        {
            resumed = true;
            var done = flow != null && flow.Progress != null ? flow.Progress.Done : null;
            if (done == null) return;
            if (done.Contains(logId) && !done.Contains(smokeId)) done.Add(smokeId);
            Noticed = done.Contains(smokeId);
            if (logItem != null) logItem.SetActive(Noticed);
            // 冒頭の 1 ページは読み終えてからしか残さないので、もう出さずに煙草を開いておく
            if (smokeItem != null) smokeItem.SetActive(true);
            // 気づいた後なので、曲も流れている形にする（黒から明けるのと一緒にフェードイン）
            if (Noticed && Application.isPlaying) MusicBed.Play(MusicCue.Notice);
            if (!done.Contains(logId)) Smolder();
            else if (heldCigarette != null) heldCigarette.SetActive(false);
            turned = done.Contains(NoticeIds.Jack);
            if (done.Contains(coatId)) Dress();
        }
    }
}
