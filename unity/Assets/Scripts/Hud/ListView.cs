using TMPro;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// リストの枠（オーナー、2026-09-28「モニターの抽出条件や、メモリのリスト、売買のメモなど、リストで表示する項目は、
    /// 選択画面のように画面中央に枠で表示するように」）。
    ///
    /// 字幕のページのうち、並びになっているもの（<see cref="ListFormat.IsList"/>）は、字幕の窓に出さず、画面の真ん中の枠に表で出す。
    /// 枠は二択の札（<see cref="ChoiceView"/>）と同じ板（暗い地・青緑の細い枠・左上と右下の鉤）で、同じ所に浮かべ、
    /// HUD と一緒に粗い画面（<see cref="UiLens"/>）で描く。表の列の揃えは <see cref="ListFormat"/> のまま（行ごとには寄せず、枠を表の幅に合わせる。枠の幅の下限より狭い表は、表の塊のまま真ん中へ寄せる）。
    /// 看板のページ（<see cref="ListFormat.IsSign"/>。英語に日本語訳のルビ、オーナー、2026-09-29「看板を読んだ時に…リストなどと同じ形式で画面中心に表示」）も
    /// 同じ枠に出す。看板は列に組まず、行ごとに真ん中へ寄せ、ルビは行の頭でも親字の真ん中に揃える（<see cref="ListFormat.ComposeSign"/>）。
    /// 送れる時だけ、枠の中の右下に送りの印（「E/」＋左クリックのアイコン、<see cref="HudView.Advance"/>）を出す。
    ///
    /// **見た目はここで組む。** シーンにもプレハブにも置かない。<see cref="HudView"/> が初めてリストのページを出すときに、
    /// HUD の Canvas の中に作る。コンソールを開いている間は HUD と一緒に伏せる。寸法は <see cref="ListLayout"/>
    /// </summary>
    public sealed class ListView
    {
        public const string RootName = "List";

        /// <summary>空いた名の欄だけのページで、送りの印の後ろに添える操作の名。押しても名は入らない（<see cref="Refuse"/>）</summary>
        public const string NameLabel = "名前を入れる";
        /// <summary>名を入れられずに枠の字が震える秒</summary>
        public const float RefuseSeconds = 0.9f;
        /// <summary>震えの幅。HUD の単位</summary>
        const float RefuseSpan = 14f;

        /// <summary>送りの印の色。字幕の送りの印と同じ（白を 0.6 の濃さで）</summary>
        static readonly Color HintColor = ImplantConsole.Tint(new Color(1f, 1f, 1f, 0.6f));

        readonly RectTransform root;
        TMP_Text table;
        TMP_Text hint;
        ListLayout.Frame frame;
        int drop;
        /// <summary>いま並べている文。同じ文のあいだは並べ直さない</summary>
        string laid;
        /// <summary>打ち直している間の、元の文と始めた時刻と出している字。元の文がnullなら打ち直していない</summary>
        string editFrom, editShown;
        float editStarted;
        TextCursor cursor;
        /// <summary>名を入れようとした時刻。負なら入れようとしていない</summary>
        float refused = -1f;

        /// <summary>空いた名の欄。粗い画面で中のカーソルが鉤括弧に付かない広さにする</summary>
        const string OpenBlank = "『<space=1.4em>』";

        /// <summary>行の値を打ち直している途中か（<see cref="ListEdit"/>）。この間はページを送らせない</summary>
        public bool Editing { get { return editFrom != null; } }

        /// <summary>板。HUD の Canvas の子</summary>
        public RectTransform Root { get { return root; } }

        /// <summary>いまの並び。矩形は板の中の座標</summary>
        public ListLayout.Frame Frame { get { return frame; } }

        /// <summary>板を元の所（<see cref="ListLayout.Lift"/>）から下げている幅。Dot。看板の板を枠の上に見せる時に下げる</summary>
        public int Drop
        {
            get { return drop; }
            set
            {
                if (drop == value) return;
                drop = value;
                root.anchoredPosition = new Vector2(0f, ListLayout.Lift - drop * ListLayout.Dot);
            }
        }

        /// <summary>表の字。動作確認から読む</summary>
        public TMP_Text Table { get { return table; } }

        /// <summary>送りの印を出しているか。動作確認から読む</summary>
        public bool Advancing { get { return hint != null && hint.gameObject.activeSelf; } }

        public bool Visible
        {
            get { return root.gameObject.activeSelf; }
            set { if (root.gameObject.activeSelf != value) root.gameObject.SetActive(value); }
        }

        ListView(RectTransform root)
        {
            this.root = root;
        }

        /// <summary>parent（HUD の Canvas）の中に枠を組む。伏せた状態で返す</summary>
        public static ListView Build(RectTransform parent)
        {
            var r = ChoiceView.Board(parent, RootName);
            r.anchoredPosition = new Vector2(0f, ListLayout.Lift);
            var view = new ListView(r);
            view.Make();
            view.Visible = false;
            return view;
        }

        void Make()
        {
            table = ChoiceView.Text(root, "Table", ListLayout.RowFont, ChoiceView.Pale);
            // 列は pos で置くので、左に寄せる
            table.alignment = TextAlignmentOptions.TopLeft;
            hint = ChoiceView.Text(root, "Hint", ListLayout.HintFont, HintColor);
            hint.alignment = TextAlignmentOptions.BottomRight;
            hint.text = HudView.Advance;
            hint.gameObject.SetActive(false);
        }

        /// <summary>
        /// text（並びになっている文）を表に組んで出す。文が変わった時だけ並べ直す。毎フレーム呼んでよい。
        /// advance が true の時だけ送りの印を出す（演出で止まっている間は false）。伏せるのは <see cref="Visible"/>
        /// </summary>
        public void Show(string text, bool advance)
        {
            if (text == null) return;
            if (text != laid)
            {
                // 開いている枠の中で行の値だけが替わる時は、打ち直して見せる。エディタで撮る時はすぐ替える
                if (Application.isPlaying && Visible && ListEdit.Rows(laid, text) != null) Rewrite(text, Time.time);
                else
                {
                    editFrom = null;
                    Lay(text);
                }
            }
            if (Editing) Edit(Time.time - editStarted);
            Shake();
            advance &= !Editing;
            if (hint.gameObject.activeSelf != advance) hint.gameObject.SetActive(advance);
        }

        /// <summary>
        /// 空いた名の欄に名を入れようとした。欄は空のまま、字が左右に二度震えて戻る。
        /// 自分の名を知らないために入れられないのを、押した手応えで分からせる
        /// </summary>
        public void Refuse()
        {
            refused = Time.time;
            Shake();
        }

        void Shake()
        {
            if (refused < 0f) return;
            var t = Time.time - refused;
            var at = frame.table;
            if (t >= RefuseSeconds) refused = -1f;
            else at.x += RefuseOffset(t);
            ChoiceView.Place(table.rectTransform, at);
        }

        /// <summary>入れようとしてから t 秒の、字の横のずれ。二度震えて、半分の秒で止まる</summary>
        public static float RefuseOffset(float t)
        {
            var span = RefuseSeconds * 0.5f;
            if (t <= 0f || t >= span) return 0f;
            return Mathf.Sin(t / span * Mathf.PI * 4f) * RefuseSpan * (1f - t / span);
        }

        void Rewrite(string text, float now)
        {
            editFrom = laid;
            editShown = null;
            editStarted = now;
            laid = text;
        }

        /// <summary>打ち直しのt秒目の字にする。枠は元のページの大きさのまま動かさない</summary>
        void Edit(float t)
        {
            var row = -1;
            if (t >= ListEdit.Seconds(editFrom, laid)) editFrom = null;
            var now = editFrom == null ? laid : ListEdit.At(editFrom, laid, t, out row);
            // 打ち終えた後の最後の一回は、字が同じでもカーソルを名の欄へ戻す
            if (now == editShown && editFrom != null) return;
            editShown = now;
            float least;
            table.text = Composed(now, out least);
            Point(row);
        }

        /// <summary>打ち直しのt秒目の形をそのまま出す。エディタで撮る時に使う</summary>
        public void ShowEdit(string from, string to, float t)
        {
            Lay(from);
            Rewrite(to, 0f);
            Edit(t);
            hint.gameObject.SetActive(false);
        }

        /// <summary>カーソルをrow行目の尻に置く。負なら空いた名の欄に置き、欄も無ければ消す</summary>
        void Point(int row)
        {
            if (cursor == null)
            {
                if (row < 0 && table.text.IndexOf(OpenBlank, System.StringComparison.Ordinal) < 0) return;
                cursor = TextCursor.On(table);
            }
            table.ForceMeshUpdate(true);
            var info = table.textInfo;
            if (row >= 0)
            {
                cursor.After(row < info.lineCount ? info.lineInfo[row].lastVisibleCharacterIndex : -1);
                return;
            }
            for (var i = 0; i + 1 < info.characterCount; i++)
                if (info.characterInfo[i].character == RowDrain.Open && info.characterInfo[i + 1].character == RowDrain.Close)
                {
                    cursor.After(i);
                    return;
                }
            cursor.Hide();
        }

        void Lay(string text)
        {
            // 伏せたままの板の中で作った字は、Awake を通らず幅を正しく測れない。並べる間だけ起こす
            var hidden = !root.gameObject.activeSelf;
            if (hidden) root.gameObject.SetActive(true);
            try
            {
                Arrange(text);
            }
            finally
            {
                if (hidden) root.gameObject.SetActive(false);
            }
        }

        void Arrange(string text)
        {
            laid = text;
            refused = -1f;
            var sending = ListFormat.OnlyBlankName(text) ? HudView.Advance + "　" + NameLabel : HudView.Advance;
            if (hint.text != sending) hint.text = sending;
            float least;
            var composed = Composed(text, out least);
            table.text = composed;
            var size = table.GetPreferredValues(composed);
            size.x = Mathf.Max(size.x, least);
            var mark = hint.GetPreferredValues(sending);
            frame = ListLayout.Lay(size.x, size.y, mark.x);
            root.sizeDelta = frame.size;
            ChoiceView.Place(table.rectTransform, frame.table);
            ChoiceView.Place(hint.rectTransform, frame.hint);
            Point(-1);
        }

        /// <summary>
        /// 列に組む塊の幅を text の字で実際に測る物（em）。<see cref="ListFormat.Compose(string,float,bool,System.Func{string,float})"/> へ渡す。
        /// 縦に積む札（<see cref="ChoiceView"/>）も同じ測り方で列を組む
        /// </summary>
        internal static System.Func<string, float> Measure(TMP_Text text, float em)
        {
            return cell => string.IsNullOrEmpty(cell) ? 0f : text.GetPreferredValues(cell).x / em;
        }

        /// <summary>textを表に組んだ字。leastは表の幅の下限（看板だけが使う）。行の間もここで決める</summary>
        string Composed(string text, out float least)
        {
            // ルビは列を組んでから書式に直す。先に直すと、列の幅がタグを字数に数えてしまう。
            // 列の幅は表の字で実際に測る。英字は半角 1 字 = 0.5 em より広く、数えただけでは「Female」が次の列へ食い込む
            var em = table.fontSize > 0f ? table.fontSize : ListLayout.RowFont;
            // ルビは字幕より大きく振る（ListLayout.RubyScale）。列の幅も行の間も、その大きさで取る
            var scale = ListLayout.RubyScale;
            string composed;
            least = 0f;
            if (ListFormat.IsSign(text))
            {
                // 看板は列に組まず、行ごとに真ん中へ寄せる。ルビは行の頭でも親字の真ん中に揃える
                float wide;
                composed = Ruby.Expand(ListFormat.ComposeSign(text, scale, out wide), scale, Ruby.LiftFor(scale), true);
                // 行の尻から後ろへ出るルビは、TMP の測る幅に入らないことがある。並べた幅を下限にする
                least = wide * em;
            }
            else
                composed = Ruby.Expand(ListFormat.Compose(text, ListLayout.RoomEm, false, Measure(table, em), scale),
                    scale, Ruby.LiftFor(scale));
            // ルビ（傍点）のある表は行を開ける。そのままだと下の行のルビが上の行の字にかぶる
            table.lineSpacing = Ruby.Has(text) ? Ruby.SpacingFor(scale) : 0f;
            return composed.Replace(ListFormat.BlankName, OpenBlank);
        }
    }
}
