using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 場面 6（庭の記憶）の段の進行（シナリオ設計書 10 節、作り込みの設計書 5 節）。村（<c>Village.unity</c>）の夕方で、
    /// 片割れの目に入って庭を見る。
    ///
    /// 1. **名を呼ばれる**（頭）。夕日の側の小路で花に水を撒いていた女性（過去の主人公）が振り返り、主（片割れ）の名を呼ぶ。女性は夕日を背にしていて、顔は影。
    ///    黒から明けると主が深く息を吸う。目を女性の顔へ 1 秒で回して追い、見回しと歩きを封じる。
    ///    口が動くあいだ、字幕は口に合わせて左から一字ずつ出て、曲と環境音と水の音は 2 割まで下がる（声の所だけ音が抜ける）。
    ///    字幕は聞き取れた所だけの形（<see cref="GardenMemory.Call"/>）。出終えると案内「E/　聞き返す」が出て、E で送る
    /// 2. **身を乗り出す**。送ると、聞き返すように目が少し前へ出て戻る
    /// 3. **庭を見る**。女性は向き直って水を撒く。座ったまま首の届く範囲で見回せる。歩けない。
    ///    頭で主人公の考えが 1 ページ出る。足元・空・花にはピン（<see cref="SightPins"/>）が立ち、目を向けると案内が出て、E で考えが出る（<see cref="GardenSight"/>、文面は <see cref="GardenMemory"/>）。
    ///    花の考えは場面 7 の「やはりスコットランド」の元なので、読むまで女性は気づかない
    ///    主は片割れなので、下はほかの場面より深く（<see cref="pitchDown"/>）向けられる
    /// 4. **女性の板**。女性に目を留めると女性の左（トンネルと反対）に板が出る。名前は文字化けで、二行目は薄い色の「防壁あり」（<see cref="HoloPanel.Locked"/>）。
    ///    潜る案内は出さない。E を押すと二行目が少し明るくなって小さな途切れの音が鳴る（弾かれた）
    /// 5. **視線で進む**。花の考えを読み、女性から目を離していた時間が合わせて <see cref="awayNeed"/> 秒あって、その後で女性に <see cref="noticeDwell"/> 秒目を留めると、
    ///    女性が気づいて水を止め、こちらを向き、ホースを置いて歩いてくる。ただし板を <see cref="boardNeed"/> 秒見せるまでは気づかない。
    ///    自分では進めない人のために、考えを読んでいない時間が <see cref="noticeLatest"/> 秒になったら花の考えを自動で出し、読み終えたら目を女性へ向けて同じ流れを始める。
    ///    歩き出したら目は女性の顔へ向いて追う
    /// 6. **途切れる**。顔の上半分が影のまま口元が見えた所（目から <see cref="cutDistance"/>）で、足音と環境音が <see cref="thinSeconds"/> 秒で細り、直に切れる。
    ///    途切れた次のフレームに、行き先（<see cref="nextScene"/>、場面 7 の <c>Notice</c>）を読む。空なら、黒と「（仮）続く」で止める
    ///
    /// **逆光。** 日は主の目から見て女性の頭の近くにある（BuildVillageSky）。女性の色は沈めて正面を影にし、
    /// 女性の後ろの二つの灯り（<see cref="rims"/>。女性だけを照らす描画の層）で髪と肩と腕の縁に暖色の細い光を入れる。
    /// 寄ってくると口元だけを照らす灯り（<see cref="mouthLight"/>、テラスの照り返しの見立て）が上がり、顔の上半分は影のまま口元が見える
    ///
    /// **曲**（音楽の設計書 5 節）は、記憶の頭で庭の曲（<see cref="MusicCue.Garden"/>）を流し、途切れる瞬間に途切れの音と一緒に直に止める（<see cref="MusicBed"/>）。
    /// 村の入口の曲（<see cref="MusicCue.Village"/>）は、場面 6 として開いた時は鳴らさない（<see cref="MusicTable.Arrival"/>）
    ///
    /// **村は場面 9 と同じシーン。** どちらで入ったかは <see cref="GardenHandoff"/> で受け取る。立っていなければ何もせず、
    /// 場面 6 の物（女性・主の体・ホース、<see cref="memory"/> の下）は伏せたまま、場面 9 のまま始まる。
    /// 立っていれば、時刻を夕方にし、場面 6 の物を起こし、場面 9 の物（格子戸、<see cref="morningOnly"/>）を切り、主の椅子（<see cref="turnedChair"/>）を夕日の方へ回す。
    /// 時刻は Awake で替える。セーブの流れ（<see cref="SaveFlow"/>）が sceneLoaded で村の時刻から場面の番号を決めるため
    ///
    /// **記憶するは場面の頭を残す**（<see cref="ISceneMemory"/>）。短い受け身の場面なので、途中の形は残さない。
    /// 流している間は <see cref="Settled"/> が false で、記憶するは場面の頭（夕方の村＝場面 6）を書く
    ///
    /// **女性の時計は二つに分ける。** 名を呼ぶ頭のあいだは記憶の時計（<see cref="Clock"/>）で振り返りと口を動かし、
    /// E で送ってからは庭の時計（<see cref="Garden"/>）で向き直り・水を進める。歩きの線（<see cref="Mover"/>）は、
    /// 女性が気づいた時（<see cref="NoticeAt"/>）から数える
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public sealed partial class GardenMemoryDirector : MonoBehaviour, ISceneMemory
    {
        /// <summary>段</summary>
        public enum Beat
        {
            /// <summary>場面 9。何もしない</summary>
            Off,
            /// <summary>頭。名を呼ぶ一行を E で送るのを待つ</summary>
            Calling,
            /// <summary>送った後。目が少し前へ出て戻る</summary>
            Leaning,
            /// <summary>庭を見る。女性が水を撒き、気づいて止め、歩いてくる</summary>
            Garden,
            /// <summary>途切れた</summary>
            Cut,
            /// <summary>場面 10 で、片割れの手首からもう一度見る。進めるのは <see cref="FamilyDirector"/>（<see cref="BeginRecall"/>）</summary>
            Recall,
        }

        /// <summary>聞き返す案内の言葉</summary>
        public const string AskAgain = "聞き返す";

        [Header("繋ぎ")]
        [SerializeField] PlayerController player;
        [SerializeField] HudView hud;
        [Tooltip("右上の見出し")]
        [SerializeField] TMP_Text caption;
        [SerializeField] HoloPanel panel;
        [SerializeField] VillageHour hour;
        [Tooltip("村の環境音。名を呼ぶ口元のあいだと途切れで一時に下げる")]
        [SerializeField] VillageAmbience ambience;
        [Tooltip("場面 6 だけで起こす物の入れ物（女性・主の体・ホース）。シーンには伏せて置く")]
        [SerializeField] GameObject memory;
        [Tooltip("場面 9 の物。場面 6 の間は切る（格子戸）")]
        [SerializeField] Behaviour[] morningOnly = new Behaviour[0];

        [Header("鮮明な記憶")]
        [Tooltip("角の白い膜の強さ。場面 4 の記憶（1）より薄くする。この記憶だけ違和感が無く、思い出というには鮮明")]
        [SerializeField, Range(0f, 1f)] float haze = 0.35f;

        [Header("主の体")]
        [Tooltip("主の足元と体の向き。目がここから前へ eyeLead、上へ seatEyeHeight に来るよう、組み立てが座った体の目から決める")]
        [SerializeField] Transform seat;
        [SerializeField] float seatEyeHeight = 1.1f;
        [Tooltip("主が座る椅子（卓の北の一脚）。朝の村では卓へ向いていて、場面 6 の間だけ夕日の方へ回す")]
        [SerializeField] Transform turnedChair;
        [Tooltip("回した椅子の向き。度（+z が 0 で東回り）")]
        [SerializeField] float turnedChairYaw = 318f;
        [Tooltip("下を向ける限り。度。主は片割れなので、主人公の胸を見せない 40 度のルール（PlayerController.PitchDownLimit）は要らない。膝と裾の先の足首とサンダルまで見下ろせるようにする")]
        [SerializeField] float pitchDown = 50f;

        [Header("女性")]
        [Tooltip("女性の根。歩く線を持つ")]
        [SerializeField] Mover woman;
        [SerializeField] PersonMotion womanMotion;
        [Tooltip("口を動かす骨（Bip01 MJaw）")]
        [SerializeField] Transform jaw;
        [Tooltip("水を撒くときに向く向き。度（+z が 0 で東回り）。花の縁の方")]
        [SerializeField] float flowerYaw = 270f;
        [SerializeField] GardenHose hose;
        [Tooltip("水の弧の粒。筒の子")]
        [SerializeField] ParticleSystem spray;

        [Header("音（素材が無ければ鳴らさない）")]
        [Tooltip("手元の水の音。筒に付けた 3D の輪")]
        [SerializeField] AudioSource water;
        [Tooltip("ホースを止める音。筒に付けた単発")]
        [SerializeField] AudioSource stop;
        [Tooltip("途切れと雑音と息を鳴らす耳の音源（2D）")]
        [SerializeField] AudioSource noise;
        [Tooltip("名を呼ぶ口元が動く間の、途切れと雑音。口の長さで切る")]
        [SerializeField] AudioClip glitch;
        [Tooltip("途切れと雑音の大きさ")]
        [SerializeField, Range(0f, 1f)] float glitchVolume = 0.55f;
        [Tooltip("終わりに途切れる瞬間の音")]
        [SerializeField] AudioClip cut;
        [Tooltip("記憶が明ける所の、主の深い吸う息")]
        [SerializeField] AudioClip breath;
        [SerializeField, Range(0f, 1f)] float breathVolume = 0.5f;
        [Tooltip("水の音の大きさ")]
        [SerializeField, Range(0f, 1f)] float waterVolume = 0.7f;
        [Tooltip("水の音を立ち上げ・落とす秒")]
        [SerializeField] float waterFade = 0.25f;
        [Tooltip("女性の足音を鳴らす音源（女性の根の子の 3D）")]
        [SerializeField] AudioSource steps;
        [Tooltip("女性の足音。煉瓦の小路とテラス")]
        [SerializeField] AudioClip[] stepClips = new AudioClip[0];
        [SerializeField, Range(0f, 1f)] float stepVolume = 0.35f;

        [Header("頭（記憶の時計、秒）")]
        [Tooltip("黒から明ける秒。ほかの記憶の頭（DiveDirector.openSeconds）と同じ")]
        [SerializeField] float openSeconds = 0.6f;
        [Tooltip("振り返る秒。それまでは花の方を向いて水を撒いている")]
        [SerializeField] float turnAround = 0.5f;
        [Tooltip("口が動き出す秒（途切れの音も鳴らし、字幕を出し始める）")]
        [SerializeField] float voiceAt = 0.9f;
        [Tooltip("口が動いている秒")]
        [SerializeField] float mouthSeconds = 1.8f;
        [Tooltip("口の開き。度")]
        [SerializeField] float mouthOpen = 9f;

        [Header("呼ばれる口元へ画角を狭める")]
        [Tooltip("目が女性へ回る速さの上限。度/秒。75 度を 1.9 秒ほどで回る。1 秒で回ると、どこへ向いたのかを目で追えない")]
        [SerializeField] float turnRate = 75f;
        [Tooltip("口元へ寄っている間の画角。度（縦）。遠い女性の口が動いた事が分かる所まで狭める")]
        [SerializeField] float closeView = 26f;
        [Tooltip("画角を狭める秒と、乗り出した体を戻す時に画角を戻す秒")]
        [SerializeField] float closeIn = 0.9f;
        [SerializeField] float closeOut = 0.8f;
        [Tooltip("目が女性へ着くこの秒だけ前から、画角を狭め始める")]
        [SerializeField] float closeEarly = 0.5f;
        [Tooltip("画角を狭め始めてから口が動き出すまでの秒")]
        [SerializeField] float closeLead = 0.6f;
        [Tooltip("身を乗り出しきった時に、画角をさらに狭める割合")]
        [SerializeField, Range(0f, 0.5f)] float leanPush = 0.14f;
        [Tooltip("口元へ寄っている間の口元の灯りの強さ。寄ってきた時の強さ（mouthIntensity）に対する割合。口が動いた事だけが分かる明るさにする。顔を沈める割合（closeShade）が 0.35 の時、3 で口元と顎が沈める前と同じ明るさになる")]
        [SerializeField, Range(0f, 4f)] float closeLight = 3f;
        [Tooltip("画角を狭めきった時に、顔の色をさらに沈める割合。1 で変えない。0.35 で顔の肌が髪と同じ暗さになり、目と鼻筋の形が読めなくなる。口元は灯り（closeLight）が照らす")]
        [SerializeField, Range(0f, 1f)] float closeShade = 0.35f;

        [Header("音が抜ける")]
        [Tooltip("口が動くあいだの、曲と環境音と水の音の倍率")]
        [SerializeField, Range(0f, 1f)] float duckTo = 0.2f;
        [Tooltip("下げる秒と、戻す秒")]
        [SerializeField] float duckIn = 0.15f;
        [SerializeField] float duckOut = 0.6f;

        [Header("身を乗り出す（送ってからの秒）")]
        [SerializeField] float leanOut = 0.7f;
        [SerializeField] float leanHold = 0.5f;
        [SerializeField] float leanBack = 0.8f;
        [Tooltip("目が前へ出る長さ。m")]
        [SerializeField] float leanReach = 0.10f;
        [Tooltip("前へ出るときに下がる長さ。m")]
        [SerializeField] float leanDrop = 0.02f;

        [Header("庭（送ってからの秒）")]
        [Tooltip("女性が花の方へ向き直る")]
        [SerializeField] float turnBack = 1.2f;
        [Tooltip("水を撒き始める")]
        [SerializeField] float sprayAt = 1.8f;

        [Header("視線で進む")]
        [Tooltip("女性の顔・胸・腰のどれからもこの角度より外を見ていれば、目を離していることにする。度")]
        [SerializeField] float awayAngle = 35f;
        [Tooltip("目を離していた時間の合計がこれを越えたら、次に目を留めた時に女性が気づく。秒")]
        [SerializeField] float awayNeed = 4f;
        [Tooltip("目を留めて気づかせる秒（目を留める角度は板と同じ watchAngle）")]
        [SerializeField] float noticeDwell = 0.8f;
        [Tooltip("自分では見回さない人のための保険。考えを読んでいない時間がこの秒になったら、花の考えを出し、同じ流れを始める")]
        [SerializeField] float noticeLatest = 35f;
        [Tooltip("女性の板をこの秒だけ見せるまでは、女性は気づかない")]
        [SerializeField] float boardNeed = 1.2f;
        [Tooltip("保険の秒を過ぎてから花の考えを読み終えた人に、自分で女性へ目を戻す間として残す秒")]
        [SerializeField] float lastLook = 6f;
        [Tooltip("目を女性へ向けても板が出ない時に、待つのをやめる秒")]
        [SerializeField] float boardLatest = 5f;
        [Tooltip("気づいてから、引き金を離す（止める音）・こちらを向く・ホースを置いて歩き出すまでの秒")]
        [SerializeField] float stopAfter = 0.6f;
        [SerializeField] float lookAfter = 1.2f;
        [SerializeField] float walkAfter = 3.2f;

        [Header("途切れる")]
        [Tooltip("歩き出してから、女性の顔と主の目の隔たりがこれを切ったら途切れ始める。m")]
        [SerializeField] float cutDistance = 1.75f;
        [Tooltip("途切れ始めてから切れるまで。足音と環境音を細くする秒")]
        [SerializeField] float thinSeconds = 0.3f;
        [Tooltip("顔までの隔たりが縮まらなくても、女性が気づいてから、この秒と noticeLatest の差だけ経ったら切る")]
        [SerializeField] float cutLatest = 70f;

        [Header("逆光")]
        [Tooltip("遠いときの暗さ（色に掛ける）。正面は影")]
        [SerializeField, Range(0f, 1f)] float shadeDark = 0.4f;
        [Tooltip("途切れる所での暗さ。顔の上半分は影のまま")]
        [SerializeField, Range(0f, 1f)] float shadeNear = 0.45f;
        [Tooltip("縁の光の二つの灯り。女性の後ろの左右に置き、女性だけを照らす（描画の層）")]
        [SerializeField] Light[] rims = new Light[0];
        [Tooltip("縁の光の灯りを置く、女性の胸から目と反対へ向けた左右の角度（度）と、胸からの隔たり（m）と高さ（m）。横へ開きすぎるか低いと、こちらを向いた顔の両脇が光って目が光って見えた")]
        [SerializeField] float rimAngle = 20f;
        [SerializeField] float rimReach = 1.0f;
        [SerializeField] float rimLift = 0.8f;
        [SerializeField] float rimIntensity = 9f;
        [Tooltip("口元だけを照らす灯り（テラスの照り返しの見立て）。寄ってくると上がる。口元が影から少し出る程度にする（2.2 では顔の下半分が白く浮いて、面を当てたように見えた）")]
        [SerializeField] Light mouthLight;
        [SerializeField] float mouthIntensity = 0.75f;
        [Tooltip("口元の灯りが点き始める隔たりと、上がりきる隔たり。m")]
        [SerializeField] float mouthFrom = 3.0f;
        [SerializeField] float mouthFull = 1.8f;

        [Header("板")]
        [Tooltip("目の中央からこの角度の内側にいれば留めたことにする。度")]
        [SerializeField] float watchAngle = 12f;
        [Tooltip("目を留めてから板が出るまで。秒")]
        [SerializeField] float watchSeconds = 0.5f;
        [Tooltip("画面の端からこれだけ外へ出るまでは板を消さない。画面の幅・高さに対する割合")]
        [SerializeField] float edgeMargin = 0.08f;
        [Tooltip("板に E を押した時、二行目を明るくしておく秒と、途切れの音を鳴らす秒")]
        [SerializeField] float blipSeconds = 0.35f;
        [SerializeField] float blipSound = 0.15f;

        [Header("途切れた後")]
        [Tooltip("途切れた後に読むシーン。空なら黒と「（仮）続く」で止める")]
        [SerializeField] string nextScene = "";
        [Tooltip("黒のまま「（仮）続く」を出すまでの秒")]
        [SerializeField] float blackHold = 1.2f;

        Beat beat = Beat.Off;
        float clock;
        float garden;
        bool breathed;
        bool voiced;
        int shown = -1;
        bool asked;
        bool stopped;
        bool pending;
        bool attending;
        bool showing;
        float dwell;
        float away;
        float gaze;
        float noticeAt = -1f;
        /// <summary>考えを読まずに庭を見ていた秒の合計</summary>
        float idle;
        /// <summary>花の考えを読み終えた時の idle。まだなら負</summary>
        float flowersAt = -1f;
        /// <summary>女性の板を出していた秒の合計</summary>
        float boardSeen;
        /// <summary>保険で目を女性へ向けた時の idle。まだなら負</summary>
        float turnedAt = -1f;
        SightPins pins;
        bool walkWatched;
        /// <summary>女性の板が初めて出てからの秒。まだ出ていなければ負</summary>
        float naming = -1f;
        /// <summary>右上の二行目に出している女性の名。入れる前は null</summary>
        string nameShown;
        float thinning = -1f;
        GardenSight[] sights = new GardenSight[0];
        GardenSight aimed;
        string[] reading;
        int page;
        bool flowersRead;
        float blip = -1f;
        float duck = 1f;
        int lastStep = -1;
        Transform head;
        Quaternion jawRest;
        bool jawKept;
        Renderer[] skins = new Renderer[0];
        MaterialPropertyBlock block;
        Color[][] baseColors = new Color[0][];
        /// <summary>顔のマテリアルか。<see cref="baseColors"/> と同じ並び</summary>
        bool[][] faces = new bool[0][];
        CharacterController hull;
        Camera lens;
        readonly RaycastHit[] hits = new RaycastHit[16];
        float shade = -1f;
        /// <summary>いま顔に掛けている沈め方。<see cref="shade"/> に、画角を狭めている間の分（<see cref="closeShade"/>）を掛けた値</summary>
        float faceShade = -1f;
        int baseColorId;
        /// <summary>画角を狭め始める記憶の時計の秒。まだ決まっていなければ負</summary>
        float closeFrom = -1f;
        /// <summary>画角の狭まり。0 で元の画角、1 で <see cref="closeView"/></summary>
        float close;
        /// <summary>狭める前の画角。度</summary>
        float wideView;

        /// <summary>いまの段。動作確認から読む</summary>
        public Beat Current { get { return beat; } }

        /// <summary>場面 6 を流しているか</summary>
        public bool Running { get { return beat != Beat.Off; } }

        /// <summary>記憶の頭からの秒。動作確認から読む</summary>
        public float Clock { get { return clock; } }

        /// <summary>名を呼ぶ一行を送ってからの秒。送る前は 0</summary>
        public float Garden { get { return garden; } }

        /// <summary>板を出しているか。動作確認から読む</summary>
        public bool Showing { get { return showing; } }

        /// <summary>主人公の考えを出していて、E で送るのを待っているか。動作確認から読む</summary>
        public bool Reading { get { return reading != null; } }

        /// <summary>いま案内を出している見る所の名前。無ければ null。動作確認から読む</summary>
        public string Aimed { get { return aimed != null ? aimed.Label : null; } }

        /// <summary>花の考えを読み終えたか。動作確認から読む</summary>
        public bool FlowersRead { get { return flowersRead; } }

        /// <summary>女性の板を出していた秒の合計。動作確認から読む</summary>
        public float BoardSeen { get { return boardSeen; } }

        /// <summary>保険で目を女性へ向けたか。動作確認から読む</summary>
        public bool TurnedToHer { get { return turnedAt >= 0f; } }

        /// <summary>女性が気づいた庭の秒。まだなら負</summary>
        public float NoticeAt { get { return noticeAt; } }

        /// <summary>女性から目を離していた時間の合計。秒</summary>
        public float Away { get { return away; } }

        /// <summary>名を呼ぶ一行を出し終えて、E で聞き返せるか</summary>
        public bool CanAsk { get { return asked; } }

        /// <summary>
        /// 口が動き出す記憶の時計の秒。目が女性へ回る時は、画角を狭め始めて <see cref="closeLead"/> 秒たつ所まで voiceAt より遅らせる。
        /// 目を回さない時は voiceAt。動作確認から読む
        /// </summary>
        public float CallAt { get { return closeFrom < 0f ? voiceAt : Mathf.Max(voiceAt, closeFrom + closeLead); } }

        /// <summary>いまの画角の狭まり。0 で元の画角、1 でいちばん狭い。動作確認から読む</summary>
        public float CloseUp { get { return close; } }

        /// <summary>いま曲と環境音に掛けている倍率。動作確認から読む</summary>
        public float Duck { get { return duck; } }

        /// <summary>女性の顔と主の目のあいだ。m</summary>
        public float Apart
        {
            get
            {
                if (head == null || player == null || player.Eye == null) return float.PositiveInfinity;
                return Vector3.Distance(Face(), player.Eye.position);
            }
        }

        /// <summary>途切れ始める隔たり。m。場面10の歩み寄りが同じ距離を使うために読む</summary>
        public float CutDistance { get { return cutDistance; } }

        /// <summary>主が庭の空気を深く吸う息。場面10で名を呼ばれた主人公が同じ息をするために読む</summary>
        public AudioClip Breath { get { return breath; } }

        /// <summary>途切れる時に足音と環境音を細くする秒。場面10の歩み寄りが同じ秒を使うために読む</summary>
        public float ThinSeconds { get { return thinSeconds; } }

        /// <summary>身を乗り出す動きの形。場面10の聞き返す操作が同じ動きをするために読む</summary>
        public LeanShape LeanForm { get { return new LeanShape(leanOut, leanHold, leanBack, leanReach, leanDrop); } }

        /// <summary>いまの逆光の影の暗さ（色に掛けている値）。動作確認から読む</summary>
        public float Shade { get { return shade; } }

        /// <summary>次の一歩で E を一度押したことにする。動作確認から呼ぶ</summary>
        public void PressInteract() { pending = true; }

        /// <summary>
        /// 目を離していた時間の合計 awayTotal と、目を留めている秒 dwellNow から、女性が気づくか。
        /// 目を離していた時間が足りなくても、送ってからの秒 since が保険の秒 latest を越えれば気づく
        /// </summary>
        public static bool Notices(float awayTotal, float need, float dwellNow, float dwellNeed, float since, float latest)
        {
            if (since >= latest) return true;
            return awayTotal >= need && dwellNow >= dwellNeed;
        }

        void Awake()
        {
            if (!GardenHandoff.Take())
            {
                // 場面 9。場面 6 の物は伏せたまま（組み立てが伏せて保存している）
                if (memory != null && memory.activeSelf) memory.SetActive(false);
                enabled = false;
                return;
            }
            Begin();
        }

        /// <summary>
        /// 場面 6 として起こす。時刻を夕方にし、場面 6 の物を起こし、場面 9 の物を切り、主の椅子を夕日の方へ回す。
        /// Awake から呼ぶ（エディタで撮るときは直に呼ぶ）
        /// </summary>
        public void Begin()
        {
            beat = Beat.Calling;
            GardenHandoff.Active = true;
            Wake();
        }

        /// <summary>時刻を夕方にし、場面 6 の物を起こし、場面 9 の物を切り、女性の骨と色を拾う。場面 6 と、場面 10 でもう一度見る時に使う</summary>
        void Wake()
        {
            // 庭の曲は Start で流す。Web で展開を待たないよう、先に読み始めておく
            if (Application.isPlaying) MusicBed.Warm(MusicCue.Garden);
            if (hour != null) hour.Set(VillageHour.Hour.Evening);
            if (memory != null) memory.SetActive(true);
            for (var i = 0; i < morningOnly.Length; i++)
                if (morningOnly[i] != null) morningOnly[i].enabled = false;
            // 主の椅子を夕日の方へ回す。朝の村（場面 9・10）では卓へ向いたまま（組み立てがその向きで保存している）
            if (turnedChair != null) turnedChair.rotation = Quaternion.Euler(0f, turnedChairYaw, 0f);
            if (player != null)
            {
                hull = player.GetComponent<CharacterController>();
                lens = player.Eye != null ? player.Eye.GetComponent<Camera>() : null;
            }
            if (lens == null) lens = Camera.main;
            var an = woman != null ? woman.GetComponentInChildren<Animator>() : null;
            head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            if (jaw != null) { jawRest = jaw.localRotation; jawKept = true; }
            skins = woman != null ? woman.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            baseColorId = Shader.PropertyToID("_BaseColor");
            block = new MaterialPropertyBlock();
            baseColors = new Color[skins.Length][];
            faces = new bool[skins.Length][];
            for (var i = 0; i < skins.Length; i++)
            {
                var mats = skins[i].sharedMaterials;
                baseColors[i] = new Color[mats.Length];
                faces[i] = new bool[mats.Length];
                for (var m = 0; m < mats.Length; m++)
                {
                    baseColors[i][m] = mats[m] != null && mats[m].HasProperty(baseColorId) ? mats[m].GetColor(baseColorId) : Color.white;
                    faces[i][m] = mats[m] != null && FaceMaterial(mats[m].name);
                }
            }
        }

        IEnumerator Start()
        {
            if (beat == Beat.Off) yield break;
            // コンソールの頭の行は「潜行中」と、この記憶の日時と場所。sceneLoaded で戻されるので Start で渡す
            ImplantConsole.SetPlace(ConsolePlace.Garden);
            Open();
            // 記憶の頭で庭の曲を流す（音楽の設計書 5 節）。曲の入りそのものから、黒から明けるのと一緒に
            MusicBed.Play(MusicCue.Garden);
            if (hud == null) yield break;
            // 場面 5 のモニターから潜る。ほかの記憶の頭と同じく、黒から明ける
            hud.SetFade(1f);
            yield return hud.FadeTo(0f, openSeconds);
        }

        /// <summary>
        /// 場面の頭の形。主を椅子に据え、見出しと角の白い膜を出し、女性を花の方へ向けてホースを持たせる。
        /// 名を呼ぶ一行は口が動き出してから出す。エディタで撮るときにも呼ぶ
        /// </summary>
        public void Open()
        {
            clock = 0f;
            garden = 0f;
            breathed = false;
            voiced = false;
            shown = -1;
            asked = false;
            stopped = false;
            showing = false;
            dwell = 0f;
            away = 0f;
            gaze = 0f;
            noticeAt = -1f;
            idle = 0f;
            flowersAt = -1f;
            boardSeen = 0f;
            turnedAt = -1f;
            walkWatched = false;
            naming = -1f;
            nameShown = null;
            if (pins == null && hud != null && beat != Beat.Recall) pins = SightPins.Make(hud.transform);
            thinning = -1f;
            closeFrom = -1f;
            Widen();
            sights = GardenSight.All();
            aimed = null;
            reading = null;
            page = 0;
            flowersRead = false;
            blip = -1f;
            lastStep = -1;
            SetDuck(1f);
            Seat();
            Rows(null);
            RowShade.Under(caption);
            // 庭の記憶の間は台詞を記憶の中の窓で出す。記憶が切れると次の場面を読むので現実の帯へ戻す呼び出しは要らない
            if (hud != null) { hud.SetMemory(true); hud.SetHaze(haze); hud.SetPrompt(null); hud.SetSubtitle(null); }
            if (panel != null) { panel.Hide(); panel.Prefer(-1f); }
            if (woman != null)
            {
                woman.Play(0f);
                woman.transform.rotation = Quaternion.Euler(0f, flowerYaw, 0f);
            }
            if (womanMotion != null && player != null) womanMotion.Watch(player.Eye);
            if (hose != null) hose.Hold();
            Spray(true);
            Water(true, true);
            if (player != null)
            {
                player.HoldLook(this);
                player.HoldMove(this);
            }
            Shadow();
        }

        /// <summary>
        /// 椅子に据える。歩かず、首だけ振る。どれも直列化されない性質なので、場面の頭で掛ける（<see cref="RestDirector"/> と同じ）
        /// </summary>
        void Seat()
        {
            if (player == null) return;
            if (seat != null)
                player.PlaceAt(seat.position, seat.eulerAngles.y, HeadTurn.DefaultLimit, 0f, 0f, seatEyeHeight);
            player.CanMove = false;
            player.CanLook = true;
            // 主は片割れ。下を向けば膝と裾と両手、その先の足首とサンダルが見える
            player.PitchDown = pitchDown;
            player.EyeHeight = seatEyeHeight;
            player.HeadYawLimit = HeadTurn.DefaultLimit;
            player.SpeedScale = 1f;
            player.EyeOffset = Vector3.zero;
        }

        void OnDisable()
        {
            if (beat == Beat.Off) return;
            Unattend();
            Widen();
            if (beat != Beat.Cut) SetDuck(1f);
            if (player != null)
            {
                player.EyeOffset = Vector3.zero;
                player.CanLook = true;
            }
        }

        void OnDestroy()
        {
            if (beat != Beat.Off) GardenHandoff.Active = false;
        }

        void Update()
        {
            if (beat == Beat.Off || beat == Beat.Cut || beat == Beat.Recall) return;
            // TAB のコンソールを開いている間は、記憶の時計も止める
            if (ImplantConsole.IsOpen)
            {
                if (pins != null) pins.Hide();
                return;
            }
            var press = (player != null && player.InteractPressed) || pending;
            pending = false;
            Step(Time.deltaTime, press);
        }

        /// <summary>口は人の動きが骨を置いた後に開く</summary>
        void LateUpdate()
        {
            if (beat == Beat.Off) return;
            Mouth();
        }

        /// <summary>
        /// 一フレーム分。press はこのフレームで E が押されたか。エディタで撮るときは直に呼ぶ
        /// （そのときは人の動きと筒と口は呼び手が回す）
        /// </summary>
        public void Step(float dt, bool press)
        {
            if (beat == Beat.Off || beat == Beat.Cut) return;
            clock += dt;
            switch (beat)
            {
                case Beat.Calling:
                    Calling(dt, press);
                    break;
                case Beat.Leaning:
                    garden += dt;
                    Lean();
                    Woman(dt);
                    if (garden >= leanOut + leanHold + leanBack) Settle();
                    break;
                case Beat.Garden:
                    garden += dt;
                    Woman(dt);
                    // 一度の E は一つにしか使わない。考えを送る E と見る所を選ぶ E は、板へ渡さない
                    if (Think(press)) press = false;
                    Look(dt);
                    if (reading == null) Watch(dt, press);
                    if (Ending(dt)) Cut();
                    break;
            }
            Ducking(dt);
            Blip(dt);
            Naming(dt);
            Shadow();
            Closing(dt);
            // 読める所のピン。考えを読んでいる間と、女性が気づいた後は出さない
            if (pins != null)
            {
                if (beat == Beat.Garden && Free) pins.Show(lens, sights, aimed);
                else pins.Hide();
            }
        }

        /// <summary>自由に庭を見回して、見る所を選べるか</summary>
        bool Free { get { return reading == null && noticeAt < 0f && turnedAt < 0f; } }

        // ---- 1. 名を呼ばれる ------------------------------------------------------

        void Calling(float dt, bool press)
        {
            // 明けるのと一緒に、主が深く息を吸う
            if (!breathed)
            {
                breathed = true;
                if (noise != null && breath != null) noise.PlayOneShot(breath, breathVolume);
            }
            if (woman != null)
            {
                var yaw = clock >= turnAround ? TowardHost() : flowerYaw;
                woman.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                woman.Play(0f);
            }
            // 暗転から明けきってから目を回す。黒いうちに回し終えると、行き先を示す動きが見えない。
            // 目は口元へ向け、着く少し前から画角を狭める。口は画角が狭まった所で動き出す
            if (!attending && clock >= openSeconds)
            {
                var turn = Attend(true);
                if (attending && lens != null)
                {
                    wideView = lens.fieldOfView;
                    closeFrom = clock + Mathf.Max(0f, turn - closeEarly);
                }
            }
            // 振り返るときに引き金を離す
            if (clock >= turnAround) { Spray(false); Water(false, false); }
            var t = clock - CallAt;
            if (!voiced && t >= 0f)
            {
                voiced = true;
                // 声は聞き取れない。口元が動く間、途切れと雑音だけが鳴る。口が止まったら音も切る（Ducking）
                if (noise != null && glitch != null)
                {
                    noise.clip = glitch;
                    noise.volume = glitchVolume;
                    noise.time = 0f;
                    noise.Play();
                }
            }
            if (t >= 0f)
            {
                // 口に合わせて左から一字ずつ出す。出していない字は空白のまま、出し終えた形と幅を揃える
                var whole = GardenMemory.Call.Length;
                var n = Mathf.Clamp(Mathf.FloorToInt(whole * t / Mathf.Max(1e-3f, mouthSeconds)) + 1, 1, whole);
                if (n != shown)
                {
                    shown = n;
                    var line = GardenMemory.CallUpTo(n);
                    if (hud != null) hud.SetSubtitle(line, SubtitleKind.Line, false);
                    if (n == whole) ConsoleLog.Said(GardenMemory.Call);
                }
                if (!asked && t >= mouthSeconds)
                {
                    // 出し終えた。E は「聞き返す」
                    asked = true;
                    if (hud != null) hud.SetPrompt(HudView.Prompt(AskAgain));
                }
            }
            if (!press || !asked) return;
            // 聞き返した。帯と案内を閉じ、身を乗り出す（見回しと歩きは封じたまま、女性を追い続ける）
            if (hud != null) { hud.SetSubtitle(null); hud.SetPrompt(null); }
            beat = Beat.Leaning;
            garden = 0f;
        }

        /// <summary>口が動いているか（記憶の時計で）</summary>
        bool Speaking { get { var t = clock - CallAt; return beat == Beat.Calling && t >= 0f && t < mouthSeconds; } }

        /// <summary>口の骨を開け閉めする。人の動きと同じ 12 こまで切り替える</summary>
        public void Mouth()
        {
            if (jaw == null || !jawKept) return;
            var open = 0f;
            var t = beat == Beat.Recall ? callClock - callWait : clock - CallAt;
            if (Speaking || RecallSpeaking)
            {
                var tick = Mathf.Floor(t * PersonMotion.Fps);
                // こまごとに開きを変える。一定の間で開け閉めすると機械じみる
                var wave = 0.5f + 0.5f * Mathf.Sin(tick * 1.9f) * Mathf.Cos(tick * 0.7f);
                open = mouthOpen * Mathf.Clamp01(wave);
            }
            open = Mathf.Max(open, litOpen * Gaze.Ease(lit));
            jaw.localRotation = jawRest * PersonMotion.JawTurn(open);
        }

        // ---- 音が抜ける・細る ---------------------------------------------------------

        /// <summary>
        /// 口が動くあいだは曲と環境音と水の音を duckTo まで下げ、止まると戻す。途切れの音は口の長さで切る。
        /// 途切れ始めたら（<see cref="thinning"/>）環境音と足音を細くする
        /// </summary>
        void Ducking(float dt)
        {
            var speaking = Speaking;
            var target = speaking ? duckTo : 1f;
            var span = speaking ? duckIn : duckOut;
            var next = span <= 0f ? target : Mathf.MoveTowards(duck, target, dt * (1f - duckTo) / span);
            if (thinning >= 0f) next = Mathf.Min(next, 1f - Mathf.Clamp01(thinning / Mathf.Max(1e-3f, thinSeconds)));
            SetDuck(next);
            // 口が止まったら雑音も切る。ぶつっと切れないよう、最後の 0.05 秒で絞る
            if (noise != null && noise.clip == glitch && glitch != null && noise.isPlaying && beat == Beat.Calling)
            {
                var left = mouthSeconds - (clock - CallAt);
                if (left <= 0f) noise.Stop();
                else noise.volume = glitchVolume * Mathf.Clamp01(left / 0.05f);
            }
        }

        void SetDuck(float k)
        {
            duck = k;
            if (Application.isPlaying) MusicBed.Damp(k);
            if (ambience != null) ambience.Duck = k;
            if (steps != null) steps.volume = stepVolume * k;
        }

        // ---- 2. 身を乗り出す ------------------------------------------------------

        /// <summary>目が少し前へ出て、戻る。前は今の目の向き（首の向き）</summary>
        void Lean()
        {
            if (player == null) return;
            var ahead = Quaternion.Euler(0f, player.HeadYaw, 0f) * Vector3.forward;
            player.EyeOffset = LeanForm.Offset(garden, ahead);
        }

        /// <summary>乗り出し終えた。目を離して、首の届く範囲で見回せるようにする</summary>
        void Settle()
        {
            if (player != null) player.EyeOffset = Vector3.zero;
            Unattend();
            beat = Beat.Garden;
            Read(GardenMemory.GardenLines);
        }

        // ---- 3. 庭を見回す間の考え ---------------------------------------------------

        /// <summary>
        /// 考えのページを送るか、目を向けた所（<see cref="GardenSight"/>）の案内を出して E を受ける。E を使ったら true。
        /// 女性が気づいた後は新しい考えを出さない
        /// </summary>
        bool Think(bool press)
        {
            if (reading != null)
            {
                if (!press) return false;
                page++;
                if (page < reading.Length) { Page(); return true; }
                if (reading == GardenMemory.FlowersLines) flowersRead = true;
                reading = null;
                if (hud != null) hud.SetSubtitle(null);
                return true;
            }
            var eye = player != null ? player.Eye : null;
            var next = eye != null && Free ? GardenSight.Pick(sights, eye.forward) : null;
            // 女性の板は体が画面にある間残る。案内と同じ E を取り合わないよう、目を移したら消す
            if (next != null && showing) Drop();
            if (next != aimed)
            {
                aimed = next;
                if (hud != null) hud.SetPrompt(aimed != null ? HudView.Prompt(aimed.Label) : null);
            }
            if (!press || aimed == null) return false;
            var chosen = aimed;
            chosen.Read = true;
            Read(chosen.Lines);
            // 夕方の庭の空気を吸う。場面 8 で同じ息をして匂いを思い出す
            if (chosen.Breathes && noise != null && breath != null) noise.PlayOneShot(breath, breathVolume);
            return true;
        }

        void Read(string[] lines)
        {
            aimed = null;
            if (hud != null) hud.SetPrompt(null);
            Drop();
            reading = lines;
            page = 0;
            Page();
        }

        void Page()
        {
            ConsoleLog.Said(reading[page]);
            if (hud != null) hud.SetSubtitle(reading[page], SubtitleKind.Line, true);
        }

        // ---- 3〜5. 庭の女性 --------------------------------------------------------

        /// <summary>歩きの線の秒。気づいてから walkAfter 秒で線の頭（Mover.At）に来る。気づく前は 0</summary>
        float WalkClock
        {
            get
            {
                if (woman == null || noticeAt < 0f) return 0f;
                return Mathf.Max(0f, woman.At + garden - (noticeAt + walkAfter));
            }
        }

        /// <summary>歩き出しているか</summary>
        bool Walking { get { return woman != null && noticeAt >= 0f && WalkClock >= woman.At; } }

        /// <summary>庭の時計で女性を動かす。向き・水・止める・歩く</summary>
        void Woman(float dt)
        {
            if (woman == null) return;
            var walking = Walking;
            var since = noticeAt >= 0f ? garden - noticeAt : -1f;
            if (!walking)
            {
                float yaw;
                if (garden < turnBack) yaw = TowardHost();
                else if (since < lookAfter) yaw = flowerYaw;
                else yaw = TowardHost();
                woman.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            }
            woman.Play(WalkClock);
            var spraying = garden >= sprayAt && (since < 0f || since < stopAfter);
            Spray(spraying);
            Water(spraying, false);
            if (!stopped && since >= stopAfter)
            {
                stopped = true;
                if (stop != null && stop.clip != null) stop.Play();
            }
            // 歩き出したらホースを置く。手の据えた形は人の動きが解く（letsGo）
            if (walking && hose != null && !hose.Dropped) hose.Drop();
            if (walking) Footsteps();
            // 歩き出したら目は女性の顔へ向いて追う。見回しは封じる。顔が見えかけた所で切れるのを必ず見せる
            if (walking && !walkWatched)
            {
                walkWatched = true;
                Drop();
                Attend();
            }
        }

        /// <summary>歩きの一周期の半分ごとに一歩鳴らす</summary>
        void Footsteps()
        {
            if (steps == null || stepClips.Length == 0 || womanMotion == null) return;
            if (womanMotion.Current != PersonMotion.Gait.Walk) return;
            var half = Mathf.FloorToInt(womanMotion.Phase * 2f);
            if (half == lastStep) return;
            var first = lastStep < 0;
            lastStep = half;
            if (first) return;
            var clip = stepClips[(int)(Mathf.Abs(Mathf.Sin(garden * 12.9898f)) * 43758.5453f) % stepClips.Length];
            if (clip != null) steps.PlayOneShot(clip);
        }

        /// <summary>女性の足元から主の目の方の向き。度</summary>
        float TowardHost()
        {
            if (woman == null || player == null || player.Eye == null) return flowerYaw;
            var d = player.Eye.position - woman.transform.position;
            return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        /// <summary>いま水を撒いているか。動作確認から読む（エディタでは粒は再生されないので、撮る側がこれを見て流す）</summary>
        public bool Spraying { get; private set; }

        void Spray(bool on)
        {
            Spraying = on;
            if (spray == null) return;
            if (on && !spray.isEmitting) spray.Play(true);
            else if (!on && spray.isEmitting) spray.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        }

        /// <summary>水の音。now なら寄せずにその場で。口元のあいだは下げる</summary>
        void Water(bool on, bool now)
        {
            if (water == null || water.clip == null) return;
            var target = on ? waterVolume * duck : 0f;
            water.volume = now || waterFade <= 0f ? target : Mathf.MoveTowards(water.volume, target, Time.deltaTime * waterVolume / waterFade);
            if (water.volume > 0f && !water.isPlaying) water.Play();
            else if (water.volume <= 0f && water.isPlaying) water.Stop();
        }

        /// <summary>
        /// 逆光。女性の色を沈めて正面を影にし、女性の後ろの二つの灯りで縁に暖色の細い光を入れる。
        /// 寄ってくると口元だけを照らす灯りを上げる。顔の上半分は影のまま
        /// </summary>
        void Shadow()
        {
            var d = Apart;
            var near = mouthFrom <= mouthFull ? 1f : Mathf.Clamp01((mouthFrom - d) / (mouthFrom - mouthFull));
            if (skins.Length > 0 && block != null)
            {
                var s = Mathf.Lerp(Mathf.Lerp(shadeDark, shadeNear, near), shadeLit, lit);
                var f = FaceShade(s, closeShade, close);
                if (Mathf.Abs(s - shade) >= 1e-3f || Mathf.Abs(f - faceShade) >= 1e-3f)
                {
                    shade = s;
                    faceShade = f;
                    for (var i = 0; i < skins.Length; i++)
                    {
                        var r = skins[i];
                        if (r == null) continue;
                        var cols = baseColors[i];
                        for (var m = 0; m < cols.Length; m++)
                        {
                            r.GetPropertyBlock(block, m);
                            var c = cols[m];
                            var k = faces[i][m] ? f : s;
                            block.SetColor(baseColorId, new Color(c.r * k, c.g * k, c.b * k, c.a));
                            r.SetPropertyBlock(block, m);
                        }
                    }
                }
            }
            if (head == null || player == null || player.Eye == null) return;
            var eye = player.Eye.position;
            var top = Face();
            var chest = top + Vector3.down * 0.35f;
            var awayFlat = top - eye;
            awayFlat.y = 0f;
            awayFlat = awayFlat.sqrMagnitude > 1e-6f ? awayFlat.normalized : Vector3.forward;
            for (var i = 0; i < rims.Length; i++)
            {
                var l = rims[i];
                if (l == null) continue;
                var side = i % 2 == 0 ? -1f : 1f;
                var at = chest + Quaternion.Euler(0f, side * rimAngle, 0f) * awayFlat * rimReach + Vector3.up * rimLift;
                l.transform.SetPositionAndRotation(at, Quaternion.LookRotation(chest - at));
                l.intensity = rimIntensity;
            }
            if (mouthLight != null)
            {
                var mouth = MouthPoint();
                var toEye = (eye - mouth).normalized;
                var at = mouth + toEye * 0.45f + Vector3.down * 0.22f;
                mouthLight.transform.SetPositionAndRotation(at, Quaternion.LookRotation(mouth - at));
                // 遠くから口元へ寄っている間は、口が動いた事だけが分かる弱さで点ける
                var glow = Mathf.Max(near * near, close * closeLight);
                mouthLight.intensity = mouthIntensity * glow;
                mouthLight.enabled = glow > 0f;
                if (lit > 0f) FaceLit(eye, top);
            }
        }

        /// <summary>
        /// 顔に掛ける沈め方。口元へ画角を狭めている間（close が 0 から 1）は、体と同じ沈め方 shade をさらに deep 倍まで沈める。
        /// 画角を狭めると顔が大きく映り、逆光の影のままでも目と鼻筋の形が読めるため。口元は灯りが照らすので口の開け閉めは残る。
        /// 狭めていない時（場面 10 の二度目の記憶も）は体と同じ
        /// </summary>
        public static float FaceShade(float shade, float deep, float close)
        {
            return shade * Mathf.Lerp(1f, Mathf.Clamp01(deep), Mathf.Clamp01(close));
        }

        /// <summary>顔のマテリアルの名か。人物のモデルは顔（目と口を含む）のマテリアルの名が Head_ で始まる</summary>
        public static bool FaceMaterial(string name)
        {
            return !string.IsNullOrEmpty(name) && name.StartsWith("Head_", System.StringComparison.Ordinal);
        }

        /// <summary>女性の口元。頭の骨から少し下の、顔の前</summary>
        Vector3 MouthPoint()
        {
            var forward = womanMotion != null && womanMotion.Body != null ? womanMotion.Body.forward : woman.transform.forward;
            return head.position + Vector3.down * 0.035f + forward * 0.09f;
        }

        // ---- 目を向ける -----------------------------------------------------------

        Vector3 Face()
        {
            return head != null ? head.position + Vector3.up * 0.07f : (woman != null ? woman.transform.position + Vector3.up * 1.55f : Vector3.zero);
        }

        /// <summary>
        /// 目を女性の顔へ向けて追う。回るのにかける秒を返す。
        /// mouth なら口元へ向ける（画角を狭めた時に口が画面の真ん中に来る）。その時の回る速さは <see cref="turnRate"/> までで、回る角度が大きいほど秒が延びる
        /// </summary>
        float Attend(bool mouth = false)
        {
            if (player == null) return 0f;
            attending = true;
            player.HoldLook(this);
            player.HoldMove(this);
            var rate = mouth ? turnRate : 0f;
            if (head != null) return player.Follow(head, mouth ? MouthPoint() - head.position : Vector3.up * 0.07f, PlayerController.FaceSeconds, rate);
            if (woman != null) return player.Follow(woman.transform, Vector3.up * 1.55f, PlayerController.FaceSeconds, rate);
            return 0f;
        }

        // ---- 口元へ寄る -----------------------------------------------------------

        /// <summary>
        /// 呼ばれてから聞き返すまで画角を狭めて、逆光の中の口が動いた事を見せる。目が女性へ着く少し前から <see cref="closeIn"/> 秒で狭め、
        /// 聞き返して身を乗り出す間はさらに少し狭め（<see cref="leanPush"/>）、体を戻す時に <see cref="closeOut"/> 秒で戻す。
        /// 目の置き場は動かさない。顔は影のままなので、誰の顔かは分からない
        /// </summary>
        void Closing(float dt)
        {
            if (lens == null || closeFrom < 0f) return;
            var leaning = beat == Beat.Leaning;
            var on = clock >= closeFrom && (beat == Beat.Calling || leaning && garden < leanOut + leanHold);
            close = Mathf.MoveTowards(close, on ? 1f : 0f, dt / Mathf.Max(1e-3f, on ? closeIn : closeOut));
            var push = leaning ? leanPush * LeanForm.Weight(garden) * close : 0f;
            var view = View(wideView, closeView, close) * (1f - push);
            if (!Mathf.Approximately(view, lens.fieldOfView)) lens.fieldOfView = view;
        }

        /// <summary>狭まり k（0〜1）の時の画角。動き出しと止まりをなめらかにする</summary>
        public static float View(float wide, float near, float k)
        {
            return Mathf.Lerp(wide, near, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k)));
        }

        /// <summary>画角を元へ戻す</summary>
        void Widen()
        {
            if (close <= 0f) return;
            close = 0f;
            if (lens != null) lens.fieldOfView = wideView;
        }

        // ---- 右上の行 -------------------------------------------------------------

        /// <summary>右上の三行の字。二行目はこの記憶にいる人の名で、女性だけ。name が null なら空の名、そうでなければその字が入る</summary>
        public static string RowText(string name)
        {
            return DivePeople.Caption(GardenMemory.Row, new[] { name }, name != null ? 1 : 0, 0);
        }

        /// <summary>
        /// 右上の行を入れる。場面 4 と同じ三行で、一行目は記憶の主の行、二行目はこの記憶にいる人の名、三行目は利用者の行。
        /// 女性の名は板が出るまで空で、板が出た少し後に文字化けの形が入る（<see cref="Naming"/>）。名が読めないので端末は照合を始めず、
        /// 利用者の行の空の名でカーソルが点滅したまま記憶が切れる。結果は出さない。
        /// 場面 10 でもう一度見る時は一行目だけを出し、カーソルには触らない（そちらは <see cref="ReunionDirector"/> と <see cref="FamilyDirector"/> が持つ）
        /// </summary>
        void Rows(string name)
        {
            if (caption == null) return;
            if (beat == Beat.Recall) { caption.text = GardenMemory.Row; return; }
            caption.text = RowText(name);
            // エディタで撮る時はシーンに物を残さないよう作らない
            if (!Application.isPlaying) return;
            var cursor = TextCursor.On(caption);
            if (cursor != null) cursor.AfterLast(RowDrain.Open);
        }

        void Unattend()
        {
            if (player == null) return;
            if (attending) player.StopFacing();
            attending = false;
            player.FreeLook(this);
            player.FreeMove(this);
        }

        // ---- 5. 視線で進む ---------------------------------------------------------

        /// <summary>
        /// 女性から目を離していた時間を数え、その後で目を留めたら女性が気づく。
        /// **女性の板を見せるまでは気づかせない。** 歩き出すと板を出せないので、花を最後に読んだ人は「防壁あり」を一度も見ずに終わっていた。
        /// 保険の秒は考えを読んでいない時間（<see cref="idle"/>）で数える。過ぎたら目を女性へ向け、板を見せてから同じ流れを始める
        /// </summary>
        void Look(float dt)
        {
            if (noticeAt >= 0f) return;
            var angle = woman != null && player != null && player.Eye != null ? AngleTo(woman.transform) : 0f;
            if (angle > awayAngle) away += dt;
            var looking = woman != null && player != null && player.Eye != null && angle < watchAngle && Visible(woman.transform);
            // 考えを読んでいる間は気づかせない。字幕を出したまま女性が歩いてくると、途切れる所を読みながら見ることになる
            gaze = looking && away >= awayNeed && reading == null && flowersRead ? gaze + dt : 0f;
            if (reading != null) return;
            idle += dt;
            if (showing) boardSeen += dt;
            if (!flowersRead)
            {
                if (idle < noticeLatest) return;
                foreach (var s in sights) if (s.Lines == GardenMemory.FlowersLines) s.Read = true;
                Read(GardenMemory.FlowersLines);
                return;
            }
            if (flowersAt < 0f) flowersAt = idle;
            var limit = Mathf.Max(noticeLatest, flowersAt + lastLook);
            if (!Notices(away, awayNeed, gaze, noticeDwell, idle, limit)) return;
            if (idle >= limit && turnedAt < 0f)
            {
                turnedAt = idle;
                aimed = null;
                if (hud != null) hud.SetPrompt(null);
                Attend();
            }
            var board = panel == null || woman == null || boardSeen >= boardNeed;
            if (!board && (turnedAt < 0f || idle - turnedAt < boardLatest)) return;
            noticeAt = garden;
            aimed = null;
            if (hud != null) hud.SetPrompt(null);
        }

        // ---- 4. 女性の板 ----------------------------------------------------------

        /// <summary>
        /// 女性に目を留めたら板を出す。名前は文字化けで、二行目は薄い色の「防壁あり」（<see cref="HoloPanel.Locked"/>）。
        /// 潜れない人なので、画面の下の「この人の記憶へ潜る」の案内は出さない。E を押すと、弾かれた返りを出す（<see cref="Blip"/>）。
        /// 消えるのは、女性が画面から外れたときと、物の陰に隠れたときと、歩き出したとき
        /// </summary>
        void Watch(float dt, bool press)
        {
            if (panel == null || woman == null || player == null || player.Eye == null) return;
            if (walkWatched) return;
            var who = woman.transform;
            if (showing && (!OnScreen(who) || !Visible(who))) Drop();
            if (showing)
            {
                if (press) StartBlip();
                return;
            }
            var looking = AngleTo(who) < watchAngle && Visible(who);
            dwell = looking ? dwell + dt : 0f;
            if (dwell < watchSeconds) return;
            showing = true;
            if (naming < 0f) naming = 0f;
            panel.Prefer(-1f);
            panel.Show(who, GardenMemory.Row, GardenMemory.WomanRow);
            panel.Lock(HoloPanel.Locked);
        }

        /// <summary>
        /// 右上の二行目へ女性の名を入れる。女性の板が初めて出た所から秒を数えて、<see cref="GardenMemory.NameAt"/> の形で出す。
        /// 板より先に右上で名が見えると、板の驚きが弱くなる。板と同じ時に入れると、すぐ隣の板に大きく出ている名に目が行って、
        /// 右上に入った事に気づかない。板の二行を読み終える頃に、字の並びを入れ替えながら入れて、文字化けの形で止める。
        ///
        /// **板を閉じた時からは数えない。** 女性を見続ける人では、板が初めて閉じるのは女性が歩き出した時で、
        /// 名が入るのが女性がこちらを向いて歩いてくる間に重なり、目が女性へ行って見逃す。
        /// 板が出た時から数えると、女性がまだ花に水をやっている間に入れ終わる。その前に板を閉じても同じ時に入れる
        /// </summary>
        void Naming(float dt)
        {
            if (naming < 0f || nameShown == GardenMemory.Garbled) return;
            naming += dt;
            var name = GardenMemory.NameAt(naming);
            if (name == nameShown) return;
            nameShown = name;
            Rows(name);
        }

        /// <summary>板に E を押した。二行目を明るくし、小さな途切れの音を鳴らす</summary>
        void StartBlip()
        {
            blip = 0f;
            if (noise != null && glitch != null)
            {
                noise.clip = glitch;
                noise.volume = glitchVolume * 0.6f;
                noise.time = 0f;
                noise.Play();
            }
        }

        /// <summary>弾かれた返りを進める。明るさは頭で上げきって blipSeconds で戻す。音は blipSound で切る</summary>
        void Blip(float dt)
        {
            if (blip < 0f) return;
            blip += dt;
            if (noise != null && noise.clip == glitch && noise.isPlaying && blip >= blipSound) noise.Stop();
            var k = 1f - Mathf.Clamp01(blip / Mathf.Max(1e-3f, blipSeconds));
            if (panel != null) panel.Brighten(k * k);
            if (blip >= blipSeconds) blip = -1f;
        }

        void Drop()
        {
            showing = false;
            dwell = 0f;
            if (panel != null) panel.Hide();
        }

        float AngleTo(Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var eye = player.Eye;
            var least = 180f;
            foreach (var p in new[] { face, chest, hips })
            {
                var d = p - eye.position;
                if (d.sqrMagnitude < 1e-4f) continue;
                least = Mathf.Min(least, Vector3.Angle(eye.forward, d));
            }
            return least;
        }

        bool OnScreen(Transform who)
        {
            if (lens == null) return true;
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            return InView(face) || InView(chest) || InView(hips);
        }

        bool InView(Vector3 point)
        {
            var at = lens.WorldToViewportPoint(point);
            if (at.z <= 0f) return false;
            return at.x >= -edgeMargin && at.x <= 1f + edgeMargin && at.y >= -edgeMargin && at.y <= 1f + edgeMargin;
        }

        /// <summary>目から顔か胸へ、遮る物無しに届くか。絵を持たない当たり（花の縁の見えない仕切り）は目を遮らない</summary>
        bool Visible(Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var eye = player.Eye.position;
            return Clear(eye, face, who) || Clear(eye, chest, who);
        }

        bool Clear(Vector3 from, Vector3 to, Transform who)
        {
            return Blocking(from, to, who) == null && Blocking(to, from, who) == null;
        }

        Collider Blocking(Vector3 from, Vector3 to, Transform who)
        {
            var toward = to - from;
            var far = toward.magnitude;
            if (far < 1e-3f) return null;
            var n = Physics.RaycastNonAlloc(from, toward / far, hits, far, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.isTrigger || c == hull) continue;
                if (who != null && c.transform.IsChildOf(who)) continue;
                if (c.GetComponent<Renderer>() == null) continue;
                return c;
            }
            return null;
        }

        // ---- 6. 途切れる ----------------------------------------------------------

        /// <summary>
        /// 歩き出していて、口元が見えた所（cutDistance）まで来たら、thinSeconds かけて細くしてから切る。
        /// 来なくても、気づいてから cutLatest と noticeLatest の差の秒で切る
        /// </summary>
        bool Ending(float dt)
        {
            if (thinning >= 0f)
            {
                thinning += dt;
                return thinning >= thinSeconds;
            }
            if (noticeAt >= 0f && garden - noticeAt >= cutLatest - noticeLatest) return true;
            if (woman == null || !Walking || Apart > cutDistance) return false;
            thinning = 0f;
            return thinSeconds <= 0f;
        }

        /// <summary>途切れ始めているか。動作確認から読む</summary>
        public bool Thinning { get { return thinning >= 0f; } }

        /// <summary>
        /// 途切れる。ほかの記憶が尽きる時と同じ、直の切れ方。終わりの合図は入れない。
        /// 行き先（場面 7、<c>Notice</c>）があれば、途切れた次のフレームに直に読む（場面 7 は黒から明けずに始まる）。
        /// 無ければ黒のまま「（仮）続く」で止める。
        ///
        /// **途切れの音は場面をまたいで鳴らし切る。** 村の音源から鳴らすと、次の場面を読んだ所で音源ごと消えて切れる。
        /// 場面の外（DontDestroyOnLoad）に一時の音源を作り、鳴り終えたら捨てる
        /// </summary>
        public void Cut()
        {
            if (beat == Beat.Cut) return;
            beat = Beat.Cut;
            Drop();
            Unattend();
            Widen();
            Spray(false);
            if (spray != null) spray.Clear(true);
            if (water != null) water.Stop();
            if (steps != null) steps.Stop();
            if (noise != null) noise.Stop();
            // 環境音と足音も、途切れの音と一緒に全部を断つ
            SetDuck(0f);
            CutSound();
            // 庭の曲も、途切れの音と一緒に直に止める。フェードしない
            MusicBed.Stop();
            if (Application.isPlaying) MusicBed.Damp(1f);
            if (player != null)
            {
                player.CanLook = false;
                player.EyeOffset = Vector3.zero;
            }
            if (hud != null) { hud.SetSubtitle(null); hud.SetPrompt(null); }
            if (SceneExit.Continues(nextScene))
            {
                // 右上の行を持ち越す。自室で字が抜けて消える（LingerRow）
                DiveHandoff.KeepRow(GardenMemory.Row, caption != null ? caption.fontSize : 0f);
                if (Application.isPlaying) StartCoroutine(Next());
                return;
            }
            if (hud != null)
            {
                hud.SetFade(1f);
                hud.SetHaze(0f);
            }
            if (caption != null)
            {
                caption.text = string.Empty;
                if (Application.isPlaying) TextCursor.On(caption).Hide();
            }
            if (Application.isPlaying) StartCoroutine(Hold());
        }

        /// <summary>途切れた次のフレームに、行き先の場面を読む</summary>
        IEnumerator Next()
        {
            yield return null;
            SceneManager.LoadScene(SceneExit.Target(nextScene));
        }

        /// <summary>途切れの音を、場面の外の一時の音源で鳴らす。鳴り終えたら捨てる</summary>
        void CutSound()
        {
            if (cut == null) return;
            if (!Application.isPlaying)
            {
                if (noise != null) noise.PlayOneShot(cut);
                return;
            }
            var go = new GameObject("GardenCutSound");
            DontDestroyOnLoad(go);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            src.volume = 0.8f;
            src.PlayOneShot(cut);
            Destroy(go, cut.length + 0.2f);
        }

        IEnumerator Hold()
        {
            if (blackHold > 0f) yield return new WaitForSeconds(blackHold);
            if (hud != null) hud.SetCenter(SceneFlow.ToBeContinued);
        }

        // ---- 記憶する・思い出す -----------------------------------------------------

        public string MemoryKey { get { return "garden.memory"; } }

        /// <summary>流している間は残さない。記憶するは場面の頭（夕方の村＝場面 6）を書く。場面 9 では邪魔しない</summary>
        public bool Settled { get { return beat == Beat.Off; } }

        public string Capture() { return null; }

        /// <summary>場面 6 は場面の頭からしか始まらないので、当てる物は無い</summary>
        public void Restore(string data) { }
    }
}
