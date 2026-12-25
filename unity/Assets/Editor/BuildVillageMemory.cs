using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 6（庭の記憶）の物を村に置く（シナリオ設計書 10 節）。村の組み立て（<c>HalfAware/Build the village</c>）の終わりに呼ぶ。
    ///
    /// - <c>Village/GardenMemory</c>（伏せて置く）: 主（片割れ）の座った体、水を撒く女性（過去の主人公）、ホースと筒と水の弧
    /// - <c>Village/GardenMemoryDirector</c>: 場面 6 の進行（<see cref="GardenMemoryDirector"/>）。場面 9 では何もしない
    /// - <c>Village/HoloPanel</c>: 人の脇の板（場面 4 と同じ物、<see cref="BuildDive.Panel"/>）
    /// - Hud に、角の白い膜と右上の見出し（場面 4 と同じ物）
    ///
    /// 並び（世界の値。+x が東、+z が北）:
    /// - 主はテラスの白いパラソルの卓の、北の椅子（卓から 80 度、<see cref="HostChair"/>）に座る。この椅子は場面 6 の間だけ卓に背を向け、
    ///   西北西の夕日の方へ回る（<see cref="TurnedChairYaw"/>。卓の組み立て <c>Parasol</c> が形を分け、演出が回す）。朝の村では卓へ向いたまま
    /// - 女性は、トンネルの南の口からテラスへ下りる煉瓦の小路の西の縁（<see cref="WomanAt"/>）で、小路と低い生け垣の間の花の縁に水を撒いている。
    ///   主の椅子から 3.7 m、方位 317 度（主の体の向きのほぼ真正面）。日（方位 290 度、仰角 11 度）はその左上にあり、女性の後ろに低い夕日と明るい空が来る。
    ///   夕日を背にするので、顔の側は影。生け垣は女性の後ろで、あいだに入らない
    /// - 歩く道: 小路を南へテラスの北の縁の手前（<see cref="WalkBend"/>）まで下り、テラスへ上がって主の方（<see cref="WalkEnd"/>）へ。
    ///   女性はずっと夕日を背にしている。あいだに卓と椅子は入らない（どれも主の後ろ）
    /// </summary>
    public static partial class BuildVillage
    {
        // ---- 並び -----------------------------------------------------------------------

        /// <summary>主の座る椅子の、卓から見た向き（度）。夕日の方へ向けた北の一脚（<see cref="TurnedChairDeg"/>）</summary>
        const float HostChairDeg = TurnedChairDeg;

        /// <summary>主の体の向き。度（+z が 0 で東回り）。椅子の向きのまま、夕日の方</summary>
        public const float HostYaw = TurnedChairYaw;

        /// <summary>
        /// 女性が水を撒く立ち位置。トンネルの南の口からテラスの北西の角へ下りる煉瓦の小路の西の縁（z 20.4 で芯は x -3.73、幅 1.1 m）。
        /// 小路と低い生け垣の間の花の縁（HedgeEast）の前。主の椅子の足元から 3.7 m、方位 317 度（主の体の向きのほぼ真正面）。
        /// 同じ日にトンネルを南へ一つ延ばして小路が西へ寄ったので、(-4.0, 20.35) から小路の縁に合わせて西へ寄せた。
        /// 生け垣は女性の後ろ（西）で、主と女性のあいだには入らない。
        /// 2026-09-28 に、格子戸から卓までは必ずトンネルを通る道に組み直したので、前の立ち位置（(-4.62, 19.75)、方位 305 度。
        /// 前はテラスの西の脇を北へ抜ける小路の西の縁）から移した。前の所は、いまは格子戸からの小路とテラスを分ける生け垣の上
        /// </summary>
        public static readonly Vector3 WomanAt = new Vector3(-4.15f, 0f, 20.4f);

        /// <summary>水を撒くときに向く向き。小路の西の花の縁（夕日の方）</summary>
        public const float FlowerYaw = 265f;

        /// <summary>歩く道の曲がり角。小路の、テラスの北の縁に着く手前</summary>
        public static readonly Vector3 WalkBend = new Vector3(-3.2f, 0f, 18.85f);

        /// <summary>歩く道の終わり。テラスの上、主の前。ここへ着く前に途切れる</summary>
        public static readonly Vector3 WalkEnd = new Vector3(-2.45f, TerraceTopY, 17.95f);

        /// <summary>テラスの上面の高さ（<c>BuildVillageGarden.TerraceTop</c> と同じ）</summary>
        const float TerraceTopY = 0.1f;

        /// <summary>歩く速さ。m/s。ゆっくり歩いてくる</summary>
        public const float WalkSpeed = 0.4f;

        /// <summary>歩き出す、送ってからの秒（庭の時計）。ホースを止めて、こちらを向いてから</summary>
        public const float WalkAt = 52f;

        /// <summary>ホースの出どころ。小路の西の花の縁の奥の地面（花に隠れる。生け垣の根の水栓から来ている見立て）</summary>
        static readonly Vector3 HoseSource = new Vector3(-4.25f, 0.02f, 19.1f);
        /// <summary>ホースが花の縁の前と小路を這う途中の点</summary>
        static readonly Vector3[] HoseRun =
        {
            new Vector3(-4.02f, 0.02f, 19.55f),
            new Vector3(-3.9f, 0.02f, 19.95f),
        };

        /// <summary>下を向ける限り。度。60 度では胸元の帯が画面の下に大きく入ったので浅くした</summary>
        public const float HostPitchDown = 50f;

        /// <summary>主の体の置き場の名</summary>
        public const string MemoryName = "GardenMemory";
        public const string DirectorName = "GardenMemoryDirector";

        /// <summary>途切れた後に読む場面。場面 7（自室・気づき）</summary>
        public const string NextScene = "Notice";

        const string HoseClipPath = "Assets/Audio/GardenHose.wav";
        const string HoseStopClipPath = "Assets/Audio/GardenHoseStop.wav";
        const string GlitchClipPath = "Assets/Audio/SignalGlitch.wav";
        /// <summary>女性の足音。サンダルで煉瓦の小路とテラスを歩く。硬い床の組を小さく鳴らす</summary>
        static readonly string[] WomanSteps =
        {
            "Assets/Audio/HardFloor1.wav", "Assets/Audio/HardFloor2.wav", "Assets/Audio/HardFloor3.wav", "Assets/Audio/HardFloor4.wav",
            "Assets/Audio/HardFloor5.wav", "Assets/Audio/HardFloor6.wav", "Assets/Audio/HardFloor7.wav",
        };
        const string CutClipPath = "Assets/Audio/SignalCut.wav";
        const string SprayMatPath = "Assets/Materials/Village/GardenSpray.mat";
        const string PuffPath = "Assets/Textures/SmokePuff.png";

        /// <summary>主の椅子の足元（卓の組み立てと同じ式）</summary>
        public static Vector3 HostChair
        {
            get
            {
                var a = HostChairDeg * Mathf.Deg2Rad;
                return TableAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.82f;
            }
        }

        // ---- 組み立て -------------------------------------------------------------------

        /// <summary>場面 6 の物を置いて繋ぐ。村の根 root の下に置き、入れ物は伏せる</summary>
        static void Memory(Transform root, Transform hours, StringBuilder note)
        {
            var memory = Child(root, MemoryName);
            memory.gameObject.SetActive(true);
            float eyeHeight;
            var seat = Host(memory, out eyeHeight, note);
            Transform hand, jaw;
            var woman = Woman(memory, out hand, out jaw, note);
            AudioSource water, stop;
            ParticleSystem spray;
            var hose = Hose(memory, hand, woman, out spray, out water, out stop);
            Light[] rims;
            Light mouth;
            Backlight(woman, out rims, out mouth);
            var steps = WomanFootsteps(woman);
            Tea(memory);
            var caption = Screen6();
            BuildDive.Panel(root);
            var panel = root.Find("HoloPanel");

            var go = new GameObject(DirectorName);
            go.transform.SetParent(root, false);
            var noise = go.AddComponent<AudioSource>();
            noise.playOnAwake = false;
            noise.loop = false;
            noise.spatialBlend = 0f;
            noise.volume = 0.55f;
            var director = go.AddComponent<GardenMemoryDirector>();
            var so = new SerializedObject(director);
            so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            so.FindProperty("hud").objectReferenceValue = Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            so.FindProperty("caption").objectReferenceValue = caption;
            so.FindProperty("panel").objectReferenceValue = panel != null ? panel.GetComponent<HoloPanel>() : null;
            so.FindProperty("hour").objectReferenceValue = hours.GetComponent<VillageHour>();
            so.FindProperty("ambience").objectReferenceValue = Object.FindFirstObjectByType<VillageAmbience>(FindObjectsInactive.Include);
            so.FindProperty("memory").objectReferenceValue = memory.gameObject;
            var gates = Object.FindObjectsByType<SwingGate>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            var off = so.FindProperty("morningOnly");
            off.arraySize = gates.Length;
            for (var i = 0; i < gates.Length; i++) off.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            so.FindProperty("seat").objectReferenceValue = seat;
            so.FindProperty("seatEyeHeight").floatValue = eyeHeight;
            so.FindProperty("pitchDown").floatValue = HostPitchDown;
            // 主の椅子。朝の向き（卓へ）で保存し、場面 6 の間だけ演出が夕日の方へ回す
            var turned = root.Find("Garden/" + TurnedChairName);
            if (turned == null) note.AppendLine("回す椅子が無い: Garden/" + TurnedChairName);
            so.FindProperty("turnedChair").objectReferenceValue = turned;
            so.FindProperty("turnedChairYaw").floatValue = TurnedChairYaw;
            so.FindProperty("woman").objectReferenceValue = woman.GetComponent<Mover>();
            so.FindProperty("womanMotion").objectReferenceValue = woman.GetComponent<PersonMotion>();
            so.FindProperty("jaw").objectReferenceValue = jaw;
            so.FindProperty("flowerYaw").floatValue = FlowerYaw;
            so.FindProperty("hose").objectReferenceValue = hose;
            so.FindProperty("spray").objectReferenceValue = spray;
            so.FindProperty("water").objectReferenceValue = water;
            so.FindProperty("stop").objectReferenceValue = stop;
            so.FindProperty("noise").objectReferenceValue = noise;
            so.FindProperty("glitch").objectReferenceValue = Clip(GlitchClipPath, note);
            so.FindProperty("cut").objectReferenceValue = Clip(CutClipPath, note);
            so.FindProperty("breath").objectReferenceValue = Clip(GardenAudioImport.InhalePath, note);
            so.FindProperty("steps").objectReferenceValue = steps;
            var clips = so.FindProperty("stepClips");
            clips.arraySize = WomanSteps.Length;
            for (var i = 0; i < WomanSteps.Length; i++) clips.GetArrayElementAtIndex(i).objectReferenceValue = Clip(WomanSteps[i], note);
            var rimProp = so.FindProperty("rims");
            rimProp.arraySize = rims.Length;
            for (var i = 0; i < rims.Length; i++) rimProp.GetArrayElementAtIndex(i).objectReferenceValue = rims[i];
            so.FindProperty("mouthLight").objectReferenceValue = mouth;
            // 途切れた次のフレームに場面 7（自室・気づき）へ
            so.FindProperty("nextScene").stringValue = NextScene;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 場面 9 では伏せたまま。起こすのは場面 6 の演出
            memory.gameObject.SetActive(false);
        }

        /// <summary>
        /// 場面 6 の物だけを組み直す。夕方の日と空（Hours/Evening と VillageHour の夕方）、場面 6 の物と進行（<see cref="Memory"/>）、
        /// 夕方の鳥の声の音源（Player/Ambience の EveningBirds）。村のほかの物（家・庭・路地・朝・対面）には触らない。
        /// 村のシーンを開いて組み、保存する
        /// </summary>
        [MenuItem("HalfAware/Build the garden memory", false, 274)]
        public static void BuildMemoryMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は組み直さない。止めてからもう一度"); return; }
            if (!Open()) return;
            Debug.Log(RebuildMemory());
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 開いている村に、場面 6 の物だけを組み直す（保存はしない）。結果の文を返す。
        /// 新しく作る物は村のシーンに入るよう、呼ぶ前に村を開いて、作業のシーンにしておく
        /// </summary>
        public static string RebuildMemory()
        {
            var note = new StringBuilder();
            GameObject root = null;
            foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (r.name == "Village") root = r;
            if (root == null) return "村の場面の根に Village が無い。村を作業のシーンにしてから呼ぶ";
            var hours = root.transform.Find("Hours");
            if (hours == null || hours.Find("Evening") == null) return "Village/Hours/Evening が無い。先に HalfAware/Build the village";
            // 夕方の日と空。朝の物には触らない
            // 日と空の代わりの灯りだけを置き替える。遠景の書き割り（VillageBackdropEvening）は残す
            var evening = hours.Find("Evening");
            foreach (var lamp in new[] { "Sun", "Fill" })
            {
                var had = evening.Find(lamp);
                if (had != null) Object.DestroyImmediate(had.gameObject);
            }
            EveningLights(evening);
            if (evening.Find("VillageBackdropEvening") == null) FarBackdrop.Place(evening, VillageRing(false), ShootMenu, Generated);
            var hour = hours.GetComponent<VillageHour>();
            var wasActive = evening.gameObject.activeSelf;
            evening.gameObject.SetActive(true);
            var hso = new SerializedObject(hour);
            WriteSky(hso.FindProperty("evening"), EveningSky(evening));
            hso.ApplyModifiedPropertiesWithoutUndo();
            evening.gameObject.SetActive(wasActive);
            hour.Apply();
            // 夕方の鳥の声。前の組み立ての環境音に足す
            var amb = Object.FindFirstObjectByType<VillageAmbience>(FindObjectsInactive.Include);
            if (amb != null)
            {
                var had = amb.transform.Find("EveningBirds");
                var birds = had != null ? had.GetComponent<AudioSource>() : Loop(amb.transform, "EveningBirds", GardenAudioImport.BirdsPath);
                var aso = new SerializedObject(amb);
                aso.FindProperty("evening").objectReferenceValue = birds;
                aso.FindProperty("eveningWheat").floatValue = EveningWheat;
                aso.ApplyModifiedPropertiesWithoutUndo();
            }
            else note.AppendLine("村の環境音が無い。夕方の鳥の声を足せない");
            // 場面 6 の物と進行
            foreach (var old in new[] { MemoryName, DirectorName })
            {
                var had = root.transform.Find(old);
                if (had != null) Object.DestroyImmediate(had.gameObject);
            }
            Memory(root.transform, hours, note);
            return "庭の記憶の物を組み直した。\n" + note;
        }

        /// <summary>
        /// 夕方の遠景の書き割りの絵だけを撮り直す（朝の絵には触らない）。夕方の空と日を変えた後に呼ぶ。
        /// 開いている村で撮り、時刻を朝へ戻す。書き割りの板は同じ絵の名を引くので置き直さなくてよい
        /// </summary>
        public static string ShootEveningBackdrop()
        {
            GameObject root = null;
            foreach (var r in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                if (r.name == "Village") root = r;
            var hour = Object.FindFirstObjectByType<VillageHour>(FindObjectsInactive.Include);
            if (root == null || hour == null) return "村が開いていない";
            var kept = hour.Current;
            try
            {
                SetHour(VillageHour.Hour.Evening);
                var ring = VillageRing(false);
                var picture = FarBackdrop.Take(root.transform, hour.SkyOf(VillageHour.Hour.Evening), ring, VillageTown);
                if (picture == null) return "夕方の遠景を撮れなかった";
                FarBackdrop.Write(ring, picture);
                return "夕方の遠景を撮り直した: " + ring.Picture;
            }
            finally
            {
                SetHour(kept);
            }
        }

        /// <summary>夕方（場面 6 の庭）の麦の風の大きさ。夕方の鳥の声を聞かせるため、前の 0.6 から下げた</summary>
        public const float EveningWheat = 0.2f;

        static AudioClip Clip(string path, StringBuilder note)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
            if (clip == null) note.AppendLine("音の素材がまだ無い（仮に鳴らさない）: " + path);
            return clip;
        }

        // ---- 主の体 ---------------------------------------------------------------------

        /// <summary>
        /// 主（片割れ）の座った体。片割れの模型（青灰のブラウスと紺の長いスカート、サンダル、<see cref="BuildRocketboxProtagonist.Build(Transform, bool)"/> の twin）を
        /// 椅子に座らせて据える。頭は一人称のカメラに映さない（影だけ落とす、<see cref="PlaceProtagonist.SplitHead"/>）。
        ///
        /// **主は歩かないので、体は Player の子にしない。** 椅子の上に据え、動き（Animator）を止めて座った形のまま置く。
        /// 首を振ると目（カメラ）だけが回る。
        ///
        /// **目の置き場は体から決める。** 座らせてから両目の真ん中を測り、Player の足元（<paramref name="eyeHeight"/> と eyeLead で目がそこへ来る所）を返す。
        /// 目の置き場へ体を合わせると、腰が座面から浮くか沈む
        /// </summary>
        static Transform Host(Transform memory, out float eyeHeight, StringBuilder note)
        {
            var chair = new GameObject("HostChair").transform;
            chair.SetParent(memory, false);
            chair.position = HostChair;
            chair.rotation = Quaternion.Euler(0f, HostYaw, 0f);

            var her = BuildRocketboxProtagonist.Build(memory, true);
            her.name = "Host";
            PlaceProtagonist.SplitHead(her);
            var an = her.GetComponent<Animator>();
            her.transform.position = chair.position;
            her.transform.rotation = chair.rotation;
            SitHost(her, chair, note);
            // **動きを止めると骨が素の形へ戻る**（controller を外す・Animator を切ると、Unity が骨を既定の値へ書き戻す）。
            // 座った形の骨の値を持っておき、止めてから書き戻す
            var bones = her.GetComponentsInChildren<Transform>(true);
            var at = new Vector3[bones.Length];
            var turn = new Quaternion[bones.Length];
            for (var i = 0; i < bones.Length; i++) { at[i] = bones[i].localPosition; turn[i] = bones[i].localRotation; }
            an.runtimeAnimatorController = null;
            an.enabled = false;
            for (var i = 0; i < bones.Length; i++) { bones[i].localPosition = at[i]; bones[i].localRotation = turn[i]; }
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            SeatedDrape(her, chair, note);

            var eyes = BodyPoser.Eyes(an);
            var ahead = chair.forward;
            var foot = eyes - ahead * EyeLead;
            foot.y = HostChair.y;
            eyeHeight = eyes.y - foot.y;
            chair.name = "Seat";
            chair.position = foot;
            note.AppendFormat("主の目: {0}（足元から {1:0.000} m）。腰 {2}", eyes.ToString("F3"), eyeHeight,
                an.GetBoneTransform(HumanBodyBones.Hips).position.ToString("F3")).AppendLine();
            return chair;
        }

        /// <summary>
        /// 斜めに流した両足の形。度。爪先を流す側へ向ける角、外の縁へ倒す角、爪先を上げる角。
        /// 上から見下ろすと、真っすぐ置いた足は甲しか見えない。横へ向けて倒すと、足の横の形とサンダルの低いヒールが見える
        /// </summary>
        const float FootYaw = 40f, FootRoll = 45f, FootPitch = 6f;

        /// <summary>足の一番低い所とテラスのあいだ。m</summary>
        const float SoleGap = 0.001f;

        /// <summary>主を椅子に座らせる。脚と足、手の順に置く。chair は椅子の足元。確認の道具からも呼ぶ</summary>
        public static void SitHost(GameObject her, Transform chair, StringBuilder note)
        {
            var an = her.GetComponent<Animator>();
            var mirror = BuildRocketboxProtagonist.Twin == BuildRocketboxProtagonist.TwinMode.MirrorWhole;
            var turned = mirror ? -1f : 1f;
            var body = SeatedBody(her);
            var feet = new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot };
            var stand = new Quaternion[2];
            var lift = new float[2];
            // 倒した足のどこが一番低くなるかは皮をベイクして測る。足首の高さを変えると脛の向きも変わるので、立ちから座らせ直して繰り返す
            for (var pass = 0; pass < 4; pass++)
            {
                BodyPoser.Stand(an);
                for (var i = 0; i < 2; i++) stand[i] = an.GetBoneTransform(feet[i]).rotation;
                var sit = HostSit(chair, mirror);
                sit.ankleL += Vector3.up * lift[0];
                sit.ankleR += Vector3.up * lift[1];
                BodyPoser.Pose(an, sit);
                for (var i = 0; i < 2; i++)
                    an.GetBoneTransform(feet[i]).rotation = Quaternion.AngleAxis(FootYaw * turned, Vector3.up) * Quaternion.AngleAxis(FootRoll * turned, chair.forward)
                        * Quaternion.AngleAxis(-FootPitch, chair.right) * stand[i];
                if (pass == 3 || body == null) break;
                var points = Skinned(body);
                for (var i = 0; i < 2; i++)
                {
                    var low = float.MaxValue;
                    foreach (var k in Under(body, an.GetBoneTransform(feet[i]))) low = Mathf.Min(low, points[k].y);
                    lift[i] += chair.position.y + SoleGap - low;
                }
            }
            RestHands(an, mirror);
            if (body != null) SettleHands(her, body, an, mirror, chair, note);
        }

        /// <summary>皮を今の形にベイクした頂点（世界の位置）</summary>
        static Vector3[] Skinned(SkinnedMeshRenderer body)
        {
            var mesh = new Mesh();
            body.BakeMesh(mesh, true);
            var v = mesh.vertices;
            Object.DestroyImmediate(mesh);
            for (var i = 0; i < v.Length; i++) v[i] = body.transform.TransformPoint(v[i]);
            return v;
        }

        /// <summary>一番強く付いたボーンが、top かその先のボーンである頂点の番号</summary>
        static List<int> Under(SkinnedMeshRenderer body, Transform top)
        {
            var on = new HashSet<int>();
            for (var i = 0; i < body.bones.Length; i++) if (body.bones[i] != null && body.bones[i].IsChildOf(top)) on.Add(i);
            var w = body.sharedMesh.boneWeights;
            var o = new List<int>();
            for (var i = 0; i < w.Length; i++) if (on.Contains(w[i].boneIndex0)) o.Add(i);
            return o;
        }

        /// <summary>
        /// 手首を置く所（腿の付け根から膝への割合と、腿の骨の芯からの高さ m。布の載る丸の半径に手の厚みを足した値）と、指を腿の向きから下げる割合。
        /// 高さを布の載る丸の半径に手の厚みの半分を足した 0.11 m、指を 0.05 下げた形では、手が裾に沈んで見下ろすと穴か染みのように見えた。裾の上の面に載せた
        /// </summary>
        const float HandAlong = 0.40f, HandLift = 0.13f, HandDip = 0.10f;

        /// <summary>
        /// 両手を腿の上に楽に置く。手首を腿の上の面に下ろし、指を腿に沿って前へ少し下げ、手の甲を上へ向け、指を揃えて軽く曲げる。
        /// 座らせる形（<see cref="HostSit"/>）の手首は腿より 8 cm ほど浮いていて、指が下へ垂れて開き、見下ろすと鉤爪のように見えた。
        /// mirror なら、BodyPoser が指の並びから出す手のひらの向きが上下逆になる（片割れの模型は根の x を裏返してある）
        /// </summary>
        public static void RestHands(Animator an, bool mirror)
        {
            foreach (var left in new[] { true, false }) RestHand(an, left, mirror, HandLift, HandDip);
            RelaxFingers(an);
        }

        /// <summary>片方の手を腿の上に置く。lift は手首の高さ（腿の骨の芯から m）、dip は指を腿の向きから下げる割合</summary>
        static void RestHand(Animator an, bool left, bool mirror, float lift, float dip)
        {
            var hips = an.GetBoneTransform(HumanBodyBones.Hips).position;
            var hip = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg).position;
            var knee = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg).position;
            var along = (knee - hip).normalized;
            var wrist = Vector3.Lerp(hip, knee, HandAlong) + Vector3.up * lift;
            var outward = hip - hips;
            outward.y = 0f;
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.zero;
            var back = new Vector3(-along.x, 0f, -along.z).normalized;
            var pole = hip + outward * 0.45f + back * 0.2f + Vector3.up * 0.15f;
            var fingers = (along + Vector3.down * dip).normalized;
            var palm = mirror ? Vector3.up : Vector3.down;
            BodyPoser.Arm(an, left, wrist, pole, fingers, palm);
        }

        /// <summary>手の一番低い所と腿の上の布のあいだ。m</summary>
        const float HandGap = 0.002f;

        /// <summary>手首から指の先までの長さのめやす。m</summary>
        const float HandLong = 0.15f;

        /// <summary>
        /// 置いた両手を、座った形の布の面に合わせる。布の面は脚の形で高さが変わり、決まった高さに置くと手が布へ沈むか浮く。
        /// 手のひらと指のそれぞれで一番低い所と布のあいだを測り、手首の高さと指の傾きを直す
        /// </summary>
        static void SettleHands(GameObject her, SkinnedMeshRenderer body, Animator an, bool mirror, Transform chair, StringBuilder note)
        {
            var mesh = HostMesh(her, body, chair, null);
            var cloth = new List<Vector3[]>();
            var v = mesh.vertices;
            var uv = mesh.uv;
            var tris = mesh.GetTriangles(mesh.subMeshCount - 1);
            // 前の半分が表の布。上の半分の UV はブラウスとウエストバンド
            for (var t = 0; t < tris.Length / 2; t += 3)
                if (uv[tris[t]].y < 0.5f)
                    cloth.Add(new[] { body.transform.TransformPoint(v[tris[t]]), body.transform.TransformPoint(v[tris[t + 1]]), body.transform.TransformPoint(v[tris[t + 2]]) });
            Object.DestroyImmediate(mesh);
            foreach (var left in new[] { true, false })
            {
                var hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var all = Under(body, hand);
                var names = body.bones;
                var w = body.sharedMesh.boneWeights;
                var palm = all.FindAll(i => names[w[i].boneIndex0] == hand);
                var fingers = all.FindAll(i => names[w[i].boneIndex0] != hand);
                float lift = HandLift, dip = HandDip, atPalm = 0f, atFingers = 0f;
                for (var pass = 0; ; pass++)
                {
                    var at = Skinned(body);
                    atPalm = Above(at, palm, cloth);
                    atFingers = Above(at, fingers, cloth);
                    if (pass == 6) break;
                    var up = HandGap - atPalm;
                    lift += up;
                    dip += (atFingers + up - HandGap) / HandLong;
                    RestHand(an, left, mirror, lift, dip);
                }
                if (note != null) note.AppendFormat("主の{0}手: 布から 手のひら {1:0.0} mm、指 {2:0.0} mm（手首の高さ {3:0.000} m、指の下げ {4:0.00}）",
                    left ? "左" : "右", atPalm * 1000f, atFingers * 1000f, lift, dip).AppendLine();
            }
        }

        /// <summary>頂点 ids のうち、真下の布の面に一番近い所の高さ（m。負なら布に沈んでいる）。布の無い所の頂点は見ない</summary>
        static float Above(Vector3[] at, List<int> ids, List<Vector3[]> cloth)
        {
            var least = float.MaxValue;
            foreach (var i in ids)
            {
                var p = at[i];
                var high = float.MinValue;
                foreach (var f in cloth)
                {
                    Vector3 a = f[0], b = f[1], c = f[2];
                    var d = (b.z - c.z) * (a.x - c.x) + (c.x - b.x) * (a.z - c.z);
                    if (Mathf.Abs(d) < 1e-9f) continue;
                    var s = ((b.z - c.z) * (p.x - c.x) + (c.x - b.x) * (p.z - c.z)) / d;
                    var t = ((c.z - a.z) * (p.x - c.x) + (a.x - c.x) * (p.z - c.z)) / d;
                    if (s < 0f || t < 0f || s + t > 1f) continue;
                    high = Mathf.Max(high, s * a.y + t * b.y + (1f - s - t) * c.y);
                }
                if (high > float.MinValue) least = Mathf.Min(least, p.y - high);
            }
            return least < float.MaxValue ? least : 0f;
        }

        /// <summary>指の曲げ（Stretched の筋肉の値。1 で伸び切り、負で握る）と開き（Spread。負で閉じる）。四本の指と親指。中指の開きは 0 のまま</summary>
        const float FingerStretch = 0.5f, FingerSpread = -1f, ThumbStretch = 0f, ThumbSpread = -1f;

        /// <summary>
        /// 両手の指を、揃えて軽く曲げた形にする。Humanoid の指の筋肉の値で決め（関節の限りと曲げの面は骨組みに任せる）、指の骨の向きだけを書き換える。
        /// 体のほかの骨は触らない（筋肉の値を通すと、座らせた脚や腕の形が限りへ寄せられて崩れるので、指の骨の外は元へ戻す）
        /// </summary>
        public static void RelaxFingers(Animator an)
        {
            if (an == null || an.avatar == null || !an.avatar.isHuman) return;
            var keep = new List<(Transform, Vector3, Quaternion)>();
            var fingerBones = new HashSet<Transform>();
            for (var b = HumanBodyBones.LeftThumbProximal; b <= HumanBodyBones.RightLittleDistal; b++)
            {
                var t = an.GetBoneTransform(b);
                if (t != null) fingerBones.Add(t);
            }
            foreach (var t in an.GetComponentsInChildren<Transform>(true))
                if (!fingerBones.Contains(t)) keep.Add((t, t.localPosition, t.localRotation));
            var handler = new HumanPoseHandler(an.avatar, an.transform);
            try
            {
                var pose = new HumanPose();
                handler.GetHumanPose(ref pose);
                var names = HumanTrait.MuscleName;
                for (var m = 0; m < names.Length; m++)
                {
                    var name = names[m];
                    if (!name.StartsWith("Left ") && !name.StartsWith("Right ")) continue;
                    var thumb = name.Contains(" Thumb ");
                    var finger = thumb || name.Contains(" Index ") || name.Contains(" Middle ") || name.Contains(" Ring ") || name.Contains(" Little ");
                    if (!finger) continue;
                    if (name.EndsWith("Stretched")) pose.muscles[m] = thumb ? ThumbStretch : FingerStretch;
                    else if (name.EndsWith("Spread")) pose.muscles[m] = thumb ? ThumbSpread : name.Contains(" Middle ") ? 0f : FingerSpread;
                }
                handler.SetHumanPose(ref pose);
            }
            finally
            {
                handler.Dispose();
                foreach (var k in keep) { k.Item1.localPosition = k.Item2; k.Item1.localRotation = k.Item3; }
            }
        }

        /// <summary>座った体をベイクして置くメッシュ</summary>
        const string HostSeatedPath = Generated + "HostSeated.asset";

        /// <summary>
        /// 座った時の長いスカートの裾の上げ方。膝の少し下（<see cref="SeatedTier"/>）から下の布を、この割合の長さへ詰める。
        /// 裾は膝の先で脛へ垂れ、脛の中ほどで終わる。その先の脛と足首とサンダルは裾の外に出る
        /// </summary>
        const float SeatedHem = 0.3f;

        /// <summary>
        /// 主の裾の上げ方。脚を斜め前へ流すので、裾はくるぶしの少し上まで脛を覆う。<see cref="SeatedHem"/> は車の中の片割れが使う
        /// </summary>
        const float HostHem = 0.18f;

        /// <summary>椅子の座面の上の面の高さと半径（m。<see cref="Chair"/>）</summary>
        const float ChairSeat = 0.45f, ChairRadius = 0.21f;

        /// <summary>主の座った体のメッシュ。布は椅子の座面より下へ沈めない。襟の中は肌の面でふさぐ（<see cref="CloseNeck"/>）</summary>
        public static Mesh HostMesh(GameObject her, SkinnedMeshRenderer body, Transform chair, StringBuilder note)
        {
            var seat = chair.position + Vector3.up * ChairSeat;
            var mesh = SeatedMesh(her, body, note, HostHem, new Vector4(seat.x, seat.y, seat.z, ChairRadius));
            CloseNeck(her, body, mesh, note);
            return mesh;
        }

        /// <summary>首のボーンの付け根から、胸元の肌を残す高さと、首の切り口をふさぐ面の縁の高さ。m。残す高さを上げると、うなじの髪の下の面まで残る</summary>
        const float BustTop = 0.02f, LidRim = 0.005f;

        /// <summary>襟の開いた向きで、ふさぐ面を余分に外へ出す長さと、襟にも肌にも当たらない時の半径。m</summary>
        const float OpenReach = 0.01f, LidRadius = 0.06f;

        /// <summary>胸元の肌の切り口を、ふさぐ面の縁よりどれだけ下へ揃えるか。m</summary>
        const float LidUnder = 0.002f;

        /// <summary>ふさぐ面の縁を、胸元の肌の下へもぐらせる幅と深さ。m</summary>
        const float LidTuck = 0.015f;

        /// <summary>首の切り口をふさぐ面の、真ん中の盛り上がり。m</summary>
        const float LidRise = 0.02f;

        /// <summary>主の体の、頭の肌の面の組の番号とマテリアル。一人称のために頭を隠した体では、頭の影の方が元のマテリアルを持つ</summary>
        public static int HeadSkin(GameObject her, SkinnedMeshRenderer body, out Material skin)
        {
            var shade = her.transform.Find("HeadShadow");
            var mats = (shade != null ? shade.GetComponent<SkinnedMeshRenderer>() : body).sharedMaterials;
            for (var i = 0; i < mats.Length; i++)
                if (mats[i] != null && mats[i].name.StartsWith("Head_")) { skin = mats[i]; return i; }
            skin = null;
            return -1;
        }

        /// <summary>
        /// 首から上を除いて胸元の肌だけを残し、襟の中を肌の面でふさぐ。
        /// 胸元の肌は頭の面の組に入っている。頭を隠すと胸元も消え、横を向いて見下ろすと、襟の中が空で椅子まで見えた
        /// </summary>
        static void CloseNeck(GameObject her, SkinnedMeshRenderer body, Mesh mesh, StringBuilder note)
        {
            Material skin;
            var sub = HeadSkin(her, body, out skin);
            if (sub < 0) { if (note != null) note.AppendLine("頭の肌の面の組が見つからない。襟の中をふさげない"); return; }
            var neck = her.GetComponent<Animator>().GetBoneTransform(HumanBodyBones.Neck).position;
            var toWorld = body.transform.localToWorldMatrix;
            var v = new List<Vector3>(mesh.vertices);
            var at = v.ConvertAll(p => toWorld.MultiplyPoint3x4(p));
            var kept = new List<int>();
            var tris = mesh.GetTriangles(sub);
            for (var t = 0; t < tris.Length; t += 3)
                if (Mathf.Max(at[tris[t]].y, at[tris[t + 1]].y, at[tris[t + 2]].y) < neck.y + BustTop)
                    kept.AddRange(new[] { tris[t], tris[t + 1], tris[t + 2] });
            if (kept.Count == 0) { mesh.SetTriangles(kept, sub); return; }

            // ふさぐ面の縁は、首の付け根の高さで真ん中から外へ見て、襟か胸元の肌に当たる所
            var walls = new List<int>(mesh.GetTriangles(mesh.subMeshCount - 1));
            var cloth = walls.Count;
            walls.AddRange(kept);
            var level = neck.y + LidRim;
            const int sides = 32;
            var reach = new float[sides];
            var meets = new bool[sides];
            for (var t = 0; t < walls.Count; t += 3)
                for (var e = 0; e < 3; e++)
                {
                    // この面が高さ level を横切る線分
                    Vector3 a = at[walls[t + e]], b = at[walls[t + (e + 1) % 3]], c = at[walls[t + (e + 2) % 3]];
                    if ((a.y - level) * (b.y - level) >= 0f || (a.y - level) * (c.y - level) >= 0f) continue;
                    var p = Vector3.Lerp(a, b, (level - a.y) / (b.y - a.y)) - neck;
                    var q = Vector3.Lerp(a, c, (level - a.y) / (c.y - a.y)) - neck;
                    for (var i = 0; i < sides; i++)
                    {
                        var turn = 2f * Mathf.PI * i / sides;
                        float x = Mathf.Cos(turn), z = Mathf.Sin(turn);
                        // 真ん中からの半直線と線分の交わり
                        float dp = x * p.z - z * p.x, dq = x * q.z - z * q.x;
                        if (dp * dq > 0f || dp == dq) continue;
                        var s = dp / (dp - dq);
                        var far = Mathf.Lerp(x * p.x + z * p.z, x * q.x + z * q.z, s);
                        if (far > 0.02f && (reach[i] == 0f || far < reach[i])) { reach[i] = far; meets[i] = t >= cloth; }
                    }
                }
            // 襟の開いた向きは、両どなりの当たった所のあいだをつなぐ
            var open = 0;
            var edge = (float[])reach.Clone();
            for (var i = 0; i < sides; i++)
            {
                if (reach[i] > 0f) continue;
                open++;
                int up = 1, down = 1;
                while (up < sides && reach[(i + up) % sides] == 0f) up++;
                while (down < sides && reach[(i - down + sides) % sides] == 0f) down++;
                edge[i] = up < sides ? Mathf.Lerp(reach[(i + up) % sides], reach[(i - down + sides) % sides], up / (float)(up + down)) + OpenReach : LidRadius;
            }

            // ふたの絵は胸元の肌の一点から取る
            var like = kept[0];
            foreach (var i in kept) if (at[i].y > at[like].y) like = i;
            var n = new List<Vector3>(mesh.normals);
            var uv = new List<Vector2>(mesh.uv);
            var tan = new List<Vector4>(mesh.tangents);
            System.Func<Vector3, Vector3, int> add = (p, face) =>
            {
                v.Add(body.transform.InverseTransformPoint(p));
                n.Add(body.transform.InverseTransformDirection(face).normalized);
                uv.Add(uv[like]);
                if (tan.Count > 0) tan.Add(tan[like]);
                return v.Count - 1;
            };
            const int rings = 3;
            var first = add(new Vector3(neck.x, level + LidRise, neck.z), Vector3.up);
            for (var r = 1; r <= rings; r++)
                for (var i = 0; i < sides; i++)
                {
                    var turn = 2f * Mathf.PI * i / sides;
                    var way = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
                    var u = r / (float)rings;
                    add(new Vector3(neck.x, level + LidRise * (1f - u * u), neck.z) + way * (edge[i] * u), Vector3.up + way * u);
                }
            // 縁が胸元の肌に当たる向きは、肌の下へもう一周もぐらせて、すき間を出さない。襟に当たる向きと襟の開いた向きは、襟の外へ出ないように縁のまま
            for (var i = 0; i < sides; i++)
            {
                var turn = 2f * Mathf.PI * i / sides;
                var tuck = meets[i] ? LidTuck : 0f;
                add(new Vector3(neck.x, level - tuck, neck.z) + new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn)) * (edge[i] + tuck), Vector3.up);
            }
            // 裏返した模型では面の巻きの向きも裏返る
            var flip = body.transform.localToWorldMatrix.determinant < 0f;
            System.Action<int, int, int> face3 = (a, b, c) => kept.AddRange(flip ? new[] { a, b, c } : new[] { a, c, b });
            for (var i = 0; i < sides; i++)
            {
                var j = (i + 1) % sides;
                face3(first, first + 1 + i, first + 1 + j);
                for (var r = 0; r < rings; r++)
                {
                    int a = first + 1 + r * sides + i, b = first + 1 + r * sides + j;
                    face3(a, a + sides, b + sides);
                    face3(a, b + sides, b);
                }
            }
            // 頭を隠した体なので、襟の中には本来落ちる頭とあごの影が落ちない。夕日の反対の空へ向きを揃えて、日の当たらない肌に見せる。
            // 向きがそろうので、面の折れ目も線に見えない。絵も一点から取り、胸元の絵の端の暗い線を出さない
            var away = body.transform.InverseTransformDirection(Quaternion.Euler(42f, EveningSunAzimuth, 0f) * Vector3.back).normalized;
            foreach (var i in kept)
            {
                n[i] = away;
                uv[i] = uv[like];
                if (tan.Count > 0) tan[i] = tan[like];
                // 残した肌の切り口がふたの上へ出ると、段の影が線になる。ふたのすぐ下へ揃える
                if (i < at.Count && at[i].y > level - LidUnder) v[i] = body.transform.InverseTransformPoint(new Vector3(at[i].x, level - LidUnder, at[i].z));
            }
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            if (tan.Count > 0) mesh.SetTangents(tan);
            mesh.SetTriangles(kept, sub);
            if (note != null) note.AppendFormat("襟の中をふさいだ: 縁の半径 {0:0.000}〜{1:0.000} m、襟の開いた向き {2}/{3}",
                Mathf.Min(edge), Mathf.Max(edge), open, sides).AppendLine();
        }

        /// <summary>座った形にベイクして置く、主の体の名</summary>
        public const string SeatedName = "Seated";

        /// <summary>裾を詰め始める高さ（立った形の床から m。膝の少し下）</summary>
        const float SeatedTier = 0.44f;

        /// <summary>
        /// 座った体のスカートを、座った形の布に作り直してベイクし（<see cref="SeatedMesh"/>）、ボーンで動く体の代わりに置く。
        /// 主は歩かないので、座った形の体を一枚のメッシュにして置く（<see cref="HostSeatedPath"/>）。骨で動く元の体は切り、頭の影（HeadShadow）はそのまま残す
        /// </summary>
        static void SeatedDrape(GameObject her, Transform chair, StringBuilder note)
        {
            var body = SeatedBody(her);
            if (body == null) { note.AppendLine("座った体の mesh が見つからない。裾を上げられない"); return; }
            var mesh = HostMesh(her, body, chair, note);
            RocketboxCompose.Save(mesh, HostSeatedPath);
            Object.DestroyImmediate(mesh);
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(HostSeatedPath);

            // 骨で動く体と同じ所に、ベイクした体を置く
            var go = new GameObject(SeatedName);
            go.transform.SetParent(body.transform.parent, false);
            go.transform.localPosition = body.transform.localPosition;
            go.transform.localRotation = body.transform.localRotation;
            go.transform.localScale = body.transform.localScale;
            go.AddComponent<MeshFilter>().sharedMesh = saved;
            var r = go.AddComponent<MeshRenderer>();
            var mats = body.sharedMaterials;
            Material skin;
            var bust = HeadSkin(her, body, out skin);
            if (bust >= 0) mats[bust] = ShadedBust(skin);
            // 服は座った主だけの複製にして、陰を少し持ち上げる（SeatedDressFill）
            mats[mats.Length - 1] = FilledDress(mats[mats.Length - 1], SeatedDressPath, SeatedDressFill);
            r.sharedMaterials = mats;
            r.shadowCastingMode = body.shadowCastingMode;
            r.receiveShadows = body.receiveShadows;
            body.enabled = false;
        }

        /// <summary>襟の中の肌の明るさ。頭とあごが空の光を遮る分だけ、膝の上の手より明るくならない所まで落とす</summary>
        const float BustTone = 0.8f;

        const string SeatedBustPath = "Assets/Materials/Village/HostSeatedBust.mat";

        /// <summary>
        /// 主の襟の中の肌のマテリアル。頭の肌のマテリアルを写し、陰に残す日の光（_SkinShadeColor）を除く。
        /// 人のシェーダーは日の当たらない側にも日の色を少し残す。襟の中は頭とあごの影の中なので、残すと橙に光って見える
        /// </summary>
        public static Material ShadedBust(Material skin)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SeatedBustPath);
            if (m == null)
            {
                m = new Material(skin) { name = System.IO.Path.GetFileNameWithoutExtension(SeatedBustPath) };
                AssetDatabase.CreateAsset(m, SeatedBustPath);
            }
            else
            {
                m.shader = skin.shader;
                m.CopyPropertiesFromMaterial(skin);
                m.shaderKeywords = skin.shaderKeywords;
            }
            m.SetColor("_ShadeColor", Color.black);
            m.SetColor("_SkinShadeColor", Color.black);
            var tone = skin.GetColor("_BaseColor") * BustTone;
            tone.a = 1f;
            m.SetColor("_BaseColor", tone);
            EditorUtility.SetDirty(m);
            return m;
        }

        const string SeatedDressPath = "Assets/Materials/Village/HostSeatedDress.mat";

        /// <summary>
        /// 座った主の服に加える、陰を持ち上げる明るさ（放射の強さ。布の絵の色に掛ける）。
        /// 夕方の庭で見下ろすと、膝の上の布は空の光だけを受ける。放射が無いと紺のスカートが黒に沈み、
        /// ブラウスの青灰との色の違いが読めない。テラスから返る光の見立てで、陰の側を少しだけ明るくする
        /// </summary>
        public const float SeatedDressFill = 0.2f;

        const string WomanDressPath = "Assets/Materials/Village/WomanDress.mat";

        /// <summary>
        /// 水を撒く女性の服に加える、陰を持ち上げる明るさ。座った目からは夕日の逆光になり、放射が無いと白いワンピースが灰色に沈んで、
        /// シャツの暗いオリーブと分かれなかった。布の絵の色に掛けるので、白いワンピースだけが目立って明るくなる
        /// </summary>
        public const float WomanDressFill = 0.16f;

        /// <summary>場面 6 だけで使う服のマテリアル。元の服のマテリアルを path へ写し、放射で陰を fill だけ持ち上げる</summary>
        static Material FilledDress(Material dress, string path, float fill)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(dress) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            else
            {
                m.shader = dress.shader;
                m.CopyPropertiesFromMaterial(dress);
                m.shaderKeywords = dress.shaderKeywords;
            }
            FillDress(m, dress.GetTexture("_BaseMap"), fill);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>服のマテリアル m に、布の絵の色で陰を fill だけ持ち上げる放射を掛ける</summary>
        static void FillDress(Material m, Texture map, float fill)
        {
            m.SetTexture("_EmissionMap", map);
            m.SetColor("_EmissionColor", new Color(1f, 0.98f, 0.95f) * fill);
            m.EnableKeyword("_EMISSION");
            // None にすると、URP のマテリアルの見直し（取り込みのたびや、場面を撮る前に走る）が _EMISSION を落とし、光らなくなった（BuildAlleyCrowd と同じ）
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }

        /// <summary>座った体の、服を着た体の皮（頭の影でない、面の組が五つ以上のもの）</summary>
        public static SkinnedMeshRenderer SeatedBody(GameObject her)
        {
            SkinnedMeshRenderer body = null;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (smr.name != "HeadShadow" && smr.sharedMesh != null && smr.sharedMesh.subMeshCount >= 5) body = smr;
            return body;
        }

        /// <summary>
        /// 座った形の体を一枚のメッシュにベイクし、長いスカートを座った形の布に作り直して返す（保存しない。確認の道具からも呼ぶ）。
        ///
        /// くるぶし丈のスカートは、骨に付いたままだと脛のまわりに輪で立ち、座ると上から足を隠す。
        /// 1. 膝の少し下から裾までの布を、同じ縦の列の上の方の布の所へ寄せて短くする（<see cref="SeatedHem"/>）。
        ///    列と段は布の絵の置き方（UV）で分かる。表と裏の布は別々に寄せる
        /// 2. 腰より前の布を、腿の上に沿わせて下ろし、膝の先では脛へ垂らし、脚の脇では回り込ませ、二本の脚のあいだでは少し沈める（<see cref="LayOnLegs"/>）
        /// 3. 動かした布の法線を、面の形から出し直す（陰の側が沈んで、布の起伏が見える）
        /// hem は裾を詰める割合、seat は座面の上の面の真ん中（xyz、世界の位置）と半径（w）。w が 0 なら座面を見ない
        /// </summary>
        public static Mesh SeatedMesh(GameObject her, SkinnedMeshRenderer body, StringBuilder note, float hem = SeatedHem, Vector4 seat = default)
        {
            var mesh = new Mesh { name = "HostSeated" };
            // 体の Transform のローカル空間でベイクする（useScale）。片割れの模型は根の x を裏返してあり、scale を外してベイクすると、
            // 同じ所に置いた時にもう一度裏返り、脚の左右が骨と入れ違った（伸ばした足が反対の側に出た）
            body.BakeMesh(mesh, true);
            var v = mesh.vertices;
            var n = mesh.normals;
            var uv = mesh.uv;
            var dress = mesh.GetTriangles(mesh.subMeshCount - 1);
            var front = new HashSet<int>();
            var lining = new HashSet<int>();
            for (var t = 0; t < dress.Length; t++) (t < dress.Length / 2 ? front : lining).Add(dress[t]);

            // 詰め始める高さの UV の値。スカートの UV は、腰で 0.5、裾で 0（RocketboxGardenWear）
            var twin = BuildRocketboxProtagonist.Chosen.TwinPerson;
            var bodySmr = AssetDatabase.LoadAssetAtPath<GameObject>(twin.BodyFrom.Model).GetComponentInChildren<SkinnedMeshRenderer>();
            var frame = RocketboxDress.Frame.Of(bodySmr);
            var yTop = frame.waistY + 0.012f;
            var vTier = 0.5f * (1f - (yTop - SeatedTier) / (yTop - RocketboxGardenWear.HemY));

            var moved = 0;
            foreach (var set in new[] { front, lining })
            {
                // 縦の列ごとに、下の段の頂点を UV の高さで並べる
                var columns = new Dictionary<int, List<int>>();
                foreach (var i in set)
                {
                    if (uv[i].y >= 0.5f || uv[i].y > vTier + 0.02f) continue;
                    var key = Mathf.RoundToInt(uv[i].x * 1000f);
                    List<int> col;
                    if (!columns.TryGetValue(key, out col)) columns[key] = col = new List<int>();
                    col.Add(i);
                }
                var nv = (Vector3[])v.Clone();
                var nn = (Vector3[])n.Clone();
                foreach (var col in columns.Values)
                {
                    col.Sort((a, b) => uv[a].y.CompareTo(uv[b].y));
                    var top = uv[col[col.Count - 1]].y;
                    foreach (var i in col)
                    {
                        // 段の切り替えの所はそのまま、裾は切り替えから SeatedHem の所へ
                        var want = top - (top - uv[i].y) * hem;
                        var k = 0;
                        while (k < col.Count - 2 && uv[col[k + 1]].y < want) k++;
                        var a = col[k];
                        var b = col[k + 1];
                        var span = uv[b].y - uv[a].y;
                        var s = span > 1e-6f ? Mathf.Clamp01((want - uv[a].y) / span) : 0f;
                        nv[i] = Vector3.Lerp(v[a], v[b], s);
                        nn[i] = Vector3.Slerp(n[a], n[b], s).normalized;
                        moved++;
                    }
                }
                v = nv;
                n = nn;
            }
            var laid = LayOnLegs(her, body.transform, uv, i => RocketboxGardenWear.WaistDown(frame, uv[i]), v, n, dress, seat);
            mesh.vertices = v;
            mesh.normals = n;
            HideKnees(her, body.transform, mesh, v);
            mesh.RecalculateBounds();
            if (note != null)
                note.AppendFormat("座った体をベイクした: 膝の下の布を {0:0.00} の長さへ詰めた頂点 {1}（詰め始めは UV {2:0.000}）、脚の上へ下ろした頂点 {3}", hem, moved, vTier, laid).AppendLine();
            return mesh;
        }

        /// <summary>脛の上の端から、布に隠れて見えない肌を除く所まで（脛の長さの割合）</summary>
        const float KneeHidden = 0.10f;

        /// <summary>座った布の下に隠れる膝の肌の面を除く。布のすぐ下にあり、曲げた膝の角で布の面から点になって出た</summary>
        static void HideKnees(GameObject her, Transform body, Mesh mesh, Vector3[] v)
        {
            var an = her.GetComponent<Animator>();
            var toWorld = body.localToWorldMatrix;
            var legs = new[]
            {
                (an.GetBoneTransform(HumanBodyBones.LeftLowerLeg).position, an.GetBoneTransform(HumanBodyBones.LeftFoot).position),
                (an.GetBoneTransform(HumanBodyBones.RightLowerLeg).position, an.GetBoneTransform(HumanBodyBones.RightFoot).position),
            };
            System.Func<int, bool> hidden = i =>
            {
                var p = toWorld.MultiplyPoint3x4(v[i]);
                foreach (var (knee, ankle) in legs)
                {
                    var shin = ankle - knee;
                    var t = Vector3.Dot(p - knee, shin) / shin.sqrMagnitude;
                    if (t < KneeHidden && t > -0.5f && (p - knee).magnitude < 0.16f) return true;
                }
                return false;
            };
            var sub = mesh.subMeshCount - 2;
            var tris = mesh.GetTriangles(sub);
            var kept = new List<int>();
            for (var t = 0; t < tris.Length; t += 3)
            {
                if (hidden(tris[t]) && hidden(tris[t + 1]) && hidden(tris[t + 2])) continue;
                kept.Add(tris[t]);
                kept.Add(tris[t + 1]);
                kept.Add(tris[t + 2]);
            }
            mesh.SetTriangles(kept, sub);
        }

        /// <summary>腿・膝・脛の、骨の芯から布の載る面までの半径（m）。脚の太さに布の厚みを足した値</summary>
        const float ThighTop = 0.085f, KneeTop = 0.085f, ShinTop = 0.06f;

        /// <summary>二本の脚のあいだで、布が脚の上の面を結んだ線より沈む深さ（m、あいだの真ん中で）。脚が寄った腿の所では、この 4 割</summary>
        const float LapSag = 0.045f;

        /// <summary>膝より先の二本の脚のあいだで、前へ出るほど布が深く沈む割合（前へ 1 m ごとに沈む m）。膝と膝のあいだの布は脛の方へ垂れる</summary>
        const float FrontSag = 1.2f;

        /// <summary>脚の芯から、布を出しておく隙（m）。布の載る丸の半径に足す。脚が布を突き抜けないように押し出す所まで</summary>
        const float LegClear = 0.008f;

        /// <summary>座面の上の布を、座面の面から浮かせる高さと、座面の縁の外まで浮かせる幅（m）。その外では、外へ 1 m 出るごとに SeatFall m 下がる</summary>
        const float SeatClear = 0.01f, SeatEdge = 0.03f, SeatFall = 2.5f;

        /// <summary>脚の脇の、回り込んだ先で布が垂れる傾き（横へ 1 m 出るごとに下がる m）</summary>
        const float SideFall = 3f;

        /// <summary>
        /// 座った体のスカートの布を、脚の上に載った形へ下ろす。腰より前の布の頂点を、その所での布の載る面より上へ出さない。
        ///
        /// 布の載る面は、腿から膝、膝から足首を結んだ骨の芯のまわりの丸（半径は <see cref="ThighTop"/> など）の上の縁。
        /// - 脚の上では丸の上の縁に沿う。脚の脇では丸に沿って回り込み、その先は下へ垂れる（<see cref="SideFall"/>）。角の立った板にしない
        /// - 二本の脚のあいだでは、二本の上の縁を結んだ線から少し沈む（<see cref="LapSag"/>）
        /// - 膝の先では、脛の上の縁に沿って下がる。布は膝から脛へ垂れる
        ///
        /// waist は頂点のウエストバンドからの下がりを返す。バンドに近い布ほど下ろさず、腰とつないだままにする。バンドとブラウス（0）は動かさない。
        /// 脚より低い所の布（脇に垂れた布や腿の下の布）は動かさない。動かした布の法線は、面の形から出し直す（上へ向け揃えると、白い板に見えた）。
        /// v と n は体のメッシュの中の位置と法線で、書き換える。tris は服の面（前半が表、後半が裏）。下ろした頂点の数を返す
        /// </summary>
        static int LayOnLegs(GameObject her, Transform body, Vector2[] uv, System.Func<int, float> waist, Vector3[] v, Vector3[] n, int[] tris, Vector4 seat)
        {
            var an = her.GetComponent<Animator>();
            System.Func<HumanBodyBones, Vector3> B = b => an.GetBoneTransform(b).position;
            var ahead = her.transform.forward;
            ahead.y = 0f;
            ahead.Normalize();
            var side = Vector3.Cross(Vector3.up, ahead);
            var legs = new[]
            {
                new[] { B(HumanBodyBones.LeftUpperLeg), B(HumanBodyBones.LeftLowerLeg), B(HumanBodyBones.LeftFoot) },
                new[] { B(HumanBodyBones.RightUpperLeg), B(HumanBodyBones.RightLowerLeg), B(HumanBodyBones.RightFoot) },
            };
            var hipAhead = Vector3.Dot(B(HumanBodyBones.Hips), ahead);
            // 二本の膝の前後の位置の、近い方（手前の膝）
            var kneeNear = Mathf.Min(Vector3.Dot(legs[0][1], ahead), Vector3.Dot(legs[1][1], ahead));
            // 前後の位置 f での、一本の脚の骨の芯の高さ（x）・横の位置（y）・布の載る丸の半径（z）
            System.Func<Vector3[], float, Vector3> legAt = (leg, f) =>
            {
                float fh = Vector3.Dot(leg[0], ahead), fk = Vector3.Dot(leg[1], ahead), fa = Vector3.Dot(leg[2], ahead);
                Vector3 p;
                float r;
                if (f <= fk)
                {
                    var t = Mathf.InverseLerp(fh, fk, f);
                    p = Vector3.Lerp(leg[0], leg[1], t);
                    r = Mathf.Lerp(ThighTop, KneeTop, t);
                }
                else
                {
                    var t = Mathf.InverseLerp(fk, fa, f);
                    p = Vector3.Lerp(leg[1], leg[2], t);
                    r = Mathf.Lerp(KneeTop, ShinTop, t);
                }
                return new Vector3(p.y, Vector3.Dot(p, side), r);
            };
            // 一本の脚の丸から、横へ e 離れた所で布が載る高さ
            System.Func<Vector3, float, float> over = (leg, e) =>
                e <= leg.z ? leg.x + Mathf.Sqrt(leg.z * leg.z - e * e) : leg.x - (e - leg.z) * SideFall;
            System.Func<Vector3, float> top = w =>
            {
                var f = Vector3.Dot(w, ahead);
                var a = legAt(legs[0], f);
                var b = legAt(legs[1], f);
                if (a.y > b.y) { var c = a; a = b; b = c; }
                var s = Vector3.Dot(w, side);
                if (s <= a.y) return over(a, a.y - s);
                if (s >= b.y) return over(b, s - b.y);
                // あいだ。二本の上の縁を結ぶ線から沈める。脚が寄った所では浅く、膝より先では前へ出るほど深く
                var t = (s - a.y) / Mathf.Max(b.y - a.y, 1e-4f);
                var gap = Mathf.Lerp(0.4f, 1f, Mathf.Clamp01((b.y - a.y - a.z - b.z) / 0.06f));
                var dip = (LapSag + Mathf.Max(0f, f - kneeNear) * FrontSag) * gap * Mathf.Sin(Mathf.PI * t);
                var bridge = Mathf.Lerp(a.x + a.z, b.x + b.z, t) - dip;
                return Mathf.Max(bridge, over(a, s - a.y), over(b, b.y - s));
            };
            // 座面の上の布は、座面より下へ沈めない。脚のあいだで布を沈めると、座面の前の縁が布から白い点になって出た
            System.Func<Vector3, float> onSeat = w =>
            {
                if (seat.w <= 0f) return float.MinValue;
                var beyond = new Vector2(w.x - seat.x, w.z - seat.z).magnitude - seat.w - SeatEdge;
                return seat.y + SeatClear - Mathf.Max(0f, beyond) * SeatFall;
            };
            var toWorld = body.localToWorldMatrix;
            var toLocal = body.worldToLocalMatrix;
            var weight = new float[v.Length];
            var laid = 0;
            // 座面の上に載る布。腿の下へ回った布まで座面の上へ持ち上げると、二枚の布が重なって折れて見えた
            var above = new bool[v.Length];
            // 動かすのは服の頂点だけ。waist は布の UV から出すので、肌の頂点に当てると脛の肌まで布として動き、足首の上で裂ける
            foreach (var i in new HashSet<int>(tris))
            {
                var down = waist(i);
                if (down <= 0f) continue;
                var w = toWorld.MultiplyPoint3x4(v[i]);
                var f = Vector3.Dot(w, ahead);
                if (f < hipAhead + 0.04f) continue;
                // 腰の近くは少しずつ下ろす
                var k = Mathf.Clamp01((f - hipAhead - 0.04f) / 0.08f) * Mathf.SmoothStep(0f, 1f, down / 0.10f);
                weight[i] = k;
                // 腿の骨の芯より上にある布は、初めから座面より低くても上の布
                above[i] = w.y > Mathf.Min(onSeat(w), Mathf.Min(legAt(legs[0], f).x, legAt(legs[1], f).x) - 0.02f);
                var cap = above[i] ? Mathf.Max(top(w), onSeat(w)) : top(w);
                if (w.y <= cap) continue;
                w.y = Mathf.Lerp(w.y, cap, k);
                v[i] = toLocal.MultiplyPoint3x4(w);
                laid++;
            }

            // 布をならす。布の載る面は脚の丸と、あいだの線と、脇の傾きを継いだ形なので、そのままだと継ぎ目が折れて、膝の先の縁が角張って見えた
            Relax(v, weight, tris, w =>
            {
                var p = toWorld.MultiplyPoint3x4(w);
                foreach (var leg in legs)
                    for (var part = 0; part < 2; part++)
                    {
                        // 腿と脛の芯から、上と前の側だけ、布の載る丸の外に保つ
                        Vector3 from = leg[part], bone = leg[part + 1] - leg[part];
                        var t = Mathf.Clamp01(Vector3.Dot(p - from, bone) / bone.sqrMagnitude);
                        var off = p - from - bone * t;
                        var r = (part == 0 ? Mathf.Lerp(ThighTop, KneeTop, t) : Mathf.Lerp(KneeTop, ShinTop, t)) - 0.002f;
                        if (off.sqrMagnitude >= r * r || off.y + Vector3.Dot(off, ahead) <= 0f) continue;
                        p = from + bone * t + off.normalized * r;
                    }
                return toLocal.MultiplyPoint3x4(p);
            });

            for (var i = 0; i < v.Length; i++)
            {
                if (!above[i]) continue;
                var w = toWorld.MultiplyPoint3x4(v[i]);
                if (w.y >= onSeat(w)) continue;
                w.y = onSeat(w);
                v[i] = toLocal.MultiplyPoint3x4(w);
            }

            // 膝の先で垂れた布の中から脛が前へ出ないよう、脛の前の面より奥にある布を前へ出す。前へだけ動かす
            // （脚の丸の外へ四方へ押し出すと、布の面が裏返って穴が開き、脚の肌が覗いた）
            for (var i = 0; i < v.Length; i++)
            {
                if (weight[i] <= 0f) continue;
                var w = toWorld.MultiplyPoint3x4(v[i]);
                var moved = false;
                foreach (var leg in legs)
                {
                    var knee = leg[1];
                    var ankle = leg[2];
                    // 立った脛（曲げた脚）だけ。前へ伸ばした脚の脛には、布が上から載っている
                    if ((knee.y - ankle.y) < 0.9f * Vector3.Distance(knee, ankle)) continue;
                    if (w.y > knee.y || w.y < ankle.y) continue;
                    // その高さでの脛の芯
                    var t = Mathf.InverseLerp(knee.y, ankle.y, w.y);
                    var core = Vector3.Lerp(knee, ankle, t);
                    var r = Mathf.Lerp(KneeTop, ShinTop, t) + LegClear;
                    var off = w - core;
                    var across = Vector3.Dot(off, side);
                    var fore = Vector3.Dot(off, ahead);
                    if (Mathf.Abs(across) >= r || fore >= r || fore < -r * 0.5f) continue;
                    // 脛の丸の前の縁まで出す（横へずれている所は丸の縁の前後の深さまで）
                    var want = Mathf.Sqrt(r * r - across * across);
                    if (fore >= want) continue;
                    w += ahead * ((want - fore) * weight[i]);
                    moved = true;
                }
                if (!moved) continue;
                v[i] = toLocal.MultiplyPoint3x4(w);
            }

            // 法線を面の形から出し直す。表と裏の組ごとに、同じ所にある頂点（布の絵の継ぎ目で分かれた頂点）はまとめて滑らかにする
            var half = tris.Length / 2;
            System.Func<Vector3, Vector3Int> key = p => new Vector3Int(Mathf.RoundToInt(p.x * 2000f), Mathf.RoundToInt(p.y * 2000f), Mathf.RoundToInt(p.z * 2000f));
            foreach (var range in new[] { new Vector2Int(0, half), new Vector2Int(half, tris.Length) })
            {
                var sum = new Dictionary<Vector3Int, Vector3>();
                var used = new HashSet<int>();
                for (var t = range.x; t + 2 < range.y; t += 3)
                {
                    int i0 = tris[t], i1 = tris[t + 1], i2 = tris[t + 2];
                    var face = Vector3.Cross(v[i1] - v[i0], v[i2] - v[i0]);
                    foreach (var i in new[] { i0, i1, i2 })
                    {
                        if (weight[i] <= 0f) continue;
                        used.Add(i);
                        var kk = key(v[i]);
                        Vector3 acc;
                        sum.TryGetValue(kk, out acc);
                        sum[kk] = acc + face;
                    }
                }
                // 面の巻きの向きと法線の向きの取り決めは、元の法線と比べて決める（組ごとに一つ）
                var agree = 0f;
                foreach (var i in used)
                {
                    Vector3 acc;
                    if (sum.TryGetValue(key(v[i]), out acc) && acc.sqrMagnitude > 1e-12f) agree += Vector3.Dot(acc.normalized, n[i]);
                }
                var sign = agree >= 0f ? 1f : -1f;
                foreach (var i in used)
                {
                    Vector3 acc;
                    if (!sum.TryGetValue(key(v[i]), out acc) || acc.sqrMagnitude < 1e-12f) continue;
                    n[i] = Vector3.Slerp(n[i], acc.normalized * sign, weight[i]).normalized;
                }
            }
            return laid;
        }

        /// <summary>
        /// 布の頂点を、となりの頂点の平均へ少しずつ寄せてならす。同じ所の頂点はまとめて動かす。縁の頂点は縁のとなりとだけ平均する（裾が縮まない）。
        /// weight は頂点ごとの動かす割合、keep は動かした後の位置を直す関数
        /// </summary>
        static void Relax(Vector3[] v, float[] weight, int[] tris, System.Func<Vector3, Vector3> keep)
        {
            const int passes = 14;
            System.Func<Vector3, Vector3Int> key = p => Vector3Int.RoundToInt(p * 5000f);
            var half = tris.Length / 2;
            foreach (var from in new[] { 0, half })
            {
                var id = new Dictionary<Vector3Int, int>();
                var node = new Dictionary<int, int>();
                var pos = new List<Vector3>();
                var wt = new List<float>();
                var edges = new Dictionary<long, int>();
                for (var t = from; t < from + half; t++)
                {
                    var i = tris[t];
                    if (node.ContainsKey(i)) continue;
                    int o;
                    if (!id.TryGetValue(key(v[i]), out o)) { id[key(v[i])] = o = pos.Count; pos.Add(v[i]); wt.Add(weight[i]); }
                    node[i] = o;
                }
                for (var t = from; t < from + half; t += 3)
                    for (var e = 0; e < 3; e++)
                    {
                        int a = node[tris[t + e]], b = node[tris[t + (e + 1) % 3]];
                        if (a == b) continue;
                        var k = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                        int c;
                        edges.TryGetValue(k, out c);
                        edges[k] = c + 1;
                    }
                var near = new List<int>[pos.Count];
                var rim = new List<int>[pos.Count];
                foreach (var kv in edges)
                {
                    int a = (int)(kv.Key >> 32), b = (int)(kv.Key & 0xffffffff);
                    (near[a] ?? (near[a] = new List<int>())).Add(b);
                    (near[b] ?? (near[b] = new List<int>())).Add(a);
                    if (kv.Value != 1) continue;
                    (rim[a] ?? (rim[a] = new List<int>())).Add(b);
                    (rim[b] ?? (rim[b] = new List<int>())).Add(a);
                }
                for (var pass = 0; pass < passes; pass++)
                {
                    var next = pos.ToArray();
                    for (var i = 0; i < next.Length; i++)
                    {
                        var around = rim[i] ?? near[i];
                        if (wt[i] <= 0f || around == null) continue;
                        var sum = Vector3.zero;
                        foreach (var j in around) sum += pos[j];
                        next[i] = keep(Vector3.Lerp(pos[i], sum / around.Count, 0.5f * wt[i]));
                    }
                    for (var i = 0; i < next.Length; i++) pos[i] = next[i];
                }
                foreach (var kv in node) if (weight[kv.Key] > 0f) v[kv.Key] = pos[kv.Value];
            }
        }

        /// <summary>
        /// 白い鉄のビストロの椅子（座面 0.45 m、丸く肘掛けは無い）に座った形。値は椅子の足元から見た位置で、+z が体の前。
        /// 腿は座面に乗せ、両脚を揃えて斜め前へ流し、サンダルをテラスに置く。手は腿の上。
        /// 座った目から見ると、足首が自分の膝の線を越えて見えるのは目から 0.65 m ほどより先。膝の真下や少し前の足は、膝と裾の向こうに隠れる。
        /// 裾はくるぶしの少し上まで脛を覆う（<see cref="HostHem"/>）。下を向くと、膝の上の紺のスカートと両手、その先に足首とサンダルが見える
        /// mirror なら左右を入れ替える（片割れの模型は根の x を裏返してあり、左の骨が世界の右に来る）
        /// </summary>
        static BodyPoser.Sit HostSit(Transform chair, bool mirror)
        {
            var sx = mirror ? -1f : 1f;
            // 裏返した模型は手の左右の巻きも逆になるので、手のひらの向き（BodyPoser が指の並びから出す）も上下が入れ替わる
            var palmY = mirror ? 1f : -1f;
            System.Func<float, float, float, Vector3> P = (x, y, z) => chair.TransformPoint(new Vector3(x * sx, y, z));
            System.Func<float, float, float, Vector3> D = (x, y, z) => chair.TransformDirection(new Vector3(x * sx, y, z));
            return new BodyPoser.Sit
            {
                hips = P(0f, 0.53f, -0.03f),
                pelvis = 0f,
                // 背は少し前へ倒す（膝の上へ目が出て、膝の向こうの足が見える。頭は立てたまま）
                lean = 14f,
                headKeep = 1f,
                // 両脚を揃えて斜めに流す（模型の +x。裏返した片割れでは体の左、卓の脇の空いたテラスの側）。足の向きと倒しは SitHost が決める。
                // 膝より奥や真下の足は、見下ろしても膝と裾の向こうに隠れる。前へ出しすぎると膝が伸びて腿が座面より低くなり、座面が布を突き抜ける
                ankleL = P(0.16f, 0.1f, 0.64f),
                ankleR = P(0.36f, 0.1f, 0.605f),
                kneePoleL = P(0f, 0.9f, 1.2f),
                kneePoleR = P(0.2f, 0.9f, 1.2f),
                footPoint = 0f,
                // 手の初めの形。この後で RestHands が腿の上に置き直す
                wristL = P(-0.14f, 0.61f, 0.13f),
                wristR = P(0.14f, 0.61f, 0.13f),
                elbowPoleL = P(-0.45f, 0.62f, -0.2f),
                elbowPoleR = P(0.45f, 0.62f, -0.2f),
                fingersL = D(0.1f, -0.35f, 1f),
                palmL = D(0f, palmY, 0f),
                fingersR = D(-0.1f, -0.35f, 1f),
                palmR = D(0f, palmY, 0f),
            };
        }

        // ---- 女性 -----------------------------------------------------------------------

        /// <summary>筒を持つ左腕と指。親から順。主の目から見える側（女性は西を向き、主は南東にいる）の手に持たせ、水の弧が体の陰に隠れないようにする</summary>
        static readonly HumanBodyBones[] GripBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
        };

        /// <summary>水を撒く女性（過去の主人公）の人。黒い髪、黒子は口元の左、白いワンピースに羽織ったオリーブ色のシャツ（<see cref="RocketboxDress"/> と <see cref="RocketboxOverShirt"/>）</summary>
        public static readonly RocketboxPerson WomanPerson = RocketboxPerson.Face14Hair14MadeDress;

        /// <summary>
        /// 女性の模型。服のメッシュがまだ無ければ先に組む（服の絵はメッシュの UV から描くので、描く前に要る）。
        /// 上着は着ない（シナリオ設計書 1 節「片割れの記憶の中の主人公（過去）は、上着を着る人ではない」）
        /// </summary>
        static GameObject WomanModel(Transform parent)
        {
            if (AssetDatabase.LoadAssetAtPath<Mesh>(WomanPerson.CompositeMesh) == null) Debug.Log(RocketboxCompose.BuildMesh(WomanPerson));
            var her = BuildRocketboxProtagonist.Build(parent, false, WomanPerson);
            var jacket = her.transform.Find("Jacket");
            if (jacket != null) Object.DestroyImmediate(jacket.gameObject);
            return her;
        }

        /// <summary>
        /// 水を撒く女性（過去の主人公）。場面 4 の記憶の人と同じ作り（<see cref="PersonMotion"/> が骨で動かし、<see cref="Mover"/> が線を運ぶ）。
        /// 左手に筒を持った形（<see cref="GripBones"/>）を据え、歩き出したら解く（letsGo）。主を見るときは首と頭を主の目へ向ける
        /// </summary>
        static Transform Woman(Transform memory, out Transform hand, out Transform jaw, StringBuilder note)
        {
            var root = new GameObject("Woman").transform;
            root.SetParent(memory, false);
            root.position = WomanAt;
            root.rotation = Quaternion.Euler(0f, FlowerYaw, 0f);
            var her = WomanModel(root);
            her.name = "Figure";
            her.transform.localPosition = Vector3.zero;
            her.transform.localRotation = Quaternion.identity;
            var an = her.GetComponent<Animator>();
            an.runtimeAnimatorController = null;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.updateWhenOffscreen = true;
                if (smr.sharedMesh == null || smr.sharedMesh.subMeshCount < 5) continue;
                var mats = smr.sharedMaterials;
                mats[mats.Length - 1] = FilledDress(mats[mats.Length - 1], WomanDressPath, WomanDressFill);
                smr.sharedMaterials = mats;
            }

            var idle = BuildDiveCast.Clip(true, "Idle");
            var walk = BuildDiveCast.Clip(true, "Walk");
            var run = BuildDiveCast.Clip(true, "Run");
            var neck = an.GetBoneTransform(HumanBodyBones.Neck);
            var headBone = an.GetBoneTransform(HumanBodyBones.Head);
            var headAim = headBone != null ? Quaternion.Inverse(headBone.rotation) * her.transform.forward : Vector3.forward;
            var motion = root.gameObject.AddComponent<PersonMotion>();

            // 歩幅を測る（筒を持つ手の形は入れずに）
            RigWoman(motion, an, her.transform, idle, walk, run, Vector3.zero, null, new Transform[0], new Quaternion[0]);
            var feet = new[] { an.GetBoneTransform(HumanBodyBones.LeftFoot), an.GetBoneTransform(HumanBodyBones.RightFoot) };
            var strides = new float[PersonMotion.Reaches.Length];
            for (var i = 0; i < strides.Length; i++)
                strides[i] = BuildDive.FigureStride(root, her, motion, idle, walk, PersonMotion.Reaches[i], feet);

            // 床に下ろす。立ちの動きの頭の一こまで、皮のいちばん低い所が根の高さに来るように
            idle.SampleAnimation(her, 0f);
            var drop = -Lowest(root, her);
            var held = new List<Transform>();
            foreach (var b in GripBones) held.Add(an.GetBoneTransform(b));
            var holds = GripHolds(idle);
            RigWoman(motion, an, her.transform, idle, walk, run, new Vector3(0f, drop, 0f), strides, held.ToArray(), holds);
            var mso = new SerializedObject(motion);
            mso.FindProperty("letsGo").boolValue = true;
            mso.FindProperty("attends").boolValue = true;
            mso.FindProperty("neck").objectReferenceValue = neck;
            mso.FindProperty("head").objectReferenceValue = headBone;
            mso.FindProperty("headAim").vector3Value = headAim.normalized;
            mso.ApplyModifiedPropertiesWithoutUndo();
            // 縁の光の灯り（女性だけを照らす描画の層）を受ける
            foreach (var r in her.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= RimLayer;
            her.transform.localPosition = new Vector3(0f, drop, 0f);
            motion.Still();
            // 場面 10 でもう一度見る時に、ほほえませる
            FaceRig(motion, an, note);
            her.AddComponent<LongSkirt>();

            // 歩く線。水を撒く所から芝を横切ってテラスの段の北へ、段を上がって卓の方へ。向きは人の動きが歩く向きへ回す
            var mover = root.gameObject.AddComponent<Mover>();
            var first = Vector3.Distance(Flat(WomanAt), Flat(WalkBend)) / WalkSpeed;
            var second = Vector3.Distance(Flat(WalkBend), Flat(WalkEnd)) / WalkSpeed;
            var vso = new SerializedObject(mover);
            vso.FindProperty("from").vector3Value = WomanAt;
            vso.FindProperty("to").vector3Value = WalkBend;
            vso.FindProperty("at").floatValue = WalkAt;
            vso.FindProperty("span").floatValue = first;
            vso.FindProperty("ease").boolValue = true;
            vso.FindProperty("ground").boolValue = true;
            vso.FindProperty("cue").intValue = -1;
            vso.FindProperty("next").vector3Value = WalkEnd;
            vso.FindProperty("nextAt").floatValue = WalkAt + first;
            vso.FindProperty("nextSpan").floatValue = second;
            vso.FindProperty("nextCue").intValue = -1;
            vso.FindProperty("turns").boolValue = false;
            vso.ApplyModifiedPropertiesWithoutUndo();

            hand = an.GetBoneTransform(HumanBodyBones.LeftHand);
            jaw = FindDeep(her.transform, "Bip01 MJaw");
            note.AppendFormat("女性: 歩幅 {0}、床へ {1:0.000} m、歩く {2:0.0}+{3:0.0} 秒、口の骨 {4}", string.Join("/", System.Array.ConvertAll(strides, s => s.ToString("0.00"))),
                drop, first, second, jaw != null ? jaw.name : "無し").AppendLine();
            return root;
        }

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0f, v.z); }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>模型の皮のいちばん低い所の、根から見た高さ</summary>
        static float Lowest(Transform root, GameObject model)
        {
            var low = float.MaxValue;
            var mesh = new Mesh();
            try
            {
                foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    smr.BakeMesh(mesh, true);
                    var m = smr.transform.localToWorldMatrix;
                    foreach (var v in mesh.vertices) low = Mathf.Min(low, root.InverseTransformPoint(m.MultiplyPoint3x4(v)).y);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
            return low == float.MaxValue ? 0f : low;
        }

        /// <summary>PersonMotion の中身を書く（<c>BuildDive.RigFigure</c> と同じ並び）</summary>
        static void RigWoman(PersonMotion motion, Animator an, Transform body, AnimationClip idle, AnimationClip walk, AnimationClip run,
            Vector3 seat, float[] strides, Transform[] held, Quaternion[] holds)
        {
            var so = new SerializedObject(motion);
            so.FindProperty("animator").objectReferenceValue = an;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("idle").objectReferenceValue = idle;
            so.FindProperty("walk").objectReferenceValue = walk;
            so.FindProperty("run").objectReferenceValue = run;
            so.FindProperty("seated").boolValue = false;
            so.FindProperty("seat").vector3Value = seat;
            var st = so.FindProperty("strides");
            var all = strides ?? new float[0];
            st.arraySize = all.Length;
            for (var i = 0; i < all.Length; i++) st.GetArrayElementAtIndex(i).floatValue = all[i];
            so.FindProperty("runStride").floatValue = 2.4f;
            so.FindProperty("lag").floatValue = 0.35f;
            so.FindProperty("sized").arraySize = 0;
            so.FindProperty("sizes").arraySize = 0;
            so.FindProperty("bent").arraySize = 0;
            so.FindProperty("bends").arraySize = 0;
            var h = so.FindProperty("held");
            h.arraySize = held.Length;
            for (var i = 0; i < held.Length; i++) h.GetArrayElementAtIndex(i).objectReferenceValue = held[i];
            var q = so.FindProperty("holds");
            q.arraySize = holds.Length;
            for (var i = 0; i < holds.Length; i++) q.GetArrayElementAtIndex(i).quaternionValue = holds[i];
            so.FindProperty("feet").arraySize = 0;
            so.FindProperty("ankles").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 筒を持つ左腕の形。模型の写しを原点に +z 向きで立たせ、立ちの動きの頭の一こまから、左の手首を腰の前へ出して
        /// 指を前の少し下へ、手のひらを内へ向け、指を握る。骨ごとに、模型の根から見た向きとして取る
        /// </summary>
        static Quaternion[] GripHolds(AnimationClip idle)
        {
            var scratch = WomanModel(null);
            scratch.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                scratch.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var an = scratch.GetComponent<Animator>();
                an.runtimeAnimatorController = null;
                BodyPoser.Stand(an, idle);
                BodyPoser.Arm(an, true, new Vector3(-0.15f, 1.07f, 0.34f), new Vector3(-0.45f, 1.05f, -0.25f),
                    new Vector3(-0.05f, -0.35f, 1f), new Vector3(1f, 0.1f, 0f));
                BodyPoser.Grip(an, true, 0.85f);
                var inverse = Quaternion.Inverse(scratch.transform.rotation);
                var all = new Quaternion[GripBones.Length];
                for (var i = 0; i < GripBones.Length; i++)
                {
                    var b = an.GetBoneTransform(GripBones[i]);
                    all[i] = b != null ? inverse * b.rotation : Quaternion.identity;
                }
                return all;
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }

        // ---- 逆光 -----------------------------------------------------------------------

        /// <summary>縁の光の灯りだけが照らす描画の層（Rendering Layer の 6 番）。女性のレンダラーにだけ付ける</summary>
        public const uint RimLayer = 1u << 6;

        /// <summary>
        /// 女性の逆光の灯り。女性の後ろの左右に置く縁の光の二つ（暖色、女性だけを照らす）と、寄ってくると口元だけを照らす灯り。
        /// 置き場は演出（GardenMemoryDirector.Shadow）が毎フレーム女性と主の目から決める。影は落とさない
        /// </summary>
        static void Backlight(Transform woman, out Light[] rims, out Light mouth)
        {
            rims = new Light[2];
            for (var i = 0; i < rims.Length; i++)
            {
                var go = new GameObject(i == 0 ? "RimLeft" : "RimRight");
                go.transform.SetParent(woman, false);
                var l = go.AddComponent<Light>();
                l.type = LightType.Spot;
                l.color = new Color(1f, 0.62f, 0.32f);
                l.range = 3f;
                l.spotAngle = 70f;
                l.innerSpotAngle = 40f;
                l.intensity = 7f;
                l.shadows = LightShadows.None;
                Only(l, RimLayer);
                rims[i] = l;
            }
            var m = new GameObject("MouthLight");
            m.transform.SetParent(woman, false);
            mouth = m.AddComponent<Light>();
            mouth.type = LightType.Spot;
            // 夕日の照り返しの橙。白に近い色では顔の下半分だけが白く浮いた
            mouth.color = new Color(1f, 0.60f, 0.32f);
            mouth.range = 2f;
            mouth.spotAngle = 20f;
            mouth.innerSpotAngle = 8f;
            mouth.intensity = 0f;
            mouth.enabled = false;
            mouth.shadows = LightShadows.None;
            Only(mouth, RimLayer);
        }

        /// <summary>
        /// 灯りが照らす相手を、描画の層 layer のレンダラーだけに絞る。
        /// URP が読むのは追加の値（UniversalAdditionalLightData）の層で、Light.renderingLayerMask だけを書くと既定の層のまま全部を照らす
        /// </summary>
        internal static void Only(Light light, uint layer)
        {
            UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(light).renderingLayers = layer;
            light.renderingLayerMask = (int)layer;
        }

        /// <summary>女性の足音の音源。女性の根の足元の 3D の単発</summary>
        static AudioSource WomanFootsteps(Transform woman)
        {
            var go = new GameObject("Steps");
            go.transform.SetParent(woman, false);
            go.transform.localPosition = new Vector3(0f, 0.05f, 0f);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = false;
            a.volume = 0.35f;
            a.spatialBlend = 1f;
            a.rolloffMode = AudioRolloffMode.Logarithmic;
            a.minDistance = 1.5f;
            a.maxDistance = 20f;
            a.dopplerLevel = 0f;
            return a;
        }

        // ---- お茶の支度 -------------------------------------------------------------------

        /// <summary>盆を置く、卓の中心から見た向き（度。卓の東から北回り）と隔たり（m）。主の椅子（80 度）の寄りの、目から見えやすい西の側</summary>
        const float TeaDeg = 108f, TeaReach = 0.26f;

        /// <summary>
        /// パラソルの卓の主に近い縁に、お茶の支度の盆を出す。ティーコジーを掛けたティーポットと、受け皿に伏せた二客のカップ。
        /// 場面 6 の物の入れ物の下に置くので夕方だけ出る。当たりは入れない。三つのマテリアルで、ポリゴン数は 300 ほど
        /// </summary>
        static void Tea(Transform memory)
        {
            var root = new GameObject("Tea").transform;
            root.SetParent(memory, false);
            var a = TeaDeg * Mathf.Deg2Rad;
            var centre = TableAt + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * TeaReach + Vector3.up * TableTopY;
            // 盆の長い辺を、卓の縁に沿わせる
            var along = Quaternion.Euler(0f, 90f - TeaDeg, 0f);
            System.Func<float, float, float, Vector3> P = (x, y, z) => centre + along * new Vector3(x, y, z);

            var tray = new Bank { Texel = 0.5f };
            tray.Box(P(0f, 0.006f, 0f), new Vector3(0.40f, 0.012f, 0.28f), along);
            foreach (var sx in new[] { -1f, 1f })
                tray.Box(P(sx * 0.195f, 0.022f, 0f), new Vector3(0.012f, 0.032f, 0.28f), along);
            foreach (var sz in new[] { -1f, 1f })
                tray.Box(P(0f, 0.022f, sz * 0.135f), new Vector3(0.40f, 0.032f, 0.012f), along);
            Emit(root, "TeaTray", tray, Paint("GardenTeaTray", new Color(0.40f, 0.25f, 0.15f), 0.35f), false);

            // ティーポットに掛けたティーコジー（毛糸の覆い）。丸い肩と、天辺の房
            var cosy = new Bank { Texel = 0.5f };
            var pot = P(-0.09f, 0.012f, 0.0f);
            Prism(cosy, pot, 0.085f, 0.09f, 10, 0.08f);
            Prism(cosy, pot + Vector3.up * 0.09f, 0.08f, 0.035f, 10, 0.055f);
            Prism(cosy, pot + Vector3.up * 0.125f, 0.055f, 0.02f, 10, 0.02f);
            Prism(cosy, pot + Vector3.up * 0.145f, 0.018f, 0.02f, 6, 0.012f);
            Emit(root, "TeaCosy", cosy, Paint("GardenTeaCosy", new Color(0.66f, 0.38f, 0.36f), 0.05f), false);

            // 白い陶器。コジーから覗く注ぎ口と取っ手、受け皿に伏せた二客のカップ
            var china = new Bank { Texel = 0.5f };
            var spoutFrom = pot + along * new Vector3(0.07f, 0.05f, 0f);
            var spoutTo = pot + along * new Vector3(0.14f, 0.095f, 0f);
            Beam(china, spoutFrom, spoutTo, 0.018f, 0.018f);
            china.Box(pot + along * new Vector3(-0.09f, 0.06f, 0f), new Vector3(0.012f, 0.05f, 0.03f), along);
            foreach (var z in new[] { -0.065f, 0.065f })
            {
                var at = P(0.09f, 0.012f, z);
                Prism(china, at, 0.06f, 0.008f, 12, 0.065f);
                // 伏せたカップ。口が下で、底（小さい方）が上
                Prism(china, at + Vector3.up * 0.008f, 0.042f, 0.05f, 12, 0.03f);
            }
            Emit(root, "TeaChina", china, Paint("GardenTeaChina", new Color(0.93f, 0.91f, 0.87f), 0.6f), false);
        }

        /// <summary>卓の天板の上の面の、テラスの上面からの高さ（BuildVillageGarden の Parasol の天板）</summary>
        const float TableTopY = 0.715f;

        // ---- ホース ---------------------------------------------------------------------

        /// <summary>
        /// ホースと筒と水の弧。筒は左手の骨の所へ据え（<see cref="GardenHose"/>）、水の弧の粒と水の音と止める音を筒の子に置く。
        /// 線は西の花の縁の奥から芝を這って足元へ来て、手元へ上がる
        /// </summary>
        static GardenHose Hose(Transform memory, Transform hand, Transform woman, out ParticleSystem spray, out AudioSource water, out AudioSource stop)
        {
            var go = new GameObject("Hose");
            go.transform.SetParent(memory, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = 0.034f;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.generateLightingData = true;
            line.shadowCastingMode = ShadowCastingMode.On;
            line.sharedMaterial = Paint("GardenHose", new Color(0.12f, 0.27f, 0.13f), 0.45f);

            // 筒（引き金のある散水ノズル）。+z が水の出る向き
            var nozzle = new GameObject("Nozzle").transform;
            nozzle.SetParent(memory, false);
            var body = Paint("GardenNozzle", new Color(0.20f, 0.46f, 0.22f), 0.35f);
            var metal = Paint("GardenNozzleMetal", new Color(0.62f, 0.60f, 0.55f), 0.55f);
            Part(nozzle, "Barrel", new Vector3(0f, 0f, 0.035f), new Vector3(0.030f, 0.034f, 0.13f), Quaternion.identity, body);
            Part(nozzle, "Head", new Vector3(0f, 0f, 0.108f), new Vector3(0.038f, 0.038f, 0.024f), Quaternion.identity, metal);
            Part(nozzle, "Grip", new Vector3(0f, -0.055f, -0.005f), new Vector3(0.026f, 0.085f, 0.03f), Quaternion.Euler(-14f, 0f, 0f), body);

            // 手の中に置く。持った形（人の動きの据えた形）の手の、指の側の少し先
            var motion = woman.GetComponent<PersonMotion>();
            if (motion != null) motion.Still();
            var an = woman.GetComponentInChildren<Animator>();
            var fingers = an != null ? BodyPoser.FingerDir(an, true) : woman.forward;
            var palm = an != null ? BodyPoser.PalmDir(an, true) : woman.right;
            var holdAt = hand.position + fingers * 0.055f + palm * 0.025f;
            var aim = woman.forward;
            aim.y = -0.25f;
            nozzle.SetPositionAndRotation(holdAt, Quaternion.LookRotation(aim.normalized, Vector3.up));

            var hose = go.AddComponent<GardenHose>();
            var so = new SerializedObject(hose);
            so.FindProperty("line").objectReferenceValue = line;
            so.FindProperty("nozzle").objectReferenceValue = nozzle;
            so.FindProperty("hand").objectReferenceValue = hand;
            so.FindProperty("grip").vector3Value = hand.InverseTransformPoint(nozzle.position);
            so.FindProperty("gripTurn").quaternionValue = Quaternion.Inverse(hand.rotation) * nozzle.rotation;
            so.FindProperty("source").vector3Value = HoseSource;
            var run = so.FindProperty("run");
            run.arraySize = HoseRun.Length;
            for (var i = 0; i < HoseRun.Length; i++) run.GetArrayElementAtIndex(i).vector3Value = HoseRun[i];
            // 手を離したら、足元の南東の芝に横倒しで置く
            so.FindProperty("dropAt").vector3Value = WomanAt + new Vector3(0.28f, 0.03f, -0.30f);
            so.FindProperty("dropTurn").quaternionValue = Quaternion.Euler(0f, 205f, 84f);
            so.ApplyModifiedPropertiesWithoutUndo();
            hose.Refresh();

            spray = Spray(nozzle);
            water = nozzle.gameObject.AddComponent<AudioSource>();
            water.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(HoseClipPath);
            water.playOnAwake = false;
            water.loop = true;
            water.volume = 0f;
            water.spatialBlend = 1f;
            water.rolloffMode = AudioRolloffMode.Logarithmic;
            water.minDistance = 1.5f;
            water.maxDistance = 25f;
            water.dopplerLevel = 0f;
            var stopGo = new GameObject("Stop");
            stopGo.transform.SetParent(nozzle, false);
            stop = stopGo.AddComponent<AudioSource>();
            stop.clip = AssetDatabase.LoadAssetAtPath<AudioClip>(HoseStopClipPath);
            stop.playOnAwake = false;
            stop.loop = false;
            stop.volume = 0.8f;
            stop.spatialBlend = 1f;
            stop.rolloffMode = AudioRolloffMode.Logarithmic;
            stop.minDistance = 1.5f;
            stop.maxDistance = 25f;
            stop.dopplerLevel = 0f;
            return hose;
        }

        static void Part(Transform parent, string name, Vector3 at, Vector3 size, Quaternion turn, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            go.transform.localRotation = turn;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        }

        /// <summary>
        /// 水の弧。筒の先から少し上向きに出た粒が落ちて弧を描く。夕日に光る程度の、暖かい白の足し算の粒。
        /// 粗い画面（中 320×180）で消えないよう、粒は細かくしすぎない
        /// </summary>
        static ParticleSystem Spray(Transform nozzle)
        {
            var go = new GameObject("Spray");
            go.transform.SetParent(nozzle, false);
            go.transform.localPosition = new Vector3(0f, 0f, 0.12f);
            go.transform.localRotation = Quaternion.Euler(-24f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.playOnAwake = false;
            main.loop = true;
            main.duration = 1f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 0.75f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.5f, 2.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.88f, 0.66f, 1f), new Color(1f, 0.97f, 0.9f, 0.7f));
            main.gravityModifier = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            var emission = ps.emission;
            emission.rateOverTime = 300f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 5f;
            shape.radius = 0.006f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(1f, 1.4f)));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = SprayMat();
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        static Material SprayMat()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SprayMatPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                m.name = "GardenSpray";
                AssetDatabase.CreateAsset(m, SprayMatPath);
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(PuffPath);
            if (tex != null) m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(1.2f, 1.1f, 0.95f, 1f));
            m.SetFloat("_Surface", 1f);
            // 加算（2）。0（アルファ）のままだと、URP が取り込みのたびに _DstBlend を 10 へ書き戻す
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ---- 画面 -----------------------------------------------------------------------

        /// <summary>
        /// Hud に、記憶の中の見え方を足す。角の白い膜（場面 4 と同じ形と濃さ）と、右上の見出し（端末と同じ緑）。
        /// 膜はいちばん先に並べて字の下に敷く。場面 9 では膜は伏せ、見出しは空
        /// </summary>
        static TMP_Text Screen6()
        {
            var hud = Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            if (hud == null) { Debug.LogWarning("Hud が無い。見出しと膜を足せない"); return null; }
            var font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(BuildDive.FontPath);
            // 組み直す時は前の膜と見出しを置き替える（Hud ごと作り直す村の組み立てでは、前の物は無い）
            foreach (var old in new[] { "Haze", "Caption" })
            {
                var had = hud.transform.Find(old);
                if (had != null) Object.DestroyImmediate(had.gameObject);
            }

            var haze = new GameObject("Haze", typeof(RectTransform), typeof(CanvasRenderer), typeof(ScreenHaze));
            haze.transform.SetParent(hud.transform, false);
            haze.transform.SetSiblingIndex(0);
            var rect = haze.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = Vector2.zero;
            var view = haze.GetComponent<ScreenHaze>();
            var hso = new SerializedObject(view);
            hso.FindProperty("from").floatValue = BuildDive.HazeFrom;
            hso.FindProperty("upto").floatValue = BuildDive.HazeUpto;
            hso.FindProperty("corner").floatValue = BuildDive.HazeDepth;
            hso.FindProperty("amount").floatValue = 0f;
            hso.ApplyModifiedPropertiesWithoutUndo();
            haze.SetActive(false);

            var go = new GameObject("Caption", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            go.transform.SetParent(hud.transform, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = 22f;
            text.color = BuildDive.Terminal;
            text.alignment = TextAlignmentOptions.TopRight;
            text.text = "";
            var cr = text.rectTransform;
            cr.anchorMin = Vector2.one;
            cr.anchorMax = Vector2.one;
            cr.pivot = Vector2.one;
            cr.anchoredPosition = new Vector2(-24f, -24f);
            cr.sizeDelta = new Vector2(640f, 40f);

            var so = new SerializedObject(hud);
            so.FindProperty("hazeLayer").objectReferenceValue = view;
            so.ApplyModifiedPropertiesWithoutUndo();
            return text;
        }
    }
}
