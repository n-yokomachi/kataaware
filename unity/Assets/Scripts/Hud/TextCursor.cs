using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 字の並びの途中で点滅する入力のカーソル。走査条件の「利用者: 『 』」の空いた所、場面4の右上の利用者の行の空いた所、場面10で名を呼ばれた時の右上の行の空いた所に出す。
    /// 名が入るのを端末が待ち続けていて、主人公にも入れられない事をこれで見せる。場面10で名が入りきると消える。
    /// 字の子に置くので、字を伏せれば一緒に消える
    /// </summary>
    public sealed class TextCursor : MonoBehaviour
    {
        /// <summary>太さと、直前の字から離す幅</summary>
        const float Thick = 2f * ChoiceLayout.Dot, Inset = 2f * ChoiceLayout.Dot;
        /// <summary>点滅の周期と、その中で見えている秒</summary>
        public const float Period = 1f, Lit = 0.6f;

        TMP_Text text;
        Image bar;
        bool shown;
        float since;
        int at = -1;

        /// <summary>出すように言われているか。点滅で消えている間もtrue</summary>
        public bool Shown { get { return shown; } }

        /// <summary>textに付いたカーソル。まだ無ければ伏せたまま作る。textが無ければnull</summary>
        public static TextCursor On(TMP_Text text)
        {
            if (text == null) return null;
            var made = text.GetComponentInChildren<TextCursor>(true);
            if (made != null) return made;
            var go = new GameObject("Cursor", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
            go.layer = text.gameObject.layer;
            go.transform.SetParent(text.transform, false);
            var cursor = go.AddComponent<TextCursor>();
            cursor.text = text;
            cursor.bar = go.GetComponent<Image>();
            cursor.bar.raycastTarget = false;
            cursor.bar.enabled = false;
            ((RectTransform)go.transform).pivot = Vector2.zero;
            return cursor;
        }

        /// <summary>
        /// index番目の字（画面に出る字だけを0から数える。透明の字も数える）のすぐ後ろに出す。負なら消す。
        /// 字を替えたら呼び直す。字が動いた時は点いた所から点滅を始める
        /// </summary>
        public void After(int index)
        {
            if (text == null || index < 0) { Hide(); return; }
            text.ForceMeshUpdate(true);
            Put(index);
        }

        /// <summary>
        /// 画面に出ている字のうち最後のmarkのすぐ後ろに出す。無ければ消す。行が何行あってもタグが混ざっていても同じ字を指す
        /// </summary>
        public void AfterLast(char mark)
        {
            if (text == null) { Hide(); return; }
            text.ForceMeshUpdate(true);
            var info = text.textInfo;
            var index = info != null ? info.characterCount - 1 : -1;
            while (index >= 0 && info.characterInfo[index].character != mark) index--;
            Put(index);
        }

        /// <summary>組み終えた字のindex番目のすぐ後ろに置く。高さはその字の大きさに合わせる。字が無ければ消す</summary>
        void Put(int index)
        {
            var info = text.textInfo;
            if (info == null || index < 0 || index >= info.characterCount) { Hide(); return; }
            var c = info.characterInfo[index];
            var size = c.pointSize;
            // 全角の字の箱と同じ高さ。基線の下へ0.12em出る
            transform.localPosition = new Vector3(c.xAdvance + Inset, c.baseLine - 0.12f * size, 0f);
            ((RectTransform)transform).sizeDelta = new Vector2(Thick, size);
            if (!shown || at != index) since = Time.unscaledTime;
            at = index;
            shown = true;
            Draw(true);
        }

        public void Hide()
        {
            shown = false;
            at = -1;
            if (bar != null) bar.enabled = false;
        }

        /// <summary>出してからt秒で点いているか</summary>
        public static bool On(float t)
        {
            return Mathf.Repeat(t, Period) < Lit;
        }

        void LateUpdate()
        {
            if (shown) Draw(On(Time.unscaledTime - since));
        }

        void Draw(bool lit)
        {
            if (bar == null || text == null) return;
            bar.enabled = lit && text.enabled;
            // TMPのalphaはcolorのaと同じ物
            bar.color = text.color;
        }
    }
}
