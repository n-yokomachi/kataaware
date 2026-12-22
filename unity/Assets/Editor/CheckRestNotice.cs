using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 5（Rest）と場面 7（Notice）の見直しの撮影。再生せずに、場面を開いて段ごとの形（眩暈の濃さ・目の向き・ピン・字幕・リスト・二択）を当てて撮る。
    /// 撮り方は <see cref="CheckRoom.Shoot"/>（ゲームの解像度で 3D と HUD を重ねる）。ピンは遊んでいる間だけ PinMarkers が出すので、ここで同じ大きさの写しを立てる。
    /// **場面は保存しない。** 撮り終えたら開き直して捨てる
    /// </summary>
    public static class CheckRestNotice
    {
        const float PinLift = 0.17f;
        const float PinPerMetre = 0.075f;
        const float PinNearest = 0.8f;

        public static string ShootAll(string dir)
        {
            if (EditorApplication.isPlaying) return "再生中は撮らない";
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) return "開いているシーンに未保存の変更がある: " + active.path;
            if (Shader.GetGlobalFloat(ScreenFilter.GlobalName) != 0f) return "_HaFilter が 0 でない";
            Directory.CreateDirectory(dir);
            var log = new System.Text.StringBuilder();
            try
            {
                Rest(dir, log);
                Notice(dir, log);
            }
            catch (Exception e)
            {
                log.AppendLine("例外: " + e);
            }
            finally
            {
                Daze(0f);
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                EditorUtility.UnloadUnusedAssetsImmediate();
            }
            return log.ToString();
        }

        // ---- 場面 5 ------------------------------------------------------------

        static void Rest(string dir, System.Text.StringBuilder log)
        {
            EditorSceneManager.OpenScene(BuildRest.ScenePath, OpenSceneMode.Single);
            var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var player = flow.Player;
            var director = UnityEngine.Object.FindFirstObjectByType<RestDirector>(FindObjectsInactive.Include);
            var dso = new SerializedObject(director);
            var seatEye = dso.FindProperty("seatEyeHeight").floatValue;
            var lines = new List<string>();
            var lp = dso.FindProperty("afterSmokeLines");
            for (var i = 0; i < lp.arraySize; i++) lines.Add(lp.GetArrayElementAtIndex(i).stringValue);
            var said = lines.ToArray();
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(BuildRest.ScriptPath);
            var monitor = script.Find(ConnectIds.Dive);
            var pack = Item(RoomIds.Cigarette);
            var dive = Item(ConnectIds.Dive);
            Seat(player);
            Light();
            var foot = player.transform.position;
            var limit = HeadTurn.DefaultLimit;

            // 1. 明けて煙草にピン。濃さは `切断` を押せるようになってすぐ切った時（いちばん薄い明け）と、いちばん濃い明け
            var shallow = RestDirector.Depth(true, RestDirector.DeepFrom);
            var deepest = RestDirector.Depth(true, 99);
            Look(player, foot, seatEye, limit, 0f, 0f);
            Daze(shallow);
            log.AppendLine(Shot(dir, "r1_open_front_daze" + Pct(shallow), player, new[] { pack }, null));
            Look(player, foot, seatEye, limit, pack.position);
            log.AppendLine(Shot(dir, "r1b_open_pack_daze" + Pct(shallow), player, new[] { pack }, h => h.SetPrompt(HudView.Prompt(script.Find(RoomIds.Cigarette).Label))));
            Daze(deepest);
            log.AppendLine(Shot(dir, "r1c_open_pack_daze" + Pct(deepest), player, new[] { pack }, h => h.SetPrompt(HudView.Prompt(script.Find(RoomIds.Cigarette).Label))));
            // 煙草を取った 1 ページ。送るまで眩暈は明けた濃さのまま
            var took = script.Find(RoomIds.Cigarette).Lines;
            log.AppendLine(Shot(dir, "r1d_cigarette_page_daze" + Pct(deepest), player, null, h => h.SetSubtitle(took.Count > 0 ? took[0] : "", SubtitleKind.Line, true)));

            // 2. 一服の途中。必要な長さの半分まで吸った所と吸い終えた所
            var afterBlow = dso.FindProperty("afterBlow").floatValue;
            Daze(SmokeHold.Daze(shallow, afterBlow, 0.5f, 1f));
            log.AppendLine(Shot(dir, "r2_smoke_after_drag", player, null, null));
            Look(player, foot, seatEye, limit, 0f, 0f);
            Daze(shallow * afterBlow);
            log.AppendLine(Shot(dir, "r2b_smoke_after_blow", player, null, null));

            // 2c. 一服の間の右手。指に挟んだ煙草
            var held = Held("heldCigarette", typeof(RestDirector));
            if (held != null)
            {
                held.SetActive(true);
                Look(player, foot, seatEye, limit, held.transform.position);
                Daze(0f);
                log.AppendLine(Shot(dir, "r5_hand_cigarette", player, null, null));
                log.AppendLine("場面 5 の手の煙草: " + held.transform.position.ToString("F3"));
            }

            // 3. 独白と、読み終えた後のモニターのピン
            Daze(0f);
            log.AppendLine(Shot(dir, "r3_monologue", player, null, h => h.SetSubtitle(said.Length > 0 ? said[0] : "", SubtitleKind.Line, true)));
            Look(player, foot, seatEye, limit, dive.position);
            log.AppendLine(Shot(dir, "r3b_monitor_pin", player, new[] { dive }, h => h.SetPrompt(HudView.Prompt(monitor.Label))));

            // 4. モニターの文とリスト 2 枚と二択
            var ml = monitor.Lines;
            for (var i = 0; i < ml.Count; i++)
            {
                var line = ml[i];
                log.AppendLine(Shot(dir, "r4_monitor_page" + (i + 1), player, null, h => h.SetSubtitle(line, SubtitleKind.Line, true)));
            }
            log.AppendLine(Shot(dir, "r4_monitor_choice", player, null, h => h.SetChoice(new Choice(monitor.choice.question))));
            var yes = monitor.choice.AfterYes;
            log.AppendLine(Shot(dir, "r4_monitor_after_yes", player, null, h => h.SetSubtitle(yes.Count > 0 ? yes[0] : "", SubtitleKind.Line, true)));
            log.AppendLine("場面 5 の独白: " + string.Join(" / ", said));
        }

        // ---- 場面 7 ------------------------------------------------------------

        static void Notice(string dir, System.Text.StringBuilder log)
        {
            EditorSceneManager.OpenScene(BuildNotice.ScenePath, OpenSceneMode.Single);
            var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var player = flow.Player;
            var fso = new SerializedObject(flow);
            var seatEye = fso.FindProperty("seatEyeHeight").floatValue;
            var standSpot = fso.FindProperty("standSpot").objectReferenceValue as Transform;
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(BuildNotice.ScriptPath);
            Daze(0f);
            Seat(player);
            Light();
            var foot = player.transform.position;
            var limit = HeadTurn.DefaultLimit;
            var smoke = Item(NoticeIds.Smoke);
            var log1 = Item(NoticeIds.Log);
            var coat = Item(NoticeIds.Coat);
            var door = Item(NoticeIds.Door);

            // 1. 始まり。右手の吸いさしから煙が立ち、煙草にピン。正面と、煙草を狙った所
            var cigarette = UnityEngine.Object.FindFirstObjectByType<Cigarette>(FindObjectsInactive.Include);
            var puffs = cigarette != null ? cigarette.GetComponent<SmokePuffs>() : null;
            var heldN = Held("heldCigarette", typeof(NoticeDirector));
            if (heldN != null) heldN.SetActive(true);
            // 煙は NoticeDirector と同じく、指の煙草の火の先から
            var tip = heldN != null ? heldN.transform.Find(HandCigarette.TipName) : null;
            if (puffs != null) puffs.Smolder(tip != null ? tip : smoke.parent);
            Look(player, foot, seatEye, limit, 0f, 0f);
            var nso = new SerializedObject(UnityEngine.Object.FindFirstObjectByType<NoticeDirector>(FindObjectsInactive.Include));
            var opening = nso.FindProperty("openingLines").arraySize > 0 ? nso.FindProperty("openingLines").GetArrayElementAtIndex(0).stringValue : "";
            log.AppendLine(Shot(dir, "n1_start_opening", player, null, h => h.SetSubtitle(opening, SubtitleKind.Line, true)));
            log.AppendLine(Shot(dir, "n1a_start_front", player, new[] { smoke }, null));
            Look(player, foot, seatEye, limit, smoke.position);
            log.AppendLine(Shot(dir, "n1b_start_cigarette", player, new[] { smoke }, h => h.SetPrompt(HudView.Prompt(script.Find(NoticeIds.Smoke).Label))));
            var sm = script.Find(NoticeIds.Smoke).Lines;
            log.AppendLine(Shot(dir, "n1b_cigarette_page", player, null, h => h.SetSubtitle(sm.Count > 0 ? sm[0] : "", SubtitleKind.Line, true)));
            var notice = new List<string>(WriteNoticeScript.NoticeLines);
            log.AppendLine(Shot(dir, "n1c_after_puff", player, null, h => h.SetSubtitle(notice[0], SubtitleKind.Line, true)));

            // 2. アクセスログと、その後の独白
            Look(player, foot, seatEye, limit, log1.position);
            var ll = script.Find(NoticeIds.Log).Lines;
            for (var i = 0; i < ll.Count; i++)
            {
                var line = ll[i];
                log.AppendLine(Shot(dir, "n2_log_page" + (i + 1), player, null, h => h.SetSubtitle(line, SubtitleKind.Line, true)));
            }
            if (puffs != null) puffs.Cancel();
            if (heldN != null) heldN.SetActive(false);

            // 3. ジャックを抜いて立ち上がり、コートハンガーへ向き直した所（NoticeDirector.Turn の行き着く向き）
            var at = standSpot != null ? standSpot.position : foot;
            Stand(player, at, coat.position);
            log.AppendLine(Shot(dir, "n3_stood_turned_coat", player, new[] { coat }, h => h.SetPrompt(HudView.Prompt(script.Find(NoticeIds.Coat).Label))));

            // 4. ドアの前で一行
            var toDoor = door.position - at;
            toDoor.y = 0f;
            Stand(player, door.position - toDoor.normalized * 1.2f, door.position);
            var dl = script.Find(NoticeIds.Door).Lines;
            log.AppendLine(Shot(dir, "n4_door_line", player, null, h => h.SetSubtitle(dl.Count > 0 ? dl[0] : "", SubtitleKind.Line, true)));
            log.AppendLine(Shot(dir, "n4b_door_choice", player, null, h => h.SetChoice(new Choice(script.Find(NoticeIds.Door).choice.question))));
        }

        // ---- 道具 --------------------------------------------------------------

        /// <summary>画面を灯す（遊んでいる間は TerminalScreen が startLit で灯す）</summary>
        static void Light()
        {
            var screen = UnityEngine.Object.FindFirstObjectByType<TerminalScreen>(FindObjectsInactive.Include);
            if (screen != null) screen.LightNow();
        }

        /// <summary>演出に繋いだ手の煙草</summary>
        static GameObject Held(string field, Type director)
        {
            var d = UnityEngine.Object.FindFirstObjectByType(director, FindObjectsInactive.Include);
            return d != null ? new SerializedObject(d).FindProperty(field).objectReferenceValue as GameObject : null;
        }

        static string Pct(float v) { return Mathf.RoundToInt(v * 100f).ToString("00"); }

        static Transform Item(string id)
        {
            foreach (var item in UnityEngine.Object.FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (item.Id == id) return item.transform;
            throw new Exception("対象が無い: " + id);
        }

        /// <summary>座った形を骨へ当てる（遊んでいる間は SeatedPose が毎こま当てる）</summary>
        static void Seat(PlayerController player)
        {
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            if (pose == null) return;
            pose.Bind();
            pose.Apply();
        }

        static void Look(PlayerController player, Vector3 foot, float eye, float limit, float yaw, float pitch)
        {
            player.PlaceAt(foot, 0f, limit, yaw, pitch, eye);
        }

        /// <summary>座ったまま target を見る（SceneFlow が調べた物へ目を向けるのと同じ向き）</summary>
        static void Look(PlayerController player, Vector3 foot, float eye, float limit, Vector3 target)
        {
            var lead = new SerializedObject(player).FindProperty("eyeLead").floatValue;
            var want = Gaze.Toward(foot, 0f, false, new Vector3(0f, eye, lead), target);
            var head = Mathf.Clamp(Mathf.DeltaAngle(0f, want.x), -limit, limit);
            player.PlaceAt(foot, 0f, limit, head, PlayerController.ClampPitch(want.y), eye);
        }

        /// <summary>立って at から target を見る。体は写さない（CheckRoom.Stand と同じ）</summary>
        static void Stand(PlayerController player, Vector3 at, Vector3 target)
        {
            var eye = PlayerController.StandingEyeHeight;
            var lead = new SerializedObject(player).FindProperty("eyeLead").floatValue;
            var want = Gaze.Toward(at, 0f, true, new Vector3(0f, eye, lead), target);
            player.PlaceAt(at, want.x, 0f, 0f, PlayerController.ClampPitch(want.y), eye);
            var pose = player.GetComponentInChildren<SeatedPose>(true);
            if (pose == null) return;
            foreach (var r in pose.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
        }

        static void Daze(float v)
        {
            Shader.SetGlobalFloat("_DazeBlur", v);
            Shader.SetGlobalFloat("_DazeWobble", v);
        }

        /// <summary>pins の対象の上にピンの写しを立てて撮り、写しを捨てる</summary>
        static string Shot(string dir, string name, PlayerController player, Transform[] pins, CheckRoom.Stage stage)
        {
            var made = new List<GameObject>();
            try
            {
                var markers = UnityEngine.Object.FindFirstObjectByType<PinMarkers>(FindObjectsInactive.Include);
                var source = markers != null ? new SerializedObject(markers).FindProperty("pin").objectReferenceValue as GameObject : null;
                var cam = player.Eye.position;
                if (pins != null && source != null)
                    foreach (var p in pins)
                    {
                        var pin = UnityEngine.Object.Instantiate(source);
                        pin.hideFlags = HideFlags.DontSave;
                        pin.SetActive(true);
                        var at = p.position + Vector3.up * PinLift;
                        pin.transform.position = at;
                        var away = cam - at;
                        away.y = 0f;
                        if (away.sqrMagnitude > 1e-6f) pin.transform.rotation = Quaternion.LookRotation(-away.normalized, Vector3.up);
                        pin.transform.localScale = Vector3.one * PinPerMetre * Mathf.Max(PinNearest, Vector3.Distance(cam, at));
                        made.Add(pin);
                    }
                return CheckRoom.Shoot(Path.Combine(dir, name + ".png"), stage);
            }
            finally
            {
                foreach (var go in made) UnityEngine.Object.DestroyImmediate(go);
            }
        }
    }
}
