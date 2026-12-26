using System.Collections.Generic;
using System.Text;

namespace HalfAware
{
    /// <summary>
    /// 場面4の右上の行の下に出す字。その記憶で板が出る人の名の並びと利用者の行を組む。
    ///
    /// まだ誰か分からない人は空の名（<see cref="Blank"/>）で出す。目を留めるか声を聞くと名が入る。もう頭を借りた人は名の後ろに印（<see cref="Been"/>）が付く。
    /// 主人公は「誰かの記憶に自分の姿を探して」潜っている。並びの下の利用者の行は主人公で名は空のまま。
    /// 全員の名が入ると端末が名を上から順に利用者と照合する（<see cref="DiveMatch"/>）。照合している名は白くなる。最後に利用者の行へ結果（<see cref="NoMatch"/>）が付く。
    /// 空の名が残っていればまだ目を留めていない人が居ると分かる。印は潜る相手を選ぶ手がかりになる。
    ///
    /// 空の名は場面1と3の「利用者: 『 』」と同じ見せ方。カーソルは利用者の行の空の名にだけ出す（<see cref="TextCursor.AfterLast"/>）。
    /// 誰が分かったかと誰の頭を借りたかは人の番号の桁を立てた一つの数で受け取る（<see cref="Has"/>）
    /// </summary>
    public static class DivePeople
    {
        /// <summary>並びの頭の見出し</summary>
        public const string Label = "この記憶にいる人";
        /// <summary>まだ誰か分からない人の、空の名</summary>
        public const string Blank = "『　　』";
        /// <summary>並びの行と利用者の行の字の大きさ。記憶の主の行より小さくして主の行と見分ける</summary>
        public const string Size = "<size=85%>";
        /// <summary>もう頭を借りた人の名の後ろに付ける印</summary>
        public const string Been = "済";
        /// <summary>印の字の大きさ。HUDのいちばん小さい字（11 Dot）に合わせる。閉じると並びの大きさへ戻る</summary>
        public const string BeenSize = "<size=67%>", BeenEnd = "</size>";
        /// <summary>印の場所だけ取って字を見せない TextMeshPro のタグ</summary>
        const string Unseen = "<alpha=#00>", Seen = "<alpha=#FF>";
        /// <summary>照合している名を白くする TextMeshPro のタグ</summary>
        public const string Lit = "<color=#FFFFFF>", Unlit = "</color>";
        /// <summary>利用者の行の見出し。端末を使っている主人公のこと</summary>
        public const string User = "利用者";
        /// <summary>照合の結果。この記憶にいる人の誰も利用者と一致しなかった</summary>
        public const string NoMatch = "一致なし";
        /// <summary>コンソールのログに残す時に使う端末のした事の名</summary>
        public const string Matching = "照合";
        /// <summary>照合が終わる前に別の記憶へ渡った時に、利用者の行とログへ付ける字</summary>
        public const string Broken = "中断";
        /// <summary>潜る相手の板に出す行の見出し。その人の記憶にいる人のうち、まだ照合していない人の数を後ろに付ける</summary>
        public const string Unmatched = "未照合";
        /// <summary>一つの数で持てる人数</summary>
        public const int Most = 31;

        /// <summary>mask で i 番の人の桁が立っているか</summary>
        public static bool Has(int mask, int i)
        {
            return i >= 0 && i < Most && (mask & (1 << i)) != 0;
        }

        /// <summary>見える人 seen の名前。並びは seen のまま。一覧に居ない飛び先は空の文字</summary>
        public static string[] Names(Seen[] seen)
        {
            var names = new string[seen != null ? seen.Length : 0];
            for (var i = 0; i < names.Length; i++)
            {
                Person person;
                names[i] = DiveCast.TryByEntry(seen[i].target, out person) ? person.name : "";
            }
            return names;
        }

        /// <summary>count人の全員の名が出ているか。shownは名の出ている人（名が分かった人と頭を借りた人）の桁。人が居なければfalse</summary>
        public static bool All(int count, int shown)
        {
            return count > 0 && Missing(count, shown) < 0;
        }

