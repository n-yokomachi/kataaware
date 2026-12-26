using System;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 使い捨て。場面2を再生して、通りの看板を読んだ時の絵を撮る。音は消す。コミットしない。
    /// clone した先では路地裏のメッシュが無いので、組み直した写しをリポジトリに入らないフォルダへ作って、それを再生する。リポジトリのシーンは保存しない
    /// </summary>
    public static class TmpAlleyPlay
    {
        const string Out = "TmpAlleyPlay.out";
        const string Scene = "Assets/Scenes/Alley.unity";
        /// <summary>場面の名前を変えないように、ファイルの名前は同じにする</summary>
        const string Copy = "Assets/Models/generated/alley/Alley.unity";

        public static void Go()
        {
            var dir = Path.Combine(Path.GetTempPath(), "TmpAlleyPlay");
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i + 1 < args.Length; i++)
                if (args[i] == "-shots") dir = args[i + 1];
            Directory.CreateDirectory(dir);
            EditorUtility.audioMasterMute = true;
            if (Stale())
            {
                var began = DateTime.UtcNow;
                var scene = EditorSceneManager.OpenScene(Scene, OpenSceneMode.Single);
                BuildAlley.BuildMenu();
                if (!EditorSceneManager.SaveScene(scene, Copy, true)) throw new InvalidOperationException("路地裏の写しを保存できない");
                File.SetLastWriteTimeUtc(Copy, DateTime.UtcNow);
                Debug.Log("TmpAlleyPlay: 路地裏を組み直して写しを作った。" + (DateTime.UtcNow - began).TotalSeconds.ToString("0") + " 秒");
            }
            else Debug.Log("TmpAlleyPlay: 前に作った写しを使う");
            SessionState.SetString(Out, dir);
            EditorSceneManager.OpenScene(Copy, OpenSceneMode.Single);
            Debug.Log("TmpAlleyPlay: 再生へ入る。出力は " + dir);
            EditorApplication.EnterPlaymode();
        }

        /// <summary>写しが無いか、元のシーンか組み立てのコードが写しより新しいか</summary>
        static bool Stale()
        {
            if (!File.Exists(Copy)) return true;
            var made = File.GetLastWriteTimeUtc(Copy);
            if (File.GetLastWriteTimeUtc(Scene) > made) return true;
            foreach (var code in Directory.GetFiles("Assets/Editor", "BuildAlley*.cs"))
                if (File.GetLastWriteTimeUtc(code) > made) return true;
            return false;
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
            TmpAlleyRunner.Blend = (scene, rt, w, h) =>
            {
                var ui = ConsoleShot.Read(rt);
                try { return ConsoleShot.Blend(scene, ui, w, h); }
                finally { UnityEngine.Object.DestroyImmediate(ui); }
            };
            TmpAlleyRunner.Launch(dir);
        }
    }
}
