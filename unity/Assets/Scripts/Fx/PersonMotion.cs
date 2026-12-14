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
    /// 首と頭の上下と左右を、こまの頭ごとに <see cref="GazePerTick"/> ずつ主の目の方へ寄せる。
    /// 首が折れて見えないよう、向ける角に上限（<see cref="GazeSide"/>・<see cref="GazeDown"/>・<see cref="GazeUp"/>）を置き、
    /// 主が真後ろや真上に近い所にいるときは見るのをやめて、姿勢の頭の向きへ戻す（<see cref="GazeAt"/>）
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class PersonMotion : MonoBehaviour
    {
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
        public const float GazePerTick = 20f;
        /// <summary>首と頭のうち首が受け持つ割合。残りは頭</summary>
        public const float NeckShare = 0.4f;
        /// <summary>頭の骨から目の高さまで。m（模型の縮尺を掛けて使う）</summary>
        const float EyeAbove = 0.09f;
        /// <summary>
        /// 据えた形を解くのにかける秒（letsGo）。記憶 0 の母が手すりから身を起こす。
        /// 一こまで解くと、身を乗り出した形から立った形へ跳ねて見える
        /// </summary>
        public const float LetGoSeconds = 0.5f;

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
        [Tooltip("足首を脛の先へ付け直す骨。足が脛の子でない模型（Quaternius）のためで、Rocketbox の人には入れない")]
        [SerializeField] Transform[] feet = new Transform[0];
        [SerializeField] Transform[] ankles = new Transform[0];

        [Header("目線")]
        [Tooltip("相手をしている人。主の目の方へ首と頭を向ける")]
        [SerializeField] bool attends;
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
        Vector3 last;
        Vector3 moved;
        float travelled;
        Vector3 heldAt;
        float heldYaw;
        int ticks;
        /// <summary>見る先（主の目）。記憶を起こすときに DiveDirector が渡す。シーンには残さない</summary>
        Transform gaze;
        /// <summary>今の首と頭の向けぶん。度。x は横（右が正）、y は縦（下が正）。姿勢の頭の向きからの差</summary>
        Vector2 look;
        /// <summary>次の上書きで首と頭を回してよい度</summary>
        float gazeBudget;
        /// <summary>据えた形をどれだけ解いたか。0 で据えたまま、1 で動きのまま（letsGo）</summary>
        float letGo;
        /// <summary>据えた骨の、動きが置いた向き。解くあいだの混ぜに使う</summary>
        Quaternion[] moving = new Quaternion[0];
        /// <summary>演出が掛けている形の番号（-1 で掛けない）と効き</summary>
        int pose = -1;
        float poseWeight;
        /// <summary>表情ごとの効き（<see cref="Mood"/>）</summary>
        float[] moods = new float[0];
        /// <summary>頭の傾け（度。顔の向きを軸に、正で本人の右の耳が下がる）と伏せ（度。正で下を向く）</summary>
        float leanRoll;
        float leanBow;
        /// <summary>顎の開き。度</summary>
        float jawOpen;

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
            shift = Mathf.Clamp01(weight);
        }

        float shift;

        /// <summary>いまの模型の根の置き場。もう一つの構えへ移った分だけ寄せる</summary>
        Vector3 SeatNow { get { return shift > 0f && shifted.Length > 0 ? Vector3.Lerp(seat, shiftSeat, shift) : seat; } }
        public float[] Strides { get { return strides; } }
        public float RunStride { get { return runStride; } }
        public Gait Current { get { return gait; } }
        public float Phase { get { return phase; } }
        public float Reach { get { return reach; } }
        public float IdleTime { get { return idleTime; } }
        /// <summary>有効になってから置き直した回数</summary>
        public int Ticks { get { return ticks; } }
        public bool Attends { get { return attends; } }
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
        /// 形（<see cref="Pose"/>）と同じく、効くのは次のこまの頭から
        /// </summary>
        public void Mood(int index, float weight)
        {
            if (index < 0) return;
            if (moods.Length <= index) System.Array.Resize(ref moods, index + 1);
            moods[index] = Mathf.Clamp01(weight);
        }

        /// <summary>頭を傾ける（roll、度。顔の向きを軸に、正で本人の右の耳が下がる）と、伏せる（bow、度。正で下を向く）。主の目へ向けた後に重ねる</summary>
        public void Lean(float roll, float bow)
        {
            leanRoll = roll;
            leanBow = bow;
        }

        /// <summary>顎を degrees 度だけ開ける。0 で閉じる</summary>
        public void Jaw(float degrees)
        {
            jawOpen = degrees;
        }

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
        public static Vector2 GazeAt(Vector2 target, Vector2 rest)
        {
            if (Mathf.Abs(target.x) > GazeSideRelease || target.y < -GazeUpRelease) return rest;
            return new Vector2(Mathf.Clamp(target.x, -GazeSide, GazeSide), Mathf.Clamp(target.y, -GazeUp, GazeDown));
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
            if (body != null && idle != null) Sample(idle, 0f);
        }

        /// <summary>
        /// 骨を模型の素の値へ戻す。エディタで記憶を伏せたときに呼ばれる。
        /// 置いた形のままシーンを保存すると、骨の数だけプレハブの上書きが残ってシーンが何 MB も太る
        /// </summary>
        public void Unpose()
        {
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

        /// <summary>
        /// 頭から流し直す。有効になるたびに呼ばれる。エディタで確かめるときは直に呼ぶ
        /// </summary>
        public void Restart()
        {
            look = Vector2.zero;
            letGo = 0f;
            Open();
            idleTime = idle != null ? lag * idle.length : 0f;
            phase = 0f;
            gait = Gait.Stand;
            reach = 1f;
            clock = lag * Tick;
            travelled = 0f;
            moved = Vector3.zero;
            ticks = 0;
            fresh = true;
            Hold();
            Place();
            Evaluate();
        }

        public void Close()
        {
            if (graph.IsValid()) graph.Destroy();
            inputs = new AnimationClipPlayable[0];
        }

        /// <summary>一フレーム分。dt 秒ぶん時計を進め、こまの頭が来たら骨を置き直す</summary>
        public void Step(float dt)
        {
            if (fresh) return;
            var now = transform.position;
            var step = now - last;
            step.y = 0f;
            last = now;
            moved += step;
            travelled += step.magnitude;

            clock += dt;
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
        }

        /// <summary>根の今の置き場を、模型を据える所として掴む</summary>
        void Hold()
        {
            last = transform.position;
            heldAt = transform.TransformPoint(SeatNow);
            heldYaw = transform.eulerAngles.y;
        }

        /// <summary>こま数ぶん進める。span はそのこま数の秒</summary>
        void Advance(float span, int n)
        {
            var speed = seated ? 0f : travelled / span;
            var natural = Natural;
            gait = walk == null || seated ? Gait.Stand : Choose(speed, natural, gait, run != null);
            switch (gait)
            {
                case Gait.Walk:
                    reach = ReachOf(speed, natural);
                    phase = Mathf.Repeat(phase + travelled / Mathf.Max(0.05f, StrideAt(strides, reach)), 1f);
                    idleTime += span;
                    break;
                case Gait.Run:
                    reach = 1f;
                    phase = Mathf.Repeat(phase + travelled / Mathf.Max(0.05f, runStride), 1f);
                    break;
                default:
                    reach = 1f;
                    idleTime += span;
                    break;
            }

            // 歩いているあいだは進む向きへ体を回す。止まったら据えた向きへ戻す。
            // 根の向きは変えないので、立ち位置の向き（会話の相手を向く向き）はそのまま
            var toward = transform.eulerAngles.y;
            if (gait != Gait.Stand && moved.sqrMagnitude > 1e-6f)
                toward = Mathf.Atan2(moved.x, moved.z) * Mathf.Rad2Deg;
            heldYaw = Mathf.MoveTowardsAngle(heldYaw, toward, TurnPerTick * n);
            heldAt = transform.TransformPoint(SeatNow);
            gazeBudget = GazePerTick * n;
            // 歩き出したら、据えた形をこまごとに少しずつ解く
            if (LetGo()) letGo = Mathf.Min(1f, letGo + span / LetGoSeconds);
            travelled = 0f;
            moved = Vector3.zero;
        }

        /// <summary>模型をこまの頭の置き場に据える。こまのあいだは根が動いてもここに留める</summary>
        void Place()
        {
            if (body == null) return;
            body.position = heldAt;
            body.rotation = Quaternion.Euler(0f, heldYaw, 0f);
        }

        void Open()
        {
            if (graph.IsValid()) graph.Destroy();
            if (animator == null || idle == null) return;
            graph = PlayableGraph.Create(name + ".Motion");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var output = AnimationPlayableOutput.Create(graph, "Motion", animator);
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
            var wIdle = 0f;
            var wWalk = 0f;
            var wRun = 0f;
            switch (gait)
            {
                case Gait.Walk: wWalk = reach; wIdle = 1f - reach; break;
                case Gait.Run: wRun = 1f; break;
                default: wIdle = 1f; break;
            }
            Set(0, idle, wIdle, idle != null ? Mathf.Repeat(idleTime, idle.length) : 0f);
            Set(1, walk, wWalk, walk != null ? phase * walk.length : 0f);
            Set(2, run, wRun, run != null ? phase * run.length : 0f);
            graph.Evaluate(0f);
            Settle();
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
        /// 足首は脚が決まったあとで脛の先へ付け直す
        /// </summary>
        public void Settle()
        {
            for (var i = 0; i < sized.Length && i < sizes.Length; i++)
                if (sized[i] != null) sized[i].localScale = sizes[i];
            if (body != null)
            {
                var right = body.right;
                for (var i = 0; i < bent.Length && i < bends.Length; i++)
                    if (bent[i] != null) bent[i].rotation = Quaternion.AngleAxis(bends[i], right) * bent[i].rotation;
                var frame = body.rotation;
                var keep = LetGo() ? 1f - letGo : 1f;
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
            for (var i = 0; i < feet.Length && i < ankles.Length; i++)
                if (feet[i] != null && ankles[i] != null) feet[i].position = ankles[i].position;
            Shifting();
            Posed();
            // 首と頭は持ち物より先に回す（イヤホンは頭に付いてくる）
            Gaze();
            Face();
            for (var i = 0; i < carried.Length && i < carriers.Length && i < carryAt.Length && i < carryTurn.Length; i++)
            {
                if (carried[i] == null || carriers[i] == null) continue;
                carried[i].SetPositionAndRotation(carriers[i].TransformPoint(carryAt[i]), carriers[i].rotation * carryTurn[i]);
            }
        }

        /// <summary>
        /// 演出が掛けている形（<see cref="Pose"/>）を置く。親の骨から順に、動きが置いた向きから形の向きへ効きの分だけ寄せる。
        /// 子の骨は親を回した後の向きから寄せるので、効き 1 なら形のまま、途中なら動きと形のあいだ
        /// </summary>
        void Posed()
        {
            if (pose < 0 || poseWeight <= 0f || body == null || posed.Length == 0) return;
            var n = posed.Length;
            var frame = body.rotation;
            for (var i = 0; i < n; i++)
            {
                var k = pose * n + i;
                if (posed[i] == null || k >= poses.Length) continue;
                var want = frame * poses[k];
                posed[i].rotation = poseWeight >= 1f ? want : Quaternion.Slerp(posed[i].rotation, want, poseWeight);
            }
        }

        /// <summary>もう一つの構え（<see cref="Shift"/>）を置く。親の骨から順に、いまの向きから構えの向きへ移った分だけ寄せる</summary>
        void Shifting()
        {
            if (shift <= 0f || body == null) return;
            var frame = body.rotation;
            for (var i = 0; i < shifted.Length && i < shifts.Length; i++)
            {
                if (shifted[i] == null) continue;
                var want = frame * shifts[i];
                shifted[i].rotation = shift >= 1f ? want : Quaternion.Slerp(shifted[i].rotation, want, shift);
            }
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
            if (!letsGo) return false;
            var mover = GetComponent<Mover>();
            return mover != null && mover.Started;
        }

        /// <summary>
        /// 首と頭を主の目へ向ける。姿勢のままの顔の向きから、向ける先（<see cref="GazeAt"/>）までの差を
        /// <see cref="gazeBudget"/> だけ詰め、首に <see cref="NeckShare"/>、残りを頭に掛ける
        /// </summary>
        void Gaze()
        {
            var budget = gazeBudget;
            gazeBudget = 0f;
            if (!attends || gaze == null || body == null || head == null) return;
            var eye = head.position + body.up * (EyeAbove * body.lossyScale.y);
            var rest = AnglesOf(head.rotation * headAim);
            var want = GazeAt(AnglesOf(gaze.position - eye), rest) - rest;
            want.x = Mathf.DeltaAngle(0f, want.x);
            look = Vector2.MoveTowards(look, want, budget);
            if (look.sqrMagnitude < 1e-6f) return;
            var aim = DirectionOf(rest + look);
            if (neck != null)
            {
                var turn = Quaternion.FromToRotation(head.rotation * headAim, aim);
                neck.rotation = Quaternion.Slerp(Quaternion.identity, turn, NeckShare) * neck.rotation;
            }
            head.rotation = Quaternion.FromToRotation(head.rotation * headAim, aim) * head.rotation;
        }

        /// <summary>
        /// 演出が掛けた表情を置く。頭の傾けと伏せは主の目へ向けた後の頭に重ねる。
        /// 顔の骨は素の位置にずらしの和を足した所へ、顎は素の向きから開けた向きへ、どちらも絶対の値で書く（何度重ねても同じ形）。
        /// 顔の骨を持たない人（組み立てで繋いでいない人）は何もしない
        /// </summary>
        void Face()
        {
            if (head != null && body != null && (Mathf.Abs(leanRoll) > 1e-3f || Mathf.Abs(leanBow) > 1e-3f))
            {
                var aim = head.rotation * headAim;
                head.rotation = Quaternion.AngleAxis(-leanRoll, aim) * Quaternion.AngleAxis(leanBow, body.right) * head.rotation;
            }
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
            if (jaw != null) jaw.localRotation = jawRest * Quaternion.Euler(0f, 0f, jawOpen);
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
            // 据えた形も、解き始めていれば解き切った形で置く（確かめの道具が歩き終えた所に置いて撮る）
            letGo = LetGo() ? 1f : 0f;
            Settle();
        }
    }
}
