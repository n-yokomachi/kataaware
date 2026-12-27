using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 10 の、同じ顔だと分かった後から手を取るまで（終盤の絵コンテの 3〜8 カット目）。
    /// <see cref="ReunionDirector"/> がモンタージュを閉じた所で <see cref="Begin"/> を呼び、毎フレーム <see cref="Step"/> を渡す。
    /// <see cref="Finished"/> になったら <see cref="ReunionDirector"/> が黒へ落とす。
    ///
    /// - **呼ばれた名前**。片割れが泣きながら名を呼び（<c>FamilyDirector.Cry.cs</c>）、右上の行の空いた鉤括弧へ名が入る。主人公が覚えていないと言うと、手が頬から離れて一歩下がる。
    ///   片割れは椅子を花のアーチの方へ向け、お茶を淹れに家へ戻る
    /// - **同じ椅子**。主人公が一人で椅子に座る（E）。座った所で、前の晩に同じ椅子から見た画が重なる
    /// - **ケーブル**。お茶を淹れる間は黒で飛ばす。片割れが盆を卓へ出し、隣の椅子に腰掛ける（<c>FamilyDirector.Seat.cs</c>）。主人公の出したケーブルの片方を片割れが自分の手首へ挿し、もう片方を差し出す（E）
    /// - **片割れの記憶**。同じ夕方の庭を最後まで見る（<see cref="GardenMemoryDirector.BeginRecall"/>）。女性の顔から影が外れ、板に主人公の名が出る
    /// - **見つけた家族**。朝の庭へ戻る。場面 4 で潜った人たちの画を、独白の間だけ重ねる
    /// - **出かける理由**。二人で一緒にお茶を飲み（E）、立ち上がった片割れの差し出す手を取る（E）
    ///
    /// **進行は一本の列挙子で書く。** 字を送る・歩き終える・押されるのを待つ所が並ぶだけなので、段の番号と時計を持つより、起きる順がそのまま読める。
    /// 待ちは全部 <see cref="Step"/> の dt で数える（エディタで撮る時は dt を渡して進める）。
    ///
    /// **持ち物は先に決めた道を通り、手は持ち物を追う。** 手から手へ渡す所で、持ち物が跳ばない。片割れは 12 こまで動くので、
    /// 片割れの手にある間は持ち物もこまの頭でだけ動かす（間のフレームで持ち物だけが滑らない）
    /// </summary>
    [DefaultExecutionOrder(28)]
    public sealed partial class FamilyDirector : MonoBehaviour
    {
        /// <summary>どこを流しているか。確認の道具が読む</summary>
        public enum Part { None, Name, Chair, Alone, Tea, Cable, Recall, Found, Leave, Done }

        [Header("繋ぎ")]
        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("画面の右上の行")]
        [SerializeField] TMP_Text caption;
        [Tooltip("片割れ")]
        [SerializeField] PersonMotion twin;
        [Tooltip("片割れの顔を起こす灯り")]
        [SerializeField] Light faceLight;
        [Tooltip("椅子に座った主人公の体。座るまで伏せる")]
        [SerializeField] GameObject heroine;
        [SerializeField] SeatedPose heroineSeat;
        [Tooltip("差し出されたジャックを取って手首へ挿すしぐさ（場面 3 と同じ部品）。流れはこちらが進める")]
        [SerializeField] JackPlug plug;

        [Header("持ち物")]
        [Tooltip("お茶の盆。ポットとカップが子に付く")]
        [SerializeField] Transform tray;
        [Tooltip("片割れが主人公へ渡すカップ（盆の子）")]
        [SerializeField] Transform cup;
        [Tooltip("巻いたケーブル。両端のジャックが付いた形")]
        [SerializeField] Transform coil;
        [Tooltip("片割れの手首に挿さったジャック")]
        [SerializeField] GameObject twinJack;
        [Tooltip("差し出すジャックの置き場。動かすのはこの置き場")]
        [SerializeField] Transform offer;
        [Tooltip("ジャックを差し出す所。椅子の足元から見た値")]
        [SerializeField] Vector3 offerAt = new Vector3(-0.46f, 0.95f, 0.25f);
        [Tooltip("差し出すジャック（置き場の子）")]
        [SerializeField] GameObject offeredJack;
        [Tooltip("二人の手首をつなぐケーブル")]
        [SerializeField] GameObject cable;

        [Header("絵")]
        [Tooltip("前の晩に同じ椅子から見た庭。前もって撮った 320×180")]
        [SerializeField] Texture2D seatShot;
        [Tooltip("場面 4 で潜った人たち。前もって撮った 320×180")]
        [SerializeField] Texture2D[] people = new Texture2D[0];
        [Tooltip("前の晩に同じ椅子で、同じように開いて見た片割れの両手。前もって撮った 320×180")]
        [SerializeField] Texture2D handsShot;
        [Tooltip("冒頭の回想で、つないだ手が離れるこま。並びは流れる順。前もって撮った 320×180")]
        [SerializeField] Texture2D[] parting = new Texture2D[0];

        [Header("音")]
        [Tooltip("耳の音源（2D）")]
        [SerializeField] AudioSource voice;
        [SerializeField] AudioClip plugClip;
        [SerializeField] AudioClip chairClip;
        [SerializeField, Range(0f, 1f)] float plugVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] float chairVolume = 0.35f;
        [SerializeField, Range(0f, 1f)] float glitchVolume = 0.35f;

        [Header("片割れの道")]
        [Tooltip("戸口の奥の暗がりと、戸口を出た所")]
        [SerializeField] Vector3 twinInside;
        [SerializeField] Vector3 twinOut;
        [Tooltip("片割れが歩ける所。x の小・大、z の小・大")]
        [SerializeField] Vector4 walkArea;
        [Tooltip("卓と椅子の広がり。x の小・大、z の小・大")]
        [SerializeField] Vector4 tableBox;
        [SerializeField] float walkY = 0.1f;
        [Tooltip("家へ戻る道の途中")]
        [SerializeField] Vector3[] homeward = new Vector3[0];
        [Tooltip("盆を持って戻る道。黒が明けた時に立っている所から、卓へ着くまで")]
        [SerializeField] Vector3[] teaward = new Vector3[0];
        [Tooltip("盆を卓へ出す時に立つ所と、盆の真ん中を下ろす所")]
        [SerializeField] Vector3 trayStand;
        [SerializeField] Vector3 traySpot;
        [Tooltip("椅子の東と西。片割れが椅子を回す間、近すぎるプレイヤーを下がらせる所")]
        [SerializeField] Vector3 asideEast;
        [SerializeField] Vector3 asideWest;
        [SerializeField] float asideWithin = 1.15f;

        [Header("秒と速さ")]
        [Tooltip("名を呼ぶ口が動いている秒と、名が入ってから次の言葉まで")]
        [SerializeField] float callSeconds = 0.7f;
        [SerializeField] float callHold = 1.4f;
        [Tooltip("一歩下がる長さ（m）と秒")]
        [SerializeField] float retreatLength = 0.75f;
        [SerializeField] float retreatSeconds = 1.5f;
        [Tooltip("一歩下がった片割れの顔へ寄せる画角（度）と、寄せる秒と、戻す秒")]
        [SerializeField] float doubtView = 46f;
        [SerializeField] float doubtSeconds = 1.8f;
        [SerializeField] float doubtBack = 1.2f;
        [SerializeField] float turnChairSeconds = 3.4f;
        [SerializeField] float walkSpeed = 0.8f;
        [SerializeField] float homeSpeed = 1.0f;
        [SerializeField] float sitSeconds = 1.3f;
        [Tooltip("前の晩の画を重ねる、出る・見せる・消える秒")]
        [SerializeField] Vector3 seatFlash = new Vector3(0.15f, 0.8f, 0.5f);
        [Tooltip("記憶の中の女性が名を呼ぶ口の秒")]
        [SerializeField] float voiceSeconds = 2.8f;
        [Tooltip("女性の顔から影が外れる秒")]
        [SerializeField] float unveilSeconds = 1.8f;
        [Tooltip("影の外れた女性の顔と、戻った朝の片割れの顔を、同じ大きさで見せる画角（度）と、寄る秒と、戻す秒")]
        [SerializeField] float truthView = 48f;
        [SerializeField] float truthSeconds = 2.4f;
        [SerializeField] float truthBack = 1.6f;
        [Tooltip("人たちの画の一枚の秒と、移る秒と、濃さ")]
        [SerializeField] float peopleSeconds = 0.9f;
        [SerializeField] float peopleBlend = 0.3f;
        [SerializeField, Range(0f, 1f)] float peopleAlpha = 0.85f;
        [Tooltip("自分の両手に片割れの両手を重ねる、出る・見せる・消える・次に重ねるまでの秒")]
        [SerializeField] Vector4 handsFlash = new Vector4(0.15f, 1.5f, 0.4f, 1.1f);
        [Tooltip("離れる手のこまの、出る・頭のこまを見せる・最後のこまを見せる・消える秒")]
        [SerializeField] Vector4 partFlash = new Vector4(0.12f, 0.25f, 0.6f, 0.6f);
        [Tooltip("お茶を淹れる間を飛ばす黒の、落とす・置く・明ける秒")]
        [SerializeField] Vector3 teaBlack = new Vector3(0.8f, 1.2f, 1.0f);
        [Tooltip("取った手を見ている秒と、手と顔を一緒に見ている秒")]
        [SerializeField] float claspHold = 1.1f;
        [SerializeField] float handHold = 1.9f;
        [Tooltip("終わりに片割れの顔へ寄せる画角（度）と、寄せる秒と、寄せきってから黒へ落とし始めるまで")]
        [SerializeField] float closeView = 31f;
        [SerializeField] float closeSeconds = 2.6f;
        [SerializeField] float closeHold = 1.4f;

        [Header("片割れの口と表情")]
        [SerializeField] float mouthOpen = 5f;
        [Tooltip("満面の笑み（JoyMood）で開ける口。度")]
        [SerializeField] float joyOpen = 5f;
        [Tooltip("ほほえみ（SmileMood）で開ける口。度。唇の間に細い影ができるだけの開き")]
        [SerializeField] float smileOpen = 1f;
        [Tooltip("一字あたりの口の秒と、一ページの上限")]
        [SerializeField] float perLetter = 0.1f;
        [SerializeField] float talkMost = 4.5f;
        [SerializeField] float moodSeconds = 0.7f;
        [Tooltip("その場で向き直る時と角を曲がる時の、体の回る速さの上限（度/秒）と、回り始めと止まり際をならす秒。人の動きは 12 こまなので、144 度を超えると一こまに 12 度より大きく回って見える")]
        [SerializeField] float turnMost = 140f;
        [SerializeField] float turnEase = 0.12f;

        [Tooltip("座っている間に下を向ける限り。度")]
        [SerializeField] float seatPitchDown = 46f;

        // ---- 列挙子を回す ------------------------------------------------------------

        /// <summary>列挙子が返した列挙子を先に流し切る、一本の流れ</summary>
        sealed class Thread
        {
            readonly Stack<IEnumerator> stack = new Stack<IEnumerator>();
            public Thread(IEnumerator script) { stack.Push(script); }

            /// <summary>一フレーム分。まだ続くなら true</summary>
            public bool Advance()
            {
                while (stack.Count > 0)
                {
                    var top = stack.Peek();
                    if (!top.MoveNext()) { stack.Pop(); continue; }
                    var inner = top.Current as IEnumerator;
                    if (inner == null) return true;
                    stack.Push(inner);
                }
                return false;
            }
        }

        ReunionDirector stage;
        GardenMemoryDirector garden;
        Thread main;
        readonly List<Thread> side = new List<Thread>();
        float delta;
        bool pressed;
        bool running;

        /// <summary>どこを流しているか</summary>
        public Part At { get; private set; }

        /// <summary>手を取り終えた。黒へ落としてよい</summary>
        public bool Finished { get; private set; }

        public bool Running { get { return running && !Finished; } }

        /// <summary>いま出している操作の案内。無ければ null</summary>
        public string Asking { get; private set; }

        /// <summary>字を出していて E で送れるか</summary>
        public bool Reading { get; private set; }

        /// <summary>いま出している字</summary>
        public string Line { get; private set; }

        /// <summary>同じ記憶をもう一度見ているか</summary>
        public bool Recalling { get; private set; }

        /// <summary>プレイヤーが歩けて、椅子へ座るのを待っているか。自動の通しが椅子へ歩くために読む</summary>
        public bool WaitsAtChair { get; private set; }

        /// <summary>椅子の座面。自動の通しと案内が狙う所</summary>
        public Vector3 ChairPoint { get { return ChairAt + Vector3.up * 0.5f; } }

        /// <summary>今の景色に重ねている絵。始まるまでは null。撮る道具が読む</summary>
        public PictureVeil Veil { get { return veil; } }

        Vector3 ChairAt { get { return garden != null && garden.HostSeat != null ? garden.HostSeat.position : transform.position; } }

        // ---- 始まり ----------------------------------------------------------------

        void Awake()
        {
            Stow();
        }

        /// <summary>持ち物と座った体を伏せる（組み立ても伏せて保存している）</summary>
        void Stow()
        {
            if (heroine != null) heroine.SetActive(false);
            if (tray != null) tray.gameObject.SetActive(false);
            if (coil != null) coil.gameObject.SetActive(false);
            if (twinJack != null) twinJack.SetActive(false);
            if (offeredJack != null) offeredJack.SetActive(false);
            if (cable != null) cable.SetActive(false);
            ShowChair(false);
        }

        /// <summary>モンタージュが閉じた所から始める。片割れは手を頬に当てたまま、目は片割れの顔を追っている</summary>
        public void Begin(ReunionDirector from, GardenMemoryDirector memory)
        {
            stage = from;
            garden = memory;
            Stow();
            running = true;
            Finished = false;
            At = Part.None;
            if (focus == null)
            {
                focus = new GameObject("FamilyFocus").transform;
                focus.SetParent(transform, false);
                glance = new GameObject("FamilyGlance").transform;
                glance.SetParent(transform, false);
                chairBack = new GameObject("FamilyChairBack").transform;
                chairBack.SetParent(transform, false);
                house = new GameObject("FamilyHouse").transform;
                house.SetParent(transform, false);
                indoors = new GameObject("FamilyIndoors").transform;
                indoors.SetParent(transform, false);
            }
            if (veil == null) veil = new PictureVeil("FamilyVeil", gameObject.scene);
            twinRight = new Arm(new HandGuide(twin.GetComponentInChildren<Animator>(true), true), true);
            twinLeft = new Arm(new HandGuide(twin.GetComponentInChildren<Animator>(true), false), true);
            skirt = twin.GetComponentInChildren<LongSkirt>(true);
            row = Reunion.Row;
            bend = sink = 0f;
            Straight();
            Array.Clear(moods, 0, moods.Length);
            Array.Clear(wants, 0, wants.Length);
            moods[ReunionDirector.TouchMood] = wants[ReunionDirector.TouchMood] = 1f;
            cheek = 1f;
            twinTicks = -1;
            ReadSeat();
            DriesTears(0f);
            LookFace(PlayerController.FaceSeconds);
            main = new Thread(Play());
        }

        void OnDisable()
        {
            if (lens != null) lens.fieldOfView = wideView;
            lens = null;
            if (player == null || !running) return;
            player.EyeTilt = Vector2.zero;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        void OnDestroy()
        {
            if (veil != null) veil.Dispose();
        }

        /// <summary>一フレーム分。<see cref="ReunionDirector.Step"/> から呼ぶ</summary>
        public void Step(float dt, bool press)
        {
            if (!running || Finished) return;
            delta = dt;
            pressed = press;
            if (Recalling && garden != null) garden.RecallStep(dt);
            for (var i = side.Count - 1; i >= 0; i--)
                if (!side[i].Advance()) side.RemoveAt(i);
            if (!main.Advance()) { Finished = true; At = Part.Done; }
            if (lookAt != null) focus.position = lookAt();
            var stood = Torso();
            glance.position = stood.position + stood.rotation * GlanceAt + Vector3.up * (GlanceRise * perch);
            chairBack.position = ChairAt + Vector3.up * 0.9f;
            if (homeward.Length > 0) house.position = homeward[homeward.Length - 1] + Vector3.up * 1.5f;
            Aims();
            Turn(dt);
            Speak(dt);
        }

        Thread Run(IEnumerator script)
        {
            var thread = new Thread(script);
            side.Add(thread);
            return thread;
        }

        bool Take()
        {
            if (!pressed) return false;
            pressed = false;
            return true;
        }

        IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += delta) yield return null;
        }

        /// <summary>seconds かけて 0→1（端はなめらか）を渡す</summary>
        IEnumerator Over(float seconds, Action<float> step)
        {
            for (var t = 0f; t < seconds; t += delta)
            {
                step(Gaze.Ease(t / seconds));
                yield return null;
            }
            step(1f);
        }

        // ---- 流れ ------------------------------------------------------------------

        IEnumerator Play()
        {
            yield return Called();
            yield return TurnsChair();
            yield return Alone();
            yield return Cabled();
            yield return Recalled();
            yield return Found();
            yield return Leaves();
        }

        // ---- 呼ばれた名前 ------------------------------------------------------------

        IEnumerator Called()
        {
            At = Part.Name;
            // 空いた名の欄。場面 1 の走査条件で点滅していた物と同じ
            Row(0);
            // もう片方の手も頬へ添えて、両手で顔を包む
            Weeps(0.7f, 0.5f);
            Want(CryMood, 0.6f);
            Reach(twinLeft, OtherCheek(), 1.0f);
            yield return Wait(1.0f);
            Want(CryMood, 0.8f);
            Mouthing(callSeconds, 2f);
            var length = RowType.NameLength(Reunion.Row);
            var shown = -1;
            for (var t = 0f; t < callSeconds; t += delta)
            {
                var n = RowType.Shown(t, callSeconds, length);
                if (n != shown)
                {
                    shown = n;
                    Row(n);
                    if (hud != null) hud.SetSubtitle(Reunion.CallUpTo(n), SubtitleKind.Line, false);
                }
                yield return null;
            }
            Row(length);
            if (hud != null) hud.SetSubtitle(Reunion.CallUpTo(length), SubtitleKind.Line, false);
            Sound(garden != null ? garden.Breath : null, 0.6f);
            Weeps(1f, 1f);
            Want(CryMood, 1f);
            yield return Wait(callHold * 0.4f);
            // 広い画角のままだと、涙も唇の震えも粗い画に残らない
            Run(Zoom(cryView, crySeconds));
            yield return Wait(callHold * 0.6f);
            Run(TearsFall(0.6f));
            yield return Read(new[] { Reunion.CallLine });
            // 見つけた顔を見て、泣きながら笑う。覚えていないと聞いて、笑いが止まる
            yield return Read(Reunion.NameLines, i =>
            {
                if (i == 0) { Want(CryMood, 0.35f); wants[GardenMemoryDirector.SmileMood] = 1f; Weeps(1f, 0.6f); }
                else Cue(Falters());
            });
            Cue(null);

            // 手が頬から離れ、一歩下がって顔を見る
            Want(ReunionDirector.NoticeMood, 0.8f);
            Weeps(0.9f, 0.3f);
            Run(Zoom(wideView, doubtBack));
            Drop(twinLeft, 0.9f);
            Run(Over(1.0f, k => cheek = 1f - k));
            yield return Wait(0.25f);
            yield return Retreat();
            yield return Wait(0.5f);
            Lean(6f, 0f);
            // 下がった片割れは画面の中で小さく、眉の動きが粗い画に残らない。ここから手を引っ込めるまで、顔と胸の手を大きく見せる
            Run(Zoom(doubtView, doubtSeconds));
            yield return Read(Reunion.DoubtLines, i =>
            {
                if (i == 0) { Want(ReunionDirector.NoticeMood, 0.5f); wants[ReunionDirector.WellMood] = 0.5f; Cue(PointsToHerself()); }
                else Want(ReunionDirector.WellMood, 0.8f);
            });
            // 覚えていない、と首を横に振る
            yield return Shake();
            yield return Stunned();
        }

        /// <summary>「何も覚えてなくて」と聞く片割れ。笑いが消えて、息が止まる</summary>
        IEnumerator Falters()
        {
            yield return Wait(1.2f);
            Want(ReunionDirector.NoticeMood, 0.6f);
            wants[CryMood] = 0.4f;
            Weeps(1f, 0f);
        }

        /// <summary>「私だよ」と自分の胸に手を当て、返事を待つ間もそのまま主人公を見ている</summary>
        IEnumerator PointsToHerself()
        {
            yield return Wait(0.5f);
            HandToChest(0.8f, 1.36f);
        }

        /// <summary>
        /// 首を振られて、ふざけているのではないと分かった片割れ。息を呑み、また頬へ手を伸ばしかけて途中で止め、手を胸へ引いて目を伏せる。言葉は無い
        /// </summary>
        IEnumerator Stunned()
        {
            Lean(0f, 0f);
            Want(ReunionDirector.NoticeMood, 1f);
            Run(Over(0.3f, k => gasp = k));
            yield return Wait(0.8f);
            // 手は主人公の頬の高さまで上げる。胸の高さで前へ出すと、立った主人公からは腹の前に手が垂れて見える
            Reach(twinRight, Grip(Twin, new Vector3(0.09f, 1.50f, 0.38f), new Vector3(-0.1f, 0.85f, 0.5f), new Vector3(0.85f, 0.1f, -0.35f), RightElbow, 0.3f, 0.2f, 1f), 0.9f);
            yield return Wait(1.3f);
            Want(ReunionDirector.WellMood, 0.6f);
            wants[CryMood] = 0.5f;
            Weeps(1f, 0.5f);
            Run(Over(0.5f, k => gasp = 1f - k));
            HandToChest(0.9f, 1.36f);
            CastDown();
            yield return Wait(1.4f);
            Watch(null);
            Lean(0f, 0f);
            Run(Zoom(wideView, doubtBack));
            yield return Wait(0.5f);
            Drop(twinRight, 0.5f);
        }

        /// <summary>右上の行の、名の入りきった形。お茶が来ると時刻が進む</summary>
        string row = Reunion.Row;

        /// <summary>右上の行。名の頭から shown 字まで入れる。全部入るまで名の欄の点滅を出す</summary>
        void Row(int shown)
        {
            if (caption == null) return;
            caption.text = RowType.Named(row, shown);
            var cursor = TextCursor.On(caption);
            if (cursor != null) cursor.After(shown < RowType.NameLength(row) ? row.IndexOf(RowDrain.Open) + shown : -1);
        }

        /// <summary>片割れが顔を向けたまま後ずさる。卓と椅子の広がりへは入らない</summary>
        IEnumerator Retreat()
        {
            var from = twin.transform.position;
            var away = Flat(from - player.Eye.position);
            away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward;
            var to = from;
            foreach (var part in new[] { 1f, 0.6f, 0.3f })
            {
                var want = Clamp(from + away * retreatLength * part);
                if (Inside(want)) continue;
                to = want;
                break;
            }
            twin.KeepFacing = true;
            yield return Over(retreatSeconds, k => twin.transform.position = Vector3.Lerp(from, to, k));
            yield return Wait(2f * PersonMotion.Tick);
            twin.KeepFacing = false;
        }

        bool Inside(Vector3 p)
        {
            return p.x > tableBox.x && p.x < tableBox.y && p.z > tableBox.z && p.z < tableBox.w;
        }

        /// <summary>主人公が首を横に振る。目が左右へ二度</summary>
        IEnumerator Shake()
        {
            const float Seconds = 1.3f, Side = 7f;
            for (var t = 0f; t < Seconds; t += delta)
            {
                var k = t / Seconds;
                player.EyeTilt = new Vector2(0f, Side * Mathf.Sin(k * Mathf.PI * 4f) * Mathf.Sin(k * Mathf.PI));
                yield return null;
            }
            player.EyeTilt = Vector2.zero;
        }

        /// <summary>
        /// 椅子のそばか、片割れがこれから椅子へ歩く線 path の上に立っているプレイヤーを、卓の側へよけさせる。
        /// 片割れが向かいに立っている間によけると、目が片割れの顔へめり込むので、歩き出す直前に呼ぶ
        /// </summary>
        IEnumerator MakeRoom(List<Vector3> path)
        {
            var from = player.transform.position;
            if (Flat(from - ChairAt).magnitude >= asideWithin && Off(from, twin.transform.position, path) >= PassBy) yield break;
            var to = from.x >= ChairAt.x ? asideEast : asideWest;
            to.y = from.y;
            // よけ終わるまで片割れは歩き出さない。よけている途中で歩き出すと、顔が目のすぐ前を通る
            yield return Over(1.6f, k => player.Slide(Vector3.Lerp(from, to, k)));
        }

        /// <summary>すれ違う二人の間に要る隔たり。m。これより近いと、通る顔が画面の幅の二割を超える</summary>
        const float PassBy = 0.9f;

        /// <summary>上から見た、点 p と start から path を通る線との隔たり。m</summary>
        static float Off(Vector3 p, Vector3 start, List<Vector3> path)
        {
            var least = float.MaxValue;
            var a = Flat(start);
            p = Flat(p);
            foreach (var next in path)
            {
                var b = Flat(next);
                var d = b - a;
                var t = d.sqrMagnitude < 1e-8f ? 0f : Mathf.Clamp01(Vector3.Dot(p - a, d) / d.sqrMagnitude);
                least = Mathf.Min(least, Vector3.Distance(p, a + d * t));
                a = b;
            }
            return least;
        }

        // ---- 椅子を花のアーチの方へ -----------------------------------------------------

        IEnumerator TurnsChair()
        {
            At = Part.Chair;
            var chair = garden.HostSeat;
            var from = chair.eulerAngles.y;
            var to = garden.HostSeatYaw;
            var turn = Mathf.DeltaAngle(from, to);
            // 背もたれの後ろへ回り、両手を背もたれに掛けて、背もたれと一緒に回り込む
            var first = Around(chair.position, from + 180f, ChairReach);
            var path = ReunionDirector.Route(twin.transform.position, first, tableBox);
            // 先に椅子へ目をやって、主人公が場所を空けるのを待つ
            Watch(chairBack);
            yield return MakeRoom(path);
            // 片割れが椅子へ着くにつれて、顔から椅子の方へ目を寄せる。離れている間に寄せると、狙いが目のすぐそばへ来て向きが暴れる
            Look(() => Vector3.Lerp(stage.Face(), ChairAt + Vector3.up * 0.7f, 0.35f * Mathf.InverseLerp(1.5f, 0.8f, Flat(twin.transform.position - ChairAt).magnitude)), 1.4f);
            yield return Go(walkSpeed, path.ToArray());
            var way = Mathf.Sign(turn);
            Face(from + ChairOpen * way);
            Reach(twinRight, ChairBack(1f), 0.6f);
            Reach(twinLeft, ChairBack(-1f), 0.6f);
            yield return Wait(0.8f);
            Sound(chairClip, chairVolume);
            // 椅子の方を向いたまま、背もたれを押して横へ回り込む。回る向きへ歩かせると、手を掛けたまま体が何度も向きを変える
            twin.KeepFacing = true;
            for (var t = 0f; t < turnChairSeconds; t += delta)
            {
                Push(chair, from, turn, Steadily(t / turnChairSeconds), way);
                yield return null;
            }
            Push(chair, from, turn, 1f, way);
            // 背を向けている間に涙を拭う。向き直った顔は日なたで遠く、頬の筋が白い線に見える
            DriesTears(tears.x);
            yield return Wait(2f * PersonMotion.Tick);
            twin.KeepFacing = false;
            Watch(null);
            Drop(twinRight, 0.6f);
            Drop(twinLeft, 0.6f);
            // 手が背もたれを離れてから、主人公の方へ向き直る
            yield return Wait(0.35f);
            FaceEye();
            LookFace(0.9f);
            Want(ReunionDirector.TouchMood, 0.8f);
            Weeps(0.6f, 0f);
            yield return Wait(1.0f);
            // どこにも行かないで、と手のひらを主人公へ向ける。胸の高さまで上げる。腰の高さだと、手首が 85 度反った上に、手が画面の下へ外れて見えない
            Reach(twinRight, Grip(Twin, new Vector3(0.16f, 1.33f, 0.32f), new Vector3(-0.12f, 0.85f, 0.5f), new Vector3(0.1f, 0.5f, -0.85f), new Vector3(0.2f, -0.45f, -0.15f), 0.15f, 0.1f, 1f), 0.8f);
            yield return Read(Reunion.TeaLines);
            Drop(twinRight, 0.5f);
        }

        /// <summary>椅子を押す間、椅子の真後ろから主人公の側へ体を開いておく角。度</summary>
        const float ChairOpen = 20f;
        /// <summary>椅子の真ん中から、押して歩く片割れまで。m</summary>
        const float ChairReach = 0.62f;

        /// <summary>椅子の背もたれの上の縁に掛ける手</summary>
        Hold ChairBack(float side)
        {
            return Grip(Chair, new Vector3(side * 0.15f, 0.975f, -0.25f), new Vector3(-side * 0.12f, -0.15f, 1f), Vector3.up, new Vector3(side * 0.3f, -0.4f, -0.1f), 0.75f, 0.4f);
        }

        /// <summary>椅子を from から turn の k だけ回し、片割れを背もたれの後ろに付いて行かせる</summary>
        void Push(Transform chair, float from, float turn, float k, float way)
        {
            chair.rotation = Quaternion.Euler(0f, from + turn * k, 0f);
            twin.transform.position = Around(chair.position, from + 180f + turn * k, ChairReach);
            Face(from + turn * k + ChairOpen * way);
        }

        /// <summary>頭と終わりの四分の一だけで速さを上げ下げし、間は同じ速さで進む割合。<see cref="Gaze.Ease"/> で長い所を歩かせると、真ん中だけ倍の速さになる</summary>
        static float Steadily(float k)
        {
            const float Ramp = 0.25f;
            k = Mathf.Clamp01(k);
            const float Top = 1f / (1f - Ramp);
            if (k < Ramp) return 0.5f * Top * k * k / Ramp;
            if (k > 1f - Ramp) return 1f - 0.5f * Top * (1f - k) * (1f - k) / Ramp;
            return Top * (k - Ramp * 0.5f);
        }

        Vector3 Around(Vector3 centre, float yaw, float radius)
        {
            var p = centre + Quaternion.Euler(0f, yaw, 0f) * Vector3.forward * radius;
            p.y = walkY;
            return p;
        }

        // ---- 同じ椅子 ---------------------------------------------------------------

        IEnumerator Alone()
        {
            At = Part.Alone;
            var home = Run(GoesHome());
            yield return Wait(1.6f);
            FreeEyes();
            player.FreeMove(this);
            yield return SitDown();
            yield return Overlap();
            FreeEyes();
            // 一枚目は庭を見回せる。二枚目で自分の両手を見下ろし、三枚目でその上に前の晩の片割れの両手を重ねる
            var matching = false;
            yield return Read(Reunion.SeatLines, i =>
            {
                if (i == 1) Cue(OwnHands());
                else if (i == 2) { matching = true; Cue(SameHands(() => matching)); }
            });
            matching = false;
            yield return BringsTea(home);
        }

        /// <summary>両手を膝の上で開いて見る。一度握って、開き直す</summary>
        IEnumerator OwnHands()
        {
            const float Rise = 1.1f, Fist = 1.1f;
            Look(() => HandsSeen(Chair()), Rise);
            Reach(heroineRight, OwnHand(Chair, true, OwnCurl), Rise);
            Reach(heroineLeft, OwnHand(Chair, false, OwnCurl), Rise);
            yield return Wait(Rise + 0.5f);
            foreach (var curl in new[] { Fist, OwnCurl })
            {
                Reach(heroineRight, OwnHand(Chair, true, curl), 0.5f);
                Reach(heroineLeft, OwnHand(Chair, false, curl), 0.5f);
                yield return Wait(0.7f);
            }
        }

        /// <summary>自分の両手に、前の晩に同じ所で見た片割れの両手を重ねて消し、もう一度重ねる。on が false になったら消えて終わる</summary>
        IEnumerator SameHands(Func<bool> on)
        {
            if (handsShot == null) yield break;
            // 手を開き直す途中で送られても、重ねる時には形が揃っているようにする
            Look(() => HandsSeen(Chair()), 0.5f);
            Reach(heroineRight, OwnHand(Chair, true, OwnCurl), 0.4f);
            Reach(heroineLeft, OwnHand(Chair, false, OwnCurl), 0.4f);
            yield return Wait(0.6f);
            for (var round = 0; round < 2 && on(); round++)
            {
                Sound(garden.Glitch, glitchVolume * 0.6f);
                yield return Over(handsFlash.x, k => veil.Show(0, handsShot, k));
                for (var t = 0f; t < handsFlash.y && on(); t += delta) yield return null;
                if (voice != null) voice.Stop();
                yield return Over(handsFlash.z, k => veil.Show(0, handsShot, 1f - k));
                veil.Clear();
                for (var t = 0f; t < handsFlash.w && round == 0 && on(); t += delta) yield return null;
            }
        }

        /// <summary>見る手の指の曲がり</summary>
        const float OwnCurl = 0.3f;

        /// <summary>
        /// 椅子（足元が chair）に座って自分の手を見る時の、手の置き所。手のひらを上へ向けて、膝の上に開く。
        /// 前の晩の片割れの両手の絵（<see cref="handsShot"/>）も、同じ置き所で撮る
        /// </summary>
        public static HandHold OwnHand(Pose chair, bool right)
        {
            return OwnHand(() => chair, right, OwnCurl).World(chair.rotation);
        }

        static Hold OwnHand(Func<Pose> chair, bool right, float curl)
        {
            var side = right ? 1f : -1f;
            return Grip(chair, new Vector3(side * 0.105f, 0.90f, 0.52f), new Vector3(-side * 0.2f, 0.12f, 0.97f), new Vector3(side * 0.12f, -1f, 0.15f),
                new Vector3(side * 0.35f, -0.4f, -0.05f), curl, curl * 0.6f, 1f);
        }

        /// <summary>両手を見る時に、目の真ん中に来る所</summary>
        public static Vector3 HandsSeen(Pose chair) { return chair.position + chair.rotation * new Vector3(0f, 0.92f, 0.52f); }

        /// <summary>家へ戻る。踏み石の所で一度振り返ってから戸口へ入る</summary>
        IEnumerator GoesHome()
        {
            Watch(null);
            var way = new List<Vector3>(homeward);
            way.Add(twinOut);
            yield return Go(homeSpeed, way.ToArray());
            FaceEye();
            yield return Wait(1.2f);
            // 入る時は顔も先へ向ける。主人公を見たままだと、首を横へ回し切った形で背を向けて歩く
            indoors.position = twinInside + Flat(twinInside - twinOut).normalized * 2f + Vector3.up * 1.5f;
            Watch(indoors);
            yield return Go(homeSpeed * 0.8f, twinInside);
            Shown(false);
        }

        /// <summary>椅子を狙うと案内を出し、E で座る。しばらく座らなければ、一度だけ目を椅子へ向ける</summary>
        IEnumerator SitDown()
        {
            WaitsAtChair = true;
            var waited = 0f;
            var nudged = false;
            while (true)
            {
                var to = ChairPoint - player.Eye.position;
                var near = Flat(to).magnitude <= 2.6f && Vector3.Angle(player.Eye.forward, to) * Mathf.Deg2Rad <= InteractionPicker.MaxAngle;
                Ask(near ? Reunion.SitLabel : null);
                if (near && Take()) break;
                waited += delta;
                if (!nudged && waited >= 12f && !near)
                {
                    nudged = true;
                    player.Face(ChairPoint);
                }
                yield return null;
            }
            WaitsAtChair = false;
            Ask(null);
            player.HoldLook(this);
            player.HoldMove(this);
            player.StopFacing();
            player.CanMove = false;
            var seat = garden.SeatSpot;
            var at = player.transform.position;
            var yaw = player.Yaw;
            var pitch = player.Pitch;
            var height = player.EyeHeight;
            var turn = Mathf.DeltaAngle(yaw, seat.eulerAngles.y);
            Sound(chairClip, chairVolume * 0.8f);
            yield return Over(sitSeconds, k =>
            {
                // 先に向きを変えてから腰を下ろす
                var down = Gaze.Ease(Mathf.Clamp01((k - 0.25f) / 0.75f));
                player.PlaceAt(Vector3.Lerp(at, seat.position, k), yaw + turn * Mathf.Clamp01(k * 1.25f), 0f, 0f,
                    Mathf.Lerp(pitch, 0f, k), Mathf.Lerp(height, garden.SeatEyeHeight, down));
            });
            Sit();
        }

        /// <summary>主人公を椅子に据える。座った体を出し、首の届く範囲だけ見回せるようにする</summary>
        void Sit()
        {
            var seat = garden.SeatSpot;
            if (heroine != null)
            {
                heroine.SetActive(true);
                DropsHeadShade();
            }
            if (heroineRight == null && heroineSeat != null)
            {
                heroineSeat.Bind();
                heroineRight = new Arm(new HandGuide(heroineSeat.Animator, true), false);
                heroineLeft = new Arm(new HandGuide(heroineSeat.Animator, false), false);
            }
            player.PlaceAt(seat.position, seat.eulerAngles.y, HeadTurn.DefaultLimit, 0f, 0f, garden.SeatEyeHeight);
            player.CanMove = false;
            player.CanLook = true;
            player.PitchDown = seatPitchDown;
        }

        /// <summary>前の晩に同じ椅子から見た画を、いまの景色に重ねて消す。画が全部を覆っている間に、夕方の庭を一度だけ起こして読み込みを済ませる</summary>
        IEnumerator Overlap()
        {
            yield return Wait(0.5f);
            if (seatShot == null) yield break;
            Sound(garden.Glitch, glitchVolume);
            yield return Over(seatFlash.x, k => veil.Show(0, seatShot, k));
            yield return null;
            garden.WarmRecall(true);
            yield return null;
            yield return null;
            garden.WarmRecall(false);
            yield return Wait(seatFlash.y);
            if (voice != null) voice.Stop();
            yield return Over(seatFlash.z, k => veil.Show(0, seatShot, 1f - k));
            veil.Clear();
        }

        /// <summary>
        /// お茶を淹れる間を黒で飛ばし、盆を持って卓の向こうから来た所で明ける。卓へ出し、主人公の隣の椅子に腰掛ける。
        /// home は家へ戻る歩き。まだ着いていなければ黒の間にやめる
        /// </summary>
        IEnumerator BringsTea(Thread home)
        {
            player.HoldLook(this);
            yield return Over(teaBlack.x, k => { if (hud != null) hud.SetFade(k); });
            side.Remove(home);
            Drop(heroineRight, 0f);
            Drop(heroineLeft, 0f);
            Drop(twinRight, 0f);
            var from = teaward.Length > 0 ? teaward[0] : twinOut;
            twin.transform.position = from;
            Face(Bearing((teaward.Length > 1 ? teaward[1] : trayStand) - from));
            twin.transform.rotation = Quaternion.Euler(0f, twinYaw, 0f);
            spin = 0f;
            Straight();
            Shown(true);
            Watch(null);
            // お茶を淹れる間に顔を拭いてきたが、目のまわりはまだ赤い
            DriesTears(0.25f);
            Want(GardenMemoryDirector.SmileMood, 1f);
            row = Reunion.TeaRow;
            Row(RowType.NameLength(row));
            tray.gameObject.SetActive(true);
            // お茶を淹れる間に、自分の椅子も出しておいた
            ShowChair(true);
            // 腕を伸ばさずに持てる、体に寄せた高さ。遠くに持つと、立ち止まるたびに体ごと前へ寄る
            Carry(tray, Twin, new Vector3(0f, 1.03f, 0.28f), Quaternion.identity, 0f);
            Reach(twinRight, TrayGrip(1f), 0f);
            Reach(twinLeft, TrayGrip(-1f), 0f);
            // 盆を持つ間は、歩幅を詰めて肩を回さずに歩く
            twin.Steady = 1f;
            Look(() => Vector3.Lerp(stage.Face(), tray.position, 0.45f), 0f);
            yield return Wait(teaBlack.y);
            Run(Over(teaBlack.z, k => { if (hud != null) hud.SetFade(1f - k); }));
            yield return Wait(teaBlack.z * 0.3f);
            var way = new List<Vector3>();
            for (var i = 1; i < teaward.Length; i++) way.Add(teaward[i]);
            way.Add(trayStand);
            yield return Go(walkSpeed, way.ToArray());
            Face(Bearing(traySpot - trayStand));
            Watch(tray);
            yield return Wait(0.6f);
            var turn = Quaternion.Euler(0f, Bearing(traySpot - trayStand), 0f);
            // 先に身を屈めきる手前まで屈めてから下ろす。同時に始めると、盆に手が置いていかれる
            Run(Bow(TrayBow, 1.3f));
            // 屈みながら、下から支えた手を短い辺の外へ持ち替える
            yield return Wait(0.4f);
            Reach(twinRight, TrayLowered(1f), 1.2f);
            Reach(twinLeft, TrayLowered(-1f), 1.2f);
            yield return Wait(0.35f);
            Carry(tray, World, traySpot, turn, 1.2f, 0.03f);
            yield return Wait(1.4f);
            twin.Steady = 0f;
            Drop(twinRight, 0.5f);
            Drop(twinLeft, 0.5f);
            LookFace(0.9f);
            // 身を起こしながら主人公へ目を戻し、そのまま後ろの椅子へ腰を下ろす
            Run(Bow(10f, 0.9f));
            yield return Wait(0.3f);
            Watch(null);
            yield return Wait(0.4f);
            yield return SitsDown();
        }

        /// <summary>横へ踏み替えて移る平均の速さ。m/秒</summary>
        const float SidleSpeed = 0.48f;

        /// <summary>at に立った片割れから見た、主人公の目の向き</summary>
        float ToEye(Vector3 at) { return Bearing(Flat(player.Eye.position - at)); }

        Hold TrayGrip(float side)
        {
            // 盆の両の短い辺の手前寄りを、開いた手のひらで下から支える。真ん中を持つと、卓の奥へ下ろす時に手が届かない
            return Grip(() => PoseOf(tray), new Vector3(side * 0.185f, -0.01f, -0.10f), new Vector3(-side * 0.35f, 0.1f, 1f), new Vector3(side * 0.5f, -1f, 0f),
                new Vector3(side * 0.35f, -0.45f, -0.1f), 0.2f, 0.2f, 1f);
        }

        /// <summary>
        /// 盆を卓へ下ろす手。短い辺を外から挟み、指を前腕の続きの向きへ下ろす。
        /// 下から支えたまま下ろすと、手首が 90 度を超えて反り、腕を伸ばしきっても手が盆に届かない
        /// </summary>
        Hold TrayLowered(float side)
        {
            return Grip(() => PoseOf(tray), new Vector3(side * 0.207f, 0.092f, -0.045f), new Vector3(-side * 0.1f, -0.88f, 0.45f), new Vector3(side, 0.3f, 0f),
                new Vector3(side * 0.28f, -0.25f, -0.42f), 0.3f, 0.2f, 1f);
        }

        // ---- ケーブル ---------------------------------------------------------------

        IEnumerator Cabled()
        {
            At = Part.Cable;
            LookFace(1.0f, TalkLow);
            // 同じ目の高さで向き合ったら、顔が大きく見えるまで寄せる。狙いを下げて、膝の上の手も画の下に残す
            Run(Zoom(talkView, talkSeconds));
            LapFold(0.8f);
            yield return Wait(0.7f);
            yield return Read(Reunion.CableLines, i =>
            {
                if (i == 0) { Want(ReunionDirector.NoticeMood, 0.45f); Lean(6f, 0f); }
                else if (i == 1) Lean(0f, 0f);
                else
                {
                    // 覗いていたのが姉妹だと知って、胸に手を当てる
                    Want(ReunionDirector.NoticeMood, 0.5f);
                    wants[ReunionDirector.WellMood] = 0.4f;
                    HandToChest(0.6f);
                    Run(Bow(9f, 0.9f));
                }
            });
            Want(GardenMemoryDirector.SmileMood, 1f);
            Drop(twinRight, 0.6f);
            Drop(twinLeft, 0.6f);
            Run(Bow(0f, 0.8f));

            // 主人公がジャケットの内からケーブルを出して渡す
            var pocket = new Vector3(-0.02f, 1.0f, 0.16f);
            // 腰掛けた片割れの右手が、腕を伸ばしきらずに届く所へ渡す
            var hand = new Vector3(-0.40f, 0.93f, 0.36f);
            Reach(heroineLeft, Grip(Chair, pocket, new Vector3(0.8f, 0.1f, -0.2f), new Vector3(0f, 0.1f, 1f), new Vector3(-0.4f, -0.35f, 0f), 0.6f, 0.4f), 0.7f);
            Look(() => Vector3.Lerp(ChairFrame(hand), stage.Face(), 0.5f), 0.9f);
            yield return Wait(0.95f);
            coil.gameObject.SetActive(true);
            Carry(coil, Chair, pocket, Quaternion.Euler(70f, 0f, 0f), 0f);
            Carry(coil, Chair, hand, Quaternion.Euler(8f, -30f, 0f), 0.85f, 0.02f);
            Reach(heroineLeft, Grip(CoilFrame, new Vector3(0f, -0.018f, -0.03f), new Vector3(-0.35f, 0.1f, 0.9f), Vector3.down, new Vector3(-0.35f, -0.4f, -0.1f), 0.35f, 0.3f), 0.85f);
            yield return Wait(0.55f);
            Watch(coil);
            // 受け取ってからもう片方を差し出すまで、浅く屈んだままでいる。一つ済むたびに背を起こすと、何度も前後に揺れる
            Run(Bow(15f, 0.8f));
            twin.LookBack = GiveTwist;
            Reach(twinRight, Grip(CoilFrame, new Vector3(0f, -0.02f, 0.045f), ReceiveFingers, Vector3.down, ReceiveElbow, 0.4f, 0.4f), 0.8f);
            yield return Wait(0.95f);
            Drop(heroineLeft, 0.8f);

            // 片割れが自分の左の手首へ片方を挿す
            Run(Bow(6f, 0.9f));
            twin.LookBack = PerchTwist;
            var wrist = Grip(Twin, new Vector3(-0.06f, 1.13f, 0.28f), new Vector3(0.55f, 0.1f, 0.8f), new Vector3(0f, -1f, 0.1f), new Vector3(-0.4f, -0.35f, -0.05f), 0.25f, 0.15f);
            Reach(twinLeft, wrist, 0.8f);
            // 右手は束を上から摘まんで、左の手首へ運ぶ
            Reach(twinRight, Grip(() => new Pose(coil.position, Twin().rotation), new Vector3(0.02f, 0.03f, 0.03f), new Vector3(-0.7f, -0.1f, 0.65f), new Vector3(0.3f, 0.95f, 0f), new Vector3(0.25f, -0.4f, -0.1f), 0.6f, 0.5f), 0.8f);
            Carry(coil, Twin, new Vector3(0.09f, 1.12f, 0.27f), Quaternion.Euler(10f, 0f, 0f), 0.8f, 0.03f);
            Look(() => Vector3.Lerp(twinLeft.guide.Hand.position, stage.Face(), 0.42f), 0.9f);
            yield return Wait(0.95f);
            Carry(coil, TwinWrist, Vector3.zero, Quaternion.identity, 0.35f);
            yield return Wait(0.4f);
            Sound(plugClip, plugVolume * 0.8f);
            twinJack.SetActive(true);
            yield return Wait(0.35f);

            // もう片方を差し出す
            coil.gameObject.SetActive(false);
            offeredJack.SetActive(true);
            cable.SetActive(true);
            var tail = Quaternion.LookRotation(new Vector3(-0.8f, 0.05f, 0.55f), Vector3.up);
            // 束を摘まんでいた右手の指の間から始める
            offer.position = Pinched(twinRight);
            Clings(twinRight, OfferFrame);
            Carry(offer, Twin, Quaternion.Inverse(Twin().rotation) * (offer.position - Twin().position), Quaternion.Euler(0f, 90f, 0f), 0f);
            Carry(offer, Chair, offerAt, tail, 0.9f, 0.02f);
            Reach(twinRight, OfferGrip(), 0.9f);
            // 挿した左手は、手のひらを上へ向けたまま膝の上まで引く。胸の前に残すと、差し出す右腕と交差する
            Reach(twinLeft, Grip(Twin, new Vector3(-0.08f, 1.09f, 0.27f), new Vector3(0.45f, 0.05f, 0.9f), new Vector3(0f, -1f, 0.1f), new Vector3(-0.35f, -0.4f, -0.15f), 0.25f, 0.15f), 0.9f);
            Run(Bow(12f, 0.9f));
            twin.LookBack = OfferTwist;
            Look(() => Vector3.Lerp(offer.position, stage.Face(), 0.5f), 1.0f);
            Watch(null);
            yield return Wait(0.95f);
            yield return Asked(Reunion.PlugLabel);

            // 場面 3 と同じしぐさで、右の手首へ挿す
            Func<Vector3> port = () => plug.Socket != null ? plug.Socket.position : offer.position;
            Look(port, 0.8f);
            plugAt = 0f;
            var clicked = false;
            var given = false;
            var shown = false;
            for (; plugAt < PlugTimeline.Total; plugAt += delta)
            {
                plug.Step(plugAt);
                if (!given && PlugTimeline.Held(plugAt))
                {
                    given = true;
                    Drop(twinRight, 0.8f);
                    // 主人公の手首へ挿さる所を待つ間に、自分の挿した手首も前へ上げて見せる
                    Reach(twinLeft, Grip(Twin, new Vector3(-0.06f, 1.20f, 0.30f), new Vector3(0.55f, 0.1f, 0.8f), new Vector3(0f, -1f, 0.1f), new Vector3(-0.4f, -0.35f, -0.05f), 0.25f, 0.15f), 1.0f);
                    Run(Bow(4f, 1.0f));
                    twin.LookBack = PerchTwist;
                }
                if (!clicked && PlugTimeline.In(plugAt)) { clicked = true; Sound(plugClip, plugVolume); }
                if (!shown && PlugTimeline.LetGo(plugAt))
                {
                    // 左手を戻す間も右の手首は下ろさず、二人の手首と間に渡ったケーブルを、片割れの顔と一緒に見る
                    shown = true;
                    Reach(heroineRight, WristShown(), PlugTimeline.ReturnSeconds);
                    Look(() => Vector3.Lerp(Vector3.Lerp(port(), twinJack.transform.position, 0.42f), stage.Face(), 0.24f), 1.0f);
                    Run(Zoom(pairView, 1.0f));
                }
                yield return null;
            }
            plugAt = PlugTimeline.Total;
            plug.Step(plugAt);
            yield return Read(Reunion.PlugLines);
        }

        Hold OfferGrip()
        {
            // 開いた手のひらに載せて差し出す
            return Grip(OfferFrame, new Vector3(-0.024f, -0.022f, 0.001f), new Vector3(0.9f, 0.1f, -0.4f), Vector3.down,
                ReceiveElbow, 0.3f, 0.25f, 1f);
        }

        /// <summary>差し出すジャック。向きは椅子の枠（手の置き所を、ジャックの向きに引きずられないように）</summary>
        Pose OfferFrame() { return new Pose(offer.position, ChairPose().rotation); }

        /// <summary>手が指の間に摘まんでいる所</summary>
        Vector3 Pinched(Arm arm)
        {
            HandHold now;
            if (!Now(arm, BodyOf(arm), out now)) return arm.guide.Hand.position;
            return now.PalmPoint + now.fingers.normalized * 0.05f - now.back.normalized * 0.02f;
        }

        /// <summary>腰掛けた片割れが主人公から物を受け取る・差し出す右手の、指の向き（主人公の椅子から見て）と肘を寄せる向き。前腕が横から来るので、指もその続きへ向ける</summary>
        static readonly Vector3 ReceiveFingers = new Vector3(0.95f, 0.1f, -0.05f), ReceiveElbow = new Vector3(0.25f, -0.42f, -0.12f);
        /// <summary>主人公へ手を伸ばす間、上体をひねる角。度。ケーブルを差し出す所は自分の右の脇から出すので浅い</summary>
        const float GiveTwist = -27f, OfferTwist = -22f;

        /// <summary>挿さった右の手首を、手のひらを上へ向けて目の前に見せておく形</summary>
        Hold WristShown()
        {
            return Grip(Chair, new Vector3(-0.14f, 1.075f, 0.44f), new Vector3(-0.75f, 0.05f, 0.6f), new Vector3(0.15f, -1f, -0.1f), new Vector3(0.35f, -0.4f, -0.1f), 0.3f, 0.25f);
        }

        // ---- 片割れの記憶 ------------------------------------------------------------

        IEnumerator Recalled()
        {
            At = Part.Recall;
            player.StopFacing();
            Sound(garden.Glitch, glitchVolume);
            yield return Over(0.25f, k => { if (hud != null) hud.SetFade(k); });
            Shown(false);
            if (heroine != null) heroine.SetActive(false);
            tray.gameObject.SetActive(false);
            ShowChair(false);
            offeredJack.SetActive(false);
            cable.SetActive(false);
            plugAt = -1f;
            // 記憶の庭は、場面 6 と同じ画角で始める
            if (lens != null) CutTo(wideView);
            Recalling = true;
            garden.BeginRecall();
            ImplantConsole.SetPlace(ConsolePlace.Garden);
            MusicBed.Play(MusicCue.Garden, 1f);
            yield return Wait(0.5f);
            if (voice != null) voice.Stop();
            FreeEyes();
            Sound(garden.Breath, garden.BreathVolume);
            yield return Over(0.6f, k => { if (hud != null) hud.SetFade(1f - k); });
            yield return Wait(1.2f);
            yield return Read(Reunion.RecallLines);

            // 前の晩は聞き取れなかった言葉が、今度は全部聞こえる
            const float Before = 0.7f;
            garden.RecallCall(Before, voiceSeconds);
            yield return Wait(Before);
            var line = Reunion.Voice;
            var shown = -1;
            for (var t = 0f; t < voiceSeconds; t += delta)
            {
                var n = RowType.Shown(t, voiceSeconds, line.Length);
                if (n != shown)
                {
                    shown = n;
                    if (hud != null) hud.SetSubtitle(line.Substring(0, n) + new string('　', line.Length - n), SubtitleKind.Line, false);
                }
                yield return null;
            }
            yield return Read(new[] { line });
            garden.RecallWork();
            yield return Wait(0.8f);
            yield return Read(Reunion.VoiceLines);
            garden.RecallCome();
            while (!garden.Arrived) yield return null;

            // 前の晩より先。女性の顔から影が外れ、板の化けた名が主人公の名に変わる
            Look(() => garden.WomanFace + Vector3.down * FaceDrop, 1.2f);
            yield return Wait(0.5f);
            garden.RecallBoard(GardenMemory.WomanRow, true);
            yield return Wait(0.9f);
            MusicBed.CrossFade(MusicCue.Reunion, 3f);
            Run(Over(unveilSeconds, k => garden.Lit = k));
            // 広い画角のままだと、ほほえみも口元のほくろも粗い画に残らない
            Run(Zoom(truthView, truthSeconds));
            yield return Wait(unveilSeconds * 0.6f);
            var name = Reunion.HeroineName;
            var garbled = GardenMemory.WomanRow;
            for (var n = 1; n <= name.Length; n++)
            {
                garden.RecallBoard(Resolve(garbled, name, n), n < name.Length);
                yield return Wait(0.3f);
            }
            yield return Wait(0.8f);
            yield return Read(Reunion.FaceLines);
        }

        /// <summary>化けた名の行を、頭から n 字だけ本当の名に替えた形。n が名の長さに届いたら、名だけになる</summary>
        public static string Resolve(string garbled, string name, int n)
        {
            var open = garbled.IndexOf(RowDrain.Open) + 1;
            var shut = garbled.IndexOf(RowDrain.Close);
            if (open <= 0 || shut < open) return garbled;
            var was = garbled.Substring(open, shut - open);
            var rest = n >= name.Length || n >= was.Length ? string.Empty : was.Substring(n);
            return garbled.Substring(0, open) + name.Substring(0, Mathf.Min(n, name.Length)) + rest + garbled.Substring(shut);
        }

        // ---- 見つけた家族 ------------------------------------------------------------

        IEnumerator Found()
        {
            At = Part.Found;
            // 記憶の中の主人公の顔から、隣の椅子でカップを両手に包んで見ている今の片割れの顔へ、同じ大きさのまま間を挟まずに切り替える
            garden.EndRecall();
            Recalling = false;
            ImplantConsole.SetPlace(null);
            Row(RowType.NameLength(row));
            RowShade.Under(caption);
            ShowChair(true);
            SitsAtOnce(4f);
            Drop(heroineRight, 0f);
            HoldsCup(CupInLap, 0f);
            Straight();
            Lean(0f, 0f);
            // 眉を寄せたまま笑う。笑いを重ねないと、心配している顔に見えた
            Want(ReunionDirector.WellMood, 0.35f);
            wants[GardenMemoryDirector.SmileMood] = 1f;
            Array.Copy(wants, moods, moods.Length);
            // 自分の記憶を見ている主人公を待つ間に、また目が潤んでいる
            DriesTears(0.7f);
            Weeps(0.35f, 0f);
            Shown(true);
            tray.gameObject.SetActive(true);
            twinJack.SetActive(false);
            Sit();
            // 椅子の正面から顔へ目を回させず、初めのこまから顔を映す。片割れの頭はこのこまの後で決まるので、一こま待ってから追う
            player.StopFacing();
            CutTo(foundView);
            var first = Gaze.Angles(player.Eye.position, SeatedFace() + Vector3.down * (FaceDrop * FoundLow));
            player.Yaw = first.x;
            player.Pitch = first.y;
            yield return Wait(2f * PersonMotion.Tick);
            LookFace(0.4f, FoundLow);
            yield return Wait(1.4f);

            var passing = true;
            Run(PeoplePass(() => passing));
            yield return Read(Reunion.FoundLines);
            passing = false;
            Run(Zoom(talkView, truthBack));
            LookFace(truthBack, TalkLow);
            yield return Wait(0.9f);
            yield return Read(Reunion.InviteLines, i =>
            {
                if (i == 0) Cue(Asks());
                else if (i == 1) Cue(Hears());
                else if (i == 3) Cue(Eases());
                else if (i == 4) Cue(Softens());
                else if (i == 5) Cue(TellsOfMother());
                else if (i == 6) Cue(Worries());
                else if (i == 7) Cue(Invites());
                else if (i == 8) Cue(Glad());
                // ほかのページは、前のページの身振りを続ける
            });
            Cue(null);
            Lean(0f, 0f);
            Watch(null);
            Want(GardenMemoryDirector.SmileMood, 1f);
        }

        // ---- 片割れの身振り -----------------------------------------------------------

        Thread cue;

        /// <summary>一ページに合わせた身振り。前のページの身振りが途中なら、そこでやめて移る</summary>
        void Cue(IEnumerator script)
        {
            if (cue != null) side.Remove(cue);
            cue = script != null ? Run(script) : null;
        }

        /// <summary>背の前かがみを down 度まで動かす。前のかがみの途中なら、そこから続けて動かす（前の分はやめる）</summary>
        IEnumerator Bow(float down, float seconds)
        {
            var mine = ++bowing;
            var from = bend;
            for (var t = 0f; t < seconds; t += delta)
            {
                if (mine != bowing) yield break;
                bend = Mathf.Lerp(from, down, Gaze.Ease(t / seconds));
                yield return null;
            }
            if (mine == bowing) bend = down;
        }

        /// <summary>いま動かしている前かがみと画角の番号。二つが重なると、間を往復して震える</summary>
        int bowing, zooming;

        /// <summary>片割れの右の肘を寄せる向き</summary>
        static readonly Vector3 RightElbow = new Vector3(0.3f, -0.4f, -0.1f);
        /// <summary>前へ物や手を差し出す時の、右の肘を寄せる向き。脇へ付けて後ろへ引く。外へ張ると、前腕が横を向いて手首で折れる</summary>
        static readonly Vector3 TuckedElbow = new Vector3(0.1f, -0.45f, -0.25f);

        /// <summary>右手を自分の胸に当てる。high は手のひらの高さ。立った主人公は上から見るので、座った時より高く当てる</summary>
        void HandToChest(float seconds, float high = 1.29f)
        {
            if (onSeat)
            {
                // 掛けている間は、上体をひねって前へ倒しているので、体の枠で決めると手が胸の脇に浮く
                Reach(twinRight, Grip(Breast, new Vector3(-0.01f, -0.11f, 0.14f), new Vector3(-0.85f, 0.45f, 0.15f), new Vector3(0.1f, 0.15f, 1f), RightElbow, 0.35f, 0.25f, 1f), seconds);
                return;
            }
            Reach(twinRight, Grip(Twin, new Vector3(0.0f, high, 0.17f), new Vector3(-0.85f, 0.45f, 0.15f), new Vector3(0.1f, 0.15f, 1f), RightElbow, 0.35f, 0.25f, 1f), seconds);
        }

        /// <summary>目を伏せる。戻すのは <see cref="Watch"/> に null。手元を見せると、頭まで落ちて顔が髪に隠れる</summary>
        void CastDown()
        {
            Watch(glance);
            Lean(0f, 5f);
        }

        /// <summary>伏せた目が向く所。片割れの足元から見た値</summary>
        static readonly Vector3 GlanceAt = new Vector3(0.1f, 1.12f, 0.75f);
        /// <summary>腰掛けている間、伏せた目が向く所を上げる高さ。m。立った時の高さのままだと、低い所の主人公からは髪で顔が隠れる</summary>
        const float GlanceRise = 0.2f;
        Transform glance;
        /// <summary>椅子の背の高さ。椅子の足元を見せると、頭が落ちて顔が髪に隠れる</summary>
        Transform chairBack;
        /// <summary>お茶を淹れに戻った家の戸口。目の高さ</summary>
        Transform house;
        /// <summary>お茶を淹れに家へ入る時に片割れの見る先。戸口の奥の、目の高さ</summary>
        Transform indoors;

        /// <summary>「どうだった？」。カップを膝の上で包んだまま、顔を覗き込む</summary>
        IEnumerator Asks()
        {
            Want(ReunionDirector.NoticeMood, 0.25f);
            wants[ReunionDirector.WellMood] = 0.3f;
            wants[GardenMemoryDirector.SmileMood] = 1f;
            HoldsCup(CupInLap, 0.8f);
            Run(Bow(12f, 0.9f));
            Lean(6f, 0f);
            yield break;
        }

        /// <summary>まだ思い出せないと聞く。目を伏せてから、主人公の顔へ戻す</summary>
        IEnumerator Hears()
        {
            Lean(0f, 0f);
            Want(ReunionDirector.WellMood, 0.6f);
            yield return Wait(1.0f);
            Want(ReunionDirector.WellMood, 0.95f);
            CastDown();
            Run(Bow(6f, 0.8f));
            yield return Wait(1.8f);
            Watch(null);
            Lean(0f, 0f);
        }

        /// <summary>髪の色を聞かれて答える。伏せた目を上げて背を少し起こし、ほほえみながら右手で自分の髪に触れる。左手はカップを持ったまま</summary>
        IEnumerator Eases()
        {
            Watch(null);
            Lean(0f, 0f);
            Want(GardenMemoryDirector.SmileMood, 1f);
            Run(Bow(4f, 0.7f));
            Reach(twinRight, OwnHair(), 0.9f);
            yield return Wait(2.6f);
            Reach(twinRight, Cradled(1f), 0.9f);
        }

        /// <summary>母のことを聞かれる。髪から離した手をカップへ戻し、笑いを収める</summary>
        IEnumerator Softens()
        {
            Watch(null);
            Lean(0f, 0f);
            Want(GardenMemoryDirector.SmileMood, 0.5f);
            HoldsCup(CupInLap, 0.8f);
            yield break;
        }

        /// <summary>はぐれた時のことと、今も探しに行く母の話。笑わずに眉を寄せ、途中で膝の上のカップの方へ目を伏せてから、主人公へ戻す</summary>
        IEnumerator TellsOfMother()
        {
            Watch(null);
            Lean(0f, 0f);
            Want(ReunionDirector.WellMood, 0.4f);
            wants[GardenMemoryDirector.SmileMood] = 0.15f;
            HoldsCup(CupInLap, 0.8f);
            yield return Wait(1.5f);
            Want(ReunionDirector.WellMood, 0.7f);
            CastDown();
            Run(Bow(7f, 0.9f));
            yield return Wait(2.4f);
            Watch(null);
            Lean(0f, 0f);
        }

        /// <summary>母が泣いていた話。お茶を淹れながら連絡した家の方へ一度目をやり、主人公へ戻して頭を傾ける</summary>
        IEnumerator Worries()
        {
            Lean(0f, 0f);
            Want(ReunionDirector.WellMood, 0.7f);
            HoldsCup(CupInLap, 0.8f);
            Watch(house);
            Run(Bow(3f, 0.8f));
            yield return Wait(1.6f);
            Watch(null);
            yield return Wait(0.5f);
            Lean(5f, 0f);
            wants[GardenMemoryDirector.SmileMood] = 0.25f;
        }

        /// <summary>自分の髪の先に触れる右手。体に近づけすぎると肘が畳みきれないので、頬の横の髪に触れる</summary>
        Hold OwnHair()
        {
            return Grip(TwinFace, new Vector3(0.10f, -0.106f, -0.028f), new Vector3(-0.2f, 0.9f, -0.3f), new Vector3(0.9f, 0.2f, 0.35f), new Vector3(0.3f, -0.45f, 0f), 0.4f, 0.25f, 1f);
        }

        /// <summary>「二人で出かけようよ」。背を起こして笑い、包んだカップを胸の前へ上げる</summary>
        IEnumerator Invites()
        {
            Watch(null);
            Lean(0f, 0f);
            Want(GardenMemoryDirector.SmileMood, 1f);
            Run(Bow(0f, 0.7f));
            HoldsCup(CupAtChest, 0.9f);
            yield return Wait(2.4f);
            Lean(5f, 0f);
        }

        /// <summary>行きたいと聞いて、包んだカップを顎の下まで抱き寄せて喜ぶ。広い画角なので、歯は見せずに眉を上げて顔を明るくする</summary>
        IEnumerator Glad()
        {
            Watch(null);
            Want(GardenMemoryDirector.SmileMood, 1f);
            wants[ReunionDirector.NoticeMood] = 0.4f;
            Lean(5f, 0f);
            HoldsCup(CupHugged, 0.8f);
            Run(Bow(7f, 0.6f));
            yield break;
        }

        /// <summary>
        /// 場面 4 で潜った人たちの画を、一枚ずつ一度だけ重ねて移していく。見せ終わると片割れの顔だけが残る。
        /// 途中でページを送られたら（on が false）、そこで薄れて消える
        /// </summary>
        IEnumerator PeoplePass(Func<bool> on)
        {
            if (people.Length == 0) yield break;
            var level = 0f;
            var last = people.Length * peopleSeconds - peopleBlend;
            for (var t = 0f; t < last && on() || level > 0f; t += delta)
            {
                level = Mathf.MoveTowards(level, t < last && on() ? 1f : 0f, delta / 0.5f);
                var i = Mathf.FloorToInt(t / peopleSeconds);
                var into = t - i * peopleSeconds;
                var next = Mathf.Clamp01((into - (peopleSeconds - peopleBlend)) / peopleBlend);
                var under = people[i % people.Length];
                var over = people[(i + 1) % people.Length];
                // 上の一枚が濃くなる分だけ下を薄くして、移る間も今の庭の見え方を変えない
                var a = peopleAlpha * level;
                veil.Show(0, under, a * (1f - next) / Mathf.Max(1e-3f, 1f - a * next));
                veil.Show(1, over, a * next);
                yield return null;
            }
            veil.Clear();
        }

        // ---- 出かける理由 ------------------------------------------------------------

        IEnumerator Leaves()
        {
            At = Part.Leave;
            // 自分のカップを盆へ戻した手で、主人公のカップを取って差し出す
            yield return Wait(0.35f);
            Run(Zoom(wideView, truthBack));
            Look(() => Vector3.Lerp(stage.Face(), cup.position, 0.4f), 1.0f);
            yield return PutsCupBack();
            Watch(cup);
            Reach(twinRight, CupTaken(cup, 10f), 0.6f);
            yield return Wait(0.7f);
            // カップと顔が同じ画に入る高さへ、身を起こしながら差し出す
            Grabs(cup);
            Carry(cup, Chair, CupOffered, Quaternion.identity, 1.5f, 0.09f);
            Run(Regrips());
            Run(Bow(16f, 1.5f));
            twin.LookBack = GiveTwist;
            Look(() => Vector3.Lerp(stage.Face(), cup.position, 0.5f), 1.5f);
            yield return Wait(0.6f);
            Watch(null);
            yield return Wait(1.0f);
            Want(GardenMemoryDirector.SmileMood, 1f);
            yield return Asked(Reunion.DrinkLabel);

            Reach(heroineRight, CupGrip(Chair), 0.7f);
            Look(() => Vector3.Lerp(cup.position, stage.Face(), 0.15f), 0.6f);
            yield return Wait(0.8f);
            // 受け取ったカップを胸の前で持って待つ間に、片割れも自分のカップを取る
            LetGo(twinRight);
            Run(TakesOwnCup());
            // 自分のカップばかり見ていると、盆へ屈む片割れの頭が画面の端で切れる
            Look(() => Vector3.Lerp(stage.Face(), cup.position, 0.3f), 0.8f);
            Carry(cup, Chair, new Vector3(0.05f, 0.95f, 0.36f), Quaternion.identity, 0.7f);
            yield return Wait(2.9f);
            // 顔を見合わせて、二人で一緒に飲む
            LookFace(0.9f);
            SipsTogether();
            Carry(cup, Mouth, Vector3.zero, Quaternion.identity, 0.9f);
            Reach(heroineRight, SipGrip(), 0.9f);
            yield return Wait(0.9f);
            TipsCup();
            Carry(cup, Mouth, new Vector3(0f, 0.015f, 0f), Quaternion.Euler(-34f, 0f, 0f), 0.6f);
            yield return Wait(1.4f);
            HoldsCup(CupInLap, 1.2f);
            // 飲んだカップを膝の上まで下ろして両手で包む。下ろし切る所まで目で追う
            Carry(cup, Chair, new Vector3(0.05f, 0.82f, 0.50f), Quaternion.identity, 1.3f);
            Reach(heroineRight, CupGrip(Chair), 1.2f);
            // 飲み終えて笑う片割れの顔を見てから、自分のカップへ目を落とす
            yield return Wait(0.7f);
            Reach(heroineLeft, CupCradle(), 0.8f);
            yield return Wait(0.6f);
            Look(() => cup.position + Vector3.up * 0.08f, 1.2f);
            yield return Wait(0.7f);
            var cleared = Run(ClearsCup());
            // 部屋の椅子の話はカップを見たまま、自分の目で見たいと思う所で顔を上げて、見回しを返す
            yield return Read(Reunion.LeaveLines, i =>
            {
                if (i == 1) Cue(LooksUp());
            });
            Cue(null);
            while (side.Contains(cleared)) yield return null;

            // 立ち上がって前へ回った片割れの差し出す右手を、主人公の左手が取る
            Lean(0f, 0f);
            // 寄るまでは口を閉じて笑う。広い画角で歯を見せると、暗い上唇の線だけが画素に残って髭に見える。
            // 手を取るまでは眉を上げて待ち、取った手を見て眉を寄せ、引き上げながらまた笑う。同じ顔のままだと固まって見える
            Want(GardenMemoryDirector.SmileMood, 1f);
            wants[ReunionDirector.NoticeMood] = 0.35f;
            LookFace(0.8f);
            yield return Wait(0.3f);
            yield return StandsUp();
            yield return Rounds(ChairFrame(PassAt), ChairFrame(new Vector3(-0.38f, 0f, 0.95f)));
            FaceEye();
            // 腰から身をかがめ、座った主人公と目の高さを近づけて手を差し出す。近くに立ったままだと、手と顔が縦に離れて同じ画に入らない。
            // 重ねる所は、主人公が自分の手を上から見下ろせる近さ（遠いと、伸ばした袖が手を隠す）。
            // 片割れの右肩の前へ寄せ、指を前腕の続きの向きへ出す。主人公の真ん中へ寄せると、手首が横へ折れて手が垂れて見える
            var palm = new Vector3(-0.25f, 0.96f, 0.45f);
            var give = new Vector3(0.5f, -0.15f, -0.86f);
            Reach(twinRight, Palm(palm, give, 0.1f), 0.9f);
            Run(Bow(28f, 1.0f));
            Run(Sink(KneeOffer, 1.0f));
            Look(() => Vector3.Lerp(ChairFrame(palm), stage.Face(), OfferLook), 0.9f);
            yield return Wait(1.0f);
            yield return Asked(Reunion.HandLabel);
            // 手が重なる所を、片割れの顔も入る高さで見る
            Look(() => Vector3.Lerp(ChairFrame(palm), stage.Face(), OfferLook), 0.7f);
            Reach(heroineLeft, Clasp(palm, give), 0.8f);
            yield return Wait(0.75f);
            Reach(twinRight, Held(palm, give), 0.3f);
            Want(GardenMemoryDirector.SmileMood, 1f);
            wants[ReunionDirector.WellMood] = 0.35f;
            yield return Parting();
            // 片割れのもう片方の手が、つないだ手を上から包む
            Reach(twinLeft, Cover(palm, give), 0.8f);
            yield return Wait(claspHold);
            // 片割れが寄りながらつないだ手を引き上げ、手と片割れの顔を一緒に見る
            Want(GardenMemoryDirector.SmileMood, 1f);
            // 手の向きは水平の近くに保つ。前腕が肘から上がるのに手を下へ向けたままだと、重ねた手が手首から垂れて見える
            var raised = new Vector3(-0.26f, 1.03f, 0.43f);
            Run(Steps(ChairFrame(new Vector3(-0.40f, 0f, 0.86f)), 1.2f));
            var lead = new Vector3(0.5f, -0.08f, -0.84f);
            Reach(twinRight, Held(raised, lead), 1.2f);
            Reach(twinLeft, Cover(raised, lead), 1.2f);
            Reach(heroineLeft, Clasp(raised, lead), 1.2f);
            Run(Bow(24f, 1.0f));
            Look(() => Vector3.Lerp(stage.Face(), ChairFrame(raised), 0.55f), 1.2f);
            yield return Wait(handHold);
            // 終わりに、笑っている片割れの顔だけを見る。首は傾けない（傾けると、上がった口の端が片方だけに見える）
            Look(() => stage.Face() + Vector3.down * 0.03f, closeSeconds * 0.7f);
            // 屈んだ顔は主人公の目よりわずかに下を向く。そのまま上から見ると、笑った歯の下に黒い隙間が見える
            Lean(0f, -ChinUp);
            // 広い画角のままだと顔が画面の中で小さく、笑った口と目が粗い画に残らない。歯の見える大きさまで寄ってから、満面の笑みになる
            Run(Beams(closeSeconds * 0.5f));
            Weeps(0.8f, 0f);
            yield return Zoom(closeView, closeSeconds);
            yield return Wait(closeHold);
        }

        /// <summary>after 秒の後に、歯を見せて笑う</summary>
        IEnumerator Beams(float after)
        {
            yield return Wait(after);
            Want(JoyMood, 1f);
        }

        Camera lens;
        float wideView;

        /// <summary>画が切り替わる所で、画角を一度に替える。変えている途中の画角はやめる</summary>
        void CutTo(float view)
        {
            zooming++;
            if (lens != null) lens.fieldOfView = view;
        }

        /// <summary>画角を view 度まで変える。変えている途中で呼べば、そこから続ける。初めて呼んだ時の画角を、戻す先（<see cref="wideView"/>）として覚える</summary>
        IEnumerator Zoom(float view, float seconds)
        {
            if (lens == null)
            {
                lens = player.Eye.GetComponent<Camera>();
                if (lens == null) yield break;
                wideView = lens.fieldOfView;
            }
            var mine = ++zooming;
            var from = lens.fieldOfView;
            for (var t = 0f; t < seconds; t += delta)
            {
                if (mine != zooming) yield break;
                lens.fieldOfView = Mathf.Lerp(from, view, Gaze.Ease(t / seconds));
                yield return null;
            }
            if (mine == zooming) lens.fieldOfView = view;
        }

        /// <summary>
        /// 座って顔を見上げる時に、狙いを顔から下げる長さ（<see cref="GardenMemoryDirector.SeatedDrop"/>）。
        /// 画角を狭めている間は、顔が画面の同じ高さに残るように縮める
        /// </summary>
        float FaceDrop
        {
            get
            {
                var k = lens != null ? Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Tan(wideView * 0.5f * Mathf.Deg2Rad) : 1f;
                return GardenMemoryDirector.SeatedDrop * k;
            }
        }

        /// <summary>片割れの膝を曲げて、腰を down m まで落とす</summary>
        IEnumerator Sink(float down, float seconds)
        {
            var from = sink;
            return Over(seconds, k => sink = Mathf.Lerp(from, down, k));
        }

        /// <summary>手を差し出す時に落とす腰。m。深く落とすと、背を立てたまま膝だけを折った中腰に見える。高さの差は主に前かがみで吸う</summary>
        const float KneeOffer = 0.07f;

        /// <summary>差し出された手を見る所。手のひら（0）から片割れの顔（1）までの割合。低いと、片割れの額が画面の上で切れる</summary>
        const float OfferLook = 0.44f;

        /// <summary>最後に顔を寄せて見る間、片割れが顎を上げる角。度</summary>
        const float ChinUp = 2f;

        /// <summary>片割れの顔へ目を上げてから、見回しを返す</summary>
        IEnumerator LooksUp()
        {
            Lean(6f, 0f);
            LookFace(1.1f);
            yield return Wait(1.1f);
            FreeEyes();
        }

        /// <summary>冒頭の回想で離れた手を、つないだ手に重ねて見せる。つないだ所から離れるまでを回想と同じ刻みで流し、離れた所で止めて、今の手へ戻す</summary>
        IEnumerator Parting()
        {
            if (parting.Length == 0) yield break;
            Sound(garden.Glitch, glitchVolume);
            yield return Over(partFlash.x, k => veil.Show(0, parting[0], k));
            var last = (parting.Length - 1) / PrologueBeats.Fps;
            for (var t = -partFlash.y; t < last + partFlash.z; t += delta)
            {
                veil.Show(0, parting[Mathf.Clamp(Mathf.FloorToInt(t * PrologueBeats.Fps), 0, parting.Length - 1)], 1f);
                yield return null;
            }
            if (voice != null) voice.Stop();
            yield return Over(partFlash.w, k => veil.Show(0, parting[parting.Length - 1], 1f - k));
            veil.Clear();
        }

        /// <summary>体の向きを変えずに、to まで半歩寄る・下がる</summary>
        IEnumerator Steps(Vector3 to, float seconds)
        {
            var from = twin.transform.position;
            to.y = from.y;
            twin.KeepFacing = true;
            yield return Over(seconds, k => twin.transform.position = Vector3.Lerp(from, to, k));
            yield return Wait(2f * PersonMotion.Tick);
            twin.KeepFacing = false;
        }

        /// <summary>片割れが差し出す手の甲の向き。手のひらを上へ向ける</summary>
        static readonly Vector3 PalmBack = new Vector3(0f, -1f, 0.1f);

        /// <summary>片割れが差し出す手。手のひらを上へ向けて開く。curl で握る</summary>
        Hold Palm(Vector3 at, Vector3 fingers, float curl)
        {
            return Grip(Chair, at, fingers, PalmBack, TuckedElbow, curl, curl * 0.8f, 1f);
        }

        /// <summary>重ねられた手を握り返す片割れの手。親指を主人公の手の甲へ回して掛ける</summary>
        Hold Held(Vector3 at, Vector3 fingers)
        {
            var hold = Palm(at, fingers, 0.95f);
            hold.wrap = 1f;
            hold.thumb = new Vector3(0.35f, 0.9f, 0.3f);
            hold.tip = new Vector3(-0.6f, 0.6f, 0.5f);
            return hold;
        }

        /// <summary>
        /// つないだ手（<see cref="Held"/> と <see cref="Clasp"/>）を上から包む、片割れの左手。主人公の手の甲から手首へ斜めに掛け、指先を袖口へ載せる。
        /// 手の甲だけに載せると、下から握り返す右手の指と互い違いに並び、三つの手が一つの塊に見える。黒い袖の上なら指の形が残る
        /// </summary>
        Hold Cover(Vector3 palm, Vector3 give)
        {
            give = give.normalized;
            var up = -Vector3.ProjectOnPlane(PalmBack, give).normalized;
            var across = Vector3.Cross(up, give);
            if (across.x < 0f) across = -across;
            return Grip(Chair, palm + up * 0.055f - across * 0.01f, -across * 0.85f + give * 0.5f, up, new Vector3(-0.4f, -0.35f, -0.2f), 0.4f, 0.25f, 1f);
        }

        /// <summary>
        /// 片割れが差し出した手（手のひらの真ん中 palm、指の向き give）を取る、主人公の左手。手のひらどうしを合わせ、指を片割れの手の幅の向きへ渡す。
        /// 指どうしを向かい合わせて重ねると、片割れの手が主人公の手と袖の陰に隠れる。
        /// 二人の指がそれぞれ相手の手の縁を外から回るように、指の付け根の分だけずらす。ずらさないと、曲げた指が相手の手の甲を突き抜ける
        /// </summary>
        Hold Clasp(Vector3 palm, Vector3 give)
        {
            const float Turn = 25f * Mathf.Deg2Rad;
            give = give.normalized;
            var up = -Vector3.ProjectOnPlane(PalmBack, give).normalized;
            var across = Vector3.Cross(up, give);
            if (across.x < 0f) across = -across;
            var fingers = across * Mathf.Cos(Turn) - give * Mathf.Sin(Turn);
            var hold = Grip(Chair, palm + up * 0.006f - give * 0.03f + fingers * 0.02f, fingers, up, new Vector3(-0.9f, -0.65f, 0f), 0.5f, 0.2f);
            hold.wrap = 1f;
            // 親指は人差し指へ添える
            hold.thumb = new Vector3(0.35f, 0.35f, 0.85f);
            hold.tip = new Vector3(0.1f, 0.35f, 0.93f);
            return hold;
        }

        /// <summary>
        /// 口元のカップを持つ手。手首をカップの右の下へ落とし、指を上へ向けて脇を包む。
        /// 横から包む形（<see cref="CupGrip"/>）のまま口元へ運ぶと、手首と前腕が目のすぐ前に来て、大きく崩れて映る
        /// </summary>
        Hold SipGrip()
        {
            // 手のひらはカップの底の近くに当てる。脇の真ん中に当てると、上を向いた指の先が縁を越えて曲がり、茶の中へ入る
            var hold = Grip(() => PoseOf(cup), new Vector3(0.050f, -0.030f, 0.004f), new Vector3(-0.3f, 0.75f, 0.55f), new Vector3(1f, 0.25f, 0.2f),
                new Vector3(0.35f, -0.5f, 0.05f), 0.45f, 0.2f);
            // 親指は、カップの丸みに沿って手前の脇を外から回す
            hold.wrap = 1f;
            hold.thumb = new Vector3(0.85f, 0.3f, 0.35f);
            hold.tip = new Vector3(0.6f, 0.75f, 0.2f);
            return hold;
        }

        /// <summary>カップの脇を手のひらで包む。frame は持つ人の枠（右手の側へ手を当てる）</summary>
        Hold CupGrip(Func<Pose> frame) { return CupSide(frame, 1f, new Vector3(0.35f, -0.4f, -0.1f)); }

        /// <summary>膝の上のカップに添える、主人公の左手</summary>
        Hold CupCradle() { return CupSide(Chair, -1f, new Vector3(-0.35f, -0.4f, -0.1f)); }

        /// <summary>
        /// 盆のカップを、屈んだ上から取る片割れの右手。人差し指と中指を主人公の側の脇に、親指を自分の側の縁の下に当てて挟む。
        /// 指の向きは、屈んで下ろした前腕から手首が 35 度より折れない所にする。指は盆より下へ出ない
        /// </summary>
        Hold CupTaken(Transform item, float turn)
        {
            return CupHeld(item, turn, ReceiveElbow, new Vector3(0.065f, 0.066f, -0.006f), new Vector3(-0.08f, -0.28f, 0.49f), new Vector3(0.49f, 0.19f, 0.49f), 0.48f,
                new Vector3(-0.19f, 0.63f, 0.2f), new Vector3(-0.5f, 0.42f, 0.61f));
        }

        /// <summary>
        /// 運んで差し出す片割れの右手。手のひらを胴の脇に付け、人差し指を主人公の側の胴へ、残りの指を底へ回し、親指を自分の側の胴に沿わせる。
        /// 取っ手は主人公の側へ空ける。<see cref="CupTaken"/> のまま差し出すと、手のひらが浮いて、上からつまんで見える。
        /// 主人公の持ち方（<see cref="CupSide"/>）だと、片割れの手では親指が縁を越えて茶に入る
        /// </summary>
        Hold CupServed()
        {
            return CupHeld(cup, ServeTurn, TuckedElbow, new Vector3(0.043f, 0.011f, 0.002f), new Vector3(-0.22f, -0.2f, 0.97f), new Vector3(1f, -0.29f, 0f), 0.6f,
                new Vector3(-0.77f, 0.93f, 0.14f), new Vector3(-0.42f, 0.6f, 0.15f));
        }

        /// <summary>片割れの右手で item を持つ。turn は体の向きから手の枠を回す角。度</summary>
        Hold CupHeld(Transform item, float turn, Vector3 elbow, Vector3 palm, Vector3 fingers, Vector3 back, float curl, Vector3 thumb, Vector3 tip)
        {
            var hold = Grip(() => new Pose(item.position, Twin().rotation * Quaternion.Euler(0f, turn, 0f)), palm, fingers, back, elbow, curl, 0.2f, 1f);
            hold.wrap = 1f;
            hold.thumb = thumb;
            hold.tip = tip;
            return hold;
        }

        /// <summary>カップが盆から離れた後、起き上がる間に、上から挟んだ手を胴の脇へ回す</summary>
        IEnumerator Regrips()
        {
            yield return Wait(0.15f);
            Reach(twinRight, CupServed(), 0.8f);
        }

        /// <summary>カップを差し出す手の枠を、体の向きから主人公の方へ回す角。度</summary>
        const float ServeTurn = -35f;

        Hold CupSide(Func<Pose> frame, float side, Vector3 pole)
        {
            var hold = Grip(() => new Pose(cup.position, frame().rotation), new Vector3(side * 0.052f, 0.022f, -0.005f), new Vector3(-side * 0.45f, 0.05f, 0.9f), new Vector3(side, 0f, 0.35f),
                pole, 0.75f, 0.2f);
            // 親指は縁より下で、手前の脇に沿わせる
            hold.wrap = 1f;
            hold.thumb = new Vector3(-0.05f, 0.75f, 0.65f);
            hold.tip = new Vector3(-0.2f, 0.95f, 0.25f);
            return hold;
        }

        // ---- 字と操作 ---------------------------------------------------------------

        /// <summary>一ページずつ出し、E で送る。片割れの台詞の間は口を動かす。shown は出したページの番号を受け取る</summary>
        IEnumerator Read(string[] lines, Action<int> shown = null)
        {
            for (var i = 0; i < lines.Length; i++)
            {
                Line = lines[i];
                Reading = true;
                if (hud != null) hud.SetSubtitle(Line, SubtitleKind.Line, true);
                ConsoleLog.Said(Line);
                talk = 0f;
                var who = Speech.Who(Line);
                if (!Recalling && who == GardenMemory.TwinName) twin.Speak(Mathf.Min(talkMost, Line.Length * perLetter));
                else twin.Hush();
                // 主人公の話を聞いてうなずく。覚えていないと言われた所（名を呼ぶ段）ではうなずかない
                if (!Recalling && who == Reunion.HeroineName && At != Part.Name) twin.Nod(Mathf.Min(2.4f, Line.Length * perLetter * 0.5f), 1);
                if (shown != null) shown(i);
                // 前のページを送った E で続けて送らない
                pressed = false;
                yield return null;
                while (!Take()) yield return null;
            }
            Reading = false;
            Line = null;
            talk = 0f;
            twin.Hush();
            if (hud != null) hud.SetSubtitle(null);
        }

        /// <summary>操作の案内を出し、E を待つ</summary>
        IEnumerator Asked(string label)
        {
            Ask(label);
            pressed = false;
            yield return null;
            while (!Take()) yield return null;
            Ask(null);
        }

        void Ask(string label)
        {
            if (label == Asking) return;
            Asking = label;
            if (hud != null) hud.SetPrompt(label != null ? HudView.Prompt(label) : null);
        }

        void Sound(AudioClip clip, float volume)
        {
            if (voice == null || clip == null || !Application.isPlaying) return;
            voice.clip = clip;
            voice.volume = volume;
            voice.time = 0f;
            voice.Play();
        }

        // ---- 目 --------------------------------------------------------------------

        Transform focus;
        Func<Vector3> lookAt;

        /// <summary>見回しを預かり、at の返す所を追う</summary>
        void Look(Func<Vector3> at, float seconds)
        {
            lookAt = at;
            focus.position = at();
            player.HoldLook(this);
            player.HoldMove(this);
            player.Follow(focus, Vector3.zero, seconds);
        }

        /// <summary>片割れの顔を見る。椅子に座ってからは、見上げた顔が画面の上の三分の一に来るように狙いを下げる（<see cref="GardenMemoryDirector.SeatedDrop"/>）。low はその下げる長さの倍率</summary>
        void LookFace(float seconds, float low = 1f)
        {
            var seated = heroine != null && heroine.activeSelf;
            Look(() => stage.Face() + Vector3.down * (seated ? FaceDrop * low : 0f), seconds);
        }

        /// <summary>見回しを返す</summary>
        void FreeEyes()
        {
            lookAt = null;
            player.StopFacing();
            player.FreeLook(this);
        }

        // ---- 片割れの体 --------------------------------------------------------------

        float cheek;
        float bend;
        /// <summary>膝を曲げて落とす腰。m。前かがみで落とす分（<see cref="KneeDrop"/>）に加わる</summary>
        float sink;
        float twinYaw;
        bool facesEye = true;
        bool leading;

        /// <summary>いつもプレイヤーの目の方を向く</summary>
        void FaceEye() { facesEye = true; leading = false; }

        void Face(float yaw) { facesEye = false; leading = false; twinYaw = yaw; }

        void Turn(float dt)
        {
            if (twin == null || Recalling) return;
            twin.Pose(cheek > 0f ? ReunionDirector.CheekPose : -1, cheek);
            if (leading) return;
            var want = twinYaw;
            if (facesEye)
            {
                var to = Flat(player.Eye.position - twin.transform.position);
                if (to.sqrMagnitude < 1e-6f) return;
                want = Bearing(to);
            }
            Swing(want, dt);
        }

        /// <summary>いま回っている速さ。度/秒</summary>
        float spin;

        /// <summary>片割れの体を yaw の方へ一フレーム分だけ回す。回り始めと止まり際はゆるめる</summary>
        void Swing(float yaw, float dt)
        {
            if (dt <= 0f) return;
            var now = Mathf.SmoothDampAngle(twin.transform.eulerAngles.y, yaw, ref spin, turnEase, turnMost, dt);
            twin.transform.rotation = Quaternion.Euler(0f, now, 0f);
        }

        /// <summary>歩き出す前に、その場で行き先の方へ向き直っておく残り。度。これより大きくずれたまま歩き出すと、足が横へ滑る</summary>
        const float TurnFirst = 40f;

        /// <summary>片割れの目を向ける先。null ならプレイヤーの目</summary>
        void Watch(Transform at)
        {
            watching = at != null ? at : player.Eye;
            // 腰掛けている間は、下がった頭の分だけずらした所を渡す（Aims）
            if (perch <= 0f) twin.Watch(watching);
            else Aims();
        }

        /// <summary>
        /// 点を順に通って歩く。端で速さを上げ下げし、角は丸めて通る。体は進む向きへ向く。後ろや横の点へは、その場で向き直ってから歩き出す
        /// </summary>
        IEnumerator Go(float speed, params Vector3[] points)
        {
            var path = new List<Vector3> { twin.transform.position };
            path.AddRange(points);
            var length = 0f;
            for (var i = 1; i < path.Count; i++) length += Flat(path[i] - path[i - 1]).magnitude;
            if (length < 1e-3f) yield break;
            const float Ramp = 0.45f;
            var ramp = Mathf.Min(Ramp, length / speed);
            var total = length / speed + ramp;
            leading = true;
            var first = Bearing(Flat(Along(path, Mathf.Min(length, 0.15f), length) - path[0]));
            while (Mathf.Abs(Mathf.DeltaAngle(twin.transform.eulerAngles.y, first)) > TurnFirst)
            {
                Swing(first, delta);
                yield return null;
            }
            for (var t = 0f; t < total; t += delta)
            {
                // 速さを台形に上げ下げした時の、進んだ長さ
                var gone = t < ramp ? 0.5f * speed * t * t / ramp
                    : t > total - ramp ? length - 0.5f * speed * (total - t) * (total - t) / ramp
                    : speed * (t - ramp * 0.5f);
                var at = Along(path, gone, length);
                var ahead = Flat(Along(path, Mathf.Min(length, gone + 0.15f), length) - Along(path, Mathf.Max(0f, gone - 0.05f), length));
                twin.transform.position = at;
                if (ahead.sqrMagnitude > 1e-6f) Swing(Bearing(ahead), delta);
                yield return null;
            }
            twin.transform.position = path[path.Count - 1];
            leading = false;
            twinYaw = twin.transform.eulerAngles.y;
            facesEye = false;
        }

        /// <summary>道 path の、頭から gone 進んだ所。角は前後の点と均して丸める</summary>
        static Vector3 Along(List<Vector3> path, float gone, float length)
        {
            var round = Mathf.Min(0.3f, Mathf.Min(gone, length - gone));
            return (At_(path, gone - round) + At_(path, gone) * 2f + At_(path, gone + round)) * 0.25f;
        }

        static Vector3 At_(List<Vector3> path, float gone)
        {
            for (var i = 1; i < path.Count; i++)
            {
                var span = Flat(path[i] - path[i - 1]).magnitude;
                if (gone <= span || i == path.Count - 1) return Vector3.Lerp(path[i - 1], path[i], span > 0f ? gone / span : 1f);
                gone -= span;
            }
            return path[path.Count - 1];
        }

        Renderer[] twinSkins;
        bool[] twinSeen;

        /// <summary>片割れを見せる・伏せる。動きは止めない（起こし直すと立ちの形の頭から流れ直す）</summary>
        void Shown(bool on)
        {
            if (twinSkins == null)
            {
                twinSkins = twin.GetComponentsInChildren<Renderer>(true);
                twinSeen = Array.ConvertAll(twinSkins, r => r.enabled);
            }
            for (var i = 0; i < twinSkins.Length; i++)
                if (twinSkins[i] != null) twinSkins[i].enabled = on && twinSeen[i];
            if (faceLight != null) faceLight.enabled = on;
        }

        // ---- 口と表情 ---------------------------------------------------------------

        /// <summary>満面の笑み。目を細めて口角を大きく上げ、上の歯を見せる。片割れが行きたいと聞いた所と、手を取る所で使う</summary>
        public const int JoyMood = GardenMemoryDirector.SmileMood + 1;

        const int Moods = CryMood + 1;
        readonly float[] moods = new float[Moods];
        readonly float[] wants = new float[Moods];
        float talk;
        float talkClock;
        /// <summary>一言の間に口を開く回数</summary>
        float beats;
        float roll, bow, rollGoal, bowGoal;

        /// <summary>表情を mood だけにする</summary>
        void Want(int mood, float weight)
        {
            Array.Clear(wants, 0, wants.Length);
            wants[mood] = weight;
        }

        void Lean(float side, float down) { rollGoal = side; bowGoal = down; }

        void Mouthing(float seconds, float count)
        {
            talk = seconds;
            talkClock = 0f;
            beats = count;
        }

        /// <summary>息を呑んで開いた口（0〜1）</summary>
        float gasp;

        void Speak(float dt)
        {
            if (twin == null || Recalling) return;
            var step = moodSeconds > 0f ? dt / moodSeconds : 1f;
            for (var i = 0; i < Moods; i++)
            {
                if (i == ReunionDirector.SpeakMood) continue;
                moods[i] = Mathf.MoveTowards(moods[i], wants[i], step);
                twin.Mood(i, Gaze.Ease(moods[i]) * (i == CryMood ? Trembling() : 1f));
            }
            roll = Mathf.MoveTowards(roll, rollGoal, 10f * dt);
            bow = Mathf.MoveTowards(bow, bowGoal, 10f * dt);
            twin.Lean(roll, bow);
            twin.Eyes(1f);
            WeepStep(dt);
            var open = mouthOpen * gasp;
            if (talkClock < talk)
            {
                talkClock += dt;
                var tick = Mathf.Floor(talkClock * PersonMotion.Fps);
                open = Mathf.Max(open, mouthOpen * Mathf.Abs(Mathf.Sin(tick / (PersonMotion.Fps * talk) * Mathf.PI * beats)));
            }
            // 満面の笑みの口は、上唇を下げる形（SpeakMood）を重ねない。重ねると、見せたい上の歯が隠れる
            var smile = Mathf.Max(joyOpen * Gaze.Ease(moods[JoyMood]), smileOpen * Gaze.Ease(moods[GardenMemoryDirector.SmileMood]));
            twin.Jaw(Mathf.Max(open, smile));
            twin.Mood(ReunionDirector.SpeakMood, Mathf.Clamp01(Mathf.Max(open, twin.TalkOpen) / Mathf.Max(0.1f, mouthOpen)));
        }

        // ---- 枠 --------------------------------------------------------------------

        static Pose PoseOf(Transform t) { return new Pose(t.position, t.rotation); }

        static Pose World() { return Pose.identity; }

        /// <summary>片割れの、いま映っているこまの置き場。+z が体の前、+x が見た目の右。腰掛けている間は、腰と一緒に後ろの下へ移る</summary>
        Pose Twin()
        {
            var body = twin.Body != null ? twin.Body : twin.transform;
            return new Pose(new Vector3(body.position.x, twin.transform.position.y, body.position.z) + Perched, Quaternion.Euler(0f, body.eulerAngles.y, 0f));
        }

        /// <summary>片割れの手首のジャックの受け口。手首は腕を寄せた後に決まるので、これに付く持ち物は腕の後に動かす（<see cref="Late"/>）</summary>
        Pose TwinWrist()
        {
            var port = twinJack.GetComponentInParent<SkinPoint>(true);
            if (port != null) port.Follow();
            return PoseOf(twinJack.transform);
        }

        /// <summary>椅子の足元。+z が座った体の前</summary>
        Pose ChairPose() { return new Pose(ChairAt, Quaternion.Euler(0f, garden.HostSeat.eulerAngles.y, 0f)); }

        Pose Chair() { return ChairPose(); }

        Vector3 ChairFrame(Vector3 local)
        {
            var c = ChairPose();
            return c.position + c.rotation * local;
        }

        /// <summary>主人公の口元</summary>
        Pose Mouth()
        {
            var eye = player.Eye;
            return new Pose(eye.position + eye.rotation * new Vector3(0.01f, -0.145f, 0.165f), eye.rotation);
        }

        /// <summary>巻いたケーブルの真ん中。向きは椅子の枠（手の置き所を、束の傾きに引きずられないように）</summary>
        Pose CoilFrame() { return new Pose(coil.position, ChairPose().rotation); }

        // ---- 持ち物 -----------------------------------------------------------------

        sealed class Thing
        {
            public Transform item;
            public Func<Pose> from, to;
            public Pose at, into;
            public float clock, seconds, lift;
            /// <summary>片割れの手にあるか。こまの頭でだけ動かす</summary>
            public bool ticked;
            /// <summary>片割れの手首に付くか。左腕を寄せた後で動かす</summary>
            public bool wrist;
            /// <summary>片割れの口元に付くか。頭を置いた後で、手を寄せる前に動かす</summary>
            public bool face;
        }

        readonly List<Thing> things = new List<Thing>();

        /// <summary>item を、いまの所から frame の枠の at・turn へ seconds 秒かけて運び、そこに付けておく。lift は途中で持ち上げる高さ</summary>
        void Carry(Transform item, Func<Pose> frame, Vector3 at, Quaternion turn, float seconds, float lift = 0f)
        {
            var was = things.Find(t => t.item == item);
            if (was != null) things.Remove(was);
            var thing = new Thing { item = item, to = frame, into = new Pose(at, turn), seconds = seconds, lift = lift };
            // 動いている枠から離れる間、元の枠と一緒に動きながら移る
            thing.from = was != null ? was.to : (Func<Pose>)World;
            var f = thing.from();
            var back = Quaternion.Inverse(f.rotation);
            thing.at = new Pose(back * (item.position - f.position), back * item.rotation);
            thing.ticked = Bodily(frame) || Bodily(thing.from);
            thing.face = frame == (Func<Pose>)TwinFace || thing.from == (Func<Pose>)TwinFace;
            thing.wrist = frame == (Func<Pose>)TwinWrist;
            things.Add(thing);
            if (seconds <= 0f) Place(thing);
        }

        /// <summary>片割れが item を手に取る。ここからは片割れの手と同じこまで動く</summary>
        void Grabs(Transform item)
        {
            var f = Twin();
            var back = Quaternion.Inverse(f.rotation);
            Carry(item, Twin, back * (item.position - f.position), back * item.rotation, 0f);
        }

        /// <summary>片割れの体に付いて動く枠か</summary>
        bool Bodily(Func<Pose> frame) { return frame == (Func<Pose>)Twin || frame == (Func<Pose>)Torso || frame == (Func<Pose>)TwinFace; }

        static Pose Into(Pose frame, Pose local)
        {
            return new Pose(frame.position + frame.rotation * local.position, frame.rotation * local.rotation);
        }

        static void Place(Thing t)
        {
            var goal = Into(t.to(), t.into);
            if (t.seconds > 0f && t.clock < t.seconds)
            {
                var start = Into(t.from(), t.at);
                var k = Gaze.Ease(t.clock / t.seconds);
                goal = new Pose(Vector3.Lerp(start.position, goal.position, k) + Vector3.up * (t.lift * Mathf.Sin(k * Mathf.PI)), Quaternion.Slerp(start.rotation, goal.rotation, k));
            }
            t.item.SetPositionAndRotation(goal.position, goal.rotation);
        }

        // ---- 手 --------------------------------------------------------------------

        /// <summary>手の置き所。枠 frame から見た値</summary>
        struct Hold
        {
            public Func<Pose> frame;
            public Vector3 palm, fingers, back, pole;
            public float curl, grip, open, wrap;
            public Vector3 thumb, tip;

            public HandHold World(Quaternion body)
            {
                var f = frame();
                var hold = HandHold.Palm(f.position + f.rotation * palm, f.rotation * fingers, f.rotation * back, body * pole, curl, grip);
                hold.open = open;
                hold.wrap = wrap;
                hold.thumb = thumb;
                hold.tip = tip;
                return hold;
            }
        }

        /// <summary>palm は手のひらの真ん中、fingers は指の向き、back は甲の向き（枠から見て）。pole は肘を寄せる向き（体から見て、肩から）。open は、動きの付けた指の曲がりを伸ばしてから曲げる強さ</summary>
        static Hold Grip(Func<Pose> frame, Vector3 palm, Vector3 fingers, Vector3 back, Vector3 pole, float curl, float grip, float open = 0f)
        {
            return new Hold { frame = frame, palm = palm, fingers = fingers, back = back, pole = pole, curl = curl, grip = grip, open = open };
        }

        sealed class Arm
        {
            public readonly HandGuide guide;
            public readonly bool twins;
            public Hold from, to;
            public float weight, weightFrom, weightTo;
            public float clock, seconds;
            public bool moving;
            /// <summary>置き所の手のひらの真ん中と、寄せた手の手のひらの真ん中の隔たり。m。添えきっていなければ 0</summary>
            public float miss;
            /// <summary>一こまで回る角を抑えていて、まだ追いついていない</summary>
            public bool late;

            public Arm(HandGuide guide, bool twins) { this.guide = guide; this.twins = twins; }

            public float K { get { return seconds > 0f ? Gaze.Ease(Mathf.Clamp01(clock / seconds)) : 1f; } }
        }

        Arm twinRight, twinLeft, heroineRight, heroineLeft;
        LongSkirt skirt;

        /// <summary>手を置き所へ運ぶ</summary>
        void Reach(Arm arm, Hold to, float seconds)
        {
            if (arm == null) return;
            arm.from = arm.weight > 0f ? Caught(arm, to.frame) : to;
            arm.moving = arm.weight > 0f;
            arm.to = to;
            arm.weightFrom = arm.weight;
            arm.weightTo = 1f;
            arm.clock = 0f;
            arm.seconds = seconds;
            if (seconds <= 0f) arm.weight = 1f;
        }

        /// <summary>手を動きの置いた形へ戻す。腰掛けている片割れの手は膝の上へ戻す</summary>
        void Drop(Arm arm, float seconds)
        {
            if (arm == null) return;
            // 腰掛けている片割れの空いた手は、膝の上に置く
            if (arm.twins && onSeat)
            {
                Reach(arm, LapRest(arm == twinRight ? 1f : -1f), seconds);
                return;
            }
            if (arm.weight > 0f) arm.to = Caught(arm, arm.to.frame);
            arm.from = arm.to;
            arm.moving = false;
            arm.weightFrom = arm.weight;
            arm.weightTo = 0f;
            arm.clock = 0f;
            arm.seconds = seconds;
            if (seconds <= 0f) arm.weight = 0f;
        }

        /// <summary>
        /// 手の今の置き所。運び終えていればそのまま、運んでいる途中なら、枠 frame から見た途中の形。
        /// 台詞を早く送ると、前の身振りの途中で次の身振りへ移る。途中の形から移らないと、手が前の行き先へ飛ぶ
        /// </summary>
        Hold Caught(Arm arm, Func<Pose> frame)
        {
            HandHold now;
            if (!arm.moving || arm.K >= 1f || !Now(arm, BodyOf(arm), out now)) return arm.to;
            return Seen(now, frame, BodyOf(arm));
        }

        Quaternion BodyOf(Arm arm) { return arm.twins ? Twin().rotation : Chair().rotation; }

        /// <summary>世界の手の置き所 now を、枠 frame から見た値に直す</summary>
        static Hold Seen(HandHold now, Func<Pose> frame, Quaternion body)
        {
            var f = frame();
            var back = Quaternion.Inverse(f.rotation);
            return new Hold
            {
                frame = frame,
                palm = back * (now.PalmPoint - f.position),
                fingers = back * now.fingers,
                back = back * now.back,
                pole = Quaternion.Inverse(body) * now.pole,
                curl = now.curl, grip = now.grip, open = now.open, wrap = now.wrap, thumb = now.thumb, tip = now.tip,
            };
        }

        /// <summary>手が物を離す。離した所に残ってから次へ移る。離さないと、手の移り始めが、持って行かれる物に付いて行く</summary>
        void LetGo(Arm arm)
        {
            HandHold now;
            if (arm == null || !Now(arm, BodyOf(arm), out now)) return;
            arm.to = Seen(now, World, BodyOf(arm));
            arm.moving = false;
        }

        /// <summary>手の今の形を、これから動く物の枠 frame に付け直す。付け直さないと、物が先に進んで手から離れる</summary>
        void Clings(Arm arm, Func<Pose> frame)
        {
            HandHold now;
            if (arm == null || !Now(arm, BodyOf(arm), out now)) return;
            arm.to = Seen(now, frame, BodyOf(arm));
            arm.moving = false;
        }

        /// <summary>かがみと腕の動きの続きを切る。画が切り替わって、離れた形へ一度に移る時に呼ぶ</summary>
        void Straight()
        {
            stretch = stoop = stoopSpeed = 0f;
            foreach (var a in new[] { twinRight, twinLeft })
                if (a != null) a.guide.Forget();
            if (skirt != null) skirt.Fresh();
        }

        /// <summary>片割れの腕が一こまで大きく跳ばないように抑える。寄せていない腕は、抑えた分を取り戻したら動きに任せる</summary>
        void Calm(Arm arm, int n)
        {
            if (arm.weight <= 0f && !arm.late)
            {
                arm.guide.Forget();
                return;
            }
            arm.late = !arm.guide.Calm(Quaternion.Euler(0f, twin.Body.eulerAngles.y, 0f), UpperMost * n, LowerMost * n, HandMost * n);
        }

        void Bend(Arm arm, Quaternion body)
        {
            if (arm == null) return;
            arm.miss = 0f;
            HandHold hold;
            if (!Now(arm, body, out hold))
            {
                if (arm.twins) Calm(arm, twinSpan);
                return;
            }
            arm.guide.Apply(hold, arm.weight);
            if (arm.twins) Calm(arm, twinSpan);
            if (arm.weight < 1f || arm.K < 1f) return;
            Vector3 palm, fingers, back;
            arm.guide.Read(out palm, out fingers, out back);
            arm.miss = Vector3.Distance(palm, hold.PalmPoint);
        }

        /// <summary>今の手の置き所と、寄せる強さ。寄せていなければ false</summary>
        static bool Now(Arm arm, Quaternion body, out HandHold hold)
        {
            hold = default(HandHold);
            if (arm == null || arm.guide == null) return false;
            var k = arm.K;
            arm.weight = Mathf.Lerp(arm.weightFrom, arm.weightTo, k);
            if (arm.weight <= 0f || arm.to.frame == null) return false;
            hold = arm.to.World(body);
            if (arm.moving && k < 1f) hold = HandHold.Lerp(arm.from.World(body), hold, k);
            return true;
        }

        /// <summary>添えた手と置き所の隔たり（m）。片割れの右・左、主人公の右・左の順。確認の道具が読む</summary>
        public Vector4 Misses
        {
            get
            {
                return new Vector4(twinRight != null ? twinRight.miss : 0f, twinLeft != null ? twinLeft.miss : 0f,
                    heroineRight != null ? heroineRight.miss : 0f, heroineLeft != null ? heroineLeft.miss : 0f);
            }
        }

        /// <summary>手が置き所へ届くのに要る前かがみ。度</summary>
        float stretch;
        /// <summary>今の前かがみと、その速さ。度と度/秒。演出の角（<see cref="bend"/>）と <see cref="stretch"/> の大きい方へ、ゆるやかに追いつく</summary>
        float stoop, stoopSpeed;
        /// <summary>前のこまの、かがむ前の背の傾き。度</summary>
        float tiltWas;
        /// <summary>追いつくまでのおおよその秒と、速さの上限。度/秒。速いと、背がばねのように跳ねて見える</summary>
        const float StoopEase = 0.24f, StoopSpeed = 85f;
        /// <summary>要る角がこれより小さく減っただけなら、かがみを戻さない。立ったままの小さな揺れで背が前後しないように。度</summary>
        const float StretchKeep = 4f;
        /// <summary>今、歩く腕の振りを弱めている割合と、弱めきった割合（<see cref="HandGuide.Soften"/>）</summary>
        float softness;
        const float SwingLess = 0.5f;
        /// <summary>前かがみの角のうち、空いた腕を真下へ戻す割合</summary>
        const float HangShare = 0.9f;
        /// <summary>手を届かせる時も含めた、前かがみの上限。度。腰掛けている間は <see cref="StoopLimit"/></summary>
        const float BowMost = 62f;
        /// <summary>立って盆を卓へ下ろす時の前かがみ。度</summary>
        const float TrayBow = 48f;
        /// <summary>前かがみと一緒に腰を落とす角の幅（度）と、落としきった深さ（m）</summary>
        const float KneeFrom = 16f, KneeTo = 56f, KneeDrop = 0.04f;
        /// <summary>前かがみの角のうち、首で起こして元の向きへ戻す分の上限。度。戻さないと、人を見ている顔が下を向く</summary>
        const float LevelMost = 40f;
        /// <summary>片割れの上腕・前腕・手首が、一こまで回る上限。度</summary>
        const float UpperMost = 25f, LowerMost = 30f, HandMost = 20f;

        /// <summary>degrees の前かがみで落とす腰。m</summary>
        float Down(float degrees) { return (sink + KneeDrop * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(KneeFrom, KneeTo, degrees))) * (1f - perch); }

        /// <summary>
        /// 片割れの手が置き所へ届くだけの前かがみを、かがむ前の姿勢から探す。人は腕だけを棒のように伸ばさず、体ごと寄せて物を渡す。
        /// 運んでいる途中の手ではなく運ぶ先で測る。途中で測ると、手が進むたびに背が遅れて足りない分を埋めに行き、前後に揺れる
        /// </summary>
        void Stretch(Quaternion body, HipHinge hinge)
        {
            const float Step = 2f;
            var need = 0f;
            var most = StoopLimit;
            foreach (var arm in new[] { twinRight, twinLeft })
            {
                if (arm == null || arm.weightTo <= 0f || arm.to.frame == null) continue;
                var wrist = arm.to.World(body).wrist;
                var shoulder = arm.guide.Shoulder;
                var span = arm.guide.Span;
                var over = float.MaxValue;
                for (var at = 0f; at <= most; at += Step)
                {
                    var now = Vector3.Distance(hinge.Carried(shoulder, at, Down(at), Mathf.Min(at, LevelMost) * 0.5f), wrist) - span;
                    if (now <= 0f)
                    {
                        need = Mathf.Max(need, at > 0f ? at - Step * now / (now - over) : 0f);
                        break;
                    }
                    // かがむほど遠くなる所（足元や真上）は、それ以上追わない
                    if (now > over) { need = Mathf.Max(need, at - Step); break; }
                    over = now;
                    if (at + Step > most) need = most;
                }
            }
            if (need > stretch || need < stretch - StretchKeep || need <= 0f) stretch = need;
        }

        /// <summary>
        /// 頭が before から今の所へ動いた分だけ、起こす顔の角。度。
        /// <see cref="PersonMotion"/> はかがむ前の頭の高さから見る先へ顔を向けるので、そのままだと顔も目の玉も見る先より下へ伏せて、笑っていても眠そうに見える
        /// </summary>
        float Sunk(Animator an, Vector3 before)
        {
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) return 0f;
            var to = (watching != null ? watching : player.Eye).position;
            return Mathf.Clamp(Below(before, to) - Below(head.position, to), -SunkMost, SunkMost);
        }

        /// <summary>頭のボーンの所 head から to を見下ろす角。度</summary>
        static float Below(Vector3 head, Vector3 to)
        {
            return Mathf.Atan2(head.y + EyeAbove - to.y, Mathf.Max(0.3f, Flat(to - head).magnitude)) * Mathf.Rad2Deg;
        }

        /// <summary>頭のボーンから目までの高さ。m</summary>
        const float EyeAbove = 0.09f;
        /// <summary>頭が動いた分で顔を起こす・伏せる角の上限。度</summary>
        const float SunkMost = 20f;

        /// <summary>前かがみで下を向いた顔を、首と頭で半分ずつ degrees 度だけ起こす</summary>
        void Level(Animator an, float degrees)
        {
            var turn = Quaternion.AngleAxis(-degrees * 0.5f, twin.Body.right);
            foreach (var b in new[] { HumanBodyBones.Neck, HumanBodyBones.Head })
            {
                var t = an.GetBoneTransform(b);
                if (t != null) t.rotation = turn * t.rotation;
            }
        }

        // ---- 骨が置かれた後 -----------------------------------------------------------

        /// <summary>挿すしぐさの秒。流していなければ負</summary>
        float plugAt = -1f;
        int twinTicks = -1;
        /// <summary>前に骨を置き直してから進んだこま数</summary>
        int twinSpan = 1;
        PictureVeil veil;

        void LateUpdate()
        {
            if (!Application.isPlaying || !running) return;
            Late(ImplantConsole.IsOpen ? 0f : Time.deltaTime);
        }

        /// <summary>
        /// 人の動きと座った形が骨を置いた後の一フレーム分。持ち物を運び、手を持ち物へ寄せる。
        /// 片割れの骨はこま（<see cref="PersonMotion.Ticks"/>）が替わった時にだけ置き直されるので、寄せるのもその時だけ
        /// </summary>
        public void Late(float dt)
        {
            if (!running) return;
            if (Recalling)
            {
                if (garden != null) garden.Mouth();
                return;
            }
            var ticked = twin != null && twin.Ticks != twinTicks;
            if (ticked) twinSpan = twinTicks < 0 ? 1 : Mathf.Clamp(twin.Ticks - twinTicks, 1, 6);
            if (twin != null) twinTicks = twin.Ticks;
            foreach (var t in things)
            {
                if (t.item == null) continue;
                t.clock += dt;
                if (!t.wrist && !t.face && (!t.ticked || ticked)) Place(t);
            }
            foreach (var a in new[] { twinRight, twinLeft, heroineRight, heroineLeft })
                if (a != null) a.clock += dt;
            if (ticked)
            {
                var an = twin.GetComponentInChildren<Animator>(true);
                var body = Twin().rotation;
                Settle(an);
                var hinge = HipHinge.Of(an, twin.Body, perch);
                // 立つ形と歩く形では、かがむ前の背の傾きが10度ほど違う。替わり目でその分を差し引かないと、屈んだまま歩き出すこまだけ深く折れる
                if (stoop > 0f) stoop = Mathf.Clamp(stoop - (hinge.Tilt - tiltWas), 0f, StoopLimit);
                tiltWas = hinge.Tilt;
                Stretch(body, hinge);
                stoop = Mathf.SmoothDamp(stoop, Mathf.Min(Mathf.Max(bend, stretch), StoopLimit), ref stoopSpeed, StoopEase, StoopSpeed, twinSpan * PersonMotion.Tick);
                if (stoop < 0.05f && bend <= 0f && stretch <= 0f) stoop = stoopSpeed = 0f;
                if (stoop > 0f || sink > 0f)
                {
                    var head = an.GetBoneTransform(HumanBodyBones.Head);
                    var before = head != null ? head.position : Vector3.zero;
                    hinge.Apply(an, stoop, Down(stoop));
                    Level(an, Mathf.Min(stoop, LevelMost));
                    // 腰を下げた分は膝で受ける。掛けないと、足が床へ沈んで滑る
                    twin.Reground();
                    Level(an, Sunk(an, before));
                    // 何も持たない腕は、傾けた背に付いて後ろへ跳ねずに真下へ下がる
                    foreach (var a in new[] { twinRight, twinLeft })
                        if (a != null) a.guide.Hang(twin.Body.right, stoop * HangShare);
                }
                else if (perch > 0f) twin.Reground();
                softness = Mathf.MoveTowards(softness, leading ? SwingLess : 0f, SwingLess * twinSpan / 4f);
                foreach (var a in new[] { twinRight, twinLeft })
                    if (a != null) a.guide.Soften(body * Vector3.forward, softness);
                Sobs(an, twinSpan);
                foreach (var t in things)
                    if (t.face && t.item != null) Place(t);
                Bend(twinLeft, body);
                foreach (var t in things)
                    if (t.wrist && t.item != null) Place(t);
                Bend(twinRight, body);
            }
            if (heroine == null || !heroine.activeInHierarchy) return;
            if (plug != null && plugAt >= 0f) plug.Apply(plugAt);
            var seat = Chair().rotation;
            Bend(heroineRight, seat);
            Bend(heroineLeft, seat);
        }

        // ---- 値 --------------------------------------------------------------------

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        static float Bearing(Vector3 d) { return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }

        Vector3 Clamp(Vector3 p)
        {
            return new Vector3(Mathf.Clamp(p.x, walkArea.x, walkArea.y), p.y, Mathf.Clamp(p.z, walkArea.z, walkArea.w));
        }
    }
}
