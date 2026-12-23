using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面10で名を呼ばれた所の右上の行を頭から1字ずつ出す文字列。
    /// 行は右揃えなのでまだ出していない字も透明にして入れておく（<see cref="RowDrain.Hide"/>）。省くと字が増えるたびに行の頭が動く
    /// </summary>
    public static class RowType
    {
        /// <summary>出し始めてからt秒で出ている字の数。seconds秒で全部出る。空白も1字として数える</summary>
        public static int Shown(float t, float seconds, int length)
        {
            if (t < 0f || length <= 0) return 0;
            if (seconds <= 0f || t >= seconds) return length;
            return Mathf.Clamp(Mathf.FloorToInt(length * t / seconds) + 1, 1, length);
        }

        /// <summary>名の入る鉤括弧だけが見える形。ほかの字は透明にする。まだ名が無い時の行</summary>
        public static string Frame(string row)
        {
            return Named(row, 0);
        }

        /// <summary>鉤括弧と空白を除いた字の数</summary>
        public static int Letters(string row)
        {
            var n = 0;
            if (row != null) foreach (var c in row) if (Counts(c)) n++;
            return n;
        }

        /// <summary>
        /// 鉤括弧が先に見えている行へ字を入れていく形。名（鉤括弧の中）から先に入れ、その後で残りを頭から入れる。shownは入れた字の数。
        /// 全部入ったらタグの無いrowそのもの
        /// </summary>
        public static string Named(string row, int shown)
        {
            if (string.IsNullOrEmpty(row)) return string.Empty;
            if (shown >= Letters(row)) return row;
            var open = row.IndexOf(RowDrain.Open);
            var close = row.IndexOf(RowDrain.Close);
            var name = 0;
            for (var i = open + 1; i < close; i++) if (Counts(row[i])) name++;
            var made = new System.Text.StringBuilder(row.Length + RowDrain.Hide.Length * 6);
            var hidden = false;
            int inside = 0, outside = 0;
            for (var i = 0; i < row.Length; i++)
            {
                if (!char.IsWhiteSpace(row[i]))
                {
                    var show = !Counts(row[i]) || (i > open && i < close ? inside++ < shown : outside++ < shown - name);
                    if (show == hidden) made.Append(show ? RowDrain.Show : RowDrain.Hide);
                    hidden = !show;
                }
                made.Append(row[i]);
            }
            return made.ToString();
        }

        static bool Counts(char c)
        {
            return c != RowDrain.Open && c != RowDrain.Close && !char.IsWhiteSpace(c);
        }

        /// <summary>行rowを頭からshown字まで出した形。残りの字は透明にする。全部出たらタグの無いrowそのもの</summary>
        public static string Upto(string row, int shown)
        {
            if (string.IsNullOrEmpty(row)) return string.Empty;
            if (shown >= row.Length) return row;
            if (shown <= 0) return RowDrain.Hide + row;
            return row.Substring(0, shown) + RowDrain.Hide + row.Substring(shown);
        }
    }
}
