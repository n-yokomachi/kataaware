using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace HalfAware.Tests
{
    public sealed class DiveChainTests
    {
        static DiveChain Fresh() { return new DiveChain(16, new[] { 0, 1, 2, 4, 5, 7 }, 8, new Random(1)); }

        [Test]
        public void SheStartsWithTheTopOfTheList()
        {
            var chain = Fresh();
            Assert.AreEqual(0, chain.Current);
            Assert.AreEqual(0, chain.Hops);
        }

        // 場面3のリストで選んだ相手から始まる。端末が次を選ぶ時は列の上から辿り、もう潜った人を飛ばす
        [Test]
        public void SheStartsWithWhomeverShePickedOnTheList()
        {
            var listed = new[] { 0, 1, 2, 4, 5, 7 };
            var chain = new DiveChain(16, listed, 8, new Random(1), 4);
            Assert.AreEqual(4, chain.Current);
            Assert.AreEqual(0, chain.Hops, "最初の一人は渡った数に入らない");
            chain.Next();
            Assert.AreEqual(0, chain.Current, "端末は列の一番上へ");
            chain.Next();
            chain.Next();
            chain.Next();
            Assert.AreEqual(5, chain.Current, "選んで始めた 4 番は飛ばす");
            Assert.AreEqual(0, new DiveChain(16, listed, 8, new Random(1), 16).Current, "一覧に無い番号なら列の一番上");
            Assert.AreEqual(0, new DiveChain(16, listed, 8, new Random(1), -1).Current);
        }

        // 0 → 1 → 2 と一方向に見えて、3 は 4 だけが見える。4 からは誰も見えない
        static int[][] Lane() { return new[] { new[] { 1 }, new[] { 2 }, new int[0], new[] { 4 }, new int[0] }; }

        // 見える人を辿って、まだ照合していない人の居る記憶へ着けるなら行き止まりではない。今いる記憶そのものも、照合を終えた記憶を通った先も数える
        [Test]
        public void SheIsNotStrandedWhileSomeoneUnmatchedIsStillAhead()
        {
            var chain = new DiveChain(5, new[] { 0, 3 }, 3, new Random(1), -1, 3);
            Assert.IsFalse(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new int[0])), "今いる 0 番の記憶に、まだ照合していない 1 番が居る");
            Assert.IsFalse(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new[] { 0 })), "0 番の記憶は照合を終えたが、1 番の記憶に 2 番が居る");
            chain.Hop(1);
            chain.Hop(0);
            Assert.IsFalse(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new[] { 0 })), "戻っても、照合していない人の居る先へ着ける");
        }

        // 見える人を辿っても照合していない人がもう居らず、切断もまだ押せない所が行き止まり。新しい人へ渡れるかでは決めない
        [Test]
        public void SheIsStrandedWhenNoOneUnmatchedIsAheadAndTheCutIsStillShut()
        {
            var chain = new DiveChain(5, new[] { 0, 3 }, 3, new Random(1), -1, 3);
            Assert.IsTrue(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new[] { 0, 1 })), "1 番と 2 番を照合した。2 番の記憶はまだだが誰も居ない");
            chain.Collated(2);
            Assert.IsFalse(chain.CanCut);
            Assert.IsTrue(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new[] { 0, 1 })));
            chain.Collated(3);
            Assert.IsTrue(chain.CanCut);
            Assert.IsFalse(chain.Stranded(Lane(), DiveChain.Checked(Lane(), new[] { 0, 1, 3 })), "切断が押せるなら行き止まりではない");
        }

        // 照合していない人の居る記憶までの近さは、渡る人数で数える。今いる記憶に居れば 0、どこにも居なければ -1。行き止まりのリストはいちばん近い行を選んで開く
        [Test]
        public void TheWayToSomeoneUnmatchedIsCountedInHops()
        {
            var none = new HashSet<int>();
            Assert.AreEqual(0, DiveChain.ToFresh(0, Lane(), none));
            Assert.AreEqual(1, DiveChain.ToFresh(0, Lane(), new HashSet<int> { 1 }), "0 番の記憶の 1 番は済んでいて、1 番の記憶に 2 番が居る");
            Assert.AreEqual(-1, DiveChain.ToFresh(0, Lane(), new HashSet<int> { 1, 2 }), "3 番の記憶の 4 番へは見える人を辿っても着けない");
            Assert.AreEqual(0, DiveChain.ToFresh(3, Lane(), new HashSet<int> { 1, 2 }));
            Assert.AreEqual(-1, DiveChain.ToFresh(4, Lane(), none), "誰も見えない記憶");
            Assert.AreEqual(-1, DiveChain.ToFresh(9, Lane(), none), "一覧に無い番号");

            // 並べた記憶のうち、いちばん近い物の位置。同じ近さなら前の物。どれからも着けなければ -1
            Assert.AreEqual(0, DiveChain.Nearest(new[] { 0, 3 }, Lane(), none));
            Assert.AreEqual(1, DiveChain.Nearest(new[] { 0, 3 }, Lane(), new HashSet<int> { 1 }), "0 番からは 1 人渡る。3 番にはそのまま居る");
            Assert.AreEqual(1, DiveChain.Nearest(new[] { 4, 1, 0 }, Lane(), none), "4 番からは着けない。1 番と 0 番は同じ近さなので前の 1 番");
            Assert.AreEqual(-1, DiveChain.Nearest(new[] { 2, 4 }, Lane(), none));
            Assert.AreEqual(-1, DiveChain.Nearest(null, Lane(), none));
        }

        // 照合した人は、照合を終えた記憶に居た人。同じ人が2つの記憶に居ても1回だけ数える。板の「未照合」はその記憶でまだ数えていない人の数
        [Test]
        public void PeopleAreCountedOnceHoweverManyMemoriesShowThem()
        {
            // 0 番の記憶に 1・2、1 番の記憶に 0・2、2 番の記憶に 3
            var links = new[] { new[] { 1, 2 }, new[] { 0, 2 }, new[] { 3 }, new int[0] };
            Assert.AreEqual(0, DiveChain.Checked(links, new int[0]).Count);
            var people = DiveChain.Checked(links, new[] { 0 });
            Assert.AreEqual(2, people.Count);
            Assert.AreEqual(1, DiveChain.Fresh(1, links, people), "1 番の記憶で新しいのは 0 番だけ");
            Assert.AreEqual(1, DiveChain.Fresh(2, links, people));
            Assert.AreEqual(0, DiveChain.Fresh(0, links, people), "照合を終えた記憶に新しい人は居ない");
            Assert.AreEqual(3, DiveChain.Checked(links, new[] { 0, 1 }).Count, "2 番は 2 つの記憶に居るが 1 人");
            Assert.AreEqual(0, DiveChain.Fresh(7, links, people), "一覧に無い番号");
            // 一覧に居ない飛び先は右上の並びに名が出ないので、人数にも板の「未照合」にも数えない
            var stray = new[] { new[] { 1, -1, 9 }, new int[0] };
            Assert.AreEqual(1, DiveChain.Fresh(0, stray, new HashSet<int>()));
            Assert.AreEqual(1, DiveChain.Checked(stray, new[] { 0 }).Count);
        }

        [Test]
        public void TheSameHeadTwiceIsStillOneHead()
        {
            var chain = Fresh();
            chain.Hop(4);
            chain.Hop(9);
            Assert.AreEqual(2, chain.Hops);
            chain.Hop(4);
            chain.Hop(9);
            chain.Hop(4);
            Assert.AreEqual(2, chain.Hops, "一度潜った人へ戻っただけで人数が増えている");
            Assert.AreEqual(4, chain.Current);
        }

        // 人を渡っただけでは切断は育たない。育つのは利用者と照合した人が増えた時だけ
        [Test]
        public void TheCutDoesNotGrowByHoppingAlone()
        {
            var chain = Fresh();
            var size = chain.CutSize;
            for (var i = 1; i < DiveChain.Most; i++) chain.Hop(i);
            Assert.AreEqual(size, chain.CutSize, 1e-4f);
            Assert.IsFalse(chain.CanCut);
        }

        // 照合が1人も進まないまま決めた回数だけ続けて渡れば切断が押せるようになる。同じ2人の間を行き来した分も数える
        [Test]
        public void TheCutOpensAfterEnoughHopsEvenWithNobodyCollated()
        {
            var chain = Fresh();
            for (var i = 1; i < DiveChain.Most; i++) chain.Hop(i % 2 == 0 ? 4 : 9);
            Assert.IsFalse(chain.CanCut, (DiveChain.Most - 1) + " 回で押せるようになっている");
            chain.Hop(4);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(0, chain.People);
            Assert.AreEqual(2, chain.Opened, "頭を借りた人の数で覚える");
            Assert.AreEqual(0, chain.Beyond, "目の疲れは押せるようになった所から数える");
            Assert.AreEqual(1f, chain.CutSize, 1e-4f);
        }

        // 数えるのは照合した人が増えないまま続けて渡った分だけ。増えたら 0 から数え直す
        [Test]
        public void OnlyHopsInARowThatAddNobodyOpenTheCut()
        {
            var chain = Fresh();
            for (var i = 1; i < DiveChain.Most; i++) chain.Hop(i);
            chain.Settle(1);
            Assert.AreEqual(0, chain.Barren);
            for (var i = 1; i < DiveChain.Most; i++) chain.Hop(i);
            Assert.IsFalse(chain.CanCut, "人が増えた後は数え直す");
            chain.Settle(1);
            Assert.AreEqual(DiveChain.Most - 1, chain.Barren, "照合しても人の増えない記憶では 0 へ戻さない");
            chain.Hop(0);
            Assert.IsTrue(chain.CanCut);
        }

        // どう遊んでも必ず開く。照合を待つか、どの人へ渡るかをでたらめに選んでも、決めた人数の一人ごとに Most 回より多くは渡らない
        [Test]
        public void HoweverSheWandersTheCutOpens()
        {
            for (var seed = 0; seed < 40; seed++)
            {
                var random = new System.Random(seed);
                var chain = Fresh();
                var hops = 0;
                while (!chain.CanCut)
                {
                    chain.Hop(random.Next(16));
                    hops++;
                    if (random.Next(DiveChain.Most) == 0) chain.Settle(chain.People + random.Next(2));
                    Assert.LessOrEqual(hops, DiveChain.Most * DiveChain.Goal, "種 " + seed + " で開かない");
                }
            }
        }

        // セーブから戻した後も、続けて渡った回数の続きから数える。辿り直した分は数えない
        [Test]
        public void TheHopsThatAddNobodyComeBackWhenTheTrailIsRetraced()
        {
            var chain = Fresh();
            for (var i = 1; i <= 8; i++) chain.Follow(i);
            chain.Collated(4);
            chain.Reopen(-1, DiveChain.Most - 1);
            Assert.IsFalse(chain.CanCut);
            chain.Hop(9);
            Assert.IsTrue(chain.CanCut);
        }

        [Test]
        public void HoppingGoesWhereSheChose()
        {
            var chain = Fresh();
            chain.Hop(9);
            Assert.AreEqual(9, chain.Current);
            Assert.AreEqual(1, chain.Hops);
        }

        [Test]
        public void WhenSheDoesNotChooseTheTerminalWalksTheList()
        {
            var chain = Fresh();
            chain.Next();
            Assert.AreEqual(1, chain.Current);
            chain.Next();
            Assert.AreEqual(2, chain.Current);
        }

        [Test]
        public void TheTerminalSkipsWhereSheHasAlreadyBeen()
        {
            var chain = Fresh();
            chain.Hop(1);
            chain.Next();
            Assert.AreEqual(2, chain.Current);
        }

        [Test]
        public void OnceTheListIsSpentTheTerminalDrawsFromTheRest()
        {
            var chain = Fresh();
            for (var i = 0; i < 5; i++) chain.Next();
            chain.Next();
            Assert.IsFalse(Array.IndexOf(new[] { 0, 1, 2, 4, 5, 7 }, chain.Current) >= 0);
        }

        [Test]
        public void SheCanGoBackToSomeoneByChoice()
        {
            var chain = Fresh();
            chain.Hop(1);
            chain.Hop(0);
            Assert.AreEqual(0, chain.Current);
        }

        [Test]
        public void CutIsSmallAndDeadUntilEnoughPeopleAreMatched()
        {
            var chain = Fresh();
            Assert.AreEqual(DiveChain.Goal, chain.Target);
            Assert.IsFalse(chain.CanCut);
            Assert.AreEqual(DiveChain.CutStart, chain.CutSize, 1e-4f);
            chain.Collated(DiveChain.Goal - 1);
            Assert.IsFalse(chain.CanCut);
            Assert.Less(chain.CutSize, 1f);
            Assert.Greater(chain.CutSize, DiveChain.CutStart);
            chain.Collated(DiveChain.Goal);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(1f, chain.CutSize, 1e-4f);
            chain.Collated(3);
            Assert.AreEqual(DiveChain.Goal, chain.People, "照合した人の数は減らない");
            Assert.IsTrue(chain.CanCut);
        }

        // 多い人数を一度に照合すると、切断は一度に大きく育つ
        [Test]
        public void TheCutGrowsByHowManyPeopleWereMatched()
        {
            var one = Fresh();
            one.Collated(1);
            var three = Fresh();
            three.Collated(3);
            Assert.AreEqual((one.CutSize - DiveChain.CutStart) * 3f, three.CutSize - DiveChain.CutStart, 1e-4f);
        }

        [Test]
        public void TheDazeWaitsUntilTheCutOpens()
        {
            var chain = Fresh();
            Assert.AreEqual(0f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, "最初の一人から眩暈が出ている");
            for (var i = 0; i < DiveChain.Most - 1; i++)
            {
                chain.Hop(i + 1);
                Assert.AreEqual(0f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, chain.Hops + " 人目で眩暈が出ている。切断はまだ押せない");
            }
            chain.Collated(DiveChain.Goal);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(DiveChain.Most - 1, chain.Opened);
            Assert.AreEqual(0f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, "押せるようになった瞬間はまだ出ない");
            chain.Hop(11);
            Assert.Greater(DiveDirector.Dizziness(chain, 0.8f), 0f, "押せるようになった後も眩暈が出ない");
        }

        // 眩暈は、切断が押せるようになった時から渡った人数で濃くなる。早く押せるようになった人も、遅かった人も、そこから同じ人数で同じ濃さ
        [Test]
        public void TheDazeCountsFromWhereTheCutOpened()
        {
            var early = Fresh();
            for (var i = 1; i <= 3; i++) early.Hop(i);
            early.Collated(DiveChain.Goal);
            var late = Fresh();
            for (var i = 1; i <= 7; i++) { late.Hop(i); late.Settle(i); }
            late.Collated(DiveChain.Goal);
            for (var i = 0; i < 4; i++) { early.Hop(4 + i); late.Hop(8 + i); }
            Assert.AreEqual(0.5f, early.Past, 1e-4f, "8 人で出きる所の 4 人目");
            Assert.AreEqual(early.Past, late.Past, 1e-4f);
            Assert.AreEqual(4, early.Beyond, "場面 5 へ渡すのも、押せるようになってから渡った人数");
            Assert.AreEqual(4, late.Beyond);
            Assert.AreEqual(0, Fresh().Beyond, "まだ押せなければ 0");
            for (var i = 8; i < 16; i++) early.Hop(i);
            Assert.AreEqual(1f, early.Past, 1e-4f);
        }

        // セーブから戻す時は、押せるようになった時の人数を渡して同じ濃さへ戻す
        [Test]
        public void TheDazeComesBackToWhereItWasWhenTheTrailIsRetraced()
        {
            var chain = Fresh();
            for (var i = 1; i <= 6; i++) chain.Follow(i);
            chain.Collated(DiveChain.Goal, 2);
            Assert.AreEqual(2, chain.Opened);
            Assert.AreEqual(0.5f, chain.Past, 1e-4f);
            var old = Fresh();
            for (var i = 1; i <= 6; i++) old.Follow(i);
            old.Collated(DiveChain.Goal);
            Assert.AreEqual(6, old.Opened, "覚えていない時は今の人数から数える");
            Assert.AreEqual(0f, old.Past, 1e-4f);
        }

        // 照合しても人数の増えない記憶が 2 つ続くと、決めた人数に届かなくても切断が押せるようになる
        [Test]
        public void TheCutOpensWhenTwoMemoriesInARowAddNobody()
        {
            var chain = Fresh();
            chain.Settle(DiveChain.Goal - 1);
            Assert.IsFalse(chain.CanCut);
            chain.Hop(1);
            chain.Settle(DiveChain.Goal - 1);
            Assert.IsFalse(chain.CanCut, "増えない記憶が 1 つでは押せない");
            Assert.Less(chain.CutSize, 1f);
            chain.Hop(2);
            chain.Settle(DiveChain.Goal - 1);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(DiveChain.Goal - 1, chain.People, "照合した人の数は増やさない");
            Assert.AreEqual(1f, chain.CutSize, 1e-4f, "押せるようになったら潜ると同じ大きさ");
            Assert.AreEqual(2, chain.Opened);
            chain.Hop(3);
            Assert.AreEqual(1, chain.Beyond, "眩暈は押せるようになった所から数える");
        }

        // 間に人数の増えた記憶があれば、増えない記憶は続いていない
        [Test]
        public void AMemoryThatAddsSomeoneStartsTheCountOver()
        {
            var chain = Fresh();
            chain.Settle(6);
            chain.Settle(6);
            chain.Settle(7);
            chain.Settle(7);
            Assert.IsFalse(chain.CanCut);
            chain.Settle(7);
            Assert.IsTrue(chain.CanCut);
        }

        // まだ照合していない人の多い内は、増えない記憶が続いても開かない。次の照合で届くかも知れない所へ来てから数える
        [Test]
        public void FarFromTheGoalTheCutStaysShutHoweverManyMemoriesAddNobody()
        {
            var chain = Fresh();
            var far = DiveChain.Goal - DiveChain.Reach - 1;
            for (var i = 0; i < 6; i++) chain.Settle(far);
            Assert.IsFalse(chain.CanCut);
            chain.Settle(far + 1);
            Assert.IsFalse(chain.CanCut, "手前で数えた分は持ち越さない");
            chain.Settle(far + 1);
            Assert.IsFalse(chain.CanCut);
            chain.Settle(far + 1);
            Assert.IsTrue(chain.CanCut);
        }

        // セーブから戻す時は、決めた人数に届く前に押せるようになっていた事も戻す
        [Test]
        public void AnEarlyOpeningComesBackWhenTheTrailIsRetraced()
        {
            var chain = Fresh();
            for (var i = 1; i <= 4; i++) chain.Hop(i);
            chain.Collated(DiveChain.Goal - 1, 3);
            Assert.IsFalse(chain.CanCut, "人数だけでは戻らない");
            chain.Reopen(3);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(3, chain.Opened);
            Assert.AreEqual(1, chain.Beyond);
            var shut = Fresh();
            shut.Collated(DiveChain.Goal - 1);
            shut.Reopen(-1);
            Assert.IsFalse(shut.CanCut, "押せるようになっていなかった道筋は押せないまま");
        }

        [Test]
        public void CutOnlyGrows()
        {
            var chain = Fresh();
            var last = chain.CutSize;
            for (var i = 0; i < 12; i++)
            {
                chain.Next();
                chain.Collated(i);
                Assert.GreaterOrEqual(chain.CutSize, last);
                last = chain.CutSize;
            }
        }

        [Test]
        public void SheKnowsWhoseHeadsSheHasBorrowed()
        {
            var chain = Fresh();
            Assert.IsTrue(chain.Visited(0), "最初の一人");
            Assert.IsFalse(chain.Visited(4));
            chain.Hop(4);
            chain.Hop(9);
            Assert.IsTrue(chain.Visited(4), "渡った後も残る");
            Assert.IsTrue(chain.Visited(9), "いま借りている人");
            Assert.IsFalse(chain.Visited(1));
            Assert.IsFalse(chain.Visited(-1));
        }
    }
}