        /// <summary>count人のうち、まだ名の出ていない最初の人の番号。全員の名が出ていれば -1。shownは<see cref="All"/>と同じ桁</summary>
        public static int Missing(int count, int shown)
        {
            for (var i = 0; i < count && i < Most; i++)
                if (!Has(shown, i)) return i;
            return -1;
        }

        /// <summary>
        /// 名の並びの一行。known は名が分かった人、dived はもう頭を借りた人（names の番号の桁）。
        /// 頭を借りた人は、この記憶で目を留めていなくても名を出す。at は照合している人の番号でその名を白くする。人が居なければ空
        /// </summary>
        public static string Line(string[] names, int known, int dived, int at = -1)
        {
            if (names == null || names.Length == 0) return "";
            var line = new StringBuilder(Size);
            line.Append(Label).Append('　');
            for (var i = 0; i < names.Length; i++)
            {
                var been = Has(dived, i);
                if (i == at) line.Append(Lit);
                if (been || Has(known, i)) line.Append(RowDrain.Open).Append(names[i]).Append(RowDrain.Close);
                else line.Append(Blank);
                if (i == at) line.Append(Unlit);
                if (been) line.Append(BeenSize).Append(Been).Append(BeenEnd);
            }
            return line.ToString();
        }

        /// <summary>
        /// 利用者の行。名は空のまま。lit なら空の名を白くする。
        /// result があれば後ろに付ける。照合の結果（<see cref="Verdict"/>）か、途中で渡った時の <see cref="Broken"/>。
        /// tally があればいちばん後ろに付ける。これまでに照合した人の数（<see cref="Tally"/>）
        /// </summary>
        public static string UserLine(bool lit, string result = null, string tally = null)
        {
            return User + "　" + (lit ? Lit + Blank + Unlit : Blank) + (string.IsNullOrEmpty(result) ? "" : "　" + result)
                + (string.IsNullOrEmpty(tally) ? "" : "　" + tally);
        }

        /// <summary>
        /// 利用者の行に出す、これまでに利用者と照合した人の数。goal 人に届くまでは「照合　7/9人」、届いた時は「照合　9/9人」、越えたら数だけ「照合　12人」。
        /// goal は `切断` が押せるようになる数（<see cref="DiveChain.Target"/>）。潜る相手を選ぶと進む数で、板の「<see cref="Unmatched"/>　N人」の多い人ほど大きく進む。
        /// open は goal 人に届く前に `切断` が押せるようになった時（<see cref="DiveChain.Settle"/>）。目指す数はもう要らないので数だけ「照合　8人」
        /// </summary>
        public static string Tally(int people, int goal, bool open = false)
        {
            people = people > 0 ? people : 0;
            var alone = people > goal || (open && people < goal);
            return Matching + "　" + (alone ? people.ToString() : people + "/" + goal) + "人";
        }

        /// <summary>利用者の行に付ける照合の結果。nth は何回目に終えた照合か。0以下なら回数を付けない</summary>
        public static string Verdict(int nth)
        {
            return nth > 0 ? nth + "回目　" + NoMatch : NoMatch;
        }

        /// <summary>
        /// 右上に出す字。一行目は記憶の主の行 row、二行目は名の並び、三行目は利用者の行。人が居なければ row だけ。
        /// at は照合している所（<see cref="DiveMatch.At"/>）。人数と同じなら利用者の行。result と tally は利用者の行の後ろに付ける字（<see cref="UserLine"/>）
        /// </summary>
        public static string Caption(string row, string[] names, int known, int dived, int at = -1, string result = null, string tally = null)
        {
            var people = Line(names, known, dived, at);
            if (people.Length == 0) return row ?? "";
            return (row ?? "") + "\n" + people + "\n" + UserLine(at >= names.Length, result, tally);
        }

