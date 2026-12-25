namespace HalfAware
{
    /// <summary>
    /// 場面 4 から後の場面へ渡す値と、場面 3 から場面 4 へ渡す最初に潜る相手（<see cref="First"/>）。
    ///
    /// シーンを読み込み直すと場面 4 のものは何も残らないので、
    /// 渡った人数と照合の結果を静的に持ち越す。場面 5 は渡った人数で眩暈の濃さを決める。
    /// 照合の結果（<see cref="Matches"/>・<see cref="MatchNames"/>）は後の場面が読む。どの記憶でも利用者が誰とも一致しなかった事を見せるのに使う。
    /// 場面 5 を単体で開いたときは <see cref="FromDive"/> が false のままなので、
    /// そちらは薄い眩暈で始まる
    /// </summary>
    public static class DiveHandoff
    {
        /// <summary>場面 4 で `切断` が押せるようになってから、切断するまでに渡り歩いた人数（<see cref="DiveChain.Beyond"/>）。場面 5 の明けの眩暈の濃さになる</summary>
        public static int Hops;

        /// <summary>場面 4 から切断して来たか</summary>
        public static bool FromDive;

        /// <summary>
        /// 場面 3 のリストで選んだ、最初に潜る相手。記憶の一覧での番号。0 は列の一番上（メイ）で、選んでいない時も 0。
        /// 場面 4 を読み込み直しても同じ相手から始まるようにセーブにも入れる
        /// </summary>
        public static int First;

        /// <summary>
        /// 直前まで右上に出ていた記憶の主の行。場面4の切断と場面6の途切れが入れる。場面5と場面7が<see cref="TakeRow"/>で読む。
        /// 無ければnull。セーブには入れない
        /// </summary>
        public static string Row { get; private set; }

        /// <summary>その行の字の大きさ。場面4と場面6で違うので一緒に持ち越す。分からなければ0</summary>
        public static float RowFont { get; private set; }

        /// <summary>場面4で照合を終えた記憶の数。どの照合も結果は<see cref="DivePeople.NoMatch"/></summary>
        public static int Matches { get; private set; }

        /// <summary>照合した人の名。照合した順に並ぶ。同じ名は1回だけ入る。無ければ空の配列。中身は書き換えない</summary>
        public static string[] MatchNames { get; private set; } = new string[0];

        /// <summary>照合の結果を持ち越す</summary>
        public static void KeepMatches(int memories, string[] names)
        {
            Matches = memories > 0 ? memories : 0;
            MatchNames = names ?? new string[0];
        }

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
            First = 0;
            KeepMatches(0, null);
            KeepRow(null, 0f);
        }
    }
}
