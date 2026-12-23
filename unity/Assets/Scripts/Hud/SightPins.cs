using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 6 の見る所（<see cref="GardenSight"/>）に立てるピン。ほかの場面の調べる物のピン（<see cref="PinMarkers"/>）と同じ形と色にする。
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

        static readonly Color Red = new Color(0.94f, 0.15f, 0.145f);
        static readonly Color Hole = new Color(0.06f, 0.05f, 0.05f);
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

        /// <summary>丸い頭に穴が開き、下が尖った形</summary>
        static Texture2D Shape()
        {
            if (shape != null) return shape;
            shape = new Texture2D(Wide, High, TextureFormat.RGBA32, false)
            {
                name = "SightPin", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave
            };
            var mid = new Vector2(Wide * 0.5f, High - Wide * 0.5f);
            for (var y = 0; y < High; y++)
                for (var x = 0; x < Wide; x++)
                {
                    var p = new Vector2(x + 0.5f, y + 0.5f);
                    var far = (p - mid).magnitude;
                    var spike = p.y < mid.y && Mathf.Abs(p.x - mid.x) <= 5.5f * Mathf.Pow(p.y / mid.y, 0.8f);
                    var c = far <= 3f ? Hole : Red;
                    c.a = far <= Wide * 0.5f || spike ? 1f : 0f;
                    shape.SetPixel(x, y, c);
                }
            shape.Apply(false, true);
            return shape;
        }
    }
}
