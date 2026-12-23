using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>場面の根の物に <see cref="ShadowReach"/> を付ける。組み立てから呼ぶ</summary>
    public static class ShadowReachKit
    {
        public static void Give(GameObject to, float metres, int steps)
        {
            var reach = to.GetComponent<ShadowReach>();
            if (reach == null) reach = to.AddComponent<ShadowReach>();
            var so = new SerializedObject(reach);
            so.FindProperty("metres").floatValue = metres;
            so.FindProperty("steps").intValue = steps;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(reach);
        }
    }
}
