using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using HalfAware.EditorTools.Rocketbox;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 4 の人の動きを、こまごとの絵とボーンの位置の表にして出す。絵を並べて動きのつながりを確認し、表から足の滑りや歩数を測る。
    ///
    /// 四つの撮り方がある。
    /// - <see cref="Basics"/>: 床に 0.5 m ごとの線を引いた台で、立ち・歩き・走り・歩き出し・振り向きを真横と正面から撮る
    /// - <see cref="Memories"/>: 記憶を頭から流し、主の目からゲームの見え方で撮る
    /// - <see cref="Spares"/>: まだ移していない元の動きを、女と男の体へ移して真横から撮る
    /// - <see cref="Mocap"/>: モーションキャプチャーの BVH を女と男の体へ移し、<see cref="Basics"/> と同じ台で撮る
    ///
    /// 人は組み立てた場面から写し、<see cref="Mover"/> と <see cref="PersonMotion"/> をそのまま流す。シーンは保存しない。
    /// batchmode で <c>-shots フォルダ</c> と、組を選ぶなら <c>-only 名前,名前</c> を渡す
    /// </summary>
    public static partial class MotionShots
    {
        const BindingFlags Any = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance;
        const float Dt = 1f / 60f;
        /// <summary>台の場所。場面の物から離す</summary>
        static readonly Vector3 Stage = new Vector3(0f, 400f, 0f);

        static string dir;
        static string[] only;
        static StringBuilder log;

        // ---- 入口 -----------------------------------------------------------------

        public static void Basics() { Run(ShootBasics); }
        public static void Memories() { Run(ShootMemories); }
        public static void Spares() { Run(ShootSpares); }
        public static void Mocap() { Run(ShootMocap); }
        public static void Acts() { Run(ShootActs); }

        static void Run(Action act)
        {
            dir = Arg("-shots", null);
            if (dir == null) throw new InvalidOperationException("-shots にフォルダを渡す");
            var names = Arg("-only", null);
            only = names == null ? null : names.Split(',');
            log = new StringBuilder();
            Directory.CreateDirectory(dir);
            try { act(); }
            finally
            {
                File.WriteAllText(Path.Combine(dir, "log.txt"), log.ToString());
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
        }

        /// <summary>一度の起動で何組も撮る時に、組ごとに渡す引数。null なら起動の引数を読む</summary>
        internal static string[] Given;

        static string[] Told { get { return Given ?? Environment.GetCommandLineArgs(); } }

        static string Arg(string name, string none)
        {
            var a = Told;
            var i = Array.IndexOf(a, name);
            return i >= 0 && i + 1 < a.Length ? a[i + 1] : none;
        }

        static bool Wanted(string name) { return only == null || Array.Exists(only, o => name.StartsWith(o, StringComparison.Ordinal)); }

        static object Of(object o, string field) { return FieldOf(o, field).GetValue(o); }
        static void Put(object o, string field, object value) { FieldOf(o, field).SetValue(o, value); }
        static FieldInfo FieldOf(object o, string field)
        {
            var f = o.GetType().GetField(field, Any);
            if (f == null) throw new InvalidOperationException(o.GetType().Name + " に " + field + " が無い");
            return f;
        }

        static object People(string method, params object[] args)
        {
            foreach (var m in typeof(PeopleShots).GetMethods(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Static))
                if (m.Name == method && m.GetParameters().Length == args.Length) return m.Invoke(null, args);
            throw new InvalidOperationException("PeopleShots に " + method + " が無い");
        }

        static DiveDirector OpenDive()
        {
            EditorSceneManager.OpenScene((string)People("DiveScene"), OpenSceneMode.Single);
            var d = Object.FindFirstObjectByType<DiveDirector>();
            if (Array.IndexOf(Told, "-regait") >= 0) Regait((Transform[])Of(d, "takes"));
            return d;
        }

        // ---- ボーンの表 ---------------------------------------------------------------

        static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
            HumanBodyBones.Hips, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
        };

        static string Header()
        {
            var sb = new StringBuilder("frame\tt\tgait\tphase\tyaw\tfaceYaw\tfacePitch\tnote\tbody.x\tbody.y\tbody.z");
            foreach (var b in Bones) sb.Append('\t').Append(b).Append(".x\t").Append(b).Append(".y\t").Append(b).Append(".z");
            return sb.Append('\n').ToString();
        }

        /// <summary>今のボーンの位置を一行にする。位置は origin から、y は床から</summary>
        static string Row(int frame, float t, PersonMotion who, Vector3 origin, string note)
        {
            var an = who.Body.GetComponentInChildren<Animator>(true);
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            var face = head.rotation * (Vector3)Of(who, "headAim");
            var sb = new StringBuilder();
            sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.000}\t{2}\t{3:0.000}\t{4:0.0}\t{5:0.0}\t{6:0.0}\t{7}", frame, t, who.Current, who.Phase,
                who.Body.eulerAngles.y, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, Mathf.Asin(face.normalized.y) * Mathf.Rad2Deg, note);
            Action<Vector3> put = p => sb.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.0000}\t{1:0.0000}\t{2:0.0000}", p.x - origin.x, p.y - origin.y, p.z - origin.z);
            put(who.Body.position);
            foreach (var b in Bones)
            {
                var at = an.GetBoneTransform(b);
                put(at != null ? at.position : who.Body.position);
            }
            return sb.Append('\n').ToString();
        }

        // ---- 台 -------------------------------------------------------------------

        sealed class View
        {
            public string name;
            public Vector3 at;
            public Quaternion turn;
            /// <summary>写す高さの半分。m</summary>
            public float half;
            /// <summary>ゲームの画角とフィルターで撮る</summary>
            public bool game;
            /// <summary>人を追う。at は人の根からの場所になる</summary>
            public bool follows;
            public View Following() { follows = true; return this; }
        }

        static View Side(float z, float half = 1.1f) { return new View { name = "side", at = new Vector3(6f, 1.6f, z), turn = Quaternion.Euler(6f, -90f, 0f), half = half }; }
        static View Front(float z, float half = 1.1f) { return new View { name = "front", at = new Vector3(0f, 1.6f, z + 6f), turn = Quaternion.Euler(6f, 180f, 0f), half = half }; }
        static View Slant(float z) { return new View { name = "slant", at = new Vector3(4f, 3.2f, z + 4f), turn = Quaternion.LookRotation(new Vector3(-4f, -2.3f, -4f)), half = 1.1f }; }
        static View Top(Vector3 mid, float half) { return new View { name = "top", at = mid + new Vector3(0f, 6f, -2.2f), turn = Quaternion.LookRotation(new Vector3(0f, -5.2f, 2.2f)), half = half }; }

        static Camera eye;

        static void Build()
        {
            foreach (var go in EditorSceneManager.GetActiveScene().GetRootGameObjects()) go.SetActive(false);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.5f, 0.52f, 0.56f);
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.3f;
            sun.shadows = LightShadows.Soft;
            sun.renderingLayerMask = -1;
            sun.transform.rotation = Quaternion.Euler(50f, 215f, 0f);
            sun.GetUniversalAdditionalLightData().renderingLayers = uint.MaxValue;

            Slab(new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 60f), new Color(0.46f, 0.47f, 0.48f));
            for (var i = -40; i <= 40; i++)
            {
                var whole = i % 2 == 0;
                var tint = whole ? new Color(0.12f, 0.13f, 0.15f) : new Color(0.3f, 0.31f, 0.33f);
                Line(new Vector3(0f, 0f, i * 0.5f), new Vector3(20f, 0.004f, 0.02f), tint);
                Line(new Vector3(i * 0.5f, 0f, 0f), new Vector3(0.02f, 0.004f, 40f), tint);
            }

            var go2 = new GameObject("Eye");
            eye = go2.AddComponent<Camera>();
            eye.enabled = false;
            eye.orthographic = true;
            eye.nearClipPlane = 0.1f;
            eye.farClipPlane = 60f;
            eye.clearFlags = CameraClearFlags.SolidColor;
            eye.backgroundColor = new Color(0.62f, 0.65f, 0.69f);
        }

        /// <summary>床の線。低い解像度では点に崩れるので、ゲームの見え方では消す</summary>
        static readonly List<GameObject> lines = new List<GameObject>();

        static void Line(Vector3 at, Vector3 size, Color tint) { lines.Add(Slab(at, size, tint)); }

        static GameObject Slab(Vector3 at, Vector3 size, Color tint)
        {
            var it = GameObject.CreatePrimitive(PrimitiveType.Cube);
            it.transform.position = Stage + at;
            it.transform.localScale = size;
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", 0f);
            it.GetComponent<Renderer>().sharedMaterial = m;
            return it;
        }

        /// <summary>台の絵を一枚撮る。<see cref="View.game"/> でなければフィルターは掛けない</summary>
        static void Shoot(View v, string path)
        {
            if (v.game)
            {
                Action<Camera> tune = c => { c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = eye.backgroundColor; };
                foreach (var l in lines) l.SetActive(false);
                var seen = (Texture2D)People("Look", Stage + v.at, v.turn, false, 0f, tune);
                foreach (var l in lines) l.SetActive(true);
                File.WriteAllBytes(path, seen.EncodeToPNG());
                Object.DestroyImmediate(seen);
                return;
            }
            eye.transform.SetPositionAndRotation(Stage + v.at, v.turn);
            eye.orthographicSize = v.half;
            var pipe = UniversalRenderPipeline.asset;
            var ps1 = AssetDatabase.LoadAssetAtPath<Material>(BuildScreenFilter.Ps1Path);
            var scale = pipe.renderScale;
            var amount = ps1.GetFloat("_Amount");
            try
            {
                pipe.renderScale = 1f;
                ps1.SetFloat("_Amount", 0f);
                var shot = CheckDiveSky.Grab(eye, 480, 360);
                File.WriteAllBytes(path, shot.EncodeToPNG());
                Object.DestroyImmediate(shot);
            }
            finally
            {
                pipe.renderScale = scale;
                ps1.SetFloat("_Amount", amount);
            }
        }

        /// <summary>場面の人を台へ写す。動かすのは <see cref="PersonMotion"/> と <see cref="Mover"/> だけ</summary>
        static PersonMotion Copy(Transform[] takes, int take, string name)
        {
            var it = Object.Instantiate(takes[take].Find(name).gameObject);
            it.name = name;
            it.transform.SetParent(null);
            it.SetActive(true);
            foreach (var c in it.GetComponentsInChildren<Component>(true))
                if (c is Gesture || c is Handed || c is Collider) Object.DestroyImmediate(c);
            foreach (var s in it.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                s.forceMatrixRecalculationPerRender = true;
                s.updateWhenOffscreen = true;
            }
            it.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            return it.GetComponent<PersonMotion>();
        }

        sealed class Path3
        {
            public Vector3 from, to;
            public Vector3[] through = new Vector3[0];
            public float at, span = 1f;
            public bool ease, brisk, turns;
            public float yawFrom, yawTo;
            /// <summary>この間の速さで進める。null なら Mover で動かす</summary>
            public Func<float, float> speed;
        }

        /// <summary>
        /// 一組を流して撮る。begin 秒から count こま、every こまおきに撮る。ボーンの表は begin から毎こま書く。
        /// watch があれば、主の目をそこに置いて首を向けさせる
        /// </summary>
        static void Record(string name, PersonMotion who, Path3 way, float begin, int count, int every, Vector3? watch, params View[] views)
        {
            if (!Wanted(name)) return;
            var mover = who.GetComponent<Mover>();
            if (mover == null) mover = who.gameObject.AddComponent<Mover>();
            var root = who.transform;
            root.SetPositionAndRotation(Stage + way.from, Quaternion.Euler(0f, way.turns ? way.yawFrom : 0f, 0f));
            Put(mover, "from", Stage + way.from);
            Put(mover, "to", Stage + way.to);
            Put(mover, "through", Array.ConvertAll(way.through, p => Stage + p));
            Put(mover, "at", way.at);
            Put(mover, "span", way.span);
            Put(mover, "ease", way.ease);
            Put(mover, "brisk", way.brisk);
            Put(mover, "ground", false);
            Put(mover, "cue", -1);
            Put(mover, "nextCue", -1);
            Put(mover, "nextSpan", 0f);
            Put(mover, "turns", way.turns);
            Put(mover, "settles", false);
            Put(mover, "yawFrom", way.yawFrom);
            Put(mover, "yawTo", way.yawTo);
            var goal = new GameObject("Watched").transform;
            if (watch.HasValue) goal.position = Stage + watch.Value;
            who.Watch(watch.HasValue ? goal : null);

            var gone = 0f;
            Action<float> place = t =>
            {
                if (way.speed == null) { mover.Play(t); return; }
                root.position = Stage + way.from + Vector3.forward * gone;
            };
            Enliven(who);
            place(0f);
            who.Restart();
            who.Late();
            LongSkirt.FollowAll(Dt);
            var folder = Path.Combine(dir, name);
            Directory.CreateDirectory(folder);
            var rows = new StringBuilder(Header());
            var clock = 0f;
            var seen = who.Ticks;
            var made = 0;
            while (made < count)
            {
                clock += Dt;
                if (way.speed != null) gone += way.speed(clock) * Dt;
                place(clock);
                who.Step(Dt);
                who.Late();
                LongSkirt.FollowAll(Dt);
                if (who.Ticks == seen) continue;
                seen = who.Ticks;
                if (clock < begin) continue;
                rows.Append(Row(made, clock, who, Stage, ""));
                if (made % every == 0)
                    foreach (var v in views) Shoot(v.follows ? new View { at = v.at + Vector3.forward * (who.Body.position.z - Stage.z), turn = v.turn, half = v.half, game = v.game } : v, Path.Combine(folder, string.Format("{0}_{1:000}.png", v.name, made)));
                made++;
            }
            File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
            log.AppendFormat("{0}\t{1} こま\t自然な速さ {2:0.00} m/s\t歩幅 {3:0.00} m\t走りの歩幅 {4:0.00} m\t背 {5:0.00}\n", name, count, who.Natural, who.Strides.Length > 0 ? who.Strides[who.Strides.Length - 1] : 0f, who.RunStride, who.Body.lossyScale.y);
            who.Close();
            Object.DestroyImmediate(goal.gameObject);
        }

        /// <summary>同じ速さで進む線。長く取って、途中を撮る</summary>
        static Path3 Steady(float speed) { return new Path3 { from = Vector3.zero, to = new Vector3(0f, 0f, speed * 12f), span = 12f }; }

        static int Cycle(float stride, float speed) { return Mathf.Clamp(Mathf.CeilToInt(stride / speed * PersonMotion.Fps) + 1, 6, 48); }

        static void ShootBasics()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var three = new[] { Copy(takes, 12, "Mother"), Copy(takes, 15, "Husband"), Copy(takes, 1, "Daughter") };
            var senior = Copy(takes, 11, "Senior");
            Build();
            var tags = new[] { "woman", "man", "child" };
            var all = new[] { three[0], three[1], three[2], senior };
            Action<PersonMotion> alone = w => { foreach (var p in all) p.gameObject.SetActive(p == w); };
            for (var i = 0; i < 3; i++)
            {
                var w = three[i];
                var tag = tags[i];
                alone(w);
                var natural = w.Natural;
                var still = new Path3 { from = Vector3.zero, to = Vector3.zero };
                Record("stand_" + tag, w, still, 1f, 36, 3, null, Front(0f));

                const float warm = 3f;
                Action<string, float, float, float, bool> go = (what, speed, stride, half, front) =>
                {
                    var n = Cycle(stride, speed);
                    var mid = speed * (warm + n / PersonMotion.Fps * 0.5f);
                    var views = new List<View> { Side(mid, half) };
                    if (front) views.Add(Front(mid, half));
                    Record(what + "_" + tag, w, Steady(speed), warm, n, 1, null, views.ToArray());
                };
                go("walk", natural, w.Strides[w.Strides.Length - 1], 1.1f, true);
                // 歩幅の度合いは速さの比の平方根なので、0.5 になる速さは自然な速さの四分の一
                go("slow", natural * 0.25f, w.Strides[1], 1.1f, false);
                go("run", Mathf.Max(natural * 1.9f, w.RunStride * 1.25f), w.RunStride, 1.3f, true);

                var ease = new Path3 { to = new Vector3(0f, 0f, 5f), at = 0.5f, span = 4f, ease = true };
                Record("ease_start_" + tag, w, ease, 0.42f, 12, 1, null, Side(0.6f));
                Record("ease_stop_" + tag, w, ease, 3.6f, 14, 1, null, Side(4.6f));
                Record("ease_all_" + tag, w, ease, 0.3f, 56, 1000, null, Side(0f));
                var brisk = new Path3 { to = new Vector3(0f, 0f, 5f), at = 0.5f, span = 2f, brisk = true };
                Record("brisk_start_" + tag, w, brisk, 0.42f, 12, 1, null, Side(1.1f, 1.3f));
                Record("brisk_stop_" + tag, w, brisk, 1.65f, 14, 1, null, Side(4.2f, 1.3f));
                Record("brisk_all_" + tag, w, brisk, 0.3f, 34, 1000, null, Side(0f));

                // 歩きから走りへ、走りから歩きへ
                var fast = Mathf.Max(natural * 1.9f, w.RunStride * 1.25f);
                var turn = 3f;
                var up = new Path3 { speed = t => t < turn ? natural : fast };
                Record("walk_to_run_" + tag, w, up, turn - 0.68f, 16, 1, null, Side(natural * turn + 0.3f, 1.3f));
                var down = new Path3 { speed = t => t < turn ? fast : natural };
                Record("run_to_walk_" + tag, w, down, turn - 0.68f, 16, 1, null, Side(fast * turn - 0.3f, 1.3f));
            }

            alone(senior);
            foreach (var deg in new[] { 90, 180 })
            {
                var spot = new Path3 { at = 0.5f, span = 0.1f, turns = true, yawTo = deg };
                var ahead = Quaternion.Euler(0f, deg, 0f) * new Vector3(0f, 1.6f, 2f);
                Record("turn" + deg + "_senior", senior, spot, 0.33f, 16, 1, ahead, Slant(0f));
            }
            for (var i = 0; i < 3; i++)
            {
                alone(three[i]);
                var speed = i == 2 ? 2f : three[i].Natural;
                var bend = new Path3 { from = new Vector3(0f, 0f, 0f), through = new[] { new Vector3(0f, 0f, 2.5f) }, to = new Vector3(2.5f, 0f, 2.5f), span = 5f / speed };
                Record("corner_" + tags[i], three[i], bend, 2.5f / speed - 0.9f, 22, 1, null, Top(new Vector3(0.5f, 0f, 2.1f), 1.2f));
            }
        }

        // ---- 記憶 -----------------------------------------------------------------

        /// <summary>記憶から撮る一組</summary>
        sealed class Scene4
        {
            public string name;
            public int take;
            public string who;
            /// <summary>この行数が出てから撮り始める。0 なら記憶の頭から</summary>
            public int line;
            /// <summary>行が出てから撮り始めるまでの秒と、撮る秒</summary>
            public float after, seconds;
            /// <summary>台詞を送るか</summary>
            public bool talk;
            /// <summary>台詞を送る間の秒</summary>
            public float pace = 1.6f;
            public int every = 1;
            /// <summary>撮り始めに、相手からこの距離（m）の、隠れずに見える所へ立つ。0 なら会話を始めた所のまま</summary>
            public float near;
            /// <summary>横からも撮る。目の場所と見る所（記憶の座）。同じなら撮らない</summary>
            public Vector3 flank, flankTo;
            /// <summary>撮る間、会話が終わって歩けるようになったら主が順に歩く所（記憶の座）</summary>
            public Vector3[] path;
            /// <summary>体が入ってはいけない箱（記憶の座）。中に入った皮の頂点を数える。大きさ 0 なら数えない</summary>
            public Bounds bar;
        }

        static readonly Scene4[] Scenes =
        {
            new Scene4 { name = "earphone", take = 3, who = "Passerby", line = 11, after = 0.3f, seconds = 2.4f, near = 1.7f },
            new Scene4 { name = "newspaper", take = 4, who = "Passenger", line = 14, after = 0.3f, seconds = 1.6f },
            new Scene4 { name = "pinch", take = 9, who = "Grandson", line = 7, after = 0f, seconds = 2f, near = 1.3f },
            new Scene4 { name = "sofa", take = 15, who = "Husband", line = 1, after = 8.2f, seconds = 1.8f },
            new Scene4 { name = "knock", take = 15, who = "Shopper", line = 8, after = 0.2f, seconds = 2.8f, near = 2.2f },
            new Scene4 { name = "talk_hanna", take = 0, who = "Mother", line = 1, after = 0f, seconds = 3f, talk = true, near = 1.8f },
            new Scene4 { name = "talk_giorgio", take = 1, who = "Neighbour", line = 8, after = 0f, seconds = 3f, talk = true, near = 1.8f },
            new Scene4 { name = "talk_pupil", take = 7, who = "Pupil", line = 1, after = 0f, seconds = 3f, talk = true },
            new Scene4 { name = "say_giorgio", take = 1, who = "Neighbour", line = 3, seconds = 3.4f, near = 1.6f },
            new Scene4 { name = "say_hanna", take = 0, who = "Mother", line = 10, seconds = 4f, near = 1.6f },
            new Scene4 { name = "say_hanna_near", take = 0, who = "Mother", line = 10, seconds = 4f, near = 0.8f },
            new Scene4 { name = "nod_hanna", take = 0, who = "Mother", line = 11, seconds = 2f, near = 1.6f },
            new Scene4 { name = "hold_giorgio", take = 1, who = "Neighbour", line = 3, seconds = 20f, every = 1000, near = 1.6f },
            new Scene4 { name = "hold_hanna", take = 0, who = "Mother", line = 10, seconds = 20f, every = 1000, near = 1.6f },
            new Scene4 { name = "bag_carla", take = 10, who = "Grandmother", line = 1, after = 1.5f, seconds = 0.5f, every = 6 },
            new Scene4 { name = "bag_carla_near", take = 10, who = "Grandmother", line = 1, after = 1.5f, seconds = 0.5f, every = 6, near = 1.6f },
            new Scene4 { name = "bag_lucas", take = 9, who = "Grandson", line = 7, after = 1.3f, seconds = 0.5f, every = 6, near = 1.4f },
            // ベンチから立つ所と、白い石を渡す所
            new Scene4 { name = "rise_albert", take = 2, who = "Granddaughter", line = 2, seconds = 13f, talk = true, pace = 2.4f,
                flank = new Vector3(-2.6f, 1.3f, 0.3f), flankTo = new Vector3(-0.3f, 0.8f, 0.4f) },
            new Scene4 { name = "rise_sofia", take = 3, who = "Grandfather", line = 1, seconds = 13f, talk = true, pace = 2.4f,
                flank = new Vector3(-1.8f, 1.3f, 2.2f), flankTo = new Vector3(0.3f, 0.8f, 0.2f) },
            new Scene4 { name = "stone_albert", take = 2, who = "Granddaughter", line = 8, after = 1.2f, seconds = 13f, talk = true, pace = 2.4f,
                flank = new Vector3(-2.6f, 1.4f, 5.6f), flankTo = new Vector3(-0.9f, 1.0f, 4.5f) },
            new Scene4 { name = "stone_sofia", take = 3, who = "Grandfather", line = 7, after = 1.2f, seconds = 8f, talk = true, pace = 2.4f,
                flank = new Vector3(-2.6f, 1.4f, 5.6f), flankTo = new Vector3(-0.8f, 1.0f, 4.6f) },
            // 手をつなぐ所
            new Scene4 { name = "join_albert", take = 2, who = "Granddaughter", line = 6, seconds = 15f, talk = true, pace = 2.4f,
                path = new[] { new Vector3(-0.5f, 0f, 2.0f), new Vector3(-1.1f, 0f, 4.3f) },
                flank = new Vector3(2.6f, 1.6f, 2.4f), flankTo = new Vector3(-0.7f, 0.8f, 2.4f) },
            new Scene4 { name = "join_sofia", take = 3, who = "Grandfather", line = 9, seconds = 16f, talk = true, pace = 2.4f,
                path = new[] { new Vector3(0.4f, 0f, 3.6f), new Vector3(1.0f, 0f, 4.2f), new Vector3(0.4f, 0f, 4.6f) },
                flank = new Vector3(2.4f, 1.5f, 3.2f), flankTo = new Vector3(-0.4f, 0.8f, 3.8f) },
            new Scene4 { name = "join_sofia_still", take = 3, who = "Grandfather", line = 9, seconds = 10f, talk = true, pace = 2.4f,
                path = new Vector3[0], flank = new Vector3(1.2f, 1.5f, 3.0f), flankTo = new Vector3(-0.9f, 0.7f, 4.3f) },
            new Scene4 { name = "gate_carla", take = 9, who = "Husband", line = 1, seconds = 3f, every = 4,
                flank = new Vector3(1.0f, 1.5f, 7.2f), flankTo = new Vector3(-0.35f, 1.0f, 8.8f) },
            new Scene4 { name = "join_carla", take = 9, who = "Granddaughter", line = 9, after = 2f, seconds = 11f, every = 2,
                flank = new Vector3(0.6f, 1.5f, 6.9f), flankTo = new Vector3(-0.1f, 0.9f, 8.7f) },
            // 歩いてきて止まった直後に、身振りや座る動きが始まる所
            new Scene4 { name = "halt_mei", take = 1, who = "Daughter", line = 5, after = 1.4f, seconds = 5f },
            new Scene4 { name = "halt_lucas", take = 9, who = "Grandson", line = 6, after = 0.9f, seconds = 4.6f },
            new Scene4 { name = "halt_husband", take = 15, who = "Husband", line = 1, after = 6.3f, seconds = 4f,
                flank = new Vector3(10.75f, 6.45f, -22.1f), flankTo = new Vector3(10.0f, 6.2f, -20.65f),
                bar = new Bounds(new Vector3(9.68f, 5.83f, -20.7f), new Vector3(0.62f, 0.42f, 0.56f)) },
        };

        static void ShootMemories()
        {
            var all = new List<Scene4>(Scenes);
            // 記憶の頭の、名を呼ぶ声
            for (var i = 0; i < 16; i++) all.Add(new Scene4 { name = "lead_" + (i + 1).ToString("00"), take = i, seconds = 9f, every = i < 2 || i == 6 ? 2 : 1000 });
            foreach (var s in all)
                if (Wanted(s.name))
                {
                    try { Remember(s); }
                    catch (Exception e) { log.AppendLine(s.name + " 失敗 " + e); }
                }
        }

        static void Remember(Scene4 s)
        {
            var d = OpenDive();
            var type = typeof(DiveDirector);
            var player = (PlayerController)Of(d, "player");
            var takes = (Transform[])Of(d, "takes");
            var roster = (DiveRoster)Of(d, "roster");
            var skies = (PlaceSky[])Of(d, "skies");
            var entry = roster[s.take];
            var take = takes[s.take];
            foreach (var m in take.GetComponentsInChildren<SkinnedMeshRenderer>(true)) m.forceMatrixRecalculationPerRender = true;
            foreach (var n in new[] { "body", "volume", "daze", "feet" }) Put(d, n, null);
            Put(d, "skies", new PlaceSky[0]);
            type.GetMethod("Awake", Any).Invoke(d, null);
            Put(d, "chain", new DiveChain(roster.Count, DiveIds.Listed, 8, new System.Random(1)));
            type.GetMethod("Shut", Any).Invoke(d, null);
            type.GetMethod("Play", Any).Invoke(d, new object[] { s.take, true });
            var motions = take.GetComponentsInChildren<PersonMotion>(true);
            foreach (var m in motions)
            {
                // 記憶の頭の声はもう頼まれているので、流し直した後に渡し直す
                var said = Of(m, "talkAsked");
                Enliven(m);
                Loosen(m, Array.IndexOf(Told, "-loose") < 0);
                m.Restart();
                m.Late();
                Put(m, "talkAsked", said);
            }
            var sky = skies[Array.IndexOf(DiveIds.Places, entry.place)];
            sky.Apply(null);
            var foot = player.transform;
            var at = player.Eye;
            at.localPosition = new Vector3(0f, entry.eyeHeight, 0.22f);
            player.EyeHeight = entry.eyeHeight;
            var steer = typeof(PlayerController).GetMethod("Steer", Any);
            var aim = typeof(PlayerController).GetMethod("Aim", Any);
            var step = type.GetMethod("Step", Any);
            var asked = s.who != null ? take.Find(s.who) : (Transform)Of(d, "caller");
            if (asked == null) { log.AppendLine(s.name + "\t声の主がいない"); return; }
            var who = asked.GetComponent<PersonMotion>();
            var attend = type.GetMethod("Attend", Any);
            var eyes = new StringBuilder("t\t行\tyaw\tpitch\t話す\t口\n");
            Action<Camera> tune = c =>
            {
                c.clearFlags = sky.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                c.backgroundColor = sky.flat;
            };
            var folder = Path.Combine(dir, s.name);
            Directory.CreateDirectory(folder);
            var rows = new StringBuilder(Header());
            var inside = new StringBuilder("こま\tt\t箱の中の頂点\n");
            var joined = take.GetComponentInChildren<HandInHand>(true);
            var link = new StringBuilder("こま\tt\t行\tつなぎ\t手のひらのずれ\t横\t前\t主x\t主z\t向き\n");
            int leg = 0;
            var free = 0f;
            float clock = 0f, since = 0f, wait = 0f;
            int seen = who.Ticks, made = 0, ticks = 0, line = 0;
            var talks = DiveEntry.Exchanges(entry.said);
            var walking = type.GetMethod("Walking", Any);
            var talkable = type.GetMethod("Talkable", Any);
            // 次の会話の相手を見ている秒。負なら、まだ立つ所を探していない
            var held = -1f;
            var stop = -1f;
            while (clock < 240f)
            {
                // 台詞は 1.6 秒で送る。撮り始めた後は talk の組だけ送る
                var press = false;
                wait += Dt;
                if (wait >= s.pace && (stop < 0f || s.talk)) { press = true; wait = 0f; }
                step.Invoke(d, new object[] { Dt, press });
                if (d.Spoken != line) { line = d.Spoken; since = 0f; } else since += Dt;
                if (stop < 0f && line >= s.line && since >= s.after)
                {
                    stop = clock + s.seconds;
                    if (s.near > 0f)
                    {
                        log.AppendLine(s.name + "\t" + Close(d, player, take, who.transform, s.near));
                        // 立つ所を変えたので、ここから追い直す。この後の目はゲームの追い方に任せる
                        Put(d, "attending", null);
                        attend.Invoke(d, new object[] { who.transform, 0f });
                    }
                }
                steer.Invoke(player, new object[] { Dt });
                if (stop >= 0f && s.path != null && player.CanMove && !player.MoveHeld)
                {
                    free += Dt;
                    if (free > 1.5f && leg < s.path.Length)
                    {
                        var goal = take.TransformPoint(s.path[leg]);
                        goal.y = foot.position.y;
                        foot.position = Vector3.MoveTowards(foot.position, goal, PlayerController.WalkSpeed * Dt);
                        var way = goal - foot.position;
                        if (way.sqrMagnitude < 1e-4f) leg++;
                        else player.Yaw = Mathf.MoveTowardsAngle(player.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, 180f * Dt);
                    }
                }
                Transform next = null;
                if (d.Talking || d.Leading) held = -1f;
                else if ((stop < 0f || s.path != null && leg >= s.path.Length && free > 1.5f) && line > 0 && d.Done < talks.Length)
                {
                    // 会話の切れ目。相手が歩き終えたら、次の会話を始められる所に立って相手の顔を見る
                    next = take.Find(talks[d.Done].partner);
                    if (held < 0f && !(bool)walking.Invoke(d, new object[] { next }) && Stand(d, player, take, talks[d.Done], next, talkable)) { held = 0f; wait = 0f; }
                    else if (held >= 0f) held += Dt;
                }
                if (next != null) Face(player, foot, at, next);
                else aim.Invoke(player, null);
                Physics.SyncTransforms();
                foreach (var m in motions) { m.Step(Dt); m.Late(); }
                if (joined != null) joined.LateUpdate();
                clock += Dt;
                if (stop >= 0f) eyes.AppendFormat(CultureInfo.InvariantCulture, "{0:0.000}\t{1}\t{2:0.000}\t{3:0.000}\t{4}\t{5:0.0}\n", clock, line, player.Yaw, player.Pitch, who.Speaking ? 1 : 0, Of(who, "talkOpen"));
                if (stop >= 0f && clock > stop) break;
                if (who.Ticks == seen) continue;
                seen = who.Ticks;
                if (stop < 0f) continue;
                rows.Append(Row(made, clock, who, take.position, line + (d.Talking ? "" : "-")));
                if (ticks++ % s.every == 0)
                {
                    var shot = (Texture2D)People("Look", at.position, at.rotation, false, 0f, tune);
                    File.WriteAllBytes(Path.Combine(folder, string.Format("eye_{0:000}.png", made)), shot.EncodeToPNG());
                    Object.DestroyImmediate(shot);
                    if (s.flank != s.flankTo)
                    {
                        shot = (Texture2D)People("Look", take.TransformPoint(s.flank), Quaternion.LookRotation(take.TransformVector(s.flankTo - s.flank)), false, 0f, tune);
                        File.WriteAllBytes(Path.Combine(folder, string.Format("side_{0:000}.png", made)), shot.EncodeToPNG());
                        Object.DestroyImmediate(shot);
                    }
                }
                if (joined != null) link.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.000}\t{2}\t{3:0.00}\t{4:0.000}\t{5:0.000}\t{6:0.000}\t{7:0.00}\t{8:0.00}\t{9:0}\n", made, clock, line, joined.Link, joined.Miss, joined.Offset.x, joined.Offset.z, foot.position.x - take.position.x, foot.position.z - take.position.z, joined.Heading);
                if (s.bar.size != Vector3.zero) inside.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1:0.000}\t{2}\n", made, clock, Within(who, take, s.bar));
                made++;
            }
            File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
            if (s.bar.size != Vector3.zero) File.WriteAllText(Path.Combine(folder, "inside.tsv"), inside.ToString());
            File.WriteAllText(Path.Combine(folder, "eyes.tsv"), eyes.ToString());
            if (joined != null) File.WriteAllText(Path.Combine(folder, "joined.tsv"), link.ToString());
            log.AppendFormat("{0}\t{1} こま\t行 {2}/{3}\t記憶の時計 {4:0.0} 秒\t{5} まで {6:0.00} m\n", s.name, made, line, entry.said.Length, clock, s.who, Vector3.Distance(at.position, who.Body.position + Vector3.up * 1.5f));
            foreach (var m in motions) m.Close();
        }

        /// <summary>体の皮の頂点のうち、箱の中に入っている数</summary>
        static int Within(PersonMotion who, Transform take, Bounds bar)
        {
            var count = 0;
            var mesh = new Mesh();
            foreach (var skin in who.Body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                skin.BakeMesh(mesh, true);
                var to = take.worldToLocalMatrix * skin.transform.localToWorldMatrix;
                foreach (var v in mesh.vertices) if (bar.Contains(to.MultiplyPoint3x4(v))) count++;
            }
            Object.DestroyImmediate(mesh);
            return count;
        }

        /// <summary>次の会話を始められる所を、行き先（<see cref="Take.Stop"/>）・主の通り道・相手のまわりの順に探して立つ</summary>
        static bool Stand(DiveDirector d, PlayerController player, Transform take, Exchange talk, Transform who, MethodInfo talkable)
        {
            var place = (Transform)Of(d, "place");
            var way = take.GetComponent<Take>();
            var spots = new List<Vector3> { player.transform.position };
            Action<Vector3, float> ring = (mid, wide) =>
            {
                for (var a = 0; a < 12; a++)
                {
                    RaycastHit hit;
                    var c = mid + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * wide;
                    if (Physics.Raycast(c + Vector3.up, Vector3.down, out hit, 1.6f) && hit.collider.GetComponent<Renderer>() != null) spots.Add(hit.point);
                }
            };
            Vector3 goal;
            if (talk.Cut && way.Stop(talk.stop, out goal))
                foreach (var wide in new[] { 0f, 0.5f, 1f }) ring(place.TransformPoint(goal), wide);
            var keys = Array.ConvertAll(way.Keys, k => place.TransformPoint(k.position));
            Array.Sort(keys, (a, b) => (a - who.position).sqrMagnitude.CompareTo((b - who.position).sqrMagnitude));
            spots.AddRange(keys);
            foreach (var wide in new[] { 1.2f, 1.8f, 2.6f }) ring(who.position, wide);
            var foot = player.transform;
            var hull = foot.GetComponent<CharacterController>();
            var back = foot.position;
            foreach (var spot in spots)
            {
                if (new Vector2(spot.x - who.position.x, spot.z - who.position.z).magnitude < 0.6f) continue;
                hull.enabled = false;
                foot.position = spot == back ? back : spot + Vector3.up * 0.06f;
                hull.enabled = true;
                Face(player, foot, player.Eye, who);
                Physics.SyncTransforms();
                if ((bool)talkable.Invoke(d, new object[] { who })) return true;
            }
            hull.enabled = false;
            foot.position = back;
            hull.enabled = true;
            return false;
        }

        /// <summary>相手の正面から順に左右へ回り、壁にも他の人にも隠れずに顔と胸が見える所へ立つ</summary>
        static string Close(DiveDirector d, PlayerController player, Transform take, Transform who, float near)
        {
            var blocking = typeof(DiveDirector).GetMethod("Blocking", Any);
            var foot = player.transform;
            var hull = foot.GetComponent<CharacterController>();
            var back = foot.position;
            var front = who.GetComponent<PersonMotion>().Body.eulerAngles.y;
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            foreach (var wide in new[] { near, near * 1.3f, near * 0.75f })
                for (var a = 0; a < 12; a++)
                {
                    var yaw = (a + 1) / 2 * 30f * (a % 2 == 0 ? 1f : -1f);
                    var c = who.position + Quaternion.Euler(0f, front + yaw, 0f) * Vector3.forward * wide;
                    RaycastHit hit;
                    hull.enabled = false;
                    var open = Physics.Raycast(c + Vector3.up, Vector3.down, out hit, 1.6f) && !Physics.CheckCapsule(hit.point + Vector3.up * 0.4f, hit.point + Vector3.up * 1.5f, 0.2f, ~0, QueryTriggerInteraction.Ignore);
                    if (open) foot.position = hit.point + Vector3.up * 0.06f;
                    hull.enabled = true;
                    if (!open) continue;
                    Face(player, foot, player.Eye, who);
                    var from = player.Eye.position;
                    if (blocking.Invoke(d, new object[] { from, face, who }) != null || blocking.Invoke(d, new object[] { from, chest, who }) != null) continue;
                    var crossed = false;
                    foreach (var p in take.GetComponent<Take>().People)
                    {
                        if (p == null || p == who || !p.gameObject.activeInHierarchy) continue;
                        Vector3 f, m, h;
                        DiveDirector.Aims(p, out f, out m, out h);
                        crossed |= DiveDirector.Crosses(from, chest, h, f, DiveDirector.BodyRadius);
                    }
                    if (!crossed) return string.Format(CultureInfo.InvariantCulture, "正面から {0:0} 度、{1:0.0} m に立つ", yaw, wide);
                }
            hull.enabled = false;
            foot.position = back;
            hull.enabled = true;
            return "近くに隠れずに見える所が無い";
        }

        /// <summary>体ごと相手の顔へ向け、目も顔へ向ける。下を見る角度の限りはゲームと同じ</summary>
        static void Face(PlayerController player, Transform foot, Transform at, Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var flat = face - at.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 1e-6f) foot.rotation = Quaternion.LookRotation(flat);
            Physics.SyncTransforms();
            var to = DiveDirector.Within(face - at.position, player.PitchDown);
            at.rotation = Quaternion.LookRotation(to);
            player.Pitch = -Mathf.Asin(to.normalized.y) * Mathf.Rad2Deg;
        }

        // ---- まだ移していない動き ---------------------------------------------------

        static readonly string[] Unused = { "Death", "HitRecieve", "HitRecieve_2", "Roll", "Run_Back", "Run_Left", "Run_Right", "Interact", "Wave", "Idle" };

        static void ShootSpares()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var two = new[] { Copy(takes, 12, "Mother"), Copy(takes, 15, "Husband") };
            Build();
            for (var i = 0; i < 2; i++)
            {
                var female = i == 0;
                var who = two[i];
                who.gameObject.SetActive(true);
                two[1 - i].gameObject.SetActive(false);
                who.transform.SetPositionAndRotation(Stage, Quaternion.identity);
                foreach (var name in Unused)
                {
                    var tag = name + (female ? "_woman" : "_man");
                    if (!Wanted(tag)) continue;
                    var setup = RocketboxRetarget.Memory(female);
                    AnimationClip source = null;
                    foreach (var o in AssetDatabase.LoadAllAssetRepresentationsAtPath(setup.SourceModel))
                        if (o is AnimationClip && o.name == "CharacterArmature|" + name) source = (AnimationClip)o;
                    if (source == null) { log.AppendLine(tag + "\t元の動きが無い"); continue; }
                    setup.Run = source;
                    var made = RocketboxRetarget.Retarget(setup, new StringBuilder());
                    var clip = made[made.Count - 1].Value;
                    var folder = Path.Combine(dir, tag);
                    Directory.CreateDirectory(folder);
                    var rows = new StringBuilder(Header());
                    var n = Mathf.Max(2, Mathf.RoundToInt(clip.length * PersonMotion.Fps) + 1);
                    var wide = name == "Death" || name == "Roll";
                    for (var f = 0; f < n; f++)
                    {
                        var t = Mathf.Min(clip.length, f / PersonMotion.Fps);
                        who.Body.SetPositionAndRotation(who.transform.TransformPoint(who.Seat), Quaternion.identity);
                        who.Sample(clip, t);
                        rows.Append(Row(f, t, who, Stage, ""));
                        Shoot(Side(0f, wide ? 1.3f : 1.1f), Path.Combine(folder, string.Format("side_{0:000}.png", f)));
                    }
                    File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
                    log.AppendFormat("{0}\t{1} こま\t{2:0.00} 秒\n", tag, n, clip.length);
                    foreach (var kv in made) Object.DestroyImmediate(kv.Value);
                }
            }
        }

        // ---- モーションキャプチャー ---------------------------------------------------

        /// <summary>
        /// 一度きりの動き（<see cref="PersonMotion.Act"/>）を歩きの途中で流して撮る。<c>-list</c> の一行に、名前・.anim のパス・体（woman・man）・
        /// 前後の歩く速さ（m/s）・撮る秒・hold（終わりの姿勢で止める時だけ）をタブで区切って書く
        /// </summary>
        static void ShootActs()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var two = new[] { Copy(takes, 12, "Mother"), Copy(takes, 15, "Husband") };
            foreach (var p in two) Put(p, "ladenBy", new Renderer[0]);
            Build();
            foreach (var line in File.ReadAllLines(Arg("-list", null)))
            {
                var w = line.Split('\t');
                if (w.Length < 5 || !Wanted(w[0])) continue;
                var who = two[w[2] == "woman" ? 0 : 1];
                foreach (var p in two) p.gameObject.SetActive(p == who);
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(w[1]);
                float pace = float.Parse(w[3], CultureInfo.InvariantCulture), seconds = float.Parse(w[4], CultureInfo.InvariantCulture);
                var hold = w.Length > 5 && w[5] == "hold";
                var root = who.transform;
                root.SetPositionAndRotation(Stage, Quaternion.identity);
                who.Watch(null);
                who.Restart();
                who.Late();
                LongSkirt.FollowAll(Dt);
                var folder = Path.Combine(dir, w[0]);
                Directory.CreateDirectory(folder);
                var rows = new StringBuilder(Header());
                var seen = who.Ticks;
                var made = 0;
                var acted = false;
                for (var t = 0f; t < seconds; t += Dt)
                {
                    if (!acted && t >= 1.5f) { acted = true; who.Act(clip, 2, 3, hold); }
                    if (!who.Acting) root.position += root.forward * (pace * Dt);
                    who.Step(Dt);
                    who.Late();
                    LongSkirt.FollowAll(Dt);
                    if (who.Ticks == seen) continue;
                    seen = who.Ticks;
                    if (t < 1f) continue;
                    rows.Append(Row(made, t, who, Stage, who.Acting ? "act" : ""));
                    // 腰が画面の真ん中に来るよう追う。根が腰の下に居るかは、足元の線で見る
                    Shoot(Side(root.position.z - Stage.z, 1.1f), Path.Combine(folder, string.Format("side_{0:000}.png", made)));
                    made++;
                }
                File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
                who.Close();
            }

            // 15 人が同時に流した時の、一こまの重さ
            var crowd = new List<PersonMotion>();
            two[0].gameObject.SetActive(true);
            for (var i = 0; i < 15; i++) crowd.Add(Object.Instantiate(two[0].gameObject).GetComponent<PersonMotion>());
            var act = AssetDatabase.LoadAssetAtPath<AnimationClip>(File.ReadAllLines(Arg("-list", null))[0].Split('\t')[1]);
            foreach (var p in crowd) { p.Restart(); p.Late(); }
            Func<bool, double> time = moves =>
            {
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (var k = 0; k < 24; k++)
                    foreach (var p in crowd)
                    {
                        if (moves) p.transform.position += Vector3.forward * 0.1f;
                        p.Step(PersonMotion.Tick);
                        p.Late();
                    }
                return watch.Elapsed.TotalMilliseconds / 24;
            };
            time(true);
            var walks = time(true);
            var start = System.Diagnostics.Stopwatch.StartNew();
            foreach (var p in crowd) p.Act(act);
            var begun = start.Elapsed.TotalMilliseconds;
            log.AppendFormat(CultureInfo.InvariantCulture, "15人の一こま: 歩き {0:0.00} ms、一度きりの動き {1:0.00} ms。流し始め {2:0.00} ms\n", walks, time(false), begun);
        }

        /// <summary>
        /// <c>-list</c> の表の動きを移して撮る。一行に、名前・種類（Walk・Run・Stand・Once）・区間の並び（<see cref="BvhMotion.Convert"/>）・体（woman・man）・手の固定（無ければ省く）をタブで区切って書く。
        /// BVH は <c>-bvh</c> のフォルダから読む。種類が Now の行は今の動き
        /// 歩きと走りは自然な速さで流す。ほかは動きの中の移動を残したまま、腰を追って撮る。
        /// <c>-save フォルダ</c> があれば動きをアセットに書く
        /// </summary>
        static void ShootMocap()
        {
            var list = File.ReadAllLines(Arg("-list", null));
            var save = Arg("-save", null);
            var bvh = Arg("-bvh", null);
            var takes = (Transform[])Of(OpenDive(), "takes");
            var two = new[] { Copy(takes, 12, "Mother"), Copy(takes, 15, "Husband") };
            // 手に提げた物があると、その腕の振りが小さくなる。動きを比べるので外す
            foreach (var p in two)
            {
                Put(p, "ladenBy", new Renderer[0]);
                foreach (var held in (Transform[])Of(p, "carried")) if (held != null) held.gameObject.SetActive(false);
            }
            Build();
            foreach (var line in list)
            {
                var w = line.Split('\t');
                if (w.Length < 4 || line.StartsWith("#", StringComparison.Ordinal) || !Wanted(w[0])) continue;
                if (w[1].StartsWith("Pair", StringComparison.Ordinal)) { Pair(w, two, bvh, save); continue; }
                var female = w[3] == "woman";
                var who = two[female ? 0 : 1];
                who.gameObject.SetActive(true);
                two[female ? 1 : 0].gameObject.SetActive(false);
                if (w[1] == "Now")
                {
                    // 今の動き。名前が run で始まれば走り
                    var runs = w[0].StartsWith("run", StringComparison.Ordinal);
                    var pace = runs ? Mathf.Max(who.Natural * 1.9f, who.RunStride * 1.25f) : who.Natural;
                    Gone(w[0], who, runs ? who.RunStride : who.Strides[who.Strides.Length - 1], pace, runs);
                    continue;
                }
                if (w[1] == "Clip") { Play(w, who); continue; }
                var kind = (BvhMotion.Kind)Enum.Parse(typeof(BvhMotion.Kind), w[1]);
                BvhMotion.Result made;
                try
                {
                    made = BvhMotion.Convert(w[2], bvh, female ? RocketboxPerson.Adult14.Model : RocketboxRetarget.MaleTarget, kind, w[0], w.Length > 4 ? w[4] : "");
                }
                catch (Exception e) { log.AppendLine(w[0] + "\t失敗\t" + e); continue; }
                var size = 0L;
                if (save != null)
                {
                    BvhMotion.Save(made, kind, save);
                    size = new FileInfo(save + "/" + w[0] + ".anim").Length;
                }
                log.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0.00}-{3:0.00}\t長さ {4:0.00}\t一周期の進み {5:0.00}\t輪の差 平均{6:0.0} 最大{7:0.0} {8} 腰{9:0.000}\t比 {10:0.000}\t下げ {11:0.000}\t届かない {12:0.000}\t{13} KB\t顔を下げる {14:0.0}\t腰を戻す {15:0.000}\t床 {16:0.000} {17:0.000} 止まるこま {18} {19}\t膝を伸ばす {20:0.000}\tつなぎ {21}\t足の間 +{22:0.000} つま先 +{23:0.0} +{24:0.0}\n",
                    w[0], kind, made.From, made.To, made.Clip.length, made.Stride, made.SeamMean, made.SeamMost, made.SeamBone, made.SeamHeight, made.Scale, made.Drop, made.Miss, size / 1024, made.Nod, made.Back, made.Floor.x, made.Floor.y, made.Stops.x, made.Stops.y, made.Raise, string.Join(",", made.Joins), made.Parted.x, made.Parted.y, made.Parted.z);
                if (kind == BvhMotion.Kind.Walk || kind == BvhMotion.Kind.Run)
                {
                    var stride = made.Stride * who.Body.lossyScale.y;
                    var speed = stride / made.Clip.length;
                    var run = kind == BvhMotion.Kind.Run;
                    var before = new[] { Of(who, "walk"), Of(who, "run"), Of(who, "strides"), Of(who, "runStride") };
                    Put(who, run ? "run" : "walk", made.Clip);
                    if (run) Put(who, "runStride", stride);
                    else Put(who, "strides", Array.ConvertAll(PersonMotion.Reaches, r => stride * r));
                    Gone(w[0], who, stride, speed, run);
                    if (w.Length > 5 && w[5] == "toward") Toward(w[0], who, made.Clip, stride);
                    Put(who, "walk", before[0]);
                    Put(who, "run", before[1]);
                    Put(who, "strides", before[2]);
                    Put(who, "runStride", before[3]);
                    continue;
                }
                var folder = Path.Combine(dir, w[0]);
                Directory.CreateDirectory(folder);
                var rows = new StringBuilder(Header());
                who.transform.SetPositionAndRotation(Stage, Quaternion.identity);
                var frames = Mathf.RoundToInt(made.Clip.length * PersonMotion.Fps) + 1;
                var eye = w.Length > 5 ? Beside(w[5], who, made.Clip) : null;
                for (var f = 0; f < frames; f++)
                {
                    var t = Mathf.Min(made.Clip.length, f / PersonMotion.Fps);
                    who.Body.SetPositionAndRotation(who.transform.TransformPoint(who.Seat), Quaternion.identity);
                    who.Sample(made.Clip, t);
                    rows.Append(Row(f, t, who, Stage, ""));
                    var hips = who.Body.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Hips).position - Stage;
                    var side = Side(hips.z, 1.2f);
                    side.at.x += hips.x;
                    Shoot(side, Path.Combine(folder, string.Format("side_{0:000}.png", f)));
                    if (eye != null) Shoot(eye, Path.Combine(folder, string.Format("eye_{0:000}.png", f)));
                }
                File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
            }
        }

        /// <summary>
        /// 保存してある動き（<see cref="MocapTable"/> の名前）を、<see cref="PersonMotion"/> を通さずに流して撮る。輪は二周分、体を進めながら撮る。
        /// 一行に、名前・Clip・動きの名前・体・足の IK（ik か空）
        /// </summary>
        static void Play(string[] w, PersonMotion who)
        {
            var row = AssetDatabase.LoadAssetAtPath<MocapTable>("Assets/Animation/Humanoid/Mocap/MocapTable.asset").Of(w[2]);
            var folder = Path.Combine(dir, w[0]);
            Directory.CreateDirectory(folder);
            var rows = new StringBuilder(Header());
            who.Close();
            who.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            var animator = who.Body.GetComponentInChildren<Animator>(true);
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var graph = PlayableGraph.Create("Clip");
            graph.SetTimeUpdateMode(DirectorUpdateMode.Manual);
            var clip = AnimationClipPlayable.Create(graph, row.clip);
            clip.SetApplyFootIK(w.Length > 4 && w[4] == "ik");
            AnimationPlayableOutput.Create(graph, "Clip", animator).SetSourcePlayable(clip);
            var scale = row.Scale(animator);
            var length = row.Length * (row.loop ? 2f : 1f);
            var frames = Mathf.RoundToInt(length * PersonMotion.Fps) + 1;
            for (var f = 0; f < frames; f++)
            {
                var t = Mathf.Min(length, f / PersonMotion.Fps);
                var gone = row.loop ? row.stride * scale * t / row.Length : 0f;
                who.Body.SetPositionAndRotation(who.transform.TransformPoint(who.Seat) + Vector3.forward * gone, Quaternion.identity);
                clip.SetTime(row.loop ? Mathf.Repeat(t, row.Length) : t);
                graph.Evaluate();
                rows.Append(Row(f, t, who, Stage, ""));
                var hips = animator.GetBoneTransform(HumanBodyBones.Hips).position - Stage;
                var side = Side(hips.z, 1.2f);
                side.at.x += hips.x;
                Shoot(side, Path.Combine(folder, string.Format("side_{0:000}.png", f)));
            }
            graph.Destroy();
            File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
        }

        /// <summary>
        /// 二人の動きを移して並べて撮る。一行に、名前・種類（PairOnce・PairRun・PairWalk）・区間の並びを二人分（| で区切る）・体を二人分（man|woman）・
        /// 手の合わせ方・主の目・二人目の立つ所（「横,前,向き」。省けば録画のとおり）をタブで区切って書く
        /// </summary>
        static void Pair(string[] w, PersonMotion[] two, string bvh, string save)
        {
            var kind = (BvhMotion.Kind)Enum.Parse(typeof(BvhMotion.Kind), w[1].Substring(4));
            var bodies = w[3].Split('|');
            var names = new[] { w[0] + "_a", w[0] + "_b" };
            BvhMotion.Result[] made;
            try
            {
                made = BvhMotion.ConvertPair(w[2].Split('|'), bvh, Array.ConvertAll(bodies, b => b == "woman" ? RocketboxPerson.Adult14.Model : RocketboxRetarget.MaleTarget),
                    kind, names, w.Length > 4 ? w[4] : "", w.Length > 6 ? w[6] : "");
            }
            catch (Exception e) { log.AppendLine(w[0] + "\t失敗\t" + e); return; }
            if (save != null)
                foreach (var one in made) BvhMotion.Save(one, kind, save);
            log.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t長さ {2:0.00}\t二人目 横 {3:0.00} 前 {4:0.00} 向き {5:0}\t手の届かない {6:0.000}\t一周期の進み {7:0.00} {8:0.00}\tつなぎ {9}\n",
                w[0], kind, made[0].Clip.length, made[1].Offset.x, made[1].Offset.z, made[1].Yaw, made[0].Gap, made[0].Stride, made[1].Stride, string.Join(",", made[0].Joins));
            var folder = Path.Combine(dir, w[0]);
            Directory.CreateDirectory(folder);
            foreach (var p in two) p.gameObject.SetActive(false);
            var cast = Array.ConvertAll(bodies, b => Object.Instantiate(two[b == "woman" ? 0 : 1].gameObject).GetComponent<PersonMotion>());
            // 複製には引き継がれない。無いと、前に写した形のまま写る
            foreach (var p in cast)
                foreach (var s in p.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
            var rows = new[] { new StringBuilder(Header()), new StringBuilder(Header()) };
            var length = made[0].Clip.length;
            var cycles = kind == BvhMotion.Kind.Once ? 1 : 2;
            var frames = Mathf.RoundToInt(length * cycles * PersonMotion.Fps) + 1;
            View eye = null;
            Action<float> place = t =>
            {
                for (var i = 0; i < 2; i++)
                {
                    var size = cast[0].Body.lossyScale.y;
                    var gone = kind == BvhMotion.Kind.Once ? 0f : t / length * made[0].Stride * size;
                    var turn = Quaternion.Euler(0f, i == 0 ? 0f : made[1].Yaw, 0f);
                    var root = cast[i].transform;
                    root.gameObject.SetActive(true);
                    root.SetPositionAndRotation(Stage + (i == 0 ? Vector3.zero : made[1].Offset * size) + Vector3.forward * gone, turn);
                    cast[i].Body.SetPositionAndRotation(root.TransformPoint(cast[i].Seat), turn);
                    cast[i].Sample(made[i].Clip, kind == BvhMotion.Kind.Once ? Mathf.Min(t, length) : Mathf.Repeat(t, length));
                }
            };
            Func<Vector3> between = () =>
            {
                var sum = Vector3.zero;
                foreach (var p in cast) sum += p.Body.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Hips).position - Stage;
                sum *= 0.5f;
                sum.y = 0f;
                return sum;
            };
            if (w.Length > 5 && w[5].Length > 0)
            {
                var q = w[5].Split(':', '@');
                place(q.Length > 2 ? float.Parse(q[2], CultureInfo.InvariantCulture) : length);
                var mid = between();
                var at = mid + (q[0] == "behind" ? Vector3.back : q[0] == "front" ? Vector3.forward : q[0] == "left" ? Vector3.left : Vector3.right) * float.Parse(q[1], CultureInfo.InvariantCulture) + Vector3.up * 1.5f;
                eye = new View { name = "eye", at = at, turn = Quaternion.LookRotation(mid + Vector3.up * 1.05f - at), game = true };
            }
            for (var f = 0; f < frames; f++)
            {
                var t = f / PersonMotion.Fps;
                place(t);
                for (var i = 0; i < 2; i++) rows[i].Append(Row(f, t, cast[i], Stage, ""));
                Shoot(Side(between().z, 1.2f), Path.Combine(folder, string.Format("side_{0:000}.png", f)));
                if (eye != null) Shoot(eye, Path.Combine(folder, string.Format("eye_{0:000}.png", f)));
            }
            for (var i = 0; i < 2; i++) File.WriteAllText(Path.Combine(folder, "bones_" + "ab"[i] + ".tsv"), rows[i].ToString());
            foreach (var p in cast) Object.DestroyImmediate(p.gameObject);
        }

        /// <summary>
        /// 一度きりの動きを、人から決まった距離に立つ主の目の高さから見る。<c>behind:1.5@1.8</c> のように、向き（behind・front・left・right）、
        /// 距離（m）、その距離に居る時の秒（省けば終わり）を書く。カメラは動かさない
        /// </summary>
        static View Beside(string spec, PersonMotion who, AnimationClip clip)
        {
            var w = spec.Split(':', '@');
            who.Body.SetPositionAndRotation(who.transform.TransformPoint(who.Seat), Quaternion.identity);
            who.Sample(clip, w.Length > 2 ? float.Parse(w[2], CultureInfo.InvariantCulture) : clip.length);
            var hips = who.Body.GetComponentInChildren<Animator>(true).GetBoneTransform(HumanBodyBones.Hips).position - Stage;
            hips.y = 0f;
            var way = w[0] == "behind" ? Vector3.back : w[0] == "front" ? Vector3.forward : w[0] == "left" ? Vector3.left : Vector3.right;
            var at = hips + way * float.Parse(w[1], CultureInfo.InvariantCulture) + Vector3.up * 1.5f;
            return new View { name = "eye", at = at, turn = Quaternion.LookRotation(hips + Vector3.up * 1.15f - at), game = true };
        }

        /// <summary>立っている主へ正面から走ってきて、0.55 m 横を抜けるまで。カメラは動かさない</summary>
        static void Toward(string name, PersonMotion who, AnimationClip clip, float stride)
        {
            var eye = new View { name = "toward", at = new Vector3(0f, 1.5f, 0f), turn = Quaternion.LookRotation(new Vector3(0f, -0.08f, -1f)), game = true };
            var pace = stride / clip.length;
            var f = 0;
            for (var z = -7f; z < 0.3f; z += pace * PersonMotion.Tick, f++)
            {
                who.transform.SetPositionAndRotation(Stage + new Vector3(0.55f, 0f, z), Quaternion.identity);
                who.Body.SetPositionAndRotation(who.transform.TransformPoint(who.Seat), Quaternion.identity);
                who.Sample(clip, Mathf.Repeat(f * PersonMotion.Tick, clip.length));
                Shoot(eye, Path.Combine(Path.Combine(dir, name), string.Format("toward_{0:000}.png", f)));
            }
            who.transform.SetPositionAndRotation(Stage, Quaternion.identity);
        }

        /// <summary>同じ速さで一周期を、真横・正面・ゲームの見え方で撮る。カメラは人を追う</summary>
        static void Gone(string name, PersonMotion who, float stride, float speed, bool run)
        {
            var n = Cycle(stride, speed);
            var half = run ? 1.2f : 1.1f;
            Record(name, who, Steady(speed), 3f, n, 1, null, Side(0f, half).Following(), Front(0f, half).Following(), Eye(0f).Following());
        }

        /// <summary>3 m 離れた斜め前の目の高さから、ゲームの見え方で撮る</summary>
        static View Eye(float z)
        {
            var at = new Vector3(1.5f, 1.55f, z + 2.6f);
            return new View { name = "eye", at = at, turn = Quaternion.LookRotation(new Vector3(0f, 1.0f, z) - at), game = true };
        }
    }
}
