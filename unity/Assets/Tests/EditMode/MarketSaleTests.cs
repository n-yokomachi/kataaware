using NUnit.Framework;
using UnityEditor;

namespace HalfAware.Tests
{
    /// <summary>
    /// 売り買いの形（<see cref="MarketSale"/>）。台詞は台詞の原稿から写した文面のアセット（AlleyScript）から引く
    /// </summary>
    public class MarketSaleTests
    {
        static RoomScript Script()
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>("Assets/Data/AlleyScript.asset");
            Assert.That(script, Is.Not.Null, "場面 2 の文面のアセットが無い");
            return script;
        }

        [Test]
        public void ThreeBuyersComeInTurn()
        {
            Assert.That(MarketSale.Count, Is.EqualTo(3));
            for (var i = 0; i < MarketSale.Count; i++)
                Assert.That(MarketSale.Lines(Script(), i), Is.Not.Empty, "買い手 " + i + " の台詞が空");
        }

        [Test]
        public void EachBuyerSpeaksAndSoDoI()
        {
            // 話者の付いていない行があると、誰の台詞か読めなくなる
            for (var i = 0; i < MarketSale.Count; i++)
                foreach (var line in MarketSale.Lines(Script(), i))
                    Assert.That(line.StartsWith("私「") || line.StartsWith("買い手"),
                        "話者が付いていない: " + line);
        }

        [Test]
        public void TheSmokesComeWithTheSecondBuyersLastWord()
        {
            // 煙草を置くのは、その買い手の最後の台詞の行（原稿の注記「上の行で、買い手Bが煙草をテーブルに置く」）
            Assert.IsNull(MarketSale.PutsSmokes(Script(), 0));
            Assert.AreEqual("買い手B「はいはい、じゃあこれな」", MarketSale.PutsSmokes(Script(), 1));
            Assert.IsNull(MarketSale.PutsSmokes(Script(), 2));
            Assert.AreEqual("a「3」", MarketSale.LastOwnLine(new[] { "a「1」", "b「2」", "a「3」", "b「4」" }));
            Assert.IsNull(MarketSale.LastOwnLine(new[] { "地の文" }), "頭の行に話者が無ければ決まらない");
        }

        [Test]
        public void TheBuyersLinesAreTheOnesInTheFirstSpeakersName()
        {
            var lines = new[] { "a「1」", "b「2」", "a「3」" };
            Assert.IsTrue(MarketSale.Own(lines, "a「3」"));
            Assert.IsFalse(MarketSale.Own(lines, "b「2」"));
            Assert.IsFalse(MarketSale.Own(lines, "地の文"));
            Assert.IsFalse(MarketSale.Own(new[] { "地の文" }, "地の文"), "話者の無い行同士は同じ話者にしない");
            Assert.IsFalse(MarketSale.Own(null, "a「1」"));
            Assert.IsFalse(MarketSale.Own(new string[0], "a「1」"));
        }

        [Test]
        public void OnlyTheThirdBuyerWearsHeels()
        {
            Assert.IsFalse(MarketSale.Woman(0));
            Assert.IsFalse(MarketSale.Woman(1));
            Assert.IsTrue(MarketSale.Woman(2), "買い手 C（女）はヒールの足音");
        }

        [Test]
        public void ChipsOnlyEverGoDown()
        {
            var before = MarketSale.Chips;
            for (var i = 0; i < MarketSale.Count; i++)
            {
                var left = MarketSale.Left(i);
                Assert.That(left, Is.LessThan(before), "買い手 " + i + " で減っていない");
                Assert.That(left, Is.GreaterThanOrEqualTo(0));
                before = left;
            }
        }

        [Test]
        public void EveryBuyerTakesAtLeastOne()
        {
            for (var i = 0; i < MarketSale.Count; i++)
                Assert.That(MarketSale.Took(i), Is.GreaterThan(0));
        }

        [Test]
        public void SellsOutAfterTheLastBuyer()
        {
            Assert.That(MarketSale.Left(MarketSale.Count), Is.EqualTo(0));
        }

        [Test]
        public void StartsWithWhatSheTookFromTheChips()
        {
            Assert.That(MarketSale.Chips, Is.EqualTo(6));
            Assert.That(MarketSale.Left(-1), Is.EqualTo(6));
        }

        [Test]
        public void ClosesWithTheTallyAndTheWayHome()
        {
            var closing = MarketSale.Closing(Script());
            Assert.That(closing, Is.Not.Empty);
            Assert.That(closing[0], Does.Contain("6枚"));
            Assert.That(closing[closing.Count - 1], Is.EqualTo("帰ろう"));
        }

