namespace HalfAware.EditorTools
{
    /// <summary>
    /// ブラウザ（WebGL）へ書き出す音の圧縮の質。
    ///
    /// Web の AAC の大きさは、質を細かく変えても段階でしか変わらない（Unity 6000.3 で計測）。
    /// 0〜0.2 が約 97 kbps、0.3〜0.5 が約 129 kbps、0.6〜0.7 が約 161 kbps、1 が約 194 kbps。モノラルでもステレオでも同じ。
    ///
    /// 長い音（曲と輪）は一番下の段にする。元の音とのオクターブごとの差は 4 kHz まで 0.4 dB の内で、上の段と変わらない。
    /// 雨と麦の風の 8 kHz の帯は 2〜4 dB 小さくなるが、上の段でも同じだけ小さくなる（計測は <c>tools/web-bench/sound.mjs</c>）。
    /// 短い音は全部合わせても小さいので、それぞれの取り込みの設定のまま高く取る
    /// </summary>
    public static class WebSound
    {
        /// <summary>曲と輪の圧縮の質（0〜1）。一番下の段の、一番上の値</summary>
        public const float LongQuality = 0.2f;
    }
}
