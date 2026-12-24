using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 右上の行（記憶の主の名前と時刻）の後ろに敷く薄い影。明るい空や夕焼けの前では緑の字が地に溶けて名前が読めない。
    /// 画面の右上の角がいちばん濃く、左と下へ消える。行の字が無い間は出さず、行が薄くなれば影も薄くなる。
    /// コンソールを開いている間は行ごと伏せる（<see cref="Update"/>）。
    /// 行を持つ場面の演出が実行時に付ける。シーンのファイルには入れない
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class RowShade : MonoBehaviour
    {
        /// <summary>いちばん濃い所の濃さ。暗い記憶では見えず、夕焼けの前でも帯に見えない</summary>
        const float Depth = 0.7f;
        /// <summary>行が出てから影が濃くなりきるまで。秒</summary>
        const float RiseSeconds = 0.4f;
        /// <summary>行の左と下へ影を伸ばす長さ。HUDの単位。下は行の高さに合わせて伸ばす（<see cref="Reach"/>）</summary>
        const float Left = 260f, Below = 46f;
        /// <summary>行の高さに対して下へ伸ばす割合。3行の時に最後の行の後ろでも濃さが8割を超える</summary>
        const float BelowShare = 0.8f;
        const int Wide = 64, High = 32;

        static Texture2D fall;

        TMP_Text row;
        RawImage shade;
        float shown;
        /// <summary>コンソールを開いたので行を伏せているか</summary>
        bool veiled;

        /// <summary>rowの後ろに影を敷く。もう敷いてあるかrowが無ければ何もしない。エディタで撮る時も敷かない</summary>
        public static void Under(TMP_Text row)
        {
            if (!Application.isPlaying || row == null || row.GetComponent<RowShade>() != null) return;
            row.gameObject.AddComponent<RowShade>().Build(row);
        }

        /// <summary>左右の位置uと上下の位置v（どちらも0〜1。右上が1）の濃さの割合</summary>
        public static float Fall(float u, float v)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(u * 3.6f)) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(v * 1.6f));
        }

        /// <summary>
        /// 字の高さがhighの行の下へ影を伸ばす長さ。影は下の縁へ向けて消えるので、行が増えるほど長く伸ばして最後の行の後ろを濃く保つ。
        /// 1行は<see cref="Below"/>のまま
        /// </summary>
        public static float Reach(float high)
        {
            return Mathf.Max(Below, high * BelowShare);
        }

        void Build(TMP_Text row)
        {
            this.row = row;
            var go = new GameObject("RowShade", typeof(RectTransform), typeof(CanvasRenderer), typeof(RawImage));
            go.layer = row.gameObject.layer;
            go.transform.SetParent(row.transform.parent, false);
            go.transform.SetSiblingIndex(row.transform.GetSiblingIndex());
            shade = go.GetComponent<RawImage>();
            shade.texture = Texture();
            shade.raycastTarget = false;
            var rect = shade.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one;
            rect.anchoredPosition = Vector2.zero;
            shade.enabled = false;
        }

        /// <summary>
        /// コンソールを開いている間は行を伏せ、閉じたら戻す。行はコンソールの「TAB　閉じる」と同じ所に出るので、重なると両方が読めない。
        /// 行に付いたカーソル（<see cref="TextCursor"/>）と後ろの影は字に合わせて消える。
        /// コンソールが開閉を決める Update より後に動くので、開いたフレームから消える
        /// </summary>
        void Update()
        {
            if (row == null) return;
            if (ImplantConsole.IsOpen)
            {
                if (!row.enabled) return;
                row.enabled = false;
                veiled = true;
            }
            else if (veiled) Unveil();
        }

        void Unveil()
        {
            veiled = false;
            if (row != null) row.enabled = true;
        }

        void LateUpdate()
        {
            if (row == null || shade == null) return;
            var on = row.enabled && !string.IsNullOrEmpty(row.text);
            // コンソールで伏せている間は濃さを保ち、閉じた時に影が濃くなり直さないようにする
            if (!veiled) shown = on ? Mathf.MoveTowards(shown, 1f, Time.deltaTime / RiseSeconds) : 0f;
            shade.enabled = on;
            if (!on) return;
            shade.color = new Color(0f, 0f, 0f, Depth * shown * row.alpha);
            var edge = -row.rectTransform.anchoredPosition;
            var high = row.preferredHeight;
            shade.rectTransform.sizeDelta = new Vector2(row.preferredWidth + edge.x + Left, high + edge.y + Reach(high));
        }

        void OnDisable()
        {
            if (shade != null) shade.enabled = false;
            if (veiled) Unveil();
        }

        void OnDestroy()
        {
            if (shade != null) Destroy(shade.gameObject);
        }

        static Texture2D Texture()
        {
            if (fall != null) return fall;
            fall = new Texture2D(Wide, High, TextureFormat.RGBA32, false)
            {
                name = "RowShade", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
            };
            for (var y = 0; y < High; y++)
                for (var x = 0; x < Wide; x++)
                    fall.SetPixel(x, y, new Color(1f, 1f, 1f, Fall(x / (Wide - 1f), y / (High - 1f))));
            fall.Apply(false, true);
            return fall;
        }
    }
}
