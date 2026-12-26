using System;
using System.IO;
using System.Text;
using HalfAware.EditorTools.Study;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 煙草を口元へ運ぶ右手（<see cref="SmokeArm"/>）を場面5と場面7で撮って確認する。再生せずに場面を開いて腕を動かして撮る。
    /// 撮るのは上がる途中の形、上げきって上下左右を見た形、外から見た腕と体、煙が手に重なった絵。
    /// 一人称の絵は<see cref="CheckRoom.Shoot(string, CheckRoom.Stage)"/>で撮る。外から見た絵は別のカメラで撮る。
    /// 場面は開くが保存しない。撮り終えたら場面1を開き直す
    /// </summary>
    public static class CheckSmokeHand
    {
        /// <summary>見回す向き。左右は右が正で上下は下が正。度</summary>
        struct View
        {
            public string name;
            public float yaw;
            public float pitch;
        }

        /// <summary>上がる途中を撮る上がり具合</summary>
        static readonly float[] Weights = { 0f, 0.25f, 0.5f, 0.75f, 1f };

        /// <summary>上げきった手を見回して撮る向き。上下左右の向けられる上限と斜め</summary>
        static readonly View[] Around =
        {
            Look("down", 0f, PlayerController.PitchDownLimit),
            Look("up", 0f, -40f),
            Look("left", -HeadTurn.DefaultLimit, 0f),
            Look("right", HeadTurn.DefaultLimit, 0f),
            Look("leftdown", -45f, 25f),
            Look("rightdown", 45f, 25f),
        };

        static View Look(string name, float yaw, float pitch)
        {
            return new View { name = name, yaw = yaw, pitch = pitch };
        }

        [MenuItem("HalfAware/Shoot the smoking hand", false, 214)]
        public static void Menu()
        {
            Debug.Log(ShootAll(Path.Combine(Path.GetTempPath(), "HalfAwareSmokeHand")));
        }

        /// <summary>撮れなかった時や形が合っていない時にログへ書く行の頭</summary>
        const string Problem = "問題: ";

        /// <summary>batchmodeから呼ぶ入口。-shotsの次に書いたフォルダへ撮る。問題があれば例外を投げて終了コードを0以外にする</summary>
        public static void Batch()
        {
            var dir = Path.Combine(Path.GetTempPath(), "HalfAwareSmokeHand");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            var log = ShootAll(dir);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "shots.txt"), log);
            Debug.Log(log);
            if (log.Contains(Problem)) throw new Exception("煙草を持つ手の撮影に問題がある。" + Path.Combine(dir, "shots.txt") + " を読む");
        }

        public static string ShootAll(string dir)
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
                ShootScene(dir, "rest", BuildRest.ScenePath, typeof(RestDirector), log);
                ShootScene(dir, "notice", BuildNotice.ScenePath, typeof(NoticeDirector), log);
            }
            catch (Exception e)
            {
                log.AppendLine(Problem + "例外 " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = deferred;
                CheckRoom.Daze(0f, 0f);
                EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            }
            return log.ToString();
        }

        /// <summary>場面を開いて撮る。絵の名前はtagで始める。directorは指に挟んだ煙草を持つ演出の型</summary>
        static void ShootScene(string dir, string tag, string scenePath, Type director, StringBuilder log)
        {
            EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
            log.AppendLine("---- " + scenePath);
            var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var player = flow.Player;
            var dso = new SerializedObject(UnityEngine.Object.FindFirstObjectByType(director, FindObjectsInactive.Include));
            var seat = dso.FindProperty("seatEyeHeight") ?? new SerializedObject(flow).FindProperty("seatEyeHeight");
            var seatEye = seat.floatValue;
            var held = dso.FindProperty("heldCigarette").objectReferenceValue as GameObject;
            if (held == null) { log.AppendLine(Problem + "指に挟んだ煙草が無い"); return; }
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            var an = pose.Animator;
            var body = pose.transform;
            pose.Bind();
            pose.Apply();
            var screen = UnityEngine.Object.FindFirstObjectByType<TerminalScreen>(FindObjectsInactive.Include);
            if (screen != null) screen.LightNow();
            CheckRoom.Daze(0f, 0f);
            var foot = player.transform.position;
            var limit = HeadTurn.DefaultLimit;
            player.PlaceAt(foot, 0f, limit, 0f, 0f, seatEye);
            var eye = player.Eye;
            var cam = eye.GetComponentInChildren<Camera>(true);
            held.SetActive(true);
            var cig = held.transform;

            var lower = an.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var hand = an.GetBoneTransform(HumanBodyBones.RightHand);
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            var rest = ArmReach.RestOf(SkinPoint.BodyOf(an), an.GetBoneTransform(HumanBodyBones.RightUpperArm), lower, hand);
            var cables = UnityEngine.Object.FindObjectsByType<Cable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
            // エディタでは一度描いた後にボーンを動かしても肌が描き直されない。描くたびにボーンから組み直させる
            foreach (var smr in body.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
            // 頭は影だけを落とす写しで持っている。外から見る時だけ頭として描く
            var shadow = body.Find("HeadShadow");
            var headSkin = shadow != null ? shadow.GetComponent<SkinnedMeshRenderer>() : null;
            var points = body.GetComponentsInChildren<SkinPoint>(true);

            // 座った形のボーンと煙草の位置を覚える。1枚ごとにここへ戻す
            var all = body.GetComponentsInChildren<Transform>(true);
            var keepPos = new Vector3[all.Length];
            var keepRot = new Quaternion[all.Length];
            for (var i = 0; i < all.Length; i++) { keepPos[i] = all[i].localPosition; keepRot[i] = all[i].localRotation; }

            // 形のアセットが今の主人公から解いた形と合っているか
            if (!BuildSmokeArm.Matches(pose, log))
                log.AppendLine(Problem + "形のアセットが今の主人公と合っていない。HalfAware/Build the smoking arm を走らせ直す");
            var shape = Resources.Load<SmokeArmPose>(SmokeArmPose.Path);
            var arm = pose.gameObject.AddComponent<SmokeArm>();
            if (shape == null || !arm.Bind(pose, eye, cig))
            {
                log.AppendLine(Problem + "腕を動かす部品がボーンか形のアセットを見つけられなかった。HalfAware/Build the smoking arm を先に走らせる");
                return;
            }

            // 外から見る時だけ点ける明かり
            var lamp = new GameObject("CheckSmokeHandLamp") { hideFlags = HideFlags.DontSave };
            var light = lamp.AddComponent<Light>();
            light.type = LightType.Directional;
            light.intensity = 1.4f;
            light.shadows = LightShadows.None;
            Action<bool> outside = on =>
            {
                lamp.SetActive(on);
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

                // 1枚を撮る。座った形へ戻して向きを決めて腕を上がり具合weightの形にする。withOutsideなら外からも撮る
                Action<string, float, View, bool> shoot = (name, weight, view, withOutside) =>
                {
                    for (var i = 0; i < all.Length; i++) { all[i].localPosition = keepPos[i]; all[i].localRotation = keepRot[i]; }
                    player.PlaceAt(foot, 0f, limit, view.yaw, view.pitch, seatEye);
                    arm.Pose(weight);
                    foreach (var p in points) p.Follow();
                    // ケーブルは再生中だけ張られる。撮る前に張り直す
                    foreach (var c in cables) BodyStudy.CablePoints(c);

                    float forearm, wrist;
                    ArmReach.Twists(lower, hand, rest, out forearm, out wrist);
                    var path = Path.Combine(dir, tag + "_" + name);
                    log.AppendLine(name + ": 上がり具合 " + weight.ToString("F2") + " 向き 左右 " + view.yaw.ToString("F0") + " 上下 " + view.pitch.ToString("F0")
                        + (weight > 0f ? " 煙草の端の外れ " + (Vector3.Distance(cig.position - cig.up * shape.FromEnd, arm.LipsAt) * 1000f).ToString("F0") + " mm" : "")
                        + " 手首の曲がり " + ArmReach.WristBend(lower, hand, rest).ToString("F0") + " 度 ひねり 前腕 " + forearm.ToString("F0") + " 手首 " + wrist.ToString("F0")
                        + " 目から見た手首 " + eye.InverseTransformPoint(hand.position).ToString("F3") + " 肘 " + eye.InverseTransformPoint(lower.position).ToString("F3"));
                    log.AppendLine(CheckRoom.Shoot(path + ".png", null));
                    if (withOutside) log.AppendLine(Outside(probe, body, head, outside, path));
                };

                // 場面を開いて最初の1枚はモニターが違う色で写る事があるので撮って捨てる
                var first = Path.Combine(dir, "first.png");
                CheckRoom.Shoot(first, null);
                if (File.Exists(first)) File.Delete(first);

                var front = Look("front", 0f, 0f);
                foreach (var w in Weights)
                {
                    var name = "w" + Mathf.RoundToInt(w * 100f).ToString("000");
                    shoot(name + "_front", w, front, true);
                    if (w > 0f && w < 1f) shoot(name + "_down", w, Around[0], false);
                }

                // 煙が手に重なった絵。指先の一筋（場面7）と口元の煙（場面5）を流れている形まで進めて撮る。
                // 腕は直前に撮った正面の上げきった形のまま使う
                var puffs = UnityEngine.Object.FindFirstObjectByType<SmokePuffs>(FindObjectsInactive.Include);
                if (puffs != null)
                {
                    var tip = cig.Find(HandCigarette.TipName);
                    var strands = puffs.MakeStrands(tip != null ? tip : cig, eye.position);
                    foreach (var strand in strands) strand.Simulate(strand.main.startLifetime.constantMax, true, true);
                    log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, tag + "_w100_wisp.png"), null));
                    foreach (var strand in strands) UnityEngine.Object.DestroyImmediate(strand.gameObject);
                    var mouthSmoke = new SerializedObject(puffs).FindProperty("puffs").objectReferenceValue as ParticleSystem;
                    if (mouthSmoke != null)
                    {
                        mouthSmoke.Simulate(mouthSmoke.main.startLifetime.constantMax, true, true);
                        log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, tag + "_w100_mouth.png"), null));
                        mouthSmoke.Clear(true);
                    }
                }

                foreach (var view in Around) shoot("w100_" + view.name, 1f, view, true);
            }
            finally
            {
                if (probe != null) UnityEngine.Object.DestroyImmediate(probe.gameObject);
                UnityEngine.Object.DestroyImmediate(lamp);
                UnityEngine.Object.DestroyImmediate(arm);
            }
        }

        /// <summary>
        /// 体の右前と真横の2か所から頭と胸の辺りを見て撮る。明かりと頭はこの間だけ点ける。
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
    }
}
