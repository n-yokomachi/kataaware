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
            var mode = "signs";
            var argv = Environment.GetCommandLineArgs();
            for (var k = 0; k + 1 < argv.Length; k++) if (argv[k] == "-mode") mode = argv[k + 1];
            Note("mode=" + mode);
            if (mode == "sale" || mode == "resume") { yield return Sale(mode == "resume"); yield break; }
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
            var set = -1f;
            for (var k = 0; k + 1 < args.Length; k++) if (args[k] == "-far") set = float.Parse(args[k + 1], System.Globalization.CultureInfo.InvariantCulture);
            if (set > 0f) for (var k = 0; k < far.Length; k++) { far[k] = set; along[k] = 0f; }
            Note("読む看板=" + (only == "" ? "全部" : only) + " 板から読む側へ " + (set > 0f ? set.ToString("0.00") + " m" : "看板ごと"));
            for (var i = 0; i <= AlleyIds.Signs; i++)
            {
                var arrow = i == AlleyIds.Signs;
                if (only == "arrow" && !arrow) continue;
                if (arrow && set > 0f && set < 2f) continue;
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
                    + " 案内=[" + Prompt() + "] 読む前 " + Where(face) + " " + Plate());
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
                Note("  枠を下げた幅 " + (hud.List != null ? hud.List.Drop : -1) + " Dot 板の下=" + low.ToString("0.000") + " 板の上=" + high.ToString("0.000") + " 枠の上の縁=" + top.ToString("0.000")
                    + (high > 1f ? " !! 板の上の縁が画面の外 " + (high - 1f).ToString("0.000") : "") + (low < top ? " 板の下の縁が枠に掛かる " + (top - low).ToString("0.000") : ""));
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

        AlleyDirector director;
        GameObject[] chips;

        /// <summary>卓のチップの出ている番号と、元の所からのずれ</summary>
        string Table(Vector3[] rest)
        {
            var text = "卓のチップ";
            for (var i = 0; i < chips.Length; i++)
            {
                if (chips[i] == null || !chips[i].activeSelf) continue;
                var view = eyeCam.WorldToViewportPoint(chips[i].transform.position);
                text += " #" + (i + 1) + "(" + view.x.ToString("0.000") + "," + view.y.ToString("0.000") + (rest != null ? " 上へ " + ((chips[i].transform.position.y - rest[i].y) * 100f).ToString("0.0") + " cm 横へ " + (new Vector2(chips[i].transform.position.x - rest[i].x, chips[i].transform.position.z - rest[i].z).magnitude * 100f).ToString("0.0") + " cm" : "") + ")";
            }
            return text;
        }

        string Pins()
        {
            var pins = FindAnyObjectByType<PinMarkers>();
            return "立てたピン=" + (pins != null && pins.Extra != null ? pins.Extra.Count : 0) + " 大きいピン=" + (pins != null ? pins.ExtraPick : -9);
        }

        /// <summary>案内の字の後ろの帯の出方と、案内の字のマテリアル</summary>
        string Plate()
        {
            var plate = promptText != null ? promptText.transform.parent.Find("PromptPlate") as RectTransform : null;
            var m = promptText != null ? promptText.fontSharedMaterial : null;
            return "帯=" + (plate == null ? "無い" : (plate.gameObject.activeSelf ? "出ている" : "伏せている") + " 大きさ " + plate.sizeDelta.x.ToString("0") + "×" + plate.sizeDelta.y.ToString("0") + " 横のずれ " + plate.anchoredPosition.x.ToString("0.0")
                + " 字の前か=" + (plate.GetSiblingIndex() > promptText.transform.GetSiblingIndex()))
                + " 字のマテリアル=" + (m != null ? m.name + " 下敷き=" + m.IsKeywordEnabled("UNDERLAY_ON") : "-");
        }

        string Eyes() { return "目 Yaw=" + player.Yaw.ToString("0.0") + " Pitch=" + player.Pitch.ToString("0.0"); }

        void Aim(Vector3 at)
        {
            var to = at - player.Eye.position;
            player.Yaw = Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg;
            player.Pitch = -Mathf.Atan2(to.y, new Vector2(to.x, to.z).magnitude) * Mathf.Rad2Deg;
        }

        /// <summary>
        /// 売り買いを通す。買い手 C の所で、違うチップを押してから合うチップを渡す。
        /// resume なら、買い手 C の直前の区切りから思い出した形で始める
        /// </summary>
        IEnumerator Sale(bool resume)
        {
            director = FindAnyObjectByType<AlleyDirector>();
            if (director == null) { Note("!! AlleyDirector が無い"); Quit(2); yield break; }
            chips = Get<GameObject[]>(director, "chips");
            var buyers = Get<GameObject[]>(director, "buyers");
            var items = Get<List<IInteractable>>(flow, "items");
            var spot = Get<Transform>(director, "sellSpot");
            if (resume)
            {
                flow.Progress.Done.Add(AlleyIds.Table);
                director.Restore(JsonUtility.ToJson(new AlleyDirector.Memo { buyer = 2 }));
                yield return Wait(SceneFlow.FadeInSeconds + 0.4f);
                Note("思い出した形 " + Table(null) + " 買い手C=" + (buyers[2] != null && buyers[2].activeSelf) + " " + Eyes());
                yield return Snap("resume_table");
            }
            else
            {
                yield return Wait(1.5f);
                yield return Drain("場面の頭");
                IInteractable table = null;
                foreach (var x in items) if (x != null && x.Id == AlleyIds.Table) table = x;
                if (table == null) { Note("!! テーブルが無い"); Quit(4); yield break; }
                var away = table.Position - spot.position;
                away.y = 0f;
                var foot = table.Position + away.normalized * 1.0f;
                foot.y = player.transform.position.y;
                Teleport(foot);
                yield return Wait(0.3f);
                var t0 = Time.time;
                var readyAt = -1f;
                while (Time.time - t0 < 8f)
                {
                    Aim(table.Position);
                    var ready = Prompt().EndsWith(Tags.Replace(table.Label, ""));
                    if (ready && readyAt < 0f) readyAt = Time.time;
                    if (!ready) readyAt = -1f;
                    if (ready && Time.time - readyAt > 0.4f) break;
                    yield return null;
                }
                if (readyAt < 0f) { Note("!! テーブルの案内が出ない 案内=[" + Prompt() + "]"); Quit(5); yield break; }
                flow.PressInteract();
                // テーブルの文と二択を送って、露店の内側へ回るまで
                t0 = Time.time;
                var next = Time.time + 0.6f;
                while (!Get<bool>(director, "selling"))
                {
                    if (Time.time - t0 > 40f) { Note("!! 売り買いが始まらない 文=[" + flow.CurrentLine + "] 二択=" + flow.Choosing); Quit(6); yield break; }
                    if ((flow.Talking || flow.Choosing) && Time.time >= next) { flow.PressInteract(); next = Time.time + 0.6f; }
                    yield return null;
                }
                Note("売り買いが始まった");
            }

            // 買い手の行を送る。行が替わるたびに卓を書き、買い手の最初の行で撮る
            var began = Time.time;
            string line = null;
            var press = Time.time + 0.8f;
            var firsts = 0;
            while (!director.Picking)
            {
                if (Time.time - began > 150f) { Note("!! 選ぶ所まで進まない 文=[" + flow.CurrentLine + "]"); Quit(7); yield break; }
                if (flow.Talking && flow.CurrentLine != line)
                {
                    line = flow.CurrentLine;
                    press = Time.time + 0.8f;
                    Note("文 [" + Tags.Replace(line, "") + "] " + Table(null));
                    if (line.StartsWith("買い手") && line.Contains("「") && (line.Contains("品ぞろえ") || line.Contains("いつもの") || line.Contains("子ども")))
                    {
                        firsts++;
                        yield return Wait(0.3f);
                        yield return Snap("buyer" + firsts + "_first");
                    }
                }
                if (flow.Talking && Time.time >= press) { flow.PressInteract(); press = Time.time + 0.8f; }
                yield return null;
            }

            // 選ぶ所。目が落ちて、ピンが立ち、真ん中に近いチップの札が出る
            var rest = new Vector3[chips.Length];
            for (var i = 0; i < chips.Length; i++) if (chips[i] != null) rest[i] = chips[i].transform.position;
            Note("選ぶ所に入った 文=[" + (flow.CurrentLine ?? "") + "] 読んでいる=" + flow.Talking + " " + Eyes() + " " + Pins() + " 案内=[" + Prompt() + "] " + Plate());
            if (Prompt() != "") Note("!! 選ぶ所に入った時に案内が出ている");
            yield return Wait(0.5f);
            // 目を落としきる前に押した分は受けない
            director.PressInteract();
            yield return Snap("pick_turning");
            yield return Wait(PlayerController.FaceSeconds + 0.4f);
            Note("目を落とした後（途中で1回押した） 選ぶ所のまま=" + director.Picking + " " + Eyes() + " " + Pins() + " 案内=[" + Prompt() + "] " + Table(rest));
            if (!director.Picking) { Note("!! 目を落とす途中の一押しで渡してしまった"); Quit(8); yield break; }
            yield return Snap("pick_start");
            Note("選び始め " + Plate() + " " + Pins());
            // 帯を外した絵（縁の影だけ）と見比べる
            hud.SetPromptPlate(false);
            yield return Wait(0.2f);
            Note("帯を外した " + Plate());
            yield return Snap("pick_start_no_plate");
            hud.SetPromptPlate(true);
            yield return Wait(0.2f);
            // チップを見ていない時に押しても何も起きない
            Aim(buyers[2].transform.position + Vector3.up * 1.5f);
            yield return Wait(0.4f);
            director.PressInteract();
            yield return Wait(0.2f);
            Note("買い手の顔を見て押した 選ぶ所のまま=" + director.Picking + " 案内=[" + Prompt() + "] " + Table(rest) + " " + Plate() + " " + Pins());
            yield return Snap("pick_look_away");
            // 違うチップ（#6、#5）
            foreach (var wrong in new[] { 5, 4 })
            {
                Aim(rest[wrong]);
                yield return Wait(0.45f);
                Note("#" + (wrong + 1) + " を見た 案内=[" + Prompt() + "] " + Table(rest) + " " + Plate() + " " + Pins());
                if (wrong == 5) yield return Snap("pick_wrong_aim");
                director.PressInteract();
                // 差し出しかけて止まり、戻って卓へ下り、置いたままの後に持ち上げ直す
                var pressedAt = Time.time;
                var marks = new[] { 0.08f, 0.24f, 0.40f, 0.62f, 0.95f };
                var names = new[] { "out", "hold", "back", "rest", "again" };
                for (var m = 0; m < marks.Length; m++)
                {
                    while (Time.time - pressedAt < marks[m]) yield return null;
                    Note("  押して " + (Time.time - pressedAt).ToString("0.00") + " 秒 案内の横のずれ " + promptText.rectTransform.anchoredPosition.x.ToString("0.0") + " 選ぶ所のまま=" + director.Picking + " " + Table(rest));
                    if (wrong == 5) yield return Snap("pick_refused_" + names[m]);
                    // 2 枚目は、止まっている途中にもう一度押す。頭からやり直さなければ、0.62 秒の時に卓の上の元の所に居る
                    if (wrong == 4 && m == 1) { director.PressInteract(); Note("  止まっている途中にもう一度押した"); }
                }
                yield return Wait(0.4f);
                Note("  落ち着いた後 案内=[" + Prompt() + "] " + Table(rest));
            }
            // 合うチップ（#3）
            Aim(director.PickAt);
            yield return Wait(0.45f);
            Note("#3 を見た 案内=[" + Prompt() + "] " + Table(rest) + " " + Plate() + " " + Pins());
            yield return Snap("pick_right_aim");
            director.PressInteract();
            yield return Wait(0.2f);
            Note("押した。0.2 秒後 選ぶ所のまま=" + director.Picking + " " + Pins() + " " + Table(rest) + " " + Plate());
            yield return Snap("pick_offering");
            var w0 = Time.time;
            while (!flow.Talking && Time.time - w0 < 5f) yield return null;
            yield return Wait(0.4f);
            Note("渡した後の文 [" + Tags.Replace(flow.CurrentLine ?? "", "") + "] 選ぶ所=" + director.Picking + " " + Pins() + " " + Table(rest));
            yield return Snap("pick_reply");
            // 残りを送って、締めの文まで
            began = Time.time;
            press = Time.time + 0.8f;
            line = flow.CurrentLine;
            var closing = false;
            while (Time.time - began < 60f && !closing)
            {
                if (flow.Talking && flow.CurrentLine != line)
                {
                    line = flow.CurrentLine;
                    press = Time.time + 0.8f;
                    Note("文 [" + Tags.Replace(line, "") + "] " + Table(null));
                    closing = !line.Contains("「") || line.StartsWith("「");
                }
                if (flow.Talking && Time.time >= press && !closing) { flow.PressInteract(); press = Time.time + 0.8f; }
                yield return null;
            }
            yield return Wait(0.4f);
            yield return Snap("after_sale");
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
