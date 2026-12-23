using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 雨の景色のあいだだけ、車の塗装の艶を上げる。
    ///
    /// 雨の道具（Rain）に付ける。出し入れは DriveDirector がするので、出ているあいだだけ濡れる。
    /// 塗装のマテリアルはほかの景色とガレージでも使うので、マテリアルは書き換えずレンダラーごとに上書きする。
    ///
    /// 濡れているあいだは、外板に月明かりを当てない。艶を上げた塗装に月が映ると、ボンネットの決まった所に
    /// 青紫の縦の筋が出続け、流れていく街灯の映り込みの中でそこだけ止まって見える
    /// </summary>
    public sealed class RainSheen : MonoBehaviour
    {
        [Tooltip("濡れる外板")]
        [SerializeField] Renderer[] skins = new Renderer[0];
        [Tooltip("濡れたときの艶")]
        [SerializeField, Range(0f, 1f)] float smooth = 0.74f;

        /// <summary>月明かりが照らす Rendering Layer（既定の 0 番）</summary>
        const uint Moonlit = 1u;

        static readonly int SmoothId = Shader.PropertyToID("_Smoothness");

        void OnEnable()
        {
            var paint = new MaterialPropertyBlock();
            paint.SetFloat(SmoothId, smooth);
            foreach (var r in skins)
            {
                if (r == null) continue;
                r.SetPropertyBlock(paint);
                r.renderingLayerMask &= ~Moonlit;
            }
        }

        void OnDisable()
        {
            foreach (var r in skins)
            {
                if (r == null) continue;
                r.SetPropertyBlock(null);
                r.renderingLayerMask |= Moonlit;
            }
        }
    }
}
