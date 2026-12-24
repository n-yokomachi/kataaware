using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;

namespace HalfAware.Tests
{
    /// <summary>
    /// 場面 4 の渡り歩きの道が詰まらないかを、書き出した一覧（<c>DiveRoster.asset</c>）で見る。
    /// 設計書 6 節の「どの記憶にも、別の場所の人が一人は見える」の四つと、場所を一方向に渡ること。
    ///
    /// **出る口は見える人しか無い。** 端末が勝手に次を選ぶ作りをやめたので、
    /// 見える人（<see cref="DiveEntry.seen"/>）の飛び先が道のすべてになる。
    /// 公営住宅の四人の間でしか行き来できず、エレナから先へ進めないと差し戻された
    /// </summary>
    public class DiveRosterRouteTests
    {
        const string Path = "Assets/Data/DiveRoster.asset";

        /// <summary>
        /// `切断` が `潜る` と同じ大きさになる人数。<c>DiveDirector.cutAfter</c> の既定値で、
        /// 作り込みの設計（2026-12-14）3.2 節の 1 の 6。場面の Director は組み立てが置くので、ここからは読めない。
        /// 変えるなら両方を直す
        /// </summary>
        const int CutAfter = 6;

        static DiveRoster Load()
        {
            var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(Path);
            Assert.That(roster, Is.Not.Null, Path + " が無い。HalfAware/Write the dive roster を走らせる");
            return roster;
        }

        /// <summary>場所の並び。公営住宅 → 公園 → 電車 → 台所 → 教室。前の場所へは戻らない</summary>
        static int Order(string place)
        {
            return System.Array.IndexOf(DiveIds.Places, place);
        }

        /// <summary>
        /// from から辿り着ける記憶と、そこまでに渡る人数。
        /// <paramref name="within"/> を渡すと、その場所の中の記憶だけを通る
        /// </summary>
        static Dictionary<int, int> Reach(DiveRoster roster, int from, string within = null)
        {
            var hops = new Dictionary<int, int> { { from, 0 } };
            var next = new Queue<int>();
            next.Enqueue(from);
            while (next.Count > 0)
            {
                var at = next.Dequeue();
                var seen = roster[at].seen;
                if (seen == null) continue;
                foreach (var who in seen)
                {
                    var to = who.target;
                    if (to < 0 || to >= roster.Count || hops.ContainsKey(to)) continue;
                    if (within != null && roster[to].place != within) continue;
                    hops[to] = hops[at] + 1;
                    next.Enqueue(to);
                }
            }
            return hops;
        }

        static List<int> In(DiveRoster roster, string place)
        {
            var all = new List<int>();
            for (var i = 0; i < roster.Count; i++)
                if (roster[i].place == place) all.Add(i);
            return all;
        }

        // どの記憶も五つの場所のどれかにいる。並びに無い場所があると、以下の試験が素通りする
        [Test]
        public void EveryMemoryStandsInOneOfTheFivePlaces()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
                Assert.That(Order(roster[i].place), Is.GreaterThanOrEqualTo(0),
                    i + " 番の場所 " + roster[i].place + " が DiveIds.Places に無い");
        }

        // 場所の中では今までどおり互いに行き来できる。同じ場所の人を渡るだけで、
        // その場所のどの記憶へも、どの記憶からも辿り着ける
        [Test]
        public void MemoriesInAPlaceReachEachOther()
        {
            var roster = Load();
            foreach (var place in DiveIds.Places)
            {
                var members = In(roster, place);
                Assert.That(members, Is.Not.Empty, place + " に記憶が無い");
                foreach (var from in members)
                {
                    var reach = Reach(roster, from, place);
                    foreach (var to in members)
                        Assert.That(reach.ContainsKey(to), Is.True,
                            place + " の中で " + from + " 番から " + to + " 番へ辿り着けない");
                }
            }
        }

