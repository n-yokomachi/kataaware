using System.Collections;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 3 の段の進行。<see cref="SceneFlow.Examined"/> を受けて、演出と対象の開閉を並べるだけ。
    /// 状態は「いまどの段まで来たか」しか持たない。
    ///
    /// **場面の頭は、路地裏の暗転から玄関のドアを閉める音で明ける。** 黒から明け始めるのと同じフレームに
    /// <c>DoorShut.wav</c> を鳴らし、閉まった音のすぐ後に戸口の内側に立っている（<see cref="Start"/>）。
    /// 明け方・立ち位置・見出しの有無は SceneFlow と組み立て（BuildConnect）のまま
    ///
    /// **玄関先のコートハンガーを調べたら、ジャケットを脱いで掛ける。** 着る音（<c>JacketOn.wav</c>）を鳴らし、音の終わりの少し前に
    /// 体のジャケットを消してハンガーに掛けたジャケットを出す（脱ぐ動きは作らない）。間合いは <see cref="JacketBeats"/>。
    /// 場面 3 は路地裏から着たまま帰ってくるので、頭では着せておく。椅子はハンガーの後（<see cref="ConnectIds.After"/>）
    ///
    /// **jack と monitor は after ではなく有効・無効で開く。** after は「その id が済んだか」
    /// しか見ないので、座る演出と挿す演出は調べた後に数秒かかる。after だけだと
    /// その途中で次の対象が拾えてしまう。演出の終わりで開けば、開く時刻が演出の終わりと一致する。
    /// SceneFlow.Awake は切ってある対象も数えるので、伏せて始めても必須の数え上げは狂わない
    ///
    /// **「潜る」では、モニターのリストの行から最初に潜る相手を選ぶ。** はい / いいえ の代わりに、リストの 6 行を縦に並べた問いを出す
    /// （<see cref="SceneFlow.Offer"/>）。選んだ行の人の記憶から場面 4 が始まる（<see cref="DiveHandoff.First"/>）。
    /// 初めに選ばれているのは一番上の行。行は文面のリストのページから引く（<see cref="Targets"/>）。
    /// 行の後ろには、その人の記憶に居る人の数を小さく出す（<see cref="TargetNotes"/>）。
    /// 問いと行のあいだには、場面 4 の右上の利用者の行と同じ字を見出しに出す（<see cref="TargetHeading"/>）
    ///
    /// **リストを送る間は間をおく行でモニターの文字の流れが止まる。** 原作の「個人情報リストのスクロールが止まっているのに気づいて」に当たる。
    /// 次の行へ送ると流れが戻る（<see cref="TerminalScreen.Pace"/>）
    ///
    /// **思い出した時**（<see cref="ISceneMemory"/>）は、ドアを閉める音を鳴らさず、調べ済みの印から段を戻す。
    /// コートハンガーの後ならジャケットを掛けた形、椅子の後なら座った形（ジャックを開く）、ジャックの後なら画面を灯しきった形
    /// （モニターを開く。挿さった形は <see cref="JackPlug"/> が戻す）、リストの後なら画面を流す
    /// </summary>
    [DefaultExecutionOrder(-5)]
    public sealed class ConnectDirector : MonoBehaviour, ISceneMemory
    {
        /// <summary>停止に足す余裕。停止が先に切れて、演出の途中で調べられるのを防ぐ</summary>
        public const float FreezeMargin = 0.25f;

        [SerializeField] SceneFlow flow;
        [Tooltip("座位の姿勢。立って始まるので、頭で解いて座ったところで掛ける")]
        [SerializeField] SeatedPose pose;
        [Tooltip("モニターの画面。挿さった瞬間に灯し、リストを送る間だけ流す")]
        [SerializeField] TerminalScreen screen;
        [Tooltip("ジャックを挿すしぐさ。挿さったか・終わったかをここから読む")]
        [SerializeField] JackPlug plug;
        [Tooltip("歩き回る間だけ効かせる椅子の当たり。座ったら切る")]
        [SerializeField] GameObject chairBlocker;
        [Tooltip("座り終えたら開く対象")]
        [SerializeField] GameObject jackItem;
        [Tooltip("挿し終えたら開く対象")]
        [SerializeField] GameObject monitorItem;
        [Tooltip("間をおく行を引く文面。list の行を数える")]
        [SerializeField] RoomScript script;

        [Header("ジャケットをコートハンガーに掛ける")]
        [Tooltip("体に付けたジャケット。頭では着ていて、コートハンガーで脱ぐ")]
        [SerializeField] Garment garment;
        [Tooltip("コートハンガーに掛けたジャケット。掛けたところで出す")]
        [SerializeField] GameObject hung;
        [Tooltip("脱ぐ音を鳴らす口元の音源")]
        [SerializeField] AudioSource voice;
        [Tooltip("脱ぐ音（着る音と同じもの）")]
        [SerializeField] AudioClip jacketOff;
        [Tooltip("音の終わりから、脱がせるまでさかのぼる秒")]
        [SerializeField] float swapBeforeEnd = 0.6f;

        [Header("潜る音")]
        [Tooltip("「潜る」の「はい」で鳴らす、ジャックを挿す音（JackPlug.wav）。場面 5 から場面 6 へ潜る時と同じ音（DiveSound）")]
        [SerializeField] AudioClip divePlug;
        [Tooltip("挿す音に重ねる、データが飛ぶ音（SignalGlitch.wav）。頭だけ鳴らす")]
        [SerializeField] AudioClip diveGlitch;

        [Header("座る")]
        [Tooltip("腰を下ろす場所。足元の位置")]
        [SerializeField] Vector3 seatSpot = new Vector3(1.5f, 0.05f, 1.2f);
        [Tooltip("座ったときの目線の高さ")]
        [SerializeField] float seatEyeHeight = 1.1f;
        [Tooltip("座り終えたときの体の向き。度。モニターの方")]
        [SerializeField] float seatYaw;
        [Tooltip("腰を下ろすのにかける秒数")]
        [SerializeField] float sitSeconds = 1.4f;

        [Header("帰ってくる")]
        [Tooltip("黒から明け始めるときに 1 度鳴らす、玄関のドアを閉める音。路地裏の暗転から、閉めた音のすぐ後に戸口の内側で明ける")]
        [SerializeField] AudioSource doorShut;
        [Tooltip("ドアを閉める音をどこから鳴らすか。音の頭からの秒。DoorShut.wav は閉まる音が 1.43 秒目にあり、頭から鳴らすと明けきった後で閉まる。0 なら頭から")]
        [SerializeField] float doorShutFrom = 1.3f;

        [Header("リストを送る間")]
        [Tooltip("list の何行目で間をおくか。0 から数える。負なら間をおかない")]
        [SerializeField] int pauseAfterLine = 6;
        [Tooltip("その間の長さ。秒")]
        [SerializeField] float pauseSeconds = 2f;
        [Tooltip("間をおく行が出てからモニターの文字の流れが止まるまでの秒。間（pauseSeconds）より短くする")]
        [SerializeField] float stallSeconds = 1.6f;
        [Tooltip("次の行へ送ってから流れが元の速さへ戻るまでの秒")]
        [SerializeField] float resumeSeconds = 0.5f;

        /// <summary>間をおく行。文面から引いておく</summary>
        string pauseLine;
        bool sitting;
        bool seated;
        bool hanging;
        bool booted;
        bool opened;
        bool scrolling;
        bool paused;
        bool stalled;

        /// <summary>もう座ったか。動作確認から読む</summary>
        public bool Seated { get { return seated; } }

        void OnEnable()
        {
            if (flow == null)
            {
                Debug.LogError("ConnectDirector: flow が未接続", this);
                enabled = false;
                return;
            }
            // 場面 3 は戸口から歩いて始まる。SeatedPose.Seated は直列化されないので、
            // ここで解かないと歩いている間じゅう体だけ座った形で運ばれる
            if (pose != null) pose.Seated = false;
            // 路地裏から着たまま帰ってくる。コートハンガーにはまだ掛かっていない
            if (garment != null) garment.Worn = true;
            if (hung != null) hung.SetActive(false);
            if (chairBlocker != null) chairBlocker.SetActive(true);
            Shut(jackItem);
            Shut(monitorItem);
            pauseLine = PauseLine();
            flow.Offer(ConnectIds.Dive, Targets(script), TargetNotes(), TargetHeading());
            // Web: 潜る音は読み替えの直前に鳴らすので、頭で展開を始めておく
            SoundLoad.Warm(divePlug, diveGlitch);
            flow.Examined += OnExamined;
        }

        /// <summary>
        /// 場面の頭。SceneFlow.Start が黒から明け始めるのと同じフレームに、玄関のドアを閉める音を鳴らす。
        /// こちらの実行順が前（-5）なので、明けの 1 フレーム目に間に合う。明け方そのもの（黒から 1.2 秒）は SceneFlow のまま。
        /// 音の頭の、閉まる前の間（取っ手と軋み）は <see cref="doorShutFrom"/> で飛ばす
        /// </summary>
        void Start()
        {
            if (doorShut == null || resumed) return;
            var clip = doorShut.clip;
            // DoorShut.wav は先読みしない設定（場面 1 では出がけにしか鳴らない）。途中から鳴らすので、鳴らす前に読み終えておく
            if (clip != null && clip.loadState != AudioDataLoadState.Loaded) clip.LoadAudioData();
            // Web では展開が非同期で、済む前に鳴らすと鳴り出しが展開の後へ延び、途中から鳴らす位置（time）も効かずに頭から鳴る。
            // 展開を待ってから鳴らす。エディタとスタンドアロンでは読み込みがその場で済むので、このフレームで鳴らす（SoundLoad）
            if (SoundLoad.Ready(clip)) ShutDoor(clip);
            else StartCoroutine(ShutDoorWhenLoaded(clip));
        }

        void ShutDoor(AudioClip clip)
        {
            doorShut.Play();
            if (clip != null && doorShutFrom > 0f) doorShut.time = Mathf.Min(doorShutFrom, Mathf.Max(0f, clip.length - 0.05f));
        }

        IEnumerator ShutDoorWhenLoaded(AudioClip clip)
        {
            yield return SoundLoad.Wait(clip);
            ShutDoor(clip);
        }

        void OnDisable()
        {
            if (flow != null)
            {
                flow.Examined -= OnExamined;
                // 止められた場合は finally が走らないので、ここでも見回しを戻す
                if (flow.Player != null) flow.Player.CanLook = true;
                // 掛けている途中で止められたら、足も戻す
                if (hanging && flow.Player != null) flow.Player.CanMove = true;
            }
            StopAllCoroutines();
            sitting = false;
            hanging = false;
        }

        void Update()
        {
            if (plug != null)
            {
                // 画面は挿さった瞬間に灯す。二度瞬いてから明るさが上がるので、
                // しぐさの終わりを待つと挿してから間が空く
                if (!booted && plug.Plugged)
                {
                    booted = true;
                    if (screen != null) screen.Boot();
                }
                // 開くのはしぐさが終わってから
                if (!opened && plug.Done)
                {
                    opened = true;
                    Open(monitorItem);
                }
            }
            if (!scrolling || pauseLine == null) return;
            var onPauseLine = flow.CurrentLine == pauseLine;
            if (paused)
            {
                // 止めた流れは次の行へ送った所で戻す
                if (stalled && !onPauseLine)
                {
                    stalled = false;
                    if (screen != null) screen.Pace(1f, resumeSeconds);
                }
                return;
            }
            if (!onPauseLine) return;
            // **一度だけ。** 毎フレーム掛け直すと、この行から先へ送れなくなる
            paused = true;
            flow.Freeze(pauseSeconds);
            // 原作はこの行の後に「個人情報リストのスクロールが止まっているのに気づいて私は思わず首を振った」と続く。
            // 主人公は思考でリストを送っているので考え事に沈むと止まる。間の中で流れを止めて次の行へ送った所で戻す
            stalled = true;
            if (screen != null) screen.Pace(0f, stallSeconds);
        }

        /// <summary>
        /// 座ったら以後は歩かない。SceneFlow.CloseChoice は二択を閉じるたびに
        /// player.CanMove を立てる（standAfter が空だと立ち上がりの判定そのものが無く、
        /// 必ず歩ける側へ倒れる）。「潜る」で「いいえ」を選ぶと、そこで
        /// 座ったまま歩き出せてしまうので伏せ直す。
        /// PlayerController は実行順が前なので、次のフレームに間に合う LateUpdate で書く
        /// </summary>
        void LateUpdate()
        {
            if (!seated || flow == null || flow.Player == null) return;
            flow.Player.CanMove = false;
        }

        void OnExamined(IInteractable item)
        {
            if (item == null) return;
            // note と monitor はここでは何もしない。次の段は after が開く
            if (item.Id == ConnectIds.Coat)
            {
                if (!hanging) StartCoroutine(Hanging());
                return;
            }
            if (item.Id == ConnectIds.Chair)
            {
                if (!sitting && !seated) StartCoroutine(Sitting());
                return;
            }
            if (item.Id == ConnectIds.List)
            {
                scrolling = true;
                if (screen != null) screen.Scroll(true);
                return;
            }
            if (item.Id != ConnectIds.Dive) return;
            // 相手を選んだところで来る。選んだ行の人から場面 4 を始める
            DiveHandoff.First = First(flow.Picked);
            // ここで送りを止めると、暗転していく画面が流れたままにならない
            scrolling = false;
            if (screen != null) screen.Scroll(false);
            // 潜る音。次の場面を読んでも鳴り残る
            DiveSound.Play(divePlug, diveGlitch);
        }

        /// <summary>
        /// コートハンガーにジャケットを掛ける。脱ぐ音を鳴らし、音の終わりの少し前に体のジャケットを消して、ハンガーのジャケットを出す。
        /// 鳴り終わるまで、ほかを調べさせず、足も止める（掛けながら歩き去らない）。見回しは止めない
        /// </summary>
        IEnumerator Hanging()
        {
            var player = flow.Player;
            hanging = true;
            if (player != null) player.CanMove = false;
            try
            {
                // Web では、鳴らす時に読み込み始めると鳴り出しが展開の後へ延び、脱ぐ音と手元の替わりがずれる。
                // 展開を待ってから鳴らす。待つ間も止めておく。エディタとスタンドアロンでは待たない（SoundLoad）
                if (!SoundLoad.Ready(jacketOff)) yield return SoundLoad.Wait(jacketOff, () => flow.Freeze(FreezeMargin));
                var beats = new JacketBeats(jacketOff != null ? jacketOff.length : 0f, swapBeforeEnd);
                if (voice != null && jacketOff != null) voice.PlayOneShot(jacketOff);
                var off = false;
                for (var t = 0f; t < beats.Sound; t += Time.deltaTime)
                {
                    flow.Freeze(FreezeMargin);
                    if (!off && beats.Swapped(t))
                    {
                        off = true;
                        TakeOff();
                    }
                    yield return null;
                }
                if (!off) TakeOff();
            }
            finally
            {
                hanging = false;
                if (player != null) player.CanMove = true;
            }
        }

        /// <summary>
        /// 椅子に腰を下ろす。停止は毎フレーム掛け直す。ひとつの長い停止にすると
        /// 先に切れて、下ろしている途中で次を調べられる
        /// </summary>
        IEnumerator Sitting()
        {
            var player = flow.Player;
            if (player == null) yield break;
            sitting = true;
            player.CanMove = false;
            // 下ろし終わるまでは見回しも受け付けない。視線はこちらで運ぶ
            player.CanLook = false;
            try
            {
                var from = player.transform.position;
                var fromEye = player.EyeHeight;
                var fromYaw = player.Yaw;
                var fromPitch = player.Pitch;
                for (var t = 0f; t < sitSeconds; t += Time.deltaTime)
                {
                    flow.Freeze(FreezeMargin);
                    var k = Mathf.SmoothStep(0f, 1f, t / sitSeconds);
                    player.transform.position = Vector3.Lerp(from, seatSpot, k);
                    player.EyeHeight = Mathf.Lerp(fromEye, seatEyeHeight, k);
                    player.Yaw = Mathf.LerpAngle(fromYaw, seatYaw, k);
                    player.Pitch = Mathf.Lerp(fromPitch, 0f, k);
                    yield return null;
                }
                player.transform.position = seatSpot;
                player.EyeHeight = seatEyeHeight;
                player.Yaw = seatYaw;
                player.Pitch = 0f;
                // 腰を下ろしきってから切る。立っているうちに切ると椅子をすり抜ける
                if (chairBlocker != null) chairBlocker.SetActive(false);
                if (pose != null) pose.Seated = true;
                // 座ったら体は据えて首だけ振る
                player.HeadYawLimit = HeadTurn.DefaultLimit;
                seated = true;
            }
            finally
            {
                sitting = false;
                if (player != null) player.CanLook = true;
            }
            Open(jackItem);
        }

        // ---- 記憶する・思い出す ------------------------------------------------

        bool resumed;

        public string MemoryKey { get { return "connect.steps"; } }

        /// <summary>掛けている間と、腰を下ろしている間は残さない</summary>
        public bool Settled { get { return !hanging && !sitting; } }

        /// <summary>どの段まで来たかは調べ済みの印から決まるので、自分では残さない</summary>
        public string Capture() { return null; }

        /// <summary>ドアを閉める音を鳴らさない。調べ済みの印から、音も動きも無しに段を戻す</summary>
        public void Restore(string data)
        {
            resumed = true;
            if (flow == null || flow.Progress == null) return;
            var done = flow.Progress.Done;
            if (done.Contains(ConnectIds.Coat)) TakeOff();
            if (done.Contains(ConnectIds.Chair)) SitNow();
            if (done.Contains(ConnectIds.Jack))
            {
                booted = true;
                opened = true;
                if (screen != null) screen.LightNow();
                Open(monitorItem);
            }
            if (done.Contains(ConnectIds.List))
            {
                scrolling = true;
                paused = true;
                if (screen != null) screen.Scroll(true);
            }
        }

        /// <summary>座り終えた形へ一度に置く（<see cref="Sitting"/> の終わりと同じ）。立ち位置と向きは、あとで残した形に置き直される</summary>
        void SitNow()
        {
            var player = flow.Player;
            if (player != null)
            {
                player.CanMove = false;
                player.transform.position = seatSpot;
                player.EyeHeight = seatEyeHeight;
                player.HeadYawLimit = HeadTurn.DefaultLimit;
            }
            if (chairBlocker != null) chairBlocker.SetActive(false);
            if (pose != null) pose.Seated = true;
            seated = true;
            Open(jackItem);
        }

        /// <summary>体のジャケットを消し、コートハンガーに掛けたジャケットを出す</summary>
        void TakeOff()
        {
            if (garment != null) garment.Worn = false;
            if (hung != null) hung.SetActive(true);
        }

        /// <summary>
        /// 間をおく行。文をここへ書き写すと、文面を直したときにここだけ取り残される。
        /// 何行目かだけを持って、文面から引く
        /// </summary>
        string PauseLine()
        {
            if (script == null || pauseAfterLine < 0) return null;
            var lines = script.Find(ConnectIds.List).Lines;
            if (pauseAfterLine < lines.Count) return lines[pauseAfterLine];
            Debug.LogWarning("ConnectDirector: list に " + pauseAfterLine + " 行目が無い", this);
            return null;
        }

        /// <summary>
        /// 潜る相手の行。モニターの文の最後のリストのページから引く。
        /// 文をここへ書き写さないので、行を修正してもここだけ取り残されない。
        /// リストのページが無いか、行の数が列（<see cref="DiveIds.Listed"/>）と違えば null（問いは はい / いいえ のまま）
        /// </summary>
        public static string[] Targets(RoomScript script)
        {
            if (script == null) return null;
            var pages = script.Find(ConnectIds.Monitor).Lines;
            for (var i = pages.Count - 1; i >= 0; i--)
            {
                var page = pages[i];
                if (string.IsNullOrEmpty(page) || page[0] != ListFormat.Mark) continue;
                var rows = page.TrimStart(ListFormat.Mark).Split('\n');
                return rows.Length == DiveIds.Listed.Length ? rows : null;
            }
            return null;
        }

        /// <summary>
        /// 潜る相手の行の後ろに小さく出す字。その人の記憶に居る人の数を「この記憶にいる人　N人」で出す（<see cref="DivePeople.Present"/>）。
        /// 選んだ直後に、場面 4 の右上へ同じ字で始まる同じ人数の名の欄が出る。
        /// 場面 4 の右上の「照合　N/9人」は、その人の記憶の照合を終えるとこの数だけ増える。多い人から潜ると早く 9 人に届く。
        /// 問いの行にだけ付ける。モニターのリストのページには付けない
        /// </summary>
        public static string[] TargetNotes()
        {
            var notes = new string[DiveIds.ListedPeople.Length];
            for (var i = 0; i < notes.Length; i++) notes[i] = DivePeople.Present(DiveIds.ListedPeople[i]);
            return notes;
        }

        /// <summary>
        /// 潜る相手を選ぶリストの上に出す見出し。場面 4 の最初の記憶に入った時の右上の利用者の行と同じ字（「利用者　『　　』　照合　0/9人」）。
        /// 行の後ろの人数の人たちと照合する事が、選ぶ前に分かる。選んだ直後に同じ行が右上にもう一度出る。
        /// 字は場面 4 と同じ所から作る。空の名には、直前の走査条件のページと同じカーソルが点滅する（<see cref="ChoiceView"/>）
        /// </summary>
        public static string TargetHeading()
        {
            return DivePeople.UserLine(false, null, DivePeople.Tally(0, DiveChain.Goal));
        }

        /// <summary>リストの picked 行目（上から 0）の人の、記憶の一覧での番号。行の外（はい / いいえ で答えた時も）なら列の一番上</summary>
        public static int First(int picked)
        {
            return DiveIds.Listed[picked >= 0 && picked < DiveIds.Listed.Length ? picked : 0];
        }

        /// <summary>対象を開く。Interactable.Active は isActiveAndEnabled を見ている</summary>
        static void Open(GameObject item)
        {
            if (item != null) item.SetActive(true);
        }

        static void Shut(GameObject item)
        {
            if (item != null) item.SetActive(false);
        }
    }
}
