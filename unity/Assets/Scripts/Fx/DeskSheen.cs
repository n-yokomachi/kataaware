using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 自室の机の黒い石の天板に、点いた画面を映す（HalfAware/DeskSheen）。
    /// 明るさは <see cref="TerminalScreen"/> が画面に合わせて渡す。画面が消えている間は板ごと伏せる
    /// </summary>
    public sealed class DeskSheen : MonoBehaviour
    {
        /// <summary>映せる画面の数。シェーダーの SCREENS と揃える</summary>
        public const int Most = 5;

        [Tooltip("天板のすぐ上に重ねる板")]
        [SerializeField] Renderer top;
        [Tooltip("映す画面の板。前（+z）が画面の奥、上（+y）が画面の上")]
        [SerializeField] Transform[] screens = new Transform[0];

        static readonly int AtId = Shader.PropertyToID("_SheenAt");
        static readonly int RightId = Shader.PropertyToID("_SheenRight");
        static readonly int UpId = Shader.PropertyToID("_SheenUp");
        static readonly int FrontId = Shader.PropertyToID("_SheenFront");
        static readonly int LightId = Shader.PropertyToID("_SheenLight");

        MaterialPropertyBlock block;

        /// <summary>画面の色（リニア）を渡す。黒なら伏せる</summary>
        public void Show(Vector3 light)
        {
            if (top == null) return;
            var on = light.sqrMagnitude > 1e-10f;
            if (top.enabled != on) top.enabled = on;
            if (!on) return;
            if (block == null)
            {
                block = new MaterialPropertyBlock();
                Place();
            }
            block.SetVector(LightId, light);
            top.SetPropertyBlock(block);
        }

        /// <summary>画面の置き場を渡す。モニターは動かないので一度だけ。足りない分は大きさ 0 で、何も映らない</summary>
        void Place()
        {
            var at = new Vector4[Most];
            var right = new Vector4[Most];
            var up = new Vector4[Most];
            var front = new Vector4[Most];
            for (var i = 0; i < Most; i++)
            {
                if (i < screens.Length && screens[i] != null) Lay(screens[i], out at[i], out right[i], out up[i], out front[i]);
            }
            block.SetVectorArray(AtId, at);
            block.SetVectorArray(RightId, right);
            block.SetVectorArray(UpId, up);
            block.SetVectorArray(FrontId, front);
        }

        /// <summary>
        /// 画面の板（1 辺 1 の箱を縮めた物）の表の面。at は面の真ん中、right と up は向きと半分の長さ（w）、front は見る人の側
        /// </summary>
        public static void Lay(Transform screen, out Vector4 at, out Vector4 right, out Vector4 up, out Vector4 front)
        {
            var size = screen.lossyScale;
            front = -screen.forward;
            at = screen.position - screen.forward * (size.z * 0.5f);
            right = screen.right;
            right.w = size.x * 0.5f;
            up = screen.up;
            up.w = size.y * 0.5f;
        }
    }
}
