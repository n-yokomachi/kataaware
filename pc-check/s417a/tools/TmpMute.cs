using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>使い捨て。PCで走らせる間はエディタの音を消す。コミットしない</summary>
    static class TmpMute
    {
        [InitializeOnLoadMethod]
        static void Mute()
        {
            EditorUtility.audioMasterMute = true;
            Debug.Log("TmpMute: audioMasterMute=" + EditorUtility.audioMasterMute);
        }
    }
}
