using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。場面4を再生して、板と右上の行と窓と眩暈の絵を撮る。音は消す。コミットしない</summary>
    public static class TmpTallyPlay
    {
        const string Out = "TmpTallyPlay.out";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpTallyPlay");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            var mode = "tour";
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-mode") mode = args[i + 1];
            SessionState.SetString(Out + ".mode", mode);
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            SessionState.SetString(Out, dir);
            var scene = EditorSceneManager.OpenScene("Assets/Scenes/Dive.unity", OpenSceneMode.Single);
            if (mode == "flowk") Leavers(scene);
            Debug.Log("TmpTallyPlay: 再生へ入る。出力は " + dir);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>
        /// 出ていく人の振り返りの部品（LooksBack）がシーンに無ければ、ビルダーの Leavers で入れる。シーンは保存しない。
        /// 再生は開いているシーンから始まるので、入れた部品はその再生の間だけ有る
        /// </summary>
        static void Leavers(UnityEngine.SceneManagement.Scene scene)
        {
            Transform takes = null;
            foreach (var root in scene.GetRootGameObjects())
            {
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                    if (t.name == "Takes") { takes = t; break; }
                if (takes != null) break;
            }
            if (takes == null) { Debug.Log("TmpTallyPlay: !! Takes が無い"); return; }
            var had = takes.GetComponentsInChildren<LooksBack>(true).Length;
            if (had > 0) { Debug.Log("TmpTallyPlay: 振り返りの部品はシーンにもう有る: " + had); return; }
            try
            {
                var m = typeof(BuildDive).GetMethod("Leavers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
                m.Invoke(null, new object[] { takes });
                var all = takes.GetComponentsInChildren<LooksBack>(true);
                var names = "";
                foreach (var b in all) names += " " + b.transform.parent.name + "/" + b.name;
                Debug.Log("TmpTallyPlay: 振り返りの部品をシーンへ入れた（保存しない）: " + all.Length + names);
            }
            catch (Exception e) { Debug.Log("TmpTallyPlay: !! 振り返りの部品を入れられない: " + e); }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            var dir = SessionState.GetString(Out, "");
            if (dir == "") return;
            SessionState.EraseString(Out);
            EditorUtility.audioMasterMute = true;
            SaveStore.Box = new MemoryBox();
            GameSettings.Box = new MemoryBox();
            // 場面3のリストで選んだ相手。tour はメイ（0）、lee はリー（7）、lurch はエミリー（4）
            var mode = SessionState.GetString(Out + ".mode", "tour");
            TmpTallyRunner.Short = mode == "flowk";
            TmpTallyRunner.Comers = mode == "flowa";
            if (mode == "flowk" || mode == "flowa") mode = "flow";
            TmpTallyRunner.Mode = mode;
            DiveHandoff.First = mode == "lee" ? 7 : mode == "lurch" ? 4 : 0;
            TmpTallyRunner.Blend = (scene, rt, w, h) =>
            {
                var ui = ConsoleShot.Read(rt);
                try { return ConsoleShot.Blend(scene, ui, w, h); }
                finally { UnityEngine.Object.DestroyImmediate(ui); }
            };
            TmpTallyRunner.Launch(dir);
        }
    }
}
