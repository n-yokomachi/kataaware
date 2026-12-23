using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HalfAware
{
    /// <summary>
    /// 3D の画素の粗さを、画面の大きさに関わらず揃える。
    ///
    /// 画面の 1/3 で描く決め打ちだと、小さい窓では縦 180 画素、4K では 720 画素になり、同じ場面が別の絵に見える。重さも窓の大きさで変わる。
    /// そこで、縦の画素の数が <see cref="Rows"/> に一番近くなる整数 N を画面の高さから選び、画面の 1/N で描いて最近傍で N 倍に拡げる。
    /// ブラウザではテンプレート（<c>WebGLTemplates/HalfAware/index.html</c>）が、割り切れる大きさにキャンバスを合わせる。
    ///
    /// 値はパイプラインのアセットの renderScale に入れる。UI を描く間は <see cref="UiLens"/> が 1 に戻し、描き終えたらここの値へ戻す。
    /// エディタで撮る道具は再生していないので、アセットに書いた 1/3（960×540 で 320×180）のまま変わらない
    /// </summary>
    [DefaultExecutionOrder(9000)]
    public sealed class PixelGrid : MonoBehaviour
    {
        /// <summary>3D の縦の画素の数の狙い。テンプレートの ROWS と揃える</summary>
        public const int Rows = 216;

        /// <summary>縦の画素の数の下限と上限。この間で割り切れる N を選ぶ</summary>
        public const int FewestRows = 180;
        public const int MostRows = 234;

        /// <summary>N の上限。URP の renderScale は 0.1 より小さくならない</summary>
        public const int Coarsest = 10;

        static PixelGrid instance;

        float original = -1f;
        int width;
        int height;

        /// <summary>いまの N。まだ決めていなければ 0</summary>
        public static int Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            Current = 0;
            if (instance != null) return;
            var go = new GameObject("PixelGrid");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<PixelGrid>();
            instance.Fit();
        }

        /// <summary>
        /// 画面の大きさから N を選ぶ。縦も横も割り切れて縦の画素が範囲に入る N のうち、<see cref="Rows"/> に一番近い物。
        /// 無ければ（エディタのゲームビューや、大きさを決められない画面）、割り切れなくても一番近い物
        /// </summary>
        public static int Pick(int width, int height)
        {
            var best = 0;
            var off = int.MaxValue;
            for (var n = 1; n <= Coarsest; n++)
            {
                if (height % n != 0 || width % n != 0) continue;
                var rows = height / n;
                if (rows < FewestRows || (rows > MostRows && n < Coarsest)) continue;
                var far = Mathf.Abs(rows - Rows);
                if (far >= off) continue;
                off = far;
                best = n;
            }
            return best > 0 ? best : Mathf.Clamp(Mathf.RoundToInt(height / (float)Rows), 1, Coarsest);
        }

        /// <summary>N から renderScale。URP は端数を切り捨てるので、割り切れる大きさで 1 画素欠けないようにわずかに大きくする</summary>
        public static float ScaleOf(int n)
        {
            return Mathf.Min(1f, 1f / n + 0.00001f);
        }

        void Fit()
        {
            if (Screen.width == width && Screen.height == height) return;
            var asset = UniversalRenderPipeline.asset;
            if (asset == null || Screen.width <= 0 || Screen.height <= 0) return;
            width = Screen.width;
            height = Screen.height;
            if (original < 0f) original = asset.renderScale;
            Current = Pick(width, height);
            asset.renderScale = ScaleOf(Current);
        }

        void LateUpdate()
        {
            Fit();
        }

        /// <summary>アセットの値は再生を抜けても残るので、元へ戻す</summary>
        void OnDestroy()
        {
            if (instance == this) instance = null;
            var asset = UniversalRenderPipeline.asset;
            if (original >= 0f && asset != null) asset.renderScale = original;
        }
    }
}
