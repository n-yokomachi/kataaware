using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// ゲームの見え方で前もって撮った絵（320×180）を、3D の絵の上・粗い画面（HUD）の下に重ねる。濃さを決められる。
    /// 二枚持ち、絵から絵へ移す間は両方を重ねる。最近傍で引き伸ばし、縦横比が違う画面でははみ出す側を切る。
    /// エディタで再生せずに撮る時は Canvas を作らず、出している絵と濃さだけを持つ（撮る道具が読んで重ねる）
    /// </summary>
    public sealed class PictureVeil
    {
        readonly GameObject root;
        readonly RawImage[] layers = new RawImage[Layers];
        readonly Texture[] shots = new Texture[Layers];
        readonly float[] alphas = new float[Layers];

        /// <summary>重ねる絵の数</summary>
        public const int Layers = 2;

        /// <summary>層 layer に出している絵。無ければ null</summary>
        public Texture ShotOf(int layer) { return shots[layer]; }

        /// <summary>層 layer の絵の濃さ</summary>
        public float AlphaOf(int layer) { return alphas[layer]; }

        public PictureVeil(string name, Scene scene)
        {
            if (!Application.isPlaying) return;
            root = new GameObject(name, typeof(RectTransform), typeof(Canvas));
            if (root.scene != scene) SceneManager.MoveGameObjectToScene(root, scene);
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = UiLens.ShowOrder - 1;
            for (var i = 0; i < layers.Length; i++)
            {
                var pic = new GameObject("Picture" + i, typeof(RectTransform), typeof(RawImage), typeof(AspectRatioFitter));
                pic.transform.SetParent(root.transform, false);
                var rect = (RectTransform)pic.transform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = Vector2.zero;
                rect.offsetMax = Vector2.zero;
                layers[i] = pic.GetComponent<RawImage>();
                layers[i].raycastTarget = false;
                var fit = pic.GetComponent<AspectRatioFitter>();
                fit.aspectRatio = 16f / 9f;
                fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            }
            Clear();
        }

        /// <summary>層 layer（0 が下、1 が上）に絵 shot を濃さ alpha で出す。null か 0 で伏せる</summary>
        public void Show(int layer, Texture shot, float alpha)
        {
            var on = shot != null && alpha > 0f;
            shots[layer] = on ? shot : null;
            alphas[layer] = on ? Mathf.Clamp01(alpha) : 0f;
            if (root == null) return;
            layers[layer].enabled = on;
            if (on)
            {
                layers[layer].texture = shot;
                layers[layer].color = new Color(1f, 1f, 1f, alphas[layer]);
            }
            root.SetActive(layers[0].enabled || layers[1].enabled);
        }

        public void Clear()
        {
            Show(0, null, 0f);
            Show(1, null, 0f);
        }

        public void Dispose()
        {
            if (root != null) Object.Destroy(root);
        }
    }
}
