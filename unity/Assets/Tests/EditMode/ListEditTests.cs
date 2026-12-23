using NUnit.Framework;
using TMPro;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>走査条件の1行の値を打ち直して見せる所と、空いた名の欄のカーソル</summary>
    public class ListEditTests
    {
        const string From = "利用者: 『 』\n距離: ランダム\n期間: 2156/03/02 - 2156/03/03";
        const string To = "利用者: 『 』\n距離: ランダム\n期間: 指定なし";

        [Test]
        public void OneChangedValueIsAnEdit()
        {
            int row, keep;
            Assert.IsTrue(ListEdit.Between(From, To, out row, out keep));
            Assert.AreEqual(2, row);
            Assert.AreEqual("期間: ".Length, keep, "見出しは残す");
        }

        [Test]
        public void OtherPagesAreNotEdits()
        {
            int row, keep;
            Assert.IsFalse(ListEdit.Between(null, To, out row, out keep));
            Assert.IsFalse(ListEdit.Between(To, To, out row, out keep));
            Assert.IsFalse(ListEdit.Between("利用者: 『 』", To, out row, out keep), "行の数が違う");
            Assert.IsFalse(ListEdit.Between(From, "利用者: 『 』\n距離: 近い\n期間: 指定なし", out row, out keep), "2行が違う");
            Assert.IsFalse(ListEdit.Between("2166/08/15", "2166/08/15  売却   6枚", out row, out keep), "紙のメモの書き足し");
        }

        [Test]
        public void TheDatesGoOneByOneAndTheNewValueComesOneByOne()
        {
            Assert.AreEqual(From, ListEdit.At(From, To, 0f));
            StringAssert.EndsWith("期間: 2156/03/02 - 2156/03/0", ListEdit.At(From, To, ListEdit.Erase * 1.5f));
            var erased = "2156/03/02 - 2156/03/03".Length * ListEdit.Erase;
            StringAssert.EndsWith("期間: ", ListEdit.At(From, To, erased + ListEdit.Gap * 0.5f));
            StringAssert.EndsWith("期間: 指", ListEdit.At(From, To, erased + ListEdit.Gap + ListEdit.Type * 0.5f));
            Assert.AreEqual(To, ListEdit.At(From, To, ListEdit.Seconds(From, To)));
        }

        [Test]
        public void TheRestPagesAreAnEdit()
        {
            var script = UnityEditor.AssetDatabase.LoadAssetAtPath<RoomScript>("Assets/Data/RestScript.asset");
            var pages = script.Find(ConnectIds.Dive).Lines;
            int row, keep;
            Assert.IsTrue(ListEdit.Between(pages[0], pages[1], out row, out keep), "場面5で期間の指定が外れる所");
            Assert.IsFalse(ListEdit.Between(pages[1], pages[2], out row, out keep));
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
                view.Show(ListFormat.Mark + "女　29　『マリー』　2163/08/16 19:45", true);
                Assert.IsFalse(cursor.Shown);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
