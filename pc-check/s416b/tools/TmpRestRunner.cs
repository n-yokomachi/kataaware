#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 使い捨て。場面5を再生の中で進め、煙草を取って、押している間だけ吸う所の絵を撮る。眩暈の濃さと、上げた手のまわりを薄める円の値をログに取る。コミットしない。
    /// 押す操作は SceneFlow.PressInteract と RestDirector.HoldInteract、目は Yaw と Pitch で向ける
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class TmpRestRunner : MonoBehaviour
    {
        public static Func<Texture2D, RenderTexture, int, int, Texture2D> Blend;

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const int W = 960, H = 540;
        static readonly Regex Tags = new Regex("<[^>]*>");

        string dir;
        StreamWriter log;
        float began;
        bool done;
        int shots;
        string pending;
        SceneFlow flow;
        PlayerController player;
        HudView hud;
        UiLens ui;
        Camera eyeCam;
        TMP_Text promptText;

        public static void Launch(string dir)
        {
            var go = new GameObject("TmpRestRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<TmpRestRunner>().dir = dir;
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            log = new StreamWriter(Path.Combine(dir, "play.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
            Application.logMessageReceived += Heard;
            began = Time.realtimeSinceStartup;
            StartCoroutine(Run());
        }

        void Heard(string text, string stack, LogType type)
        {
            if (type == LogType.Log) return;
            var first = (stack ?? "").Split('\n');
            Note("!! " + type + " " + text + " | " + (first.Length > 0 ? first[0] : ""));
        }

        void Note(string what)
        {
            if (log == null) return;
            log.WriteLine((Time.realtimeSinceStartup - began).ToString("000.00") + " t=" + Time.time.ToString("000.00") + " " + what.Replace("\n", " / "));
        }

        void Update()
        {
            if (Time.realtimeSinceStartup - began > 420f && !done) { Note("!! 全体の時間切れ"); Quit(3); }
        }

        void LateUpdate()
        {
            if (done) return;
            if (ui != null) { ui.Fit(W, H); ui.Draw(); }
            if (pending == null) return;
            var name = pending;
            pending = null;
            Shoot(name);
        }

        T Get<T>(object o, string name)
        {
            var f = o != null ? o.GetType().GetField(name, Any) : null;
            if (f == null) { Note("!! field " + name); return default(T); }
            var v = f.GetValue(o);
            return v is T ? (T)v : default(T);
        }

        string Prompt()
        {
            if (hud == null || promptText == null || !Get<bool>(hud, "promptOn")) return "";
            return Tags.Replace(promptText.text ?? "", "").Trim();
        }

        /// <summary>場面の目とHUDを拾い直す。場面が替わるたびに呼ぶ</summary>
        void Bind(PlayerController p, HudView h)
        {
            player = p;
            hud = h;
            promptText = Get<TMP_Text>(hud, "promptText");
            eyeCam = player.Eye.GetComponentInChildren<Camera>(true);
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
        }

        IEnumerator Run()
        {
            Time.captureFramerate = 30;
            yield return null;
            yield return null;
            var rest = FindAnyObjectByType<RestDirector>();
            if (rest == null) { Note("!! RestDirector が無い"); Quit(2); yield break; }
            flow = Get<SceneFlow>(rest, "flow");
            if (flow == null) { Note("!! SceneFlow が無い"); Quit(2); yield break; }
            Bind(flow.Player, Get<HudView>(flow, "hud"));
            var daze = Get<DazeVolume>(rest, "daze");
            var cigarette = Get<Cigarette>(rest, "cigarette");
            var held = Get<GameObject>(rest, "heldCigarette");
            var id = Get<string>(rest, "cigaretteId");
            Note("scene " + SceneManager.GetActiveScene().name + " mute=" + UnityEditor.EditorUtility.audioMasterMute + " batch=" + Application.isBatchMode + " UiLens=" + (ui != null)
                + " 場面4から=" + DiveHandoff.FromDive + " 渡った数=" + DiveHandoff.Hops + " 手のまわりを薄める関数=" + (typeof(RestDirector).GetMethod("Sharpen", Any) != null));

            // 煙草を取る所まで。文は送り、印の付いた煙草へ目を向けて調べる
            var from = Time.time;
            var nextPress = 0f;
            var readyAt = -1f;
            string lastLine = null;
            var told = false;
            while (!rest.Smoking)
            {
                if (Time.time - from > 40f)
                {
                    Note("!! 煙草を調べられないので、吸う所を直に始める 案内=[" + Prompt() + "]");
                    var smoke = typeof(RestDirector).GetMethod("Smoke", Any);
                    rest.StartCoroutine((IEnumerator)smoke.Invoke(rest, null));
                    yield return null;
                    break;
                }
                if (flow.Talking)
                {
                    if (flow.CurrentLine != lastLine) { lastLine = flow.CurrentLine; nextPress = Time.time + 0.45f; Note("文 [" + lastLine + "]"); }
                    if (Time.time >= nextPress) { flow.PressInteract(); nextPress = Time.time + 0.45f; }
                    yield return null;
                    continue;
                }
                IInteractable item = null;
                foreach (var i in Get<List<IInteractable>>(flow, "items"))
                    if (i != null && i.Id == id && InteractionPicker.Marked(i, flow.Progress.Done)) item = i;
                if (item == null) { yield return null; continue; }
                if (!told) { told = true; Note("煙草の印が出た +" + (Time.time - from).ToString("0.0") + " 秒 まで " + (item.Position - player.Eye.position).magnitude.ToString("0.00") + " m 明けた時の眩暈=" + rest.Deep.ToString("0.00") + " ぼかし=" + daze.Blur.ToString("0.00")); }
                var to = item.Position - player.Eye.position;
                player.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                player.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                var ready = Prompt().EndsWith(Tags.Replace(item.Label, ""));
                if (ready && readyAt < 0f) readyAt = Time.time;
                if (!ready) readyAt = -1f;
                if (ready && Time.time - readyAt > 0.4f && Time.time >= nextPress)
                {
                    Note("E " + item.Id + " 案内=[" + Prompt() + "]");
                    yield return Snap("before_take");
                    flow.PressInteract();
                    nextPress = Time.time + 0.8f;
                    readyAt = -1f;
                }
                yield return null;
            }
            Note("吸う所へ入った +" + (Time.time - from).ToString("0.0") + " 秒");

            // 煙草の文を送り、火が点いて、押して吸える所まで待つ
            from = Time.time;
            while (flow.ActionPrompt == null)
            {
                if (Time.time - from > 40f) { Note("!! 吸える所まで進まない 文=[" + flow.CurrentLine + "] 吸っている=" + rest.Smoking); Quit(4); yield break; }
                if (flow.Talking)
                {
                    if (flow.CurrentLine != lastLine) { lastLine = flow.CurrentLine; nextPress = Time.time + 0.45f; Note("文 [" + lastLine + "]"); }
                    if (Time.time >= nextPress) { flow.PressInteract(); nextPress = Time.time + 0.45f; }
                }
                yield return null;
            }
            var arm = FindAnyObjectByType<SmokeArm>();
            Note("吸える +" + (Time.time - from).ToString("0.0") + " 秒 案内=[" + flow.ActionPrompt + "] 腕=" + (arm != null) + " 目 Yaw " + player.Yaw.ToString("0.0") + " Pitch " + player.Pitch.ToString("0.0")
                + " 見回しの上限=" + player.HeadYawLimit.ToString("0"));

            // 押している間だけ吸う。0.5〜2.3 秒、5.0〜7.2 秒、9.6 秒から吸い終わるまで
            var shotsAt = new[] { 0.30f, 1.00f, 1.40f, 1.80f, 2.25f, 2.70f, 3.40f, 5.60f, 6.40f, 7.10f, 10.4f };
            var shot = 0;
            var t0 = Time.time;
            var last = -1;
            var level = false;
            while (!rest.Smoked)
            {
                var t = Time.time - t0;
                if (t > 60f) { Note("!! 吸い終わらない 吸った量=" + cigarette.Drawn.ToString("0.00")); break; }
                var hold = t >= 0.5f && t < 2.3f || t >= 5.0f && t < 7.2f || t >= 9.6f;
                rest.HoldInteract(hold);
                // 2回目に吸う前に、目を水平へ戻す（背景を替えて見る）
                if (!level && t >= 4.2f) { level = true; player.Pitch = 0f; Note("  目を水平にした Yaw " + player.Yaw.ToString("0.0")); }
                var tick = (int)(t * 5f);
                var due = shot < shotsAt.Length && t >= shotsAt[shot];
                if (tick != last || due)
                {
                    last = tick;
                    var view = eyeCam != null && held != null ? eyeCam.WorldToViewportPoint(held.transform.position) : Vector3.zero;
                    var focus = Shader.GetGlobalVector("_DazeFocus");
                    Note("  t=" + t.ToString("0.00") + " 押す=" + (hold ? 1 : 0) + " 腕=" + (arm != null ? arm.Weight.ToString("0.00") : "-") + " ぼかし=" + daze.Blur.ToString("0.000") + " 揺れ=" + daze.Wobble.ToString("0.000")
                        + " 吸った量=" + cigarette.Drawn.ToString("0.00") + " 煙草の画面の所=(" + view.x.ToString("0.000") + ", " + view.y.ToString("0.000") + ", " + view.z.ToString("0.00") + " m)"
                        + " 円=(" + focus.x.ToString("0.000") + ", " + focus.y.ToString("0.000") + " 半径 " + focus.z.ToString("0.000") + "×" + focus.w.ToString("0.000") + ") 円の内で薄める割合=" + Shader.GetGlobalFloat("_DazeFocusClear").ToString("0.00")
                        + " 案内=[" + (flow.ActionPrompt ?? "") + "]");
                }
                if (due)
                {
                    var name = "smoke_" + shotsAt[shot].ToString("00.00").Replace(".", "_");
                    shot++;
                    yield return Snap(name);
                    continue;
                }
                yield return null;
            }
            rest.HoldInteract(false);
            yield return null;
            Note("吸い終えた +" + (Time.time - t0).ToString("0.0") + " 秒 ぼかし=" + daze.Blur.ToString("0.000") + " 円の内で薄める割合=" + Shader.GetGlobalFloat("_DazeFocusClear").ToString("0.00") + " 文=[" + flow.CurrentLine + "]");
            yield return Wait(0.8f);
            yield return Snap("after_smoke");
            Quit(0);
        }

        IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        IEnumerator Snap(string name)
        {
            pending = name;
            yield return null;
        }

        void Shoot(string name)
        {
            shots++;
            var path = Path.Combine(dir, shots.ToString("00") + "_" + name + ".png");
            Camera probe = null;
            RenderTexture rt = null;
            Texture2D tex = null, mixed = null;
            var keep = RenderTexture.active;
            try
            {
                if (eyeCam == null) { Note("!! カメラが無い"); return; }
                var go = new GameObject("TmpProbe");
                go.transform.SetPositionAndRotation(eyeCam.transform.position, eyeCam.transform.rotation);
                probe = go.AddComponent<Camera>();
                probe.enabled = false;
                probe.CopyFrom(eyeCam);
                probe.enabled = false;
                var from = eyeCam.GetComponent<UniversalAdditionalCameraData>();
                var to = probe.GetUniversalAdditionalCameraData();
                if (from != null && to != null)
                {
                    to.renderPostProcessing = from.renderPostProcessing;
                    to.antialiasing = from.antialiasing;
                    to.volumeLayerMask = from.volumeLayerMask;
                    to.volumeTrigger = from.volumeTrigger;
                    to.stopNaN = from.stopNaN;
                    to.dithering = from.dithering;
                }
                rt = RenderTexture.GetTemporary(W, H, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                probe.targetTexture = rt;
                probe.aspect = (float)W / H;
                probe.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(W, H, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
                tex.Apply();
                RenderTexture.active = keep;
                var uiTarget = ui != null ? ui.Target : null;
                if (Blend != null && uiTarget != null) mixed = Blend(tex, uiTarget, W, H);
                File.WriteAllBytes(path, (mixed != null ? mixed : tex).EncodeToPNG());
                Note("shot " + Path.GetFileName(path) + (mixed == null ? "（UI無し）" : ""));
            }
            catch (Exception e)
            {
                Note("!! 撮れない: " + e.Message);
            }
            finally
            {
                RenderTexture.active = keep;
                if (probe != null) { probe.targetTexture = null; Destroy(probe.gameObject); }
                if (rt != null) RenderTexture.ReleaseTemporary(rt);
                if (tex != null) Destroy(tex);
                if (mixed != null) Destroy(mixed);
            }
        }

        void Quit(int code)
        {
            if (done) return;
            done = true;
            Note("終わり code " + code);
            if (log != null) { log.Dispose(); log = null; }
            Application.logMessageReceived -= Heard;
            UnityEditor.EditorApplication.Exit(code);
        }
    }
}
#endif
