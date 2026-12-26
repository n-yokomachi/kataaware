using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>走査条件の1行の値を打ち直して見せる所と、空いた名の欄のカーソル</summary>
    public class ListEditTests
    {
        const string From = "利用者: 『 』\n距離: ランダム\n期間: 2156/03/02 - 2156/03/03";
        const string To = "利用者: 『 』\n距離: 指定なし\n期間: 指定なし";

        [Test]
        public void ChangedValuesAreAnEditFromTheBottomRow()
        {
            Assert.AreEqual(new[] { 2, 1 }, ListEdit.Rows(From, To).ToArray());
            Assert.AreEqual(new[] { 2 }, ListEdit.Rows(From, From.Replace("2156/03/02 - 2156/03/03", "指定なし")).ToArray());
        }

        [Test]
        public void OtherPagesAreNotEdits()
        {
            Assert.IsNull(ListEdit.Rows(null, To));
            Assert.IsNull(ListEdit.Rows(To, To));
            Assert.IsNull(ListEdit.Rows("利用者: 『 』", To), "行の数が違う");
            Assert.IsNull(ListEdit.Rows(From, From.Replace("距離", "範囲")), "見出しが違う");
            Assert.IsNull(ListEdit.Rows("2166/08/15", "2166/08/15  売却   6枚"), "紙のメモの書き足し");
        }

        [Test]
        public void TheValuesGoInOneRunAndTheNewOnesComeOneByOne()
        {
            int row;
            Assert.AreEqual(From, ListEdit.At(From, To, 0f));
            StringAssert.EndsWith("期間: 2156/03/02 - 2156/03/0", ListEdit.At(From, To, ListEdit.Erase * 1.5f, out row));
            Assert.AreEqual(2, row);
            var dates = "2156/03/02 - 2156/03/03".Length;
            // 期間を消しきった次の1字は、間を置かずに距離から消える
            StringAssert.EndsWith("距離: ランダ\n期間: ", ListEdit.At(From, To, ListEdit.Erase * (dates + 1.5f), out row));
            Assert.AreEqual(1, row);
            var erased = (dates + "ランダム".Length) * ListEdit.Erase;
            StringAssert.EndsWith("距離: \n期間: ", ListEdit.At(From, To, erased + ListEdit.Gap * 0.5f));
            StringAssert.EndsWith("距離: \n期間: 指", ListEdit.At(From, To, erased + ListEdit.Gap + ListEdit.Type * 0.5f, out row));
            Assert.AreEqual(2, row);
            StringAssert.EndsWith("距離: 指\n期間: 指定なし", ListEdit.At(From, To, erased + ListEdit.Gap + ListEdit.Type * 4.5f, out row));
            Assert.AreEqual(1, row);
            Assert.AreEqual(To, ListEdit.At(From, To, ListEdit.Seconds(From, To)));
        }

        [Test]
        public void TheRestPagesAreAnEdit()
        {
            var script = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomScript>("Assets/Data/RestScript.asset");
            var pages = script.Find(ConnectIds.Dive).Lines;
            Assert.AreEqual(ListFormat.Mark + GardenMemory.Row, pages[2], "相手の行は場面6の右上の行と同じ");
            Assert.AreEqual(new[] { 4, 3 }, ListEdit.Rows(pages[0], pages[1]).ToArray(), "場面5で期間と距離の指定が続けて外れる所");
            Assert.IsNull(ListEdit.Rows(pages[1], pages[2]));
        }

        [Test]
        public void OnlyTheBlankNamePageHoldsTheReader()
        {
            Assert.IsTrue(ListFormat.OnlyBlankName(ListFormat.Mark + "利用者: 『 』"));
            Assert.IsFalse(ListFormat.OnlyBlankName(ListFormat.Mark + From));
            Assert.IsFalse(ListFormat.OnlyBlankName(ListFormat.Mark + "利用者: 『ローズ』"));
            Assert.IsFalse(ListFormat.OnlyBlankName(null));
        }

        [Test]
        public void TheRefusedNameShakesAndComesBack()
        {
            Assert.AreEqual(0f, ListView.RefuseOffset(0f));
            Assert.AreNotEqual(0f, ListView.RefuseOffset(ListView.RefuseSeconds * 0.05f));
            Assert.AreEqual(0f, ListView.RefuseOffset(ListView.RefuseSeconds * 0.5f), "止まってから次のページへ送る");
        }

        [Test]
        public void TheCursorWaitsInTheBlankNameAndLeavesWithIt()
        {
            var go = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var view = ListView.Build((RectTransform)go.transform);
                view.Visible = true;
                view.Show(ListFormat.Mark + "利用者: 『 』", true);
                var cursor = view.Table.GetComponentInChildren<TextCursor>(true);
                Assert.IsNotNull(cursor);
                Assert.IsTrue(cursor.Shown);
                var info = view.Table.textInfo;
                var open = -1;
                for (var i = 0; i < info.characterCount; i++) if (info.characterInfo[i].character == RowDrain.Open) open = i;
                var x = cursor.transform.localPosition.x;
                Assert.Greater(x, info.characterInfo[open].xAdvance - 0.01f, "開きの鉤括弧より右");
                Assert.Less(x, info.characterInfo[open + 1].topRight.x, "閉じの鉤括弧より左");
                view.Show(ListFormat.Mark + GardenMemory.Row, true);
                Assert.IsFalse(cursor.Shown);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
