using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 眩暈の強さをシーンに置く。SceneFlow が Hold と Decay を呼び、毎フレーム シェーダのグローバル変数へ入れる。
    /// SceneFlow より後に Update が走るよう実行順を後ろに置く
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class DazeVolume : MonoBehaviour
    {
        static readonly int BlurId = Shader.PropertyToID("_DazeBlur");
        static readonly int WobbleId = Shader.PropertyToID("_DazeWobble");
        static readonly int FocusId = Shader.PropertyToID("_DazeFocus");
        static readonly int ClearId = Shader.PropertyToID("_DazeFocusClear");

        readonly Daze daze = new Daze();

        /// <summary>ぼかしと二重像を薄める円。xy は真ん中、zw は半径。どれも画面の割合（左下が 0）</summary>
        Vector4 focus;
        /// <summary>円の内で薄める割合。0 で円なし、1 で円の内は素のまま</summary>
        float clear;

        public float Blur => daze.Blur;
        public float Wobble => daze.Wobble;
        public bool IsClear => daze.IsClear;

        public void Hold(float blur, float wobble) => daze.Hold(blur, wobble);

        public void Decay(float blur, float wobble, float seconds) => daze.Decay(blur, wobble, seconds);

        public void Ease(float blur, float wobble, float seconds) => daze.Ease(blur, wobble, seconds);

        public void Clear() => daze.Clear();

        /// <summary>
        /// 画面の上の円の内だけ、ぼかしと二重像を薄める。円の外と画面の漂いは変えない。
        /// at は円の真ん中（画面の割合。左下が 0）、radius は円の横と縦の半径（どちらも画面の高さを 1 とした長さ）、aspect は画面の横÷縦、
        /// amount は円の内で薄める割合（0 で円なし、1 で円の内は素のまま）。薄めた分は半径の 2 倍の所で元の濃さへ戻る
        /// </summary>
        public void Focus(Vector2 at, Vector2 radius, float aspect, float amount)
        {
            focus = new Vector4(at.x, at.y, radius.x / Mathf.Max(0.01f, aspect), radius.y);
            clear = Mathf.Clamp01(amount);
        }

        /// <summary>円を消す。場面を抜ける時に呼ぶ</summary>
        public void Unfocus()
        {
            clear = 0f;
            Shader.SetGlobalFloat(ClearId, 0f);
        }

        /// <summary>
        /// 目から far m 先にある半径 radius m の球が、縦の画角 fov 度の画面の上で占める半径。画面の高さを 1 とした長さ
        /// </summary>
        public static float Apparent(float radius, float far, float fov)
        {
            var tall = 2f * Mathf.Max(0.05f, far) * Mathf.Tan(Mathf.Clamp(fov, 1f, 179f) * 0.5f * Mathf.Deg2Rad);
            return radius / tall;
        }

        void OnEnable() => Push();

        /// <summary>グローバル変数は再生を抜けても残るので、消えるときに 0 へ戻す。戻さないとシーンビューが眩暈のままになる</summary>
        void OnDisable()
        {
            Shader.SetGlobalFloat(BlurId, 0f);
            Shader.SetGlobalFloat(WobbleId, 0f);
            Shader.SetGlobalFloat(ClearId, 0f);
        }

        void Update()
        {
            daze.Tick(Time.deltaTime);
            Push();
        }

        void Push()
        {
            Shader.SetGlobalFloat(BlurId, daze.Blur);
            Shader.SetGlobalFloat(WobbleId, daze.Wobble);
            Shader.SetGlobalVector(FocusId, focus);
            Shader.SetGlobalFloat(ClearId, clear);
        }
    }
}
