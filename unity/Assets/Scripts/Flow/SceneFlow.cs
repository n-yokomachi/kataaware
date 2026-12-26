using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 歩いて調べる場面 1 つ分の進行。毎フレーム、対象の選択 → 印 → 調べる → 字幕 → 完了の判定の順に進める。
    /// 字幕の表示中は E とクリックを字幕の送りにだけ使い、調べる操作は受け付けない。
    /// 二択は画面の真ん中の札（<see cref="HudView.SetChoice"/>）に出し、そのあいだはカーソルを出して札をマウスでも選べるようにする。
    /// 止まっている間は調べる操作と進行が止まる。見回しと移動は止めない（場面 1 の停止はすべて座っている間に起きる）。
    /// 必須の対象をすべて調べ、字幕も出ておらず、止まってもいなければ暗転して「続く」を出す。
    ///
    /// **調べたら、その物を画面の真ん中へ持ってくる。** 調べる操作は視線から 40 度の内の物を拾うので、
    /// 調べた物が真ん中から外れていることがある。調べたら目をその物へ回し（<see cref="PlayerController.Face"/>）、
    /// その物の字幕・二択・その物が起こした止まりが済むまで見回しと歩きを封じる（<see cref="PlayerController.HoldLook"/>・
    /// <see cref="PlayerController.HoldMove"/>）。目は 1 秒かけてなめらかに回す（<see cref="PlayerController.FaceSeconds"/>）。
    /// 演出がもともと目を動かす所（端末の前へ座る、露店の内側へ回る）は、演出の側が勝つ
    /// </summary>
    public sealed class SceneFlow : MonoBehaviour
    {
        public const string ToBeContinued = "（仮）続く";
        /// <summary>暗転にかける秒数</summary>
        public const float FadeSeconds = 1.5f;
        /// <summary>場面の頭で黒から明ける秒数</summary>
        public const float FadeInSeconds = 1.2f;
        /// <summary>座位から立位へ目線を上げる秒数</summary>
        public const float StandSeconds = 0.6f;

        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("眩暈の強さの容れ物。無ければ眩暈を使わない")]
        [SerializeField] DazeVolume daze;
        [Tooltip("ラジアン。視線からこの角度以内の対象だけ選ぶ")]
        [SerializeField] float maxAngle = InteractionPicker.MaxAngle;
        [Tooltip("必須をすべて終えたら読むシーンの名前。空なら「続く」で止まる")]
        [SerializeField] string nextScene = "";

        [Header("場面の頭と終わり")]
        [Tooltip("黒いうちに出す見出し。空なら出さず、そのまま明ける")]
        [SerializeField, TextArea] string openingCard = "";
        [Tooltip("見出しを出しておく秒数")]
        [SerializeField] float cardSeconds = 2.4f;
        [Tooltip("見出しから明けるまでの秒数")]
        [SerializeField] float cardLiftSeconds = 1.8f;
        [Tooltip("見出しが無いとき、黒から明ける秒数。0 なら明けを挟まず、最初のフレームから映す（場面 7 は庭が途切れた次のフレームに部屋が映る）。" +
            "思い出して来た時は、0 でも既定の秒数で黒から明ける")]
        [SerializeField] float fadeInSeconds = FadeInSeconds;
        [Tooltip("出て行くときに 1 度鳴らす音。扉の開け閉めなど")]
        [SerializeField] AudioSource exitSound;
        [Tooltip("その音を鳴らしてから暗転するまでの秒数。扉が閉まる瞬間に合わせる")]
        [SerializeField] float exitSoundSeconds = 1.45f;
        [Tooltip("次の場面へ渡す前に暗転するか。見出しを挟んで切り替えるときに使う")]
        [SerializeField] bool cutToBlack;
        [Tooltip("暗転してから次の場面を読むまでの秒数。音の余韻はここで鳴り切る")]
        [SerializeField] float blackHoldSeconds = 0.55f;

        [Header("座って始める")]
        [Tooltip("座っているときの目線の高さ")]
        [SerializeField] float seatEyeHeight = 1.1f;
        [Tooltip("この id を調べると立ち上がって移動できるようになる。空なら最初から立っている")]
        [SerializeField] string standAfter = "";
        [Tooltip("立ち上がって足を下ろす場所。椅子の中に立ち尽くさないよう、ここへ滑らせる")]
        [SerializeField] Transform standSpot;
        [Tooltip("立ってから効かせる当たり。座っている間は椅子に当たらないよう切っておく")]
        [SerializeField] GameObject chairBlocker;
        [Tooltip("立つときに後ろへ押す椅子。椅子と机のあいだに立つ幅を空ける")]
        [SerializeField] Transform chair;
        [Tooltip("椅子を押し下げる距離。椅子の後ろ向きに。メートル")]
        [SerializeField] float chairPushBack = 0.24f;
        [Tooltip("座っている間、首を左右に振れる角度。度。片側の値。場面ごとに持つ（場面 1 は前方 120 度の 60、ほかは HeadTurn.DefaultLimit の 90）")]
        [SerializeField] float seatedHeadLimit = HeadTurn.DefaultLimit;

        [Header("物音")]
        [Tooltip("物音を鳴らす音源（2D。口元の Voice と同じもの）。無ければ鳴らさない")]
        [SerializeField] AudioSource foley;
        [Tooltip("椅子から立ち上がる音（ChairRise.wav）。standAfter で立ち上がり始めた時に鳴らす")]
        [SerializeField] AudioClip rise;

        [Header("目覚めの起き上がり")]
        [Tooltip("座位の目線からどれだけ下から始めるか。メートル")]
        [SerializeField] float wakeDrop = WakeUp.DefaultDrop;
        [Tooltip("始まりの伏し目の角度。度")]
        [SerializeField] float wakeStartPitch = WakeUp.DefaultStartPitch;
        [Tooltip("起き上がりにかける秒数。0 なら起き上がりを入れない")]
        [SerializeField] float wakeSeconds = WakeUp.DefaultSeconds;
        [Tooltip("自分の体。座位と立位の姿勢を切り替える")]
        [SerializeField] GameObject body;

        [Header("入ったときの眩暈")]
        [SerializeField] float dazeBlur = 1f;
        [SerializeField] float dazeWobble = 1f;
        [Tooltip("秒。解放してからこの時間で 0 になる")]
        [SerializeField] float dazeSeconds = 5f;
        [Tooltip("この id を調べるまで眩暈を保つ。空なら入った時点から消え始める")]
        [SerializeField] string dazeUntil = "";

        readonly SubtitleQueue subtitles = new SubtitleQueue();
        List<IInteractable> items;
        SceneProgress progress;
        StandUp standUp;
        WakeUp wakeUp;
        SeatedPose seatedPose;
        bool pendingInteract;
        float frozenUntil;
        bool dazeReleased;
        Vector3 seatedSpot;
        Vector3 chairSpot;
        Choice choice;
        IInteractable asking;
        /// <summary>行を選ぶ問いにする対象の id と、その行。場面の演出が渡す（<see cref="Offer"/>）。渡していなければ null</summary>
        string offerId;
        IReadOnlyList<string> offered;
        IReadOnlyList<string> offeredNotes;
        string offeredHeading;
        readonly ChoicePointer pointer = new ChoicePointer();
        /// <summary>調べている物。その字幕・二択・止まりが済むまで見回しを封じる。調べていなければ null</summary>
        IInteractable attending;
        /// <summary>その物の文（と、調べたその時に演出が足した文）を積み終えた所。<see cref="SubtitleQueue.Passed"/> がここへ届けば読み終えた</summary>
        int attendLines;
        /// <summary>その物を調べたその時に掛かった止まりの終わり</summary>
        float attendUntil;
        /// <summary>画面の真ん中の枠の上に見せる物の占める所（<see cref="ShowAbove"/>）。頼まれていなければ null</summary>
        Bounds? above;
        /// <summary>場面の演出の、状態を取り出す・当てる口。初めて使う時に拾う</summary>
        List<ISceneMemory> memories;
        /// <summary>直近の自由に動ける所の写し。まだ一度も来ていなければ null</summary>
        SceneMemo kept;
        /// <summary>前のフレームも自由に動ける所だったか。来たばかりのフレームで写しを取り直す</summary>
        bool keptLast;
        /// <summary>写しを取った時の調べ済みの数。増えたら取り直す</summary>
        int keptDone = -1;
        /// <summary>思い出して来た。場面の頭の見出しを出さない</summary>
        bool resumed;

        /// <summary>
        /// 対象を調べたその時。前提が揃っていて、その対象の文を出し始めたときに呼ぶ。
        /// 二択を持つ対象でも、文を読む前（二択に答える前）に来る。前提が未達で文だけ出たときは呼ばない
        /// </summary>
        public event Action<IInteractable> Examining;

        /// <summary>対象を調べて済んだ直後。前提が未達で文だけ出たときは呼ばない</summary>
        public event Action<IInteractable> Examined;

        /// <summary>枠の上の縁と看板の下の縁の間、画面の上の縁と看板の上の縁の間に空ける幅。画面の高さを 1 として</summary>
        const float SignClear = 0.03f;

        /// <summary>
        /// いま調べた看板の板 board を、画面の真ん中に出る看板のページの枠のすぐ上に見せる。調べたその時（<see cref="Examining"/>・<see cref="Examined"/>）に演出が呼ぶ。
        ///
        /// 看板のページは画面の真ん中の枠に出す（オーナー、2026-09-29）。調べた物は画面の真ん中へ向ける（<see cref="PlayerController.Face"/>）ので、
        /// そのままでは訳の枠が、読んでいる看板そのものを隠す（2026-12-25 の再生の評価）。枠は真ん中に出したまま、目の方を少し下げて、
        /// 看板を枠の上の空きに見せる（<see cref="Gaze.Between"/>）。調べる所（ピン）は看板から読む側へ引き出してあるので、
        /// 渡すのは調べる所ではなく、看板の板そのものの占める所
        /// </summary>
        public void ShowAbove(Bounds board)
        {
            above = board;
        }

        public SceneProgress Progress => progress;

        /// <summary>場面固有の演出が、向きを変えたり見回しを止めたりするのに使う</summary>
        public PlayerController Player => player;
        public bool Completed { get; private set; }

        /// <summary>調べる操作と進行が止まっているか。見回しは止めない</summary>
        public bool Frozen => Time.time < frozenUntil;

        /// <summary>字幕を出している最中か</summary>
        public bool Talking => subtitles.IsTalking;

        /// <summary>二択を出している最中か</summary>
        public bool Choosing => choice != null;

        /// <summary>直近に答えた問いで選んだ番号。横の並びは左から、行を選ぶ問いは上から数える。まだ答えていなければ -1。Examined の呼び手が読む</summary>
        public int Picked { get; private set; } = -1;

        /// <summary>
        /// id の対象の問いを、はい / いいえ の代わりに rows から 1 行を選ぶ形にする（<see cref="Choice.Rows"/>）。
        /// どの行を選んでも済んだ事にして先へ進める。rows が空なら はい / いいえ のまま。場面 3 で潜る相手を選ぶ所が使う。
        /// notes は行ごとの後ろに小さく出す字（<see cref="Choice.Note"/>）。
        /// heading は問いと行のあいだに出す1行（<see cref="Choice.Heading"/>）
        /// </summary>
        public void Offer(string id, IReadOnlyList<string> rows, IReadOnlyList<string> notes = null, string heading = null)
        {
            offerId = id;
            offered = rows;
            offeredNotes = notes;
            offeredHeading = heading;
        }

        /// <summary>目覚めの起き上がりの途中か。起き上がりの無い場面と、起き上がり終えた後は false</summary>
        public bool Waking => wakeUp != null && !wakeUp.Done;

        /// <summary>
        /// 場面の頭の明けを、場面の演出が預かっている間 true（場面 1 の呼吸と瞬き、<see cref="RoomIntroDirector"/>）。
        /// 預かっている間、SceneFlow は黒から明けず（Start）、目覚めの起き上がりも始めない（背を預けて天井を見た形のまま）。
        /// 演出が明けきってから false に戻すと、そこから起き上がる。
        /// 演出が Awake で立て、思い出した時（<see cref="ISceneMemory.Restore"/>）は下ろす。そのときは SceneFlow がいつもどおり黒から明ける
        /// </summary>
        public bool OpeningHeld { get; set; }

        /// <summary>
        /// いま出している行。出していなければ null。
        /// 台詞の途中でしぐさを入れたい演出が、どこまで進んだかを見るのに使う
        /// </summary>
        public string CurrentLine => subtitles.Current;

        /// <summary>
        /// 場面を閉じ始めてから次の場面を読むまでの秒。出がけの音（鳴らす時）と、黒のまま待つ間（先に黒く落とす時）。
        /// 閉じる所で曲を消し始め、次の場面へ持ち越さないように、演出がこの秒で消す（場面 7 のドア）
        /// </summary>
        public float ExitSeconds => ExitSpan(exitSound != null, exitSoundSeconds, cutToBlack, blackHoldSeconds);

        /// <summary><see cref="ExitSeconds"/> の中身。負の秒は 0 と読む</summary>
        public static float ExitSpan(bool sounds, float soundSeconds, bool toBlack, float blackSeconds)
        {
            return (sounds ? Mathf.Max(0f, soundSeconds) : 0f) + (toBlack ? Mathf.Max(0f, blackSeconds) : 0f);
        }

        /// <summary>
        /// 必須を済ませたあとも続きの演出がある場面で、そのあいだ場面を閉じるのを止める。
        /// Freeze と違って調べる操作は止めないので、字幕は送れる。
        /// 必須がひとつしかなく、それを済ませてから長い芝居が続く場面（路地裏の売り買い）で使う
        /// </summary>
        public bool Held { get; set; }

        /// <summary>
        /// 調べる対象を選んでいない間に出す案内。null なら出さない。<see cref="HudView.Prompt"/> の書式の文字をそのまま渡す。
        /// 調べる操作を止めたまま別の操作を受ける演出（場面5と場面7の煙草）が使う。使い終えたら null に戻す
        /// </summary>
        public string ActionPrompt { get; set; }

        void Awake()
        {
            if (player == null || hud == null)
            {
                Debug.LogError("SceneFlow: player か hud が未接続", this);
                enabled = false;
                return;
            }
            // 切ってある対象も拾う。場面 3 のジャックやモニターのように伏せた状態で始まる対象があるので、
            // ここで漏らすと必須の数え上げが狂って場面が早く終わってしまう
            items = new List<IInteractable>(FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID));
            if (items.Count == 0) Debug.LogWarning("SceneFlow: 調べる対象が 1 つも見つからない", this);
            progress = new SceneProgress(items);
            WarmFoley();
            seatedSpot = player.transform.position;
            if (chair != null) chairSpot = chair.position;
            if (chairBlocker != null) chairBlocker.SetActive(false);
            if (standAfter.Length > 0)
            {
                standUp = new StandUp(seatEyeHeight, PlayerController.StandingEyeHeight, StandSeconds);
                player.CanMove = false;
                player.EyeHeight = seatEyeHeight;
                // 座っている間は体を据えて首だけ振る。振れる角度は場面ごと（場面 1 は 70 度）
                player.HeadYawLimit = seatedHeadLimit > 0f ? seatedHeadLimit : HeadTurn.DefaultLimit;
                if (body != null)
                {
                    seatedPose = body.GetComponent<SeatedPose>();
                    if (seatedPose != null) seatedPose.Seated = true;
                }
                wakeUp = new WakeUp(seatEyeHeight, wakeDrop, wakeStartPitch, wakeSeconds);
                if (!wakeUp.Done)
                {
                    player.EyeHeight = wakeUp.EyeHeight;
                    player.Pitch = wakeUp.Pitch;
                    player.CanLook = false;
                }
            }
            if (daze != null && dazeUntil.Length > 0) daze.Hold(dazeBlur, dazeWobble);
        }

        /// <summary>
        /// 場面の頭は黒から明ける。前の場面から切り替わった直後の目の慣れを兼ねる。
        /// 見出しがあるときは、黒いうちにそれを出してから明ける
        /// </summary>
        IEnumerator Start()
        {
            // 明けを演出が預かっている（場面 1 の呼吸と瞬き）。黒く覆うのも明けるのも演出がする
            if (!resumed && OpeningHeld) yield break;
            // 思い出して来た時は見出しを出さない。当て終えた形を黒から明ける
            if (!resumed && !string.IsNullOrEmpty(openingCard))
            {
                // 幕は見出しの下に敷く層。暗転の層とは別に持つ
                hud.SetFade(0f);
                hud.SetCurtain(true);
                hud.SetCenter(openingCard);
                yield return new WaitForSeconds(cardSeconds);
                hud.SetCenter(null);
                yield return hud.CurtainTo(0f, cardLiftSeconds);
                hud.SetCurtain(false);
                yield break;
            }
            // 明けを挟まない場面。思い出して来た時は当て終えた形を黒から明ける（SceneMemory.Resume の決まり）
            if (!resumed && fadeInSeconds <= 0f)
            {
                hud.SetFade(0f);
                yield break;
            }
            hud.SetFade(1f);
            yield return hud.FadeTo(0f, fadeInSeconds > 0f ? fadeInSeconds : FadeInSeconds);
        }

        /// <summary>次のフレームで調べる操作を 1 回起こす。E キーの代わりに、再生中の動作確認から SendMessage で呼ぶ</summary>
        public void PressInteract() => pendingInteract = true;

        /// <summary>字幕を積む。場面固有の演出から呼ぶ。ログにも残す（名前があれば会話、無ければ独白）</summary>
        public void Say(IReadOnlyList<string> lines)
        {
            subtitles.Enqueue(lines);
            ConsoleLog.Said(lines);
        }

        /// <summary>seconds 秒のあいだ、調べる操作と進行を止める。すでに止まっているときは長い方を採る</summary>
        public void Freeze(float seconds) => frozenUntil = Mathf.Max(frozenUntil, Time.time + seconds);

        void Update()
        {
            // エディタで再生したままスクリプトを組み直すと、Awake を通さずに Update だけが続く。
            // 覚えていたものは消えているので、拾い直せるものはここで拾い直す。
            // これが無いと、例外がフレームごとに流れてログが読めなくなる
            if (items == null)
            {
                items = new List<IInteractable>(FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID));
                progress = new SceneProgress(items);
                Debug.LogWarning("SceneFlow: 再生中に組み直されたので、調べる対象を拾い直した", this);
            }
            // TAB のコンソールを開いている間は、場面の進行を丸ごと止める。
            // 字幕と印は HudView が伏せ、秒はコンソールが止めている
            if (ImplantConsole.IsOpen) return;
            if (Completed) return;
            var frozen = Frozen || hud.Rewriting;
            var interact = (player.InteractPressed || pendingInteract) && !frozen;
            // 止まっている間に届いた PressInteract は捨てずに持ち越す。実キー入力はその場限りなので落ちる
            if (!frozen) pendingInteract = false;
            // 名を入れられずに枠の字が震え終えたら、次のページへ送る
            if (naming && !frozen)
            {
                naming = false;
                if (subtitles.IsTalking) subtitles.Advance();
                interact = false;
                // 連打した手で、次の「私はその名前を知らない」を読まずに送らないようにする
                Freeze(NamedSeconds);
                frozen = true;
            }
            else if (interact && ListFormat.OnlyBlankName(subtitles.Current))
            {
                naming = true;
                interact = false;
                if (hud.List != null) hud.List.Refuse();
                Play(Refusal());
                Freeze(ListView.RefuseSeconds);
                frozen = true;
            }
            if (Strolled(Time.deltaTime) && !frozen) subtitles.Advance();
            IInteractable selected = null;
            // 歩きながら読む間も、次の物は調べられる。調べたら残りの独白は切り上げる（文はコンソールのログに残っている）
            if (Strolling && !frozen)
            {
                selected = Select();
                if (selected == strolled) selected = null;
                if (selected != null && interact) subtitles.Clear();
            }
            if (subtitles.IsTalking && interact)
            {
                subtitles.Advance();
                interact = false;
                // 文を読み終えたところで二択を出す
                if (!subtitles.IsTalking && asking != null && choice == null) OpenChoice();
            }
            if (choice != null)
            {
                // 二択を出している間は、見回す以外は受け付けない
                Ask(interact);
                interact = false;
            }
            if (selected == null && choice == null && !subtitles.IsTalking && !frozen) selected = Select();
            hud.SetPrompt(selected != null ? HudView.Prompt(selected.Label) : ActionPrompt);
            if (selected != null && interact)
            {
                // 目は先に向け始める。同じフレームで演出が見回しを預かるか向きを書き換えたら、そちらが勝つ
                player.Face(selected.Position);
                player.HoldLook(this);
                player.HoldMove(this);
                // 前提が揃っているかは、済んだことにする前に見る
                var ready = InteractionPicker.UnmetPrerequisite(selected, progress.Done) == null;
                var said = progress.Examine(selected);
                subtitles.Enqueue(said);
                ConsoleLog.Examined(selected.Label, said);
                // 調べた物の音（紙をめくる音など）。前提が揃わず文だけ出た時は鳴らさない
                if (ready) Play(Sound(selected));
                if (ready && Examining != null) Examining(selected);
                // 二択を持つ対象は、文を読み終えてから問う
                asking = selected.Asks ? selected : null;
                if (asking != null && !subtitles.IsTalking) OpenChoice();
                strolling = false;
                if (progress.Done.Contains(selected.Id) && Examined != null) Examined(selected);
                attending = selected;
                Attended();
                if (strolling)
                {
                    strolled = selected;
                    strollTo = subtitles.Queued;
                    strollFrom = attendLines = subtitles.PassedAfterLast(ListFormat.IsList);
                }
            }
            Linger();
            // 調べた先の演出が Freeze を呼ぶので、止まっているかは調べた後に見直す
            var frozenNow = Frozen;
            Unattend();
            ReleaseDaze();
            Wake();
            // 独白を読み終えてから腰を上げる。喋りながら立ち上がらせない
            Stand(frozenNow || subtitles.IsTalking || choice != null);
            // 二択は字幕の枠から出して札に浮かべる。そのあいだ字幕は下げる。
            // 送れるのは止まっていない間だけ。そのときだけ「E　送る」を添える
            hud.SetSubtitle(choice != null ? null : subtitles.Current, SubtitleKind.Line, !frozenNow && !(Strolling && selected != null));
            hud.SetChoice(choice);
            LookUnder();
            if (progress.IsComplete && !subtitles.IsTalking && choice == null && !frozenNow && !Held) StartCoroutine(Complete());
            Keep();
        }

        /// <summary>空いた名の欄だけのページが出てから送れるようになるまでの秒。カーソルが2度点滅しても名が入らないのを見せる</summary>
        const float BlankNameSeconds = 1.2f;

        /// <summary>名を入れられずに次のページへ進んだ後、送れるようになるまでの秒</summary>
        const float NamedSeconds = 0.8f;

        /// <summary>名を入れようとして、枠の字が震えている間</summary>
        bool naming;
        AudioClip refusal;

        /// <summary>名を入れられない時の、端末の短く低い二度の音。音源の素材を持たず、ここで作る</summary>
        AudioClip Refusal()
        {
            if (refusal != null || foley == null) return refusal;
            const int rate = 22050;
            var data = new float[(int)(rate * 0.24f)];
            for (var i = 0; i < data.Length; i++)
            {
                var t = (float)i / rate;
                // 0.09 秒の音を 0.13 秒おいて二度
                var at = t < 0.13f ? t : t - 0.13f;
                if (at >= 0.09f) continue;
                var gain = Mathf.Min(1f, Mathf.Min(at, 0.09f - at) / 0.006f);
                data[i] = (Mathf.Sin(at * 165f * 2f * Mathf.PI) >= 0f ? 0.09f : -0.09f) * gain;
            }
            refusal = AudioClip.Create("NameRefused", data.Length, 1, rate, false);
            refusal.SetData(data, 0);
            return refusal;
        }

        // ---- 歩きながら読む独白 --------------------------------------------------

        /// <summary>歩きながら読む独白の、1 ページに置く秒の下敷きと、1 字ごとに足す秒</summary>
        const float StrollBase = 1.6f, StrollPerLetter = 0.13f;

        bool strolling;
        /// <summary>歩きながら読む行の範囲。<see cref="SubtitleQueue.Passed"/> がこの間にある間</summary>
        int strollFrom, strollTo;
        /// <summary>独白を歩きながら読んでいる、その独白の物。読む間は選び直さない</summary>
        IInteractable strolled;
        int strollLine = -1;
        float strollTime;

        /// <summary>
        /// いま調べた物の独白を、歩きながら読む形にする。<see cref="Examined"/> の中で呼ぶ。
        /// 画面の真ん中の枠（看板の文面）を読む間は今までどおり止まり、その後の独白の間は見回しと歩きを返す。
        /// 独白は読む秒が過ぎると次へ進む。E を押せば早く送れる
        /// </summary>
        public void Stroll() => strolling = true;

        /// <summary>独白を歩きながら読んでいる間か</summary>
        bool Strolling { get { return subtitles.IsTalking && subtitles.Passed >= strollFrom && subtitles.Passed < strollTo; } }

        /// <summary>いま目の先にある、調べられる物。無ければ null</summary>
        IInteractable Select()
        {
            var eye = player.Eye;
            return InteractionPicker.Select(eye.position, eye.forward, items, progress.Done, maxAngle);
        }

        /// <summary>歩きながら読んでいる行の、読む秒が過ぎたか</summary>
        bool Strolled(float dt)
        {
            var at = subtitles.Passed;
            if (!Strolling)
            {
                strollLine = -1;
                return false;
            }
            if (at != strollLine)
            {
                strollLine = at;
                strollTime = 0f;
            }
            strollTime += dt;
            return strollTime >= StrollSeconds(subtitles.Current);
        }

        /// <summary>歩きながら読む 1 ページに置く秒。ルビの字は数えない</summary>
        public static float StrollSeconds(string line)
        {
            var letters = 0;
            var ruby = false;
            foreach (var c in line ?? string.Empty)
            {
                if (c == '<') ruby = true;
                else if (c == '>') ruby = false;
                else if (!ruby) letters++;
            }
            return StrollBase + StrollPerLetter * letters;
        }

        /// <summary>前のフレームに出ていた行</summary>
        string lingered;

        /// <summary>空いた名の欄だけのページが出た所で一度だけ止める</summary>
        void Linger()
        {
            var line = subtitles.Current;
            if (line == lingered) return;
            lingered = line;
            if (ListFormat.OnlyBlankName(line)) Freeze(BlankNameSeconds);
        }

        // ---- 記憶する・思い出す（設計書 5 節） ------------------------------------
        //
        // 記憶するは、押した時の場面の中の状態を残す。台詞・二択・止まり・演出の途中で押した時は、その直前の自由に動ける所を残す。
        // 自由に動けるフレームごとに写しを持っておき（Keep）、押した時に自由に動けなければそれを渡す（Kept）

        /// <summary>
        /// いまが自由に動ける所か。字幕・二択・止まりのどれも無く、場面を閉じ始めてもおらず、調べている物も無く、
        /// 目覚めと立ち上がりの途中でもなく、どの演出も途中でない（<see cref="ISceneMemory.Settled"/>）。
        /// <see cref="Held"/> はここでは見ない。押さえている演出（路地裏の売り買い・車内の帯）が、自分の区切りを Settled で言う
        /// </summary>
        public bool Calm
        {
            get
            {
                if (Completed || subtitles.IsTalking || choice != null || asking != null || Frozen) return false;
                if (attending != null) return false;
                if (wakeUp != null && !wakeUp.Done) return false;
                if (standUp != null && standUp.Rising) return false;
                return SceneMemory.Settled(Memories);
            }
        }

        List<ISceneMemory> Memories
        {
            get
            {
                if (memories == null) memories = SceneMemory.Find();
                return memories;
            }
        }

        /// <summary>
        /// フレームの終わりに、自由に動ける所なら写しを持つ。来たばかりのフレームと、調べ済みが増えたフレームは丸ごと取り直し、
        /// それ以外は立ち位置と向きだけ書き直す（毎フレーム演出ごとの状態を JSON にしない）
        /// </summary>
        void Keep()
        {
            if (!Calm)
            {
                keptLast = false;
                return;
            }
            if (!keptLast || kept == null || keptDone != progress.Done.Count) kept = Capture();
            else SceneMemory.Hold(player, kept);
            keptLast = true;
        }

        /// <summary>
        /// いまを区切りとして写しを取る。自由に動けるフレームの無い演出（路地裏の売り買いの、買い手と買い手の間）が、
        /// ここからなら続けられるという所で呼ぶ
        /// </summary>
        public void Checkpoint()
        {
            kept = Capture();
            keptLast = false;
        }

        /// <summary>いまの状態を丸ごと取り出す。動作確認からも呼ぶ</summary>
        public SceneMemo Capture()
        {
            Ensure();
            var memo = new SceneMemo();
            SceneMemory.Hold(player, memo);
            var ids = new List<string>(progress.Done);
            ids.Sort(string.CompareOrdinal);
            memo.done = ids.ToArray();
            memo.parts = SceneMemory.Capture(Memories);
            keptDone = progress.Done.Count;
            return memo;
        }

        /// <summary>
        /// 記憶するが書く状態。いま自由に動けるならその場で取り、そうでなければ直前の自由に動ける所の写し。
        /// 場面に入ってからまだ一度も自由に動ける所へ来ていなければ null（場面の頭を書く）
        /// </summary>
        public SceneMemo Kept()
        {
            if (player != null && Calm) kept = Capture();
            return kept;
        }

        /// <summary>
        /// 思い出した時に、残した状態を当てる。シーンを読んだ直後、最初のフレームを出す前に呼ぶ（<see cref="SceneMemory.Resume"/>）。
        /// 調べ済みの物を戻し、目覚めと入った時の眩暈は出さずに済ませ、立ち上がった後なら立った形にし、
        /// 演出ごとの状態を当ててから、残した立ち位置へ置く。音も字幕も出さない。黒から明けるのは Start
        /// </summary>
        public void Restore(SceneMemo memo)
        {
            if (memo == null || player == null) return;
            Ensure();
            resumed = true;
            if (memo.done != null)
                foreach (var id in memo.done)
                    if (!string.IsNullOrEmpty(id)) progress.Done.Add(id);
            // 目覚めは出さない
            wakeUp = null;
            player.CanLook = true;
            // 立ち上がった後なら、立った形。椅子は押し下げ、椅子のコライダーを入れる
            if (standAfter.Length > 0 && progress.Done.Contains(standAfter))
            {
                if (standUp != null) standUp.Finish();
                if (seatedPose != null) seatedPose.Seated = false;
                if (chair != null) chair.position = chairSpot - chair.forward * chairPushBack;
                if (chairBlocker != null) chairBlocker.SetActive(true);
            }
            // 入った時の眩暈は出さない。調べるまで保つ眩暈（場面 1 のジャック）は、まだ調べていなければ保ったまま
            if (daze != null && (dazeUntil.Length == 0 || progress.Done.Contains(dazeUntil)))
            {
                dazeReleased = true;
                daze.Clear();
            }
            SceneMemory.Restore(Memories, memo);
            SceneMemory.Place(player, memo);
            kept = memo;
            keptLast = false;
            keptDone = progress.Done.Count;
        }

        /// <summary>
        /// 調べる対象と、演出の状態を取り出す・当てる口を、シーンを探さずに渡す。テストから呼ぶ
        /// </summary>
        public void Use(IEnumerable<IInteractable> things, IEnumerable<ISceneMemory> parts)
        {
            items = new List<IInteractable>(things);
            progress = new SceneProgress(items);
            memories = new List<ISceneMemory>(parts);
            memories.Sort((a, b) => string.CompareOrdinal(a.MemoryKey, b.MemoryKey));
            if (player != null) seatedSpot = player.transform.position;
            if (chair != null) chairSpot = chair.position;
        }

        /// <summary>調べる対象を拾ってあるか。エディタで当てて撮る時は Awake が鳴らないので、ここで拾う</summary>
        void Ensure()
        {
            if (items != null) return;
            items = new List<IInteractable>(FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID));
            progress = new SceneProgress(items);
            if (player != null) seatedSpot = player.transform.position;
            if (chair != null) chairSpot = chair.position;
        }

        /// <summary>
        /// 二択を出しているあいだ。左右（行を選ぶ問いでは上下）で選び、調べる操作（E）で決める。
        /// マウスでは、札に入ると選び、札の上で押して離すと決める（<see cref="ChoicePointer"/>）。
        /// 止まっている間はマウスでも決めない。
        /// 「はい」なら済んだことにして続きの文を出し、「いいえ」なら何もせず閉じる
        /// </summary>
        void Ask(bool interact)
        {
            choice.Tilt(Tilt(choice));
            if (pointer.Drive(choice, hud.ChoiceAt(player.Pointer), player.PointerPressed, player.PointerReleased, !Frozen)) interact = true;
            if (!interact) return;
            var accepted = choice.Accepted;
            var item = asking;
            Picked = choice.Index;
            ConsoleLog.Picked(choice.Question, choice.Label);
            CloseChoice();
            if (!accepted) return;
            var said = progress.Confirm(item);
            subtitles.Enqueue(said);
            ConsoleLog.Examined(item.Label, said);
            if (Examined != null) Examined(item);
            // 「はい」の後の文と、それで演出が掛けた止まりも、調べている間に入れる
            if (attending == item) Attended();
        }

        /// <summary>
        /// 調べている物の文と止まりを、いま積まれている所まで伸ばす。調べたその時（と「はい」を選んだその時）に、
        /// 演出が足した文と掛けた止まりまで含める。そのあと演出が別に積む文（路地裏の買い手の台詞など）は含めない
        /// </summary>
        void Attended()
        {
            attendLines = subtitles.Queued;
            attendUntil = Mathf.Max(attendUntil, frozenUntil);
        }

        /// <summary>
        /// 枠の上に見せると頼まれた看板（<see cref="ShowAbove"/>）へ、目を向け直す。看板のページの枠を並べた後（<see cref="HudView.ListTop"/> が決まった後）に呼ぶ。
        /// 調べたフレームの内なので、目は調べる所へ向けかけた所から、そのまま看板が枠の上に見える向きへ回る。
        /// 看板のページが出ていなければ何もしない
        /// </summary>
        void LookUnder()
        {
            if (above == null) return;
            var board = above.Value;
            above = null;
            if (player == null || player.Eye == null || !ListFormat.IsSign(subtitles.Current)) return;
            var top = hud.ListTop;
            if (top <= 0f) return;
            var lens = player.Eye.GetComponent<Camera>();
            if (lens == null) return;
            player.Face(Gaze.Between(player.Eye.position, board, top + SignClear, 1f - SignClear, lens.fieldOfView));
        }

        /// <summary>調べている物の文を読み終え、二択も閉じ、止まりも過ぎたら、見回しを返す</summary>
        void Unattend()
        {
            if (attending == null) return;
            if (StillAttending(subtitles.Passed, attendLines, choice != null, Time.time, attendUntil)) return;
            Forget();
        }

        /// <summary>
        /// 調べている間か。その物の文（積み終えた所 lines まで）を送り終えていない、二択を出している、
        /// その物が起こした止まり（until まで）が続いている、のどれかなら true。見回しを封じる間
        /// </summary>
        public static bool StillAttending(int passed, int lines, bool choosing, float now, float until)
        {
            return passed < lines || choosing || now < until;
        }

        /// <summary>
        /// 調べている物を手放し、見回しと歩きを返す。歩きは封じを解くだけで、座っている間や演出が止めている間
        /// （<see cref="PlayerController.CanMove"/> が false）はそのまま
        /// </summary>
        void Forget()
        {
            attending = null;
            attendUntil = 0f;
            if (player == null) return;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        void OnDisable()
        {
            Forget();
        }

        /// <summary>問いの並びに合う向きの倒れ具合。横の並びは左右、行を選ぶ問いは上下</summary>
        int Tilt(Choice c)
        {
            return c.Stacked ? player.ChoiceRowStep : player.ChoiceStep;
        }

        /// <summary>
        /// 二択を開く。左右の入力が歩きに化けないよう、そのあいだは足を止める。
        /// カーソルを出してロックを外し、見回しを止める（<see cref="PlayerController.Pointing"/>）
        /// </summary>
        void OpenChoice()
        {
            choice = offered != null && asking.Id == offerId
                ? Choice.Rows(asking.Question, offered, offeredNotes, offeredHeading) : new Choice(asking.Question);
            choice.Hold(Tilt(choice));
            pointer.Reset();
            player.CanMove = false;
            player.Pointing = true;
        }

        /// <summary>二択を閉じる。カーソルはロックして隠す</summary>
        void CloseChoice()
        {
            choice = null;
            asking = null;
            pointer.Reset();
            player.Pointing = false;
            player.CanMove = standUp == null || standUp.Standing;
        }

        /// <summary>dazeUntil の対象を調べたら、保っていた眩暈を消し始める</summary>
        void ReleaseDaze()
        {
            if (daze == null || dazeReleased) return;
            if (dazeUntil.Length > 0 && !progress.Done.Contains(dazeUntil)) return;
            dazeReleased = true;
            daze.Decay(dazeBlur, dazeWobble, dazeSeconds);
        }

        /// <summary>始まりの起き上がり。終わるまで見回しを預かる。明けを演出が預かっている間は、天井を見た形のまま待つ</summary>
        void Wake()
        {
            if (wakeUp == null || wakeUp.Done) return;
            if (OpeningHeld) return;
            wakeUp.Tick(Time.deltaTime);
            player.EyeHeight = wakeUp.EyeHeight;
            player.Pitch = wakeUp.Pitch;
            if (!wakeUp.Done) return;
            player.CanLook = true;
        }

        /// <summary>standAfter の対象を調べたら、止まってもおらず字幕も出ていない間に目線を上げて移動を許す</summary>
        void Stand(bool frozen)
        {
            if (standUp == null || standUp.Standing) return;
            if (wakeUp != null && !wakeUp.Done) return;   // 起き上がりが先
            var rising = standUp.Rising;
            standUp.Tick(Time.deltaTime, progress.Done.Contains(standAfter), frozen);
            // 腰を上げ始めたところで椅子の音。思い出して立った形に置いた時（Finish）は鳴らさない
            if (!rising && (standUp.Rising || standUp.Standing)) PlayRise();
            player.EyeHeight = standUp.EyeHeight;
            player.CanMove = standUp.Standing;
            StepOffTheChair();
            if (!standUp.Standing) return;
            // 立ち上がりきってから、立位の姿勢に戻して首の制限を解く
            if (seatedPose != null) seatedPose.Seated = false;
            if (player.HeadYawLimit > 0f) player.ReleaseHead();
            // 椅子から離れきってから当たりを入れる。座ったまま入れると押し出される
            if (chairBlocker != null) chairBlocker.SetActive(true);
        }

        // ---- 物音 --------------------------------------------------------------

        /// <summary>椅子から立ち上がる音を鳴らす。立ち上がり始めた時（standAfter）</summary>
        public void PlayRise()
        {
            Play(rise);
        }

        /// <summary>調べた時に鳴らす音。<see cref="Interactable"/> のほか（動作確認の偽物など）は持たない</summary>
        static AudioClip Sound(IInteractable item)
        {
            var real = item as Interactable;
            return real != null ? real.Sound : null;
        }

        void Play(AudioClip clip)
        {
            if (foley == null || clip == null) return;
            foley.PlayOneShot(clip);
        }

        /// <summary>
        /// Web: 物音はどれも先読みしない設定。場面の頭で展開を始めておく。
        /// 鳴らす時に読み込むと、鳴り出しが展開の後へ延びる（<see cref="SoundLoad"/>）
        /// </summary>
        void WarmFoley()
        {
            SoundLoad.Warm(rise);
            foreach (var item in items) SoundLoad.Warm(Sound(item));
        }

        /// <summary>
        /// 立ち上がる間に、腰を下ろしていた場所から足を下ろす場所へ滑らせる。
        /// 椅子の中に立ち尽くすと、下を向いたとき体が椅子を突き抜けて見える
        /// </summary>
        void StepOffTheChair()
        {
            if (standSpot == null || standUp == null) return;
            var k = StandUp.Progress(standUp.EyeHeight, seatEyeHeight, PlayerController.StandingEyeHeight);
            var at = Vector3.Lerp(seatedSpot, standSpot.position, k);
            player.transform.position = new Vector3(at.x, player.transform.position.y, at.z);
            // 椅子は後ろへ下がる。押しのけないと机とのあいだに立てない
            if (chair == null) return;
            chair.position = chairSpot - chair.forward * (chairPushBack * k);
        }

        IEnumerator Complete()
        {
            Completed = true;
            Forget();
            player.CanMove = false;
            hud.SetPrompt(null);
            hud.SetSubtitle(null);
            // 出がけの音。扉を閉めてから暗転へ移る
            if (exitSound != null)
            {
                exitSound.Play();
                if (exitSoundSeconds > 0f) yield return new WaitForSeconds(exitSoundSeconds);
            }
            // 場面のつなぎは暗転を挟まない。止まるときだけ黒く落とす
            if (!SceneExit.Continues(nextScene))
            {
                yield return hud.FadeTo(1f, FadeSeconds);
                hud.SetCenter(ToBeContinued);
                yield break;
            }
            // 見出しを挟んで渡すときだけ、先に黒く落とす。
            // 薄れさせると扉の閉まる音と合わないので、そこは切り替える
            if (cutToBlack)
            {
                hud.SetFade(1f);
                if (blackHoldSeconds > 0f) yield return new WaitForSeconds(blackHoldSeconds);
            }
            else yield return null;
            SceneManager.LoadScene(SceneExit.Target(nextScene));
        }
    }
}
