using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。場面8を再生して夜の高速から村へ着くまでを自動で通す。音は消す。コミットしない</summary>
    public static class TmpDrivePlay
    {
        const string Out = "TmpDrivePlay.out";
        const string Late = "TmpDrivePlay.late";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpDrivePlay");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            SessionState.SetBool(Late, Array.IndexOf(args, "-late") >= 0);
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            SessionState.SetString(Out, dir);
            EditorSceneManager.OpenScene("Assets/Scenes/Drive.unity", OpenSceneMode.Single);
            Debug.Log("TmpDrivePlay: 再生へ入る。出力は " + dir);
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
            TmpDriveRunner.Launch(dir, SessionState.GetBool(Late, false));
        }
    }
}
