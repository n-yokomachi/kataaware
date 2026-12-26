using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// エンディング（シナリオ設計 13 節）。場面 10 の最後の独白の後の暗転から入り、片割れを助手席に乗せて走る。
    /// 景色は帯（<see cref="EndingBand"/>）に分け、明けてからの秒で暗転を挟まずに切り替える（村の近くの森の朝から、湖沿いの夜まで）。
    /// 1. 黒のまま、イグニッションの音
    /// 2. 黒から明けるのと同時に走行音を鳴らし始める。明けて 5 秒で、目が助手席の片割れの体へ一度向き（顔は映さない）、前へ戻る
    /// 3. 目が戻ると景色が替わり始め、クレジットが縦に流れる
    /// 4. 最後の行が止まってから、走行音と一緒にフェードアウトして、タイトルの画面へ戻る
    ///
    /// 段取りの秒は <see cref="EndingBeats"/>。曲には合わせず、明け始めてからの秒（<see cref="Ride"/>）で数える。
    /// 歩きはさせない。見回しは、マウスとゲームパッドの右スティックで、限り（<see cref="EndingView"/>）の内だけさせる。
    /// 片割れの体へ一度向いて戻る間は見回しを封じ、戻った先は既定の向き（<see cref="EndingView.front"/>）。
    /// 見回しの速さはほかの場面と同じ（<see cref="PlayerController.LookTurn"/>。マウスは度／画素、スティックは度／秒）。PlayerController の見回しは使わない（限りがこの場面だけの形なので、
    /// 向きはここで組んで毎フレーム書く）。
    /// コンソールを開いている間（<see cref="ImplantConsole.IsOpen"/>）は、この場面の音を止めて段取りも止める（戻れば同じ所から続く）。
    ///
    /// 実行順を -15 に置くのは、PlayerController（-10）がそのフレームの目の向きを書く前に向きを渡すため。
    /// 車体の揺れは DriveWorld（-20）が渡す
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public sealed class EndingDirector : MonoBehaviour
    {
        [SerializeField] EndingBeats beats = new EndingBeats();

        [Header("走る")]
        [SerializeField] DriveWorld world;
        [Tooltip("景色の帯。DriveWorld の沿道の帯と同じ並び。入る秒・走り・空と光を持つ。組み立てが書く")]
        [SerializeField] EndingBand[] bands = new EndingBand[0];
        [Tooltip("帯ごとの動かない遠景（月・星・遠くの丘や村）。帯と同じ並び。無い帯は空")]
        [SerializeField] GameObject[] backdrops = new GameObject[0];
        [SerializeField] Light sun;
        [Tooltip("前照灯の照らし（場面 8 の車の Beam）。夜の帯だけ点く（帯の空の beam）")]
        [SerializeField] Renderer beams;

        [Header("目")]
        [SerializeField] PlayerController player;
        [SerializeField] Camera eye;
        [Tooltip("Player の根の置き場。運転席の目より窓の側へ寄せた所")]
        [SerializeField] Vector3 seat;
        [Tooltip("既定の向きと見回しの限り。値は EndingView の既定の一か所（組み立てが書く）")]
        [SerializeField] EndingView view = new EndingView();
        [Tooltip("片割れの体の点（場面の座標）。見回しの左の限りを、この点が画面の縁に近づく所で止める。組み立てが座った体のメッシュから拾う")]
        [SerializeField] Vector3[] twinProbe = new Vector3[0];
        [Tooltip("入力の割り当て（Player の Look を読む）")]
        [SerializeField] InputActionAsset actions;
        [Tooltip("片割れを見る向き。度。顔が画面に入らず、膝と手と胸の下までが入る所")]
        [SerializeField] Vector2 twin = new Vector2(-78f, 30f);
        [Tooltip("片割れを見る間に、目を寄せる量（Player の根から見た m）。少し身を低くして覗き込む。" +
            "下を向ける限り（40 度）のまま、画面の上の縁を片割れの顎より下へ下ろすため。下を向く割合と同じだけ効かせる（EndingView.Bow）")]
        [SerializeField] Vector3 glanceShift = new Vector3(-0.03f, -0.06f, 0.02f);
        [Tooltip("座っている間、首だけで振り向ける角度。度")]
        [SerializeField] float headLimit = 120f;

        [Header("音")]
        [SerializeField] AudioSource ignition;
        [SerializeField] AudioSource road;
        [SerializeField, Range(0f, 1f)] float ignitionVolume = 0.85f;
        [SerializeField, Range(0f, 1f)] float roadVolume = 0.45f;

        [Header("画面")]
        [Tooltip("粗い画面で描く Canvas（クレジットの見出しと名前の行、黒）")]
        [SerializeField] Canvas lensCanvas;
        [Tooltip("画面を覆う黒")]
        [SerializeField] Image cover;
        [SerializeField] CreditRoll credits;
        [Tooltip("クレジットの暗がりが濃くなりきるまで。秒")]
        [SerializeField] float shadeRise = 2.5f;
        [Tooltip("終わって戻る所")]
        [SerializeField] string nextScene = SaveFlow.TitleScene;

        /// <summary>鍵の音の展開を待つ上限。秒。黒のまま待ち続けないように</summary>
        const float IgnitionWait = 1f;

        float clock;
        float ride = -1f;
        bool ignited;
        bool started;
        bool paused;
        bool leaving;
        int band = -1;
        InputAction look;
        /// <summary>見回しの向き（度）。片割れへ向いている間は動かさない</summary>
        Vector2 looking;
        /// <summary>見回しの向きを既定の向きで始めたか（エディタで撮る時は Awake が走らないので、初めて向きを書く時に始める）</summary>
        bool lookReady;
        bool glancing;
        Vector2 glanceFrom;
        /// <summary>コンソールを開いた時に止めた音。閉じたらこれだけを続ける（止めていなかった物を鳴らし始めない）</summary>
        readonly System.Collections.Generic.List<AudioSource> held = new System.Collections.Generic.List<AudioSource>();

        /// <summary>段取りの秒</summary>
        public EndingBeats Beats { get { return beats; } }

        /// <summary>明け始めてからの秒。明ける前は負</summary>
        public float Ride { get { return ride; } }

        /// <summary>いま出している景色の帯の番号</summary>
        public int Band { get { return band; } }

        /// <summary>景色の帯</summary>
        public EndingBand[] Bands { get { return bands; } }

        /// <summary>既定の向きと見回しの限り</summary>
        public EndingView View { get { return view; } }

        /// <summary>片割れの体の点（場面の座標）</summary>
        public Vector3[] TwinProbe { get { return twinProbe; } }

        /// <summary>見回しの向き。書き込むと角度の限りに収まる（エディタで限りの向きを撮るのに使う）</summary>
        public Vector2 Looking
        {
            get { return looking; }
            set { looking = view.Clamp(value); lookReady = true; }
        }

        /// <summary>
        /// 見回しを turn（度）だけ進めた向き。限りの手前で重くなり、片割れの体が画面の縁に近づく所で止まる。
        /// 目の置き場とカメラの画角は、いまの目のカメラから取る
        /// </summary>
        public Vector2 Turned(Vector2 from, Vector2 turn)
        {
            var at = player != null && player.Eye != null ? player.Eye.position : seat;
            var aspect = eye != null ? eye.aspect : 16f / 9f;
            var fov = eye != null ? eye.fieldOfView : 70f;
            return view.Step(from, turn, at, twinProbe, aspect, fov);
        }

        void Awake()
        {
            if (player != null)
            {
                player.CanMove = false;
                player.CanLook = false;
                player.EyeHeight = 0f;
                player.HeadYawLimit = headLimit;
            }
            // Web: 展開を始めておく。展開の前に鳴らすと、途中から鳴らす指定（ignitionFrom）が効かず頭の鍵束の音から鳴る
            if (ignition != null) SoundLoad.Warm(ignition.clip);
            if (road != null) SoundLoad.Warm(road.clip);
            looking = view.front;
            lookReady = true;
            if (actions != null)
            {
                var map = actions.FindActionMap("Player", false);
                look = map != null ? map.FindAction("Look", false) : null;
            }
            // 黒のあいだから走らせておく。明けた時にはもう走っている
            if (world != null) world.Rolling = Application.isPlaying;
            band = -1;
            if (Application.isPlaying && lensCanvas != null) UiLens.Adopt(lensCanvas, 0);
            Apply(-1f);
        }

        void Start()
        {
            // 場面 10 の曲が残っていれば、ここで止める。この場面に曲は無い
            if (Application.isPlaying) MusicBed.Stop();
        }

        void Update()
        {
            if (leaving) return;
            if (Hold()) return;
            clock += Time.deltaTime;
            if (!ignited && clock >= beats.ignitionAt && (ignition == null || SoundLoad.Ready(ignition.clip) || clock >= beats.ignitionAt + IgnitionWait))
            {
                ignited = true;
                // 待った分は数えない。明ける所を音に合わせる
                clock = beats.ignitionAt;
                if (ignition != null && ignition.clip != null)
                {
                    ignition.volume = ignitionVolume;
                    ignition.time = Mathf.Clamp(beats.ignitionFrom, 0f, ignition.clip.length - 0.1f);
                    ignition.Play();
                }
            }
            if (started) ride += Time.deltaTime;
            else if (ignited && clock >= beats.OpenAt) Begin();
            if (started) Steer();
            Apply(ride);
            Sound(ride);
            if (started && beats.Finished(ride))
            {
                leaving = true;
                if (!SaveFlow.ToTitle()) UnityEngine.SceneManagement.SceneManager.LoadScene(nextScene);
            }
        }

        /// <summary>コンソールを開いている間は、この場面の音を止めて段取りも止める</summary>
        bool Hold()
        {
            var open = ImplantConsole.IsOpen;
            if (open == paused) return open;
            paused = open;
            if (open)
            {
                held.Clear();
                foreach (var s in new[] { ignition, road })
                {
                    if (s == null || !s.isPlaying) continue;
                    s.Pause();
                    held.Add(s);
                }
            }
            else
            {
                foreach (var s in held) if (s != null) s.UnPause();
                held.Clear();
            }
            return open;
        }

        /// <summary>マウスとスティックで見回す。片割れへ向いている間と、カーソルを掴んでいない間は回さない</summary>
        void Steer()
        {
            if (look == null || glancing || !PlayerController.CursorLocked) return;
            // マウスは画素 × 度／画素、スティックは倒した量 × 度／秒（ほかの場面の見回しと同じ PlayerController.LookTurn）
            var d = PlayerController.LookTurn(look.ReadValue<Vector2>(), PlayerController.FromStick(look.activeControl), Time.deltaTime);
            if (d.sqrMagnitude <= 0f) return;
            looking = Turned(looking, new Vector2(d.x, -d.y));
        }

        /// <summary>明ける。走行音を鳴らし始める</summary>
        void Begin()
        {
            started = true;
            ride = 0f;
            if (road != null && road.clip != null) { road.volume = roadVolume; road.Play(); }
        }

        /// <summary>
        /// 明けてからの秒 at の見え方を当てる（黒の濃さ・目の向き・クレジット）。at が負なら黒のまま前を向く。
        /// エディタで撮る時にも呼ぶ（再生していなければ、目は Player を置き直して書く）
        /// </summary>
        public void Apply(float at)
        {
            Scenery(EndingBand.At(bands, at));
            if (cover != null)
            {
                var c = cover.color;
                c.a = beats.Cover(at);
                cover.color = c;
                cover.enabled = c.a > 0f;
            }
            Look(at < 0f ? 0f : beats.Glance(at), at);
            if (credits != null)
            {
                var shown = at >= 0f && beats.Rolling(at);
                var dim = shadeRise > 0f ? Mathf.Clamp01((at - beats.creditsFrom) / shadeRise) : 1f;
                credits.Set(beats.Roll(at), dim, shown);
            }
        }

        /// <summary>
        /// which 番の帯を出す。沿道・遠景・空と光・走りをその場で差し替える（暗転を挟まない。場面 8 と同じ）。
        /// 走った距離は戻さない（道は同じ環のまま続く）
        /// </summary>
        void Scenery(int which)
        {
            if (which == band || which < 0 || which >= bands.Length) return;
            band = which;
            var b = bands[which];
            if (world != null)
            {
                world.Dress(which);
                world.Speed = b.speed;
                world.Rough = b.rough;
                // 替えた帯の区切りを、このフレームのうちに今の走った距離の並びへ置く。
                // DriveWorld はこのフレームの並べ直しをもう済ませている（実行順が先）ので、置かないと 1 フレームだけ組んだ時の並びで映る
                if (Application.isPlaying) world.Place();
            }
            for (var i = 0; i < backdrops.Length; i++)
                if (backdrops[i] != null) backdrops[i].SetActive(i == which);
            b.sky.Apply(sun, eye, beams);
        }

        /// <summary>
        /// 目を、見回しの向き（0）と片割れ（1）のあいだの k へ向ける。片割れへ向き始めた時の見回しの向きから回り、
        /// 途中で片割れの顔が画面に入らない道（<see cref="EndingView.Glance"/>）を通る。戻りは既定の向きへ戻る（戻り終えたら、見回しもそこから始める）
        /// </summary>
        void Look(float k, float at)
        {
            if (player == null) return;
            if (!lookReady)
            {
                looking = view.front;
                lookReady = true;
            }
            Vector2 a;
            if (k > 0f)
            {
                if (!glancing)
                {
                    glancing = true;
                    glanceFrom = looking;
                }
                var back = at >= beats.glanceAt + beats.glanceTurn + beats.glanceHold;
                a = EndingView.Glance(back ? view.front : glanceFrom, twin, k);
            }
            else
            {
                if (glancing)
                {
                    glancing = false;
                    looking = view.front;
                }
                a = looking;
            }
            var shift = glanceShift * EndingView.Bow(k) + Vector3.down * EndingView.Dip(k);
            if (Application.isPlaying)
            {
                player.Yaw = a.x;
                player.Pitch = a.y;
                // 車体の揺れ（DriveWorld が同じフレームに先に書く）に足す
                player.EyeOffset += shift;
            }
            else
            {
                player.EyeOffset = shift;
                player.PlaceAt(seat, 0f, headLimit, a.x, a.y, 0f);
            }
        }

        /// <summary>明けてからの秒 at の音の大きさ</summary>
        void Sound(float at)
        {
            if (ignition != null && ignition.isPlaying && at >= 0f)
            {
                var tail = beats.IgnitionTail(at);
                ignition.volume = ignitionVolume * tail;
                if (tail <= 0f) ignition.Stop();
            }
            if (at < 0f) return;
            if (road != null && road.isPlaying)
            {
                var r = beats.Road(at);
                road.volume = roadVolume * r;
                if (r <= 0f) road.Stop();
            }
        }
    }
}
