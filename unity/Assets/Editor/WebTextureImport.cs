using System;
using UnityEditor;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 圧縮して持つテクスチャを、Web（WebGL）の書き出しで Crunch に替える。
    ///
    /// DXT のままでは Brotli を掛けても 2〜3 割しか縮まず、ダウンロードの半分近くがテクスチャになっていた。
    /// Crunch は DXT の中身を並べ替えて縮め、読み込んだ時に DXT へ戻す。GPU のメモリと描く速さは変わらない。
    ///
    /// - 無圧縮と決めてある物（フィルターの表、窓の外の街の点の絵、場面 10 のコマ）は触らない
    /// - 組み立てのコードと <see cref="RocketboxImport"/> が圧縮の有無を決めた後に見るので、順番を最後にする
    /// </summary>
    public sealed class WebTextureImport : AssetPostprocessor
    {
        /// <summary>Crunch の質（0〜100）。下げるほど小さくなり、ブロックの段が目立つ</summary>
        public const int Quality = 80;

        /// <summary>取り込みの設定を替えたら数を上げる（替えた設定で取り込み直させるため）</summary>
        public override uint GetVersion() { return 1; }

        public override int GetPostprocessOrder() { return 1000; }

        public static bool Ours(string path)
        {
            return path.StartsWith("Assets/Textures/", StringComparison.Ordinal) || path.StartsWith("Assets/Models/", StringComparison.Ordinal);
        }

        void OnPreprocessTexture()
        {
            if (!Ours(assetPath)) return;
            var ti = (TextureImporter)assetImporter;
            var squeeze = ti.textureCompression != TextureImporterCompression.Uncompressed;
            if (ti.crunchedCompression != squeeze) ti.crunchedCompression = squeeze;
            if (squeeze) ti.compressionQuality = Quality;
        }
    }
}
