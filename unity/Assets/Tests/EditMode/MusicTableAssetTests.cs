using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>BGM の割り当てのアセット（Resources/MusicTable）と、曲の取り込みの設定を確かめる</summary>
    public class MusicTableAssetTests
    {
        /// <summary>場面ごとの BGM。取り込みの設定（Editor の MusicAudioImport）と同じ並び。テストの組からは Editor の組が見えないので写す</summary>
        static readonly string[] Tracks =
        {
            "Assets/Audio/Music/MelancholicAmbient.ogg",
            "Assets/Audio/Music/Parkside.ogg",
            "Assets/Audio/Music/MellowAmbient.ogg",
            "Assets/Audio/Music/Remembrance.ogg",
            "Assets/Audio/Music/Ambient580528.ogg",
            "Assets/Audio/Music/Ambient578724.ogg",
            "Assets/Audio/Music/Cinematic586317.ogg",
        };

        /// <summary>ヤードのラジオの 4 曲（AlleyAudioImport）。同じ置き場にある</summary>
        static readonly string[] Radio =
        {
            "Assets/Audio/Music/SlowCountry.ogg",
            "Assets/Audio/Music/PeachLight.ogg",
            "Assets/Audio/Music/TheOnesWhoStayed.ogg",
            "Assets/Audio/Music/CopperHeart.ogg",
        };

        static MusicTable Load()
        {
            var table = Resources.Load<MusicTable>(MusicTable.Path);
            Assert.IsNotNull(table, "Resources/MusicTable が無い");
            return table;
        }

        [Test]
        public void OnlyTheReunionHasATrack()
        {
            var table = Load();
            foreach (MusicCue cue in System.Enum.GetValues(typeof(MusicCue)))
                if (cue != MusicCue.Reunion) Assert.IsNull(table.Find(cue), cue + " には曲を流さない");

            var track = table.Find(MusicCue.Reunion);
            Assert.IsNotNull(track, "場面 10 の曲が当たっていない");
            Assert.AreEqual("Ambient578724", track.clip.name);
            Assert.IsTrue(track.loop, "輪にしてある");
            Assert.That(track.volume, Is.InRange(0.05f, 1f));
            // 長さは読み込む前に読む（Web では読み込みの途中だけ 0 と読める。エディタでは読める）
            Assert.AreEqual(106.75f, track.clip.length, 0.02f, "make-ambience.sh の 9 節の輪の長さ");
        }

        [Test]
        public void TheVillageSceneNameMatchesTheScene()
        {
            var name = Load().villageScene;
            Assert.IsNotNull(AssetDatabase.LoadAssetAtPath<SceneAsset>("Assets/Scenes/" + name + ".unity"), "村の入口の名がシーンの名と合っていない: " + name);
        }

        [Test]
        public void TracksAreImportedForTheWeb()
        {
            foreach (var path in Tracks)
            {
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert.IsNotNull(ai, path);
                var d = ai.defaultSampleSettings;
                Assert.IsFalse(d.preloadAudioData, path + " は先読みしない（Web で展開すると大きい）");
                Assert.AreEqual(AudioClipLoadType.CompressedInMemory, d.loadType, path);
                Assert.AreEqual(AudioCompressionFormat.Vorbis, d.compressionFormat, path);
                Assert.IsTrue(ai.loadInBackground, path);
                Assert.IsFalse(ai.forceToMono, path + " はステレオのまま");
                Assert.AreEqual(0.2f, d.quality, 1e-4f, path + " は長い音の質（Editor の WebSound）");
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                Assert.AreEqual(2, clip.channels, path);
            }
        }

        [Test]
        public void TheYardRadioKeepsItsOwnSettings()
        {
            foreach (var path in Radio)
            {
                var ai = AssetImporter.GetAtPath(path) as AudioImporter;
                Assert.IsNotNull(ai, path);
                Assert.AreEqual(0.2f, ai.defaultSampleSettings.quality, 1e-4f, path + " は長い音の質（Editor の WebSound）");
                Assert.AreEqual(1, AssetDatabase.LoadAssetAtPath<AudioClip>(path).channels, path + " はモノラルのまま");
            }
        }
    }
}
