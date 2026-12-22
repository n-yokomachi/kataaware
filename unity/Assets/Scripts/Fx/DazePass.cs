using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware
{
    /// <summary>
    /// 眩暈の後処理。眩暈が無い間はパスごと外す。
    /// シェーダーは強さが 0 なら素通しにするが、パスが残っていると画面の写しと描き直しの 2 回分が毎フレーム掛かる。
    /// 強さは <see cref="DazeVolume"/> がグローバルの値で入れる
    /// </summary>
    public sealed class DazePass : FullScreenPassRendererFeature
    {
        static readonly int BlurId = Shader.PropertyToID("_DazeBlur");
        static readonly int WobbleId = Shader.PropertyToID("_DazeWobble");

        public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
        {
            if (Shader.GetGlobalFloat(BlurId) <= 0f && Shader.GetGlobalFloat(WobbleId) <= 0f) return;
            base.AddRenderPasses(renderer, ref renderingData);
        }
    }
}
