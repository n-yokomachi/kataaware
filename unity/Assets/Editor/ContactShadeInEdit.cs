using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 再生していない時も、開いたシーンに合わせて接地の影の濃さ（<see cref="ContactShade"/>）を替える。
    /// 組み立ての後に撮る絵（タイトルの背景、場面 10 のコマ）と再生した時の画面を揃えるため。
    /// 顔に寄って撮る時は、再生中と同じ割合で影を薄める。撮る道具の側で値を書かなくてよい
    /// </summary>
    [InitializeOnLoad]
    static class ContactShadeInEdit
    {
        static readonly List<Transform> heads = new List<Transform>();
        /// <summary>撮る前の濃さ。撮っていない時は負</summary>
        static float kept = -1f;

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
            RenderPipelineManager.beginCameraRendering += (context, cam) => Thin(cam);
            RenderPipelineManager.endCameraRendering += (context, cam) => Restore();
        }

        /// <summary>カメラ cam に寄って写る顔があれば、撮る間だけ影を薄める</summary>
        static void Thin(Camera cam)
        {
            Restore();
            if (EditorApplication.isPlayingOrWillChangePlaymode || cam.cameraType != CameraType.Game) return;
            var amount = ContactShade.Read();
            if (amount <= 0f) return;
            ContactShade.FindHeads(heads);
            var share = 0f;
            foreach (var head in heads) share = Mathf.Max(share, ContactShade.Share(cam, head));
            var left = ContactShade.Near(share);
            if (left >= 1f) return;
            kept = amount;
            ContactShade.Put(amount * left);
        }

        static void Restore()
        {
            if (kept < 0f) return;
            ContactShade.Put(kept);
            kept = -1f;
        }
    }
}
