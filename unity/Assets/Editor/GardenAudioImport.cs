using System;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 6（庭の記憶）の音の取り込みの設定。村の音（<see cref="VillageAudioImport"/>）と同じ考え方で、Web（WebGL）で鳴らす前提で決める。
    /// - どれも場面の頭から要る（水の音は頭から、途切れの音は名を呼ぶ口元に合わせて鳴る）ので、Decompress On Load で先に読む
    /// - 圧縮は Vorbis。水の輪は村の輪と同じ質、単発は倍音を崩さないよう高く取る
    /// - 元のファイルはどれもモノラルなので畳まず、音の速さも元のまま（揃えてある実効値と頂点を崩さない）。
    ///   夕方の鳥の声の輪だけ 22.05kHz（村の輪と同じ。遠くの鳥なので高い帯は要らない）で、ほかは 44.1kHz
    /// </summary>
    public sealed class GardenAudioImport : AssetPostprocessor
    {
        public const string HosePath = "Assets/Audio/GardenHose.wav";
        public const string HoseStopPath = "Assets/Audio/GardenHoseStop.wav";
        public const string GlitchPath = "Assets/Audio/SignalGlitch.wav";
        public const string CutPath = "Assets/Audio/SignalCut.wav";
        /// <summary>夕方の庭の遠くの鳥の声（輪）。村の環境音（VillageAmbience）が夕方だけ鳴らす</summary>
        public const string BirdsPath = "Assets/Audio/EveningBirds.wav";
        /// <summary>記憶が明ける所の、主の深い吸う息（単発）。場面 1 の呼吸（Breathing.wav）から切り出した</summary>
        public const string InhalePath = "Assets/Audio/GardenInhale.wav";

        const float LoopQuality = WebSound.LongQuality;
        const float ShotQuality = 0.8f;

        /// <summary>取り込みの設定を替えたら数を上げる</summary>
        public override uint GetVersion() { return 3; }

        static bool Is(string path, string target)
        {
            return string.Equals(path, target, StringComparison.OrdinalIgnoreCase);
        }

        void OnPreprocessAudio()
        {
            var loop = Is(assetPath, HosePath) || Is(assetPath, BirdsPath);
            var shot = Is(assetPath, HoseStopPath) || Is(assetPath, GlitchPath) || Is(assetPath, CutPath) || Is(assetPath, InhalePath);
            if (!loop && !shot) return;
            var ai = (AudioImporter)assetImporter;
            ai.forceToMono = false;
            ai.loadInBackground = loop;
            ai.ambisonic = false;
            var d = ai.defaultSampleSettings;
            d.loadType = AudioClipLoadType.DecompressOnLoad;
            d.compressionFormat = AudioCompressionFormat.Vorbis;
            d.quality = loop ? LoopQuality : ShotQuality;
            d.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            d.preloadAudioData = true;
            ai.defaultSampleSettings = d;
        }
    }
}
