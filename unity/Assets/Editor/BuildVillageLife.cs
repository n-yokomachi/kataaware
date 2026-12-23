using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 9（村の朝）の作り込み（作り込みの設計書 7.2 節）。村の組み立ての終わり、場面 10 の物の前に呼ぶ。
    ///
    /// - <c>Village/Sights</c>: 任意の調べる対象（村の名の札・窓の開いた家・白いパラソル）と、それを読む <see cref="VillageSights"/>。
    ///   近づくと一度だけ鳴る遠くの教会の鐘と別の庭の犬もここに置く。村の名の札の板と柱、窓の開いた家の開いた窓の板もここ
    /// - <c>Village/Hours/Morning/Life</c>: 朝だけ点く物。路地の二軒の煙突の煙と、開いた窓から漏れる台所の音
    /// - <c>Village/Rosemary</c>: 煉瓦の小路の縁と、場面 6 の座った目から見える所のローズマリーの植え込み（調べる対象にはしない）
    ///
    /// 文面（対象の名前と独白）は村の文面（<see cref="VillageScriptPath"/>）に書く。原稿 <c>docs/scenario/09-village.md</c> から写す。
    /// 原稿の <c>&lt;br/&gt;</c> は改行に、看板の字は頭に看板の印（<see cref="ListFormat.SignMark"/>）を付けたページにする（場面 1・2 の取り込みの道具と同じ）。
    /// 独白の無い任意の対象は置かない
    /// </summary>
    public static partial class BuildVillage
    {
        public const string SightsName = "Sights";
        public const string LifeName = "Life";
        public const string RosemaryName = "Rosemary";

        /// <summary>調べる対象の id</summary>
        public const string SignId = "village.sign";
        public const string HousesId = "village.houses";
        public const string ParasolId = VillageSights.GardenId;
        public const string TableId = "village.table";

        /// <summary>
        /// 村の文面。id・対象の名前・ページ。原稿 <c>docs/scenario/09-village.md</c> の写し（作り込みの設計書 7.3 節）
        /// </summary>
        static readonly (string id, string label, string[] lines)[] VillageLines =
        {
            (SignId, "看板を読む", new[]
            {
                ListFormat.SignMark + "｜Lammerkirk<ラマーカーク>",
                "麦畑を突っ切った先にはいくつかの家々が好き勝手な間隔で並んでいて、\nどれも清潔感のある白い屋根をしている。",
                "街道の脇に車を停めて、私はあの記憶の庭を探した。",
            }),
            (HousesId, "家並み", new[]
            {
                "まだ朝早い時間だが、どの家からも健康的な朝食の匂いが漂い、\nこの町だけが独自のゆっくりとした時間の中で動いているような不思議な感覚がする。",
                "倫敦<ロンドン>のナノマシンの黒雲とは違い、真っ白な千切れ雲と、\nまだ薄青い高い空が見守る様に静かにこの町を包み込んでいる。",
            }),
            (ParasolId, "パラソル", new[]
            {
                "すると、唐突に見覚えのある庭が現れた。\n一年草と季節の花が植えられたイギリス風の庭の奥に、朝日を照り返す白いパラソルがちらりと見える。",
            }),
            (GateId, "開ける", new[]
            {
                "忍び込むように静かに格子戸を開けた私は、\nレンガの小路を一歩一歩、その感触を確かめるように踏みしめた。",
            }),
            (TableId, "テーブル", new[]
            {
                "ドーム状になった木々の間を抜けると視界は急に開けて、\nこじんまりとしたテーブルと二脚の椅子が並んでいる。",
                "どれもこれも、あの記憶の延長線上にあることが明白だった。\n記憶で見た場所を、現実で見るのは初めてのことだった。",
                "どちらも実際に存在するはずなのに、\nまるで思い出の中のあの庭は現実感がなかったような気がして、不思議に思う。",
                "夢の中で見た架空の秘められた庭に立っているような――",
            }),
        };

        /// <summary>村の文面を書く。無ければ作る。全部の項目を <see cref="VillageLines"/> で書き直す</summary>
        public static RoomScript WriteVillageScript()
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(VillageScriptPath);
            if (script == null)
            {
                script = ScriptableObject.CreateInstance<RoomScript>();
                AssetDatabase.CreateAsset(script, VillageScriptPath);
            }
            var so = new SerializedObject(script);
            var entries = so.FindProperty("entries");
            entries.arraySize = VillageLines.Length;
            for (var i = 0; i < VillageLines.Length; i++)
            {
                var row = VillageLines[i];
                var e = entries.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").stringValue = row.id;
                e.FindPropertyRelative("label").stringValue = row.label;
                var lines = e.FindPropertyRelative("lines");
                lines.arraySize = row.lines.Length;
                for (var k = 0; k < row.lines.Length; k++) lines.GetArrayElementAtIndex(k).stringValue = row.lines[k];
                e.FindPropertyRelative("hints").arraySize = 0;
                e.FindPropertyRelative("choice").FindPropertyRelative("question").stringValue = "";
                e.FindPropertyRelative("choice").FindPropertyRelative("afterYes").arraySize = 0;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(script);
            return script;
        }

        /// <summary>文面にページがあるか。無い任意の対象は置かない</summary>
        static bool HasLines(string id)
        {
            foreach (var row in VillageLines)
                if (row.id == id) return row.lines.Length > 0;
            return false;
        }

        // ---- 並び ---------------------------------------------------------------------

        /// <summary>村の名の札。車の着く所の南の路肩、降りて東を向いた目の右前。板は西（来た方）を向く</summary>
        public static readonly Vector3 SignAt = new Vector3(-71.6f, 0f, -3.35f);
        /// <summary>板の芯の高さ。野石の塀の頭（1.35 m）より板を上に出す</summary>
        const float SignHigh = 1.86f;
        /// <summary>板の向き。車を降りた目の方へ振る</summary>
        const float SignYaw = 112f;

        /// <summary>
        /// 窓の開いた家。家 A の東の翼（玄関の脇の窓。WingA の FrontWindows と同じ寸法）。窓の西の縁を丁番に、板を外へ開く。
        /// 家 B の窓に置いていた時は、看板から次に読む物まで 56 m（歩いて 40 秒）空いた。ここなら 40 m で、次のパラソルまでも空き過ぎない
        /// </summary>
        static readonly Vector3 OpenWindowAt = new Vector3(-31.9f, 1.42f, 8.4f);
        const float OpenWindowWide = 1.0f, OpenWindowLow = 0.9f, OpenWindowTop = 1.95f;
        /// <summary>狙える遠さ。窓は路地の真ん中から 8 m 奥にある</summary>
        const float OpenWindowReach = 11.0f;

        /// <summary>パラソルを調べる対象の点（傘の芯の少し下）と、狙える遠さ（路地の真ん中から届く）</summary>
        static Vector3 ParasolPoint { get { return TableAt + new Vector3(0f, 2.6f, 0f); } }
        const float ParasolReach = 22f;

        /// <summary>
        /// パラソルの奥に立てる刈り込んだイチイ（芝の東の花の縁）と、路地からパラソルがはっきり見える所（家 B の東の端の前）。
        /// 路地のその所から見ると、白い傘の上半分が格子戸の脇の塀の上に覗き、その後ろにイチイの濃い緑が来る。
        /// 後ろが明るい朝の空だと白い傘が空に紛れて見えなかった。場面 6 の座った目（北西を向く）とタイトルの背景（南を向く）の画角の外に置く
        /// </summary>
        public static readonly Vector3 ParasolYewAt = new Vector3(3.8f, 0f, 25.0f);
        public static readonly Vector3 ParasolViewAt = new Vector3(-13.0f, 0f, 0.6f);

        /// <summary>テーブルを調べる対象の点（天板の上）と遠さ。場面 6 で主が座っていた椅子の脇から狙える</summary>
        public static Vector3 TablePoint { get { return TableAt + new Vector3(0f, 0.74f, 0f); } }
        public const float TableReach = 2.4f;

        /// <summary>鐘が鳴る所（片割れの家の前庭の手前の路地）と、犬が吠える所（フットパスの口を過ぎた所。家並みの文を読む所と重ねない）</summary>
        static readonly Vector3 BellCue = new Vector3(-9.5f, 0f, 0.5f);
        static readonly Vector3 DogCue = new Vector3(-22.5f, 0f, 0.5f);
        /// <summary>犬のいる庭（家 D の裏）</summary>
        static readonly Vector3 DogAt = new Vector3(-11.5f, 0.5f, -15.5f);

        /// <summary>煙を上げる煙突。家 C の西・家 A・家 B の東・家 D の東</summary>
        static readonly (string house, int i)[] SmokingChimneys = { ("C", 0), ("A", 0), ("B", 1), ("D", 1) };

        const string BellClip = "Assets/Audio/VillageBell.wav";
        const string DogClip = "Assets/Audio/VillageDog.wav";
        const string KitchenClip = "Assets/Audio/VillageKitchen.wav";

        // ---- 組み立て -------------------------------------------------------------------

        /// <summary>任意の調べる対象・朝の暮らしの物・ローズマリーを置く。前に置いた物は消して置き直す</summary>
        static void Life(Transform root, StringBuilder note)
        {
            var script = WriteVillageScript();
            foreach (var name in new[] { SightsName, RosemaryName })
            {
                var old = root.Find(name);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }
            var morning = root.Find("Hours/Morning");
            if (morning == null) note.AppendLine("朝の灯りの入れ物が無い: Village/Hours/Morning");
            else
            {
                var old = morning.Find(LifeName);
                if (old != null) Object.DestroyImmediate(old.gameObject);
            }

            var sights = Child(root, SightsName);
            SignBoard(sights);
            OpenWindow(sights);
            ParasolYew(sights);
            var items = new List<Interactable>();
            if (HasLines(SignId)) items.Add(Item(sights, "SignItem", SignId, SignAt + Vector3.up * SignHigh, 4.2f, script));
            if (HasLines(HousesId)) items.Add(Item(sights, "HousesItem", HousesId, OpenWindowAt, OpenWindowReach, script));
            if (HasLines(ParasolId)) items.Add(Item(sights, "ParasolItem", ParasolId, ParasolPoint, ParasolReach, script));

            var bell = Sound(sights, "Bell", ChurchAt + Vector3.up * 14f, BellClip, note);
            bell.spatialBlend = 0.5f;
            bell.minDistance = 30f;
            bell.maxDistance = 200f;
            bell.volume = 0.35f;
            var dog = Sound(sights, "Dog", DogAt, DogClip, note);
            dog.minDistance = 5f;
            dog.maxDistance = 45f;
            dog.volume = 0.45f;

            var view = sights.gameObject.AddComponent<VillageSights>();
            var so = new SerializedObject(view);
            so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            so.FindProperty("hud").objectReferenceValue = Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            var list = so.FindProperty("items");
            list.arraySize = items.Count;
            for (var i = 0; i < items.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            var cues = so.FindProperty("cues");
            cues.arraySize = 2;
            Cue(cues.GetArrayElementAtIndex(0), bell, BellCue, 3.5f);
            Cue(cues.GetArrayElementAtIndex(1), dog, DogCue, 3.5f);
            so.ApplyModifiedPropertiesWithoutUndo();

            if (morning != null) Morning(Child(morning, LifeName), note);
            Rosemary(Child(root, RosemaryName));
            note.AppendFormat("任意の対象 {0} 個", items.Count).AppendLine();
        }

        static void Cue(SerializedProperty at, AudioSource source, Vector3 where, float radius)
        {
            at.FindPropertyRelative("source").objectReferenceValue = source;
            at.FindPropertyRelative("at").vector3Value = where;
            at.FindPropertyRelative("radius").floatValue = radius;
        }

        static Interactable Item(Transform parent, string name, string id, Vector3 at, float radius, RoomScript script)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var item = go.AddComponent<Interactable>();
            var so = new SerializedObject(item);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("script").objectReferenceValue = script;
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("required").boolValue = false;
            so.FindProperty("once").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            return item;
        }

        /// <summary>鳴らすまで黙っている 3D の音源</summary>
        static AudioSource Sound(Transform parent, string name, Vector3 at, string clipPath, StringBuilder note)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false;
            s.loop = false;
            s.spatialBlend = 1f;
            s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.clip = Clip(clipPath, note);
            return s;
        }

        /// <summary>
        /// 村の名の札。白く塗った板に黒い字の村の名を、二本の柱で立てる。英国の村の入口の名の札の形。
        /// 字は TextMeshPro で板の上に置く。
        /// **板は幅 2.4 m にし、塀の上に出す。** 幅 1.15 m では、降りた所から見た字が一文字 2 画素で読めなかった
        /// </summary>
        static void SignBoard(Transform parent)
        {
            var paint = new Bank { Texel = 0.5f };
            var iron = new Bank { Texel = 0.5f };
            const float wide = 2.4f, tall = 0.62f;
            var turn = Quaternion.Euler(0f, SignYaw - 90f, 0f);
            var c = SignAt + Vector3.up * SignHigh;
            // 板は z に沿って長く、西を向く
            paint.Box(c, new Vector3(0.05f, tall, wide), turn);
            // 黒い縁。板の裏に一回り大きな薄い板を重ねる
            iron.Box(c + turn * new Vector3(0.03f, 0f, 0f), new Vector3(0.02f, tall + 0.12f, wide + 0.12f), turn);
            foreach (var s in new[] { -1f, 1f })
            {
                var post = SignAt + turn * new Vector3(0.09f, 0f, s * (wide * 0.5f - 0.2f));
                paint.Box(post + Vector3.up * ((SignHigh + 0.45f) * 0.5f), new Vector3(0.11f, SignHigh + 0.45f, 0.11f), turn);
                iron.Box(post + Vector3.up * (SignHigh + 0.48f), new Vector3(0.15f, 0.07f, 0.15f), turn);
            }
            Emit(parent, "SignRim", iron, IronMat(), false);
            Emit(parent, "SignBoard", paint, PaintMat(), false);
            var text = new GameObject("SignText").AddComponent<TextMeshPro>();
            text.transform.SetParent(parent, false);
            text.transform.SetPositionAndRotation(c + turn * new Vector3(-0.035f, 0f, 0f), Quaternion.Euler(0f, SignYaw, 0f));
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BuildDive.FontPath);
            if (font != null) text.font = font;
            text.text = "LAMMERKIRK";
            text.fontSize = 3.6f;
            text.fontStyle = FontStyles.Bold;
            text.enableAutoSizing = true;
            text.fontSizeMin = 1f;
            text.fontSizeMax = 6f;
            text.color = new Color(0.06f, 0.06f, 0.06f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.rectTransform.sizeDelta = new Vector2(wide - 0.08f, tall - 0.06f);
            text.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>パラソルの奥のイチイ（芝の東の花の縁の中）。幹と、上へ細る三段の刈り込んだ塊（背 4.8 m、幅 3.8 m）</summary>
        static void ParasolYew(Transform parent)
        {
            var bark = new Bank { Texel = 0.5f };
            var yew = new Bank { Texel = 1f };
            Prism(bark, ParasolYewAt, 0.14f, 1.0f, 6);
            // 路地の目から見て、傘（半径 1.3 m、16 m 先）より広く後ろを覆う幅（半径 1.9 m、24 m 先）
            Prism(yew, ParasolYewAt + Vector3.up * 0.6f, 1.62f, 1.7f, 12, 1.6f);
            Prism(yew, ParasolYewAt + Vector3.up * 2.3f, 1.6f, 1.4f, 12, 1.1f);
            Prism(yew, ParasolYewAt + Vector3.up * 3.7f, 1.1f, 0.7f, 12, 0.35f);
            Emit(parent, "ParasolYewBark", bark, Paint("VillageBark", new Color(0.38f, 0.33f, 0.26f), 0.04f), false);
            var made = Emit(parent, "ParasolYew", yew, Pictured("VillageYew", "VillageHedge.png", new Color(0.56f, 0.66f, 0.60f), 0.06f), false);
            // 葉の外皮。角柱の面と角が、刈り込んだ葉の塊に見えるように
            var leaf = WildBank();
            Shell(leaf, ParasolYewAt + Vector3.up * 1.75f, new Vector3(2.25f, 1.85f, 2.25f), Wild.YewSpray, 64, 1.25f, 643, 0.35f);
            Shell(leaf, ParasolYewAt + Vector3.up * 3.3f, new Vector3(1.85f, 1.85f, 1.85f), Wild.YewSpray, 52, 1.10f, 647, 0.85f);
            NoShadow(Emit(parent, "ParasolYewLeaf", leaf, MeadowMat(false), false));
            if (made != null)
            {
                // 芝から歩いて入り込めないように、根元に当たりを置く
                var box = made.gameObject.AddComponent<CapsuleCollider>();
                box.center = ParasolYewAt + Vector3.up * 1.5f - made.position;
                box.radius = 1.8f;
                box.height = 3.6f;
            }
        }

        /// <summary>家 B の開いた窓。窓の西の縁を丁番に、白い枠とガラスの板を外へ 70 度開く</summary>
        static void OpenWindow(Transform parent)
        {
            var frame = new Bank { Texel = 0.5f };
            var pane = new Bank { Texel = 0.5f };
            var hinge = new Vector3(OpenWindowAt.x - OpenWindowWide * 0.5f + 0.04f, 0f, OpenWindowAt.z - 0.06f);
            var turn = Quaternion.Euler(0f, 70f, 0f);
            const float leaf = 0.5f;
            var h = OpenWindowTop - OpenWindowLow;
            System.Func<float, float, Vector3> at = (u, y) => hinge + turn * new Vector3(u, 0f, 0f) + Vector3.up * y;
            var mid = OpenWindowLow + h * 0.5f;
            // 枠。縦の二本と横の二本
            foreach (var u in new[] { 0.02f, leaf - 0.02f })
                frame.Box(at(u, mid), new Vector3(0.04f, h, 0.04f), turn);
            foreach (var y in new[] { OpenWindowLow + 0.02f, OpenWindowTop - 0.02f, mid })
                frame.Box(at(leaf * 0.5f, y), new Vector3(leaf, 0.04f, 0.04f), turn);
            pane.Box(at(leaf * 0.5f, mid), new Vector3(leaf - 0.06f, h - 0.06f, 0.008f), turn);
            Emit(parent, "OpenWindowFrame", frame, PaintMat(), false);
            NoShadow(Emit(parent, "OpenWindowPane", pane, GlassMat(), false));
        }

        /// <summary>朝だけ点く物。煙突の細い煙と、開いた窓から漏れる台所の音</summary>
        static void Morning(Transform parent, StringBuilder note)
        {
            var kitchen = new GameObject("Kitchen").AddComponent<AudioSource>();
            kitchen.transform.SetParent(parent, false);
            kitchen.transform.position = OpenWindowAt + new Vector3(0f, 0f, 0.3f);
            kitchen.clip = Clip(KitchenClip, note);
            kitchen.playOnAwake = true;
            kitchen.loop = true;
            kitchen.spatialBlend = 1f;
            kitchen.rolloffMode = AudioRolloffMode.Logarithmic;
            kitchen.minDistance = 2.0f;
            kitchen.maxDistance = 16f;
            kitchen.volume = 0.6f;

            var smoke = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Room/Smoke.mat");
            if (smoke == null) note.AppendLine("煙のマテリアルが無い（Assets/Materials/Room/Smoke.mat）");
            var n = 0;
            foreach (var (house, i) in SmokingChimneys)
            {
                var top = ChimneyTop(house, i);
                if (top == Vector3.zero) { note.AppendLine("煙突が無い: 家 " + house + " の " + i); continue; }
                Smoke(parent, "Smoke" + house, top, smoke, n++);
            }
        }

        /// <summary>
        /// 煙突の細い煙。少ない粒をゆっくり上げて、上で西へ流して薄く消す（朝の風は東から）。自室の煙と同じ粒のマテリアル
        /// </summary>
        static void Smoke(Transform parent, string name, Vector3 at, Material mat, int seed)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 8f;
            main.loop = true;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 7f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.35f, 0.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.1f, 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.70f, 0.71f, 0.75f, 0.7f), new Color(0.60f, 0.61f, 0.65f, 0.85f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24;
            main.flipRotation = 0.5f;
            var emission = ps.emission;
            emission.rateOverTime = 3f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 6f;
            shape.radius = 0.08f;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.35f, -0.2f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 2.4f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(4021 + seed * 17);
        }

        /// <summary>
        /// ローズマリーの植え込み。格子戸を入った煉瓦の小路の両縁と、トンネルを抜けた小路の終わり（テラスの北西の角。場面 6 の座った目から見える）
        /// </summary>
        static void Rosemary(Transform parent)
        {
            var f = FloraBank();
            var i = 0;
            foreach (var at in RosemaryAt)
            {
                Clump(f, Kind.Rosemary, at, 0.9f + Hash(611, i) * 0.25f, Hash(613, i) * 180f, Vector3.zero);
                Clump(f, Kind.Rosemary, at + new Vector3(0.12f, 0f, -0.1f), 0.75f, 60f + Hash(617, i) * 180f, Vector3.zero);
                i++;
            }
            NoShadow(Emit(parent, "FloraRosemary", f, FloraMat(), false));
        }

        /// <summary>ローズマリーの株の足元</summary>
        static IEnumerable<Vector3> RosemaryAt
        {
            get
            {
                const float edge = PathWide * 0.5f + 0.22f;
                foreach (var z in new[] { 12.9f, 13.6f, 14.3f })
                    yield return new Vector3(WestX(z) - edge, 0f, z);
                foreach (var z in new[] { 13.2f, 13.9f })
                    yield return new Vector3(WestX(z) + edge, 0f, z);
                // トンネルを抜けた小路の終わり。東の縁はラベンダーの手前、西の縁は女性が水を撒く花の縁の手前
                yield return new Vector3(TunnelX(19.0f) + edge, 0f, 19.0f);
                yield return new Vector3(TunnelX(19.6f) + edge + 0.1f, 0f, 19.6f);
                yield return new Vector3(TunnelX(20.2f) - edge, 0f, 20.2f);
            }
        }
    }
}
