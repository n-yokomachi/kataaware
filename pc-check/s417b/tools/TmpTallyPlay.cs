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
            EditorSceneManager.OpenScene("Assets/Scenes/Dive.unity", OpenSceneMode.Single);
            Debug.Log("TmpTallyPlay: 再生へ入る。出力は " + dir);
            EditorApplication.EnterPlaymode();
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
