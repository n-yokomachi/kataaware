using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware
{
    /// <summary>
    /// 日の筋（HalfAware/SunShaft）と埃（HalfAware/SunMotes）を入れた箱。
    ///
    /// 筋は物の手前で止めるために深さの絵を読む。深さの絵はふだん作っていない（毎フレームのコピーが増える）ので、
    /// 箱が出たときにだけ、その場面のカメラへ頼む。頼んだカメラは場面と一緒に消える
    /// </summary>
    public sealed class SunAir : MonoBehaviour
    {
        void OnEnable()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.GetUniversalAdditionalCameraData().requiresDepthTexture = true;
        }
    }
}
