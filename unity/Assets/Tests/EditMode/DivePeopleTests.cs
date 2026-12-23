using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面4の右上に出す、その記憶にいる人の名の並び（<see cref="DivePeople"/>）</summary>
    public sealed class DivePeopleTests
    {
        static readonly string[] Names = { "ハンナ", "ジョルジョ", "カルラ" };
        const string Head = DivePeople.Size + DivePeople.Label + "　";

        [Test]
        public void NobodyIsNamedBeforeSheLooks()
        {
            Assert.AreEqual(Head + "『　　』『　　』『　　』", DivePeople.Line(Names, 0, 0));
        }

        [Test]
        public void ANameAppearsOnceSheKnowsWhoItIs()
        {
            Assert.AreEqual(Head + "『ハンナ』『　　』『　　』", DivePeople.Line(Names, 1, 0));
            Assert.AreEqual(Head + "『ハンナ』『　　』『カルラ』", DivePeople.Line(Names, 5, 0));
        }

        [Test]
        public void AHeadAlreadyBorrowedIsNamedAndDimmed()
        {
            // 頭を借りた人は、この記憶で目を留めていなくても名が出る
            var line = DivePeople.Line(Names, 1, 2);
            Assert.AreEqual(Head + "『ハンナ』" + DivePeople.Dim + "『ジョルジョ』" + RowDrain.Show + "『　　』", line);
        }

        [Test]
        public void AFlagOutsideThePeopleIsNobody()
        {
            Assert.IsTrue(DivePeople.Has(5, 0));
            Assert.IsFalse(DivePeople.Has(5, 1));
            Assert.IsTrue(DivePeople.Has(5, 2));
            Assert.IsFalse(DivePeople.Has(5, -1));
            Assert.IsFalse(DivePeople.Has(-1, DivePeople.Most), "一つの数で持てる人数の外");
        }

        [Test]
        public void TheCaptionIsTheRowThenThePeople()
        {
            const string row = "女　6　『メイ』　2156/03/02 07:14";
            Assert.AreEqual(row + "\n" + Head + "『　　』", DivePeople.Caption(row, new[] { "ハンナ" }, 0, 0));
            Assert.AreEqual(row, DivePeople.Caption(row, new string[0], 0, 0), "人が居なければ行だけ");
            Assert.AreEqual("", DivePeople.Caption(null, null, 0, 0));
        }

        [Test]
        public void NamesComeFromThePeopleTheBoardsLeadTo()
        {
            var seen = new[] { new Seen { name = "Mother", target = 1 }, new Seen { name = "Stranger", target = 99 } };
            var names = DivePeople.Names(seen);
            Assert.AreEqual(2, names.Length);
            Assert.AreEqual(DiveCast.People[1].name, names[0]);
            Assert.AreEqual("", names[1], "一覧に居ない飛び先");
            Assert.AreEqual(0, DivePeople.Names(null).Length);
        }

        [Test]
        public void EveryMemoryListsEveryoneItsBoardsLeadTo()
        {
            var roster = UnityEditor.AssetDatabase.LoadAssetAtPath<DiveRoster>("Assets/Data/DiveRoster.asset");
            Assert.IsNotNull(roster);
            for (var i = 0; i < roster.Count; i++)
            {
                var names = DivePeople.Names(roster[i].seen);
                Assert.Greater(names.Length, 0, "記憶 " + i + " に板の出る人が居ない");
                Assert.LessOrEqual(names.Length, DivePeople.Most);
                foreach (var name in names) Assert.IsNotEmpty(name, "記憶 " + i + " に名前を引けない人が居る");
                // 全員の名が入った並びが、右上の枠の幅800に入る。字は29.333の85%で、全角1字が1字ぶんの幅なので32字まで
                var full = DivePeople.Line(names, -1, 0).Substring(DivePeople.Size.Length);
                Assert.LessOrEqual(full.Length, 32, "記憶 " + i + " の並びが枠の幅を超える");
            }
        }
    }
}
