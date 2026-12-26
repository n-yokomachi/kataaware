using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 10 の後半（名を呼ばれてから手を取るまで。<see cref="FamilyDirector"/>）の物を村に置く。<see cref="Reunion"/> の終わりに呼ぶ。
    ///
    /// - 椅子に座った主人公の体（<c>Heroine</c>）と、ケーブルを手首へ挿すしぐさ（<see cref="JackPlug"/>。場面 3 と同じ部品）
    /// - 朝のお茶の盆（<c>MorningTea</c>）。二客のカップを起こして茶を注いだ形。片割れが家から運んで卓へ下ろす
    /// - 巻いたケーブル（<c>Coil</c>）、差し出すジャック（<c>Offer</c>）、二人の手首をつなぐケーブル（<c>TwinCable</c>）、片割れの手首のジャック
    ///
    /// どれも <c>Village/Reunion</c> の子に置くので、場面 9 の間は伏せたまま。場面 10 でも、要る所まで演出が伏せておく
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>前の晩に同じ椅子から見た庭の絵（<see cref="ReunionShots"/>）と、場面 4 で潜った人たちの絵</summary>
        public const string SeatShotPath = "Assets/Textures/Reunion/montage_seat.png";
        const string PeopleShotPath = "Assets/Textures/Reunion/people_{0}.png";
        const int PeopleShots = 7;
        /// <summary>前の晩に同じ椅子で見下ろした片割れの両手の絵と、冒頭の回想で手が離れるこま（<see cref="ReunionShots"/>）</summary>
        public const string HandsShotPath = "Assets/Textures/Reunion/twin_hands.png";
        public const string PartingShotPath = "Assets/Textures/Reunion/parting_{0}.png";
        public const int PartingShots = 10;

        /// <summary>主の足元から目を前へ出す量。撮る道具が同じ目を作るために読む</summary>
        public const float SeatLead = EyeLead;

        const string PlugClipPath = "Assets/Audio/JackPlug.wav";

        /// <summary>お茶の間に片割れが掛ける椅子（<c>TwinChair</c>）の足元と向き。主人公の椅子の左前で、卓を向く。朝のお茶の間だけ出す</summary>
        static readonly Vector3 TwinChair = new Vector3(-2.62f, TerraceTopY, 17.58f);
        const float TwinChairYaw = 125f;
        /// <summary>椅子の真ん中から、掛ける人の足元まで前へ。m。<c>FamilyDirector.PerchFeet</c> と同じ</summary>
        const float TwinChairFeet = 0.46f;

        /// <summary>盆を下ろす所（盆の底の真ん中）。卓の、片割れが掛ける側の縁の寄り。掛けたまま盆のカップへ手が届く</summary>
        static Vector3 TeaSpot
        {
            get
            {
                var to = Vector3.ProjectOnPlane(TwinChair - TableAt, Vector3.up).normalized;
                return TableAt + to * MorningReach + Vector3.up * TableTopY;
            }
        }

        /// <summary>朝の盆の、卓の中心からの隔たり。m。盆の手前の縁が天板の縁に揃う</summary>
        const float MorningReach = 0.30f;

        /// <summary>盆を卓へ出す時に立つ所。自分の椅子の前で、下ろした後にそのまま腰掛ける</summary>
        static Vector3 TrayStand { get { return TwinChair + Quaternion.Euler(0f, TwinChairYaw, 0f) * Vector3.forward * TwinChairFeet; } }

        /// <summary>片割れが家へ戻る道の途中と、盆を持って戻る道（お茶を淹れる間の黒が明けた時に立っている所から。卓の西を北へ）</summary>
        static readonly Vector3[] Homeward = { new Vector3(-0.95f, TerraceTopY, 16.6f), new Vector3(0f, TerraceTopY, 15.85f) };
        static readonly Vector3[] Teaward =
        {
            new Vector3(-2.95f, TerraceTopY, 16.15f), new Vector3(-2.66f, TerraceTopY, 16.95f),
        };

        /// <summary>片割れが椅子へ回り込んで椅子を回す間、近すぎるプレイヤーをよけさせる所。椅子の東と西。
        /// 東は卓の東の空いた所。片割れは行きに北の縁、帰りに卓と南の縁の際を通る。どちらの道からも 0.9 m 離す</summary>
        static readonly Vector3 AsideEast = new Vector3(0f, TerraceTopY, 16.95f);
        static readonly Vector3 AsideWest = new Vector3(-2.95f, TerraceTopY, 17.7f);

        /// <summary>二人の手首をつなぐケーブルの長さ。m。挿し終えて見せる手首の間（0.66 m ほど）より長く、間で緩く垂れる</summary>
        const float TwinCableLength = 0.86f;

        /// <summary>
        /// batchmode から呼ぶ。村を開き、庭の女性に表情を繋ぎ、場面 10 の物を組み直して保存する。
        /// 村のほかの物が変わっていれば保存しない（<see cref="RebuildReunion"/>）。結果の文を -log-to &lt;ファイル&gt; へも書く
        /// </summary>
        public static void ReunionBatch()
        {
            var args = System.Environment.GetCommandLineArgs();
            var at = System.Array.IndexOf(args, "-log-to");
            if (!Open()) throw new System.InvalidOperationException("村を開けない");
            var log = RebuildReunion(true) + "\n" + SmileInTheGarden();
            Debug.Log(log);
            if (at >= 0 && at + 1 < args.Length) System.IO.File.WriteAllText(args[at + 1], log);
        }

        /// <summary>置いてある庭の女性に表情のボーンとスカートの布（<see cref="LongSkirt"/>）を繋いで保存する（村を全部組み直した時は <see cref="Woman"/> が繋ぐ）</summary>
        static string SmileInTheGarden()
        {
            var note = new StringBuilder();
            var garden = Object.FindFirstObjectByType<GardenMemoryDirector>(FindObjectsInactive.Include);
            var motion = garden != null ? garden.WomanMotion : null;
            if (motion == null) return "庭の女性が無い";
            var her = motion.GetComponentInChildren<Animator>(true);
            FaceRig(motion, her, note);
            if (her.GetComponent<LongSkirt>() == null) her.gameObject.AddComponent<LongSkirt>();
            var scene = UnityEditor.SceneManagement.EditorSceneManager.GetActiveScene();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
            return "庭の女性に表情を繋いだ（形 " + motion.MoodCount + "）\n" + note;
        }

        /// <summary>後半の物を置いて繋ぐ。reunion は起こしてあること（体の骨を測る）</summary>
        static FamilyDirector Family(Transform root, Transform reunion, PersonMotion twin, HudView hud, TMPro.TMP_Text caption, StringBuilder note)
        {
            var go = new GameObject("Family");
            go.transform.SetParent(reunion, false);
            var family = go.AddComponent<FamilyDirector>();
            var gardenAt = root.Find(DirectorName);
            var garden = gardenAt != null ? gardenAt.GetComponent<GardenMemoryDirector>() : null;
            if (garden == null || garden.SeatSpot == null)
            {
                note.AppendLine("場面 6 の進行と主の椅子が無い。場面 10 の後半を繋げない: " + DirectorName);
                return null;
            }

            // 目の置き場は場面 6 の主と同じ所。主人公が座った時に、見える高さが前の晩と揃う
            var seat = garden.SeatSpot;
            var eye = seat.position + Vector3.up * garden.SeatEyeHeight + seat.forward * EyeLead;
            SeatedPose pose;
            var chair = new GameObject("HeroineChair").transform;
            chair.SetParent(reunion, false);
            chair.SetPositionAndRotation(HostChair, Quaternion.Euler(0f, HostYaw, 0f));
            var her = Heroine(reunion, chair, eye, out pose, note);
            var an = pose.Animator;

            var offer = new GameObject("Offer").transform;
            offer.SetParent(reunion, false);
            offer.SetPositionAndRotation(chair.TransformPoint(OfferAt), chair.rotation * Quaternion.LookRotation(OfferTail, Vector3.up));
            var plug = Plugs(her, an, pose, chair, eye, offer, note);
            var offered = offer.Find("Jack");

            var twinAn = twin.GetComponentInChildren<Animator>(true);
            var worn = WornJack(twinAn);
            var cable = TwinCable(reunion, worn, offered, an);
            var coil = Coil(reunion);
            Transform cup, twinCup;
            var tray = MorningTea(reunion, out cup, out twinCup);
            var twinChair = new GameObject("TwinChair").transform;
            twinChair.SetParent(reunion, false);
            twinChair.SetPositionAndRotation(TwinChair, Quaternion.Euler(0f, TwinChairYaw, 0f));
            var iron = new Bank { Texel = 0.5f };
            Chair(iron, Vector3.zero, Quaternion.identity);
            Emit(twinChair, "TwinChairPaint", iron, WhiteIronMat(), false);

            var voice = go.AddComponent<AudioSource>();
            voice.playOnAwake = false;
            voice.loop = false;
            voice.spatialBlend = 0f;

            var so = new SerializedObject(family);
            so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<PlayerController>(FindObjectsInactive.Include);
            so.FindProperty("hud").objectReferenceValue = hud;
            so.FindProperty("caption").objectReferenceValue = caption;
            so.FindProperty("twin").objectReferenceValue = twin;
            so.FindProperty("faceLight").objectReferenceValue = twin.GetComponentInChildren<Light>(true);
            so.FindProperty("heroine").objectReferenceValue = her;
            so.FindProperty("heroineSeat").objectReferenceValue = pose;
            so.FindProperty("plug").objectReferenceValue = plug;
            so.FindProperty("tray").objectReferenceValue = tray;
            so.FindProperty("cup").objectReferenceValue = cup;
            so.FindProperty("twinCup").objectReferenceValue = twinCup;
            so.FindProperty("twinChair").objectReferenceValue = twinChair;
            so.FindProperty("coil").objectReferenceValue = coil;
            so.FindProperty("twinJack").objectReferenceValue = worn;
            so.FindProperty("offer").objectReferenceValue = offer;
            so.FindProperty("offerAt").vector3Value = OfferAt;
            so.FindProperty("offeredJack").objectReferenceValue = offered != null ? offered.gameObject : null;
            so.FindProperty("cable").objectReferenceValue = cable;
            so.FindProperty("seatShot").objectReferenceValue = Picture(SeatShotPath, note);
            var people = so.FindProperty("people");
            people.arraySize = PeopleShots;
            for (var i = 0; i < PeopleShots; i++) people.GetArrayElementAtIndex(i).objectReferenceValue = Picture(string.Format(PeopleShotPath, i + 1), note);
            so.FindProperty("handsShot").objectReferenceValue = Picture(HandsShotPath, note);
            var parting = so.FindProperty("parting");
            parting.arraySize = PartingShots;
            for (var i = 0; i < PartingShots; i++) parting.GetArrayElementAtIndex(i).objectReferenceValue = Picture(string.Format(PartingShotPath, i + 1), note);
            so.FindProperty("voice").objectReferenceValue = voice;
            so.FindProperty("plugClip").objectReferenceValue = Clip(PlugClipPath, note);
            so.FindProperty("twinInside").vector3Value = TwinInside;
            so.FindProperty("twinOut").vector3Value = TwinOut;
            so.FindProperty("walkArea").vector4Value = TerraceWalk;
            so.FindProperty("tableBox").vector4Value = TableBox;
            so.FindProperty("walkY").floatValue = TerraceTopY;
            Points(so.FindProperty("homeward"), Homeward);
            Points(so.FindProperty("teaward"), Teaward);
            so.FindProperty("trayStand").vector3Value = TrayStand;
            so.FindProperty("traySpot").vector3Value = TeaSpot;
            so.FindProperty("asideEast").vector3Value = AsideEast;
            so.FindProperty("asideWest").vector3Value = AsideWest;
            so.ApplyModifiedPropertiesWithoutUndo();

            // 要る所まで伏せておく。起こすのは演出
            her.SetActive(false);
            tray.gameObject.SetActive(false);
            twinChair.gameObject.SetActive(false);
            coil.gameObject.SetActive(false);
            worn.SetActive(false);
            if (offered != null) offered.gameObject.SetActive(false);
            cable.SetActive(false);
            return family;
        }

        static void Points(SerializedProperty list, Vector3[] points)
        {
            list.arraySize = points.Length;
            for (var i = 0; i < points.Length; i++) list.GetArrayElementAtIndex(i).vector3Value = points[i];
        }

        // ---- 座った主人公 -----------------------------------------------------------------

        /// <summary>
        /// 椅子に座った主人公。目が eye に来るように腰を決め、足は床に平らに着け、両手は腿の上に置く。
        /// 動き（Animator）は止め、座った形（<see cref="SeatedPose"/>）を毎フレーム当てる。腕は演出がその上から動かす。頭は一人称のカメラに映さない
        /// </summary>
        static GameObject Heroine(Transform reunion, Transform chair, Vector3 eye, out SeatedPose pose, StringBuilder note)
        {
            var her = BuildRocketboxProtagonist.Build(reunion, false);
            her.name = "Heroine";
            PlaceProtagonist.SplitHead(her);
            BackSleeves(her);
            var an = her.GetComponent<Animator>();
            her.transform.SetPositionAndRotation(chair.position, chair.rotation);

            BodyPoser.Stand(an);
            var ankle = an.GetBoneTransform(HumanBodyBones.LeftFoot).position.y - chair.position.y;
            var sit = HostSit(chair, false);
            System.Func<float, float, float, Vector3> P = (x, y, z) => chair.TransformPoint(new Vector3(x, y, z));
            sit.ankleL = P(-0.13f, ankle, 0.42f);
            sit.ankleR = P(0.13f, ankle, 0.40f);
            sit.kneePoleL = P(-0.14f, 0.9f, 1.2f);
            sit.kneePoleR = P(0.14f, 0.9f, 1.2f);
            var hips = PlaceProtagonist.SeatAtEye(an, sit, eye);
            RestHands(an, false);
            var seated = BodyPoser.Capture(an);
            note.AppendFormat("座った主人公: 目 {0}（狙い {1}）、腰 {2}（椅子の座面から {3:0.000} m）、足首の高さ {4:0.000}", BodyPoser.Eyes(an).ToString("F3"), eye.ToString("F3"),
                chair.InverseTransformPoint(hips).ToString("F3"), hips.y - chair.position.y - 0.45f, ankle).AppendLine();

            pose = her.AddComponent<SeatedPose>();
            var so = new SerializedObject(pose);
            so.FindProperty("animator").objectReferenceValue = an;
            so.ApplyModifiedPropertiesWithoutUndo();
            BodyPoser.Write(pose, "seated", seated);
            an.runtimeAnimatorController = null;
            an.enabled = false;
            foreach (var smr in her.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            // 動きを止めると骨が素の形へ戻るので、座った形をもう一度当てる
            pose.Bind();
            pose.Apply();
            return her;
        }

        /// <summary>
        /// 座った主人公の革を裏からも描く。ジャケットの裏地は袖口から 7 cm までしか無く、ケーブルを挿す左手を深く曲げると、
        /// 開いた袖口からその奥が見えて、袖の向こうの敷石が透けた。元の革のマテリアルはほかの場面も使うので、写しだけを替える
        /// </summary>
        static void BackSleeves(GameObject her)
        {
            var leather = AssetDatabase.LoadAssetAtPath<Material>(RocketboxJacket.LeatherPath(BuildRocketboxProtagonist.Chosen));
            if (leather == null) { Debug.LogWarning("ジャケットの革のマテリアルが無いので、袖の裏を描けない"); return; }
            var path = Materials + "VillageLeather.mat";
            var both = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (both == null)
            {
                both = new Material(leather);
                AssetDatabase.CreateAsset(both, path);
            }
            else both.CopyPropertiesFromMaterial(leather);
            both.name = "VillageLeather";
            both.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            EditorUtility.SetDirty(both);
            var changed = 0;
            foreach (var r in her.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                var hit = false;
                for (var i = 0; i < mats.Length; i++)
                    if (mats[i] == leather) { mats[i] = both; hit = true; changed++; }
                if (hit) r.sharedMaterials = mats;
            }
            if (changed == 0) Debug.LogWarning("座った主人公に革のマテリアルが見つからないので、袖の裏を描けない");
        }

        // ---- ケーブル ---------------------------------------------------------------------

        /// <summary>ジャックを差し出す所と、ジャックの尻（ケーブルの出る側）の向き。椅子の足元から見た値。片割れは座った主人公の左前に掛けている。真ん中へ寄せると、片割れの右腕が伸びきって自分の左腕と交差する</summary>
        static readonly Vector3 OfferAt = new Vector3(-0.46f, 0.95f, 0.25f);
        static readonly Vector3 OfferTail = new Vector3(-0.8f, 0.05f, 0.55f);

        /// <summary>
        /// 差し出されたジャックを左手で取り、右の手首へ挿すしぐさ（<see cref="JackPlug"/>）。
        /// 右の手首の行き先と肘は、自室の椅子で抜くしぐさ（<see cref="PlaceProtagonist.PullAims"/>）と同じに、目から見て揃える
        /// </summary>
        static JackPlug Plugs(GameObject her, Animator an, SeatedPose pose, Transform chair, Vector3 eye, Transform offer, StringBuilder note)
        {
            var armR = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var handL = an.GetBoneTransform(HumanBodyBones.LeftHand);
            var jack = BuildProps.BuildJack(armR).transform;
            // 挿さった時の行き先を、手首に付いた形から写し取ってから、差し出す所へ移す
            var socket = new GameObject("JackSocket").transform;
            socket.SetParent(jack.parent, false);
            socket.localPosition = jack.localPosition;
            socket.localRotation = jack.localRotation;
            socket.localScale = jack.localScale;
            jack.SetParent(offer, false);
            jack.localPosition = Vector3.zero;
            jack.localRotation = Quaternion.identity;
            jack.localScale = Vector3.one;

            // 左手のつまむ形と、つまむ前に開いた形
            var hold = new GameObject("JackHold").transform;
            hold.SetParent(handL, false);
            var keep = BodyPoser.Fingers(an, true);
            Vector3 holdLocal;
            Quaternion holdRotation;
            BodyPoser.Pinch(an, true, out holdLocal, out holdRotation);
            var pinch = BodyPoser.Fingers(an, true);
            BodyPoser.Open(an, true, 40f, 35f);
            var open = BodyPoser.Fingers(an, true);
            hold.position = handL.position + handL.rotation * holdLocal;
            hold.rotation = handL.rotation * holdRotation;
            hold.localScale = Vector3.one;
            PlaceProtagonist.Restore(an, keep);

            // 自室の椅子の枠を、目の位置が重なるようにここへ写す
            var frame = new GameObject("PlugFrame").transform;
            frame.SetPositionAndRotation(eye - chair.rotation * RoomEyeFromChair, chair.rotation);
            var aims = PlaceProtagonist.PullAims(an, her.transform, frame, eye);
            Object.DestroyImmediate(frame.gameObject);

            var plug = her.AddComponent<JackPlug>();
            var so = new SerializedObject(plug);
            so.FindProperty("flow").objectReferenceValue = null;
            so.FindProperty("pose").objectReferenceValue = pose;
            so.FindProperty("id").stringValue = string.Empty;
            so.FindProperty("jack").objectReferenceValue = jack;
            so.FindProperty("grip").objectReferenceValue = hold;
            so.FindProperty("socket").objectReferenceValue = socket;
            so.FindProperty("liftWrist").vector3Value = aims.lookWrist;
            so.FindProperty("liftHand").quaternionValue = aims.lookHand;
            so.FindProperty("rightElbowPole").vector3Value = aims.rightPole;
            so.FindProperty("leftElbowPole").vector3Value = aims.leftPole;
            so.FindProperty("gripPosition").vector3Value = hold.localPosition;
            so.FindProperty("gripRotation").quaternionValue = hold.localRotation;
            so.FindProperty("pinchAlong").floatValue = BodyPoser.GripAlong;
            PlaceProtagonist.WriteBones(so.FindProperty("pinch"), pinch);
            PlaceProtagonist.WriteBones(so.FindProperty("open"), open);
            // 目の前で受け取るので、上体は寄せず、運ぶ道も少し持ち上げるだけにする
            so.FindProperty("reachLean").vector3Value = Vector3.zero;
            so.FindProperty("carryVia").vector3Value = new Vector3(0.05f, 0.07f, -0.03f);
            so.ApplyModifiedPropertiesWithoutUndo();

            pose.Bind();
            pose.Apply();
            plug.Bind();
            JackHoldRoll.ForPlug(plug, note);
            plug.ResetForStudy();
            pose.Apply();
            return plug;
        }

        /// <summary>自室の椅子の足元から見た、座った目（場面 1 と 3。BuildConnect の椅子と、Player の足元から目までの高さ）</summary>
        static readonly Vector3 RoomEyeFromChair = new Vector3(0f, 1.26f, 0.22f);

        /// <summary>片割れの手首に挿さったジャック。模型は根の x を裏返してあるので、模型の右の前腕が片割れ本人の左の手首に来る</summary>
        static GameObject WornJack(Animator an)
        {
            var jack = BuildProps.BuildJack(an.GetBoneTransform(HumanBodyBones.RightLowerArm));
            // 裏返した親の下では lossyScale が負になり、そのまま割ると尻が手首の中を向く
            jack.transform.localScale = Vector3.one / Mathf.Abs(jack.transform.parent.lossyScale.x);
            foreach (var r in jack.GetComponentsInChildren<Renderer>(true)) r.renderingLayerMask |= TwinLayer;
            return jack;
        }

        /// <summary>二人の手首をつなぐケーブル。片割れの手首のジャックの尻から、主人公のジャックの尻まで。主人公の腕と胴を避ける</summary>
        static GameObject TwinCable(Transform reunion, GameObject worn, Transform offered, Animator an)
        {
            var go = new GameObject("TwinCable");
            go.transform.SetParent(reunion, false);
            go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
            var cable = go.AddComponent<Cable>();
            BuildProps.Tune(cable, an);
            var so = new SerializedObject(cable);
            so.FindProperty("from").objectReferenceValue = worn.transform.Find("CableEnd");
            so.FindProperty("to").objectReferenceValue = offered.Find("CableEnd");
            so.FindProperty("length").floatValue = TwinCableLength;
            so.FindProperty("points").intValue = 18;
            so.FindProperty("reel").boolValue = false;
            so.FindProperty("fromAxis").vector3Value = Vector3.forward;
            so.FindProperty("toAxis").vector3Value = Vector3.forward;
            so.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        /// <summary>
        /// 巻いたケーブル。手のひらに載る輪の束と、束から出た両端のジャック。原点は輪の真ん中で、輪は水平に寝る（+y が上）。
        /// ケーブルの太さと色は、つないだ時のケーブルと同じにする
        /// </summary>
        static Transform Coil(Transform reunion)
        {
            var root = new GameObject("Coil").transform;
            root.SetParent(reunion, false);
            const int Turns = 4, Steps = 18;
            var points = new List<Vector3>();
            for (var i = 0; i <= Turns * Steps; i++)
            {
                var a = Mathf.PI * 2f * i / Steps;
                var turn = (float)i / Steps;
                // 巻きごとに、輪の大きさと高さと中心を少しずらす。同じ輪を重ねると一本の太い輪に見える
                var r = 0.047f + 0.005f * Mathf.Sin(turn * 2.4f);
                points.Add(new Vector3(Mathf.Cos(a) * r + 0.003f * Mathf.Sin(turn * 1.7f), (turn - Turns * 0.5f) * BuildProps.CableRadius * 1.5f, Mathf.Sin(a) * r * 0.86f));
            }
            // 両端は束から外へ抜けて、ジャックの尻へつながる
            var head = new Vector3(-0.018f, 0.012f, -0.074f);
            var tail = new Vector3(0.026f, -0.004f, 0.078f);
            points.Insert(0, head);
            points.Add(tail);
            var mesh = ProcMesh.Save(Tube(points, BuildProps.CableRadius, 6), Generated + "MorningCoil.asset");
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = BuildProps.CableMat();
            CoilEnd(root, "EndA", head, head - points[1]);
            CoilEnd(root, "EndB", tail, tail - points[points.Count - 2]);
            return root;
        }

        /// <summary>束の端のジャック。尻（+z）がケーブルの側を向く</summary>
        static void CoilEnd(Transform coil, string name, Vector3 at, Vector3 outward)
        {
            var go = new GameObject(name);
            go.transform.SetParent(coil, false);
            // ケーブルの端は尻の少し内側（CableEnd の 26 mm）から出る
            var turn = Quaternion.LookRotation(-outward.normalized, Vector3.up);
            go.transform.localRotation = turn;
            go.transform.localPosition = at - turn * Vector3.forward * 0.026f;
            BuildProps.JackLook(go);
        }

        /// <summary>点を順に結ぶ管</summary>
        static Mesh Tube(List<Vector3> points, float radius, int sides)
        {
            var rings = new List<ProcMesh.Ring>();
            var turn = Quaternion.identity;
            for (var i = 0; i < points.Count; i++)
            {
                var ahead = points[Mathf.Min(points.Count - 1, i + 1)] - points[Mathf.Max(0, i - 1)];
                turn = i == 0 ? Quaternion.LookRotation(ahead, Vector3.up) : Quaternion.FromToRotation(turn * Vector3.forward, ahead) * turn;
                rings.Add(new ProcMesh.Ring(points[i], radius, radius, turn));
            }
            return Outwards(ProcMesh.Loft(rings, sides), (rings.Count - 1) * sides);
        }

        // ---- 朝のお茶 ---------------------------------------------------------------------

        /// <summary>
        /// 片割れが持ってくるお茶の盆。盆とティーコジーと注ぎ口は夕方の盆（<see cref="Tea"/>）と同じ形で、カップは起こして茶を注いである。
        /// 原点は盆の底の真ん中。+x が長い辺で、−z が片割れの掛ける側。カップは一客ずつ形を分け、底の真ん中を原点にする。主人公へ渡す一客が cup、片割れの一客が twinCup。
        /// どちらも片割れの手前に並べる。奥だと、掛けたままでは手が届かない
        /// </summary>
        static Transform MorningTea(Transform reunion, out Transform cup, out Transform twinCup)
        {
            var root = new GameObject("MorningTea").transform;
            root.SetParent(reunion, false);
            var trayMat = Paint("GardenTeaTray", new Color(0.40f, 0.25f, 0.15f), 0.35f);
            var cosyMat = Paint("GardenTeaCosy", new Color(0.66f, 0.38f, 0.36f), 0.05f);
            var chinaMat = Paint("GardenTeaChina", new Color(0.93f, 0.91f, 0.87f), 0.6f);
            var flat = Quaternion.identity;

            var tray = new Bank { Texel = 0.5f };
            tray.Box(new Vector3(0f, 0.006f, 0f), new Vector3(0.40f, 0.012f, 0.28f), flat);
            foreach (var sx in new[] { -1f, 1f }) tray.Box(new Vector3(sx * 0.195f, 0.022f, 0f), new Vector3(0.012f, 0.032f, 0.28f), flat);
            foreach (var sz in new[] { -1f, 1f }) tray.Box(new Vector3(0f, 0.022f, sz * 0.135f), new Vector3(0.40f, 0.032f, 0.012f), flat);
            Emit(root, "MorningTray", tray, trayMat, false);

            var pot = new Vector3(-0.105f, 0.012f, 0.05f);
            var cosy = new Bank { Texel = 0.5f };
            Prism(cosy, pot, 0.085f, 0.09f, 10, 0.08f);
            Prism(cosy, pot + Vector3.up * 0.09f, 0.08f, 0.035f, 10, 0.055f);
            Prism(cosy, pot + Vector3.up * 0.125f, 0.055f, 0.02f, 10, 0.02f);
            Prism(cosy, pot + Vector3.up * 0.145f, 0.018f, 0.02f, 6, 0.012f);
            Emit(root, "MorningCosy", cosy, cosyMat, false);

            var china = new Bank { Texel = 0.5f };
            Beam(china, pot + new Vector3(0.07f, 0.05f, 0f), pot + new Vector3(0.14f, 0.095f, 0f), 0.018f, 0.018f);
            china.Box(pot + new Vector3(-0.09f, 0.06f, 0f), new Vector3(0.012f, 0.05f, 0.03f), flat);
            Vector3 mine = new Vector3(0.12f, 0.012f, -0.068f), hers = new Vector3(-0.015f, 0.012f, -0.068f);
            foreach (var at in new[] { mine, hers }) Prism(china, at, 0.06f, 0.008f, 12, 0.065f);
            Emit(root, "MorningChina", china, chinaMat, false);

            // 渡す一客は、片割れが右から挟んで取り、取っ手を主人公の右へ向けて差し出す。片割れの一客は、両手で包んだ時に取っ手が自分の側へ来る
            cup = Cup(root, "Cup", mine + Vector3.up * 0.008f, 180f, chinaMat);
            twinCup = Cup(root, "CupTwin", hers + Vector3.up * 0.008f, 90f, chinaMat);
            return root;
        }

        /// <summary>
        /// 起こしたカップ。底の真ん中が原点、取っ手は +x（持つ人の右）で、盆の上では turn 度だけ回して置く。口へ開いた薄い壁の内と外を張り、内の面から 12 mm 下に茶の面を張る。
        /// 主人公が口元へ運ぶと目のすぐ前に来るので、夕方の盆の伏せたカップより面を増やす
        /// </summary>
        static Transform Cup(Transform tray, string name, Vector3 at, float turn, Material china)
        {
            var root = new GameObject(name).transform;
            root.SetParent(tray, false);
            root.localPosition = at;
            root.localRotation = Quaternion.Euler(0f, turn, 0f);
            const int Sides = 16;
            // 外の底から縁、内の底へ（半径、高さ）
            var section = new[]
            {
                new Vector2(0.021f, 0f), new Vector2(0.024f, 0.005f), new Vector2(0.036f, 0.022f), new Vector2(0.041f, 0.040f), new Vector2(0.043f, 0.056f),
                new Vector2(0.0405f, 0.056f), new Vector2(0.0385f, 0.040f), new Vector2(0.033f, 0.022f), new Vector2(0.020f, 0.008f),
            };
            var rings = new List<ProcMesh.Ring>();
            var up = Quaternion.LookRotation(Vector3.up, Vector3.forward);
            foreach (var s in section) rings.Add(new ProcMesh.Ring(Vector3.up * s.y, s.x, s.x, up));
            var body = Outwards(ProcMesh.Loft(rings, Sides), (rings.Count - 1) * Sides);
            var handle = new List<Vector3>
            {
                new Vector3(0.040f, 0.044f, 0f), new Vector3(0.055f, 0.047f, 0f), new Vector3(0.064f, 0.038f, 0f),
                new Vector3(0.061f, 0.024f, 0f), new Vector3(0.049f, 0.015f, 0f), new Vector3(0.034f, 0.017f, 0f),
            };
            var shape = ProcMesh.Save(ProcMesh.Combine(new[] { body, Tube(handle, 0.0035f, 6) }, null), Generated + "MorningCup.asset");
            root.gameObject.AddComponent<MeshFilter>().sharedMesh = shape;
            root.gameObject.AddComponent<MeshRenderer>().sharedMaterial = china;

            var tea = new Bank { Texel = 0.5f };
            var rim = new Vector2[Sides];
            for (var i = 0; i < Sides; i++)
            {
                var a = Mathf.PI * 2f * i / Sides;
                rim[i] = new Vector2(Mathf.Cos(a) * 0.039f, Mathf.Sin(a) * 0.039f);
            }
            tea.FanY(Vector3.up * 0.043f, rim);
            var face = Emit(root, "MorningTeaFace", tea, Paint("GardenTea", new Color(0.30f, 0.12f, 0.035f), 0.85f), false);
            if (face != null) face.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return root;
        }

        /// <summary>
        /// ProcMesh.Loft の筒の側の面は、進む向きに対して内を向く（両端の蓋だけが外を向く）。側の面（頭から四角 quads 枚）だけを裏返す
        /// </summary>
        static Mesh Outwards(Mesh loft, int quads)
        {
            var t = loft.triangles;
            for (var i = 0; i < quads * 6; i += 3) { var k = t[i]; t[i] = t[i + 1]; t[i + 1] = k; }
            loft.triangles = t;
            loft.RecalculateNormals();
            return loft;
        }
    }
}
