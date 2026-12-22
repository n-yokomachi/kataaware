namespace HalfAware
{
    /// <summary>
    /// 場面 4 から場面 5 へ渡す値。
    ///
    /// シーンを読み込み直すと場面 4 のものは何も残らないので、
    /// 渡った人数だけを静的に持ち越す。場面 5 はこれで眩暈の濃さを決める。
    /// 場面 5 を単体で開いたときは <see cref="FromDive"/> が false のままなので、
    /// そちらは薄い眩暈で始まる
    /// </summary>
    public static class DiveHandoff
    {
        /// <summary>切断するまでに渡り歩いた人数</summary>
        public static int Hops;

        /// <summary>場面 4 から切断して来たか</summary>
        public static bool FromDive;

        /// <summary>
        /// 直前まで右上に出ていた記憶の主の行。場面4の切断と場面6の途切れが入れる。場面5と場面7が<see cref="TakeRow"/>で読む。
        /// 無ければnull。セーブには入れない
        /// </summary>
        public static string Row { get; private set; }

        /// <summary>その行の字の大きさ。場面4と場面6で違うので一緒に持ち越す。分からなければ0</summary>
        public static float RowFont { get; private set; }

        /// <summary>記憶の主の行を持ち越す</summary>
        public static void KeepRow(string row, float fontSize)
        {
            Row = row;
            RowFont = fontSize;
        }

        /// <summary>持ち越した行を読んで消す。無ければnull。消すのは場面を読み込み直した時に同じ行をもう一度出さないため</summary>
        public static string TakeRow()
        {
            var row = Row;
            KeepRow(null, 0f);
            return row;
        }

        /// <summary>初めから始め直すときに戻す。動作確認から呼ぶ</summary>
        public static void Clear()
        {
            Hops = 0;
            FromDive = false;
            KeepRow(null, 0f);
        }
    }
}
