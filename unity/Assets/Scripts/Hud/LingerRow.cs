using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 記憶から自室へ戻った時に記憶の主の行を右上に出す。字を1つずつ見えなくして鉤括弧だけを残してから消す（場面5と場面7）。
    /// 行は<see cref="DiveHandoff"/>で場面をまたいで受け取る。進み方は<see cref="RowDrain"/>が決める。
    ///
    /// 見せるだけで操作もほかの演出の時刻も変えない。
    /// 持ち越した行が無ければ何も出さない。場面を単体で開いた時と思い出した時がこれに当たる
    /// （行は一度読むと消える。セーブには入らない。<see cref="SaveStore.Restore"/>も消す）。
    ///
    /// 自室のHUDには右上の行が無いので実行時に作る。位置と色はBuildDiveとBuildVillageMemoryの右上の行（Caption）と同じ値にする。
    /// 字の大きさは場面4と場面6で違うので記憶の中の行から持ち越した値を使う
    /// </summary>
    public sealed class LingerRow : MonoBehaviour
    {
        // 実行時に追加する部品なのでInspectorには値を出さない

        /// <summary>行を出してから字が見えなくなり始めるまで。秒</summary>
        const float HoldSeconds = 2f;
        /// <summary>字がすべて見えなくなるまで。秒</summary>
        const float DrainSeconds = 1.8f;
        /// <summary>鉤括弧だけを見せておく時間。秒</summary>
        const float EmptySeconds = 1.5f;
        /// <summary>鉤括弧が透明になるまで。秒</summary>
        const float FadeSeconds = 1f;
        /// <summary>字の大きさを持ち越していない時に使う値</summary>
        const float FontSize = 11f * 1280f / 480f;
        /// <summary>字の色。記憶の中の右上の行と同じ緑</summary>
        static readonly Color Ink = new Color(0.32f, 0.80f, 0.46f);
        /// <summary>画面の右上の角からの位置</summary>
        static readonly Vector2 Offset = new Vector2(-24f, -24f);
        /// <summary>行の枠の大きさ</summary>
        static readonly Vector2 Size = new Vector2(800f, 42.6f);

        SceneFlow flow;
        HudView hud;
        string row;
        float rowFont;
        RowDrain drain;
        TMP_Text label;
        float clock;
        int gone;

        /// <summary>
        /// 持ち越した行があれば受け取ってflowの場面で出す。無ければ何もしない。場面の演出のStartから呼ぶ。
        /// 部品がシーンに無ければflowと同じオブジェクトに追加する
        /// </summary>
        public static void Begin(SceneFlow flow)
        {
            var size = DiveHandoff.RowFont;
            var row = DiveHandoff.TakeRow();
            if (flow == null || string.IsNullOrEmpty(row)) return;
            var hud = FindFirstObjectByType<HudView>();
            if (hud == null) return;
            var made = flow.GetComponent<LingerRow>();
            if (made == null) made = flow.gameObject.AddComponent<LingerRow>();
            made.Drop();
            made.flow = flow;
            made.hud = hud;
            made.row = row;
            made.rowFont = size > 0f ? size : FontSize;
        }

        void Update()
        {
            if (row == null) return;
            // 場面を閉じ始めたら途中でも片付ける
            if (hud == null || flow == null || flow.Completed)
            {
                Drop();
                return;
            }
            if (label == null)
            {
                // 黒から明けきるまで待つ。黒はSceneFlowのStartが入れるのですべてのStartの後に来るUpdateで見る
                if (hud.Fade > 0f) return;
                Build();
                if (label == null) Drop();
                return;
            }
            // コンソールを開いている間はHUDのほかの字と同じく隠す。秒はコンソールがtimeScaleで止めている
            label.enabled = !ImplantConsole.IsOpen;
            clock += Time.deltaTime;
            if (clock >= drain.Total)
            {
                Drop();
                return;
            }
            var now = drain.Gone(clock);
            if (now != gone)
            {
                gone = now;
                label.text = drain.Text(gone);
            }
            label.alpha = drain.Alpha(clock);
        }

        void OnDisable()
        {
            Drop();
        }

        /// <summary>右上の行を作る。フォントはHUDの字幕から取る（記憶の中の右上の行と同じフォントアセット）</summary>
        void Build()
        {
            var like = hud.GetComponentInChildren<TMP_Text>(true);
            if (like == null) return;
            var go = new GameObject("LingerRow", typeof(RectTransform), typeof(CanvasRenderer), typeof(TextMeshProUGUI));
            // HUDを描くカメラはUIのレイヤーしか写さない（UiLens）
            go.layer = hud.gameObject.layer;
            go.transform.SetParent(hud.transform, false);
            label = go.GetComponent<TextMeshProUGUI>();
            label.font = like.font;
            label.fontSize = rowFont;
            label.color = Ink;
            label.alignment = TextAlignmentOptions.TopRight;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            var rect = label.rectTransform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.anchoredPosition = Offset;
            rect.sizeDelta = Size;
            drain = new RowDrain(row, HoldSeconds, DrainSeconds, EmptySeconds, FadeSeconds);
            clock = 0f;
            gone = 0;
            label.text = drain.Text(0);
            RowShade.Under(label);
            label.enabled = !ImplantConsole.IsOpen;
        }

        /// <summary>行を消して受け取った値も捨てる</summary>
        void Drop()
        {
            if (label != null) Destroy(label.gameObject);
            label = null;
            drain = null;
            row = null;
        }
    }
}
