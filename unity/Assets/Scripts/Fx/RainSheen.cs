using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 雨の景色のあいだだけ、車の塗装の艶を上げる。
    ///
    /// 雨の道具（Rain）に付ける。出し入れは DriveDirector がするので、出ているあいだだけ濡れる。
    /// 塗装のマテリアルはほかの景色とガレージでも使うので、マテリアルは書き換えずレンダラーごとに上書きする
    /// </summary>
    public sealed class RainSheen : MonoBehaviour
    {
        [Tooltip("濡れる外板")]
        [SerializeField] Renderer[] skins = new Renderer[0];
        [Tooltip("濡れたときの艶")]
        [SerializeField, Range(0f, 1f)] float smooth = 0.74f;

        static readonly int SmoothId = Shader.PropertyToID("_Smoothness");

        void OnEnable()
        {
            var paint = new MaterialPropertyBlock();
            paint.SetFloat(SmoothId, smooth);
            foreach (var r in skins) if (r != null) r.SetPropertyBlock(paint);
        }

        void OnDisable()
        {
            foreach (var r in skins) if (r != null) r.SetPropertyBlock(null);
        }
    }
}
