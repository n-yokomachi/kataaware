using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 電車の窓の外を過ぎる線路脇の灯りが、車内の人と座席を順に照らすところ（場面 4 の電車）。
    ///
    /// 外の景色は絵を送っているだけ（<see cref="WindowStream"/>）で、絵の中の灯りは何も照らさない。
    /// 絵の中の柱の灯りと同じ所に影つきの灯りを一つ重ね、絵と一緒に後ろへ流す。窓の形の光が
    /// 向かいの座席と人の上を通り、窓枠と人の影が車内を横切る。
    ///
    /// 灯りは車両の両脇に同じ間隔で立っている。両側を同時に当てると影が消えるので、一本おきに左右から当てる
    /// </summary>
    public sealed class TrackLamps : MonoBehaviour
    {
        [Tooltip("柱の立つ、近くの層の送り")]
        [SerializeField] WindowStream near;
        [Tooltip("影つきのスポットライト")]
        [SerializeField] Light beam;
        [Tooltip("柱の間隔。近くの層の一周。m")]
        [SerializeField] float period = 24f;
        [Tooltip("一周の中の灯りの位置。m")]
        [SerializeField] float mark = 12.2f;
        [Tooltip("車両の中心から灯りまでの横の距離と、床からの高さ。m")]
        [SerializeField] Vector2 post = new Vector2(4.25f, 2.95f);
        [Tooltip("狙う高さ。座っている人の顔のあたり。m")]
        [SerializeField] float aimHigh = 0.95f;
        [Tooltip("強さ")]
        [SerializeField] float power = 60f;
        [Tooltip("届く前後の距離。m")]
        [SerializeField] float reach = 11f;

        void LateUpdate()
        {
            if (near != null) Show(near.Run);
        }

        /// <summary>送り run（一周を 1 とする）のときの姿にする。撮影もここを呼ぶ</summary>
        public void Show(float run)
        {
            if (beam == null) return;
            int lamp;
            var z = At(run, period, mark, out lamp);
            var side = (lamp & 1) == 0 ? 1f : -1f;
            var strength = power * SweepShare.Fade(z, reach);
            beam.enabled = strength > 0.01f;
            if (!beam.enabled) return;
            var from = new Vector3(side * post.x, post.y, z);
            // 狙う先は灯りより車両の真ん中へ寄せる。真横だけを狙うと、近づいてくる間の斜めの光が入らない
            var to = new Vector3(0f, aimHigh, z * 0.45f);
            beam.transform.localPosition = from;
            beam.transform.localRotation = Quaternion.LookRotation(to - from);
            beam.intensity = strength;
        }

        /// <summary>
        /// 車両の真ん中に一番近い灯りの z（+z が進む向き）と、その灯りの番号。
        /// 絵の横の座標は「-z ÷ 一周 + 送り」なので、一周の中の位置 mark は z = 送り × 一周 - mark に見える
        /// </summary>
        public static float At(float run, float period, float mark, out int lamp)
        {
            var z = run * period - mark;
            lamp = -Mathf.RoundToInt(z / period);
            return z + lamp * period;
        }
    }
}
