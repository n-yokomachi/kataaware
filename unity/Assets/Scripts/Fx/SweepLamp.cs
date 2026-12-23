using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 走る車を照らす道の灯り。街灯・看板・対向車の前照灯の、光の出る所に置く。
    ///
    /// 自分では何も照らさない。沿道の区切りと一緒に流れて、位置と色を <see cref="LampSweep"/> へ渡す。
    /// 向きのある灯り（<see cref="lobe"/> が 0 より大きい物）は、置いた物の +z へ光を出す
    /// </summary>
    public sealed class SweepLamp : MonoBehaviour
    {
        [Tooltip("車を照らす影つきの灯りの番号。同じ番号の灯りの中で、一番強く届く一つだけが車を照らす")]
        public int lane;
        [Tooltip("灯りの色")]
        public Color hue = Color.white;
        [Tooltip("強さ。車までの距離の二乗で弱まる")]
        public float power = 40f;
        [Tooltip("届く前後の距離。m。灯りの間隔の半分より少し長く取る")]
        public float reach = 20f;
        [Tooltip("向きの細さ。0 で全方向")]
        public float lobe;
    }
}
