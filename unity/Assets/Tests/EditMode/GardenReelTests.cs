using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面10のモンタージュの三枚目を連続したコマで流す時刻の計算と、演出がコマと言葉を出す順</summary>
    public class GardenReelTests
    {
        const int Frames = 30;
        const float After = 1f;
        /// <summary>言葉を出し切る秒。アセットの既定の値と違う秒にする。演出がアセットの秒を読む事も見るため</summary>
        const float Seconds = 1.5f;

        [TearDown]
        public void Reset()
        {
            ReunionHandoff.Clear();
            GardenHandoff.Clear();
            SaveStore.Box = null;
        }

        [Test]
        public void TheCutFrameHoldsBeforeTheWalkGoesOn()
        {
            Assert.AreEqual(0, GardenReel.Frame(0f, Frames));
            Assert.AreEqual(0, GardenReel.Frame(GardenReel.HoldFirst - 0.01f, Frames));
            Assert.AreEqual(1, GardenReel.Frame(GardenReel.HoldFirst, Frames));
        }

        [Test]
        public void TheWalkGoesOnOneFrameATick()
        {
            for (var k = 1; k < Frames; k++)
            {
                var t = GardenReel.HoldFirst + (k - 1) * PersonMotion.Tick + PersonMotion.Tick * 0.5f;
                Assert.AreEqual(k, GardenReel.Frame(t, Frames), "コマ " + k);
            }
        }

        [Test]
        public void TheLastFrameStays()
        {
            var ends = GardenReel.Ends(Frames);
            Assert.AreEqual(Frames - 2, GardenReel.Frame(ends - PersonMotion.Tick * 0.5f, Frames));
            Assert.AreEqual(Frames - 1, GardenReel.Frame(ends, Frames));
            Assert.AreEqual(Frames - 1, GardenReel.Frame(ends + 100f, Frames));
        }

        [Test]
        public void AReelOfOneFrameIsAStill()
        {
            Assert.AreEqual(0, GardenReel.Frame(100f, 1));
            Assert.AreEqual(0f, GardenReel.Ends(1));
        }

        [Test]
        public void TheWordsWaitForTheLastFrame()
        {
            var line = Reunion.Voice;
            var from = GardenReel.Ends(Frames) + After;
            Assert.AreEqual(0, GardenReel.Shown(from - 0.01f, Frames, After, Seconds, line.Length));
            Assert.AreEqual(1, GardenReel.Shown(from + 0.001f, Frames, After, Seconds, line.Length));
            Assert.Less(GardenReel.Shown(from + Seconds * 0.5f, Frames, After, Seconds, line.Length), line.Length);
            Assert.AreEqual(line.Length, GardenReel.Shown(from + Seconds, Frames, After, Seconds, line.Length));
        }

        [Test]
        public void TheWordsKeepTheirWidthWhileTheyComeOut()
        {
            var line = Reunion.Voice;
            var part = GardenReel.Upto(line, 4);
            Assert.AreEqual(line.Length, part.Length);
            Assert.AreEqual(line.Substring(0, 4), part.Substring(0, 4));
            Assert.AreEqual(new string(GardenMemory.Blank, line.Length - 4), part.Substring(4));
            Assert.AreEqual(new string(GardenMemory.Blank, line.Length), GardenReel.Upto(line, 0));
            Assert.AreEqual(line, GardenReel.Upto(line, line.Length));
            Assert.AreEqual(string.Empty, GardenReel.Upto(null, 3));
        }

        [Test]
        public void TheCellsRunFromTheTopLeft()
        {
            var reel = ScriptableObject.CreateInstance<GardenReel>();
            try
            {
                reel.Set(Texture2D.blackTexture, 6, 5, Frames, Seconds);
                Assert.IsTrue(reel.Usable);
                Same(new Rect(0f, 4f / 5f, 1f / 6f, 1f / 5f), reel.Cell(0));
                Same(new Rect(5f / 6f, 4f / 5f, 1f / 6f, 1f / 5f), reel.Cell(5));
                Same(new Rect(0f, 3f / 5f, 1f / 6f, 1f / 5f), reel.Cell(6));
                Same(new Rect(5f / 6f, 0f, 1f / 6f, 1f / 5f), reel.Cell(Frames - 1));
                // 範囲の外は端のコマに丸める
                Same(reel.Cell(0), reel.Cell(-3));
                Same(reel.Cell(Frames - 1), reel.Cell(Frames + 3));
                reel.Set(Texture2D.blackTexture, 6, 5, 31, Seconds);
                Assert.IsFalse(reel.Usable, "並びに収まらないコマの数は使わない");
                reel.Set(null, 6, 5, Frames, Seconds);
                Assert.IsFalse(reel.Usable, "絵が無いコマは使わない");
            }
            finally
            {
                Object.DestroyImmediate(reel);
            }
        }

        [Test]
        public void TheThirdPictureResumesTheGardenBeforeTheWords()
        {
            SaveStore.Box = new MemoryBox();
            var go = new GameObject("ReunionDirector");
            var reel = ScriptableObject.CreateInstance<GardenReel>();
            try
            {
                reel.Set(Texture2D.blackTexture, 6, 5, Frames, Seconds);
                var d = go.AddComponent<ReunionDirector>();
                d.Reel = reel;
                Assert.AreSame(reel, d.Reel);
                ToTheThirdPicture(d);
                // 途切れたコマと歩いてくる間は言葉を出さない。Eも受けない
                d.Step(GardenReel.Ends(Frames), true);
                Assert.AreEqual(2, d.MontageFrame);
                Assert.AreEqual(-1, d.Page);
                // 最後のコマになって少し置いてから言葉が出始める。出している途中のEは受けない
                d.Step(After + 0.1f, false);
                Assert.AreEqual(0, d.Page);
                d.Step(0.1f, true);
                Assert.AreEqual(2, d.MontageFrame, "出している途中は送れない");
                // 出し終えてからEで今の場面へ戻る
                d.Step(Seconds, false);
                Assert.AreEqual(2, d.MontageFrame);
                d.Step(0.1f, true);
                Assert.AreEqual(ReunionDirector.Beat.Last, d.Current);
                Assert.AreEqual(-1, d.MontageFrame);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(reel);
            }
        }

        [Test]
        public void AReelThatDoesNotFitIsNotUsed()
        {
            var go = new GameObject("ReunionDirector");
            var reel = ScriptableObject.CreateInstance<GardenReel>();
            try
            {
                reel.Set(Texture2D.blackTexture, 2, 2, 5, Seconds);
                var d = go.AddComponent<ReunionDirector>();
                d.Reel = reel;
                Assert.IsNull(d.Reel);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(reel);
            }
        }

        /// <summary>場面10を頭から進めてモンタージュの三枚目に替わった所まで（ReunionTestsの通しと同じ進め方）</summary>
        static void ToTheThirdPicture(ReunionDirector d)
        {
            d.Begin();
            d.Step(d.StepAt, false);
            d.Step(d.ReleaseAt, false);
            d.Step(0.1f, false);
            d.Step(0.1f, false);
            d.Step(5f, false);
            Assert.AreEqual(0, d.MontageFrame);
            d.Step(2.1f, false);
            Assert.AreEqual(1, d.MontageFrame);
            d.Step(1.1f, false);
            for (var i = 0; i < Reunion.SameFaceLines.Length; i++) d.Step(0.1f, true);
            Assert.AreEqual(2, d.MontageFrame);
            Assert.AreEqual(-1, d.Page);
        }

        static void Same(Rect expected, Rect actual)
        {
            Assert.AreEqual(expected.x, actual.x, 1e-5f);
            Assert.AreEqual(expected.y, actual.y, 1e-5f);
            Assert.AreEqual(expected.width, actual.width, 1e-5f);
            Assert.AreEqual(expected.height, actual.height, 1e-5f);
        }
    }
}
