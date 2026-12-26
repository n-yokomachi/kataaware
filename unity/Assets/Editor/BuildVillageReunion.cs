using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 9 の終わりと場面 10（対面）の物を村に置く（シナリオ設計書 12 節）。村の組み立て（<c>HalfAware/Build the village</c>）の終わりに呼ぶ。
    ///
    /// - <c>Village/Reunion</c>（伏せて置く）: 片割れ（<c>Twin</c>）、裏口の戸の音（<c>DoorSound</c>）、片割れの顔を起こす灯り（<c>FaceLight</c>、片割れの子）、
    ///   名を呼ばれてから手を取るまでの進行（<c>Family</c>、<see cref="FamilyDirector"/>）と、その物（BuildVillageFamily）
    /// - <c>Village/ReunionDirector</c>: 進行（<see cref="ReunionDirector"/>）。場面 6 では何もしない。暗転の後はエンディング（<c>Ending</c>、別の場面）を読む
    ///
    /// 並び（世界の値。+x が東、+z が北）:
    /// - 卓の前（場面 10 の頭）は、テラスの西の縁、煉瓦の小路から上がった所（<see cref="ReunionHead"/>）。卓を正面に見て、その奥の右に裏口
    /// - 片割れは裏口の戸口の奥の暗がり（<see cref="TwinInside"/>、戸の板の回る所の外）で待ち、戸が開くと戸口の外（<see cref="TwinOut"/>）へ出てくる
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>場面 10 の物の入れ物と、進行の名</summary>
        public const string ReunionName = "Reunion";
        public const string ReunionDirectorName = "ReunionDirector";

        /// <summary>
        /// 場面 10 の頭の足元。テーブルの脇、場面 6 で主が座っていた椅子（北の一脚）の東。セーブを思い出した時とデバッグの一覧から入った時にここに立たせる。
        /// ふだんはテーブルを調べた所（椅子の脇から狙える所）から続くので、片割れの立ち止まる所と歩み寄る道はプレイヤーのいる所から決める
        /// </summary>
        public static readonly Vector3 ReunionHead = new Vector3(-0.95f, TerraceTopY + StandLift, 17.95f);

        /// <summary>目を向ける裏口の点（戸口の真ん中の高さ）</summary>
        public static readonly Vector3 DoorLook = new Vector3(BackDoorX, 1.2f, HouseRear);

        /// <summary>
        /// Player の足元を床から浮かせる高さ。組み立ての置き場（<c>Rig</c> の ArriveAt の 0.06 m 上）と同じ。
        /// 当たりの肌の厚みのぶん、立った Player の根は床より少し上に落ち着く。テラスの敷石には当たりがある（<c>Garden/Bounds/TerraceFloor</c>）
        /// </summary>
        const float StandLift = 0.06f;

        /// <summary>頬に触れる時の、片割れの足元（テラスの上面）から見たプレイヤーの目の高さ。二人ともテラスの敷石の上に立つ</summary>
        const float TouchEyeAbove = 1.6f + StandLift;

        /// <summary>そこでの体の向き。裏口を向く</summary>
        public static float ReunionHeadYaw
        {
            get { var d = DoorLook - ReunionHead; return Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg; }
        }

        /// <summary>片割れが卓を回り込む時に避ける、卓と椅子の広がり（卓の当たり 1.9 m 角に、Player の太さ 0.3 m と余り）。x の小・大、z の小・大</summary>
        static Vector4 TableBox
        {
            get { return new Vector4(TableAt.x - 1.4f, TableAt.x + 1.4f, TableAt.z - 1.4f, TableAt.z + 1.4f); }
        }

        /// <summary>片割れが戸の開く前に立つ所。戸口の奥の暗がりの西の奥（戸の板は東の丁番から内へ回るので、その外）</summary>
        public static readonly Vector3 TwinInside = new Vector3(BackDoorX - 0.30f, 0.01f, HouseRear - 0.95f);

        /// <summary>片割れが出てきて立ち止まる所。踏み石の先のテラスの上</summary>
        public static readonly Vector3 TwinOut = new Vector3(BackDoorX - 0.10f, TerraceTopY, HouseRear + 0.62f);

        /// <summary>卓のまわりの区画。確かめ（CheckVillage.Walk）が、格子戸から歩いてここに着くかを見る</summary>
        public const float ReunionZone = 2.2f;

        /// <summary>頬に触れる時の、プレイヤーの目から片割れの足元まで（上から見て）。手の形はこの隔たりで作る</summary>
        public const float TouchApart = 0.42f;

        /// <summary>裏口の戸の音。木の勝手口の掛け金を外して開ける録音（閉める音は入っていない）</summary>
        const string DoorClipPath = "Assets/Audio/BackDoor.wav";
        /// <summary>片割れの足音。硬い床を歩いた一歩の組（素足のサンダルで敷石を歩く音に、小さく高めて使う）</summary>
        const string StepClipPath = "Assets/Audio/HardFloor{0}.wav";
        const int StepClipCount = 7;
        /// <summary>モンタージュの前もって撮った絵（<see cref="ReunionShots"/>）</summary>
        public const string MirrorShotPath = "Assets/Textures/Reunion/montage_mirror.png";
        public const string TwinShotPath = "Assets/Textures/Reunion/montage_twin.png";

        /// <summary>片割れが歩けるテラスの上。x の小・大、z の小・大（戸口の前の段と、北の縁の手前）</summary>
        static Vector4 TerraceWalk
        {
            get { return new Vector4(SidePathX + PathWide * 0.5f + 0.35f, HouseEast - 0.35f, HouseRear + 0.35f, 18.6f - 0.3f); }
        }

        // ---- 組み立て -------------------------------------------------------------------

        /// <summary>
        /// 開いている村で、場面 10 の物（片割れ・戸の音・進行）だけを組み直す。村の全部を組み直すと 20 秒ほどかかるので、
        /// 片割れの形や値を詰める間はこれで組み、撮って確かめる。save なら保存する（物の一覧を組み直す前と後で比べ、場面 10 の物の外が変わっていれば保存しない）
        /// </summary>
        public static string RebuildReunion(bool save)
        {
            if (EditorApplication.isPlaying) return "再生中は組み直さない";
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "村が開いていない: " + scene.path;
            if (save && scene.isDirty) return "村に未保存の変更がある。捨ててからもう一度";
            // 根の Village を探す。GameObject.Find は同じ名の子（Player の頭上の環境音の Village）を返すことがある
            GameObject root = null;
            foreach (var g in scene.GetRootGameObjects())
                if (g.name == "Village") root = g;
            if (root == null) return "Village が無い";
            var before = save ? ConsoleShot.Dump("reunion_before") : "";
            var old = root.transform.Find(ReunionName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            old = root.transform.Find(ReunionDirectorName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var note = new StringBuilder();
            // 場面 9 の任意の対象と朝の暮らしの物も、ここで組み直す（場面 10 の進行がそれを繋ぐ）
            Life(root.transform, note);
            Reunion(root.transform, note);
            if (!save) return "組み直した（保存しない）\n" + note;
            var after = ConsoleShot.Dump("reunion_after");
            var changed = OutsideReunion(System.IO.Path.Combine(ConsoleShot.Scratch, "reunion_before.txt"), System.IO.Path.Combine(ConsoleShot.Scratch, "reunion_after.txt"));
            if (changed.Length > 0) return "場面 10 の物の外が変わった。保存しない\n" + changed + note;
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "組み直して保存した。前 " + before + " / 後 " + after + "\n" + note;
        }

        /// <summary>物の一覧の二つを比べ、場面 10 の物（Village/Reunion・Village/ReunionDirector）の外で違う行を返す</summary>
        public static string OutsideReunion(string beforePath, string afterPath)
        {
            System.Func<string, bool> ours = l => l.StartsWith("/Village/" + ReunionName + "/") || l.StartsWith("/Village/" + ReunionName + " ")
                || l.StartsWith("/Village/" + ReunionDirectorName) || l.StartsWith("/Village/" + SightsName) || l.StartsWith("/Village/" + RosemaryName)
                || l.StartsWith("/Village/Hours/Morning/" + LifeName);
            var a = new List<string>(System.IO.File.ReadAllLines(beforePath));
            var b = new List<string>(System.IO.File.ReadAllLines(afterPath));
            a.RemoveAll(l => ours(l));
            b.RemoveAll(l => ours(l));
            var sb = new StringBuilder();
            var sa = new HashSet<string>(a);
            var sbb = new HashSet<string>(b);
            foreach (var l in a) if (!sbb.Contains(l)) sb.AppendLine("消えた: " + l);
            foreach (var l in b) if (!sa.Contains(l)) sb.AppendLine("増えた: " + l);
            return sb.ToString();
        }

        /// <summary>場面 10 の物を置いて繋ぐ。村の根 root の下に置き、入れ物は伏せる</summary>
        static void Reunion(Transform root, StringBuilder note)
        {
            var reunion = Child(root, ReunionName);
            reunion.gameObject.SetActive(true);
            var twin = Twin(reunion, note);

            var door = root.Find("House/BackDoor");
            if (door == null) note.AppendLine("裏口の戸が無い: House/BackDoor");
            var doorSound = new GameObject("DoorSound").AddComponent<AudioSource>();
            doorSound.transform.SetParent(reunion, false);
            doorSound.transform.position = new Vector3(BackDoorX, 1.2f, HouseRear);
            doorSound.playOnAwake = false;
            doorSound.loop = false;
            doorSound.spatialBlend = 1f;
            doorSound.rolloffMode = AudioRolloffMode.Logarithmic;
            doorSound.minDistance = 2.5f;
            doorSound.maxDistance = 30f;
            doorSound.volume = 0.8f;
            doorSound.clip = Clip(DoorClipPath, note);

            // 片割れの足音。演出が一歩ごとに片割れの足元へ運んで鳴らす
            var steps = new GameObject("TwinSteps").AddComponent<AudioSource>();
            steps.transform.SetParent(reunion, false);
            steps.transform.position = TwinOut;
            steps.playOnAwake = false;
            steps.loop = false;
            steps.spatialBlend = 1f;
            steps.rolloffMode = AudioRolloffMode.Logarithmic;
            steps.minDistance = 1.5f;
            steps.maxDistance = 15f;
            steps.volume = 0.3f;
            steps.pitch = 1.12f;
            var stepClips = new List<AudioClip>();
            for (var i = 1; i <= StepClipCount; i++)
            {
                var c = Clip(string.Format(StepClipPath, i), note);
                if (c != null) stepClips.Add(c);
            }

            var go = new GameObject(ReunionDirectorName);
            go.transform.SetParent(root, false);
            var director = go.AddComponent<ReunionDirector>();

            // テーブルを調べる対象。場面 9 の間ずっと要るので、伏せる入れ物（Reunion）ではなく進行の子に置く
            var table = new GameObject("TableItem");
            table.transform.SetParent(go.transform, false);
            table.transform.position = TablePoint;
            var item = table.AddComponent<Interactable>();
            var iso = new SerializedObject(item);
            iso.FindProperty("id").stringValue = TableId;
            iso.FindProperty("script").objectReferenceValue = WriteVillageScript();
            iso.FindProperty("radius").floatValue = TableReach;
            iso.FindProperty("required").boolValue = true;
            iso.FindProperty("once").boolValue = true;
            iso.ApplyModifiedPropertiesWithoutUndo();

            var hud = Object.FindFirstObjectByType<HudView>(FindObjectsInactive.Include);
            TMPro.TMP_Text caption = null;
            if (hud != null)
                foreach (var t in hud.GetComponentsInChildren<TMPro.TMP_Text>(true))
                    if (t.name == "Caption") caption = t;
            if (caption == null) note.AppendLine("右上の行（Hud/Caption）が無い。名を呼ばれた所の主人公の行は出ない");
            var kitchen = root.Find("Hours/Morning/" + LifeName + "/Kitchen");

            var so = new SerializedObject(director);
            so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            so.FindProperty("hud").objectReferenceValue = hud;
            so.FindProperty("caption").objectReferenceValue = caption;
            so.FindProperty("tableItem").objectReferenceValue = item;
            var life = so.FindProperty("lifeSounds");
            life.arraySize = kitchen != null ? 1 : 0;
            if (kitchen != null) life.GetArrayElementAtIndex(0).objectReferenceValue = kitchen.GetComponent<AudioSource>();
            so.FindProperty("steps").objectReferenceValue = steps;
            var sc = so.FindProperty("stepClips");
            sc.arraySize = stepClips.Count;
            for (var i = 0; i < stepClips.Count; i++) sc.GetArrayElementAtIndex(i).objectReferenceValue = stepClips[i];
            so.FindProperty("doorLook").vector3Value = DoorLook;
            so.FindProperty("reunion").objectReferenceValue = reunion.gameObject;
            so.FindProperty("twin").objectReferenceValue = twin;
            so.FindProperty("door").objectReferenceValue = door;
            var gates = Object.FindObjectsByType<SwingGate>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            var g = so.FindProperty("gates");
            g.arraySize = gates.Length;
            for (var i = 0; i < gates.Length; i++) g.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            so.FindProperty("ambience").objectReferenceValue = Object.FindFirstObjectByType<VillageAmbience>(FindObjectsInactive.Include);
            so.FindProperty("faceLight").objectReferenceValue = twin != null ? twin.GetComponentInChildren<Light>(true) : null;
            so.FindProperty("headSpot").vector3Value = ReunionHead;
            so.FindProperty("headYaw").floatValue = ReunionHeadYaw;
            so.FindProperty("tableBox").vector4Value = TableBox;
            so.FindProperty("doorSound").objectReferenceValue = doorSound;
            so.FindProperty("doorSoundSeconds").floatValue = 0f;
            so.FindProperty("twinInside").vector3Value = TwinInside;
            so.FindProperty("twinOut").vector3Value = TwinOut;
            so.FindProperty("walkArea").vector4Value = TerraceWalk;
            so.FindProperty("walkY").floatValue = TerraceTopY;
            so.FindProperty("touchApart").floatValue = TouchApart;
            so.FindProperty("mirrorShot").objectReferenceValue = Picture(MirrorShotPath, note);
            so.FindProperty("twinShot").objectReferenceValue = Picture(TwinShotPath, note);
            so.FindProperty("family").objectReferenceValue = twin != null ? Family(root, reunion, twin, hud, caption, note) : null;
            so.FindProperty("nextScene").stringValue = ReunionDirector.EndingScene;
            if (!InBuild(ReunionDirector.EndingScene)) note.AppendLine("エンディング（" + ReunionDirector.EndingScene + "）がまだ組み立ての一覧に無い。暗転の後はタイトルの画面へ戻る");
            so.ApplyModifiedPropertiesWithoutUndo();

            // アーチの木漏れ日を受ける（BuildVillageLight。村を組み直した後の「Light the garden arch」と同じ印）
            foreach (var r in reunion.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= DappleLayer;

            // 場面 9 では伏せたまま。起こすのは場面 10 の演出
            reunion.gameObject.SetActive(false);
        }

        static Texture2D Picture(string path, StringBuilder note)
        {
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (tex == null) note.AppendLine("モンタージュの絵がまだ無い（HalfAware/Shoot the reunion montage で撮る）: " + path);
            return tex;
        }

        // ---- 片割れ ---------------------------------------------------------------------

        /// <summary>片割れの頬へ伸ばす腕と指。模型は根の x を裏返してあるので、模型の左の骨が世界の右（片割れ本人の右）に来る。親から順</summary>
        static readonly HumanBodyBones[] ReachBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.LeftThumbProximal, HumanBodyBones.LeftThumbIntermediate, HumanBodyBones.LeftThumbDistal,
            HumanBodyBones.LeftIndexProximal, HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.LeftIndexDistal,
            HumanBodyBones.LeftMiddleProximal, HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.LeftMiddleDistal,
            HumanBodyBones.LeftRingProximal, HumanBodyBones.LeftRingIntermediate, HumanBodyBones.LeftRingDistal,
            HumanBodyBones.LeftLittleProximal, HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.LeftLittleDistal,
        };

        /// <summary>
        /// 片割れ。片割れの模型（茶の髪、青灰のブラウスと紺の長いスカート、素足にサンダル、黒子は口元の右。<see cref="BuildRocketboxProtagonist.Build(Transform, bool)"/> の twin）を立たせ、
        /// 場面 4 の記憶の人と同じく <see cref="PersonMotion"/> が骨で動かす（線は演出が運ぶ）。首と頭はプレイヤーの目へ向ける。
        /// 口元を覆う手と頬へ伸ばす手の形（<see cref="ReunionDirector.MouthPose"/>・<see cref="ReunionDirector.CheekPose"/>）を持たせる
        /// </summary>
        static PersonMotion Twin(Transform reunion, StringBuilder note)
        {
            var root = new GameObject("Twin").transform;
            root.SetParent(reunion, false);
            root.position = TwinInside;
            root.rotation = Quaternion.identity;
            var her = BuildRocketboxProtagonist.Build(root, true);
            her.name = "Figure";
            her.transform.localPosition = Vector3.zero;
            her.transform.localRotation = Quaternion.identity;
            var an = her.GetComponent<Animator>();
            an.runtimeAnimatorController = null;
            an.applyRootMotion = false;
            an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;

            var idle = BuildDiveCast.Clip(true, "Idle");
            var walk = BuildDiveCast.Clip(true, "Walk");
            var run = BuildDiveCast.Clip(true, "Run");
            var neck = an.GetBoneTransform(HumanBodyBones.Neck);
            var headBone = an.GetBoneTransform(HumanBodyBones.Head);
            var headAim = headBone != null ? Quaternion.Inverse(headBone.rotation) * her.transform.forward : Vector3.forward;
            var motion = root.gameObject.AddComponent<PersonMotion>();

            RigWoman(motion, an, her.transform, idle, walk, run, Vector3.zero, null, new Transform[0], new Quaternion[0]);
            var feet = new[] { an.GetBoneTransform(HumanBodyBones.LeftFoot), an.GetBoneTransform(HumanBodyBones.RightFoot) };
            var strides = new float[PersonMotion.Reaches.Length];
            for (var i = 0; i < strides.Length; i++)
                strides[i] = BuildDive.FigureStride(root, her, motion, idle, walk, PersonMotion.Reaches[i], feet);

            idle.SampleAnimation(her, 0f);
            var drop = -Lowest(root, her);
            RigWoman(motion, an, her.transform, idle, walk, run, new Vector3(0f, drop, 0f), strides, new Transform[0], new Quaternion[0]);

            var bones = new Transform[ReachBones.Length];
            for (var i = 0; i < bones.Length; i++) bones[i] = an.GetBoneTransform(ReachBones[i]);
            var poses = TwinPoses(idle, drop, note);
            var mso = new SerializedObject(motion);
            mso.FindProperty("letsGo").boolValue = false;
            mso.FindProperty("attends").boolValue = true;
            mso.FindProperty("neck").objectReferenceValue = neck;
            mso.FindProperty("head").objectReferenceValue = headBone;
            mso.FindProperty("headAim").vector3Value = headAim.normalized;
            var p = mso.FindProperty("posed");
            p.arraySize = bones.Length;
            for (var i = 0; i < bones.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = bones[i];
            var q = mso.FindProperty("poses");
            q.arraySize = poses.Length;
            for (var i = 0; i < poses.Length; i++) q.GetArrayElementAtIndex(i).quaternionValue = poses[i];
            mso.ApplyModifiedPropertiesWithoutUndo();
            her.transform.localPosition = new Vector3(0f, drop, 0f);
            motion.Still();
            FaceRig(motion, an, note);
            her.AddComponent<LongSkirt>();

            // 顔を起こす灯り。片割れの顔の前（プレイヤーの側）の上から、顔のまわりだけを照らす。朝の日は東北東の低い所にあり、
            // テラスから寄ってくる片割れの顔（西を向く）は日の裏になる。
            // 前は顔の正面の高さに置いていて、目の玉の艶がこちらへまっすぐ返り、目が白く光って見えた。高さ 2.05 m、前 0.3 m まで上げると、眉の下が影に沈んで睨んで見えた。その間から当て、目の艶は小さな点で返す。
            // 照らすのは片割れだけ（Rendering Layer の 7 番。場面 6 の女性の縁の光と同じ作り）。裏口の脇の壁に黄色い溜まりを作らない
            foreach (var r in her.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= TwinLayer;
            var lamp = new GameObject("FaceLight").AddComponent<Light>();
            lamp.transform.SetParent(root, false);
            lamp.transform.localPosition = new Vector3(FaceLightAside, FaceLightHeight, FaceLightAhead);
            lamp.type = LightType.Point;
            lamp.range = FaceLightRange;
            lamp.intensity = FaceLightIntensity;
            lamp.color = new Color(1f, 0.96f, 0.9f);
            lamp.shadows = LightShadows.None;
            Only(lamp, TwinLayer);
            lamp.enabled = false;

            note.AppendFormat("片割れ: 歩幅 {0}、床へ {1:0.000} m、形 {2} 組", string.Join("/", System.Array.ConvertAll(strides, s => s.ToString("0.00"))), drop, poses.Length / Mathf.Max(1, bones.Length)).AppendLine();
            return motion;
        }

        /// <summary>顔を起こす灯りの置き場（片割れの根から、上と前）と、届く所と強さ</summary>
        const float FaceLightHeight = 1.8f, FaceLightAhead = 0.6f, FaceLightRange = 1.4f, FaceLightIntensity = 0.55f;

        /// <summary>顔を起こす灯りを横へずらす幅。真上の真ん中から当てると、額も両の頬も同じ明るさで平らに見える</summary>
        const float FaceLightAside = 0.35f;

        /// <summary>片割れだけを照らす Rendering Layer（7 番）。場面 6 の女性の縁の光（<see cref="RimLayer"/>、6 番）と分ける</summary>
        public const uint TwinLayer = 1u << 7;

        /// <summary>
        /// 主人公と片割れの顔（同じ作り）の表情のボーンを人の動きに繋ぐ（<see cref="PersonMotion.Mood"/>）。表情の並びは <see cref="ReunionDirector.NoticeMood"/> から
        /// <see cref="ReunionDirector.NameMood"/> までの四つと、口を開ける間の <see cref="ReunionDirector.SpeakMood"/>、
        /// 片割れと庭の女性がほほえむ <see cref="SmileMood"/>、片割れの満面の笑み <see cref="FamilyDirector.JoyMood"/>、泣くのをこらえる <see cref="FamilyDirector.CryMood"/>（<see cref="Faces"/>）。
        /// ずらしは立った形の体の向き（上・外）で決め、ボーンの親から見た向きに直して持たせる。顎は Bip01 MJaw、目の玉は Bip01 LEye・REye
        /// </summary>
        internal static void FaceRig(PersonMotion motion, Animator an, StringBuilder note)
        {
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            if (head == null) { note.AppendLine(motion.name + " の頭のボーンが無い。表情を繋がない"); return; }
            var found = new Dictionary<string, Transform>();
            foreach (var t in head.GetComponentsInChildren<Transform>(true)) found[t.name] = t;
            System.Func<string, Transform> bone = name =>
            {
                Transform t;
                if (!found.TryGetValue("Bip01 " + name, out t)) note.AppendLine("顔の骨が無い: " + name);
                return t;
            };
            var parts = Faces.GetLength(0);
            var kinds = Faces.GetLength(1);
            var n = 0;
            for (var i = 0; i < parts; i++) n += FacePaired[i] ? 2 : 1;
            // 上と外は体の向きで測る。向きを変えて立たせた人にも掛けられる
            Vector3 right = an.transform.right, up = an.transform.up;
            var mid = Vector3.Dot(head.position, right);
            var so = new SerializedObject(motion);
            var faced = so.FindProperty("faced");
            var rest = so.FindProperty("faceRest");
            var shift = so.FindProperty("faceShift");
            faced.arraySize = rest.arraySize = n;
            shift.arraySize = n * kinds;
            var at = 0;
            for (var i = 0; i < parts; i++)
                for (var side = 0; side < (FacePaired[i] ? 2 : 1); side++, at++)
                {
                    var t = bone((FacePaired[i] ? side == 0 ? "L" : "R" : "M") + FaceParts[i]);
                    faced.GetArrayElementAtIndex(at).objectReferenceValue = t;
                    rest.GetArrayElementAtIndex(at).vector3Value = t != null ? t.localPosition : Vector3.zero;
                    for (var k = 0; k < kinds; k++)
                    {
                        var by = Faces[i, k] * 0.001f;
                        var world = up * by.x + right * (t != null && FacePaired[i] ? Mathf.Sign(Vector3.Dot(t.position, right) - mid) * by.y : 0f);
                        shift.GetArrayElementAtIndex(k * n + at).vector3Value = t != null ? t.parent.InverseTransformVector(world) : Vector3.zero;
                    }
                }
            var jaw = bone("MJaw");
            so.FindProperty("jaw").objectReferenceValue = jaw;
            so.FindProperty("jawRest").quaternionValue = jaw != null ? jaw.localRotation : Quaternion.identity;
            var eyes = so.FindProperty("eyes");
            var eyeRest = so.FindProperty("eyeRest");
            eyes.arraySize = eyeRest.arraySize = 2;
            for (var i = 0; i < 2; i++)
            {
                var t = bone(i == 0 ? "LEye" : "REye");
                eyes.GetArrayElementAtIndex(i).objectReferenceValue = t;
                eyeRest.GetArrayElementAtIndex(i).quaternionValue = t != null ? t.localRotation : Quaternion.identity;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>表情で動かす顔のボーン。左右の組は頭に L・R、真ん中の物は M を付けて探す</summary>
        static readonly string[] FaceParts = { "EyeBlinkTop", "EyeBlinkBottom", "InnerEyebrow", "MiddleEyebrow", "OuterEyebrow", "Cheek", "MouthCorner", "Upperlip", "MouthBottom", "UpperLip", "BottomLip" };
        static readonly bool[] FacePaired = { true, true, true, false, true, true, true, true, true, false, false };

        /// <summary>片割れと庭の女性がほほえむ顔の番号。<see cref="Faces"/> の列</summary>
        internal const int SmileMood = GardenMemoryDirector.SmileMood;

        /// <summary>
        /// 表情のずらし。mm。x が上、y が顔の真ん中から外へ。行は <see cref="FaceParts"/>、列は気づく・こみ上げる・触れる・名を呼ぶ・口を開ける・ほほえむ・満面の笑み・泣くのをこらえる。
        /// 頬に触れる隔たりでは画面の 1 画素が約 3.9 mm なので、それより小さいずらしは画面で見えない。
        /// 眉の内のボーンは内の端より少し外を動かす。これを高く上げると眉が山の形に尖るので、真ん中のボーンを大きく上げて内の端を一番高くする。
        /// 口角だけを上げると口の端が跳ねて描いた笑いに見えるので、上唇と下唇の左右も上げる。
        /// 名を呼ぶ所の眉は触れる所の 0.7 倍にする。同じ高さのままだと、笑いより悲しみが勝って見えた。
        /// 口を開ける間は上唇の真ん中を下げる。下げないと、上の歯が真ん中に一本だけ出て見えた。
        /// ほほえむ所は歯を見せず、唇の間に細い影ができるだけ口を開ける（<see cref="FamilyDirector"/> の smileOpen）。
        /// 口を閉じたまま口角を高く上げると、口の弧が深くなりすぎて気味の悪い笑いに見えた（18 mm）。口角は 8 mm までにして、上げる分と同じだけ横へ広げる。
        /// 広い画角でも真顔と見分けられるように、下瞼と頬を上げて目元で笑わせる。
        /// 満面の笑みは画角を狭めて顔へ寄った所だけで使い、上の歯を見せる。広い画角では歯が 1 画素に満たず、暗い上唇の線だけが残って髭に見えた。
        /// 口角は横へ 8 mm まで。13 mm 広げると、歯の届かない口の端が黒く残り、上唇の線が太く見えた。
        /// 上瞼は下げない。下げると眠そうに見えた。下瞼と頬を上げて目を細める。
        /// 口は演出が 5 度開ける（<see cref="FamilyDirector.JoyMood"/>）。上唇は真ん中も上げて歯の並びを端まで出し、下唇の真ん中は歯の下の縁に掛かるまで上げる。
        /// 上唇の真ん中が低いと歯が両脇だけに出て欠けて見え（7.5 mm では、寄った後の半秒ほど真ん中の歯の上が黒く欠けた）、下唇が低いと歯の下に黒い隙間が空いた。下唇の真ん中 5.5 mm では、見下ろす角が2度増えただけで隙間が見えた。
        /// 泣くのをこらえる所は、下瞼を上げて目を細め、口角を下げ、下唇の真ん中を押し上げて口を結ぶ。眉だけだと困った顔に見えた。
        /// 口角は 2 mm まで。5 mm 下げると、名を呼んで口を開けた時に山の形になり、芝居がかった泣き顔に見えた
        /// </summary>
        static readonly Vector2[,] Faces =
        {
            { new Vector2(2.5f, 0f), Vector2.zero, Vector2.zero, new Vector2(-1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f), new Vector2(-1.5f, 0f) },
            { Vector2.zero, new Vector2(1f, 0f), new Vector2(1.6f, 0f), new Vector2(3f, 0f), Vector2.zero, new Vector2(4.5f, 0f), new Vector2(6.5f, 0f), new Vector2(3f, 0f) },
            { new Vector2(5f, 0f), new Vector2(4f, -4f), new Vector2(4f, -4f), new Vector2(2.8f, -2.8f), Vector2.zero, new Vector2(2f, 0.5f), new Vector2(3f, 0.5f), new Vector2(6f, -5f) },
            { new Vector2(5f, 0f), new Vector2(13f, 0f), new Vector2(13f, 0f), new Vector2(9.1f, 0f), Vector2.zero, new Vector2(5f, 0f), new Vector2(6f, 0f), new Vector2(14f, 0f) },
            { new Vector2(4f, 0f), new Vector2(-4f, 0f), new Vector2(-4f, 0f), new Vector2(-2.8f, 0f), Vector2.zero, new Vector2(2.5f, 0f), new Vector2(3f, 0f), new Vector2(-6f, 0f) },
            { Vector2.zero, Vector2.zero, new Vector2(2.5f, 0f), new Vector2(4f, 1f), Vector2.zero, new Vector2(8f, 2f), new Vector2(9f, 2f), new Vector2(4f, 0f) },
            { Vector2.zero, Vector2.zero, new Vector2(4f, 1.5f), new Vector2(7.5f, 6f), Vector2.zero, new Vector2(8f, 8.5f), new Vector2(14f, 8f), new Vector2(-2f, 1.5f) },
            { Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(3f, 2f), Vector2.zero, new Vector2(2.8f, 3f), new Vector2(8.5f, 2f), new Vector2(0f, 0.5f) },
            { Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(4f, 3f), Vector2.zero, new Vector2(0f, 3.2f), new Vector2(9f, 5f), new Vector2(0.5f, 1f) },
            { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(-2.5f, 0f), new Vector2(-0.5f, 0f), new Vector2(9f, 0f), new Vector2(-0.5f, 0f) },
            { Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(-0.5f, 0f), new Vector2(5.5f, 0f), new Vector2(3.5f, 0f) },
        };

        /// <summary>
        /// 口元を覆う手と、頬へ伸ばす手の形。模型の写しを原点に +z 向きで立たせ、立ちの動きの頭の一こまから右手（模型の左の骨）を寄せて、
        /// 骨ごとに模型の根から見た向きとして取る。並びは <see cref="ReachBones"/> の数ずつ、口元・頬の順
        /// </summary>
        static Quaternion[] TwinPoses(AnimationClip idle, float drop, StringBuilder note)
        {
            var scratch = BuildRocketboxProtagonist.Build(null, true);
            scratch.hideFlags = HideFlags.HideAndDontSave;
            try
            {
                scratch.transform.SetPositionAndRotation(new Vector3(0f, drop, 0f), Quaternion.identity);
                var an = scratch.GetComponent<Animator>();
                an.runtimeAnimatorController = null;
                var n = ReachBones.Length;
                var all = new Quaternion[n * 2];
                var inverse = Quaternion.Inverse(scratch.transform.rotation);

                // 口元を覆う
                BodyPoser.Stand(an, idle);
                var eyes = BodyPoser.Eyes(an);
                var shoulder = an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                var mouth = eyes + MouthBelowEyes;
                var fingers = MouthFingers.normalized;
                var wrist = mouth + MouthAhead - fingers * HandToPalm;
                BodyPoser.Arm(an, true, wrist, shoulder + MouthElbow, fingers, MirrorPalm(MouthPalm));
                ShapeFingers(an, MouthCurl.x, -1f, MouthCurl.y, MouthCurl.z);
                for (var i = 0; i < n; i++) all[i] = inverse * an.GetBoneTransform(ReachBones[i]).rotation;
                note.AppendFormat("片割れの目 {0}、口元の手首 {1}", eyes.ToString("F3"), wrist.ToString("F3")).AppendLine();

                // 頬へ伸ばす。プレイヤーの目は片割れの足元から前へ TouchApart、上へ立った目の高さ。触れるのはプレイヤーの左の頬（片割れの右の側）
                BodyPoser.Stand(an, idle);
                shoulder = an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
                var eye = new Vector3(0f, TouchEyeAbove, TouchApart);
                var cheek = eye + CheekFromEye;
                fingers = CheekFingers.normalized;
                wrist = cheek - fingers * HandToPalm;
                // 手のひらはプレイヤーの目の方へ（寄せていく手の内が見える）
                BodyPoser.Arm(an, true, wrist, shoulder + CheekElbow, fingers, MirrorPalm((eye + CheekPalmAt - cheek).normalized));
                // 指は揃えてほぼ伸ばし、頬に沿って少しだけ曲げる。親指も人差し指の脇へ寄せて伸ばす（親指だけが前へ突き出ないように）
                ShapeFingers(an, CheekFingerStretch, -1f, CheekThumbStretch, CheekThumbSpread);
                for (var i = 0; i < n; i++) all[n + i] = inverse * an.GetBoneTransform(ReachBones[i]).rotation;
                note.AppendFormat("頬の手首 {0}（プレイヤーの目 {1}）", wrist.ToString("F3"), eye.ToString("F3")).AppendLine();
                return all;
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }

        /// <summary>手首から手のひらの真ん中まで。m</summary>
        const float HandToPalm = 0.075f;

        /// <summary>口元（両目の真ん中から）と、手のひらを置く所（口元の前）</summary>
        static readonly Vector3 MouthBelowEyes = new Vector3(0f, -0.084f, 0.03f);
        static readonly Vector3 MouthAhead = new Vector3(0.01f, 0f, 0.034f);
        /// <summary>口元を覆う指の向き（口の前を横切り、頬に沿って少し後ろへ）と、手のひらの向き（顔の方）と、肘を寄せる所（肩から）</summary>
        static readonly Vector3 MouthFingers = new Vector3(-0.88f, 0.42f, -0.35f);
        static readonly Vector3 MouthPalm = new Vector3(-0.35f, 0f, -1f);
        static readonly Vector3 MouthElbow = new Vector3(0.22f, -0.32f, 0.15f);
        /// <summary>口元を覆う指の形（四本の指の伸ばし、親指の伸ばし、親指の開き。<see cref="ShapeFingers"/>）</summary>
        static readonly Vector3 MouthCurl = new Vector3(0.5f, 0.2f, -1f);

        /// <summary>
        /// プレイヤーの目から、手のひらの真ん中を寄せる所（プレイヤーの左の頬の脇、片割れの右）。目の 20 cm 外、13 cm 下、6 cm 後ろ。
        /// 目のカメラは頭の芯にあるので、頬に寄せた手首から先は画面の外に出る。画面には片割れの袖と、そこから左下の隅へ抜ける腕だけが入る。
        /// 肘を肩の高さへ張って腕を画面の左へ通した形は、目のすぐ前の前腕が太く写り、断面で切れて見えた。
        /// 手の外側の縁と手首を画面の左下に入れた形は、白く飛んだ三角の塊に見えて手と読めなかった
        /// 頬そのものに当てた形は、手のひらの内の縁の親指が目の前を横切り、顔を隠した。手を下から上げた形は、親指の目立つ肌色の塊に見えた。
        /// 手のひらを目へ向けて目の前 13 cm に寄せた形は、大きな手のひらが画面の左を覆った
        /// 頬に当てた形（8.5 cm 外、9 cm 下、5 cm 手前）では、指がカメラの near（8 cm）の内側で切れ、画面の左下に尖った破片が出た。
        /// 手を下げるだけで逃がすと、見える腕が短く下を向き、手を伸ばしていると読めない。横へ離し、指を目より後ろへ倒して逃がす。
        /// 目を前後・左右・上下に 3 cm、向きを縦横に 5 度ずらした 243 通りで、手が画面に入らず切り口も出ない事を、伸ばす間と触れている間の全部のこまで確認した値
        /// </summary>
        static readonly Vector3 CheekFromEye = new Vector3(0.20f, -0.13f, 0.06f);
        /// <summary>頬へ寄せる指の向き（上へ、耳の後ろの方へ倒す）と、肘を寄せる所（肩から。少し外の下）。肘が下がるので、腕は画面の左下の隅へ抜ける。手のひらはプレイヤーの頭の芯の方へ向ける（<see cref="CheekPalmAt"/>）</summary>
        static readonly Vector3 CheekFingers = new Vector3(0.05f, 0.6f, 0.8f);
        /// <summary>
        /// 手のひらを向ける所。プレイヤーの目から、頭の芯の側（目の後ろ）。手のひらは頬に沿ってプレイヤーの頭の方を向き、
        /// 画面には手の外側の縁（小指の側）と手首が左下から入る。手のひらを目へ向けた形は、大きな手のひらが画面の左を覆って押し止める手に見えた
        /// </summary>
        static readonly Vector3 CheekPalmAt = new Vector3(0f, 0f, 0.08f);
        static readonly Vector3 CheekElbow = new Vector3(0.10f, -0.35f, 0.12f);
        /// <summary>頬の手の指の曲げ（Humanoid の筋肉の Stretched。1 で伸び切り）と、親指の曲げと開き（Stretched を負にして手のひらへ折り、開きを負にして人差し指の脇へ寄せる）</summary>
        const float CheekFingerStretch = 0.6f, CheekThumbStretch = -0.6f, CheekThumbSpread = -1f;

        /// <summary>
        /// 両手の指の形を Humanoid の筋肉の値で決める（<see cref="RelaxFingers"/> と同じ作り。指の骨の外は元へ戻す）。
        /// fingerStretch・fingerSpread は四本の指（中指の開きは 0 のまま）、thumbStretch・thumbSpread は親指
        /// </summary>
        static void ShapeFingers(Animator an, float fingerStretch, float fingerSpread, float thumbStretch, float thumbSpread)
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
                    if (name.EndsWith("Stretched")) pose.muscles[m] = thumb ? thumbStretch : fingerStretch;
                    else if (name.EndsWith("Spread")) pose.muscles[m] = thumb ? thumbSpread : name.Contains(" Middle ") ? 0f : fingerSpread;
                }
                handler.SetHumanPose(ref pose);
            }
            finally
            {
                handler.Dispose();
                foreach (var k in keep) { k.Item1.localPosition = k.Item2; k.Item1.localRotation = k.Item3; }
            }
        }

        /// <summary>片割れの模型は根の x を裏返してあり、BodyPoser が指の並びから出す手のひらの向きが逆になる（<see cref="HostSit"/> と同じ）</summary>
        static Vector3 MirrorPalm(Vector3 palm)
        {
            return BuildRocketboxProtagonist.Twin == BuildRocketboxProtagonist.TwinMode.MirrorWhole ? -palm : palm;
        }

        // ---- 行き先 -----------------------------------------------------------------------

        /// <summary>そのシーンが組み立ての一覧に入っているか</summary>
        static bool InBuild(string scene)
        {
            foreach (var s in EditorBuildSettings.scenes)
                if (System.IO.Path.GetFileNameWithoutExtension(s.path) == scene) return true;
            return false;
        }
    }
}
