using NUnit.Framework;
using UnityEditor;

namespace HalfAware.Tests
{
    /// <summary>場面 3 の「潜る」で選ぶ行が、モニターのリストと場面 4 の記憶の一覧に合っているかを見る</summary>
    public class DiveTargetTests
    {
        const string ConnectPath = "Assets/Data/ConnectScript.asset";
        const string RosterPath = "Assets/Data/DiveRoster.asset";

        [Test]
        public void TheRowsToPickAreTheSixOnTheMonitorInTheRostersWords()
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(ConnectPath);
            Assert.That(script, Is.Not.Null, ConnectPath + " が無い");
            var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(RosterPath);
            Assert.That(roster, Is.Not.Null, RosterPath + " が無い");

            var rows = ConnectDirector.Targets(script);
            Assert.That(rows, Is.Not.Null, "モニターの文に 6 行のリストのページが無い");
            Assert.AreEqual(DiveIds.Listed.Length, rows.Length);
            for (var i = 0; i < rows.Length; i++)
            {
                Assert.AreEqual(roster[ConnectDirector.First(i)].row, rows[i], (i + 1) + " 行目を選ぶと、その行の人の記憶から始まる");
                Assert.AreNotEqual(ListFormat.Mark, rows[i][0], "リストの印は行に残さない");
            }
        }

        [Test]
        public void OutsideTheRowsTheFirstTargetIsTheTopOfTheList()
        {
            Assert.AreEqual(DiveIds.Listed[0], ConnectDirector.First(-1), "まだ答えていない");
            Assert.AreEqual(DiveIds.Listed[0], ConnectDirector.First(DiveIds.Listed.Length));
            Assert.AreEqual(DiveIds.Listed[3], ConnectDirector.First(3));
        }

        [Test]
        public void WithoutAScriptTheQuestionStaysYesAndNo()
        {
            Assert.IsNull(ConnectDirector.Targets(null));
        }
    }
}
