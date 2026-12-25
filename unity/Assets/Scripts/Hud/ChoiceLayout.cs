using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 札（<see cref="ChoiceView"/>）の並べ方と当たり。見せる物は持たず、寸法だけを出す。
    ///
    /// 上から、問い・細い線・札の列の順に並べ、まわりを板で囲む。札は横に一列で、
    /// 板の幅は札の列（と問い）に合わせて伸びる。選ぶ物が三つ以上でも列が崩れない。
    /// 行を縦に並べる問い（<see cref="Choice.Stacked"/>）では、同じ幅の札を上から積み、板の高さが行の数だけ伸びる。
    /// 見出し（<see cref="Choice.Heading"/>）があれば、線と札のあいだに1行入れる。
    ///
    /// **寸法は粗い画面（<see cref="UiLens"/>、既定の粗さ 0.75）の 1 画素 = <see cref="Dot"/> で決める。**
    /// コンソールと字幕と同じ決まりで、いちばん小さい字（問い）でも 11 Dot（粗い画面の中で縦 10 画素ほど）。
    /// 案（作業場 menu/choice_designs.html の 3）の CSS を手本にし、余白はコンソールと同じく案より広く取る。
    /// 寸法はどれも Dot の整数倍にして、細い線と字が粗い画素の境目に揃うようにする。
    ///
    /// 矩形はどれも板の中の座標（板の真ん中が原点、上が +y）
    /// </summary>
    public static class ChoiceLayout
    {
        /// <summary>粗い画面の 1 画素。1280×720 のキャンバスで、既定の粗さ（0.75 で 720×405 相当）のとき</summary>
        public const float Dot = 1280f / 720f;

        /// <summary>問いの字。いちばん小さい字</summary>
        public const float QuestionFont = 11f * Dot;
        /// <summary>札の字</summary>
        public const float CardFont = 12f * Dot;
        /// <summary>行の後ろの小さい字（<see cref="Choice.Note"/>）。これより小さいと粗い画面で画数の多い字が潰れる</summary>
        public const float NoteFont = 10f * Dot;
        /// <summary>字の間。CSS の 0.12 em と 0.15 em</summary>
        public const float QuestionSpacing = 12f;
        public const float CardSpacing = 15f;

        /// <summary>板の上の縁から問いまで</summary>
        const int PadTop = 13;
        const int QuestionRow = 14;
        /// <summary>問いから線まで</summary>
        const int LineGap = 7;
        /// <summary>線の太さ</summary>
        public const int LineDots = 1;
        /// <summary>線から札まで</summary>
        const int CardsGap = 10;
        /// <summary>札の高さ。12 Dot の字の素の行送り（1.45 em）に上下の余白</summary>
        const int CardRow = 22;
        /// <summary>札から板の下の縁まで</summary>
        const int PadBottom = 14;
        /// <summary>板の左右の余白。札の列と問いの両脇にこれだけ空ける</summary>
        const int Side = 28;
        /// <summary>札の中の字の両脇</summary>
        const int CardPad = 14;
        /// <summary>札の幅の下限。一字の札でも括弧が字に寄りすぎない</summary>
        const int CardLeast = 44;
        /// <summary>札のあいだ。CSS の 70 px</summary>
        const int Gap = 48;
        /// <summary>札が多くて板が上限を超えるとき、ここまで詰める</summary>
        const int GapLeast = 14;
        /// <summary>縦に積む札のあいだ</summary>
        const int RowGap = 3;
        /// <summary>見出しの行（<see cref="Choice.Heading"/>）の高さ。字は <see cref="NoteFont"/></summary>
        const int HeadingRow = 14;
        /// <summary>見出しから札まで</summary>
        const int HeadingGap = 6;
        /// <summary>縦に積む札の、行の字と後ろの小さい字のあいだ</summary>
        public const float NoteGap = 12f * Dot;
        /// <summary>縦に積む札の行を列に組む時に使ってよい幅（em）。板の幅の上限から両脇の余白を引いた分</summary>
        public const float TableRoomEm = (Most - Side * 2 - CardPad * 2) * Dot / CardFont;
        /// <summary>板の幅の下限。案の 320 px</summary>
        const int Least = 256;
        /// <summary>板の幅の上限。画面の幅の 7 割ほど（キャンバス 1280 の 0.72）</summary>
        const int Most = 518;
        /// <summary>問いの下の線の長さ。板の幅に対する割合（案では 170 / 320）</summary>
        const float LineShare = 0.53f;
        /// <summary>線が問いの字より両脇へはみ出す長さ</summary>
        const int LineOver = 12;

        /// <summary>板の真ん中を、画面の真ん中からどれだけ上に置くか。案の top 37 % に合わせる</summary>
        public const float Lift = 18f * Dot;

        /// <summary>板の高さ。Dot の奇数倍にして、画面の真ん中（405 の半分）に置いても縁が画素の境目に乗るようにする</summary>
        public const int HeightDots = PadTop + QuestionRow + LineGap + LineDots + CardsGap + CardRow + PadBottom;

        /// <summary>札の中の字の両脇。キャンバスの単位。縦に積む札は字を左へ揃えるので、見せる側がこの幅だけ内へ入れる</summary>
        public const float CardInset = CardPad * Dot;

        /// <summary>行を縦に rows 個積んだ板の高さ。heading なら見出しの行の分だけ高い。Dot の奇数倍に揃える</summary>
        public static int StackedHeightDots(int rows, bool heading = false)
        {
            var h = HeightDots + Mathf.Max(0, rows - 1) * (CardRow + RowGap) + (heading ? HeadingRow + HeadingGap : 0);
            return h % 2 == 0 ? h + 1 : h;
        }

        /// <summary>並べた結果。矩形は板の中の座標</summary>
        public struct Frame
        {
            public Vector2 size;
            public Rect question;
            public Rect line;
            /// <summary>見出しの行。行の字と頭が揃う。無ければ幅も高さも 0</summary>
            public Rect heading;
            public Rect[] cards;
        }

        /// <summary>
        /// 問いの字の幅と、札の字の幅（どちらもキャンバスの単位）から並べる。
        /// 札の幅は字に合わせ、札の列を板の真ん中に置く。
        /// stacked なら、いちばん長い字に合わせた同じ幅の札を上から積む。
        /// headingWidth は見出しの字の幅。0 より大きければ、線と札のあいだに見出しの行を取る（stacked の時だけ）
        /// </summary>
        public static Frame Lay(float questionWidth, IReadOnlyList<float> labelWidths, bool stacked = false, float headingWidth = 0f)
        {
            var n = labelWidths != null ? labelWidths.Count : 0;
            var widths = new int[n];
            var sum = 0;
            var widest = 0;
            for (var i = 0; i < n; i++)
            {
                widths[i] = Mathf.Max(CardLeast, Dots(labelWidths[i]) + CardPad * 2);
                sum += widths[i];
                widest = Mathf.Max(widest, widths[i]);
            }
            var question = Dots(questionWidth);
            // 見出しは行の字と頭を揃えるので、札の中の字と同じだけ両脇を空ける
            var head = stacked ? Dots(headingWidth) : 0;
            if (head > 0) widest = Mathf.Max(widest, head + CardPad * 2);
            // 札が多くて板が上限を超えるなら、隙間から詰める
            var gap = Gap;
            if (!stacked && n > 1 && sum + gap * (n - 1) + Side * 2 > Most)
                gap = Mathf.Max(GapLeast, (Most - Side * 2 - sum) / (n - 1));
            var row = stacked ? widest : sum + (n > 1 ? gap * (n - 1) : 0);
            var w = Mathf.Max(Least, Mathf.Max(row, question) + Side * 2);
            if (w % 2 == 1) w++;
            var h = stacked ? StackedHeightDots(n, head > 0) : HeightDots;

            var f = new Frame();
            f.size = new Vector2(w, h) * Dot;
            var left = -w / 2;
            // 高さは奇数なので、真ん中は画素の半ばにある。405 の画面の真ん中（202.5）に置くと縁が境目に乗る
            var y = h * 0.5f - PadTop - QuestionRow;
            f.question = Box(left + Side, y, w - Side * 2, QuestionRow);
            var line = Mathf.Min(w - Side * 2, Mathf.Max(Mathf.RoundToInt(w * LineShare), question + LineOver * 2));
            if (line % 2 == 1) line++;
            y -= LineGap + LineDots;
            f.line = Box(-line / 2, y, line, LineDots);
            f.cards = new Rect[n];
            // 札の列は板の左の縁から整数の Dot だけ寄せる。列の幅が奇数でも札の縁が画素の境目に乗る
            var x = left + (w - row) / 2;
            y -= CardsGap;
            if (head > 0)
            {
                y -= HeadingRow;
                f.heading = Box(x + CardPad, y, widest - CardPad * 2, HeadingRow);
                y -= HeadingGap;
            }
            y -= CardRow;
            for (var i = 0; i < n; i++)
            {
                f.cards[i] = Box(x, y, stacked ? widest : widths[i], CardRow);
                if (stacked) y -= CardRow + RowGap;
                else x += widths[i] + gap;
            }
            return f;
        }

        /// <summary>板の中の点 local に重なる札の番号。どの札にも重ならなければ -1</summary>
        public static int Hit(Frame frame, Vector2 local)
        {
            if (frame.cards == null) return -1;
            for (var i = 0; i < frame.cards.Length; i++)
                if (frame.cards[i].Contains(local)) return i;
            return -1;
        }

        /// <summary>キャンバスの単位の長さを、Dot の整数に切り上げる</summary>
        static int Dots(float units)
        {
            return units <= 0f ? 0 : Mathf.CeilToInt(units / Dot - 1e-3f);
        }

        static Rect Box(float x, float y, int w, int h)
        {
            return new Rect(x * Dot, y * Dot, w * Dot, h * Dot);
        }
    }
}
