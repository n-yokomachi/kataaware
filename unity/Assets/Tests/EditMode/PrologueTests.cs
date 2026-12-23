using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>冒頭の回想の段取り（<see cref="PrologueBeats"/>）と、段取りで動く人（<see cref="StagedActor"/>）の計算</summary>
    public class PrologueTests
    {
        [Test]
        public void EveryCutHasItsOwnStretch()
        {
            Assert.AreEqual(System.Enum.GetValues(typeof(PrologueCut)).Length, PrologueBeats.Count);
            for (var i = 0; i < PrologueBeats.Count; i++)
            {
                var cut = (PrologueCut)i;
                float local;
                Assert.AreEqual(cut, PrologueBeats.At(PrologueBeats.From(cut) + 0.01f, out local));
                Assert.AreEqual(0.01f, local, 1e-3f);
            }
        }

        [Test]
        public void PastTheEndStaysOnTheLastCut()
        {
            float local;
            Assert.AreEqual(PrologueCut.Night, PrologueBeats.At(PrologueBeats.Total + 5f, out local));
            Assert.AreEqual(PrologueBeats.Length(PrologueCut.Night), local, 1e-3f);
            Assert.AreEqual(1f, PrologueBeats.Cover(PrologueBeats.Total), 1e-3f);
            Assert.AreEqual(0f, PrologueBeats.Cover(PrologueBeats.Total - PrologueBeats.Shut - 0.1f), 1e-3f);
        }

        [Test]
        public void TheNameIsNeverSpoken()
        {
            var full = PrologueBeats.Subtitle(PrologueCut.Called, PrologueBeats.LineAt + 0.1f);
            StringAssert.StartsWith("「" + PrologueBeats.Blank, full);
            StringAssert.DoesNotContain("ローズ", full);
            Assert.AreEqual(string.Empty, PrologueBeats.Blank.Trim());
        }

        [Test]
        public void TheLineFadesToBracketsOfTheSameWidth()
        {
            var full = PrologueBeats.Subtitle(PrologueCut.Fading, 0f);
            var gone = PrologueBeats.Subtitle(PrologueCut.Fading, PrologueBeats.LoseTo + 0.1f);
            Assert.AreEqual(full.Length, gone.Length);
            Assert.AreEqual(string.Empty, gone.Trim('「', '」').Trim());
        }

        [Test]
        public void TravelFollowsThePace()
        {
            var pace = new[] { P(0f, 2f), P(1f, 2f), P(2f, 0f) };
            Assert.AreEqual(2f, StagedActor.Travelled(pace, 1f), 1e-4f);
            Assert.AreEqual(3f, StagedActor.Travelled(pace, 2f), 1e-4f);
            Assert.AreEqual(3f, StagedActor.Travelled(pace, 9f), 1e-4f);
            Assert.AreEqual(-2f, StagedActor.Travelled(pace, -1f), 1e-4f);
        }

        [Test]
        public void ThePathGoesOnPastItsEnd()
        {
            Vector3 ahead;
            var points = new[] { Vector3.zero, new Vector3(0f, 0f, 2f), new Vector3(3f, 0f, 2f) };
            Assert.Less(Vector3.Distance(new Vector3(1f, 0f, 2f), StagedActor.Along(points, 3f, out ahead)), 1e-4f);
            Assert.Less(Vector3.Distance(Vector3.right, ahead), 1e-4f);
            Assert.Less(Vector3.Distance(new Vector3(5f, 0f, 2f), StagedActor.Along(points, 7f, out ahead)), 1e-4f);
        }

        [Test]
        public void GesturesRiseHoldAndFall()
        {
            var act = new StagedActor.Act { at = 1f, rise = 1f, hold = 1f, fall = 1f, amount = 1f };
            Assert.AreEqual(0f, StagedActor.Weight(act, 0.9f), 1e-4f);
            Assert.AreEqual(1f, StagedActor.Weight(act, 2.5f), 1e-4f);
            Assert.AreEqual(0f, StagedActor.Weight(act, 4.1f), 1e-4f);
            act.hold = 0f;
            Assert.AreEqual(1f, StagedActor.Weight(act, 100f), 1e-4f);
        }

        [Test]
        public void ThePrologueIsNotSaved()
        {
            Assert.IsTrue(StageMap.IsUnsaved(PrologueBeats.Scene));
            Assert.AreEqual(0, StageMap.StageOf(PrologueBeats.Scene, null));
        }

        static StagedActor.Pace P(float at, float speed) { return new StagedActor.Pace { at = at, speed = speed }; }
    }
}