        // 最後の場所（教室）のほかは、どこか一つの記憶から次の場所の人が見える。
        // 無ければその場所で輪が閉じて、そこから先へ出られない
        [Test]
        public void EveryPlaceButTheLastSeesSomeoneFromTheNext()
        {
            var roster = Load();
            for (var k = 0; k < DiveIds.Places.Length - 1; k++)
            {
                var here = DiveIds.Places[k];
                var there = DiveIds.Places[k + 1];
                var found = false;
                foreach (var i in In(roster, here))
                    foreach (var who in roster[i].seen)
                        if (who.target >= 0 && who.target < roster.Count && roster[who.target].place == there)
                            found = true;
                Assert.That(found, Is.True, here + " のどの記憶からも " + there + " の人が見えない");
            }
        }

        // 最初の記憶（メイ）から、十六人全員に辿り着ける
        [Test]
        public void EveryoneIsReachableFromTheFirst()
        {
            var roster = Load();
            var reach = Reach(roster, 0);
            for (var i = 0; i < roster.Count; i++)
                Assert.That(reach.ContainsKey(i), Is.True, "0 番から " + i + " 番へ辿り着けない");
        }

        // 最初の記憶から最後の場所へ着くまでに、必ず `切断` が押せる人数を渡っている。
        // 最後の場所で行き止まっても、帰る口は開いている
        [Test]
        public void TheLastPlaceIsAtLeastCutAfterHopsAway()
        {
            var roster = Load();
            var reach = Reach(roster, 0);
            var last = DiveIds.Places[DiveIds.Places.Length - 1];
            var shortest = int.MaxValue;
            foreach (var i in In(roster, last))
            {
                int hops;
                if (reach.TryGetValue(i, out hops) && hops < shortest) shortest = hops;
            }
            Assert.That(shortest, Is.LessThan(int.MaxValue), "0 番から " + last + " へ辿り着けない");
            Assert.That(shortest, Is.GreaterThanOrEqualTo(CutAfter),
                "0 番から " + last + " まで " + shortest + " 人で着いてしまう。切断が押せるのは " + CutAfter + " 人から");
        }

        /// <summary>
        /// 場面 3 のリストの first 番の行から始めて、新しい人を選び続ける歩き方。
        /// 見える人から新しい人へ辿れる間は、いちばん近い新しい人の方へ板で渡る。
        /// 行き止まり（<see cref="DiveChain.Stranded"/>）ではリストを開き、まだ潜っていない行のうち一番上を選ぶ。
        /// 全部潜っていたら一番上の行を選ぶ。返すのは行き止まりでリストを開いた回数。steps 回で切断が押せなければ -1
        /// </summary>
        static int Walk(DiveRoster roster, int first, int steps, out DiveChain chain)
        {
            var links = DiveDirector.Links(roster);
            chain = new DiveChain(roster.Count, DiveIds.Listed, CutAfter, new System.Random(1), first);
            var lists = 0;
            for (var n = 0; n < steps && !chain.CanCut; n++)
            {
                if (chain.Stranded(links))
                {
                    lists++;
                    var pick = DiveIds.Listed[0];
                    foreach (var at in DiveIds.Listed)
                        if (!chain.Visited(at)) { pick = at; break; }
                    chain.Hop(pick);
                    continue;
                }
                chain.Hop(Toward(roster, chain));
            }
            return chain.CanCut ? lists : -1;
        }

        /// <summary>今の記憶に見える人のうち、いちばん近い新しい人へ続く人。行き止まりでない時にだけ呼ぶ</summary>
        static int Toward(DiveRoster roster, DiveChain chain)
        {
            var best = -1;
            var least = int.MaxValue;
            foreach (var who in roster[chain.Current].seen)
            {
                if (who.target < 0 || who.target >= roster.Count) continue;
                foreach (var far in Reach(roster, who.target))
                {
                    if (chain.Visited(far.Key) || far.Value >= least) continue;
                    least = far.Value;
                    best = who.target;
                }
            }
            Assert.That(best, Is.GreaterThanOrEqualTo(0), chain.Current + " 番から新しい人へ辿れない");
            return best;
        }

