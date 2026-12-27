using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// ルームミラーと扉の鏡に渡す帯ごとの値だけを、保存してある二つの場面（場面 8 の Drive とエンディング）で書き直して保存する。
    /// 鏡の色や灯りを変えるたびに場面を丸ごと組み直さずに済ませる
    /// </summary>
    public static class BuildRearMirrors
    {
        [MenuItem("HalfAware/Set the rear mirrors")]
        public static void Menu()
        {
            var log = new StringBuilder();
            Build(log);
            Debug.Log(log.ToString());
        }

        /// <summary>二つの場面の鏡の値を書いて保存する。開いていた場面へ戻す。どれかに書けなければ false</summary>
        public static bool Build(StringBuilder log)
        {
            if (EditorApplication.isPlaying) { log.AppendLine("再生中は書かない"); return false; }
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) { log.AppendLine("開いているシーンに未保存の変更がある: " + active.path); return false; }
            var back = active.path;
            try
            {
                return Set(BuildDrive.ScenePath, BuildDrive.RearLamps, log) & Set(BuildEnding.ScenePath, BuildEndingLand.Rear, log);
            }
            finally
            {
                if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            }
        }

        static bool Set(string path, System.Action<Transform> write, StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var face = Object.FindFirstObjectByType<RearGlass>(FindObjectsInactive.Include);
            if (face == null) { log.AppendLine("鏡面が無い: " + path); return false; }
            var car = face.transform;
            while (car.name != "Car" && car.parent != null) car = car.parent;
            write(car);
            EditorSceneManager.MarkSceneDirty(scene);
            var saved = EditorSceneManager.SaveScene(scene);
            log.AppendLine((saved ? "保存した " : "保存できない ") + scene.path);
            return saved;
        }
    }
}
