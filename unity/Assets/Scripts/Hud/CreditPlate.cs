using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// エンディングのクレジットの行の後ろに敷く薄い影。明るい空や麦の前では白い字が景色に溶けて読めない。
    /// 列の全体を濃くする代わりに行の幅に沿った形で敷いて行の外へ向けて消す。行の無い所は景色がそのまま見える。
    ///
    /// 影は中身の頭から尻までを横の段に刻んだ1つのメッシュで描く。近くの行の影は濃い方だけを採る
    /// （行ごとに板を重ねて塗ると行の間が行の上より暗くなって縞に見える）。
    /// 左右の消え方はテクスチャで出して上下の消え方は頂点の色で出す。
    /// <see cref="CreditRoll"/> が実行時に中身の下へ作る。シーンのファイルには入れない
    /// </summary>
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class CreditPlate : MaskableGraphic
    {
        /// <summary>1行の箱。top と bottom は中身の頭からの深さ。half は字の幅の半分。粗い画面の画素</summary>
        public struct Line
        {
            public float top, bottom, half;
            public Line(float top, float bottom, float half) { this.top = top; this.bottom = bottom; this.half = half; }
        }

        /// <summary>いちばん濃い所の濃さ</summary>
        const float Depth = 0.5f;
        /// <summary>行の箱の外へ影が消えるまでの長さ。粗い画面の画素</summary>
        const float Reach = 22f;
        /// <summary>字の左右に取る濃いままの余白。粗い画面の画素</summary>
        const float Pad = 8f;
        /// <summary>横の段の刻み。粗い画面の画素</summary>
        const float Step = 3f;
        const int Wide = 64;

        static Texture2D fall;

        /// <summary>行の箱。<see cref="CreditRoll"/> が並べるたびに書き替える物をそのまま見る</summary>
        IList<Line> lines;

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

        /// <summary>行の箱を受け取って描き直す</summary>
        public void Show(IList<Line> boxes)
        {
            lines = boxes;
            SetVerticesDirty();
        }

        /// <summary>
        /// 深さ depth の段の濃さの割合（0〜1）を返して濃いままの幅の半分を half に書く。
        /// 濃さは箱の外へ reach で消える行ごとの濃さのうちいちばん濃い物。幅は近い行ほど重く見た平均で行の間をなだらかに繋ぐ。
        /// どの行も届かない段の幅はいちばん近い行の幅
        /// </summary>
        public static float Row(IList<Line> lines, float depth, float reach, out float half)
        {
            float best = 0f, weight = 0f, wide = 0f, nearest = float.MaxValue, near = 0f;
            for (var i = 0; i < lines.Count; i++)
            {
                var l = lines[i];
                var away = depth < l.top ? l.top - depth : depth > l.bottom ? depth - l.bottom : 0f;
                if (away < nearest) { nearest = away; near = l.half; }
                if (away >= reach) continue;
                var s = Mathf.SmoothStep(0f, 1f, 1f - away / reach);
                best = Mathf.Max(best, s);
                weight += s * s;
                wide += s * s * l.half;
            }
            half = weight > 0f ? wide / weight : near;
            return best;
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (lines == null || lines.Count == 0) return;
            float from = float.MaxValue, to = float.MinValue;
            foreach (var l in lines)
            {
                from = Mathf.Min(from, l.top);
                to = Mathf.Max(to, l.bottom);
            }
            // 頭と尻は濃さ0の段で閉じる
            from -= Reach + Step;
            var count = Mathf.CeilToInt((to + Reach + Step - from) / Step) + 1;
            var rect = GetPixelAdjustedRect();
            Color32 tint = color;
            for (var k = 0; k < count; k++)
            {
                var depth = from + k * Step;
                float half;
                var level = Row(lines, depth, Reach, out half);
                var inner = half + Pad;
                var shade = new Color32(tint.r, tint.g, tint.b, (byte)Mathf.RoundToInt(tint.a * level));
                var y = rect.yMax - depth;
                vh.AddVert(new Vector3(rect.center.x - inner - Reach, y), shade, new Vector2(0f, 0.5f));
                vh.AddVert(new Vector3(rect.center.x - inner, y), shade, new Vector2(1f, 0.5f));
                vh.AddVert(new Vector3(rect.center.x + inner, y), shade, new Vector2(1f, 0.5f));
                vh.AddVert(new Vector3(rect.center.x + inner + Reach, y), shade, new Vector2(0f, 0.5f));
                if (k == 0) continue;
                // 前の段との間を左の縁、真ん中、右の縁の3枚で繋ぐ
                var at = k * 4;
                for (var c = 0; c < 3; c++)
                {
                    vh.AddTriangle(at - 4 + c, at - 3 + c, at + c + 1);
                    vh.AddTriangle(at - 4 + c, at + c + 1, at + c);
                }
            }
        }

        /// <summary>左右の消え方。左の縁が0で右の縁が1</summary>
        static Texture2D Texture()
        {
            if (fall != null) return fall;
            fall = new Texture2D(Wide, 2, TextureFormat.RGBA32, false)
            {
                name = "CreditPlate", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            for (var x = 0; x < Wide; x++)
            {
                var c = new Color(1f, 1f, 1f, Mathf.SmoothStep(0f, 1f, x / (Wide - 1f)));
                fall.SetPixel(x, 0, c);
                fall.SetPixel(x, 1, c);
            }
            fall.Apply(false, true);
            return fall;
        }
    }
}
