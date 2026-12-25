using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面4の右上に出す字。その記憶にいる人の名の並びと利用者の行（<see cref="DivePeople"/>）</summary>
    public sealed class DivePeopleTests
    {
        static readonly string[] Names = { "ハンナ", "ジョルジョ", "カルラ" };
        const string Head = DivePeople.Size + DivePeople.Label + "　";
        const string Mark = DivePeople.BeenSize + DivePeople.Been + DivePeople.BeenEnd;
        const string User = DivePeople.User + "　『　　』";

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
        public void AHeadAlreadyBorrowedIsNamedAndMarked()
        {
            // 頭を借りた人はこの記憶で目を留めていなくても名が出る。名は薄くしない。後ろに小さい印を付ける
            var line = DivePeople.Line(Names, 1, 2);
            Assert.AreEqual(Head + "『ハンナ』『ジョルジョ』" + Mark + "『　　』", line);
            StringAssert.DoesNotContain("<alpha", line);
        }

        [Test]
        public void TheNameBeingMatchedIsLit()
        {
            Assert.AreEqual(Head + "『ハンナ』" + DivePeople.Lit + "『ジョルジョ』" + DivePeople.Unlit + Mark + "『カルラ』",
                DivePeople.Line(Names, 5, 2, 1));
            Assert.AreEqual(DivePeople.Line(Names, 7, 0), DivePeople.Line(Names, 7, 0, Names.Length), "利用者の行を照合している間はどの名も白くしない");
        }

        [Test]
        public void TheUserRowStaysBlankAndTakesTheVerdict()
        {
            Assert.AreEqual(User, DivePeople.UserLine(false));
            Assert.AreEqual(DivePeople.User + "　" + DivePeople.Lit + "『　　』" + DivePeople.Unlit, DivePeople.UserLine(true));
            Assert.AreEqual(User + "　" + DivePeople.NoMatch, DivePeople.UserLine(false, DivePeople.NoMatch));
            Assert.AreEqual(User + "　中断", DivePeople.UserLine(false, DivePeople.Broken));
            // カーソルは最後の開く鉤括弧の後ろに出す（TextCursor.AfterLast）。後ろに付ける字に鉤括弧が混ざると利用者の名を指さなくなる
            Assert.Less(DivePeople.Verdict(12).IndexOf(RowDrain.Open), 0);
            Assert.Less(DivePeople.Broken.IndexOf(RowDrain.Open), 0);
        }

        [Test]
        public void TheVerdictSaysWhichMatchItWas()
        {
            Assert.AreEqual("3回目　一致なし", DivePeople.Verdict(3));
            Assert.AreEqual("12回目　一致なし", DivePeople.Verdict(12));
            Assert.AreEqual("一致なし", DivePeople.Verdict(0), "何回目か分からない時は回数を付けない");
        }

        [Test]
        public void ADroppedMatchIsLoggedWithoutACount()
        {
            Assert.AreEqual("『ハンナ』『ジョルジョ』『カルラ』　中断", DivePeople.Dropped(Names));
            Assert.AreEqual("　中断", DivePeople.Dropped(null));
        }

        // 会話を全部終えた記憶で端末が名を入れる時は、名の出ていない人を頭から1人ずつ選ぶ
        [Test]
        public void TheFirstPersonWithoutANameIsFoundFromTheFront()
        {
            Assert.AreEqual(0, DivePeople.Missing(3, 0));
            Assert.AreEqual(1, DivePeople.Missing(3, 1 | 4));
            Assert.AreEqual(2, DivePeople.Missing(3, 1 | 2));
            Assert.AreEqual(-1, DivePeople.Missing(3, 7));
            Assert.AreEqual(-1, DivePeople.Missing(0, 0), "人が居ない記憶");
            Assert.IsTrue(DivePeople.All(3, 7));
            Assert.IsFalse(DivePeople.All(3, 5));
            Assert.IsFalse(DivePeople.All(0, 0), "人が居なければ照合は始まらない");
        }

        [Test]
        public void TheBoardSaysHowManyPeopleAreNotYetMatched()
        {
            Assert.AreEqual("未照合　2人", DivePeople.Waiting(2));
            Assert.AreEqual("", DivePeople.Waiting(0), "リストの行は0人を出さない");
            Assert.AreEqual("未照合　0人", DivePeople.Waiting(0, true), "板は、この人の記憶では照合が増えない事を0人で見せる");
            Assert.AreEqual("未照合　2人", DivePeople.Waiting(2, true));
        }

        [Test]
        public void TheMatchStartsOnlyWhenEveryoneIsNamed()
        {
            Assert.IsFalse(DivePeople.All(3, 0));
            Assert.IsFalse(DivePeople.All(3, 5), "真ん中の人がまだ空");
            Assert.IsTrue(DivePeople.All(3, 7));
            Assert.IsTrue(DivePeople.All(3, 5 | 2), "頭を借りた人は名が出ている");
            Assert.IsTrue(DivePeople.All(1, 1));
            Assert.IsFalse(DivePeople.All(0, -1), "人の居ない記憶は照合しない");
        }

        [Test]
        public void TheLogSaysWhichMatchItWasAndWhoWasMatched()
        {
            Assert.AreEqual("3回目　『ハンナ』『ジョルジョ』『カルラ』　一致なし", DivePeople.Report(3, Names));
            Assert.AreEqual("1回目　　一致なし", DivePeople.Report(1, null));
        }

        [Test]
        public void TheNamesMatchedAreGatheredOnce()
        {
            var all = new System.Collections.Generic.List<string>();
            DivePeople.Gather(all, new[] { "ハンナ" });
            DivePeople.Gather(all, new[] { "メイ", "ハンナ", "", "カルラ" });
            DivePeople.Gather(all, null);
            CollectionAssert.AreEqual(new[] { "ハンナ", "メイ", "カルラ" }, all);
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

        // 場面 4 の行き止まりのリストの行の後ろの小さい字。印の場所を頭に取って、「未照合」の頭を行の間で揃える
        [Test]
        public void TheNoteAfterAListRowSaysWhoIsLeftAndWhereSheHasBeen()
        {
            Assert.AreEqual(DivePeople.Been + "　未照合　1人", DivePeople.RowNote(1, true));
            Assert.AreEqual(DivePeople.Been, DivePeople.RowNote(0, true));
            Assert.AreEqual("", DivePeople.RowNote(0, false), "潜っていなくて残りも居ない行には何も出さない");
            // 潜っていない行は、見えない印で場所を埋める
            var unseen = DivePeople.RowNote(2, false);
            StringAssert.EndsWith("　未照合　2人", unseen);
            StringAssert.Contains(DivePeople.Been, unseen);
            StringAssert.StartsWith("<alpha=#00>", unseen);
        }

        // 利用者の行のいちばん後ろに、これまでに照合した人の数と、切断が押せるようになる数を出す。届いた後は数だけ
        [Test]
        public void TheUserRowEndsWithHowManyPeopleWereMatched()
        {
            Assert.AreEqual("照合　0/9人", DivePeople.Tally(0, 9));
            Assert.AreEqual("照合　7/9人", DivePeople.Tally(7, 9));
            Assert.AreEqual("照合　9/9人", DivePeople.Tally(9, 9), "届いた時はまだ分母を見せる");
            Assert.AreEqual("照合　12人", DivePeople.Tally(12, 9), "越えたら数だけ");
            Assert.AreEqual("照合　0/9人", DivePeople.Tally(-1, 9));
            // 9人に届く前に切断が押せるようになった時は、目指す数を外して数だけにする
            Assert.AreEqual("照合　8人", DivePeople.Tally(8, 9, true));
            Assert.AreEqual("照合　9/9人", DivePeople.Tally(9, 9, true));
            Assert.AreEqual("照合　12人", DivePeople.Tally(12, 9, true));
            Assert.AreEqual(User + "　照合　7/9人", DivePeople.UserLine(false, null, DivePeople.Tally(7, 9)));
            Assert.AreEqual(User + "　3回目　" + DivePeople.NoMatch + "　照合　7/9人", DivePeople.UserLine(false, DivePeople.Verdict(3), DivePeople.Tally(7, 9)));
            // カーソルは最後の開く鉤括弧の後ろに出す（TextCursor.AfterLast）
            Assert.Less(DivePeople.Tally(12, 9).IndexOf(RowDrain.Open), 0);
            var row = "女　21　『メイ』　2166/08/10 14:02";
            Assert.AreEqual(row + "\n" + Head + "『ハンナ』\n" + User + "　" + DivePeople.Broken + "　照合　2/9人",
                DivePeople.Caption(row, new[] { "ハンナ" }, 1, 0, -1, DivePeople.Broken, DivePeople.Tally(2, 9)));
        }

        /// <summary>text のうち画面に見える字。見えなくするタグの間の字とタグと改行を除く</summary>
        static string Shown(string text)
        {
            var shown = new System.Text.StringBuilder();
            var hidden = false;
            for (var i = 0; i < text.Length; i++)
            {
                if (text[i] == '<')
                {
                    var end = text.IndexOf('>', i);
                    var tag = text.Substring(i, end - i + 1);
                    if (tag == "<alpha=#00>") hidden = true;
                    else if (tag == "<alpha=#FF>") hidden = false;
                    i = end;
                }
                else if (!hidden && text[i] != '\n') shown.Append(text[i]);
            }
            return shown.ToString();
        }

        // 切断を押した後は、名の並びと利用者の行の後ろの字、記憶の主の行の順に見えなくなり、「利用者　『　　』」だけが残る。字の場所は動かない
        [Test]
        public void AfterTheCutOnlyTheUsersEmptyNameIsLeft()
        {
            const string row = "女　21　『メイ』　2166/08/10 14:02";
            var one = new[] { "ハンナ" };
            var result = DivePeople.Verdict(5);
            var tally = DivePeople.Tally(9, 9);
            var whole = DivePeople.Caption(row, one, 1, 0, -1, result, tally);
            Assert.AreEqual(whole, DivePeople.Parting(row, one, 1, 0, result, tally, 0));
            var first = DivePeople.Parting(row, one, 1, 0, result, tally, 1);
            Assert.AreEqual(row + User, Shown(first));
            var last = DivePeople.Parting(row, one, 1, 0, result, tally, 2);
            Assert.AreEqual(User, Shown(last));
            Assert.AreEqual(last, DivePeople.Parting(row, one, 1, 0, result, tally, 5));
            // 見えない字も場所は取るので、行の数も利用者の行の頭も変わらない
            foreach (var text in new[] { first, last })
            {
                Assert.AreEqual(3, text.Split('\n').Length);
                StringAssert.StartsWith(User, text.Split('\n')[2]);
                StringAssert.EndsWith("　5回目　" + DivePeople.NoMatch + "　照合　9/9人", text);
            }
            // 色のタグは見えなくした字を見せ直すので、白くするタグは外す
            var lit = DivePeople.Parting(row, one, 1, 0, DivePeople.Lit + DivePeople.Broken + DivePeople.Unlit, DivePeople.Lit + tally + DivePeople.Unlit, 2);
            Assert.Less(lit.IndexOf(DivePeople.Lit), 0);
            Assert.AreEqual(User, Shown(lit));
            // 人が居ない記憶には利用者の行が無い
            Assert.AreEqual(row, DivePeople.Parting(row, new string[0], 0, 0, null, null, 1));
            Assert.AreEqual("", Shown(DivePeople.Parting(row, new string[0], 0, 0, null, null, 2)));
        }

        [Test]
        public void TheCaptionIsTheRowThenThePeopleThenTheUser()
        {
            const string row = "女　6　『メイ』　2156/03/02 07:14";
            var one = new[] { "ハンナ" };
            Assert.AreEqual(row + "\n" + Head + "『　　』\n" + User, DivePeople.Caption(row, one, 0, 0));
            Assert.AreEqual(row, DivePeople.Caption(row, new string[0], 0, 0), "人が居なければ行だけ");
            Assert.AreEqual("", DivePeople.Caption(null, null, 0, 0));
            // 照合は名、利用者の行、結果の順に進む
            Assert.AreEqual(row + "\n" + Head + DivePeople.Lit + "『ハンナ』" + DivePeople.Unlit + "\n" + User, DivePeople.Caption(row, one, 1, 0, 0));
            Assert.AreEqual(row + "\n" + Head + "『ハンナ』\n" + DivePeople.UserLine(true), DivePeople.Caption(row, one, 1, 0, 1));
            Assert.AreEqual(row + "\n" + Head + "『ハンナ』\n" + User + "　3回目　" + DivePeople.NoMatch, DivePeople.Caption(row, one, 1, 0, -1, DivePeople.Verdict(3)));
            Assert.AreEqual(row + "\n" + Head + "『ハンナ』\n" + User + "　" + DivePeople.Broken, DivePeople.Caption(row, one, 1, 0, -1, DivePeople.Broken));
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
                // 全員の名が入って全員に印が付いた並びが右上の枠の幅800に入る。字は29.333の85%。全角1字が1字ぶんの幅なので32字まで
                var full = DivePeople.Line(names, -1, 0).Substring(DivePeople.Size.Length);
                // 印は行の67%の字なので、並びの字（85%）を1とした幅は0.67÷0.85
                Assert.LessOrEqual(full.Length + names.Length * (0.67f / 0.85f), 32f, "記憶 " + i + " の並びが枠の幅を超える");
            }
        }
    }
}
