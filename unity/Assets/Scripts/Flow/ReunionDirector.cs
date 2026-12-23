using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 9 の終わりと場面 10（対面）の段の進行（シナリオ設計書 12 節、作り込みの設計書 7 節・8 節）。村（<c>Village.unity</c>）の朝で、読み込みを挟まずに続ける。
    ///
    /// **場面 9 の終わり**
    /// - テラスの卓（<see cref="tableItem"/>、対象の名前は「テーブル」）を調べると、目を卓へ向けて独白を一ページずつ出す（文面は村の文面の lines）。
    ///   歩きは封じ、見回しは返す。最後のページを送ると目を裏口へ向けて場面 10 に替わる（<see cref="SaveFlow.EnterStage"/> で 10。ここが場面 10 の頭）
    ///
    /// **場面 10**
    /// 1. 裏口の戸の音が鳴って戸が内へ回る。村の曲を絞り（鳥の声だけ残す）、目は片割れの顔へ向いて追う。片割れが戸口の暗がりから出てきて、
    ///    プレイヤーから <see cref="stopApart"/> の所で立ち止まる。歩く間は足元から小さな足音
    /// 2. 片割れが手で口元を覆い（<see cref="MouthPose"/>）、頭を傾けて目を開き、一歩踏み出す。このあいだ見回しと歩きは封じる
    /// 3. 封じを解く。片割れは卓を回り込んでプレイヤーの方へ寄ってくる（プレイヤーが動かなくても寄る。寄れば早く進む）。
    ///    目と顔の距離が場面6の記憶の切れた距離（<see cref="GardenMemoryDirector.CutDistance"/>）を初めて切ると
    ///    村の環境音と片割れの足音が場面6と同じ秒で0まで細る。少しおいて元へ戻る（<see cref="ThinBeats"/>）。片割れは止まらずに近づく
    /// 4. 目と顔が <see cref="meetDistance"/> まで近づくと、歩きと見回しを封じ、片割れがもう半歩寄って、手を頬へ伸ばす（<see cref="CheekPose"/>）。
    ///    触れた所で場面 10 の曲を小さく入れる
    /// 5. モンタージュ。暗転を挟まない直の切り替え。(a) 場面 1 のモニターに映った自分（決まった秒）、(b) 片割れの口元（同じ構図。独白を E で送る）、
    ///    (c) 場面 6 の続きで振り返った女性の顔（聞き取れなかった言葉を E で送る）
    /// 6. 今の場面へ戻る（頬の手のまま）。最後の独白を E で送る
    /// 7. 片割れの口が動いて名を呼ぶ（<see cref="Reunion.TwinSays"/>）。口が止まると場面6と同じ案内「聞き返す」が出る。
    ///    Eを押すと場面6と同じ身の乗り出しをする。乗り出しきった所で片割れがもう一度名を呼ぶ。
    ///    同時に画面の右上へ主人公の行（<see cref="Reunion.Row"/>）を口の動きの長さで頭から1字ずつ出す。行は暗転まで残す。
    ///    <see cref="askAgain"/>がfalseなら聞き返す操作は無い。1度目の呼びかけと同時に右上の行を出す
    /// 8. 2度目の口の動きと身の戻りが両方終わり、名が入りきってから<see cref="nameHold"/>秒が過ぎるとEで暗転できる。それまでのEは無視する。
    ///    環境音と場面10の曲も黒へ落とすのと同じ秒で絞る。クリアの印を付けてエンディング（<see cref="nextScene"/>）を読む。
    ///    エンディングがまだ組み立ての一覧に無い間は、タイトルの画面へ戻る
    ///
    /// **村は場面 6・9・10 が同じシーン。** 場面 6（<see cref="GardenHandoff"/>）で入った時は何もしない。
    /// 場面 10 の頭から入る時（場面 10 のセーブを思い出した時と、デバッグの一覧の「対面」）は <see cref="ReunionHandoff"/> で受け取り、
    /// テーブルの脇（<see cref="headSpot"/>）に裏口を向いて立たせて黒から明ける。戸は明け切ってから開く。
    ///
    /// **記憶するは場面 10 の頭を残す**（<see cref="ISceneMemory"/>）。場面 10 を流している間は <see cref="Settled"/> が false で、
    /// 記憶するは場面の頭（場面 10、テーブルの脇）を書く。思い出した時も歩み寄りから通るので音が細る動きは通常と同じに起きる。場面 9 の間は邪魔しない（テーブルの独白の間に思い出すと、テーブルを調べる前に戻る）。
    ///
    /// エディタで撮るときは、<see cref="Begin"/>・<see cref="Step"/> を直に呼び、人の動き（<see cref="PersonMotion.Step"/>・<see cref="PersonMotion.Late"/>）は呼び手が回す
    /// </summary>
    [DefaultExecutionOrder(-40)]
    public sealed class ReunionDirector : MonoBehaviour, ISceneMemory
    {
        /// <summary>段</summary>
        public enum Beat
        {
            /// <summary>場面 6（庭の記憶）。何もしない</summary>
            Off,
            /// <summary>場面 9。テーブルを調べるのを待つ</summary>
            Waiting,
            /// <summary>場面 9 の終わり。テーブルの独白を E で送る</summary>
            Musing,
            /// <summary>場面 10 の頭から、裏口が開いて片割れが出てきて、口元を覆い、一歩踏み出すまで。見回しと歩きは封じる</summary>
            Door,
            /// <summary>歩み寄る</summary>
            Approach,
            /// <summary>頬に触れる</summary>
            Touch,
            /// <summary>モンタージュ（三枚と、その上の独白と聞こえた言葉）</summary>
            Montage,
            /// <summary>今の場面へ戻った最後の独白</summary>
            Last,
            /// <summary>片割れが名を呼ぶ</summary>
            Words,
            /// <summary>暗転</summary>
            Closing,
            /// <summary>クリアの印を付けて、エンディングを読んだ</summary>
            Done,
        }

        /// <summary>片割れの形の番号（<see cref="PersonMotion.Pose"/>）。口元を覆う手</summary>
        public const int MouthPose = 0;
        /// <summary>頬へ伸ばす手</summary>
        public const int CheekPose = 1;
        /// <summary>片割れの表情の番号（<see cref="PersonMotion.Mood"/>）。気づいて目を開き、眉が上がる</summary>
        public const int NoticeMood = 0;
        /// <summary>こみ上げる。眉の内が上がって左右へほどける</summary>
        public const int WellMood = 1;
        /// <summary>頬に触れる。眉はほどけたまま、口角がわずかに上がる</summary>
        public const int TouchMood = 2;
        /// <summary>名を呼ぶ。眉はほどけたまま、笑う</summary>
        public const int NameMood = 3;
        const int Moods = 4;
        /// <summary>名を呼ぶ口の動きに重ねる、上唇の下げ。口を開けた分だけ掛ける</summary>
        public const int SpeakMood = 4;

        [Header("繋ぎ")]
        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("画面の右上の行（記憶の右上の行と同じ字）。名を呼ばれた所で主人公の行を出す")]
        [SerializeField] TMP_Text caption;
        [Tooltip("場面 10 だけで起こす物の入れ物（片割れ）。シーンには伏せて置く")]
        [SerializeField] GameObject reunion;
        [Tooltip("片割れの根。人の動きを持つ")]
        [SerializeField] PersonMotion twin;
        [Tooltip("裏口の戸の板（丁番を原点にした子）")]
        [SerializeField] Transform door;
        [Tooltip("場面 10 の頭から入った時に開いた形にする格子戸")]
        [SerializeField] SwingGate[] gates = new SwingGate[0];
        [Tooltip("村の環境音。暗転で絞る")]
        [SerializeField] VillageAmbience ambience;
        [Tooltip("裏口が開く所で絞る朝の暮らしの音（台所の窓の音など）。鳥の声は残す")]
        [SerializeField] AudioSource[] lifeSounds = new AudioSource[0];
        [Tooltip("場面 10 の間だけ点ける、片割れの顔を起こす灯り。無ければ点けない")]
        [SerializeField] Light faceLight;

        [Header("テーブル")]
        [Tooltip("テーブルを調べる対象。位置と案内の文と独白（村の文面の label と lines）を持つ")]
        [SerializeField] Interactable tableItem;
        [Tooltip("場面 10 の頭の足元。テーブルの脇（場面 6 で主が座っていた椅子の脇）。セーブを思い出した時とデバッグの一覧から入った時にここに立たせる")]
        [SerializeField] Vector3 headSpot;
        [Tooltip("そこでの体の向き。度（+z が 0 で東回り）。裏口を向く")]
        [SerializeField] float headYaw = 115f;
        [Tooltip("片割れが卓を回り込む時に避ける、卓と椅子の広がり（上から見て）。x の小・大、z の小・大")]
        [SerializeField] Vector4 tableBox = new Vector4(-3.2f, -0.4f, 15.5f, 18.3f);
        [Tooltip("場面 10 の頭から入った時に、黒から明ける秒。戸はその後に開く")]
        [SerializeField] float openSeconds = 1.2f;

        [Header("裏口")]
        [Tooltip("戸の開き。度。閉じた向きからの y の回り（負で内へ）")]
        [SerializeField] float doorOpenYaw = -88f;
        [Tooltip("戸が開き切るまでの秒")]
        [SerializeField] float doorSeconds = 1.1f;
        [Tooltip("戸の音。裏口に置いた 3D の音源（木の勝手口の掛け金を外して開ける録音）")]
        [SerializeField] AudioSource doorSound;
        [Tooltip("戸の音を鳴らす長さ。秒（0 なら終わりまで）")]
        [SerializeField] float doorSoundSeconds = 0f;
        [Tooltip("目を向ける裏口の点（戸口の真ん中の高さ）")]
        [SerializeField] Vector3 doorLook;
        [Tooltip("戸が開く所で村の曲を絞る秒")]
        [SerializeField] float hushSeconds = 2f;

        [Header("片割れの道")]
        [Tooltip("戸が開く前に立っている所。戸口の奥の暗がり（戸の板の回る所の外）")]
        [SerializeField] Vector3 twinInside;
        [Tooltip("戸口を出た所。踏み石の先、テラスの上")]
        [SerializeField] Vector3 twinOut;
        [Tooltip("戸口を出て立ち止まる所の、プレイヤーの目からの隔たり（上から見て）。m。戸口を出た所がこれより遠ければ、そこからプレイヤーの方へ歩いてここで立ち止まる")]
        [SerializeField] float stopApart = 3.75f;
        [Tooltip("出てくる速さ。m/s（ならした速さ。歩き出しと立ち止まりはなめらかに）")]
        [SerializeField] float outSpeed = 0.6f;
        [Tooltip("一歩踏み出す長さ。m")]
        [SerializeField] float stepLength = 0.45f;
        [Tooltip("一歩の秒")]
        [SerializeField] float stepSeconds = 1.0f;
        [Tooltip("歩み寄る速さ。m/s。プレイヤーが動かなくても頬に手が届く所まで寄る")]
        [SerializeField] float twinSpeed = 0.45f;
        [Tooltip("片割れが歩ける所（テラスの上）。x の小・大、z の小・大")]
        [SerializeField] Vector4 walkArea = new Vector4(-3.3f, 6.1f, 15.55f, 18.3f);
        [Tooltip("テラスの上面の高さ")]
        [SerializeField] float walkY = 0.1f;
        [Tooltip("片割れの足音（敷石を歩く音）を鳴らす、片割れの足元の 3D の音源")]
        [SerializeField] AudioSource steps;
        [Tooltip("足音の組。一歩ごとに選んで鳴らす")]
        [SerializeField] AudioClip[] stepClips = new AudioClip[0];
        [Tooltip("一歩の長さ。m。これだけ進むごとに一つ鳴らす")]
        [SerializeField] float stepStride = 0.55f;

        [Header("場面 10 の頭からの秒")]
        [Tooltip("戸が開く（戸の音）")]
        [SerializeField] float openAt = 0.5f;
        [Tooltip("目が片割れの顔へ向き始める")]
        [SerializeField] float lookAt = 1.8f;
        [Tooltip("片割れが出てき始める")]
        [SerializeField] float comeOutAt = 1.9f;
        [Tooltip("立ち止まってから、口元を覆い始めるまで")]
        [SerializeField] float gaspDelay = 0.4f;
        [Tooltip("手を口元へ上げる秒")]
        [SerializeField] float gaspSeconds = 0.6f;
        [Tooltip("口元を覆ったまま、一歩踏み出すまで")]
        [SerializeField] float gaspHold = 0.9f;
        [Tooltip("一歩踏み出してから、封じを解くまで")]
        [SerializeField] float releaseDelay = 0.5f;
        [Tooltip("口元の手を下ろす秒")]
        [SerializeField] float lowerSeconds = 0.9f;
        [Tooltip("封じを解いてから、片割れが歩み寄り始めるまで")]
        [SerializeField] float approachAfter = 0.8f;

        [Header("記憶が切れた距離を越える")]
        [Tooltip("環境音と足音が細りきってから0のままおく秒。細り始める距離と細くする秒は場面6（GardenMemoryDirector）の値を使う")]
        [SerializeField] float thinHold = 0.35f;
        [Tooltip("環境音と足音を元の大きさへ戻す秒")]
        [SerializeField] float thinBack = 1.0f;

        [Header("表情")]
        [Tooltip("口元を覆う間の頭の傾け。度。歩み寄るにつれて戻す")]
        [SerializeField] float tiltDegrees = 7f;
        [Tooltip("口元を覆う間の頭のうつむき。度。歩み寄るにつれて戻す")]
        [SerializeField] float bowDegrees = 5f;
        [Tooltip("表情を掛ける・外す秒")]
        [SerializeField] float moodSeconds = 0.6f;
        [Tooltip("気づいた時の口の開き。度。手が口元を覆う間だけ")]
        [SerializeField] float noticeOpen = 6f;
        [Tooltip("手を下ろして歩み寄る間の口の開き。度。唇がわずかに離れる程度")]
        [SerializeField] float partOpen = 2f;
        [Tooltip("歩み寄る間の口が閉じ始める隔たりと、閉じ切る隔たり。m")]
        [SerializeField] float partFar = 3f, partNear = 2f;
        [Tooltip("頬に触れてから瞬くまでの秒")]
        [SerializeField] float touchBlink = 0.3f;
        [Tooltip("その瞬きで目を閉じているこまの数。普段の瞬きは 1")]
        [SerializeField] int touchBlinkShut = 3;
        [Tooltip("名を呼ぶ口の開き。度")]
        [SerializeField] float mouthOpen = 5f;
        [Tooltip("名を呼ぶ口が動いている秒")]
        [SerializeField] float mouthSeconds = 0.7f;
        [Tooltip("1度目の呼びかけで口が動き出してから名を呼ぶ一行を出すまで。聞き返しがオフなら右上の行も同時に出す")]
        [SerializeField] float callDelay = 0.25f;

        [Header("聞き返す")]
        [Tooltip("名を呼ばれた所で聞き返せるようにする。オフにすると1度目の呼びかけと同時に右上の行を出してEで暗転する")]
        [SerializeField] bool askAgain = true;
        [Tooltip("名が入りきってからEで暗転へ進めるようになるまでの秒。笑った顔を見る間")]
        [SerializeField] float nameHold = 3f;

        [Header("頬")]
        [Tooltip("目と片割れの顔が、上から見てこれより近づくと、歩きと見回しを封じる。m")]
        [SerializeField] float meetDistance = 1.0f;
        [Tooltip("頬に触れる時の、目から片割れの足元まで（上から見て）。m。手の形はこの隔たりで撮ってある")]
        [SerializeField] float touchApart = 0.42f;
        [Tooltip("もう半歩寄る秒")]
        [SerializeField] float stepInSeconds = 1.1f;
        [Tooltip("手を頬へ伸ばす秒")]
        [SerializeField] float reachSeconds = 1.1f;
        [Tooltip("頬に触れたまま、モンタージュまで")]
        [SerializeField] float holdSeconds = 0.8f;
        [Tooltip("目を顔へ向ける秒（頬の段）")]
        [SerializeField] float touchLookSeconds = 0.8f;
        [Tooltip("触れた所で場面 10 の曲を入れる秒（小さく、ゆっくり）")]
        [SerializeField] float musicIn = 4f;

        [Header("モンタージュ")]
        [Tooltip("(a) 場面 1 でモニターに映った自分。前もってゲームの見え方で撮った 320×180")]
        [SerializeField] Texture2D mirrorShot;
        [Tooltip("(b) 片割れの口元。(a) と同じ構図。前もって撮った 320×180")]
        [SerializeField] Texture2D twinShot;
        [Tooltip("(c) 場面 6 の続き。振り返った女性の顔。前もって撮った 320×180")]
        [SerializeField] Texture2D gardenShot;
        [Tooltip("(a) を出しておく秒")]
        [SerializeField] float mirrorSeconds = 2f;
        [Tooltip("(b) を一度見せてから、もう一度 (a) へ戻し、また (b) へ替えるまでの秒。同じ所に同じほくろがあることを、文より先に絵で見せる")]
        [SerializeField] float twinGlance = 1.2f;
        [SerializeField] float mirrorAgain = 0.7f;
        [Tooltip("(b)・(c) に替わってから、その上に字を出すまでの秒")]
        [SerializeField] float wordsAfter = 1.0f;

        [Header("終わり")]
        [Tooltip("名を呼ばれた主人公が吸う息の大きさ")]
        [SerializeField, Range(0f, 1f)] float breathVolume = 0.6f;
        [Tooltip("名を呼ぶ一行を送ってから黒へ落とす秒。環境音も同じ秒で絞る")]
        [SerializeField] float blackSeconds = 2.2f;
        [Tooltip("黒のまま置いてから、エンディングを読むまでの秒")]
        [SerializeField] float blackHold = 1.0f;
        [Tooltip("暗転の後に読むシーン（エンディング、シナリオ設計書 13 節）。組み立ての一覧に無ければタイトルの画面へ戻る")]
        [SerializeField] string nextScene = EndingScene;

        /// <summary>エンディングのシーンの名。片割れを乗せたドライブとクレジット（別の担当が作る）</summary>
        public const string EndingScene = "Ending";

        Beat beat = Beat.Off;
        /// <summary>モンタージュの (b) で (a) と行き来した回数。2 で行き来し終えている</summary>
        int glances;
        float clock;
        float beatClock;
        bool pending;
        bool fromHead;
        bool attending;
        bool doorOpened;
        bool steppedOut;
        bool touched;
        bool prompting;
        /// <summary>独白のページ。出していなければ -1</summary>
        int page = -1;
        /// <summary>片割れが立ち止まる所（<see cref="StopPoint"/>）。場面 10 を始める時に決める</summary>
        Vector3 stopAt;
        Quaternion doorClosed;
        bool doorKnown;
        Transform face;
        Vector3 stepFrom;
        Vector3 stepTo;
        Vector3 touchFrom;
        Vector3 touchTo;
        /// <summary>足音を鳴らすまでに残った長さ。m</summary>
        float stepLeft;
        int stepNext;
        Vector3 lastTwin;
        /// <summary>同じシーンの場面6の演出。距離と秒を同じ値にするために読む。無ければnull</summary>
        GardenMemoryDirector garden;
        /// <summary>音が細り始めてからの秒。細っていなければ-1</summary>
        float thinClock = -1f;
        bool thinned;
        ThinBeats thin;
        float duckFrom = 1f;
        float stepsFrom;
        /// <summary>聞き返す案内を出しているか</summary>
        bool canAsk;
        /// <summary>聞き返してからの秒。まだなら-1</summary>
        float askClock = -1f;
        /// <summary>聞き返した時の片割れの顔の方。水平で長さ1</summary>
        Vector3 leanTo;
        /// <summary>右上の行を出した字の数。まだなら-1</summary>
        int rowShown = -1;
        bool canClose;
        /// <summary>2度目の呼びかけの口の動きと身の戻りが終わったか</summary>
        bool settled;
        /// <summary>表情ごとの、いまの進み（0〜1）</summary>
        readonly float[] moods = new float[Moods];
        float lean;
        /// <summary>名を呼ぶ口を除いた、いまの口の開き。度</summary>
        float parted;
        /// <summary>頬に触れた後の瞬きを頼んだか</summary>
        bool blinked;
        int frame = -1;
        /// <summary>いまの一枚に替わってからの秒</summary>
        float frameClock;
        GameObject montageRoot;
        RawImage picture;
        GardenReel reel;
        string voice;
        int voiceShown;
        readonly List<AudioSource> quieted = new List<AudioSource>();
        readonly List<float> quietFrom = new List<float>();
        readonly List<float> lifeFrom = new List<float>();
        bool cleared;
        static readonly HashSet<string> None = new HashSet<string>();
        readonly List<IInteractable> tableList = new List<IInteractable>(1);

        /// <summary>いまの段。動作確認から読む</summary>
        public Beat Current { get { return beat; } }

        /// <summary>場面 10 を流しているか</summary>
        public bool Running { get { return beat >= Beat.Door; } }

        /// <summary>場面 10 の頭からの秒</summary>
        public float Clock { get { return clock; } }

        /// <summary>いまの段に入ってからの秒</summary>
        public float BeatClock { get { return beatClock; } }

        /// <summary>モンタージュのどの一枚か（0 が (a)、1 が (b)、2 が (c)）。出していなければ -1</summary>
        public int MontageFrame { get { return beat == Beat.Montage ? frame : -1; } }

        /// <summary>
        /// モンタージュの三枚目を流す連続したコマ。再生中は場面の頭で<c>Resources</c>から読む。使えないコマ（<see cref="GardenReel.Usable"/>）は受けない。
        /// nullなら三枚目は静止画の一枚（<see cref="gardenShot"/>）になる
        /// </summary>
        public GardenReel Reel
        {
            get { return reel; }
            set { reel = value != null && value.Usable ? value : null; }
        }

        /// <summary>独白・言葉のページ（段の中で 0 から）。出していなければ -1</summary>
        public int Page { get { return page; } }

        /// <summary>テーブルの独白のページの数。文面が無ければ0。<see cref="MemoryEcho"/>が読む</summary>
        public int TablePages { get { return TableLines.Count; } }

        /// <summary>裏口の戸が開いたか。戸の音を鳴らすフレームでtrueになる。<see cref="MemoryEcho"/>が読む</summary>
        public bool DoorOpened { get { return doorOpened; } }

        /// <summary>プレイヤー。<see cref="MemoryEcho"/>が目と足元を読む</summary>
        public PlayerController Player { get { return player; } }

        /// <summary>画面の表示。<see cref="MemoryEcho"/>が霞を書く</summary>
        public HudView Hud { get { return hud; } }

        /// <summary>クリアの印を付けたか</summary>
        public bool Cleared { get { return cleared; } }

        /// <summary>暗転の後に読むシーン。組み立ての一覧に無ければ null（タイトルの画面へ戻る）</summary>
        public string Next
        {
            get
            {
                var target = SceneExit.Target(nextScene);
                return target != null && Application.CanStreamedLevelBeLoaded(target) ? target : null;
            }
        }

        /// <summary>片割れの顔と目のあいだ（上から見て）。m</summary>
        public float Apart
        {
            get
            {
                if (player == null || player.Eye == null || twin == null) return float.PositiveInfinity;
                var f = Face();
                var e = player.Eye.position;
                return new Vector2(f.x - e.x, f.z - e.z).magnitude;
            }
        }

        /// <summary>歩み寄りの間に音が細り始める距離。m。場面6の演出が無ければ場面6の既定値</summary>
        public float ThinDistance { get { return garden != null ? garden.CutDistance : 1.75f; } }

        /// <summary>環境音と足音を細くしているか（戻しきるまでtrue）。動作確認から読む</summary>
        public bool Thinning { get { return thinClock >= 0f; } }

        /// <summary>聞き返す案内を出していてEで聞き返せるか。動作確認から読む</summary>
        public bool CanAsk { get { return beat == Beat.Words && canAsk; } }

        /// <summary>名を呼ぶ一行をEで送って暗転へ進めるか。動作確認から読む</summary>
        public bool CanClose { get { return beat == Beat.Words && page >= 0 && canClose; } }

        /// <summary>片割れの顔の点（両目の真ん中。目の骨が無ければ頭の骨の少し上）</summary>
        public Vector3 Face()
        {
            if (face == null && twin != null)
            {
                var an = twin.GetComponentInChildren<Animator>(true);
                face = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
                leftEye = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.LeftEye) : null;
                rightEye = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.RightEye) : null;
                if ((leftEye == null || rightEye == null) && face != null)
                    foreach (var t in face.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name == "Bip01 LEye") leftEye = t;
                        else if (t.name == "Bip01 REye") rightEye = t;
                    }
            }
            if (leftEye != null && rightEye != null) return (leftEye.position + rightEye.position) * 0.5f;
            if (face != null) return face.position + Vector3.up * 0.07f;
            return twin != null ? twin.transform.position + Vector3.up * 1.52f : transform.position;
        }
        Transform leftEye;
        Transform rightEye;

        /// <summary>次の一歩で E を一度押したことにする。動作確認から呼ぶ</summary>
        public void PressInteract() { pending = true; }

        void Awake()
        {
            // 場面 6（庭の記憶）で入った。場面 10 の物は伏せたまま
            if (GardenHandoff.Pending || GardenHandoff.Active)
            {
                ReunionHandoff.Take();
                Hide();
                enabled = false;
                return;
            }
            Hide();
            beat = Beat.Waiting;
            if (GetComponent<MemoryEcho>() == null) gameObject.AddComponent<MemoryEcho>();
            if (!ReunionHandoff.Take()) return;
            // 場面 10 の頭から。セーブの流れ（sceneLoaded）が場面の番号を 10 にするよう、ここで立てる
            fromHead = true;
            ReunionHandoff.Active = true;
        }

        /// <summary>場面 10 の物を伏せる（組み立てが伏せて保存している）</summary>
        void Hide()
        {
            if (reunion != null && reunion.activeSelf) reunion.SetActive(false);
            if (faceLight != null) faceLight.enabled = false;
        }

        IEnumerator Start()
        {
            if (beat == Beat.Off) yield break;
            if (Application.isPlaying)
            {
                Montage();
                // 連続したコマは場面の頭で読んでおく。三枚目に替わるフレームでは読まない
                if (reel == null) Reel = Resources.Load<GardenReel>(GardenReel.Path);
            }
            if (!fromHead) yield break;
            // テーブルの脇に立たせて、黒から明ける。戸は明け切ってから開く
            OpenAtTable();
            if (hud == null) yield break;
            hud.SetFade(1f);
            yield return hud.FadeTo(0f, openSeconds);
        }

        /// <summary>
        /// 場面 10 の頭から入った形。テーブルの脇に裏口を向いて立たせ、格子戸は開いた形にして、場面 10 を始める（戸は黒から明ける秒の後に開く）。
        /// エディタで撮るときにも呼ぶ
        /// </summary>
        public void OpenAtTable()
        {
            if (player != null)
            {
                player.PlaceAt(headSpot, headYaw, 0f, 0f, 0f, PlayerController.StandingEyeHeight);
                player.CanMove = true;
                player.CanLook = true;
            }
            for (var i = 0; i < gates.Length; i++)
                if (gates[i] != null) gates[i].Set(true);
            Begin(-openSeconds);
        }

        void OnDisable()
        {
            if (beat == Beat.Off) return;
            EndThin();
            // 身を乗り出している途中なら目を元の位置へ戻す
            if (askClock >= 0f && !settled && player != null) player.EyeOffset = Vector3.zero;
            Release();
        }

        void OnDestroy()
        {
            if (beat >= Beat.Door) ReunionHandoff.Active = false;
            if (montageRoot != null) Destroy(montageRoot);
        }

        void Update()
        {
            if (beat == Beat.Off || beat == Beat.Done) return;
            // TAB のコンソールを開いている間は止める
            if (ImplantConsole.IsOpen) return;
            var press = (player != null && player.InteractPressed) || pending;
            pending = false;
            Step(Time.deltaTime, press);
        }

        /// <summary>一フレーム分。press はこのフレームで E が押されたか。エディタで撮るときは直に呼ぶ</summary>
        public void Step(float dt, bool press)
        {
            if (beat == Beat.Off || beat == Beat.Done) return;
            if (beat >= Beat.Door) clock += dt;
            beatClock += dt;
            switch (beat)
            {
                case Beat.Waiting:
                    Waiting(press);
                    break;
                case Beat.Musing:
                    Musing(press);
                    break;
                case Beat.Door:
                    Door();
                    break;
                case Beat.Approach:
                    Approach(dt);
                    break;
                case Beat.Touch:
                    Touch();
                    break;
                case Beat.Montage:
                    Flash(dt, press);
                    break;
                case Beat.Last:
                    if (press && Turn(Reunion.LastLines)) Call();
                    break;
                case Beat.Words:
                    Words(dt, press);
                    break;
                case Beat.Closing:
                    Closing(dt);
                    break;
            }
            if (beat >= Beat.Door && beat < Beat.Closing)
            {
                Hush(dt);
                Thin(dt);
                Express(dt);
                Footsteps();
            }
        }

        // ---- 場面 9 の終わり ------------------------------------------------------

        /// <summary>テーブルの案内を出しているか、独白を読んでいるか。任意の対象は、この間 E と案内を譲る</summary>
        public bool Taking { get { return (beat == Beat.Waiting && prompting) || beat == Beat.Musing; } }

        /// <summary>テーブルを狙うと案内を出し、調べると独白の一ページ目へ</summary>
        void Waiting(bool press)
        {
            if (player == null || tableItem == null) return;
            if (tableList.Count == 0) tableList.Add(tableItem);
            var eye = player.Eye;
            var picked = eye != null && player.CanMove && !player.MoveHeld ? InteractionPicker.Select(eye.position, eye.forward, tableList, None) : null;
            if (hud != null && (picked != null || prompting))
            {
                hud.SetPrompt(picked != null ? HudView.Prompt(picked.Label) : null);
                prompting = picked != null;
            }
            if (picked != null && press) Muse();
        }

        /// <summary>テーブルを調べた。目を卓へ向け、歩きを封じて、独白の一ページ目を出す。文面が無ければそのまま場面 10 へ</summary>
        public void Muse()
        {
            beat = Beat.Musing;
            beatClock = 0f;
            page = -1;
            if (hud != null) hud.SetPrompt(null);
            prompting = false;
            if (player != null)
            {
                player.HoldMove(this);
                if (tableItem != null) player.Face(tableItem.Position);
            }
            if (!Turn(TableLines)) return;
            ToStage();
        }

        /// <summary>テーブルの独白を送る。最後のページを送ったら場面 10 へ</summary>
        void Musing(bool press)
        {
            if (!press) return;
            if (Turn(TableLines)) ToStage();
        }

        /// <summary>テーブルの独白（村の文面の lines）</summary>
        IReadOnlyList<string> TableLines
        {
            get { return tableItem != null ? tableItem.Lines : (IReadOnlyList<string>)new string[0]; }
        }

        /// <summary>ここが場面 10 の頭。自動のセーブを場面 10 で書き直し、目を裏口へ向けて始める</summary>
        void ToStage()
        {
            if (hud != null) hud.SetSubtitle(null);
            SaveFlow.EnterStage(ReunionHandoff.Stage);
            Begin(0f);
            if (player != null) player.Face(doorLook, PlayerController.FaceSeconds);
        }

        /// <summary>
        /// 次のページを出す。page が -1 なら一ページ目。出すページが残っていなければ字幕を閉じて true を返す
        /// </summary>
        bool Turn(IReadOnlyList<string> lines)
        {
            page++;
            if (lines != null && page < lines.Count)
            {
                var line = lines[page];
                if (hud != null) hud.SetSubtitle(line, SubtitleKind.Line, true);
                ConsoleLog.Said(line);
                return false;
            }
            page = -1;
            if (hud != null) hud.SetSubtitle(null);
            return true;
        }

        // ---- 場面 10 -------------------------------------------------------------

        /// <summary>場面 10 を始める（テーブルの独白を送った所から）。エディタで撮るときは直に呼ぶ</summary>
        public void Begin() { Begin(0f); }

        /// <summary>
        /// 場面 10 を始める。片割れを戸口の奥の暗がりに置き、戸を閉じた形にし、歩きを封じる。
        /// at は始まりの時計（負なら、その秒だけ待ってから流れ出す。頭から入って黒から明ける間）
        /// </summary>
        public void Begin(float at)
        {
            EndThin();
            thinned = false;
            garden = FindGarden();
            ResetAsk();
            beat = Beat.Door;
            clock = at;
            beatClock = 0f;
            doorOpened = false;
            steppedOut = false;
            touched = false;
            attending = false;
            page = -1;
            frame = -1;
            System.Array.Clear(moods, 0, moods.Length);
            lean = 0f;
            parted = 0f;
            blinked = false;
            cleared = false;
            stepLeft = stepStride * 0.5f;
            ReunionHandoff.Active = true;
            if (hud != null) hud.SetPrompt(null);
            prompting = false;
            if (caption != null) caption.text = string.Empty;
            RowShade.Under(caption);
            if (player != null)
            {
                player.HoldMove(this);
                player.EyeOffset = Vector3.zero;
            }
            if (reunion != null) reunion.SetActive(true);
            if (faceLight != null) faceLight.enabled = true;
            DoorAt(0f);
            if (twin != null)
            {
                twin.transform.position = twinInside;
                twin.transform.rotation = Quaternion.Euler(0f, Toward(twinInside, twinOut), 0f);
                twin.Pose(-1, 0f);
                for (var i = 0; i <= SpeakMood; i++) twin.Mood(i, 0f);
                twin.Eyes(0f);
                twin.Lean(0f, 0f);
                twin.Jaw(0f);
                if (player != null) twin.Watch(player.Eye);
                lastTwin = twinInside;
            }
            face = null;
            leftEye = null;
            rightEye = null;
            stopAt = StopPoint();
            // 場面 10 の曲は頬に触れた所で入る。ここでは何も頼まない（村の曲のまま。戸が開く所で絞る）
            MusicBed.Warm(MusicCue.Reunion);
        }

        /// <summary>
        /// 裏口が開き、片割れが出てきて、プレイヤーの方へ歩いて立ち止まり、口元を覆い、一歩踏み出す。見回しと歩きは封じたまま、目は片割れの顔を追う
        /// </summary>
        void Door()
        {
            if (!doorOpened && clock >= openAt)
            {
                doorOpened = true;
                if (doorSound != null && doorSound.clip != null)
                {
                    doorSound.Play();
                    if (doorSoundSeconds > 0f && Application.isPlaying) doorSound.SetScheduledEndTime(AudioSettings.dspTime + doorSoundSeconds);
                }
                // 村の曲を絞る。鳥の声（村の環境音）だけ残し、朝の暮らしの音も絞る
                MusicBed.FadeOut(hushSeconds);
                lifeFrom.Clear();
                foreach (var s in lifeSounds) lifeFrom.Add(s != null ? s.volume : 0f);
            }
            DoorAt(doorSeconds > 0f ? Mathf.Clamp01((clock - openAt) / doorSeconds) : (clock >= openAt ? 1f : 0f));
            if (!attending && clock >= lookAt) Attend(PlayerController.FaceSeconds);
            if (twin == null) { if (clock >= ReleaseAt) Free(); return; }

            // 戸口の奥から戸口の外へ出て、プレイヤーから stopApart の所まで歩いて立ち止まる（立ち止まる所は Begin で決めてある）。
            // 二本の線を一続きの道にして、歩き出しと立ち止まりだけをなめらかにする
            var first = Vector3.Distance(Flat(twinInside), Flat(twinOut));
            var second = Vector3.Distance(Flat(twinOut), Flat(stopAt));
            var k = OutSpan > 0f ? Mathf.Clamp01((clock - comeOutAt) / OutSpan) : 1f;
            var along = (first + second) * Gaze.Ease(k);
            Vector3 at;
            if (along < first) at = Vector3.Lerp(twinInside, twinOut, first > 0f ? along / first : 1f);
            else at = Vector3.Lerp(twinOut, stopAt, second > 0f ? (along - first) / second : 1f);
            // 戸口の奥の床（敷石より低い）から、戸口を出たらテラスの上面へ
            at.y = Mathf.Lerp(twinInside.y, walkY, first > 0f ? Mathf.Clamp01(along / (first * 0.5f)) : 1f);
            if (clock >= StepAt)
            {
                // 一歩踏み出す。向きはプレイヤーの目の方
                if (!steppedOut)
                {
                    steppedOut = true;
                    stepFrom = stopAt;
                    stepTo = Clamp(stopAt + TowardEye(stopAt) * stepLength);
                }
                var s = stepSeconds > 0f ? Mathf.Clamp01((clock - StepAt) / stepSeconds) : 1f;
                at = Vector3.Lerp(stepFrom, stepTo, Gaze.Ease(s));
            }
            // 歩いている間は進む向き、立ち止まったらプレイヤーの目の方を向く
            var heading = at - twin.transform.position;
            heading.y = 0f;
            twin.transform.position = at;
            Vector3 look;
            if (clock < comeOutAt) look = Flat(twinOut - twinInside).normalized;
            else look = k < 1f && heading.sqrMagnitude > 1e-8f ? heading.normalized : TowardEye(at);
            if (look.sqrMagnitude > 1e-6f) twin.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0f);

            // 口元を覆う手。一歩踏み出す間も覆ったまま
            var mouth = gaspSeconds > 0f ? Mathf.Clamp01((clock - GaspAt) / gaspSeconds) : (clock >= GaspAt ? 1f : 0f);
            twin.Pose(MouthPose, Gaze.Ease(mouth));

            if (clock >= ReleaseAt) Free();
        }

        /// <summary>戸口の奥から、立ち止まる所まで歩く秒</summary>
        float OutSpan
        {
            get { return (Vector3.Distance(Flat(twinInside), Flat(twinOut)) + Vector3.Distance(Flat(twinOut), Flat(stopAt))) / Mathf.Max(0.05f, outSpeed); }
        }

        /// <summary>目は体の前へ出ている（PlayerController の eyeLead）。立ち止まる所を体の芯から測るときの足し</summary>
        const float EyeLead = 0.22f;

        /// <summary>
        /// 片割れが立ち止まる所。戸口を出た所から、プレイヤーの目まで上から見て <see cref="stopApart"/> になる所までプレイヤーの方へ歩く。
        /// 戸口を出た所の方が近ければ、そこで立ち止まる。目は裏口の方へ向くと体の前へ出るので、体の芯から測って eyeLead ぶん足す
        /// </summary>
        public Vector3 StopPoint()
        {
            if (player == null) return twinOut;
            var d = Flat(player.transform.position - twinOut);
            var far = d.magnitude;
            var want = stopApart + EyeLead;
            if (far <= want || far < 1e-4f) return twinOut;
            return Clamp(twinOut + d / far * (far - want));
        }

        /// <summary>立ち止まる秒（場面 10 の頭から）</summary>
        public float StopAt { get { return comeOutAt + OutSpan; } }

        /// <summary>口元を覆い始める秒</summary>
        public float GaspAt { get { return StopAt + gaspDelay; } }

        /// <summary>一歩踏み出す秒</summary>
        public float StepAt { get { return GaspAt + gaspSeconds + gaspHold; } }

        /// <summary>封じを解いて、歩み寄れるようにする秒</summary>
        public float ReleaseAt { get { return StepAt + stepSeconds + releaseDelay; } }

        /// <summary>封じを解いて、歩み寄れるようにする。目は向けるのをやめ、その向きのまま渡す</summary>
        void Free()
        {
            beat = Beat.Approach;
            beatClock = 0f;
            Release();
        }

        /// <summary>
        /// 歩み寄る。片割れは口元の手を下ろし、少し遅れてプレイヤーの方へ寄る（卓と椅子は北を回り込む。テラスの上だけ）。
        /// プレイヤーが動かなくても、目と顔が <see cref="meetDistance"/> まで近づいたら頬の段へ
        /// </summary>
        void Approach(float dt)
        {
            if (twin != null)
            {
                var lower = lowerSeconds > 0f ? Mathf.Clamp01(beatClock / lowerSeconds) : 1f;
                twin.Pose(lower < 1f ? MouthPose : -1, 1f - Gaze.Ease(lower));
                var at = twin.transform.position;
                if (beatClock >= approachAfter && Apart > meetDistance && player != null)
                {
                    var goal = player.transform.position;
                    var path = Route(at, goal, tableBox);
                    var toward = Flat(path[0] - at);
                    if (toward.sqrMagnitude > 1e-6f)
                    {
                        var go = Mathf.Min(twinSpeed * dt, toward.magnitude);
                        at = Clamp(at + toward.normalized * go);
                    }
                }
                twin.transform.position = at;
                var look = TowardEye(at);
                if (look.sqrMagnitude > 1e-6f) twin.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0f);
            }
            if (!thinned && Apart <= ThinDistance) StartThin();
            // 片割れが繋がっていなければ（動作確認）、そのまま頬の段へ
            if (twin == null || Apart <= meetDistance) Meet();
        }

        /// <summary>足元 at が、卓 table のまわり（上から見て radius の内）にあるか。高さは見ない。確かめの道具が読む</summary>
        public static bool Within(Vector3 at, Vector3 table, float radius)
        {
            return new Vector2(at.x - table.x, at.z - table.z).magnitude <= radius;
        }

        /// <summary>
        /// from から to へ、卓と椅子の広がり box（上から見て。x の小・大、z の小・大）を避けて歩く道の点（from は入れない）。
        /// まっすぐ行けなければ、卓の北の二つの角（テラスの北の縁の側。南は家の壁との間が狭い）を回る
        /// </summary>
        public static List<Vector3> Route(Vector3 from, Vector3 to, Vector4 box)
        {
            var path = new List<Vector3>();
            var y = to.y;
            var nw = new Vector3(box.x, y, box.w);
            var ne = new Vector3(box.y, y, box.w);
            var at = from;
            for (var i = 0; i < 3 && Crosses(at, to, box); i++)
            {
                // 角のうち、いまの所からまっすぐ行ける物で、行き先に近い方
                Vector3? next = null;
                foreach (var c in new[] { ne, nw })
                {
                    if (Flat(c - at).sqrMagnitude < 1e-6f || Crosses(at, c, box)) continue;
                    if (next == null || Flat(c - to).sqrMagnitude < Flat(next.Value - to).sqrMagnitude) next = c;
                }
                if (next == null) break;
                path.Add(next.Value);
                at = next.Value;
            }
            path.Add(to);
            return path;
        }

        /// <summary>上から見て、a から b への線が広がり box の内を通るか（縁をなぞるのは通らない）</summary>
        public static bool Crosses(Vector3 a, Vector3 b, Vector4 box)
        {
            const float Skin = 1e-3f;
            float t0 = 0f, t1 = 1f;
            var d = new Vector2(b.x - a.x, b.z - a.z);
            var lo = new Vector2(box.x + Skin, box.z + Skin);
            var hi = new Vector2(box.y - Skin, box.w - Skin);
            for (var axis = 0; axis < 2; axis++)
            {
                var p = axis == 0 ? a.x : a.z;
                var q = axis == 0 ? d.x : d.y;
                var min = axis == 0 ? lo.x : lo.y;
                var max = axis == 0 ? hi.x : hi.y;
                if (Mathf.Abs(q) < 1e-8f)
                {
                    if (p < min || p > max) return false;
                    continue;
                }
                var u0 = (min - p) / q;
                var u1 = (max - p) / q;
                if (u0 > u1) { var s = u0; u0 = u1; u1 = s; }
                t0 = Mathf.Max(t0, u0);
                t1 = Mathf.Min(t1, u1);
                if (t0 > t1) return false;
            }
            return true;
        }

        /// <summary>近づいた。歩きと見回しを封じ、目を片割れの顔へ向ける。片割れはもう半歩寄る</summary>
        void Meet()
        {
            beat = Beat.Touch;
            beatClock = 0f;
            if (player != null)
            {
                player.HoldMove(this);
                player.HoldLook(this);
            }
            Attend(touchLookSeconds);
            if (twin == null) return;
            twin.Pose(-1, 0f);
            touchFrom = twin.transform.position;
            var eye = player != null && player.Eye != null ? player.Eye.position : touchFrom;
            var away = Flat(touchFrom - eye);
            away = away.sqrMagnitude > 1e-6f ? away.normalized : Vector3.forward;
            touchTo = new Vector3(eye.x, touchFrom.y, eye.z) + away * touchApart;
        }

        /// <summary>もう半歩寄って、手を頬へ伸ばす。触れた所で場面 10 の曲を入れ、触れたまま少し置いてモンタージュへ</summary>
        void Touch()
        {
            var r = reachSeconds > 0f ? Mathf.Clamp01((beatClock - stepInSeconds) / reachSeconds) : (beatClock >= stepInSeconds ? 1f : 0f);
            if (twin != null)
            {
                var k = stepInSeconds > 0f ? Mathf.Clamp01(beatClock / stepInSeconds) : 1f;
                var at = Vector3.Lerp(touchFrom, touchTo, Gaze.Ease(k));
                twin.transform.position = at;
                var look = TowardEye(at);
                if (look.sqrMagnitude > 1e-6f) twin.transform.rotation = Quaternion.Euler(0f, Mathf.Atan2(look.x, look.z) * Mathf.Rad2Deg, 0f);
                twin.Pose(CheekPose, Gaze.Ease(r));
            }
            if (!touched && r >= 1f)
            {
                touched = true;
                MusicBed.Play(MusicCue.Reunion, musicIn);
            }
            if (beatClock >= stepInSeconds + reachSeconds + holdSeconds)
            {
                beat = Beat.Montage;
                beatClock = 0f;
                page = -1;
                Frame(0);
            }
        }

        // ---- モンタージュ -----------------------------------------------------------

        /// <summary>
        /// (a) は決まった秒だけ出して (b) へ。(b) は (a) と一度行き来し、少し置いてから独白を出し、E で送る。送り終えたら (c)。
        /// (c) は替わって少し置いてから聞こえた言葉を出し、E で送ると今の場面へ戻る。連続したコマ（<see cref="Reel"/>）があれば (c) は <see cref="Resume"/> が流す
        /// </summary>
        void Flash(float dt, bool press)
        {
            frameClock += dt;
            switch (frame)
            {
                case 0:
                    if (frameClock >= mirrorSeconds) Frame(1);
                    break;
                case 1:
                    if (glances < 2)
                    {
                        // 片割れの口元と映った自分の口元を一度行き来する。文が答えを言う前に、同じ顔だと目で分かるようにする
                        if (frameClock < (glances == 0 ? twinGlance : mirrorAgain)) break;
                        glances++;
                        frameClock = 0f;
                        Show(glances == 1 ? mirrorShot : twinShot);
                        break;
                    }
                    if (Words(press, Reunion.SameFaceLines)) Frame(2);
                    break;
                case 2:
                    if (reel != null ? Resume(press) : Words(press, new[] { Reunion.Voice })) Back();
                    break;
            }
        }

        /// <summary>
        /// いまの一枚の上の字。替わって <see cref="wordsAfter"/> 秒で一ページ目を出し、press で送る。送り終えたら（文面が無ければ置いた後に）true
        /// </summary>
        bool Words(bool press, IReadOnlyList<string> lines)
        {
            if (page < 0)
            {
                if (frameClock < wordsAfter) return false;
                return Turn(lines);
            }
            return press && Turn(lines);
        }

        /// <summary>モンタージュの n 枚目に替える。暗転を挟まず、次のフレームで切り替える</summary>
        void Frame(int n)
        {
            frame = n;
            frameClock = 0f;
            glances = mirrorShot != null && twinShot != null ? 0 : 2;
            page = -1;
            voice = null;
            voiceShown = 0;
            if (n == 2 && reel != null) Show(reel.Sheet, reel.Cell(0));
            else Show(n == 0 ? mirrorShot : n == 1 ? twinShot : gardenShot);
        }

        /// <summary>今の場面へ戻る（頬の手のまま）。最後の独白の一ページ目を出す</summary>
        void Back()
        {
            Show(null);
            frame = -1;
            beat = Beat.Last;
            beatClock = 0f;
            page = -1;
            if (Turn(Reunion.LastLines)) Call();
        }

        /// <summary>モンタージュの絵を出す。null で伏せる（その場の絵に戻る）</summary>
        void Show(Texture2D shot)
        {
            Show(shot, new Rect(0f, 0f, 1f, 1f));
        }

        /// <summary>絵のuvの範囲だけを出す。連続したコマは1枚のテクスチャに並んでいるので写す範囲だけを替える</summary>
        void Show(Texture2D shot, Rect uv)
        {
            if (montageRoot == null || picture == null) return;
            picture.texture = shot;
            picture.uvRect = uv;
            montageRoot.SetActive(shot != null);
        }

        /// <summary>
        /// 三枚目を場面6の続きとして流す。途切れたコマから女性が歩き終えるまでを流す。その後で最後のコマの上へ聞き取れなかった言葉を左から一字ずつ出す。
        /// 出している途中のpressは受けない。出し終えてからのpressでtrueを返す
        /// </summary>
        bool Resume(bool press)
        {
            Show(reel.Sheet, reel.Cell(GardenReel.Frame(frameClock, reel.Frames)));
            if (voice == null) voice = Reunion.Voice;
            var n = GardenReel.Shown(frameClock, reel.Frames, wordsAfter, reel.VoiceSeconds, voice.Length);
            var whole = n >= voice.Length;
            if (n == voiceShown) return whole && press;
            voiceShown = n;
            page = 0;
            // 出している途中は送れないので送りの印を付けない
            if (hud != null) hud.SetSubtitle(GardenReel.Upto(voice, n), SubtitleKind.Line, whole);
            if (whole) ConsoleLog.Said(voice);
            return false;
        }

        /// <summary>
        /// モンタージュの絵を敷く Canvas を作る。3D の絵の上、粗い画面（HUD）の下に重ねる。
        /// 絵はゲームの見え方で撮った 320×180 を最近傍で引き伸ばす。縦横比が違う画面では、はみ出す側を切る
        /// </summary>
        void Montage()
        {
            if (montageRoot != null || (mirrorShot == null && twinShot == null && gardenShot == null)) return;
            montageRoot = new GameObject("ReunionMontage", typeof(RectTransform), typeof(Canvas));
            if (montageRoot.scene != gameObject.scene) SceneManager.MoveGameObjectToScene(montageRoot, gameObject.scene);
            var canvas = montageRoot.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UiLens.ShowOrder - 1;
            var pic = new GameObject("Picture", typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
            pic.transform.SetParent(montageRoot.transform, false);
            var rect = (RectTransform)pic.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            picture = pic.GetComponent<RawImage>();
            picture.raycastTarget = false;
            var fit = pic.GetComponent<AspectRatioFitter>();
            fit.aspectRatio = 16f / 9f;
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            montageRoot.SetActive(false);
        }

        // ---- 名を呼ぶ -------------------------------------------------------------

        /// <summary>最後の独白を送った。片割れの口が動き始める（名を呼ぶ一行は少し後）</summary>
        void Call()
        {
            beat = Beat.Words;
            beatClock = 0f;
            page = -1;
            ResetAsk();
        }

        void ResetAsk()
        {
            canAsk = false;
            askClock = -1f;
            rowShown = -1;
            settled = false;
            canClose = false;
        }

        /// <summary>
        /// 口が動き出して<see cref="callDelay"/>秒で名を呼ぶ一行（記憶の頭の名を呼ぶ声と同じ帯）を出す。
        /// <see cref="askAgain"/>がfalseなら右上の主人公の行も同時に出し、口が止まって<see cref="nameHold"/>秒置いてからEで暗転へ進む。trueなら口が止まってから聞き返す案内を出す
        /// </summary>
        void Words(float dt, bool press)
        {
            if (page < 0)
            {
                if (beatClock < callDelay) return;
                page = 0;
                // 1 度目は名を聞き取れない。字幕も右上の行と同じく名の所を空けて出す。名は 2 度目の口の動きと一緒に両方へ入る
                var line = askAgain ? Reunion.TwinSaysUpTo(0) : Reunion.TwinSays;
                // この字幕はまだEで送れないので送りの印を出さない
                if (hud != null) hud.SetSubtitle(line, SubtitleKind.Line, false);
                ConsoleLog.Said(line);
                // 初めて呼ばれた時は名の所だけが空いた行を出す。場面 5・7 で最後に残る鉤括弧と、場面 1 の「利用者: 『 』」と同じ、空の名
                if (caption != null) caption.text = askAgain ? RowType.Named(Reunion.Row, 0) : Reunion.Row;
                if (askAgain) NameCursor(0);
                return;
            }
            if (CanClose)
            {
                if (press) Close();
                return;
            }
            if (!askAgain)
            {
                if (beatClock >= mouthSeconds + nameHold) Closable();
                return;
            }
            if (askClock >= 0f)
            {
                AskedAgain(dt);
                return;
            }
            if (!canAsk)
            {
                if (beatClock < mouthSeconds) return;
                canAsk = true;
                if (hud != null) hud.SetPromptLow(HudView.Prompt(GardenMemoryDirector.AskAgain));
                return;
            }
            if (!press) return;
            canAsk = false;
            askClock = 0f;
            if (hud != null) { hud.SetSubtitle(null); hud.SetPrompt(null); }
            // 向きは乗り出す前に決める。途中で測り直すと目が顔に近いので向きが揺れる
            leanTo = player != null && player.Eye != null ? Flat(Face() - player.Eye.position).normalized : Vector3.zero;
        }

        /// <summary>
        /// 右上の行の名の、shown字まで入った所にカーソルを出す。場面1の走査条件で空いたまま点滅していた名の欄と同じ物が、ここで埋まる。
        /// 名が全部入ったら消す
        /// </summary>
        void NameCursor(int shown)
        {
            var cursor = TextCursor.On(caption);
            if (cursor == null) return;
            var row = Reunion.Row;
            cursor.After(shown < RowType.NameLength(row) ? row.IndexOf(RowDrain.Open) + shown : -1);
        }

        /// <summary>
        /// 聞き返した後の進行。身を乗り出して乗り出しきった所で片割れの口が2度目に動き、同じ間で字幕と右上の行の名を1字ずつ入れる。
        /// 口の動きと身の戻りが両方終わったら息を吸う。名が入りきって<see cref="nameHold"/>秒が過ぎたら送りの印を付けてEで暗転へ進めるようにする
        /// </summary>
        void AskedAgain(float dt)
        {
            askClock += dt;
            if (!settled) Lean();
            var t = askClock - LeanForm.Out;
            if (t < 0f) return;
            var row = Reunion.Row;
            var n = RowType.Shown(t, mouthSeconds, RowType.NameLength(row));
            if (n != rowShown)
            {
                rowShown = n;
                if (caption != null) caption.text = RowType.Named(row, n);
                NameCursor(n);
                if (hud != null) hud.SetSubtitle(Reunion.TwinSaysUpTo(n), SubtitleKind.Line, false);
                if (n >= RowType.NameLength(row)) ConsoleLog.Said(Reunion.TwinSays);
            }
            if (!settled && askClock >= AskSeconds)
            {
                settled = true;
                Inhale();
                if (player != null) player.EyeOffset = Vector3.zero;
            }
            if (askClock >= CloseSeconds) Closable();
        }

        /// <summary>送りの印を付けて、Eで暗転へ進めるようにする</summary>
        void Closable()
        {
            canClose = true;
            if (hud != null) hud.SetSubtitle(Reunion.TwinSays, SubtitleKind.Line, true);
        }

        /// <summary>
        /// 名が入りきった所で、主人公が深く息を吸う。庭の記憶の頭の息と同じ音。
        /// 原作に答える文は無いので、名を受け取った事は息と右上の行だけで見せる
        /// </summary>
        void Inhale()
        {
            var clip = garden != null ? garden.Breath : null;
            if (clip == null || !Application.isPlaying) return;
            var voice = gameObject.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.spatialBlend = 0f;
            voice.PlayOneShot(clip, breathVolume);
        }

        /// <summary>身の乗り出しの形。場面6と同じ値を使う</summary>
        LeanShape LeanForm { get { return garden != null ? garden.LeanForm : LeanShape.Default; } }

        /// <summary>聞き返してからEで暗転へ進めるようになるまでの秒。名が入りきって<see cref="nameHold"/>秒が過ぎた時と、身が戻った時の遅い方</summary>
        public float CloseSeconds { get { return Mathf.Max(AskSeconds, LeanForm.Out + mouthSeconds + nameHold); } }

        /// <summary>聞き返してから2度目の口の動きと身の戻りが終わるまでの秒</summary>
        public float AskSeconds
        {
            get
            {
                var shape = LeanForm;
                return shape.Out + Mathf.Max(mouthSeconds, shape.Hold + shape.Back);
            }
        }

        /// <summary>
        /// 目が片割れの顔の方へ少し出て戻る。場面6の身の乗り出しと同じ形（<see cref="LeanShape"/>）。
        /// EyeOffsetは体から見たずれなので世界の向きを体の向きに直して渡す。見回しと歩きを封じている間もPlayerControllerが毎フレーム目に加える
        /// </summary>
        void Lean()
        {
            if (player == null) return;
            player.EyeOffset = LeanForm.Offset(askClock, player.transform.InverseTransformDirection(leanTo));
        }

        /// <summary>名を呼ぶ口が動き出してからの秒。聞き返して乗り出しきった後は2度目の呼びかけの秒</summary>
        float MouthClock
        {
            get
            {
                var leanOut = LeanForm.Out;
                return askClock >= leanOut ? askClock - leanOut : beatClock;
            }
        }

        // ---- 音と表情 -------------------------------------------------------------

        /// <summary>戸が開いた後、朝の暮らしの音を村の曲と同じ秒で絞る</summary>
        void Hush(float dt)
        {
            if (!doorOpened || lifeFrom.Count != lifeSounds.Length) return;
            var k = hushSeconds > 0f ? Mathf.Clamp01((clock - openAt) / hushSeconds) : 1f;
            for (var i = 0; i < lifeSounds.Length; i++)
            {
                var s = lifeSounds[i];
                if (s == null) continue;
                s.volume = lifeFrom[i] * (1f - k);
                if (k >= 1f && s.isPlaying) s.Stop();
            }
        }

        /// <summary>
        /// 同じシーンの場面6の演出。朝の村では無効になっているので無効の物も探す
        /// </summary>
        GardenMemoryDirector FindGarden()
        {
            foreach (var g in FindObjectsByType<GardenMemoryDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (g.gameObject.scene == gameObject.scene) return g;
            return null;
        }

        /// <summary>場面6の記憶の切れた距離を越えた。環境音と片割れの足音を細くし始める。場面10の間に一度だけ起きる</summary>
        void StartThin()
        {
            thinned = true;
            thin = new ThinBeats(garden != null ? garden.ThinSeconds : 0.3f, thinHold, thinBack);
            thinClock = 0f;
            duckFrom = ambience != null ? ambience.Duck : 1f;
            stepsFrom = steps != null ? steps.volume : 0f;
        }

        /// <summary>
        /// 細る、0のままおく、戻すを進める。頬の段へ進んでも戻しきるまで続ける。
        /// 書くのは環境音の倍率と片割れの足音だけ。暮らしの音（<see cref="Hush"/>）と曲（<see cref="MusicBed"/>）は別の音源なので重ならない
        /// </summary>
        void Thin(float dt)
        {
            if (thinClock < 0f) return;
            thinClock += dt;
            if (thinClock >= thin.End) { EndThin(); return; }
            SetThin(thin.Level(thinClock));
        }

        /// <summary>細る前の大きさへ戻して終える。細っていなければ何もしない</summary>
        void EndThin()
        {
            if (thinClock < 0f) return;
            thinClock = -1f;
            SetThin(1f);
        }

        void SetThin(float k)
        {
            if (ambience != null) ambience.Duck = duckFrom * k;
            if (steps != null) steps.volume = stepsFrom * k;
        }

        /// <summary>
        /// 片割れの表情。口元を覆い始める所で気づき（<see cref="NoticeMood"/>）、歩み寄るにつれてこみ上げ（<see cref="WellMood"/>。主との隔たりで決める）、
        /// 手を伸ばす所から最後の独白まで頬に触れる顔（<see cref="TouchMood"/>）、名を呼ぶ所からは笑う（<see cref="NameMood"/>）。
        /// 目の玉は気づいた時から主の目を見る。頭の傾きとうつむきは、歩み寄る間に戻す
        /// </summary>
        void Express(float dt)
        {
            if (twin == null) return;
            var step = moodSeconds > 0f ? dt / moodSeconds : 1f;
            var noticed = beat != Beat.Door || clock >= GaspAt;
            var near = beat == Beat.Door ? 0f : beat == Beat.Approach ? Mathf.InverseLerp(stopApart, meetDistance, Apart) : 1f;
            var calls = beat == Beat.Words;
            var touches = !calls && (beat > Beat.Touch || (beat == Beat.Touch && beatClock >= stepInSeconds));
            for (var i = 0; i < Moods; i++)
            {
                var want = i == NameMood ? (calls ? 1f : 0f)
                    : i == TouchMood ? (touches ? 1f : 0f)
                    : calls || touches || !noticed ? 0f
                    : i == WellMood ? near : 1f - near;
                moods[i] = Mathf.MoveTowards(moods[i], want, step);
                // 歩み寄る何秒ものあいだ表情が動き続ける。その間も瞬かせる
                twin.Mood(i, Gaze.Ease(moods[i]), beat != Beat.Approach);
            }
            lean = Mathf.MoveTowards(lean, noticed ? 1f - near : 0f, step);
            twin.Lean(tiltDegrees * Gaze.Ease(lean), bowDegrees * Gaze.Ease(lean));
            twin.Eyes(Gaze.Ease(Mathf.Clamp01(moods[NoticeMood] + moods[WellMood] + moods[TouchMood] + moods[NameMood])));
            if (!blinked && beat == Beat.Touch && beatClock >= stepInSeconds + reachSeconds + touchBlink)
            {
                blinked = true;
                twin.Blink(touchBlinkShut);
            }
            // 口が大きく開くのは手で隠れる間だけ。眉と瞼は歩み寄る間に少しずつ移るが、口は手を下ろすのに合わせて閉じる
            var uncovered = beat == Beat.Door ? 0f : beat == Beat.Approach && lowerSeconds > 0f ? Gaze.Ease(Mathf.Clamp01(beatClock / lowerSeconds)) : 1f;
            var part = beat == Beat.Approach ? PartAt(partOpen, partNear, partFar, Apart) : 0f;
            var goal = Mathf.Max(noticeOpen * Gaze.Ease(moods[NoticeMood]) * (1f - uncovered), part);
            parted = Mathf.MoveTowards(parted, goal, moodSeconds > 0f ? noticeOpen * 2f * dt / moodSeconds : noticeOpen);
            var open = parted;
            if (beat == Beat.Words && MouthClock < mouthSeconds)
            {
                // 二つの音（ロ・ーズ）。こまに刻んで開け閉めする
                var tick = Mathf.Floor(MouthClock * PersonMotion.Fps);
                open = mouthOpen * Mathf.Abs(Mathf.Sin(tick / (PersonMotion.Fps * mouthSeconds) * Mathf.PI * 2f));
            }
            twin.Mood(SpeakMood, calls ? open / Mathf.Max(0.1f, mouthOpen) : 0f);
            twin.Jaw(open);
        }

        /// <summary>歩み寄る間の口の開き（度）。隔たり apart が far より遠ければ open、near より近ければ閉じる</summary>
        public static float PartAt(float open, float near, float far, float apart)
        {
            return open * Mathf.InverseLerp(near, far, apart);
        }

        /// <summary>片割れが歩いた長さで、一歩ごとに足音を鳴らす</summary>
        void Footsteps()
        {
            if (twin == null) return;
            var at = twin.transform.position;
            var moved = Flat(at - lastTwin).magnitude;
            lastTwin = at;
            if (moved < 1e-5f) return;
            stepLeft -= moved;
            if (stepLeft > 0f) return;
            stepLeft += stepStride;
            if (steps == null || stepClips.Length == 0 || !Application.isPlaying) return;
            steps.transform.position = at;
            var clip = stepClips[stepNext % stepClips.Length];
            stepNext += 3;
            if (clip != null) steps.PlayOneShot(clip);
        }

        // ---- 暗転とエンディング --------------------------------------------------------

        /// <summary>名を呼ぶ一行を送った。黒へ落とし始め、環境音を絞る。右上の行は黒に沈むまで残す</summary>
        void Close()
        {
            beat = Beat.Closing;
            beatClock = 0f;
            // 音を細くする動きが残っていてもここからは暗転の絞りだけが音源に書く
            thinClock = -1f;
            if (hud != null) hud.SetSubtitle(null);
            // 場面 10 の曲も、黒へ落とすのと同じ秒で消す。エンディングの曲はエンディングの場面が鳴らす
            MusicBed.FadeOut(blackSeconds);
            // 環境音は黒へ落とすのに合わせて絞る。村の環境音は毎フレーム大きさを書くので止める
            if (ambience != null) ambience.enabled = false;
            quieted.Clear();
            quietFrom.Clear();
            // 絞るのは村のシーンの音源だけ。場面をまたいで残る音源（曲など）は、それを持つ者に任せる
            foreach (var s in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (s == null || !s.isPlaying || s.gameObject.scene != gameObject.scene) continue;
                quieted.Add(s);
                quietFrom.Add(s.volume);
            }
        }

        /// <summary>黒へ落とし始めてから、エンディングを読むまでの秒</summary>
        public float EndAt { get { return blackSeconds + blackHold; } }

        void Closing(float dt)
        {
            var t = beatClock;
            // 黒へ落とす（場面 10 の終わりだけ暗転を使う。ゲーム設計 8 節）
            var k = blackSeconds > 0f ? Mathf.Clamp01(t / blackSeconds) : 1f;
            if (hud != null) hud.SetFade(k);
            for (var i = 0; i < quieted.Count; i++)
                if (quieted[i] != null) quieted[i].volume = quietFrom[i] * (1f - k);
            if (k >= 1f && quieted.Count > 0)
            {
                foreach (var s in quieted) if (s != null) s.Stop();
                quieted.Clear();
                quietFrom.Clear();
            }
            if (k >= 1f)
            {
                if (faceLight != null) faceLight.enabled = false;
                if (caption != null) caption.text = string.Empty;
            }
            if (t >= EndAt) Finish();
        }

        /// <summary>
        /// クリアの印を付けて、エンディング（<see cref="nextScene"/>）を読む。エンディングは黒から始まる（イグニッションの音から）。
        /// まだ組み立ての一覧に無ければ、タイトルの画面へ戻る。どちらも無ければ黒のまま「（仮）続く」
        /// </summary>
        void Finish()
        {
            beat = Beat.Done;
            if (!cleared)
            {
                cleared = true;
                SaveStore.MarkCleared();
            }
            if (!Application.isPlaying) return;
            var next = Next;
            if (next != null)
            {
                SceneManager.LoadScene(next);
                return;
            }
            if (!SaveFlow.ToTitle() && hud != null) hud.SetCenter(SceneFlow.ToBeContinued);
        }

        // ---- 目を向ける・封じる ---------------------------------------------------

        void Attend(float seconds)
        {
            if (player == null) return;
            attending = true;
            player.HoldLook(this);
            player.HoldMove(this);
            // 追うのは頭の骨。目の真ん中までのずれは今の形で決める（片割れはいつもプレイヤーの方を向いているので、ずれの向きは変わらない）
            var at = Face();
            if (face != null) player.Follow(face, at - face.position, seconds);
            else if (twin != null) player.Follow(twin.transform, at - twin.transform.position, seconds);
        }

        void Release()
        {
            if (player == null) return;
            if (attending || player.Facing) player.StopFacing();
            attending = false;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        // ---- 道 -----------------------------------------------------------------

        /// <summary>戸の開き具合（0 で閉じ、1 で開き切る）の形に置く</summary>
        void DoorAt(float amount)
        {
            if (door == null) return;
            if (!doorKnown) { doorClosed = door.localRotation; doorKnown = true; }
            door.localRotation = doorClosed * Quaternion.Euler(0f, doorOpenYaw * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(amount)), 0f);
        }

        /// <summary>at からプレイヤーの目の方の、水平の向き（長さ 1）</summary>
        Vector3 TowardEye(Vector3 at)
        {
            if (player == null || player.Eye == null) return Vector3.zero;
            var d = Flat(player.Eye.position - at);
            return d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.zero;
        }

        /// <summary>テラスの上に収める</summary>
        Vector3 Clamp(Vector3 p)
        {
            return new Vector3(Mathf.Clamp(p.x, walkArea.x, walkArea.y), walkY, Mathf.Clamp(p.z, walkArea.z, walkArea.w));
        }

        static float Toward(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        // ---- 記憶する・思い出す -----------------------------------------------------

        public string MemoryKey { get { return "reunion"; } }

        /// <summary>場面 9 の間は邪魔しない。場面 10 を流している間は残さない（記憶するは場面 10 の頭を書く）</summary>
        public bool Settled { get { return beat == Beat.Off || beat == Beat.Waiting || beat == Beat.Musing; } }

        public string Capture() { return null; }

        /// <summary>場面 10 は頭からしか始まらない。テーブルの独白の間に記憶した物は、テーブルを調べる前に戻る</summary>
        public void Restore(string data) { }
    }
}
