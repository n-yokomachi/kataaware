using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>押している間だけ吸う一服（場面5と場面7）の秒数の計算と入力の受け方</summary>
    public class SmokeHoldTests
    {
        [Test]
        public void ADragStaysBetweenTheShortestAndTheLongest()
        {
            Assert.AreEqual(SmokeHold.ShortestDrag, SmokeHold.DragLength(0.1f), 1e-5f, "すぐ離しても最短までは吸う");
            Assert.AreEqual(2f, SmokeHold.DragLength(2f), 1e-5f);
            Assert.AreEqual(SmokeBeats.DragSeconds, SmokeHold.DragLength(60f), 1e-5f, "押し続けても吸う音の長さまで");
        }

        [Test]
        public void TheBlowIsProportionalToTheDrag()
        {
            Assert.AreEqual(SmokeHold.ShortestBlow, SmokeHold.BlowLength(SmokeHold.ShortestDrag), 1e-5f);
            Assert.AreEqual(SmokeBeats.BlowSeconds, SmokeHold.BlowLength(SmokeHold.LongestDrag), 1e-5f);
            var middle = (SmokeHold.ShortestDrag + SmokeHold.LongestDrag) * 0.5f;
            Assert.AreEqual((SmokeHold.ShortestBlow + SmokeBeats.BlowSeconds) * 0.5f, SmokeHold.BlowLength(middle), 1e-4f);
        }

        [Test]
        public void TheDragSoundFadesBeforeItStops()
        {
            Assert.AreEqual(1f, SmokeHold.DragGain(0f), 1e-5f);
            Assert.AreEqual(0.5f, SmokeHold.DragGain(SmokeHold.DragFade * 0.5f), 1e-4f);
            Assert.AreEqual(0f, SmokeHold.DragGain(SmokeHold.DragFade), 1e-5f);
        }

        [Test]
        public void OnlyAShortenedBlowFadesAtItsEnd()
        {
            Assert.AreEqual(1f, SmokeHold.BlowGain(0f, 2f), 1e-5f);
            Assert.AreEqual(1f, SmokeHold.BlowGain(2f - SmokeHold.BlowFade, 2f), 1e-4f);
            Assert.AreEqual(0.5f, SmokeHold.BlowGain(2f - SmokeHold.BlowFade * 0.5f, 2f), 1e-4f);
            Assert.AreEqual(0f, SmokeHold.BlowGain(2f, 2f), 1e-5f);
            Assert.AreEqual(1f, SmokeHold.BlowGain(SmokeBeats.BlowSeconds, SmokeBeats.BlowSeconds), 1e-5f, "最長なら音源の終わりまで鳴らす");
        }

        [Test]
        public void TheDazeThinsWithTheTotalAndStopsAtTheFloor()
        {
            var need = SmokeHold.Need(2f);
            Assert.AreEqual(SmokeBeats.DragSeconds * 2f, need, 1e-5f);
            Assert.AreEqual(0.8f, SmokeHold.Daze(0.8f, 0.25f, 0f, need), 1e-5f);
            Assert.AreEqual(0.5f, SmokeHold.Daze(0.8f, 0.25f, need * 0.5f, need), 1e-4f);
            Assert.AreEqual(0.2f, SmokeHold.Daze(0.8f, 0.25f, need, need), 1e-4f);
            Assert.AreEqual(0.2f, SmokeHold.Daze(0.8f, 0.25f, need * 3f, need), 1e-4f);
        }

        [Test]
        public void TwoLongestDragsAreEnough()
        {
            var need = SmokeHold.Need(2f);
            Assert.IsFalse(SmokeHold.Enough(SmokeBeats.DragSeconds, need));
            Assert.IsFalse(SmokeHold.Enough(need - 0.1f, need));
            // 毎フレーム加えた合計でも届く
            var drawn = 0f;
            for (var i = 0; i < 740; i++) drawn += 0.01f;
            Assert.IsTrue(SmokeHold.Enough(drawn, need));
        }

        [Test]
        public void HoldingOnTakesWholeDragsWithAGapBetween()
        {
            var one = SmokeHold.Lift + SmokeBeats.DragSeconds + SmokeBeats.HoldSeconds + SmokeBeats.BlowSeconds;
            Assert.AreEqual(one, SmokeHold.Span(1f), 1e-4f);
            Assert.AreEqual(one * 2f + SmokeHold.Gap, SmokeHold.Span(2f), 1e-4f);
            Assert.AreEqual(SmokeHold.Span(2f), SmokeHold.Span(1.5f), 1e-4f, "途中で足りても最後の一口は最長まで吸う");
        }

        [Test]
        public void ThePressThatTurnedThePageDoesNotStartADrag()
        {
            var input = new SmokeInput();
            input.Begin();
            Assert.IsFalse(input.Read(true), "ページを送った一押しがまだ続いている");
            Assert.IsFalse(input.Read(false));
            Assert.IsTrue(input.Read(true), "離してから押せば吸う");
            input.Begin();
            Assert.IsFalse(input.Read(true));
        }

        [Test]
        public void AToolCanHoldItDown()
        {
            var input = new SmokeInput();
            input.Begin();
            input.Forced = true;
            Assert.IsTrue(input.Read(false));
            input.Forced = false;
            Assert.IsFalse(input.Read(false));
        }

        // 案内は吸い始められる間だけ出す。煙草を口元へ上げている間は煙草の先が案内の字に重なるので、押して吸い始めた所で消す
        [Test]
        public void ThePromptShowsOnlyWhileADragCanStart()
        {
            var go = new GameObject("SmokeHoldTests");
            try
            {
                var flow = go.AddComponent<SceneFlow>();
                var cigarette = go.AddComponent<Cigarette>();
                var input = new SmokeInput();
                cigarette.OpenHold();
                input.Step(flow, cigarette, true);
                Assert.AreEqual(SmokeHold.Prompt, flow.ActionPrompt);
                input.Forced = true;
                input.Step(flow, cigarette, true);
                Assert.IsTrue(cigarette.Breathing);
                Assert.IsNull(flow.ActionPrompt);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThePromptAddsTheLongPressAfterTheName()
        {
            Assert.AreEqual(HudView.Prompt("煙草をふかす") + "（長押し）", SmokeHold.Prompt);
        }
    }
}
