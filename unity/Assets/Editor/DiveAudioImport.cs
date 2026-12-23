using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 4 の音（<c>Assets/Audio/Dive/</c>）の取り込みの設定。村の輪（<see cref="VillageAudioImport"/>）と同じ考え方で、Web（WebGL）で鳴らす前提で決める。
    /// - どれも記憶を切り替えた瞬間に鳴らすので、Decompress On Load で先に読む（Web では Streaming が使えない）
    /// - 環境の輪と耳鳴りは裏で読む（場面の頭を待たせない）。渡る音・断ち切る音・戸を叩く音・心音は短いので読み切っておく
    /// - 圧縮は Vorbis。輪は村の輪と同じ質、短い音は当たりの鋭さを崩さないよう高く取る
    /// - 元のファイルはモノラルなので畳まず、音の速さも元のまま
    /// </summary>
    public sealed class DiveAudioImport : AssetPostprocessor
    {
        public const string Folder = "Assets/Audio/Dive/";

        const float LoopQuality = WebSound.LongQuality;
        const float ShortQuality = 0.8f;

        public override uint GetVersion() { return 2; }

        /// <summary>輪で鳴らす音か。環境音（Dull を含む）と耳鳴り</summary>
        public static bool Loops(string path)
        {
            var name = System.IO.Path.GetFileNameWithoutExtension(path);
            return name != "DiveHop" && name != "DiveCut" && name != "DiveKnock" && name != "DiveHeart";
        }

        void OnPreprocessAudio()
        {
            if (!assetPath.Replace('\\', '/').StartsWith(Folder, System.StringComparison.OrdinalIgnoreCase)) return;
            var loop = Loops(assetPath);
            var ai = (AudioImporter)assetImporter;
            ai.forceToMono = false;
            ai.loadInBackground = loop;
            ai.ambisonic = false;
            var d = ai.defaultSampleSettings;
            d.loadType = AudioClipLoadType.DecompressOnLoad;
            d.compressionFormat = AudioCompressionFormat.Vorbis;
            d.quality = loop ? LoopQuality : ShortQuality;
            d.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            d.preloadAudioData = true;
            ai.defaultSampleSettings = d;
        }
    }
}
