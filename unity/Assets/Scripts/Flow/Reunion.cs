namespace HalfAware
{
    /// <summary>
    /// 場面 10（対面）の文字の値（シナリオ設計書 12 節、作り込みの設計書 8.3 節）。
    ///
    /// 文面は原稿（<c>docs/scenario/10-reunion.md</c>）から写す。原稿の <c>&lt;br/&gt;</c> は改行（\n）にし、外側の「」は外す（場面 1・2 の取り込みの道具と同じ）。
    /// 独白は配列で持ち、行の数が変わっても演出（<see cref="ReunionDirector"/>）はそのまま回る。
    /// 場面 9 の調べる対象（テーブルを含む）の文面は村の文面（<c>Assets/Data/VillageScript.asset</c>）にある。
    /// 片割れの名は場面 6 と同じく <see cref="GardenMemory.TwinName"/> の一か所、主人公の名は <see cref="HeroineName"/> の一か所
    /// </summary>
    public static class Reunion
    {
        /// <summary>主人公の名</summary>
        public const string HeroineName = "ローズ";

        /// <summary>主人公の年（場面 10 の今、2166 年）。二人は同じ日に生まれた</summary>
        public const int HeroineAge = 32;

        /// <summary>名を呼ばれた時刻。右上の行に出す</summary>
        public const string Stamp = "2166/08/16 06:34";

        /// <summary>片割れが名を呼ぶ言葉。{0} に主人公の名</summary>
        public const string TwinSaysSource = "{0}";

        /// <summary>モンタージュの二枚目（片割れの口元）の上に出す独白。一つが一ページ</summary>
        public static readonly string[] SameFaceLines =
        {
            "目の前の女性は私と同じ顔をしていた。",
        };

        /// <summary>今の場面へ戻ってから出す独白。一つが一ページ。最後のページを送ると片割れが名を呼ぶ</summary>
        public static readonly string[] LastLines =
        {
            "私はようやく気付いた。この人は私の片割れ。あの思い出はこの人のものだった。\nそして思い出の中の、あのワンピースの女性は、私自身だった。",
        };

        /// <summary>
        /// 庭で聞き取れなかった言葉。庭の記憶の名を呼ぶ一行（<see cref="GardenMemory.CallSource"/>）を崩さずに出す。
        /// 名前の行は出さない（場面 6 の崩れた一行と同じ帯）。モンタージュの三枚目（振り返った女性の顔）の上に出す
        /// </summary>
        public static string Voice
        {
            get { return "「" + string.Format(GardenMemory.CallSource, GardenMemory.TwinName) + "」"; }
        }

        /// <summary>片割れが名を呼ぶ言葉。名前の行は片割れの名（庭で聞こえた名）</summary>
        public static string TwinSays
        {
            get { return GardenMemory.TwinName + "「" + string.Format(TwinSaysSource, HeroineName) + "」"; }
        }

        /// <summary>
        /// 名を呼ぶ一行の、名の頭から shown 字だけが入った形。まだ聞き取れていない字は全角の空白にして、字の幅を揃える。
        /// 0 なら名の所だけが空く（1 度目の呼びかけ）
        /// </summary>
        public static string TwinSaysUpTo(int shown)
        {
            var n = shown < 0 ? 0 : shown > HeroineName.Length ? HeroineName.Length : shown;
            var name = HeroineName.Substring(0, n) + new string('　', HeroineName.Length - n);
            return GardenMemory.TwinName + "「" + string.Format(TwinSaysSource, name) + "」";
        }

        /// <summary>名を呼ばれた所で画面の右上に出す主人公の行。記憶の右上の行（<see cref="GardenMemory.Row"/>）と同じ書式</summary>
        public static string Row
        {
            get { return "女　" + HeroineAge + "　『" + HeroineName + "』　" + Stamp; }
        }
    }
}
