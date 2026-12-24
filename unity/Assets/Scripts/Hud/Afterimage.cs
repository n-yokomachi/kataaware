using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面1の冒頭で目に残っている記憶の景色を画面いっぱいに重ねる層。<see cref="RoomIntroDirector"/>が冒頭の間だけ作って消す。
    /// 濃さと色の段取りは<see cref="AfterimageBeats"/>が持つ。
    ///
    /// 絵は前もって撮った1枚（Resources/<see cref="Picture"/>）。写っているのは冒頭の回想の最後のカットの、雨の夜の路地である（docs/scenario/00-prologue.md）。
    /// 回想の路地を組み直した時は <c>CheckPrologue</c> の -afterimage で撮り直す。
    /// 灰色の絵は読み込んだ時に色の絵から作る。灰色の絵の上に色の絵を重ねる。色の残りは2枚の濃さの割り振りで決める（<see cref="Split"/>）。
    ///
    /// 層は暗転の層のすぐ上に入れる（<see cref="HudView.OverFade"/>）。瞬きの黒の下に入れると開きかけの暗さで色が見分けられない。
    /// 記憶の霞は絵の上に自前で1枚持つ。HUDの霞は暗転の層の下にあって絵に隠れる。
    ///
    /// 絵は標準のUIのマテリアルで描く。タイトルの背景に使うマテリアル（<see cref="ScreenFilter.PictureMaterial"/>）は使わない。
    /// そのシェーダーは半透明の絵を重ねた所の不透明度を元より低く書き込む。HUDは別の画面に描いてから3Dの絵に重ねる。
    /// そのシェーダーで薄く重ねると下の暗転の黒まで薄くなって部屋が明るく透ける。
    /// このため設定のフィルターが減色＋ディザの時も絵は標準の加工のまま出る
    /// </summary>
    public sealed class Afterimage : MonoBehaviour
    {
        /// <summary>絵の名前。Resourcesの直下に置く</summary>
        public const string Picture = "RoomAfterimage";

        /// <summary>層を端からはみ出させる幅。キャンバスは画面より1ピクセルほど小さくなる事がある（<see cref="HudView"/>の暗転の層と同じ理由）</summary>
        const float Bleed = 2f;

        /// <summary>これより薄い物は伏せる</summary>
        const float Faint = 1e-4f;

        RawImage grey;
        RawImage colour;
        ScreenHaze haze;
        Texture2D greyTexture;

        /// <summary>hudの暗転の層の上に層を作る。絵が無い時と絵が読み書きできない設定の時はnullを返す</summary>
        public static Afterimage Make(HudView hud)
        {
            if (hud == null) return null;
            var picture = Resources.Load<Texture2D>(Picture);
            if (picture == null || !picture.isReadable)
            {
                Debug.LogWarning("Afterimage: 絵が無いか読み書きできない設定になっている: Resources/" + Picture, hud);
                return null;
            }
            var go = new GameObject("Afterimage", typeof(RectTransform));
            go.layer = hud.gameObject.layer;
            var rect = (RectTransform)go.transform;
            hud.OverFade(rect);
            HudView.Stretch(rect, Bleed);

            var made = go.AddComponent<Afterimage>();
            made.greyTexture = Grey(picture);
            made.grey = Layer(rect, "Grey", made.greyTexture);
            made.colour = Layer(rect, "Colour", picture);
            made.haze = ScreenHaze.Make(rect);
            made.Set(0f, 1f, 0f);
            return made;
        }

        /// <summary>絵の濃さalphaと残っている色colourと霞の濃さhazeを当てる。どれも0から1</summary>
        public void Set(float alpha, float colour, float haze)
        {
            float under, over;
            Split(alpha, colour, out under, out over);
            grey.color = new Color(1f, 1f, 1f, under);
            this.colour.color = new Color(1f, 1f, 1f, over);
            this.haze.Amount = haze;
            Show(this.haze.gameObject, haze > Faint);
            Show(gameObject, alpha > Faint);
        }

        /// <summary>
        /// 濃さalphaと残っている色colourから2枚の絵の濃さを決める。greyが下の灰色の絵でcolouredが上の色の絵。
        /// 2枚を重ねた結果は色の絵と灰色の絵をcolour対(1-colour)で混ぜた1枚を濃さalphaで重ねたのと同じになる。
        /// 下を濃さalphaのままにすると2枚で覆う分だけalphaより濃くなる
        /// </summary>
        public static void Split(float alpha, float colour, out float grey, out float coloured)
        {
            var a = Mathf.Clamp01(alpha);
            coloured = a * Mathf.Clamp01(colour);
            grey = coloured < 1f ? (a - coloured) / (1f - coloured) : 0f;
        }

        /// <summary>層と灰色の絵を消す</summary>
        public void Drop()
        {
            Free();
            if (Application.isPlaying) Destroy(gameObject);
            else DestroyImmediate(gameObject);
        }

        /// <summary>場面を離れる時のように<see cref="Drop"/>を通らずに消える時も灰色の絵を残さない</summary>
        void OnDestroy()
        {
            Free();
        }

        void Free()
        {
            if (greyTexture == null) return;
            if (Application.isPlaying) Destroy(greyTexture);
            else DestroyImmediate(greyTexture);
            greyTexture = null;
        }

        static void Show(GameObject go, bool on)
        {
            if (go.activeSelf != on) go.SetActive(on);
        }

        /// <summary>絵を画面いっぱいに敷く層。縦横比は保って画面からはみ出す分を切る</summary>
        static RawImage Layer(RectTransform parent, string name, Texture2D texture)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage), typeof(AspectRatioFitter));
            go.layer = parent.gameObject.layer;
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            HudView.Stretch(rect, 0f);
            var image = go.GetComponent<RawImage>();
            image.texture = texture;
            image.raycastTarget = false;
            var fit = go.GetComponent<AspectRatioFitter>();
            fit.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            fit.aspectRatio = texture.height > 0 ? (float)texture.width / texture.height : 16f / 9f;
            return image;
        }

        /// <summary>fromの色を明るさだけにした絵。fromは読み書きできる設定で取り込んである事</summary>
        static Texture2D Grey(Texture2D from)
        {
            var pixels = from.GetPixels32();
            for (var i = 0; i < pixels.Length; i++)
            {
                var p = pixels[i];
                var light = (byte)((p.r * 77 + p.g * 150 + p.b * 29) >> 8);
                pixels[i] = new Color32(light, light, light, p.a);
            }
            var made = new Texture2D(from.width, from.height, TextureFormat.RGBA32, false);
            made.name = from.name + "Grey";
            made.hideFlags = HideFlags.HideAndDontSave;
            made.filterMode = from.filterMode;
            made.wrapMode = TextureWrapMode.Clamp;
            made.SetPixels32(pixels);
            made.Apply(false, true);
            return made;
        }
    }
}
