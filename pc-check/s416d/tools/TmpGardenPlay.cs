using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。場面6を再生して、目の回り方と口元へ寄る画角と右上の行とピンの絵を撮る。音は消す。コミットしない</summary>
    public static class TmpGardenPlay
    {
        const string Out = "TmpGardenPlay.out";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpGardenPlay");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            SessionState.SetString(Out, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Village.unity", OpenSceneMode.Single);
            Debug.Log("TmpGardenPlay: 再生へ入る。出力は " + dir);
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
            GardenHandoff.Pending = true;
            TmpGardenRunner.Blend = (scene, rt, w, h) =>
            {
                var ui = ConsoleShot.Read(rt);
                try { return ConsoleShot.Blend(scene, ui, w, h); }
                finally { UnityEngine.Object.DestroyImmediate(ui); }
            };
            TmpGardenRunner.Launch(dir);
        }
    }
}
