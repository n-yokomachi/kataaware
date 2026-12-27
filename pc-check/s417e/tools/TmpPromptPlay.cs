using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。明るい場面を再生して、案内の字を出したまま見回した絵を撮る。音は消す。コミットしない</summary>
    public static class TmpPromptPlay
    {
        const string Out = "TmpPromptPlay.out";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpPromptPlay");
            var mode = "village";
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
            {
                if (args[i] == "-shots") dir = args[i + 1];
                if (args[i] == "-mode") mode = args[i + 1];
            }
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            SessionState.SetString(Out, dir);
            SessionState.SetString(Out + ".mode", mode);
            EditorSceneManager.OpenScene("Assets/Scenes/" + (mode == "drive" ? "Drive" : "Village") + ".unity", OpenSceneMode.Single);
            Debug.Log("TmpPromptPlay: 再生へ入る。mode " + mode + " 出力は " + dir);
            EditorApplication.EnterPlaymode();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            var dir = SessionState.GetString(Out, "");
            if (dir == "") return;
            SessionState.EraseString(Out);
            var mode = SessionState.GetString(Out + ".mode", "village");
            EditorUtility.audioMasterMute = true;
            SaveStore.Box = new MemoryBox();
            GameSettings.Box = new MemoryBox();
            GardenHandoff.Pending = mode == "garden";
            TmpPromptRunner.Blend = (scene, rt, w, h) =>
            {
                var ui = ConsoleShot.Read(rt);
                try { return ConsoleShot.Blend(scene, ui, w, h); }
                finally { UnityEngine.Object.DestroyImmediate(ui); }
            };
            TmpPromptRunner.Launch(dir, mode);
        }
    }
}
