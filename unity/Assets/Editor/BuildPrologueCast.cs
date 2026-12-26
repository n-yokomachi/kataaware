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
        static readonly Color Yellow = new Color(0.93f, 0.62f, 0.12f), Blue = new Color(0.20f, 0.38f, 0.68f);

        const string Mother = "Female_Adult_05";
        const int Idle = 0, Walk = 1;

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
            Wreck(root, stage);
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
            foreach (var t in b.rig.body.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Bip01 MJaw") continue;
                b.rig.jaw = t;
                b.rig.jawRest = t.localRotation;
            }
            bodies.Add(model, b);
            return b;
        }

        static Body Crowd(string model)
        {
            var rig = BuildAlleyCrowd.Evacuee(company, model, Generated, Materials, People);
            if (model == Mother) Age(rig, model);
            AddMocap(rig, model.Contains("Female"));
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
                if (sister) TwinHair(smr);
                if (smr.name != "Jacket") continue;
                var ms = smr.sharedMaterials;
                ms[0] = Coat(sister ? "SisterCoat" : "MyCoat", ms[0], sister ? Blue : Yellow);
                smr.sharedMaterials = ms;
                if (!sister) RollSleeve(smr, an);
            }
            var rig = BuildAlleyCrowd.Measure(root, her, an, new[] { SkinPoint.BodyOf(her.transform) }, true);
            rig.mirrored = sister;
            AddMocap(rig, true);
            her.name = sister ? "SisterFigure" : "MyFigure";
            if (!sister) PlaceProtagonist.SplitHead(her);
            return new Body { root = root.gameObject, rig = rig, skins = her.GetComponentsInChildren<SkinnedMeshRenderer>(true) };
        }

        /// <summary>頭と髪を、終盤の片割れと同じマテリアルにする。髪が元の茶になる</summary>
        static void TwinHair(SkinnedMeshRenderer smr)
        {
            var ms = smr.sharedMaterials;
            var mine = BuildRocketboxProtagonist.Chosen.Painted;
            var hers = BuildRocketboxProtagonist.Chosen.TwinPerson.Painted;
            for (var i = 0; i < ms.Length; i++)
            {
                var path = AssetDatabase.GetAssetPath(ms[i]);
                if (!path.StartsWith(mine) || !(path.EndsWith("/Head_self.mat") || path.EndsWith("/Hair.mat"))) continue;
                var m = AssetDatabase.LoadAssetAtPath<Material>(hers + path.Substring(mine.Length));
                if (m == null) throw new System.InvalidOperationException("片割れのマテリアルが無い: " + hers + path.Substring(mine.Length));
                ms[i] = m;
            }
            smr.sharedMaterials = ms;
        }

        /// <summary>革の上着のテクスチャの濃淡だけを残して色を替える</summary>
        static Material Coat(string name, Material leather, Color colour)
        {
            var from = AssetDatabase.GetAssetPath(leather.GetTexture("_BaseMap"));
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(from));
            var px = t.GetPixels();
            // 明るい方から 2 割の所を地の色に合わせる。平均に合わせると、使わない暗い所に引かれて色が明るく飛ぶ
            var tones = new float[px.Length];
            for (var i = 0; i < px.Length; i++) tones[i] = px[i].grayscale;
            System.Array.Sort(tones);
            var mean = Mathf.Max(0.01f, tones[px.Length * 4 / 5]);
            for (var i = 0; i < px.Length; i++)
            {
                var k = Mathf.Clamp(px[i].grayscale / mean, 0.5f, 1.06f);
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
            // 元の上着の色を重ねると、黄色が緑へ寄る
            m.SetColor("_BaseColor", Color.white);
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
        static StagedActor Burnt(StagedActor a, float at, float fade)
        {
            a.Script.burntAt = at;
            a.Script.burntFor = fade;
            return a;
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

        /// <summary>雲の中の流れの筋。流れる向きへ細く伸び、渦の軸のまわりを腕に寄って回る</summary>
        static SwarmMesh.Spec Strands(int count, float small, float large, Vector3 centre, Vector3 extent, Vector3 drift, float swirl, Vector3 axis, int seed)
        {
            var s = Bank(count, small, large, centre, extent, drift, small, seed);
            s.swirl = swirl;
            s.axis = axis;
            s.arms = 1f;
            s.stretch = 3f;
            return s;
        }

        /// <summary>同じ雲の芯。筋と同じ渦で回る</summary>
        static SwarmMesh.Spec Core(int count, float small, float large, Vector3 centre, Vector3 extent, Vector3 drift, float swirl, Vector3 axis, int seed)
        {
            var s = Bank(count, small, large, centre, extent, drift, small * 0.3f, seed);
            s.swirl = swirl;
            s.axis = axis;
            s.arms = 1f;
            return s;
        }

        /// <summary>爆ぜて噴き出す物。at は始まる秒、seconds は広がりきるまでの秒、fade は縮んで消えるまでの秒</summary>
        static SwarmMesh.Spec Burst(int count, float small, float large, Vector3 centre, Vector3 extent, Vector3 drift, float at, float seconds, float fade, int seed)
        {
            return new SwarmMesh.Spec { shape = SwarmMesh.Shape.Burst, count = count, size = new Vector2(small, large), centre = centre, extent = extent, drift = drift, churn = small, seed = seed, flow = new Vector2(at, 1e6f), travel = seconds, fade = fade };
        }

        /// <summary>叫ぶ口。hold が 0 なら開けたまま</summary>
        static StagedActor.Act Cry(float at, float rise, float degrees, float hold = 0f, float fall = 0f)
        {
            return A(StagedActor.Kind.Cry, at, rise, V(degrees, 0f, 0f), 1f, hold, fall);
        }

        static Material Black() { return Bright("SwarmBlack", new Color(0.055f, 0.055f, 0.075f), "Prologue/Swarm", true); }
        static Material Mote() { return Bright("SwarmMote", new Color(0.03f, 0.03f, 0.04f), "Prologue/Swarm", true); }
        static Material Smoke() { return Bright("Smoke", new Color(0.13f, 0.115f, 0.12f), "Prologue/Swarm", true); }
        static Material Flame(string name, Color colour) { return Bright(name, colour, "Prologue/Swarm", true); }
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

        /// <summary>日の陰った街。air は空と霞の色</summary>
        static DriveSky Dusk(float light, float density, float power = 0.75f, int air = 0x4a4e5e)
        {
            return new DriveSky
            {
                sky = Hex(air), haze = Hex(air), density = density, sun = Hex(0xff9a60), power = power, aim = SunAim,
                lift = Hex(0x7a849c) * light, ground = Hex(0x3e383c) * light,
            };
        }

        // ---- 1 呼ばれる ------------------------------------------------------------------

        /// <summary>伸ばし合う手。主人公から見た点。触れる前は 20 cm 空き、2.6 秒に <see cref="Clasp"/> で握り合う</summary>
        static readonly Vector3 MyReach = new Vector3(0.18f, 1.24f, 0.58f), HerReach = new Vector3(0.08f, 1.32f, 0.72f);

        /// <summary>握り合う所。主人公の右の手首。腕が伸びきらない近さにする（届かない点を狙うと、二人の手の間が空く）</summary>
        static readonly Vector3 Clasp = new Vector3(0.14f, 1.33f, 0.45f);

        // 握る手の形は終盤のつなぐ手と同じ。手のひらどうしを合わせ、取る側の指が相手の手を横切って、二人の指が互いの手の外から回る
        /// <summary>差し出す主人公の手の指と甲の向き。手のひらは上</summary>
        static readonly Vector3 GiveWay = new Vector3(-0.10f, 0.05f, 1f), GiveBack = new Vector3(0.35f, -1f, 0.05f);

        /// <summary>主人公の手を取る母の手の指と甲の向き。上から被せ、指を主人公の手の外（左）へ回す</summary>
        static readonly Vector3 TakeWay = new Vector3(-0.72f, -0.22f, -0.62f), TakeBack = new Vector3(-0.35f, 1f, 0.05f);

        /// <summary>主人公の手首 wrist から、手のひらを合わせた母の手首</summary>
        static Vector3 Taken(Vector3 wrist)
        {
            var give = GiveWay.normalized;
            var under = Vector3.ProjectOnPlane(GiveBack, give).normalized;
            var palm = wrist + give * HandHold.PalmAhead - under * HandHold.PalmDeep;
            var way = TakeWay.normalized;
            return HandHold.Palm(palm - under * 0.006f - give * 0.03f + way * 0.02f, way, TakeBack, default(Vector3), 0f, 0f).wrist;
        }

        /// <summary>指を一度伸ばしてから曲げ、親指を相手の手へ掛ける</summary>
        static StagedActor.Act Wrapped(StagedActor.Act act, float wrap, Vector3 thumb, Vector3 tip)
        {
            act.open = 1f;
            act.wrap = wrap;
            act.thumb = thumb;
            act.tip = tip;
            return act;
        }

        static StagedActor.Act Opened(StagedActor.Act act)
        {
            act.open = 1f;
            return act;
        }

        /// <summary>秒 time の、space から見た手首</summary>
        static Vector3 WristAt(StagedActor a, bool left, float time, Transform space)
        {
            a.Pose(time);
            return space.InverseTransformPoint(a.Model.animator.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position);
        }

        /// <summary>左手が at（space から見た点）へ無理なく届くまで、道筋ごと主人公の側へ寄せる</summary>
        static void Near(StagedActor a, Vector3 at, float time, Transform space)
        {
            var animator = a.Model.animator;
            for (var i = 0; i < 16; i++)
            {
                a.Pose(time);
                var upper = animator.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                var lower = animator.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
                var hand = animator.GetBoneTransform(HumanBodyBones.LeftHand).position;
                var arm = Vector3.Distance(upper, lower) + Vector3.Distance(lower, hand);
                if (Vector3.Distance(upper, space.TransformPoint(at)) <= arm * 0.94f) return;
                for (var k = 0; k < a.Script.points.Length; k++) a.Script.points[k] += V(-0.01f, 0f, -0.04f);
            }
        }

        /// <summary>最初のカットで手をつないで歩いている秒。消えていくカットはこの瞬間を止めた画にする</summary>
        const float Nearest = 3.5f;

        static Cut calledCut;

        /// <summary>歩く人の並び。model, x, z, 向き, 速さ, 歩きの頭</summary>
        static void Strollers(Cut c)
        {
            Mover(c, "Male_Adult_04", -1.6f, 3.4f, 0f, Walk, 1.05f, 0.1f);
            Mover(c, "Business_Female_02", -0.45f, 4.1f, 0f, Walk, 1.2f, 0.5f);
            Mover(c, "Business_Male_04", -2.1f, 7.4f, 176f, Walk, 1.25f, 0.3f);
            // この一人だけ、主人公の右脇をすれ違う
            Mover(c, "Male_Adult_08", 1.75f, 5.6f, 180f, Walk, 1.15f, 0.2f);
            Mover(c, "Male_Adult_13", 1.5f, 11.5f, 182f, Walk, 1.3f, 0.4f);
            Mover(c, "Delivery_Male_01", -3.0f, 6.8f, 0f, Walk, 1.35f, 0.8f);
            Mover(c, "Female_Adult_04", -1.3f, 12.6f, 178f, Walk, 1.2f, 0.15f);
            Mover(c, "Female_Adult_12", 0.5f, 8.8f, 0f, Walk, 1.2f, 0.9f);
            // 店の窓を見る人と、端末へ目を落として立つ人
            Stander(c, "Female_Adult_11", 4.6f, 7.5f, 90f, 0.7f);
            var still = Stander(c, "Business_Male_07", -4.4f, 9.0f, 160f, 0.6f);
            Do(still, A(StagedActor.Kind.Head, -1f, 0f, V(25f, 0f, 0f)));
        }

        static PrologueShot CalledCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Called, Vector3.zero, s.street, s.powerOn, s.signs, s.adOn);
            var length = PrologueBeats.Length(PrologueCut.Called);
            // 母が先に手を出し、主人公が後から応える
            var me = Me(c, 1.1f, 0.32f);
            Vector3 elbow = V(0.7f, -1f, 0f), thumb = V(0.35f, 0.9f, 0.3f), tip = V(-0.6f, 0.6f, 0.5f);
            Do(me, Opened(Hand(false, me.transform, MyReach, V(0.05f, 0.12f, 1f), V(0.85f, -0.5f, 0f), elbow, 0.12f, 0.1f, 1.5f, 0.8f)));
            // 母の手が上から被さって握り、一度引いてからそのまま連れて歩く
            Do(me, Wrapped(Hand(false, me.transform, Clasp, GiveWay, GiveBack, elbow, 0.55f, 0.3f, 2.3f, 0.35f), 1f, thumb, tip));
            Do(me, Wrapped(Hand(false, me.transform, Clasp + V(0.02f, 0.01f, 0.05f), GiveWay, GiveBack, elbow, 0.68f, 0.35f, 2.95f, 0.35f), 1f, thumb, tip));
            // 消えていくカットで、何も無い所を握りしめる。このカットには届かない秒に置く
            Do(me, Opened(Hand(false, me.transform, Clasp + V(0.02f, -0.04f, 0.01f), V(-0.10f, -0.05f, 1f), V(0.5f, -0.9f, 0f), elbow, 1.35f, 0.95f, length + 0.7f, 0.5f)));
            var mother = Mover(c, Mother, 0.60f, 1.40f, 0f, Walk, 1.1f, 0.12f);
            mother.Script.smooth = true;
            // 半身で歩き、顔が主人公へ向く
            mother.Script.turnFixed = true;
            mother.Script.yaw = -16f;
            Do(mother, A(StagedActor.Kind.Lean, 0.4f, 0.9f, V(-4f, 3f, -36f)));
            // 歩きの振りで後ろへ来た腕を、そのまま差し出す。一度前へ振ってから出すと、別の腕を出し直したように見える
            Do(mother, Opened(Hand(true, me.transform, HerReach, V(-0.72f, 0.16f, -0.67f), V(-0.55f, 0.65f, 0.55f), V(0.5f, -0.6f, 0.3f), 0.15f, 0.1f, 0.25f, 0.75f)));
            var look = A(StagedActor.Kind.Watch, 0.25f, 0.55f, V(-0.1f, 1.45f, 0f));
            look.space = me.transform;
            Do(mother, look);
            // 主人公の手が実際に来た所へ、母の手を合わせる
            var held = Taken(WristAt(me, false, 2.8f, me.transform));
            // 肘を下へ向けると、前腕が手の甲の側へ立ち上がって手首が横へ 55 度折れる。体の側へ向けて、前腕を手と同じ向きに揃える
            var herElbow = V(1f, 0.35f, 0f);
            var tugged = Taken(WristAt(me, false, Nearest, me.transform));
            Near(mother, tugged, Nearest, me.transform);
            // 差し出した手のひらの向きを保ったまま、主人公の手を迎えて握る
            var meet = Wrapped(Hand(true, me.transform, held, TakeWay, TakeBack, herElbow, 0.72f, 0.2f, 2.2f, 0.45f), 1f, V(0.35f, 0.35f, 0.85f), V(0.1f, 0.35f, 0.93f));
            meet.steady = true;
            Do(mother, meet);
            Do(mother, Wrapped(Hand(true, me.transform, tugged, TakeWay, TakeBack, herElbow, 0.88f, 0.2f, 2.95f, 0.35f), 1f, V(0.35f, 0.35f, 0.85f), V(0.1f, 0.35f, 0.93f)));
            var gap = Vector3.Distance(WristAt(mother, true, Nearest, me.transform), tugged);
            me.Close();
            mother.Close();
            Debug.Log("[Prologue] つないだ手。母の手首 " + tugged.ToString("F3") + " 母の立つ所 " + mother.Script.points[0].ToString("F2") + " 母の手首のずれ " + gap.ToString("F3") + " m");
            Strollers(c);
            var bus = Park(c, "Bus", "Bus", 0xb81c1c, true, V(-3.6f, 0f, 19f), 0f);
            Slide(c, bus, V(-3.6f, 0f, 26f), 0f, 0f, 5f, false);
            var cab = Park(c, "Cab", "Cab", 0x16181d, true, V(3.4f, 0f, 34f), 180f);
            Slide(c, cab, V(3.4f, 0f, 17f), 180f, 0f, 5f, true);
            c.Show(bus.gameObject, cab.gameObject);
            // 台詞の窓が画面の下を覆うので、伸ばし合う手は中央の高さへ入れる
            c.Look(V(-0.04f, 1.55f, 0.08f), V(0.30f, 1.42f, 1.5f), 56f, V(0f, 0f, 1.1f * length));
            c.shot.lookTo = V(0.24f, 1.02f, 1.5f + 1.1f * length);
            c.shot.fovTo = 54f;
            c.shot.easedLook = true;
            c.shot.steps = 1.75f;
            c.shot.bob = 0.018f;
            c.shot.shake = 0.35f;
            c.shot.sky = Day();
            calledCut = c;
            return c.Done();
        }

        // ---- 2 つないだ手 ----------------------------------------------------------------

        static PrologueShot HandsCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Hands, V(0f, 0f, 5.6f), s.street, s.powerOn, s.signs, s.adOn);
            var length = PrologueBeats.Length(PrologueCut.Hands);
            var me = Me(c, 1.1f, 0.1f);
            var her = Mover(c, "Sister", -0.70f, 0.30f, 3f, Walk, 1.1f, 0.16f);
            her.Script.points = new[] { V(-0.70f, 0f, 0.30f), V(-0.70f, 0f, 40f) };
            her.Script.smooth = true;
            her.Script.turnFixed = true;
            var t = V(-0.36f, 1.02f, 0.42f);
            // 途中で姉妹が握り直す
            foreach (var again in new[] { false, true })
            {
                var from = again ? 1.2f : -1f;
                var rise = again ? 0.25f : 0f;
                // 主人公の手が上から、姉妹の手が下から、斜めに交わって握り合う
                Do(me, Hand(true, me.transform, t + V(0.055f, 0.022f, -0.05f), V(-0.75f, -0.12f, 0.70f), V(0.15f, 1f, 0.1f), V(-0.3f, -1f, -0.5f), again ? 0.95f : 0.7f, again ? 0.9f : 0.7f, from, rise));
                Do(her, Hand(false, me.transform, t + V(-0.055f, -0.022f, -0.05f), V(0.75f, -0.05f, 0.70f), V(-0.15f, -1f, 0f), V(0.3f, -1f, -0.5f), again ? 1.05f : 0.8f, again ? 0.9f : 0.7f, from, rise));
            }
            // 空いた手は胸の横から先だけが見える。歩きの振りのままだと前腕が突き出ては戻るので、振りを小さくする
            var free = Hand(true, her.transform, V(-0.25f, 0.86f, 0.08f), V(0f, -1f, 0.2f), V(-1f, 0f, 0f), V(-0.3f, 0f, -1f), 0.2f, 0.1f);
            free.amount = 0.65f;
            Do(her, free);
            Mover(c, "Business_Male_02", 1.6f, 2.2f, 0f, Walk, 1.15f, 0.2f);
            Mover(c, "Female_Adult_12", -1.75f, 2.5f, 0f, Walk, 1.05f, 0.6f);
            Mover(c, "Female_Adult_11", -2.3f, 6.4f, 178f, Walk, 1.2f, 0.4f);
            // 隣を歩く姉妹の肩と髪を見てから、つないだ手へ目を落とす。斜め後ろからなので顔は髪に隠れる
            c.Look(V(-0.06f, 1.60f, 0.10f), V(-0.64f, 1.32f, 0.72f), 56f);
            c.shot.eyeTo = V(-0.22f, 1.55f, 0.06f + 1.1f * length);
            c.shot.lookTo = V(-0.36f, 1.02f, 0.46f + 1.1f * length);
            c.shot.fovTo = 40f;
            c.shot.easedLook = true;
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
            // model, x, z, 歩きの頭, 速さ, 顔を向ける横（度）, 顔を下げる（度）
            var list = new[]
            {
                new object[] { "Business_Male_02", -0.62f, 1.3f, 0.1f, 0.95f, 0f, 0f }, new object[] { "Female_Adult_12", 0.58f, 1.5f, 0.45f, 0.95f, 0f, 0f },
                new object[] { "Male_Adult_02", -1.7f, 2.6f, 0.7f, 0.95f, 25f, 0f }, new object[] { "Business_Female_03", 1.65f, 2.9f, 0.2f, 0.95f, 25f, 0f },
                new object[] { "Male_Adult_10", 0.02f, 3.3f, 0.85f, 1.25f, 0f, 0f }, new object[] { "Female_Adult_07", -1.05f, 2.7f, 0.35f, 0.95f, -25f, 0f },
                new object[] { "Male_Adult_16", 2.35f, 3.0f, 0.55f, 0.95f, -25f, 0f }, new object[] { "Male_Adult_01", -2.75f, 4.5f, 0.05f, 0.85f, 0f, 20f },
                new object[] { "Female_Adult_02", 1.05f, 5.1f, 0.62f, 0.95f, 0f, 0f }, new object[] { "Business_Male_04", -0.32f, 6.1f, 0.25f, 0.95f, 0f, 0f },
                new object[] { "Business_Female_01", 0.6f, 7.4f, 0.8f, 1.05f, 0f, 0f }, new object[] { "Male_Adult_09", -1.9f, 7.6f, 0.5f, 0.9f, 0f, 0f },
            };
            for (var i = 0; i < list.Length; i++)
            {
                var late = Mathf.Repeat(i * 0.618f, 1f);
                var speed = (float)list[i][4];
                var a = Mover(c, (string)list[i][0], (float)list[i][1], (float)list[i][2], 0f, Walk, speed, (float)list[i][3]);
                a.Script.napeCalm = new Color(0.40f, 1.25f, 1.60f);
                a.Script.napeBurnt = new Color(1.9f, 0.72f, 0.16f);
                Burnt(a, turn, 0f);
                // 光は全員同時、人は一人ずつ。いちばん手前の人は、ほかの人が崩れるのを見た後で最後に止まる
                var stop = turn + (i == 0 ? 0.95f : 0.05f + late * 0.75f);
                a.Script.pace = new[] { P(0f, speed), P(stop, speed), P(stop + 0.28f, 0f) };
                a.Script.steps = new[] { S(Walk, (float)list[i][3]), S(Idle, late, stop + 0.05f, 0.3f) };
                var side = (float)list[i][5];
                var down = (float)list[i][6];
                if (side != 0f || down != 0f) Do(a, A(StagedActor.Kind.Head, -1f, 0f, V(down, side, 0f), 1f, stop + 1f, 0.15f));
                Do(a, A(StagedActor.Kind.Lean, stop, 0.36f, V((late - 0.5f) * 14f, i % 3 == 0 ? 16f : -11f, (late - 0.5f) * 20f)));
                Do(a, A(StagedActor.Kind.Head, stop, 0.3f, V(i % 2 == 0 ? 20f : -18f, (late - 0.5f) * 30f, (late - 0.5f) * 16f)));
                if (i == 0) Do(a, A(StagedActor.Kind.Nape, turn + 1.18f, 0.65f));
                else if (i % 4 != 3) Do(a, A(StagedActor.Kind.Nape, stop + 0.08f + late * 0.2f, 0.65f, default(Vector3), 1f, 0f, 0f, i % 3 == 2));
                else
                {
                    // 自分より先に、隣で崩れる人を見る
                    var look = A(StagedActor.Kind.Watch, stop + 0.12f, 0.38f, V(i % 8 == 3 ? -1.2f : 1.2f, 1.4f, 0.4f));
                    look.space = a.transform;
                    Do(a, look);
                }
                if (i % 4 == 1) Do(a, A(StagedActor.Kind.Nape, stop + 0.16f, 0.65f, default(Vector3), 1f, 0f, 0f, i % 3 != 2));
                Do(a, A(StagedActor.Kind.Tremble, stop + 0.1f, 0.1f, V(1.6f, 0f, 0f)));
            }
            c.Look(V(0f, 1.55f, -0.25f), V(0.05f, 1.50f, 4f), 62f, V(0f, 0f, 0.95f * turn));
            c.shot.lookTo += V(0f, 0.95f, 0f);
            c.shot.fovTo = 50f;
            c.shot.easedLook = true;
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

        static GameObject wreck;

        /// <summary>爆ぜた後の看板。板の真ん中が焼け落ちて、縁に火が残る。爆ぜた後のカットで重ねて出す</summary>
        static void Wreck(Transform root, Stage s)
        {
            var t = Child(root, "AdWreck");
            var face = AdAt + Vector3.back * 0.12f;
            var soot = Bright("AdChar", Hex(0x0b0808));
            var fire = Glow("AdFire", Hex(0xff6a20) * 0.9f);
            // 向きの違う黒い板を重ねて、ぎざぎざの焼け跡にする
            var burnt = new[] { new Vector4(1.8f, -0.6f, 5.6f, 3.2f), new Vector4(3.4f, 0.9f, 4.4f, 3.0f), new Vector4(0.2f, -1.6f, 4.2f, 2.0f), new Vector4(4.6f, -1.6f, 3.6f, 2.6f), new Vector4(2.4f, 1.9f, 3.0f, 2.0f) };
            for (var i = 0; i < burnt.Length; i++)
            {
                var b = burnt[i];
                var go = Plate(t, "Char" + i, soot, face + new Vector3(b.x, b.y, -0.01f * i), Vector3.back, b.z, b.w);
                go.transform.localRotation *= Quaternion.Euler(0f, 0f, i * 37f - 60f);
            }
            var flames = new[] { new Vector4(-1.6f, -1.4f, 2.6f, 3.0f), new Vector4(1.2f, 1.6f, 3.4f, 3.8f), new Vector4(4.9f, 0.4f, 3.0f, 4.2f), new Vector4(3.0f, -2.6f, 3.8f, 2.6f) };
            for (var i = 0; i < flames.Length; i++)
                Plate(t, "Flame" + i, fire, face + new Vector3(flames[i].x, flames[i].y, -0.2f), Vector3.back, flames[i].z, flames[i].w);
            t.gameObject.SetActive(false);
            wreck = t.gameObject;
        }

        /// <summary>看板が爆ぜる秒（光が替わるカットの頭から）と所</summary>
        const float BlastAt = 0.85f;
        static readonly Vector3 BlastFrom = new Vector3(1.6f, 7.2f, 26.4f);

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
            c.shot.eyeTo = from.shot.eyeTo + V(0f, -0.02f, 0.35f);
            c.shot.lookTo = from.shot.lookTo + V(0f, -0.25f, 0.35f);
            c.shot.fovFrom = c.shot.fovTo = from.shot.fovTo;
            c.shot.even = false;
            c.shot.shake = 0.2f;
            c.shot.sky = TurnedSky();
            // 人が崩れ始めた後に、道の先のナーヴ・ターミナルの看板が爆ぜて、炎の後ろから黒い粒が噴き出す。
            // 黒い雲（後のカット）はここから立ち上る
            var at = c.shot.carried + BlastAt;
            Swarm(c, "BlastFire", Flame("BlastFlame", new Color(1.9f, 0.52f, 0.09f)), Burst(150, 1.4f, 4.6f, BlastFrom + V(0f, 0f, -0.2f), V(7.5f, 5.2f, 2f), V(0f, 2.2f, 0f), at, 0.32f, 0.95f, 71));
            Swarm(c, "BlastCore", Flame("BlastCore", new Color(2.6f, 1.7f, 0.6f)), Burst(70, 1.0f, 3.4f, BlastFrom + V(0f, -0.4f, -2.4f), V(5.2f, 3.6f, 1f), V(0f, 2f, 0f), at, 0.28f, 0.62f, 75));
            Swarm(c, "BlastHalo", Glow("BlastHalo", new Color(1.3f, 0.5f, 0.12f)), Burst(8, 12f, 22f, BlastFrom + V(0f, 0f, -3f), V(3f, 2f, 0.5f), V(0f, 1f, 0f), at, 0.15f, 0.9f, 76)).Plan.whole = true;
            Swarm(c, "BlastSmoke", Smoke(), Burst(420, 1.0f, 4.0f, BlastFrom + V(0f, 0.5f, 1.8f), V(9.5f, 7f, 1.4f), V(0f, 1.8f, 0f), at + 0.30f, 0.7f, 0f, 72));
            Swarm(c, "BlastGrains", Black(), Burst(1100, 0.25f, 1.7f, BlastFrom + V(0f, 0.8f, -0.4f), V(12.5f, 9f, 8f), V(0f, 2.0f, -2.5f), at + 0.22f, 0.9f, 0f, 73));
            Swarm(c, "BlastSparks", Spark(), Burst(90, 0.06f, 0.26f, BlastFrom, V(12f, 9f, 8f), V(0f, -2.5f, 0f), at, 0.6f, 1.2f, 74)).Plan.whole = true;
            c.shot.swapAt = BlastAt;
            c.shot.turns = true;
            c.shot.skyAfter = TurnedSky();
            c.shot.skyAfter.sun = Hex(0xff8a3c);
            c.shot.skyAfter.power = 2.3f;
            c.shot.jolts = new[] { new Vector2(BlastAt + 0.08f, 5f) };
            return c.Done();
        }

        // ---- 5 焼かれる ------------------------------------------------------------------

        static PrologueShot BurnedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Burned, V(0f, 0f, 6f), s.street, s.powerOff, s.signs, s.adOff, wreck);
            var a = Stander(c, "Business_Male_02", 0f, 0.8f, -12f);
            a.Pose(0f);
            var nape = c.root.InverseTransformPoint(a.Model.napes[0].transform.position);
            Do(a, A(StagedActor.Kind.Lean, 0f, 0.3f, V(-4f, -8f, 6f), 1f, 0.2f, 0.4f));
            Do(a, A(StagedActor.Kind.Head, 0f, 0.3f, V(-22f, 8f, -6f), 1f, 0.25f, 0.4f));
            // 膝が床に着いてから、上体が前へ折れる
            Do(a, A(StagedActor.Kind.Lean, 0.85f, 0.6f, V(5f, 34f, -6f)));
            Do(a, A(StagedActor.Kind.Kneel, 0.45f, 0.78f));
            Do(a, A(StagedActor.Kind.Head, 0.6f, 0.45f, V(24f, -6f, 8f)));
            Do(a, A(StagedActor.Kind.Tremble, 0f, 0.05f, V(2.2f, 0f, 0f)));
            Do(a, A(StagedActor.Kind.Nape, -0.2f, 0.65f));
            Do(a, A(StagedActor.Kind.Nape, 0.35f, 0.65f, default(Vector3), 1f, 0f, 0f, true));
            a.Script.grounded = true;
            // 膝をつく人にスカートや長い上着の人を選ぶと、腿が裾を突き抜ける
            var others = new[] { "Business_Female_02", "Male_Adult_02", "Business_Female_03" };
            for (var i = 0; i < others.Length; i++)
            {
                if (i == 2)
                {
                    // 奥の一人は、止まってうなじへ手が上がり、前へ折れるまでを録画のまま流す
                    var yaw = -16f;
                    Recorded(c, others[i], "nape", V(0.35f, 0f, 4.1f) - Ahead(yaw) * 1.28f, yaw, 1.3f);
                    continue;
                }
                var b = Stander(c, others[i], i == 0 ? -0.95f : 0.95f, 2.4f + i * 0.3f, i == 0 ? 20f : -16f, i * 0.3f);
                Do(b, A(StagedActor.Kind.Lean, 0.55f + i * 0.2f, 0.7f, V(0f, 34f, i * 8f)));
                Do(b, A(StagedActor.Kind.Kneel, 0.15f + i * 0.2f, 0.75f));
                Do(b, A(StagedActor.Kind.Nape, -0.5f, 0.65f, default(Vector3), 1f, 0f, 0f, i == 0));
                Do(b, A(StagedActor.Kind.Nape, 0.1f, 0.65f, default(Vector3), 1f, 0f, 0f, i != 0));
                Do(b, A(StagedActor.Kind.Tremble, -1f, 0.1f, V(2f, 0f, 0f)));
                b.Script.grounded = true;
            }
            foreach (var x in c.cast)
            {
                x.Script.napeBurnt = new Color(2.4f, 0.9f, 0.2f);
                Burnt(x, -1f, 0f);
            }
            // 襟と指だけを照らす。髪に当てると頭が燃えて見える
            var burn = Lamp(c.root, "Burn", nape + V(0f, -0.06f, -0.12f), Hex(0xff6a1c), 0.05f, 0.9f);
            var sparks = Swarm(c, "Sparks", Spark(), Bank(36, 0.006f, 0.02f, nape + V(0f, -0.02f, -0.05f), V(0.12f, 0.10f, 0.05f), V(0.05f, 0.16f, -0.12f), 0.05f, 5));
            sparks.Plan.whole = true;
            Swarm(c, "Fume", PaleSmoke(), Bank(150, 0.005f, 0.018f, nape + V(-0.02f, 0.10f, -0.02f), V(0.03f, 0.30f, 0.03f), V(-0.04f, 0.26f, 0f), 0.02f, 9));
            c.shot.swapAt = 0.6f;
            c.shot.swapOff = new[] { burn.gameObject, sparks.gameObject };
            c.Look(nape + V(-0.25f, 0.10f, -0.85f), nape + V(0f, 0.02f, 0f), 38f, V(0f, 0f, 0.06f));
            // 膝が折れるのに合わせて、目も下へ追う
            c.shot.eyeTo = nape + V(-0.30f, -0.12f, -0.68f);
            c.shot.lookTo = nape + V(-0.06f, -0.33f, 0.30f);
            c.shot.easedLook = true;
            c.shot.shake = 0.7f;
            c.shot.jolts = new[] { new Vector2(0f, 2.5f) };
            c.shot.sky = TurnedSky();
            c.shot.sky.power = 1.0f;
            return c.Done();
        }

        // ---- 6 止まる街 ------------------------------------------------------------------

        static StagedActor Kneeler(Cut c, string model, float x, float z, float yaw, float down = -2f)
        {
            var a = Stander(c, model, x, z, yaw, Mathf.Repeat(x * 3.7f, 1f));
            Do(a, A(StagedActor.Kind.Lean, down + 0.4f, 0.7f, V(0f, 42f, x * 4f)));
            Do(a, A(StagedActor.Kind.Kneel, down, 0.78f));
            Do(a, A(StagedActor.Kind.Nape, down - 0.35f, 0.65f));
            Do(a, A(StagedActor.Kind.Nape, down, 0.65f, default(Vector3), 1f, 0f, 0f, true));
            Do(a, A(StagedActor.Kind.Tremble, down, 0.2f, V(1.8f, 0f, 0f)));
            a.Script.grounded = true;
            Burnt(a, -1f, 7f);
            return a;
        }

        /// <summary>
        /// 膝をついたまま、腰から折って丸まり、前後に小さく揺れる。カットの中で一度だけ、背を反らせて頭が上がる。
        /// 揺れの長さは人ごと（side）と一つごとに変える
        /// </summary>
        static StagedActor Writhe(StagedActor a, float from, float side)
        {
            var span = side > 0f ? new[] { 1.45f, 0.95f, 1.65f, 1.3f } : new[] { 1.25f, 0.9f, 1.7f, 1.5f };
            var at = from;
            for (var i = 0; i < span.Length; i++)
            {
                var o = i % 2 == 0 ? side : -side;
                var up = i == 1;
                Do(a, A(StagedActor.Kind.Lean, at, span[i] * 0.45f, up ? V(3f * o, -18f, 5f * o) : V(4f * o, 8f, 6f * o), 1f, span[i] * 0.05f, span[i] * 0.5f));
                Do(a, A(StagedActor.Kind.Head, at + 0.05f, span[i] * 0.42f, up ? V(-22f, 8f * o, 4f * o) : V(8f, 5f * o, 3f * o), 1f, span[i] * 0.05f, span[i] * 0.5f));
                at += span[i];
            }
            return a;
        }

        /// <summary>立ったまま両手でうなじを押さえて震える人</summary>
        static StagedActor Sufferer(Cut c, string model, float x, float z, float yaw)
        {
            var a = Stander(c, model, x, z, yaw, Mathf.Repeat(x * 3.7f, 1f));
            Do(a, A(StagedActor.Kind.Lean, -2f, 0f, V(6f, 22f, -8f)));
            Do(a, A(StagedActor.Kind.Head, -2f, 0f, V(18f, 0f, 6f)));
            Do(a, A(StagedActor.Kind.Nape, -2f, 0f));
            Do(a, A(StagedActor.Kind.Nape, -2f, 0f, default(Vector3), 1f, 0f, 0f, true));
            Do(a, A(StagedActor.Kind.Tremble, -2f, 0f, V(2.6f, 0f, 0f)));
            Burnt(a, -1f, 7f);
            return a;
        }

        static StagedActor Lying(Cut c, string model, float x, float z, float yaw, bool faceUp)
        {
            var a = Stander(c, model, x, z, yaw, 0.2f);
            Do(a, A(StagedActor.Kind.Fall, -2f, 0f, V(faceUp ? -90f : 89f, 0f, 0f)));
            Do(a, A(StagedActor.Kind.Lean, -2f, 0f, V(faceUp ? 8f : -10f, 0f, 14f)));
            Do(a, A(StagedActor.Kind.Head, -2f, 0f, V(0f, 40f, 12f)));
            // 片手は頭の脇、片手は体の脇へ投げ出す。揃っていると腕立て伏せに見える
            var face = faceUp ? -1f : 1f;
            Do(a, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = true, space = a.transform, a = V(-0.36f, 0.05f, 1.66f * face), b = V(-0.4f, 0f, face), c = V(0f, 1f, 0f), d = V(-1f, 0f, 0f), curl = 0.4f, grip = 0.3f, at = -2f, amount = 1f });
            Do(a, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = false, space = a.transform, a = V(0.46f, 0.05f, 1.02f * face), b = V(0.6f, 0f, -0.3f * face), c = V(0f, 1f, 0f), d = V(1f, 0f, 0f), curl = 0.5f, grip = 0.3f, at = -2f, amount = 1f });
            a.Script.grounded = true;
            Burnt(a, -9f, 1f);
            return a;
        }

        /// <summary>逃げる人。走りに前のめりと、うしろの雲や連れへの目を重ねる</summary>
        static StagedActor Runner(Cut c, string model, float phase, float speed, Vector3[] points, float lean = 12f)
        {
            var a = Role(c, model, points, 0f, new[] { P(0f, speed) });
            a.Script.steps = new[] { S(Gait(a.Model, speed, Mathf.Repeat(phase * 7.3f, 1f)), phase) };
            // 録画の走りがもう前へ傾いているので、重ねる傾きは半分にする
            Do(a, A(StagedActor.Kind.Lean, -1f, 0f, V((phase - 0.5f) * 8f, lean * 0.5f, 0f)));
            Burnt(a, -9f, 1f);
            return a;
        }

        static StagedActor Back(StagedActor a, float at, float hold, Vector3 look)
        {
            return Do(a, A(StagedActor.Kind.Watch, at - 0.08f, 0.42f, look, 1f, Mathf.Max(0.05f, hold - 0.1f), 0.42f));
        }

        static PrologueShot StoppedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Stopped, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff, wreck);
            // 膝のつき方と秒は人ごとに変える
            Writhe(Kneeler(c, "Business_Female_02", -1.5f, 4.6f, 150f), 0f, 1f);
            // 歩いて来て、うなじを押さえたまま後ろへ倒れる人。倒れて動かなくなるまで録画のまま流す
            Burnt(Recorded(c, "Male_Adult_08", "back", V(-0.1f, 0f, 7.6f), 200f, 0.6f), 0.35f, 7f);
            // よろけながら歩いて来て、膝から崩れる
            var stagger = Kneeler(c, "Business_Male_07", -3f, 7.4f, 100f, 1.15f);
            stagger.Script.points = new[] { V(-3.75f, 0f, 7.75f), V(-3.3f, 0f, 7.35f), V(-2.7f, 0f, 7.3f), V(-1f, 0f, 7.2f) };
            stagger.Script.pace = new[] { P(0f, 1.05f), P(0.7f, 0.9f), P(1.25f, 0f) };
            stagger.Script.steps = new[] { S(Walk, 0.3f), S(Idle, 0.2f, 0.8f, 0.7f) };
            Do(stagger, A(StagedActor.Kind.Lean, -1f, 0f, V(-10f, 14f, 6f), 1f, 1.35f, 0.3f));
            Do(stagger, A(StagedActor.Kind.Lean, 0.3f, 0.4f, V(14f, 6f, -10f), 1f, 0.05f, 0.4f));
            Writhe(stagger, 1.8f, -1f);
            Sufferer(c, "Business_Female_01", 0.6f, 7.4f, 190f);
            Lying(c, "Male_Adult_13", -0.75f, 3.4f, 70f, false);
            Lying(c, "Female_Adult_02", 3f, 4.4f, 200f, true);
            // 倒れた人を起こそうとする人。二度引いて起きず、顔を上げて助けを探す
            var help = Stander(c, "Female_Adult_12", 0.05f, 4.25f, 186f, 0.4f);
            Do(help, A(StagedActor.Kind.Lean, -2f, 0f, V(0f, 46f, 0f)));
            Do(help, A(StagedActor.Kind.Kneel, -2f, 0f));
            Do(help, A(StagedActor.Kind.Lean, 0.5f, 0.4f, V(6f, -14f, 8f), 1f, 0.4f, 0.4f));
            Do(help, A(StagedActor.Kind.Lean, 1.6f, 0.4f, V(-6f, -12f, -8f), 1f, 0.2f, 0.3f));
            Do(help, A(StagedActor.Kind.Lean, 2.3f, 0.35f, V(0f, -20f, 0f)));
            Do(help, A(StagedActor.Kind.Watch, 2.4f, 0.3f, V(-0.6f, 1.4f, 1.2f)));
            Do(help, Hand(false, null, V(-0.10f, 0.28f, 3.66f), V(-0.3f, -0.6f, -1f), V(0f, 1f, -0.6f), V(-1f, -0.3f, 0f), 0.6f, 0.4f));
            Do(help, Hand(true, null, V(0.20f, 0.26f, 3.64f), V(0.1f, -0.6f, -1f), V(0f, 1f, -0.6f), V(1f, -0.3f, 0f), 0.6f, 0.4f));
            help.Script.grounded = true;
            Burnt(help, -9f, 1f);
            // 走る人は二人だけ。逃げる画は次のカットの役
            Back(Runner(c, "Male_Adult_04", 0.2f, 3.4f, new[] { V(-3.5f, 0f, 9f), V(2f, 0f, 8.6f), V(8f, 0f, 9f) }), 0.6f, 0.7f, V(0f, 6f, 26f));
            // 爆ぜた看板から黒い粒が立ち上り続ける
            Swarm(c, "Source", Black(), Strands(520, 0.25f, 1.1f, BlastFrom + V(0f, 4.5f, 0.6f), V(4.5f, 7.5f, 2.5f), V(0f, 0.8f, -0.5f), 0.8f, Vector3.up, 75));
            foreach (var a in c.cast) if (a.name != "Male_Adult_13" && a.name != "Female_Adult_02") Do(a, Cry(-1f, 0f, 9f));
            // 終わりに目の前を横切って、画を体で埋める
            var close = Runner(c, "Male_Adult_01", 0.8f, 3.6f, new[] { V(2.6f, 0f, 2.9f), V(-0.6f, 0f, 2.35f), V(-5f, 0f, 2.0f) });
            close.Script.pace = new[] { P(0f, 0f), P(2.4f, 0f), P(2.6f, 3.6f) };
            close.Script.steps = new[] { S(Idle, 0.2f), S(Gait(close.Model, 3.6f, 0.5f), 0.8f, 2.35f, 0.2f) };
            Park(c, "Bus", "Bus", 0xb81c1c, false, V(-1.2f, 0f, 14.5f), -48f);
            var cab = Park(c, "Cab", "Cab", 0x16181d, true, V(2.6f, 0f, 23f), 178f);
            Slide(c, cab, V(2.4f, 0f, 10.6f), 112f, 1.2f, 1.0f, true);
            Park(c, "CarRed", "Estate", 0x6e1c1c, false, V(4.6f, 0f, 14.6f), 169f);
            Park(c, "CarBlue", "Car", 0x3a3d40, false, V(-4.6f, 0f, 9.4f), 28f);
            Swarm(c, "Wreck", Smoke(), Bank(90, 0.7f, 2.4f, V(4.5f, 4.6f, 15f), V(1.1f, 4.4f, 1f), V(0.25f, 0.5f, 0f), 0.3f, 3));
            Plate(c.root, "Fire", Glow("Fire", Hex(0xff6a20) * 0.8f), V(4.4f, 1.1f, 13f), Vector3.back, 3.4f, 2.8f);
            c.Look(V(-1.6f, 1.30f, 0.6f), V(-0.5f, 0.70f, 4.0f), 50f);
            c.shot.eyeTo = V(-0.6f, 1.30f, 1.4f);
            c.shot.lookTo = V(1.4f, 1.10f, 9.5f);
            c.shot.even = false;
            c.shot.shake = 0.6f;
            var sky = TurnedSky();
            sky.sky = sky.haze = Hex(0x8a6f5e);
            sky.density = 0.018f;
            sky.power = 1.0f;
            c.shot.sky = sky;
            return c.Done();
        }

        // ---- 7 逃げ惑う人 ----------------------------------------------------------------

        /// <summary>雲が日を隠し始めた空。黒い雲の輪郭が出るよう、後ろの空は明るく残す</summary>
        const int Overcast = 0x8d8088;

        static PrologueShot FlightCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Flight, V(0f, 0f, 4f), s.street, s.powerOff, s.signs, s.adOff, wreck);
            var cloud = V(0f, 9f, 30f);
            // 主人公は押されて後ろへ下がる。目の置き場は -2.0 - 0.4 t
            var who = new[]
            {
                "Male_Adult_01", "Business_Female_01", "Business_Male_06", "Female_Adult_04", "Male_Adult_16", "Female_Adult_09",
                "Delivery_Male_01", "Male_Adult_08", "Business_Male_07", "Female_Adult_07", "Male_Adult_10", "Female_Adult_11", "Business_Male_04", "Male_Adult_02", "Business_Female_03",
                "Male_Adult_04", "Female_Adult_12",
            };
            // 走り出す x, 目の横を抜ける x, 抜ける秒, 速さ。1.2・2.3・3.1・3.85 秒の人が肩に当たる
            var way = new[]
            {
                new Vector4(-0.9f, -0.44f, 1.2f, 3.6f), new Vector4(1.5f, 1.0f, 0.9f, 3.8f), new Vector4(-2.2f, -1.5f, 1.6f, 3.5f), new Vector4(1.2f, 0.75f, 1.9f, 3.3f),
                new Vector4(0.2f, 0.45f, 2.3f, 3.7f), new Vector4(2.7f, 1.9f, 2.5f, 3.6f), new Vector4(-0.8f, -1.0f, 2.7f, 3.8f), new Vector4(0.9f, 1.05f, 2.95f, 3.4f),
                new Vector4(-0.2f, -0.45f, 3.1f, 3.9f), new Vector4(1.9f, 1.3f, 3.35f, 3.5f), new Vector4(-2.0f, -1.3f, 3.6f, 3.7f), new Vector4(0.4f, 0.40f, 3.6f, 4.0f),
                new Vector4(1.3f, 0.95f, 0f, 3.4f), new Vector4(-0.9f, -0.7f, 4.3f, 3.8f), new Vector4(0.6f, 0.1f, 4.75f, 3.9f),
                new Vector4(-0.3f, -0.35f, 4.35f, 3.7f), new Vector4(1.7f, 1.2f, 4.5f, 3.6f),
            };
            // 走り出すのが遅れる人の秒。それまでは立ちすくんで雲を振り返っている
            var late = new float[who.Length];
            late[5] = 0.7f;
            late[9] = 1.25f;
            late[13] = 0.45f;
            late[16] = 1.7f;
            for (var i = 0; i < who.Length; i++)
            {
                var r = Mathf.Repeat(i * 0.618f + 0.2f, 1f);
                var w = way[i];
                var trips = i == 12;
                var pass = -2.0f - 0.4f * w.z;
                // 立ちすくむ人は、走り出してから抜けるまでの分だけ手前に居る
                var from = V(w.x, 0f, pass + w.w * (late[i] > 0f ? w.z - late[i] - 0.2f : w.z));
                var to = V(w.y, 0f, pass);
                var lean = i == 7 ? 20f : 9f + r * 8f;
                if (i == 0)
                {
                    // 目の前で肩が当たり、よろけて走り抜ける。当たる 1.0 秒の時に目の 0.7 m 先にいるよう、始めの所を決める
                    Do(Burnt(Recorded(c, who[i], "shoveRun", V(-0.25f, 0f, 1.7f), 180f, 0f), -9f, 1f), Cry(-1f, 0f, 14f));
                    continue;
                }
                if (trips)
                {
                    // つまずいて、腕を伸ばしたまま倒れる。録画のまま流す
                    Do(Burnt(Recorded(c, who[i], "trip", V(1.25f, 0f, 5.6f), 184f, 0.35f), -9f, 1f), Cry(0.8f, 0.2f, 16f));
                    continue;
                }
                if (i == 14)
                {
                    // 走って来て止まり、口を押さえて左右を捜し、また走る
                    Burnt(Recorded(c, who[i], "lookrun", V(-0.45f, 0f, 6.6f), 176f, 0.5f), -9f, 1f);
                    continue;
                }
                var a = Runner(c, who[i], r, w.w, new[] { from, Vector3.Lerp(from, to, 0.5f) + V((r - 0.5f) * 0.4f, 0f, 0f), to, to + V(w.y * 0.3f, 0f, -8f) }, lean);
                // 頭をかばってかがんで走る人
                if (i == 7 || i == 10)
                {
                    a.Script.steps = new[] { S(Clip(a.Model, "crouchrun"), r) };
                    // 録画は右の手首が裏返るこまを含むので、かばう腕は重ねて決める
                    Do(a, A(StagedActor.Kind.Shield, -1f, 0f));
                }
                if (late[i] > 0f)
                {
                    a.Script.pace = new[] { P(0f, 0f), P(late[i], 0f), P(late[i] + 0.4f, w.w) };
                    a.Script.steps = new[] { S(Idle, r), S(Gait(a.Model, w.w, r), r, late[i], 0.25f) };
                    Do(a, A(StagedActor.Kind.Lean, -1f, 0f, V(0f, -6f, r < 0.5f ? 34f : -34f), 1f, 0.8f + late[i], 0.6f));
                    Back(a, -0.6f, 0.45f + late[i], V(r < 0.5f ? 9f : -9f, 6f, 16f));
                }
                Do(a, Cry(r * 0.8f, 0.25f, 7f + Mathf.Repeat(r * 5.3f, 1f) * 11f));
                if (i == 3) Do(a, A(StagedActor.Kind.Nape, -1f, 0f));
                else if (i == 1 || i == 6 || i == 9 || i == 11) Back(a, 0.2f + r * 1.4f, 0.7f, cloud);
                // 主人公や隣の人と肩が当たってよろける
                if (i == 4 || i == 8) Do(a, A(StagedActor.Kind.Lean, w.z - 0.08f, 0.2f, V(w.y < 0f ? -12f : 12f, 4f, w.y < 0f ? 18f : -18f), 1f, 0.1f, 0.35f));
            }
            var down = Kneeler(c, "Female_Adult_02", -1.5f, 3.6f, 200f, -2f);
            Back(down, 0.6f, 1.2f, cloud);
            // 膝をついた連れの所で止まり、腕を引いてからまた走る
            var pull = Role(c, "Male_Adult_09", new[] { V(-1.2f, 0f, 8.2f), V(-0.95f, 0f, 4.2f), V(-0.8f, 0f, -8f) }, 0f,
                new[] { P(0f, 3.4f), P(0.9f, 3.4f), P(1.3f, 0.2f), P(2.1f, 0.2f), P(2.5f, 3.6f) });
            var haste = Gait(pull.Model, 3.5f, 0f);
            pull.Script.steps = new[] { S(haste, 0.3f), S(Idle, 0f, 1.1f, 0.3f), S(haste, 0.5f, 2.05f, 0.3f) };
            Do(pull, A(StagedActor.Kind.Lean, -1f, 0f, V(0f, 10f, 0f)));
            Do(pull, A(StagedActor.Kind.Lean, 1.1f, 0.3f, V(16f, 24f, 0f), 1f, 0.6f, 0.4f));
            Do(pull, A(StagedActor.Kind.Watch, 0.9f, 0.3f, V(-1.5f, 0.9f, 3.6f), 1f, 0.9f, 0.3f));
            Do(pull, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = false, a = V(-1.36f, 1.0f, 3.72f), b = V(-1f, -0.5f, -0.2f), c = V(0f, 1f, 0.2f), d = V(0f, -1f, 1f), curl = 0.7f, grip = 0.5f, at = 1.1f, rise = 0.3f, hold = 0.7f, fall = 0.3f, amount = 1f });
            Burnt(pull, -9f, 1f);
            Park(c, "Bus", "Bus", 0xb81c1c, false, V(-3.9f, 0f, 17f), -28f);
            Park(c, "Car", "Car", 0x3a3d40, false, V(4.2f, 0f, 10f), 140f);
            // 芯は暗く詰まり、外へ行くほど細い筋になって渦に引かれる。道いっぱいに車と看板を呑んで進む
            var spin = V(0.15f, 0.25f, -1f);
            Swarm(c, "Cloud", Black(), Core(520, 1.2f, 3.4f, V(0f, 9f, 37f), V(8f, 9f, 7f), V(0f, 0.2f, -4.8f), 1.1f, spin, 11));
            Swarm(c, "CloudEdge", Black(), Strands(1500, 0.5f, 2.0f, V(0f, 9f, 33f), V(12f, 11f, 8f), V(0f, 0.2f, -5.0f), 1.6f, spin, 14));
            Swarm(c, "CloudFoot", Black(), Core(160, 0.9f, 2.6f, V(0f, 2.0f, 34f), V(7.5f, 2.4f, 6f), V(0f, 0f, -4.9f), 0.3f, Vector3.up, 12));
            c.Look(V(0.05f, 1.42f, -2.0f), V(0f, 1.55f, 4f), 48f, V(0f, 0f, -1.6f));
            c.shot.rollFrom = -4f;
            c.shot.rollTo = -2f;
            c.shot.steps = 1.6f;
            c.shot.bob = 0.02f;
            c.shot.shake = 1.5f;
            c.shot.jolts = new[] { new Vector2(1.2f, 5f), new Vector2(2.3f, 7f) };
            c.shot.sky = Dusk(1.9f, 0.006f, 0.8f, Overcast);
            return c.Done();
        }

        // ---- 8 離れる手 ------------------------------------------------------------------

        static PrologueShot PartedCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Parted, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff, wreck);
            // 縞の人の肩が姉妹の肩に重なり始める秒、体の向きが変わり始める秒、つないだ手が抜ける秒。
            // 重なった最初のこまで肩が押され、足が半歩ずれ、それから向きが変わって、その勢いで手が抜ける
            const float touch = 0.50f, hit = 0.52f, split = 0.85f;
            var me = Me(c, 0f, 0f);
            me.Script.steps = new[] { S(Walk, 0.3f) };
            // 人の流れは前のカットと同じく、こちらへ向かって来る。姉妹は奥へ押し流される。
            // 主人公の左手より画の右へ寄せる。真後ろへ離すと、伸ばした腕が目の線と重なって、畳んだ腕に見える
            // 手が抜けると振り向き、後ろ向きに押されながら、こちらへ手を伸ばす
            Vector3 stood = V(-0.55f, 0f, 0.88f), shoved = V(-0.69f, 0f, 0.83f);
            var half = (shoved - stood).magnitude;
            var her = Role(c, "Sister", new[] { stood, shoved, V(-0.28f, 0f, 1.8f), V(-0.22f, 0f, 3.4f) }, -8f,
                new[] { P(0f, 0f), P(touch, 0f), P(touch + 0.06f, half * 12.5f), P(touch + 0.16f, 0f), P(split, 1.0f), P(split + 0.1f, 2.2f), P(1.4f, 1.3f), P(3f, 0.6f) },
                S(Walk, 0.4f, 0f, 0.25f, -1f), S(Walk, 0.583f, hit + 0.02f, 0.3f, -1f));
            // 半歩のぶん余計に進むので、向き直り終わりの足が替わらないよう、二つ目の歩きの始まりをずらす
            her.Script.steps[1].from += 0.239f / her.Model.strides[Walk];
            her.Script.smooth = true;
            her.Script.turnFixed = true;
            // 二つ目の歩きは、向き直り終わりに右足が着いている所から始める。足は向き直りの間、片方ずつ床に残る
            her.Script.strafeFrom = hit + 0.74f;
            // 正面を向ききる秒は、人が横切って顔を隠す秒に合わせてある。頭が先に回り、体が追い、足は片方ずつ踏み替える
            var spun = A(StagedActor.Kind.Turn, hit + 0.02f, 0.72f, V(0f, 166f, 0f));
            spun.b = V(1f, 1f, 0f);
            Do(her, spun);
            var hold = V(-0.30f, 1.08f, 0.50f);
            Do(me, Hand(true, me.transform, hold + V(0.02f, 0f, -0.03f), V(-0.45f, 0.05f, 1f), V(0.5f, 0.8f, 0f), V(-0.5f, -1f, 0f), 0.75f, 0.5f));
            // 指の曲げはクリップの形に重なる。歩きの軽く握った形から開くには負にする
            // 抜けた瞬間は指だけが開いてその場に残り、姉妹の手だけが遠のく。追って伸ばすのは、間がはっきり開いてから。
            // すぐに追わせると手がまた重なって、離れた所が読めない。指を起こして甲を目へ向けると、開いた手に見える
            Do(me, Hand(true, me.transform, V(-0.31f, 1.10f, 0.49f), V(-0.35f, 0.45f, 0.8f), V(0.2f, 0.8f, -0.5f), V(-0.5f, -1f, 0f), -0.35f, -0.3f, split, 0.1f));
            Do(me, Hand(true, me.transform, V(-0.36f, 1.20f, 0.68f), V(-0.35f, 0.65f, 0.67f), V(0.1f, 0.7f, -0.7f), V(-0.5f, -1f, 0f), -0.40f, -0.35f, split + 0.3f, 0.45f));
            Do(me, Hand(true, me.transform, V(-0.36f, 1.19f, 0.76f), V(-0.35f, 0.35f, 0.9f), V(0.1f, 0.9f, -0.4f), V(-0.5f, -1f, 0f), 0.10f, 0.05f, 2.4f, 0.4f));
            Do(her, A(StagedActor.Kind.Lean, -1f, 0f, V(4f, 6f, 10f)));
            Do(her, A(StagedActor.Kind.Head, -1f, 0f, V(35f, 0f, 0f), 1f, split + 1f, 0.4f));
            Do(her, Hand(false, me.transform, hold, V(0.5f, -0.05f, -0.9f), V(-0.4f, 0.8f, 0f), V(0.3f, -1f, 0f), 0.8f, 0.5f));
            // 抜けた手は体に引かれて遠のき、そこからこちらへ伸びたまま流されていく。狙いは奥へ動かすだけにして、二度と主人公の手へ近づけない。
            // 体より速く奥へ動かすと腕が畳まれて、腰に当てた手に見える
            Vector3 toMe = V(-0.05f, 0.25f, -1f), above = V(0f, 1f, 0.25f), wing = V(-0.8f, -0.6f, 0f);
            Do(her, Opened(Hand(false, me.transform, V(-0.37f, 1.22f, 0.92f), toMe, above, wing, 0.10f, 0.05f, split, 0.30f)));
            Do(her, Opened(Hand(false, me.transform, V(-0.42f, 1.28f, 1.25f), V(-0.12f, 0.75f, -0.66f), V(0f, 0.65f, 0.75f), wing, 0.06f, 0f, split + 0.30f, 0.55f)));
            // 当たった右の肩が後ろへ持って行かれ、体が左へよろける
            Do(her, A(StagedActor.Kind.Lean, touch - 0.02f, 0.08f, V(-18f, 4f, 24f), 1f, 0.14f, 0.36f));
            Do(her, A(StagedActor.Kind.Head, touch - 0.02f, 0.08f, V(0f, 0f, -14f), 1f, 0.06f, 0.3f));
            Do(her, A(StagedActor.Kind.Lean, split, 0.35f, V(-14f, 10f, 8f), 1f, 0.2f, 0.5f));
            // 肩ごと前へ出して手を伸ばす
            Do(her, A(StagedActor.Kind.Lean, split + 0.5f, 0.5f, V(0f, 16f, -14f)));
            // 人に押されて体が先に回り、顔は遅れて付いて来る。正面を向き切る前に人が横切り、目は離れていく手へ落とすので、顔は額の髪と、間を横切る人で一部が隠れる
            Do(her, A(StagedActor.Kind.Head, hit, 0.30f, V(8f, -60f, 0f), 1f, 0.10f, 0.42f));
            // 人が横切るより先に向き終わるので、向き終わる時にはもう伏せている
            Do(her, A(StagedActor.Kind.Head, split - 0.05f, 0.36f, V(56f, 4f, 8f)));
            // 人が横切った後、遠くから顔を上げて呼ぶ。首の動きは足し合わされるので、上げる分だけを書く
            Do(her, A(StagedActor.Kind.Head, split + 0.9f, 0.35f, V(-20f, 4f, 2f)));
            Do(her, Cry(split + 0.7f, 0.2f, 12f));
            // x, z = 0.9 に着く秒, 速さ, 前のめり。姉妹の流される道にも、右から横切る人の道にも重ねない。三人目の道は下で決める
            var who = new[] { "Male_Adult_16", "Female_Adult_09", "Male_Adult_01", "Business_Male_02", "Female_Adult_04", "Male_Adult_09", "Business_Male_06", "Female_Adult_11", "Male_Adult_10" };
            // 二人の間を横切る人。姉妹が一瞬隠れ、次に見えた時には遠い
            var between = Runner(c, "Male_Adult_08", 0.35f, 3.9f, new[] { V(5.74f, 0f, 5.14f), V(-0.1f, 0f, 1.5f), V(-3.2f, 0f, 0.3f) }, 14f);
            Do(between, Cry(-1f, 0f, 12f));
            var way = new[]
            {
                new Vector4(0.95f, 0.3f, 3.5f, 12f), new Vector4(1.0f, 0.95f, 3.4f, 16f), new Vector4(0f, 0f, 4.4f, 14f), new Vector4(0.55f, 1.3f, 3.5f, 14f), new Vector4(-1.9f, 1.6f, 3.4f, 16f),
                new Vector4(-2.7f, 2.2f, 3.6f, 12f), new Vector4(0.6f, 1.65f, 3.3f, 14f), new Vector4(0.8f, 2.5f, 3.5f, 15f), new Vector4(0.35f, 2.9f, 3.6f, 12f),
            };
            for (var i = 0; i < who.Length; i++)
            {
                var w = way[i];
                // 三人目は touch の秒に、姉妹の右の肩へぶつかり、二こまのあいだ肩で押してから画の右へ抜ける。つないだ手と目の間には入れない
                var path = i == 2
                    ? new[] { V(0.154f, 0f, 3.225f), V(-0.20f, 0f, 1.02f), V(-0.27f, 0f, 0.90f), V(0.72f, 0f, 0.42f), V(1.1f, 0f, -6f) }
                    : new[] { V(w.x + 0.15f, 0f, 0.9f + w.y * w.z), V(w.x, 0f, 0.75f), V(w.x * 1.3f, 0f, -6f) };
                var a = Runner(c, who[i], Mathf.Repeat(i * 0.618f, 1f), w.z, path, w.w);
                if (i == 2)
                {
                    // 当たっている間は足が止まりかけ、肩が姉妹の側へ残る。離れてから反対へ振られる
                    a.Script.pace = new[] { P(0f, w.z), P(touch, w.z), P(touch + 0.015f, 1.66f), P(touch + 0.1f, 1.66f), P(touch + 0.2f, 4.6f) };
                    Do(a, A(StagedActor.Kind.Lean, touch - 0.12f, 0.12f, V(12f, 0f, -10f), 1f, 0.1f, 0.12f));
                    Do(a, A(StagedActor.Kind.Lean, touch + 0.1f, 0.12f, V(-10f, 6f, 20f), 1f, 0.05f, 0.3f));
                    // 姉妹の側の腕は胸の前へ畳む。振ったままだと、つないだ二人の腕を突き抜ける
                    var tuck = Hand(false, a.transform, V(0.04f, 1.20f, 0.42f), V(-1f, 0.35f, 0.25f), V(0f, 0.2f, 1f), V(0.35f, -1f, -0.15f), 0.7f, 0.4f, touch - 0.14f, 0.12f);
                    tuck.hold = 0.5f;
                    tuck.fall = 0.3f;
                    Do(a, tuck);
                }
                if (i == 1 || i == 4 || i == 7) Back(a, w.y - 1f, 0.5f, V(0f, 9f, 30f));
                Do(a, Cry(-1f, 0f, 6f + Mathf.Repeat(i * 0.38f, 1f) * 12f));
            }
            // 目は上着の襟より前へ出しておく。体が前へ傾くと襟が画を塞ぐ
            c.Look(V(0.02f, 1.60f, 0.16f), V(-0.30f, 1.08f, 0.62f), 54f, V(0.03f, -0.02f, -0.04f));
            c.shot.lookTo = V(-0.50f, 1.24f, 2.1f);
            c.shot.fovTo = 56f;
            c.shot.easedLook = true;
            c.shot.shake = 1.6f;
            c.shot.jolts = new[] { new Vector2(touch + 0.02f, 4f), new Vector2(split, 9f), new Vector2(1.9f, 4f), new Vector2(2.8f, 6f) };
            c.shot.sky = Dusk(1.7f, 0.007f, 0.7f, Overcast);
            Park(c, "Bus", "Bus", 0xb81c1c, false, V(-3.9f, 0f, 18f), -28f);
            var spin = V(0.15f, 0.25f, -1f);
            Swarm(c, "Cloud", Black(), Core(480, 1.2f, 3.4f, V(0f, 6f, 22f), V(8.5f, 6.5f, 6f), V(0f, -0.2f, -1.4f), 1.1f, spin, 13));
            Swarm(c, "CloudEdge", Black(), Strands(1500, 0.45f, 1.7f, V(0f, 6.5f, 19f), V(11f, 9f, 6f), V(0f, -0.2f, -1.6f), 1.6f, spin, 15));
            return c.Done();
        }

        // ---- 9 黒い雲 --------------------------------------------------------------------

        static PrologueShot CloudCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Cloud, V(0f, 0f, 3f), s.street, s.powerOff, s.signs, s.adOff, wreck);
            // 捜す、見上げる、腕でかばって下がる
            var me = Role(c, "Me", new[] { V(0.35f, 0f, 3f), V(0.35f, 0f, 1f) }, 4f, new[] { P(0f, 0f), P(2.9f, 0f), P(3.05f, 1.3f), P(3.3f, 0f) }, S(Idle));
            me.Script.turnFixed = true;
            Do(me, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = true, space = me.transform, a = V(-0.34f, 1.15f, 0.60f), b = V(-0.2f, 0f, 1f), c = V(0f, 1f, 0f), d = V(-0.6f, -1f, 0f), curl = 0.25f, grip = 0.1f, at = -1f, hold = 1.3f, fall = 0.6f, amount = 1f });
            Do(me, A(StagedActor.Kind.Head, 0.2f, 0.3f, V(0f, -35f, 0f), 1f, 0.2f, 0.3f));
            Do(me, A(StagedActor.Kind.Lean, 0.2f, 0.35f, V(0f, 0f, 14f), 1f, 0.15f, 0.3f));
            Do(me, A(StagedActor.Kind.Head, 0.7f, 0.35f, V(0f, 32f, 0f), 1f, 0.15f, 0.35f));
            Do(me, A(StagedActor.Kind.Lean, 0.7f, 0.35f, V(0f, 0f, -14f), 1f, 0.1f, 0.35f));
            Do(me, A(StagedActor.Kind.Lean, 0.95f, 0.2f, V(8f, 4f, 10f), 1f, 0.05f, 0.35f));
            Do(me, A(StagedActor.Kind.Head, 1.6f, 0.8f, V(-28f, -4f, 0f)));
            Do(me, A(StagedActor.Kind.Lean, 2.2f, 0.6f, V(3f, -14f, 0f)));
            Do(me, Hand(false, me.transform, V(0.2f, 1.62f, 0.26f), V(-0.8f, 0.6f, 0f), V(0f, 0.3f, 1f), V(1f, -0.4f, 0.2f), 0.3f, 0.2f, 2.5f, 0.35f));
            c.Show(Hood());
            Lying(c, "Male_Adult_13", -1.9f, 4.8f, 70f, false);
            Lying(c, "Business_Male_02", -0.7f, 8f, 150f, false);
            // 最後の二人が両脇を抜けると、動く人はいなくなる
            Back(Runner(c, "Male_Adult_04", 0.3f, 3.7f, new[] { V(-0.75f, 0f, 6.4f), V(-0.35f, 0f, 3f), V(-1.4f, 0f, -6f) }, 14f), 0.0f, 0.3f, V(0f, 9f, 30f));
            Runner(c, "Business_Female_02", 0.7f, 3.5f, new[] { V(1.9f, 0f, 5.6f), V(1.25f, 0f, 3f), V(1.6f, 0f, -6f) }, 16f);
            Park(c, "Car", "Car", 0x3a3d40, false, V(-3.9f, 0f, 10f), 22f);
            Park(c, "CarRed", "Estate", 0x6e1c1c, false, V(4.1f, 0f, 12f), 150f);
            // 道の先で渦を巻く雲の壁と、そこから巻き下りて主人公へ伸びる筋
            var spin = V(0f, 0.35f, -1f);
            Swarm(c, "Cloud", Black(), Core(620, 1.2f, 3.4f, V(0f, 9.5f, 28f), V(8.5f, 8.5f, 10f), V(0f, -0.7f, -3.2f), 1.1f, spin, 21));
            Swarm(c, "CloudEdge", Black(), Strands(2000, 0.5f, 2.0f, V(0f, 9.5f, 24f), V(12f, 11f, 11f), V(0f, -0.8f, -3.6f), 1.6f, spin, 24));
            Swarm(c, "Tongue", Black(), Strands(1200, 0.2f, 0.8f, V(0.3f, 9f, 12f), V(3.6f, 6.5f, 5f), V(0f, -1.7f, -2.4f), 1.8f, V(0.1f, 1f, -0.5f), 22));
            Swarm(c, "Motes", Mote(), Bank(320, 0.03f, 0.12f, V(0f, 3.6f, 6f), V(5f, 3.2f, 6f), V(0f, -0.35f, -0.7f), 0.25f, 23));
            // 主人公に当たっていた日が、雲に隠れて一度だけ消える
            var sun = Lamp(c.root, "LastSun", V(-0.6f, 3.4f, 1.6f), Hex(0xffb080), 5f, 6f);
            c.shot.swapAt = 1.6f;
            c.shot.swapOff = new[] { sun.gameObject };
            c.Look(V(-0.15f, 0.90f, -0.6f), V(0.12f, 2.0f, 5f), 52f, V(0f, 0f, 0.3f));
            c.shot.lookTo = V(0.12f, 3.2f, 5.3f);
            c.shot.even = false;
            c.shot.shake = 0.35f;
            c.shot.sky = Dusk(1.2f, 0.010f, 0.3f, Overcast);
            return c.Done();
        }

        /// <summary>かぶったフード。うしろ姿のカットだけで出す（主人公の髪と頭を見せない）</summary>
        static GameObject Hood()
        {
            var b = Of("Me");
            var head = b.rig.animator.GetBoneTransform(HumanBodyBones.Head);
            var hood = new GameObject("Hood").transform;
            var mat = Lit("Hood", Yellow, 0.12f);
            // 頭より一回り大きい袋と、肩へつながる裾
            var at = new[] { V(0f, 0.095f, 0f), V(0f, 0.02f, -0.045f), V(0f, -0.075f, -0.035f), V(0f, -0.14f, -0.05f) };
            var size = new[] { V(0.265f, 0.32f, 0.295f), V(0.255f, 0.27f, 0.25f), V(0.27f, 0.17f, 0.23f), V(0.36f, 0.16f, 0.27f) };
            for (var i = 0; i < at.Length; i++)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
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

        /// <summary>座標は路地の舞台のまま。大通りの真ん中から、人の流れを外れて口（z = 11）へ斜めに走り込む</summary>
        static PrologueShot RefugeCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Refuge, Vector3.zero, s.alley, s.alleyDusk);
            var length = PrologueBeats.Length(PrologueCut.Refuge);
            Vector3 from = V(-2.1f, 0f, 14.9f), to = V(0f, 0f, 0.9f);
            var ahead = (to - from).normalized;
            var me = Role(c, "Me", new[] { from, to }, 0f, new[] { P(0f, (to - from).magnitude / length) });
            me.Script.steps = new[] { S(Gait(me.Model, (to - from).magnitude / length, 0f), 0.2f) };
            me.Script.smooth = true;
            // 録画の走りは前へ傾くので、そのままでは肩が目より前へ出て、袖の中が見える。背を起こして目を肩の先へ出す
            Do(me, A(StagedActor.Kind.Lean, -1f, 0f, V(0f, -10f, 0f)));
            // 走る腕は画面の下の縁へ交互に出る。振らない間は低く構えておく（クリップの腕のままだと、袖が目の前へ跳ね上がる）
            foreach (var left in new[] { true, false })
            {
                var side = left ? -1f : 1f;
                Do(me, Hand(left, me.transform, V(0.21f * side, 1.24f, 0.54f), V(-0.2f * side, 0.3f, 1f), V(side, 0.3f, 0.2f), V(0.6f * side, -1f, -0.4f), 0.95f, 0.7f));
            }
            for (var i = 0; i < 9; i++)
            {
                var left = i % 2 == 0;
                var side = left ? -1f : 1f;
                Do(me, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = left, space = me.transform, a = V(0.17f * side, 1.38f, 0.60f), b = V(-0.35f * side, 0.7f, 0.7f), c = V(side, 0.1f, 0.4f), d = V(0.5f * side, -1f, -0.2f), curl = 0.95f, grip = 0.7f, at = i * 0.323f - 0.05f, rise = 0.17f, hold = 0.02f, fall = 0.18f, amount = 1f });
            }
            Do(me, Hand(false, me.transform, V(0.27f, 1.22f, 0.60f), V(-0.35f, 0.45f, 1f), V(0.3f, 0.6f, 1f), V(1f, -1f, 0f), 0.35f, 0.25f, 3.0f, 0.3f));
            Do(me, Hand(true, me.transform, V(-0.24f, 1.30f, 0.66f), V(0.25f, 0.6f, 1f), V(-0.2f, 0.6f, 1f), V(-1f, -1f, 0f), 0.25f, 0.2f, 3.05f, 0.3f));
            // 大通りを流れ続ける人。前を三人が横切り、二人は先へ走る
            Runner(c, "Male_Adult_01", 0.2f, 3.6f, new[] { V(-2.0f, 0f, 12.7f), V(10f, 0f, 12.5f) });
            Runner(c, "Female_Adult_12", 0.6f, 3.5f, new[] { V(-1.2f, 0f, 12.7f), V(10f, 0f, 12.8f) }, 16f);
            Runner(c, "Male_Adult_09", 0.9f, 3.8f, new[] { V(-3.9f, 0f, 11.9f), V(10f, 0f, 12.0f) }, 14f);
            Runner(c, "Business_Male_07", 0.4f, 3.3f, new[] { V(1.6f, 0f, 12.5f), V(12f, 0f, 12.8f) });
            Runner(c, "Female_Adult_04", 0.75f, 3.5f, new[] { V(3.2f, 0f, 13.5f), V(14f, 0f, 13.5f) }, 16f);
            // 雲は大通りの側から来て、口を覆い、頭の上を追い越す
            Swarm(c, "Lid", Black(), Core(170, 0.8f, 2.4f, V(9f, 8f, 13f), V(6f, 2.5f, 5f), V(-5.2f, -0.7f, -0.6f), 0.4f, Vector3.up, 34));
            Swarm(c, "Roof", Black(), Core(170, 0.8f, 2.3f, V(0f, 5.8f, 24.5f), V(2.8f, 1.9f, 8f), V(0f, -0.4f, -7.6f), 0.7f, Vector3.forward, 31));
            Swarm(c, "Walls", Black(), Strands(700, 0.25f, 1.0f, V(0f, 4.6f, 23.5f), V(2.5f, 1.8f, 8f), V(0f, -0.45f, -7.5f), 1.1f, Vector3.forward, 32));
            Swarm(c, "Motes", Mote(), Bank(240, 0.02f, 0.08f, V(0f, 1.7f, 20f), V(1.7f, 1.3f, 3f), V(0f, -0.05f, -6.2f), 0.2f, 33));
            var eye = from + ahead * 0.22f + V(0f, 1.55f, 0f);
            c.Look(eye, V(0.4f, 1.55f, 9.5f), 68f);
            c.shot.eyeTo = to + ahead * 0.22f + V(0f, 1.49f, 0f);
            c.shot.lookTo = V(0.1f, 1.25f, -8f);
            c.shot.fovTo = 62f;
            c.shot.rollFrom = -3f;
            c.shot.rollTo = 8f;
            c.shot.steps = 3.1f;
            c.shot.bob = 0.045f;
            c.shot.shake = 1.6f;
            c.shot.jolts = new[] { new Vector2(0.4f, 6f), new Vector2(1.6f, 7f), new Vector2(3.25f, 9f) };
            c.shot.sky = Dusk(1.4f, 0.03f);
            return c.Done();
        }

        // ---- 11 手首のジャックへ入り込む -----------------------------------------------------

        static PrologueShot EnteredCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Entered, V(0f, 0f, 0f), s.alley, s.alleyDusk);
            var me = Stander(c, "Me", 0f, 0f, 180f);
            var port = Port();
            var eye = V(0.05f, 1.58f, -0.10f);
            // 差込口が目を向く手の向きを探す。差込口の +z は肌の外を向く
            var best = float.MinValue;
            var back = Vector3.up;
            var fingers = V(-0.62f, 0.12f, 1f).normalized;
            var place = V(0.05f, 1.22f, 0.44f);
            for (var roll = 0; roll < 360; roll += 15)
            {
                var way = Quaternion.AngleAxis(roll, fingers) * Vector3.up;
                me.Script.acts = new[] { Hand(false, me.transform, place, fingers, way, V(1f, -0.7f, 0f), 0.4f, 0.3f) };
                me.Pose(0f);
                var see = Vector3.Dot(port.forward, (c.root.TransformPoint(eye) - port.position).normalized);
                if (see <= best) continue;
                best = see;
                back = way;
            }
            me.Script.acts = new[] { Hand(false, me.transform, place, fingers, back, V(1f, -0.7f, 0f), 0.4f, 0.3f) };
            me.Pose(0f);
            var at = c.root.InverseTransformPoint(port.position);
            Do(me, A(StagedActor.Kind.Tremble, -1f, 0f, V(0.5f, 0f, 0f)));
            Do(me, A(StagedActor.Kind.Tremble, 0.9f, 0.1f, V(0.7f, 0f, 0f), 1f, 1.4f, 0.4f));
            // 入り始めると握りしめ、やがて力が抜けて落ちる
            Do(me, Hand(false, me.transform, place, fingers, back, V(1f, -0.7f, 0f), 1.1f, 0.9f, 1.2f, 0.2f));
            Do(me, Hand(false, me.transform, place + V(0.04f, -0.16f, -0.02f), fingers + V(0f, -0.5f, 0f), back, V(1f, -0.7f, 0f), 0.25f, 0.2f, 2.35f, 0.6f));
            Lamp(c.root, "Glint", at + V(0.15f, 0.40f, 0.25f), Hex(0xc4ccff), 0.55f, 1.6f);
            Swarm(c, "Stream", Mote(), new SwarmMesh.Spec
            {
                shape = SwarmMesh.Shape.Stream, count = 620, seed = 41, size = new Vector2(0.006f, 0.03f), from = at + V(0.34f, 0.20f, -0.42f), bend = at + V(0.06f, 0.16f, -0.10f),
                to = Vector3.zero, into = port, wide = 0.10f, travel = 0.7f, flow = new Vector2(0.75f, 2.7f),
            });
            Swarm(c, "Motes", Mote(), Bank(180, 0.004f, 0.018f, at + V(0f, 0.05f, 0f), V(0.3f, 0.2f, 0.25f), V(0f, -0.02f, 0f), 0.02f, 42));
            c.Look(eye, at + V(0.01f, 0.01f, -0.02f), 28f, V(0f, 0f, 0f));
            c.shot.fovTo = 22f;
            c.shot.shake = 0.5f;
            c.shot.jolts = new[] { new Vector2(0.9f, 2.5f) };
            c.shot.sky = Dusk(1.3f, 0.05f);
            return c.Done();
        }

        static Transform Port()
        {
            foreach (var t in Of("Me").rig.body.GetComponentsInChildren<Transform>(true))
                if (t.name == BuildProps.PortName) return t;
            throw new System.InvalidOperationException("手首の差込口が無い");
        }

        // ---- 12 倒れて、路地の口を見る ------------------------------------------------------

        /// <summary>進む向きの yaw。度</summary>
        static float Heading(Vector3 way)
        {
            return Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
        }

        static PrologueShot FallenCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Fallen, V(0f, 0f, 3f), s.alley, s.alleyDusk);
            var me = Stander(c, "Me", 0.18f, -1.85f, 0f);
            Do(me, A(StagedActor.Kind.Fall, -1f, 0f, V(90f, 0f, 0f)));
            // 姉妹がこちらを見た時に手を上げるが、届かずに落ちる
            Vector3 rest = V(0.22f, 0.05f, 0.42f), ahead = V(-0.25f, 0f, 1f), up = V(0f, 1f, 0f), elbow = V(1f, 0.1f, -0.3f);
            Do(me, Hand(false, null, rest, ahead, up, elbow, 0.5f, 0.4f));
            Do(me, Hand(false, null, rest + V(-0.02f, 0.08f, 0.05f), ahead + V(0f, 0.25f, 0f), up, elbow, 0.1f, 0.05f, 2.25f, 0.5f));
            Do(me, Hand(false, null, rest + V(0.01f, 0f, 0.01f), ahead, up, elbow, 0.6f, 0.4f, 4.3f, 0.5f));
            me.Script.grounded = true;
            // 名を呼んで捜す姉妹。路地の口から中へ入って来て止まり、奥へ呼び、通りへ向き直ってもう一度呼ぶ。
            // 暗がりの主人公には気づかずに走り去る。口に当てた両手が顔を隠す
            var way = new[] { V(3.4f, 0f, 9.2f), V(0.75f, 0f, 8.05f), V(-0.15f, 0f, 6.1f), V(-1.3f, 0f, 8.7f), V(-7f, 0f, 9.2f) };
            // 道の折れ目でちょうど止まる。止まりきるまでに 0.6 秒かける
            const float pace = 3.3f, slow = 0.6f;
            var cruise = ((way[1] - way[0]).magnitude + (way[2] - way[1]).magnitude - pace * slow * 0.5f) / pace;
            var her = Role(c, "Sister", way, Heading(way[2] - way[1]), new[] { P(0f, pace), P(cruise, pace), P(cruise + slow, 0f), P(4.3f, 0f), P(4.75f, pace) });
            // 折れ目の前後で道筋の向きが裏返るので、止まる手前から向きは自分で持つ
            her.Script.yawFrom = cruise + slow - 0.35f;
            her.Script.steps = new[] { S(Clip(her.Model, "jog"), 0.1f), S(Idle, 0f, 1.45f, 0.35f), S(Clip(her.Model, "run"), 0.4f, 4.3f, 0.25f) };
            // 通りの先へ片足ずつ踏み替えて向き直り、走り出す時に行く方へ、口の角で大通りへ曲がる
            const float street = 290f;
            float aside = Mathf.DeltaAngle(her.Script.yaw, street), away = Heading(way[3] - way[2]);
            var spun = A(StagedActor.Kind.Turn, 2.8f, 0.62f, V(0f, aside, 0f));
            spun.b = V(1f, 0f, 0f);
            Do(her, spun);
            Do(her, A(StagedActor.Kind.Turn, 4.25f, 0.4f, V(0f, Mathf.DeltaAngle(street, away), 0f)));
            Do(her, A(StagedActor.Kind.Turn, 5.15f, 0.4f, V(0f, Mathf.DeltaAngle(away, Heading(way[4] - way[3])), 0f)));
            Do(her, A(StagedActor.Kind.Lean, -1f, 0f, V(0f, 8f, 0f), 1f, 2.6f, 0.3f));
            Do(her, A(StagedActor.Kind.Watch, 0.2f, 0.4f, V(-9f, 1.5f, 18f), 1f, 0.8f, 0.4f));
            // 呼ぶ時は体ごと前へ折れる
            Do(her, A(StagedActor.Kind.Lean, 1.85f, 0.45f, V(0f, 16f, 0f), 1f, 0.3f, 0.45f));
            Do(her, A(StagedActor.Kind.Lean, 3.15f, 0.4f, V(0f, 14f, 0f), 1f, 0.65f, 0.4f));
            // 首が先に通りを向き、体が追う
            Do(her, A(StagedActor.Kind.Watch, 2.65f, 0.4f, V(-9f, 1.8f, 11f), 1f, 1.1f, 0.4f));
            // 両手は呼ぶたびに口へ当てて、向き直る間は下ろす。二度目の狙いは向き直った体から測る
            for (var call = 0; call < 2; call++)
            {
                var faced = Quaternion.Euler(0f, call == 0 ? 0f : aside, 0f);
                float raise = call == 0 ? 1.5f : 3.12f, hold = call == 0 ? 0.7f : 0.62f, near = call == 0 ? 0.2f : 0.15f;
                foreach (var left in new[] { true, false })
                {
                    var side = left ? -1f : 1f;
                    Do(her, new StagedActor.Act { kind = StagedActor.Kind.Reach, left = left, space = her.transform, a = faced * V(0.10f * side, 1.47f, near), b = faced * V(-0.4f * side, 1f, 0.15f), c = faced * V(side, 0.2f, 0.35f), d = faced * V(side, -0.8f, 0.2f), curl = 0.2f, grip = 0.1f, at = raise + (left ? 0.05f : 0f), rise = 0.42f, hold = hold, fall = 0.42f, amount = 1f });
                }
            }
            Do(her, Cry(1.9f, 0.15f, 16f, 0.6f, 0.2f));
            Do(her, Cry(3.5f, 0.15f, 16f, 0.55f, 0.2f));
            // 上着だけが暗い路地で浮く低い灯り
            Lamp(c.root, "Seen", V(-1.0f, 1.5f, 4.7f), Hex(0xe2e0e4), 2.0f, 3.8f);
            Lamp(c.root, "Behind", V(1.4f, 3.0f, 8.8f), Hex(0xd8d6da), 1.6f, 4.5f);
            Runner(c, "Male_Adult_01", 0.2f, 3.3f, new[] { V(4.5f, 0f, 12.4f), V(-6f, 0f, 12.6f), V(-12f, 0f, 12.6f) });
            Runner(c, "Business_Female_02", 0.6f, 3.1f, new[] { V(9f, 0f, 11f), V(-6f, 0f, 11.4f), V(-12f, 0f, 11.4f) }, 16f);
            Runner(c, "Male_Adult_09", 0.8f, 3.5f, new[] { V(14f, 0f, 13.4f), V(-6f, 0f, 13.2f), V(-12f, 0f, 13.2f) });
            Swarm(c, "Motes", Mote(), Bank(110, 0.006f, 0.03f, V(0f, 0.6f, 2.2f), V(1.2f, 0.7f, 1.8f), V(0.02f, 0.05f, -0.05f), 0.08f, 51));
            c.Look(V(0.05f, 0.19f, -0.12f), V(0.30f, 0.84f, 6.8f), 36f, V(0f, -0.05f, 0f));
            c.shot.fovTo = 28f;
            c.shot.rollFrom = -17f;
            c.shot.rollTo = -24f;
            c.shot.even = false;
            c.shot.shake = 0.15f;
            // 夕日の橙を抜く。残すと、灰色の石畳が屋内の床の色になる
            c.shot.sky = Dusk(1.25f, 0.012f, 0.34f, 0x6a6872);
            c.shot.sky.sun = Hex(0xaeb0c0);
            return c.Done();
        }

        // ---- 13 消えていく ----------------------------------------------------------------

        /// <summary>最初のカットで手が一番近づいた瞬間を止めた画。半秒は色も人もそのままで、そこから消えていく</summary>
        static PrologueShot FadingCut(Transform root, Stage s)
        {
            var from = calledCut;
            var c = Begin(root, PrologueCut.Fading, Vector3.zero);
            c.Show(from.show.ToArray());
            c.Show(s.powerOff, s.adBlank);
            c.cast.AddRange(from.cast);
            c.slides.AddRange(from.slides);
            // 最初のカットの最後の握る手（length + 0.5 秒）が、このカットの 2.2 秒に来る
            c.shot.held = Nearest;
            c.shot.carried = Nearest;
            var dust = c.root.gameObject.AddComponent<PersonDissolve>();
            dust.Set(Of(Mother).skins, Nearest + 0.9f, 1.4f, 1);
            c.dust.Add(dust);
            // 看板の字と通りの人と車が先に、一度に抜ける
            var off = new List<GameObject> { s.powerOn, s.signs, s.adOn };
            foreach (var a in c.cast)
                if (a.name != Mother && a.name != "Me") off.Add(Of(a.name).root);
            // うなじの光は体と一緒に散らないので、人と車と同じ時に消す
            foreach (var n in Of(Mother).rig.napes) off.Add(n.gameObject);
            foreach (var v in c.slides) off.Add(v.what.gameObject);
            c.shot.swapAt = 0.55f;
            c.shot.swapOff = off.ToArray();
            c.shot.swapOn = new[] { s.powerOff, s.adBlank };
            var k = Nearest / PrologueBeats.Length(PrologueCut.Called);
            c.shot.eyeFrom = c.shot.eyeTo = Vector3.Lerp(from.shot.eyeFrom, from.shot.eyeTo, k);
            c.shot.lookFrom = c.shot.lookTo = Vector3.Lerp(from.shot.lookFrom, from.shot.lookTo, k);
            c.shot.fovFrom = c.shot.fovTo = Mathf.Lerp(from.shot.fovFrom, from.shot.fovTo, k);
            c.shot.lostFrom = 0f;
            c.shot.lostTo = 1f;
            c.shot.sky = Day();
            var white = Day();
            white.sky = white.haze = Hex(0xcfcfd2);
            white.density = 0.055f;
            white.sun = Color.white;
            white.power = 1.2f;
            white.lift = Hex(0xb4b4ba);
            white.ground = Hex(0x7c7a7a);
            c.shot.turns = true;
            c.shot.skyAfter = white;
            return c.Done();
        }

        // ---- 14 同じ路地の夜 ---------------------------------------------------------------

        static PrologueShot NightCut(Transform root, Stage s)
        {
            var c = Begin(root, PrologueCut.Night, V(0f, 0f, 2f), s.alley, s.alleyNight);
            var me = Me(c, 0f, 0f);
            // 路地の口を見てから、自分の両手へ目を落とす
            Do(me, Hand(false, me.transform, V(0.15f, 1.18f, 0.44f), V(-0.45f, 0.1f, 1f), V(0.1f, -1f, 0.2f), V(1f, -1f, 0f), 0.35f, 0.3f, 1.2f, 0.6f));
            Do(me, Hand(true, me.transform, V(-0.17f, 1.15f, 0.42f), V(0.4f, 0.05f, 1f), V(-0.1f, -1f, 0.2f), V(-1f, -1f, 0f), 0.35f, 0.3f, 1.25f, 0.6f));
            var rain = Bright("Rain", new Color(0.42f, 0.47f, 0.60f));
            Swarm(c, "Rain", rain, new SwarmMesh.Spec { shape = SwarmMesh.Shape.Rain, count = 260, seed = 61, size = new Vector2(0.006f, 0.26f), centre = V(0f, 2.4f, 3.6f), extent = V(2.3f, 2.5f, 3.2f), drift = V(0.25f, -8.5f, 0f) });
            Swarm(c, "RainFar", rain, new SwarmMesh.Spec { shape = SwarmMesh.Shape.Rain, count = 220, seed = 62, size = new Vector2(0.014f, 0.42f), centre = V(0f, 3.4f, 11f), extent = V(3.4f, 3.5f, 5f), drift = V(0.25f, -8.5f, 0f) });
            c.Look(V(0f, 1.55f, 0.06f), V(0f, 1.45f, 6f), 58f);
            c.shot.lookTo = V(0.02f, 1.20f, 0.72f);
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
