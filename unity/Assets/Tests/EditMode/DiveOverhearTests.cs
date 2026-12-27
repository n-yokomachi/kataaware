using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面4で、行を全部もう読んだ会話を主を止めずに流す列（<see cref="DiveOverhear"/>）</summary>
    public sealed class DiveOverhearTests
    {
        [Test]
        public void NothingFlowsUntilAConversationIsAdded()
        {
            var flow = new DiveOverhear();
            Assert.IsFalse(flow.Flowing);
            Assert.IsFalse(flow.Busy);
            Assert.AreEqual(0, flow.Open);
            Assert.AreEqual(-1, flow.Next);
            Assert.IsFalse(flow.Opens);
            Assert.AreEqual(-1, flow.Last);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(1f));
        }

        // 行は並びの順に1つずつ出る。出しておく秒が過ぎたら次の行、最後の行を出し終えたら帯を下げる
        [Test]
        public void TheLinesComeOutInOrderAndTheBandClosesAfterTheLast()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 2, 3, 5 });
            Assert.IsTrue(flow.Flowing);
            Assert.IsFalse(flow.Busy, "最初の行を出すまでは、会話の途中ではない");
            Assert.AreEqual(5, flow.Last);
            Assert.AreEqual(2, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.IsTrue(flow.Busy);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(0.6f));
            Assert.AreEqual(3, flow.Tick(0.5f));
            flow.Hold(1f);
            Assert.AreEqual(5, flow.Tick(1f));
            flow.Hold(0.5f);
            Assert.IsTrue(flow.Flowing, "最後の行を出している間");
            Assert.IsTrue(flow.Busy);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(0.5f));
            Assert.IsFalse(flow.Flowing);
            Assert.IsFalse(flow.Busy);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(1f), "下げた後は何も出さない");
        }

        // 動作確認の道具は、行を流し終えた会話までを済んだ会話に数える（DiveDirector.Done）
        [Test]
        public void AConversationStaysOpenUntilItsLastLineHasBeenShown()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 2, 3 });
            flow.Add(new[] { 4 });
            Assert.AreEqual(2, flow.Open);
            Assert.AreEqual(4, flow.Last);
            Assert.AreEqual(2, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(3, flow.Tick(1f));
            flow.Hold(1f);
            Assert.AreEqual(2, flow.Open, "1つ目の会話の最後の行を出している間");
            Assert.AreEqual(4, flow.Tick(1f), "続く会話は、帯を下げずに続けて出す");
            flow.Hold(1f);
            Assert.AreEqual(1, flow.Open);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(1f));
            Assert.AreEqual(0, flow.Open);
        }

        // 呼び手が待たせている間は、次の行を出さない。出していた行を出し終えたら帯を下げ、待たせるのをやめた所で続きを出す
        [Test]
        public void TheNextLineWaitsWhileTheCallerWaits()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 2, 3 });
            flow.Add(new[] { 5, 6 });
            Assert.AreEqual(2, flow.Next);
            Assert.IsTrue(flow.Opens);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(0.5f, true), "最初の会話も待つ");
            Assert.AreEqual(2, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(3, flow.Next, "流している会話の次の行");
            Assert.IsFalse(flow.Opens);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(1f, true), "会話の途中の行も待つ。出していた行は下げる");
            Assert.IsTrue(flow.Busy, "途中の行を待つ間も会話の途中");
            Assert.AreEqual(2, flow.Open);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(3f, true));
            Assert.AreEqual(3, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(5, flow.Next, "次に流し始める会話の最初の行");
            Assert.IsTrue(flow.Opens);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(1f, true), "会話の終わりで帯を下げて待つ");
            Assert.IsTrue(flow.Flowing);
            Assert.IsFalse(flow.Busy, "次の会話を待つ間は会話の途中ではない");
            Assert.AreEqual(1, flow.Open);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(3f, true));
            Assert.AreEqual(5, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(6, flow.Next);
            Assert.IsFalse(flow.Opens);
            Assert.AreEqual(6, flow.Tick(1f));
            flow.Hold(1f);
            Assert.AreEqual(-1, flow.Next);
            Assert.IsFalse(flow.Opens);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(1f, true), "出す行が無ければ、待たせていても終わる");
            Assert.IsFalse(flow.Flowing);
        }

        // 出た行の数がその数になると来る合図か。もう来た合図と、行を待たない合図は数えない
        [Test]
        public void ACueComesWhenTheCountOfLinesReachesIt()
        {
            Assert.IsTrue(DiveOverhear.Comes(8, 7, 8), "次の行で来る");
            Assert.IsTrue(DiveOverhear.Comes(7, 5, 8), "飛ばした行の合図も一緒に来る");
            Assert.IsFalse(DiveOverhear.Comes(9, 7, 8), "まだ先の行");
            Assert.IsFalse(DiveOverhear.Comes(7, 7, 8), "もう来た");
            Assert.IsFalse(DiveOverhear.Comes(-1, 7, 8), "行を待たない");
        }

        // 流している途中で次の会話を始めた時と、別の記憶へ渡る時。残りの行は呼び手が読んだ事にしてログへ残す
        [Test]
        public void StoppingReturnsTheLinesNotYetShown()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 2, 3, 4 });
            flow.Add(new[] { 6 });
            Assert.AreEqual(2, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(new[] { 3, 4, 6 }, flow.Drop());
            Assert.IsFalse(flow.Flowing);
            Assert.AreEqual(0, flow.Open);
            Assert.AreEqual(-1, flow.Last);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(2f));
            Assert.AreEqual(new int[0], flow.Drop(), "何も流していなければ空");
        }

        // 人の動きや持ち物の合図は、出た行の数で来る。まだ帯に出ていない行が合図を持つ間は、呼び手が次の会話を始めさせない
        [Test]
        public void ACueIsHeldWhileItsLineHasNotFlowedYet()
        {
            var flow = new DiveOverhear();
            Assert.IsFalse(flow.Holds(5, 1), "何も流していない");
            flow.Add(new[] { 1, 2, 3, 4 });
            flow.Add(new[] { 5, 6, 7, 8 });
            Assert.IsTrue(flow.Holds(5, 1), "4行目が出ると来る合図");
            Assert.IsTrue(flow.Holds(9, 1), "最後の行が出ると来る合図");
            Assert.IsFalse(flow.Holds(10, 1), "流さない行の合図");
            Assert.IsFalse(flow.Holds(5, 5), "もう来た合図");
            Assert.IsFalse(flow.Holds(-1, 1), "行を待たない合図");
            flow.Drop();
            Assert.IsFalse(flow.Holds(9, 1), "やめた後");
        }

        // 速める倍は 1.5 倍まで。速めた速さが自然な歩きの 1.3 倍を超えない所で止め、元から速い人は速めない
        [Test]
        public void AWalkerIsHastenedOnlyUpToABriskWalk()
        {
            Assert.AreEqual(DiveOverhear.FlowPace, DiveOverhear.Pace(0.6f, 1.2f), 1e-4f, "ゆっくり歩く人は上限の倍まで");
            Assert.AreEqual(DiveOverhear.FlowStride, DiveOverhear.Pace(1.2f, 1.2f), 1e-4f, "自然な速さで歩く人は 1.3 倍まで");
            Assert.AreEqual(1.2f, DiveOverhear.Pace(1.3f, 1.2f), 1e-4f, "少し速い人は、速めた速さが自然な歩きの 1.3 倍になる所まで");
            Assert.AreEqual(1f, DiveOverhear.Pace(1.8f, 1.2f), 1e-4f, "元から速い人は速めない");
            Assert.AreEqual(DiveOverhear.FlowPace, DiveOverhear.Pace(0f, 1.2f), 1e-4f, "歩き出しと歩き終わりの止まっている所");
        }

        // 上限いっぱいで歩く人の測った速さが、30 fps のこまの切れ目で 1.2 倍に振れても、走りの動きに移る速さに届かない
        [Test]
        public void AHastenedWalkStaysBelowTheRun()
        {
            Assert.IsTrue(DiveOverhear.FlowStride * 1.2f < PersonMotion.RunEnter);
        }

        // 主のそばへ寄る人のいちばん速い所（Gesture.PaceTop）は、寄る道のりの進み（Mover.Brisk）のいちばん急な所と合う。
        // 流れている間に速めても、その人の自然な歩きの上限いっぱいを超えない
        [Test]
        public void AHurriedApproachPeaksWithinTheBriskWalk()
        {
            const int steps = 1000;
            var steepest = 0f;
            for (var i = 0; i < steps; i++)
                steepest = Mathf.Max(steepest, (Mover.Brisk((i + 1f) / steps, 0.3f) - Mover.Brisk((float)i / steps, 0.3f)) * steps);
            Assert.AreEqual(steepest * 0.8f, Gesture.PaceTop, 0.01f);
            foreach (var natural in new[] { 0.96f, 1.27f, 1.39f })
                Assert.LessOrEqual(DiveOverhear.Pace(Gesture.PaceTop, natural) * Gesture.PaceTop, DiveOverhear.FlowStride * natural + 1e-4f);
        }

        // 会話の途中の行を待たせている間にやめても、残りの行は出ない
        [Test]
        public void DroppingWhileALineWaitsLeavesNothingToFlow()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 2, 3, 4 });
            flow.Add(new[] { 5, 6 });
            Assert.AreEqual(2, flow.Tick(0.02f));
            flow.Hold(1f);
            Assert.AreEqual(DiveOverhear.Ended, flow.Tick(1f, true));
            Assert.IsTrue(flow.Busy);
            flow.Drop();
            Assert.IsFalse(flow.Busy);
            Assert.IsFalse(flow.Flowing);
            Assert.AreEqual(0, flow.Open);
            Assert.AreEqual(-1, flow.Next);
            Assert.AreEqual(DiveOverhear.Same, flow.Tick(1f));
        }

        // 流している途中で記憶した所から続ける時。もう出た行は入れず、出し終えた会話は数えない
        [Test]
        public void LinesAlreadyOutAreLeftOutWhenTheFlowIsResumed()
        {
            var flow = new DiveOverhear();
            flow.Add(new[] { 1, 2 }, 4);
            Assert.IsFalse(flow.Flowing);
            Assert.AreEqual(0, flow.Open);
            flow.Add(new[] { 3, 4, 5 }, 4);
            flow.Add(new[] { 6 }, 4);
            Assert.AreEqual(2, flow.Open);
            Assert.AreEqual(4, flow.Next);
            Assert.AreEqual(4, flow.Tick(0.02f));
            flow.Hold(0f);
            Assert.AreEqual(5, flow.Tick(0.02f));
            flow.Hold(0f);
            Assert.AreEqual(6, flow.Tick(0.02f));
            Assert.AreEqual(1, flow.Open);
            flow.Add(null);
            flow.Add(new int[0]);
            Assert.AreEqual(1, flow.Open, "行の無い会話は数えない");
        }
    }
}
