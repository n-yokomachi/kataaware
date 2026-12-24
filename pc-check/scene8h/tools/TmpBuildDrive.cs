using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。場面8のシーンを組み直して保存する。確認の間だけ使い、シーンはコミットしない</summary>
    public static class TmpBuildDrive
    {
        public static void Go()
        {
            EditorUtility.audioMasterMute = true;
            EditorSceneManager.OpenScene("Assets/Scenes/Drive.unity", OpenSceneMode.Single);
            BuildDrive.BuildMenu();
            var scene = EditorSceneManager.GetActiveScene();
            var saved = EditorSceneManager.SaveScene(scene);
            var director = Object.FindFirstObjectByType<DriveDirector>(FindObjectsInactive.Include);
            var report = "director なし";
            if (director != null)
            {
                var so = new SerializedObject(director);
                var mark = so.FindProperty("landmark");
                var held = mark != null ? mark.objectReferenceValue as GameObject : null;
                report = "landmark " + (held != null ? held.name + " 区切り " + held.transform.parent.name + " 子 " + held.transform.childCount + " 出ている " + held.activeSelf : "なし")
                    + " crofts " + so.FindProperty("crofts").arraySize
                    + " napSlow " + so.FindProperty("napSlow").floatValue + " napDoze " + so.FindProperty("napDoze").floatValue;
            }
            Debug.Log("TmpBuildDrive: 保存 " + saved + " " + scene.path + " " + report);
            EditorApplication.Exit(saved && director != null ? 0 : 4);
        }
    }
}
