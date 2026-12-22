using System.Text;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 右上の行から字が1つずつ見えなくなる進み方。行を出してからの秒でどの字が見えているかと全体の透明度が決まる。
    ///
    /// 名前の鉤括弧は最後まで残す。空白は数えない。順番は行の文字から決めるので同じ行なら毎回同じ順になる。
    /// string.GetHashCodeは実行環境で値が変わるので使わない。
    /// 見えない字も文字列に残して<c>&lt;alpha=#00&gt;</c>で透明にする。文字列から消すと残った字の位置が動く
    /// </summary>
    public sealed class RowDrain
    {
        public const char Open = '『';
        public const char Close = '』';

        /// <summary>この後の字を透明にするタグ</summary>
        public const string Hide = "<alpha=#00>";
        /// <summary>この後の字を見えるようにするタグ</summary>
        public const string Show = "<alpha=#FF>";

        readonly string row;
        readonly float hold;
        readonly float drain;
        readonly float empty;
        readonly float fade;
        /// <summary>それぞれの字が何番目に見えなくなるか。最後まで残す字と空白は-1</summary>
        readonly int[] ranks;

        /// <summary>
        /// holdは字がそろったままの秒、drainは字がすべて見えなくなるまでの秒、emptyは鉤括弧だけの秒、fadeは全体が透明になるまでの秒。
        /// 負の秒は0と読む
        /// </summary>
        public RowDrain(string row, float hold, float drain, float empty, float fade)
        {
            this.row = row ?? string.Empty;
            this.hold = Mathf.Max(0f, hold);
            this.drain = Mathf.Max(0f, drain);
            this.empty = Mathf.Max(0f, empty);
            this.fade = Mathf.Max(0f, fade);
            ranks = new int[this.row.Length];
            Count = Rank(this.row, ranks);
        }

        /// <summary>見えなくなる字の数。鉤括弧と空白は入らない</summary>
        public int Count { get; private set; }

        /// <summary>行を出してから消えるまでの秒</summary>
        public float Total { get { return hold + drain + empty + fade; } }

        /// <summary>行を出してからseconds秒で見えなくなっている字の数</summary>
        public int Gone(float seconds)
        {
            if (seconds < hold) return 0;
            if (seconds >= hold + drain) return Count;
            return Mathf.Clamp(Mathf.FloorToInt((seconds - hold) / drain * Count), 0, Count);
        }

        /// <summary>行を出してからseconds秒の全体の透明度。1で見えていて0で消えている</summary>
        public float Alpha(float seconds)
        {
            var from = hold + drain + empty;
            if (seconds < from) return 1f;
            return fade > 0f ? 1f - Mathf.Clamp01((seconds - from) / fade) : 0f;
        }

        /// <summary>
        /// gone個の字が見えなくなった行。タグは見える字と見えない字が切り替わる所にだけ入れる。
        /// 空白はどちらでも見た目が同じなのでそこでは切り替えない
        /// </summary>
        public string Text(int gone)
        {
            var made = new StringBuilder(row.Length + Hide.Length * 4);
            var hidden = false;
            for (var i = 0; i < row.Length; i++)
            {
                if (!char.IsWhiteSpace(row[i]))
                {
                    var hide = ranks[i] >= 0 && ranks[i] < gone;
                    if (hide != hidden) made.Append(hide ? Hide : Show);
                    hidden = hide;
                }
                made.Append(row[i]);
            }
            return made.ToString();
        }

        /// <summary>見えなくなる順番をranksに入れて見えなくなる字の数を返す</summary>
        static int Rank(string row, int[] ranks)
        {
            var count = 0;
            // 行の文字から種を決める（FNV-1a）
            var seed = 2166136261u;
            var places = new int[row.Length];
            for (var i = 0; i < row.Length; i++)
            {
                seed = unchecked((seed ^ row[i]) * 16777619u);
                ranks[i] = -1;
                if (row[i] == Open || row[i] == Close || char.IsWhiteSpace(row[i])) continue;
                places[count++] = i;
            }
            // xorshiftは種が0だと0しか返さない
            if (seed == 0u) seed = 1u;
            for (var i = count - 1; i > 0; i--)
            {
                seed ^= seed << 13;
                seed ^= seed >> 17;
                seed ^= seed << 5;
                var j = (int)(seed % (uint)(i + 1));
                var kept = places[i];
                places[i] = places[j];
                places[j] = kept;
            }
            for (var i = 0; i < count; i++) ranks[places[i]] = i;
            return count;
        }
    }
}
