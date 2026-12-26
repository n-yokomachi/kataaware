using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 煙草を口元へ運ぶ右手を、再生しながら 1/30 秒ずつ書き出して撮る。
    /// <see cref="SmokeInput"/> から始めるので、手を上げる速さ・目への遅れ・目の漂いが、遊ぶ時と同じ順に掛かる。
    /// 再生モードに入って終わるまで戻らないので、エディタを閉じずに（-quit を付けずに）起動する。終わると自分で閉じる
    /// </summary>
    public static class CheckSmokePlay
    {
        const string On = "CheckSmokePlay.on", Dir = "CheckSmokePlay.dir", Left = "CheckSmokePlay.left", Film = "CheckSmokePlay.film";
        const int Fps = 30;

        /// <summary>dir へ書く。scenes は場面のファイルの名（Rest,Notice）、film が 1 なら絵も撮る</summary>
        public static string Go(string dir, string scenes, int film)
        {
            Directory.CreateDirectory(dir);
            SessionState.SetBool(On, true);
            SessionState.SetString(Dir, dir);
            SessionState.SetString(Left, scenes);
            SessionState.SetInt(Film, film);
            Next();
            return "再生へ";
        }

        static void Next()
        {
            var left = SessionState.GetString(Left, "").Split(',');
            EditorSceneManager.OpenScene("Assets/Scenes/" + left[0] + ".unity", OpenSceneMode.Single);
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            if (!SessionState.GetBool(On, false)) return;
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode) Begin();
                if (s != PlayModeStateChange.EnteredEditMode) return;
                var left = SessionState.GetString(Left, "");
                var at = left.IndexOf(',');
                if (at < 0) { SessionState.SetBool(On, false); EditorApplication.Exit(0); return; }
                SessionState.SetString(Left, left.Substring(at + 1));
                Next();
            };
        }

        static IEnumerator<int> run;
        static int last;
        static double began;

        static void Begin()
        {
            Time.captureFramerate = Fps;
            began = EditorApplication.timeSinceStartup;
            run = Run(SessionState.GetString(Dir, ""), SessionState.GetString(Left, "").Split(',')[0], SessionState.GetInt(Film, 0) > 0).GetEnumerator();
            last = -1;
            EditorApplication.update += Step;
        }

        static void Step()
        {
            if (!EditorApplication.isPlaying || Time.frameCount == last) return;
            last = Time.frameCount;
            var more = false;
            try { more = run.MoveNext() && EditorApplication.timeSinceStartup - began < 1200; }
            catch (Exception e) { Debug.LogException(e); }
            if (more) return;
            EditorApplication.update -= Step;
            Time.captureFramerate = 0;
            EditorApplication.ExitPlaymode();
        }

        static IEnumerable<int> Run(string dir, string scene, bool film)
        {
            for (var i = 0; i < 10; i++) yield return 0;
            var flow = Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var player = flow.Player;
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            var cigarette = Object.FindFirstObjectByType<Cigarette>(FindObjectsInactive.Include);
            var director = scene == "Rest" ? (Object)Object.FindFirstObjectByType<RestDirector>() : Object.FindFirstObjectByType<NoticeDirector>();
            var held = new SerializedObject(director).FindProperty("heldCigarette").objectReferenceValue as GameObject;
            held.SetActive(true);
            pose.Seated = true;
            var sway = Object.FindFirstObjectByType<EyeSway>(FindObjectsInactive.Include);
            var body = new MotionBones.Body(pose.Animator, pose.transform);
            var tip = held.transform.Find(HandCigarette.TipName);
            var yaw = player.transform.eulerAngles.y;
            var foot = player.transform.position;
            var height = player.EyeHeight;
            var shadow = pose.transform.Find("HeadShadow");
            var head = shadow != null ? shadow.GetComponent<SkinnedMeshRenderer>() : null;

            var wrist = pose.Animator.GetBoneTransform(HumanBodyBones.RightLowerArm);
            var cable = Array.Find(Object.FindObjectsByType<Cable>(FindObjectsSortMode.None), c => c.EndsOn(wrist));
            var strands = new StringBuilder();
            var rows = new StringBuilder();
            var binds = new StringBuilder();
            Gazes(dir, scene, director, player);
            foreach (var form in Forms.Split(','))
            {
                binds.Append(scene).Append('\t').Append(0).Append('\t').Append(form);
                body.Bind(binds);
                binds.AppendLine();
                if (sway != null) sway.enabled = form != "noSway";
                var played = form == "play";
                if (played)
                    foreach (var step in Examine(flow, player, director, NoticeIds.Smoke)) yield return step;
                var input = new SmokeInput();
                if (!played) input.Open(cigarette, held);
                var arm = pose.GetComponent<SmokeArm>();
                var folder = Path.Combine(dir, scene + "_" + form);
                if (film) Directory.CreateDirectory(folder);
                // 一口目は長く押す。吐き終わる前から押したままにして、二口目へ続ける。三口目は短く離す
                // 視線の角ごとの回は、下ろし終えるまでの一口だけ
                var fixedGaze = form[0] == 'p' && !played;
                for (var k = 0; k < (fixedGaze || played ? 4 : 11) * Fps; k++)
                {
                    var t = k / (float)Fps;
                    input.Forced = t >= 0.5f && t < 2.3f || t >= 5.0f && t < 7.2f || t >= 9.6f && t < 9.7f;
                    float turn = 0f, down = 0f;
                    if (form == "look")
                    {
                        // 吸う間に左右へ 40 度、上下へ見回す
                        turn = 40f * Mathf.Sin((t - 0.6f) * 2.6f) * Mathf.Clamp01((t - 0.6f) * 3f);
                        down = 18f * Mathf.Sin((t - 0.6f) * 1.7f) * Mathf.Clamp01((t - 0.6f) * 3f);
                    }
                    if (fixedGaze)
                    {
                        var at2 = form.Substring(1).Split('y');
                        down = float.Parse(at2[0], CultureInfo.InvariantCulture);
                        turn = float.Parse(at2[1], CultureInfo.InvariantCulture);
                    }
                    if (played) Hold(director, input.Forced);
                    else
                    {
                        player.PlaceAt(foot, yaw, HeadTurn.DefaultLimit, turn, down, height);
                        input.Step(flow, cigarette, true);
                    }
                    yield return 0;
                    var eye = TitleShots.Main().transform;
                    rows.Append(form).Append('\t').Append(scene).Append("\t0\t").Append(form).Append('\t').Append(k).Append('\t').Append(cigarette.Drawing ? 1 : 0).Append("\t1");
                    body.Row(rows);
                    Put(rows, eye.position);
                    var q = eye.rotation;
                    rows.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.000000}\t{1:0.000000}\t{2:0.000000}\t{3:0.000000}", q.x, q.y, q.z, q.w);
                    Put(rows, tip != null ? tip.position : held.transform.position);
                    Put(rows, arm != null ? arm.LipsAt : Vector3.zero);
                    rows.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.0000}", arm != null ? arm.Weight : -1f);
                    rows.AppendLine();
                    if (cable != null && cable.Path != null)
                    {
                        strands.Append(form).Append('\t').Append(k);
                        foreach (var p in cable.Path) Put(strands, p);
                        strands.AppendLine();
                    }
                    // 視線の角ごとの回は、上げる・吸う・下ろすを1こまも抜かずに撮る
                    if (!film || !fixedGaze && !played && k % 2 != 0) continue;
                    MotionBones.Shoot(Path.Combine(folder, string.Format("eye_{0:000}.png", k)), eye.position, eye.rotation, false, 0f);
                    if (fixedGaze && form != "p35y0") continue;
                    if (head != null) head.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    var at = foot + Vector3.up * (height - 0.12f) + player.transform.forward * 0.15f;
                    var from = at + player.transform.right * 1.0f + player.transform.forward * 0.1f;
                    MotionBones.Shoot(Path.Combine(folder, string.Format("side_{0:000}.jpg", k)), from, Quaternion.LookRotation(at - from), true, 50f);
                    if (head != null) head.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                }
                input.Close(flow, cigarette);
                if (played)
                {
                    Hold(director, false);
                    player.FreeLook(cigarette);
                }
                for (var i = 0; i < 90; i++) yield return 0;
            }
            File.WriteAllText(Path.Combine(dir, scene + "_rows.tsv"), rows.ToString());
            File.WriteAllText(Path.Combine(dir, scene + "_binds.tsv"), binds.ToString());
            File.WriteAllText(Path.Combine(dir, scene + "_cable.tsv"), strands.ToString());
            Debug.Log("CheckSmokePlay: " + scene + " を書いた");
        }

        /// <summary>
        /// 場面7で、本編と同じ順に煙草を調べる。ページを送り、目を煙草へ向け切って、長押しを受ける所まで進める。
        /// 調べた後は吐き終わるまで目線が煙草に留まるので、右手を見下ろしたまま腕が上がる
        /// </summary>
        static IEnumerable<int> Examine(SceneFlow flow, PlayerController player, Object director, string id)
        {
            Interactable item = null;
            for (var i = 0; i < 20 * Fps && item == null; i++)
            {
                Quiet(flow);
                item = Array.Find(Object.FindObjectsByType<Interactable>(FindObjectsInactive.Exclude, FindObjectsSortMode.None), x => x.Id == id);
                yield return 0;
            }
            if (item == null) throw new Exception("煙草の対象が開かない: " + id);
            player.Face(item.Position);
            player.HoldLook(Object.FindFirstObjectByType<Cigarette>(FindObjectsInactive.Include));
            director.GetType().GetMethod("OnExamined", Hidden).Invoke(director, new object[] { item });
            for (var i = 0; i < PlayerController.FaceSeconds * Fps + 10; i++) { Quiet(flow); yield return 0; }
        }

        const System.Reflection.BindingFlags Hidden = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;

        /// <summary>出ているページを閉じる</summary>
        static void Quiet(SceneFlow flow)
        {
            ((SubtitleQueue)typeof(SceneFlow).GetField("subtitles", Hidden).GetValue(flow)).Clear();
        }

        static void Hold(Object director, bool held)
        {
            director.GetType().GetMethod("HoldInteract").Invoke(director, new object[] { held });
        }

        /// <summary>撮る形。play（場面7だけ。本編と同じ順で調べて吸う）・still・noSway・look か、p下向きの角y右向きの角（度）</summary>
        static string Forms { get { return SessionState.GetString("CheckSmokePlay.forms", "still,noSway,look"); } }

        /// <summary>撮る形を選んでから <see cref="Go"/> と同じに始める</summary>
        public static string Grid(string dir, string scenes, string forms)
        {
            SessionState.SetString("CheckSmokePlay.forms", forms);
            return Go(dir, scenes, 1);
        }

        /// <summary>目から、その場面で見る物への角（下と右。度）を書く</summary>
        static void Gazes(string dir, string scene, Object director, PlayerController player)
        {
            var eye = TitleShots.Main().transform;
            var face = Quaternion.Euler(0f, player.transform.eulerAngles.y, 0f);
            var said = new StringBuilder(scene + " 始めの目 ");
            var now = Gaze.Angles(Vector3.zero, Quaternion.Inverse(face) * eye.forward);
            said.AppendLine(now.y.ToString("0.0") + " 下, " + now.x.ToString("0.0") + " 右  画角 " + TitleShots.Main().fieldOfView);
            Action<string, Vector3> put = (name, at) =>
            {
                var a = Gaze.Angles(Vector3.zero, Quaternion.Inverse(face) * (at - eye.position));
                said.AppendLine(name + " " + a.y.ToString("0.0") + " 下, " + a.x.ToString("0.0") + " 右");
            };
            foreach (var item in Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None)) put("対象 " + item.Id, item.transform.position);
            var p = new SerializedObject(director).GetIterator();
            while (p.NextVisible(true))
                if (p.propertyType == SerializedPropertyType.ObjectReference && p.objectReferenceValue is Transform) put("監督 " + p.propertyPath, ((Transform)p.objectReferenceValue).position);
            File.WriteAllText(Path.Combine(dir, scene + "_gaze.txt"), said.ToString());
        }

        static void Put(StringBuilder to, Vector3 v) { to.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.00000}\t{1:0.00000}\t{2:0.00000}", v.x, v.y, v.z); }
    }
}
