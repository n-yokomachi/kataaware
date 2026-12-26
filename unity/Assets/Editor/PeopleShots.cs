using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using HalfAware.EditorTools.Rocketbox;
using HalfAware.EditorTools.Study;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 人物の見た目を、毎回同じ画角と姿勢で撮る。人物に手を入れる前と後の絵を並べるために使う。
    ///
    /// エディタを batchmode で起動し、-executeMethod HalfAware.EditorTools.PeopleShots.Batch で呼ぶ。
    /// -shots にフォルダ、-only に撮る組の名前（カンマ区切り。前方一致）を渡す。
    /// -against に前に撮ったフォルダを渡すと、同じ名前の絵を左に前、右に今で並べた pair_&lt;名前&gt;.png も書く。
    ///
    /// どの絵も 2 通りで撮る。game は <see cref="TitleShots.Game"/> と同じ見え方（960×540、中は 320×180、Ps1 のパスあり）、
    /// detail は同じ画角で Ps1 を素通しにして render scale 1、1920×1080。
    ///
    /// **シーンは保存しない。** Ps1.mat と URP のアセットの値は一枚撮るごとに元へ戻す
    /// </summary>
    public static partial class PeopleShots
    {
        const BindingFlags Hid = BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static;
        const float Dt = 1f / 30f;
        const int Frames = 8;

        static string dir;
        static string against;
        static readonly StringBuilder log = new StringBuilder();

        // ---- 入口 --------------------------------------------------------------

        public static void Batch()
        {
            var args = Environment.GetCommandLineArgs();
            string only = null;
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-shots") dir = args[i + 1];
                if (args[i] == "-only") only = args[i + 1];
                if (args[i] == "-against") against = args[i + 1];
            }
            if (string.IsNullOrEmpty(dir)) throw new ArgumentException("-shots <フォルダ> が無い");
            Run(dir, only);
        }

        public static void Run(string folder, string only)
        {
            dir = folder;
            Directory.CreateDirectory(dir);
            log.Length = 0;
            var picks = string.IsNullOrEmpty(only) ? null : only.Split(',');
            var async = ShaderUtil.allowAsyncCompilation;
            var filter = Shader.GetGlobalFloat(ScreenFilter.GlobalName);
            var failed = 0;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                SaveStore.Box = new MemoryBox();
                Shader.SetGlobalFloat(ScreenFilter.GlobalName, 0f);
                foreach (var job in Jobs())
                {
                    if (picks != null && !Array.Exists(picks, p => job.Key.StartsWith(p.Trim(), StringComparison.Ordinal))) continue;
                    var from = EditorApplication.timeSinceStartup;
                    try
                    {
                        Daze();
                        job.Value();
                        Say(string.Format("[済] {0}（{1:0} 秒）", job.Key, EditorApplication.timeSinceStartup - from));
                    }
                    catch (Exception e)
                    {
                        failed++;
                        Say("[失敗] " + job.Key + ": " + e);
                    }
                    finally
                    {
                        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                        EditorUtility.UnloadUnusedAssetsImmediate();
                    }
                }
            }
            finally
            {
                SaveStore.Box = null;
                ShaderUtil.allowAsyncCompilation = async;
                Shader.SetGlobalFloat(ScreenFilter.GlobalName, filter);
                Say("失敗した組 " + failed);
                File.WriteAllText(Path.Combine(dir, "shots.log"), log.ToString());
            }
        }

        static IEnumerable<KeyValuePair<string, Action>> Jobs()
        {
            foreach (var s in Subjects())
            {
                var who = s;
                yield return Job(who.name, () => Sheet(who));
            }
            yield return Job("B1_room", Room);
            yield return Job("B2_unplug", Unplug);
            yield return Job("B2_plug", Plug);
            yield return Job("B3_alley", Alley);
            yield return Job("B4_dive", Dive);
            yield return Job("B5_rest", () => Smoke("rest", BuildRest.ScenePath, typeof(RestDirector)));
            yield return Job("B5_notice", () => Smoke("notice", BuildNotice.ScenePath, typeof(NoticeDirector)));
            yield return Job("B6_garden", () => Garden(false));
            yield return Job("B7_drive", Drive);
            yield return Job("B8_reunion", () => Reunion(false));
            yield return Job("B9_ending", Ending);
            yield return Job("F_follow_garden", () => Followed(true));
            yield return Job("F_follow_reunion", () => Followed(false));
            yield return Job("C_protagonist", ProtagonistMotion);
            yield return Job("C_dive", DiveMotion);
            yield return Job("C_stance", Stances);
            yield return Job("C_armchair", Armchairs);
            yield return Job("C_settle", Settles);
            yield return Job("D_stats", Stats);
            yield return Job("E_blink_twin", () => Reunion(true));
            yield return Job("E_blink_woman", () => Garden(true));
            foreach (var id in new[] { "Mei", "Hanna", "Albert", "Sofia", "Emily", "Mark", "Linda", "Lee", "Giorgio", "Rosa", "Lucas", "Priya", "Daniel", "Aisha", "Mateo", "Elena" })
            {
                var want = id;
                yield return Job("E_blink_" + want, () => BlinkSheet(want, () => DiveMember(want)));
            }
            for (var i = 0; i < 3; i++)
            {
                var at = i;
                yield return Job("E_blink_buyer" + "ABC"[i], () => BlinkSheet("buyer" + "ABC"[at], () => Buyer(at)));
            }
        }

        static KeyValuePair<string, Action> Job(string name, Action act) { return new KeyValuePair<string, Action>(name, act); }

        static void Say(string line)
        {
            log.AppendLine(line);
            Debug.Log("PeopleShots: " + line);
        }

        static void Daze()
        {
            Shader.SetGlobalFloat("_DazeBlur", 0f);
            Shader.SetGlobalFloat("_DazeWobble", 0f);
        }

        // ---- 撮る ---------------------------------------------------------------

        /// <summary>detail の間だけ、Ps1 のパスを素通しにして render scale を 1 にする</summary>
        sealed class Quality : IDisposable
        {
            readonly UniversalRenderPipelineAsset asset = UniversalRenderPipeline.asset;
            readonly Material ps1 = AssetDatabase.LoadAssetAtPath<Material>(BuildScreenFilter.Ps1Path);
            readonly float scale, amount;
            readonly bool detail;

            public Quality(bool detail)
            {
                this.detail = detail;
                if (asset == null || ps1 == null) throw new InvalidOperationException("URP のアセットか Ps1.mat が無い");
                scale = asset.renderScale;
                amount = ps1.GetFloat("_Amount");
                if (!detail) return;
                asset.renderScale = 1f;
                ps1.SetFloat("_Amount", 0f);
            }

            public void Dispose()
            {
                if (!detail) return;
                asset.renderScale = scale;
                ps1.SetFloat("_Amount", amount);
            }
        }

        /// <summary>続けて撮った二枚が同じになるまで撮り直す（<see cref="TitleShots.Steady"/> の大きさを選べる形）</summary>
        static Texture2D Frame(Camera cam, bool detail)
        {
            using (new Quality(detail))
            {
                int w = detail ? 1920 : 960, h = detail ? 1080 : 540;
                var shot = CheckDiveSky.Grab(cam, w, h);
                for (var i = 0; i < 4; i++)
                {
                    var again = CheckDiveSky.Grab(cam, w, h);
                    var same = CheckDiveSky.Diff(shot, again).y == 0f;
                    Object.DestroyImmediate(shot);
                    shot = again;
                    if (same) break;
                }
                return shot;
            }
        }

        static void Save(Texture2D shot, string name)
        {
            CheckDiveSky.Save(shot, Path.Combine(dir, name + ".png"));
            var before = string.IsNullOrEmpty(against) ? null : Path.Combine(against, name + ".png");
            if (before != null && File.Exists(before))
            {
                var old = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                old.LoadImage(File.ReadAllBytes(before));
                var pair = FilterShots.Side(old, shot, 8);
                CheckDiveSky.Save(pair, Path.Combine(dir, "pair_" + name + ".png"));
                Object.DestroyImmediate(old);
                Object.DestroyImmediate(pair);
            }
            Object.DestroyImmediate(shot);
        }

        /// <summary>シーンのカメラの写しで、eye から turn の向きに game と detail を撮る。fov が 0 ならシーンのカメラの画角</summary>
        static void Pair(string name, Vector3 eye, Quaternion turn, float fov = 0f, Action<Camera> tune = null, Action before = null)
        {
            foreach (var detail in new[] { false, true })
            {
                if (before != null) before();
                Save(Look(eye, turn, detail, fov, tune), name + (detail ? "_detail" : "_game"));
            }
        }

        static Texture2D Look(Vector3 eye, Quaternion turn, bool detail, float fov = 0f, Action<Camera> tune = null)
        {
            var main = TitleShots.Main();
            if (main == null) throw new InvalidOperationException("Player/Main Camera が無い");
            var go = new GameObject("PeopleShotsEye") { hideFlags = HideFlags.HideAndDontSave };
            try
            {
                var cam = go.AddComponent<Camera>();
                cam.enabled = false;
                cam.CopyFrom(main);
                cam.enabled = false;
                cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
                if (fov > 0f) cam.fieldOfView = fov;
                go.transform.SetPositionAndRotation(eye, turn);
                if (tune != null) tune(cam);
                return Frame(cam, detail);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>いまの主人公の目から撮る</summary>
        static void FromEye(string name, float fov = 0f, Action before = null)
        {
            var t = TitleShots.Main().transform;
            Pair(name, t.position, t.rotation, fov, null, before);
        }

        static Quaternion Toward(Vector3 from, Vector3 to) { return Quaternion.LookRotation(to - from, Vector3.up); }

        /// <summary>主人公の目を target へ向ける。首と見下ろしはゲームで向けられる範囲に収める</summary>
        static void Turn(PlayerController player, Vector3 target, float limit)
        {
            var eye = player.Eye.position;
            var d = target - eye;
            var yaw = Mathf.DeltaAngle(player.transform.eulerAngles.y, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
            var pitch = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
            player.PlaceAt(player.transform.position, player.transform.eulerAngles.y, limit, Mathf.Clamp(yaw, -limit, limit), PlayerController.ClampPitch(pitch), player.EyeHeight);
        }

        static Texture2D Crop(Texture2D src, int w)
        {
            var h = src.height;
            var x = (src.width - w) / 2;
            var to = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            to.SetPixels(src.GetPixels(x, 0, w, h));
            to.Apply();
            Object.DestroyImmediate(src);
            return to;
        }

        /// <summary>高さの同じ絵を行ごとに横へ並べる。渡した絵は捨てる</summary>
        static Texture2D Join(params List<Texture2D>[] rows)
        {
            int w = 0, h = 0;
            foreach (var row in rows)
            {
                var n = 0;
                foreach (var t in row) n += t.width;
                w = Mathf.Max(w, n);
                h += row[0].height;
            }
            var to = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            var blank = new Color32[w * h];
            for (var i = 0; i < blank.Length; i++) blank[i] = new Color32(20, 20, 22, 255);
            to.SetPixels32(blank);
            var y = h;
            foreach (var row in rows)
            {
                y -= row[0].height;
                var x = 0;
                foreach (var t in row)
                {
                    to.SetPixels32(x, y, t.width, t.height, t.GetPixels32());
                    x += t.width;
                    Object.DestroyImmediate(t);
                }
            }
            to.Apply();
            return to;
        }

        // ---- A. 人物ごとの一覧 -----------------------------------------------------

        sealed class Subject
        {
            public string name;
            public Func<GameObject> make;
            /// <summary>背面・横・斜めの顔・両手まで撮る</summary>
            public bool full;
        }

        static IEnumerable<Subject> Subjects()
        {
            yield return new Subject { name = "A_protagonist", full = true, make = () => Protagonist(false) };
            yield return new Subject { name = "A_protagonist_jacket", full = true, make = () => Protagonist(true) };
            yield return new Subject { name = "A_twin", full = true, make = Twin };
            yield return new Subject { name = "A_woman", full = true, make = Woman };
            var n = 0;
            foreach (var m in RocketboxMemory.All)
            {
                var who = m;
                n++;
                yield return new Subject { name = string.Format("A_dive{0:00}_{1}", n, who.Id), make = () => DivePerson(who) };
            }
            for (var i = 0; i < 3; i++)
            {
                var k = i;
                yield return new Subject { name = "A_buyer" + "ABC"[i], make = () => Buyer(k) };
            }
        }

        static GameObject Protagonist(bool jacket)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var her = BuildRocketboxProtagonist.Build(null, false);
            var garment = her.GetComponentInChildren<Garment>(true);
            if (garment != null) garment.Worn = jacket;
            else if (jacket) throw new InvalidOperationException("ジャケットが無い");
            RocketboxStudy.SampleHuman(her, Human("Idle"), 0f);
            return her;
        }

        static AnimationClip Human(string name)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(RocketboxRetarget.OutDir + "/" + name + ".anim");
            if (clip == null) throw new InvalidOperationException("動きが無い: " + name);
            return clip;
        }

        /// <summary>シーンを開いて人を写し、空のシーンへ移す。元のシーンは閉じる</summary>
        static GameObject TakeFrom(string scenePath, Func<GameObject> find)
        {
            var from = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var src = find();
            if (src == null) throw new InvalidOperationException(scenePath + " に人が無い");
            var copy = Object.Instantiate(src);
            var stage = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.MoveGameObjectToScene(copy, stage);
            SceneManager.SetActiveScene(stage);
            EditorSceneManager.CloseScene(from, true);
            foreach (var m in copy.GetComponentsInChildren<Mover>(true)) Object.DestroyImmediate(m);
            foreach (var l in copy.GetComponentsInChildren<Light>(true)) l.enabled = false;
            copy.SetActive(true);
            var motion = copy.GetComponent<PersonMotion>();
            if (motion != null)
            {
                motion.Watch(null);
                motion.Still();
            }
            return copy;
        }

        static T Wired<T>(Object director, string field) where T : Object
        {
            var p = new SerializedObject(director).FindProperty(field);
            if (p == null) throw new InvalidOperationException(director.GetType().Name + " に " + field + " が無い");
            return (T)p.objectReferenceValue;
        }

        static T One<T>() where T : Object
        {
            var o = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            if (o == null) throw new InvalidOperationException(typeof(T).Name + " がシーンに無い");
            return o;
        }

        static GameObject Twin()
        {
            return TakeFrom(BuildVillage.ScenePath, () => Wired<PersonMotion>(One<ReunionDirector>(), "twin").gameObject);
        }

        static GameObject Woman()
        {
            return TakeFrom(BuildVillage.ScenePath, () => Wired<PersonMotion>(One<GardenMemoryDirector>(), "womanMotion").gameObject);
        }

        static GameObject Buyer(int i)
        {
            var it = TakeFrom(AlleyScene(), () => (GameObject)new SerializedObject(One<AlleyDirector>()).FindProperty("buyers").GetArrayElementAtIndex(i).objectReferenceValue);
            it.GetComponent<BuyerWalk>().Preview(-1f);
            return it;
        }

        const string AlleyPath = "Assets/Scenes/Alley.unity";
        /// <summary>撮影に使う路地裏の写し。リポジトリに入らないフォルダに置く</summary>
        const string AlleyCopy = "Assets/Models/generated/alley/PeopleShotsAlley.unity";

        /// <summary>
        /// 写しを作り直すか。写しが無いか、元のシーン、または "Assets/Editor" 直下の組み立てのコード（builders の形）の更新時刻が写しより新しければ true。
        /// 写しは git の対象外なので差分に出ない。古い写しを撮り続けないため
        /// </summary>
        static bool Stale(string copy, string scene, string builders)
        {
            if (!File.Exists(copy)) return true;
            var made = File.GetLastWriteTimeUtc(copy);
            if (File.GetLastWriteTimeUtc(scene) > made) return true;
            foreach (var code in Directory.GetFiles("Assets/Editor", builders))
                if (File.GetLastWriteTimeUtc(code) > made) return true;
            return false;
        }

        /// <summary>
        /// 路地裏のシーン。clone した先では、組み立てが作り直すメッシュとマテリアルの GUID が、リポジトリのシーンの参照と一致しない。
        /// そのまま開くと人も建物もマテリアルとメッシュが外れるので、組み直した写しを作ってそれを撮る。
        /// 写しは、元のシーンか組み立てのコードが写しより新しければ作り直す。リポジトリのシーンは保存しない
        /// </summary>
        static string AlleyScene()
        {
            if (!Stale(AlleyCopy, AlleyPath, "BuildAlley*.cs")) return AlleyCopy;
            var scene = EditorSceneManager.OpenScene(AlleyPath, OpenSceneMode.Single);
            BuildAlley.BuildMenu();
            if (!EditorSceneManager.SaveScene(scene, AlleyCopy, true)) throw new InvalidOperationException("路地裏の写しを保存できない");
            // 組み立てが元のシーンやほかのファイルを書いた直後でも、次の回に古いと判定されないようにする
            File.SetLastWriteTimeUtc(AlleyCopy, DateTime.UtcNow);
            return AlleyCopy;
        }

        /// <summary>撮影に使う場面 4 の写し。リポジトリに入らないフォルダに置く</summary>
        const string DiveCopy = "Assets/Models/generated/alley/PeopleShotsDive.unity";

        /// <summary>
        /// 場面 4 のシーン。人の立ち方は組み立てがシーンへ書くので、今のコードで組み直した写しを作ってそれを撮る。
        /// 写しは、元のシーンか組み立てのコードが写しより新しければ作り直す。組み立てはリポジトリのシーンへ保存するので、保存する前の中身へ戻す
        /// </summary>
        static string DiveScene()
        {
            if (!Stale(DiveCopy, BuildDive.ScenePath, "BuildDive*.cs")) return DiveCopy;
            var kept = File.ReadAllBytes(BuildDive.ScenePath);
            try
            {
                EditorSceneManager.OpenScene(BuildDive.ScenePath, OpenSceneMode.Single);
                BuildDive.BuildMenu();
                if (!EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), DiveCopy, true)) throw new InvalidOperationException("場面 4 の写しを保存できない");
            }
            finally
            {
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                File.WriteAllBytes(BuildDive.ScenePath, kept);
                AssetDatabase.ImportAsset(BuildDive.ScenePath);
            }
            // 元のシーンを書き戻して更新時刻が今になったので、写しをそれより新しくする
            File.SetLastWriteTimeUtc(DiveCopy, DateTime.UtcNow);
            return DiveCopy;
        }

        static GameObject DivePerson(RocketboxMemory m)
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m));
            if (src == null) throw new InvalidOperationException("プレハブが無い: " + m.Id);
            var it = Object.Instantiate(src);
            BuildDiveCast.Pose(it.GetComponentInChildren<Animator>(true), m);
            return it;
        }

        /// <summary>撮影台の上に立たせた人</summary>
        sealed class Posed
        {
            public Vector3 eyes, face, mid;
            public Animator an;
        }

        /// <summary>腰を撮影台の真ん中へ、正面を +z へ合わせる</summary>
        static Posed Stand(GameObject who, FaceStudy.Rig rig)
        {
            var root = who.transform;
            root.SetPositionAndRotation(FaceStudy.Origin, Quaternion.identity);
            var motion = who.GetComponent<PersonMotion>();
            if (motion != null && motion.Body != null) motion.Body.localRotation = Quaternion.identity;
            var p = new Posed { an = who.GetComponentInChildren<Animator>(true) };
            var hips = p.an.GetBoneTransform(HumanBodyBones.Hips).position;
            root.position += new Vector3(FaceStudy.Origin.x - hips.x, 0f, FaceStudy.Origin.z - hips.z);
            foreach (var smr in who.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.forceMatrixRecalculationPerRender = true;
                smr.updateWhenOffscreen = true;
            }
            rig.Light(new FaceSubject { Root = who });
            var box = Box(who);
            p.mid = new Vector3(FaceStudy.Origin.x, box.center.y, FaceStudy.Origin.z);
            p.eyes = BodyPoser.Eyes(p.an);
            p.face = root.forward;
            Transform l = null, r = null;
            foreach (var t in who.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == "Bip01 LEye") l = t;
                if (t.name == "Bip01 REye") r = t;
            }
            if (l != null && r != null)
            {
                var f = Vector3.Cross(r.position - l.position, Vector3.up);
                f.y = 0f;
                // 片割れは模型を裏返してあり、左右のボーンが入れ替わる
                if (f.sqrMagnitude > 1e-8f) p.face = f.normalized * Mathf.Sign(Vector3.Dot(f, root.forward));
            }
            return p;
        }

        static Bounds Box(GameObject who)
        {
            var box = new Bounds();
            var first = true;
            var tmp = new Mesh();
            foreach (var smr in who.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                if (smr.sharedMesh == null || !smr.enabled) continue;
                smr.BakeMesh(tmp, true);
                var at = smr.transform.localToWorldMatrix;
                foreach (var v in tmp.vertices)
                {
                    var q = at.MultiplyPoint3x4(v);
                    if (first) { box = new Bounds(q, Vector3.zero); first = false; }
                    else box.Encapsulate(q);
                }
            }
            Object.DestroyImmediate(tmp);
            return box;
        }

        static Vector3 Round(Vector3 forward, float yaw) { return Quaternion.Euler(0f, yaw, 0f) * forward; }

        static void Sheet(Subject s)
        {
            var who = s.make();
            using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
            {
                var p = Stand(who, rig);
                var ahead = who.transform.forward;
                Say(string.Format("{0}: 背 {1:0.00} m、目の高さ {2:0.00} m", s.name, Box(who).size.y, p.eyes.y - FaceStudy.Origin.y));
                var bust = new Vector3(FaceStudy.Origin.x, p.eyes.y - 0.25f, p.eyes.z);
                var nose = p.eyes + Vector3.down * 0.035f;
                foreach (var detail in new[] { false, true })
                {
                    int slim = detail ? 660 : 330, wide = detail ? 1080 : 540;
                    // こちらから見て右へ回るのが正。本人の左前は -30 度
                    Func<Vector3, Vector3, float, float, int, Texture2D> shot = (at, front, yaw, far, w) =>
                    {
                        rig.Place(at + Round(front, yaw) * far, at);
                        return Crop(Frame(rig.Camera, detail), w);
                    };
                    var body = new List<Texture2D>();
                    var near = new List<Texture2D>();
                    foreach (var yaw in s.full ? new[] { 0f, -30f, -90f, 180f } : new[] { 0f, -30f }) body.Add(shot(p.mid, ahead, yaw, 1.5f, slim));
                    foreach (var yaw in s.full ? new[] { 0f, -30f } : new[] { 0f }) near.Add(shot(bust, ahead, yaw, 1.0f, wide));
                    foreach (var yaw in s.full ? new[] { 0f, -30f } : new[] { 0f }) near.Add(shot(nose, p.face, yaw, 0.4f, wide));
                    var tag = detail ? "_detail" : "_game";
                    if (s.full) Save(Join(body, near), s.name + tag);
                    else
                    {
                        body.AddRange(near);
                        Save(Join(body), s.name + tag);
                    }
                }
                if (s.full) Hands(s.name, p, rig);
            }
        }

        /// <summary>両手の甲と手のひら。腕を体から離してから 0.3 m で撮る</summary>
        static void Hands(string name, Posed p, FaceStudy.Rig rig)
        {
            var views = new List<KeyValuePair<Vector3, Quaternion>>();
            foreach (var left in new[] { true, false })
            {
                var arm = p.an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var hand = p.an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var side = Mathf.Sign(hand.position.x - FaceStudy.Origin.x);
                var to = new Vector3(side * Mathf.Sin(60f * Mathf.Deg2Rad), -Mathf.Cos(60f * Mathf.Deg2Rad), 0.15f);
                arm.rotation = Quaternion.FromToRotation(hand.position - arm.position, to) * arm.rotation;
                var index = p.an.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal).position;
                var little = p.an.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal).position;
                var knuckle = p.an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
                var tip = p.an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal).position;
                var along = (knuckle - hand.position).normalized;
                var palm = Vector3.Cross(along, little - index).normalized;
                // 指は手のひらの側へ曲がる
                if (Vector3.Dot(palm, tip - knuckle) < 0f) palm = -palm;
                foreach (var way in new[] { -palm, palm })
                    views.Add(new KeyValuePair<Vector3, Quaternion>(knuckle + way * 0.3f, Quaternion.LookRotation(-way, -along)));
            }
            foreach (var detail in new[] { false, true })
            {
                var row = new List<Texture2D>();
                foreach (var v in views)
                {
                    rig.Camera.transform.SetPositionAndRotation(v.Key, v.Value);
                    row.Add(Crop(Frame(rig.Camera, detail), detail ? 1080 : 540));
                }
                Save(Join(row), name + "_hands" + (detail ? "_detail" : "_game"));
            }
        }

        // ---- B. シーンの中の寄り ------------------------------------------------------

        static void Pose(PlayerController player, bool alternate = false)
        {
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            if (pose == null) throw new InvalidOperationException("SeatedPose が無い");
            pose.Seated = true;
            pose.UseAlternate = alternate;
            pose.Bind();
            pose.Apply();
        }

        static Animator Body(PlayerController player)
        {
            return player.GetComponentInChildren<SeatedPose>(true).Animator;
        }

        static void Fresh(Component root)
        {
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
        }

        static void LightScreen()
        {
            var screen = Object.FindFirstObjectByType<TerminalScreen>(FindObjectsInactive.Include);
            if (screen != null) screen.LightNow();
        }

        /// <summary>at に届く灯りと環境光をログへ書く</summary>
        static void Lamps(string label, Vector3 at)
        {
            var sb = new StringBuilder();
            sb.AppendFormat("{0} の灯り: 環境光 {1} 空 {2} 強さ {3:0.00}、霧 {4}", label, RenderSettings.ambientMode,
                ColorUtility.ToHtmlStringRGB(RenderSettings.ambientMode == UnityEngine.Rendering.AmbientMode.Flat ? RenderSettings.ambientLight : RenderSettings.ambientSkyColor),
                RenderSettings.ambientIntensity, RenderSettings.fog ? "あり" : "無し").AppendLine();
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (!l.isActiveAndEnabled || l.intensity <= 0f) continue;
                var far = Vector3.Distance(l.transform.position, at);
                if (l.type != LightType.Directional && far > l.range) continue;
                sb.AppendFormat("  {0} {1} 色 {2} 強さ {3:0.00} 影 {4}", l.name, l.type, ColorUtility.ToHtmlStringRGB(l.color), l.intensity, l.shadows);
                if (l.type != LightType.Directional) sb.AppendFormat(" 届く {0:0.0} m 隔たり {1:0.0} m", l.range, far);
                sb.AppendLine();
            }
            Say(sb.ToString().TrimEnd());
        }

        static void Room()
        {
            EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            var flow = One<SceneFlow>();
            var player = flow.Player;
            var fso = new SerializedObject(flow);
            var eye = fso.FindProperty("seatEyeHeight").floatValue;
            var limit = fso.FindProperty("seatedHeadLimit").floatValue;
            var foot = player.transform.position;
            Fresh(player);
            Pose(player);
            var an = Body(player);
            Action<float> face = pitch => player.PlaceAt(foot, 0f, limit, 0f, pitch, eye);
            face(0f);
            Lamps("自室", player.Eye.position);
            FromEye("B1_room_front");
            face(PlayerController.PitchDownLimit);
            FromEye("B1_room_down");
            Turn(player, an.GetBoneTransform(HumanBodyBones.RightHand).position, limit);
            FromEye("B1_room_right_hand");
            face(0f);
            Turn(player, an.GetBoneTransform(HumanBodyBones.LeftHand).position, limit);
            FromEye("B1_room_left_hand");

            // ジャケットを着た後の見下ろし。座って見下ろす限りでは袖口が画面の下へ外れるので、手の方を向いた絵も撮る
            var intro = One<RoomIntroDirector>();
            var garment = Wired<Garment>(intro, "garment");
            var folded = Wired<GameObject>(intro, "folded");
            garment.Worn = true;
            if (folded != null) folded.SetActive(false);
            face(PlayerController.PitchDownLimit);
            FromEye("B1_room_down_jacket");
            Turn(player, an.GetBoneTransform(HumanBodyBones.RightHand).position, limit);
            FromEye("B1_room_right_hand_jacket");
            face(0f);
            Turn(player, an.GetBoneTransform(HumanBodyBones.LeftHand).position, limit);
            FromEye("B1_room_left_hand_jacket");
            garment.Worn = false;
            if (folded != null) folded.SetActive(true);

            Mirror(player);
        }

        /// <summary>モニターの映り込み。端末を調べた時の目から二つの範囲で撮り、映り込みのカメラの絵で煙草の一巡りを並べる</summary>
        static void Mirror(PlayerController player)
        {
            var reflection = One<TerminalReflection>();
            var seat = One<TerminalSeat>();
            typeof(MirrorSmokeShots).GetMethod("Seat", Hid).Invoke(null, new object[] { seat, player });
            var smoking = reflection.Smoking;
            var eye = player.Eye.position;
            var saved = reflection.Range;
            try
            {
                smoking.Rehearse(MirrorSmoking.StartAt);
                reflection.Aim(eye, 1f);
                for (var i = 0; i < 3; i++) reflection.RenderNow(true);
                foreach (TerminalReflection.Extent extent in Enum.GetValues(typeof(TerminalReflection.Extent)))
                {
                    reflection.Range = extent;
                    FromEye("B1_room_monitor_" + extent.ToString().ToLowerInvariant(), 0f, () =>
                    {
                        smoking.Rehearse(MirrorSmoking.StartAt + 2.5f);
                        reflection.Aim(eye, 1f);
                        reflection.RenderNow(true);
                    });
                    Save(Read(reflection.Panes[0].target), "B1_room_mirror_" + extent.ToString().ToLowerInvariant() + "_raw");
                }
                reflection.Range = saved;
                var row = new List<Texture2D>();
                for (var i = 0; i < Frames; i++)
                {
                    smoking.Rehearse(MirrorSmoking.StartAt + MirrorSmoking.Period * i / Frames);
                    reflection.Aim(eye, 1f);
                    reflection.RenderNow(true);
                    row.Add(Read(reflection.Panes[0].target));
                }
                Save(Join(row), "C_mirror_smoke_game");
            }
            finally
            {
                smoking.Clear();
                foreach (var p in reflection.Panes)
                {
                    if (p == null || p.target == null) continue;
                    if (p.camera != null) p.camera.targetTexture = null;
                    p.target.Release();
                    Object.DestroyImmediate(p.target);
                    p.target = null;
                }
            }
        }

        static Texture2D Read(RenderTexture rt)
        {
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = keep;
            return tex;
        }

        static void Unplug()
        {
            EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            var flow = One<SceneFlow>();
            var player = flow.Player;
            var fso = new SerializedObject(flow);
            var limit = fso.FindProperty("seatedHeadLimit").floatValue;
            player.PlaceAt(player.transform.position, 0f, limit, 0f, 0f, fso.FindProperty("seatEyeHeight").floatValue);
            Fresh(player);
            Pose(player);
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            var pull = One<JackPull>();
            pull.Bind();
            pull.ResetForStudy();
            var jack = Wired<Transform>(pull, "jack");
            Arm(player, limit, jack, new[] { 2.7f, 4.5f }, "B2_unplug", t => { pose.Apply(); pull.StepForStudy(t); pull.Apply(t); });
        }

        static void Plug()
        {
            EditorSceneManager.OpenScene(BuildConnect.ScenePath, OpenSceneMode.Single);
            var player = One<SceneFlow>().Player;
            var so = new SerializedObject(One<ConnectDirector>());
            var limit = HeadTurn.DefaultLimit;
            player.PlaceAt(so.FindProperty("seatSpot").vector3Value, so.FindProperty("seatYaw").floatValue, limit, 0f, 0f, so.FindProperty("seatEyeHeight").floatValue);
            Fresh(player);
            Pose(player);
            LightScreen();
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            var plug = One<JackPlug>();
            plug.Bind();
            plug.ResetForStudy();
            var socket = Wired<Transform>(plug, "socket");
            Lamps("接続", player.Eye.position);
            Arm(player, limit, socket, new[] { 2.4f, 3.1f }, "B2_plug", t => { pose.Apply(); plug.Step(t); plug.Apply(t); });
        }

        /// <summary>腕の演出を頭から進め、times の秒で、演出の視線と同じく follow を見て撮る</summary>
        static void Arm(PlayerController player, float limit, Transform follow, float[] times, string name, Action<float> step)
        {
            var next = 0;
            for (var n = 0; next < times.Length; n++)
            {
                var t = n * Dt;
                step(t);
                if (t < times[next]) continue;
                Turn(player, follow.position, limit);
                FromEye(string.Format("{0}_{1:0.0}s", name, times[next]).Replace('.', '_'));
                next++;
            }
        }

        static void Alley()
        {
            EditorSceneManager.OpenScene(AlleyScene(), OpenSceneMode.Single);
            var player = One<PlayerController>();
            var so = new SerializedObject(One<AlleyDirector>());
            var spot = (Transform)so.FindProperty("sellSpot").objectReferenceValue;
            var buyers = so.FindProperty("buyers");
            player.PlaceAt(spot.position, spot.eulerAngles.y, HeadTurn.DefaultLimit, 0f, so.FindProperty("sellPitch").floatValue, PlayerController.StandingEyeHeight);
            Lamps("路地裏の露店", player.Eye.position);
            for (var i = 0; i < buyers.arraySize && i < 3; i++)
            {
                var b = (GameObject)buyers.GetArrayElementAtIndex(i).objectReferenceValue;
                b.SetActive(true);
                var walk = b.GetComponent<BuyerWalk>();
                Fresh(walk);
                walk.Preview(-1f);
                FromEye("B3_alley_buyer" + "ABC"[i]);
                if (i == 0)
                {
                    var length = BuyerWalk.Length(walk.Path);
                    var row = new List<Texture2D>();
                    for (var k = 0; k < Frames; k++)
                    {
                        walk.Preview(k == Frames - 1 ? -1f : length * (0.3f + 0.7f * k / (Frames - 1)));
                        var t = TitleShots.Main().transform;
                        row.Add(Crop(Look(t.position, t.rotation, false), 540));
                    }
                    Save(Join(row), "C_buyerA_game");
                }
                b.SetActive(false);
            }

            // 通りを歩く人。道筋の途中に置き、正面の 3 m と 8 m から立った目の高さで
            var walker = One<CrowdWalk>();
            foreach (var w in Object.FindObjectsByType<CrowdWalk>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (string.CompareOrdinal(w.name, walker.name) < 0) walker = w;
            var motion = walker.GetComponentInChildren<PersonMotion>(true);
            Fresh(walker);
            // 8 m 手前まで壁の無い所を、道筋の頭から順に探す
            var best = 0f;
            var clear = -1f;
            for (var u = 0.05f; u < 2f; u += 0.05f)
            {
                walker.Seek(u);
                Physics.SyncTransforms();
                RaycastHit hit;
                var go = motion.Body.forward;
                var open = Physics.Raycast(walker.transform.position + Vector3.up * 1.5f + go * 0.6f, go, out hit, 9f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.distance : 9f;
                if (open <= clear) continue;
                clear = open;
                best = u;
            }
            walker.Seek(best);
            motion.Sample(motion.Walk, motion.Walk.length * 0.25f);
            var at = walker.transform.position;
            var ahead = motion.Body.forward;
            Say(string.Format("歩く人 {0}: 道筋の {1:0.00}、手前の空き {2:0.0} m", walker.name, best, clear));
            foreach (var far in new[] { 3f, 8f })
            {
                var eye = at + ahead * far + Vector3.up * PlayerController.StandingEyeHeight;
                Pair("B3_alley_walker_" + far + "m", eye, Toward(eye, at + Vector3.up * 1.2f));
            }
            Lamps("路地裏の通り", at + Vector3.up);
            var side = at + Round(ahead, -40f) * 2f + Vector3.up * 1.1f;
            var walked = new List<Texture2D>();
            for (var k = 0; k < Frames; k++)
            {
                motion.Sample(motion.Walk, motion.Walk.length * k / Frames);
                walked.Add(Crop(Look(side, Toward(side, at + Vector3.up * 0.95f), false), 420));
            }
            Save(Join(walked), "C_walker_game");
        }

        // ---- 場面 4 ----

        /// <summary>記憶の色味とぼやけ。<see cref="CheckDivePeople"/> の Volume をそのまま使う</summary>
        static IDisposable Tint(GameObject go, DiveEntry entry)
        {
            var t = typeof(CheckDivePeople).GetNestedType("VolumeProfileHolder", BindingFlags.NonPublic);
            return (IDisposable)Activator.CreateInstance(t, go, entry, 1f);
        }

        static void Dive()
        {
            EditorSceneManager.OpenScene(DiveScene(), OpenSceneMode.Single);
            var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(BuildDive.RosterPath);
            var takes = GameObject.Find("Dive").transform.Find("Takes");
            var n = 0;
            foreach (var m in RocketboxMemory.All)
            {
                n++;
                var name = string.Format("B4_dive{0:00}_{1}", n, m.Id);
                var goal = m.Cast.entry;
                var found = false;
                for (var i = 0; i < roster.Count && !found; i++)
                    foreach (var s in roster[i].seen)
                    {
                        if (s.target != goal) continue;
                        found = true;
                        Remembered(takes.Find(i.ToString()), roster[i], i, s.name, name);
                        break;
                    }
                if (!found) Say(name + ": この人へ入る板がどの記憶にも無い");
            }
        }

        static void Remembered(Transform take, DiveEntry entry, int which, string target, string name)
        {
            GameObject vol = null;
            IDisposable tint = null;
            using (var stage = new CheckDiveSky.Stage(entry.place, which))
            {
                try
                {
                    var sky = CheckDiveSky.SkyOf(entry.place);
                    sky.Apply(null);
                    foreach (var mover in take.GetComponentsInChildren<Mover>(true)) mover.Play(mover.Until + 1f);
                    foreach (var motion in take.GetComponentsInChildren<PersonMotion>(true)) AsPlayed(motion);
                    Fresh(take);
                    Physics.SyncTransforms();
                    var who = take.Find(target);
                    if (who == null) throw new InvalidOperationException("記憶 " + which + " に " + target + " がいない");
                    Vector3 face, chest, head;
                    DiveDirector.Aims(who, out face, out chest, out head);
                    var body = who.GetComponent<PersonMotion>().Body;
                    string how;
                    var foot = Spot(take, stage.Place, who, body.forward, face, entry.eyeHeight, out how);
                    // 目は体の前へ 0.22 m 出ている
                    var flat = face - foot;
                    flat.y = 0f;
                    var eye = foot + Vector3.up * entry.eyeHeight + flat.normalized * 0.22f;
                    var holder = new GameObject("PeopleShotsWatch") { hideFlags = HideFlags.HideAndDontSave };
                    try
                    {
                        holder.transform.position = eye;
                        foreach (var motion in take.GetComponentsInChildren<PersonMotion>(true))
                        {
                            motion.Watch(holder.transform);
                            AsPlayed(motion);
                        }
                        DiveDirector.Aims(who, out face, out chest, out head);
                        vol = new GameObject("PeopleShotsTint") { hideFlags = HideFlags.HideAndDontSave };
                        tint = Tint(vol, entry);
                        Pair(name, eye, Toward(eye, face + Vector3.down * 0.12f), 0f, cam =>
                        {
                            cam.clearFlags = sky.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                            cam.backgroundColor = sky.flat;
                        });
                        Say(string.Format("{0}: 記憶 {1}（{2}）の {3}、顔まで {4:0.00} m、{5}、ぼやけ {6} {7:0.0}", name, which, entry.place, target, Vector3.Distance(eye, face), how, entry.blur, entry.blurAmount));
                        Lamps(name, face);
                    }
                    finally
                    {
                        foreach (var motion in take.GetComponentsInChildren<PersonMotion>(true)) motion.Watch(null);
                        Object.DestroyImmediate(holder);
                    }
                }
                finally
                {
                    if (tint != null) tint.Dispose();
                    if (vol != null) Object.DestroyImmediate(vol);
                }
            }
        }

        /// <summary>再生中と同じく、模型を根から見た置き場と向きへ据えてから立ちの頭の一こまを置く（据えた形と視線もここで掛かる）</summary>
        static void AsPlayed(PersonMotion motion)
        {
            if (motion.Body == null) return;
            var at = motion.transform.TransformPoint(motion.Shifted > 0f && motion.CanShift ? Vector3.Lerp(motion.Seat, motion.ShiftSeat, motion.Shifted) : motion.Seat);
            var turn = Quaternion.Euler(0f, motion.transform.eulerAngles.y, 0f);
            var off = Vector3.Distance(at, motion.Body.position);
            if (off > 0.01f || Quaternion.Angle(turn, motion.Body.rotation) > 1f)
                Say(string.Format("{0}: 模型を再生中の置き場へ {1:0.00} m、{2:0} 度動かした", motion.name, off, Quaternion.Angle(turn, motion.Body.rotation)));
            motion.Body.SetPositionAndRotation(at, turn);
            motion.Still();
        }

        /// <summary>
        /// 相手を見る足元。相手の正面 1.2 m から順に、床があって顔と胸まで壁の無い所を探す。
        /// 無ければ、記憶の主が通る点のうち相手に近い所
        /// </summary>
        static Vector3 Spot(Transform take, Transform place, Transform who, Vector3 ahead, Vector3 face, float high, out string how)
        {
            ahead.y = 0f;
            ahead.Normalize();
            foreach (var far in new[] { 1.2f, 1.6f, 2.0f })
                foreach (var yaw in new[] { 0f, 30f, -30f, 60f, -60f, 90f, -90f })
                {
                    var c = new Vector3(face.x, who.position.y, face.z) + Round(ahead, yaw) * far;
                    RaycastHit hit;
                    if (!Physics.Raycast(c + Vector3.up * 1f, Vector3.down, out hit, 1.6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (hit.collider.GetComponent<Renderer>() == null) continue;
                    // 階段の上や段の下からは見ない
                    if (Mathf.Abs(hit.point.y - who.position.y) > 0.3f) continue;
                    var eye = hit.point + Vector3.up * high;
                    if (Physics.Linecast(eye, face, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    if (Physics.Linecast(eye, face + Vector3.down * 0.35f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                    how = string.Format("正面から {0:0} 度・{1:0.0} m", yaw, far);
                    return hit.point;
                }
            var best = Vector3.zero;
            var near = float.MaxValue;
            foreach (var k in take.GetComponent<Take>().Keys)
            {
                var at = place.TransformPoint(k.position);
                var d = new Vector2(at.x - face.x, at.z - face.z).magnitude;
                if (d < 0.6f || d >= near) continue;
                near = d;
                best = at;
            }
            if (near == float.MaxValue) throw new InvalidOperationException(who.name + " を見る足元が無い");
            how = "記憶の主の通る点";
            return best;
        }

        // ---- 場面 5・7 ----

        /// <summary>座って煙草を持つ手。押している間も手は動かない（SmokeHold は秒数だけを持つ）ので、下ろした手だけを撮る</summary>
        static void Smoke(string tag, string scenePath, Type director)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            var flow = One<SceneFlow>();
            var player = flow.Player;
            var d = Object.FindFirstObjectByType(director, FindObjectsInactive.Include);
            var own = new SerializedObject(d).FindProperty("seatEyeHeight");
            var eye = own != null ? own.floatValue : new SerializedObject(flow).FindProperty("seatEyeHeight").floatValue;
            var limit = HeadTurn.DefaultLimit;
            player.PlaceAt(player.transform.position, 0f, limit, 0f, 0f, eye);
            Fresh(player);
            Pose(player);
            LightScreen();
            var held = Wired<GameObject>(d, "heldCigarette");
            held.SetActive(true);
            Lamps(tag, player.Eye.position);
            FromEye("B5_" + tag + "_front");
            Turn(player, held.transform.position, limit);
            FromEye("B5_" + tag + "_hand");
            var at = player.Eye.position;
            Pair("B5_" + tag + "_hand_near", at, Toward(at, held.transform.position), 25f);
        }

        // ---- 場面 6・10。既存の撮影ツールの中の、時計を進める一式を使う ----

        /// <summary>公開していない型の口を名前で呼ぶ</summary>
        sealed class Puppet
        {
            readonly object it;

            public Puppet(Type outer)
            {
                it = Activator.CreateInstance(outer.GetNestedType("Run", BindingFlags.NonPublic), true);
            }

            public object Call(string name, params object[] args) { return it.GetType().GetMethod(name, Hid).Invoke(it, args); }
            public T Get<T>(string field) { return (T)it.GetType().GetField(field, Hid).GetValue(it); }

            /// <summary>条件が立つまで、watch なら相手の顔を見ながら進める</summary>
            public void Until(Func<bool> done, bool watch) { Call("Until", done, watch); }
        }

        static Texture2D Strip(int w)
        {
            var t = TitleShots.Main().transform;
            return Crop(Look(t.position, t.rotation, false), w);
        }

        /// <summary>庭の記憶。blink なら同じ道のりで口元の寄りの瞬きだけを撮る</summary>
        static void Garden(bool blink)
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            try
            {
                var run = new Puppet(typeof(CheckGarden));
                var note = new StringBuilder();
                if (!(bool)run.Call("Ready", note)) throw new InvalidOperationException(note.ToString());
                var d = run.Get<GardenMemoryDirector>("D");
                var spray = run.Get<ParticleSystem>("spray");
                var motion = run.Get<PersonMotion>("motion");
                Fresh(motion);
                Func<Vector3> face = () => (Vector3)run.Call("Face");
                Action look = () => run.Call("Look", face());
                Action water = () =>
                {
                    spray.Simulate(0.9f, true, true);
                    if (!d.Spraying) spray.Clear(true);
                };
                var row = new List<Texture2D>();
                Action frame = () => { look(); water(); if (!blink) row.Add(Strip(540)); };
                Action<string, float> take = (name, fov) => { if (!blink) FromEye(name, fov, water); };
                run.Until(() => d.CanAsk, true);
                frame();
                run.Call("Step", true);
                run.Until(() => d.Current == GardenMemoryDirector.Beat.Garden && d.Garden >= 3.5f, true);
                look();
                Lamps("庭の記憶", face());
                take("B6_garden_watering", 0f);
                take("B6_garden_watering_near", 25f);
                frame();
                var down = (float)run.Get<PlayerController>("player").PitchDown;
                run.Call("Hold", 0f, down, 0.5f);
                take("B6_garden_down", 0f);
                run.Call("Hold", 0f, PlayerController.PitchDownLimit, 0.2f);
                take("B6_garden_down_40", 0f);
                run.Call("Hold", -75f, 8f, 2.5f);
                run.Call("Hold", 70f, 5f, 2f);
                run.Until(() => d.NoticeAt >= 0f || d.Garden >= 40f, true);
                frame();
                run.Until(() => d.Garden >= d.NoticeAt + 0.9f, true);
                frame();
                run.Until(() => d.Garden >= d.NoticeAt + 1.6f, true);
                look();
                take("B6_garden_turned", 0f);
                frame();
                run.Until(() => d.Apart <= 3.2f || d.Current == GardenMemoryDirector.Beat.Cut, true);
                frame();
                run.Until(() => d.Apart <= 2.5f || d.Current == GardenMemoryDirector.Beat.Cut, true);
                frame();
                run.Until(() => d.Thinning || d.Current == GardenMemoryDirector.Beat.Cut, true);
                look();
                Say(string.Format("庭の記憶: 近づいた所の顔まで {0:0.00} m、影 {1:0.00}", d.Apart, d.Shade));
                take("B6_garden_near", 0f);
                take("B6_garden_mouth", 14f);
                if (blink)
                {
                    Blinked("woman", motion, detail =>
                    {
                        water();
                        var t = TitleShots.Main().transform;
                        return Crop(Look(t.position, t.rotation, detail, 14f), detail ? 1080 : 540);
                    });
                    return;
                }
                frame();
                Save(Join(row), "C_woman_game");
            }
            finally
            {
                GardenHandoff.Clear();
            }
        }

        /// <summary>場面 10。blink なら同じ道のりで、頬に触れる寄りの瞬きだけを撮る</summary>
        static void Reunion(bool blink)
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            Puppet run = null;
            try
            {
                run = new Puppet(typeof(CheckReunion));
                var note = new StringBuilder();
                if (!(bool)run.Call("Ready", note)) throw new InvalidOperationException(note.ToString());
                var d = run.Get<ReunionDirector>("D");
                Func<bool> never = () => false;
                run.Call("Place", new Vector3(-3.45f, 0.06f, 20.2f), 170f);
                run.Call("WalkTo", new Vector3(-3.1f, 0.06f, 18.3f), never);
                run.Call("WalkTo", new Vector3(-1.05f, 0.16f, 18.25f), never);
                run.Call("Look", BuildVillage.TablePoint);
                run.Call("Step", false);
                run.Call("Step", true);
                for (var i = 0; d.Current == ReunionDirector.Beat.Musing && i < 8; i++)
                {
                    run.Call("Hold", 0.3f);
                    run.Call("Step", true);
                }
                if (d.Current != ReunionDirector.Beat.Door) throw new InvalidOperationException("場面 10 が始まらない: " + d.Current);
                var row = new List<Texture2D>();
                Action look = () => run.Call("Look", d.Face());
                Action<string> take = name => { if (!blink) FromEye(name); };
                Action strip = () => { if (!blink) row.Add(Strip(540)); };
                Action<string> close = name =>
                {
                    if (blink) return;
                    var t = TitleShots.Main().transform;
                    Pair(name, t.position, Toward(t.position, d.Face() + Vector3.down * 0.05f), 20f);
                };
                run.Until(() => d.Clock >= d.StopAt + 0.1f, true);
                look();
                strip();
                Lamps("対面", d.Face());
                take("B8_reunion_door");
                close("B8_reunion_door_face");
                run.Until(() => d.Clock >= d.GaspAt + 0.4f, true);
                look();
                strip();
                run.Until(() => d.Clock >= d.GaspAt + 0.8f, true);
                look();
                strip();
                take("B8_reunion_gasp");
                // 出てきた片割れを見ての独白を送る
                for (var i = 0; d.Current == ReunionDirector.Beat.Door && i < 3000; i++)
                {
                    look();
                    run.Call("Step", i % 30 == 0);
                }
                var start = d.Apart;
                run.Until(() => d.Apart <= (start + 1f) * 0.5f || d.Current != ReunionDirector.Beat.Approach, true);
                look();
                strip();
                take("B8_reunion_approach");
                run.Until(() => d.Current != ReunionDirector.Beat.Approach, true);
                look();
                strip();
                take("B8_reunion_talk");
                run.Until(() => d.BeatClock >= 0.6f || d.Current == ReunionDirector.Beat.Montage, true);
                look();
                strip();
                Say(string.Format("対面: 腕を伸ばす途中 段 {0} {1:0.00} 秒、顔まで {2:0.00} m", d.Current, d.BeatClock, d.Apart));
                take("B8_reunion_reach");
                run.Until(() => d.Current == ReunionDirector.Beat.Montage, true);
                look();
                strip();
                take("B8_reunion_touch");
                close("B8_reunion_touch_face");
                if (blink)
                {
                    var twin = run.Get<PersonMotion>("twin");
                    Func<bool, Texture2D> shoot = detail =>
                    {
                        var t = TitleShots.Main().transform;
                        return Crop(Look(t.position, Toward(t.position, d.Face() + Vector3.down * 0.05f), detail, 20f), detail ? 1080 : 540);
                    };
                    Blinked("twin_moved", twin, shoot);
                    for (var i = 0; i < twin.MoodCount; i++) twin.Mood(i, 0f);
                    Blinked("twin", twin, shoot);
                    return;
                }
                for (var i = 0; d.Current != ReunionDirector.Beat.Family && i < 3000; i++) run.Call("Step", i % 15 == 14);
                run.Until(() => d.Family.Reading, true);
                run.Call("Hold", 0.4f);
                look();
                strip();
                take("B8_reunion_words");
                close("B8_reunion_words_face");
                Save(Join(row), "C_twin_game");
            }
            finally
            {
                if (run != null) run.Call("Close");
                ReunionHandoff.Clear();
            }
        }

        static void Drive()
        {
            EditorSceneManager.OpenScene(BuildDrive.ScenePath, OpenSceneMode.Single);
            typeof(FilterShots).GetMethod("Board", Hid).Invoke(null, null);
            var player = One<PlayerController>();
            // 乗り込んだ後は、主人公の根が目の位置へ上がり、目の高さは 0 になる（DriveDirector）
            // 体は目の高さの分だけ下げて床に残す
            Action<float> face = pitch => player.PlaceAt(BuildDrive.SeatAt, 0f, HeadTurn.DefaultLimit, 0f, pitch, 0f);
            Wired<SeatedPose>(One<DriveDirector>(), "body").transform.localPosition += Vector3.down * PlayerController.StandingEyeHeight;
            Fresh(player);
            Lamps("車", player.Eye.position);
            // 走り出してからは腕組み、最後の帯だけハンドルを握る
            foreach (var wheel in new[] { false, true })
            {
                var tag = wheel ? "_wheel" : "";
                Pose(player, wheel);
                face(4f);
                FromEye("B7_drive_front" + tag);
                face(PlayerController.PitchDownLimit);
                FromEye("B7_drive_down" + tag);
            }
        }

        static void Ending()
        {
            EditorSceneManager.OpenScene(BuildEnding.ScenePath, OpenSceneMode.Single);
            var d = One<EndingDirector>();
            var b = d.Beats;
            var song = b.glanceAt + b.glanceTurn + b.glanceHold * 0.5f;
            CheckEnding.Roll(Wired<DriveWorld>(d, "world"), CheckEnding.Travelled(d, song));
            d.Apply(song);
            Lamps("エンディング", TitleShots.Main().transform.position);
            // 演出の視線（顔は入らず、膝と手が入る見下ろし）
            FromEye("B9_ending_twin_down");
            // 同じ目から、上半身と横顔
            Transform seated = null;
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                if (t.name == "Twin" && t.Find("Seated") != null) seated = t;
            if (seated == null) throw new InvalidOperationException("助手席の片割れがいない");
            var face = BodyPoser.Eyes(seated.GetComponentInChildren<Animator>(true));
            var eye = TitleShots.Main().transform.position;
            Pair("B9_ending_twin", eye, Toward(eye, face + Vector3.down * 0.18f), 50f);
        }

        // ---- C. 動き ----------------------------------------------------------------

        static void ProtagonistMotion()
        {
            var her = Protagonist(false);
            using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
            {
                var p = Stand(her, rig);
                foreach (var name in new[] { "Idle", "Walk" })
                {
                    var clip = Human(name);
                    var row = new List<Texture2D>();
                    for (var i = 0; i < Frames; i++)
                    {
                        RocketboxStudy.SampleHuman(her, clip, clip.length * i / Frames);
                        row.Add(Whole(rig, p));
                    }
                    Save(Join(row), "C_protagonist_" + name.ToLowerInvariant() + "_game");
                    Say(string.Format("主人公の {0}: {1:0.00} 秒", name, clip.length));
                }
            }
        }

        static Texture2D Whole(FaceStudy.Rig rig, Posed p)
        {
            rig.Place(p.mid + Round(Vector3.forward, -30f) * 1.5f, p.mid);
            return Crop(Frame(rig.Camera, false), 400);
        }

        static GameObject DiveMember(string id)
        {
            return TakeFrom(DiveScene(), () =>
            {
                // 立っている所を先に選ぶ。座った所しか無い人もいる
                GameObject seated = null;
                foreach (var m in Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                {
                    if (CheckDivePeople.PersonId(m.transform) != id) continue;
                    if (!m.Seated) return m.gameObject;
                    if (seated == null) seated = m.gameObject;
                }
                return seated;
            });
        }

        /// <summary>居間の肘掛け椅子に座る二人を、記憶の中で前・斜め・横から撮る（記憶 9 のエレナと、記憶 16 で座り終えたジョルジョ）</summary>
        static void Armchairs()
        {
            foreach (var pair in new[] { new KeyValuePair<int, string>(8, "Wife"), new KeyValuePair<int, string>(15, "Husband") })
            {
                EditorSceneManager.OpenScene(DiveScene(), OpenSceneMode.Single);
                var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(BuildDive.RosterPath);
                var take = GameObject.Find("Dive").transform.Find("Takes").Find(pair.Key.ToString());
                using (new CheckDiveSky.Stage(roster[pair.Key].place, pair.Key))
                {
                    var who = take.Find(pair.Value);
                    foreach (var mover in take.GetComponentsInChildren<Mover>(true)) mover.Play(mover.Until + 1f);
                    foreach (var motion in take.GetComponentsInChildren<PersonMotion>(true)) AsPlayed(motion);
                    var it = who.GetComponent<PersonMotion>();
                    if (it.CanShift)
                    {
                        it.Shift(1f);
                        AsPlayed(it);
                    }
                    Fresh(take);
                    var ahead = it.Body.forward;
                    var mid = it.Body.position + ahead * 0.25f;
                    mid.y = who.position.y + 0.65f;
                    var row = new List<Texture2D>();
                    foreach (var yaw in pair.Key == 8 ? new[] { 0f, -40f, -65f, -90f } : new[] { 0f, 50f, 90f, -50f })
                    {
                        var eye = mid + Round(ahead, yaw) * 1.35f + Vector3.up * 0.35f;
                        row.Add(Crop(Look(eye, Toward(eye, mid), true), 960));
                    }
                    Save(Join(row), "C_armchair_" + pair.Key + "_detail");
                }
            }
        }

        /// <summary>
        /// 歩いて来た人が止まって立ち方へ戻るまで、立ち方から歩き出すまで。再生と同じ刻みで進め、12 分の 1 秒ごとの 1 こまを並べる。
        /// 上の段が歩き出し、下の段が止まる所
        /// </summary>
        static void Settles()
        {
            foreach (var m in RocketboxMemory.All)
            {
                if (m.Stance == 0) continue;
                var id = m.Id;
                var who = TakeFrom(DiveScene(), () =>
                {
                    foreach (var one in Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                        if (one.Stance && CheckDivePeople.PersonId(one.transform) == id) return one.gameObject;
                    return null;
                });
                var motion = who.GetComponent<PersonMotion>();
                using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
                {
                    var p = Stand(who, rig);
                    motion.Restart();
                    motion.Late();
                    var rows = new List<Texture2D>[] { new List<Texture2D>(), new List<Texture2D>() };
                    var speed = motion.Natural;
                    // 1 秒立つ、2 秒歩く、1 秒立つ
                    for (var i = 0; i < 48; i++)
                    {
                        if (i >= 12 && i < 36) who.transform.position += who.transform.forward * speed * PersonMotion.Tick;
                        TickOnce(motion, PersonMotion.Tick);
                        var r = i >= 11 && i < 19 ? 0 : i >= 35 && i < 43 ? 1 : -1;
                        if (r < 0) continue;
                        var at = new Vector3(motion.Body.position.x, p.mid.y, motion.Body.position.z);
                        rig.Place(at + Round(who.transform.forward, -40f) * 1.6f, at);
                        rows[r].Add(Crop(Frame(rig.Camera, false), 300));
                    }
                    Save(Join(rows[0], rows[1]), "C_settle_" + id + "_game");
                }
            }
        }

        /// <summary>
        /// 一人ずつの立ち方。場面 4 に置いた形（持ち物も持たせたまま）で、全身を前・左前・左・後ろから撮る。
        /// 立つ人がいなければ座る人を撮る
        /// </summary>
        static void Stances()
        {
            var n = 0;
            foreach (var m in RocketboxMemory.All)
            {
                n++;
                var id = m.Id;
                var who = TakeFrom(DiveScene(), () =>
                {
                    PersonMotion best = null;
                    foreach (var one in Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                    {
                        if (CheckDivePeople.PersonId(one.transform) != id) continue;
                        if (best == null || (one.Stance && !best.Stance) || (!one.Seated && best.Seated)) best = one;
                    }
                    return best != null ? best.gameObject : null;
                });
                using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
                {
                    var p = Stand(who, rig);
                    foreach (var detail in new[] { false, true })
                    {
                        var row = new List<Texture2D>();
                        foreach (var yaw in new[] { 0f, -40f, -90f, 180f })
                        {
                            rig.Place(p.mid + Round(who.transform.forward, yaw) * 1.6f, p.mid);
                            row.Add(Crop(Frame(rig.Camera, detail), detail ? 660 : 330));
                        }
                        Save(Join(row), string.Format("C_stance{0:00}_{1}", n, id) + (detail ? "_detail" : "_game"));
                    }
                }
            }
        }

        /// <summary>場面 4 の代表。子ども・大人・年寄りの、立ち 4 コマと歩き 4 コマ</summary>
        static void DiveMotion()
        {
            foreach (var id in new[] { "Mei", "Emily", "Albert" })
            {
                var who = DiveMember(id);
                var motion = who.GetComponent<PersonMotion>();
                using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
                {
                    var p = Stand(who, rig);
                    var row = new List<Texture2D>();
                    foreach (var clip in new[] { motion.Idle, motion.Walk })
                        for (var i = 0; i < Frames / 2; i++)
                        {
                            motion.Sample(clip, clip.length * i * 2 / Frames);
                            row.Add(Whole(rig, p));
                        }
                    Save(Join(row), "C_dive_" + id + "_game");
                }
            }
        }

        // ---- E. 瞬き ----------------------------------------------------------------

        /// <summary>人の動きだけをこまの頭まで進める。演出の時計は止めておく</summary>
        static void TickOnce(PersonMotion motion) { TickOnce(motion, Dt); }

        static void TickOnce(PersonMotion motion, float dt)
        {
            var from = motion.Ticks;
            for (var i = 0; i < 30 && motion.Ticks == from; i++)
            {
                motion.Step(dt);
                motion.Late();
                LongSkirt.FollowAll(dt);
            }
        }

        /// <summary>
        /// 開いた目、閉じた目、半分の目を左から並べる。shoot は今の形を撮って一枚返す。
        /// 名前は blink_&lt;name&gt;_game と blink_&lt;name&gt;_detail
        /// </summary>
        static void Blinked(string name, PersonMotion motion, Func<bool, Texture2D> shoot)
        {
            motion.Blinks = false;
            TickOnce(motion);
            var game = new List<Texture2D>();
            var detail = new List<Texture2D>();
            var seen = new List<string>();
            for (var i = 0; i < 3; i++)
            {
                if (i == 1) motion.Blink();
                if (i > 0) TickOnce(motion);
                seen.Add(motion.Blinking.ToString("0.00"));
                game.Add(shoot(false));
                detail.Add(shoot(true));
            }
            TickOnce(motion);
            Say("瞬き " + name + ": 効き " + string.Join("、", seen.ToArray()));
            if (seen[0] != "0.00" || seen[1] != "1.00") throw new InvalidOperationException(name + " が瞬かない");
            Save(Join(game), "blink_" + name + "_game");
            Save(Join(detail), "blink_" + name + "_detail");
        }

        /// <summary>目の玉のボーンの真ん中。子どものボーンは名前の頭が違うので、終わりで探す</summary>
        static Vector3 Sight(GameObject who)
        {
            var sum = Vector3.zero;
            var n = 0;
            foreach (var t in who.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.EndsWith(" LEye", StringComparison.Ordinal) && !t.name.EndsWith(" REye", StringComparison.Ordinal)) continue;
                sum += t.position;
                n++;
            }
            if (n == 0) throw new InvalidOperationException(who.name + " に目のボーンが無い");
            return sum / n;
        }

        /// <summary>撮影台で、顔の正面と斜め前の寄りを上下に並べる</summary>
        static void BlinkSheet(string name, Func<GameObject> make)
        {
            var who = make();
            var motion = who.GetComponentInChildren<PersonMotion>(true);
            using (var rig = new FaceStudy.Rig(FaceStudy.Lighting.Soft))
            {
                var p = Stand(who, rig);
                rig.Camera.fieldOfView *= 0.45f;
                motion.Blinks = false;
                motion.Restart();
                motion.Late();
                try
                {
                    Blinked(name, motion, detail =>
                    {
                        var nose = Sight(who) + Vector3.down * 0.02f;
                        var rows = new List<List<Texture2D>>();
                        foreach (var yaw in new[] { 0f, -40f })
                        {
                            rig.Place(nose + Round(p.face, yaw) * 0.32f, nose);
                            rows.Add(new List<Texture2D> { Crop(Frame(rig.Camera, detail), detail ? 1080 : 540) });
                        }
                        return Join(rows.ToArray());
                    });
                }
                finally
                {
                    motion.Close();
                }
            }
        }

        // ---- D. 作り ----------------------------------------------------------------

        static void Stats()
        {
            var sb = new StringBuilder();
            sb.AppendLine("| 人物 | ポリゴン数 | 頂点数 | ボーン数 | SkinnedMeshRenderer | ほかのレンダラー | マテリアル | シェーダー | テクスチャ | ブレンドシェイプ |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|---|");
            var faces = new StringBuilder();
            var mats = new StringBuilder();
            foreach (var s in Subjects())
            {
                Measure(s.name.Substring(2), s.make(), sb, faces, mats);
            }
            var seated = TakeFrom(BuildEnding.ScenePath, () =>
            {
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                    if (t.name == "Twin" && t.Find("Seated") != null) return t.gameObject;
                return null;
            });
            Measure("ending_twin", seated, sb, faces, mats);
            File.WriteAllText(Path.Combine(dir, "D_stats.md"), sb + "\n## 顔のボーン\n\n" + faces + "\n## マテリアル\n\n" + mats);
        }

        static void Measure(string name, GameObject who, StringBuilder sb, StringBuilder faces, StringBuilder mats)
        {
            int polygons = 0, vertices = 0, skins = 0, others = 0, blends = 0;
            var bones = new HashSet<Transform>();
            var materials = new List<Material>();
            foreach (var r in who.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = null;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null)
                {
                    skins++;
                    mesh = smr.sharedMesh;
                    foreach (var b in smr.bones) if (b != null) bones.Add(b);
                }
                else
                {
                    var f = r.GetComponent<MeshFilter>();
                    if (f == null) continue;
                    others++;
                    mesh = f.sharedMesh;
                }
                if (mesh == null) continue;
                vertices += mesh.vertexCount;
                blends += mesh.blendShapeCount;
                for (var i = 0; i < mesh.subMeshCount; i++) polygons += (int)mesh.GetIndexCount(i) / 3;
                foreach (var m in r.sharedMaterials) if (m != null && !materials.Contains(m)) materials.Add(m);
            }
            var shaders = new List<string>();
            var sizes = new List<string>();
            mats.AppendLine("- " + name);
            foreach (var m in materials)
            {
                if (!shaders.Contains(m.shader.name)) shaders.Add(m.shader.name);
                var maps = new List<string>();
                foreach (var prop in m.GetTexturePropertyNames())
                {
                    var t = m.GetTexture(prop);
                    if (t == null) continue;
                    maps.Add(string.Format("{0} {1}×{2} {3}", prop, t.width, t.height, t.filterMode));
                    var size = t.width + "×" + t.height;
                    if (!sizes.Contains(size)) sizes.Add(size);
                }
                mats.AppendFormat("  - {0}: 滑らかさ {1}、放射 {2}、アルファの切り抜き {3}、両面 {4}、{5}", m.name,
                    m.HasProperty("_Smoothness") ? m.GetFloat("_Smoothness").ToString("0.00") : "無し", m.IsKeywordEnabled("_EMISSION") ? "あり" : "無し",
                    m.IsKeywordEnabled("_ALPHATEST_ON") ? "あり" : "無し", m.HasProperty("_Cull") && m.GetFloat("_Cull") == 0f ? "はい" : "いいえ",
                    string.Join("、", maps.ToArray())).AppendLine();
            }
            sb.AppendFormat("| {0} | {1} | {2} | {3} | {4} | {5} | {6} | {7} | {8} | {9} |", name, polygons, vertices, bones.Count, skins, others,
                materials.Count, string.Join("、", shaders.ToArray()), string.Join("、", sizes.ToArray()), blends).AppendLine();
            var an = who.GetComponentInChildren<Animator>(true);
            var head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            var list = new List<string>();
            if (head != null)
                foreach (var t in head.GetComponentsInChildren<Transform>(true))
                    if (t != head && bones.Contains(t)) list.Add(t.name.Replace("Bip01 ", ""));
            faces.AppendFormat("- {0}（{1}）: {2}", name, list.Count, string.Join(", ", list.ToArray())).AppendLine();
        }
    }
}
