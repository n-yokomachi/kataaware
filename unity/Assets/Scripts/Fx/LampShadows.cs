using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 目の前の街灯にだけ影を落とさせる（場面 2 の通りと市）。
    ///
    /// 灯りは通りと市で 30 近くあり、全部に影の絵を描かせると重い。人の足元の影が読めるのは
    /// 目の前の数メートルだけなので、見ている先に近い順に <see cref="most"/> 個だけ影を持たせる。
    ///
    /// **影は薄い所から始める。** 近い順が入れ替わるときに影が急に出ると、人の足元で影が跳ねる。
    /// 次点の灯りとの距離の差で濃さを決めるので、入れ替わる瞬間の濃さはどちらも 0 になる
    /// </summary>
    public sealed class LampShadows : MonoBehaviour
    {
        [Tooltip("影を持てる灯り。下へ向けたスポットライト")]
        [SerializeField] Light[] lamps = new Light[0];
        [Tooltip("同時に影を持つ灯りの数")]
        [SerializeField] int most = 3;
        [Tooltip("次点の灯りよりこれだけ近ければ、影がいちばん濃くなる（m）")]
        [SerializeField] float fade = 3f;
        [Tooltip("これより遠い灯りには影を持たせない（m）")]
        [SerializeField] float far = 20f;
        [Tooltip("目からどれだけ先を真ん中にして近さを数えるか（m）")]
        [SerializeField] float ahead = 3.5f;
        [Tooltip("いちばん濃いときの影")]
        [SerializeField, Range(0f, 1f)] float dark = 0.92f;

        float[] near = new float[0];
        Transform eye;

        void LateUpdate()
        {
            if (eye == null)
            {
                if (Camera.main == null) return;
                eye = Camera.main.transform;
            }
            Tick(eye.position, eye.forward);
        }

        /// <summary>at から toward を見ているときの影にする。撮影もここを呼ぶ</summary>
        public void Tick(Vector3 at, Vector3 toward)
        {
            if (near.Length != lamps.Length) near = new float[lamps.Length];
            toward.y = 0f;
            var focus = at + toward.normalized * ahead;
            for (var i = 0; i < lamps.Length; i++)
            {
                if (lamps[i] == null) { near[i] = float.MaxValue; continue; }
                var d = lamps[i].transform.position - focus;
                near[i] = Mathf.Sqrt(d.x * d.x + d.z * d.z);
            }
            var limit = Mathf.Min(far, Nth(near, most));
            for (var i = 0; i < lamps.Length; i++)
            {
                var l = lamps[i];
                if (l == null) continue;
                var k = Strength(near[i], limit, fade);
                var on = k > 0f ? LightShadows.Soft : LightShadows.None;
                if (l.shadows != on) l.shadows = on;
                if (k > 0f) l.shadowStrength = k * dark;
            }
        }

        /// <summary>小さい方から数えて n 番目（0 から）の値。足りなければ無限大</summary>
        public static float Nth(float[] values, int n)
        {
            if (n < 0 || n >= values.Length) return float.MaxValue;
            // 数は 30 ほどで n は 3 なので、並べ替えずに数え上げる
            for (var i = 0; i < values.Length; i++)
            {
                var less = 0;
                var same = 0;
                for (var j = 0; j < values.Length; j++)
                {
                    if (values[j] < values[i]) less++;
                    else if (values[j] == values[i]) same++;
                }
                if (less <= n && n < less + same) return values[i];
            }
            return float.MaxValue;
        }

        /// <summary>距離 d の灯りの影の濃さ。limit（次点の距離）で 0、fade だけ手前で 1</summary>
        public static float Strength(float d, float limit, float fade)
        {
            if (d >= limit) return 0f;
            return Mathf.Clamp01((limit - d) / Mathf.Max(fade, 1e-3f));
        }
    }
}
