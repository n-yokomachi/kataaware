using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 姿勢ごとに焼いた形を、間を不揃いに差し替える（村の猫の首、草を食む羊）。
    /// 続けて同じ形は選ばない。最初の形（頭の poses）へは戻りやすくする
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public sealed class PoseSwap : MonoBehaviour
    {
        [Tooltip("姿勢ごとの形。頭がふだんの姿勢")]
        [SerializeField] Mesh[] poses = new Mesh[0];
        [Tooltip("一つの姿勢でいる秒の、短い方と長い方")]
        [SerializeField] Vector2 hold = new Vector2(2f, 6f);
        [Tooltip("並びを決める種")]
        [SerializeField] int seed;

        MeshFilter filter;
        System.Random rng;
        float left;
        int now;

        void Awake()
        {
            filter = GetComponent<MeshFilter>();
            rng = new System.Random(seed * 7919 + 17);
            left = Span();
        }

        void Update()
        {
            left -= Time.deltaTime;
            if (left > 0f || poses.Length < 2) return;
            left = Span();
            now = Next(now, poses.Length, rng.NextDouble());
            if (poses[now] != null) filter.sharedMesh = poses[now];
        }

        float Span()
        {
            return Mathf.Lerp(hold.x, hold.y, (float)rng.NextDouble());
        }

        /// <summary>次の姿勢。ふだんの姿勢でなければ半分はそこへ戻り、残りは今と違うどれか</summary>
        public static int Next(int now, int count, double roll)
        {
            if (count < 2) return 0;
            if (now != 0 && roll < 0.5) return 0;
            var r = now != 0 ? (roll - 0.5) * 2.0 : roll;
            var step = 1 + Mathf.Min(count - 2, (int)(r * (count - 1)));
            return (now + step) % count;
        }
    }
}