        // 場面 3 のリストの 6 人のどこから始めても、切断が押せる所まで行ける。
        // 見える人を辿るだけで足りない人から始めた時は、行き止まりでリストを開いて選び直す
        [Test]
        public void FromAnyoneOnTheListTheCutComesWithinReach()
        {
            var roster = Load();
            foreach (var first in DiveIds.Listed)
            {
                DiveChain chain;
                var lists = Walk(roster, first, roster.Count * 4, out chain);
                Assert.That(lists, Is.GreaterThanOrEqualTo(0),
                    first + " 番から始めると、切断が押せる " + CutAfter + " 人へ届かない（" + chain.Hops + " 人で止まる）");
            }
        }

        // 一番上のメイから始めた時は、リストを開かずに切断まで行ける。行き止まりの形は前と同じ遊びを変えない
        [Test]
        public void FromTheTopOfTheListTheListNeverOpens()
        {
            var roster = Load();
            DiveChain chain;
            Assert.AreEqual(0, Walk(roster, DiveIds.Listed[0], roster.Count * 4, out chain));
        }

        // 最後の場所（教室）のリーから始めると、見える人だけでは切断の人数に届かない。リストを開く所が必ず来る
        [Test]
        public void FromTheLastPlaceTheListOpensBeforeTheCut()
        {
            var roster = Load();
            var last = DiveIds.Listed[DiveIds.Listed.Length - 1];
            Assert.That(Reach(roster, last).Count - 1, Is.LessThan(CutAfter), "教室から見える人だけで切断へ届くなら、この試験は要らない");
            DiveChain chain;
            Assert.That(Walk(roster, last, roster.Count * 4, out chain), Is.GreaterThan(0));
        }

        // 行き止まりのリストは場面 3 のモニターと同じ 6 行。もう潜った人の行にだけ印が付く
        [Test]
        public void TheListAtADeadEndMarksWhereSheHasBeen()
        {
            var roster = Load();
            var chain = new DiveChain(roster.Count, DiveIds.Listed, CutAfter, new System.Random(1), DiveIds.Listed[5]);
            chain.Hop(DiveIds.Listed[3]);
            var rows = DiveDirector.ListRows(roster, chain);
            Assert.AreEqual(DiveIds.Listed.Length, rows.Length);
            StringAssert.EndsWith(DivePeople.Been + DivePeople.BeenEnd, rows[5], "印は右上の行と同じ字");
            for (var i = 0; i < rows.Length; i++)
            {
                var row = roster[DiveIds.Listed[i]].row;
                if (i == 3 || i == 5) Assert.AreEqual(DiveDirector.Marked(row), rows[i]);
                else Assert.AreEqual(row, rows[i]);
            }
        }

        // 行き止まりのリストは、まだ潜っていない一番上の行を選んだ形で開く。E を続けて押しても、もう潜った人へ戻らない
        [Test]
        public void TheListOpensOnTheFirstRowSheHasNotBeenTo()
        {
            var chain = new DiveChain(16, DiveIds.Listed, CutAfter, new System.Random(1), DiveIds.Listed[5]);
            Assert.AreEqual(0, DiveDirector.FirstNew(chain), "リーから始めた時は一番上のメイ");
            chain.Hop(DiveIds.Listed[0]);
            chain.Hop(DiveIds.Listed[1]);
            Assert.AreEqual(2, DiveDirector.FirstNew(chain), "メイとハンナへ潜った後はアルベルト");
            foreach (var at in DiveIds.Listed) chain.Hop(at);
            Assert.AreEqual(0, DiveDirector.FirstNew(chain), "全員へ潜った後は一番上");
        }

        // 場所は一方向に渡る。後の場所から前の場所へ戻る道は無い
        // （「つまりプリヤからハンナへのルートは不要」）
        [Test]
        public void NoOneSeenLeadsBackToAnEarlierPlace()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
                foreach (var who in roster[i].seen)
                {
                    if (who.target < 0 || who.target >= roster.Count) continue;
                    Assert.That(Order(roster[who.target].place), Is.GreaterThanOrEqualTo(Order(roster[i].place)),
                        i + " 番（" + roster[i].place + "）の " + who.name + " が前の場所 " +
                        roster[who.target].place + " の " + who.target + " 番へ戻る");
                }
        }
    }
}
