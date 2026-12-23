using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// リストの枠で、送った先のページが今のページの行の値だけを替えた物の時に、その行の字を端末で打ち直すように見せる文を組む。
    /// 替わる行の値を下の行から順に、手を止めずに後ろから1字ずつ消し、間を置いてから新しい値を下の行から1字ずつ入れる。
    /// 場面5で距離と期間の指定が続けて外れる所がこれに当たる。一度に差し替えると行の違いに気づかない
    /// </summary>
    public static class ListEdit
    {
        /// <summary>行の見出しと値の間</summary>
        const string Colon = ": ";
        /// <summary>1字を消す秒、消しきってから打ち始めるまでの秒、1字を打つ秒、打ち終えてから送れるまでの秒</summary>
        public const float Erase = 0.03f, Gap = 0.3f, Type = 0.08f, Rest = 0.4f;

        /// <summary>
        /// fromからtoへ行の値だけが替わる時、替わる行の番号を下の行から並べて返す。
        /// 行の数が違う、同じ文、見出しの無い行や見出しの違う行が替わる時はnull
        /// </summary>
        public static List<int> Rows(string from, string to)
        {
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return null;
            var a = from.Split('\n');
            var b = to.Split('\n');
            if (a.Length != b.Length) return null;
            var rows = new List<int>();
            for (var i = a.Length - 1; i >= 0; i--)
            {
                if (a[i] == b[i]) continue;
                var keep = Keep(a[i]);
                if (keep == 0 || b[i].Length < keep || string.CompareOrdinal(a[i], 0, b[i], 0, keep) != 0) return null;
                rows.Add(i);
            }
            return rows.Count > 0 ? rows : null;
        }

        /// <summary>残す字の数（見出しと間）。見出しが無ければ0</summary>
        static int Keep(string row)
        {
            var head = row.IndexOf(Colon, System.StringComparison.Ordinal);
            return head < 0 ? 0 : head + Colon.Length;
        }

        /// <summary>打ち直しにかかる秒。行の値だけが替わる物でなければ0</summary>
        public static float Seconds(string from, string to)
        {
            var rows = Rows(from, to);
            if (rows == null) return 0f;
            return Values(from, rows) * Erase + Gap + Values(to, rows) * Type + Rest;
        }

        /// <summary>rowsの行の値の字の数の合計</summary>
        static int Values(string text, List<int> rows)
        {
            var lines = text.Split('\n');
            var n = 0;
            foreach (var row in rows) n += lines[row].Length - Keep(lines[row]);
            return n;
        }

        /// <summary>打ち直し始めてからt秒の文。行の値だけが替わる物でなければto</summary>
        public static string At(string from, string to, float t)
        {
            int row;
            return At(from, to, t, out row);
        }

        /// <summary>打ち直し始めてからt秒の文。rowは今消しているか打っている行。打ち直しでなければ-1</summary>
        public static string At(string from, string to, float t, out int row)
        {
            row = -1;
            var rows = Rows(from, to);
            if (rows == null) return to;
            var erasing = Values(from, rows) * Erase;
            var typing = t >= erasing;
            var lines = from.Split('\n');
            var next = to.Split('\n');
            var left = typing
                ? (t < erasing + Gap ? 0 : Mathf.FloorToInt((t - erasing - Gap) / Type) + 1)
                : Mathf.FloorToInt(Mathf.Max(0f, t) / Erase);
            row = rows[0];
            foreach (var i in rows)
            {
                var keep = Keep(lines[i]);
                var whole = typing ? next[i] : lines[i];
                var n = Mathf.Min(left, whole.Length - keep);
                if (n > 0) row = i;
                left -= n;
                lines[i] = whole.Substring(0, typing ? keep + n : whole.Length - n);
            }
            return string.Join("\n", lines);
        }
    }
}
