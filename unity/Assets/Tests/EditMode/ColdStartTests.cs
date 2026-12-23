using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面8で仮眠から覚めた後の段取り。アクセルで鍵を回す。エンジンが掛かった後に走り出して仮眠の段を出す</summary>
    public class ColdStartTests
    {
        const float Dead = 0.1f;
        const float Catch = 1.15f;
        const float After = 6f;
        const float Frame = 1f / 60f;

        static ColdStart Parked()
        {
            var start = new ColdStart();
            start.Park();
            return start;
        }

        [Test]
        public void ItStartsOutsideTheSequence()
        {
            var start = new ColdStart();
            Assert.AreEqual(ColdStartBeat.Off, start.Beat);
            Assert.IsFalse(start.Stalled);
            Assert.IsFalse(start.TakeKey(1f, Dead), "停まっていない時はアクセルで鍵を回さない");
            Assert.IsFalse(start.TakeCatch(10f, Catch));
            Assert.IsFalse(start.TakeLine(100f, After), "仮眠から覚めていない時は仮眠の段を出さない");
        }

        [Test]
        public void TheCarStaysParkedUntilTheGasIsPressed()
        {
            var start = Parked();
            Assert.IsTrue(start.Stalled);
            Assert.IsFalse(start.TakeKey(0f, Dead));
            Assert.IsFalse(start.TakeKey(-1f, Dead), "ブレーキでは鍵を回さない");
            Assert.IsFalse(start.TakeKey(Dead * 0.5f, Dead), "遊びの中では鍵を回さない");
            Assert.IsFalse(start.TakeCatch(10f, Catch), "鍵を回していない間はエンジンが掛からない");
            Assert.AreEqual(ColdStartBeat.Parked, start.Beat);
        }

        [Test]
        public void TheKeyTurnsOnceAndTheEngineCatchesAfterTheSeconds()
        {
            var start = Parked();
            Assert.IsTrue(start.TakeKey(1f, Dead));
            Assert.AreEqual(ColdStartBeat.Cranking, start.Beat);
            Assert.IsFalse(start.TakeKey(1f, Dead), "鍵を回す音は一度だけ");
            var caught = 0;
            var at = 0f;
            for (var t = Frame; t < 3f; t += Frame)
            {
                if (!start.TakeCatch(Frame, Catch)) continue;
                caught++;
                at = t;
            }
            Assert.AreEqual(1, caught, "掛かるのは一度だけ");
            Assert.AreEqual(Catch, at, Frame * 1.5f);
            Assert.AreEqual(ColdStartBeat.Away, start.Beat);
            Assert.IsFalse(start.Stalled, "掛かった後は車を動かせる");
        }

        [Test]
        public void TheEngineCatchesEvenIfTheGasIsReleased()
        {
            var start = Parked();
            start.TakeKey(1f, Dead);
            Assert.IsFalse(start.TakeKey(0f, Dead));
            Assert.IsFalse(start.TakeCatch(Catch * 0.5f, Catch));
            Assert.IsTrue(start.TakeCatch(Catch * 0.5f, Catch), "短く踏んだだけでも掛かる");
        }

        [Test]
        public void ZeroSecondsCatchOnTheSameFrame()
        {
            var start = Parked();
            Assert.IsTrue(start.TakeKey(1f, Dead));
            Assert.IsTrue(start.TakeCatch(0f, 0f));
        }

        [Test]
        public void TheLineComesOnceAfterTheCarHasRolledAway()
        {
            var start = Parked();
            Assert.IsFalse(start.TakeLine(100f, After), "エンジンを掛ける前は出さない");
            start.TakeKey(1f, Dead);
            Assert.IsFalse(start.TakeLine(100f, After), "鍵を回している間は出さない");
            start.TakeCatch(Catch, Catch);
            Assert.IsFalse(start.TakeLine(After - 0.1f, After), "走り出す前は出さない");
            Assert.IsTrue(start.TakeLine(After, After));
            Assert.AreEqual(ColdStartBeat.Off, start.Beat, "段取りを終える");
            Assert.IsFalse(start.TakeLine(After + 50f, After), "二度は出さない");
        }

        [Test]
        public void ResetLeavesTheSequenceAndParkStartsItAgain()
        {
            var start = Parked();
            start.TakeKey(1f, Dead);
            Assert.IsFalse(start.TakeCatch(Catch * 0.9f, Catch));
            start.Reset();
            Assert.AreEqual(ColdStartBeat.Off, start.Beat);
            Assert.IsFalse(start.TakeCatch(10f, Catch));
            start.Park();
            start.TakeKey(1f, Dead);
            Assert.IsFalse(start.TakeCatch(Catch * 0.5f, Catch), "前に鍵を回した秒は残らない");
            Assert.IsTrue(start.TakeCatch(Catch * 0.5f, Catch));
        }
    }
}
