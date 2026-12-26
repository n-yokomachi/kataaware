using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。場面5を再生して、煙草を吸っている間の絵を撮る。場面4でいちばん深く渡ってきた時の眩暈で始める。音は消す。コミットしない</summary>
    public static class TmpRestPlay
    {
        const string Out = "TmpRestPlay.out";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpRestPlay");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            SessionState.SetString(Out, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Rest.unity", OpenSceneMode.Single);
            Debug.Log("TmpRestPlay: 再生へ入る。出力は " + dir);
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
            DiveHandoff.FromDive = true;
            DiveHandoff.Hops = RestDirector.DeepSpan;
            TmpRestRunner.Blend = (scene, rt, w, h) =>
            {
                var ui = ConsoleShot.Read(rt);
                try { return ConsoleShot.Blend(scene, ui, w, h); }
                finally { UnityEngine.Object.DestroyImmediate(ui); }
            };
            TmpRestRunner.Launch(dir);
        }
    }
}
