using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 冒頭の回想の人と、14 のカットの段取り。
    ///
    /// 体は模型ごとに一つだけ置き（<see cref="Body"/>）、カットごとの役（<see cref="StagedActor"/>）が使い回す。
    /// 座標は主人公が原点に立って +z を向く。yaw は 0 で +z、180 で目の方を向く。
    ///
    /// **終盤の場面と対になる所**: つないだ手は <see cref="HandsCut"/>、離れる手は <see cref="PartedCut"/>。
    /// 終盤でつなぎ直す手の左右や袖を替える時は、この二つと <see cref="Blue"/>・<see cref="Yellow"/> を替える
    /// </summary>
    public static partial class BuildPrologue
    {
        /// <summary>主人公の上着と、姉妹の上着の色</summary>
        static readonly Color Yellow = new Color(0.98f, 0.70f, 0.13f), Blue = new Color(0.20f, 0.42f, 0.78f);

        const string Mother = "Female_Adult_05";
        const int Idle = 0, Walk = 1, Run = 2;

        /// <summary>置いた体</summary>
        sealed class Body
        {
            public GameObject root;
            public StagedActor.Rig rig;
            public SkinnedMeshRenderer[] skins;
        }

        static readonly Dictionary<string, Body> bodies = new Dictionary<string, Body>();
        static Transform company;

        /// <summary>組み立ての途中の一カット</summary>
        sealed class Cut
        {
            public PrologueShot shot = new PrologueShot();
            public Transform root;
            public Vector3 origin;
            public readonly List<GameObject> show = new List<GameObject>();
            public readonly List<StagedActor> cast = new List<StagedActor>();
            public readonly List<SwarmMesh> swarms = new List<SwarmMesh>();
            public readonly List<PersonDissolve> dust = new List<PersonDissolve>();
            public readonly List<PrologueSlide> slides = new List<PrologueSlide>();

            public PrologueShot Done()
            {
                shot.show = show.ToArray();
                shot.cast = cast.ToArray();
                shot.swarms = swarms.ToArray();
                shot.dust = dust.ToArray();
                shot.slides = slides.ToArray();
                shot.eyeFrom += origin;
                shot.eyeTo += origin;
                shot.lookFrom += origin;
                shot.lookTo += origin;
                return shot;
            }

            /// <summary>目の置き場と見る所。ahead は長さのあいだに進む量</summary>
            public void Look(Vector3 at, Vector3 look, float fov, Vector3 ahead = default(Vector3))
            {
                shot.eyeFrom = at;
                shot.lookFrom = look;
                shot.eyeTo = at + ahead;
                shot.lookTo = look + ahead;
                shot.fovFrom = shot.fovTo = fov;
            }

            public void Show(params GameObject[] what) { show.AddRange(what); }
        }

        static PrologueShot[] Cast(Transform root, Stage stage, StringBuilder note)
        {
            bodies.Clear();
            company = Child(root, "Bodies");
            var shots = new List<PrologueShot>
            {
                CalledCut(root, stage), HandsCut(root, stage), CityCut(root, stage), TurnedCut(root, stage), BurnedCut(root, stage),
                StoppedCut(root, stage), FlightCut(root, stage), PartedCut(root, stage), CloudCut(root, stage), RefugeCut(root, stage),
                EnteredCut(root, stage), FallenCut(root, stage), FadingCut(root, stage), NightCut(root, stage),
            };
            note.AppendLine("体 " + bodies.Count + " 人");
            foreach (var b in bodies.Values)
            {
                b.root.SetActive(false);
                b.rig.body.SetPositionAndRotation(b.rig.seat, Quaternion.identity);
            }
            return shots.ToArray();
        }

        // ---- 体 ------------------------------------------------------------------------

        static Body Of(string model)
        {
            Body b;
            if (bodies.TryGetValue(model, out b)) return b;
            b = model == "Me" ? Heroine(false) : model == "Sister" ? Heroine(true) : Crowd(model);
            bodies.Add(model, b);
            return b;
        }

        static Body Crowd(string model)
        {
            var rig = BuildAlleyCrowd.Evacuee(company, model, Generated, Materials, People);
            Napes(rig);
            return new Body { root = rig.body.parent.gameObject, rig = rig, skins = rig.body.GetComponentsInChildren<SkinnedMeshRenderer>(true) };
        }

        /// <summary>
        /// 主人公と姉妹。どちらも主人公の模型に、色を替えた上着を着せる。姉妹は模型ごと裏返す（本編の片割れと同じ）。
        /// 主人公の頭は目の前に出るので描かない
        /// </summary>
        static Body Heroine(bool sister)
        {
            var root = Child(company, sister ? "Sister" : "Me");
            var her = BuildRocketboxProtagonist.Build(root, false);
            if (sister) her.transform.localScale = new Vector3(-1f, 1f, 1f);
            var an = her.GetComponent<Animator>();
            an.runtimeAnimatorController = null;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.name != "Jacket") continue;
                var ms = smr.sharedMaterials;
                ms[0] = Coat(sister ? "SisterCoat" : "MyCoat", ms[0], sister ? Blue : Yellow);
                smr.sharedMaterials = ms;
            }
            var rig = BuildAlleyCrowd.Measure(root, her, an, new[] { SkinPoint.BodyOf(her.transform) }, true);
            rig.mirrored = sister;
            her.name = sister ? "SisterFigure" : "MyFigure";
            if (!sister) PlaceProtagonist.SplitHead(her);
            return new Body { root = root.gameObject, rig = rig, skins = her.GetComponentsInChildren<SkinnedMeshRenderer>(true) };
        }

        /// <summary>革の上着のテクスチャの濃淡だけを残して色を替える</summary>
        static Material Coat(string name, Material leather, Color colour)
        {
            var from = AssetDatabase.GetAssetPath(leather.GetTexture("_BaseMap"));
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(from));
            var px = t.GetPixels();
            var sum = 0f;
            foreach (var c in px) sum += c.grayscale;
            var mean = Mathf.Max(0.01f, sum / px.Length);
            for (var i = 0; i < px.Length; i++)
            {
                var k = Mathf.Clamp(px[i].grayscale / mean, 0.55f, 1.35f);
                px[i] = new Color(colour.r * k, colour.g * k, colour.b * k, 1f);
            }
            t.SetPixels(px);
            var path = Textures + name + ".png";
            File.WriteAllBytes(path, t.EncodeToPNG());
            Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp.maxTextureSize != 512) { imp.maxTextureSize = 512; imp.SaveAndReimport(); }
            var m = AssetDatabase.LoadAssetAtPath<Material>(Materials + name + ".mat");
            if (m == null)
            {
                m = new Material(leather) { name = name };
                AssetDatabase.CreateAsset(m, Materials + name + ".mat");
            }
            m.shader = leather.shader;
            m.CopyPropertiesFromMaterial(leather);
            m.name = name;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(path));
            m.SetFloat("_Smoothness", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>うなじの光。暈と芯の二枚を首のボーンに付ける</summary>
        static void Napes(StagedActor.Rig rig)
        {
            var neck = rig.animator.GetBoneTransform(HumanBodyBones.Neck);
            rig.animator.GetBoneTransform(HumanBodyBones.Hips);
            // 首のボーンは立ちの形のまま。人の向きは +z
            var at = neck.position + StagedActor.NapeOffset + Vector3.back * 0.035f;
            rig.napes = new Renderer[2];
            for (var i = 0; i < 2; i++)
            {
                var size = i == 0 ? 0.24f : 0.07f;
                var go = Plate(rig.body.parent, i == 0 ? "NapeHalo" : "NapeCore", Glow("Nape", Color.white), Vector3.zero, Vector3.back, size, size);
                go.transform.position = at + Vector3.back * (0.004f * i);
                go.transform.SetParent(neck, true);
                rig.napes[i] = go.GetComponent<MeshRenderer>();
            }
        }

        // ---- 役 ------------------------------------------------------------------------

        static Cut Begin(Transform root, PrologueCut which, Vector3 origin, params GameObject[] show)
        {
            var c = new Cut { root = Child(root, "Cut" + ((int)which + 1).ToString("00") + "_" + which), origin = origin };
            c.root.localPosition = origin;
            c.shot.name = which.ToString();
            c.Show(show);
            c.Show(c.root.gameObject);
            return c;
        }

        /// <summary>役を一つ。points が一つなら立ったまま</summary>
        static StagedActor Role(Cut c, string model, Vector3[] points, float yaw, StagedActor.Pace[] pace, params StagedActor.Step[] steps)
        {
            var b = Of(model);
            var a = Child(c.root, model).gameObject.AddComponent<StagedActor>();
            a.Model = b.rig;
            var n = c.cast.Count;
            a.Script = new StagedActor.Part
            {
                lag = Mathf.Repeat(n * 0.618f, 1f), points = points, yaw = yaw, pace = pace, steps = steps,
            };
            c.cast.Add(a);
            c.Show(b.root);
            return a;
        }

        static StagedActor.Pace P(float at, float speed) { return new StagedActor.Pace { at = at, speed = speed }; }

        static StagedActor.Step S(int clip, float from = 0f, float at = 0f, float fade = 0.25f, float rate = 1f)
        {
            return new StagedActor.Step
            {
                clip = clip, from = from, at = at, fade = fade, rate = rate,
                play = clip == Idle ? StagedActor.Play.Loop : StagedActor.Play.Travel,
            };
        }

        static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

        static Vector3 Ahead(float yaw) { return Quaternion.Euler(0f, yaw, 0f) * Vector3.forward; }

        /// <summary>まっすぐ歩く人・走る人</summary>
        static StagedActor Mover(Cut c, string model, float x, float z, float yaw, int clip, float speed, float phase)
        {
            var from = V(x, 0f, z);
            return Role(c, model, new[] { from, from + Ahead(yaw) * 40f }, yaw, new[] { P(0f, speed) }, S(clip, phase));
        }

        /// <summary>立っている人</summary>
        static StagedActor Stander(Cut c, string model, float x, float z, float yaw, float phase = 0f)
        {
            return Role(c, model, new[] { V(x, 0f, z) }, yaw, new StagedActor.Pace[0], S(Idle, phase));
        }

        static StagedActor Do(StagedActor a, StagedActor.Act act)
        {
            var p = a.Script;
            var list = new List<StagedActor.Act>(p.acts) { act };
            p.acts = list.ToArray();
            return a;
        }

        static StagedActor.Act A(StagedActor.Kind kind, float at, float rise, Vector3 a = default(Vector3), float amount = 1f, float hold = 0f, float fall = 0f, bool left = false)
        {
            return new StagedActor.Act { kind = kind, at = at, rise = rise, a = a, amount = amount, hold = hold, fall = fall, left = left };
        }

        /// <summary>手を伸ばす。点と向きは space から見た物</summary>
        static StagedActor.Act Hand(bool left, Transform space, Vector3 at, Vector3 fingers, Vector3 back, Vector3 elbow, float curl, float grip, float from = -1f, float rise = 0f)
        {
            return new StagedActor.Act
            {
                kind = StagedActor.Kind.Reach, left = left, space = space, a = at, b = fingers, c = back, d = elbow,
                curl = curl, grip = grip, at = from, rise = rise, amount = 1f,
            };
        }

        /// <summary>うなじの光を消す・橙のままにする</summary>
        static void Burnt(StagedActor a, float at, float fade)
        {
            a.Script.burntAt = at;
            a.Script.burntFor = fade;
        }

        /// <summary>目の持ち主。体は歩いても、目と手は滑らかに進む</summary>
        static StagedActor Me(Cut c, float speed, float phase, float yaw = 0f)
        {
            var me = speed > 0f ? Mover(c, "Me", 0f, 0f, yaw, Walk, speed, phase) : Stander(c, "Me", 0f, 0f, yaw);
            me.Script.smooth = true;
            return me;
        }

        static SwarmMesh Swarm(Cut c, string name, Material mat, SwarmMesh.Spec spec)
        {
            var go = new GameObject(name);
            go.transform.SetParent(c.root, false);
            var s = go.AddComponent<SwarmMesh>();
            s.Plan = spec;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            c.swarms.Add(s);
            return s;
        }

        static SwarmMesh.Spec Bank(int count, float small, float large, Vector3 centre, Vector3 extent, Vector3 drift, float churn, int seed)
        {
            return new SwarmMesh.Spec { shape = SwarmMesh.Shape.Bank, count = count, size = new Vector2(small, large), centre = centre, extent = extent, drift = drift, churn = churn, seed = seed, round = 0.85f };
        }

        static Material Black() { return Bright("SwarmBlack", new Color(0.055f, 0.055f, 0.075f), "Prologue/Swarm", true); }
        static Material Mote() { return Bright("SwarmMote", new Color(0.03f, 0.03f, 0.04f), "Prologue/Swarm", true); }
        static Material Smoke() { return Bright("Smoke", new Color(0.30f, 0.27f, 0.27f), "Prologue/Swarm", true); }
        static Material PaleSmoke() { return Bright("SmokePale", new Color(0.72f, 0.68f, 0.68f), "Prologue/Swarm", true); }
        static Material Spark() { return Glow("Spark", new Color(2.6f, 1.4f, 0.4f)); }

        static Transform Park(Cut c, string name, string shape, int paint, bool on, Vector3 at, float yaw)
        {
            var t = Vehicle(c.root, name, shape, Paint(shape + paint.ToString("x6"), paint), on);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, yaw, 0f);
            return t;
        }

        static void Slide(Cut c, Transform what, Vector3 to, float yawTo, float at, float seconds, bool ease)
        {
            c.slides.Add(new PrologueSlide
            {
                what = what, from = what.localPosition, to = to, yawFrom = what.localEulerAngles.y, yawTo = yawTo,
                at = at, seconds = seconds, ease = ease,
            });
        }

        // ---- 光 ------------------------------------------------------------------------

        static readonly Vector3 SunAim = new Vector3(31f, 171f, 0f);

        static DriveSky Day()
        {
            return new DriveSky
            {
                sky = Hex(0xe7c9a4), haze = Hex(0xe7c9a4), density = 0.0135f, sun = Hex(0xffc988), power = 2.1f, aim = SunAim,
                lift = Hex(0xa9b4c8), ground = Hex(0x6a5a4e),
            };
        }

        static DriveSky TurnedSky()
        {
            var s = Day();
            s.sky = s.haze = Hex(0xb98a68);
            s.sun = Hex(0xffa860);
            s.power = 1.3f;
            s.lift = Hex(0x80828e);
            s.ground = Hex(0x54443c);
            return s;
        }

        static DriveSky Dusk(float light, float density)
        {
            return new DriveSky
            {
                sky = Hex(0x4a4e5e), haze = Hex(0x4a4e5e), density = density, sun = Hex(0xff9a60), power = 0.75f, aim = SunAim,
                lift = Hex(0x7a849c) * light, ground = Hex(0x3e383c) * light,
            };
        }

        // ---- 1 呼ばれる ------------------------------------------------------------------

        static readonly Vector3 MyReach = new Vector3(0.16f, 1.20f, 0.62f), HerReach = new Vector3(0.27f, 1.08f, 0.98f);

        /// <summary>前を行く母と、母へ伸ばす自分の右手。最初と、消えていくカットの両方で使う</summary>
        static StagedActor Pair(Cut c, float speed, bool still, out StagedActor mother)
        {
            var me = Me(c, speed, 0.32f);
            Do(me, Hand(false, me.transform, MyReach, V(0.12f, 0.12f, 1f), V(-0.75f, 0.65f, 0f), V(0.7f, -1f, 0f), 0.28f, 0.2f, still ? -1f : 0.7f, 0.9f));
            mother = speed > 0f ? Mover(c, Mother, 0.42f, 1.42f, 4f, Walk, speed, 0.12f) : Stander(c, Mother, 0.42f, 1.42f, 4f);
            if (still) mother.Script.steps = new[] { S(Walk, 0.12f) };
            mother.Script.points = new[] { V(0.42f, 0f, 1.42f), V(0.42f, 0f, 41.42f) };
            mother.Script.smooth = true;
            mother.Script.turnFixed = true;
            Do(mother, A(StagedActor.Kind.Lean, still ? -1f : 0.4f, 0.9f, V(-4f, 3f, -14f)));
            Do(mother, Hand(true, me.transform, HerReach, V(-0.1f, -0.1f, -1f), V(-0.3f, 1f, 0f), V(-0.4f, -1f, 0.3f), 0.3f, 0.2f, still ? -1f : 0.4f, 0.9f));
            var look = A(StagedActor.Kind.Watch, still ? -1f : 0.5f, 0.6f, V(-0.2f, 1.45f, 0f), 1f, still ? 0f : 3.2f, 0.8f);
            look.space = me.transform;
            Do(mother, look);
            return me;
        }

        /// <summary>歩く人の並び。model, x, z, 向き, 速さ, 歩きの頭</summary>
        static void Strollers(Cut c, float pace)
        {
            Mover(c, "Male_Adult_04", -1.15f, 2.6f, 0f, Walk, 1.05f * pace, 0.1f);
            Mover(c, "Business_Female_02", -0.45f, 4.1f, 0f, Walk, 1.2f * pace, 0.5f);
            Mover(c, "Business_Male_04", -2.1f, 7.4f, 176f, Walk, 1.25f * pace, 0.3f);
            Mover(c, "Male_Adult_08", 1.75f, 5.6f, 180f, Walk, 1.15f * pace, 0.2f);
            Mover(c, "Female_Adult_11", 2.4f, 5.0f, 0f, Walk, 1.1f * pace, 0.7f);
            Mover(c, "Male_Adult_13", 1.5f, 11.5f, 182f, Walk, 1.3f * pace, 0.4f);
            Mover(c, "Delivery_Male_01", -3.0f, 6.8f, 0f, Walk, 1.35f * pace, 0.8f);
            Mover(c, "Female_Adult_04", -1.3f, 12.6f, 178f, Walk, 1.2f * pace, 0.15f);
            Mover(c, "Business_Male_07", 2.9f, 8.4f, 0f, Walk, 1.1f * pace, 0.6f);
            Mover(c, "Female_Adult_12", 0.5f, 8.8f, 0f, Walk, 1.2f * pace, 0.9f);
        }

        static PrologueShot CalledCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Called, Vector3.zero, s.street, s.powerOn, s.signs, s.adOn);
            StagedActor mother;
            Pair(c, 1.1f, false, out mother);
            Strollers(c, 1f);
            var bus = Park(c, "Bus", "Bus", 0xb81c1c, true, V(-3.6f, 0f, 19f), 0f);
            Slide(c, bus, V(-3.6f, 0f, 26f), 0f, 0f, 5f, false);
            var cab = Park(c, "Cab", "Cab", 0x16181d, true, V(3.4f, 0f, 34f), 180f);
            Slide(c, cab, V(3.4f, 0f, 17f), 180f, 0f, 5f, true);
            c.Look(V(-0.04f, 1.55f, -0.1f), V(0.1f, 1.33f, 1.5f), 60f, V(0f, 0f, 5.5f));
            c.shot.steps = 1.75f;
            c.shot.bob = 0.018f;
            c.shot.shake = 0.35f;
            c.shot.sky = Day();
            return c.Done();
        }

        // ---- 2 つないだ手 ----------------------------------------------------------------

        static PrologueShot HandsCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Hands, V(0f, 0f, 5.6f), s.street, s.powerOn, s.signs, s.adOn);
            var me = Me(c, 1.1f, 0.1f);
            var her = Mover(c, "Sister", -0.68f, 0.08f, 3f, Walk, 1.1f, 0.16f);
            her.Script.smooth = true;
            her.Script.turnFixed = true;
            var t = V(-0.35f, 0.98f, 0.36f);
            Do(me, Hand(true, me.transform, t + V(0.035f, 0f, 0f), V(-0.05f, -0.35f, 1f), V(1f, 0.1f, 0.05f), V(-0.3f, -1f, -0.5f), 0.75f, 0.7f));
            Do(her, Hand(false, me.transform, t + V(-0.035f, 0.01f, 0.01f), V(0.05f, -0.5f, 1f), V(-1f, 0.1f, 0.05f), V(0.3f, -1f, -0.5f), 0.85f, 0.7f));
            Mover(c, "Business_Male_02", 0.75f, 2.2f, 0f, Walk, 1.15f, 0.2f);
            Mover(c, "Female_Adult_12", -1.75f, 2.5f, 0f, Walk, 1.05f, 0.6f);
            Mover(c, "Female_Adult_11", -2.3f, 6.4f, 178f, Walk, 1.2f, 0.4f);
            c.Look(V(-0.12f, 1.62f, -0.12f), V(-0.36f, 0.93f, 0.55f), 40f, V(0f, 0f, 3.3f));
            c.shot.steps = 1.75f;
            c.shot.bob = 0.016f;
            c.shot.shake = 0.3f;
            c.shot.sky = Day();
            return c.Done();
        }

        // ---- 3 ナーヴ・ターミナルの街 / 4 光が替わる ----------------------------------------

        static Cut cityCut;

        static PrologueShot CityCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.City, V(0f, 0f, 3f), s.street, s.powerOn, s.signs, s.adOn);
            var turn = PrologueBeats.Length(PrologueCut.City);
            var list = new[]
            {
                new object[] { "Business_Male_06", -0.62f, 1.6f, 0.1f }, new object[] { "Female_Adult_09", 0.58f, 1.85f, 0.45f },
                new object[] { "Male_Adult_02", -1.7f, 2.6f, 0.7f }, new object[] { "Business_Female_03", 1.65f, 2.9f, 0.2f },
                new object[] { "Male_Adult_10", 0.02f, 3.3f, 0.85f }, new object[] { "Female_Adult_07", -1.05f, 4.1f, 0.35f },
                new object[] { "Male_Adult_16", 2.6f, 4.2f, 0.55f }, new object[] { "Male_Adult_01", -2.75f, 4.5f, 0.05f },
                new object[] { "Female_Adult_02", 1.05f, 5.1f, 0.62f }, new object[] { "Business_Male_04", -0.32f, 6.1f, 0.25f },
                new object[] { "Business_Female_01", 0.6f, 7.4f, 0.8f }, new object[] { "Male_Adult_09", -1.9f, 7.6f, 0.5f },
            };
            for (var i = 0; i < list.Length; i++)
            {
                var late = Mathf.Repeat(i * 0.618f, 1f);
                var a = Mover(c, (string)list[i][0], (float)list[i][1], (float)list[i][2], 0f, Walk, 0.95f, (float)list[i][3]);
                // 気づく早さは人ごとに違う。足が止まり、体が跳ねてから手がうなじへ行く
                var stop = turn + 0.04f + late * 0.22f;
                a.Script.pace = new[] { P(0f, 0.95f), P(stop, 0.95f), P(stop + 0.28f, 0f) };
                a.Script.steps = new[] { S(Walk, (float)list[i][3]), S(Idle, late, stop + 0.05f, 0.3f) };
                Do(a, A(StagedActor.Kind.Lean, stop, 0.14f, V((late - 0.5f) * 14f, i % 3 == 0 ? 16f : -11f, (late - 0.5f) * 20f)));
                Do(a, A(StagedActor.Kind.Head, stop, 0.12f, V(i % 2 == 0 ? 20f : -18f, (late - 0.5f) * 30f, (late - 0.5f) * 16f)));
                if (i % 4 != 3) Do(a, A(StagedActor.Kind.Nape, stop + 0.12f + late * 0.2f, 0.2f, default(Vector3), 1f, 0f, 0f, i % 3 == 2));
                if (i % 4 == 1) Do(a, A(StagedActor.Kind.Nape, stop + 0.2f, 0.22f, default(Vector3), 1f, 0f, 0f, i % 3 != 2));
                Do(a, A(StagedActor.Kind.Tremble, stop + 0.1f, 0.1f, V(1.6f, 0f, 0f)));
                a.Script.napeBurnt = new Color(1.9f, 0.72f, 0.16f);
                Burnt(a, turn, 0f);
            }
            c.Look(V(0f, 1.55f, -0.25f), V(0.05f, 2.2f, 4f), 62f, V(0f, 0f, 3.8f));
            c.shot.steps = 1.6f;
            c.shot.bob = 0.014f;
            c.shot.shake = 0.3f;
            c.shot.sky = Day();
            var bus = Park(c, "Bus", "Bus", 0xb81c1c, true, V(-4f, 0f, 17f), 0f);
            Slide(c, bus, V(-4f, 0f, 21f), 0f, 0f, turn, false);
            var cab = Park(c, "Cab", "Cab", 0x16181d, true, V(3.5f, 0f, 25f), 180f);
            Slide(c, cab, V(3.5f, 0f, 14f), 180f, 0f, turn, false);
            cityCut = c;
            return c.Done();
        }

        static PrologueShot TurnedCut(Transform root, Stage s)
        {
            var from = cityCut;
            var c = new Cut { root = from.root, origin = Vector3.zero };
            c.shot.name = PrologueCut.Turned.ToString();
            foreach (var go in from.show)
                if (go != s.powerOn && go != s.adOn) c.Show(go);
            c.Show(s.powerOff, s.adOff);
            c.cast.AddRange(from.cast);
            c.slides.AddRange(from.slides);
            c.shot.carried = PrologueBeats.Length(PrologueCut.City);
            c.shot.eyeFrom = from.shot.eyeTo;
            c.shot.lookFrom = from.shot.lookTo;
            c.shot.eyeTo = from.shot.eyeTo + V(0f, -0.02f, 0.12f);
            c.shot.lookTo = from.shot.lookTo + V(0f, -0.1f, 0.12f);
            c.shot.fovFrom = c.shot.fovTo = from.shot.fovTo;
            c.shot.shake = 0.5f;
            c.shot.sky = TurnedSky();
            return c.Done();
        }

        // ---- 5 焼かれる ------------------------------------------------------------------

        static PrologueShot BurnedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Burned, V(0f, 0f, 6f), s.street, s.powerOff, s.signs, s.adOff);
            var a = Stander(c, "Business_Male_06", 0f, 0.8f, -12f);
            Do(a, A(StagedActor.Kind.Lean, 0f, 0.2f, V(-4f, -8f, 6f)));
            Do(a, A(StagedActor.Kind.Head, 0f, 0.15f, V(-22f, 8f, -6f), 1f, 0.5f, 0.3f));
            Do(a, A(StagedActor.Kind.Head, 0.6f, 0.3f, V(24f, -6f, 8f)));
            Do(a, A(StagedActor.Kind.Lean, 0.6f, 0.5f, V(5f, 22f, -6f)));
            Do(a, A(StagedActor.Kind.Tremble, 0f, 0.05f, V(2.2f, 0f, 0f)));
            Do(a, A(StagedActor.Kind.Nape, 0.35f, 0.2f));
            Do(a, A(StagedActor.Kind.Nape, 0.7f, 0.25f, default(Vector3), 1f, 0f, 0f, true));
            var others = new[] { "Female_Adult_09", "Male_Adult_02", "Business_Female_03" };
            for (var i = 0; i < others.Length; i++)
            {
                var b = Stander(c, others[i], i == 0 ? -0.95f : i == 1 ? 0.95f : 0.35f, i == 2 ? 4.1f : 2.4f + i * 0.3f, i == 0 ? 20f : -16f, i * 0.3f);
                Do(b, A(StagedActor.Kind.Lean, 0.1f, 0.6f, V(0f, 34f, i * 8f)));
                Do(b, A(StagedActor.Kind.Nape, -0.5f, 0.2f, default(Vector3), 1f, 0f, 0f, i == 0));
                Do(b, A(StagedActor.Kind.Nape, 0.2f, 0.3f, default(Vector3), 1f, 0f, 0f, i != 0));
                Do(b, A(StagedActor.Kind.Tremble, -1f, 0.1f, V(2f, 0f, 0f)));
                Do(b, A(StagedActor.Kind.Kneel, 0.3f + i * 0.2f, 0.55f));
                b.Script.grounded = true;
            }
            foreach (var x in c.cast)
            {
                x.Script.napeBurnt = new Color(2.4f, 0.9f, 0.2f);
                Burnt(x, -1f, 0f);
            }
            a.Pose(0f);
            var nape = c.root.InverseTransformPoint(a.Model.napes[0].transform.position);
            Lamp(c.root, "Burn", nape + V(-0.05f, 0.05f, -0.2f), Hex(0xff6a1c), 1.6f, 2.2f);
            Swarm(c, "Sparks", Spark(), Bank(60, 0.008f, 0.03f, nape + V(0f, -0.02f, -0.05f), V(0.16f, 0.14f, 0.05f), V(0.05f, 0.16f, -0.12f), 0.05f, 5));
            Swarm(c, "Fume", PaleSmoke(), Bank(70, 0.03f, 0.11f, nape + V(-0.02f, 0.06f, -0.02f), V(0.07f, 0.30f, 0.05f), V(-0.04f, 0.26f, 0f), 0.03f, 9));
            c.Look(nape + V(-0.14f, 0.05f, -1.15f), nape + V(0f, 0.02f, 0f), 31f, V(0.02f, 0f, 0.12f));
            c.shot.shake = 0.7f;
            c.shot.jolts = new[] { new Vector2(0f, 2.5f) };
            c.shot.sky = Dusk(1f, 0.03f);
            return c.Done();
        }

        // ---- 6 止まる街 ------------------------------------------------------------------

        static StagedActor Kneeler(Cut c, string model, float x, float z, float yaw, float down = -2f)
        {
            var a = Stander(c, model, x, z, yaw, Mathf.Repeat(x * 3.7f, 1f));
            Do(a, A(StagedActor.Kind.Lean, down, 0.7f, V(0f, 42f, x * 4f)));
            Do(a, A(StagedActor.Kind.Kneel, down, 0.7f));
            Do(a, A(StagedActor.Kind.Nape, down - 0.3f, 0.4f));
            Do(a, A(StagedActor.Kind.Nape, down, 0.4f, default(Vector3), 1f, 0f, 0f, true));
            Do(a, A(StagedActor.Kind.Tremble, down, 0.2f, V(1.8f, 0f, 0f)));
            a.Script.grounded = true;
            Burnt(a, -1f, 7f);
            return a;
        }

        static StagedActor Lying(Cut c, string model, float x, float z, float yaw, bool faceUp)
        {
            var a = Stander(c, model, x, z, yaw, 0.2f);
            Do(a, A(StagedActor.Kind.Fall, -2f, 0f, V(faceUp ? -90f : 90f, 0f, 0f)));
            Do(a, A(StagedActor.Kind.Head, -2f, 0f, V(0f, 40f, 12f)));
            a.Script.grounded = true;
            Burnt(a, -9f, 1f);
            return a;
        }

        /// <summary>逃げる人。走りに前のめりと、うしろの雲や連れへの目を重ねる</summary>
        static StagedActor Runner(Cut c, string model, float phase, float speed, Vector3[] points, float lean = 12f)
        {
            var a = Role(c, model, points, 0f, new[] { P(0f, speed) }, S(Run, phase));
            Do(a, A(StagedActor.Kind.Lean, -1f, 0f, V((phase - 0.5f) * 8f, lean, 0f)));
            Burnt(a, -9f, 1f);
            return a;
        }

        static StagedActor Back(StagedActor a, float at, float hold, Vector3 look)
        {
            return Do(a, A(StagedActor.Kind.Watch, at, 0.25f, look, 1f, hold, 0.25f));
        }

        static PrologueShot StoppedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Stopped, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff);
            Kneeler(c, "Business_Female_02", -1.5f, 4.6f, 150f);
            Kneeler(c, "Male_Adult_08", 2.1f, 5.6f, 230f);
            Kneeler(c, "Business_Male_07", -3f, 7.4f, 60f, 0.4f);
            Kneeler(c, "Business_Female_01", 0.6f, 7.4f, 190f);
            Lying(c, "Male_Adult_13", -0.75f, 3.4f, 70f, false);
            Lying(c, "Female_Adult_02", 3f, 4.4f, 200f, true);
            // 倒れた人を起こそうとする人
            var help = Stander(c, "Female_Adult_12", -0.35f, 4.35f, 172f, 0.4f);
            Do(help, A(StagedActor.Kind.Lean, -2f, 0f, V(0f, 46f, 0f)));
            Do(help, A(StagedActor.Kind.Kneel, -2f, 0f));
            Do(help, A(StagedActor.Kind.Lean, 0.5f, 0.4f, V(6f, -14f, 8f), 1f, 0.4f, 0.4f));
            Do(help, A(StagedActor.Kind.Lean, 1.8f, 0.4f, V(-6f, -12f, -8f), 1f, 0.3f, 0.4f));
            Do(help, Hand(false, null, V(-0.42f, 0.28f, 3.72f), V(-0.3f, -0.6f, -1f), V(0f, 1f, -0.6f), V(-1f, -0.3f, 0f), 0.6f, 0.4f));
            Do(help, Hand(true, null, V(-0.12f, 0.26f, 3.66f), V(0.1f, -0.6f, -1f), V(0f, 1f, -0.6f), V(1f, -0.3f, 0f), 0.6f, 0.4f));
            help.Script.grounded = true;
            Burnt(help, -9f, 1f);
            // 横切って走る人と、つまずいて倒れる人
            Back(Runner(c, "Male_Adult_04", 0.2f, 3.4f, new[] { V(-5.5f, 0f, 6f), V(0f, 0f, 5.9f), V(6f, 0f, 7f) }), 0.6f, 0.7f, V(0f, 6f, 26f));
            Runner(c, "Female_Adult_11", 0.6f, 3.2f, new[] { V(3.8f, 0f, 11f), V(1.4f, 0f, 6.4f), V(1.3f, 0f, 0.4f), V(1.6f, 0f, -4f) }, 16f);
            Back(Runner(c, "Male_Adult_01", 0.8f, 3.6f, new[] { V(-1.2f, 0f, 13f), V(-2.4f, 0f, 6.5f), V(-2.1f, 0f, 1f), V(-2f, 0f, -3f) }), 0.2f, 0.8f, V(0f, 6f, 26f));
            var trip = Runner(c, "Business_Male_02", 0.4f, 3.3f, new[] { V(4.6f, 0f, 8.6f), V(0.9f, 0f, 5.2f), V(-1f, 0f, 3.6f) });
            trip.Script.pace = new[] { P(0f, 3.3f), P(1.0f, 3.3f), P(1.55f, 0.2f), P(1.7f, 0f) };
            Do(trip, A(StagedActor.Kind.Lean, 0.95f, 0.35f, V(4f, 34f, 6f)));
            Do(trip, A(StagedActor.Kind.Kneel, 1.05f, 0.4f));
            Do(trip, Hand(true, trip.transform, V(-0.25f, 0.08f, 0.66f), V(-0.1f, -0.2f, 1f), V(0f, 1f, 0.2f), V(-1f, 0.4f, 0f), 0.1f, 0.1f, 1.05f, 0.35f));
            Do(trip, Hand(false, trip.transform, V(0.25f, 0.08f, 0.62f), V(0.1f, -0.2f, 1f), V(0f, 1f, 0.2f), V(1f, 0.4f, 0f), 0.1f, 0.1f, 1.05f, 0.35f));
            trip.Script.grounded = true;
            Park(c, "Bus", "Bus", 0xb81c1c, false, V(-2.8f, 0f, 14.5f), -26f);
            var cab = Park(c, "Cab", "Cab", 0x16181d, true, V(2.6f, 0f, 21f), 178f);
            Slide(c, cab, V(1.7f, 0f, 11.2f), 132f, 0f, 1.1f, true);
            Park(c, "CarRed", "Car", 0x6e1c1c, false, V(4f, 0f, 13.2f), 169f);
            Park(c, "CarBlue", "Car", 0x3c4a5a, false, V(-4.6f, 0f, 9.4f), 28f);
            Park(c, "CabFar", "Cab", 0x16181d, true, V(1.1f, 0f, 22f), 70f);
            Swarm(c, "Wreck", Smoke(), Bank(90, 0.7f, 2.4f, V(3.9f, 4.6f, 13.6f), V(1.1f, 4.4f, 1f), V(0.25f, 0.5f, 0f), 0.3f, 3));
            Plate(c.root, "Fire", Glow("Fire", Hex(0xff6a20) * 0.8f), V(3.8f, 1.1f, 11.6f), Vector3.back, 3.4f, 2.8f);
            c.Look(V(0f, 1.55f, -0.6f), V(0.1f, 1.45f, 6f), 64f, V(0f, 0f, 0.7f));
            c.shot.steps = 1.4f;
            c.shot.bob = 0.012f;
            c.shot.shake = 0.9f;
            c.shot.sky = Dusk(1.35f, 0.026f);
            return c.Done();
        }

        // ---- 7 逃げ惑う人 ----------------------------------------------------------------

        static PrologueShot FlightCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Flight, V(0f, 0f, 4f), s.street, s.powerOff, s.signs, s.adOff);
            var cloud = V(0f, 9f, 40f);
            // x, z, 抜ける x, 速さ。間を空けずに 4 秒のあいだ押し寄せる
            var who = new[]
            {
                "Male_Adult_01", "Business_Female_01", "Business_Male_06", "Female_Adult_04", "Male_Adult_09", "Male_Adult_16", "Female_Adult_09",
                "Delivery_Male_01", "Male_Adult_08", "Business_Male_07", "Female_Adult_07", "Male_Adult_10", "Female_Adult_11", "Business_Male_04", "Male_Adult_02", "Business_Female_03",
            };
            var way = new[]
            {
                V(-0.75f, -0.62f, 3.2f), V(0.7f, 0.95f, 4.0f), V(1.7f, 1.3f, 4.6f), V(-1.9f, -1.35f, 5.2f), V(0.1f, -0.55f, 6.6f), V(-1.1f, -1.8f, 7.2f), V(1.2f, 0.6f, 8.0f),
                V(2.7f, 2.0f, 8.4f), V(-2.8f, -1.2f, 9.6f), V(0.4f, 1.1f, 10.4f), V(-0.6f, -0.6f, 11.4f), V(1.9f, 0.58f, 12.4f), V(-1.8f, -0.9f, 13.6f), V(0.8f, 1.5f, 14.4f), V(-0.2f, -1.6f, 15.6f), V(2.4f, 1.0f, 16.6f),
            };
            for (var i = 0; i < who.Length; i++)
            {
                var r = Mathf.Repeat(i * 0.618f + 0.2f, 1f);
                var from = V(way[i].x, 0f, way[i].z);
                var to = V(way[i].y, 0f, 0f);
                var a = Runner(c, who[i], r, 3.3f + r * 0.9f, new[] { from, Vector3.Lerp(from, to, 0.5f) + V((r - 0.5f) * 0.5f, 0f, 0f), to, to + V(way[i].y * 0.4f, 0f, -8f) }, 10f + r * 12f);
                if (i % 5 == 3) Do(a, A(StagedActor.Kind.Shield, -1f, 0f));
                else if (i % 3 == 1) Back(a, 0.2f + r * 1.6f, 0.7f, cloud);
                else if (i % 7 == 4) Do(a, A(StagedActor.Kind.Nape, -1f, 0f, default(Vector3), 1f, 0f, 0f, r > 0.5f));
                // 肩がぶつかってよろける
                if (i % 4 == 0) Do(a, A(StagedActor.Kind.Lean, 0.5f + r, 0.12f, V(r > 0.5f ? 14f : -14f, 6f, 18f), 1f, 0.1f, 0.35f));
            }
            var down = Kneeler(c, "Female_Adult_02", -1.35f, 5.4f, 200f, -2f);
            Back(down, 0.6f, 1.2f, cloud);
            Park(c, "Bus", "Bus", 0xb81c1c, false, V(-3.9f, 0f, 17f), -28f);
            Park(c, "Car", "Car", 0x3c4a5a, false, V(4.2f, 0f, 10f), 140f);
            Swarm(c, "Cloud", Black(), Bank(420, 2.2f, 5.6f, V(0f, 7.5f, 38f), V(9.5f, 8.5f, 11f), V(0f, -0.2f, -3.4f), 0.5f, 11));
            Swarm(c, "CloudFoot", Black(), Bank(160, 1.2f, 3.4f, V(0f, 2.2f, 30f), V(7f, 2.6f, 6f), V(0f, 0f, -3.2f), 0.5f, 12));
            c.Look(V(0.05f, 1.42f, -0.35f), V(0f, 1.42f, 4f), 62f, V(0f, 0f, -0.5f));
            c.shot.rollFrom = -4f;
            c.shot.rollTo = -2f;
            c.shot.steps = 2.4f;
            c.shot.bob = 0.03f;
            c.shot.shake = 1.5f;
            c.shot.jolts = new[] { new Vector2(0.75f, 7f), new Vector2(1.65f, 5f), new Vector2(2.75f, 8f), new Vector2(3.4f, 5f) };
            c.shot.sky = Dusk(1.8f, 0.024f);
            return c.Done();
        }

        // ---- 8 離れる手 ------------------------------------------------------------------

        static PrologueShot PartedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Parted, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff);
            var me = Me(c, 0f, 0f);
            me.Script.steps = new[] { S(Walk, 0.3f) };
            var her = Role(c, "Sister", new[] { V(-0.36f, 0f, 1.22f), V(-0.62f, 0f, 2.0f), V(-1.5f, 0f, 5f) }, 166f,
                new[] { P(0f, 0f), P(0.75f, 0f), P(1.05f, 1.5f), P(1.6f, 1.0f), P(3f, 1.3f) }, S(Walk, 0.4f));
            her.Script.turnFixed = true;
            her.Script.smooth = true;
            // つないでいた手が、割り込んだ人の体で引き離される
            Do(me, Hand(true, me.transform, V(-0.12f, 1.12f, 0.60f), V(-0.1f, 0.05f, 1f), V(-0.2f, 1f, 0f), V(-0.7f, -1f, 0f), 0.55f, 0.4f, -1f));
            Do(me, Hand(true, me.transform, V(-0.14f, 1.20f, 0.72f), V(-0.12f, 0.16f, 1f), V(-0.2f, 1f, 0f), V(-0.7f, -1f, 0f), 0.12f, 0.05f, 0.95f, 0.18f));
            Do(me, A(StagedActor.Kind.Lean, 0.9f, 0.3f, V(-4f, 14f, 6f)));
            Do(her, Hand(false, her.transform, her.transform.localPosition + V(-0.30f, 1.10f, 0.42f), V(-0.1f, 0f, 1f), V(0.1f, -1f, 0f), V(1f, -0.6f, 0f), 0.6f, 0.4f, -1f));
            Do(her, Hand(false, her.transform, V(-0.24f, 1.22f, 0.58f), V(-0.1f, 0.15f, 1f), V(0.2f, 1f, 0f), V(1f, -0.6f, 0f), 0.12f, 0.05f, 0.95f, 0.2f));
            Do(her, A(StagedActor.Kind.Lean, 0.95f, 0.3f, V(0f, 16f, -8f)));
            var cut = Runner(c, "Male_Adult_01", 0.1f, 3.7f, new[] { V(3.5f, 0f, 1.7f), V(0.4f, 0f, 1.02f), V(-0.8f, 0f, 0.98f), V(-4f, 0f, 0.4f) }, 16f);
            Do(cut, A(StagedActor.Kind.Lean, 0.8f, 0.15f, V(-10f, 6f, 10f), 1f, 0.1f, 0.3f));
            Runner(c, "Business_Male_02", 0.5f, 3.5f, new[] { V(-5.5f, 0f, 1.9f), V(-0.9f, 0f, 1.75f), V(3f, 0f, 1.5f), V(6f, 0f, 1.2f) }, 14f);
            Runner(c, "Female_Adult_04", 0.3f, 3.4f, new[] { V(5.2f, 0f, 3.4f), V(1f, 0f, 2.7f), V(-3f, 0f, 2.4f) }, 18f);
            Runner(c, "Male_Adult_09", 0.7f, 3.6f, new[] { V(-2.5f, 0f, 3.2f), V(3f, 0f, 3.0f), V(7f, 0f, 3f) });
            Runner(c, "Business_Male_06", 0.2f, 3.3f, new[] { V(7.5f, 0f, 3.6f), V(0f, 0f, 3.3f), V(-4f, 0f, 2.8f) });
            Runner(c, "Female_Adult_11", 0.9f, 3.5f, new[] { V(-7.5f, 0f, 2.6f), V(-1f, 0f, 2.3f), V(4f, 0f, 2.4f) });
            Runner(c, "Male_Adult_10", 0.4f, 3.6f, new[] { V(9.4f, 0f, 2.6f), V(1f, 0f, 2.1f), V(-4f, 0f, 2f) });
            c.Look(V(0.02f, 1.55f, 0.06f), V(-0.14f, 0.8f, 1.2f), 54f, V(0f, -0.03f, 0.12f));
            c.shot.shake = 1.4f;
            c.shot.jolts = new[] { new Vector2(0.9f, 6f), new Vector2(1.9f, 4f) };
            c.shot.sky = Dusk(1.5f, 0.03f);
            return c.Done();
        }

        // ---- 9 黒い雲 --------------------------------------------------------------------

        static PrologueShot CloudCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Cloud, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff);
            var me = Stander(c, "Me", 0.35f, 3f, 4f);
            Do(me, A(StagedActor.Kind.Head, -1f, 0f, V(-4f, 0f, 0f)));
            Do(me, A(StagedActor.Kind.Head, 0.2f, 1.6f, V(-20f, -4f, 0f)));
            Do(me, A(StagedActor.Kind.Lean, 1.8f, 0.9f, V(3f, -8f, 0f)));
            Do(me, Hand(false, me.transform, V(0.2f, 1.62f, 0.26f), V(-0.8f, 0.6f, 0f), V(0f, 0.3f, 1f), V(1f, -0.4f, 0.2f), 0.3f, 0.2f, 2.5f, 0.6f));
            c.Show(Hood());
            Lying(c, "Male_Adult_13", -1.9f, 4.8f, 70f, false);
            Lying(c, "Female_Adult_02", 2.4f, 5.6f, 205f, true);
            Lying(c, "Business_Male_02", -0.7f, 8f, 150f, false);
            Shieldless(Runner(c, "Male_Adult_04", 0.3f, 3.6f, new[] { V(-1.6f, 0f, 11f), V(-1.4f, 0f, 3f), V(-1.6f, 0f, -4f) }, 18f));
            Runner(c, "Business_Female_02", 0.7f, 3.5f, new[] { V(2.2f, 0f, 14f), V(1.8f, 0f, 5f), V(1.7f, 0f, -4f) }, 18f);
            Park(c, "Car", "Car", 0x3c4a5a, false, V(-3.9f, 0f, 10f), 22f);
            Park(c, "CarRed", "Car", 0x6e1c1c, false, V(4.1f, 0f, 12f), 150f);
            Swarm(c, "Cloud", Black(), Bank(460, 2.4f, 5.2f, V(0f, 13f, 27f), V(8f, 7f, 15f), V(0f, -1.1f, -2.8f), 0.6f, 21));
            Swarm(c, "Tongue", Black(), Bank(170, 0.7f, 2.0f, V(0.3f, 8.8f, 13f), V(2.6f, 3.4f, 4f), V(0f, -1.0f, -1.5f), 0.4f, 22));
            Swarm(c, "Motes", Mote(), Bank(260, 0.03f, 0.12f, V(0f, 3.6f, 6f), V(5f, 3.2f, 6f), V(0f, -0.35f, -0.7f), 0.25f, 23));
            c.Look(V(-0.15f, 0.55f, -0.1f), V(0.12f, 2.2f, 5f), 60f, V(0f, 0.02f, 0.5f));
            c.shot.lookTo += V(0f, 0.7f, 0f);
            c.shot.even = false;
            c.shot.shake = 0.35f;
            c.shot.sky = Dusk(1.6f, 0.03f);
            return c.Done();
        }

        static void Shieldless(StagedActor a) { Back(a, 0.1f, 0.6f, V(0f, 9f, 30f)); }

        /// <summary>かぶった頭巾。うしろ姿のカットだけで出す（主人公の髪と頭を見せない）</summary>
        static GameObject Hood()
        {
            var b = Of("Me");
            var head = b.rig.animator.GetBoneTransform(HumanBodyBones.Head);
            var hood = new GameObject("Hood").transform;
            var mat = Lit("Hood", new Color(0.80f, 0.55f, 0.10f), 0.12f);
            var parts = new[] { PrimitiveType.Sphere, PrimitiveType.Sphere, PrimitiveType.Sphere };
            var at = new[] { V(0f, 0.095f, 0f), V(0f, 0.02f, -0.045f), V(0f, -0.075f, -0.035f) };
            var size = new[] { V(0.235f, 0.285f, 0.265f), V(0.225f, 0.24f, 0.22f), V(0.27f, 0.15f, 0.22f) };
            for (var i = 0; i < parts.Length; i++)
            {
                var go = GameObject.CreatePrimitive(parts[i]);
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.SetParent(hood, false);
                go.transform.localPosition = at[i];
                go.transform.localScale = size[i];
                go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            }
            b.rig.clips[Idle].SampleAnimation(b.rig.body.gameObject, 0f);
            hood.position = head.position;
            hood.rotation = b.rig.body.rotation;
            hood.SetParent(head, true);
            return hood.gameObject;
        }

        // ---- 10 路地へ逃げ込む -------------------------------------------------------------

        static PrologueShot RefugeCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Refuge, V(0f, 0f, 9.4f), s.alley, s.alleyDusk);
            var me = Mover(c, "Me", 0f, 0f, 180f, Run, 3.1f, 0.2f);
            me.Script.smooth = true;
            Do(me, Hand(false, me.transform, V(0.27f, 1.16f, 0.50f), V(-0.35f, 0.45f, 1f), V(0.3f, 0.6f, 1f), V(1f, -1f, 0f), 0.45f, 0.35f));
            Do(me, Hand(true, me.transform, V(-0.24f, 1.28f, 0.60f), V(0.25f, 0.6f, 1f), V(-0.2f, 0.6f, 1f), V(-1f, -1f, 0f), 0.35f, 0.3f));
            Swarm(c, "Roof", Black(), Bank(200, 1.0f, 2.8f, V(0f, 5.4f, -5f), V(2.8f, 1.9f, 8f), V(0f, -0.45f, -3.2f), 0.35f, 31));
            Swarm(c, "Walls", Black(), Bank(110, 0.5f, 1.5f, V(0f, 3.0f, -4.5f), V(2.3f, 1.3f, 4f), V(0f, -0.2f, -3.3f), 0.3f, 32));
            Swarm(c, "Motes", Mote(), Bank(240, 0.02f, 0.08f, V(0f, 1.7f, -2.6f), V(1.7f, 1.3f, 2.4f), V(0f, -0.05f, -3.1f), 0.2f, 33));
            c.Look(V(0f, 1.55f, -0.02f), V(0.08f, 1.36f, -2f), 68f, V(0f, -0.06f, -9.3f));
            c.shot.rollFrom = -5f;
            c.shot.rollTo = 11f;
            c.shot.steps = 3.1f;
            c.shot.bob = 0.045f;
            c.shot.shake = 1.6f;
            c.shot.jolts = new[] { new Vector2(1.9f, 6f), new Vector2(2.6f, 8f) };
            c.shot.sky = Dusk(1.9f, 0.05f);
            return c.Done();
        }

        // ---- 11 手首のジャックへ入り込む -----------------------------------------------------

        static PrologueShot EnteredCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Entered, V(0f, 0f, 0f), s.alley, s.alleyDusk);
            var me = Stander(c, "Me", 0f, 0f, 180f);
            var port = Port();
            var eye = V(0.07f, 1.60f, -0.05f);
            // 差込口が目を向く手の向きを探す。差込口の付く側は模型が決めているので、向きの方を合わせる
            var best = float.MinValue;
            var hand = default(StagedActor.Act);
            for (var roll = 0; roll < 360; roll += 15)
            {
                var fingers = V(-0.62f, 0.12f, 1f).normalized;
                var act = Hand(false, me.transform, V(0.05f, 1.22f, 0.44f), fingers, Quaternion.AngleAxis(roll, fingers) * Vector3.up, V(1f, -0.7f, 0f), 0.4f, 0.3f);
                me.Script.acts = new[] { act };
                me.Pose(0f);
                var see = Vector3.Dot(port.forward, (c.root.TransformPoint(eye) - port.position).normalized);
                if (see <= best) continue;
                best = see;
                hand = act;
            }
            me.Script.acts = new[] { hand };
            Do(me, A(StagedActor.Kind.Tremble, 0.9f, 0.1f, V(0.7f, 0f, 0f)));
            me.Pose(0f);
            var at = c.root.InverseTransformPoint(port.position);
            // 手は体の根から見た点にあるので、震えると腕ごと揺れる
            Lamp(c.root, "Glint", at + V(0.2f, 0.35f, 0.1f), Hex(0xc4ccff), 0.9f, 1.6f);
            Swarm(c, "Stream", Mote(), new SwarmMesh.Spec
            {
                shape = SwarmMesh.Shape.Stream, count = 620, seed = 41, size = new Vector2(0.004f, 0.022f), from = at + V(0.34f, 0.17f, -0.42f), bend = at + V(0.06f, 0.16f, -0.10f),
                to = Vector3.zero, into = port, wide = 0.10f, travel = 0.8f, flow = new Vector2(0.05f, 2.4f),
            });
            Swarm(c, "Motes", Mote(), Bank(120, 0.004f, 0.016f, at + V(0f, 0.05f, 0f), V(0.3f, 0.2f, 0.25f), V(0f, -0.02f, 0f), 0.02f, 42));
            c.Look(eye, at + V(0.015f, 0.02f, -0.02f), 24f, V(0f, 0f, 0f));
            c.shot.fovTo = 19f;
            c.shot.shake = 0.35f;
            c.shot.jolts = new[] { new Vector2(0.95f, 1.6f) };
            c.shot.sky = Dusk(1.9f, 0.05f);
            return c.Done();
        }

        static Transform Port()
        {
            foreach (var t in Of("Me").rig.body.GetComponentsInChildren<Transform>(true))
                if (t.name == BuildProps.PortName) return t;
            throw new System.InvalidOperationException("手首の差込口が無い");
        }

        // ---- 12 倒れて、路地の口を見る ------------------------------------------------------

        static PrologueShot FallenCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Fallen, V(0f, 0f, 3f), s.alley, s.alleyDusk);
            var me = Stander(c, "Me", 0.18f, -1.85f, 0f);
            Do(me, A(StagedActor.Kind.Fall, -1f, 0f, V(90f, 0f, 0f)));
            Do(me, Hand(false, null, V(0.10f, 0.05f, 0.50f), V(-0.35f, 0f, 1f), V(0f, 1f, 0f), V(1f, 0.1f, -0.3f), 0.5f, 0.4f));
            Do(me, Hand(false, null, V(0.10f, 0.05f, 0.58f), V(-0.25f, 0.05f, 1f), V(0f, 1f, 0f), V(1f, 0.1f, -0.3f), 0.15f, 0.1f, 1.6f, 0.7f));
            me.Script.grounded = true;
            // 名を呼んで捜す姉妹。口の前で立ち止まって見回すが、路地の暗がりには気づかない
            var her = Role(c, "Sister", new[] { V(-2.9f, 0f, 8.9f), V(-0.1f, 0f, 8.7f), V(6f, 0f, 9.2f) }, 90f,
                new[] { P(0f, 2.3f), P(0.9f, 2.0f), P(1.5f, 0.15f), P(1.6f, 0f), P(3.1f, 0f), P(3.6f, 2.9f) }, S(Run, 0.1f), S(Idle, 0f, 1.2f, 0.4f), S(Run, 0.4f, 3.05f, 0.35f));
            her.Script.smooth = false;
            Do(her, A(StagedActor.Kind.Watch, 0.5f, 0.4f, V(3f, 1.5f, 24f), 1f, 1.2f, 0.4f));
            Do(her, A(StagedActor.Kind.Watch, 2.2f, 0.4f, V(12f, 1.6f, 12f), 1f, 0f));
            Do(her, A(StagedActor.Kind.Lean, 1.6f, 0.3f, V(0f, 10f, -10f), 1f, 1.0f, 0.4f));
            Do(her, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = false, space = her.transform, a = V(0.13f, 1.50f, 0.16f), b = V(-0.4f, 1f, 0.3f), c = V(1f, 0.2f, 0.2f), d = V(1f, -0.8f, 0.2f), curl = 0.2f, grip = 0.1f, at = 1.4f, rise = 0.3f, hold = 1.3f, fall = 0.3f, amount = 1f });
            Do(her, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = true, space = her.transform, a = V(-0.13f, 1.50f, 0.16f), b = V(0.4f, 1f, 0.3f), c = V(-1f, 0.2f, 0.2f), d = V(-1f, -0.8f, 0.2f), curl = 0.2f, grip = 0.1f, at = 1.5f, rise = 0.3f, hold = 1.2f, fall = 0.3f, amount = 1f });
            Runner(c, "Male_Adult_01", 0.2f, 3.3f, new[] { V(-4.5f, 0f, 12.4f), V(6f, 0f, 12.6f), V(12f, 0f, 12.6f) });
            Runner(c, "Business_Female_02", 0.6f, 3.1f, new[] { V(-9f, 0f, 11f), V(6f, 0f, 11.4f), V(12f, 0f, 11.4f) }, 16f);
            Runner(c, "Male_Adult_09", 0.8f, 3.5f, new[] { V(-14f, 0f, 13.4f), V(6f, 0f, 13.2f), V(12f, 0f, 13.2f) });
            Swarm(c, "Motes", Mote(), Bank(110, 0.01f, 0.05f, V(0f, 0.6f, 2.2f), V(1.2f, 0.7f, 1.8f), V(0.02f, 0.05f, -0.05f), 0.08f, 51));
            c.Look(V(0f, 0.36f, -0.3f), V(0.05f, 0.80f, 6f), 38f, V(0f, -0.09f, 0f));
            c.shot.rollFrom = 58f;
            c.shot.rollTo = 71f;
            c.shot.even = false;
            c.shot.shake = 0.4f;
            var sky = Dusk(1.4f, 0.034f);
            sky.sky = sky.haze = Hex(0x9a8272);
            c.shot.sky = sky;
            return c.Done();
        }

        // ---- 13 消えていく ----------------------------------------------------------------

        static PrologueShot FadingCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Fading, Vector3.zero, s.street, s.powerOff);
            StagedActor mother;
            Pair(c, 0f, true, out mother);
            Strollers(c, 0f);
            var dust = c.root.gameObject.AddComponent<PersonDissolve>();
            dust.Set(Of(Mother).skins, 0.7f, 2.0f, 1);
            c.dust.Add(dust);
            // 看板の字と通りの人が先に抜ける
            var off = new List<GameObject> { s.signs, s.adOn };
            foreach (var a in c.cast)
                if (a.name != Mother && a.name != "Me") off.Add(Of(a.name).root);
            c.Show(s.signs, s.adOn);
            c.shot.swapAt = 0.55f;
            c.shot.swapOff = off.ToArray();
            c.Show(s.adBlank);
            c.shot.swapOn = new[] { s.adBlank };
            c.Look(V(-0.04f, 1.55f, -0.1f), V(0.1f, 1.33f, 1.5f), 60f);
            c.shot.shake = 0.2f;
            c.shot.lostFrom = 0.75f;
            c.shot.lostTo = 1f;
            var sky = Day();
            sky.sky = sky.haze = Hex(0xcfcfd2);
            sky.density = 0.055f;
            sky.sun = Color.white;
            sky.power = 1.2f;
            sky.lift = Hex(0xb4b4ba);
            sky.ground = Hex(0x7c7a7a);
            c.shot.sky = sky;
            return c.Done();
        }

        // ---- 14 同じ路地の夜 ---------------------------------------------------------------

        static PrologueShot NightCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Night, V(0f, 0f, 2f), s.alley, s.alleyNight);
            var me = Me(c, 0f, 0f);
            Do(me, Hand(false, me.transform, V(0.16f, 1.20f, 0.44f), V(-0.5f, 0.1f, 1f), V(-0.2f, 1f, -0.2f), V(1f, -1f, 0f), 0.45f, 0.4f));
            Do(me, Hand(true, me.transform, V(-0.18f, 1.17f, 0.42f), V(0.45f, 0.05f, 1f), V(0.2f, 1f, -0.2f), V(-1f, -1f, 0f), 0.45f, 0.4f));
            var rain = Bright("Rain", new Color(0.42f, 0.47f, 0.60f));
            Swarm(c, "Rain", rain, new SwarmMesh.Spec { shape = SwarmMesh.Shape.Rain, count = 260, seed = 61, size = new Vector2(0.006f, 0.26f), centre = V(0f, 2.4f, 3.6f), extent = V(2.3f, 2.5f, 3.2f), drift = V(0.25f, -8.5f, 0f) });
            Swarm(c, "RainFar", rain, new SwarmMesh.Spec { shape = SwarmMesh.Shape.Rain, count = 220, seed = 62, size = new Vector2(0.014f, 0.42f), centre = V(0f, 3.4f, 11f), extent = V(3.4f, 3.5f, 5f), drift = V(0.25f, -8.5f, 0f) });
            c.Look(V(0f, 1.55f, 0.02f), V(0f, 1.18f, 1.1f), 66f);
            c.shot.lookTo = V(0f, 1.44f, 1.5f);
            c.shot.even = false;
            c.shot.shake = 0.3f;
            c.shot.lostFrom = c.shot.lostTo = LostColor.London;
            c.shot.sky = new DriveSky
            {
                sky = Hex(0x17131f), haze = Hex(0x1d1728), density = 0.045f, sun = Hex(0x6a74a8), power = 0.25f, aim = new Vector3(60f, 170f, 0f),
                lift = Hex(0x3a3c5e), ground = Hex(0x262030),
            };
            return c.Done();
        }
    }
}
