using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>場面8の走行音。速さの割合から大きさと高さとエンジンだけの音の割合を出す。止まる音と掛け直す音を素材の途中から鳴らす位置</summary>
    public class DriveSoundPaceTests
    {
        [Test]
        public void TheRoadIsSilentWhenStoppedAndFullAtTheBandSpeed()
        {
            Assert.AreEqual(0f, DriveSound.PaceVolume(0f), 1e-6f, "止まると走行音は無い");
            Assert.AreEqual(1f, DriveSound.PaceVolume(1f), 1e-6f, "帯の速さで元の大きさ");
            Assert.AreEqual(1f, DriveSound.PaceVolume(1.25f), 1e-6f, "それより速くても大きくはしない");
            Assert.Greater(DriveSound.PaceVolume(0.5f), DriveSound.PaceVolume(0.23f), "速いほど大きい");
            Assert.Greater(DriveSound.PaceVolume(0.23f), 0f, "ゆっくり進んでいる間も鳴っている");
            Assert.AreEqual(0f, DriveSound.PaceVolume(-1f), 1e-6f);
        }

        [Test]
        public void ThePitchFollowsTheSpeed()
        {
            Assert.AreEqual(0.8f, DriveSound.PacePitch(0f), 1e-6f);
            Assert.AreEqual(1f, DriveSound.PacePitch(1f), 1e-6f, "帯の速さで元の高さ");
            Assert.AreEqual(0.9f, DriveSound.PacePitch(0.5f), 1e-6f);
            Assert.AreEqual(1.08f, DriveSound.PacePitch(1.3f), 1e-6f);
            Assert.AreEqual(1.08f, DriveSound.PacePitch(3f), 1e-6f, "上げすぎない");
        }

        [Test]
        public void TheEngineAloneIsHeardOnlyWhenSlow()
        {
            Assert.AreEqual(1f, DriveSound.IdleShare(0f), 1e-6f, "止まっている間はエンジンだけの音");
            Assert.AreEqual(0.5f, DriveSound.IdleShare(0.25f), 1e-6f);
            Assert.AreEqual(0f, DriveSound.IdleShare(0.5f), 1e-6f, "帯の速さの半分から上では鳴らさない");
            Assert.AreEqual(0f, DriveSound.IdleShare(1f), 1e-6f);
        }

        [Test]
        public void TheRestartSkipsTheKeyGoingInAndStartsBeforeItTurns()
        {
            // 素材（Ignition.wavの10.52秒）は鍵を差す音が3.6秒まで続く。鍵を回す音は3.9秒から始まる。エンジンが掛かるのは5秒を過ぎた所
            Assert.Greater(DriveSound.RestartFrom, 3.6f, "鍵を差す音は鳴らさない");
            Assert.Less(DriveSound.RestartFrom, 3.9f, "鍵を回す音の前から鳴らす");
        }

        [Test]
        public void TheHandbrakeStartsAfterTheCarHasStoppedInTheClip()
        {
            // 素材（CarStopHandbrake.wav、11.4秒）は、止まりきるのが5.7秒、ハンドブレーキを引く音が6.95秒から
            Assert.Greater(DriveSound.HandbrakeFrom, 5.7f, "止まるまでの音は鳴らさない");
            Assert.Less(DriveSound.HandbrakeFrom, 6.95f, "引く音の前から鳴らす");
        }
    }
}
