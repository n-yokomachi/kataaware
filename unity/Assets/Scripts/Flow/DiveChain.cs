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
    /// `切断` は初め `潜る` の 0.85 倍の大きさで押せず（<see cref="CutStart"/>）、**利用者と照合した人が増えるたびに**大きくなって、
    /// goal 人で `潜る` と同じ大きさになり、そこから押せる（<see cref="Collated"/>）。
    /// 主人公は誰かの記憶に自分の姿を探して潜っている。まだ照合していない人が多く居る記憶を選ぶと、少ない人数で帰る口が開く。
    /// 人を渡っただけでは大きくならない。
    /// goal 人の手前まで来てから、照合しても人数の増えない記憶が続いた時も押せるようになる（<see cref="Settle"/>）。
    /// 照合した人が増えないまま <see cref="Most"/> 回続けて渡った時も押せるようになる（<see cref="Hop"/>）
    /// </summary>
    public sealed class DiveChain
    {
        /// <summary>
        /// `切断` の初めの大きさ。`潜る` を 1 として。PS1 風のフィルターを通しても字に読める大きさから始める
        /// （二行目の字 0.74 の 0.85 倍で、1920x1080 のブラウザで縦 9 画素ほど。0.4 倍だと縦 4 画素ほどで、灰色の点に見える）。
        /// 押せない事は、灰色と、`潜る` より小さい事で見せる
        /// </summary>
        public const float CutStart = 0.85f;

        /// <summary>
        /// `切断` が押せるようになる、照合した人の数の既定。板の「未照合」の多い人を選び続けると 5〜7 つ、
        /// 少ない人を選び続けても 6〜7 つの記憶で届く数（DiveRosterRouteTests）
        /// </summary>
        public const int Goal = 9;

        /// <summary>照合を終えても人数の増えない記憶がこの数だけ続いたら、goal 人に届かなくても `切断` が押せるようになる（<see cref="Settle"/>）</summary>
        public const int Stall = 2;

        /// <summary>
        /// 一つの記憶に居る人のいちばん多い数。goal 人までこの人数の内に来ると、次の記憶の照合で届くかも知れない。
        /// 増えない記憶を数えるのはそこから。それより手前で `切断` が押せるようになると、まだ照合していない人の多い内に帰る口が開く
        /// </summary>
        public const int Reach = 3;

        /// <summary>
        /// 照合した人が増えないまま続けて渡った回数がこの数に届いたら、goal 人に届かなくても `切断` が押せるようになる（<see cref="Hop"/>）。
        /// 同じ人へ戻った分も数え、照合した人が増えたら 0 へ戻す。
        /// 照合を待たずに渡り続ける遊び方では、照合した人が増えない。その遊び方でも場面 5 へ進める。
        /// 渡った回数の全部を数えていた頃は、照合しながら渡っていても、6 人の所で先に開く事があった（2026-12-25 の再生の評価）
        /// </summary>
        public const int Most = 6;

        readonly int count;
        readonly int[] listed;
        readonly int goal;
        readonly int span;
        readonly System.Random random;
        readonly HashSet<int> visited = new HashSet<int>();
        int opened = -1;
        /// <summary>照合を終えても人数の増えなかった記憶が、いま続いている数</summary>
        int stalled;
        /// <summary>照合した人が増えないまま続けて渡った回数（<see cref="Most"/>）。セーブに残す</summary>
        public int Barren { get; private set; }

        public int Current { get; private set; }

        /// <summary>
        /// これまでに頭を借りた人の数。最初の一人を 0 として数える。
        ///
        /// **同じ人へ戻っても増えない。** 一度見た記憶をもう一度流し直しているだけなので、
        /// 渡り歩いた距離にはならない。同じ相手を往復するだけでは目は疲れない
        /// </summary>
        public int Hops { get { return visited.Count - 1; } }

        /// <summary>利用者と照合した人の数（<see cref="Collated"/>）</summary>
        public int People { get; private set; }

        /// <summary>`切断` が押せるようになる、照合した人の数</summary>
        public int Target { get { return goal; } }

        /// <summary>`切断` が押せるようになった時の <see cref="Hops"/>。まだ押せなければ -1</summary>
        public int Opened { get { return opened; } }

        /// <summary>
        /// first は最初に頭を借りる人の番号。一覧に無い番号（負も）なら列の一番上から始める。
        /// span は `切断` が押せるようになってから目の疲れが出きるまでに渡る人数（<see cref="Past"/>）。goal は `切断` が押せるようになる、照合した人の数
        /// </summary>
        public DiveChain(int count, int[] listed, int span, System.Random random, int first = -1, int goal = Goal)
        {
            this.count = count;
            this.listed = listed;
            this.span = Mathf.Max(1, span);
            this.goal = Mathf.Max(1, goal);
            this.random = random;
            Current = first >= 0 && first < count ? first : listed.Length > 0 ? listed[0] : 0;
            visited.Add(Current);
        }

        /// <summary>`切断` が押せるか。照合した人が goal 人に届いた後か、増えない記憶が続いた後（<see cref="Settle"/>）か、増えないまま <see cref="Most"/> 回渡った後</summary>
        public bool CanCut { get { return opened >= 0; } }

        /// <summary>i 番の人の頭をもう借りたか。いま借りている人も含む</summary>
        public bool Visited(int i) { return visited.Contains(i); }

        /// <summary>`切断` の大きさ。照合した人の数で育ち、押せるようになったら `潜る` と同じ大きさ</summary>
        public float CutSize { get { return CanCut ? 1f : Mathf.Lerp(CutStart, 1f, Mathf.Clamp01((float)People / goal)); } }

        /// <summary>
        /// 利用者と照合した人が people 人になった。減らす事は無い。goal 人に届いた時の <see cref="Hops"/> を覚える（<see cref="Opened"/>）。
        /// at は、もう届いていた道筋を辿り直す時に渡す、届いた時の Hops（セーブから戻す時）。負なら今の Hops
        /// </summary>
        public void Collated(int people, int at = -1)
        {
            if (people > People) Barren = 0;
            People = Mathf.Max(People, people);
            if (opened < 0 && People >= goal) opened = at >= 0 ? Mathf.Min(at, Hops) : Hops;
        }

        /// <summary>
        /// セーブから戻す時に、`切断` が押せるようになっていた道筋を押せる形へ戻す。at はその時の Hops（<see cref="Opened"/>）。負なら何もしない。
        /// goal 人に届く前に押せるようになっていた時（<see cref="Settle"/>）は、人数からは戻せない。
        /// barren は、照合した人が増えないまま続けて渡っていた回数（<see cref="Barren"/>）
        /// </summary>
        public void Reopen(int at, int barren = 0)
        {
            if (at >= 0) opened = Mathf.Min(at, Hops);
            Barren = Mathf.Max(0, barren);
        }

        /// <summary>
        /// 記憶を一つ照合し終えた。people はその後の、利用者と照合した人の数（<see cref="Collated"/>）。
        ///
        /// **照合しても人数の増えない記憶が <see cref="Stall"/> つ続いたら、goal 人に届かなくても `切断` が押せるようになる。**
        /// その記憶に居る人がみな、もう照合した人だった時。あと一人二人の所で、もう照合した人ばかりの記憶を渡り続けても帰る口が開く。
        /// 数えるのは goal 人まで <see cref="Reach"/> 人の内に来てから。続いた数は、人数が増えると 0 へ戻る。セーブには入れない
        /// </summary>
        public void Settle(int people)
        {
            stalled = people > People ? 0 : stalled + 1;
            Collated(people);
            if (opened < 0 && People + Reach >= goal && stalled >= Stall) opened = Hops;
        }

        /// <summary>`切断` が押せるようになってから、さらに渡った人数。まだ押せなければ 0。場面 5 の明けの眩暈へ渡す</summary>
        public int Beyond { get { return opened < 0 ? 0 : Hops - opened; } }

        /// <summary>
        /// `切断` が押せるようになってから、さらにどれだけ渡ったか。0 から 1。
        ///
        /// **目の疲れはここからしか出さない。** 押せるようになるまでは素のままで、
        /// そこから先、もう span 人ぶん渡るあいだで 0 から 1 へ上がる。早くから出すと記憶の中の物が見えない。
        /// 帰る口が開いてもなお潜り続けたぶんだけ目が利かなくなる、という形
        /// </summary>
        public float Past { get { return Mathf.Clamp01((float)Beyond / span); } }

        /// <summary>
        /// 照合を終えた記憶 matched に居た人。links[i] は i 番の記憶に見える人の飛び先。同じ人は1回だけ数える。
        /// 一覧に居ない飛び先は数えない（右上の並びに名が出ない人）
        /// </summary>
        public static HashSet<int> Checked(int[][] links, IEnumerable<int> matched)
        {
            var people = new HashSet<int>();
            if (links == null || matched == null) return people;
            foreach (var m in matched)
            {
                if (m < 0 || m >= links.Length || links[m] == null) continue;
                foreach (var who in links[m])
                    if (who >= 0 && who < links.Length) people.Add(who);
            }
            return people;
        }

        /// <summary>memory 番の記憶に居る人のうち、まだ照合していない人（people に無い人）の数。板の「未照合　N人」と同じ数</summary>
        public static int Fresh(int memory, int[][] links, ICollection<int> people)
        {
            if (links == null || memory < 0 || memory >= links.Length || links[memory] == null) return 0;
            var n = 0;
            foreach (var who in links[memory])
                if (who >= 0 && who < links.Length && !people.Contains(who)) n++;
            return n;
        }

        /// <summary>
        /// from 番の記憶から見える人を辿って、まだ照合していない人の居る記憶へ着くまでに渡る人数。
        /// from 番の記憶そのものに居れば 0。着けなければ -1。people はもう照合した人（<see cref="Checked"/>）
        /// </summary>
        public static int ToFresh(int from, int[][] links, ICollection<int> people)
        {
            if (links == null || from < 0 || from >= links.Length) return -1;
            var hops = new Dictionary<int, int> { { from, 0 } };
            var next = new Queue<int>();
            next.Enqueue(from);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                if (Fresh(at, links, people) > 0) return hops[at];
                if (links[at] == null) continue;
                foreach (var to in links[at])
                {
                    if (to < 0 || to >= links.Length || hops.ContainsKey(to)) continue;
                    hops[to] = hops[at] + 1;
                    next.Enqueue(to);
                }
            }
            return -1;
        }

        /// <summary>
        /// from の記憶のうち、まだ照合していない人の居る記憶までがいちばん近い物の、from での位置（<see cref="ToFresh"/>）。
        /// 同じ近さなら前の物。どれからも着けなければ -1
        /// </summary>
        public static int Nearest(IList<int> from, int[][] links, ICollection<int> people)
        {
            var best = -1;
            var near = -1;
            for (var i = 0; from != null && i < from.Count; i++)
            {
                var far = ToFresh(from[i], links, people);
                if (far < 0 || (near >= 0 && far >= near)) continue;
                best = i;
                near = far;
            }
            return best;
        }

        /// <summary>
        /// memory 番の記憶に見える人のうち、照合を進めるなら次に潜る人の番号。その人の記憶に、まだ照合していない人がいちばん多く居る人。
        /// 同じ数なら前の人。誰の記憶にも居なければ、居る記憶へいちばん近い人。行き止まりなら -1。people はもう照合した人（<see cref="Checked"/>）。
        /// この人を辿れば、どこから始めても <see cref="Goal"/> 人の照合で `切断` が開く（DiveRosterRouteTests）
        /// </summary>
        public static int Toward(int memory, int[][] links, ICollection<int> people)
        {
            if (links == null || memory < 0 || memory >= links.Length || links[memory] == null) return -1;
            var best = -1;
            var most = 0;
            foreach (var to in links[memory])
            {
                var fresh = Fresh(to, links, people);
                if (fresh <= most) continue;
                best = to;
                most = fresh;
            }
            if (best >= 0) return best;
            var near = Nearest(links[memory], links, people);
            return near < 0 ? -1 : links[memory][near];
        }

        /// <summary>
        /// 行き止まりか。`切断` がまだ押せず、今の記憶から見える人を辿っても、まだ照合していない人の居る記憶へ着けない。
        /// 場面 3 のリストで電車・台所・教室の人を選んで始めると、見える人を辿るだけでは `切断` の人数に届かない。
        /// この時は場面 3 と同じリストを開いて選び直す（DiveDirector）。people はもう照合した人（<see cref="Checked"/>）
        /// </summary>
        public bool Stranded(int[][] links, ICollection<int> people)
        {
            return !CanCut && ToFresh(Current, links, people) < 0;
        }

        /// <summary>板で選んだ先へ。照合した人が増えないまま続けて渡った回数が <see cref="Most"/> に届いたら `切断` が押せるようになる</summary>
        public void Hop(int target)
        {
            Follow(target);
            Barren++;
            if (opened < 0 && Barren >= Most) opened = Hops;
        }

        /// <summary>もう渡った先を辿り直す（セーブから戻す時）。続けて渡った回数は数えない。回数は <see cref="Reopen"/> で戻す</summary>
        public void Follow(int target)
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
