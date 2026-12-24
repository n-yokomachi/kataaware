using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 開いている場面（場面 1 の Room.unity、場面 2 の Alley.unity）の主人公を、Rocketbox で作った主人公
    /// （<see cref="BuildRocketboxProtagonist.Chosen"/>）に替える。
    ///
    /// **一つの繋がった体。** 一人称で見える腕は、プレイヤーに付けたこの体の腕そのもの。カメラは体の目の位置にある。
    /// 頭（顔・髪・首より上）だけは一人称のカメラに映さない（<see cref="SplitHead"/>）。
    ///
    /// **組み立ての出力以外は変えない。** 手で置いて保存された物（マテリアルや配置）を上書きしないよう、
    /// 保存の前に、場面の中の物の一覧（名前・位置・有効かどうか）を組み立ての前と比べ、
    /// Player/Protagonist の下と、組み立てが繋ぎ直す物のほかに差が無いことを確かめてから保存する
    /// </summary>
    public static partial class PlaceProtagonist
    {
        public const string RoomPath = "Assets/Scenes/Room.unity";
        public const string AlleyPath = "Assets/Scenes/Alley.unity";
        public const string HiddenPath = "Assets/Materials/Hidden.mat";
        public const string HiddenShader = "HalfAware/Hidden";

        // ---- 組み立て ------------------------------------------------------------

        [MenuItem("HalfAware/Put the protagonist in the scene", false, 205)]
        public static void Menu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は組み直さない。止めてからもう一度"); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != RoomPath && scene.path != AlleyPath)
            {
                Debug.LogError("主人公を替えるのは場面 1（Room.unity）と場面 2（Alley.unity）だけ。今開いているのは " + scene.path);
                return;
            }
            if (scene.isDirty) { Debug.LogError("開いているシーンに未保存の変更がある。保存するか捨ててからもう一度: " + scene.path); return; }
            var before = Snapshot();
            var note = new StringBuilder();
            var ok = Place(scene.path == RoomPath, note);
            var after = Snapshot();
            var diff = Diff(before, after, out var unexpected);
            note.AppendLine("場面の中の物の差（Player/Protagonist の下を除く）:").Append(diff);
            if (!ok || unexpected > 0)
            {
                Debug.LogError("主人公を替えたが、組み立ての外の物が " + unexpected + " 個変わった（または組み立てに失敗した）ので保存しない。開き直して捨てること\n" + note);
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("主人公を替えて保存した: " + scene.path + "\n" + note);
        }

        /// <summary>
        /// 主人公を替える。前に置いた体に付いていたジャックと左手の置き所は新しい体の手へ移し、
        /// 前に置いた体とその部品は捨てる。場面 1 では座った形と抜くしぐさも作る
        /// </summary>
        public static bool Place(bool room, StringBuilder note)
        {
            var player = GameObject.Find("Player");
            if (player == null) { note.AppendLine("Player が無い"); return false; }
            var old = player.transform.Find("Protagonist");
            var eyeLead = EyeLead(player.transform);

            var her = Body(player.transform, eyeLead, note);
            if (old != null) her.transform.SetSiblingIndex(old.GetSiblingIndex());
            var an = her.GetComponent<Animator>();

            var flow = Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            if (room && !Room(player, old, her, an, eyeLead, flow, note)) return false;

            if (flow != null)
            {
                var so = new SerializedObject(flow);
                so.FindProperty("body").objectReferenceValue = her;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            Remap(old != null ? old.gameObject : null, her, note);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            // モニターの映り込みの写しは体のボーンを使うので、体を置き直したら組み直す（髪をなでつけた mesh も新しい体から作り直す）
            if (room && !Reflection(note)) return false;
            return true;
        }

        /// <summary>カメラを体の前へ出す量。PlayerController の eyeLead</summary>
        public static float EyeLead(Transform player)
        {
            var pc = player.GetComponent<PlayerController>();
            return pc != null ? new SerializedObject(pc).FindProperty("eyeLead").floatValue : 0.22f;
        }

        /// <summary>
        /// 主人公の体を Player の下に作り、立った形で置く。頭は一人称のカメラに映さない形に分け、歩きの動きを繋ぐ。
        /// 体の根は、立った目がカメラの目（Player から見た (0, 目の高さ, eyeLead)）に重なる所
        /// </summary>
        public static GameObject Body(Transform player, float eyeLead, StringBuilder note)
        {
            var her = BuildRocketboxProtagonist.Build(player, false);
            her.name = "Protagonist";
            SplitHead(her);
            var an = her.GetComponent<Animator>();

            BodyPoser.Stand(an);
            her.transform.localPosition = Vector3.zero;
            var eye = player.InverseTransformPoint(BodyPoser.Eyes(an));
            her.transform.localPosition = new Vector3(-eye.x, 0f, eyeLead - eye.z);
            note.AppendFormat("立った目: 足元から {0:0.000} m（カメラは {1:0.000} m）。体を前へ {2:0.000} m 置いた", eye.y, PlayerController.StandingEyeHeight, eyeLead - eye.z).AppendLine();

            var motion = her.AddComponent<BodyMotion>();
            var mso = new SerializedObject(motion);
            mso.FindProperty("body").objectReferenceValue = player.GetComponent<CharacterController>();
            mso.FindProperty("animator").objectReferenceValue = an;
            mso.ApplyModifiedPropertiesWithoutUndo();
            return her;
        }

        /// <summary>
        /// 座った目が狙いの位置に来るよう、腰を動かしながら座った形を解き直す（腰の位置は s.hips から始める）。
        /// 背と頭の向きは腰の位置に寄らないので、三回で 1 mm を切る。解いた後の腰の位置を返す
        /// </summary>
        public static Vector3 SeatAtEye(Animator an, BodyPoser.Sit s, Vector3 eye)
        {
            for (var i = 0; i < 3; i++)
            {
                BodyPoser.Stand(an);
                BodyPoser.Pose(an, s);
                s.hips += eye - BodyPoser.Eyes(an);
            }
            BodyPoser.Stand(an);
            BodyPoser.Pose(an, s);
            return s.hips;
        }

        /// <summary>場面 1: 座った形、ジャック、左手の置き所、抜くしぐさ、ケーブル、座った目の高さ</summary>
        static bool Room(GameObject player, Transform old, GameObject her, Animator an, float eyeLead, SceneFlow flow, StringBuilder note)
        {
            var chair = GameObject.Find("Room/Chair");
            if (chair == null) { note.AppendLine("Room/Chair が無い"); return false; }
            var body = her.transform;

            // 腕のしぐさの狙いは、座った形のまま腕だけを動かして決める
            BodyPoser.Pose(an, RoomSit(chair.transform));
            var seated = BodyPoser.Capture(an);
            var eye = player.transform.InverseTransformPoint(BodyPoser.Eyes(an));
            note.AppendFormat("座った目: 足元から {0:0.000} m、前へ {1:0.000} m（カメラの前への出は {2:0.000}）", eye.y, eye.z, eyeLead).AppendLine();

            var pose = her.AddComponent<SeatedPose>();
            var pso = new SerializedObject(pose);
            pso.FindProperty("animator").objectReferenceValue = an;
            pso.ApplyModifiedPropertiesWithoutUndo();
            BodyPoser.Write(pose, "seated", seated);
            // 端末の映り込みを見る間の座った形（SeatedPose の二つ目の形。TerminalSeat が座らせる間だけ掛ける）。
            // 両手を腿に置いて肩を落とす。肘掛けに前腕を置いた形では、肩がすくんで盛り上がって映った。
            // 抜く・挿すのしぐさは一つ目の形のまま
            BodyPoser.Pose(an, TerminalSit(chair.transform));
            BodyPoser.Write(pose, "alternate", BodyPoser.Capture(an));
            BodyPoser.Pose(an, RoomSit(chair.transform));

            if (flow != null)
            {
                var so = new SerializedObject(flow);
                so.FindProperty("seatEyeHeight").floatValue = eye.y;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            // ジャック。古い体から新しい右の前腕へ移し、手首の差込口へ刺し直す（子の調べる対象とケーブルの端はそのまま）
            var armR = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var handL = an.GetBoneTransform(HumanBodyBones.LeftHand);
            var jack = old != null ? FindDeep(old, "Jack") : null;
            if (jack == null) { note.AppendLine("古い体にジャックが無い"); return false; }
            jack.SetParent(armR, true);
            BuildProps.BuildJack(armR);
            var item = jack.Find("Interactable_jack");
            if (item != null) item.gameObject.SetActive(true);

            // 左手の置き所。つまむ形の親指と人差し指の間
            var hold = old != null ? FindDeep(old, "JackHold") : null;
            if (hold == null) hold = new GameObject("JackHold").transform;
            hold.SetParent(handL, false);
            var keepFingers = BodyPoser.Fingers(an, true);
            Vector3 holdLocal;
            Quaternion holdRotation;
            // 掴む形と、掴む前に開いておく形（掴む形から親指を 40 度遠ざけ、人差し指の曲げを 35 度戻す）
            BodyPoser.Pinch(an, true, out holdLocal, out holdRotation);
            var pinch = BodyPoser.Fingers(an, true);
            BodyPoser.Open(an, true, 40f, 35f);
            var open = BodyPoser.Fingers(an, true);
            hold.position = handL.position + handL.rotation * holdLocal;
            hold.rotation = handL.rotation * holdRotation;
            hold.localScale = Vector3.one;
            Restore(an, keepFingers);

            // ケーブルと、抜いたジャックの置き場
            var cable = chair.transform.Find("Cable");
            if (cable != null) BuildProps.Tune(cable.GetComponent<Cable>(), an);
            BuildProps.JackRest(chair.transform, an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position);

            // 抜くしぐさ。古い体の JackPull から、流れと音と置き場を受け継ぐ
            var oldPull = old != null ? old.GetComponent<JackPull>() : null;
            var pull = her.AddComponent<JackPull>();
            var jso = new SerializedObject(pull);
            if (oldPull != null)
            {
                var from = new SerializedObject(oldPull);
                foreach (var name in new[] { "flow", "parked", "source", "unplug" })
                    jso.FindProperty(name).objectReferenceValue = from.FindProperty(name).objectReferenceValue;
                jso.FindProperty("id").stringValue = from.FindProperty("id").stringValue;
            }
            jso.FindProperty("pose").objectReferenceValue = pose;
            jso.FindProperty("jack").objectReferenceValue = jack;
            jso.FindProperty("grip").objectReferenceValue = hold;
            // 置き所の傾けない形と、傾けるときの中心（指の腹が挟む所）。段ごとの傾きは JackHoldRoll が選ぶ
            jso.FindProperty("gripPosition").vector3Value = hold.localPosition;
            jso.FindProperty("gripRotation").quaternionValue = hold.localRotation;
            jso.FindProperty("pinchAlong").floatValue = BodyPoser.GripAlong;
            var aims = PullAims(an, body, chair.transform, player.transform.TransformPoint(new Vector3(0f, eye.y, eyeLead)));
            jso.FindProperty("lookWrist").vector3Value = aims.lookWrist;
            jso.FindProperty("lookHand").quaternionValue = aims.lookHand;
            jso.FindProperty("rightElbowPole").vector3Value = aims.rightPole;
            jso.FindProperty("leftElbowPole").vector3Value = aims.leftPole;
            jso.FindProperty("showAt").vector3Value = aims.showAt;
            jso.FindProperty("showRotation").quaternionValue = aims.showRotation;
            jso.ApplyModifiedPropertiesWithoutUndo();
            var pinchProp = new SerializedObject(pull);
            WriteBones(pinchProp.FindProperty("pinch"), pinch);
            WriteBones(pinchProp.FindProperty("open"), open);
            pinchProp.ApplyModifiedPropertiesWithoutUndo();

            // 掴む手の角。左腕が人の腕の範囲に収まる角を、流れを通して試して選ぶ
            pose.Bind();
            JackHoldRoll.ForPull(pull, note);

            // 右の卓に置いたジャケットと、着る流れ（体のジャケットは脱いだ形で始める）
            if (!Jacket(her, chair.transform, flow, note)) return false;

            // 保存する姿は座った形（場面 1 は座って始まる）
            pose.Bind();
            pose.Apply();
            return true;
        }

        /// <summary>
        /// 右の手首を目の前へ出したとき、手のひらを目へ向けた形から前腕の軸まわりに回す角（度）。
        /// 前は 20 度（目へ向けきらずに戻す）だった。そのころジャックは手の骨に付いていて、手首をひねったこの形では肌から 3 cm 浮いていた。
        /// ジャックを肌に貼り付かせる（手首の差込口）と、20 度では左手が手のひらを 100 度ひねり手首を 80 度曲げないと上から摘まめなかった。
        /// ジャックを差込口の軸に揃えて肌から立てると、逆へ 20 度回してひねり 85 度・曲げ 57 度、35 度回してひねり 79 度・曲げ 54 度で摘まめた
        /// （指の間の傾きと角は JackHoldRoll が選ぶ）
        /// </summary>
        public const float LookTurnBack = -35f;

        /// <summary>見せるときのジャックの軸（尻の向き）。体の根から見た向き</summary>
        public static readonly Vector3 ShowAxis = new Vector3(-0.87f, 0.5f, 0f).normalized;

        /// <summary>抜くしぐさの狙い（体の根から見た値）</summary>
        public struct Aims
        {
            public Vector3 lookWrist, rightPole, leftPole, showAt;
            public Quaternion lookHand, showRotation;
        }

        /// <summary>
        /// 抜くしぐさの狙いを、座った形の体と椅子から決める。
        /// - 右の手首: 胸の前、目から 40 cm ほど下の前へ持ち上げ、手のひら（ジャック）を目へ向ける
        /// - 見せる所: 目の前 35 cm ほど、少し左下。ジャックの尻（ケーブルの出る側）は体の左上へ向け、先で差込口の側を指す（<see cref="ShowAxis"/>）
        /// - 肘: 右は外へ、左は下へ逃がす
        /// </summary>
        public static Aims PullAims(Animator an, Transform body, Transform chair, Vector3 eye)
        {
            System.Func<float, float, float, Vector3> P = (x, y, z) => chair.TransformPoint(new Vector3(x, y, z));
            var a = new Aims();
            var lookWrist = P(0.08f, 0.98f, 0.38f);
            a.lookWrist = body.InverseTransformPoint(lookWrist);
            // 手の向きは、右腕をそこへ届かせて寄せてから読み、腕は元へ戻す
            var keep = BodyPoser.Capture(an);
            var rightPole = P(0.45f, 0.75f, -0.13f);
            BodyPoser.Arm(an, false, lookWrist, rightPole, chair.TransformDirection(new Vector3(-0.45f, 0.25f, 1f)), eye - lookWrist);
            // 手のひらを目へ向けた形から、前腕の軸まわりに回す（LookTurnBack）
            var handR = an.GetBoneTransform(HumanBodyBones.RightHand);
            var lowerR = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            handR.rotation = Quaternion.AngleAxis(LookTurnBack, (handR.position - lowerR.position).normalized) * handR.rotation;
            a.lookHand = Quaternion.Inverse(body.rotation) * handR.rotation;
            Restore(an, keep);
            a.rightPole = body.InverseTransformPoint(rightPole);
            a.leftPole = body.InverseTransformPoint(P(-0.40f, 0.70f, -0.08f));
            var show = P(-0.14f, 1.06f, 0.48f);
            a.showAt = body.InverseTransformPoint(show);
            // 見せるときのジャックの尻（ケーブルの出る側）は、体の左上へ向ける。先は右下（差込口の側）を指す。
            // 前は尻を差込口へ向けていたが、つまむ手のひらはジャックの先の側を向くので、左手が手首を 120 度も
            // 反らして手のひらを差込口の逆へ向けることになり、手首の肌が潰れて腕が極端に細く見えた。
            // 左上へ向けると、左手は手のひらを右下へ向けた楽な形（手のひらのひねり 50 度、手首の曲げ 50 度まで）で持てる
            a.showRotation = Quaternion.LookRotation(ShowAxis, Vector3.up);
            return a;
        }

        /// <summary>骨の向きを書き戻す（腰は位置も）</summary>
        internal static void Restore(Animator an, SeatedPose.Bone[] bones)
        {
            foreach (var b in bones)
            {
                var t = an.GetBoneTransform(b.bone);
                if (t == null) continue;
                if (b.bone == HumanBodyBones.Hips) t.localPosition = b.position;
                t.localRotation = b.rotation;
            }
        }

        internal static void WriteBones(SerializedProperty p, SeatedPose.Bone[] bones)
        {
            p.arraySize = bones.Length;
            for (var i = 0; i < bones.Length; i++)
            {
                var e = p.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("bone").intValue = (int)bones[i].bone;
                e.FindPropertyRelative("position").vector3Value = bones[i].position;
                e.FindPropertyRelative("rotation").quaternionValue = bones[i].rotation;
            }
        }

        static Transform FindDeep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        /// <summary>
        /// 場面の中で古い体（とその部品）を指している参照を、新しい体の同じ種類の部品へ付け替える。
        /// 移したジャックと左手の置き所は、古い体の外へ出ているので触らない。付け替えられない参照は書き出す
        /// </summary>
        static void Remap(GameObject old, GameObject her, StringBuilder note)
        {
            if (old == null) return;
            var inside = new HashSet<Object>();
            foreach (var t in old.GetComponentsInChildren<Transform>(true))
            {
                inside.Add(t.gameObject);
                foreach (var c in t.GetComponents<Component>()) if (c != null) inside.Add(c);
            }
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mb == null || inside.Contains(mb)) continue;
                var so = new SerializedObject(mb);
                var p = so.GetIterator();
                var changed = false;
                while (p.Next(true))
                {
                    if (p.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var target = p.objectReferenceValue;
                    if (target == null || !inside.Contains(target)) continue;
                    Object to = null;
                    if (target == old) to = her;
                    else if (target is Component c && c.gameObject == old) to = her.GetComponent(c.GetType());
                    if (to != null) { p.objectReferenceValue = to; changed = true; note.AppendFormat("付け替えた参照: {0}.{1} → {2}", mb.GetType().Name, p.propertyPath, to.GetType().Name).AppendLine(); }
                    else note.AppendFormat("付け替えられない参照: {0}.{1} → {2}", mb.GetType().Name, p.propertyPath, target.name).AppendLine();
                }
                if (changed) so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // ---- 保存の前の見比べ ------------------------------------------------------

        /// <summary>場面の中の物の一覧。道筋 → 有効かどうか・置き方・部品の種類とマテリアルの名前</summary>
        public static Dictionary<string, string> Snapshot()
        {
            var map = new Dictionary<string, string>();
            foreach (var root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
                Walk(root.transform, root.name, map);
            return map;
        }

        static void Walk(Transform t, string path, Dictionary<string, string> map)
        {
            var key = path;
            for (var k = 2; map.ContainsKey(key); k++) key = path + "#" + k;
            var sb = new StringBuilder();
            sb.Append(t.gameObject.activeSelf ? "on " : "off ");
            sb.Append(t.localPosition.ToString("F4")).Append(' ').Append(t.localEulerAngles.ToString("F2")).Append(' ').Append(t.localScale.ToString("F3"));
            foreach (var c in t.GetComponents<Component>())
            {
                if (c == null) { sb.Append(" [missing]"); continue; }
                sb.Append(' ').Append(c.GetType().Name);
                if (c is Renderer r)
                    foreach (var m in r.sharedMaterials) sb.Append(':').Append(m != null ? m.name : "null");
            }
            map[key] = sb.ToString();
            foreach (Transform c in t) Walk(c, path + "/" + c.name, map);
        }

        /// <summary>
        /// 二つの一覧の差。Player/Protagonist の下は数えない。組み立てが変えてよい物（抜いたジャックの置き場、ケーブル、
        /// 端末の画面に映る口元、右の卓に置いたジャケットとその調べる対象、ジャケットに場所を譲って切った明かり、前の置き場だった肘掛けのジャケット）の差は書くが、
        /// 思いがけない差には数えない
        /// </summary>
        public static string Diff(Dictionary<string, string> a, Dictionary<string, string> b, out int unexpected)
        {
            unexpected = 0;
            var sb = new StringBuilder();
            var keys = new SortedSet<string>(a.Keys);
            keys.UnionWith(b.Keys);
            foreach (var k in keys)
            {
                if (k.StartsWith("Player/Protagonist")) continue;
                string x, y;
                a.TryGetValue(k, out x);
                b.TryGetValue(k, out y);
                if (x == y) continue;
                // 組み立てが変えてよい物: 抜いたジャックの置き場（座面の縁へ移す）、ケーブル（被膜の色を BuildProps.Tune が決める）、端末の画面に映る口元
                var allowed = k == "Room/Chair/JackRest" || k == "Room/Chair/Cable" || k.EndsWith("/" + ReflectionName) || k.Contains("/" + ReflectionName + "/")
                    || k == "Room/" + FoldedName || k == "Room/" + LampName || k == "Room/Chair/" + OldDrapedName || k == "Interactables/" + JacketItemName;
                if (!allowed) unexpected++;
                sb.AppendFormat("  {0}{1}: {2} → {3}", allowed ? "" : "（思いがけない）", k, x ?? "無し", y ?? "無し").AppendLine();
            }
            if (sb.Length == 0) sb.AppendLine("  無し");
            return sb.ToString();
        }

        // ---- 頭を映さない ------------------------------------------------------

        /// <summary>頭の面の組か（顔・髪。髪を載せ替えた人は髪の殻とまつ毛も）</summary>
        public static bool IsHead(Material m)
        {
            if (m == null) return false;
            var n = m.name;
            return n.StartsWith("Head_") || n == "Hair" || n == "Shell" || n == "Lash";
        }

        /// <summary>何も描かない素材（<c>HalfAware/Hidden</c>）。無ければ作る</summary>
        public static Material Hidden()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(HiddenPath);
            if (m != null) return m;
            var shader = Shader.Find(HiddenShader);
            if (shader == null) { Debug.LogError("何も描かない素材の shader が無い: " + HiddenShader); return null; }
            m = new Material(shader) { name = "Hidden" };
            AssetDatabase.CreateAsset(m, HiddenPath);
            return m;
        }

        /// <summary>
        /// 体のレンダラーを二つに分ける。一つ目（元のレンダラー）は頭の面の組を何も描かない素材にして、胴・腕・脚だけを映す。
        /// 二つ目（HeadShadow）は同じメッシュと骨で、頭の面の組だけを影だけ落とす形にする。
        /// 頭はカメラの中にあるので映さないが、影は床や壁に落ちる
        /// </summary>
        public static void SplitHead(GameObject her)
        {
            var hidden = Hidden();
            var smr = SkinPoint.BodyOf(her.transform);
            if (smr == null || hidden == null) return;
            var old = her.transform.Find("HeadShadow");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var mats = smr.sharedMaterials;
            var shown = new Material[mats.Length];
            var shade = new Material[mats.Length];
            for (var i = 0; i < mats.Length; i++)
            {
                var head = IsHead(mats[i]);
                shown[i] = head ? hidden : mats[i];
                shade[i] = head ? mats[i] : hidden;
            }
            var go = new GameObject("HeadShadow");
            go.transform.SetParent(smr.transform.parent, false);
            go.transform.localPosition = smr.transform.localPosition;
            go.transform.localRotation = smr.transform.localRotation;
            go.transform.localScale = smr.transform.localScale;
            var copy = go.AddComponent<SkinnedMeshRenderer>();
            copy.sharedMesh = smr.sharedMesh;
            copy.bones = smr.bones;
            copy.rootBone = smr.rootBone;
            copy.localBounds = smr.localBounds;
            copy.updateWhenOffscreen = true;
            copy.sharedMaterials = shade;
            copy.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            copy.receiveShadows = false;
            smr.sharedMaterials = shown;
        }

        // ---- 座った形（場面 1 の椅子） -------------------------------------------

        /// <summary>
        /// 場面 1 の椅子に座った形の狙い。値は椅子（Room/Chair）から見た位置。
        ///
        /// - 腰: 座面（上面 0.549）の上 7.6 cm、背もたれの前。尻の後ろ（腰の骨の 14.6 cm 後ろ）が背もたれの下の縁に触れる手前
        /// - 背: 前へ倒す。目が、カメラの目の位置（座った所から前へ eyeLead）に来るように決めた角
        /// - 脚: 腿はほぼ水平に座面へ乗せ、足は椅子のフットレストのパッド（座の前の下から引き出し、足の裏に沿わせて前へ下げた面。BuildChair）へ寄せて乗せる。
        ///   座面が高く（0.549）、足を床へ下ろすと腿が座面の前の縁に 8 cm 食い込むため
        /// - 腕: 肩から肘掛けまでが上腕より長いので、前腕は肘掛けへ斜めに下ろし、手首から先を肘掛けに預ける。
        ///   肘掛けは座面とひと続きの厚い革の塊（内の面 0.275、外の面 0.45。BuildChair）で、手はその上の面の内寄りに置く。
        ///   右は手のひらを上へ返し（手首のジャックが目に入る）、手の甲を上の面の前の端に預けて、指先と煙草を前の端の先へ出す
        ///   （座った目で下を向ける限りまで正面を見下ろした時に、指先と煙草が画面の下の縁に入り、煙が手から立つと読める。手前に置くと手が画面の外に出た）。
        ///   右腕はここで伸びきる。差込口（上の面の外寄り）は前腕で塞がない。
        ///   左は手のひらを下へ、指を少し起こして上の面に沿わせる（指をまっすぐ前へ向けると、指先が下へ曲がって上の面に 2〜3 cm 沈んだ）。
        ///   どちらも手の下の面は上の面に乗り、5 mm より沈む点は無く、前腕は肘掛けに刺さらない（CheckChair.HandRest・Clash）
        ///   （左の手を腿へ下ろした形も試したが、ジャックを抜くしぐさで左手が右の前腕に潜り、手のひらのひねりも目安を越えた）
        /// </summary>
        /// <summary>端末の映り込みを見る間の座った形。<see cref="RoomSit"/> と同じ腰と脚で、両手を腿の上に置き、肘を体の脇へ下ろす</summary>
        public static BodyPoser.Sit TerminalSit(Transform chair)
        {
            System.Func<float, float, float, Vector3> P = (x, y, z) => chair.TransformPoint(new Vector3(x, y, z));
            System.Func<float, float, float, Vector3> D = (x, y, z) => chair.TransformDirection(new Vector3(x, y, z));
            var sit = RoomSit(chair);
            sit.wristL = P(-0.13f, 0.70f, 0.30f);
            sit.wristR = P(0.13f, 0.70f, 0.30f);
            sit.elbowPoleL = P(-0.30f, 0.55f, -0.25f);
            sit.elbowPoleR = P(0.30f, 0.55f, -0.25f);
            sit.fingersL = D(0.1f, -0.25f, 1f);
            sit.palmL = D(0f, -1f, 0f);
            sit.fingersR = D(-0.1f, -0.25f, 1f);
            sit.palmR = D(0f, -1f, 0f);
            return sit;
        }

        public static BodyPoser.Sit RoomSit(Transform chair)
        {
            System.Func<float, float, float, Vector3> P = (x, y, z) => chair.TransformPoint(new Vector3(x, y, z));
            System.Func<float, float, float, Vector3> D = (x, y, z) => chair.TransformDirection(new Vector3(x, y, z));
            return new BodyPoser.Sit
            {
                hips = P(0f, 0.625f, 0.02f),
                pelvis = 0f,
                lean = 13f,
                headKeep = 1f,
                ankleL = P(-0.10f, 0.25f, 0.26f),
                ankleR = P(0.10f, 0.25f, 0.26f),
                kneePoleL = P(-0.10f, 0.9f, 1.2f),
                kneePoleR = P(0.10f, 0.9f, 1.2f),
                footPoint = 15f,
                wristL = P(-0.335f, 0.700f, 0.15f),
                wristR = P(0.31f, 0.662f, 0.25f),
                elbowPoleL = P(-0.50f, 0.6f, -0.28f),
                elbowPoleR = P(0.50f, 0.6f, -0.28f),
                fingersL = D(0.02f, 0.09f, 1f),
                palmL = D(0f, -1f, 0f),
                fingersR = D(-0.05f, 0.10f, 1f),
                palmR = D(0f, 1f, 0f),
            };
        }

        [MenuItem("HalfAware/Reseat the protagonist on the chair", false, 205)]
        public static void ReseatMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は組み直さない。止めてからもう一度"); return; }
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != RoomPath) { Debug.LogError("座った形を解き直すのは場面 1（Room.unity）だけ。今開いているのは " + scene.path); return; }
            if (scene.isDirty) { Debug.LogError("開いているシーンに未保存の変更がある。保存するか捨ててからもう一度: " + scene.path); return; }
            var before = Snapshot();
            var note = new StringBuilder();
            var ok = Reseat(note, true);
            var after = Snapshot();
            var diff = Diff(before, after, out var unexpected);
            note.AppendLine("場面の中の物の差（Player/Protagonist の下を除く）:").Append(diff);
            if (!ok || unexpected > 0)
            {
                Debug.LogError("座った形を解き直したが、組み立ての外の物が " + unexpected + " 個変わった（または解き直せなかった）ので保存しない。開き直して捨てること\n" + note);
                return;
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("座った形を解き直して保存した: " + scene.path + "\n" + note);
        }

        /// <summary>
        /// 開いている場面 1 の座った形（SeatedPose の一つ目の形）を、今の <see cref="RoomSit"/> で解き直す。体は組み直さない。
        /// <see cref="Place"/> は体を作り直し、映り込みの写しや差込口の mesh まで組み直すが、椅子の肘掛けを作り替えた時に変わるのは腕の置き場だけなので、こちらで足りる。
        /// 立った形から RoomSit で曲げるのは Place と同じなので、RoomSit が同じなら保存してある形と同じになる。
        /// 座った形のほかに、ケーブルが避ける体の太さ（<see cref="BuildProps.Tune(Cable, Animator)"/>）と、
        /// roll が真なら抜くしぐさの掴む手の角（<see cref="JackHoldRoll.ForPull"/>。流れを試すので時間がかかる）を合わせ直す。
        /// 腰・背・脚は RoomSit のままなので座った目の高さは変わらない。変わったら何も書かずに false を返す（その時は Place で組み直す）。
        /// **保存はしない**
        /// </summary>
        public static bool Reseat(StringBuilder note, bool roll)
        {
            var chair = GameObject.Find("Room/Chair");
            var pro = GameObject.Find("Player/Protagonist");
            if (chair == null || pro == null) { note.AppendLine("Room/Chair か Player/Protagonist が無い"); return false; }
            var an = pro.GetComponent<Animator>();
            var pose = pro.GetComponent<SeatedPose>();
            if (an == null || pose == null) { note.AppendLine("主人公に Animator か SeatedPose が無い"); return false; }
            var flow = Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var keep = BodyPoser.Capture(an);

            BodyPoser.Stand(an);
            BodyPoser.Pose(an, RoomSit(chair.transform));
            var eye = pro.transform.parent.InverseTransformPoint(BodyPoser.Eyes(an));
            var was = flow != null ? new SerializedObject(flow).FindProperty("seatEyeHeight").floatValue : eye.y;
            note.AppendFormat("座った目: 足元から {0:0.0000} m（保存してある値 {1:0.0000}）", eye.y, was).AppendLine();
            if (Mathf.Abs(eye.y - was) > 0.0005f)
            {
                Restore(an, keep);
                note.AppendLine("座った目の高さが変わった。腰・背・脚を変えたなら Place（HalfAware/Put the protagonist in the scene）で組み直す");
                return false;
            }
            BodyPoser.Write(pose, "seated", BodyPoser.Capture(an));
            var cable = chair.transform.Find("Cable");
            if (cable != null) BuildProps.Tune(cable.GetComponent<Cable>(), an);
            if (roll)
            {
                var pull = pro.GetComponent<JackPull>();
                if (pull != null)
                {
                    pose.Bind();
                    JackHoldRoll.ForPull(pull, note);
                }
            }
            pose.Bind();
            pose.Apply();
            return true;
        }
    }
}
