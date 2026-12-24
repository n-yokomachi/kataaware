using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 6 の見る所（<see cref="GardenSight"/>）に立てるピン。ほかの場面の調べる物のピン（<see cref="PinMarkers"/>）と同じ形にする。
    /// 色は夕方の庭の光に合わせた薄い杏色。ほかの場面の赤は、夕焼けと花の庭ではピンだけが浮いて見える。
    /// 明るい空の前でも形が読めるよう、暗い縁を付ける。
    ///
    /// 見る所は点ではなく目からの向きなので、3D の物ではなく HUD に描く。画面の外にある所は、その向きの画面の端に、先を外へ向けて出す。
    /// 座ったまま首だけで見回せることと、読める所が残っていることが、これで分かる。
    /// 実行時に作り、シーンのファイルには入れない
    /// </summary>
    public sealed class SightPins : MonoBehaviour
    {
        /// <summary>ピンの大きさ。HUD の単位（高さ 720）。3D のピンの見かけの高さに揃える</summary>
        static readonly Vector2 Size = new Vector2(28f, 46f);
        /// <summary>ピンの先を、指す所から離す長さと、揺らす幅と速さ</summary>
        const float Lift = 8f, Bob = 5f, BobSpeed = 2.2f;
        /// <summary>画面の端に出す時の、真ん中から端までに対する割合。字幕の無い間だけ出すので下は空いている</summary>
        public static readonly Vector2 Edge = new Vector2(0.93f, 0.88f);

        /// <summary>ピンの色。夕方の光に合わせた薄い杏色</summary>
        public static readonly Color Ink = new Color(0.99f, 0.86f, 0.68f, 0.94f);
        /// <summary>縁と頭の穴の色。暗い茶</summary>
        public static readonly Color Dark = new Color(0.36f, 0.21f, 0.13f, 0.94f);
        const int Wide = 16, High = 26;
        static Texture2D shape;

        RawImage[] pins = new RawImage[0];

        /// <summary>HUD の下に作る。角の白い膜より上、字幕と暗転の層より下に置く</summary>
        public static SightPins Make(Transform hud)
        {
            var go = new GameObject("SightPins", typeof(RectTransform));
            go.layer = hud.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(hud, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var haze = hud.GetComponentInChildren<ScreenHaze>(true);
            rect.SetSiblingIndex(haze != null && haze.transform.parent == hud ? haze.transform.GetSiblingIndex() + 1 : 0);
            return go.AddComponent<SightPins>();
        }

        /// <summary>まだ読んでいない所のピンを出す。案内を出している所 aimed には重ねない</summary>
        public void Show(Camera lens, GardenSight[] sights, GardenSight aimed)
        {
            if (lens == null || sights == null) { Hide(); return; }
            if (pins.Length != sights.Length) Fill(sights.Length);
            var turn = Quaternion.Inverse(lens.transform.rotation);
            for (var i = 0; i < sights.Length; i++)
            {
                var on = !sights[i].Read && sights[i] != aimed;
                pins[i].enabled = on;
                if (!on) continue;
                Vector2 tip;
                var at = Place(turn * sights[i].Direction, lens.fieldOfView, lens.aspect, out tip);
                var rect = pins[i].rectTransform;
                rect.anchorMin = rect.anchorMax = at * 0.5f + new Vector2(0.5f, 0.5f);
                rect.anchoredPosition = -tip * (Lift + Bob * (1f + Mathf.Sin(Time.time * BobSpeed + i)));
                rect.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.down, tip));
            }
        }

        public void Hide()
        {
            foreach (var p in pins) if (p != null) p.enabled = false;
        }

        /// <summary>
        /// 目から見た向き local を画面の上の所（真ん中が 0、端が ±1）にする。
        /// 画面の内なら tip は下（その所の上に立つ）。外なら <see cref="Edge"/> の枠の上へ寄せ、tip はその向き
        /// </summary>
        public static Vector2 Place(Vector3 local, float fov, float aspect, out Vector2 tip)
        {
            tip = Vector2.down;
            var tall = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var flat = new Vector2(local.x / (tall * aspect), local.y / tall);
            if (local.z > 1e-3f)
            {
                var at = flat / local.z;
                if (Mathf.Abs(at.x) <= Edge.x && Mathf.Abs(at.y) <= Edge.y) return at;
            }
            if (flat.sqrMagnitude < 1e-8f) flat = Vector2.down;
            var out1 = Mathf.Max(Mathf.Abs(flat.x) / Edge.x, Mathf.Abs(flat.y) / Edge.y);
            var rim = flat / out1;
            tip = new Vector2(rim.x * aspect, rim.y).normalized;
            return rim;
        }

        void Fill(int n)
        {
            foreach (var p in pins)
            {
                if (p == null) continue;
                if (Application.isPlaying) Destroy(p.gameObject);
                else DestroyImmediate(p.gameObject);
            }
            pins = new RawImage[n];
            for (var i = 0; i < n; i++)
            {
                var go = new GameObject("Pin", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
                go.layer = gameObject.layer;
                go.transform.SetParent(transform, false);
                var pin = go.GetComponent<RawImage>();
                pin.texture = Shape();
                pin.raycastTarget = false;
                pin.rectTransform.pivot = new Vector2(0.5f, 0f);
                pin.rectTransform.sizeDelta = Size;
                pin.enabled = false;
                pins[i] = pin;
            }
        }

        /// <summary>丸い頭に穴が開き、下が尖った形。外との境の1画素は縁の色にする</summary>
        static Texture2D Shape()
        {
            if (shape != null) return shape;
            shape = new Texture2D(Wide, High, TextureFormat.RGBA32, false)
            {
                name = "SightPin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave
            };
            for (var y = 0; y < High; y++)
                for (var x = 0; x < Wide; x++)
                    shape.SetPixel(x, y, Paint(x, y));
            shape.Apply(false, true);
            return shape;
        }

        static readonly Vector2 Mid = new Vector2(Wide * 0.5f, High - Wide * 0.5f);

        /// <summary>形の画素 (x, y) がピンの内か。形の外の画素も聞ける</summary>
        static bool Inside(int x, int y)
        {
            if (x < 0 || y < 0 || x >= Wide || y >= High) return false;
            var p = new Vector2(x + 0.5f, y + 0.5f);
            if ((p - Mid).magnitude <= Wide * 0.5f) return true;
            return p.y < Mid.y && Mathf.Abs(p.x - Mid.x) <= 5.5f * Mathf.Pow(p.y / Mid.y, 0.8f);
        }

        /// <summary>形の画素 (x, y) の色。ピンの外は透明、外と隣り合う画素と頭の穴は <see cref="Dark"/>、ほかは <see cref="Ink"/></summary>
        public static Color Paint(int x, int y)
        {
            if (!Inside(x, y)) return Color.clear;
            var rim = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
            var hole = (new Vector2(x + 0.5f, y + 0.5f) - Mid).magnitude <= 3f;
            return rim || hole ? Dark : Ink;
        }
    }
}
