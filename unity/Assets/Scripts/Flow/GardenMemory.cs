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

        /// <summary>片割れの、この記憶の時の年。二人は 2142 年生まれ</summary>
        public const int TwinAge = 18;

        /// <summary>記憶の日時</summary>
        public const string Stamp = "2160/08/16 19:45";

        /// <summary>記憶の場所の名。コンソールの頭の行に出す</summary>
        public const string Place = "村";

        /// <summary>
        /// 女性（過去の主人公）の名の、文字化けした形。主人公の名「ローズ」を UTF-8 で書いた字を Shift_JIS で読み違えた並び。
        /// 主人公は記憶を失くしているので、板の名は読めない
        /// </summary>
        public const string Garbled = "繝ｭ繝ｼ繧ｺ";

        /// <summary>女性の板を閉じてから、右上の二行目へ女性の名を入れ始めるまでの秒</summary>
        public const float NameAfter = 0.6f;
        /// <summary>名を入れる時に、字の並びを入れ替えながら出す秒</summary>
        public const float NameScramble = 0.5f;
        /// <summary>字の並びを入れ替える間隔。秒</summary>
        public const float NameStep = 0.08f;

        /// <summary>
        /// 女性の板を閉じて since 秒の時に、右上の二行目に出す女性の名。まだ入れない間は null。
        /// 入れ始めは字の並びを <see cref="NameStep"/> 秒ごとに回した形で、<see cref="NameScramble"/> 秒たつと文字化けの形（<see cref="Garbled"/>）で止まる。
        /// 端末が名を読もうとして読めない動きに見せる。並びを回すだけなので、字の数も使う字も変わらず、行の幅は動かない
        /// </summary>
        public static string NameAt(float since)
        {
            if (since < NameAfter) return null;
            var t = since - NameAfter;
            if (t >= NameScramble) return Garbled;
            var turn = (int)(t / NameStep) % (Garbled.Length - 1) + 1;
            return Garbled.Substring(turn) + Garbled.Substring(0, turn);
        }

        /// <summary>
        /// 女性の板を閉じてからの秒 since を dt だけ進める。名を入れ始める前に板がもう一度出ている間（shown）は 0 へ戻し、
        /// 閉じ直した所から数え直す。板のすぐ隣で名が入ると、板の大きい名に目が行って気づかない。入れ始めた後は板が出ても止めない
        /// </summary>
        public static float NameClock(float since, bool shown, float dt)
        {
            if (shown && since < NameAfter) return 0f;
            return since + dt;
        }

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

        // ---- 庭を見回す間の主人公の考え ------------------------------------------
        // 原作の庭の記憶の段の文。場面 7 の「やはりスコットランド」と、場面 8 の「この匂いを覚えている」の元になる

        /// <summary>身を乗り出し終えて、庭を見回し始める所で出る</summary>
        public static readonly string[] GardenLines =
        {
            "そこはどこかの家の庭のようだった。\nイギリスの田舎風に色とりどりの花々や高さの違う草木が入り交じり、明るい色のレンガの小路が弧を描いて、白い小さなポーチのある裏口と、裏通りに面した鉄製の格子戸とを繋いでいる。",
        };

        /// <summary>足元を見た時</summary>
        public const string FeetLabel = "足元";
        public static readonly string[] FeetLines =
        {
            "視界の端に映った自分の足は低いヒールサンダルを履いている。\nパラソルの影に入ると肌寒い。",
        };

        /// <summary>夕焼けの空を見た時。出るのと一緒に息を吸う</summary>
        public const string SkyLabel = "空";
        public static readonly string[] SkyLines =
        {
            "西の空は赤く染まり、夕陽の暖かいオレンジ色の光は湿気をはらんだ庭の空気に溶け込んで、\nその中で花々がマーブル模様のように瑞々しく色づいている。",
        };

        /// <summary>花を見た時。**ここだけは必ず読ませる。** 場面 7 の「やはり」が受ける</summary>
        public const string FlowersLabel = "花";
        public static readonly string[] FlowersLines =
        {
            "ここがイギリスだとすれば、庭にバラやラベンダーが咲いていることから夏だろうか。\nだが倫敦<ロンドン>の夏よりかはずっと涼しいから、スコットランドのほうだろう。",
            "思い出というには鮮明な記憶だった。\nまだ風化していない、ここ数年の記憶だろう。",
        };

        /// <summary>空けた所の字（全角の空白）</summary>
        public const char Blank = '　';
    }
}
