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

        /// <summary>`切断` が押せるようになってから目の疲れが出きるまでに渡る人数。ここで見る道には効かない</summary>
        const int Span = 6;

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

        /// <summary>
        /// 場面 3 のリストの first 番の行から始めて、入った記憶では必ず全員を照合してから渡る歩き方。
        /// most なら板の「未照合」がいちばん多い人へ、そうでなければいちばん少ない人へ渡る（0 人の人は選ばない）。
        /// 見える人の誰の記憶にも照合していない人が居なければ、照合していない人の居る記憶へいちばん近い人へ渡る。
        /// 行き止まり（<see cref="DiveChain.Stranded"/>）ではリストを開き、開いた時に選ばれている行（<see cref="DiveDirector.FirstNew"/>）を選ぶ。
        /// 返すのは行き止まりでリストを開いた回数。切断が押せなければ -1。memories は切断が押せるまでに入った記憶の数（戻った記憶も数える）
        /// </summary>
        static int Walk(DiveRoster roster, int first, bool most, out DiveChain chain, out int memories)
        {
            var links = DiveDirector.Links(roster);
            chain = new DiveChain(roster.Count, DiveIds.Listed, Span, new System.Random(1), first);
            var matched = new List<int>();
            var lists = 0;
            memories = 0;
            for (var n = 0; n < roster.Count * 4; n++)
            {
                var fresh = !matched.Contains(chain.Current);
                if (fresh) matched.Add(chain.Current);
                memories++;
                var people = DiveChain.Checked(links, matched);
                // 照合を終えるのは初めて入った記憶だけ。戻った記憶は数え直さない
                if (fresh) chain.Settle(people.Count);
                if (chain.CanCut) return lists;
                if (chain.Stranded(links, people))
                {
                    lists++;
                    chain.Hop(DiveIds.Listed[DiveDirector.FirstNew(links, people)]);
                    continue;
                }
                chain.Hop(Toward(links, chain.Current, people, most));
            }
            return -1;
        }

        /// <summary>今の記憶に見える人のうち、次に渡る人（<see cref="Walk"/>）。行き止まりでない時にだけ呼ぶ</summary>
        static int Toward(int[][] links, int current, ICollection<int> people, bool most)
        {
            // 多い人を選ぶ歩き方は、大きいピンに従う形と同じ
            if (most) return DiveChain.Toward(current, links, people);
            var best = -1;
            foreach (var to in links[current])
            {
                var fresh = DiveChain.Fresh(to, links, people);
                if (fresh <= 0) continue;
                var had = best < 0 ? 0 : DiveChain.Fresh(best, links, people);
                if (best < 0 || fresh < had) best = to;
            }
            if (best >= 0) return best;
            var near = DiveChain.Nearest(links[current], links, people);
            Assert.That(near, Is.GreaterThanOrEqualTo(0), current + " 番から照合していない人の居る記憶へ辿れない");
            return links[current][near];
        }

        // 場面 3 のリストの 6 人のどこから始めても、選び方がどちらでも、切断が押せる所（照合した人が DiveChain.Goal 人）まで行ける。
        // 見える人を辿るだけで足りない人から始めた時は、行き止まりでリストを開いて選び直す。
        // 大きいピン（DiveChain.Toward）に従えば、増えない渡りが続いて開くより前に、9 人の照合で開く
        [Test]
        public void FromAnyoneOnTheListTheCutComesWithinReach()
        {
            var roster = Load();
            foreach (var first in DiveIds.Listed)
                foreach (var most in new[] { true, false })
                {
                    DiveChain chain;
                    int memories;
                    var lists = Walk(roster, first, most, out chain, out memories);
                    Assert.That(lists, Is.GreaterThanOrEqualTo(0),
                        first + " 番から始めると、切断が押せる " + DiveChain.Goal + " 人へ届かない（" + chain.People + " 人で止まる）");
                    if (most) Assert.That(chain.People, Is.GreaterThanOrEqualTo(DiveChain.Goal),
                        first + " 番からピンに従うと、照合が " + chain.People + " 人のまま切断が開く");
                }
        }

        // 未照合の多い人を選び続けると、少ない人を選び続けるより多くの記憶は要らない。どちらの選び方でも 8 つ目の記憶に入る前に切断が押せる。
        // 8 つ目から先は同じ会話の読み直しが増えて飽きる（2026-12-24 の再生の評価）
        [Test]
        public void ChoosingTheMostUnmatchedIsNeverSlowerAndBothEndBeforeTheEighthMemory()
        {
            var roster = Load();
            var quicker = 0;
            foreach (var first in DiveIds.Listed)
            {
                DiveChain quick, slow;
                int well, poorly;
                Walk(roster, first, true, out quick, out well);
                Walk(roster, first, false, out slow, out poorly);
                Assert.That(well, Is.LessThanOrEqualTo(poorly), first + " 番から: 多い人を選んだ方が記憶を多く要る");
                Assert.That(poorly, Is.LessThan(8), first + " 番から: 少ない人を選び続けると " + poorly + " つの記憶が要る");
                Assert.That(well, Is.GreaterThanOrEqualTo(4), first + " 番から: " + well + " つの記憶で切断が押せてしまう");
                if (well < poorly) quicker++;
            }
            Assert.That(quicker, Is.GreaterThanOrEqualTo(4), "選び方で記憶の数が変わる始め方が少ない");
        }

        // 決まった順（リストの上から、見える人の一人目へ）で回ると、8人のまま増えない記憶が続く。2つ続いた所で切断が押せるようになる
        [Test]
        public void GoingRoundInAFixedOrderTheCutOpensAfterTwoMemoriesThatAddNobody()
        {
            var links = DiveDirector.Links(Load());
            var chain = new DiveChain(links.Length, DiveIds.Listed, Span, new System.Random(1), 0);
            var order = new[] { 0, 1, 8, 15, 9, 10, 2, 3 };
            var matched = new List<int>();
            var opened = -1;
            for (var i = 0; i < order.Length && opened < 0; i++)
            {
                if (i > 0) chain.Hop(order[i]);
                matched.Add(order[i]);
                chain.Settle(DiveChain.Checked(links, matched).Count);
                if (chain.CanCut) opened = i;
            }
            Assert.AreEqual(6, opened, "カルラの記憶で8人になり、ルーカスとアルベルトの記憶で増えない");
            Assert.AreEqual(DiveChain.Goal - 1, chain.People);
        }

        // 一番上のメイから始めた時は、リストを開かずに切断まで行ける
        [Test]
        public void FromTheTopOfTheListTheListNeverOpens()
        {
            var roster = Load();
            DiveChain chain;
            int memories;
            Assert.AreEqual(0, Walk(roster, DiveIds.Listed[0], true, out chain, out memories));
            Assert.AreEqual(0, Walk(roster, DiveIds.Listed[0], false, out chain, out memories));
        }

        // 最後の場所（教室）のリーから始めると、見える人を全部照合しても切断の人数に届かない。リストを開く所が必ず来る
        [Test]
        public void FromTheLastPlaceTheListOpensBeforeTheCut()
        {
            var roster = Load();
            var last = DiveIds.Listed[DiveIds.Listed.Length - 1];
            Assert.That(Reach(roster, last).Count, Is.LessThan(DiveChain.Goal), "教室から辿れる人だけで切断へ届くなら、この試験は要らない");
            DiveChain chain;
            int memories;
            Assert.That(Walk(roster, last, true, out chain, out memories), Is.GreaterThan(0));
        }

        // 曲の先読みと耳鳴りは、次の記憶の照合で切断が押せるようになり得る所から始める（DiveDirector.Readies）。1 つの記憶に居る人のいちばん多い数をそこで使う
        [Test]
        public void NoMemoryShowsMorePeopleThanTheRingAndTheMusicAllowFor()
        {
            var most = 0;
            foreach (var seen in DiveDirector.Links(Load())) most = System.Math.Max(most, seen.Length);
            Assert.AreEqual(DiveChain.Reach, most);
        }

        // 行き止まりのリストは場面 3 のモニターと同じ 6 行。行の後ろの小さい字に、もう潜った人の印と、まだ照合していない人の数が出る
        [Test]
        public void TheListAtADeadEndMarksWhereSheHasBeenAndWhoIsLeft()
        {
            var roster = Load();
            var links = DiveDirector.Links(roster);
            // リーから始めてアイシャへ渡り、2 つの記憶の照合を終えた所。ここで行き止まりになる
            var chain = new DiveChain(roster.Count, DiveIds.Listed, Span, new System.Random(1), DiveIds.Listed[5]);
            chain.Hop(13);
            var people = DiveChain.Checked(links, new[] { DiveIds.Listed[5], 13 });
            Assert.IsTrue(chain.Stranded(links, people));
            var rows = DiveDirector.ListRows(roster);
            Assert.AreEqual(DiveIds.Listed.Length, rows.Length);
            for (var i = 0; i < rows.Length; i++) Assert.AreEqual(roster[DiveIds.Listed[i]].row, rows[i], "行の文には印を入れない");
            var notes = DiveDirector.ListNotes(chain, links, people);
            Assert.AreEqual(rows.Length, notes.Length);
            Assert.AreEqual(DivePeople.Been, notes[5], "リーの記憶の人はもう照合したので印だけ");
            var left = new[] { 1, 3, 2, 2, 2 };
            for (var i = 0; i < left.Length; i++)
            {
                StringAssert.EndsWith(DivePeople.Waiting(left[i]), notes[i], rows[i]);
                StringAssert.DoesNotStartWith(DivePeople.Been, notes[i], "潜っていない行の印は見せない");
            }
        }

        // 場面 3 のリストの行の「この記憶にいる人　N人」は、その人の記憶に入った時に右上へ並ぶ名の数と同じ。場面 3 は一覧を持たないので数を DiveIds に持つ
        [Test]
        public void TheCountsOnTheSceneThreeRowsAreThePeopleNamedInThatMemory()
        {
            var roster = Load();
            var links = DiveDirector.Links(roster);
            var none = new HashSet<int>();
            Assert.AreEqual(DiveIds.Listed.Length, DiveIds.ListedPeople.Length);
            var notes = ConnectDirector.TargetNotes();
            for (var i = 0; i < DiveIds.Listed.Length; i++)
            {
                var at = DiveIds.Listed[i];
                Assert.AreEqual(DivePeople.Names(roster[at].seen).Length, DiveIds.ListedPeople[i], roster[at].row);
                Assert.AreEqual(DiveChain.Fresh(at, links, none), DiveIds.ListedPeople[i], "板の「未照合」と同じ数え方。" + roster[at].row);
                Assert.AreEqual("この記憶にいる人　" + DiveIds.ListedPeople[i] + "人", notes[i]);
            }
        }

        // 場面 3 のリストの見出しは、場面 4 の最初の記憶に入った時の右上の利用者の行と同じ字。選んだ直後に同じ行がもう一度出る
        [Test]
        public void TheSceneThreeHeadingIsTheUserRowOfTheFirstMemory()
        {
            var chain = new DiveChain(Load().Count, DiveIds.Listed, Span, new System.Random(1), DiveIds.Listed[0]);
            Assert.AreEqual(DivePeople.UserLine(false, null, DivePeople.Tally(chain.People, chain.Target, chain.CanCut)), ConnectDirector.TargetHeading());
            Assert.AreEqual("利用者　『　　』　照合　0/9人", ConnectDirector.TargetHeading());
        }

        // 行き止まりのリストは、照合していない人の居る記憶へいちばん近い行を選んだ形で開く。E を続けて押しても、照合の増えない記憶へ戻らない
        [Test]
        public void TheListOpensOnTheRowNearestToSomeoneUnmatched()
        {
            var roster = Load();
            var links = DiveDirector.Links(roster);
            Assert.AreEqual(0, DiveDirector.FirstNew(links, DiveChain.Checked(links, new int[0])), "誰も照合していなければ一番上のメイ");
            // リー・アイシャ・マテオの記憶を照合し終えた行き止まり。メイの記憶にハンナが居る
            Assert.AreEqual(0, DiveDirector.FirstNew(links, DiveChain.Checked(links, new[] { 7, 13, 14 })));
            // ジョルジョの記憶だけを照合した時は、ハンナがもう済んでいる。メイの記憶に照合していない人は居ないので、すぐ下のハンナの行
            Assert.AreEqual(1, DiveDirector.FirstNew(links, DiveChain.Checked(links, new[] { 8 })));
            var everyone = new int[roster.Count];
            for (var i = 0; i < everyone.Length; i++) everyone[i] = i;
            Assert.AreEqual(0, DiveDirector.FirstNew(links, DiveChain.Checked(links, everyone)), "全員を照合した後は一番上");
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
