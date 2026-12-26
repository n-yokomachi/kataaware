using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// エンディングのクレジットの行の後ろに敷く薄い影。明るい空や麦の前では白い字が景色に溶けて読めない。
    /// 列の全体を濃くする代わりに字のある幅だけを暗くして縁を大きくぼかす。
    ///
    /// 影は最初の行から最後の行までを同じ幅で通した1本の帯にする。行ごとや見出しごとに幅や濃さを変えると
    /// 空の前で字の後ろに浮いた物に見える。帯は中身と一緒に流れるので頭と尻だけが上下に消える。
    /// 縁の消え方はテクスチャで出す。
    /// <see cref="CreditRoll"/> が実行時に中身の下へ作る。シーンのファイルには入れない
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CreditPlate : MaskableGraphic
    {
        /// <summary>いちばん濃い所の濃さ。列の暗がり（<see cref="CreditRoll"/> の shadeAlpha）と重なる所には両方が掛かる</summary>
        const float Depth = 0.5f;
        /// <summary>帯の頭と尻が上下へ消えるまでの長さ。粗い画面の画素。短いと、題の上の明るい空に横の境が見える（48 で見えた）</summary>
        const float Reach = 150f;
        /// <summary>
        /// 帯の左右の縁が消えるまでの長さ。粗い画面の画素。短いと、明るい空の前で列の左に縦の境が見える（180 でも夕暮れの空で見えた）
        /// </summary>
        const float Side = 340f;
        /// <summary>字の左右に取る濃いままの余白。粗い画面の画素</summary>
        const float Pad = 8f;
        const int Wide = 32;

        static Texture2D fall;

        /// <summary>最初の行の頭と最後の行の尻の、中身の頭からの深さ。粗い画面の画素</summary>
        public float Top { get; private set; }
        public float Bottom { get; private set; }
        /// <summary>いちばん広い行の幅の半分。粗い画面の画素</summary>
        public float Half { get; private set; }

        public override Texture mainTexture { get { return Texture(); } }

        /// <summary>content のいちばん下（最初の子）に影を作る</summary>
        public static CreditPlate Under(RectTransform content)
        {
            var go = new GameObject("CreditPlate", typeof(RectTransform), typeof(CanvasRenderer), typeof(CreditPlate)) { hideFlags = HideFlags.DontSave };
            go.layer = content.gameObject.layer;
            go.transform.SetParent(content, false);
            go.transform.SetAsFirstSibling();
            var plate = go.GetComponent<CreditPlate>();
            plate.raycastTarget = false;
            plate.color = new Color(0f, 0f, 0f, Depth);
            HudView.Stretch(plate.rectTransform, 0f);
            return plate;
        }

        /// <summary>帯の頭と尻の深さと字の幅の半分を受け取って描き直す</summary>
        public void Show(float top, float bottom, float half)
        {
            Top = top;
            Bottom = bottom;
            Half = half;
            SetVerticesDirty();
        }

        /// <summary>縦4本と横4本の線で9枚に分ける。真ん中の1枚が濃いままの所で、周りの8枚が外へ消える縁</summary>
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (Bottom <= Top || Half <= 0f) return;
            var rect = GetPixelAdjustedRect();
            var inner = Half + Pad;
            var xs = new[] { rect.center.x - inner - Side, rect.center.x - inner, rect.center.x + inner, rect.center.x + inner + Side };
            var ys = new[] { rect.yMax - Top + Reach, rect.yMax - Top, rect.yMax - Bottom, rect.yMax - Bottom - Reach };
            Color32 tint = color;
            for (var r = 0; r < 4; r++)
                for (var c = 0; c < 4; c++)
                    vh.AddVert(new Vector3(xs[c], ys[r]), tint, new Vector2(Edge(c), Edge(r)));
            for (var r = 0; r < 3; r++)
                for (var c = 0; c < 3; c++)
                {
                    var at = r * 4 + c;
                    vh.AddTriangle(at, at + 1, at + 5);
                    vh.AddTriangle(at, at + 5, at + 4);
                }
        }

        /// <summary>4本の線のテクスチャの上の位置。外の2本が0で内の2本が1</summary>
        static float Edge(int line)
        {
            return line == 0 || line == 3 ? 0f : 1f;
        }

        /// <summary>縁の消え方。左下の角が0で右上の角が1。横と縦の消え方を掛けた物</summary>
        static Texture2D Texture()
        {
            if (fall != null) return fall;
            fall = new Texture2D(Wide, Wide, TextureFormat.RGBA32, false)
            {
                name = "CreditPlate", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            for (var y = 0; y < Wide; y++)
                for (var x = 0; x < Wide; x++)
                    fall.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, x / (Wide - 1f)) * Mathf.SmoothStep(0f, 1f, y / (Wide - 1f))));
            fall.Apply(false, true);
            return fall;
        }
    }
}
