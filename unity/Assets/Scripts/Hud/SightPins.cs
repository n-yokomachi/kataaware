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
        public static readonly Vector2 Size = new Vector2(28f, 46f);
        /// <summary>ピンの先を、指す所から離す長さと、揺らす幅と速さ</summary>
        public const float Lift = 8f, Bob = 5f, BobSpeed = 2.2f;
        /// <summary>画面の端に出す時の、真ん中から端までに対する割合。字幕の無い間だけ出すので下は空いている</summary>
        public static readonly Vector2 Edge = new Vector2(0.93f, 0.88f);

        /// <summary>ピンの色。夕方の光に合わせた薄い杏色</summary>
        public static readonly Color Ink = new Color(0.99f, 0.86f, 0.68f, 0.94f);
        /// <summary>縁と頭の穴の色。暗い茶</summary>
        public static readonly Color Dark = new Color(0.36f, 0.21f, 0.13f, 0.94f);
        const int Wide = 16, High = 26;
        static Texture2D shape;

        /// <summary>後ろにある所を左右どちらの端へ出すかを、真後ろの近くでは替えない幅。奥行きに対する横のずれの割合（約 6 度）</summary>
        public const float BehindSlack = 0.1f;

        RawImage[] pins = new RawImage[0];
        /// <summary>後ろにある所のピンを出した側（<see cref="Seen"/>）。ピンごと</summary>
        float[] sides = new float[0];

        /// <summary>HUD の下に作る</summary>
        public static SightPins Make(Transform hud)
        {
            return Layer(hud, "SightPins").gameObject.AddComponent<SightPins>();
        }

        /// <summary>ピンを載せる層を HUD の下に作る。画面いっぱいで、角の白い膜より上、字幕と暗転の層より下に置く</summary>
        public static RectTransform Layer(Transform hud, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = hud.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(hud, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            var haze = hud.GetComponentInChildren<ScreenHaze>(true);
            rect.SetSiblingIndex(haze != null && haze.transform.parent == hud ? haze.transform.GetSiblingIndex() + 1 : 0);
            return rect;
        }

        /// <summary>まだ読んでいない所のピンを出す。案内を出している所 aimed には重ねない</summary>
        public void Show(Camera lens, GardenSight[] sights, GardenSight aimed)
        {
            if (lens == null || sights == null) { Hide(); return; }
            if (pins.Length != sights.Length) Fill(sights.Length);
            var turn = lens.transform.rotation;
            for (var i = 0; i < sights.Length; i++)
            {
                var on = !sights[i].Read && sights[i] != aimed;
                pins[i].enabled = on;
                if (!on) continue;
                Vector2 tip;
                var at = Place(Seen(turn, sights[i].Direction, ref sides[i]), lens.fieldOfView, lens.aspect, out tip);
                Stand(pins[i].rectTransform, at, tip, Lift + Bob * (1f + Mathf.Sin(Time.time * BobSpeed + i)));
            }
        }

        /// <summary>ピンの絵を画面の上の所 at（真ん中が 0、端が ±1）に、先を tip へ向けて置く。先は指す所から lift だけ離す</summary>
        public static void Stand(RectTransform pin, Vector2 at, Vector2 tip, float lift)
        {
            pin.anchorMin = pin.anchorMax = at * 0.5f + new Vector2(0.5f, 0.5f);
            pin.anchoredPosition = -tip * lift;
            pin.localRotation = Quaternion.Euler(0f, 0f, Vector2.SignedAngle(Vector2.down, tip));
        }

        public void Hide()
        {
            foreach (var p in pins) if (p != null) p.enabled = false;
        }

        /// <summary>
        /// 向き lens の目から見た、ワールドの向き way。ピンを置く時の向きで、<see cref="Within"/> と <see cref="Place"/> へ渡す。
        /// 前にある所は、目から見た向きそのまま。後ろにある所は、縦の軸のまわりに真横まで回した向きにして返す（奥行きは 0）。
        /// 後ろかどうかは、見上げ見下ろしを除いた目の向きで決める。
        ///
        /// 目から見た向きのまま端へ寄せると、真後ろの所は上か下の端に出て真上や真下を指し、振り向けばよいと分からない。
        /// 見下ろしている時は、後ろの同じ高さの所が下の端に出る。左右の近い方の端に出して、回る向きを指す。真上と真下の所は上と下の端のまま。
        ///
        /// side は前に出した側（右が 1、左が -1、後ろに無ければ 0）で、決めた側を入れて返す。真後ろの近く（<see cref="BehindSlack"/>）では
        /// 前の側のままにする。相手の頭がわずかに揺れるだけで、ピンが左右の端を行き来しないようにする
        /// </summary>
        public static Vector3 Seen(Quaternion lens, Vector3 way, ref float side)
        {
            var ahead = lens * Vector3.forward;
            ahead.y = 0f;
            var level = ahead.sqrMagnitude < 1e-6f ? Vector3.forward : Quaternion.Inverse(Quaternion.LookRotation(ahead)) * way;
            if (level.z >= 0f)
            {
                side = 0f;
                return Quaternion.Inverse(lens) * way;
            }
            if (side == 0f || Mathf.Abs(level.x) > BehindSlack * -level.z) side = level.x < 0f ? -1f : 1f;
            return new Vector3(side * new Vector2(level.x, level.z).magnitude, level.y, 0f);
        }

        /// <summary>
        /// 目から見た向き local を画面の上の所（真ん中が 0、端が ±1）にする。
        /// 画面の内なら tip は下（その所の上に立つ）。外なら <see cref="Edge"/> の枠の上へ寄せ、tip はその向き。
        /// 後ろにある所は、<see cref="Seen"/> を通した向きを渡すと左右の端に出て、tip は回る向き
        /// </summary>
        public static Vector2 Place(Vector3 local, float fov, float aspect, out Vector2 tip)
        {
            tip = Vector2.down;
            var tall = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            var flat = new Vector2(local.x / (tall * aspect), local.y / tall);
            if (Within(local, fov, aspect)) return flat / local.z;
            if (flat.sqrMagnitude < 1e-8f) flat = Vector2.down;
            var out1 = Mathf.Max(Mathf.Abs(flat.x) / Edge.x, Mathf.Abs(flat.y) / Edge.y);
            var rim = flat / out1;
            tip = new Vector2(rim.x * aspect, rim.y).normalized;
            return rim;
        }

        /// <summary>目から見た向き local が画面の内（<see cref="Edge"/> の枠の内）にあるか。内ならピンはその所の上に立つ</summary>
        public static bool Within(Vector3 local, float fov, float aspect)
        {
            if (local.z <= 1e-3f) return false;
            var tall = Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad);
            return Mathf.Abs(local.x / (tall * aspect)) <= Edge.x * local.z && Mathf.Abs(local.y / tall) <= Edge.y * local.z;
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
            sides = new float[n];
            if (shape == null) shape = Draw("SightPin", Ink, Dark);
            for (var i = 0; i < n; i++) pins[i] = Pin(transform, shape);
        }

        /// <summary>ピン1本の絵を layer の下に作る。先が下の縁の真ん中に来る。出すまでは消しておく</summary>
        public static RawImage Pin(Transform layer, Texture2D shape)
        {
            var go = new GameObject("Pin", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.layer = layer.gameObject.layer;
            go.transform.SetParent(layer, false);
            var pin = go.GetComponent<RawImage>();
            pin.texture = shape;
            pin.raycastTarget = false;
            pin.rectTransform.pivot = new Vector2(0.5f, 0f);
            pin.rectTransform.sizeDelta = Size;
            pin.enabled = false;
            return pin;
        }

        /// <summary>ピンの形を ink と dark で描いたテクスチャ。丸い頭に穴が開き、下が尖った形。外との境の1画素は dark にする</summary>
        public static Texture2D Draw(string name, Color ink, Color dark)
        {
            var drawn = new Texture2D(Wide, High, TextureFormat.RGBA32, false)
            {
                name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Point, hideFlags = HideFlags.HideAndDontSave
            };
            for (var y = 0; y < High; y++)
                for (var x = 0; x < Wide; x++)
                    drawn.SetPixel(x, y, Paint(x, y, ink, dark));
            drawn.Apply(false, true);
            return drawn;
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
            return Paint(x, y, Ink, Dark);
        }

        /// <summary>形の画素 (x, y) の色。ピンの外は透明、外と隣り合う画素と頭の穴は dark、ほかは ink</summary>
        public static Color Paint(int x, int y, Color ink, Color dark)
        {
            if (!Inside(x, y)) return Color.clear;
            var rim = !Inside(x - 1, y) || !Inside(x + 1, y) || !Inside(x, y - 1) || !Inside(x, y + 1);
            var hole = (new Vector2(x + 0.5f, y + 0.5f) - Mid).magnitude <= 3f;
            return rim || hole ? dark : ink;
        }
    }
}
