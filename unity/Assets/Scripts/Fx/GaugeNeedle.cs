using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 車の計器の針（場面 8 とエンディングの速度計と回転計）。盤の左下が 0 で、右回りに <see cref="Sweep"/> 度で振り切る。
    /// 盤の絵（DriveCarDials.png）の目盛りと揃えてある
    /// </summary>
    public sealed class GaugeNeedle : MonoBehaviour
    {
        /// <summary>0 から振り切るまでの角。度</summary>
        public const float Sweep = 270f;

        /// <summary>速度計が振り切る速さ。m/s。盤は太い目盛り 6 つ分で 120 マイル毎時</summary>
        public const float TopSpeed = 53.6f;

        [Tooltip("0 を指す時の向き")]
        [SerializeField] Quaternion zero = Quaternion.identity;

        /// <summary>今指している所。0 から 1</summary>
        public float Share { get; private set; }

        /// <summary>0 を指す時の向きを渡す。組み立てから呼ぶ</summary>
        public void Rest(Quaternion at, float share)
        {
            zero = at;
            Show(share);
        }

        /// <summary>針を share（0 から 1）の所へ振る</summary>
        public void Show(float share)
        {
            Share = Mathf.Clamp01(share);
            transform.localRotation = zero * Turn(Share);
        }

        /// <summary>速さ（m/s）を速度計の割合にする</summary>
        public static float OfSpeed(float metresPerSecond) { return Mathf.Clamp01(metresPerSecond / TopSpeed); }

        /// <summary>0 を指す向きから share まで回す分。運転席から見て右回り</summary>
        public static Quaternion Turn(float share) { return Quaternion.Euler(0f, 0f, -Sweep * share); }
    }
}
