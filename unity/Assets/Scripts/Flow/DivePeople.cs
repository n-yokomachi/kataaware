using System.Text;

namespace HalfAware
{
    /// <summary>
    /// 場面4の右上の行の下に出す、その記憶で板が出る人の名の並び。
    ///
    /// まだ誰か分からない人は空の名（<see cref="Blank"/>）で出す。目を留めるか声を聞くと名が入り、もう頭を借りた人は薄い色になる。
    /// 主人公は「誰かの記憶に自分の姿を探して」潜っている。全員の名が入れば、この記憶に自分は居なかったと字幕なしで分かる。
    /// 空の名が残っていれば、まだ目を留めていない人が居ると分かり、薄い名は潜る相手を選ぶ手がかりになる。
    ///
    /// 空の名は、場面1と3の「利用者: 『 』」と同じ見せ方。主人公の名の欄と違って、カーソルは付けない。
    /// 誰が分かったかと誰の頭を借りたかは、人の番号の桁を立てた一つの数で受け取る（<see cref="Has"/>）
    /// </summary>
    public static class DivePeople
    {
        /// <summary>並びの頭の見出し</summary>
        public const string Label = "この記憶にいる人";
        /// <summary>まだ誰か分からない人の、空の名</summary>
        public const string Blank = "『　　』";
        /// <summary>並びの行の字の大きさ。記憶の主の行より小さくして、主の行と見分ける</summary>
        public const string Size = "<size=85%>";
        /// <summary>もう頭を借りた人の名を薄くする TextMeshPro のタグ。元へ戻すのは <see cref="RowDrain.Show"/></summary>
        public const string Dim = "<alpha=#66>";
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

        /// <summary>
        /// 名の並びの一行。known は名が分かった人、dived はもう頭を借りた人（names の番号の桁）。
        /// 頭を借りた人は、この記憶で目を留めていなくても名を出す。人が居なければ空
        /// </summary>
        public static string Line(string[] names, int known, int dived)
        {
            if (names == null || names.Length == 0) return "";
            var line = new StringBuilder(Size);
            line.Append(Label).Append('　');
            for (var i = 0; i < names.Length; i++)
            {
                var been = Has(dived, i);
                if (been) line.Append(Dim);
                if (been || Has(known, i)) line.Append(RowDrain.Open).Append(names[i]).Append(RowDrain.Close);
                else line.Append(Blank);
                if (been) line.Append(RowDrain.Show);
            }
            return line.ToString();
        }

        /// <summary>右上に出す字。一行目は記憶の主の行 row、二行目は名の並び。人が居なければ row だけ</summary>
        public static string Caption(string row, string[] names, int known, int dived)
        {
            var people = Line(names, known, dived);
            return people.Length == 0 ? row ?? "" : (row ?? "") + "\n" + people;
        }
    }
}