        // 卓に残るのは、まだ誰も持っていっていないチップ。枚数は残りの数と合い、同じチップを二人は持っていかない
        [Test]
        public void TheTableKeepsTheChipsNobodyTook()
        {
            for (var i = -1; i <= MarketSale.Count; i++)
            {
                var on = 0;
                for (var chip = 0; chip < MarketSale.Chips; chip++)
                {
                    if (!MarketSale.OnTable(i, chip)) continue;
                    on++;
                    Assert.IsTrue(MarketSale.OnTable(i - 1, chip) || i == -1, "買い手 " + i + " の後にチップ " + chip + " が戻っている");
                }
                Assert.AreEqual(MarketSale.Left(i), on, "買い手 " + i + " の後");
            }
            Assert.IsFalse(MarketSale.OnTable(0, -1));
            Assert.IsFalse(MarketSale.OnTable(0, MarketSale.Chips));
        }

        // 選んで渡すのは三人目だけ。そのチップは三人目が来た時に卓にあり、ほかにも残っていて選ぶ事になる
        [Test]
        public void OnlyTheThirdBuyerIsHandedAChipFromSeveral()
        {
            Assert.AreEqual(-1, MarketSale.Hands(0));
            Assert.AreEqual(-1, MarketSale.Hands(1));
            Assert.AreEqual(-1, MarketSale.Hands(-1));
            Assert.AreEqual(-1, MarketSale.Hands(MarketSale.Count));
            var chip = MarketSale.Hands(2);
            Assert.IsTrue(MarketSale.OnTable(1, chip), "渡すチップが卓に無い");
            Assert.IsFalse(MarketSale.OnTable(2, chip), "渡したチップが卓に残っている");
            Assert.AreEqual(3, MarketSale.Left(1));
        }

        // チップを選ぶのは、買い手の頼みの後で私が最初に返す行の前
        [Test]
        public void TheChipIsPickedBeforeMyFirstReply()
        {
            var lines = MarketSale.Lines(Script(), 2);
            var reply = MarketSale.Reply(lines);
            Assert.AreEqual(1, reply);
            Assert.That(lines[reply], Does.StartWith("私「"));
            Assert.AreEqual(-1, MarketSale.Reply(null));
            Assert.AreEqual(-1, MarketSale.Reply(new[] { "買い手C「あ」", "買い手C「い」" }));
            Assert.AreEqual(2, MarketSale.Reply(new[] { "買い手C「あ」", "買い手C「い」", "私「う」" }));
        }

        // 私が読み上げる年と長さは、渡すチップの札と同じ。卓に残るほかのチップの札には同じ年が無く、札の字だけで見分けられる
        [Test]
        public void TheReplyReadsOutTheLabelOfTheChipToHand()
        {
            var script = Script();
            var lines = MarketSale.Lines(script, 2);
            var reply = lines[MarketSale.Reply(lines)];
            var want = MarketSale.Hands(2);
            var label = script.Find(AlleyIds.Chip(want)).label;
            var age = System.Text.RegularExpressions.Regex.Match(label, @"　(\d+)　");
            var length = System.Text.RegularExpressions.Regex.Match(label, @"(\d+)m(\d+)s");
            Assert.IsTrue(age.Success && length.Success, "札から年と長さを読めない: " + label);
            Assert.That(reply, Does.Contain(age.Groups[1].Value + "歳"));
            Assert.That(reply, Does.Contain(length.Groups[1].Value + "分" + length.Groups[2].Value + "秒"));
            for (var chip = 0; chip < MarketSale.Chips; chip++)
            {
                if (chip == want || !MarketSale.OnTable(1, chip)) continue;
                var other = script.Find(AlleyIds.Chip(chip)).label;
                Assert.That(other, Is.Not.Empty, "チップ " + chip + " の札が無い");
                Assert.That(other, Does.Not.Contain("　" + age.Groups[1].Value + "　"), "同じ年の札が卓に残る: " + other);
            }
        }

        [Test]
        public void TheCountSheQuotesMatchesTheChips()
        {
            // 「男が3枚、女が3枚」は自室で見た一覧（男 3・女 3）と揃っている
            Assert.That(MarketSale.Lines(Script(), 0)[1], Does.Contain("男が3枚"));
            Assert.That(MarketSale.Lines(Script(), 0)[1], Does.Contain("女が3枚"));
        }
    }
}
