using System;
using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 渡り歩きの決まり。いま誰の記憶か、次は誰か、`切断` がどれだけ大きいか。
    ///
    /// 最初の一人は場面 3 のリストで選んだ相手（選んでいなければ列の一番上）。プレイヤーが板で選べばそこへ、選ばずに尽きれば
    /// 端末が列の順に、列が尽きれば一覧から無作為に選ぶ。端末は一度潜った人を飛ばすが、
    /// プレイヤーは板で戻ってよい。
    ///
    /// `切断` は初め四割の大きさで押せず、**新しい人の頭へ移るたびに**大きくなって、
    /// threshold 人で `潜る` と同じ大きさになり、そこから押せる。
    /// 一度潜った人へ戻っても大きさは変わらない
    /// </summary>
    public sealed class DiveChain
    {
        /// <summary>`切断` の初めの大きさ。`潜る` を 1 として</summary>
        public const float CutStart = 0.4f;

        readonly int count;
        readonly int[] listed;
        readonly int threshold;
        readonly System.Random random;
        readonly HashSet<int> visited = new HashSet<int>();

        public int Current { get; private set; }

        /// <summary>
        /// これまでに頭を借りた人の数。最初の一人を 0 として数える。
        ///
        /// **同じ人へ戻っても増えない。** 一度見た記憶をもう一度流し直しているだけなので、
        /// 渡り歩いた距離にはならない。増える作りにしていたが、同じ相手を往復するだけで
        /// 目が利かなくなり `切断` が育つのはおかしいと差し戻された
        /// </summary>
        public int Hops { get { return visited.Count - 1; } }

        /// <summary>first は最初に頭を借りる人の番号。一覧に無い番号（負も）なら列の一番上から始める</summary>
        public DiveChain(int count, int[] listed, int threshold, System.Random random, int first = -1)
        {
            this.count = count;
            this.listed = listed;
            this.threshold = Mathf.Max(1, threshold);
            this.random = random;
            Current = first >= 0 && first < count ? first : listed.Length > 0 ? listed[0] : 0;
            visited.Add(Current);
        }

        public bool CanCut { get { return Hops >= threshold; } }

        /// <summary>i 番の人の頭をもう借りたか。いま借りている人も含む</summary>
        public bool Visited(int i) { return visited.Contains(i); }

        public float CutSize { get { return Mathf.Lerp(CutStart, 1f, Mathf.Clamp01((float)Hops / threshold)); } }

        /// <summary>
        /// `切断` が押せるようになってから、さらにどれだけ渡ったか。0 から 1。
        ///
        /// **目の疲れはここからしか出さない。** `切断` が育つのに合わせて疲れも上げていたが、
        /// 三度続けて「まだ早い」と差し戻された。threshold 人に届くまでは素のままで、
        /// そこから先、もう threshold 人ぶん渡るあいだで 0 から 1 へ上がる。
        /// 帰る口が開いてもなお潜り続けたぶんだけ目が利かなくなる、という形
        /// </summary>
        public float Past { get { return Mathf.Clamp01((float)(Hops - threshold) / threshold); } }

        /// <summary>
        /// from 番の記憶から、まだ頭を借りていない人へ辿り着けるか。links[i] は i 番の記憶に見える人の飛び先。
        /// もう頭を借りた人の記憶を通った先も数える
        /// </summary>
        public static bool ReachesNew(int from, int[][] links, ICollection<int> visited)
        {
            if (links == null) return true;
            var seen = new HashSet<int> { from };
            var next = new Queue<int>();
            next.Enqueue(from);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                if (at < 0 || at >= links.Length || links[at] == null) continue;
                foreach (var to in links[at])
                {
                    if (to < 0 || to >= links.Length || !seen.Add(to)) continue;
                    if (!visited.Contains(to)) return true;
                    next.Enqueue(to);
                }
            }
            return false;
        }

        /// <summary>
        /// 行き止まりか。`切断` がまだ押せず、今の記憶から新しい人へ辿り着けない。
        /// 場面 3 のリストで台所や教室の人を選んで始めると、見える人を辿るだけでは `切断` の人数に届かない。
        /// この時は場面 3 と同じリストを開いて選び直す（DiveDirector）。links が無ければ行き止まりにしない
        /// </summary>
        public bool Stranded(int[][] links)
        {
            return !CanCut && !ReachesNew(Current, links, visited);
        }

        /// <summary>板で選んだ先へ</summary>
        public void Hop(int target)
        {
            Current = Mathf.Clamp(target, 0, count - 1);
            visited.Add(Current);
        }

        /// <summary>尽きたので端末が選ぶ</summary>
        public void Next()
        {
            for (var i = 0; i < listed.Length; i++)
                if (!visited.Contains(listed[i])) { Hop(listed[i]); return; }
            var rest = new List<int>();
            for (var i = 0; i < count; i++) if (!visited.Contains(i)) rest.Add(i);
            if (rest.Count == 0) { Hop(random.Next(count)); return; }
            Hop(rest[random.Next(rest.Count)]);
        }
    }
}
