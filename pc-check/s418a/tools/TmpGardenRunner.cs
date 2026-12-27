#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 使い捨て。場面6を再生の中で動かし、目の回り方・口元へ寄る画角・右上の行・ピンの絵を撮ってログに取る。コミットしない。
    /// 押す操作は GardenMemoryDirector.PressInteract、庭を見回す段の視線は Yaw と Pitch で向ける
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class TmpGardenRunner : MonoBehaviour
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
        GardenMemoryDirector d;
        PlayerController player;
        HudView hud;
        UiLens ui;
        Camera eyeCam;
        TMP_Text caption, promptText;
        float nextTick;
        bool aim;
        float aimHead, aimPitch;
        float firstShown = -1f;
        string capWas;
        Transform her;

        public static void Launch(string dir)
        {
            var go = new GameObject("TmpGardenRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<TmpGardenRunner>().dir = dir;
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
            if (Time.realtimeSinceStartup - began > 300f && !done) { Note("!! 全体の時間切れ"); Quit(3); }
        }

        void LateUpdate()
        {
            if (done) return;
            if (aim && player != null)
            {
                player.Yaw = player.transform.eulerAngles.y + aimHead;
                player.Pitch = aimPitch;
            }
            if (d != null)
            {
                if (firstShown < 0f && d.Showing) { firstShown = Time.time; Note("板が初めて出た 庭 " + d.Garden.ToString("0.00") + " " + Rows()); }
                if (firstShown >= 0f && caption != null)
                {
                    var now = Cap();
                    if (now != capWas) { capWas = now; Note("  板が出て +" + (Time.time - firstShown).ToString("0.00") + " 板 " + d.Showing + " 右上[" + now + "]"); }
                }
            }
            if (d != null && Time.time >= nextTick)
            {
                nextTick = Time.time + 0.2f;
                Note("  ・" + Look() + (her != null ? " 女性の向き " + her.eulerAngles.y.ToString("0") + " 所 " + her.position.x.ToString("0.0") + "," + her.position.z.ToString("0.0") : "") + " 気づいた庭の秒 " + d.NoticeAt.ToString("0.00"));
            }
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

        void Set(object o, string name, object value)
        {
            var f = o != null ? o.GetType().GetField(name, Any) : null;
            if (f == null) { Note("!! field " + name); return; }
            f.SetValue(o, value);
        }

        string Cap() { return caption != null ? caption.text.Replace("\n", " / ") : "?"; }

        string Prompt()
        {
            if (hud == null || promptText == null || !Get<bool>(hud, "promptOn")) return "";
            return Tags.Replace(promptText.text ?? "", "").Trim();
        }

        string Look()
        {
            var head = Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw);
            return d.Current + " 時計 " + d.Clock.ToString("0.00") + " 庭 " + d.Garden.ToString("0.00") + " 首 " + head.ToString("0.0") + " 上下 " + player.Pitch.ToString("0.0")
                + " 画角 " + (eyeCam != null ? eyeCam.fieldOfView.ToString("0.0") : "-") + " 寄り " + d.CloseUp.ToString("0.00") + " 口が動く秒 " + d.CallAt.ToString("0.00")
                + " 影 " + d.Shade.ToString("0.00") + " 離れ " + d.Apart.ToString("0.0") + " 案内[" + Prompt() + "] 板 " + d.Showing + " 読んでいる " + d.Reading;
        }

        string Rows()
        {
            if (caption == null) return "右上 無し";
            caption.ForceMeshUpdate(true);
            var cursor = caption.GetComponentInChildren<TextCursor>(true);
            return "右上[" + Cap() + "] 行数 " + caption.textInfo.lineCount + " 字の大きさ " + caption.fontSize.ToString("0.0") + " 幅 " + caption.preferredWidth.ToString("0.0") + " 高さ " + caption.preferredHeight.ToString("0.0")
                + " 箱 " + caption.rectTransform.rect.width.ToString("0") + "×" + caption.rectTransform.rect.height.ToString("0") + " 出ている " + caption.enabled
                + " カーソル " + (cursor != null ? (cursor.Shown ? "出ている " + ((RectTransform)cursor.transform).localPosition.ToString("0") : "消えている") : "無い");
        }

        IEnumerator Run()
        {
            yield return null;
            yield return null;
            d = FindAnyObjectByType<GardenMemoryDirector>();
            if (d == null || !d.Running) { Note("!! GardenMemoryDirector が動いていない"); Quit(2); yield break; }
            player = Get<PlayerController>(d, "player");
            hud = Get<HudView>(d, "hud");
            caption = Get<TMP_Text>(d, "caption");
            promptText = Get<TMP_Text>(hud, "promptText");
            eyeCam = player.Eye.GetComponentInChildren<Camera>(true);
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
            lamp = Get<Light>(d, "mouthLight");
            Note("scene " + SceneManager.GetActiveScene().name + " mute=" + UnityEditor.EditorUtility.audioMasterMute + " 画角 " + (eyeCam != null ? eyeCam.fieldOfView.ToString("0.0") : "-")
                + " closeView " + Get<float>(d, "closeView") + " closeLight " + Get<float>(d, "closeLight") + " closeShade " + Get<float>(d, "closeShade") + " shadeDark " + Get<float>(d, "shadeDark")
                + " 灯りの角度 " + (lamp != null ? lamp.spotAngle.ToString("0.0") : "-") + " 灯りの強さ " + Get<float>(d, "mouthIntensity"));

            yield return Until("聞き返す案内", () => d.CanAsk, 20f);
            yield return Wait(0.4f);
            d.PressInteract();
            yield return Until("庭を見回す段", () => d.Current == GardenMemoryDirector.Beat.Garden, 10f);
            yield return Wait(0.6f);
            // 頭の考えを送る
            var sent = 0;
            while (d.Reading && sent < 12) { d.PressInteract(); sent++; yield return Wait(0.5f); }
            Note("庭を見回す段。送った考え " + sent + " " + Rows());
            var woman = Get<Component>(d, "woman");
            if (woman == null) { Note("!! 女性が無い"); Quit(4); yield break; }
            her = woman.transform;
            // 女性の顔へ目を向けたまま、板が初めて出てから 2.2 秒まで。名が入るのは板が出て 0.9 秒から 1.4 秒
            var from = Time.time;
            var shot = 0;
            var shotsAt = new[] { 0.50f, 1.05f, 1.25f, 1.60f };
            while ((firstShown < 0f || Time.time - firstShown < 2.2f) && Time.time - from < 12f)
            {
                LookAtHer();
                if (firstShown >= 0f && shot < shotsAt.Length && Time.time - firstShown >= shotsAt[shot])
                {
                    var name = "shown_" + Mathf.RoundToInt(shotsAt[shot] * 100f).ToString("000");
                    shot++;
                    yield return Snap(name);
                    continue;
                }
                yield return null;
            }
            if (firstShown < 0f) { Note("!! 板が出ない " + Look()); Quit(5); yield break; }
            Note("板が出て 2.2 秒。板 " + d.Showing + " 気づいた庭の秒 " + d.NoticeAt.ToString("0.00") + " " + Rows());
            if (!Cap().Contains("『" + GardenMemory.Garbled + "』")) Note("!! 右上に文字化けの名が入っていない");
            // 花を読む
            var sights = Get<GardenSight[]>(d, "sights");
            GardenSight flowers = null;
            if (sights != null) foreach (var x in sights) if (x.Lines == GardenMemory.FlowersLines) flowers = x;
            if (flowers == null) { Note("!! 花の見る所が無い"); Quit(6); yield break; }
            from = Time.time;
            while (d.Aimed != flowers.Label && Time.time - from < 6f) { Face(player.Eye.position + flowers.Direction * 3f); yield return null; }
            Note("花へ目を向けた 案内[" + Prompt() + "] 板 " + d.Showing);
            yield return Wait(0.6f);
            d.PressInteract();
            yield return Wait(0.6f);
            sent = 0;
            while (d.Reading && sent < 12) { yield return Wait(1.2f); d.PressInteract(); sent++; yield return Wait(0.3f); }
            Note("花の考えを送った " + sent + " 花を読んだ=" + d.FlowersRead + " 目を離していた秒 " + d.Away.ToString("0.0"));
            // 目を離した秒が足りるまで、女性から外した所を見ている
            var headNow = Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw);
            aimPitch = player.Pitch;
            aimHead = Mathf.Clamp(headNow > 0f ? headNow - 75f : headNow + 75f, -88f, 88f);
            aim = true;
            from = Time.time;
            while (d.Away < 4.3f && Time.time - from < 10f) yield return null;
            Note("目を離していた秒 " + d.Away.ToString("0.0") + " 板 " + d.Showing);
            // 女性へ目を戻す。気づくまで
            var back = Time.time;
            while (d.NoticeAt < 0f && Time.time - back < 12f) { LookAtHer(); yield return null; }
            if (d.NoticeAt < 0f) { Note("!! 気づかない " + Look()); Quit(7); yield break; }
            var noticed = Time.time;
            aim = false;
            Note("気づいた。目を戻して " + (noticed - back).ToString("0.00") + " 秒 庭 " + d.Garden.ToString("0.00") + " 板 " + d.Showing + " 右上[" + Cap() + "]");
            shot = 0;
            var after = new[] { 0.9f, 1.6f, 2.6f, 3.6f, 4.6f };
            while (d.Current == GardenMemoryDirector.Beat.Garden && Time.time - noticed < 20f)
            {
                if (shot < after.Length && Time.time - noticed >= after[shot])
                {
                    var name = "noticed_" + Mathf.RoundToInt(after[shot] * 10f).ToString("00");
                    shot++;
                    yield return Snap(name);
                    continue;
                }
                yield return null;
            }
            Note("切れた。気づいてから " + (Time.time - noticed).ToString("0.00") + " 秒 " + d.Current + " 右上[" + Cap() + "]");
            Quit(0);
        }

        void LookAtHer()
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(her, out face, out chest, out hips);
            Face(face);
        }

        Light lamp;

        /// <summary>顔として沈めるマテリアルの数と名</summary>
        void Faces()
        {
            var faces = Get<bool[][]>(d, "faces");
            var skins = Get<Renderer[]>(d, "skins");
            if (faces == null || skins == null) { Note("!! faces か skins が無い"); return; }
            var s = new StringBuilder("顔のマテリアル: ");
            var n = 0;
            for (var i = 0; i < skins.Length; i++)
            {
                if (skins[i] == null || faces[i] == null) continue;
                var mats = skins[i].sharedMaterials;
                for (var m = 0; m < mats.Length && m < faces[i].Length; m++)
                    if (faces[i][m]) { n++; s.Append(skins[i].name).Append('/').Append(mats[m] != null ? mats[m].name : "?").Append("  "); }
            }
            Note(s + "計 " + n + "（レンダラー " + skins.Length + "）");
        }

        /// <summary>
        /// 時計を止めて、顔の沈め方（closeShade）・口元の灯り（closeLight）・狭めた画角（closeView）・灯りの角度を替えた絵を撮り比べる。
        /// 先頭は前の見え方（沈めない・灯り0.25）
        /// </summary>
        IEnumerator Variants(string tag)
        {
            var scale = Time.timeScale;
            Time.timeScale = 0f;
            var shade0 = Get<float>(d, "closeShade");
            var light0 = Get<float>(d, "closeLight");
            var view0 = Get<float>(d, "closeView");
            var angle0 = lamp != null ? lamp.spotAngle : 0f;
            // 沈め方, 灯り, 画角, 灯りの角度（0 なら変えない）
var table = new[]
            {
                new Vector4(1f, 0.25f, 26f, 0f),
            };
            for (var i = 0; i < table.Length; i++)
            {
                var v = table[i];
                Set(d, "closeShade", v.x);
                Set(d, "closeLight", v.y);
                Set(d, "closeView", v.z);
                if (lamp != null) lamp.spotAngle = v.w > 0f ? v.w : angle0;
                yield return null;
                yield return null;
                yield return null;
                var name = tag + "_" + (char)('a' + i) + "_s" + Mathf.RoundToInt(v.x * 100f).ToString("000") + "_l" + Mathf.RoundToInt(v.y * 100f).ToString("000") + "_v" + Mathf.RoundToInt(v.z) + (v.w > 0f ? "_a" + Mathf.RoundToInt(v.w) : "");
                Note(name + " 顔の沈め方 " + Get<float>(d, "faceShade").ToString("0.000") + " 灯り " + (lamp != null ? lamp.intensity.ToString("0.00") + "（" + (lamp.enabled ? "点" : "消") + "）" : "-") + " " + Look());
                yield return Snap(name);
            }
            Set(d, "closeShade", shade0);
            Set(d, "closeLight", light0);
            Set(d, "closeView", view0);
            if (lamp != null) lamp.spotAngle = angle0;
            yield return null;
            yield return null;
            Time.timeScale = scale;
        }

        string Pins()
        {
            var pins = FindAnyObjectByType<SightPins>();
            if (pins == null) return "無い";
            var s = new StringBuilder();
            foreach (var img in pins.GetComponentsInChildren<UnityEngine.UI.RawImage>(true))
            {
                var r = img.rectTransform;
                s.Append(img.enabled ? "出 " : "消 ").Append(r.anchorMin.x.ToString("0.00")).Append('/').Append(r.anchorMin.y.ToString("0.00")).Append("  ");
            }
            return s.ToString();
        }

        void Face(Vector3 point)
        {
            var eye = player.Eye.position;
            var to = point - eye;
            var yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            var pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
            aim = true;
            aimHead = Mathf.DeltaAngle(player.transform.eulerAngles.y, yaw);
            aimPitch = pitch;
        }

        IEnumerator Until(string what, Func<bool> met, float limit)
        {
            var from = Time.time;
            while (!met())
            {
                if (Time.time - from > limit) { Note("!! 時間切れ: " + what + " " + (d != null && player != null ? Look() : "")); yield break; }
                yield return null;
            }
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
