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
    /// 使い捨て。場面2を再生の中で進め、通りの看板 5 枚を立つ所を変えて読み、訳の枠と看板の板が重なっていないかを絵と数で見る。コミットしない。
    /// 押す操作は SceneFlow.PressInteract、目は Yaw と Pitch で向ける
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class TmpAlleyRunner : MonoBehaviour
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
            var go = new GameObject("TmpAlleyRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<TmpAlleyRunner>().dir = dir;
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
            if (Time.realtimeSinceStartup - began > 540f && !done) { Note("!! 全体の時間切れ"); Quit(3); }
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
            yield return null;
            yield return null;
            flow = FindAnyObjectByType<SceneFlow>();
            if (flow == null) { Note("!! SceneFlow が無い"); Quit(2); yield break; }
            Bind(flow.Player, Get<HudView>(flow, "hud"));
            Note("scene " + SceneManager.GetActiveScene().name + " mute=" + UnityEditor.EditorUtility.audioMasterMute + " batch=" + Application.isBatchMode + " UiLens=" + (ui != null)
                + " 画角=" + (eyeCam != null ? eyeCam.fieldOfView.ToString("0.0") : "-") + " 目の高さ=" + player.Eye.position.y.ToString("0.00"));
            yield return Wait(1.5f);
            yield return Drain("場面の頭");
            var items = Get<List<IInteractable>>(flow, "items");
            // 板から読む側へ far m、板に沿って along m の所に立つ。正面の近く・すぐ前・通りの真ん中・斜め
            // 最後の 1 つは小路の口の案内の矢。-signs arrow で案内の矢だけを読む
            var far = new[] { 2.6f, 1.3f, 4.6f, 2.4f, 3.5f, 2.6f };
            var along = new[] { 0f, 0f, 0f, 3.0f, -2.5f, 0f };
            var only = "";
            var args = Environment.GetCommandLineArgs();
            for (var k = 0; k + 1 < args.Length; k++) if (args[k] == "-signs") only = args[k + 1];
            Note("読む看板=" + (only == "" ? "全部" : only));
            for (var i = 0; i <= AlleyIds.Signs; i++)
            {
                var arrow = i == AlleyIds.Signs;
                if (only == "arrow" && !arrow) continue;
                var id = arrow ? AlleyIds.Board : AlleyIds.Sign(i);
                var plate = GameObject.Find(AlleyIds.PlateOf(id));
                IInteractable item = null;
                foreach (var x in items) if (x != null && x.Id == id) item = x;
                if (plate == null || item == null) { Note("!! 看板 " + i + " の板か調べる所が無い 板=" + (plate != null) + " 調べる所=" + (item != null)); continue; }
                var face = plate.GetComponent<Renderer>();
                var front = -plate.transform.forward;
                var foot = plate.transform.position + front * far[i] + plate.transform.right * along[i];
                foot.y = player.transform.position.y;
                Teleport(foot);
                yield return Wait(0.3f);
                var t0 = Time.time;
                var readyAt = -1f;
                while (Time.time - t0 < 8f)
                {
                    var to = item.Position - player.Eye.position;
                    player.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
                    player.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
                    var ready = Prompt().EndsWith(Tags.Replace(item.Label, ""));
                    if (ready && readyAt < 0f) readyAt = Time.time;
                    if (!ready) readyAt = -1f;
                    if (ready && Time.time - readyAt > 0.4f) break;
                    yield return null;
                }
                var reach = plate.transform.position - player.Eye.position;
                Note("看板 " + i + " 板まで " + new Vector2(reach.x, reach.z).magnitude.ToString("0.00") + " m（横へ " + along[i].ToString("0.0") + "） 板の高さ " + face.bounds.min.y.ToString("0.00") + "〜" + face.bounds.max.y.ToString("0.00")
                    + " 案内=[" + Prompt() + "] 読む前 " + Where(face));
                if (readyAt < 0f) { Note("!! 案内が出ない 歩ける=" + player.CanMove); continue; }
                yield return Snap((arrow ? "arrow" : "sign" + i) + "_before");
                flow.PressInteract();
                yield return Wait(1.5f);
                var line = Tags.Replace(flow.CurrentLine ?? "", "");
                var top = hud.ListTop;
                var low = eyeCam.WorldToViewportPoint(face.bounds.center + Vector3.down * face.bounds.extents.y).y;
                var high = eyeCam.WorldToViewportPoint(face.bounds.center + Vector3.up * face.bounds.extents.y).y;
                Note("  看板のページ 文=[" + (line.Length > 30 ? line.Substring(0, 30) : line) + "] 看板の印=" + ListFormat.IsSign(flow.CurrentLine) + " 枠の上の縁=" + top.ToString("0.000") + " 読む間 " + Where(face)
                    + " 目 Yaw=" + player.Yaw.ToString("0.0") + " Pitch=" + player.Pitch.ToString("0.0"));
                if (top <= 0f) Note("!! 枠が出ていない");
                else if (high - low <= 0.97f - top - 0.03f + 0.005f && low < top + 0.02f) Note("!! 空きに収まる看板の下の縁が枠に掛かっている 下の縁=" + low.ToString("0.000") + " 枠の上の縁=" + top.ToString("0.000"));
                else if (low < top) Note("  空きより高く見える看板。下の縁が枠に " + (top - low).ToString("0.000") + " 掛かり、上の縁は " + (high - 1f).ToString("0.000") + " はみ出す");
                yield return Snap((arrow ? "arrow" : "sign" + i) + "_page");
                flow.PressInteract();
                yield return Wait(0.9f);
                Note("  次の文=[" + Tags.Replace(flow.CurrentLine ?? "", "") + "] " + Where(face));
                if (i == 0 || i == 1 || arrow) yield return Snap((arrow ? "arrow" : "sign" + i) + "_after");
                yield return Drain("看板 " + i);
            }
            Quit(0);
        }

        /// <summary>看板の板の下の縁・真ん中・上の縁の、画面での高さ（下の縁が 0、上の縁が 1）と、真ん中の左右（左の縁が 0）</summary>
        string Where(Renderer face)
        {
            if (eyeCam == null || face == null) return "";
            var c = face.bounds.center;
            var h = face.bounds.extents.y;
            var low = eyeCam.WorldToViewportPoint(c + Vector3.down * h);
            var mid = eyeCam.WorldToViewportPoint(c);
            var high = eyeCam.WorldToViewportPoint(c + Vector3.up * h);
            return "板の下=" + low.y.ToString("0.000") + " 真ん中=" + mid.y.ToString("0.000") + " 上=" + high.y.ToString("0.000") + " 左右=" + mid.x.ToString("0.000") + (mid.z < 0f ? " 後ろ" : "");
        }

        /// <summary>出ている文を最後まで送る</summary>
        IEnumerator Drain(string what)
        {
            var t0 = Time.time;
            var next = Time.time + 0.5f;
            var quiet = Time.time;
            var sent = 0;
            while (Time.time - t0 < 120f)
            {
                if (flow.Talking)
                {
                    quiet = Time.time;
                    if (Time.time >= next) { flow.PressInteract(); next = Time.time + 0.45f; sent++; }
                }
                else if (Time.time - quiet > 1.0f) break;
                yield return null;
            }
            Note("  " + what + " の文を送った。押した数 " + sent + " 歩ける=" + player.CanMove + (flow.Talking ? " !! まだ文が残っている" : ""));
        }

        void Teleport(Vector3 foot)
        {
            var hull = player.GetComponent<CharacterController>();
            if (hull != null) hull.enabled = false;
            player.transform.position = new Vector3(foot.x, foot.y + 0.06f, foot.z);
            if (hull != null) hull.enabled = true;
            Physics.SyncTransforms();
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
