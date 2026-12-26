using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 一人称の煙草だけを、保存してある三つの場面（場面 5 の Rest、場面 7 の Notice、場面 8 の Drive）で作り直して保存する。
    /// 煙草の形や色を変えるたびに場面を丸ごと組み直さずに済ませる。挟む所のアセットは先に「HalfAware/Build the smoking arm」で書き直す
    /// </summary>
    public static class BuildHandCigarettes
    {
        [MenuItem("HalfAware/Build the hand cigarettes")]
        public static void Menu()
        {
            var log = new StringBuilder();
            Build(log);
            Debug.Log(log.ToString());
        }

        /// <summary>三つの場面の煙草を作り直して保存する。開いていた場面へ戻す。どれかを作れなければ false</summary>
        public static bool Build(StringBuilder log)
        {
            if (EditorApplication.isPlaying) { log.AppendLine("再生中は書かない"); return false; }
            var active = EditorSceneManager.GetActiveScene();
            if (active.isDirty) { log.AppendLine("開いているシーンに未保存の変更がある: " + active.path); return false; }
            var back = active.path;
            try
            {
                return Hand<RestDirector>(BuildRest.ScenePath, log) & Hand<NoticeDirector>(BuildNotice.ScenePath, log) & Lips(log);
            }
            finally
            {
                if (!string.IsNullOrEmpty(back)) EditorSceneManager.OpenScene(back, OpenSceneMode.Single);
            }
        }

        /// <summary>指に挟んだ煙草を作り直し、演出 T へ繋ぐ</summary>
        static bool Hand<T>(string path, StringBuilder log) where T : Component
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var director = Object.FindFirstObjectByType<T>(FindObjectsInactive.Include);
            var flow = Object.FindFirstObjectByType<SceneFlow>(FindObjectsInactive.Include);
            var pose = flow != null && flow.Player != null ? flow.Player.GetComponentInChildren<SeatedPose>(true) : null;
            var held = director != null && pose != null ? HandCigarette.Build(pose.transform) : null;
            if (held == null) { log.AppendLine("手の煙草を作れない: " + path); return false; }
            var so = new SerializedObject(director);
            so.FindProperty("heldCigarette").objectReferenceValue = held;
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save(scene, log);
        }

        /// <summary>くわえた煙草を作り直し、場面 8 の進行へ繋ぐ</summary>
        static bool Lips(StringBuilder log)
        {
            var scene = EditorSceneManager.OpenScene(BuildDrive.ScenePath, OpenSceneMode.Single);
            var old = Object.FindFirstObjectByType<LipCigarette>(FindObjectsInactive.Include);
            var director = Object.FindFirstObjectByType<DriveDirector>(FindObjectsInactive.Include);
            if (old == null || director == null) { log.AppendLine("くわえた煙草が無い: " + BuildDrive.ScenePath); return false; }
            var so = new SerializedObject(director);
            so.FindProperty("lips").objectReferenceValue = BuildDrive.LipSmoke(old.transform.parent);
            so.ApplyModifiedPropertiesWithoutUndo();
            return Save(scene, log);
        }

        static bool Save(UnityEngine.SceneManagement.Scene scene, StringBuilder log)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            var saved = EditorSceneManager.SaveScene(scene);
            log.AppendLine((saved ? "保存した " : "保存できない ") + scene.path);
            return saved;
        }
    }
}
