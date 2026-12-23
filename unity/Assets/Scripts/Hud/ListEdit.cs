using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// リストの枠で、送った先のページが今のページの1行の値だけを替えた物の時に、その行の字を端末で打ち直すように見せる文を組む。
    /// 後ろから1字ずつ消し、間を置いてから新しい値を1字ずつ入れる。場面5で期間の指定が外れる所がこれに当たる。
    /// 一度に差し替えると1行だけの違いに気づかない
    /// </summary>
    public static class ListEdit
    {
        /// <summary>行の見出しと値の間</summary>
        const string Colon = ": ";
        /// <summary>1字を消す秒、消しきってから打ち始めるまでの秒、1字を打つ秒、打ち終えてから送れるまでの秒</summary>
        public const float Erase = 0.045f, Gap = 0.35f, Type = 0.13f, Rest = 0.3f;

        /// <summary>
        /// fromからtoへ1行の値だけが替わるか。rowは替わる行、keepは残す字の数（見出しを含む）。
        /// 行の数が違う、2行以上が違う、見出しが違う時はfalse
        /// </summary>
        public static bool Between(string from, string to, out int row, out int keep)
        {
            row = -1;
            keep = 0;
            if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return false;
            var a = from.Split('\n');
            var b = to.Split('\n');
            if (a.Length != b.Length) return false;
            for (var i = 0; i < a.Length; i++)
            {
                if (a[i] == b[i]) continue;
                if (row >= 0) return false;
                row = i;
            }
            if (row < 0) return false;
            var head = a[row].IndexOf(Colon, System.StringComparison.Ordinal);
            if (head < 0) return false;
            keep = head + Colon.Length;
            if (b[row].Length >= keep && string.CompareOrdinal(a[row], 0, b[row], 0, keep) == 0) return true;
            row = -1;
            return false;
        }

        /// <summary>打ち直しにかかる秒</summary>
        public static float Seconds(string from, string to)
        {
            int row, keep;
            if (!Between(from, to, out row, out keep)) return 0f;
            return (from.Split('\n')[row].Length - keep) * Erase + Gap + (to.Split('\n')[row].Length - keep) * Type + Rest;
        }

        /// <summary>打ち直し始めてからt秒の文。1行の値だけが替わる物でなければto</summary>
        public static string At(string from, string to, float t)
        {
            int row, keep;
            if (!Between(from, to, out row, out keep)) return to;
            var rows = to.Split('\n');
            var old = from.Split('\n')[row];
            var erasing = (old.Length - keep) * Erase;
            if (t < erasing) rows[row] = old.Substring(0, old.Length - Mathf.Min(old.Length - keep, Mathf.FloorToInt(Mathf.Max(0f, t) / Erase)));
            else
            {
                var typed = t < erasing + Gap ? 0 : Mathf.FloorToInt((t - erasing - Gap) / Type) + 1;
                rows[row] = rows[row].Substring(0, Mathf.Min(rows[row].Length, keep + typed));
            }
            return string.Join("\n", rows);
        }
    }
}
