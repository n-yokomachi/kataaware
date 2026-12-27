using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace HalfAware
{
    /// <summary>
    /// 記憶の中の人を動かす。立っている人は立ちの動き、歩く人は歩きの動き、座っている人は座った形。
    ///
    /// **実行時に骨で動かす。** 何こまかを焼いた mesh を差し替える作りは、一体一こまで 0.8〜0.9 MB あり、
    /// 歩く人だけで二十こま × 十人を超えるとリポジトリが百 MB 単位で増える。人ごとに骨の縮尺
    /// （年齢と体つき）が違うので、焼いた形は人の間で使い回せない。骨で動かせば、模型は一人ずつのプレハブ
    /// （Rocketbox の Humanoid）、動きは女と男で三本ずつの Humanoid の動きを使い回すので、増えるのはシーンの参照だけで済む。
    ///
    /// **PS1 らしく、こまを落として段々に動かす。** 一秒に <see cref="Fps"/> こまだけ骨を置き直し、
    /// そのあいだは姿勢も位置も止める。<see cref="Mover"/> が根を滑らかに運んでも、
    /// 模型（<see cref="body"/>）の位置はこまの頭でしか追いつかない。姿勢だけ段々で位置が滑らかだと、
    /// 着いている足がこまのあいだに前へ滑って、こまの頭で後ろへ跳ね戻る。
    ///
    /// **足の運びは進んだ距離で進める。** 歩きの周期は時計ではなく、根が進んだ m を一周期の進み
    /// （<see cref="strides"/>、組み立てで実測）に対する比で進める。Mover の速さがどうであれ、
    /// 着いている足は床に止まって見える。遅く歩く人は、歩きの動きを立ちの動きへ寄せて歩幅を詰め、
    /// その歩幅で測り直した一周期の進みを使う。速く駆ける人は走りの動きに替える。
    ///
    /// **自分の時計は有効になった瞬間から数える。** 同じ記憶へ戻ると DiveDirector は Take を
    /// 伏せてから起こし直すので、そこで動きも頭から始まる。人ごとにこまの頭を少しずらすのは
    /// （<see cref="lag"/>）、全員が同じフレームで一斉に動くと一枚の絵が跳ねて見えるから。
    /// ずらし幅は組み立てで決めた定数なので、入り直しても同じ所から始まる。
    ///
    /// **骨の縮尺と曲げは、動きを置いたあとに毎こま上書きする**（<see cref="Settle"/>）。
    /// 動きは全部の骨の位置・向き・縮尺を持っているので、置き直すたびに素の値へ戻る。
    /// 上書きは縮尺と向きをどちらも絶対の値で書くので、何度重ねても同じ形になる。
    /// **骨を identity へ戻すことはしない**（皮が裂ける。Models/LICENSES.md）
    ///
    /// **相手をしている人は、首と頭を主の目へ向ける**（<see cref="Watch"/>）。体の向き（根の向き）は組み立てで
    /// 主の方へ向けてあるが、それだけでは、座った主を見下ろす先生も、子どもの主を見る大人も、顔は正面の上を向いたままだった。
    /// 首と頭の上下と左右を、こまの頭ごとに主の目の方へ寄せる。一こまに回す角は <see cref="GazePerTick"/> までで、
    /// 出だしは少しずつ速め、止まり際は残りに合わせて緩める（<see cref="GazeStep"/>）。
    /// 首が折れて見えないよう、向ける角に上限（<see cref="GazeSide"/>・<see cref="GazeDown"/>・<see cref="GazeUp"/>）を置き、
    /// 主が真後ろや真上に近い所にいるときは見るのをやめて、姿勢の頭の向きへ戻す（<see cref="GazeAt"/>）
    ///
    /// **瞼のボーンを持つ人は瞬きをする。** 瞼は有効になるたびに名前で探すので（<see cref="FindLids"/>）、組み立てで繋がなくてよい。
    /// 間隔は人ごとに決まった乱数の列から取り、時計はこまで数える（<see cref="TickBlink"/>）。演出は <see cref="Blinks"/> で止め、
    /// <see cref="Blink"/> で今すぐ瞬かせる
    ///
    /// **立っている人は小さく揺れ続ける**（<see cref="Liven"/>）。息・頭の小さな動き・体の揺れと重心の移りを、
    /// 動きを置いた後の姿勢へ重ねる。周期も始まりも人ごとに決まった乱数の列から取るので、隣の人と揃わない。
    /// 着いた足は脚を曲げ直して元の所に留める（<see cref="Plant"/>）。歩く間と一度きりの動きの間は消える。大きさは <see cref="Life"/>
    ///
    /// **話す人は口と頭と手が動き、聞く人はうなずく**（<see cref="Speak"/>・<see cref="Nod"/>）。どちらも演出が頼んだ時だけで、
    /// こまで数え、間と大きさは人ごとに決まった乱数の列から取る。手の身振りは、腕を下ろして何も持っていない人だけが打つ（<see cref="FreeArm"/>）
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed partial class PersonMotion : MonoBehaviour
    {
        /// <summary>歩きと走りを混ぜて移るこま数。一こまで替えると腕が90度前後跳ぶ</summary>
        public const int RunBlendTicks = 4;

        /// <summary>
        /// 走りの動きを歩きより先に進めておく周期。両足の前後の差が最も大きい所は、歩きが0.03、走りが0.39。
        /// 揃えずに混ぜると、前へ出した足と後ろの足が入れ替わる
        /// </summary>
        public const float RunLead = 0.36f;

        public enum Gait { Stand, Walk, Run }

        /// <summary>一秒のこま数</summary>
        public const float Fps = 12f;
        public const float Tick = 1f / Fps;
        /// <summary>これより遅ければ立っている。m/s</summary>
        public const float StandBelow = 0.04f;
        /// <summary>走りに移る速さ。その人の自然な歩きの速さに対する比</summary>
        public const float RunEnter = 1.7f;
        /// <summary>走りから歩きへ戻る速さ。移る速さより低くして、境目で行き来しないようにする</summary>
        public const float RunLeave = 1.35f;
        /// <summary>
        /// 歩幅の度合いの段。<see cref="strides"/> の並び。1 は歩きの動きそのまま、
        /// 小さいほど立ちの動きへ寄せて歩幅を詰める
        /// </summary>
        public static readonly float[] Reaches = { 0.35f, 0.5f, 0.65f, 0.8f, 1f };
        /// <summary>一こまで向きを変える上限。度</summary>
        public const float TurnPerTick = 35f;
        /// <summary>歩いている人が一こまに体を回す上限。度。曲がり角で向きが一こまで替わると、上体が板のように翻って見える</summary>
        public const float WalkTurnPerTick = 22f;
        /// <summary>一フレームで進めるこまの上限。処理が詰まって何秒も飛んだときに、周期を何周も回さない</summary>
        const int MostTicks = 3;

        /// <summary>首と頭を主の目へ向ける上限。度。体の前から左右へ</summary>
        public const float GazeSide = 55f;
        /// <summary>首と頭を主の目へ向ける上限。度。体の前から下へ（座った人・子どもを見下ろす）</summary>
        public const float GazeDown = 40f;
        /// <summary>首と頭を主の目へ向ける上限。度。体の前から上へ（見上げる）</summary>
        public const float GazeUp = 25f;
        /// <summary>主がこれより横（後ろ寄り）にいれば見るのをやめる。度</summary>
        public const float GazeSideRelease = 110f;
        /// <summary>
        /// 主がこれより上にいれば見るのをやめる。度。机の生徒の真上から先生が覗き込むと、生徒は見上げず
        /// ノートへ目を落としたまま（設計書 6 節の 8「生徒は下を向いていて、つむじしか見えない」）
        /// </summary>
        public const float GazeUpRelease = 35f;
        /// <summary>一こまで首と頭を回す上限。度</summary>
        public const float GazePerTick = 13.5f;
        /// <summary>回し始めに、一こまごとに増やせる角。度。止まった顔が一こまで上限の速さになると、首が弾かれたように見える</summary>
        public const float GazeGain = 7f;
        /// <summary>止まり際に一こまで詰める割合と、それに足す角（度）。残りが小さいほど遅くなる</summary>
        public const float GazeBrake = 0.45f, GazeCreep = 2f;
        /// <summary>首と頭のうち首が受け持つ割合。残りは頭</summary>
        public const float NeckShare = 0.4f;
        /// <summary>頭の骨から目の高さまで。m（模型の縮尺を掛けて使う）</summary>
        const float EyeAbove = 0.09f;
        /// <summary>
        /// 据えた形を解くのにかける秒（letsGo）。記憶 0 の母が手すりから身を起こす。
        /// 一こまで解くと、身を乗り出した形から立った形へ跳ねて見える
        /// </summary>
        public const float LetGoSeconds = 0.5f;
        /// <summary>立ち方を、歩き出してから解くのにかける秒。長いと、据えた脚のまま足が床を滑る</summary>
        public const float StanceOffSeconds = 0.25f;
        /// <summary>
        /// 手に物を提げた腕を、歩くあいだ立った形へ寄せる割合。動きのままだと、腕を前へ振り切った所から歩き出して、
        /// 提げた袋が一こまで水平近くまで上がる
        /// </summary>
        public const float LadenKeep = 0.6f;
        /// <summary>走るあいだの同じ割合。走りの腕は肘を深く曲げて大きく振るので、歩きより強く寄せる</summary>
        public const float LadenKeepRun = 0.75f;
        /// <summary>物が手に現れてから（消えてから）腕の振りを替え切るまでの秒</summary>
        public const float LadenSeconds = 0.35f;

        /// <summary>
        /// 瞬きで閉じる幅。撮った絵で合わせる値。上瞼と下瞼のボーンの間に対する比で、上瞼は下へ、下瞼は上へ寄せる。
        /// 皮のウェイトは 1 に届かないので、二つの和が 1 に近くても瞼の縁はほぼ合うだけになる
        /// </summary>
        public const float LidTopShare = 0.92f, LidBottomShare = 0.12f;
        /// <summary>下瞼のボーンが無い側で、上瞼を下げる幅。m（瞼の親のローカル。モデルの縮尺が掛かる）</summary>
        public const float LidFallback = 0.012f;
        /// <summary>次の瞬きまでの秒の幅</summary>
        public const float BlinkGapLeast = 2.4f, BlinkGapMost = 5.6f;
        /// <summary>有効になってから最初の瞬きまでの秒の幅</summary>
        public const float BlinkFirstLeast = 0.5f, BlinkFirstMost = 4f;
        /// <summary>続けてもう一回瞬く割合と、その二回の始まりの間のこま数</summary>
        public const float BlinkTwiceShare = 0.15f;
        public const int BlinkTwiceTicks = 4;
        /// <summary>表情の効きが変わってから、新しい瞬きを始めない秒</summary>
        public const float BlinkQuiet = 0.75f;
        /// <summary>
        /// 首と頭の向けが一こまでこれより大きく変わったら瞬く。度。出だしを緩めた（<see cref="GazeStep"/>）ので、
        /// 止まった顔を 20 度より大きく向け直す時の二こま目で超える
        /// </summary>
        public const float BlinkTurn = 8f;
        /// <summary>まだ瞬いていない時の、瞬きの始まりのこま</summary>
        const int NoBlink = -1000;
        /// <summary>
        /// 瞼のボーンの名前の終わり。上の左右、下の左右の順。頭の「Bip01」は子どものモデルだけ「Bip02」なので、終わりで見る
        /// </summary>
        static readonly string[] LidNames = { " LEyeBlinkTop", " REyeBlinkTop", " LEyeBlinkBottom", " REyeBlinkBottom" };

        /// <summary>立っている時の揺れが、止まってから効き切るまでと、歩き出してから消えるまでの秒</summary>
        public const float LifeInSeconds = 0.5f;
        /// <summary>一息の秒の幅</summary>
        public const float BreathLeast = 3.4f, BreathMost = 5.2f;
        /// <summary>一息のうち、吸う割合。残りで吐く</summary>
        public const float BreathIn = 0.4f;
        /// <summary>一息で胸が起きて戻る角。度</summary>
        public const float BreathChest = 1.1f;
        /// <summary>息で胸が起きた分のうち、頭で戻す割合。顔が息のたびにうなずかない</summary>
        public const float BreathHead = 0.6f;
        /// <summary>頭の小さな動き。左右と上下の度</summary>
        public const float HeadDriftYaw = 2.5f, HeadDriftPitch = 1.2f;
        /// <summary>体の連続した揺れ。横と前後の m</summary>
        public const float SwaySide = 0.005f, SwayFore = 0.0035f;
        /// <summary>重心を次に移すまでの秒の幅。短いと、立っている人が皆で左右に揺れて見える</summary>
        public const float ShiftGapLeast = 8f, ShiftGapMost = 18f;
        /// <summary>有効になってから、最初に重心を移すまでの秒の幅</summary>
        public const float ShiftFirstLeast = 3f, ShiftFirstMost = 9f;
        /// <summary>重心を移し切るまでの秒</summary>
        public const float ShiftSeconds = 1.1f;
        /// <summary>重心を片側へ移す幅。m。反対の側へ移ると、頭はこの 2 倍まで動く</summary>
        public const float ShiftSideLeast = 0.012f, ShiftSideMost = 0.022f;
        /// <summary>有効になった時の重心の置き場。幅に対する比</summary>
        public const float ShiftFirstShare = 0.6f;
        /// <summary>反対側へ行かずに真ん中寄りへ戻る割合と、その時の置き場の幅に対する比</summary>
        public const float ShiftHomeShare = 0.25f, ShiftHomeWidth = 0.3f;
        /// <summary>重心を移し切った時の骨盤の傾き。度</summary>
        public const float ShiftRoll = 2.2f;
        /// <summary>骨盤の傾きに対して、肩の線を逆へ傾ける割合</summary>
        public const float ShiftShoulder = 0.4f;
        /// <summary>腰の高さが脚の長さのこの割合より低ければ、しゃがんだ人か床に座った人とみなして体を揺らさない</summary>
        public const float SwayTall = 0.85f;
        /// <summary>左右の足首の高さの差がこれ以上なら、段に片足を掛けた人とみなして体を揺らさない。m</summary>
        public const float SwayLevel = 0.08f;
        /// <summary>話す口の開きの上限。度</summary>
        public const float TalkJaw = 9f;
        /// <summary>話す口が息継ぎで閉じる間隔の秒の幅と、閉じているこまの数</summary>
        public const float TalkPauseLeast = 0.9f, TalkPauseMost = 1.6f;
        public const int TalkPauseTicks = 2;
        /// <summary>話す人の頭の拍。下へ動く度と、一緒に傾ける時の度</summary>
        public const float TalkNod = 4f, TalkRoll = 3f;
        /// <summary>頭の拍の間隔の秒の幅と、傾けも入れる割合</summary>
        public const float TalkBeatLeast = 0.5f, TalkBeatMost = 1.2f, TalkRollShare = 1f / 3f;
        /// <summary>頭の拍とうなずきの、下へ行くこまと戻るこまの数</summary>
        public const int NodDown = 2, NodBack = 3;
        /// <summary>聞く人のうなずき。下へ動く度と、二回目からの大きさの割合</summary>
        public const float NodBow = 11f, NodAgain = 0.7f;
        /// <summary>話す人の手の身振り。前腕と上腕を前へ上げる度と、保つ間に前腕を下げて戻す拍の度</summary>
        public const float TalkForearm = 45f, TalkUpperArm = 10f, TalkTap = 5f;
        /// <summary>手を上げるこま、保つこまの幅、戻すこまの数</summary>
        public const int HandUp = 3, HandHoldLeast = 2, HandHoldMost = 5, HandBack = 4;
        /// <summary>一回の話の中で手の身振りを打つ割合と、これより短い話では打たない秒</summary>
        public const float HandShare = 0.6f, HandLeastSeconds = 1.2f;
        /// <summary>話し始めてから最初の身振りまでと、その後の身振りの間隔の秒の幅</summary>
        public const float HandFirstLeast = 0.3f, HandFirstMost = 0.8f, HandGapLeast = 2.5f, HandGapMost = 4f;
        /// <summary>身振りを打ってよい腕。上腕と前腕が真下から離れてよい度と、肘の曲がりの上限。度</summary>
        public const float HandUpperHang = 35f, HandForeHang = 50f, HandElbow = 40f;
        /// <summary>座る・立つの途中で上体を前へ倒す度と、そのうち頭で戻す割合</summary>
        public const float SitLean = 22f, SitHead = 0.45f;
        /// <summary>まだ打っていない拍・うなずき・身振りの始まりのこま</summary>
        const int NoBeat = -1000;
        /// <summary>脚を伸ばし切る手前に残す長さ。m。伸ばし切ると膝の曲がる向きが決まらない</summary>
        const float LegSlack = 1e-4f;

        [SerializeField] Animator animator;
        [Tooltip("模型の根。こまの頭でだけ根の位置へ追いつかせる")]
        [SerializeField] Transform body;
        [SerializeField] AnimationClip idle;
        [SerializeField] AnimationClip walk;
        [SerializeField] AnimationClip run;
        [Tooltip("座っている。歩かない")]
        [SerializeField] bool seated;
        [Tooltip("模型の根の置き場。人の根のローカル。靴の裏が床に来る高さ")]
        [SerializeField] Vector3 seat;
        [Tooltip("歩きの一周期で進む m。Reaches の段ごと。組み立てで実測する")]
        [SerializeField] float[] strides = new float[0];
        [Tooltip("走りの一周期で進む m")]
        [SerializeField] float runStride = 2.4f;
        [Tooltip("こまの頭のずらし。0〜1 こま")]
        [SerializeField] float lag;

        [Header("骨")]
        [Tooltip("縮尺を上書きする骨。年齢と体つき")]
        [SerializeField] Transform[] sized = new Transform[0];
        [SerializeField] Vector3[] sizes = new Vector3[0];
        [Tooltip("前へ曲げる骨。背の丸みと、座った背の傾き")]
        [SerializeField] Transform[] bent = new Transform[0];
        [Tooltip("度。模型の右を軸に、正が前")]
        [SerializeField] float[] bends = new float[0];
        [Tooltip("向きを据える骨。座った脚、組んだ腕。模型の根から見た向き")]
        [SerializeField] Transform[] held = new Transform[0];
        [SerializeField] Quaternion[] holds = new Quaternion[0];
        [Tooltip("据えた形は、歩き出したら解く（Mover が動き出したら）。手すりから身を乗り出していて、呼んだあと戸口へ戻る人")]
        [SerializeField] bool letsGo;
        [Tooltip("据えた形は立ち方なので、歩くあいだだけ解いて、止まったら戻す（場面 4 の記憶の人の一人ずつの立ち方）")]
        [SerializeField] bool stance;
        [Tooltip("足首を脛の先へ付け直す骨。足が脛の子でない模型（Quaternius）のためで、Rocketbox の人には入れない")]
        [SerializeField] Transform[] feet = new Transform[0];
        [SerializeField] Transform[] ankles = new Transform[0];

        [Header("目線")]
        [Tooltip("相手をしている人。主の目の方へ首と頭を向ける")]
        [SerializeField] bool attends;
        [Tooltip("首と頭で見上げる上限と、これより上なら見るのをやめる度。大人は GazeUp と GazeUpRelease。そばの大人と話す子どもは大きくする")]
        [SerializeField] float gazeUp = GazeUp;
        [SerializeField] float gazeUpRelease = GazeUpRelease;
        [SerializeField] Transform neck;
        [SerializeField] Transform head;
        [Tooltip("頭の骨から見た、顔の向く向き（立った形で体の前を向く向き）")]
        [SerializeField] Vector3 headAim = Vector3.forward;

        [Header("演出が据える形")]
        [Tooltip("演出が一時に据える形の骨。親から順（場面 10 の片割れの、口元を覆う手と頬へ伸ばす手の腕と指）")]
        [SerializeField] Transform[] posed = new Transform[0];
        [Tooltip("形ごとの、骨の向き（模型の根から見た向き）。posed の数ずつ、形の順に並べる")]
        [SerializeField] Quaternion[] poses = new Quaternion[0];

        [Header("演出が掛ける表情")]
        [Tooltip("表情で動かす顔の骨（瞼・眉・口角）。場面 10 の片割れ")]
        [SerializeField] Transform[] faced = new Transform[0];
        [Tooltip("顔の骨の素の位置（親から見た位置）。組み立てで読む")]
        [SerializeField] Vector3[] faceRest = new Vector3[0];
        [Tooltip("表情ごとの骨のずらし（親から見た位置の差）。faced の数ずつ、表情の順に並べる")]
        [SerializeField] Vector3[] faceShift = new Vector3[0];
        [Tooltip("口を開ける骨（顎）。無ければ開けない")]
        [SerializeField] Transform jaw;
        [Tooltip("顎の骨の素の向き（親から見た向き）")]
        [SerializeField] Quaternion jawRest = Quaternion.identity;
        [Tooltip("主の目へ向ける目の玉のボーン（Eyes）。空なら動かさない")]
        [SerializeField] Transform[] eyes = new Transform[0];
        [Tooltip("目の玉の素の向き（親から見た向き）。eyes と同じ並び")]
        [SerializeField] Quaternion[] eyeRest = new Quaternion[0];

        [Header("瞬き")]
        [Tooltip("瞬きをする。瞼のボーンは再生時に名前で探すので、繋がなくてよい")]
        [SerializeField] bool blinks = true;

        [Header("立っている時の揺れ")]
        [Tooltip("息・頭の小さな動き・体の揺れと重心の移りの大きさ。0 で揺らさない（手すりや人に触れている人）")]
        [SerializeField] float life = 1f;

        [Header("もう一つの構え")]
        [Tooltip("演出が移らせる構え（座る・立つ）で向きを据える骨。親から順（場面 4 の、居間で座る夫と電車で立つ乗客）")]
        [SerializeField] Transform[] shifted = new Transform[0];
        [Tooltip("その構えでの骨の向き（模型の根から見た向き）。shifted と同じ並び")]
        [SerializeField] Quaternion[] shifts = new Quaternion[0];
        [Tooltip("その構えでの模型の根の置き場。人の根のローカル（seat と同じ）")]
        [SerializeField] Vector3 shiftSeat;

        [Header("持ち物")]
        [Tooltip("骨に付いて動く持ち物。人の根の子に置き、こまの頭ごとに骨の所へ据え直す")]
        [SerializeField] Transform[] carried = new Transform[0];
        [SerializeField] Transform[] carriers = new Transform[0];
        [Tooltip("持ち物の置き場。骨のローカル")]
        [SerializeField] Vector3[] carryAt = new Vector3[0];
        [SerializeField] Quaternion[] carryTurn = new Quaternion[0];
        [Tooltip("手に提げた物。見えているあいだ、その腕の振りを小さくする")]
        [SerializeField] Renderer[] ladenBy = new Renderer[0];
        [Tooltip("提げた腕の上腕・前腕・手。ladenBy ごとに三つずつ")]
        [SerializeField] Transform[] ladenArms = new Transform[0];
        [Tooltip("提げて立った形での骨の向き（模型の根から見た向き）。ladenArms と同じ並び")]
        [SerializeField] Quaternion[] ladenRest = new Quaternion[0];

        PlayableGraph graph;
        AnimationMixerPlayable mixer;
        AnimationClipPlayable[] inputs = new AnimationClipPlayable[0];
        /// <summary>有効になったばかり。根の置き場は Mover の OnEnable の後で読む</summary>
        bool fresh;
        float clock;
        float idleTime;
        float phase;
        Gait gait;
        float reach = 1f;
        /// <summary>走りへどれだけ移ったか。0で歩きか立ち、1で走り</summary>
        float running;
        Vector3 last;
        Vector3 moved;
        float travelled;
        /// <summary>travelled を貯めた秒。一こまに入るフレームの数は fps で変わるので、こま数から逆算すると速さが揺れる</summary>
        float elapsed;
        /// <summary>歩きと走りの間を最後に替わってからのこま数</summary>
        int gaitFor = GaitHold;
        Vector3 heldAt;
        float heldYaw;
        int ticks;
        /// <summary>見る先（主の目）。記憶を起こすときに DiveDirector が渡す。シーンには残さない</summary>
        Transform gaze;
        /// <summary>今の首と頭の向けぶん。度。x は横（右が正）、y は縦（下が正）。姿勢の頭の向きからの差</summary>
        Vector2 look;
        /// <summary>次の上書きで首と頭を回してよい度</summary>
        float gazeBudget;
        /// <summary>前のこまに首と頭を回した角。度</summary>
        float gazePace;
        /// <summary>首と頭を前に向けた時の、体の向き。度</summary>
        float gazeYaw;
        /// <summary>前のこまの頭の、世界での横の向き。度</summary>
        float headYaw;
        /// <summary>据えた形をどれだけ解いたか。0 で据えたまま、1 で動きのまま（letsGo）</summary>
        float letGo;
        /// <summary>据えた骨の、動きが置いた向き。解くあいだの混ぜに使う</summary>
        Quaternion[] moving = new Quaternion[0];
        /// <summary>提げた物ごとの、腕を立った形へ寄せる効き。0〜1</summary>
        float[] laden = new float[0];
        /// <summary>演出が掛けている形の番号（-1 で掛けない）と効き</summary>
        int pose = -1;
        float poseWeight;
        Quaternion[] poseFrom = new Quaternion[0];
        /// <summary>表情ごとの効き（<see cref="Mood"/>）</summary>
        float[] moods = new float[0];
        /// <summary>頭の傾け（度。顔の向きを軸に、正で本人の右の耳が下がる）と伏せ（度。正で下を向く）</summary>
        float leanRoll;
        float leanBow;
        /// <summary>顎の開き。度</summary>
        float jawOpen;
        /// <summary>目の玉を主の目へ向ける効き（<see cref="Eyes"/>）。0〜1</summary>
        float eyeShare;

        /// <summary>瞼のボーン（<see cref="LidNames"/> の並び。無い所は null）。瞬かない人は空</summary>
        Transform[] lids = new Transform[0];
        /// <summary>瞼の素の位置と、閉じ切るまでのずらし（どちらも親のローカル）</summary>
        Vector3[] lidRest = new Vector3[0];
        Vector3[] lidShut = new Vector3[0];
        /// <summary>その瞼を表情（<see cref="faced"/>）も動かすか</summary>
        bool[] lidFaced = new bool[0];
        /// <summary>瞼の色を替えるマテリアル（<c>HalfAware/Person</c> の _LidColor）を持つレンダラーと、その番号</summary>
        Renderer[] lidSkins = new Renderer[0];
        int[] lidSlots = new int[0];
        /// <summary>今マテリアルへ渡している瞼の下がり方（x が左、y が右。0 で開いた目）</summary>
        Vector2 lidShown;
        /// <summary>今マテリアルへ渡している口の開き（0 で閉じた口、1 で開いた口）と、その色を持つマテリアルがあるか</summary>
        float lipShown;
        bool lipped;
        static MaterialPropertyBlock lidPaint;
        static readonly int LidColorId = Shader.PropertyToID("_LidColor");
        static readonly int LidShutId = Shader.PropertyToID("_LidShut");
        static readonly int LipColorId = Shader.PropertyToID("_LipColor");
        static readonly int LipPartId = Shader.PropertyToID("_LipPart");
        static readonly int CryId = Shader.PropertyToID("_Cry");
        static readonly int CryAtId = Shader.PropertyToID("_CryAt");
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        /// <summary>瞬きの乱数の今の値</summary>
        uint blinkState;
        /// <summary>瞬きの時計。こま。<see cref="ticks"/> は <see cref="Refresh"/> でも増えるので分けて数える</summary>
        int blinkClock;
        /// <summary>今の瞬きの始まり、次の瞬きの予定、控えの明ける時。どれも <see cref="blinkClock"/> のこま</summary>
        int blinkStart = NoBlink;
        /// <summary>いまの瞬きと、頼まれた瞬きの、閉じ切っているこまの数</summary>
        int blinkShut = 1;
        int blinkAskedShut = 1;
        int blinkNext;
        int blinkHush;
        /// <summary>次の瞬きは、続けてもう一回瞬く</summary>
        bool blinkTwice;
        /// <summary>演出が今すぐ瞬くよう頼んだ（<see cref="Blink"/>）</summary>
        bool blinkAsked;
        /// <summary>今のこまの瞬きの効き</summary>
        float blinkWeight;
        /// <summary>次の上書きまでに進んだこま数。首と頭の向けの変わりを一こまあたりで見るのに使う</summary>
        int turnTicks;
        /// <summary>前のこまも、首と頭が瞬くほど大きく回っていた</summary>
        bool turning;

        /// <summary>再生の流れ（<see cref="Evaluate"/>）から上書きしている。エディタの絵と組み立ての実測では揺らさない</summary>
        bool living;
        /// <summary>立っている時の揺れの効き。0〜1</summary>
        float alive;
        /// <summary>揺れの時計。こま。<see cref="Refresh"/> では進めないので、同じこまなら何度置き直しても同じ形になる</summary>
        int lifeClock;
        /// <summary>揺れの乱数の今の値</summary>
        uint lifeState;
        /// <summary>一息の秒と、息の始まりの位相</summary>
        float breathSpan = BreathMost, breathStart;
        /// <summary>揺れの正弦の周期（秒）と位相（0〜1）。<see cref="WaveSpans"/> の並び</summary>
        readonly float[] waveSpan = new float[WaveSpans.Length], waveStart = new float[WaveSpans.Length];
        /// <summary>重心の、前の置き場と次の置き場。m。右が正</summary>
        float weightFrom, weightTo;
        /// <summary>重心を最後に移した側。右が 1、左が -1</summary>
        float weightSide = 1f;
        /// <summary>重心の移り始めと、次の移りの予定。<see cref="lifeClock"/> のこま</summary>
        int weightStart, weightNext;
        /// <summary>最後に立っていたこまで、体を揺らしてよい姿勢だったか</summary>
        bool swaying;
        /// <summary>揺らすボーン。Humanoid でない人は <see cref="lifeHips"/> が null のまま</summary>
        Transform lifeHips, lifeChest, lifeHead;
        /// <summary>左右の腿・脛・足首。揃わなければ空で、体は揺らさない</summary>
        Transform[] lifeLegs = new Transform[0];

        /// <summary>話す・うなずくの時計。こま。<see cref="Refresh"/> では進めない</summary>
        int talkClock;
        /// <summary>話す・うなずくの乱数の今の値</summary>
        uint talkState;
        /// <summary>次のこまの頭から話すよう頼まれた秒。0 なら黙る。頼まれていなければ負</summary>
        float talkAsked = -1f;
        /// <summary>話し始めと話し終わり。<see cref="talkClock"/> のこま</summary>
        int talkStart, talkEnd;
        /// <summary>口の開き方の、人ごとの位相</summary>
        float talkPhase;
        /// <summary>息継ぎで口を閉じ始めたこまと、次に閉じるこま</summary>
        int pauseStart = NoBeat, pauseNext;
        /// <summary>頭の拍の始まりと次の予定のこま。その拍で傾ける度</summary>
        int beatStart = NoBeat, beatNext;
        float beatRoll;
        /// <summary>うなずきの始まりのこまと回数</summary>
        int nodStart = NoBeat, nodTimes;
        /// <summary>今の話の中で手の身振りを打つか。身振りの始まりと次の予定のこま、手を上げたまま保つこまの数</summary>
        bool handsTalk;
        int handStart = NoBeat, handNext, handHold;
        /// <summary>身振りを打つ腕。0 が右、1 が左、-1 で打てる腕が無い。-2 でまだ選んでいない</summary>
        int handArm = -2;
        /// <summary>今のこまの、話す口の開きと、頭の傾けと伏せ。度</summary>
        float talkOpen, talkRoll, talkBow;
        /// <summary>右と左の、上腕・前腕・手</summary>
        Transform[] talkArms = new Transform[0];
        /// <summary>座る・立つの途中で前へ倒すボーン（Humanoid の Spine）。無ければ倒さない</summary>
        Transform talkSpine;
        /// <summary>組み立てで顎を繋いでいない人の、名前で探した顎のボーンと素の向き。探すのは一度だけ</summary>
        Transform foundJaw;
        Quaternion foundJawRest = Quaternion.identity;
        bool jawSought;
        /// <summary>名前で探した顎を動かした。閉じる時に素の向きへ戻す。一度も話さない人の顎には触らない（場面 6 の女性の顎は演出が直に動かす）</summary>
        bool foundJawMoved;

        /// <summary>
        /// 揺れの正弦の周期の幅（秒）。頭の左右が二つ、頭の上下が一つ、体の横が二つ、体の前後が二つ。
        /// 二つずつ周期の違う正弦を足すのは、同じ揺れが繰り返して見えないようにするため
        /// </summary>
        static readonly Vector2[] WaveSpans =
        {
            new Vector2(6f, 9f), new Vector2(11f, 15f),
            new Vector2(7f, 12f),
            new Vector2(5f, 7f), new Vector2(8f, 11f),
            new Vector2(4.5f, 6.5f), new Vector2(7f, 10f),
        };

        public Transform Body { get { return body; } }
        public AnimationClip Idle { get { return idle; } }
        public AnimationClip Walk { get { return walk; } }
        public AnimationClip Run { get { return run; } }
        public bool Seated { get { return seated; } }
        public Vector3 Seat { get { return seat; } }

        /// <summary>もう一つの構えへどれだけ移ったか（<see cref="Shift"/>）。0 で元の構え</summary>
        public float Shifted { get { return shift; } }

        /// <summary>もう一つの構えでの模型の根の置き場（人の根のローカル）</summary>
        public Vector3 ShiftSeat { get { return shiftSeat; } }

        /// <summary>もう一つの構えを持つか</summary>
        public bool CanShift { get { return shifted.Length > 0; } }

        /// <summary>
        /// 演出がもう一つの構え（座る・立つ）へ weight（0〜1）だけ移らせる。骨は元の構えから構えの向きへ寄り、
        /// 模型の根も seat から構えの置き場へ寄る。効くのは次のこまの頭から（形の <see cref="Pose"/> と同じ）
        /// </summary>
        public void Shift(float weight)
        {
            if (weight >= 1f && shift < 1f) movedAt = lifeClock;
            shift = Mathf.Clamp01(weight);
        }

        float shift;

        /// <summary>いまの模型の根の置き場。もう一つの構えへ移った分だけ寄せる</summary>
        Vector3 SeatNow { get { return shift > 0f && shifted.Length > 0 ? Vector3.Lerp(seat, shiftSeat, shift) : seat; } }
        public float[] Strides { get { return strides; } }
        public float RunStride { get { return runStride; } }
        public Gait Current { get { return gait; } }
        /// <summary>最後のこまで測った、根の動く速さ。m/s</summary>
        public float Speed { get { return paceNow; } }
        /// <summary>走りへどれだけ移ったか。0で歩きか立ち、1で走り</summary>
        public float Running { get { return running; } }
        public float Phase { get { return phase; } }
        public float Reach { get { return reach; } }
        public float IdleTime { get { return idleTime; } }
        /// <summary>有効になってから置き直した回数</summary>
        public int Ticks { get { return ticks; } }
        public bool Attends { get { return attends; } set { attends = value; } }

        /// <summary>
        /// 進む向きへ体を回さない。後ずさりに使う。向きと逆へ進む間は歩きの周期を逆に進める（足が前へ滑らない）
        /// </summary>
        public bool KeepFacing { get; set; }

        /// <summary>
        /// 根の向きが速く変わっても、立ったままの体は <see cref="StandTurnPerTick"/> より速く回さない。
        /// 主の方へ向き直るだけで、手を物へ届かせる演出の無い人のため（<see cref="HandInHand"/>）
        /// </summary>
        public bool Unhurried { get; set; }

        /// <summary>据えた形が立ち方で、歩くあいだだけ解くか</summary>
        public bool Stance { get { return stance; } }
        /// <summary>据えた形をどれだけ解いたか。0 で据えたまま、1 で動きのまま</summary>
        public float Released { get { return letGo; } }
        /// <summary>今の首と頭の向けぶん（度。x 横・右が正、y 縦・下が正）</summary>
        public Vector2 Look { get { return look; } }

        /// <summary>演出が据えられる形の数（<see cref="Pose"/>）</summary>
        public int PoseCount { get { return posed.Length > 0 ? poses.Length / posed.Length : 0; } }

        /// <summary>いま掛けている形の番号（-1 で掛けていない）と効き</summary>
        public int PoseIndex { get { return pose; } }
        public float PoseWeight { get { return poseWeight; } }

        /// <summary>
        /// 演出が形 index を weight（0〜1）だけ掛ける。-1 か weight 0 で掛けない。
        /// 骨は次のこまの頭で置き直すので、効くのもそこから（12 こまで段々に動く）。
        /// 動きが置いた向きから、形の向き（模型の根から見た向き）へ weight だけ寄せる
        /// </summary>
        public void Pose(int index, float weight)
        {
            pose = index;
            poseWeight = Mathf.Clamp01(weight);
        }

        /// <summary>
        /// 次のこまの頭を待たずに、いまの歩き方と周期のまま骨を置き直す。演出が形を外した・掛けたのを、その場で絵に出す時に使う
        /// （モンタージュの切り替えのように、直の切り替えの一枚目から形を替えたい時）
        /// </summary>
        public void Refresh()
        {
            if (graph.IsValid()) Evaluate();
        }

        /// <summary>演出が掛けられる表情の数（<see cref="Mood"/>）</summary>
        public int MoodCount { get { return faced.Length > 0 ? faceShift.Length / faced.Length : 0; } }

        /// <summary>表情 index の効き（0〜1）。掛けていなければ 0</summary>
        public float MoodWeight(int index)
        {
            return index >= 0 && index < moods.Length ? moods[index] : 0f;
        }

        /// <summary>
        /// 演出が表情 index を weight（0〜1）だけ掛ける。表情は重ねて掛けられる（ずらしを足す）。
        /// 形（<see cref="Pose"/>）と同じく、効くのは次のこまの頭から。
        /// 表情が動いている間は瞬きを控える。何秒も掛けてゆっくり動かす時は quiet を false にして、瞬きを続けさせる
        /// </summary>
        public void Mood(int index, float weight, bool quiet = true)
        {
            if (index < 0) return;
            if (moods.Length <= index) System.Array.Resize(ref moods, index + 1);
            var now = Mathf.Clamp01(weight);
            // こまの途中で呼ばれるので、端のぶん一こま足す
            if (quiet && Mathf.Abs(now - moods[index]) > 1e-4f) blinkHush = blinkClock + Mathf.CeilToInt(BlinkQuiet * Fps) + 1;
            moods[index] = now;
        }

        /// <summary>
        /// 自分から瞬くか。演出が瞬きを止めたい間だけ false にする。閉じかけていれば次のこまの頭で開く。
        /// false の間も <see cref="Blink"/> で頼めば瞬く
        /// </summary>
        public bool Blinks
        {
            get { return blinks; }
            set
            {
                blinks = value;
                if (!value) blinkStart = NoBlink;
            }
        }

        /// <summary>瞼を下ろしておく割合。0 で開き、1 で閉じたまま。瞬きはこの上に重ねる。眠っている人のため（<see cref="Dozes"/>）</summary>
        public float LidsDown { get; set; }

        /// <summary>今の瞬きの効き。0 で開いたまま、1 で閉じ切る。こまの頭でだけ変わる</summary>
        public float Blinking { get { return blinkWeight; } }

        /// <summary>
        /// 演出が今すぐ一回瞬かせる。次のこまの頭で閉じる。表情の控えや <see cref="Blinks"/> より優先する。
        /// shut は閉じ切っているこまの数。2 以上ならゆっくりした瞬きになり、閉じる前にも半分のこまが入る
        /// </summary>
        public void Blink(int shut = 1)
        {
            blinkAsked = true;
            blinkAskedShut = Mathf.Max(1, shut);
        }

        /// <summary>
        /// 立っている時の揺れの大きさ。1 でふつう、0 で揺らさない。手すりや人に触れている人は 0 にする。
        /// 効くのは次のこまの頭から
        /// </summary>
        public float Life
        {
            get { return life; }
            set { life = Mathf.Max(0f, value); }
        }

        /// <summary>
        /// 今から seconds 秒のあいだ話す。口を開け閉めし、頭で小さく拍を打ち、空いている手があれば時々身振りをする。
        /// 効くのは次のこまの頭から。話している途中で呼ぶと、その時から数え直す。0 以下なら黙る
        /// </summary>
        public void Speak(float seconds)
        {
            talkAsked = Mathf.Max(0f, seconds);
        }

        /// <summary>話すのをやめる。口は次のこまの頭で閉じ、上げた手は保たずに戻す</summary>
        public void Hush()
        {
            Speak(0f);
        }

        /// <summary>話している最中か。息継ぎで口を閉じている間も true</summary>
        public bool Speaking { get { return talkAsked >= 0f ? talkAsked > 0f : talkClock < talkEnd; } }

        /// <summary>
        /// delay 秒後に times 回うなずく（聞く人の反応）。二回目からは少し小さい。
        /// うなずいている途中で呼ぶと、新しい予定に置き換わる
        /// </summary>
        public void Nod(float delay = 0f, int times = 1)
        {
            nodStart = talkClock + Mathf.Max(1, Mathf.RoundToInt(delay * Fps));
            nodTimes = times;
            // 後から呼んだ方に置き換える
            shakeTimes = 0;
            shook = true;
        }

        /// <summary>頭を傾ける（roll、度。顔の向きを軸に、正で本人の右の耳が下がる）と、伏せる（bow、度。正で下を向く）。主の目へ向けた後に重ねる</summary>
        public void Lean(float roll, float bow)
        {
            leanRoll = roll;
            leanBow = bow;
        }

        /// <summary>目の玉を share（0〜1）だけ主の目（<see cref="Watch"/>）へ向ける。素の向きから <see cref="EyeMost"/> 度まで。0 で顔の向きのまま</summary>
        public void Eyes(float share)
        {
            eyeShare = Mathf.Clamp01(share);
        }

        /// <summary>目の玉が顔の向きから回る限り。度</summary>
        public const float EyeMost = 15f;

        /// <summary>顎を degrees 度だけ開ける。0 で閉じる</summary>
        public void Jaw(float degrees)
        {
            jawOpen = degrees;
        }

        /// <summary>
        /// 顎のボーン（MJaw）を degrees 度だけ開く回転。閉じた口のローカルの向きへ後から掛ける。
        /// このボーンは前の軸まわりに正へ回すと閉じる。裏返した体は根の縮尺で裏返すので、ローカルの回し方は同じ
        /// </summary>
        public static Quaternion JawTurn(float degrees)
        {
            return Quaternion.Euler(0f, 0f, -degrees);
        }

        /// <summary>話す口（<see cref="Speak"/>）の今の開き。度。口の形の表情を合わせるために読む</summary>
        public float TalkOpen { get { return talkOpen; } }

        /// <summary>今の頭の傾けと伏せ（度）と、顎の開き（度）</summary>
        public Vector3 Leaning { get { return new Vector3(leanRoll, leanBow, jawOpen); } }

        /// <summary>その人の自然な歩きの速さ。m/s。歩きの動きのままの歩幅で一周期に進む m と、一周期の秒の比</summary>
        public float Natural
        {
            get
            {
                if (walk == null || strides == null || strides.Length == 0 || walk.length <= 0f) return 1f;
                return strides[strides.Length - 1] / walk.length;
            }
        }

        // ---- 決まり（試験から呼ぶ） ------------------------------------------------

        /// <summary>歩きと走りが一度替わったら、このこま数は保つ</summary>
        public const int GaitHold = 4;

        /// <summary>歩きから走り、走りから歩きへ替わるか</summary>
        public static bool Flips(Gait was, Gait next)
        {
            return was != next && was != Gait.Stand && next != Gait.Stand;
        }

        /// <summary>far m を seconds 秒で動いた速さ。m/s</summary>
        public static float Pace(float far, float seconds)
        {
            return seconds > 1e-4f ? far / seconds : 0f;
        }

        /// <summary>速さから、立つ・歩く・走るを選ぶ。走りから戻る速さは移る速さより低い</summary>
        public static Gait Choose(float speed, float natural, Gait was, bool canRun)
        {
            if (speed < StandBelow) return Gait.Stand;
            if (!canRun || natural <= 0f) return Gait.Walk;
            if (was == Gait.Run) return speed > natural * RunLeave ? Gait.Run : Gait.Walk;
            return speed > natural * RunEnter ? Gait.Run : Gait.Walk;
        }

        /// <summary>
        /// 歩幅の度合い。自然な速さより遅く歩く人は、歩数を落とすだけでなく歩幅も詰める。
        /// 平方根にするのは、人が遅く歩くとき歩幅と歩数の両方を少しずつ落とすから
        /// </summary>
        public static float ReachOf(float speed, float natural)
        {
            if (natural <= 0f) return 1f;
            return Mathf.Clamp(Mathf.Sqrt(Mathf.Max(0f, speed) / natural), Reaches[0], 1f);
        }

        /// <summary>
        /// 首と頭を向ける先。target は主の目の向き、rest は姿勢のままの顔の向きで、どちらも体から見た度
        /// （x は横で右が正、y は縦で下が正）。上限で止め、主が後ろ寄りや真上に近ければ見るのをやめて rest を返す
        /// </summary>
        public static Vector2 GazeAt(Vector2 target, Vector2 rest, float up = GazeUp, float release = GazeUpRelease)
        {
            if (!Sees(target, release)) return rest;
            return new Vector2(Mathf.Clamp(target.x, -GazeSide, GazeSide), Mathf.Clamp(target.y, -up, GazeDown));
        }

        /// <summary>体から見て target（度）にいる主を見ている範囲か。外なら見るのをやめて姿勢のままの頭へ戻る</summary>
        static bool Sees(Vector2 target, float release)
        {
            return Mathf.Abs(target.x) <= GazeSideRelease && target.y >= -release;
        }

        /// <summary>
        /// 体が swung 度回った後も頭の世界での向きを保つ、首の横の角。look は回る前の首の角、rest は姿勢のままの頭の横の角。
        /// 首を回せる範囲（<see cref="GazeSide"/>）より先へは戻さない
        /// </summary>
        public static float Steadied(float look, float rest, float swung)
        {
            var most = Mathf.Max(GazeSide, Mathf.Abs(rest + look));
            return Mathf.Clamp(rest + look - swung, -most, most) - rest;
        }

        /// <summary>
        /// 体が swung 度回った時に、首で逆へ戻す角。gap は、回る前の頭から主までの横の角。
        /// 主へ向き直る時は、首がこのこまで回す分（<see cref="GazePerTick"/>）だけを戻して、頭を体と一緒に回す。
        /// 全部を戻すと、体が先に向いて頭が後から付いてくる。主を行き過ぎる分は戻す
        /// </summary>
        public static float Undone(float swung, float gap)
        {
            if (swung * gap <= 0f) return swung;
            var most = Mathf.Abs(swung);
            return Mathf.Sign(swung) * Mathf.Max(Mathf.Min(most, GazePerTick), most - Mathf.Abs(gap));
        }

        /// <summary>
        /// 頭の世界での向きを、前のこまの was から most 度までしか変えない時の、首の横の角。
        /// look は向けたい首の角、rest は姿勢のままの頭の横の角、yaw は体の向き。首を回せる範囲（<see cref="GazeSide"/>）の外へは出さない
        /// </summary>
        public static float Slowed(float look, float rest, float yaw, float was, float most)
        {
            var side = Mathf.Max(GazeSide, Mathf.Abs(rest + look));
            var step = Mathf.Clamp(Mathf.DeltaAngle(was, yaw + rest + look), -most, most);
            return Mathf.Clamp(Mathf.DeltaAngle(yaw, was + step), -side, side) - rest;
        }

        /// <summary>一こまに首と頭を回す角。gap は向ける先までの残り、last は前のこまに回した角（どちらも度）</summary>
        public static float GazeStep(float gap, float last)
        {
            return Mathf.Max(0f, Mathf.Min(Mathf.Min(gap, GazePerTick), Mathf.Min(last + GazeGain, gap * GazeBrake + GazeCreep)));
        }

        /// <summary>
        /// 向き from を to へ、up のまわりの横回しと上下だけで回す。一番短い回り方（FromToRotation）で回すと、
        /// 下を向いた顔を横へ向けた時に、回した分だけ頭が横へ倒れる
        /// </summary>
        public static Quaternion LevelTurn(Vector3 from, Vector3 to, Vector3 up)
        {
            // up とほぼ平行な向きは、横の向きが決まらない
            if (Vector3.Cross(from, up).sqrMagnitude < 1e-6f || Vector3.Cross(to, up).sqrMagnitude < 1e-6f)
                return Quaternion.FromToRotation(from, to);
            return Quaternion.LookRotation(to, up) * Quaternion.Inverse(Quaternion.LookRotation(from, up));
        }

        /// <summary>歩幅の度合いでの一周期の進み。段のあいだは直線で繋ぐ</summary>
        public static float StrideAt(float[] table, float at)
        {
            if (table == null || table.Length == 0) return 1f;
            if (table.Length != Reaches.Length) return table[table.Length - 1];
            if (at <= Reaches[0]) return table[0];
            for (var i = 1; i < Reaches.Length; i++)
            {
                if (at > Reaches[i]) continue;
                var k = (at - Reaches[i - 1]) / (Reaches[i] - Reaches[i - 1]);
                return Mathf.Lerp(table[i - 1], table[i], k);
            }
            return table[table.Length - 1];
        }

        /// <summary>溜まった秒から、置き直すこまの数。こまに満たない端は次へ持ち越す</summary>
        public static int TicksIn(float clock)
        {
            return clock < Tick ? 0 : Mathf.FloorToInt(clock / Tick + 1e-4f);
        }

        /// <summary>
        /// 瞬きの始まりから数えたこまでの効き。始まりで閉じ、次で半分、その次で開く。
        /// 閉じ切るこまの数 shut が 2 以上なら、半分から閉じて shut こま閉じたまま置き、半分を通って開く
        /// </summary>
        public static float BlinkWeight(int ticksSinceStart, int shut = 1)
        {
            if (shut > 1) return ticksSinceStart == 0 || ticksSinceStart == shut + 1 ? 0.45f : ticksSinceStart > 0 && ticksSinceStart <= shut ? 1f : 0f;
            return ticksSinceStart == 0 ? 1f : ticksSinceStart == 1 ? 0.45f : 0f;
        }

        /// <summary>瞬きの乱数の種。名前とこまの頭のずらしから決めるので、同じ人はいつも同じ列になる。0 にはならない</summary>
        public static uint BlinkSeed(string name, float lag)
        {
            unchecked
            {
                var h = 2166136261u;
                if (name != null)
                    for (var i = 0; i < name.Length; i++) h = (h ^ name[i]) * 16777619u;
                h = (h ^ (uint)Mathf.RoundToInt(lag * 65536f)) * 16777619u;
                // 似た名前（末尾の番号だけ違う人）でも列の頭から離れるよう、ビットを混ぜる
                h ^= h >> 16;
                h *= 0x85ebca6bu;
                h ^= h >> 13;
                h *= 0xc2b2ae35u;
                h ^= h >> 16;
                return h != 0u ? h : 1u;
            }
        }

        /// <summary>次の瞬きまでの秒。twice はその瞬きに続けてもう一回瞬くか。state は乱数の今の値で、呼ぶたびに進む</summary>
        public static float BlinkGap(ref uint state, out bool twice)
        {
            var gap = Mathf.Lerp(BlinkGapLeast, BlinkGapMost, Roll(ref state));
            twice = Roll(ref state) < BlinkTwiceShare;
            return gap;
        }

        /// <summary>息の吸い具合。phase は一息の中の位相（0〜1）で、0 と 1 で吐き切り、<see cref="BreathIn"/> で吸い切る</summary>
        public static float Breath(float phase)
        {
            phase = Mathf.Clamp01(phase);
            return phase < BreathIn
                ? Mathf.SmoothStep(0f, 1f, phase / BreathIn)
                : 1f - Mathf.SmoothStep(0f, 1f, (phase - BreathIn) / (1f - BreathIn));
        }

        /// <summary>
        /// 拍の山。始まりから down こまで 0 から 1 へ、続く back こまで 0 へなだらかに戻る。その外は 0。
        /// 頭の拍・うなずき・手の身振りで使う
        /// </summary>
        public static float Beat(int ticksSinceStart, int down, int back)
        {
            if (ticksSinceStart <= 0 || ticksSinceStart >= down + back) return 0f;
            return ticksSinceStart <= down
                ? Mathf.SmoothStep(0f, 1f, ticksSinceStart / (float)down)
                : 1f - Mathf.SmoothStep(0f, 1f, (ticksSinceStart - down) / (float)back);
        }

        /// <summary>話す口の開き。0〜1。tick は話し始めてからのこま、phase は人ごとの位相。一定の間で開け閉めすると機械じみるので、こまごとに開きを変える</summary>
        public static float TalkMouth(int tick, float phase)
        {
            return Mathf.Clamp01(0.5f + 0.5f * Mathf.Sin(tick * 1.9f + phase) * Mathf.Cos(tick * 0.7f + phase));
        }

        /// <summary>times 回のうなずきの山。0〜1。一回ごとに1こま空け、二回目からは <see cref="NodAgain"/> 倍</summary>
        public static float Nodding(int ticksSinceStart, int times)
        {
            const int each = NodDown + NodBack + 1;
            if (ticksSinceStart <= 0 || ticksSinceStart >= times * each) return 0f;
            return Beat(ticksSinceStart % each, NodDown, NodBack) * (ticksSinceStart < each ? 1f : NodAgain);
        }

        /// <summary>0 以上 1 未満の乱数（xorshift）</summary>
        static float Roll(ref uint state)
        {
            if (state == 0u) state = 1u;
            state ^= state << 13;
            state ^= state >> 17;
            state ^= state << 5;
            return (state >> 8) / 16777216f;
        }

        // ---- 流れ -----------------------------------------------------------------

        /// <summary>
        /// 再生中は頭から流す。エディタでは立ちの動きの頭の一こまを置いて見せるだけで、動かさない。
        /// 伏せたら骨を模型の素の値へ戻す（<see cref="Unpose"/>）
        /// </summary>
        void OnEnable()
        {
            if (Application.isPlaying) Restart();
            else Still();
        }

        void OnDisable()
        {
            if (Application.isPlaying) Close();
            else Unpose();
        }

        void Update()
        {
            if (Application.isPlaying) Step(Time.deltaTime);
        }

        void LateUpdate()
        {
            if (Application.isPlaying) Late();
        }

        /// <summary>エディタで見せる形。立ちの動きの頭の一こまに、年齢と体つきと座り方を重ねたもの</summary>
        public void Still()
        {
            DropLids();
            if (body != null && idle != null) Sample(idle, 0f);
        }

        /// <summary>
        /// 骨を模型の素の値へ戻す。エディタで記憶を伏せたときに呼ばれる。
        /// 置いた形のままシーンを保存すると、骨の数だけプレハブの上書きが残ってシーンが何 MB も太る
        /// </summary>
        public void Unpose()
        {
            DropLids();
#if UNITY_EDITOR
            if (body == null) return;
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
            {
                if (t == body) continue;
                var source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(t);
                if (source == null) continue;
                t.localPosition = source.localPosition;
                t.localRotation = source.localRotation;
                t.localScale = source.localScale;
            }
#endif
        }

        /// <summary>
        /// 見る先（主の目）を渡す。相手をしている人（<see cref="Attends"/>）だけが首と頭を向ける。null なら見ない
        /// </summary>
        public void Watch(Transform eye)
        {
            gaze = eye;
        }

        /// <summary>見る先（主の目）。渡されていなければ null</summary>
        public Transform Watched { get { return gaze; } }

        /// <summary>ボーンを置き終えた後に毎こま呼ぶ、腕の置き直し。手をつなぐ人のため（<see cref="HandInHand"/>）</summary>
        public System.Action Arms { get; set; }

        /// <summary>
        /// 主と並んで歩いている。根の位置は <see cref="HandInHand"/> が置く。
        /// こまの間も模型を根に付いて動かす。すぐ脇の人が1こまごとに主から離れては追いつくと、震えて見える
        /// </summary>
        public bool Led { get; set; }

        /// <summary>
        /// 頭から流し直す。有効になるたびに呼ばれる。エディタで確かめるときは直に呼ぶ
        /// </summary>
        public void Restart()
        {
            Home();
            look = Vector2.zero;
            letGo = 0f;
            laden = new float[ladenBy.Length];
            Burden(LadenSeconds);
            DropSight();
            DropTake();
            DropLids();
            FindLids();
            FindLife();
            FindTalk();
            Open();
            idleTime = idle != null ? lag * idle.length : 0f;
            phase = 0f;
            gait = Gait.Stand;
            reach = 1f;
            running = 0f;
            clock = lag * Tick;
            travelled = elapsed = 0f;
            gaitFor = GaitHold;
            moved = Vector3.zero;
            ticks = 0;
            fresh = true;
            Hold();
            Place();
            FreshFeet();
            Evaluate();
        }

        public void Close()
        {
            Home();
            if (graph.IsValid()) graph.Destroy();
            inputs = new AnimationClipPlayable[0];
            DropLids();
            DropTalk();
        }

        /// <summary>一フレーム分。dt 秒ぶん時計を進め、こまの頭が来たら骨を置き直す</summary>
        public void Step(float dt)
        {
            if (fresh) return;
            var now = transform.position;
            var step = now - last;
            step.y = 0f;
            last = now;
            // 一度きりの動きの間は、根を運ぶのはその動きだけ
            if (!Acting)
            {
                moved += step;
                travelled += step.magnitude;
            }

            clock += dt;
            elapsed += dt;
            var n = TicksIn(clock);
            if (n == 0) return;
            clock -= n * Tick;
            Advance(Mathf.Min(n, MostTicks) * Tick, Mathf.Min(n, MostTicks));
            Place();
            Evaluate();
        }

        /// <summary>フレームの終わり。根が動いても模型はこまの頭の置き場に留める</summary>
        public void Late()
        {
            if (fresh)
            {
                // Mover は同じ瞬間に開始位置へ戻っているので、ここで初めて根の置き場を読む。
                // 主はもう記憶の頭の立ち位置にいるので、相手をしている人は初めから主を見ている
                fresh = false;
                Hold();
                Place();
                gazeBudget = 360f;
                Evaluate();
                return;
            }
            Place();
            if (Led) Regrip();
        }

        /// <summary>根の今の置き場を、模型を据える所として掴む</summary>
        void Hold()
        {
            last = shownRoot = transform.position;
            heldAt = transform.TransformPoint(SeatNow);
            heldYaw = transform.eulerAngles.y;
        }

        /// <summary>こま数ぶん進める。span はそのこま数の秒</summary>
        void Advance(float span, int n)
        {
            if (act != null && actOver) Finish();
            blend += n;
            // 演出が人を離れた所へ移した時は、歩いた事にしない。向きもその場で合わせる
            if (Mover == null && (transform.position - shownRoot).magnitude > FarGap * n)
            {
                travelled = 0f;
                moved = Vector3.zero;
                heldYaw = transform.eulerAngles.y;
            }
            var speed = seated ? 0f : Pace(travelled, elapsed);
            elapsed = 0f;
            paceNow = speed;
            var natural = Natural;
            var stood = Upright;
            // 後ろへ小さく下がる間は立ちのまま、足の踏み替えで付いて行かせる
            Glide(n);
            backing = Steps && act == null && (KeepFacing ? glide != Vector3.zero : Mover != null && mover.Backing);
            var next = walk == null || seated || backing ? Gait.Stand : Choose(speed, natural, gait, run != null);
            gaitFor += n;
            if (Flips(gait, next))
            {
                if (gaitFor < GaitHold) next = gait;
                else gaitFor = 0;
            }
            gait = next;
            running = Mathf.MoveTowards(running, gait == Gait.Run ? 1f : 0f, n / (float)RunBlendTicks);
            if (Steps && act == null && stood != Upright)
            {
                // 立ちと歩きの替わり目で、上体も一こまでは替えない
                FindBones();
                if (blend > blendFor)
                {
                    Capture(StepShort);
                    // このこまから混ぜ始める。0 のままだと、このこまだけ新しい形がそのまま出て、次のこまで元の形へ戻る
                    blend = n;
                }
                if (stood) Depart();
            }
            footTicks += n;
            var paceWas = phase;
            // 足を留めない人（足首を付け直す模型）は、歩きの形のまま下がる
            var way = KeepFacing && Vector3.Dot(moved, transform.forward) < 0f ? -1f : 1f;
            switch (gait)
            {
                case Gait.Walk:
                    reach = SteadyMost(ReachOf(speed, natural));
                    phase = Mathf.Repeat(phase + way * travelled / Mathf.Max(0.05f, Mathf.Lerp(StrideAt(strides, reach), runStride, running)), 1f);
                    idleTime += span;
                    break;
                case Gait.Run:
                    reach = 1f;
                    phase = Mathf.Repeat(phase + travelled / Mathf.Max(0.05f, Mathf.Lerp(StrideAt(strides, reach), runStride, running)), 1f);
                    break;
                default:
                    reach = 1f;
                    idleTime += span;
                    break;
            }

            pacing = Mathf.Repeat(phase - paceWas, 1f);
            // 歩いているあいだは進む向きへ体を回す。止まったら据えた向きへ戻す。
            // 根の向きは変えないので、立ち位置の向き（会話の相手を向く向き）はそのまま
            var toward = transform.eulerAngles.y;
            if (!KeepFacing && gait != Gait.Stand && moved.sqrMagnitude > 1e-6f)
                toward = Mathf.Atan2(moved.x, moved.z) * Mathf.Rad2Deg;
            TurnTo(toward, n);
            Spin();
            heldAt = transform.TransformPoint(SeatNow);
            gazeBudget = GazePerTick * n;
            turnTicks = n;
            TickBlink(n);
            TickBrowse(n);
            TickLife(span, n);
            TickTalk(n);
            TickShake(n);
            TickTake(n);
            // 歩き出したら、据えた形をこまごとに少しずつ解く
            if (stance) letGo = Mathf.MoveTowards(letGo, Upright ? 0f : 1f, span / (Upright ? LetGoSeconds : StanceOffSeconds));
            else if (LetGo()) letGo = Mathf.Min(1f, letGo + span / LetGoSeconds);
            Burden(span);
            travelled = 0f;
            moved = Vector3.zero;
            if (act != null) Perform(n);
            shownRoot = transform.position;
        }

        /// <summary>立っていて、一度きりの動きも流していない</summary>
        bool Upright { get { return gait == Gait.Stand && act == null; } }

        /// <summary>手の物が見えているかに合わせて、腕を寄せる効きを span 秒ぶん進める</summary>
        void Burden(float span)
        {
            for (var i = 0; i < laden.Length; i++)
            {
                var item = ladenBy[i];
                var seen = item != null && item.enabled && item.gameObject.activeInHierarchy;
                laden[i] = Mathf.MoveTowards(laden[i], seen ? 1f : 0f, span / LadenSeconds);
            }
        }

        /// <summary>
        /// 物を提げた腕を、歩くあいだだけ立った形へ寄せる。親の骨から書くので、動きが置いた向きは先に拾う。
        /// 据えた形を解いている途中の人は、解いた分だけ寄せる
        /// </summary>
        void Laden()
        {
            if (Upright) return;
            for (var i = 0; i < laden.Length && i * 3 + 2 < ladenArms.Length; i++)
            {
                var keep = Mathf.Lerp(LadenKeep, LadenKeepRun, running) * laden[i] * (letsGo ? letGo : 1f);
                if (keep <= 0f) continue;
                Transform upper = ladenArms[i * 3], lower = ladenArms[i * 3 + 1], hand = ladenArms[i * 3 + 2];
                if (upper == null || lower == null || hand == null) continue;
                Quaternion a = upper.rotation, b = lower.rotation, c = hand.rotation;
                upper.rotation = Quaternion.Slerp(a, body.rotation * ladenRest[i * 3], keep);
                lower.rotation = Quaternion.Slerp(b, body.rotation * ladenRest[i * 3 + 1], keep);
                hand.rotation = Quaternion.Slerp(c, body.rotation * ladenRest[i * 3 + 2], keep);
            }
        }

        /// <summary>模型をこまの頭の置き場に据える。こまのあいだは根が動いてもここに留める</summary>
        void Place()
        {
            if (body == null) return;
            body.position = Led ? heldAt + transform.position - shownRoot : heldAt;
            body.rotation = Quaternion.Euler(0f, heldYaw, 0f);
        }

        void Open()
        {
            if (graph.IsValid()) graph.Destroy();
            if (animator == null || idle == null) return;
            // 画面の外で骨が書かれないと、毎こま重ねる揺れがその間に溜まり、見えた瞬間に傾いている
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            graph = PlayableGraph.Create(name + ".Motion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Motion", animator);
            acting = default(AnimationClipPlayable);
            var clips = new[] { idle, walk, run };
            mixer = AnimationMixerPlayable.Create(graph, clips.Length);
            inputs = new AnimationClipPlayable[clips.Length];
            for (var i = 0; i < clips.Length; i++)
            {
                if (clips[i] == null) continue;
                inputs[i] = AnimationClipPlayable.Create(graph, clips[i]);
                inputs[i].SetApplyFootIK(false);
                graph.Connect(inputs[i], 0, mixer, i);
            }
            output.SetSourcePlayable(mixer);
            graph.Play();
        }

        /// <summary>今の歩き方と周期で骨を置き、年齢・体つき・座り方で上書きする</summary>
        void Evaluate()
        {
            if (!graph.IsValid()) return;
            // 体を回し始めるか立ち止まったら、足を運ぶ先を先に読む
            if (footed && !rested && Steps && Upright && (soles[0].how != Sole.Free || soles[1].how != Sole.Free || work != Footwork.Stand || Mathf.Abs(Mathf.DeltaAngle(yawWas, heldYaw)) > 0.01f || (body.position - bodyWas).sqrMagnitude > 1e-6f))
                ReadRest();
            if (footed && !rested && spinning) ReadRest();
            var wRun = run != null ? running : 0f;
            var wWalk = gait == Gait.Stand ? 0f : reach * (1f - wRun);
            var wIdle = 1f - wRun - wWalk;
            if (act != null) wIdle = wWalk = wRun = 0f;
            Set(0, idle, wIdle, idle != null ? Mathf.Repeat(idleTime, idle.length) : 0f);
            Set(1, walk, wWalk, walk != null ? phase * walk.length : 0f);
            Set(2, run, wRun, run != null ? Mathf.Repeat(phase + RunLead, 1f) * run.length : 0f);
            if (acting.IsValid())
            {
                mixer.SetInputWeight(3, act != null ? 1f : 0f);
                if (act != null) acting.SetTime(actTime);
            }
            graph.Evaluate(0f);
            regripped = 0f;
            living = true;
            Settle();
            living = false;
            ticks++;
        }

        void Set(int i, AnimationClip clip, float weight, float time)
        {
            if (clip == null || i >= inputs.Length || !inputs[i].IsValid())
            {
                if (i < mixer.GetInputCount()) mixer.SetInputWeight(i, 0f);
                return;
            }
            mixer.SetInputWeight(i, weight);
            inputs[i].SetTime(time);
        }

        /// <summary>
        /// 動きを置いたあとの上書き。縮尺 → 背の曲げ → 据えた向き → 足首の順。
        /// 据えた腕は背を曲げたあとに置くので、背の丸みにつられない。
        /// 足首は脚が決まったあとで脛の先へ付け直す。
        /// 立っている時の揺れは、その姿勢へ重ねる。再生の流れから来た時だけで、直に呼んだ時は揺らさない。話す人の手（<see cref="Talk"/>）も同じ
        /// </summary>
        public void Settle()
        {
            Shape(stance || LetGo() ? 1f - letGo : 1f);
            if (body != null) Laden();
            for (var i = 0; i < feet.Length && i < ankles.Length; i++)
                if (feet[i] != null && ankles[i] != null) feet[i].position = ankles[i].position;
            if (living) { Steadying(); Jolting(); Twisting(); Swinging(); }
            // 移り切った構えは先に置く。後から置くと、息も話す時の手も消えて、固まったまま話す
            if (Moved) ToShift(1f);
            if (living) Liven();
            Aim();
            if (living) Talk();
            if (!Moved) Shifting();
            Posed();
            if (living) { HeldLife(); HeldTalk(); }
            AimPosed();
            Take();
            // 首と頭は持ち物より先に回す（イヤホンは頭に付いてくる）
            Gaze();
            Face();
            Melt();
            // 姿勢の移りは脚も動かすので、足はその後で留める
            Footing();
            if (living && Arms != null) Arms();
            for (var i = 0; i < carried.Length && i < carriers.Length && i < carryAt.Length && i < carryTurn.Length; i++)
            {
                if (carried[i] == null || carriers[i] == null) continue;
                carried[i].SetPositionAndRotation(carriers[i].TransformPoint(carryAt[i]), carriers[i].rotation * carryTurn[i]);
            }
        }

        /// <summary>縮尺・背の曲げ・据えた向きを置く。keep は据えた向きを残す割合</summary>
        void Shape(float keep)
        {
            for (var i = 0; i < sized.Length && i < sizes.Length; i++)
                if (sized[i] != null) sized[i].localScale = sizes[i];
            if (body != null)
            {
                var right = body.right;
                for (var i = 0; i < bent.Length && i < bends.Length; i++)
                    if (bent[i] != null) bent[i].rotation = Quaternion.AngleAxis(bends[i], right) * bent[i].rotation;
                var frame = body.rotation;
                if (keep >= 1f)
                {
                    for (var i = 0; i < held.Length && i < holds.Length; i++)
                        if (held[i] != null) held[i].rotation = frame * holds[i];
                }
                else if (keep > 0f)
                {
                    // 解くあいだは、動きが置いた向きと据えた向きを混ぜる。
                    // 親の骨から順に書くと子の向きが変わるので、動きの向きは先に全部拾っておく
                    if (moving.Length != held.Length) moving = new Quaternion[held.Length];
                    for (var i = 0; i < held.Length; i++) moving[i] = held[i] != null ? held[i].rotation : Quaternion.identity;
                    for (var i = 0; i < held.Length && i < holds.Length; i++)
                        if (held[i] != null) held[i].rotation = Quaternion.Slerp(moving[i], frame * holds[i], keep);
                }
            }
        }

        /// <summary>
        /// 演出が掛けている形（<see cref="Pose"/>）を置く。親の骨から順に、動きが置いた向きから形の向きへ効きの分だけ寄せる。
        /// 寄せる元は、親を回す前の向き。親を回した後の向きから寄せると、途中で角が半周を越えた所で近道が裏返り、手首が一こまで反転する
        /// </summary>
        void Posed()
        {
            if (pose < 0 || poseWeight <= 0f || body == null || posed.Length == 0) return;
            var n = posed.Length;
            var frame = body.rotation;
            if (poseFrom.Length != n) poseFrom = new Quaternion[n];
            for (var i = 0; i < n; i++) if (posed[i] != null) poseFrom[i] = posed[i].rotation;
            for (var i = 0; i < n; i++)
            {
                var k = pose * n + i;
                if (posed[i] == null || k >= poses.Length) continue;
                var want = frame * poses[k];
                posed[i].rotation = poseWeight >= 1f ? want : Quaternion.Slerp(poseFrom[i], want, poseWeight);
            }
        }

        /// <summary>もう一つの構え（<see cref="Shift"/>）を置く。親の骨から順に、いまの向きから構えの向きへ移った分だけ寄せる</summary>
        void Shifting()
        {
            if (shift <= 0f || body == null) return;
            var steps = shift < 1f && shifted.Length > 0 && lifeLegs.Length == 6;
            if (steps) ReadShift();
            ToShift(shift);
            if (shift >= 1f || shifted.Length == 0) return;
            if (steps) StepShift();
            // 座る・立つの途中は、上体を前へ倒して重心を足の上へ運ぶ。両端では 0 なので、移り終えた形は変わらない
            Bow(SitLean * 4f * shift * (1f - shift));
        }

        void ToShift(float weight)
        {
            var frame = body.rotation;
            for (var i = 0; i < shifted.Length && i < shifts.Length; i++)
            {
                if (shifted[i] == null) continue;
                var want = frame * shifts[i];
                shifted[i].rotation = weight >= 1f ? want : Quaternion.Slerp(shifted[i].rotation, want, weight);
            }
        }

        /// <summary>
        /// 上体を degrees 度だけ前へ倒し、頭で少し戻す。Rocketbox は腿が Spine の子なので、Spine を回すと脚も回る。
        /// 届かなければ腰を下げ、脚を曲げ直して、足首と足の向きを元の所へ戻す
        /// </summary>
        void Bow(float degrees)
        {
            var right = body.right;
            var legs = lifeLegs.Length > 0;
            Vector3 ankleL = legs ? lifeLegs[2].position : Vector3.zero, ankleR = legs ? lifeLegs[5].position : Vector3.zero;
            Quaternion turnL = legs ? lifeLegs[2].rotation : Quaternion.identity, turnR = legs ? lifeLegs[5].rotation : Quaternion.identity;
            Tilt(talkSpine, degrees, right);
            // 模型の鎖骨は首の子なので、首で戻すと腕まで後ろへ回る。頭だけで戻す
            Tilt(lifeHead, -degrees * SitHead, right);
            if (!legs) return;
            var over = Mathf.Max(Beyond(0, ankleL, body.up), Beyond(3, ankleR, body.up));
            if (over > 0f) lifeHips.position -= body.up * over;
            Plant(lifeLegs[0], lifeLegs[1], lifeLegs[2], ankleL, turnL, -right);
            Plant(lifeLegs[3], lifeLegs[4], lifeLegs[5], ankleR, turnR, -right);
        }

        // ---- 一度きりの動き ---------------------------------------------------------

        /// <summary>
        /// 動きの中の体の道すじ。こまごとの、腰の水平の場所（模型の根のローカルを、体の大きさ humanScale で割った値）、
        /// 腰と肩の向き（度）、始めからの道のり（0〜1）。同じ動きは誰が流しても同じなので、一度読んだら取っておく
        /// </summary>
        sealed class Path
        {
            public Vector3[] at;
            public float[] yaw, far;

            public float Read(float time, out Vector3 where, out float turn)
            {
                var x = Mathf.Clamp(time / Tick, 0f, at.Length - 1);
                var i = Mathf.Min((int)x, at.Length - 2);
                where = Vector3.Lerp(at[i], at[i + 1], x - i);
                turn = Mathf.Lerp(yaw[i], yaw[i + 1], x - i);
                return Mathf.Lerp(far[i], far[i + 1], x - i);
            }
        }

        static readonly System.Collections.Generic.Dictionary<AnimationClip, Path> Paths = new System.Collections.Generic.Dictionary<AnimationClip, Path>();

        /// <summary>着く所を渡した時に、動きの進みを伸び縮みさせてよい割合と、向きを回してよい度。外れるとエディタで知らせる</summary>
        const float LandLeast = 0.8f, LandMost = 1.25f, LandTurn = 20f;

        /// <summary>今流している動き。null なら立ち・歩き・走り</summary>
        AnimationClip act;
        AnimationClipPlayable acting;
        Path path;
        float actTime, actSpeed;
        bool actHold, actOver;
        int actOut;
        /// <summary>流し始めた時の、根の場所と向き、根から見えている腰までの水平のずれ、模型の根の向き</summary>
        Vector3 actFrom, actHips;
        float actYaw, actBody;
        /// <summary>着く所を合わせるためのずらしと回し。道のりに比例して掛ける</summary>
        Vector3 landShift;
        float landTurn;
        /// <summary>流す前の根の置き場。流し直す時に戻す</summary>
        bool strayed;
        Vector3 homeAt;
        Quaternion homeTurn;

        /// <summary>動きが置くボーン。瞼・顎・目は表情が置くので入れない</summary>
        Transform[] bones;
        Vector3[] fromAt;
        Quaternion[] fromTurn;
        Vector3 fromHips, fromRoot;
        /// <summary>見えている姿勢を置いた時の根の場所</summary>
        Vector3 shownRoot;
        Quaternion fromHipsTurn;
        int blend, blendFor;

        /// <summary>一度きりの動きを流している。<see cref="Mover"/> はこのあいだ根を動かさない。終わりの姿勢で止まっている間も true</summary>
        public bool Acting { get { return act != null && !actOver; } }

        /// <summary>
        /// 動き clip を一度だけ流す。今見えている姿勢から blendIn こまで移り、終わったら blendOut こまで立ち・歩き・走りへ戻る。
        /// hold なら終わりの姿勢のまま <see cref="Release"/> を待つ。speed は速さの倍率。
        ///
        /// **模型は流し始めの場所に据えたまま、根の Transform だけを腰の真下へ運ぶ。** 着いた足は動きのとおりに止まり、
        /// 接地の影・視線・後に続く <see cref="Mover"/> は本当の場所を見る。
        ///
        /// landAt と landYaw（どちらもワールド）を渡すと、終わりがそこへ来るよう、進みと回りを道のりに比例してずらす。
        /// ずらした分だけ着いた足も動くので、動きの元の進みに近い所を渡す
        /// </summary>
        public void Act(AnimationClip clip, int blendIn = 2, int blendOut = 3, bool hold = false, float speed = 1f, Vector3? landAt = null, float? landYaw = null)
        {
            if (clip == null || !graph.IsValid() || body == null) return;
            if (fresh) Late();
            if (!strayed)
            {
                strayed = true;
                homeAt = transform.localPosition;
                homeTurn = transform.localRotation;
            }
            FindBones();
            Capture(blendIn);
            Load(clip);
            path = PathOf(clip);
            act = clip;
            actTime = 0f;
            actSpeed = speed;
            actHold = hold;
            actOver = false;
            actOut = blendOut;

            Vector3 at;
            float turn;
            path.Read(0f, out at, out turn);
            actFrom = transform.position;
            actYaw = heldYaw;
            actBody = actYaw - turn * Side;
            actHips = bones.Length > 0 ? fromHips - shownRoot : Vector3.zero;
            actHips.y = 0f;
            landShift = Vector3.zero;
            landTurn = 0f;
            if (landAt.HasValue || landYaw.HasValue) Land(landAt, landYaw);
            travelled = elapsed = 0f;
            moved = Vector3.zero;
            last = transform.position;
        }

        /// <summary>流している動きを終えて、blendOut こまで立ち・歩き・走りへ戻す。次のこまから移り始める</summary>
        public void Release(int blendOut = 3)
        {
            if (!Acting) return;
            actOver = true;
            actOut = blendOut;
        }

        /// <summary>裏返した体（根の縮尺の x が負）では、回る向きが逆になる</summary>
        float Side { get { return body.lossyScale.x < 0f ? -1f : 1f; } }

        /// <summary>動きの中の場所を、ワールドの長さへ直す。向きは模型の根のまま</summary>
        Vector3 Sized(Vector3 at) { return Vector3.Scale(at, body.lossyScale) * (animator != null ? animator.humanScale : 1f); }

        void Land(Vector3? landAt, float? landYaw)
        {
            Vector3 a, b;
            float p, q;
            path.Read(0f, out a, out p);
            path.Read(act.length, out b, out q);
            var go = Quaternion.Euler(0f, actBody, 0f) * Sized(b - a);
            if (landAt.HasValue)
            {
                landShift = landAt.Value - actFrom - go;
                landShift.y = 0f;
            }
            if (landYaw.HasValue) landTurn = Mathf.DeltaAngle(actYaw + (q - p) * Side, landYaw.Value);
#if UNITY_EDITOR
            var far = go.magnitude;
            var ratio = far > 0.05f ? (go + landShift).magnitude / far : 1f;
            if (ratio < LandLeast || ratio > LandMost || Mathf.Abs(landTurn) > LandTurn)
                Debug.LogWarning(string.Format("{0}: {1} の着く所が動きから離れている。進み {2:0.00} 倍、向き {3:0} 度", name, act.name, ratio, landTurn), this);
#endif
        }

        /// <summary>流している動きを n こま進めて、根と模型の置き場を決める</summary>
        void Perform(int n)
        {
            actTime = Mathf.Min(actTime + n * Tick * actSpeed, act.length);
            Vector3 start, at;
            float yaw0, yaw;
            path.Read(0f, out start, out yaw0);
            var k = path.Read(actTime, out at, out yaw);
            var root = actFrom + Quaternion.Euler(0f, actBody, 0f) * Sized(at - start) + landShift * k;
            root.y = transform.position.y;
            transform.position = root;
            transform.rotation = Quaternion.Euler(0f, actYaw + (yaw - yaw0) * Side + landTurn * k, 0f);
            last = root;

            heldYaw = actBody + landTurn * k;
            var level = transform.TransformPoint(SeatNow).y;
            heldAt = root + actHips - Quaternion.Euler(0f, heldYaw, 0f) * Sized(at);
            heldAt.y = level;
            if (actTime >= act.length - 1e-4f && !actHold) actOver = true;
        }

        /// <summary>終わった動きを外す。終わりが歩きか走りの途中なら、足の前後に合う周期から続ける</summary>
        void Finish()
        {
            Capture(actOut);
            Vector3 a, b;
            float turn;
            var back = Mathf.Max(0f, actTime - 2f * Tick);
            path.Read(back, out a, out turn);
            path.Read(actTime, out b, out turn);
            var speed = actTime > back ? Sized(b - a).magnitude / (actTime - back) * actSpeed : 0f;
            var natural = Natural;
            if (walk != null && !seated && speed > natural * 0.4f)
            {
                gait = Choose(speed, natural, Gait.Walk, run != null);
                running = gait == Gait.Run ? 1f : 0f;
                phase = PhaseNow();
            }
            // 止まって終わったら、歩きへ戻る時も立ちから歩き出す
            else if (Steps) gait = Gait.Stand;
            heldYaw = transform.eulerAngles.y;
            act = null;
            path = null;
        }

        /// <summary>左足が最も前にある周期</summary>
        const float LeftAhead = 0.03f;

        /// <summary>今の両足の前後と高さに合う、歩きの周期。浮いている足は前へ出る途中とみなす</summary>
        float PhaseNow()
        {
            if (animator == null || !animator.isHuman) return phase;
            Transform l = animator.GetBoneTransform(HumanBodyBones.LeftFoot), r = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            var gap = l.position - r.position;
            var ahead = Vector3.Dot(gap, transform.forward) / Mathf.Max(0.1f, StrideAt(strides, 1f) * 0.5f);
            var angle = Mathf.Acos(Mathf.Clamp(ahead, -1f, 1f)) / (2f * Mathf.PI);
            return Mathf.Repeat(LeftAhead + (gap.y > 0f ? -angle : angle), 1f);
        }

        void FindBones()
        {
            if (bones != null) return;
            var found = new System.Collections.Generic.List<Transform>();
            if (animator != null && animator.isHuman)
                for (var i = HumanBodyBones.Hips; i < HumanBodyBones.LastBone; i++)
                {
                    if (i == HumanBodyBones.LeftEye || i == HumanBodyBones.RightEye || i == HumanBodyBones.Jaw) continue;
                    var t = animator.GetBoneTransform(i);
                    if (t != null) found.Add(t);
                }
            bones = found.ToArray();
            fromAt = new Vector3[bones.Length];
            fromTurn = new Quaternion[bones.Length];
        }

        /// <summary>今見えている姿勢を取っておき、次のこまから over こまで新しい姿勢へ移す</summary>
        void Capture(int over)
        {
            for (var i = 0; i < bones.Length; i++)
            {
                fromAt[i] = bones[i].localPosition;
                fromTurn[i] = bones[i].localRotation;
            }
            if (bones.Length > 0)
            {
                fromHips = bones[0].position;
                fromHipsTurn = bones[0].rotation;
            }
            fromRoot = shownRoot;
            blend = 0;
            blendFor = Mathf.Max(0, over);
        }

        /// <summary>取っておいた姿勢から、置いたばかりの姿勢へ寄せる。腰はワールドで寄せるので、模型の根が替わっても跳ばない。取っておいた腰も根と一緒に進める</summary>
        void Melt()
        {
            if (blend <= 0 || blend > blendFor) return;
            var w = blend / (blendFor + 1f);
            var skull = act == null && living && body != null ? head != null ? head : talkSkull : null;
            var faces = skull != null ? skull.rotation : Quaternion.identity;
            for (var i = 1; i < bones.Length; i++)
            {
                bones[i].localPosition = Vector3.Lerp(fromAt[i], bones[i].localPosition, w);
                bones[i].localRotation = Quaternion.Slerp(fromTurn[i], bones[i].localRotation, w);
            }
            if (bones.Length > 0)
                bones[0].SetPositionAndRotation(Vector3.Lerp(fromHips + shownRoot - fromRoot, bones[0].position, w), Quaternion.Slerp(fromHipsTurn, bones[0].rotation, w));
            if (skull == null) return;
            // 顔の横の向きは視線が決めた所に留める。取っておいた姿勢と混ぜると、移りの間だけ頭が余分に回って戻る
            var off = skull.rotation * Quaternion.Inverse(faces);
            var turn = -ArmReach.TwistAngle(off, body.up);
            if (neck != null) Tilt(neck, turn * NeckShare, body.up);
            Tilt(skull, turn * (neck != null ? 1f - NeckShare : 1f), body.up);
        }

        /// <summary>動きを混ぜ機の四本目へ繋ぐ</summary>
        void Load(AnimationClip clip)
        {
            if (mixer.GetInputCount() < 4) mixer.SetInputCount(4);
            if (acting.IsValid())
            {
                graph.Disconnect(mixer, 3);
                acting.Destroy();
            }
            acting = AnimationClipPlayable.Create(graph, clip);
            acting.SetApplyFootIK(false);
            graph.Connect(acting, 0, mixer, 3);
            mixer.SetInputWeight(3, 0f);
        }

        /// <summary>動きだけを流して道すじを読む。読んだ後は、取っておいた姿勢へ戻す</summary>
        Path PathOf(AnimationClip clip)
        {
            Path made;
            if (Paths.TryGetValue(clip, out made)) return made;
            var n = Mathf.Max(2, Mathf.CeilToInt(clip.length / Tick - 1e-3f) + 1);
            made = new Path { at = new Vector3[n], yaw = new float[n], far = new float[n] };
            if (bones.Length > 0)
            {
                Transform hipL = animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), hipR = animator.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                Transform armL = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), armR = animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
                for (var i = 0; i < 3; i++) mixer.SetInputWeight(i, 0f);
                mixer.SetInputWeight(3, 1f);
                for (var i = 0; i < n; i++)
                {
                    acting.SetTime(Mathf.Min(i * Tick, clip.length));
                    graph.Evaluate(0f);
                    var at = body.InverseTransformPoint(bones[0].position) / animator.humanScale;
                    at.y = 0f;
                    // 左右の腰と肩を結ぶ線から見る。うつ伏せや仰向けに倒れても向きが決まる
                    var right = body.InverseTransformVector(hipR.position - hipL.position + armR.position - armL.position);
                    var yaw = Mathf.Atan2(-right.z, right.x) * Mathf.Rad2Deg;
                    made.at[i] = at;
                    made.yaw[i] = i == 0 ? yaw : made.yaw[i - 1] + Mathf.DeltaAngle(made.yaw[i - 1], yaw);
                    made.far[i] = i == 0 ? 0f : made.far[i - 1] + Vector3.Distance(at, made.at[i - 1]);
                }
                mixer.SetInputWeight(3, 0f);
                for (var i = 0; i < bones.Length; i++)
                {
                    bones[i].localPosition = fromAt[i];
                    bones[i].localRotation = fromTurn[i];
                }
            }
            // その場の動きは、道のりの代わりに時間で配る
            var whole = made.far[n - 1];
            for (var i = 0; i < n; i++) made.far[i] = whole > 0.1f ? made.far[i] / whole : i / (n - 1f);
            Paths[clip] = made;
            return made;
        }

        /// <summary>一度きりの動きで運んだ根を、流す前の置き場へ戻す</summary>
        void Home()
        {
            act = null;
            path = null;
            blendFor = 0;
            if (!strayed) return;
            strayed = false;
            transform.localPosition = homeAt;
            transform.localRotation = homeTurn;
        }

        /// <summary>
        /// もう歩き出していれば、据えた形を解き終えた所まで一度に進める（letsGo）。
        /// 思い出して記憶の途中から始める時に、手すりから身を起こす動きをやり直させない
        /// </summary>
        public void SkipLetGo()
        {
            if (LetGo()) letGo = 1f;
        }

        /// <summary>据えた形を解いているか。letsGo の人が、Mover で歩き出したあと</summary>
        bool LetGo()
        {
            return letsGo && Mover != null && mover.Started;
        }

        /// <summary>同じ物に付いた、根を運ぶ線。無ければ null</summary>
        Mover Mover
        {
            get
            {
                if (!moverLooked) { mover = GetComponent<Mover>(); moverLooked = true; }
                return mover;
            }
        }
        Mover mover;
        bool moverLooked;

        /// <summary>
        /// 首と頭を主の目へ向ける。姿勢のままの顔の向きから、向ける先（<see cref="GazeAt"/>）までの差を
        /// <see cref="gazeBudget"/> だけ詰め、首に <see cref="NeckShare"/>、残りを頭に掛ける
        /// </summary>
        void Gaze()
        {
            var budget = gazeBudget;
            var span = turnTicks;
            var swung = body != null ? Mathf.DeltaAngle(gazeYaw, body.eulerAngles.y) : 0f;
            gazeBudget = 0f;
            turnTicks = 0;
            if (body != null) gazeYaw = body.eulerAngles.y;
            if (body == null) return;
            if (head == null) Browsed(budget, span, swung);
            // 見るのをやめた後は、向けた分を戻し切るまで続ける。一度に外すと、頭が一こまで前へ跳ぶ
            else if (gaze != null && (attends || look.sqrMagnitude > 1e-6f)) TurnHead(head, neck, headAim, Reaching ? pinch.position : gaze.position, attends, budget, span, swung);
            var skull = head != null ? head : talkSkull;
            if (skull != null) headYaw = body.eulerAngles.y + AnglesOf(skull.rotation * (head != null ? headAim : browseAim)).x;
        }

        /// <summary>首と頭を target へ向ける。looks でなければ、向けた分を戻していく</summary>
        void TurnHead(Transform skull, Transform nape, Vector3 aimed, Vector3 target, bool looks, float budget, int span, float swung)
        {
            var eye = skull.position + body.up * (EyeAbove * body.lossyScale.y);
            var rest = AnglesOf(skull.rotation * aimed);
            // 上体をひねった分だけ、首を回せる範囲も回る。振り返りで首と頭に掛けた分は、首の角のうちに数える
            var turned = new Vector2(twisted + turnedBack * BackChest, 0f);
            var toEye = AnglesOf(target - eye) - turned;
            var sees = looks && Sees(toEye, gazeUpRelease);
            var want = looks ? GazeAt(toEye, rest - turned, gazeUp, gazeUpRelease) + turned - rest : Vector2.zero;
            // 見る先が後ろにあって体を回している途中は、顔を体の行き先へ先に向ける
            if (!sees && looks && act == null) want.x += Mathf.Clamp(Mathf.DeltaAngle(heldYaw, turnTo), -GazeSide, GazeSide);
            // 一度きりの動きは首と頭も動かす。向けた分は戻しておく
            if (act != null) want = Vector2.zero;
            want.x = Mathf.DeltaAngle(0f, want.x);
            // 体は一こまに首より大きく回る。回った分を首で逆へ戻して、見ている間の頭の向きを保つ。
            // 戻さないと、曲がる間に頭が体に連れられて主から外れ、遅れて向き直る
            var before = look;
            if (act == null && budget < 360f && sees)
                look.x = Steadied(look.x, rest.x - turned.x, Undone(swung, Mathf.DeltaAngle(rest.x + look.x - swung, toEye.x + turned.x)));
            if (span <= 0 || budget >= 360f)
            {
                // こまを進めない置き直しと、向け切る置き直し（gazeBudget 360）は、今までどおり一度に詰める。
                // 向け切った時だけ速さを 0 へ戻す。回している途中の置き直し（Refresh）では、次のこまも今の速さから続ける
                look = Vector2.MoveTowards(look, want, budget);
                if (budget >= 360f) gazePace = 0f;
            }
            else
                for (var i = 0; i < span; i++)
                {
                    gazePace = GazeStep((want - look).magnitude, gazePace);
                    look = Vector2.MoveTowards(look, want, gazePace);
                }
            // 体が速く回るこまも、頭の世界での向きは GazePerTick までしか変えない。首を回せる範囲を越える分は体に付いて行く
            if (span > 0 && budget < 360f && act == null) look.x = Slowed(look.x, rest.x, body.eulerAngles.y, headYaw, GazePerTick * span);
            lookGap = (want - look).magnitude;
            // こまを進めない置き直し（起こした直後の向け切り、Refresh）では瞬かない
            if (span > 0) Glance((look - before).magnitude / span);
            if (look.sqrMagnitude < 1e-6f) return;
            var face = skull.rotation * aimed;
            var aim = DirectionOf(rest + look);
            // 首は、向ける角のうち NeckShare だけを同じ回し方で受け持つ
            if (nape != null) nape.rotation = LevelTurn(face, DirectionOf(rest + look * NeckShare), body.up) * nape.rotation;
            skull.rotation = LevelTurn(skull.rotation * aimed, aim, body.up) * skull.rotation;
        }

        /// <summary>
        /// 演出が掛けた表情を置く。頭の傾けと伏せは主の目へ向けた後の頭に重ねる。
        /// 顔の骨は素の位置にずらしの和を足した所へ、顎は素の向きから開けた向きへ、どちらも絶対の値で書く（何度重ねても同じ形）。
        /// 表情のボーンを持たない人（組み立てで繋いでいない人）は、瞬きの瞼だけを置く
        /// </summary>
        void Face()
        {
            // 話す拍とうなずきは、演出の傾けと伏せへ足す
            var roll = living ? leanRoll + talkRoll : leanRoll;
            var bow = living ? leanBow + talkBow : leanBow;
            if (head != null && body != null && (Mathf.Abs(roll) > 1e-3f || Mathf.Abs(bow) > 1e-3f))
            {
                var aim = head.rotation * headAim;
                head.rotation = Quaternion.AngleAxis(-roll, aim) * Quaternion.AngleAxis(bow, body.right) * head.rotation;
            }
            // 組み立てで頭を渡していない人（路地の買い手）も、話す拍とうなずきでは動かす。顔の向きは体の前とみなす
            else if (living && head == null && body != null && talkSkull != null && (Mathf.Abs(talkRoll) > 1e-3f || Mathf.Abs(talkBow) > 1e-3f))
                talkSkull.rotation = Quaternion.AngleAxis(-talkRoll, body.forward) * Quaternion.AngleAxis(talkBow, body.right) * talkSkull.rotation;
            if (living && body != null && Mathf.Abs(shakeNow) > 1e-3f) Tilt(head != null ? head : talkSkull, shakeNow, body.up);
            Features();
            Stare();
            Mouth();
        }

        /// <summary>顎を、演出が頼んだ開き（<see cref="Jaw"/>）と話す口の開きの大きい方で置く</summary>
        void Mouth()
        {
            var open = living && talkOpen > 0f ? Mathf.Max(jawOpen, talkOpen) : jawOpen;
            if (jaw != null) jaw.localRotation = jawRest * JawTurn(open);
            else if (foundJaw != null && (open > 0f || foundJawMoved))
            {
                foundJaw.localRotation = foundJawRest * JawTurn(open);
                foundJawMoved = open > 0f;
            }
            ShowLips(LipPart(open));
        }

        /// <summary>
        /// 顎の開き（度）から、顔の絵の上唇に描いてある閉じた口の影を消す割合（0〜1）。
        /// 唇の間に細い影ができるだけの開きでは消さず、上の歯が見え始める所までに消し切る
        /// </summary>
        public static float LipPart(float degrees)
        {
            return Mathf.Clamp01(Mathf.InverseLerp(LipShut, LipOpen, degrees));
        }

        /// <summary>閉じた口の影を消し始める顎の開きと、消し切る開き。度</summary>
        const float LipShut = 1.2f, LipOpen = 4f;

        /// <summary>目の玉を主の目へ向ける。素の向きから絶対の値で書く</summary>
        void Stare()
        {
            if (head == null) { BrowseStare(); return; }
            if (eyeRest.Length != eyes.Length) return;
            var aim = head.rotation * headAim;
            for (var i = 0; i < eyes.Length; i++)
            {
                if (eyes[i] == null) continue;
                eyes[i].localRotation = eyeRest[i];
                if (gaze == null || eyeShare <= 0f) continue;
                Turn(eyes[i], aim, gaze.position, eyeShare);
            }
        }

        /// <summary>顔の向きが aim の時に、目の玉 ball を target へ share の割合だけ回す</summary>
        static void Turn(Transform ball, Vector3 aim, Vector3 target, float share)
        {
            var turn = Quaternion.FromToRotation(aim, target - ball.position);
            ball.rotation = Quaternion.RotateTowards(Quaternion.identity, Quaternion.Slerp(Quaternion.identity, turn, share), EyeMost) * ball.rotation;
        }

        /// <summary>表情のボーンと瞼を置く。瞼は素の位置（表情が動かす人は、表情を掛けた位置）から閉じ切る位置へ、瞬きの効きの分だけ寄せる</summary>
        void Features()
        {
            var n = faced.Length;
            if (n > 0 && faceRest.Length == n)
            {
                for (var i = 0; i < n; i++)
                {
                    if (faced[i] == null) continue;
                    var at = faceRest[i];
                    for (var m = 0; m < moods.Length; m++)
                    {
                        var k = m * n + i;
                        if (moods[m] > 0f && k < faceShift.Length) at += faceShift[k] * moods[m];
                    }
                    faced[i].localPosition = at;
                }
            }
            for (var i = 0; i < lids.Length; i++)
            {
                if (lids[i] == null) continue;
                // 表情が動かす瞼は、すぐ上で絶対の値を書いたところ。何度重ねても同じ形になる。
                // 閉じ切る所は素の位置から決める。表情で下がった分に重ねると、上瞼が下瞼を通り越す
                var open = lidFaced[i] ? lids[i].localPosition : lidRest[i];
                lids[i].localPosition = Vector3.Lerp(open, lidRest[i] + lidShut[i], blinkWeight);
            }
            ShowLids(new Vector2(Lowered(0), Lowered(1)));
        }

        /// <summary>上瞼（0 が左、1 が右）の下がり方。瞬きだけでなく、表情が下げた分も入る。素の位置より上なら 0</summary>
        float Lowered(int i)
        {
            if (i >= lids.Length || lids[i] == null) return 0f;
            var way = lidShut[i];
            return way.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector3.Dot(lids[i].localPosition - lidRest[i], way) / way.sqrMagnitude);
        }

        /// <summary>
        /// 瞼の下がり方を頭のマテリアルへ渡す。変わったときだけ書く。
        /// 開いた目ではブロックを外して、SRP Batcher の外に出たままにしない（ほかの演出が色を書いていれば残す）
        /// </summary>
        void ShowLids(Vector2 shut)
        {
            if (shut.x < 1e-3f) shut.x = 0f;
            if (shut.y < 1e-3f) shut.y = 0f;
            if (shut == lidShown) return;
            lidShown = shut;
            PaintFace();
        }

        /// <summary>口の開きを頭のマテリアルへ渡す。変わったときだけ書く</summary>
        void ShowLips(float part)
        {
            if (part < 1e-3f) part = 0f;
            if (!lipped || part == lipShown) return;
            lipShown = part;
            PaintFace();
        }

        /// <summary>
        /// 泣き具合を頭のマテリアルへ渡す。x は目の潤みと瞼のまわりの赤み、y と z は左と右の目から流れた涙。どれも 0〜1。
        /// 涙の通り道（<c>HalfAware/Person</c> の _CryAt）を持つ顔だけに出る。変わったときだけ書く。
        /// broad は涙の太さ（1 で素の太さ）。離れて見る顔では、素の太さの涙は画素より細くなって消える
        /// </summary>
        public void Cry(Vector3 tears, float broad = 1f)
        {
            broad = Mathf.Max(1f, Mathf.Round(broad * 20f) / 20f);
            if (tears == cryShown && broad == cryBroad || lidSkins.Length == 0) return;
            cryShown = tears;
            cryBroad = broad;
            PaintFace();
        }

        /// <summary>いま出している涙と、その太さ。<see cref="Cry"/></summary>
        Vector3 cryShown;
        float cryBroad = 1f;
        /// <summary>頭のマテリアルの _CryAt。泣かない顔では長さ（w）が 0</summary>
        Vector4 cryAt;
        /// <summary>涙の筋が、下瞼の真ん中から顔の真ん中の側へ寄っている幅。流れる長さに対する比（Person.shader の PersonCry と同じ値）</summary>
        const float CryInward = 0.036f;

        /// <summary>
        /// 太くした涙を渡す。涙の太さは流れる長さ（_CryAt.w）に比べた値なので、長さを延ばし、流れた割合を同じだけ縮める。
        /// 瞼のまわりの赤みも一緒に広がるので、その分だけ薄くする
        /// </summary>
        void PaintTears(MaterialPropertyBlock block)
        {
            if (cryAt.w <= 0f) return;
            var at = cryAt;
            at.w *= cryBroad;
            at.y += cryAt.w * (cryBroad - 1f) * CryInward;
            block.SetVector(CryAtId, at);
            block.SetVector(CryId, new Vector3(cryShown.x / Mathf.Sqrt(cryBroad), cryShown.y / cryBroad, cryShown.z / cryBroad));
        }

        void PaintFace()
        {
            if (lidPaint == null) lidPaint = new MaterialPropertyBlock();
            for (var i = 0; i < lidSkins.Length; i++)
            {
                if (lidSkins[i] == null) continue;
                lidSkins[i].GetPropertyBlock(lidPaint, lidSlots[i]);
                // マテリアルごとのブロックはレンダラー全体のブロックを隠すので、中身を引き継ぐ
                if (lidPaint.isEmpty) lidSkins[i].GetPropertyBlock(lidPaint);
                lidPaint.SetVector(LidShutId, lidShown);
                if (lipped) lidPaint.SetFloat(LipPartId, lipShown);
                PaintTears(lidPaint);
                var alone = lidShown == Vector2.zero && lipShown <= 0f && cryShown == Vector3.zero && !lidPaint.HasColor(BaseColorId);
                lidSkins[i].SetPropertyBlock(alone ? null : lidPaint, lidSlots[i]);
            }
        }

        /// <summary>瞼と唇の色を替えるマテリアルを探す</summary>
        void FindLidSkins()
        {
            var skins = new System.Collections.Generic.List<Renderer>();
            var slots = new System.Collections.Generic.List<int>();
            lipped = false;
            cryAt = Vector4.zero;
            foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var ms = r.sharedMaterials;
                for (var i = 0; i < ms.Length; i++)
                {
                    if (ms[i] == null || !ms[i].HasProperty(LidColorId) || ms[i].GetColor(LidColorId).a <= 0f) continue;
                    skins.Add(r);
                    slots.Add(i);
                    lipped |= ms[i].HasProperty(LipColorId) && ms[i].GetColor(LipColorId).a > 0f;
                    if (cryAt.w <= 0f && ms[i].HasProperty(CryAtId)) cryAt = ms[i].GetVector(CryAtId);
                }
            }
            lidSkins = skins.ToArray();
            lidSlots = slots.ToArray();
            lidShown = Vector2.zero;
            lipShown = 0f;
            cryShown = Vector3.zero;
            cryBroad = 1f;
        }

        // ---- 立っている時の揺れ -----------------------------------------------------

        /// <summary>
        /// 揺らすボーンを取り、揺れを頭から数え直す。周期・位相・重心を移す時と幅は、名前とこまの頭のずらしから決めた乱数の列で決まるので、
        /// 同じ人は入り直しても同じ揺れになる
        /// </summary>
        void FindLife()
        {
            // 立って始まるので、初めから揺れている
            alive = 1f;
            lifeClock = 0;
            swaying = false;
            // 瞬きと同じ種のままだと、瞬きの間隔と揺れの周期が連れ立って決まる
            lifeState = BlinkSeed(name, lag) ^ 0x5bd1e995u;
            breathSpan = Mathf.Lerp(BreathLeast, BreathMost, Roll(ref lifeState));
            breathStart = Roll(ref lifeState);
            for (var i = 0; i < WaveSpans.Length; i++)
            {
                waveSpan[i] = Mathf.Lerp(WaveSpans[i].x, WaveSpans[i].y, Roll(ref lifeState));
                waveStart[i] = Roll(ref lifeState);
            }
            weightSide = Roll(ref lifeState) < 0.5f ? -1f : 1f;
            weightFrom = weightTo = weightSide * ShiftFirstShare * Mathf.Lerp(ShiftSideLeast, ShiftSideMost, Roll(ref lifeState));
            weightStart = 0;
            weightNext = Mathf.RoundToInt(Mathf.Lerp(ShiftFirstLeast, ShiftFirstMost, Roll(ref lifeState)) * Fps);

            lifeHips = lifeChest = lifeHead = null;
            lifeLegs = new Transform[0];
            if (animator == null || !animator.isHuman) return;
            lifeHead = animator.GetBoneTransform(HumanBodyBones.Head);
            if (lifeHead == null) return;
            lifeHips = animator.GetBoneTransform(HumanBodyBones.Hips);
            lifeChest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (lifeChest == null) lifeChest = animator.GetBoneTransform(HumanBodyBones.Spine);
            var legs = new[]
            {
                animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg),
                animator.GetBoneTransform(HumanBodyBones.LeftFoot),
                animator.GetBoneTransform(HumanBodyBones.RightUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg),
                animator.GetBoneTransform(HumanBodyBones.RightFoot),
            };
            foreach (var leg in legs)
                if (leg == null) return;
            lifeLegs = legs;
        }

        /// <summary>揺れの時計を n こま進め、効きを立っているかに合わせる。重心を移す時が来たら、次の置き場を決める</summary>
        void TickLife(float span, int n)
        {
            lifeClock += n;
            alive = Mathf.MoveTowards(alive, Upright ? 1f : 0f, span / LifeInSeconds);
            if (lifeClock < weightNext) return;
            var width = Mathf.Lerp(ShiftSideLeast, ShiftSideMost, Roll(ref lifeState));
            if (Roll(ref lifeState) < ShiftHomeShare) width *= ShiftHomeWidth;
            else weightSide = -weightSide;
            weightFrom = weightTo;
            weightTo = weightSide * width;
            weightStart = lifeClock;
            weightNext = lifeClock + Mathf.RoundToInt(Mathf.Lerp(ShiftGapLeast, ShiftGapMost, Roll(ref lifeState)) * Fps);
        }

        /// <summary><see cref="WaveSpans"/> の i 番の正弦の、今の値</summary>
        float Wave(int i)
        {
            return Mathf.Sin(2f * Mathf.PI * Mathf.Repeat(lifeClock * Tick / waveSpan[i] + waveStart[i], 1f));
        }

        /// <summary>
        /// 立っている時の揺れを、置いたばかりの姿勢へ重ねる。座った人は息と頭の小さな動きだけ。
        /// 値はどれも <see cref="lifeClock"/> から決まる。動きがボーンを毎回書き直した後に掛けるので、足し込みにはならない。
        /// ボーンは世界の向きで回す（裏返した模型でも、絵の上で同じ向きに回る）
        /// </summary>
        void Liven()
        {
            var w = alive * life * MovedShare;
            if (w <= 0f || lifeHips == null || body == null) return;
            // 歩き出した後は、立っていた時に揺らしていた分が効きと一緒に消えていく。一こまで外すと腰が横へ跳ぶ
            if (Upright) swaying = CanSway();
            // 形を掛けた人と、もう一つの構えへ移る人は、その効きの分だけ体の揺れを引く。移り始めの一こまで外すと腰が跳ぶ
            if (swaying && act == null) Swaying(w * (pose >= 0 ? 1f - poseWeight : 1f) * (shifted.Length > 0 ? 1f - shift : 1f));
            Breathing(w);
        }

        /// <summary>息で胸を起こし、頭を小さく振る。w は効き</summary>
        void Breathing(float w)
        {
            Vector3 right = body.right, up = body.up;
            // 曲げは正が前なので、吸うと胸が後ろへ起きる
            var breath = -BreathChest * (Breath(Mathf.Repeat(lifeClock * Tick / breathSpan + breathStart, 1f)) - 0.5f) * w;
            Tilt(lifeChest, breath, right);
            // 模型の鎖骨は首の子なので、首で戻すと肩まで戻って息が消える。頭だけで戻す
            Tilt(lifeHead, -breath * BreathHead, right);
            var yaw = HeadDriftYaw * (Wave(0) + Wave(1) * 0.5f) / 1.5f;
            var pitch = HeadDriftPitch * Wave(2);
            lifeHead.rotation = Quaternion.AngleAxis(yaw * w, up) * Quaternion.AngleAxis(pitch * w, right) * lifeHead.rotation;
        }

        /// <summary>
        /// 体を揺らしてよい姿勢か。両足を床に着けて立っている人だけ。
        /// しゃがんだ人・段に片足を掛けた人・手すりにもたれた形をまだ解いていない人は、腰をずらすと形が崩れる
        /// </summary>
        bool CanSway()
        {
            if (seated || feet.Length > 0 || lifeLegs.Length == 0 || (letsGo && letGo < 1f)) return false;
            float left = lifeLegs[2].position.y, right = lifeLegs[5].position.y;
            if (Mathf.Abs(left - right) >= SwayLevel * Mathf.Abs(body.lossyScale.y)) return false;
            var leg = Vector3.Distance(lifeLegs[0].position, lifeLegs[1].position) + Vector3.Distance(lifeLegs[1].position, lifeLegs[2].position);
            return lifeHips.position.y - Mathf.Min(left, right) >= leg * SwayTall;
        }

        /// <summary>
        /// 体の揺れと重心の移り。腰をずらして骨盤を傾け、上体を立て直してから、脚を曲げ直して足首を元の所へ戻す。
        /// 歩き出した後の消えていく間は、足を動きに任せる
        /// </summary>
        void Swaying(float w)
        {
            if (w <= 0f) return;
            var scale = Mathf.Abs(body.lossyScale.y);
            Vector3 right = body.right, forward = body.forward, up = body.up;
            Vector3 ankleL = lifeLegs[2].position, ankleR = lifeLegs[5].position;
            Quaternion turnL = lifeLegs[2].rotation, turnR = lifeLegs[5].rotation;

            var lean = Mathf.Lerp(weightFrom, weightTo, Mathf.SmoothStep(0f, 1f, (lifeClock - weightStart) * Tick / ShiftSeconds));
            var side = SwaySide * (Wave(3) + Wave(4) * 0.6f) / 1.6f + lean;
            var fore = SwayFore * (Wave(5) + Wave(6) * 0.6f) / 1.6f;
            lifeHips.position += (right * side + forward * fore) * (w * scale);
            // 右へ移ると右の腰が上がる。肩の線は逆へ傾け、頭は水平へ戻す
            var roll = ShiftRoll * lean / ShiftSideMost * w;
            Tilt(lifeHips, roll, forward);
            // 模型の腿は Spine の子で、鎖骨は Neck の子。Spine で戻すと骨盤の傾きが、Neck で戻すと肩の傾きが消えるので、胸と頭で戻す
            Tilt(lifeChest, -roll * (1f + ShiftShoulder), forward);
            Tilt(lifeHead, roll * ShiftShoulder, forward);

            if (!Upright) return;
            // 伸びた脚では、腰が横へ行った分と上がった分だけ足首へ届かなくなる。届く所まで腰を下げる
            var over = Mathf.Max(Beyond(0, ankleL, up), Beyond(3, ankleR, up));
            if (over > 0f) lifeHips.position -= up * over;
            // 伸び切った脚は、膝が前へ出る向きに曲げる
            Plant(lifeLegs[0], lifeLegs[1], lifeLegs[2], ankleL, turnL, -right);
            Plant(lifeLegs[3], lifeLegs[4], lifeLegs[5], ankleR, turnR, -right);
        }

        /// <summary>脚（<see cref="lifeLegs"/> の at から三本）を伸ばし切っても ankle へ届くには、腿の付け根をどれだけ下げればよいか。m。届くなら負</summary>
        float Beyond(int at, Vector3 ankle, Vector3 up)
        {
            Vector3 a = lifeLegs[at].position, b = lifeLegs[at + 1].position, c = lifeLegs[at + 2].position;
            var most = Vector3.Distance(a, b) + Vector3.Distance(b, c) - LegSlack;
            var gap = a - ankle;
            var high = Vector3.Dot(gap, up);
            return high - Mathf.Sqrt(Mathf.Max(0f, most * most - (gap.sqrMagnitude - high * high)));
        }

        /// <summary>ボーンを世界の軸で回す</summary>
        static void Tilt(Transform bone, float degrees, Vector3 axis)
        {
            if (bone != null) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        /// <summary>
        /// 腿と脛を回して、足首を世界の ankle へ、足の向きを turn へ置く。膝は今曲がっている向きのまま角だけを変える。
        /// 脚がまっすぐで曲がる向きが決まらない時は hinge を軸にする。膝を体の前へ出すなら体の左（-body.right）を渡す。
        /// 届かない所を渡すと、その方へ伸ばし切る手前で止まる
        /// </summary>
        public static void Plant(Transform upper, Transform lower, Transform foot, Vector3 ankle, Quaternion turn, Vector3 hinge)
        {
            Vector3 a = upper.position, b = lower.position, c = foot.position;
            float la = Vector3.Distance(a, b), lb = Vector3.Distance(b, c);
            if (la < LegSlack || lb < LegSlack) return;
            var want = Mathf.Clamp(Vector3.Distance(ankle, a), Mathf.Abs(la - lb) + LegSlack, la + lb - LegSlack);
            // 膝の内側の角。伸び切って 180 度
            var now = Vector3.Angle(a - b, c - b);
            var need = Mathf.Acos(Mathf.Clamp((la * la + lb * lb - want * want) / (2f * la * lb), -1f, 1f)) * Mathf.Rad2Deg;
            var axis = Vector3.Cross(a - b, c - b);
            // 0.5 度ほどまでの曲がりは、まっすぐとみなす
            if (axis.magnitude < 0.01f * la * lb) axis = hinge;
            lower.rotation = Quaternion.AngleAxis(need - now, axis) * lower.rotation;
            upper.rotation = Quaternion.FromToRotation(foot.position - a, ankle - a) * upper.rotation;
            foot.rotation = turn;
        }

        // ---- 話す・うなずく ---------------------------------------------------------

        /// <summary>話す・うなずくを頭から数え直し、腕と顎のボーンを取る。間と大きさは名前とこまの頭のずらしから決めた乱数の列で決まる</summary>
        void FindTalk()
        {
            DropTalk();
            // 瞬きや揺れと同じ種のままだと、間が連れ立って決まる
            talkState = BlinkSeed(name, lag) ^ 0x9e3779b9u;
            talkPhase = 2f * Mathf.PI * Roll(ref talkState);
            talkArms = new Transform[0];
            talkSpine = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Spine) : null;
            talkSkull = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (animator != null && animator.isHuman)
                talkArms = new[]
                {
                    animator.GetBoneTransform(HumanBodyBones.RightUpperArm), animator.GetBoneTransform(HumanBodyBones.RightLowerArm),
                    animator.GetBoneTransform(HumanBodyBones.RightHand),
                    animator.GetBoneTransform(HumanBodyBones.LeftUpperArm), animator.GetBoneTransform(HumanBodyBones.LeftLowerArm),
                    animator.GetBoneTransform(HumanBodyBones.LeftHand),
                };
            FindJaw();
        }

        /// <summary>
        /// 組み立てで顎を繋いでいない人の顎のボーンを、頭の下から名前で探す。今のローカルの向きを、閉じた口の素の向きとして覚える。
        /// 探すのは一度だけ。話している途中で伏せられた人の、開いた口を素の向きとして覚えない
        /// </summary>
        void FindJaw()
        {
            if (jawSought || jaw != null) return;
            jawSought = true;
            var root = head;
            if (root == null && animator != null && animator.isHuman) root = animator.GetBoneTransform(HumanBodyBones.Head);
            if (root == null) root = body;
            if (root == null) return;
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith(" MJaw", System.StringComparison.Ordinal)) continue;
                foundJaw = t;
                foundJawRest = t.localRotation;
                return;
            }
        }

        /// <summary>話す・うなずくをやめて、名前で探した顎を素の向きへ戻す。伏せた人の口が開いたまま残らない</summary>
        void DropTalk()
        {
            talkClock = talkStart = talkEnd = 0;
            talkAsked = -1f;
            pauseStart = beatStart = nodStart = handStart = NoBeat;
            talkOpen = talkRoll = talkBow = 0f;
            if (foundJawMoved && foundJaw != null) foundJaw.localRotation = foundJawRest;
            foundJawMoved = false;
        }

        /// <summary>least〜most 秒から乱数で選んだこま数</summary>
        int TalkGap(float least, float most)
        {
            return Mathf.RoundToInt(Mathf.Lerp(least, most, Roll(ref talkState)) * Fps);
        }

        /// <summary>頼まれた話をこのこまから始め、息継ぎ・頭の拍・手の身振りの予定を立てる。打ちかけの拍と身振りは終わりまで続ける</summary>
        void StartTalk()
        {
            talkStart = talkClock;
            talkEnd = talkClock + (talkAsked > 0f ? Mathf.Max(1, Mathf.RoundToInt(talkAsked * Fps)) : 0);
            handsTalk = talkAsked >= HandLeastSeconds;
            talkAsked = -1f;
            if (talkEnd == talkStart)
            {
                // 黙った。手は保たずに戻し始める
                handHold = Mathf.Clamp(talkClock - handStart - HandUp, 0, handHold);
                return;
            }
            pauseStart = NoBeat;
            pauseNext = talkClock + TalkGap(TalkPauseLeast, TalkPauseMost);
            beatNext = Mathf.Max(talkClock + TalkGap(TalkBeatLeast, TalkBeatMost), beatStart + NodDown + NodBack);
            if (Roll(ref talkState) >= (Sits ? SeatShare : HandShare) && !Holds) handsTalk = false;
            handNext = Mathf.Max(talkClock + TalkGap(HandFirstLeast, HandFirstMost), handStart + HandUp + handHold + HandBack);
        }

        /// <summary>話す・うなずくの時計を n こま進め、このこまの口の開きと頭の動きを決める</summary>
        void TickTalk(int n)
        {
            talkClock += n;
            if (talkAsked >= 0f) StartTalk();
            talkOpen = 0f;
            if (talkClock < talkEnd)
            {
                if (talkClock >= pauseNext)
                {
                    pauseStart = talkClock;
                    pauseNext = talkClock + TalkGap(TalkPauseLeast, TalkPauseMost);
                }
                if (talkClock >= beatNext)
                {
                    beatStart = talkClock;
                    beatNext = talkClock + TalkGap(TalkBeatLeast, TalkBeatMost);
                    beatRoll = Roll(ref talkState) >= TalkRollShare ? 0f : Roll(ref talkState) < 0.5f ? -TalkRoll : TalkRoll;
                }
                if (handsTalk && talkClock >= handNext)
                {
                    // 歩いている間と一度きりの動きの間は打たない
                    if (Upright)
                    {
                        handStart = talkClock;
                        var least = Sits ? SeatHoldLeast : HandHoldLeast;
                        handHold = least + Mathf.FloorToInt(Roll(ref talkState) * ((Sits ? SeatHoldMost : HandHoldMost) - least + 1));
                        handArm = -2;
                    }
                    handNext = talkClock + TalkGap(HandGapLeast, HandGapMost);
                }
                // 話し始めと終わりの1こまは半分だけ開ける
                var edge = talkClock == talkStart || talkClock == talkEnd - 1 ? 0.5f : 1f;
                if (talkClock - pauseStart >= TalkPauseTicks) talkOpen = TalkJaw * TalkMouth(talkClock - talkStart, talkPhase) * edge;
            }
            if (act != null) handStart = NoBeat;
            var beat = Beat(talkClock - beatStart, NodDown, NodBack);
            talkRoll = beatRoll * beat;
            nodNow = Mathf.MoveTowards(nodNow, NodBow * Nodding(talkClock - nodStart, nodTimes), NodEase * n);
            talkBow = TalkNod * beat + nodNow;
        }

        /// <summary>
        /// 話す人の手の身振りを、置いたばかりの姿勢へ重ねる。前腕と上腕を前へ上げ、少し保って戻す。
        /// ボーンは世界の向きで回す（裏返した模型でも、絵の上で同じ向きに回る）。下を向いたボーンは、体の右を軸に負へ回すと前へ上がる。
        /// 打っている途中で歩き出したら、揺れと同じ秒で消える
        /// </summary>
        void Talk()
        {
            var t = talkClock - handStart;
            if (t < 0 || t >= HandUp + handHold + HandBack || act != null || body == null) return;
            // 始まりのこまは手がまだ上がっていないので、素の姿勢で腕を選べる
            if (handArm == -2) handArm = Holds ? HeldArms : FreeArm();
            if (handArm < 0) return;
            var w = Beat(t <= HandUp ? t : Mathf.Max(HandUp, t - handHold), HandUp, HandBack);
            var tap = Beat(t - HandUp, 1, 1);
            if (Sits) { SeatTalk(w, tap); return; }
            var right = body.right;
            Tilt(talkArms[handArm * 3], -TalkUpperArm * w * alive, right);
            Tilt(talkArms[handArm * 3 + 1], -(TalkForearm * w - TalkTap * tap) * alive, right);
        }

        /// <summary>身振りを打てる腕。右を先に見る。0 が右、1 が左、どちらもだめなら -1</summary>
        int FreeArm()
        {
            for (var i = 0; i < 2 && i * 3 + 2 < talkArms.Length; i++)
            {
                Transform upper = talkArms[i * 3], lower = talkArms[i * 3 + 1], hand = talkArms[i * 3 + 2];
                if (Sits ? Rests(upper, lower, hand) : Idles(upper, lower, hand)) return i;
            }
            return -1;
        }

        /// <summary>
        /// 腕が下がっていて、何も持たず、演出が形を掛けていないか。組んだ腕・手すりに置いた手は、上腕か前腕が真下から離れているので外れる。
        /// ポケットに入れた手と前で重ねた手は、真下からの角だけでは下ろした腕と見分けにくいので、肘の曲がりでも見る
        /// </summary>
        bool Idles(Transform upper, Transform lower, Transform hand)
        {
            if (upper == null || lower == null || hand == null) return false;
            Vector3 down = -body.up, arm = lower.position - upper.position, fore = hand.position - lower.position;
            if (Vector3.Angle(arm, down) > HandUpperHang || Vector3.Angle(fore, down) > HandForeHang || Vector3.Angle(arm, fore) > HandElbow) return false;
            if (Among(carriers, hand) || Among(ladenArms, upper)) return false;
            if (pose >= 0 && poseWeight > 0f && Among(posed, upper)) return false;
            return shift <= 0f || !Among(shifted, upper);
        }

        /// <summary>bones の中に、root かその下のボーンがあるか</summary>
        static bool Among(Transform[] bones, Transform root)
        {
            foreach (var bone in bones)
                if (bone != null && bone.IsChildOf(root)) return true;
            return false;
        }

        // ---- 瞬き -----------------------------------------------------------------

        /// <summary>瞼のボーンを名前で探し、素の位置と閉じるずらしを読んで、瞬きを頭から数え直す。上瞼が左右とも無ければ瞬かない</summary>
        void FindLids()
        {
            blinkClock = 0;
            blinkHush = 0;
            blinkState = BlinkSeed(name, lag);
            blinkTwice = false;
            blinkNext = Mathf.RoundToInt(Mathf.Lerp(BlinkFirstLeast, BlinkFirstMost, Roll(ref blinkState)) * Fps);

            var root = head;
            if (root == null && animator != null && animator.isHuman) root = animator.GetBoneTransform(HumanBodyBones.Head);
            if (root == null) root = body;
            if (root == null) return;
            var found = new Transform[LidNames.Length];
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                var called = t.name;
                for (var i = 0; i < found.Length; i++)
                    if (found[i] == null && called.EndsWith(LidNames[i], System.StringComparison.Ordinal)) found[i] = t;
            }
            if (found[0] == null && found[1] == null) return;

            lids = found;
            FindLidSkins();
            lidRest = new Vector3[found.Length];
            lidShut = new Vector3[found.Length];
            lidFaced = new bool[found.Length];
            for (var i = 0; i < found.Length; i++)
            {
                if (found[i] == null) continue;
                // 表情が動かす瞼は、今の位置に表情が掛かっているかもしれないので、組み立てで読んだ素の位置を使う
                var k = faceRest.Length == faced.Length ? System.Array.IndexOf(faced, found[i]) : -1;
                lidFaced[i] = k >= 0;
                lidRest[i] = k >= 0 ? faceRest[k] : found[i].localPosition;
            }
            for (var i = 0; i < 2; i++)
            {
                var top = found[i];
                var bottom = found[i + 2];
                if (top == null) continue;
                if (bottom != null && bottom.parent == top.parent)
                {
                    var across = lidRest[i + 2] - lidRest[i];
                    lidShut[i] = across * LidTopShare;
                    lidShut[i + 2] = -across * LidBottomShare;
                }
                else
                {
                    // 瞼の親は頭で、頭のローカルの軸は上下を向いていない。頭の付け根へ向かう向きから顔の前後を除いて下とする
                    lidShut[i] = Vector3.ProjectOnPlane(-lidRest[i], headAim).normalized * LidFallback;
                }
            }
        }

        /// <summary>瞬きの途中なら瞼を開いた位置へ戻し、瞼を手放す。伏せた人の瞼が閉じたまま残らない</summary>
        void DropLids()
        {
            var shut = blinkWeight > 0f;
            blinkWeight = 0f;
            blinkStart = NoBlink;
            blinkAsked = false;
            turnTicks = 0;
            turning = false;
            if (shut) Features();
            ShowLids(Vector2.zero);
            ShowLips(0f);
            lids = new Transform[0];
        }

        /// <summary>
        /// 瞬きの時計を n こま進め、このこまの効きを決める。予定の時が来ても表情の控えの間なら、明けるまで待つ。
        /// こまが何こまか飛んでも、閉じた所は必ず一度見せる（始まりは飛んだ先のこまにする）
        /// </summary>
        void TickBlink(int n)
        {
            blinkClock += n;
            if (lids.Length == 0) return;
            if (blinkAsked)
            {
                blinkAsked = false;
                StartBlink(false);
                blinkShut = blinkAskedShut;
            }
            else if (blinkClock >= blinkNext)
            {
                // 止められている間に過ぎた予定は次へ送る。戻した途端に全員が揃って瞬かない
                if (!blinks) PlanBlink();
                else if (blinkClock >= blinkHush) StartBlink(blinkTwice);
            }
            blinkWeight = Mathf.Max(LidsDown, BlinkWeight(blinkClock - blinkStart, blinkShut));
        }

        /// <summary>このこまで瞬きを始め、次の予定を立てる。twice なら次はすぐ続けて瞬く</summary>
        void StartBlink(bool twice)
        {
            blinkStart = blinkClock;
            blinkShut = 1;
            if (twice)
            {
                blinkTwice = false;
                blinkNext = blinkClock + BlinkTwiceTicks;
            }
            else PlanBlink();
        }

        void PlanBlink()
        {
            blinkNext = blinkClock + Mathf.RoundToInt(BlinkGap(ref blinkState, out blinkTwice) * Fps);
        }

        /// <summary>
        /// 首と頭が一こまに degrees 度回った。大きく回り始めたこまで一回瞬く（人は視線を大きく動かす時に瞬く）。
        /// 何こまも続けて回る間は、初めの一回だけ
        /// </summary>
        void Glance(float degrees)
        {
            var wide = degrees > BlinkTurn;
            var starts = wide && !turning;
            turning = wide;
            if (!starts || lids.Length == 0 || !blinks || blinkClock < blinkHush || blinkWeight > 0f) return;
            StartBlink(false);
            blinkWeight = BlinkWeight(0);
        }

        /// <summary>世界の向きを、体から見た横と縦の度へ（x は右が正、y は下が正）</summary>
        Vector2 AnglesOf(Vector3 world)
        {
            var local = Quaternion.Inverse(body.rotation) * world;
            return new Vector2(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg,
                Mathf.Atan2(-local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg);
        }

        /// <summary>体から見た横と縦の度を、世界の向きへ</summary>
        Vector3 DirectionOf(Vector2 angles)
        {
            return body.rotation * (Quaternion.Euler(angles.y, angles.x, 0f) * Vector3.forward);
        }

        /// <summary>
        /// 持ち物を骨に付ける。組み立てから、形を置いたところで呼ぶ。今の置き場を骨から見た置き場として覚える。
        ///
        /// **骨の子にはしない。** DiveDirector は人の最初のレンダラーの広がりで頭と胸を狙うが、
        /// 模型によっては骨組みがレンダラーより先に並ぶ（W_Formal）。骨の子にした袋が最初に見つかり、
        /// 袋の広がりで頭を狙って、壁越しでなくても選べなくなった。持ち物は人の根の子に置き、
        /// 模型より後ろに並べる
        /// </summary>
        public void Carry(Transform item, Transform bone)
        {
            if (item == null || bone == null) return;
            var n = carried.Length;
            System.Array.Resize(ref carried, n + 1);
            System.Array.Resize(ref carriers, n + 1);
            System.Array.Resize(ref carryAt, n + 1);
            System.Array.Resize(ref carryTurn, n + 1);
            carried[n] = item;
            carriers[n] = bone;
            carryAt[n] = bone.InverseTransformPoint(item.position);
            carryTurn[n] = Quaternion.Inverse(bone.rotation) * item.rotation;
        }

        /// <summary>
        /// 手に提げた物の腕を覚える。今の形を、提げて立った形にする。歩くあいだ、物が見えていればこの形へ寄せる
        /// </summary>
        public void Hang(Renderer item, Transform upper, Transform lower, Transform hand)
        {
            if (item == null || body == null || upper == null || lower == null || hand == null) return;
            var n = ladenBy.Length;
            System.Array.Resize(ref ladenBy, n + 1);
            System.Array.Resize(ref ladenArms, n * 3 + 3);
            System.Array.Resize(ref ladenRest, n * 3 + 3);
            ladenBy[n] = item;
            var arm = new[] { upper, lower, hand };
            for (var i = 0; i < 3; i++)
            {
                ladenArms[n * 3 + i] = arm[i];
                ladenRest[n * 3 + i] = Quaternion.Inverse(body.rotation) * arm[i].rotation;
            }
        }

        /// <summary>
        /// エディタで一こまを置く。確かめ用。再生していなくても、組み立てのあとの絵や
        /// 測りに使う。clip を time 秒で置き、上書きまで済ませる
        /// </summary>
        public void Sample(AnimationClip clip, float time)
        {
            if (clip == null || body == null) return;
            clip.SampleAnimation(body.gameObject, time);
            // 見る先を渡してあれば、首と頭は向け切った形で置く
            look = Vector2.zero;
            gazeBudget = 360f;
            // 据えた形も、解き始めていれば解き切った形で置く（確認の道具が歩き終えた所に置いて撮る）。立ち方は、立ちの動きなら据え、歩きなら解く
            letGo = stance ? (clip == idle ? 0f : 1f) : LetGo() ? 1f : 0f;
            // 瞬きの途中でも、目を開いた形で置く
            blinkWeight = 0f;
            Settle();
        }
    }
}
