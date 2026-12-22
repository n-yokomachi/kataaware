using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面9（朝の村）で場面6（庭の記憶）にあった物を見つめると記憶の霞（<see cref="HudView.SetHaze"/>）を一瞬掛ける。
    /// <see cref="ReunionDirector"/>がAwakeで同じGameObjectに追加する。
    ///
    /// - 白いパラソルを見つめると場面4の記憶の中と同じ濃さの霞を掛けて夕方の鳥の声を短く鳴らす
    /// - 似た物を見つめた時とローズマリーの植え込みに近づいた時は薄い霞だけを掛ける
    /// - テーブルの独白の間は霞を出したままにしてページが進むごとに濃くする
    /// - 裏口の戸が開く瞬間に霞を消して以後は何もしない。ここから先は記憶ではなく今なのでゆっくり消さない
    ///
    /// 場面6で入った時と場面10の頭から入った時は何もしない。
    ///
    /// **見つめる対象**は名前がEchoTrue（強い反応）かEchoFaint（弱い反応）で始まるGameObject。EchoTrueが1つも無ければParasolClothを強い反応の対象にする。
    /// どれも無ければ何も起きない。
    /// 見つめたかは目の向きと距離だけで決める。村のコライダーは道の両脇の見えない箱だけで家や垣の形と合わないのでコライダーでは遮りを判定しない。
    /// 物陰から反応させたくない対象には名前がEchoFromで始まる子を持たせる。子の位置と向きと拡大率で決まる1辺1mの箱を上から見た範囲に
    /// 足元がある時だけ反応する（<see cref="EchoFrom"/>）。
    ///
    /// ログには何も残さない。場面9を思い出した時は村を読み直すので霞の無い状態から始まる。
    /// 前に反応した対象にもう一度反応する。場面10を思い出した時は場面10の頭から入るので何もしない。
    ///
    /// 場面9の間に霞を書くのはこの部品だけなので毎フレーム上書きしてよい
    /// </summary>
    public sealed class MemoryEcho : MonoBehaviour
    {
        const string TrueName = "EchoTrue";
        const string FaintName = "EchoFaint";
        const string ParasolName = "ParasolCloth";
        const string RosemaryName = "Rosemary";
        const string FromName = "EchoFrom";

        [Header("見つめる判定")]
        [Tooltip("目の向きと対象の中心への向きの角度がこれ以内なら見つめていることにする。度")]
        [SerializeField] float gazeDegrees = 4f;
        [Tooltip("見つめ続けて反応するまでの時間。秒")]
        [SerializeField] float dwell = 0.5f;
        [Tooltip("目から対象の中心までの距離の上限。m。これより遠い対象には反応しない")]
        [SerializeField] float maxDistance = 24f;
        [Tooltip("一度反応した対象が次に反応できるまでの時間。秒。目を離してから見つめ直すことも要る")]
        [SerializeField] float cooldown = 8f;
        [Tooltip("足元がローズマリーの植え込みからこの距離以内に入ると弱い反応を出す。上から見た距離。m")]
        [SerializeField] float rosemaryRadius = 1.6f;

        [Header("弱い反応")]
        [Tooltip("霞の濃さの上限。0から1。場面4の記憶の霞が1で場面6の庭が0.35。画面の隅の白さは1でも2割に届かないので0.3より下は見分けにくい")]
        [SerializeField, Range(0f, 1f)] float faintHaze = 0.45f;
        [Tooltip("上限まで上げる時間。秒")]
        [SerializeField] float faintRise = 0.25f;
        [Tooltip("上限で保つ時間。秒")]
        [SerializeField] float faintHold = 0.3f;
        [Tooltip("0へ戻す時間。秒")]
        [SerializeField] float faintFall = 0.9f;

        [Header("強い反応")]
        [Tooltip("霞の濃さの上限。0から1")]
        [SerializeField, Range(0f, 1f)] float trueHaze = 1f;
        [Tooltip("上限まで上げる時間。秒")]
        [SerializeField] float trueRise = 0.3f;
        [Tooltip("上限で保つ時間。秒")]
        [SerializeField] float trueHold = 0.6f;
        [Tooltip("0へ戻す時間。秒")]
        [SerializeField] float trueFall = 1.4f;
        [Tooltip("夕方の鳥の声の音量。0から1。0で鳴らさない")]
        [SerializeField, Range(0f, 1f)] float birdsVolume = 0.25f;
        [Tooltip("夕方の鳥の声を素材の頭から鳴らす時間。秒。素材は約23秒の輪。最初のひと鳴きが約4.5秒で終わり約9秒まで声が無い")]
        [SerializeField] float birdsSeconds = 5f;
        [Tooltip("夕方の鳥の声を止める前に音量を0まで下げる時間。秒")]
        [SerializeField] float birdsFade = 0.6f;

        [Header("テーブルの独白")]
        [Tooltip("1ページ目の霞の濃さ。0から1")]
        [SerializeField, Range(0f, 1f)] float museFirst = 0.5f;
        [Tooltip("最後のページの霞の濃さ。0から1。間のページは直線で上げる")]
        [SerializeField, Range(0f, 1f)] float museLast = 1f;
        [Tooltip("ページが替わってから次の濃さになるまでの時間。秒")]
        [SerializeField] float museSeconds = 0.6f;

        [Header("裏口の戸")]
        [Tooltip("戸が開いた瞬間から霞が0になるまでの時間。秒")]
        [SerializeField] float cutSeconds = 0.08f;

        /// <summary>見つめると反応する対象</summary>
        sealed class Sight
        {
            public Transform Root;
            public Vector3 Centre;
            public bool Strong;
            /// <summary>ここに足元がある時だけ反応する箱。空ならどこからでも反応する</summary>
            public List<Transform> From;
            public EchoGaze State;
        }

        /// <summary>近づくと反応する植え込みの集まり</summary>
        sealed class Patch
        {
            public Transform Root;
            public List<Vector2> Points;
            public EchoGaze State;
        }

        /// <summary>出しているパルス</summary>
        struct Wave
        {
            public EchoPulse Pulse;
            public float Time;
        }

        readonly List<Sight> sights = new List<Sight>();
        readonly List<Patch> patches = new List<Patch>();
        readonly List<Wave> waves = new List<Wave>();
        ReunionDirector director;
        PlayerController player;
        HudView hud;
        AudioSource birds;
        float birdsLeft;
        int musePage = -1;
        float museFrom;
        float museTo;
        float museClock;
        bool cutting;
        float cutFrom;
        float cutClock;

        /// <summary>いまの霞の濃さ。動作確認から読む</summary>
        public float Amount { get; private set; }

        /// <summary>最後に反応した対象の名前。まだ反応していなければnull。動作確認から読む</summary>
        public string LastEcho { get; private set; }

        void Start()
        {
            director = GetComponent<ReunionDirector>();
            if (GardenHandoff.Pending || GardenHandoff.Active || ReunionHandoff.Pending || ReunionHandoff.Active
                || director == null || director.Current != ReunionDirector.Beat.Waiting)
            {
                enabled = false;
                return;
            }
            player = director.Player != null ? director.Player : FindFirstObjectByType<PlayerController>();
            hud = director.Hud != null ? director.Hud : FindFirstObjectByType<HudView>();
            if (player == null || hud == null)
            {
                enabled = false;
                return;
            }
            Collect();
            PrepareBirds();
        }

        void Update()
        {
            if (director == null || player == null || hud == null) return;
            // TABのコンソールを開いている間はTime.timeScaleが0でも音は鳴り続けるので止める時刻はunscaledの秒で数える
            StepBirds(Time.unscaledDeltaTime);
            // コンソールを開いている間はReunionDirectorも止まる。霞もそのままにする
            if (ImplantConsole.IsOpen) return;
            var dt = Time.deltaTime;
            if (director.DoorOpened)
            {
                Cut(dt);
                return;
            }
            if (director.Current == ReunionDirector.Beat.Waiting) Watch(dt);
            Write(Mathf.Max(StepWaves(dt), StepMuse(dt)));
        }

        void Write(float amount)
        {
            Amount = amount;
            hud.SetHaze(amount);
        }

        // ---- 対象を集める -----------------------------------------------------------

        /// <summary>対象を集める。シーンの全部のTransformを見るので始めに一度だけ呼ぶ。伏せてある物は数に入れない</summary>
        void Collect()
        {
            var parasols = new List<Transform>();
            var strong = false;
            foreach (var t in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                // nameは読むたびに文字列を作るので一度だけ読む
                var name = t.name;
                if (Named(name, TrueName))
                {
                    if (Named(t.parent, TrueName)) continue;
                    AddSight(t, true);
                    strong = true;
                }
                else if (Named(name, FaintName))
                {
                    if (!Named(t.parent, FaintName)) AddSight(t, false);
                }
                else if (name == ParasolName) parasols.Add(t);
                else if (name == RosemaryName) AddPatches(t);
            }
            if (strong) return;
            foreach (var t in parasols) AddSight(t, true);
        }

        static bool Named(Transform t, string head)
        {
            return t != null && Named(t.name, head);
        }

        static bool Named(string name, string head)
        {
            return name.StartsWith(head, StringComparison.Ordinal);
        }

        void AddSight(Transform root, bool strong)
        {
            var from = new List<Transform>();
            foreach (var t in root.GetComponentsInChildren<Transform>())
                if (t != root && Named(t, FromName)) from.Add(t);
            sights.Add(new Sight { Root = root, Centre = Centre(root), Strong = strong, From = from });
        }

        /// <summary>対象の中心。自分と子のレンダラーのboundsを合わせた中心。レンダラーが無ければ位置</summary>
        static Vector3 Centre(Transform root)
        {
            var skins = root.GetComponentsInChildren<Renderer>();
            if (skins.Length == 0) return root.position;
            var box = skins[0].bounds;
            for (var i = 1; i < skins.Length; i++) box.Encapsulate(skins[i].bounds);
            return box.center;
        }

        /// <summary>
        /// rootの子の植え込みを集める。半径の届く範囲が重なる株は1つの対象にまとめて並びを歩く間に何度も反応しないようにする。
        /// メッシュを読めなければboundsの中心を使う
        /// </summary>
        void AddPatches(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>())
            {
                if (r.transform == root) continue;
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                var points = new List<Vector3>();
                if (mesh != null && mesh.isReadable)
                    foreach (var v in mesh.vertices) points.Add(r.transform.TransformPoint(v));
                if (points.Count == 0) points.Add(r.bounds.center);
                foreach (var group in EchoPatch.Split(EchoPatch.Thin(points), rosemaryRadius * 2f))
                    patches.Add(new Patch { Root = r.transform, Points = group });
            }
        }

        // ---- 反応 -----------------------------------------------------------------

        void Watch(float dt)
        {
            var eye = player.Eye;
            if (eye != null)
                foreach (var s in sights)
                {
                    s.State = s.State.Step(Seen(eye, s), dt, dwell, cooldown);
                    if (s.State.Fired) React(s.Root, s.Strong);
                }
            var foot = player.transform.position;
            foreach (var p in patches)
            {
                var near = p.Root != null && EchoPatch.Near(p.Points, foot, rosemaryRadius);
                p.State = p.State.Step(near, dt, 0f, cooldown);
                if (p.State.Fired) React(p.Root, false);
            }
        }

        bool Seen(Transform eye, Sight s)
        {
            if (s.Root == null || !s.Root.gameObject.activeInHierarchy) return false;
            var to = s.Centre - eye.position;
            var far = to.magnitude;
            if (far < 1e-3f || far > maxDistance) return false;
            if (Vector3.Angle(eye.forward, to) > gazeDegrees) return false;
            return s.From.Count == 0 || Within(s.From, player.transform.position);
        }

        static bool Within(List<Transform> boxes, Vector3 foot)
        {
            foreach (var box in boxes)
                if (box != null && EchoFrom.Inside(box.InverseTransformPoint(foot))) return true;
            return false;
        }

        void React(Transform what, bool strong)
        {
            LastEcho = what.name;
            waves.Add(new Wave
            {
                Pulse = strong
                    ? new EchoPulse(trueHaze, trueRise, trueHold, trueFall)
                    : new EchoPulse(faintHaze, faintRise, faintHold, faintFall),
            });
            if (strong) PlayBirds();
        }

        /// <summary>出しているパルスを進めていちばん濃い濃さを返す。終わったパルスは捨てる</summary>
        float StepWaves(float dt)
        {
            var most = 0f;
            for (var i = waves.Count - 1; i >= 0; i--)
            {
                var w = waves[i];
                w.Time += dt;
                if (w.Time >= w.Pulse.Length)
                {
                    waves.RemoveAt(i);
                    continue;
                }
                waves[i] = w;
                most = Mathf.Max(most, w.Pulse.At(w.Time));
            }
            return most;
        }

        // ---- テーブルの独白 ----------------------------------------------------------

        /// <summary>独白の霞の濃さ。最後のページを送ってから戸が開くまでは最後の濃さのまま保つ</summary>
        float StepMuse(float dt)
        {
            if (director.Current == ReunionDirector.Beat.Musing && director.Page != musePage)
            {
                musePage = director.Page;
                // 反応のパルスが残っていても濃さが急に変わらないように今出ている濃さから変え始める
                museFrom = Amount;
                museTo = EchoPages.Level(musePage, director.TablePages, museFirst, museLast);
                museClock = 0f;
            }
            if (musePage < 0) return 0f;
            museClock += dt;
            return EchoPages.Blend(museFrom, museTo, museClock, museSeconds);
        }

        // ---- 裏口の戸 --------------------------------------------------------------

        /// <summary>戸が開いた後の処理。霞と鳥の声をcutSeconds秒で0にしてこの部品を止める</summary>
        void Cut(float dt)
        {
            if (!cutting)
            {
                cutting = true;
                cutFrom = Amount;
            }
            cutClock += dt;
            var left = cutSeconds > 0f ? 1f - Mathf.Clamp01(cutClock / cutSeconds) : 0f;
            Write(cutFrom * left);
            if (birds != null) birds.volume = birdsVolume * left;
            if (left > 0f) return;
            if (birds != null) birds.Stop();
            enabled = false;
        }

        // ---- 夕方の鳥の声 -----------------------------------------------------------

        /// <summary>
        /// 村の環境音が持つ夕方の鳥の声の素材を別の音源で鳴らす用意をする。
        /// 環境音の音源は朝の間VillageAmbienceが毎フレーム止めるので使えない
        /// </summary>
        void PrepareBirds()
        {
            var ambience = FindFirstObjectByType<VillageAmbience>(FindObjectsInactive.Include);
            var clip = ambience != null ? ambience.EveningClip : null;
            if (clip == null) return;
            SoundLoad.Warm(clip);
            birds = gameObject.AddComponent<AudioSource>();
            birds.playOnAwake = false;
            birds.loop = false;
            birds.spatialBlend = 0f;
            birds.clip = clip;
        }

        void PlayBirds()
        {
            if (birds == null || birdsVolume <= 0f) return;
            birds.volume = birdsVolume;
            birds.Play();
            birdsLeft = birdsSeconds;
        }

        void StepBirds(float dt)
        {
            if (birdsLeft <= 0f) return;
            birdsLeft -= dt;
            if (birds == null) return;
            if (birdsLeft <= 0f) birds.Stop();
            // 戸が開いて消している間はCutが音量を決める
            else if (!cutting) birds.volume = birdsVolume * Mathf.Clamp01(birdsLeft / Mathf.Max(birdsFade, 1e-3f));
        }
    }
}
