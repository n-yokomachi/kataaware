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
    /// 使い捨て。場面4を再生の中で動かし、板と右上の行と台詞の窓と眩暈の絵を撮ってログに取る。コミットしない。
    /// 押す操作は DiveDirector.PressInteract、視線は Yaw と Pitch で向ける。歩く代わりに立ち位置を置き直す。
    /// 絵は目のカメラを写したカメラで 3D を描き、粗い UI の絵を重ねる
    /// </summary>
    [DefaultExecutionOrder(10001)]
    public sealed class TmpTallyRunner : MonoBehaviour
    {
        /// <summary>tour は Tour の順に照合しながら渡る。lee はリーから始めて行き止まりのリストまで。lurch は電車の「わっ」</summary>
        public static string Mode = "tour";
        static readonly int[] Tour = { 0, 1, 8, 15, 9, 10, 2, 3 };

        /// <summary>3D の絵と UI の RenderTexture を重ねる。エディタの側（TmpDivePlay）が入れる</summary>
        public static Func<Texture2D, RenderTexture, int, int, Texture2D> Blend;

        const BindingFlags Any = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        const int W = 960, H = 540;
        static readonly Regex Tags = new Regex("<[^>]*>");

        /// <summary>ある行で撮る絵と、その行を出しておく秒</summary>
        sealed class Hook
        {
            public string key;
            public string name;
            public float[] at = new float[0];
            public float hold = 1f;
            /// <summary>次の行で撮る秒。0 なら撮らない</summary>
            public float next;
            /// <summary>この秒に、円を消した絵と、円を左上へ置いた絵も撮る。0 なら撮らない</summary>
            public float compare;
        }

        string dir;
        StreamWriter log;
        float began;
        bool done;
        bool abort;
        int shots;
        string pending;
        bool orient;
        DiveDirector dive;
        PlayerController player;
        HudView hud;
        HoloPanel panel;
        DazeVolume daze;
        HostBody body;
        UiLens ui;
        Camera eyeCam;
        TMP_Text caption, promptText;

        public static void Launch(string dir)
        {
            var go = new GameObject("TmpTallyRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<TmpTallyRunner>().dir = dir;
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
            Watch();
            if (Time.realtimeSinceStartup - began > (Mode == "flow" ? 1900f : Mode == "tour" || Mode == "census" ? 1380f : Mode == "fix5" ? 900f : 520f) && !done) { Note("!! 全体の時間切れ"); Quit(3); }
        }

        string watched = "";
        bool wasOpen;
        int burst;

        /// <summary>板の3つの字の子の物（アトラスの二枚目より後の字を描く）の様子が前のフレームから変わったらログに書く</summary>
        void Watch()
        {
            if (done || panel == null || Mode == "fix5" || Mode == "flow") return;
            var sb = new StringBuilder();
            foreach (var name in new[] { "rowText", "actionText", "noteText" })
            {
                var t = Get<TMP_Text>(panel, name);
                if (t == null) continue;
                sb.Append(name).Append(t.isActiveAndEnabled ? "" : "(伏せ)").Append(" 数=").Append(t.textInfo != null ? t.textInfo.materialCount : -1).Append(':');
                foreach (var sub in t.GetComponentsInChildren<TMP_SubMesh>(true))
                {
                    var r = sub.GetComponent<Renderer>();
                    var mf = sub.GetComponent<MeshFilter>();
                    var mat = r != null ? r.sharedMaterial : null;
                    sb.Append(" {有効=").Append(sub.gameObject.activeInHierarchy ? 1 : 0).Append(sub.enabled ? 1 : 0).Append(r != null && r.enabled ? 1 : 0)
                        .Append(" マテリアル=").Append(mat != null ? "#" + mat.GetInstanceID() : "消えた")
                        .Append(" テクスチャ=").Append(mat != null && mat.mainTexture != null ? "#" + mat.mainTexture.GetInstanceID() : "無し")
                        .Append(" メッシュ=").Append(mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount + "/" + mf.sharedMesh.bounds.size.ToString("F2") : "無し").Append('}');
                }
                sb.Append(" | ");
            }
            var now = sb.ToString();
            if (now == watched) return;
            watched = now;
            Note("    [板の字の子 フレーム " + Time.frameCount + "] " + now);
        }

        bool tiltLog;
        int tilted;
        Vector2 mostTilt;
        float mostStep;

        void LateUpdate()
        {
            if (done) return;
            if (tiltLog && player != null && (player.EyeTilt != Vector2.zero || player.EyeOffset != Vector3.zero))
            {
                tilted++;
                var t = player.EyeTilt;
                if (t.magnitude > mostTilt.magnitude) mostTilt = t;
                mostStep = Mathf.Max(mostStep, player.EyeOffset.magnitude);
                if (tilted % 3 == 1) Note("    傾き 上下 " + t.x.ToString("0.00") + " 左右 " + t.y.ToString("0.00") + " 度、位置のずれ " + player.EyeOffset.ToString("F3") + "（" + tilted + " フレーム目） 目の向き Yaw " + player.Yaw.ToString("0.0") + " Pitch " + player.Pitch.ToString("0.0"));
            }
            if (ui != null) { ui.Fit(W, H); ui.Draw(); }
            var chainNow = dive != null ? Get<DiveChain>(dive, "chain") : null;
            if (chainNow != null && chainNow.CanCut && !wasOpen)
            {
                wasOpen = true;
                burst = Mode == "tour" || Mode == "lee" ? 27 : 0;
                Note("  ** 切断が開いた（フレーム " + Time.frameCount + "） " + State() + " 右上の生の字=" + Raw() + " | " + Sound());
            }
            if (burst > 0)
            {
                burst--;
                if (burst % 3 == 2 && pending == null)
                {
                    pending = "open_tally_" + (8 - burst / 3);
                    Note("    " + pending + " 右上の生の字=" + Raw());
                }
            }
            if (pending == null) return;
            var name = pending;
            pending = null;
            if (orient)
            {
                Shader.SetGlobalVector("_DazeFocus", new Vector4(0.25f, 0.75f, 0.12f * H / W, 0.12f));
                Shader.SetGlobalFloat("_DazeFocusClear", 1f);
            }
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

        object Call(object o, string name, params object[] args)
        {
            var m = o.GetType().GetMethod(name, Any);
            if (m == null) { Note("!! method " + name); return null; }
            return m.Invoke(o, args);
        }

        string Cap() { return caption != null ? caption.text.Replace("\n", " / ") : "?"; }

        string Prompt()
        {
            if (hud == null || promptText == null || !Get<bool>(hud, "promptOn")) return "";
            return Tags.Replace(promptText.text ?? "", "").Trim();
        }

        IEnumerator Run()
        {
            yield return null;
            yield return null;
            dive = FindAnyObjectByType<DiveDirector>();
            if (dive == null) { Note("!! DiveDirector が無い"); Quit(2); yield break; }
            player = Get<PlayerController>(dive, "player");
            hud = Get<HudView>(dive, "hud");
            panel = Get<HoloPanel>(dive, "panel");
            daze = Get<DazeVolume>(dive, "daze");
            body = Get<HostBody>(dive, "body");
            caption = Get<TMP_Text>(dive, "caption");
            promptText = Get<TMP_Text>(hud, "promptText");
            eyeCam = player.Eye.GetComponentInChildren<Camera>(true);
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
            Note("scene " + SceneManager.GetActiveScene().name + " mute=" + UnityEditor.EditorUtility.audioMasterMute + " batch=" + Application.isBatchMode
                + " 画面 " + Screen.width + "×" + Screen.height + " UiLens=" + (ui != null) + " 重ねる関数=" + (Blend != null) + " cutAfter=" + Get<int>(dive, "cutAfter"));
            yield return Wait(1.0f);

            Note("mode " + Mode + " 場面3で選んだ相手 DiveHandoff.First=" + DiveHandoff.First + " 最初の記憶=" + dive.Current + " 行き止まり=" + Get<bool>(dive, "stranded") + " 右上=" + Cap() + " nameAfter=" + Get<float>(dive, "nameAfter"));
            if (Mode == "fix5") yield return Fix5();
            else if (Mode == "flow") yield return FlowCheck();
            else if (Mode == "census") yield return Part("16の記憶の分かれ目ごとに、何もしない時に何が出ているか", Census());
            else if (Mode == "tour") yield return Part("通し: Tour の順に、会話を読んで照合を待ってから渡る", TourWalk());
            else if (Mode == "lee") yield return Part("リーから: 行き止まりのリスト", LeeWalk());
            else
            {
                yield return Part("1 エミリーの記憶（4度）", Jolt(4, false));
                yield return Part("2 プリヤの記憶（6度）", Jolt(11, true));
            }
            Quit(0);
        }

        IEnumerator TourWalk()
        {
            // 1フレームを 1/30 秒に固定する。撮る間に時間が飛ばない
            Time.captureFramerate = 30;
            var began = Time.time;
            var chain = Get<DiveChain>(dive, "chain");
            for (var n = 0; n < Tour.Length; n++)
            {
                var i = Tour[n];
                if (dive.Current != i) { Note("!! 記憶 " + i + " に居ない: " + dive.Current); abort = true; yield break; }
                var from = Time.time;
                Note("-- 記憶 " + i + " に入った " + State() + " 右上=" + Cap() + " | " + Sound());
                var shut = !chain.CanCut;
                yield return Through(i, n == 0 ? "t00_m0" : null, null);
                if (abort) yield break;
                var talked = Time.time - from;
                var last = n + 1 >= Tour.Length;
                var next = !last ? Tour[n + 1] : 11;
                yield return Settle(next, "t" + n.ToString("00") + "_m" + i + "_verdict");
                if (abort) yield break;
                Note("  記憶 " + i + ": 会話 " + talked.ToString("0.0") + " 秒、その後に照合を待った " + (Time.time - from - talked).ToString("0.0") + " 秒、通しで " + (Time.time - began).ToString("0.0") + " 秒 " + State());
                if (shut && chain.CanCut)
                {
                    yield return BoardBlink(next, "t" + n.ToString("00") + "_open_board");
                    if (abort) yield break;
                }
                if (last)
                {
                    yield return Board(2, "t" + n.ToString("00") + "_m" + i + "_board_to2", false);
                    if (abort) yield break;
                    yield return Board(next, "t" + n.ToString("00") + "_m" + i + "_board_to" + next, false);
                    if (abort) yield break;
                    yield return Trials();
                    yield return CutNow();
                    yield break;
                }
                yield return Board(next, "t" + n.ToString("00") + "_m" + i + "_board_to" + next, true);
                if (abort) yield break;
                yield return Wait(0.5f);
            }
            Logs();
        }

        string Raw()
        {
            return caption != null ? (caption.text ?? "").Replace("\n", " / ") : "(無い)";
        }

        /// <summary>0.1 秒ごとに 8 枚撮る。点滅の点いた所と消えた所が入る。board なら板の二行目、そうでなければ右上の字をログに書く</summary>
        IEnumerator Blink(string name, bool board)
        {
            for (var k = 0; k < 8; k++)
            {
                Note("    " + name + "_" + k + " " + (board ? "板=" + (panel != null ? panel.Action : "-") : "右上の生の字=" + Raw()));
                yield return Snap(name + "_" + k);
                yield return null;
                yield return null;
            }
        }

        /// <summary>切断が開いた後に初めて板を出して、板の「切断」の点滅を撮る</summary>
        IEnumerator BoardBlink(int target, string name)
        {
            var who = Toward(target);
            if (who == null) { Note("!! 飛び先の人が居ない " + target); abort = true; yield break; }
            var from = Time.time;
            var aimAt = Time.time;
            var tries = 0;
            while (!(dive.Shown == who && panel != null && panel.Showing && Prompt().Contains("潜る")))
            {
                if (Time.time - from > 40f) { Note("!! 時間切れ: 開いた後の板 " + target + " 案内=[" + Prompt() + "] " + Why(who)); abort = true; yield break; }
                Aim(who);
                if (Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                yield return null;
            }
            Note("  開いた後の板が出た " + who.name + " 案内=[" + Prompt() + "] " + BoardState());
            yield return Blink(name, true);
        }

        /// <summary>板を出したまま、字を作り直すきっかけを一つずつ起こして、板の名の字が抜けるかを撮る</summary>
        IEnumerator Trials()
        {
            Note("  -- 検証: きっかけごとに板の字の子を見る（フレーム " + Time.frameCount + "）");
            Note("    板の一行目: " + Glyphs(Get<TMP_Text>(panel, "rowText")));
            Note("    板の二行目: " + Glyphs(Get<TMP_Text>(panel, "actionText")));
            Note("    右上: " + GlyphsUi(caption));
            yield return Trial("1_select1", () => panel.Select(1));
            yield return Trial("2_select0", () => panel.Select(0));
            yield return Trial("3_caption", () => caption.ForceMeshUpdate(true, true));
            yield return Trial("4_action", () => Get<TMP_Text>(panel, "actionText").ForceMeshUpdate(true, true));
            yield return Trial("5_caption_text", () => { var was = caption.text; caption.text = was + " "; });
            yield return Trial("6_note", () => panel.Note("未照合　2人"));
        }

        IEnumerator Trial(string name, Action act)
        {
            Note("    検証 " + name + " を起こす（フレーム " + Time.frameCount + "）");
            act();
            yield return null;
            yield return null;
            yield return null;
            yield return null;
            Note("    検証 " + name + " の4フレーム後 板の一行目: " + Glyphs(Get<TMP_Text>(panel, "rowText")));
            yield return Snap("trial_" + name);
        }

        /// <summary>右上の行（UGUI）の、アトラスの二枚目より後の字を描く子の物</summary>
        string GlyphsUi(TMP_Text t)
        {
            if (t == null) return "(無い)";
            var sb = new StringBuilder();
            sb.Append("マテリアル数 ").Append(t.textInfo.materialCount).Append(" 元のマテリアル=").Append(t.fontSharedMaterial != null ? t.fontSharedMaterial.name + "#" + t.fontSharedMaterial.GetInstanceID() : "無し").Append(" 子:");
            foreach (var sub in t.GetComponentsInChildren<TMP_SubMeshUI>(true))
            {
                var mat = sub.sharedMaterial;
                sb.Append(" {").Append(sub.name).Append(" 有効=").Append(sub.gameObject.activeInHierarchy)
                    .Append(" マテリアル=").Append(mat != null ? mat.name + "#" + mat.GetInstanceID() : "無し").Append("}");
            }
            return sb.ToString();
        }

        /// <summary>出ている板で「切断」を選んで押し、黒の上に残る字と場面5の頭を撮る</summary>
        IEnumerator CutNow()
        {
            if (dive.Shown == null || panel == null || !panel.Showing) { Note("!! 板が出ていない"); abort = true; yield break; }
            panel.Select(1);
            yield return null;
            yield return null;
            Note("  切断を選んだ 案内=[" + Prompt() + "] 板=" + panel.Action + " 選び=" + panel.Index + " 右上の生の字=" + Raw());
            Note("    切断を選んだ後 板の一行目: " + Glyphs(Get<TMP_Text>(panel, "rowText")));
            yield return Snap("cut_0_selected");
            dive.PressInteract();
            var from = Time.time;
            while (!Get<bool>(dive, "cutting"))
            {
                if (Time.time - from > 2f) { Note("!! 切断が始まらない 案内=[" + Prompt() + "] 選び=" + panel.Index); abort = true; yield break; }
                yield return null;
            }
            var t0 = Time.time;
            var heart = body != null ? Get<AudioSource>(body, "heart") : null;
            Note("  切断を押した " + State() + " | " + Sound() + " 心音=" + (heart != null && heart.isPlaying) + " DiveHandoff.Row=" + (DiveHandoff.Row ?? "null"));
            var at = new[] { 0.04f, 0.20f, 0.36f, 0.50f, 0.70f, 1.20f, 1.70f, 2.40f };
            for (var k = 0; k < at.Length; k++)
            {
                while (Time.time - t0 < at[k]) yield return null;
                var cursor = caption != null ? caption.GetComponentInChildren<TextCursor>(true) : null;
                Note("    cut +" + (Time.time - t0).ToString("0.00") + " 右上の生の字=" + Raw() + " 字の濃さ=" + (caption != null ? caption.alpha.ToString("0.00") : "-")
                    + " カーソル=" + (cursor != null && cursor.Shown) + " 字の順=" + (caption != null ? caption.transform.GetSiblingIndex() + "/" + caption.transform.parent.childCount : "-")
                    + " 場面=" + SceneManager.GetActiveScene().name);
                yield return Snap("cut_" + (k + 1) + "_" + Mathf.RoundToInt(at[k] * 100f).ToString("000"));
            }
            var wait = Time.time;
            while (SceneManager.GetActiveScene().name == "Dive")
            {
                if (Time.time - wait > 6f) { Note("!! 場面が替わらない"); abort = true; yield break; }
                yield return null;
            }
            Note("  場面が替わった +" + (Time.time - t0).ToString("0.00") + " 秒 → " + SceneManager.GetActiveScene().name);
            yield return null;
            yield return null;
            Rebind();
            var k2 = 0;
            foreach (var more in new[] { 1.5f, 2.5f, 3.0f })
            {
                yield return Wait(more);
                Note("    場面5 +" + (Time.time - t0).ToString("0.0") + " 秒 残る行の部品=" + (FindAnyObjectByType<LingerRow>() != null) + " 行の物=" + (GameObject.Find("LingerRow") != null)
                    + " DiveHandoff.Row=" + (DiveHandoff.Row ?? "null") + " 黒=" + (hud != null ? hud.Fade.ToString("0.00") : "-"));
                yield return Snap("rest_" + (k2++));
            }
        }

        /// <summary>場面が替わった後に、撮るカメラとHUDをつなぎ直す</summary>
        void Rebind()
        {
            player = FindAnyObjectByType<PlayerController>();
            eyeCam = player != null && player.Eye != null ? player.Eye.GetComponentInChildren<Camera>(true) : Camera.main;
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
            hud = FindAnyObjectByType<HudView>();
            Note("  つなぎ直した カメラ=" + (eyeCam != null) + " UiLens=" + (ui != null) + " HUD=" + (hud != null));
        }

        /// <summary>字ごとのマテリアルの番号とアトラスの枚目、子の物（2枚目より後のアトラスの字を描く）の様子。字の形は作り直さずに今のまま読む</summary>
        string Glyphs(TMP_Text t)
        {
            if (t == null) return "(無い)";
            var info = t.textInfo;
            var sb = new StringBuilder();
            var font = t.font;
            sb.Append("字数 ").Append(info.characterCount).Append(" マテリアル数 ").Append(info.materialCount)
                .Append(" アトラス ").Append(font != null && font.atlasTextures != null ? font.atlasTextures.Length : -1).Append(" [");
            for (var k = 0; k < info.characterCount && k < info.characterInfo.Length; k++)
            {
                var c = info.characterInfo[k];
                if (c.character == '\u3000' || c.character == ' ') continue;
                sb.Append(c.character).Append(":m").Append(c.materialReferenceIndex);
                TMP_Character ch;
                if (font != null && font.characterLookupTable != null && font.characterLookupTable.TryGetValue(c.character, out ch) && ch != null && ch.glyph != null) sb.Append('p').Append(ch.glyph.atlasIndex);
                if (!c.isVisible) sb.Append('x');
                sb.Append(' ');
            }
            sb.Append("]");
            for (var m = 0; info.meshInfo != null && m < info.materialCount && m < info.meshInfo.Length; m++) sb.Append(" m").Append(m).Append("の頂点=").Append(info.meshInfo[m].vertexCount);
            var own = t.GetComponent<Renderer>();
            sb.Append(" 親: 描画=").Append(own != null && own.enabled).Append(" 順=").Append(own != null ? own.sortingOrder : -99).Append(" 層=").Append(t.gameObject.layer)
                .Append(" 元のマテリアル=").Append(t.fontSharedMaterial != null ? t.fontSharedMaterial.name + "#" + t.fontSharedMaterial.GetInstanceID() : "無し");
            sb.Append(" 子:");
            foreach (var sub in t.GetComponentsInChildren<TMP_SubMesh>(true))
            {
                var r = sub.GetComponent<Renderer>();
                var mf = sub.GetComponent<MeshFilter>();
                var mat = r != null ? r.sharedMaterial : null;
                sb.Append(" {").Append(sub.name).Append(" 有効=").Append(sub.gameObject.activeInHierarchy).Append(" 描画=").Append(r != null && r.enabled)
                    .Append(" マテリアル=").Append(mat != null ? mat.name + "#" + mat.GetInstanceID() : "消えた")
                    .Append(" テクスチャ=").Append(mat != null && mat.mainTexture != null ? mat.mainTexture.name + "#" + mat.mainTexture.GetInstanceID() : "無し")
                    .Append(" 頂点=").Append(mf != null && mf.sharedMesh != null ? mf.sharedMesh.vertexCount : -1)
                    .Append(" 層=").Append(sub.gameObject.layer).Append(" 順=").Append(r != null ? r.sortingOrder : -99).Append("}");
            }
            if (font != null && font.atlasTextures != null)
            {
                sb.Append(" アトラスの物:");
                foreach (var tex in font.atlasTextures) sb.Append(' ').Append(tex != null ? "#" + tex.GetInstanceID() + "(" + tex.width + ")" : "null");
            }
            return sb.ToString();
        }

        IEnumerator LeeWalk()
        {
            var want = new[] { 13, 14, 7 };
            for (var n = 0; n < 4; n++)
            {
                var i = dive.Current;
                Note("-- 記憶 " + i + " に入った " + State() + " 右上=" + Cap());
                yield return Through(i, null, null);
                if (abort) yield break;
                var next = -1;
                foreach (var w in want) if (next < 0 && w != i && Toward(w) != null) next = w;
                yield return Settle(next, "lee" + n + "_m" + i + "_verdict");
                if (abort) yield break;
                Note("  記憶 " + i + " の照合の後 行き止まり=" + Get<bool>(dive, "stranded") + " " + State());
                if (Get<bool>(dive, "stranded")) { yield return ListOpen(next); yield break; }
                yield return Board(next, "lee" + n + "_m" + i + "_board_to" + next, true);
                if (abort) yield break;
                yield return Wait(0.5f);
            }
            Note("!! 行き止まりにならなかった");
        }

        /// <summary>会話を全部終えた後、次に潜る相手だけを見て照合が済むのを待つ（自動で遊ぶ道具と同じ待ち方）。右上の字が変わるたびに書く</summary>
        IEnumerator Settle(int next, string shot)
        {
            var who = Toward(next);
            var chain = Get<DiveChain>(dive, "chain");
            var had = chain.People;
            var from = Time.time;
            var seen = Cap();
            Note("  照合を待つ（見るのは " + (who != null ? who.name : "誰も") + "） 済んでいる=" + dive.Matched + " 右上=" + seen);
            while (!dive.Matched)
            {
                if (Time.time - from > 30f) { Note("!! 時間切れ: 照合が済まない 右上=" + Cap()); abort = true; yield break; }
                if (who != null) Aim(who);
                yield return null;
                if (Cap() != seen) { seen = Cap(); Note("    +" + (Time.time - from).ToString("0.00") + " 秒 右上=" + seen); }
            }
            yield return null;
            Note("  照合が済んだ +" + (Time.time - from).ToString("0.00") + " 秒 照合した人 " + had + " → " + chain.People + " 行き止まり=" + Get<bool>(dive, "stranded") + " 右上=" + Cap() + " | " + Rows());
            if (shot != null) yield return Snap(shot);
        }

        /// <summary>行き止まりの板で E を押してリストを開き、開いた時に選ばれている行のまま E で決める</summary>
        IEnumerator ListOpen(int toward)
        {
            var who = Toward(toward);
            if (who == null) { Note("!! 見える人が居ない"); abort = true; yield break; }
            var cur = dive.Current;
            var from = Time.time;
            var aimAt = Time.time;
            var tries = 0;
            var readyAt = -1f;
            while (true)
            {
                if (Time.time - from > 40f) { Note("!! 時間切れ: 行き止まりの板 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " 案内=[" + Prompt() + "] " + Why(who)); abort = true; yield break; }
                Aim(who);
                var ready = dive.Shown == who && Prompt().Contains(DiveDirector.ListLabel);
                if (ready && readyAt < 0f) readyAt = Time.time;
                if (!ready) readyAt = -1f;
                if (ready && Time.time - readyAt > 0.6f) break;
                if (!ready && Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                yield return null;
            }
            Note("  行き止まりの板 " + who.name + " 案内=[" + Prompt() + "] " + BoardState() + " 右上=" + Cap());
            yield return Snap("lee_deadend_board");
            dive.PressInteract();
            from = Time.time;
            while (Get<Choice>(dive, "relist") == null)
            {
                if (Time.time - from > 3f) { Note("!! リストが開かない 案内=[" + Prompt() + "]"); abort = true; yield break; }
                yield return null;
            }
            var list = Get<Choice>(dive, "relist");
            yield return Wait(0.5f);
            Note("  リスト 問い=[" + list.Question + "] 行=" + string.Join(" | ", list.Options) + " 開いた時の選び=" + list.Index + " [" + list.Label + "] 小さい字=" + NotesOf(list));
            yield return Snap("lee_list_open");
            dive.PressInteract();
            from = Time.time;
            while (dive.Current == cur)
            {
                if (Time.time - from > 5f) { Note("!! 選んだ人の記憶へ渡らない " + State()); abort = true; yield break; }
                yield return null;
            }
            yield return Wait(2.0f);
            Note("  渡った後 " + State() + " 行き止まり=" + Get<bool>(dive, "stranded") + " 右上=" + Cap());
            yield return Snap("lee_after_pick");
        }

        string Sound()
        {
            var ring = Get<AudioSource>(dive, "ring");
            return "耳鳴り " + (ring != null ? ring.volume.ToString("0.000") + (ring.isPlaying ? "（鳴っている）" : "（止まっている）") : "まだ無い") + " 曲 " + MusicBed.Current;
        }

        IEnumerator Part(string name, IEnumerator steps)
        {
            abort = false;
            Note("==== " + name + " " + State());
            yield return steps;
            if (abort) Note("!! 「" + name + "」は途中で止めた");
            abort = false;
        }

        string State()
        {
            var chain = Get<DiveChain>(dive, "chain");
            if (chain == null) return "記憶=" + dive.Current;
            return "記憶=" + dive.Current + " 渡った数=" + chain.Hops + " 照合した人=" + chain.People + "/" + chain.Target + " 切断の大きさ=" + chain.CutSize.ToString("0.00") + " 押せる=" + chain.CanCut
                + " 開いた時の渡った数=" + chain.Opened + " 疲れ=" + chain.Past.ToString("0.00") + " 終えた照合=" + Matched().Count;
        }


        // ---- 分かれ目ごとの様子 ----

        static readonly Type[] One = { typeof(Transform) };

        bool Ask(string name, Transform who)
        {
            var m = typeof(DiveDirector).GetMethod(name, Any, null, One, null);
            if (m == null) { Note("!! method " + name); return false; }
            return (bool)m.Invoke(dive, new object[] { who });
        }

        /// <summary>見える人ごとの様子と、ピンと、案内</summary>
        string People()
        {
            var take = Get<Take>(dive, "take");
            var talks = Get<Exchange[]>(dive, "talks");
            var eye = player.Eye.position;
            var fwd = eyeCam != null ? eyeCam.transform.forward : player.Eye.forward;
            var sb = new StringBuilder();
            sb.Append("会話 ").Append(dive.Done).Append("/").Append(talks.Length).Append(" 着いた=").Append(Get<int>(dive, "came") == dive.Done)
              .Append(" 待った秒=").Append(Get<float>(dive, "waited").ToString("0.0")).Append(" 案内=[").Append(Prompt()).Append("] 出ている人=").Append(dive.Shown != null ? dive.Shown.name : "-")
              .Append(" 板=").Append(panel != null && panel.Showing);
            foreach (var who in take.People)
            {
                if (who == null) continue;
                Vector3 face, chest, hips;
                DiveDirector.Aims(who, out face, out chest, out hips);
                sb.Append(" | ").Append(who.name).Append(who.gameObject.activeInHierarchy ? "" : "(伏せ)")
                  .Append(" 板可=").Append(Ask("Divable", who) ? "○" : "×").Append(" 話可=").Append(Ask("Talkable", who) ? "○" : "×")
                  .Append(" 見える=").Append(Ask("Visible", who) ? "○" : "×").Append(" 映る=").Append(Ask("OnScreen", who) ? "○" : "×")
                  .Append(" 角 ").Append(Vector3.Angle(fwd, face - eye).ToString("0")).Append(" 距 ").Append(Vector3.Distance(eye, face).ToString("0.0"));
            }
            return sb.ToString();
        }

        /// <summary>出ているピン。画面の上の所（0〜1）と大きさと濃さ</summary>
        string Pins()
        {
            var pins = Get<DivePins>(dive, "pins");
            if (pins == null) return "ピン: まだ作っていない";
            var sb = new StringBuilder("ピン:");
            var n = 0;
            foreach (var p in pins.GetComponentsInChildren<UnityEngine.UI.RawImage>(true))
            {
                if (!p.enabled) continue;
                n++;
                var r = p.rectTransform;
                var rim = Mathf.Abs(r.anchorMin.x - 0.5f) > SightPins.Edge.x * 0.5f - 1e-3f || Mathf.Abs(r.anchorMin.y - 0.5f) > SightPins.Edge.y * 0.5f - 1e-3f;
                sb.Append(" (").Append(r.anchorMin.x.ToString("0.00")).Append(", ").Append(r.anchorMin.y.ToString("0.00")).Append(r.sizeDelta.y > 40f ? " 大" : " 小")
                  .Append(p.color.a < 0.9f ? " 薄い" : "").Append(rim ? " 端" : "").Append(")");
            }
            if (n == 0) sb.Append(" 無し");
            return sb.ToString();
        }

        /// <summary>相手の向きから左右へ off 度ずらして目を向ける</summary>
        void AimOff(Transform who, float off)
        {
            Aim(who);
            player.Yaw += off;
        }

        /// <summary>名を呼ぶ声と会話を、Eで送って読み切る</summary>
        IEnumerator Read()
        {
            var from = Time.time;
            var next = Time.time + 2.0f;
            while (dive.Leading || dive.Talking)
            {
                if (Time.time - from > 150f) { Note("!! 会話が終わらない 済んだ会話 " + dive.Done); abort = true; yield break; }
                var flowing = dive.Talking && Get<DiveSkim>(dive, "skim").Left > 0f;
                if (!flowing && Time.time >= next) { dive.PressInteract(); next = Time.time + 0.45f; }
                yield return null;
            }
        }

        /// <summary>歩き先（区切りの行き先か、そばで始める相手）までの横の隔たりと高さの差</summary>
        string Far(Exchange talk, DiveEntry entry, Take take, Transform who)
        {
            var place = Get<Transform>(dive, "place");
            Vector3 stop;
            var goal = who.position;
            var kind = "相手";
            if (talk.Cut && take.Stop(talk.stop, out stop)) { goal = place != null ? place.TransformPoint(stop) : stop; kind = "区切りの行き先"; }
            var foot = player.transform.position;
            return kind + "まで横 " + new Vector2(foot.x - goal.x, foot.z - goal.z).magnitude.ToString("0.0") + " m 高さ " + (goal.y - foot.y).ToString("0.0") + " m";
        }

        IEnumerator Census()
        {
            Time.captureFramerate = 30;
            var noPrompt = 0;
            var points = 0;
            var stands = 0;
            var walks = 0;
            for (var i = 0; i < 16; i++)
            {
                if (i > 0) Jump(i);
                var tag = "m" + i.ToString("00");
                Note("-- 記憶 " + i + " " + State());
                yield return Read();
                if (abort) yield break;
                var guard = 0;
                var stuck = false;
                while (true)
                {
                    var talks = Get<Exchange[]>(dive, "talks");
                    var entry = Get<DiveEntry>(dive, "entry");
                    var take = Get<Take>(dive, "take");
                    if (DiveEntry.AllDone(talks, dive.Done)) break;
                    if (guard++ > 8) { Note("!! 会話が進まない"); abort = true; yield break; }
                    var k = dive.Done;
                    var talk = talks[k];
                    var who = take.Person(talk.partner);
                    if (who == null) { Note("!! 相手が居ない " + talk.partner); abort = true; yield break; }
                    // 1. 会話が閉じた所で何もしない。案内か板が出るまでの秒を測り、0.8 秒後に何が出ているかを見る
                    var closed = Time.time;
                    var firstAt = -1f;
                    while (Time.time - closed < 0.8f)
                    {
                        if (firstAt < 0f && (Prompt().Length > 0 || (panel != null && panel.Showing))) firstAt = Time.time - closed;
                        yield return null;
                    }
                    points++;
                    var at = tag + "_d" + k;
                    var auto = dive.Shown == who && Prompt().Contains("話す");
                    if (k > 0 && firstAt >= 0f && firstAt < 0.45f) Note("!! 会話を閉じてから " + firstAt.ToString("0.00") + " 秒で次の案内が出た " + at);
                    Note("  分かれ目 " + at + " 次=" + talk.partner + (talk.Cut ? "（区切りの後）" : "") + (k == 0 && entry.approach ? "（そばで始める）" : "") + " " + Far(talk, entry, take, who)
                        + " 何もせずに話すが出た=" + auto + " 閉じてから最初の案内=" + (firstAt < 0f ? "無し" : "+" + firstAt.ToString("0.00") + " 秒"));
                    Note("    " + People());
                    Note("    " + Pins());
                    yield return Snap(at + "_free");
                    // 1b. 立ったまま、目だけを相手へ向ける。歩かない。話すが出るまでの秒と、出ない時に 16 秒後（板が出る 15 秒の後）に何が出ているかを見る
                    var stood = Time.time;
                    var standTalk = -1f;
                    var noted = false;
                    var moved = false;
                    while (Time.time - stood < 16.2f)
                    {
                        Aim(who);
                        var s = Time.time - stood;
                        if (dive.Shown == who && Prompt().Contains("話す")) { standTalk = Time.time - closed; break; }
                        if (!noted && s > 1.0f)
                        {
                            noted = true;
                            Note("    立ったまま相手へ目を向けて 1 秒: " + People());
                            Note("    " + Pins());
                            yield return Snap(at + "_stand");
                        }
                        // 三階の母（メイの2つ目の会話）で、8 秒待ってから行き先へ 1 m 近づく。待った秒が数え直されるか
                        if (i == 0 && k == 1 && !moved && s > 8f)
                        {
                            moved = true;
                            var before = Get<float>(dive, "waited");
                            Closer(talk, take, who, 1.0f);
                            yield return null;
                            yield return null;
                            var after = Get<float>(dive, "waited");
                            Note("    行き先へ 1 m 近づいた: 待った秒 " + before.ToString("0.0") + " → " + after.ToString("0.0") + (after < 1f ? "" : " !! 数え直していない") + " " + Far(talk, entry, take, who));
                            stood = Time.time;
                        }
                        yield return null;
                    }
                    var footNow = player.transform.position;
                    var apart = new Vector2(footNow.x - who.position.x, footNow.z - who.position.z).magnitude;
                    if (standTalk >= 0f)
                    {
                        stands++;
                        Note("    立ったまま話すが出た 閉じてから +" + standTalk.ToString("0.0") + " 秒 相手まで横 " + apart.ToString("0.0") + " m 高さ " + (who.position.y - footNow.y).ToString("0.0") + " m"
                            + (talk.Cut ? "（区切りの後。歩かずに話せる）" : "") + (talk.Cut && apart > 3.3f && Get<int>(dive, "came") == dive.Done && !AtStop(talk, take) ? " !! 3 m より遠い相手と歩かずに話せる" : ""));
                        if (talk.Cut) yield return Snap(at + "_stand_talk");
                    }
                    else
                    {
                        walks++;
                        var any = Pins().Contains("大") || (panel != null && panel.Showing) || Prompt().Length > 0;
                        Note("    立ったまま 16 秒: 話すは出ない（歩く所）。" + Far(talk, entry, take, who) + " 相手まで横 " + apart.ToString("0.0") + " m / " + People());
                        Note("    " + Pins() + (any ? "" : " !! 立ったままでは何も出ない"));
                        yield return Snap(at + "_stand16");
                        foreach (var p in take.People)
                        {
                            if (p == null || !Ask("Divable", p)) continue;
                            Aim(p);
                            yield return Wait(0.7f);
                            Note("    待った後に " + p.name + " を見た: 板=" + (panel != null && panel.Showing) + " 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " 案内=[" + Prompt() + "] 見える=" + Ask("Visible", p));
                            Note("    " + Pins());
                            yield return Snap(at + "_stand16_board");
                            break;
                        }
                        // 板が出た後に次の話す所へ近づいても、板を出せるままか（居間の妻へ 1 m 近づく）
                        if (i == 8 && k == 0)
                        {
                            var before = Get<float>(dive, "waited");
                            Closer(talk, take, who, 1.0f);
                            yield return null;
                            yield return null;
                            var after = Get<float>(dive, "waited");
                            Note("    板が出た後に 1 m 近づいた: 待った秒 " + before.ToString("0.0") + " → " + after.ToString("0.0") + (after >= 15f ? "" : " !! 出た板が消える") + " / " + People());
                        }
                    }
                    // 2. ピンの所まで歩いた事にする
                    if (Get<int>(dive, "came") != dive.Done)
                    {
                        Approach(talk, entry, take, who);
                        yield return Wait(0.5f);
                        Note("    着いた後（目の向きはそのまま）: " + People());
                        Note("    " + Pins());
                        if (i == 0 || i == 5 || i == 10 || i == 8) yield return Snap(at + "_arrived");
                    }
                    // 3. 相手を画面に入れる。中央から 22 度、出なければ 10 度、それでも出なければ真ん中
                    var from = Time.time;
                    var told = false;
                    var tries = 0;
                    var aimAt = Time.time;
                    var stage = 0;
                    while (!(dive.Shown == who && Prompt().Contains("話す")))
                    {
                        var t = Time.time - from;
                        if (t > 45f) { Note("!! 話すが出ない " + at + " " + Why(who)); noPrompt++; stuck = true; break; }
                        if (t < 3f) AimOff(who, 22f);
                        else if (t < 6f)
                        {
                            if (stage < 1) { stage = 1; Note("    22 度で 3 秒出ない: " + People() + " / " + Why(who)); }
                            AimOff(who, 10f);
                        }
                        else
                        {
                            if (stage < 2) { stage = 2; aimAt = Time.time; Note("    10 度でも 3 秒出ない: " + People() + " / " + Why(who)); }
                            Aim(who);
                            if (Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                        }
                        if (!told && t > 1.0f)
                        {
                            told = true;
                            Note("    22 度ずらして 1 秒: まだ話すが出ない。" + People());
                            Note("    " + Pins());
                            yield return Snap(at + "_wait");
                        }
                        yield return null;
                    }
                    if (stuck) break;
                    if (dive.Shown == who) Note("    話すが出た +" + (Time.time - from).ToString("0.0") + " 秒" + (stage == 0 ? "（中央から 22 度）" : stage == 1 ? "（中央から 10 度）" : tries == 0 ? "（真ん中）" : "（置き直した後）") + " 案内=[" + Prompt() + "]");
                    if (i == 1 || i == 2 || i == 13) yield return Snap(at + "_talk");
                    dive.PressInteract();
                    yield return null;
                    yield return null;
                    if (!dive.Talking) { Note("!! Eで会話が始まらない " + at); }
                    yield return Read();
                    if (abort) yield break;
                }
                if (stuck) continue;
                // 会話を全部終えた所。何もしない時の絵と、人ごとの板
                yield return Wait(0.5f);
                points++;
                Note("  会話を全部終えた " + tag + " " + People());
                Note("    " + Pins());
                yield return Snap(tag + "_done_free");
                // エミリーの記憶で、照合の結果が出る瞬間にピンが消えるかを見る
                if (i == 4)
                {
                    var t0 = Time.time;
                    var away = Get<Take>(dive, "take").People[0];
                    var seenPins = "";
                    while (!dive.Matched && Time.time - t0 < 40f)
                    {
                        AimOff(away, 40f);
                        if (seenPins.Length == 0 && Time.time - t0 > 0.5f) { seenPins = Pins(); Note("    照合の前（人から 40 度外した）: " + People()); Note("    " + seenPins); }
                        yield return null;
                    }
                    yield return null;
                    Note("    照合の結果が出た +" + (Time.time - t0).ToString("0.0") + " 秒 済=" + dive.Matched + " " + Pins() + " 右上=" + Cap());
                    yield return Snap(tag + "_verdict");
                    yield return Wait(1.0f);
                    Note("    結果から 1.0 秒: " + Pins());
                    yield return Wait(0.8f);
                    Note("    結果から 1.8 秒: " + Pins());
                    yield return Snap(tag + "_verdict_after");
                }
                var first = true;
                foreach (var p in Get<Take>(dive, "take").People)
                {
                    if (p == null || !p.gameObject.activeInHierarchy) continue;
                    AimOff(p, 12f);
                    yield return Wait(0.6f);
                    var ok = dive.Shown == p && panel != null && panel.Showing;
                    if (!ok)
                    {
                        Aim(p);
                        yield return Wait(0.6f);
                    }
                    var ok2 = dive.Shown == p && panel != null && panel.Showing;
                    Note("    " + p.name + " を見た: 中央から 12 度で板=" + ok + " 真ん中で板=" + ok2 + " 案内=[" + Prompt() + "] " + (ok2 ? "" : "!! 板が出ない " + Why(p)));
                    if (first && (i == 2 || i == 3 || i == 9 || i == 12)) yield return Snap(tag + "_done_board");
                    first = false;
                }
            }
            Note("==== まとめ: 分かれ目 " + points + " か所、立ったまま話せた所 " + stands + "、歩く所 " + walks + "、話すが出なかった所 " + noPrompt + " " + State());
        }

        // ---- 部 ----

        /// <summary>i 番の記憶を頭から読み、「わっ」の行で 0.02・0.25・0.65・1.0 秒目の絵を撮る</summary>
        IEnumerator Jolt(int i, bool jump, string name = null)
        {
            if (jump) Jump(i);
            else if (name != null) { Call(dive, "Play", i, true); Note("記憶 " + i + " を頭から流し直した"); }
            yield return Wait(1.0f);
            if (dive.Current != i) Note("!! 記憶 " + i + " に居ない: " + dive.Current);
            var take = Get<Take>(dive, "take");
            Note("  電車の進む向き（Take の +z） " + (take != null ? take.transform.forward.ToString("F2") : "?") + " 目の向き " + player.Eye.forward.ToString("F2") + " 体の向き " + player.transform.eulerAngles.y.ToString("0.0") + " lurchStep " + Get<float>(dive, "lurchStep").ToString("0.000"));
            // 1フレームを 1/20 秒に固定して、揺れの頭から終わりまでを続けて撮る
            Time.captureFramerate = 20;
            var at = new float[24];
            for (var k = 0; k < at.Length; k++) at[k] = k * 0.05f;
            var hooks = new[] { new Hook { key = "「わっ」", name = name ?? ("m" + i + "_jolt"), at = at, hold = 1.8f } };
            tiltLog = true;
            yield return Through(i, null, null, hooks);
            tiltLog = false;
            Note("  揺れたフレーム " + tilted + "、いちばん大きい傾き 上下 " + mostTilt.x.ToString("0.00") + " 左右 " + mostTilt.y.ToString("0.00") + " 度、いちばん大きい位置のずれ " + (mostStep * 100f).ToString("0.0") + " cm、終わりの傾き " + player.EyeTilt.ToString("F3") + " 終わりの位置のずれ " + player.EyeOffset.ToString("F3"));
            tilted = 0;
            mostTilt = Vector2.zero;
            mostStep = 0f;
        }

        IEnumerator Lee()
        {
            var first = dive.Current;
            if (first != 7) Note("!! リーの記憶（7）から始まっていない: " + first);
            yield return Through(first, "m" + first, new[] { 1 });
            if (abort) yield break;
            Note("  記憶" + first + " 行き止まり=" + Get<bool>(dive, "stranded") + " " + State());
            // 行き止まりでない間は、板の案内は前と同じ
            yield return Board(13, "m7_board", true);
            if (abort) yield break;
            yield return Wait(2.0f);
            Note("  記憶13 行き止まり=" + Get<bool>(dive, "stranded") + " " + State());
            // 記憶13の会話は読まずに、もう1人へ置く。ここで新しい人が尽きる
            Jump(14);
            yield return Wait(1.0f);
            yield return Through(14, null, null);
        }

        IEnumerator DeadEnd()
        {
            Note("  記憶" + dive.Current + " 行き止まり=" + Get<bool>(dive, "stranded") + " " + State());
            var entry = Get<DiveEntry>(dive, "entry");
            var who = Toward(entry.seen[0].target);
            if (who == null) { Note("!! 見える人が居ない"); abort = true; yield break; }
            var from = Time.time;
            var aimAt = Time.time;
            var tries = 0;
            var readyAt = -1f;
            while (true)
            {
                if (Time.time - from > 40f) { Note("!! 時間切れ: 行き止まりの板 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " 案内=[" + Prompt() + "] " + Why(who)); abort = true; yield break; }
                Aim(who);
                var ready = dive.Shown == who && Prompt().Contains(DiveDirector.ListLabel);
                if (ready && readyAt < 0f) readyAt = Time.time;
                if (!ready) readyAt = -1f;
                if (ready && Time.time - readyAt > 0.6f) break;
                if (!ready && Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                yield return null;
            }
            var match = Get<DiveMatch>(dive, "match");
            Note("  行き止まりの板 " + who.name + " 案内=[" + Prompt() + "] " + BoardState() + " 照合が進んでいる=" + match.Running + " 右上=" + Cap());
            yield return Snap("deadend_board");
            dive.PressInteract();
            from = Time.time;
            while (Get<Choice>(dive, "relist") == null)
            {
                if (Time.time - from > 3f) { Note("!! リストが開かない 案内=[" + Prompt() + "]"); abort = true; yield break; }
                yield return null;
            }
            var list = Get<Choice>(dive, "relist");
            yield return Wait(0.5f);
            Note("  リスト 問い=[" + list.Question + "] 縦=" + list.Stacked + " 行=" + string.Join(" | ", list.Options) + " 選び=" + list.Index + " カーソルを出している=" + player.Pointing + " 案内=[" + Prompt() + "] " + BoardState());
            yield return Snap("list_open");
            // 仮想のキーボードで S を3回押して4行目（エミリー）へ
            var kb = InputSystem.AddDevice<Keyboard>("TmpKeyboard");
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            // エディタは、ゲームの窓に焦点が無い間のキーを再生へ渡さない。窓の無い実行でも渡るようにする（設定は保存しない）
            var route = typeof(InputSettings).GetProperty("editorInputBehaviorInPlayMode");
            if (route != null) route.SetValue(InputSystem.settings, Enum.Parse(route.PropertyType, "AllDeviceInputAlwaysGoesToGameView"));
            Note("  仮想のキーボード いまのキーボード=" + (Keyboard.current == kb) + " 渡し方=" + (route != null ? route.GetValue(InputSystem.settings).ToString() : "欄が無い"));
            for (var n = 0; n < 3; n++)
            {
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.S));
                for (var f = 0; f < 4; f++) yield return null;
                if (n == 0) Note("  S を押している間 キーの状態=" + kb.sKey.isPressed + " 行の送り=" + player.ChoiceRowStep);
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                for (var f = 0; f < 4; f++) yield return null;
            }
            Note("  S を3回押した後の選び=" + list.Index + "（3 なら仮想のキーが届いている）");
            if (list.Index == 3)
            {
                // 上の矢印で1行戻り、下の矢印で元へ
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.UpArrow));
                for (var f = 0; f < 4; f++) yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                for (var f = 0; f < 4; f++) yield return null;
                Note("  上の矢印の後の選び=" + list.Index);
                InputSystem.QueueStateEvent(kb, new KeyboardState(Key.DownArrow));
                for (var f = 0; f < 4; f++) yield return null;
                InputSystem.QueueStateEvent(kb, new KeyboardState());
                for (var f = 0; f < 4; f++) yield return null;
                Note("  下の矢印の後の選び=" + list.Index);
            }
            else
            {
                Note("  仮想のキーが届かないので、行を直に選ぶ");
                list.Hover(3);
            }
            InputSystem.RemoveDevice(kb);
            yield return Wait(0.3f);
            Note("  決める前 選び=" + list.Index + " [" + list.Label + "] 照合が進んでいる=" + match.Running);
            yield return Snap("list_row4");
            dive.PressInteract();
            from = Time.time;
            var told = false;
            while (dive.Current != 4)
            {
                if (Time.time - from > 5f) { Note("!! 選んだ人の記憶へ渡らない " + State()); abort = true; yield break; }
                if (!told && Get<Choice>(dive, "relist") == null)
                {
                    told = true;
                    Note("  リストを閉じた カーソルを出している=" + player.Pointing + " 右上=" + Cap());
                    if (Get<float>(dive, "breaking") >= 0f) yield return Snap("list_break");
                }
                yield return null;
            }
            yield return Wait(2.0f);
            entry = Get<DiveEntry>(dive, "entry");
            Note("  渡った後 " + State() + " 場所=" + entry.place + " 行き止まり=" + Get<bool>(dive, "stranded") + " カーソルを出している=" + player.Pointing + " 右上=" + Cap());
            yield return Snap("after_pick");
        }

        IEnumerator First()
        {
            var first = dive.Current;
            yield return Through(first, "m" + first, new[] { 1, 2 });
            if (abort) yield break;
            yield return Names();
            if (abort) yield break;
            yield return Verdict("記憶" + first, "m" + first + "_verdict");
            if (abort) yield break;
            Logs();
            var entry = Get<DiveEntry>(dive, "entry");
            yield return Board(entry.seen[0].target, "m" + first + "_board", true);
        }

        IEnumerator Broken()
        {
            var cur = dive.Current;
            yield return Through(cur, null, null);
            if (abort) yield break;
            // 会話が閉じた所から照合が進む。板が出たらすぐ潜って途中で渡る
            yield return BreakTo(8);
            if (abort) yield break;
            Logs();
        }

        IEnumerator Giorgio()
        {
            if (dive.Current != 8) Jump(8);
            yield return Through(8, "m8", new[] { 2, 5, 8 });
            if (abort) yield break;
            if (Get<List<int>>(dive, "dropped").Count == 0)
            {
                Note("  前の記憶で途中で渡れなかったので、ここで渡る");
                yield return BreakTo(15);
                yield break;
            }
            yield return Names();
            if (abort) yield break;
            yield return Verdict("記憶8", "m8_verdict");
            if (abort) yield break;
            yield return Board(1, "m8_board_to1", false);
            if (abort) yield break;
            yield return Board(15, "m8_board_to15", true);
        }

        IEnumerator Elena()
        {
            if (dive.Current != 15) Jump(15);
            yield return Through(15, "m15", new[] { 3, 6 });
            if (abort) yield break;
            yield return Names();
            if (abort) yield break;
            yield return Verdict("記憶15", "m15_verdict");
            if (abort) yield break;
            yield return Board(8, "m15_board_to8", false);
            if (abort) yield break;
            yield return Board(9, "m15_board_to9", false);
        }

        IEnumerator Kitchen()
        {
            foreach (var i in new[] { 5, 6, 12 })
            {
                Jump(i);
                var from = Time.time;
                yield return Through(i, "m" + i, new[] { 3 });
                if (abort) yield break;
                Note("  記憶" + i + " 会話を終えるまで " + (Time.time - from).ToString("0.0") + " 秒");
                yield return Names();
                if (abort) yield break;
                yield return Verdict("記憶" + i, i == 12 ? "m12_verdict" : null);
                if (abort) yield break;
                Note("  記憶" + i + " 入ってから照合の結果まで " + (Time.time - from).ToString("0.0") + " 秒");
            }
        }

        IEnumerator OpenConsole()
        {
            var console = ImplantConsole.Instance;
            if (console == null) { Note("!! コンソールが無い"); yield break; }
            Note("開く前 右上の字=" + caption.enabled + " " + Cur());
            console.Open();
            yield return WaitReal(0.7f);
            Note("コンソールを開いた IsOpen=" + ImplantConsole.IsOpen + " 右上の字=" + caption.enabled + " " + Cur() + " timeScale=" + Time.timeScale);
            pending = "console_open";
            yield return null;
            console.Close();
            yield return WaitReal(0.5f);
            Note("閉じた IsOpen=" + ImplantConsole.IsOpen + " 右上の字=" + caption.enabled + " " + Cur());
        }

        IEnumerator Doves()
        {
            Jump(10);
            var hooks = new[]
            {
                new Hook { key = "全部こっち来た", name = "m10_doves", at = new[] { 0.3f, 1.2f, 2.2f, 3.4f }, hold = 3.8f, next = 1.3f },
            };
            yield return Through(10, "m10", new[] { 1 }, hooks);
        }

        IEnumerator Late()
        {
            foreach (var i in new[] { 2, 3, 4, 11 }) { Jump(i); yield return Wait(0.3f); }
            Jump(14);
            var hooks = new[]
            {
                new Hook { key = "目が開いてないぞ", name = "late14_teacher", at = new[] { 1.2f }, hold = 3.2f, compare = 1.6f },
                new Hook { key = "四十二ページ", name = "late14_neighbour", at = new[] { 1.2f }, hold = 2.0f },
            };
            yield return Through(14, "late14", null, hooks);
            if (abort) yield break;
            yield return Wait(1.0f);
            Note("  会話の後 " + Look());
            yield return Snap("late14_after_talk");
            Jump(9);
            var from = Time.time;
            while (!dive.Leading && Time.time - from < 4f) yield return null;
            yield return Wait(1.8f);
            Note("  記憶9の呼ぶ声 " + Look());
            yield return Snap("late9_lead");
        }

        IEnumerator Twelfth()
        {
            var matched = Matched();
            while (matched.Count < 11) matched.Add(0);
            Note("終えた照合を " + matched.Count + " に増やした（2桁の回数を見るため）");
            var back = 1;
            foreach (var d in Get<List<int>>(dive, "dropped")) back = d;
            foreach (var i in back == 1 ? new[] { 1 } : new[] { back, 1 })
            {
                Jump(i);
                var from = Time.time;
                while (!dive.Leading && Time.time - from < 4f) yield return null;
                yield return Wait(1.0f);
                Note("  記憶" + i + "へ戻った 右上=" + Cap() + " " + Cur());
                yield return Snap("m" + i + "_back");
                yield return Through(i, null, null);
                if (abort) yield break;
                yield return Names();
                if (abort) yield break;
                yield return Verdict("記憶" + i + "（" + (Matched().Count + 1) + "回目）", "m" + i + "_verdict_twodigit");
                if (abort) yield break;
            }
        }

        // ---- 道具 ----

        List<int> Matched() { return Get<List<int>>(dive, "matched"); }

        /// <summary>台詞の窓の高さと、札の有り無し</summary>
        string Win()
        {
            if (hud == null) return "窓=?";
            var bandGo = Get<GameObject>(hud, "subtitleBand");
            if (bandGo == null) return "窓=?";
            var band = (RectTransform)bandGo.transform;
            var text = Get<TMP_Text>(hud, "subtitleText");
            return "窓: 記憶の中=" + hud.Memory + " 高さ " + band.sizeDelta.y.ToString("0.0") + " 下から " + band.anchoredPosition.y.ToString("0.0")
                + " 行数 " + (text != null ? SubtitleBox.LineCount(text.text) : -1);
        }

        /// <summary>右上の行ごとの字と幅。箱からはみ出していないか</summary>
        static string NotesOf(Choice c)
        {
            var parts = new string[c.Count];
            for (var i = 0; i < parts.Length; i++) parts[i] = "[" + c.Note(i) + "]";
            return string.Join(" ", parts);
        }

        string Rows()
        {
            caption.ForceMeshUpdate();
            var info = caption.textInfo;
            var rect = caption.rectTransform.rect;
            var sb = new StringBuilder("右上: 行数 " + info.lineCount + " 字の大きさ " + caption.fontSize.ToString("0.0") + " 箱 " + rect.width.ToString("0.0") + "×" + rect.height.ToString("0.0") + " はみ出し=" + caption.isTextOverflowing);
            for (var i = 0; i < info.lineCount; i++)
            {
                var line = info.lineInfo[i];
                sb.Append(" | 行" + (i + 1) + " 幅 " + line.length.ToString("0.0") + " 字数 " + line.characterCount);
            }
            return sb.ToString();
        }

        /// <summary>カーソルの様子</summary>
        string Cur()
        {
            var cursor = caption != null ? caption.GetComponentInChildren<TextCursor>(true) : null;
            if (cursor == null) return "カーソル=無い";
            return cursor.Shown ? "カーソル=出ている" : "カーソル=消えている";
        }

        /// <summary>板の様子</summary>
        string BoardState()
        {
            if (panel == null) return "板=無い";
            var row = Get<TMP_Text>(panel, "rowText");
            var act = Get<TMP_Text>(panel, "actionText");
            var note = Get<TMP_Text>(panel, "noteText");
            var cord = Get<MeshFilter>(panel, "cord");
            return "板: 出ている=" + panel.Showing + " 一行目[" + (row != null ? row.text : "") + "] 二行目[" + (act != null ? Tags.Replace(act.text ?? "", "") : "") + "] 小さい行["
                + (note != null && note.gameObject.activeSelf ? note.text + "（字の大きさ " + note.fontSize.ToString("0.00") + "）" : "無し") + "] 線=" + (cord != null && cord.gameObject.activeSelf ? "出ている" : "無い")
                + " 丈 " + Get<float>(panel, "high").ToString("0.00");
        }

        /// <summary>目の向きと、眩暈と円の値</summary>
        string Look()
        {
            var chain = Get<DiveChain>(dive, "chain");
            var at = Get<Vector2>(dive, "clearAt");
            var size = Get<Vector2>(dive, "clearSize");
            return "Yaw " + player.Yaw.ToString("0.0") + " Pitch " + player.Pitch.ToString("0.0") + " 目を向けている先=" + (dive.Attending != null ? dive.Attending.name : "-")
                + " 疲れ " + (chain != null ? chain.Past.ToString("0.00") : "-") + " 眩暈 " + (daze != null ? daze.Blur.ToString("0.00") + "/" + daze.Wobble.ToString("0.00") : "-")
                + " 体の疲れ " + (body != null ? body.Strain.ToString("0.00") : "-") + " 円 " + Get<float>(dive, "clearing").ToString("0.00") + " 真ん中 " + at.ToString("F2") + " 半径 " + size.ToString("F3");
        }

        /// <summary>群れの様子。見えている数、画の内の数、地面に降りた数</summary>
        string Flock(string group)
        {
            var take = Get<Take>(dive, "take");
            var g = take != null ? take.transform.Find(group) : null;
            if (g == null) return group + "=無い";
            var birds = g.GetComponentsInChildren<Pigeon>(true);
            int live = 0, framed = 0, ground = 0;
            var sum = Vector3.zero;
            foreach (var b in birds)
            {
                if (b.Gone || !b.gameObject.activeInHierarchy) continue;
                live++;
                sum += b.transform.position;
                var v = eyeCam.WorldToViewportPoint(b.transform.position);
                if (v.z > 0f && v.x >= 0f && v.x <= 1f && v.y >= 0f && v.y <= 1f) framed++;
                if (b.transform.position.y - player.transform.position.y < 0.15f) ground++;
            }
            return group + ": " + birds.Length + "羽 見えている " + live + " 画の内 " + framed + " 地面 " + ground
                + (live > 0 ? " 真ん中は目から " + (sum / live - player.Eye.position).ToString("F2") : "");
        }

        /// <summary>コンソールのログのうち端末が出した行</summary>
        void Logs()
        {
            var n = 0;
            foreach (var e in ConsoleLog.Here().Entries)
            {
                if (e.kind != LogKind.Device) continue;
                n++;
                Note("  ログ [" + e.who + "] " + e.text);
            }
            Note("  端末のログ " + n + " 行");
        }

        /// <summary>まだ名の入っていない人へ順に目を留めて、全員の名を入れる</summary>
        IEnumerator Names()
        {
            var entry = Get<DiveEntry>(dive, "entry");
            var take = Get<Take>(dive, "take");
            for (var i = 0; i < entry.seen.Length; i++)
            {
                var known = Get<int[]>(dive, "known")[dive.Current];
                var dived = (int)Call(dive, "Dived");
                if (DivePeople.Has(known | dived, i)) continue;
                var who = take.Person(entry.seen[i].name);
                if (who == null) { Note("!! 人が居ない " + entry.seen[i].name); abort = true; yield break; }
                var from = Time.time;
                var aimAt = Time.time;
                var tries = 0;
                while (!DivePeople.Has(Get<int[]>(dive, "known")[dive.Current], i))
                {
                    if (Time.time - from > 30f) { Note("!! 時間切れ: 名が入らない " + who.name + " " + Why(who)); abort = true; yield break; }
                    Aim(who);
                    if (Time.time - aimAt > 3.5f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                    yield return null;
                }
                Note("  目を留めて名が入った " + who.name + "（" + (Time.time - from).ToString("0.00") + " 秒） 右上=" + Cap());
            }
        }

        /// <summary>照合の結果を待つ。右上の字が変わるたびに書く。shot があれば結果が出た所で撮る</summary>
        IEnumerator Verdict(string what, string shot)
        {
            var match = Get<DiveMatch>(dive, "match");
            var from = Time.time;
            var seen = Cap();
            var before = Matched().Count;
            Note(what + " の照合を待つ At=" + match.At + " 途中か=" + match.Running + " 結果=" + match.Told);
            var answered = 0f;
            while (!match.Told)
            {
                if (Time.time - from > 14f) { Note("!! 時間切れ: 照合の結果が出ない 途中か=" + match.Running + " At=" + match.At + " 呼ぶ声=" + dive.Leading + " 会話中=" + dive.Talking + " 右上=" + Cap()); abort = true; yield break; }
                if (dive.Leading && Time.time - from > 1.0f && Time.time >= answered) { dive.PressInteract(); answered = Time.time + 0.6f; }
                yield return null;
                if (Cap() != seen) { seen = Cap(); Note("  +" + (Time.time - from).ToString("0.00") + " 秒 At=" + match.At + " 右上=" + seen + " " + Cur()); }
            }
            yield return null;
            Note("  結果が出た +" + (Time.time - from).ToString("0.00") + " 秒 右上=" + Cap() + " " + Cur() + " 終えた照合 " + before + " → " + Matched().Count + " | " + Rows());
            if (shot != null) yield return Snap(shot);
        }

        IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        IEnumerator WaitReal(float seconds)
        {
            var from = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - from < seconds) yield return null;
        }

        /// <summary>この後の LateUpdate で name の絵を撮る</summary>
        IEnumerator Snap(string name)
        {
            pending = name;
            yield return null;
        }

        /// <summary>円を消して体の疲れを上限なしにした絵（この変更の前の見え方）と、円を左上へ置いた絵を撮る</summary>
        IEnumerator Compare(string name)
        {
            var most = Get<float>(dive, "clearMost");
            var strain = body != null ? body.Strain : 0f;
            var chain = Get<DiveChain>(dive, "chain");
            Set(dive, "clearMost", 0f);
            if (body != null) body.Strain = chain.Past;
            yield return null;
            yield return null;
            Note("    " + name + "_before（円なし、体の疲れ " + (body != null ? body.Strain.ToString("0.00") : "-") + "） " + Look());
            yield return Snap(name + "_before");
            orient = true;
            yield return Snap(name + "_orient_upper_left");
            orient = false;
            Set(dive, "clearMost", most);
            if (body != null) body.Strain = strain;
            yield return null;
            yield return null;
            Note("    " + name + "_again（円を戻した） " + Look());
            yield return Snap(name + "_again");
        }

        /// <summary>板で潜った時と同じに、渡り歩きへ加えて i 番の記憶を頭から流す</summary>
        void Jump(int i)
        {
            var chain = Get<DiveChain>(dive, "chain");
            chain.Hop(i);
            var path = Get<List<int>>(dive, "path");
            if (path != null) path.Add(i);
            Call(dive, "Play", i, true);
            Note("記憶 " + i + " へ置いた " + State() + " 右上=" + Cap());
        }

        /// <summary>
        /// 名を呼ぶ声を送り、会話を全部読む。流れる行ではEを押さない。
        /// tag があれば呼ぶ声の所と、snaps の番（会話の行を1から数える）の行で撮る。hooks の行ではその絵も撮る
        /// </summary>
        IEnumerator Through(int i, string tag, int[] snaps, Hook[] hooks = null, float read = 0.6f)
        {
            var from = Time.time;
            var key = "";
            var keyAt = Time.time;
            var nextPress = 0f;
            var tries = 0;
            var aimAt = Time.time;
            var lastDone = -1;
            var told = false;
            var inLine = false;
            var wasFlow = false;
            var ordinal = 0;
            var snapped = false;
            Hook hook = null;
            var hookShot = 0;
            var compared = false;
            string afterName = null;
            var afterAt = 0f;
            var match = Get<DiveMatch>(dive, "match");
            var lastAt = match.At;
            var lastTold = match.Told;
            while (true)
            {
                if (Time.time - from > 170f) { Note("!! 時間切れ: 記憶 " + i + " 済んだ会話 " + dive.Done + " 案内=[" + Prompt() + "]"); abort = true; yield break; }
                var talks = Get<Exchange[]>(dive, "talks");
                var entry = Get<DiveEntry>(dive, "entry");
                if (match.At != lastAt || match.Told != lastTold)
                {
                    lastAt = match.At;
                    lastTold = match.Told;
                    Note("    照合 At=" + match.At + " 結果=" + match.Told + (dive.Talking ? "（会話の間。流れる行=" + (Get<DiveSkim>(dive, "skim").Left > 0f) + "）" : "") + " +" + (Time.time - from).ToString("0.00") + " 秒 右上=" + Cap());
                }
                if (dive.Leading)
                {
                    if (key != "lead") { key = "lead"; keyAt = Time.time; snapped = false; Note("  呼ぶ声 [" + entry.said[0].line + "] 右上=" + Cap() + " " + Win()); }
                    if (tag != null && !snapped && Time.time - keyAt > 1.6f) { snapped = true; Note("    " + Look()); yield return Snap(tag + "_lead"); continue; }
                    if (Time.time - keyAt > 2.2f && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.5f; }
                }
                else if (dive.Talking)
                {
                    var line = Get<int>(dive, "line");
                    var skim = Get<DiveSkim>(dive, "skim").Left;
                    var k = dive.Done + ":" + line;
                    if (k != key)
                    {
                        if (inLine) Note("    前の行は " + (Time.time - keyAt).ToString("0.00") + " 秒" + (wasFlow ? "（流れた）" : ""));
                        afterName = hook != null && hook.next > 0f ? hook.name + "_next" : null;
                        afterAt = hook != null ? hook.next : 0f;
                        key = k;
                        keyAt = Time.time;
                        wasFlow = skim > 0f;
                        inLine = true;
                        ordinal++;
                        snapped = false;
                        compared = false;
                        var text = entry.said[talks[dive.Done].lines[line]].line;
                        hook = null;
                        hookShot = 0;
                        if (hooks != null) foreach (var h in hooks) if (text.Contains(h.key)) hook = h;
                        yield return null;
                        Note("  行" + ordinal + " " + (skim > 0f ? "流れる(" + skim.ToString("0.00") + "秒)" : "Eで送る") + " [" + text + "] " + Win());
                        continue;
                    }
                    var age = Time.time - keyAt;
                    if (hook != null && hookShot < hook.at.Length && age >= hook.at[hookShot])
                    {
                        var n = hook.name + "_" + hookShot;
                        hookShot++;
                        Note("    " + n + " +" + age.ToString("0.00") + " 秒 " + Look() + " | " + Flock("Doves") + " | " + Flock("FeedDoves"));
                        yield return Snap(n);
                        continue;
                    }
                    if (hook != null && hook.compare > 0f && !compared && age >= hook.compare)
                    {
                        compared = true;
                        yield return Compare(hook.name);
                        continue;
                    }
                    if (afterName != null && age >= afterAt)
                    {
                        Note("    " + afterName + " +" + age.ToString("0.00") + " 秒 " + Look() + " | " + Flock("Doves") + " | " + Flock("FeedDoves"));
                        var n = afterName;
                        afterName = null;
                        yield return Snap(n);
                        continue;
                    }
                    if (tag != null && snaps != null && !snapped && Array.IndexOf(snaps, ordinal) >= 0 && age >= 0.5f)
                    {
                        snapped = true;
                        Note("    " + tag + "_line" + ordinal + " " + Look());
                        yield return Snap(tag + "_line" + ordinal);
                        continue;
                    }
                    var hold = hook != null ? hook.hold : afterName != null ? afterAt + 0.2f : read;
                    if (skim <= 0f && age > hold && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.4f; }
                }
                else
                {
                    if (inLine) { Note("    前の行は " + (Time.time - keyAt).ToString("0.00") + " 秒" + (wasFlow ? "（流れた）" : "") + "。会話が閉じた +" + (Time.time - from).ToString("0.00") + " 秒"); inLine = false; wasFlow = false; hook = null; afterName = null; }
                    if (DiveEntry.AllDone(talks, dive.Done)) { Note("  会話を全部終えた +" + (Time.time - from).ToString("0.00") + " 秒"); yield break; }
                    var take = Get<Take>(dive, "take");
                    var who = take.Person(talks[dive.Done].partner);
                    if (who == null) { Note("!! 相手が居ない " + talks[dive.Done].partner); abort = true; yield break; }
                    if (dive.Done != lastDone)
                    {
                        lastDone = dive.Done;
                        told = false;
                        aimAt = Time.time;
                        tries = 0;
                        key = "seek" + lastDone;
                        Note("  次の相手 " + talks[dive.Done].partner + (talks[dive.Done].Cut ? "（区切りの後）" : ""));
                        Approach(talks[dive.Done], entry, take, who);
                    }
                    Aim(who);
                    var ready = dive.Shown == who && Prompt().Contains("話す");
                    if (ready && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.6f; }
                    else if (!ready && Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                    else if (!ready && !told && Time.time - aimAt > 2.5f) { told = true; Note("    まだ目が留まらない: " + Why(who)); }
                }
                yield return null;
            }
        }

        Transform Toward(int target)
        {
            var entry = Get<DiveEntry>(dive, "entry");
            var take = Get<Take>(dive, "take");
            string name = null;
            foreach (var s in entry.seen) if (s.target == target) name = s.name;
            return name != null ? take.Person(name) : null;
        }

        /// <summary>飛び先 target の人へ目を留めて板を出し、shot の絵を撮る。press なら潜る</summary>
        IEnumerator Board(int target, string shot, bool press)
        {
            var who = Toward(target);
            if (who == null) { Note("!! 飛び先の人が居ない " + target); abort = true; yield break; }
            var from = Time.time;
            var aimAt = Time.time;
            var tries = 0;
            var readyAt = -1f;
            var taken = false;
            while (dive.Current != target)
            {
                if (Time.time - from > 40f) { Note("!! 時間切れ: 板 " + target + " 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " 案内=[" + Prompt() + "] " + Why(who)); abort = true; yield break; }
                Aim(who);
                var ready = dive.Shown == who && Prompt().Contains("潜る");
                if (ready && readyAt < 0f) readyAt = Time.time;
                if (!ready) readyAt = -1f;
                if (ready && !taken && Time.time - readyAt > 0.5f)
                {
                    taken = true;
                    Note("  板が出た " + who.name + "（飛び先 " + target + "） 案内=[" + Prompt() + "] " + BoardState() + " 相手まで " + Vector3.Distance(player.Eye.position, who.position).ToString("0.0") + " m");
                    Note("    板の一行目: " + Glyphs(Get<TMP_Text>(panel, "rowText")));
                    Note("    板の小さい行: " + Glyphs(Get<TMP_Text>(panel, "noteText")) + " 字=[" + (Get<TMP_Text>(panel, "noteText") != null ? Get<TMP_Text>(panel, "noteText").text : "") + "]");
                    Note("    板の二行目: " + panel.Action);
                    if (shot != null) yield return Snap(shot);
                    if (!press) yield break;
                    continue;
                }
                if (ready && taken && Time.time - readyAt > 0.9f) { dive.PressInteract(); readyAt = Time.time + 5f; }
                else if (!ready && Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                yield return null;
            }
            Note("  潜った → 記憶 " + dive.Current + " 右上=" + Cap());
        }

        /// <summary>
        /// 照合が進んでいる間に target の人の板で潜る。利用者の行に「中断」が出る間を撮る。
        /// 先に target の人の板が出る所を決め、残りの人へ目を留めて名を入れ（最後の1人で照合が始まる）、target の人へ目を戻して板が出たらすぐ潜る
        /// </summary>
        IEnumerator BreakTo(int target)
        {
            var who = Toward(target);
            if (who == null) { Note("!! 飛び先の人が居ない " + target); abort = true; yield break; }
            var match = Get<DiveMatch>(dive, "match");
            var entry = Get<DiveEntry>(dive, "entry");
            var take = Get<Take>(dive, "take");
            var cur = dive.Current;
            var from = Time.time;
            var aimAt = Time.time;
            var tries = 0;
            // 1. 板が出る所を決める
            while (!(dive.Shown == who && Prompt().Contains("潜る")))
            {
                if (Time.time - from > 25f) { Note("!! 時間切れ: 板が出ない " + Why(who)); abort = true; yield break; }
                Aim(who);
                if (Time.time - aimAt > 4f) { aimAt = Time.time; tries++; Nudge(who, tries); }
                yield return null;
            }
            Note("  板が出る所を決めた +" + (Time.time - from).ToString("0.00") + " 秒 照合の途中か=" + match.Running + " 結果=" + match.Told + " 右上=" + Cap());
            // 2. 残りの人の名を入れる。置き直さない（置き直すと 3 で板がすぐ出ない）
            for (var i = 0; i < entry.seen.Length && !match.Running && !match.Told; i++)
            {
                var known = Get<int[]>(dive, "known")[dive.Current] | (int)Call(dive, "Dived");
                if (DivePeople.Has(known, i)) continue;
                var other = take.Person(entry.seen[i].name);
                if (other == null || other == who) continue;
                var t0 = Time.time;
                while (!DivePeople.Has(Get<int[]>(dive, "known")[dive.Current], i) && Time.time - t0 < 8f) { Aim(other); yield return null; }
                Note("  " + other.name + " へ目を留めた（" + (Time.time - t0).ToString("0.00") + " 秒） 名が入ったか=" + DivePeople.Has(Get<int[]>(dive, "known")[dive.Current], i) + " 照合の途中か=" + match.Running + " 右上=" + Cap());
            }
            if (match.Told) { Note("  !! 照合はもう済んでいる。途中で渡る形にならない"); abort = true; yield break; }
            if (!match.Running) { Note("  !! 照合が始まらない 右上=" + Cap()); abort = true; yield break; }
            // 3. 板が出たらすぐ潜る
            var began = Time.time;
            var pressed = false;
            var beat = false;
            while (dive.Current != target)
            {
                if (Time.time - began > 12f) { Note("!! 時間切れ: 途中で渡れない 案内=[" + Prompt() + "] 途中か=" + match.Running + " 結果=" + match.Told); abort = true; yield break; }
                var breaking = Get<float>(dive, "breaking");
                if (breaking >= 0f && !beat)
                {
                    beat = true;
                    Note("  「中断」を見せている 残り " + breaking.ToString("0.00") + " 秒 右上=" + Cap() + " " + Cur() + " | " + Rows());
                    yield return Snap("m" + cur + "_break_beat");
                    continue;
                }
                Aim(who);
                var ready = dive.Shown == who && Prompt().Contains("潜る");
                if (ready && !pressed)
                {
                    pressed = true;
                    Note("  板が出た +" + (Time.time - began).ToString("0.00") + " 秒 照合の途中か=" + match.Running + " At=" + match.At + " 結果=" + match.Told + " 右上=" + Cap() + " " + BoardState());
                    if (!match.Running) { Note("  !! 照合はもう済んだ。途中で渡る形にならない"); abort = true; yield break; }
                    dive.PressInteract();
                }
                yield return null;
            }
            yield return null;
            Note("  渡った → 記憶 " + dive.Current + " 右上=" + Cap() + " 中断した記憶の数=" + Get<List<int>>(dive, "dropped").Count + " 終えた照合=" + Matched().Count);
        }

        void Approach(Exchange talk, DiveEntry entry, Take take, Transform who)
        {
            var place = Get<Transform>(dive, "place");
            Vector3 stop;
            if (talk.Cut && take.Stop(talk.stop, out stop)) { Teleport(place != null ? place.TransformPoint(stop) : stop); Note("    行き先へ置いた"); }
            else if (dive.Done == 0 && entry.approach) { Teleport(Beside(who, 1.2f)); Note("    相手のそばへ置いた"); }
        }

        /// <summary>歩き先（区切りの行き先か相手）へ向けて、足元を far m だけ進める</summary>
        void Closer(Exchange talk, Take take, Transform who, float far)
        {
            var place = Get<Transform>(dive, "place");
            Vector3 stop;
            var goal = who.position;
            if (talk.Cut && take.Stop(talk.stop, out stop)) goal = place != null ? place.TransformPoint(stop) : stop;
            var foot = player.transform.position;
            var way = goal - foot;
            way.y = 0f;
            if (way.sqrMagnitude < 1e-4f) return;
            var to = foot + way.normalized * far;
            Teleport(new Vector3(to.x, foot.y, to.z));
        }

        /// <summary>足元が区切りの行き先の 1.6 m の内か</summary>
        bool AtStop(Exchange talk, Take take)
        {
            var place = Get<Transform>(dive, "place");
            Vector3 stop;
            if (!talk.Cut || !take.Stop(talk.stop, out stop)) return false;
            var goal = place != null ? place.TransformPoint(stop) : stop;
            var foot = player.transform.position;
            return new Vector2(foot.x - goal.x, foot.z - goal.z).magnitude <= 1.6f;
        }

        Vector3 Beside(Transform who, float far)
        {
            var d = player.transform.position - who.position;
            d.y = 0f;
            if (d.sqrMagnitude < 0.01f) d = who.forward;
            return who.position + d.normalized * far;
        }

        /// <summary>相手が見える所を、相手のまわりの向きと距離から探して置く。tries が増えるたびに前に置いた所を飛ばす</summary>
        void Nudge(Transform who, int tries)
        {
            var visible = typeof(DiveDirector).GetMethod("Visible", Any, null, new[] { typeof(Transform) }, null);
            var away = player.transform.position - who.position;
            away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = who.forward;
            away.Normalize();
            var k = 0;
            var skip = (tries - 1) * 4;
            foreach (var far in new[] { 1.6f, 1.1f, 2.4f })
                foreach (var turn in new[] { 0f, 35f, -35f, 70f, -70f, 110f, -110f, 180f })
                {
                    if (k++ < skip) continue;
                    Teleport(who.position + Quaternion.Euler(0f, turn, 0f) * away * far);
                    Aim(who);
                    if (visible == null || (bool)visible.Invoke(dive, new object[] { who }))
                    {
                        Note("    置き直した（" + tries + "回目。相手から " + far.ToString("0.0") + " m、向き " + turn.ToString("0") + " 度） 案内=[" + Prompt() + "]");
                        return;
                    }
                }
            Note("    置き直したが相手が見える所が無い（" + tries + "回目）");
        }

        /// <summary>相手 who に目が留まらない時の様子</summary>
        string Why(Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var eye = player.Eye.position;
            var fwd = eyeCam != null ? eyeCam.transform.forward : player.Eye.forward;
            var sb = new StringBuilder();
            sb.Append("足元 ").Append(player.transform.position.ToString("F2")).Append(" 相手 ").Append(who.position.ToString("F2"));
            sb.Append(" 顔まで ").Append(Vector3.Distance(eye, face).ToString("F2")).Append(" m");
            sb.Append(" 目の真ん中から顔 ").Append(Vector3.Angle(fwd, face - eye).ToString("F1")).Append(" 度");
            RaycastHit hit;
            sb.Append(" 顔までの間の物=").Append(Physics.Linecast(eye, face, out hit) ? hit.collider.name + "(" + hit.distance.ToString("F2") + " m)" : "無し");
            foreach (var name in new[] { "Talkable", "Visible", "Arrived", "Offers" })
            {
                var m = typeof(DiveDirector).GetMethod(name, Any, null, new[] { typeof(Transform) }, null);
                sb.Append(" ").Append(name).Append("=").Append(m != null ? m.Invoke(dive, new object[] { who }).ToString() : "?");
            }
            sb.Append(" 見回し封じ=").Append(player.LookHeld).Append(" 向けている最中=").Append(player.Facing);
            return sb.ToString();
        }

        void Teleport(Vector3 foot)
        {
            var hull = player.GetComponent<CharacterController>();
            if (hull != null) hull.enabled = false;
            player.transform.position = new Vector3(foot.x, foot.y + 0.06f, foot.z);
            if (hull != null) hull.enabled = true;
            Physics.SyncTransforms();
        }

        void Aim(Transform who)
        {
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var way = Vector3.Lerp(chest, face, 0.6f) - player.Eye.position;
            var flat = new Vector2(way.x, way.z).magnitude;
            player.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
            player.Pitch = -Mathf.Atan2(way.y, flat) * Mathf.Rad2Deg;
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
                // 撮る前に1回描く。TextMeshPro は親の字がどのカメラにも写らないフレームで子の字のレンダラーを切り、写ったフレームで入れ直す
                probe.Render();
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

        // ---- 2026-12-25 の再生で見つかった 5 点と、流れる会話 ----

        /// <summary>真偽のプロパティを名前で読む。無ければ false（流れる会話の無いコミットでも同じ道具が通る）</summary>
        static bool Prop(object o, string name)
        {
            var p = o != null ? o.GetType().GetProperty(name, Any) : null;
            return p != null && p.PropertyType == typeof(bool) && (bool)p.GetValue(o);
        }

        bool Flowing() { return Prop(dive, "Overhearing"); }

        /// <summary>中で数えている済んだ会話の数。流している会話も入る</summary>
        int Inner() { return Get<int>(dive, "done"); }

        static float Flat(Vector3 v) { return new Vector2(v.x, v.z).magnitude; }

        /// <summary>読んだ行と、会話を全部終えた記憶を忘れる。learned の記憶の行は読んだ事にする</summary>
        void Forget(params int[] learned)
        {
            var heard = Get<DiveHeard>(dive, "heard");
            heard.Restore(null);
            var fin = Get<HashSet<int>>(dive, "finished");
            if (fin != null) fin.Clear();
            var roster = Get<DiveRoster>(dive, "roster");
            foreach (var i in learned)
                foreach (var s in roster[i].said) heard.Add(s.line);
            Note("読んだ行と終えた記憶を忘れた。読んだ事にした記憶: " + string.Join(",", Array.ConvertAll(learned, x => x.ToString())) + " 読んだ行 " + heard.Count);
        }

        string Brief()
        {
            var talks = Get<Exchange[]>(dive, "talks");
            return "Done=" + dive.Done + " 内の済=" + Inner() + "/" + (talks != null ? talks.Length : 0) + " 出た行=" + Get<int>(dive, "spoken")
                + " 流れ=" + Flowing() + " 聞いている=" + Prop(player, "Listening") + " 待った秒=" + Get<float>(dive, "waited").ToString("0.0")
                + " 着いた=" + (Get<int>(dive, "came") == Inner()) + " 案内=[" + Prompt() + "] 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-")
                + " 板=" + (panel != null && panel.Showing);
        }

        /// <summary>人の立つ所と歩き、仕草、持ち物、つなぐ手</summary>
        string Hands(Take take)
        {
            var sb = new StringBuilder("人:");
            var foot = player.transform.position;
            foreach (var who in take.People)
            {
                if (who == null || !who.gameObject.activeInHierarchy) continue;
                var d = who.position - foot;
                sb.Append(" ").Append(who.name).Append(" ").Append(Flat(d).ToString("0.0")).Append("m(").Append(d.x.ToString("0.0")).Append(",").Append(d.z.ToString("0.0")).Append(")")
                  .Append(Ask("Walking", who) ? " 歩" : "").Append(Ask("Leaving", who) ? " 出る前" : "");
                var m = who.GetComponent<PersonMotion>();
                if (m != null) sb.Append(m.Led ? " 手つなぎ" : "").Append(m.PoseIndex >= 0 ? " 形" + m.PoseIndex : "");
            }
            foreach (var g in take.GetComponentsInChildren<Gesture>(true))
            {
                var started = Get<float>(g, "started");
                if (started < 0f) continue;
                sb.Append(" | 仕草 ").Append(g.name).Append(" cue").Append(g.Cue).Append(" 終=").Append(Get<float>(g, "ended").ToString("0.0"));
            }
            foreach (var h in take.GetComponentsInChildren<Handed>(true))
            {
                var on = false;
                foreach (var r in h.GetComponentsInChildren<Renderer>(true)) on |= r.enabled;
                sb.Append(" | 物 ").Append(h.transform.parent != null ? h.transform.parent.name + "/" : "").Append(h.name).Append(on ? "=見える" : "=隠れ");
            }
            foreach (var j in take.GetComponentsInChildren<HandInHand>(true))
                sb.Append(" | つなぐ手 ").Append(j.name).Append(" Link=").Append(j.Link.ToString("0.00")).Append(j.Begun ? " 始めた" : "");
            return sb.ToString();
        }

        /// <summary>出ているピン。画面の上の所と大きさと濃さと、先の向き（0 が下、90 が右、180 が上、270 が左）</summary>
        string Pins2()
        {
            var pins = Get<DivePins>(dive, "pins");
            if (pins == null) return "ピン: まだ作っていない";
            var sb = new StringBuilder("ピン:");
            var n = 0;
            foreach (var p in pins.GetComponentsInChildren<UnityEngine.UI.RawImage>(true))
            {
                if (!p.enabled) continue;
                n++;
                var r = p.rectTransform;
                var z = Mathf.Repeat(r.localEulerAngles.z, 360f);
                var way = z < 45f || z > 315f ? "下" : z < 135f ? "右" : z < 225f ? "上" : "左";
                sb.Append(" (").Append(r.anchorMin.x.ToString("0.00")).Append(", ").Append(r.anchorMin.y.ToString("0.00")).Append(r.sizeDelta.y > 40f ? " 大" : " 小")
                  .Append(p.color.a < 0.9f ? " 薄い" : "").Append(" 先=").Append(way).Append(z.ToString("0")).Append(")");
            }
            if (n == 0) sb.Append(" 無し");
            var box = hud.PassingBox;
            sb.Append(box.width > 0f ? " 窓=(" + box.xMin.ToString("0.00") + "-" + box.xMax.ToString("0.00") + ", " + box.yMin.ToString("0.00") + "-" + box.yMax.ToString("0.00") + ")" : " 窓=無し");
            return sb.ToString();
        }

        /// <summary>大きいピン（次に話す所）だけ。画面の上の所と先の向き</summary>
        string Lead()
        {
            var pins = Get<DivePins>(dive, "pins");
            if (pins == null) return "大きいピン: 無し";
            foreach (var p in pins.GetComponentsInChildren<UnityEngine.UI.RawImage>(true))
            {
                if (!p.enabled || p.rectTransform.sizeDelta.y <= 40f) continue;
                var r = p.rectTransform;
                var z = Mathf.Repeat(r.localEulerAngles.z, 360f);
                var way = z < 45f || z > 315f ? "下" : z < 135f ? "右" : z < 225f ? "上" : "左";
                return "大きいピン: (" + r.anchorMin.x.ToString("0.00") + ", " + r.anchorMin.y.ToString("0.00") + ")" + (p.color.a < 0.9f ? " 薄い" : "") + " 先=" + way + z.ToString("0");
            }
            return "大きいピン: 無し";
        }

        /// <summary>seconds の間、who へ目を向けたままにする</summary>
        IEnumerator Gaze(Transform who, float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime)
            {
                if (who != null) Aim(who);
                yield return null;
            }
        }

        /// <summary>足元を goal へ向けて歩かせる（1.4 m/秒）。1フレーム分</summary>
        void Stride(Vector3 goal)
        {
            var hull = player.GetComponent<CharacterController>();
            var way = goal - player.transform.position;
            way.y = 0f;
            if (hull == null || !hull.enabled || way.sqrMagnitude < 1e-4f) return;
            hull.Move(way.normalized * Mathf.Min(way.magnitude, 1.4f * Time.deltaTime) + Vector3.down * 0.02f);
        }

        sealed class Plan
        {
            /// <summary>この数の会話が済んだら戻る（DiveDirector.Done）。負なら全部</summary>
            public int stopAt = -1;
            /// <summary>流れる行をこの数だけ見たら戻る。0 なら見ない</summary>
            public int stopFlow;
            /// <summary>流れる行ごとに撮る</summary>
            public bool shoot;
            /// <summary>流れている間に、次に読む会話の相手のそばへ先に行って目を向ける。話すが出たら押す</summary>
            public bool follow;
            /// <summary>流れている間に目を向ける人。null なら流れている行の相手</summary>
            public string watch;
            /// <summary>読む会話の相手の所へ、置き直さずに歩いて行く</summary>
            public bool walk;
            /// <summary>読む会話で撮る行（名簿の番号）</summary>
            public int[] snaps;
            /// <summary>流れる行をこの数だけ見たら、潜れる人の板で潜る。0 なら潜らない</summary>
            public int diveAfter;
            /// <summary>流れている間に、この人の 1.3 m 手前まで付いて歩く</summary>
            public string tail;
        }

        Transform Speaker(DiveEntry entry, Take take, string line)
        {
            for (var k = 0; k < entry.said.Length; k++)
                if (entry.said[k].line == line) return take.Person(entry.said[k].partner);
            return null;
        }

        /// <summary>
        /// いま居る記憶で、名を呼ぶ声を送り、流れる会話は見て、読む会話は相手の所へ行って E で読む。
        /// 流れる行と、1 秒ごとのピンと案内をログに書く
        /// </summary>
        readonly Dictionary<Transform, PersonMotion.Gait> gaits = new Dictionary<Transform, PersonMotion.Gait>();
        readonly Dictionary<Transform, float> turns = new Dictionary<Transform, float>();

        /// <summary>人の歩きが走りへ替わった時と戻った時をログに書く。流れている間に速く歩かせた人が走りの動きへ替わらないかを見る</summary>
        void Gaits(Take take, bool flowing)
        {
            foreach (var who in take.People)
            {
                if (who == null) continue;
                var m = who.GetComponent<PersonMotion>();
                if (m == null) continue;
                PersonMotion.Gait was;
                var had = gaits.TryGetValue(who, out was);
                if (!had) Note("    自然な歩き " + who.name + ": " + m.Natural.ToString("0.00") + " m/s");
                var now = m.Current;
                gaits[who] = now;
                if (had && was != now && (now == PersonMotion.Gait.Run || was == PersonMotion.Gait.Run))
                    Note("    歩き " + who.name + ": " + was + " → " + now + (flowing ? "（流れている間）" : ""));
                float turned;
                turns.TryGetValue(who, out turned);
                if (Mathf.Abs(m.TurnBack - turned) > 0.5f)
                {
                    turns[who] = m.TurnBack;
                    Note("    振り返り " + who.name + ": " + m.TurnBack.ToString("0") + " 度 歩き=" + now + (flowing ? "（流れている間）" : ""));
                    if (Mathf.Abs(m.TurnBack) > 0.5f) StartCoroutine(TurnSnap(who.name));
                }
            }
        }

        /// <summary>振り返り始めてから 0.45 秒の所（回りきって戻す前）を撮る</summary>
        IEnumerator TurnSnap(string who)
        {
            var from = Time.time;
            while (Time.time - from < 0.45f) yield return null;
            while (pending != null) yield return null;
            Note("    振り返りの絵 turn_" + who + " " + People());
            pending = "turn_" + who;
        }

        IEnumerator Live(int i, string tag, Plan plan)
        {
            var from = Time.time;
            var nextPress = 0f;
            var keyAt = Time.time;
            var key = "";
            string band = null;
            var bandAt = 0f;
            var bandShot = true;
            var flowed = 0;
            var wasFlowing = false;
            var flowFrom = Time.time;
            var gapShots = 0;
            var placed = -1;
            var placedAt = 0f;
            var tries = 0;
            var lastSecond = -1;
            var snapped = false;
            var readyTold = -1;
            var walked = 0f;
            var memory = dive.Current;
            while (true)
            {
                if (dive.Current != memory) { Note("  別の記憶へ移った → " + dive.Current + " " + Brief()); yield break; }
                if (Time.time - from > 220f) { Note("!! 時間切れ: 記憶 " + i + " " + Brief()); abort = true; yield break; }
                var talks = Get<Exchange[]>(dive, "talks");
                var entry = Get<DiveEntry>(dive, "entry");
                var take = Get<Take>(dive, "take");
                if (dive.Leading)
                {
                    if (key != "lead") { key = "lead"; keyAt = Time.time; Note("  呼ぶ声 [" + entry.said[0].line + "]"); }
                    if (Time.time - keyAt > 2.2f && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.5f; }
                    yield return null;
                    continue;
                }
                if (dive.Talking)
                {
                    var line = Get<int>(dive, "line");
                    var inner0 = Inner();
                    if (line < 0 || inner0 >= talks.Length) { yield return null; continue; }
                    var at = talks[inner0].lines[line];
                    var skim = Get<DiveSkim>(dive, "skim").Left;
                    var k = "talk" + inner0 + ":" + line;
                    if (k != key)
                    {
                        key = k;
                        keyAt = Time.time;
                        snapped = false;
                        Note("  読む行 " + at + (skim > 0f ? "（流れる " + skim.ToString("0.0") + " 秒）" : "") + " [" + entry.said[at].line + "] " + Hands(take));
                    }
                    var age = Time.time - keyAt;
                    var wanted = tag != null && plan.snaps != null && Array.IndexOf(plan.snaps, at) >= 0;
                    if (wanted && !snapped && age >= 1.2f)
                    {
                        snapped = true;
                        Note("    " + tag + "_read" + at + " " + Hands(take));
                        yield return Snap(tag + "_read" + at);
                        continue;
                    }
                    if (skim <= 0f && age > (wanted ? 1.5f : 0.6f) && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.4f; }
                    yield return null;
                    continue;
                }
                // 歩ける間
                var inner = Inner();
                var flowing = Flowing();
                Gaits(take, flowing);
                if (flowing != wasFlowing)
                {
                    wasFlowing = flowing;
                    if (flowing) { flowFrom = Time.time; lastSecond = -1; Note("  ** 流れ始めた +" + (Time.time - from).ToString("0.0") + " 秒 " + Brief()); }
                    else { Note("  ** 流れ終えた（" + (Time.time - flowFrom).ToString("0.0") + " 秒、ここまで " + flowed + " 行） " + Brief() + " | " + Hands(take)); band = null; }
                }
                var text = flowing && Get<bool>(hud, "subtitleOn") && Get<bool>(hud, "shownPassing") ? Get<string>(hud, "shownText") : null;
                if (text != band)
                {
                    band = text;
                    bandAt = Time.time;
                    bandShot = false;
                    if (text != null) { flowed++; Note("  流れる行 +" + (Time.time - flowFrom).ToString("0.0") + " [" + text + "] " + Brief() + " | " + Hands(take)); }
                    else if (flowing) Note("  帯が下がった +" + (Time.time - flowFrom).ToString("0.0") + "（次の会話を待たせている） " + Brief() + " | " + Hands(take));
                }
                if (plan.stopFlow > 0 && flowed >= plan.stopFlow && Time.time - bandAt > 0.5f) { Note("  流れる行を " + flowed + " 行見た所で戻る " + Brief()); yield break; }
                if (plan.stopAt >= 0 && dive.Done >= plan.stopAt && !flowing) { Note("  会話 " + plan.stopAt + " つが済んだ +" + (Time.time - from).ToString("0.0") + " 秒 " + Brief()); yield break; }
                var all = DiveEntry.AllDone(talks, inner);
                if (all && !flowing) { Note("  会話を全部終えた +" + (Time.time - from).ToString("0.0") + " 秒 " + Brief()); yield break; }
                var next = all ? null : take.Person(talks[inner].partner);
                var watch = plan.watch != null ? take.Person(plan.watch) : band != null ? Speaker(entry, take, band) : null;
                if (flowing)
                {
                    var sec = (int)(Time.time - flowFrom);
                    if (sec != lastSecond)
                    {
                        lastSecond = sec;
                        Note("    流れ +" + sec + "s " + Brief() + " " + Pins2());
                    }
                    // 流れる行ごとの絵。目を向ける人へ向けて撮る
                    if (plan.shoot && tag != null && band != null && !bandShot && Time.time - bandAt > 0.7f)
                    {
                        bandShot = true;
                        if (watch != null) Aim(watch);
                        yield return null;
                        Note("    " + tag + "_flow" + flowed + " " + Hands(take) + " " + Pins2());
                        yield return Snap(tag + "_flow" + flowed);
                        continue;
                    }
                    // 行の無い間（相手が歩き終えるのを待っている間）は 2.5 秒ごと
                    if (plan.shoot && tag != null && band == null && gapShots < 5 && Time.time - bandAt > 1.2f + 2.5f * gapShots)
                    {
                        gapShots++;
                        if (watch != null) Aim(watch);
                        yield return null;
                        Note("    " + tag + "_gap" + gapShots + " " + Hands(take) + " " + Pins2());
                        yield return Snap(tag + "_gap" + gapShots);
                        continue;
                    }
                    // 流れている途中で潜る
                    if (plan.diveAfter > 0 && flowed >= plan.diveAfter && Time.time - bandAt > 0.6f)
                    {
                        Transform to = null;
                        foreach (var p in take.People) if (p != null && p.gameObject.activeInHierarchy && Ask("Divable", p) && Ask("Visible", p)) { to = p; break; }
                        if (to == null) { Note("!! 流れている間に潜れる人が居ない " + People()); plan.diveAfter = 0; continue; }
                        var logged = ConsoleLog.Here().Count;
                        var spokenBefore = Get<int>(dive, "spoken");
                        Note("  流れている途中で " + to.name + " の板で潜る。ログの行 " + logged + " 出た行 " + spokenBefore + " " + Brief());
                        var t0 = Time.time;
                        while (dive.Current == memory && Time.time - t0 < 12f)
                        {
                            Aim(to);
                            if (dive.Shown == to && panel != null && panel.Showing && Time.time >= nextPress && Time.time - t0 > 0.8f) { dive.PressInteract(); nextPress = Time.time + 0.6f; }
                            yield return null;
                        }
                        var entries = ConsoleLog.Here().Entries;
                        var sb = new StringBuilder();
                        for (var n = Mathf.Max(0, logged - 1); n < entries.Count && n < logged + 12; n++) sb.Append(" [").Append(entries[n].text).Append("]");
                        Note("  潜った後: 記憶 " + dive.Current + " ログの行 " + logged + " → " + entries.Count + " 増えた行:" + sb + (dive.Current == memory ? " !! 潜れなかった" : ""));
                        yield break;
                    }
                    if (plan.tail != null)
                    {
                        var lead = take.Person(plan.tail);
                        if (lead != null && Flat(lead.position - player.transform.position) > 1.3f) Stride(lead.position);
                    }
                    if (!plan.follow)
                    {
                        if (watch != null) Aim(watch);
                        yield return null;
                        continue;
                    }
                }
                if (next == null) { yield return null; continue; }
                // 読む会話の相手の所へ行く。歩いている相手は、止まるまで待つ
                var moving = Ask("Walking", next) || Ask("Leaving", next);
                if (placed != inner && !moving)
                {
                    placed = inner;
                    placedAt = Time.time;
                    tries = 0;
                    walked = 0f;
                    var place = Get<Transform>(dive, "place");
                    Vector3 stop;
                    var cut = talks[inner].Cut && take.Stop(talks[inner].stop, out stop);
                    Note("  次に読む会話 " + inner + " 相手=" + next.name + (talks[inner].Cut ? "（区切りの後）" : "") + " 相手まで " + Flat(next.position - player.transform.position).ToString("0.0") + " m 流れている=" + flowing + " " + Pins2());
                    if (!plan.walk)
                    {
                        if (cut) { stop = default(Vector3); take.Stop(talks[inner].stop, out stop); Teleport(place != null ? place.TransformPoint(stop) : stop); Note("    行き先へ置いた"); }
                        else if (Flat(next.position - player.transform.position) > 2.4f || (inner == 0 && entry.approach)) { Teleport(Beside(next, 1.6f)); Note("    相手のそば 1.6 m へ置いた"); }
                    }
                }
                if (placed == inner && plan.walk && !moving)
                {
                    // 歩いて行く。区切りの後なら行き先、そうでなければ相手の 1.4 m 手前まで
                    var place = Get<Transform>(dive, "place");
                    Vector3 stop;
                    var goal = next.position;
                    var near = 1.4f;
                    if (talks[inner].Cut && take.Stop(talks[inner].stop, out stop)) { goal = place != null ? place.TransformPoint(stop) : stop; near = 0.4f; }
                    var ready0 = dive.Shown == next && Prompt().Contains("話す");
                    if (!ready0 && Flat(goal - player.transform.position) > near && walked < 14f) { Stride(goal); walked += Time.deltaTime; }
                }
                Aim(next);
                var ready = dive.Shown == next && Prompt().Contains("話す");
                if (ready && readyTold != inner)
                {
                    readyTold = inner;
                    Note("  話すが出た +" + (Time.time - placedAt).ToString("0.0") + " 秒（流れている途中=" + flowing + "） 相手まで " + Flat(next.position - player.transform.position).ToString("0.0") + " m " + Brief() + " | " + Hands(take));
                    if (tag != null && (plan.shoot || plan.follow)) { yield return Snap(tag + "_talk" + inner); continue; }
                }
                if (ready && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.6f; }
                else if (!ready && !flowing && placed == inner && !moving && Time.time - placedAt > (plan.walk ? 16f : 4f))
                {
                    placedAt = Time.time;
                    tries++;
                    Note("    話すが出ない: " + Why(next) + " " + Brief());
                    Nudge(next, tries);
                }
                yield return null;
            }
        }

        // ---- 5 点（mainの上に修正だけを入れたコミットで見る） ----

        IEnumerator Fix5()
        {
            Time.captureFramerate = 30;
            yield return Part("8-0 15秒の板が次に話すエレナに出た時の大きいピン", Elena15());
            yield return Part("5-2 会話の直後のダニエルの板", BoardAfterTalk());
            yield return Part("6-1 行き先が真後ろの時のピン、6-2 降りてくる息子と15秒の板", LindaPins());
            yield return Part("12-2 リンダに重なる", Overlap());
            yield return Part("記憶の頭で次の相手に近すぎないか", Starts());
        }

        IEnumerator Elena15()
        {
            Jump(8);
            yield return Read();
            var take = Get<Take>(dive, "take");
            var talks = Get<Exchange[]>(dive, "talks");
            var who = take.Person(talks[0].partner);
            var t0 = Time.time;
            yield return Gaze(who, 1.0f);
            Note("  1秒: " + People());
            Note("    " + Pins2());
            yield return Snap("f1_m8_1s");
            while (Time.time - t0 < 16.2f) { Aim(who); yield return null; }
            var board = panel != null && panel.Showing && dive.Shown == who;
            var pins = Pins2();
            Note("  16.2秒: " + People());
            Note("    " + pins);
            Note("  エレナの板=" + board + " 案内=[" + Prompt() + "] 大きいピン=" + pins.Contains("大") + (board && !pins.Contains("大") ? " !! 板が出ると大きいピンが消える" : "") + (!board ? " !! エレナに板が出ていない（" + Why(who) + "）" : ""));
            yield return Snap("f1_m8_16s_board");
        }

        IEnumerator BoardAfterTalk()
        {
            Jump(5);
            yield return Live(5, null, new Plan { stopAt = 2 });
            if (abort) yield break;
            var take = Get<Take>(dive, "take");
            var son = take.Person("Son");
            var t0 = Time.time;
            var boardAt = -1f;
            var shot = false;
            while (Time.time - t0 < 4.6f)
            {
                Aim(son);
                var t = Time.time - t0;
                if (boardAt < 0f && panel != null && panel.Showing) { boardAt = t; Note("  板が出た +" + t.ToString("0.00") + " 秒 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " " + Pins2()); }
                if (!shot && t > 1.0f)
                {
                    shot = true;
                    Note("  会話を閉じて 1.0 秒（目はダニエルのまま）: " + People());
                    Note("    " + Pins2() + " 板=" + (panel != null && panel.Showing));
                    yield return Snap("f2_m5_after_talk_1s");
                    continue;
                }
                yield return null;
            }
            Note("  会話を閉じてから板まで " + (boardAt < 0f ? "出ない" : boardAt.ToString("0.00") + " 秒") + (boardAt >= 0f && boardAt < 2.3f ? " !! 2.5 秒より早い" : "") + (boardAt < 0f ? " !! 4.6 秒たっても出ない" : ""));
            Note("    " + Pins2());
            yield return Snap("f2_m5_after_talk_4s");
        }

        IEnumerator LindaPins()
        {
            Jump(6);
            yield return Live(6, null, new Plan { stopAt = 1 });
            if (abort) yield break;
            var take = Get<Take>(dive, "take");
            var talks = Get<Exchange[]>(dive, "talks");
            var son = take.Person(talks[1].partner);
            yield return Wait(2.2f);
            Aim(son);
            var yaw = player.Yaw;
            yield return Wait(0.4f);
            Note("  相手へ目を向けた: " + Lead() + " " + Pins2());
            Note("  6-1 次の相手 " + son.name + " " + People());
            foreach (var off in new[] { 180f, 172f, -172f, 120f, -120f })
            {
                player.Yaw = yaw + off;
                player.Pitch = 0f;
                yield return Wait(0.5f);
                var lead = Lead();
                Note("  相手を背にした（真後ろから " + (180f - Mathf.Abs(off)).ToString("0") + " 度、" + (off > 0f ? "右" : "左") + "へ回した）: " + lead + (lead.Contains("先=上") || lead.Contains("先=下") || lead.Contains("無し") ? " !! 左右を指していない" : "") + " | " + Pins2());
                yield return Snap("f3_m6_behind_" + (off > 0f ? "r" : "l") + Mathf.Abs(off).ToString("0"));
            }
            player.Yaw = yaw + 180f;
            player.Pitch = 35f;
            yield return Wait(0.5f);
            var low = Lead();
            Note("  相手を背にして 35 度見下ろした: " + low + (low.Contains("先=上") || low.Contains("先=下") || low.Contains("無し") ? " !! 左右を指していない" : "") + " | " + Pins2());
            yield return Snap("f3_m6_behind_down35");
            player.Pitch = 0f;
            // 6-2
            yield return Live(6, null, new Plan { stopAt = 2 });
            if (abort) yield break;
            talks = Get<Exchange[]>(dive, "talks");
            son = take.Person(talks[2].partner);
            var t0 = Time.time;
            var last = -1;
            var walking = false;
            var arrived = -1f;
            var talkAt = -1f;
            Note("  6-2 会話 1 を閉じた。立ったまま次の相手 " + son.name + " へ目を向けて待つ " + People());
            while (Time.time - t0 < 16.6f)
            {
                Aim(son);
                var t = Time.time - t0;
                var w = Ask("Walking", son);
                if (w) walking = true;
                if (walking && !w && arrived < 0f) { arrived = t; Note("  息子が着いた +" + t.ToString("0.0") + " 秒 待った秒=" + Get<float>(dive, "waited").ToString("0.0") + " 着いた=" + (Get<int>(dive, "came") == dive.Done)); }
                if (talkAt < 0f && Prompt().Contains("話す")) { talkAt = t; Note("  話すが出た +" + t.ToString("0.0") + " 秒 待った秒=" + Get<float>(dive, "waited").ToString("0.0")); }
                if ((int)t != last)
                {
                    last = (int)t;
                    if (last % 3 == 0) Note("    +" + last + "s 待った秒=" + Get<float>(dive, "waited").ToString("0.0") + " 息子が歩いている=" + w + " " + Pins2());
                }
                yield return null;
            }
            var waited = Get<float>(dive, "waited");
            Note("  16.6秒: 待った秒=" + waited.ToString("0.0") + (waited < 15f ? " !! 15 秒に届いていない" : "") + " " + People());
            Note("    " + Pins2());
            yield return Snap("f3_m6_wait16");
            var husband = take.Person("Husband");
            yield return Gaze(husband, 0.9f);
            var board = panel != null && panel.Showing && dive.Shown == husband;
            Note("  夫を見た: 板=" + board + " 案内=[" + Prompt() + "] " + Pins2() + (board ? "" : " !! 15 秒たっても夫に板が出ない " + Why(husband)));
            yield return Snap("f3_m6_wait16_board");
        }

        IEnumerator Overlap()
        {
            Jump(12);
            yield return Live(12, null, new Plan { stopAt = 2 });
            if (abort) yield break;
            var take = Get<Take>(dive, "take");
            var talks = Get<Exchange[]>(dive, "talks");
            var who = take.Person(talks[2].partner);
            yield return Wait(0.8f);
            Note("  次の相手 " + who.name + " " + People());
            // a. ちょうど同じ所へ置いて、ピンだけを追う（相手へ目を向ける）
            Teleport(who.position);
            yield return Stand("同じ所へ置いた", who, 3.0f, "f4_m12_onto");
            // b. 正面 1.3 m から、まっすぐ歩いて入る
            Teleport(who.position + who.forward * 1.3f);
            yield return Wait(0.3f);
            yield return Into("正面から歩いて入る", who, "f4_m12_front");
            // c. 背中の側から
            Teleport(who.position - who.forward * 1.3f);
            yield return Wait(0.3f);
            yield return Into("背中の側から歩いて入る", who, "f4_m12_back");
            // d. 15 秒たった時に板が出るか（重なったまま相手へ目を向ける）
            Note("  待った秒=" + Get<float>(dive, "waited").ToString("0.0") + " 話すを押して会話を始められるか");
            var t0 = Time.time;
            while (!dive.Talking && Time.time - t0 < 6f)
            {
                Aim(who);
                if (dive.Shown == who && Prompt().Contains("話す") && Time.time - t0 > 0.6f) dive.PressInteract();
                yield return null;
            }
            Note("  会話が始まった=" + dive.Talking + " 相手まで " + Flat(who.position - player.transform.position).ToString("0.00") + " m" + (dive.Talking ? "" : " !! 始まらない " + Why(who)));
            yield return Wait(1.0f);
            yield return Snap("f4_m12_talking");
        }

        /// <summary>seconds の間、相手へ目を向けたまま立つ。0.5 秒ごとに隔たりと案内を書く</summary>
        IEnumerator Stand(string what, Transform who, float seconds, string shot)
        {
            var t0 = Time.time;
            var last = -1;
            var talkAt = -1f;
            Note("  " + what + ": 相手まで " + Flat(who.position - player.transform.position).ToString("0.00") + " m");
            while (Time.time - t0 < seconds)
            {
                Aim(who);
                var t = Time.time - t0;
                if (talkAt < 0f && dive.Shown == who && Prompt().Contains("話す")) { talkAt = t; Note("    話すが出た +" + t.ToString("0.00") + " 秒 相手まで " + Flat(who.position - player.transform.position).ToString("0.00") + " m"); }
                if ((int)(t * 2f) != last)
                {
                    last = (int)(t * 2f);
                    Note("    +" + t.ToString("0.0") + "s 相手まで " + Flat(who.position - player.transform.position).ToString("0.00") + " m 案内=[" + Prompt() + "] " + Pins2());
                }
                yield return null;
            }
            var gap = Flat(who.position - player.transform.position);
            Note("  " + what + " の後: 相手まで " + gap.ToString("0.00") + " m" + (gap < 0.33f ? " !! まだ重なっている" : "") + " 話す=" + (talkAt >= 0f ? "+" + talkAt.ToString("0.00") + " 秒" : "出ない !!") + " " + Why(who));
            yield return Snap(shot);
        }

        /// <summary>相手へ向けて 2 秒歩いて入る</summary>
        IEnumerator Into(string what, Transform who, string shot)
        {
            var least = float.MaxValue;
            for (var t = 0f; t < 2.0f; t += Time.deltaTime)
            {
                Aim(who);
                Stride(who.position);
                least = Mathf.Min(least, Flat(who.position - player.transform.position));
                yield return null;
            }
            Note("  " + what + ": 歩いている間のいちばん近い隔たり " + least.ToString("0.00") + " m");
            yield return Stand(what + "（止まった）", who, 1.2f, shot);
        }

        IEnumerator Starts()
        {
            var nextPress = 0f;
            for (var i = 0; i < 16; i++)
            {
                Jump(i);
                yield return null;
                yield return null;
                var take = Get<Take>(dive, "take");
                var talks = Get<Exchange[]>(dive, "talks");
                var foot = player.transform.position;
                var sb = new StringBuilder();
                var least = float.MaxValue;
                foreach (var who in take.People)
                {
                    if (who == null || !who.gameObject.activeInHierarchy) continue;
                    var far = Flat(who.position - foot);
                    least = Mathf.Min(least, far);
                    sb.Append(" ").Append(who.name).Append(" ").Append(far.ToString("0.00")).Append("m");
                }
                Note("  記憶 " + i + " の頭: いちばん近い人 " + least.ToString("0.00") + " m" + (least < 0.4f ? " !! 0.4 m より近い" : "") + " |" + sb);
                var t0 = Time.time;
                while (dive.Leading && Time.time - t0 < 6f)
                {
                    if (Time.time - t0 > 2.0f && Time.time >= nextPress) { dive.PressInteract(); nextPress = Time.time + 0.5f; }
                    yield return null;
                }
                var p0 = player.transform.position;
                yield return Wait(1.0f);
                var moved = Flat(player.transform.position - p0);
                Note("    声を送った後 1 秒: 会話中=" + dive.Talking + " 主が動いた " + moved.ToString("0.000") + " m" + (moved > 0.02f && !dive.Talking ? " !! 頭で押し出された" : ""));
            }
        }

        // ---- 流れる会話（修正と流す形を入れたコミットで見る） ----

        /// <summary>true なら、出ていく人の振り返りを見る2つだけを走らせる</summary>
        public static bool Short;
        /// <summary>true なら、主のそばへ寄る人の出る4つだけを走らせる</summary>
        public static bool Comers;

        IEnumerator FlowCheck()
        {
            Time.captureFramerate = 30;
            if (Comers)
            {
                yield return Part("A 記憶3（ソフィア）: アルベルトの後。立ったまま祖父を見る", QA());
                yield return Part("B 記憶3: アルベルトの後。祖父に付いて歩く", QB());
                yield return Part("C 記憶3: 行を全部読んだ後。会話が3つとも流れる。立ったまま祖父を見る", QC());
                yield return Part("D 記憶2（アルベルト）: 行を全部読んだ後。会話が全部流れる", P10());
                yield break;
            }
            if (Short)
            {
                yield return Part("K 記憶6（リンダ）: 行を全部読んだ後。会話が全部流れる。出ていく夫と息子の振り返り", QK());
                yield return Part("L 記憶1（ハンナ）: 行を全部読んだ後。会話が全部流れる。駆け戻るメイの振り返り", QL());
                yield break;
            }
            yield return Part("A 記憶3（ソフィア）: アルベルトの後。立ったまま祖父を見る", QA());
            yield return Part("B 記憶3: アルベルトの後。祖父に付いて歩く", QB());
            yield return Part("C 記憶3: 行を全部読んだ後。会話が3つとも流れる。立ったまま祖父を見る", QC());
            yield return Part("D 記憶2（アルベルト）: 行を全部読んだ後。会話が全部流れる", P10());
            yield return Part("E 記憶12（ダニエル）: 会話 4 つが全部流れる", P5());
            yield return Part("F 記憶6（リンダ）: 流れる会話と読む会話が交互に来る", P7());
            yield return Part("K 記憶6: 行を全部読んだ後。会話が全部流れる。出ていく息子の振り返り", QK());
            yield return Part("G 記憶3: 流れている途中で記憶して思い出す", P8());
            yield return Part("H 記憶3: 流れている間に祖母より上を見る。ピンと流れる行の窓", QH());
            yield return Part("I 記憶7（リー）: 流れている途中で潜る", P6());
            yield return Part("J 記憶2: ソフィアの側を先に読んだ後。ベンチの前の会話が流れる", P4());
        }

        IEnumerator QA()
        {
            Forget(2);
            Jump(3);
            yield return Live(3, "a_m3", new Plan { shoot = true, watch = "Grandfather", walk = true, snaps = new[] { 9, 10 } });
            if (abort) yield break;
            Note("  終わり: " + Hands(Get<Take>(dive, "take")));
        }

        IEnumerator QB()
        {
            Forget(2);
            Jump(3);
            yield return Live(3, "b_m3", new Plan { shoot = true, watch = "Grandfather", tail = "Grandfather", walk = true, snaps = new[] { 10 } });
            if (abort) yield break;
            Note("  終わり: " + Hands(Get<Take>(dive, "take")));
        }

        IEnumerator QC()
        {
            Forget(3);
            Jump(3);
            yield return Live(3, "c_m3", new Plan { shoot = true, watch = "Grandfather" });
            if (abort) yield break;
            yield return Wait(0.6f);
            Note("  流れ終えた後: " + People());
            Note("    " + Pins2() + " | " + Hands(Get<Take>(dive, "take")));
            yield return Snap("c_m3_done");
        }

        IEnumerator QK()
        {
            Forget(6);
            Jump(6);
            yield return Live(6, "k_m6", new Plan { shoot = true, watch = "Son" });
            if (abort) yield break;
            yield return Wait(0.6f);
            Note("  流れ終えた後: " + People());
        }

        IEnumerator QL()
        {
            Forget(1);
            Jump(1);
            yield return Live(1, "l_m1", new Plan { shoot = true, watch = "Daughter" });
            if (abort) yield break;
            yield return Wait(0.6f);
            Note("  流れ終えた後: " + People());
        }

        /// <summary>流れる行が出ている間に、次に話す相手（祖母）より上を見て、ピンが窓のどこに出るかを見る</summary>
        IEnumerator QH()
        {
            Forget(2);
            Jump(3);
            var from = Time.time;
            var next = Time.time + 2.2f;
            while (dive.Leading)
            {
                if (Time.time >= next) { dive.PressInteract(); next = Time.time + 0.5f; }
                if (Time.time - from > 20f) { Note("!! 呼ぶ声が終わらない"); abort = true; yield break; }
                yield return null;
            }
            var take = Get<Take>(dive, "take");
            var gran = take.Person("Grandmother");
            if (gran == null) { Note("!! Grandmother が居ない"); abort = true; yield break; }
            foreach (var off in new[] { 0f, 14f, 20f, 26f, 31f, 50f })
            {
                // 流れる行の窓が出ている時に撮る
                from = Time.time;
                while (Time.time - from < 12f && !(Flowing() && hud.PassingBox.width > 0f)) { Aim(gran); player.Pitch -= off; yield return null; }
                for (var t = 0f; t < 0.5f; t += Time.deltaTime) { Aim(gran); player.Pitch -= off; yield return null; }
                Note("  祖母より " + off + " 度上: 目の縦 " + player.Pitch.ToString("0") + " " + Pins2() + " " + Brief());
                yield return Snap("h_m3_up" + off);
            }
            // 祖母を背にした向き。ピンは左右の端に出る
            for (var t = 0f; t < 0.6f; t += Time.deltaTime) { Aim(gran); player.Yaw += 180f; player.Pitch = 25f; yield return null; }
            Note("  祖母を背にして 25 度見下ろす: " + Pins2());
            yield return Snap("h_m3_back");
        }

        /// <summary>潜れる人へ目を向けて板を出し、二行目の字を書いて撮る</summary>
        IEnumerator BoardShot(string name)
        {
            var take = Get<Take>(dive, "take");
            Transform to = null;
            foreach (var p in take.People) if (p != null && p.gameObject.activeInHierarchy && Ask("Divable", p) && Ask("Visible", p)) { to = p; break; }
            if (to == null) { Note("!! 板を出せる人が居ない " + People()); yield break; }
            var t0 = Time.time;
            while (Time.time - t0 < 3f && !(panel != null && panel.Showing && dive.Shown == to)) { Aim(to); yield return null; }
            yield return Gaze(to, 0.6f);
            Note("  板: 出ている人=" + (dive.Shown != null ? dive.Shown.name : "-") + " 板=" + (panel != null && panel.Showing) + " 二行目=[" + (panel != null ? panel.Action : "") + "] 切断の初めの大きさ=" + DiveChain.CutStart.ToString("0.00"));
            yield return Snap(name);
        }

        /// <summary>いまの所を記憶して、場面を読み直して思い出す。道具の持つ参照も取り直す</summary>
        IEnumerator Recall()
        {
            var memo = dive.Kept();
            var data = memo != null ? memo.Part(DiveDirector.MemoryKey) : null;
            if (data == null) { Note("!! 記憶する形が取れない"); abort = true; yield break; }
            var m = Regex.Match(data, "\"spoken\":(\\d+),\"talked\":(\\d+),\"apart\":(\\w+)");
            Note("  記憶した: " + (m.Success ? "出た行=" + m.Groups[1].Value + " 済んだ会話=" + m.Groups[2].Value + " apart=" + m.Groups[3].Value : data.Substring(0, Mathf.Min(300, data.Length))) + " | いま " + Brief());
            var kept = memo;
            UnityEngine.Events.UnityAction<Scene, LoadSceneMode> on = null;
            on = (sc, mode) =>
            {
                SceneManager.sceneLoaded -= on;
                SceneMemory.Resume(kept);
                Note("  読み直した場面へ当てた（Start の前）");
            };
            SceneManager.sceneLoaded += on;
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
            yield return null;
            yield return null;
            yield return null;
            dive = FindAnyObjectByType<DiveDirector>();
            if (dive == null) { Note("!! 思い出した後に DiveDirector が無い"); abort = true; yield break; }
            player = Get<PlayerController>(dive, "player");
            hud = Get<HudView>(dive, "hud");
            panel = Get<HoloPanel>(dive, "panel");
            daze = Get<DazeVolume>(dive, "daze");
            body = Get<HostBody>(dive, "body");
            caption = Get<TMP_Text>(dive, "caption");
            promptText = Get<TMP_Text>(hud, "promptText");
            eyeCam = player.Eye.GetComponentInChildren<Camera>(true);
            if (eyeCam != null) eyeCam.aspect = (float)W / H;
            ui = FindAnyObjectByType<UiLens>();
            if (ui != null) ui.enabled = false;
            Note("  思い出した後: 記憶 " + dive.Current + " " + Brief() + " 黒=" + hud.Fade.ToString("0.00") + " | " + Hands(Get<Take>(dive, "take")));
        }

        IEnumerator P11()
        {
            Forget(5, 6);
            Jump(12);
            yield return Live(12, null, new Plan { stopFlow = 6 });
            if (abort) yield break;
            var fin = Get<HashSet<int>>(dive, "finished");
            Note("  終えた記憶に入っている=" + (fin != null && fin.Contains(12)) + " " + People());
            yield return Recall();
            if (abort) yield break;
            var before = Get<int>(dive, "spoken");
            yield return Live(12, "p11_m12_resumed", new Plan { shoot = true });
            if (abort) yield break;
            var after = Get<int>(dive, "spoken");
            var said = Get<DiveEntry>(dive, "entry").said.Length;
            Note("  思い出した後に出た行 " + before + " → " + after + " / " + said + (after < said ? " !! 残りの行が出ていない" : "") + " " + People());
            Note("  終わり: " + Hands(Get<Take>(dive, "take")));
            yield return Snap("p11_m12_done");
        }

        IEnumerator P1()
        {
            Jump(2);
            yield return Live(2, "p1_m2", new Plan { snaps = new[] { 8, 9, 13 } });
        }

        IEnumerator P2()
        {
            Jump(3);
            yield return Live(3, "p2_m3", new Plan { shoot = true, watch = "Grandfather", walk = true, snaps = new[] { 9, 10 } });
            if (abort) yield break;
            var take = Get<Take>(dive, "take");
            Note("  終わり: " + Hands(take));
        }

        IEnumerator P3()
        {
            Forget(2);
            Jump(3);
            yield return Live(3, "p3_m3", new Plan { shoot = true, follow = true, watch = "Grandfather", snaps = new[] { 9, 10 } });
            if (abort) yield break;
            Note("  終わり: " + Hands(Get<Take>(dive, "take")));
        }

        IEnumerator P4()
        {
            Forget(3);
            Jump(2);
            yield return Live(2, "p4_m2", new Plan { shoot = true, watch = "Granddaughter", walk = true, snaps = new[] { 8, 9 } });
        }

        IEnumerator P5()
        {
            Forget(5, 6);
            Jump(12);
            yield return Live(12, "p5_m12", new Plan { shoot = true });
            if (abort) yield break;
            yield return Wait(0.6f);
            Note("  流れ終えた後: " + People());
            Note("    " + Pins2());
            yield return Snap("p5_m12_done");
            yield return BoardShot("p5_m12_board_cut");
        }

        IEnumerator P6()
        {
            Forget(13);
            Jump(7);
            yield return Live(7, "p6_m7", new Plan { diveAfter = 2 });
        }

        IEnumerator P7()
        {
            Forget(5);
            Jump(6);
            yield return Live(6, "p7_m6", new Plan { shoot = true, follow = true });
        }

        IEnumerator P9()
        {
            Forget(6);
            Jump(12);
            yield return Live(12, "p9_m12", new Plan { follow = true });
        }

        IEnumerator P10()
        {
            Forget(2);
            Jump(2);
            yield return Live(2, "p10_m2", new Plan { shoot = true, watch = "Granddaughter" });
            if (abort) yield break;
            yield return Wait(0.6f);
            Note("  流れ終えた後: " + People());
            Note("    " + Pins2() + " | " + Hands(Get<Take>(dive, "take")));
            yield return Snap("p10_m2_done");
        }

        IEnumerator P8()
        {
            Forget(2);
            Jump(3);
            yield return Live(3, null, new Plan { stopFlow = 2 });
            if (abort) yield break;
            yield return Recall();
            if (abort) yield break;
            yield return Live(3, "p8_m3_resumed", new Plan { shoot = true, watch = "Grandfather", walk = true });
            if (abort) yield break;
            Note("  終わり: " + Hands(Get<Take>(dive, "take")));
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