        /// <summary>
        /// `切断` を押した後に右上へ残す字。字の場所は <see cref="Caption"/> のまま動かさず、gone の段だけ字を見えなくする。
        /// 1 なら名の並びと、利用者の行の後ろの字（result と tally）。2 なら記憶の主の行 row も見えなくして、「利用者　『　　』」だけが残る。
        /// 0 なら <see cref="Caption"/> と同じ。人が居なければ利用者の行が無いので、2 で row も見えなくなる。
        /// 色のタグは字を見せ直すので、見えなくする字からは白くするタグ（<see cref="Lit"/>）を外す
        /// </summary>
        public static string Parting(string row, string[] names, int known, int dived, string result, string tally, int gone)
        {
            if (gone <= 0) return Caption(row, names, known, dived, -1, result, tally);
            var own = gone >= 2 ? Unseen + (row ?? "") + Seen : row ?? "";
            var people = Line(names, known, dived);
            if (people.Length == 0) return own;
            var user = UserLine(false);
            var tail = UserLine(false, result, tally).Substring(user.Length).Replace(Lit, "").Replace(Unlit, "");
            return own + "\n" + Unseen + people + Seen + "\n" + user + Unseen + tail;
        }

        /// <summary>コンソールのログに残す照合の結果。nth は何回目の照合か。names は照合した人の名</summary>
        public static string Report(int nth, string[] names)
        {
            var line = new StringBuilder();
            line.Append(nth).Append("回目　");
            return Quoted(line, names).Append('　').Append(NoMatch).ToString();
        }

        /// <summary>コンソールのログに残す、終わる前に止めた照合。names は照合していた人の名。終えた照合ではないので回数を付けない</summary>
        public static string Dropped(string[] names)
        {
            return Quoted(new StringBuilder(), names).Append('　').Append(Broken).ToString();
        }

        /// <summary>line の後ろへ names を一人ずつ『』で囲んで続ける</summary>
        static StringBuilder Quoted(StringBuilder line, string[] names)
        {
            if (names != null)
                foreach (var name in names) line.Append(RowDrain.Open).Append(name).Append(RowDrain.Close);
            return line;
        }

        /// <summary>
        /// 場面 4 の行き止まりのリストの行の後ろに小さく出す字（<see cref="Choice.Note"/>）。頭に印（<see cref="Been"/>）の場所を取り、
        /// もう頭を借りた人（been）には印を出す。pending はその人の記憶でまだ照合していない人の数で、1人以上なら印の後ろに「未照合　N人」。
        /// 頭を借りていない行は見えない印で場所を埋めて、「未照合」の頭を行の間で揃える。出す物が無ければ空
        /// </summary>
        public static string RowNote(int pending, bool been)
        {
            var waiting = Waiting(pending);
            if (waiting.Length == 0) return been ? Been : "";
            return (been ? Been : Unseen + Been + Seen) + "　" + waiting;
        }

        /// <summary>
        /// 「未照合　N人」。pending はその人の記憶でまだ照合していない人の数。0以下なら空を返す（リストの行は0人を出さない）。
        /// zero なら0人でも「未照合　0人」を返す。潜る相手の板は、この人の記憶では照合が増えない事を0人で見せる
        /// </summary>
        public static string Waiting(int pending, bool zero = false)
        {
            if (pending < 0) pending = 0;
            return pending > 0 || zero ? Unmatched + "　" + pending + "人" : "";
        }

        /// <summary>
        /// 場面 3 のリストの行の後ろに出す「この記憶にいる人　N人」。頭は場面 4 の右上の名の並びと同じ（<see cref="Label"/>）。
        /// まだ誰も照合していない所で「未照合　N人」と出すと、その人の記憶に居る人の数だとは読めなかった
        /// </summary>
        public static string Present(int people)
        {
            return Label + "　" + people + "人";
        }

        /// <summary>names の中でまだ into に無い名を後ろへ入れる。空の名は入れない</summary>
        public static void Gather(List<string> into, string[] names)
        {
            if (into == null || names == null) return;
            foreach (var name in names)
                if (!string.IsNullOrEmpty(name) && !into.Contains(name)) into.Add(name);
        }
    }
}
