using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 近くの灯りだけを点ける。店の窓と自動販売機の前の、届く距離の短い灯りに使う（場面 2 の通り、場面 8 の市街）。
    ///
    /// URP が一度に扱える灯りは 64 までで、越えた分は黙って消える。街灯や看板と違って
    /// 足元の数メートルしか照らさない灯りは、離れれば画面で読めないので、遠い物から弱めて消す。
    ///
    /// 同時に点ける数にも上限を付ける（most）。店の並ぶ所では、距離だけで選ぶと街灯と看板を合わせて 64 を越える
    /// </summary>
    public sealed class NearLights : MonoBehaviour
    {
        [SerializeField] Light[] lamps = new Light[0];
        [Tooltip("それぞれの、近くで見るときの強さ")]
        [SerializeField] float[] power = new float[0];
        [Tooltip("ここまでは弱めない（m）")]
        [SerializeField] float full = 20f;
        [Tooltip("ここで消す（m）")]
        [SerializeField] float gone = 28f;
        [Tooltip("同時に点ける数の上限。近い物から数える。0 なら数えない")]
        [SerializeField] int most;
        [Tooltip("場面の平行光。白い絵を掛けたままにする")]
        [SerializeField] Light sky;

        /// <summary>上限から外れる手前で弱める幅（m）。近くの灯りと入れ替わる時に急に消えない</summary>
        const float Yield = 3f;

        Transform eye;
        float[] away = new float[0];
        float[] order = new float[0];

        /// <summary>
        /// 店の光は窓の形の絵（Cookie）を掛けてある。画面に Cookie の付いた灯りが一つも無くなると、
        /// 場面のマテリアルが全部、別のシェーダーの組に切り替わって画面が止まる。平行光にも白い絵を掛け、組を一つに保つ
        /// </summary>
        void OnEnable()
        {
            if (sky != null && sky.cookie == null) sky.cookie = Texture2D.whiteTexture;
        }

        void LateUpdate()
        {
            if (eye == null)
            {
                if (Camera.main == null) return;
                eye = Camera.main.transform;
            }
            Tick(eye.position);
        }

        /// <summary>
        /// 受け持つ灯りを渡す。いまの強さを、近くで見るときの強さとして覚える。組み立てから呼ぶ。
        /// 灯りは消した形で預かり、再生の最初のフレームで近い物だけを点ける
        /// </summary>
        public void Take(Light[] lights, float whole, float none, Light steady = null, int cap = 0)
        {
            sky = steady;
            lamps = lights;
            power = new float[lights.Length];
            for (var i = 0; i < lights.Length; i++)
            {
                power[i] = lights[i].intensity;
                lights[i].enabled = false;
            }
            full = whole;
            gone = none;
            most = cap;
        }

        /// <summary>at から見るときの強さにする。撮影もここを呼ぶ</summary>
        public void Tick(Vector3 at)
        {
            if (away.Length != lamps.Length)
            {
                away = new float[lamps.Length];
                order = new float[lamps.Length];
            }
            for (var i = 0; i < lamps.Length; i++)
                order[i] = away[i] = lamps[i] != null ? Vector3.Distance(lamps[i].transform.position, at) : float.MaxValue;
            // 上限の次に近い灯りまでの距離。ここへ近づくほど弱める
            var next = float.MaxValue;
            if (most > 0 && most < order.Length)
            {
                System.Array.Sort(order);
                next = order[most];
            }
            for (var i = 0; i < lamps.Length && i < power.Length; i++)
            {
                var l = lamps[i];
                if (l == null) continue;
                var k = Share(away[i], full, gone) * Mathf.Clamp01((next - away[i]) / Yield);
                if (l.enabled != k > 0f) l.enabled = k > 0f;
                if (k > 0f) l.intensity = power[i] * k;
            }
        }

        /// <summary>距離 d の灯りの強さの割合。full までは 1、gone で 0</summary>
        public static float Share(float d, float full, float gone)
        {
            return Mathf.Clamp01((gone - d) / Mathf.Max(gone - full, 1e-3f));
        }
    }
}
