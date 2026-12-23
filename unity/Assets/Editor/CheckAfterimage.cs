using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 現実の場面に掛ける記憶の名残を撮って確認する。
    /// - 場面1の冒頭で目に残っている記憶の景色（<see cref="AfterimageBeats"/>と<see cref="Afterimage"/>）。瞬きの途中の時刻をいくつか選んで撮る。景色を出さない絵も同じ時刻で撮って比べる
    /// - 場面8の最後の景色で掛ける記憶の霞（<see cref="DriveDirector.ScentPulse"/>）。霞がいちばん濃い時と霞の無い時を撮る
    ///
    /// 撮り方は<see cref="CheckRoom.Shoot(string, CheckRoom.Stage)"/>と同じ。3Dはゲームの解像度と後処理を通して撮る。UIは粗い画面で撮って重ねる。
    /// 場面は開くが保存しない。撮り終えたら場面1を開き直す
    /// </summary>
    public static class CheckAfterimage
    {
        [MenuItem("HalfAware/Shoot the memory traces", false, 213)]
        public static void Menu()
        {
            Debug.Log(ShootAll(Path.Combine(Path.GetTempPath(), "HalfAwareMemoryTraces")));
        }

        /// <summary>
        /// batchmodeから呼ぶ入口。コマンドラインの-shotsの次に書いたフォルダへ撮る。指定が無ければ一時フォルダへ撮る。
        /// 結果の文はフォルダのshots.txtにも書く
        /// </summary>
        public static void Batch()
        {
            var dir = Path.Combine(Path.GetTempPath(), "HalfAwareMemoryTraces");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            var log = ShootAll(dir);
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "shots.txt"), log);
            Debug.Log(log);
        }

        public static string ShootAll(string dir)
        {
            if (EditorApplication.isPlaying) return "再生中は撮らない";
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) return "開いているシーンに未保存の変更がある: " + active.path;
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            var deferred = ShaderUtil.allowAsyncCompilation;
            try
            {
                // シェーダーを後から組む設定のままだと組み終わっていない物が写らない
                ShaderUtil.allowAsyncCompilation = false;
                Opening(dir, log);
                Scent(dir, log);
            }
            catch (Exception e)
            {
                log.AppendLine("例外: " + e);
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = deferred;
                CheckRoom.Daze(0f, 0f);
                EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            }
            return log.ToString();
        }

        // ---- 場面1の冒頭 ------------------------------------------------------

        static void Opening(string dir, StringBuilder log)
        {
            EditorSceneManager.OpenScene(PlaceProtagonist.RoomPath, OpenSceneMode.Single);
            var flow = UnityEngine.Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var intro = UnityEngine.Object.FindFirstObjectByType<RoomIntroDirector>(FindObjectsInactive.Include);
            if (flow == null || flow.Player == null || intro == null) { log.AppendLine("場面1: SceneFlowかPlayerかRoomIntroDirectorが無い"); return; }
            var player = flow.Player;
            var fso = new SerializedObject(flow);
            var seatEye = fso.FindProperty("seatEyeHeight").floatValue;
            var drop = fso.FindProperty("wakeDrop").floatValue;
            var startPitch = fso.FindProperty("wakeStartPitch").floatValue;
            var limit = fso.FindProperty("seatedHeadLimit").floatValue;
            var foot = player.transform.position;
            var body = player.transform.eulerAngles.y;

            // 瞬きの間は椅子に背を預けて天井を見ている。眩暈も掛かっている
            CheckRoom.Daze(fso.FindProperty("dazeBlur").floatValue, fso.FindProperty("dazeWobble").floatValue);
            player.PlaceAt(foot, body, limit, 0f, startPitch, seatEye - drop);

            var blink = intro.Blink;
            var trace = intro.Trace;
            log.AppendFormat("場面1の冒頭: 開きかけ{0:0.00}秒、閉じ始め{1:0.00}秒、明け始め{2:0.00}秒、明けきる{3:0.00}秒、景色が消えきる{4:0.00}秒。景色の濃さ{5:0.00}と{6:0.00}",
                blink.PeekAt, blink.ShutAt, blink.OpenAt, blink.Total, trace.End, trace.Peak, trace.Ghost).AppendLine();

            var moments = new[]
            {
                ("o1_peek_half", blink.PeekAt + blink.Peek * 0.5f),
                ("o2_peek_hold", blink.PeekAt + blink.Peek + blink.Hold * 0.5f),
                ("o3_shut_half", blink.ShutAt + blink.Shut * 0.5f),
                ("o4_open_0.5", blink.OpenAt + 0.5f),
                ("o5_open_0.9", blink.OpenAt + 0.9f),
                ("o6_open_1.4", blink.OpenAt + 1.4f),
                ("o7_open_2.0", blink.OpenAt + 2.0f),
                ("o8_open_done", blink.Total),
            };
            // 場面を開いてから最初に撮る1枚は部屋のモニターがマゼンタで写る。2枚目からは写らない。1枚撮って捨てる
            var first = Path.Combine(dir, "first.png");
            CheckRoom.Shoot(first, null);
            File.Delete(first);

            foreach (var (name, t) in moments)
            {
                log.AppendFormat("{0}: {1:0.00}秒。黒{2:0.00}、景色{3:0.00}、色{4:0.00}、霞{5:0.00}", name, t, blink.Level(t), trace.Alpha(t), trace.Colour(t), trace.Haze(t)).AppendLine();
                Afterimage made = null;
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, name + ".png"), h =>
                {
                    h.SetFade(blink.Level(t));
                    made = Afterimage.Make(h);
                    if (made != null) made.Set(trace.Alpha(t), trace.Colour(t), trace.Haze(t));
                }));
                if (made != null) made.Drop();
                // 景色を出さない絵。変更の前と同じ見え方
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, name + "_plain.png"), h => h.SetFade(blink.Level(t))));
            }
            CheckRoom.Daze(0f, 0f);
        }

        // ---- 場面8の最後の景色 ------------------------------------------------

        static void Scent(string dir, StringBuilder log)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Drive.unity", OpenSceneMode.Single);
            var director = UnityEngine.Object.FindFirstObjectByType<DriveDirector>(FindObjectsInactive.Include);
            if (director == null) { log.AppendLine("場面8: DriveDirectorが無い"); return; }
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>("Assets/Data/DriveScript.asset");
            var last = DriveIds.Triggers.Count - 1;
            var page = script != null ? script.Find(DriveIds.Page(last)) : default(ScriptEntry);
            var line = page.id != null && page.Lines.Count > 0 ? page.Lines[page.Lines.Count - 1] : null;
            if (line == null) { log.AppendLine("場面8: 最後の景色の独白が文面に無い"); return; }

            // 最後の景色を走っている形にする。思い出した時と同じ入口
            director.Restore(JsonUtility.ToJson(new DriveDirector.Memo { aboard = true, band = last }));
            var pulse = director.ScentPulse;
            log.AppendFormat("場面8の霞: 濃さ{0:0.00}、上げる{1:0.00}秒、保つ{2:0.00}秒、戻す{3:0.00}秒。行「{4}」", pulse.Peak, pulse.Rise, pulse.Hold, pulse.Fall, line).AppendLine();
            // 霞の無い絵、霞がいちばん濃い時の絵、場面4の記憶の中と同じ濃さの絵の3枚
            foreach (var (name, amount) in new[] { ("s1_scent_plain", 0f), ("s2_scent_peak", pulse.Peak), ("s3_scent_full", 1f) })
            {
                log.AppendLine(CheckRoom.Shoot(Path.Combine(dir, name + ".png"), h =>
                {
                    h.NeedHaze();
                    h.SetHaze(amount);
                    h.SetSubtitle(line, SubtitleKind.Line, true);
                }));
            }
        }
    }
}
