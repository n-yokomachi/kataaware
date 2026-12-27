#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// 使い捨て。場面8を再生の中で自動で通す。コミットしない。
    /// 歩く入力は PlayerController（-10）が読んだ後、DriveDirector（-5）が読む前に差し替える。調べる操作は SceneFlow.PressInteract、視線は Yaw と Pitch で向ける
    /// </summary>
    [DefaultExecutionOrder(-7)]
    public sealed class TmpDriveRunner : MonoBehaviour
    {
        string dir;
        StreamWriter log;
        DriveDirector director;
        SceneFlow flow;
        HudView hud;
        PlayerController player;
        DriveWorld world;
        MethodInfo setMove;
        const BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;

        object Peek(object from, string field)
        {
            if (from == null) return null;
            var f = from.GetType().GetField(field, Hidden);
            return f != null ? f.GetValue(from) : null;
        }

        string Beat()
        {
            var start = Peek(director, "start") as ColdStart;
            return start != null ? start.Beat.ToString() : "?";
        }

        void Poke(object to, string field, float value)
        {
            var f = to != null ? to.GetType().GetField(field, Hidden) : null;
            if (f == null) { Note("!! 欄が無い: " + field); return; }
            Note("欄 " + field + " " + f.GetValue(to) + " → " + value);
            f.SetValue(to, value);
        }

        Wipers wipers;

        string Wiper()
        {
            if (wipers == null) return "ワイパー なし";
            return "ワイパー 電源 " + wipers.Powered + " 風 " + wipers.Wind.ToString("0.00") + " 位相 " + wipers.Phase.ToString("0.00") + " 止まった " + wipers.AtRest + " 入 " + wipers.gameObject.activeInHierarchy;
        }

        float PeekF(object from, string field)
        {
            var v = Peek(from, field);
            return v is float ? (float)v : float.NaN;
        }
        Vector2 input;
        float began;
        float nextSample;
        string lastLine = "";
        string lastPrompt = "";
        string lastState = "";
        int shots;
        bool done;

        public static void Launch(string dir, bool lateWindow)
        {
            late = lateWindow;
            var go = new GameObject("TmpDriveRunner");
            DontDestroyOnLoad(go);
            go.AddComponent<TmpDriveRunner>().dir = dir;
        }

        void Start()
        {
            Application.targetFrameRate = 60;
            log = new StreamWriter(Path.Combine(dir, "play.log"), false, new UTF8Encoding(false)) { AutoFlush = true };
            Application.logMessageReceived += Heard;
            began = Time.realtimeSinceStartup;
            setMove = typeof(PlayerController).GetProperty("MoveInput").GetSetMethod(true);
            Note("start. mute=" + UnityEditor.EditorUtility.audioMasterMute + " batch=" + Application.isBatchMode);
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
            if (Time.realtimeSinceStartup - began > 480f && !done) { Note("!! 全体の時間切れ"); Quit(3); return; }
            if (auto && world != null) input.x = Mathf.Clamp(1.5f * (centre - world.Lateral) - 0.15f * world.Heading, -1f, 1f);
            if (player != null && setMove != null) setMove.Invoke(player, new object[] { input });
            if (world != null && director != null && director.Driving)
            {
                worstOff = Mathf.Max(worstOff, Mathf.Abs(world.Lateral - centre));
                slowest = Mathf.Min(slowest, world.Speed);
            }
            Watch();
            Digest();
        }

        void Watch()
        {
            if (director == null || flow == null || hud == null || world == null) return;
            var line = flow.CurrentLine ?? "";
            if (line != lastLine) { lastLine = line; Note("字幕 " + (line == "" ? "-" : line)); }
            var prompt = flow.ActionPrompt ?? "";
            if (prompt != lastPrompt) { lastPrompt = prompt; Note("案内 " + (prompt == "" ? "-" : prompt)); }
            var state = "shown " + director.Shown + " driving " + director.Driving + " sight " + director.VillageInSight + " settled " + director.Settled + " held " + flow.Held + " done " + flow.Completed;
            if (state != lastState) { lastState = state; Note("状態 " + state); }
            if (Time.time < nextSample) return;
            nextSample = Time.time + 0.25f;
            var s = new StringBuilder("  ");
            s.Append("fade ").Append(hud.Fade.ToString("0.00"));
            s.Append(" speed ").Append(world.Speed.ToString("0.00"));
            s.Append(" lat ").Append(world.Lateral.ToString("0.00"));
            s.Append(" head ").Append(world.Heading.ToString("0.00"));
            s.Append(" rough ").Append(world.Rough.ToString("0.00"));
            s.Append(" idle ").Append(world.Idling.ToString("0.00"));
            s.Append(" tilt ").Append(player.EyeTilt.ToString("0.00"));
            s.Append(" off ").Append(player.EyeOffset.ToString("0.000"));
            s.Append(" in ").Append(input.ToString("0.0"));
            s.Append(" frozen ").Append(flow.Frozen).Append(" talk ").Append(flow.Talking);
            var dials = Peek(director, "dials") as DriveDials;
            var hands = Peek(director, "hands") as WheelHands;
            s.Append(" | engine ").Append(PeekF(director, "engine").ToString("0.00"));
            s.Append(" nap ").Append(PeekF(director, "nap").ToString("0.00"));
            s.Append(" lids ").Append(PeekF(director, "lids").ToString("0.00"));
            s.Append(" start ").Append(Beat());
            s.Append(" 首 ").Append(Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw).ToString("0.0")).Append('/').Append(player.Pitch.ToString("0.0"));
            if (dials != null) s.Append(" 針 速 ").Append(dials.Speed.ToString("0.000")).Append(" 回 ").Append(dials.Rev.ToString("0.000"));
            if (hands != null) s.Append(" 輪 ").Append(hands.Angle.ToString("0.0"));
            s.Append(" trav ").Append(world.Travelled.ToString("0.0"));
            if (world.Bend != null) s.Append(" 曲 ").Append(world.Bend.Curve(world.Travelled).ToString("0.000")).Append(" 道向 ").Append(world.Bend.Heading(world.Travelled).ToString("0.0"));
            s.Append(" lead ").Append(PeekF(world, "lead").ToString("0.0"));
            s.Append(" | 音 ");
            foreach (var a in FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
                if (a.isPlaying && a.volume > 0.001f)
                    s.Append(a.clip != null ? a.clip.name : "?").Append('=').Append(a.volume.ToString("0.00")).Append('@').Append(a.pitch.ToString("0.00")).Append('/').Append(a.clip != null ? a.time.ToString("0.0") : "-").Append(' ');
            Note(s.ToString());
        }

        void Find()
        {
            director = FindAnyObjectByType<DriveDirector>();
            flow = FindAnyObjectByType<SceneFlow>();
            hud = FindAnyObjectByType<HudView>();
            world = FindAnyObjectByType<DriveWorld>();
            player = flow != null ? flow.Player : null;
        }

        IEnumerator Run()
        {
            yield return null;
            yield return null;
            Find();
            Note("scene " + SceneManager.GetActiveScene().name + " director " + (director != null) + " flow " + (flow != null) + " player " + (player != null));
            if (director == null || flow == null || player == null || world == null || hud == null) { Quit(2); yield break; }

            // シーンには前の保存の時の値（8秒と1.6秒）が残っている。コードの既定で確認する
            Poke(director, "napSlow", 6f);
            Poke(director, "napDoze", 1.2f);
            wipers = FindAnyObjectByType<Wipers>(FindObjectsInactive.Include);
            director.Restore(JsonUtility.ToJson(new DriveDirector.Memo { aboard = true, band = 1 }));
            // ガレージの戸は調べ済みにする。乗り込んだ後から始めるので、済みにしないと場面が閉じない
            flow.Progress.Done.Add(DriveIds.Door);
            Note("夜の高速へ置いた");
            yield return Wait(1.5f);
            Shot("night");
            Note("夜の高速: " + Wiper());

            Dash("night_dash");
            yield return Examine(DriveIds.Cigar);
            yield return Until("独白を送り切って車が速さを落とし始める", () => world.Speed < 27.9f, 120f, true);
            var slowFrom = Time.time;
            Note("速さを落とし始めた時の目: 首 " + Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw).ToString("0.0") + " 上下 " + player.Pitch.ToString("0.0"));
            yield return Wait(1.3f);
            Note("1.3秒後の目: 首 " + Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw).ToString("0.0") + " 上下 " + player.Pitch.ToString("0.0") + " facing " + player.Facing);
            Shot("pull_begins_eye_on_road");
            yield return Until("速さが半分になる", () => world.Speed <= 14f, 20f, false);
            Shot("pull_half_speed");
            Note("速さが半分: " + Wiper());
            yield return Until("停まる", () => world.Speed <= 0f, 20f, false);
            Note("停まるまで " + (Time.time - slowFrom).ToString("0.00") + "秒。左右 " + world.Lateral.ToString("0.00") + " 向き " + world.Heading.ToString("0.00"));
            Shot("stopped_on_shoulder");
            Note("停まった時: " + Wiper() + " engine " + PeekF(director, "engine").ToString("0.00"));
            var stopAt = Time.time;
            var rested = -1f;
            for (var t = 0f; t < 1.2f; t += Time.deltaTime)
            {
                if (rested < 0f && wipers != null && wipers.AtRest) rested = Time.time - stopAt;
                yield return null;
            }
            Dash("stopped_dash_engine_dying");
            Note("停まって1.2秒: " + Wiper() + " engine " + PeekF(director, "engine").ToString("0.00"));
            for (var t = 0f; t < 1.4f && director.Shown != 2; t += Time.deltaTime)
            {
                if (rested < 0f && wipers != null && wipers.AtRest) rested = Time.time - stopAt;
                yield return null;
            }
            if (rested < 0f && wipers != null && wipers.AtRest) rested = Time.time - stopAt;
            Shot("stopped_wipers_at_rest");
            Note("停まって2.6秒: " + Wiper() + " engine " + PeekF(director, "engine").ToString("0.00") + " 止まるまで " + (rested < 0f ? "まだ" : rested.ToString("0.00") + "秒") + " 瞼 " + PeekF(director, "lids").ToString("0.00"));
            yield return Until("朝の景色へ入れ替わる", () => director.Shown == 2, 30f, false);
            Shot("swapped_in_the_dark");
            yield return Until("瞼が開ききって操作できる", () => director.Driving, 30f, false);
            Note("停まってから目が開ききるまで " + (Time.time - stopAt).ToString("0.00") + "秒。独白を送り切ってから " + (Time.time - slowFrom).ToString("0.00") + "秒");
            Note("覚めた時の向き: 首 " + Mathf.DeltaAngle(player.transform.eulerAngles.y, player.Yaw).ToString("0.0") + " 上下 " + player.Pitch.ToString("0.0"));
            Shot("morning_open_parked");
            Note("朝に覚めた時: " + Wiper());
            yield return Wait(1.5f);
            Note("覚めて1.5秒。字幕 " + (flow.CurrentLine ?? "-") + " 案内 " + (flow.ActionPrompt ?? "-") + " 速さ " + world.Speed.ToString("0.00") + " settled " + director.Settled);
            Dash("morning_dash_engine_off");
            // エンジンを掛ける前は、ブレーキもハンドルも車を動かさない
            input = new Vector2(1f, -1f);
            yield return Wait(1f);
            Note("掛ける前にSとDを1秒: 速さ " + world.Speed.ToString("0.00") + " 左右 " + world.Lateral.ToString("0.00") + " start " + Beat());
            // Wを短く踏んで離す。離しても掛かる
            input = new Vector2(0f, 1f);
            var crankFrom = Time.time;
            yield return Wait(0.2f);
            input = Vector2.zero;
            yield return Until("エンジンが掛かる", () => PeekF(director, "engine") >= 1f, 10f, false);
            Note("Wからエンジンが掛かるまで " + (Time.time - crankFrom).ToString("0.00") + "秒");
            yield return Wait(0.15f);
            Dash("engine_caught_dash");
            input = new Vector2(0f, 1f);
            yield return Until("仮眠のページが出る", () => flow.Talking, 30f, false);
            Note("仮眠のページが出た時: 走った距離 " + world.Travelled.ToString("0.0") + " m 速さ " + world.Speed.ToString("0.00") + " 字幕 " + (flow.CurrentLine ?? "-"));
            Shot("morning_page");
            yield return Advance("仮眠のページ", 30f);

            // 朝の道。ハンドルは自動で切る
            input = new Vector2(0f, 1f);
            centre = PeekF(director, "trackCentre");
            auto = true;
            digest = true;
            gate = Peek(director, "landmark") as GameObject;
            town = Peek(director, "approach") as TownApproach;
            var hands = Peek(director, "hands") as WheelHands;
            Note("朝の道。曲がり " + (world.Bend != null) + " 村の入口の入れ物 " + (gate != null ? gate.name + " 区切り " + gate.transform.parent.name + " 出ている " + gate.activeSelf + " 子 " + gate.transform.childCount : "なし") + " 農家 " + Houses() + " 通し方 " + (late ? "道の外を走ってから遅く窓を開けて、停めずに入口まで走る" : "早く窓を開けて案内で停める"));
            if (gate == null || town == null) { Note("!! 村の入口の入れ物がつながっていない"); Quit(2); yield break; }
            var home = gate.transform.parent;
            if (late)
            {
                // 道の外へ出た時の見え方。道の上、右の外の縁、左の外の縁で、前と左右の斜めを撮る。同じ向きを 1.5 m おきに 3 枚撮って、脇を流れる物の近さも見る
                yield return Trav(20f);
                yield return Views("v0_on_track", hands);
                auto = false;
                input = new Vector2(1f, 1f);
                yield return Until("右の外の縁まで出る", () => world.Lateral - centre > 1.8f, 15f, false);
                yield return Wait(1.2f);
                yield return Views("v1_off_right", hands);
                input = new Vector2(0f, 1f);
                yield return Wait(0.3f);
                input = new Vector2(-1f, 1f);
                yield return Until("左の外の縁まで出る", () => world.Lateral - centre < -1.8f, 15f, false);
                yield return Wait(1.2f);
                yield return Views("v2_off_left", hands);
                input = new Vector2(0f, 1f);
                auto = true;
                yield return Until("道の上へ戻って傾きが消える", () => Mathf.Abs(world.Lateral - centre) < 0.4f && Mathf.Abs(world.Roll) < 0.05f, 20f, false);
                yield return Views("v3_back_on_track", hands);
                Note("路肩の確認の終わり");
                Quit(0);
                yield break;
            }
            yield return Trav(late ? 150f : 14f);
            yield return Examine(DriveIds.Window);
            yield return Wait(1f);
            yield return Advance("窓と独白", 60f);
            yield return null;
            yield return null;
            var spokeAt = world.Travelled;
            var from = Time.time;
            var end = world.Bend != null ? world.Bend.End : float.NaN;
            player.Yaw = player.transform.eulerAngles.y;
            player.Pitch = 0f;
            yield return null;
            Note("独白を送り切った。走った距離 " + spokeAt.ToString("0.0") + " 置いた " + town.Placed + " 入口の距離 " + town.At.ToString("0.0") + "（" + town.Ahead(world.Travelled).ToString("0.0") + " m先）区切りから外れた " + (gate.transform.parent != home) + " 繰り返しを終えた " + (world.Bend != null && world.Bend.Closed) + " 最後の曲がりの終わり " + end.ToString("0.0") + "（" + (end - spokeAt).ToString("0.0") + " m先。その先の真っ直ぐな道 " + (town.At - end).ToString("0.0") + " m）道の向き " + (world.Bend != null ? world.Bend.Heading(spokeAt).ToString("0.0") + " 終わりの向き " + world.Bend.Heading(end + 1f).ToString("0.0") : "-") + " " + Gate() + " 農家 " + Houses());
            if (!town.Placed || !gate.activeSelf) { Note("!! 村の入口が置かれていない"); Shot("timeout"); Quit(2); yield break; }
            // 置いた瞬間に急に現れて見えないか。同じフレームで入口を伏せた絵と出した絵を撮って比べる
            gate.SetActive(false);
            Shot("r0_placed_hidden");
            gate.SetActive(true);
            Shot("r1_placed");
            Shot("r2_placed_high", 0f, 10f, 7f);

            var marks = new[] { 280f, 240f, 200f, 160f, 120f, 90f };
            var mark = 0;
            var early = false;
            while (!director.VillageInSight)
            {
                if (Time.time - from > 90f) { Note("!! 時間切れ: 停める案内が出る"); Shot("timeout"); Quit(2); yield break; }
                if (!early && Houses() > 0) { early = true; Note("!! 入口を置いた道に農家が出た。農家 " + Houses() + " 走った距離 " + world.Travelled.ToString("0.0")); }
                if (mark < marks.Length && town.Ahead(world.Travelled) <= marks[mark])
                {
                    Note("近づく: 入口まで " + town.Ahead(world.Travelled).ToString("0.0") + " m（独白の後 " + (Time.time - from).ToString("0.0") + "秒）道の向き " + (world.Bend != null ? world.Bend.Heading(world.Travelled).ToString("0.0") : "-") + " " + Gate());
                    Shot("a" + (mark + 1) + "_ahead_" + marks[mark].ToString("0"));
                    if (mark == 2) Shot("a3b_ahead_200_high", 0f, 10f, 7f);
                    mark++;
                }
                yield return null;
            }
            var promptAt = world.Travelled;
            Note("停める案内が出た。走った距離 " + promptAt.ToString("0.0") + "（独白の後 " + (promptAt - spokeAt).ToString("0.0") + " m、" + (Time.time - from).ToString("0.0") + "秒）入口まで " + town.Ahead(promptAt).ToString("0.0") + " m 最後の曲がりの終わりから " + (promptAt - end).ToString("0.0") + " m 案内 " + (flow.ActionPrompt ?? "-") + " " + Gate() + " 農家 " + Houses());
            Shot("g1_prompt");
            Shot("g2_prompt_high", 0f, 10f, 7f);
            if (late)
            {
                // アクセルを踏んだまま入口へ向かう。車が自分でブレーキを掛けて入口の前で停まる
                var promptTime = Time.time;
                var nears = new[] { 120f, 90f };
                var near = 0;
                while (!town.Halting)
                {
                    if (Time.time - promptTime > 30f) { Note("!! 時間切れ: 車が自分で停まり始める"); Shot("timeout"); Quit(2); yield break; }
                    if (near < nears.Length && town.Ahead(world.Travelled) <= nears[near])
                    {
                        Note("案内が出ている間: 入口まで " + town.Ahead(world.Travelled).ToString("0.0") + " m（案内が出てから " + (Time.time - promptTime).ToString("0.0") + "秒）案内 " + (flow.ActionPrompt ?? "-") + " " + Gate());
                        Shot("g3_hint_ahead_" + nears[near].ToString("0"));
                        near++;
                    }
                    yield return null;
                }
                Note("車が自分でブレーキを掛け始めた。入口まで " + town.Ahead(world.Travelled).ToString("0.0") + " m 速さ " + world.Speed.ToString("0.0") + "（案内が出てから " + (Time.time - promptTime).ToString("0.0") + "秒）入力 " + input.ToString("0.0"));
                yield return null;
                yield return null;
                Note("ブレーキの間の案内: " + (flow.ActionPrompt ?? "-") + " 速さ " + world.Speed.ToString("0.0"));
                Shot("h1_halting");
                var haltFrom = Time.time;
                yield return Until("自分で止まる", () => world.Speed <= 0f, 15f, false);
                Note("アクセルを踏んだまま停まった。止まるまで " + (Time.time - haltFrom).ToString("0.0") + "秒 入力 " + input.ToString("0.0"));
            }
            else
            {
                // 案内を読んでから踏むまでの間を置く
                yield return Wait(2.0f);
                Note("案内が出て2秒でブレーキを踏む。入口まで " + town.Ahead(world.Travelled).ToString("0.0") + " m 速さ " + world.Speed.ToString("0.0") + " 自分で停まり始めた " + town.Halting);
                input = new Vector2(0f, -1f);
                yield return Until("止まる", () => world.Speed <= 0f, 15f, false);
            }
            auto = false;
            input = new Vector2(0f, late ? 1f : -1f);
            Note("停まった。走った距離 " + world.Travelled.ToString("0.0") + " 入口まで " + town.Ahead(world.Travelled).ToString("0.0") + " m 最後の曲がりの終わりから " + (world.Travelled - end).ToString("0.0") + " m 道の残りの曲がり " + (world.Bend != null ? (world.Bend.Heading(end + 1f) - world.Bend.Heading(world.Travelled)).ToString("0.00") : "-") + "度 左右 " + (world.Lateral - centre).ToString("0.00") + " 傾き " + world.Roll.ToString("0.00") + " " + Gate() + " 農家 " + Houses() + " 案内 " + director.VillageInSight + " 自分で停まった " + town.Halting);
            digest = false;
            Shot("i1_stopped");
            Shot("i2_stopped_left", -40f, 0f, 0f);
            Shot("i3_stopped_right", 40f, 0f, 0f);
            Shot("i4_stopped_high", 0f, 10f, 7f);
            yield return Wait(1.5f);
            Shot("i5_parked");
            yield return Until("黒へ替わる", () => hud.Fade > 0.98f, 20f, false);
            input = Vector2.zero;
            yield return Until("村へ切り替わる", () => SceneManager.GetActiveScene().name != "Drive", 90f, false);
            Note("scene " + SceneManager.GetActiveScene().name);
            Quit(0);
        }

        TownApproach town;
        GameObject gate;
        /// <summary>遅く窓を開けて入口を通り過ぎる通し方か</summary>
        public static bool late;

        /// <summary>村の入口の区切りの位置と、塔が画面のどこに見えるか</summary>
        string Gate()
        {
            if (gate == null) return "入口 なし";
            var slice = gate.transform.parent;
            var s = new StringBuilder("入口の区切りの z " + slice.localPosition.z.ToString("0.0") + " x " + slice.localPosition.x.ToString("0.0") + " 出ている " + gate.activeSelf);
            var eye = player != null && player.Eye != null ? player.Eye.GetComponentInChildren<Camera>(true) : Camera.main;
            var wall = gate.transform.Find("LandmarkWall");
            var r = wall != null ? wall.GetComponent<Renderer>() : null;
            if (eye != null && r != null && gate.activeInHierarchy)
            {
                var b = r.bounds;
                var top = eye.WorldToViewportPoint(new Vector3(b.center.x, b.max.y, b.center.z));
                s.Append(" 壁の箱 中心 ").Append(b.center.ToString("0")).Append(" 大きさ ").Append(b.size.ToString("0")).Append(" 画面の位置 ").Append(top.x.ToString("0.00")).Append('/').Append(top.y.ToString("0.00")).Append(" 距離 ").Append(top.z.ToString("0"));
            }
            return s.ToString();
        }

        bool digest;
        float nextDigest;

        /// <summary>朝の道の1秒ごとの短い行。標本の行と違って summary.txt に入る</summary>
        void Digest()
        {
            if (!digest || world == null || Time.time < nextDigest) return;
            nextDigest = Time.time + 1f;
            Note("走 " + world.Travelled.ToString("0") + " 速 " + world.Speed.ToString("0.0") + " ずれ " + (world.Lateral - centre).ToString("0.00") + " 向 " + world.Heading.ToString("0.0") + " 揺 " + world.Rough.ToString("0.00") + " 曲 " + (world.Bend != null ? world.Bend.Curve(world.Travelled).ToString("0.00") : "-") + " 道向 " + (world.Bend != null ? world.Bend.Heading(world.Travelled).ToString("0.0") : "-") + " 切 " + input.x.ToString("0.0") + " 傾 " + world.Roll.ToString("0.00") + " 入口まで " + (town != null && town.Placed ? town.Ahead(world.Travelled).ToString("0") : "-") + " 農家 " + Houses());
        }

        float centre;
        bool auto;
        float worstOff;
        float slowest;

        void Track()
        {
            worstOff = 0f;
            slowest = float.MaxValue;
        }

        /// <summary>今の所で、前・右の斜め（35 度と 70 度）・左の斜め（35 度と 70 度）を撮り、前と近い側の 35 度を 1.5 m おきにあと 2 枚ずつ撮る</summary>
        IEnumerator Views(string name, WheelHands hands)
        {
            var off = world.Lateral - centre;
            Note(name + ": ずれ " + off.ToString("0.00") + " 傾き " + world.Roll.ToString("0.00") + " 速さ " + world.Speed.ToString("0.0") + " 揺れ " + world.Rough.ToString("0.00") + " 輪 " + (hands != null ? hands.Angle.ToString("0.0") : "-") + " 走った距離 " + world.Travelled.ToString("0.0") + " 目の傾き " + player.EyeTilt.ToString("0.00"));
            Shot(name + "_fwd");
            Shot(name + "_r35", 35f, 0f, 0f);
            Shot(name + "_r70", 70f, 0f, 0f);
            Shot(name + "_l35", -35f, 0f, 0f);
            Shot(name + "_l70", -70f, 0f, 0f);
            var side = off < -0.5f ? -35f : 35f;
            for (var n = 1; n <= 2; n++)
            {
                var from = world.Travelled;
                while (world.Travelled - from < 1.5f) yield return null;
                Shot(name + "_fwd_step" + n);
                Shot(name + (side < 0f ? "_l35_step" : "_r35_step") + n, side, 0f, 0f);
            }
        }

        IEnumerator Trav(float metres)
        {
            yield return Until("走った距離 " + metres + " m", () => world.Travelled >= metres, 90f, false);
        }

        string TileOwn()
        {
            var tiles = Peek(world, "tiles") as Transform[];
            if (tiles == null || tiles.Length == 0 || tiles[0] == null) return "?";
            var r = tiles[0].GetComponent<MeshRenderer>();
            return r != null ? r.enabled.ToString() : "なし";
        }

        string TileKids()
        {
            var tiles = Peek(world, "tiles") as Transform[];
            if (tiles == null || tiles.Length == 0 || tiles[0] == null) return "?";
            var s = new StringBuilder();
            for (var i = 0; i < tiles[0].childCount; i++) s.Append(tiles[0].GetChild(i).name).Append(' ');
            return s.ToString();
        }

        int Houses()
        {
            var crofts = Peek(director, "crofts") as GameObject[];
            if (crofts == null) return -1;
            var n = 0;
            foreach (var c in crofts) if (c != null && c.activeSelf && c.transform.childCount > 0) n++;
            return n;
        }

        /// <summary>沿道の隣り合う区切りの端どうしのずれ。区切りの中の同じ横の位置で、奥の端と次の手前の端を比べる</summary>
        void Seams(string when)
        {
            var band = Peek(world, "dressed") as Transform;
            var tiles = Peek(world, "tiles") as Transform[];
            if (band == null) { Note("!! 沿道が無い"); return; }
            var worst = 0f;
            var pairs = 0;
            for (var i = 0; i < band.childCount; i++)
                for (var j = 0; j < band.childCount; j++)
                {
                    var a = band.GetChild(i);
                    var b = band.GetChild(j);
                    if (Mathf.Abs(b.localPosition.z - a.localPosition.z - 20f) > 0.01f) continue;
                    var ea = a.Find("Earth");
                    var eb = b.Find("Earth");
                    if (ea == null || eb == null) continue;
                    pairs++;
                    foreach (var x in new[] { -120f, -6f, 0f, 6f, 120f })
                        worst = Mathf.Max(worst, Vector3.Distance(ea.TransformPoint(new Vector3(x, 0f, 20f)), eb.TransformPoint(new Vector3(x, 0f, 0f))));
                }
            var s = new StringBuilder("継ぎ目（" + when + "）: 走った距離 " + world.Travelled.ToString("0.0") + " 組 " + pairs + " いちばん大きいずれ " + worst.ToString("0.0000") + " m");
            if (world.Bend != null) s.Append(" 道の向き ").Append(world.Bend.Heading(world.Travelled).ToString("0.00")).Append(" 曲がりの強さ ").Append(world.Bend.Curve(world.Travelled).ToString("0.000"));
            s.Append(" | 区切りの z・x・回転・拡大: ");
            for (var i = 0; i < band.childCount; i++)
            {
                var c = band.GetChild(i);
                s.Append(c.localPosition.z.ToString("0")).Append('/').Append(c.localPosition.x.ToString("0.00")).Append('/').Append(Mathf.DeltaAngle(0f, c.localEulerAngles.y).ToString("0.0")).Append('/').Append(c.localScale.x.ToString("0.000")).Append(' ');
            }
            if (tiles != null && tiles.Length > 0 && tiles[0] != null) s.Append("| タイル0 レンダラー ").Append(TileOwn()).Append(" 子 ").Append(TileKids());
            Note(s.ToString());
        }

        IEnumerator Wait(float seconds)
        {
            for (var t = 0f; t < seconds; t += Time.deltaTime) yield return null;
        }

        /// <summary>字幕を送り切る</summary>
        IEnumerator Advance(string what, float limit)
        {
            var from = Time.time;
            var next = 0f;
            while (flow != null && flow.Talking)
            {
                if (Time.time - from > limit) { Note("!! 時間切れ: " + what); Shot("timeout"); Quit(2); yield break; }
                if (Time.time >= next && !flow.Frozen) { flow.PressInteract(); next = Time.time + 0.6f; }
                yield return null;
            }
            Note("送り切った: " + what);
        }

        IEnumerator Until(string what, Func<bool> met, float limit, bool advance)
        {
            var from = Time.time;
            var next = 0f;
            while (!met())
            {
                if (Time.time - from > limit) { Note("!! 時間切れ: " + what); Shot("timeout"); Quit(2); yield break; }
                if (advance && flow != null && flow.Talking && !flow.Frozen && Time.time >= next) { flow.PressInteract(); next = Time.time + 0.6f; }
                yield return null;
            }
            Note("満たした: " + what + "（" + (Time.time - from).ToString("0.0") + "秒）");
        }

        /// <summary>対象へ目を向けて調べる</summary>
        IEnumerator Examine(string id)
        {
            Interactable item = null;
            foreach (var each in FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (each.Id == id) item = each;
            if (item == null) { Note("!! 対象が無い: " + id); Quit(2); yield break; }
            Note("調べる " + id + " active " + item.Active + " at " + item.Position.ToString("0.00"));
            for (var t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                var way = item.Position - player.Eye.position;
                var flat = new Vector2(way.x, way.z).magnitude;
                player.Yaw = Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg;
                player.Pitch = -Mathf.Atan2(way.y, flat) * Mathf.Rad2Deg;
                yield return null;
            }
            flow.PressInteract();
            yield return null;
            yield return null;
            Note("調べた後: talk " + flow.Talking + " line " + (flow.CurrentLine ?? "-"));
        }

        /// <summary>計器とハンドルが入るように少し下を向いて撮り、向きを戻す</summary>
        void Dash(string name)
        {
            var eye = player != null && player.Eye != null ? player.Eye.GetComponentInChildren<Camera>(true) : Camera.main;
            if (eye == null) { Shot(name); return; }
            var keep = eye.transform.localRotation;
            eye.transform.localRotation = keep * Quaternion.Euler(24f, 0f, 0f);
            Shot(name);
            eye.transform.localRotation = keep;
        }

        void Shot(string name)
        {
            Shot(name, 0f, 0f, 0f);
        }

        /// <summary>目の位置から撮る。yaw 度だけ右へ、pitch 度だけ下へ向けて、lift mだけ上から撮れる</summary>
        void Shot(string name, float yaw, float pitch, float lift)
        {
            shots++;
            var path = Path.Combine(dir, shots.ToString("00") + "_" + name + ".png");
            Camera probe = null;
            RenderTexture rt = null;
            Texture2D tex = null;
            var keep = RenderTexture.active;
            try
            {
                var eye = player != null && player.Eye != null ? player.Eye.GetComponentInChildren<Camera>(true) : Camera.main;
                if (eye == null) { Note("!! カメラが無い"); return; }
                var go = new GameObject("TmpProbe");
                probe = go.AddComponent<Camera>();
                probe.enabled = false;
                probe.CopyFrom(eye);
                probe.enabled = false;
                go.transform.SetPositionAndRotation(eye.transform.position + Vector3.up * lift, Quaternion.AngleAxis(yaw, Vector3.up) * eye.transform.rotation * Quaternion.Euler(pitch, 0f, 0f));
                rt = RenderTexture.GetTemporary(960, 540, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
                probe.targetTexture = rt;
                probe.aspect = 960f / 540f;
                probe.Render();
                RenderTexture.active = rt;
                tex = new Texture2D(960, 540, TextureFormat.RGBA32, false, false);
                tex.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                tex.Apply();
                File.WriteAllBytes(path, tex.EncodeToPNG());
                Note("shot " + Path.GetFileName(path) + " fade " + (hud != null ? hud.Fade.ToString("0.00") : "?"));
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
