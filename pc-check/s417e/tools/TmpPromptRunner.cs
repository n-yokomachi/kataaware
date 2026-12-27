#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 使い捨て。場面を再生の中で動かし、案内の字を出したまま目を8方向へ向けて撮る。コミットしない。
    /// 案内の字は HudView.SetPrompt で毎フレーム入れ直す（場面の側が消しても出たままにする）
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class TmpPromptRunner : MonoBehaviour
    {
        public static Func<Texture2D, RenderTexture, int, int, Texture2D> Blend;
        const int W = 960, H = 540;
        const string Sample = "E/(左クリック)　テーブルを調べる";
        string dir, mode;
        StreamWriter log;
        float began;
        bool done;
        int shots;
        string pending;
        PlayerController player;
        HudView hud;
        UiLens ui;
        Camera eyeCam;
        bool aim, force;
        float aimYaw, aimPitch;

        public static void Launch(string dir, string mode)
        {
            var go = new GameObject("TmpPromptRunner");
            DontDestroyOnLoad(go);
            var r = go.AddComponent<TmpPromptRunner>();
            r.dir = dir;
            r.mode = mode;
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
            if (Time.realtimeSinceStartup - began > 240f && !done) { Note("!! 全体の時間切れ"); Quit(3); }
        }

        void LateUpdate()
        {
            if (done) return;
            if (aim && player != null)
            {
                player.Yaw = aimYaw;
                player.Pitch = aimPitch;
            }
            if (force && hud != null) hud.SetPrompt(Sample);
            if (ui != null) { ui.Fit(W, H); ui.Draw(); }
            if (pending == null) return;
            var name = pending;
            pending = null;
            Shoot(name);
        }

        IEnumerator Run()
        {
            var from = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - from < 30f)
            {
                player = FindAnyObjectByType<PlayerController>();
                hud = FindAnyObjectByType<HudView>();
                if (player != null && hud != null && player.Eye != null) break;
                yield return null;
            }
            if (player == null || hud == null) { Note("!! PlayerController か HudView が無い"); Quit(2); yield break; }
            eyeCam = player.Eye.GetComponentInChildren<Camera>(true);
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
            Note("scene " + SceneManager.GetActiveScene().name + " mode " + mode + " mute=" + UnityEditor.EditorUtility.audioMasterMute + " UiLens=" + (ui != null));
            foreach (var settle in new[] { 8f, 14f })
            {
                yield return Wait(settle);
                var tag = "t" + Time.time.ToString("00");
                Note("そのままの画面 " + tag + " 目=(" + player.Yaw.ToString("0") + ", " + player.Pitch.ToString("0") + ") 所=" + player.transform.position.ToString("0.0"));
                yield return Snap(tag + "_asis");
                var baseYaw = player.Yaw;
                var basePitch = player.Pitch;
                force = true;
                for (var k = 0; k < 8; k++)
                {
                    aim = true;
                    aimYaw = baseYaw + k * 45f;
                    aimPitch = 0f;
                    yield return Wait(0.35f);
                    Note("  見回し " + tag + " +" + (k * 45) + " 度 目=(" + player.Yaw.ToString("0") + ", " + player.Pitch.ToString("0") + ")");
                    yield return Snap(tag + "_yaw" + (k * 45).ToString("000"));
                }
                foreach (var up in new[] { -14f, 14f })
                {
                    aimYaw = baseYaw;
                    aimPitch = up;
                    yield return Wait(0.35f);
                    Note("  縦 " + tag + " " + up + " 度 目=(" + player.Yaw.ToString("0") + ", " + player.Pitch.ToString("0") + ")");
                    yield return Snap(tag + "_pitch" + (up < 0f ? "m" : "p") + Mathf.Abs(up).ToString("00"));
                }
                aimYaw = baseYaw;
                aimPitch = basePitch;
                yield return Wait(0.2f);
                aim = false;
                force = false;
                hud.SetPrompt(null);
            }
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
