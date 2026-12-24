using System;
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

        // 見える人を辿って新しい人へ着けるなら行き止まりではない。もう潜った人の記憶を通った先も数える
        [Test]
        public void SheIsNotStrandedWhileSomeoneNewIsStillAhead()
        {
            var chain = new DiveChain(5, new[] { 0, 3 }, 3, new Random(1));
            Assert.IsFalse(chain.Stranded(Lane()), "0 番から 1 番が見える");
            chain.Hop(1);
            chain.Hop(0);
            Assert.IsFalse(chain.Stranded(Lane()), "潜った 1 番を通って 2 番へ着ける");
        }

        // 見える人を辿っても新しい人がいなくなり、切断もまだ押せない所が行き止まり
        [Test]
        public void SheIsStrandedWhenNoOneNewIsAheadAndTheCutIsStillShut()
        {
            var chain = new DiveChain(5, new[] { 0, 3 }, 3, new Random(1));
            chain.Hop(1);
            chain.Hop(2);
            Assert.IsFalse(chain.CanCut);
            Assert.IsTrue(chain.Stranded(Lane()), "2 番からは誰も見えない");
            chain.Hop(3);
            Assert.IsTrue(chain.CanCut);
            Assert.IsFalse(chain.Stranded(Lane()), "切断が押せるなら行き止まりではない");
        }

        // 見える人の表が無い時は行き止まりにしない。リストを開く形へ勝手に替わらない
        [Test]
        public void WithoutTheLinksSheIsNeverStranded()
        {
            var chain = new DiveChain(5, new[] { 0, 3 }, 3, new Random(1));
            Assert.IsFalse(chain.Stranded(null));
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

        [Test]
        public void TheCutStopsGrowingWhenSheOnlyRetracesHerSteps()
        {
            var chain = Fresh();
            chain.Hop(4);
            var size = chain.CutSize;
            for (var i = 0; i < 6; i++) chain.Hop(4);
            Assert.AreEqual(size, chain.CutSize, 1e-4f);
            Assert.IsFalse(chain.CanCut);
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
        public void CutIsSmallAndDeadUntilTheEighthHop()
        {
            var chain = Fresh();
            Assert.IsFalse(chain.CanCut);
            Assert.AreEqual(0.4f, chain.CutSize, 1e-4f);
            for (var i = 0; i < 7; i++) chain.Hop(i + 1);
            Assert.IsFalse(chain.CanCut);
            Assert.Less(chain.CutSize, 1f);
            chain.Hop(9);
            Assert.IsTrue(chain.CanCut);
            Assert.AreEqual(1f, chain.CutSize, 1e-4f);
        }

        [Test]
        public void TheDazeWaitsUntilTheCutOpens()
        {
            var chain = Fresh();
            Assert.AreEqual(0f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, "最初の一人から眩暈が出ている");
            for (var i = 0; i < 8; i++)
            {
                chain.Hop(i + 1);
                Assert.AreEqual(0f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, chain.Hops + " 人目で眩暈が出ている");
            }
            Assert.IsTrue(chain.CanCut);
            chain.Hop(10);
            Assert.Greater(DiveDirector.Dizziness(chain, 0.8f), 0f, "押せるようになった後も眩暈が出ない");
        }

        [Test]
        public void TheDazeTopsOutWhereTheRosterEnds()
        {
            var chain = Fresh();
            for (var i = 1; i < 16; i++) chain.Hop(i);
            Assert.AreEqual(15, chain.Hops);
            Assert.AreEqual(0.875f * 0.8f, DiveDirector.Dizziness(chain, 0.8f), 1e-4f, "十六人の名簿では 0.7 で止まる");
        }

        [Test]
        public void CutOnlyGrows()
        {
            var chain = Fresh();
            var last = chain.CutSize;
            for (var i = 0; i < 12; i++)
            {
                chain.Next();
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
