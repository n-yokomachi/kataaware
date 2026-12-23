using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 冒頭の回想（docs/scenario/00-prologue.md）の場面 <c>Prologue.unity</c> を組む。
    ///
    /// - 街路と路地の形と車と看板は <c>BuildPrologueStreet.cs</c>
    /// - 人とカットごとの段取り（どこに立ち、どう動き、どこから撮るか）は <c>BuildPrologueCast.cs</c>
    /// - 秒とカットの並びは <see cref="PrologueBeats"/>
    ///
    /// 座標は、目の持ち主（主人公）が原点に立って +z を向く。路地の口は z = 11 で、その先に大通りが横切る。
    /// 組み直すたびに作り直すので、手で触った値は残らない
    /// </summary>
    public static partial class BuildPrologue
    {
        public const string ScenePath = "Assets/Scenes/Prologue.unity";
        const string Generated = "Assets/Models/generated/prologue/";
        const string Materials = "Assets/Materials/Prologue/";
        const string Textures = "Assets/Textures/Prologue/";
        const string People = "Assets/Textures/Prologue/People/";

        [MenuItem("HalfAware/Build the prologue", false, 90)]
        public static void BuildMenu() { Debug.Log(Build()); }

        /// <summary>batchmode の入口</summary>
        public static void Batch() { Debug.Log(Build()); }

        public static string Build()
        {
            if (EditorApplication.isPlaying) return "再生中は組み直さない";
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) return "開いているシーンに未保存の変更がある。保存するか捨ててからもう一度";
            Folder("Assets/Models/generated", "prologue");
            Folder("Assets/Materials", "Prologue");
            Folder("Assets/Textures/Prologue", "People");
            Pictures();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var note = new StringBuilder();

            var root = new GameObject("Prologue").transform;
            var set = Street(root);
            var cam = Eye();
            var sun = Sun();
            var hud = BuildDrive.Screen();
            var director = new GameObject("Director").AddComponent<PrologueDirector>();
            var shots = Cast(root, set, note);
            director.Wire(shots, cam, sun, hud, Sounds());
            EditorUtility.SetDirty(director);
            // 組んだままの場面は最初のカットだけ出しておく
            foreach (var s in shots) foreach (var go in s.show) go.SetActive(false);
            foreach (var go in shots[0].show) go.SetActive(true);
            shots[0].sky.Apply(sun, cam);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuild();
            AssetDatabase.SaveAssets();
            return "回想を組んだ。\n" + note.ToString().TrimEnd();
        }

        static Camera Eye()
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = go.AddComponent<Camera>();
            // 自分の手と袖が 25 cm まで寄る
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 160f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
            go.AddComponent<AudioListener>();
            return cam;
        }

        static Light Sun()
        {
            var l = new GameObject("Directional Light").AddComponent<Light>();
            LightExtensions.GetUniversalAdditionalLightData(l);
            l.type = LightType.Directional;
            l.shadows = LightShadows.Soft;
            l.shadowStrength = 0.8f;
            return l;
        }

        static void AddToBuild()
        {
            var all = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in all) if (s.path == ScenePath) return;
            var at = 0;
            for (var i = 0; i < all.Count; i++) if (all[i].path.EndsWith("/Title.unity")) at = i + 1;
            all.Insert(at, new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = all.ToArray();
        }

        // ---- 音 ------------------------------------------------------------------------

        static PrologueDirector.Cue Voice(string name, string file, PrologueCut from, float at, PrologueCut to, float until, float volume,
            float rise = 0f, float fall = 0f, bool loop = false, float pitch = 1f)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/" + file + ".wav");
            if (clip == null) throw new System.InvalidOperationException("音が無い: " + file);
            return new PrologueDirector.Cue
            {
                name = name, clip = clip, from = PrologueBeats.From(from) + at, to = PrologueBeats.From(to) + until,
                volume = volume, rise = rise, fall = fall, loop = loop, pitch = pitch,
            };
        }

        /// <summary>
        /// 音。街のざわめきは光が替わる瞬間に切れて、焼かれる音だけが残る。止まった街から先は、足音の数と自分の息で迫る。
        /// 黒い雲が降りると足音が消え、ジャックへ入り込む所で挿す音とノイズが鳴る
        /// </summary>
        static PrologueDirector.Cue[] Sounds()
        {
            var list = new List<PrologueDirector.Cue>();
            System.Action<PrologueDirector.Cue> put = list.Add;
            // 街
            put(Voice("Crowd", "CrowdLoop", PrologueCut.Called, 0f, PrologueCut.Turned, 0f, 0.5f, 0.8f, 0f, true));
            put(Voice("Traffic", "DriveSealed", PrologueCut.Called, 0f, PrologueCut.Turned, 0f, 0.1f, 0.8f, 0f, true, 0.8f));
            for (var i = 0; i < 20; i++)
                put(Voice("Walk" + i, "Concrete" + (1 + i % 4), PrologueCut.Called, 0.3f + i * 0.58f, PrologueCut.Called, 1.2f + i * 0.58f, 0.3f));
            // 光が替わる
            put(Voice("Turned", "SignalCut", PrologueCut.Turned, 0f, PrologueCut.Burned, 0f, 0.75f));
            put(Voice("Burned", "SignalGlitch", PrologueCut.Burned, 0f, PrologueCut.Stopped, 0.4f, 0.5f, 0f, 0.4f, false, 0.7f));
            // 止まった街と、逃げる人
            put(Voice("Panic", "CrowdLoop", PrologueCut.Stopped, 0f, PrologueCut.Cloud, 0.8f, 0.55f, 1.5f, 0.8f, true, 1.22f));
            for (var i = 0; i < 46; i++)
            {
                var at = 0.4f + i * 0.21f + Mathf.Repeat(i * 0.618f, 1f) * 0.12f;
                var near = Mathf.Clamp01(at / 6f);
                put(Voice("Rush" + i, i % 3 == 0 ? "HardFloor" + (1 + i % 7) : "Concrete" + (1 + i % 4), PrologueCut.Stopped, at,
                    PrologueCut.Stopped, at + 0.9f, 0.18f + near * 0.4f, 0f, 0f, false, 1.05f + Mathf.Repeat(i * 0.37f, 1f) * 0.25f));
            }
            put(Voice("Breath", "Breathing", PrologueCut.Stopped, 1f, PrologueCut.Cloud, 0f, 0.5f, 1f, 0.6f, true, 1.45f));
            // 黒い雲。低いうなりだけになる
            put(Voice("Swarm", "DriveSealed", PrologueCut.Flight, 1f, PrologueCut.Fallen, 3.5f, 0.42f, 4f, 2.5f, true, 0.42f));
            put(Voice("Hiss", "RoomTone", PrologueCut.Cloud, 0f, PrologueCut.Fading, 0.5f, 0.5f, 2f, 1f, true, 1.9f));
            for (var i = 0; i < 11; i++)
                put(Voice("Flee" + i, "Concrete" + (1 + i % 4), PrologueCut.Refuge, i * 0.27f, PrologueCut.Refuge, 0.9f + i * 0.27f, 0.6f, 0f, 0f, false, 1.1f));
            put(Voice("Gasp", "Breathing", PrologueCut.Refuge, 0f, PrologueCut.Fallen, 1.5f, 0.6f, 0.2f, 1.2f, true, 1.5f));
            // 入り込む
            put(Voice("Plug", "JackPlug", PrologueCut.Entered, 0.9f, PrologueCut.Fallen, 0f, 0.9f));
            put(Voice("Noise", "SignalGlitch", PrologueCut.Entered, 1.2f, PrologueCut.Fallen, 0.2f, 0.6f, 0.2f, 0.2f));
            // 倒れて、口を通り過ぎる足音
            for (var i = 0; i < 9; i++)
                put(Voice("Pass" + i, "Concrete" + (1 + (i + 2) % 4), PrologueCut.Fallen, 0.8f + i * 0.42f, PrologueCut.Fallen, 1.7f + i * 0.42f, 0.2f, 0f, 0f, false, 0.95f));
            // 夜。目覚めの前の息がここから始まる
            put(Voice("Rain", "RainLoop", PrologueCut.Night, 0f, PrologueCut.Night, 4f, 0.4f, 0.1f, 0.9f, true));
            put(Voice("Night", "Breathing", PrologueCut.Night, 0.8f, PrologueCut.Night, 4f, 0.35f, 0.8f, 0f, true));
            return list.ToArray();
        }

        // ---- マテリアルとテクスチャ --------------------------------------------------------

        static void Pictures()
        {
            Picture("Signs", false, FilterMode.Bilinear, true);
            Picture("AdOn", false, FilterMode.Bilinear, true);
            Picture("AdOff", false, FilterMode.Bilinear, true);
            Picture("AdBlank", false, FilterMode.Bilinear, true);
            Picture("BusFront", false, FilterMode.Bilinear, true);
            Picture("Swarm", true, FilterMode.Point, false);
            Picture("Glow", false, FilterMode.Bilinear, true);
        }

        static void Picture(string name, bool alpha, FilterMode filter, bool mips)
        {
            var imp = AssetImporter.GetAtPath(Textures + name + ".png") as TextureImporter;
            if (imp == null) throw new System.InvalidOperationException("テクスチャが無い（tools/make-prologue.py で描く）: " + name);
            imp.textureType = TextureImporterType.Default;
            imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            imp.wrapMode = TextureWrapMode.Clamp;
            imp.filterMode = filter;
            imp.mipmapEnabled = mips;
            imp.maxTextureSize = 512;
            imp.SaveAndReimport();
        }

        static Texture2D Tex(string path)
        {
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (t == null) throw new System.InvalidOperationException("テクスチャが無い: " + path);
            return t;
        }

        static Material Keep(string name, string shader)
        {
            var path = Materials + name + ".mat";
            var s = Shader.Find(shader);
            if (s == null) throw new System.InvalidOperationException("シェーダーが無い: " + shader);
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(s) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = s;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>光を受ける面。tex は Assets/Textures からの名（無ければ色だけ）</summary>
        static Material Lit(string name, Color colour, float smooth, string tex = null, Vector2 tiling = default(Vector2))
        {
            var m = Keep(name, "Universal Render Pipeline/Lit");
            m.SetTexture("_BaseMap", tex == null ? null : Tex("Assets/Textures/" + tex + ".png"));
            m.SetTextureScale("_BaseMap", tiling == default(Vector2) ? Vector2.one : tiling);
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 0f);
            m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            return m;
        }

        /// <summary>自分で光る面。clip を立てると α で切り抜く</summary>
        static Material Bright(string name, Color colour, string tex = null, bool clip = false, bool both = false)
        {
            var m = Keep(name, "Universal Render Pipeline/Unlit");
            m.SetTexture("_BaseMap", tex == null ? null : Tex("Assets/Textures/" + tex + ".png"));
            m.SetColor("_BaseColor", colour);
            m.SetFloat("_AlphaClip", clip ? 1f : 0f);
            m.SetFloat("_Cutoff", 0.5f);
            m.SetFloat("_Cull", both ? 0f : 2f);
            if (clip) m.EnableKeyword("_ALPHATEST_ON");
            else m.DisableKeyword("_ALPHATEST_ON");
            m.renderQueue = clip ? 2450 : -1;
            return m;
        }

        /// <summary>加算で重ねる灯り</summary>
        static Material Glow(string name, Color colour, string tex = "Prologue/Glow")
        {
            var m = Keep(name, "HalfAware/RoadGlow");
            m.SetTexture("_BaseMap", Tex("Assets/Textures/" + tex + ".png"));
            m.SetColor("_BaseColor", colour);
            return m;
        }

        // ---- 道具 ------------------------------------------------------------------------

        static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }

        static Transform Child(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>板を一枚。表は法線 face の側</summary>
        static GameObject Plate(Transform parent, string name, Material mat, Vector3 at, Vector3 face, float wide, float high)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            // Quad の表は -z
            go.transform.localRotation = Quaternion.LookRotation(-face, Mathf.Abs(face.y) > 0.9f ? Vector3.forward : Vector3.up);
            go.transform.localScale = new Vector3(wide, high, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f);
        }
    }
}
