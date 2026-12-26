// 仮想のキーボードとマウスへ入力を送って通しプレイする道具。
//
// 場面ごとの操作
//   共通: 画面をクリックしてカーソルを掴む。字幕は読む時間を待って E で送る。二択は表示から 1.6 秒待って E。
//   場面1・2・3・5・7・8: 案内の対象まで歩いて見て E。煙草は E を 1.6 秒長押しして離す。
//   場面4: 相手のそばまで歩いて「話す」。会話が終わったら照合が済むのを待ち、次の人の板を見て「この人の記憶へ潜る」。
//          行き止まりでは「リストを見る」で開いたリストを E で決める。
//          「切断」が押せて、決めた人数を渡っていたら、ホイールを下へ回して「切断」を選び E。
//   場面6: 「聞き返す」で E。女性と庭を見回し、女性の板で E。
//   場面8の朝の道: W で走り、家が見えたら S を踏んだまま止まり続ける。
//   場面9: 近くの対象を順に調べる。閉じた門は開けて通る。最後にテーブルを調べる。
//   場面10: 片割れを見ながら W で歩み寄る。片割れが家へ戻ったら椅子まで歩いて見る。案内が出たら E。
//   エンディング: 見回すだけで進む。
//
// 自動操作が詰まった所と対処
//   場面4の歩いている人: 止まるまで見て待つ。待つ間は「引っかかった」の時間を数えない。
//   場面4の階段の途中や壁の陰の人: 胸か顔が見える所まで歩く。近すぎたら S で下がる。
//   場面4で同じ記憶へ戻った時: 時間を数え直す。前に入った時から数えると、すぐ「進まない」と出る。
//   場面9のテーブル: 角度が合わず調べられないことがある。時間で諦めて寄り直す。
//   「引っかかった」が出た時: 次の升目を避けて道を探し直す。位置と絵を見てコライダーの問題かを確認する。

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 再生モードの通しプレイ。仮想のキーボードとマウスへ状態を送り、遊ぶ人と同じ入力の経路だけで進める。
    /// 進行の状態は読むだけで、段を飛ばす口（PressInteract など）は呼ばない。
    /// セーブと設定は手元の辞書へ差し替えるので、PlayerPrefs のセーブには触れない。
    /// 出力（ログ・絵・音）は <see cref="Go"/> に渡したフォルダへ書く。
    /// 同じフォルダの cmd.txt に命令を書くと途中で操作を差し込める（key E 2 / auto 0 / auto 1 / shot / stop）
    /// </summary>
    public static class CheckPlay
    {
        const string On = "CheckPlay.on";
        const string Out = "CheckPlay.out";
        const string CutAt = "CheckPlay.cut";

        /// <summary>全部の記憶を一度ずつ通る渡り方</summary>
        static readonly int[] Tour = { 0, 1, 8, 15, 9, 10, 2, 3, 11, 4, 5, 6, 12, 13, 7, 14 };

        static Keyboard kb;
        static Mouse mouse;
        static string dir;
        static StreamWriter log;
        static double began;
        static bool auto = true;
        static readonly Dictionary<Key, double> pressed = new Dictionary<Key, double>();
        static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();

        /// <summary>再生を始める。scene から始め、cutAt 人渡ったら切断する</summary>
        public static void Go(string folder, string scene, int cutAt)
        {
            Directory.CreateDirectory(folder);
            SessionState.SetBool(On, true);
            SessionState.SetString(Out, folder);
            SessionState.SetInt(CutAt, cutAt);
            UnityEditor.SceneManagement.EditorSceneManager.OpenScene("Assets/Scenes/" + scene + ".unity");
            PlayModeWindow.SetCustomRenderingResolution(1600, 900, "CheckPlay");
            EditorApplication.EnterPlaymode();
        }

        [InitializeOnLoadMethod]
        static void Watch()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.ExitingPlayMode) End();
                if (s == PlayModeStateChange.EnteredEditMode) SessionState.SetBool(On, false);
            };
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            if (!SessionState.GetBool(On, false)) return;
            SaveStore.Box = new MemoryBox();
            GameSettings.Box = new MemoryBox();
            dir = SessionState.GetString(Out, "");
            log = new StreamWriter(Path.Combine(dir, "play.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
            began = Time.realtimeSinceStartupAsDouble;
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            kb = InputSystem.AddDevice<Keyboard>("CheckKeyboard");
            mouse = InputSystem.AddDevice<Mouse>("CheckMouse");
            Application.logMessageReceived += Heard;
            EditorApplication.update += Record;
            InputSystem.onBeforeUpdate += Feed;
            OpenWav();
        }

        static void End()
        {
            if (log == null) return;
            InputSystem.onBeforeUpdate -= Feed;
            EditorApplication.update -= Record;
            Application.logMessageReceived -= Heard;
            CloseWav();
            if (kb != null) InputSystem.RemoveDevice(kb);
            if (mouse != null) InputSystem.RemoveDevice(mouse);
            SaveStore.Box = null;
            GameSettings.Box = null;
            log.Dispose();
            log = null;
        }

        static double Now { get { return Time.realtimeSinceStartupAsDouble - began; } }

        static void Log(string what)
        {
            if (log == null) return;
            log.WriteLine(Now.ToString("0000.00") + " wav " + (written / (double)Math.Max(1, rate * 2)).ToString("0000.00") + " [" + scene + "] " + what.Replace("\n", " / "));
        }

        static void Heard(string text, string stack, LogType type)
        {
            if (type != LogType.Log) Log("!! " + type + " " + text + " " + (stack ?? "").Split('\n').FirstOrDefault());
        }

        static T Get<T>(object o, string name)
        {
            if (o == null) return default(T);
            var key = o.GetType().FullName + "." + name;
            FieldInfo f;
            if (!fields.TryGetValue(key, out f))
            {
                f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                fields[key] = f;
                if (f == null) Log("!! field " + key);
            }
            var v = f != null ? f.GetValue(o) : null;
            return v is T ? (T)v : default(T);
        }

        static void Press(Key k, double seconds) { pressed[k] = Now + seconds; }

        static bool Down(Key k) { double t; return pressed.TryGetValue(k, out t) && t > Now; }

        // ---- 毎フレーム ------------------------------------------------------

        static Vector2 turn;
        static bool click;
        static float wheel;
        static int lastFrame = -1;

        static void Feed()
        {
            if (!Application.isPlaying || InputState.currentUpdateType != InputUpdateType.Dynamic) return;
            if (lastFrame == Time.frameCount) return;
            lastFrame = Time.frameCount;
            turn = Vector2.zero;
            click = false;
            wheel = 0f;
            try { Think(); }
            catch (Exception e) { Log("!! think " + e.Message + " " + e.StackTrace.Split('\n').FirstOrDefault()); }
            var ks = new KeyboardState();
            foreach (var p in pressed) if (p.Value > Now) ks.Set(p.Key, true);
            InputSystem.QueueStateEvent(kb, ks);
            var ms = new MouseState { position = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), delta = turn, scroll = new Vector2(0f, wheel) };
            if (click) ms = ms.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left);
            InputSystem.QueueStateEvent(mouse, ms);
        }

        static string scene = "";
        static double sceneAt;
        static PlayerController player;
        static HudView hud;
        static SceneFlow flow;
        static DriveDirector drive;
        static AlleyDirector alley;
        static DiveDirector dive;
        static GardenMemoryDirector garden;
        static ReunionDirector reunion;
        static VillageSights sights;
        static SwingGate[] gates;
        static Interactable[] things;
        static string lastSub = "", lastPrompt = "", lastCenter = "", lastBeat = "";
        static double subAt, promptAt, choiceAt = -1, nextE, nextSample, nextShot, smokeUntil, dark = -1, idleAt;
        static readonly HashSet<string> tried = new HashSet<string>();
        static readonly Dictionary<string, double> reach = new Dictionary<string, double>();
        static readonly List<KeyValuePair<double, string>> later = new List<KeyValuePair<double, string>>();
        static int shots;
        static float worst;

        static void Enter(string name)
        {
            scene = name;
            sceneAt = Now;
            player = UnityEngine.Object.FindAnyObjectByType<PlayerController>();
            hud = UnityEngine.Object.FindAnyObjectByType<HudView>();
            flow = UnityEngine.Object.FindAnyObjectByType<SceneFlow>();
            drive = UnityEngine.Object.FindAnyObjectByType<DriveDirector>();
            alley = UnityEngine.Object.FindAnyObjectByType<AlleyDirector>();
            dive = UnityEngine.Object.FindAnyObjectByType<DiveDirector>();
            garden = UnityEngine.Object.FindAnyObjectByType<GardenMemoryDirector>();
            reunion = UnityEngine.Object.FindAnyObjectByType<ReunionDirector>();
            sights = UnityEngine.Object.FindAnyObjectByType<VillageSights>();
            gates = UnityEngine.Object.FindObjectsByType<SwingGate>(FindObjectsSortMode.None);
            things = UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            tried.Clear();
            reach.Clear();
            blocked.Clear();
            through.Clear();
            way = null;
            choiceAt = -1;
            nextE = Now + 0.5;
            lastSub = lastPrompt = lastCenter = lastBeat = "";
            Log("== scene " + name);
            Shot("scene");
        }

        static void Shot(string tag)
        {
            shots++;
            var name = shots.ToString("0000") + "_" + scene + "_" + tag + ".png";
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            Log("   shot " + name);
        }

        static void Soon(double after, string tag) { later.Add(new KeyValuePair<double, string>(Now + after, tag)); }

        static string Text(object owner, string field, string on)
        {
            if (owner == null || (on != null && !Get<bool>(owner, on))) return "";
            var t = Get<TMP_Text>(owner, field);
            return t != null && t.text != null ? Tags.Replace(t.text.Replace("<alpha=#00>あ", ""), "").Trim() : "";
        }

        /// <summary>字幕の体裁の印。読む速さとログには本文だけを使う</summary>
        static readonly System.Text.RegularExpressions.Regex Tags = new System.Text.RegularExpressions.Regex("<[^>]*>");

        /// <summary>場面 6 の庭の中か。場面 10 でもう一度見る所は、場面 10 の進行が字幕を送らせるので含めない</summary>
        static bool GardenOn { get { return garden != null && garden.Running && garden.Current != GardenMemoryDirector.Beat.Recall; } }

        /// <summary>一覧の枠に出ている字。場面 9 の看板のように SceneFlow を通らない一覧で使う</summary>
        static string Listed()
        {
            var all = "";
            var list = GameObject.Find(ListView.RootName);
            if (list != null) foreach (var t in list.GetComponentsInChildren<TMP_Text>()) all += t.text + " ";
            return all;
        }

        static void Observe()
        {
            var s = Text(hud, "subtitleText", "subtitleOn");
            // 一覧の枠は字幕の帯とは別に出る
            if (s == "" && Get<bool>(hud, "listOn") && !GardenOn) s = "[表]" + Tags.Replace((flow != null ? flow.CurrentLine : null) ?? Listed(), "");
            if (s != lastSub)
            {
                if (lastSub != "") Log("   字幕終 " + (Now - subAt).ToString("0.0") + "s");
                lastSub = s;
                subAt = Now;
                if (s != "")
                {
                    Log("字幕 " + Text(hud, "subtitleName", null) + "|" + s);
                    if (!GardenOn) Soon(0.5, "sub");
                }
            }
            var p = Text(hud, "promptText", "promptOn");
            if (p != lastPrompt)
            {
                lastPrompt = p;
                promptAt = Now;
                Log("案内 " + (p == "" ? "-" : p));
                if (p != "") Soon(0.25, "prompt");
            }
            var c = Text(hud, "centerText", "centerOn");
            if (c != lastCenter)
            {
                lastCenter = c;
                Log("中央 " + c);
                if (c != "") Soon(0.6, "center");
            }
            var f = hud != null ? hud.Fade : 0f;
            if (f > 0.98f && dark < 0) { dark = Now; Log("暗転 始"); }
            if (f <= 0.98f && dark >= 0) { Log("暗転 終 " + (Now - dark).ToString("0.0") + "s"); dark = -1; }
            var beat = reunion != null && reunion.Current != ReunionDirector.Beat.Off ? "reunion " + reunion.Current + " " + reunion.MontageFrame + " " + (reunion.Family != null ? reunion.Family.At : FamilyDirector.Part.None)
                : GardenOn ? "garden " + garden.Current
                : dive != null ? "dive " + dive.Current + " hops " + dive.Hops + " cut " + dive.CanCut : "";
            if (beat != lastBeat)
            {
                lastBeat = beat;
                Log("段 " + beat);
                Soon(0.3, "beat");
            }
            for (var i = later.Count - 1; i >= 0; i--)
                if (later[i].Key <= Now) { Shot(later[i].Value); later.RemoveAt(i); break; }
            if (Now >= nextShot) { nextShot = Now + 4; Shot("t"); }
            worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            if (Now < nextSample) return;
            nextSample = Now + 0.5;
            var line = new StringBuilder("音源 ");
            foreach (var a in UnityEngine.Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (a.isPlaying && a.volume > 0.001f) line.Append(a.clip != null ? a.clip.name : "?").Append('=').Append(a.volume.ToString("0.00")).Append(' ');
            if (player != null)
                line.Append("| 位置 ").Append(player.transform.position.ToString("0.0")).Append(" 向き ").Append(player.Yaw.ToString("0")).Append(',').Append(player.Pitch.ToString("0")).Append(" 動 ").Append(player.CanMove && !player.MoveHeld);
            line.Append(" dt ").Append((worst * 1000f).ToString("0"));
            worst = 0f;
            Log(line.ToString());
        }

        static void Command()
        {
            var file = Path.Combine(dir, "cmd.txt");
            if (Time.frameCount % 15 != 0 || !File.Exists(file)) return;
            var lines = File.ReadAllLines(file);
            File.Delete(file);
            foreach (var l in lines)
            {
                var w = l.Trim().Split(' ');
                Log("命令 " + l);
                if (w[0] == "key") Press((Key)Enum.Parse(typeof(Key), w[1]), w.Length > 2 ? double.Parse(w[2]) : 0.1);
                else if (w[0] == "auto") auto = w[1] == "1";
                else if (w[0] == "shot") Shot("cmd");
                else if (w[0] == "filter") GameSettings.Filter.Value = int.Parse(w[1]);
                else if (w[0] == "stop") EditorApplication.ExitPlaymode();
            }
        }

        /// <summary>E を一度押す。続けては押さない</summary>
        static void PressE(string why)
        {
            if (Now < nextE) return;
            Press(Key.E, 0.1);
            nextE = Now + 0.6;
            Log("E " + why);
        }

        static void Think()
        {
            var name = SceneManager.GetActiveScene().name;
            if (name != scene) Enter(name);
            Observe();
            Command();
            if (!auto) return;
            if (name == "Title")
            {
                if (Now - sceneAt > 14 && Now >= nextE)
                {
                    nextE = Now + 3;
                    Press(Key.Enter, 0.1);
                    Log("Enter");
                }
                return;
            }
            if (player == null || ImplantConsole.IsOpen) return;
            var choosing = Get<bool>(hud, "choiceOn");
            if (!PlayerController.CursorLocked && !choosing)
            {
                if (Time.frameCount % 20 == 0) { click = true; Log("click（カーソルを掴む）"); }
                return;
            }
            if (choosing)
            {
                if (choiceAt < 0) { choiceAt = Now; Soon(0.3, "choice"); }
                if (Now - choiceAt > 1.6) PressE("二択");
                return;
            }
            choiceAt = -1;
            if (name == "Ending")
            {
                var t = (float)Now;
                turn = new Vector2(Mathf.Sin(t * 0.5f), Mathf.Sin(t * 0.8f) * 0.4f) * 20f;
                return;
            }
            // 朝の道は字幕の間も運転できる。家が見えるまで走り、見えたら停める
            if (drive != null && drive.Driving)
            {
                Press(drive.VillageInSight ? Key.S : Key.W, 0.05);
                // 曲がりで道の真ん中へ戻す。真ん中から右へずれている量で切る向きを決める
                if (drive.OffTrack > 0.2f) Press(Key.A, 0.05);
                else if (drive.OffTrack < -0.2f) Press(Key.D, 0.05);
            }
            // 送れる字幕は、読む速さ（一秒に九字ほど）で読んでから送る
            if (lastSub != "" && !GardenOn)
            {
                var hint = Get<TMP_Text>(hud, "subtitleHint");
                if (lastSub.StartsWith("[表]") || (hint != null && hint.isActiveAndEnabled))
                {
                    if (Now - subAt > 0.7 + lastSub.Length * 0.11) PressE("送る");
                    return;
                }
            }
            if (lastPrompt.Contains("長押し"))
            {
                // 1.6 秒吸って離す
                if (Now > smokeUntil + 0.4) { smokeUntil = Now + 1.6; Press(Key.E, 1.6); Log("E 長押し 1.6s"); }
                return;
            }
            if (Down(Key.E)) return;
            // 場面 2 で買い手に渡すチップを選ぶ間は、渡すチップへ目を向けて、案内に札が出たら押す
            if (alley != null && alley.Picking)
            {
                if (LookAt(alley.PickAt) < 1.5f && lastPrompt != "" && Now - promptAt > 0.5) PressE("チップを渡す");
                return;
            }
            if (GardenOn) Garden();
            else if (dive != null) Dive();
            else if (reunion != null && reunion.Current != ReunionDirector.Beat.Off && reunion.Current != ReunionDirector.Beat.Waiting) Reunion();
            else if (sights != null) Village();
            else if (flow != null) Rooms();
        }

        // ---- 目と足 ----------------------------------------------------------

        /// <summary>マウスを動かして at を見る。視線からの角度を返す</summary>
        static float LookAt(Vector3 at)
        {
            var to = at - player.Eye.position;
            var f = player.Eye.forward;
            var yaw = Mathf.DeltaAngle(Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
            var go = new Vector2(yaw, Pitch(to) - Pitch(f)) * Mathf.Min(1f, 7f * Time.unscaledDeltaTime);
            var most = 160f * Time.unscaledDeltaTime;
            if (go.magnitude > most) go = go.normalized * most;
            turn = go / PlayerController.LookSensitivity;
            return Vector3.Angle(f, to);
        }

        static float Pitch(Vector3 v) { return Mathf.Atan2(v.y, Flat(v).magnitude) * Mathf.Rad2Deg; }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        static List<Vector3> way;
        static Vector3 wayTo, stuckFrom;
        static int wayAt;
        static double wayMade = -10, stuckAt;
        static readonly HashSet<Collider> through = new HashSet<Collider>();
        static readonly HashSet<Vector3Int> blocked = new HashSet<Vector3Int>();

        /// <summary>道を探して to の near まで歩く。着いたら true</summary>
        static bool WalkTo(Vector3 to, float near)
        {
            var at = player.transform.position;
            if (Flat(at - to).magnitude <= near && Stands(at, to, 1.6f)) { way = null; return true; }
            if (!player.CanMove || player.MoveHeld) return false;
            if (way == null || (to - wayTo).magnitude > 0.7f || Now - wayMade > 12)
            {
                if (Now - wayMade < 1.0) return false;
                way = Route(at, to, near);
                wayTo = to;
                wayMade = Now;
                wayAt = 0;
                stuckAt = Now;
                stuckFrom = at;
                if (way == null)
                {
                    Log("!! 道が無い " + at.ToString("0.0") + " → " + to.ToString("0.0"));
                    return false;
                }
            }
            while (wayAt < way.Count - 1 && Flat(way[wayAt] - at).magnitude < 0.35f) wayAt++;
            var next = way[wayAt];
            var ahead = way[Mathf.Min(way.Count - 1, wayAt + 2)];
            LookAt(new Vector3(ahead.x, player.Eye.position.y - 0.12f, ahead.z));
            // 視線が道の向きへ揃ってから前へ歩く。曲がり角では横の歩きで補う
            var f = Flat(player.Eye.forward).normalized;
            var go = Flat(next - at).normalized;
            var fore = Vector3.Dot(f, go);
            var side = Vector3.Dot(Flat(player.Eye.right).normalized, go);
            if (fore > 0.4f) Press(Key.W, 0.03);
            if (side > 0.35f) Press(Key.D, 0.03);
            if (side < -0.35f) Press(Key.A, 0.03);
            if (Flat(at - stuckFrom).magnitude > 0.25f) { stuckFrom = at; stuckAt = Now; }
            else if (Now - stuckAt > 2.5)
            {
                Log("!! 引っかかった " + at.ToString("0.00") + " 次 " + next.ToString("0.00"));
                Shot("stuck");
                blocked.Add(Cell(next));
                way = null;
                stuckAt = Now;
            }
            return false;
        }

        /// <summary>話す相手。居る間は、同じ高さに立つ代わりに、相手の胸か顔が見える所まで歩く（階段の途中や壁の陰の人）</summary>
        static Transform seek;

        static bool Stands(Vector3 at, Vector3 to, float rise)
        {
            if (seek == null) return Mathf.Abs(at.y - to.y) < rise;
            if (Mathf.Abs(at.y - to.y) > 2.6f) return false;
            Vector3 face, chest, hips;
            DiveDirector.Aims(seek, out face, out chest, out hips);
            var eye = at + Vector3.up * (player.Eye.position.y - player.transform.position.y);
            return Clear(eye, face) || Clear(eye, chest);
        }

        static bool Clear(Vector3 a, Vector3 b) { return Open(a, b) && Open(b, a); }

        static bool Open(Vector3 a, Vector3 b)
        {
            var n = Physics.RaycastNonAlloc(a, (b - a).normalized, rays, (b - a).magnitude, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++)
                if (!Skip(rays[i].collider) && !rays[i].collider.transform.IsChildOf(seek) && rays[i].collider.GetComponent<Renderer>() != null) return false;
            return true;
        }

        const float Grid = 0.25f;

        static Vector3Int Cell(Vector3 p) { return new Vector3Int(Mathf.RoundToInt(p.x / Grid), Mathf.RoundToInt(p.y / 0.5f), Mathf.RoundToInt(p.z / Grid)); }

        static readonly RaycastHit[] rays = new RaycastHit[16];
        static readonly Collider[] boxes = new Collider[16];

        static bool Skip(Collider c) { return c.isTrigger || c.transform.IsChildOf(player.transform) || through.Contains(c); }

        static bool Ground(Vector3 p, out float y)
        {
            y = 0f;
            var n = Physics.RaycastNonAlloc(p + Vector3.up * 0.45f, Vector3.down, rays, 1.0f, ~0, QueryTriggerInteraction.Ignore);
            var found = false;
            for (var i = 0; i < n; i++)
                if (!Skip(rays[i].collider) && (!found || rays[i].point.y > y)) { y = rays[i].point.y; found = true; }
            return found;
        }

        static bool Free(Vector3 p, float r)
        {
            var n = Physics.OverlapCapsuleNonAlloc(p + Vector3.up * (0.42f + r), p + Vector3.up * 1.4f, r, boxes, ~0, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < n; i++) if (!Skip(boxes[i])) return false;
            return true;
        }

        static List<Vector3> Route(Vector3 from, Vector3 to, float near)
        {
            return Search(from, to, near, 0.33f) ?? Search(from, to, near, 0.22f);
        }

        static List<Vector3> Search(Vector3 from, Vector3 to, float near, float body)
        {
            var start = Cell(from);
            var pos = new Dictionary<Vector3Int, Vector3> { { start, from } };
            var cost = new Dictionary<Vector3Int, float> { { start, 0f } };
            var came = new Dictionary<Vector3Int, Vector3Int>();
            var open = new SortedSet<(float, int, int, int)> { (0f, start.x, start.y, start.z) };
            var shut = new HashSet<Vector3Int>();
            while (open.Count > 0 && shut.Count < 60000)
            {
                var top = open.Min;
                open.Remove(top);
                var c = new Vector3Int(top.Item2, top.Item3, top.Item4);
                if (!shut.Add(c)) continue;
                var p = pos[c];
                if (Flat(p - to).magnitude <= near * 0.9f && Stands(p, to, 1.5f))
                {
                    var list = new List<Vector3> { p };
                    while (came.TryGetValue(c, out c)) list.Add(pos[c]);
                    list.Reverse();
                    return list;
                }
                for (var dx = -1; dx <= 1; dx++)
                    for (var dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        var q = new Vector3((c.x + dx) * Grid, p.y, (c.z + dz) * Grid);
                        float y;
                        if (!Ground(q, out y)) continue;
                        q.y = y;
                        var k = Cell(q);
                        if (shut.Contains(k) || blocked.Contains(k) || !Free(q, body)) continue;
                        var g = cost[c] + (q - p).magnitude;
                        float old;
                        if (cost.TryGetValue(k, out old) && old <= g) continue;
                        cost[k] = g;
                        pos[k] = q;
                        came[k] = c;
                        open.Add((g + (q - to).magnitude, k.x, k.y, k.z));
                    }
            }
            return null;
        }

        // ---- 場面ごと --------------------------------------------------------

        /// <summary>場面 1・2・3・5・7・8。まだ済んでいない対象を近い順に調べ、二択を出す物は最後にする</summary>
        static void Rooms()
        {
            var done = flow.Progress.Done;
            Interactable best = null;
            var least = float.MaxValue;
            foreach (var i in things)
            {
                if (i == null || !InteractionPicker.Marked(i, done) || tried.Contains(i.Id)) continue;
                var d = (i.Position - player.Eye.position).magnitude + (i.Asks ? 1000f : 0f) + (i.Required ? 0f : -2f);
                if (d < least) { least = d; best = i; }
            }
            if (best != null) { Examine(best); return; }
            if (Now - idleAt > 6) { idleAt = Now; Log("待ち（対象が無い）"); }
        }

        /// <summary>対象へ寄り、目を合わせ、案内が出たら E</summary>
        static void Examine(IInteractable i)
        {
            double since;
            if (!reach.TryGetValue(i.Id, out since))
            {
                reach[i.Id] = since = Now;
                Log("狙う " + i.Id + " " + i.Label);
            }
            var near = Mathf.Min(1.6f, i.Radius * 0.75f);
            if (player.CanMove && !player.MoveHeld && Flat(i.Position - player.Eye.position).magnitude > near)
            {
                if (!WalkTo(new Vector3(i.Position.x, player.transform.position.y, i.Position.z), near))
                {
                    if (way == null && Now - since > 25) { Log("!! 諦める " + i.Id); tried.Add(i.Id); reach[i.Id] = Now; }
                    return;
                }
            }
            var a = LookAt(i.Position);
            if ((a < 4f || Now - promptAt > 1.8) && lastPrompt.EndsWith(Tags.Replace(i.Label, "")) && Now - promptAt > 0.5)
            {
                PressE(i.Id);
                if (!i.Once) tried.Add(i.Id);
            }
            if (Now - since > 90)
            {
                Log("!! 調べられない " + i.Id + " 角度 " + a.ToString("0.0") + " 案内 " + lastPrompt);
                Shot("fail");
                reach[i.Id] = Now;
                tried.Add(i.Id);
            }
        }

        static double phase;
        static readonly GardenSight[] GardenSights = GardenSight.All();

        static void Garden()
        {
            if (garden.Current == GardenMemoryDirector.Beat.Calling)
            {
                if (lastPrompt != "" && Now - promptAt > 1.5) PressE("聞き返す");
                phase = Now;
                foreach (var s in GardenSights) s.Read = false;
                return;
            }
            if (garden.Current != GardenMemoryDirector.Beat.Garden) return;
            var woman = Get<Mover>(garden, "woman");
            if (woman == null) return;
            // 主人公の考えは、ほかの字幕と同じく読む速さで読んでから送る。読んでいる間は見回す時計を止める
            if (garden.Reading)
            {
                phase += Time.unscaledDeltaTime;
                if (Now - subAt > 0.7 + lastSub.Length * 0.11) PressE("考えを送る");
                return;
            }
            var t = Now - phase;
            var eye = player.Eye.position;
            var head = woman.transform.position + Vector3.up * 1.45f;
            // 足元・空・花の順に目を向け、案内が出たら読む
            foreach (var s in GardenSights)
            {
                if (s.Read) continue;
                LookAt(eye + s.Direction * 3f);
                if (garden.Aimed == s.Label && Now - promptAt > 1.0) { PressE(s.Label); s.Read = true; }
                return;
            }
            if (t > 7 && t < 11) LookAt(eye + Quaternion.Euler(0f, 60f, 0f) * Flat(head - eye));
            else if (t >= 11 && t < 14) LookAt(eye + Quaternion.Euler(0f, 30f, 0f) * Flat(head - eye).normalized * 0.7f + Vector3.down);
            else
            {
                LookAt(head);
                if (t > 5.5 && t < 5.7) PressE("女性の板");
            }
        }

        static string diveKey;

        static void Dive()
        {
            if (dive.Leading || dive.Talking) return;
            var take = Get<Take>(dive, "take");
            if (take == null || !player.CanLook) return;
            var talks = Get<Exchange[]>(dive, "talks");
            var entry = Get<DiveEntry>(dive, "entry");
            var key = "dive" + dive.Current + "." + dive.Done;
            double since;
            // 同じ記憶へ戻った時も、時間は入った時から数え直す
            if (key != diveKey || !reach.TryGetValue(key, out since))
            {
                diveKey = key;
                reach[key] = since = Now;
                way = null;
                Log("記憶 " + dive.Current + " 会話 " + dive.Done + "/" + (talks != null ? talks.Length : 0));
            }
            if (Now - since > 90)
            {
                reach[key] = Now;
                Log("!! 進まない " + key + " 案内 " + lastPrompt);
                Shot("fail");
                reach[key] = Now;
                blocked.Clear();
            }
            Transform who;
            if (!DiveEntry.AllDone(talks, dive.Done))
            {
                var talk = talks[dive.Done];
                who = take.Person(talk.partner);
                if (who == null) return;
                var goal = who.position;
                var far = 3.2f;
                if (talk.Cut && Get<int>(dive, "came") != dive.Done)
                {
                    Vector3 stop;
                    if (take.Stop(talk.stop, out stop)) goal = Get<Transform>(dive, "place").TransformPoint(stop);
                    far = 0.5f;
                }
                else if (dive.Done == 0 && entry.approach) far = 1.2f;
                Meet(who, goal, far, "話す", since);
                return;
            }
            var at = Array.IndexOf(Tour, dive.Current);
            var want = at >= 0 && at + 1 < Tour.Length ? Tour[at + 1] : -1;
            var to = entry.seen[0];
            foreach (var s in entry.seen) if (s.target == want) to = s;
            who = take.Person(to.name);
            if (who == null) return;
            // 照合が済むまで潜らない。途中で潜ると、照合した人の数が増えない
            if (!dive.Matched) { LookAt(Chest(who)); return; }
            if (dive.CanCut && dive.Hops >= SessionState.GetInt(CutAt, 7) && dive.Shown == who && lastPrompt.Contains("潜る"))
            {
                LookAt(Chest(who));
                if (Now - promptAt < 1.4 || Now < nextE) return;
                if (lastPrompt.Contains(Choice.Cursor + HoloPanel.Cut)) { Shot("cut"); PressE("切断"); }
                else { nextE = Now + 1.0; wheel = -120f; Log("ホイール 下"); }
                return;
            }
            // 行き止まりでは案内が「リストを見る」になる。開いたリストは二択と同じ所で E を押して決める
            Meet(who, who.position, 3.0f, lastPrompt.Contains(DiveDirector.ListLabel) ? DiveDirector.ListLabel : "潜る", since);
        }

        static Vector3 lastWho;

        static Vector3 Chest(Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            return Vector3.Lerp(chest, face, 0.6f);
        }

        static void Meet(Transform who, Vector3 goal, float near, string word, double since)
        {
            var ready = dive.Shown == who && lastPrompt.Contains(word);
            // 相手が歩いている間は待って見る。近すぎたら下がる。
            // 手をつないで並んで歩く相手は、行き先が別にある間は待たずに一緒に進む。着いた後も脇に付いて来るので、離れようとしない
            var apart = Flat(who.position - player.transform.position).magnitude;
            var motion = who.GetComponent<PersonMotion>();
            var along = (motion != null && motion.Led) || (goal != who.position && apart < 1.2f);
            var body = who.GetComponent<Mover>();
            var from = Flat(who.position - lastWho).magnitude;
            lastWho = who.position;
            if (!along && body != null && from > 0.001f && from < 1f) { LookAt(Chest(who)); stuckAt = Now; return; }
            if (!along && !ready && apart < 0.75f) { LookAt(Chest(who)); Press(Key.S, 0.05); return; }
            seek = goal == who.position ? who : null;
            var there = ready || WalkTo(goal, near);
            seek = null;
            if (!there && way != null) return;
            var a = LookAt(Chest(who));
            if (ready && Now - promptAt > (a < 8f ? 0.9 : 2.0)) PressE(word + " " + who.name);
            // 着いても案内が出なければ、近くへ寄り直す
            else if (!ready && a < 6f && Now - since > 12) WalkTo(goal, near * 0.5f);
        }

        static void Village()
        {
            // 閉じた門は通れるつもりで道を探し、そばへ来たら開ける
            through.Clear();
            foreach (var g in gates)
            {
                if (g == null || g.IsOpen) continue;
                var c = Get<Collider>(g, "shut");
                if (c != null) through.Add(c);
                var item = Get<Interactable>(g, "item");
                if (item != null && (item.Position - player.Eye.position).magnitude < item.Radius * 0.95f) { Examine(item); return; }
            }
            foreach (var i in Get<Interactable[]>(sights, "items"))
            {
                if (i == null || !i.isActiveAndEnabled || i.Lines.Count == 0 || tried.Contains("v" + i.Id)) continue;
                var away = (i.Position - player.Eye.position).magnitude;
                if (away > Mathf.Max(7f, i.Radius)) continue;
                double s;
                if (!reach.TryGetValue("v" + i.Id, out s))
                {
                    reach["v" + i.Id] = s = Now;
                    Log("狙う " + i.Id + " " + i.Label);
                }
                if (Now - s > 25) { Log("!! 諦める " + i.Id); tried.Add("v" + i.Id); way = null; continue; }
                var near = i.Radius * 0.7f;
                if (away > i.Radius * 0.9f && !WalkTo(new Vector3(i.Position.x, player.transform.position.y, i.Position.z), near)) return;
                var a = LookAt(i.Position);
                if ((a < 5f || Now - promptAt > 1.8) && lastPrompt.EndsWith(Tags.Replace(i.Label, "")) && Now - promptAt > 0.6) { PressE(i.Id); tried.Add("v" + i.Id); way = null; }
                return;
            }
            var table = Get<Interactable>(reunion, "tableItem");
            if (table != null) Examine(table);
        }

        static void Reunion()
        {
            var twin = Get<PersonMotion>(reunion, "twin");
            if (reunion.Current == ReunionDirector.Beat.Approach && twin != null)
            {
                LookAt(twin.transform.position + Vector3.up * 1.5f);
                if (reunion.BeatClock > 1.5f) Press(Key.W, 0.05);
                return;
            }
            // 片割れが家へ戻っている間に、椅子のそばへ歩いて座る
            var family = reunion.Family;
            if (family != null && family.WaitsAtChair)
            {
                var seat = family.ChairPoint;
                if (Flat(seat - player.transform.position).magnitude > 1.3f && !WalkTo(new Vector3(seat.x, player.transform.position.y, seat.z), 1.3f)) return;
                LookAt(seat);
            }
            if (lastPrompt != "" && Now - promptAt > 1.5) PressE("案内 " + lastPrompt);
        }

        // ---- 音 --------------------------------------------------------------

        static FileStream wav;
        static int rate = 1;
        static long written;
        static double lastDsp;
        static readonly float[] left = new float[16384], right = new float[16384];

        static void OpenWav()
        {
            rate = AudioSettings.outputSampleRate;
            wav = new FileStream(Path.Combine(dir, "play.wav"), FileMode.Create);
            wav.Write(new byte[44], 0, 44);
            lastDsp = AudioSettings.dspTime;
            Log("録音 " + rate);
        }

        static void Record()
        {
            if (wav == null || !Application.isPlaying) return;
            var dsp = AudioSettings.dspTime;
            var n = (int)Math.Round((dsp - lastDsp) * rate);
            if (n <= 0) return;
            lastDsp = dsp;
            if (n > left.Length) { Log("録音の抜け " + (n - left.Length) + " サンプル"); n = left.Length; }
            AudioListener.GetOutputData(left, 0);
            AudioListener.GetOutputData(right, 1);
            var b = new byte[n * 4];
            for (var i = 0; i < n; i++)
            {
                Put(b, i * 4, left[left.Length - n + i]);
                Put(b, i * 4 + 2, right[right.Length - n + i]);
            }
            wav.Write(b, 0, b.Length);
            written += n * 2;
        }

        static void Put(byte[] b, int at, float v)
        {
            var s = (short)Mathf.Clamp(v * 32767f, -32768f, 32767f);
            b[at] = (byte)s;
            b[at + 1] = (byte)(s >> 8);
        }

        static void CloseWav()
        {
            if (wav == null) return;
            var bytes = (int)(written * 2);
            wav.Position = 0;
            using (var w = new BinaryWriter(wav))
            {
                w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
                w.Write(16); w.Write((short)1); w.Write((short)2); w.Write(rate); w.Write(rate * 4); w.Write((short)4); w.Write((short)16);
                w.Write(Encoding.ASCII.GetBytes("data")); w.Write(bytes);
            }
            wav = null;
        }
    }
}
