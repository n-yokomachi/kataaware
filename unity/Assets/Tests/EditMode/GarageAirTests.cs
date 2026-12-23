using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面8のガレージの空気の音。素材のアセットと鳴らす音源の作り</summary>
    public class GarageAirTests
    {
        [Test]
        public void TheAssetHoldsTheRoomToneAndIsQuieterThanTheRoom()
        {
            var tone = Resources.Load<GarageAir>(GarageAir.Path);
            Assert.IsNotNull(tone, "Resources/GarageAir.asset が無い");
            Assert.IsNotNull(tone.clip, "素材が繋がっていない");
            Assert.AreEqual("RoomTone", tone.clip.name);
            Assert.Greater(tone.volume, 0f);
            Assert.Less(tone.volume, RoomTone.DefaultVolume, "自室の空気の音より小さい");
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
                var tone = Resources.Load<GarageAir>(GarageAir.Path);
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
