using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8がシーンのファイルに入れずにResourcesから読む音。ガレージの空気の音、窓を開けた時に吸う息、仮眠の寝息、朝の鳥の声</summary>
    public class DriveCueTests
    {
        [Test]
        public void TheAssetHoldsTheRoomToneAndIsQuieterThanTheRoom()
        {
            var tone = SoundCue.Load(DriveSound.AirCue);
            Assert.IsNotNull(tone, "Resources/GarageAir.asset が無い");
            Assert.IsNotNull(tone.clip, "素材が繋がっていない");
            Assert.AreEqual("RoomTone", tone.clip.name);
            Assert.Greater(tone.volume, 0f);
            Assert.Less(tone.volume, RoomTone.DefaultVolume, "自室の空気の音より小さい");
        }

        [Test]
        public void TheInhaleIsTheBreathOfTheGardenMemory()
        {
            var cue = SoundCue.Load(DriveSound.InhaleCue);
            Assert.IsNotNull(cue, "Resources/DriveInhale.asset が無い");
            Assert.IsNotNull(cue.clip, "素材が繋がっていない");
            Assert.AreEqual("GardenInhale", cue.clip.name, "場面6の記憶の頭の息と同じ素材");
            Assert.Greater(cue.volume, 0f);
        }

        /// <summary>仮眠の音は新しい素材を持たない。朝の鳥の声は場面9の朝の村と同じ素材。寝息は場面1の冒頭の呼吸と同じ素材</summary>
        [TestCase(DriveSound.DawnCue, "VillageMorning")]
        [TestCase(DriveSound.BreathCue, "Breathing")]
        public void TheNapSoundsReuseTheClipsOfOtherScenes(string name, string clip)
        {
            var cue = SoundCue.Load(name);
            Assert.IsNotNull(cue, "Resources/" + name + ".asset が無い");
            Assert.IsNotNull(cue.clip, "素材が繋がっていない");
            Assert.AreEqual(clip, cue.clip.name);
            Assert.Greater(cue.volume, 0f);
        }

        [Test]
        public void TheBirdsRiseFromSilenceAndStopAtZero()
        {
            var go = new GameObject("DriveSound");
            try
            {
                var sound = go.AddComponent<DriveSound>();
                sound.Dawn(0f, 0f);
                Assert.AreEqual(0, go.GetComponentsInChildren<AudioSource>(true).Length, "止めるだけなら音源を作らない");
                sound.Dawn(1f, 2f);
                var sources = go.GetComponentsInChildren<AudioSource>(true);
                Assert.AreEqual(1, sources.Length);
                var birds = sources[0];
                var cue = SoundCue.Load(DriveSound.DawnCue);
                Assert.AreSame(cue.clip, birds.clip);
                Assert.IsTrue(birds.loop);
                Assert.AreEqual(0f, birds.spatialBlend, 1e-6f, "2Dで鳴らす");
                Assert.AreEqual(0f, birds.volume, 1e-6f, "秒を渡した時は0から上げる");
                sound.Dawn(1f, 0f);
                Assert.AreEqual(cue.volume, birds.volume, 1e-6f, "秒が0ならその場で素材の大きさにする");
                sound.Dawn(0.5f, 0f);
                Assert.AreEqual(cue.volume * 0.5f, birds.volume, 1e-6f, "割合を掛ける");
                sound.Dawn(0f, 0f);
                Assert.IsFalse(birds.isPlaying, "0にしたら止まる");
                Assert.AreEqual(1, go.GetComponentsInChildren<AudioSource>(true).Length, "音源は1つだけ");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheSourceIsMadeBelowTheDriveSoundAndLoops()
        {
            var go = new GameObject("DriveSound");
            try
            {
                var sound = go.AddComponent<DriveSound>();
                Assert.AreEqual(0, go.GetComponentsInChildren<AudioSource>(true).Length, "鳴らすまで音源を作らない");
                sound.Air(true);
                var sources = go.GetComponentsInChildren<AudioSource>(true);
                Assert.AreEqual(1, sources.Length);
                var air = sources[0];
                var tone = SoundCue.Load(DriveSound.AirCue);
                Assert.AreNotSame(go, air.gameObject, "走行音のこもりの蓋が掛からないように別の物に作る");
                Assert.AreSame(tone.clip, air.clip);
                Assert.IsTrue(air.loop);
                Assert.AreEqual(0f, air.spatialBlend, 1e-6f, "2Dで鳴らす");
                Assert.AreEqual(tone.volume, air.volume, 1e-6f);
                sound.Air(true);
                Assert.AreEqual(1, go.GetComponentsInChildren<AudioSource>(true).Length, "音源は1つだけ");
                sound.Air(false);
                Assert.IsFalse(air.isPlaying, "止めたら鳴っていない");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
