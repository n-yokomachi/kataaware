namespace HalfAware
{
    /// <summary>
    /// 場面 6（庭の記憶）の文字の値。右上の見出し・女性の板・名を呼ぶ一行
    /// （シナリオ設計書 10 節、作り込みの設計書 5.3 節）。文面の元は <c>docs/scenario/06-garden.md</c>。
    ///
    /// 片割れの名と年はここ一か所にある。見出し・板・名を呼ぶ一行はどれもここから組む。場面 10 の聞こえる言葉と片割れの名前の行も同じ値を使う
    /// </summary>
    public static class GardenMemory
    {
        /// <summary>片割れ（記憶の主）の名。主人公の名（<see cref="Reunion.HeroineName"/>）と合わせると「ローズマリー」になる</summary>
        public const string TwinName = "マリー";

        /// <summary>片割れの、この記憶の時の年。二人は 2134 年生まれ</summary>
        public const int TwinAge = 29;

        /// <summary>記憶の日時</summary>
        public const string Stamp = "2163/08/16 19:45";

        /// <summary>記憶の場所の名。コンソールの頭の行に出す</summary>
        public const string Place = "村";

        /// <summary>
        /// 女性（過去の主人公）の名の、文字化けした形。主人公の名「ローズ」を UTF-8 で書いた字を Shift_JIS で読み違えた並び。
        /// 主人公は記憶を失くしているので、板の名は読めない
        /// </summary>
        public const string Garbled = "繝ｭ繝ｼ繧ｺ";

        /// <summary>名を呼ぶ一行の元の文。{0} に片割れの名が入る。字幕には聞き取れた所だけの形（<see cref="Heard"/>）しか出ない</summary>
        public const string CallSource = "{0}、ちょっと待ってて。済んだらお茶にしよう";

        /// <summary>
        /// 名を呼ぶ一行のうち、聞き取れた所だけを残した形。聞き取れなかった字は全角の空白で空ける。
        /// 字の数と句読点の位置は元の文（<see cref="CallSource"/> に <see cref="TwinName"/> を入れた文）と揃える。
        /// 計算で崩すと、読めてしまう字や化けた字に見える字が残ったので、画面に出す形をそのまま書く。
        /// 元の文か片割れの名を直したら、ここも合わせて直す
        /// </summary>
        public const string Heard = "　　　、ちょっと　　　　。　　　ら　　　　よう";

        /// <summary>右上の見出し。場面 4 の見出しと同じ書式（「女　6　『メイ』　2156/03/02 07:14」）</summary>
        public static string Row
        {
            get { return "女　" + TwinAge + "　『" + TwinName + "』　" + Stamp; }
        }

        /// <summary>
        /// 女性の板の一行目。板は名前の鉤括弧までを出す（<see cref="HoloPanel"/>）。
        /// 年は片割れと同じ（同じ日に生まれた二人）。名だけが化けている
        /// </summary>
        public static string WomanRow
        {
            get { return "女　" + TwinAge + "　『" + Garbled + "』"; }
        }

        /// <summary>名を呼ぶ一行の、字幕に出す形。名前の行は出さない（話し手の名が無いので、字幕は台詞だけの形で出る）</summary>
        public static string Call
        {
            get { return "「" + Heard + "」"; }
        }

        /// <summary>
        /// 名を呼ぶ一行を、頭から shown 字まで出した形。口の動きに合わせて左から一字ずつ出す。
        /// まだ出していない字は全角の空白にして、字幕の幅と折り返しを出し終えた形と揃える
        /// </summary>
        public static string CallUpTo(int shown)
        {
            var whole = Call;
            if (shown >= whole.Length) return whole;
            if (shown <= 0) return new string(Blank, whole.Length);
            return whole.Substring(0, shown) + new string(Blank, whole.Length - shown);
        }

        /// <summary>空けた所の字（全角の空白）</summary>
        public const char Blank = '　';
    }
}
