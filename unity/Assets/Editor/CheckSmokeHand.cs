using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面5で煙草を持った右手を口元へ上げた形を撮って確認する。再生せずに場面を開いて腕を解いて撮る。
    /// 一人称の絵は<see cref="CheckRoom.Shoot(string, CheckRoom.Stage)"/>で撮る。外から見た絵は別のカメラで撮る。
    /// 場面は開くが保存しない。撮り終えたら場面1を開き直す
    /// </summary>
    public static class CheckSmokeHand
    {
        /// <summary>候補の一つ。煙草の唇の側の端の位置と煙草の向きは目から見た右・上・前で書く</summary>
        struct Try
        {
            public string name;
            /// <summary>trueなら指を映り込みの煙草と同じ形にして煙草を指の間に通す。falseなら組み立てた時の持ち方のまま</summary>
            public bool pinch;
            public Vector3 end;
            public Vector3 outward;
            /// <summary>指の向きの真上から左への傾き。度</summary>
            public float tilt;
        }

        static readonly Try[] Defaults =
        {
            Make("p01", true, 0.015f, -0.075f, 0.10f, 0.35f, 0.18f, 1f, 60f),
            Make("p02", true, 0.015f, -0.085f, 0.14f, 0.35f, 0.18f, 1f, 60f),
            Make("p03", true, 0.015f, -0.095f, 0.18f, 0.35f, 0.18f, 1f, 60f),
            Make("p04", true, 0.015f, -0.105f, 0.22f, 0.35f, 0.18f, 1f, 60f),
            Make("p05", true, 0.015f, -0.085f, 0.14f, 0.20f, 0.35f, 1f, 60f),
            Make("p06", true, 0.015f, -0.095f, 0.18f, 0.20f, 0.35f, 1f, 60f),
            Make("p07", true, 0.015f, -0.085f, 0.14f, 0.35f, 0.18f, 1f, 35f),
            Make("p08", true, 0.015f, -0.095f, 0.18f, 0.35f, 0.18f, 1f, 80f),
            Make("p09", true, 0.030f, -0.100f, 0.16f, 0.50f, 0.10f, 1f, 60f),
            Make("p10", true, 0.000f, -0.120f, 0.20f, 0.15f, 0.30f, 1f, 50f),
            Make("b11", false, 0.015f, -0.085f, 0.14f, 0.35f, 0.18f, 1f, 60f),
            Make("b12", false, 0.015f, -0.095f, 0.18f, 0.35f, 0.18f, 1f, 90f),
            Make("b13", false, 0.015f, -0.095f, 0.18f, 0.35f, 0.18f, 1f, 0f),
            Make("p14", true, 0.016f, -0.074f, 0.021f, 0.35f, 0.18f, 1f, 60f),
            Make("p15", true, 0.020f, -0.090f, 0.16f, 0.35f, 0.18f, 1f, 30f),
            Make("p16", true, 0.020f, -0.090f, 0.16f, 0.35f, 0.18f, 1f, 10f),
            Make("p17", true, 0.040f, -0.110f, 0.20f, 0.50f, 0.30f, 1f, 40f),
        };

        /// <summary>腕の全体を見るために下を向く角。度</summary>
        const float DownPitch = 30f;

        static Try Make(string name, bool pinch, float x, float y, float z, float ox, float oy, float oz, float tilt)
        {
            return new Try { name = name, pinch = pinch, end = new Vector3(x, y, z), outward = new Vector3(ox, oy, oz), tilt = tilt };
        }

        [MenuItem("HalfAware/Shoot the smoking hand", false, 214)]
        public static void Menu()
        {
            Debug.Log(ShootAll(Path.Combine(Path.GetTempPath(), "HalfAwareSmokeHand"), null));
        }

        /// <summary>
        /// batchmodeから呼ぶ入口。-shotsの次に書いたフォルダへ撮る。-triesの次に候補を書けば既定の候補の代わりに使う。
        /// 候補は「名前,pまたはb,端の右,上,前,向きの右,上,前,傾き」を「;」でつなぐ
        /// </summary>
        public static void Batch()
        {
            var dir = Path.Combine(Path.GetTempPath(), "HalfAwareSmokeHand");
            string tries = null;
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-shots") dir = args[i + 1];
                if (args[i] == "-tries") tries = args[i + 1];
            }
            var log = ShootAll(dir, tries);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "shots.txt"), log);
            Debug.Log(log);
        }

        static Try[] Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return Defaults;
            var list = new List<Try>();
            foreach (var one in text.Split(';'))
            {
                var f = one.Trim().Split(',');
                if (f.Length != 9) continue;
                Func<int, float> n = i => float.Parse(f[i].Trim(), CultureInfo.InvariantCulture);
                list.Add(Make(f[0].Trim(), f[1].Trim() == "p", n(2), n(3), n(4), n(5), n(6), n(7), n(8)));
            }
            return list.ToArray();
        }

        public static string ShootAll(string dir, string tries)
        {
            if (EditorApplication.isPlaying) return "再生中は撮らない";
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) return "開いているシーンに未保存の変更がある: " + active.path;
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            var deferred = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                Rest(dir, Parse(tries), log);
            }
            catch (Exception e)
            {
                log.AppendLine("例外: " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = deferred;
                CheckRoom.Daze(0f, 0f);
                EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            }
            return log.ToString();
        }

        static void Rest(string dir, Try[] tries, StringBuilder log)
        {
            EditorSceneManager.OpenScene(BuildRest.ScenePath, OpenSceneMode.Single);
            var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var player = flow.Player;
            var director = UnityEngine.Object.FindFirstObjectByType<RestDirector>(FindObjectsInactive.Include);
            var dso = new SerializedObject(director);
            var seatEye = dso.FindProperty("seatEyeHeight").floatValue;
            var held = dso.FindProperty("heldCigarette").objectReferenceValue as GameObject;
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            var an = pose.Animator;
            var body = pose.transform;
            pose.Bind();
            pose.Apply();
            var screen = UnityEngine.Object.FindFirstObjectByType<TerminalScreen>(FindObjectsInactive.Include);
            if (screen != null) screen.LightNow();
            var foot = player.transform.position;
            var limit = HeadTurn.DefaultLimit;
            player.PlaceAt(foot, 0f, limit, 0f, 0f, seatEye);
            var eye = player.Eye;
            var cam = eye.GetComponentInChildren<Camera>(true);
            if (held != null) held.SetActive(true);

            var upper = an.GetBoneTransform(HumanBodyBones.RightUpperArm);
            var lower = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = an.GetBoneTransform(HumanBodyBones.RightHand);
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            var lipA = Deep(body, "Bip01 MUpperLip");
            var lipB = Deep(body, "Bip01 MBottomLip");
            var rest = ArmReach.RestOf(SkinPoint.BodyOf(an), upper, lower, hand);
            var cig = held != null ? held.transform : null;
            var cables = UnityEngine.Object.FindObjectsByType<Cable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            // エディタでは一度描いた後にボーンを動かしても肌が描き直されない。描くたびにボーンから組み直させる
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
            // 頭は影だけを落とす写しで持っている。外から見る時だけ頭として描く
            var shadow = body.Find("HeadShadow");
            var headSkin = shadow != null ? shadow.GetComponent<SkinnedMeshRenderer>() : null;
            var points = body.GetComponentsInChildren<SkinPoint>(true);

            // 座った形のボーンと煙草の置き方を覚える。候補ごとにここへ戻す
            var all = body.GetComponentsInChildren<Transform>(true);
            var keepPos = new Vector3[all.Length];
            var keepRot = new Quaternion[all.Length];
            for (var i = 0; i < all.Length; i++) { keepPos[i] = all[i].localPosition; keepRot[i] = all[i].localRotation; }
            Action restore = () =>
            {
                for (var i = 0; i < all.Length; i++) { all[i].localPosition = keepPos[i]; all[i].localRotation = keepRot[i]; }
            };

            // 体の寸法と目から見た位置
            Func<Vector3, string> E = p => eye.InverseTransformPoint(p).ToString("F3");
            log.AppendLine("目: " + eye.position.ToString("F3") + " 向き " + eye.rotation.eulerAngles.ToString("F1")
                + " 視野 " + (cam != null ? cam.fieldOfView.ToString("F1") : "?") + " 手前の限り " + (cam != null ? cam.nearClipPlane.ToString("F3") : "?"));
            log.AppendLine("体の根: " + body.position.ToString("F3") + " 向き " + body.rotation.eulerAngles.ToString("F1"));
            log.AppendLine("以下は目から見た右・上・前（m）");
            if (head != null) log.AppendLine("頭のボーン: " + E(head.position));
            if (lipA != null && lipB != null) log.AppendLine("唇: " + E((lipA.position + lipB.position) * 0.5f));
            log.AppendLine("右の肩: " + E(upper.position) + " 肘: " + E(lower.position) + " 手首: " + E(hand.position));
            log.AppendLine("上腕の長さ " + Vector3.Distance(upper.position, lower.position).ToString("F3")
                + " 前腕の長さ " + Vector3.Distance(lower.position, hand.position).ToString("F3"));
            if (cig != null)
            {
                var tip = cig.Find(HandCigarette.TipName);
                log.AppendLine("置いた手の煙草: 挟む所 " + E(cig.position) + " 向き " + eye.InverseTransformDirection(cig.up).ToString("F2")
                    + (tip != null ? " 火の先 " + E(tip.position) : ""));
            }
            foreach (var c in cables)
            {
                var so = new SerializedObject(c);
                var from = so.FindProperty("from").objectReferenceValue as Transform;
                var to = so.FindProperty("to").objectReferenceValue as Transform;
                log.AppendLine("ケーブル " + PathOf(c.transform) + ": 端 " + (from != null ? PathOf(from) : "無し") + " と " + (to != null ? PathOf(to) : "無し")
                    + " 巻き取り " + so.FindProperty("reel").boolValue);
            }

            // 映り込みの煙草と同じ指の形と挟む所
            var note = new StringBuilder();
            var arm = PlaceProtagonist.SolveSmokingArm(pose.gameObject, note);
            log.Append(note);
            if (arm == null) { log.AppendLine("映り込みの腕を解けなかった"); return; }
            var chain = new List<Transform>();
            foreach (var name in arm.names) chain.Add(Deep(upper, name) ?? (upper.name == name ? upper : null));
            log.AppendLine("挟む所（手のボーンから見た位置）: " + arm.holdLocal.ToString("F5") + " 向き " + arm.holdTurn.ToString("F5"));
            for (var i = 0; i < chain.Count; i++)
                if (chain[i] != null)
                    log.AppendLine("ボーン " + arm.names[i] + (chain[i].IsChildOf(hand) && chain[i] != hand ? " 指" : " 腕")
                        + " 唇 " + arm.lips[i].ToString("F5") + " 脇 " + arm.aside[i].ToString("F5") + " 座った形 " + chain[i].localRotation.ToString("F5"));

            // ケーブルは再生中だけ張られる。撮る前に自分で張る
            var flags = BindingFlags.NonPublic | BindingFlags.Instance;
            var awake = typeof(Cable).GetMethod("Awake", flags);
            var late = typeof(Cable).GetMethod("LateUpdate", flags);
            var strung = true;
            try { foreach (var c in cables) awake.Invoke(c, null); }
            catch (Exception e) { strung = false; log.AppendLine("ケーブルを張れなかった: " + e.Message); }
            Action settle = () =>
            {
                foreach (var p in points) p.Follow();
                if (!strung) return;
                foreach (var c in cables) late.Invoke(c, null);
            };

            // 外から見る時だけ点ける明かり。唇と目の所には印を置く
            var lamp = new GameObject("CheckSmokeHandLamp") { hideFlags = HideFlags.DontSave };
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;
            var marks = new List<GameObject>();
            Func<Vector3, GameObject> mark = at =>
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.hideFlags = HideFlags.DontSave;
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.transform.position = at;
                go.transform.localScale = Vector3.one * 0.016f;
                marks.Add(go);
                return go;
            };
            if (lipA != null && lipB != null) mark((lipA.position + lipB.position) * 0.5f);
            mark(eye.position);
            Action<bool> outside = on =>
            {
                lamp.SetActive(on);
                foreach (var m in marks) m.SetActive(on);
                if (headSkin != null)
                    headSkin.shadowCastingMode = on ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            };
            outside(false);
            Camera probe = null;
            try
            {
                var pgo = new GameObject("CheckSmokeHandProbe") { hideFlags = HideFlags.HideAndDontSave };
                probe = pgo.AddComponent<Camera>();
                if (cam != null) probe.CopyFrom(cam);
                probe.enabled = false;
                probe.nearClipPlane = 0.03f;
                probe.fieldOfView = 50f;

                // 場面を開いて最初の1枚はモニターが違う色で写る事があるので撮って捨てる
                var first = Path.Combine(dir, "first.png");
                CheckRoom.Shoot(first, null);
                if (File.Exists(first)) File.Delete(first);

                var pack = Item(RoomIds.Cigarette);
                var lead = new SerializedObject(player).FindProperty("eyeLead").floatValue;
                var want = Gaze.Toward(foot, 0f, false, new Vector3(0f, seatEye, lead), pack.position);
                var packYaw = Mathf.Clamp(Mathf.DeltaAngle(0f, want.x), -limit, limit);
                var packPitch = PlayerController.ClampPitch(want.y);
                log.AppendLine("煙草の箱を見る向き: 左右 " + packYaw.ToString("F1") + " 上下 " + packPitch.ToString("F1"));

                // 手を置いたままの絵
                restore();
                player.PlaceAt(foot, 0f, limit, 0f, 0f, seatEye);
                settle();
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, "rest_front.png"), null));
                player.PlaceAt(foot, 0f, limit, packYaw, packPitch, seatEye);
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, "rest_pack.png"), null));
                player.PlaceAt(foot, 0f, limit, 0f, 0f, seatEye);
                log.AppendLine(Outside(probe, body, head, outside, Path.Combine(dir, "rest")));

                // 映り込みと同じ唇に当てた形をそのまま当てた絵
                restore();
                for (var i = 0; i < chain.Count; i++) if (chain[i] != null) chain[i].localRotation = arm.lips[i];
                Seat(cig, hand, arm);
                settle();
                float trueForearm, trueWrist;
                ArmReach.Twists(lower, hand, rest, out trueForearm, out trueWrist);
                log.AppendLine("映り込みの形: 手首 " + E(hand.position) + (cig != null ? " 煙草の挟む所 " + E(cig.position) : "")
                    + " 手首の曲がり " + ArmReach.WristBend(lower, hand, rest).ToString("F0") + " 度 ひねり 前腕 " + trueForearm.ToString("F0") + " 手首 " + trueWrist.ToString("F0"));
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, "true_front.png"), null));
                log.AppendLine(Outside(probe, body, head, outside, Path.Combine(dir, "true")));

                foreach (var t in tries)
                {
                    foreach (var view in new[] { "front", "pack", "down" })
                    {
                        restore();
                        var yaw = view == "pack" ? packYaw : 0f;
                        var pitch = view == "pack" ? packPitch : view == "down" ? DownPitch : 0f;
                        player.PlaceAt(foot, 0f, limit, yaw, pitch, seatEye);
                        var line = Reach(t, eye, body, an, upper, lower, hand, rest, cig, arm, chain);
                        settle();
                        log.AppendLine(t.name + " " + view + ": " + line);
                        log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, t.name + "_" + view + ".png"), null));
                        if (view == "front") log.AppendLine(Outside(probe, body, head, outside, Path.Combine(dir, t.name)));
                    }
                }
            }
            finally
            {
                if (probe != null) UnityEngine.Object.DestroyImmediate(probe.gameObject);
                UnityEngine.Object.DestroyImmediate(lamp);
                foreach (var m in marks) UnityEngine.Object.DestroyImmediate(m);
            }
        }

        /// <summary>
        /// 右腕を候補の形にする。煙草の唇の側の端を目から見たt.endへ置いて煙草をt.outwardへ向ける。
        /// 返すのは狙いからの外れや手首の曲がりを書いた1行
        /// </summary>
        static string Reach(Try t, Transform eye, Transform body, Animator an, Transform upper, Transform lower, Transform hand,
            ArmReach.Rest rest, Transform cig, PlaceProtagonist.SmokingArm arm, List<Transform> chain)
        {
            Vector3 holdOffset, axisLocal;
            if (t.pinch)
            {
                for (var i = 0; i < chain.Count; i++)
                    if (chain[i] != null && chain[i] != hand && chain[i].IsChildOf(hand)) chain[i].localRotation = arm.lips[i];
                Seat(cig, hand, arm);
                holdOffset = Quaternion.Inverse(hand.rotation) * (hand.TransformPoint(arm.holdLocal) - hand.position);
                axisLocal = arm.holdTurn * Vector3.up;
            }
            else
            {
                if (cig == null) return "煙草が無い";
                holdOffset = Quaternion.Inverse(hand.rotation) * (cig.position - hand.position);
                axisLocal = Quaternion.Inverse(hand.rotation) * cig.up;
            }
            var fingerLocal = Quaternion.Inverse(hand.rotation) * BodyPoser.FingerDir(an, false);
            var outward = eye.TransformDirection(t.outward.normalized);
            var fingers = Quaternion.AngleAxis(t.tilt, eye.forward) * eye.up;
            var local = Quaternion.LookRotation(axisLocal, Vector3.ProjectOnPlane(fingerLocal, axisLocal));
            var world = Quaternion.LookRotation(outward, Vector3.ProjectOnPlane(fingers, outward));
            var handRotation = world * Quaternion.Inverse(local);
            var end = eye.TransformPoint(t.end);
            var handPosition = end + outward * PlaceProtagonist.HoldFromEnd - handRotation * holdOffset;
            var e = PlaceProtagonist.ElbowPole;
            var pole = upper.position + body.right * e.x + body.up * e.y + body.forward * e.z;
            var far = Vector3.Distance(upper.position, handPosition);
            var length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            ArmReach.Solve(upper, lower, hand, handPosition, pole, 1f, handRotation);
            ArmReach.Untwist(lower, hand, rest, ArmReach.TwistShare);
            float forearm, wrist;
            ArmReach.Twists(lower, hand, rest, out forearm, out wrist);
            return "肩から手首 " + far.ToString("F3") + "（腕の長さ " + length.ToString("F3") + "）外れ " + (Vector3.Distance(hand.position, handPosition) * 1000f).ToString("F0") + " mm"
                + " 手首の曲がり " + ArmReach.WristBend(lower, hand, rest).ToString("F0") + " 度 ひねり 前腕 " + forearm.ToString("F0") + " 手首 " + wrist.ToString("F0")
                + " 手首（目から）" + eye.InverseTransformPoint(hand.position).ToString("F3") + " 肘 " + eye.InverseTransformPoint(lower.position).ToString("F3");
        }

        /// <summary>煙草を映り込みと同じ挟む所へ置く</summary>
        static void Seat(Transform cig, Transform hand, PlaceProtagonist.SmokingArm arm)
        {
            if (cig == null) return;
            cig.SetPositionAndRotation(hand.TransformPoint(arm.holdLocal), hand.rotation * arm.holdTurn);
        }

        /// <summary>
        /// 体の右前と真横の2か所から頭と胸の辺りを見て撮る。明かりと印と頭はこの間だけ点ける。
        /// 絵はpathに_out.pngと_side.pngを付けた名前で書く
        /// </summary>
        static string Outside(Camera probe, Transform body, Transform head, Action<bool> outside, string path)
        {
            var at = (head != null ? head.position : body.position + body.up * 1.1f) - body.up * 0.1f + body.forward * 0.08f;
            var note = "";
            outside(true);
            try
            {
                foreach (var view in new[] { "out", "side" })
                {
                    var from = view == "out"
                        ? at + body.right * 0.38f + body.forward * 0.62f + body.up * 0.1f
                        : at + body.right * 0.85f + body.forward * 0.05f;
                    probe.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from, Vector3.up));
                    var shot = CheckDiveSky.Grab(probe, 640, 360);
                    try
                    {
                        File.WriteAllBytes(path + "_" + view + ".png", shot.EncodeToPNG());
                        note += "撮った " + path + "_" + view + ".png ";
                    }
                    finally
                    {
                        UnityEngine.Object.DestroyImmediate(shot);
                    }
                }
            }
            finally
            {
                outside(false);
            }
            return note;
        }

        static Transform Item(string id)
        {
            foreach (var item in UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.Id == id) return item.transform;
            throw new Exception("対象が無い: " + id);
        }

        static Transform Deep(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        static string PathOf(Transform t)
        {
            var s = t.name;
            for (var p = t.parent; p != null; p = p.parent) s = p.name + "/" + s;
            return s;
        }
    }
}
