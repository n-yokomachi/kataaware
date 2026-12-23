using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面10で右上の行を頭から1字ずつ出す文字列（RowType）</summary>
    public class RowTypeTests
    {
        // 名を呼ばれるまでは鉤括弧だけ。もう一度呼ばれると名から先に入る
        [Test]
        public void TheNameFillsTheEmptyBracketsFirst()
        {
            const string row = "女　32　『ローズ』　2166";
            Assert.AreEqual("<alpha=#00>女　32　<alpha=#FF>『<alpha=#00>ローズ<alpha=#FF>』　<alpha=#00>2166", RowType.Frame(row));
            Assert.AreEqual("<alpha=#00>女　32　<alpha=#FF>『ローズ』　<alpha=#00>2166", RowType.Named(row, 3));
            Assert.AreEqual("女　<alpha=#00>32　<alpha=#FF>『ローズ』　<alpha=#00>2166", RowType.Named(row, 4));
            Assert.AreEqual(10, RowType.Letters(row));
            Assert.AreEqual(row, RowType.Named(row, 10), "入れ終えたらタグは残らない");
        }

        [Test]
        public void TheRestOfTheRowStaysTransparent()
        {
            Assert.AreEqual("<alpha=#00>女　32", RowType.Upto("女　32", 0));
            Assert.AreEqual("女<alpha=#00>　32", RowType.Upto("女　32", 1));
            Assert.AreEqual("女　<alpha=#00>32", RowType.Upto("女　32", 2), "空白も1字として数える");
            Assert.AreEqual("女　32", RowType.Upto("女　32", 4), "出し終えたらタグは残らない");
            Assert.AreEqual("女　32", RowType.Upto("女　32", 100));
            Assert.AreEqual(string.Empty, RowType.Upto(null, 3));
        }

        [Test]
        public void EveryStepKeepsTheSameLetters()
        {
            var row = Reunion.Row;
            for (var i = 0; i <= row.Length; i++)
                Assert.AreEqual(row, RowType.Upto(row, i).Replace(RowDrain.Hide, string.Empty), i + "字目");
        }

        [Test]
        public void TheLettersComeOutOverTheGivenSeconds()
        {
            Assert.AreEqual(0, RowType.Shown(-0.1f, 0.7f, 10));
            Assert.AreEqual(1, RowType.Shown(0f, 0.7f, 10), "口が動き始めた所で1字目が出る");
            Assert.AreEqual(6, RowType.Shown(0.36f, 0.7f, 10));
            Assert.AreEqual(10, RowType.Shown(0.7f, 0.7f, 10));
            Assert.AreEqual(10, RowType.Shown(0f, 0f, 10), "秒が無ければその場で全部出す");
            var was = 0;
            for (var t = 0f; t < 1f; t += 0.01f)
            {
                var now = RowType.Shown(t, 0.7f, 10);
                Assert.GreaterOrEqual(now, was);
                was = now;
            }
        }
    }
}
