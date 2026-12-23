using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 再生していない時も、開いたシーンに合わせて接地の影の濃さ（<see cref="ContactShade"/>）を替える。
    /// 組み立ての後に撮る絵（タイトルの背景、場面 10 のコマ）と再生した時の画面を揃えるため
    /// </summary>
    [InitializeOnLoad]
    static class ContactShadeInEdit
    {
        static ContactShadeInEdit()
        {
            EditorSceneManager.sceneOpened += (scene, mode) =>
            {
                if (mode == OpenSceneMode.Single && !EditorApplication.isPlayingOrWillChangePlaymode) ContactShade.Put(ContactShade.Of(scene.name));
            };
            EditorApplication.delayCall += () =>
            {
                if (!EditorApplication.isPlayingOrWillChangePlaymode) ContactShade.Put(ContactShade.Of(SceneManager.GetActiveScene().name));
            };
        }
    }
}
