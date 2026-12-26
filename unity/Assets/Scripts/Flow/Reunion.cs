namespace HalfAware
{
    /// <summary>
    /// 場面 10（対面）の文字の値。
    ///
    /// 文面は原稿（<c>docs/scenario/10-reunion.md</c>）から写す。原稿の <c>&lt;br/&gt;</c> は改行（\n）にし、独白の外側の「」は外す。
    /// 一つの文字列が文字の窓の一ページ。会話は <see cref="Twin"/>・<see cref="Rose"/> で話し手の名を付ける。
    /// 場面 9 の調べる対象（テーブルを含む）の文面は村の文面（<c>Assets/Data/VillageScript.asset</c>）にある。
    /// 片割れの名は場面 6 と同じく <see cref="GardenMemory.TwinName"/> の一か所、主人公の名は <see cref="HeroineName"/> の一か所
    /// </summary>
    public static class Reunion
    {
        /// <summary>主人公の名</summary>
        public const string HeroineName = "ローズ";

        /// <summary>主人公の年（場面 10 の今、2166 年）。二人は同じ日に生まれた</summary>
        public const int HeroineAge = 24;

        /// <summary>名を呼ばれた時刻。右上の行に出す</summary>
        public const string Stamp = "2166/08/16 06:34";

        /// <summary>片割れがお茶を淹れて戻った時刻。淹れている間は黒で飛ばし、右上の行の時刻だけが進む</summary>
        public const string TeaStamp = "2166/08/16 06:51";

        // ---- 会話の書き方 ----------------------------------------------------------

        /// <summary>片割れの台詞</summary>
        static string Twin(string words) { return GardenMemory.TwinName + "「" + words + "」"; }

        /// <summary>主人公の台詞</summary>
        static string Rose(string words) { return HeroineName + "「" + words + "」"; }

        // ---- 裏口・同じ顔 ----------------------------------------------------------

        /// <summary>片割れが出てきて立ち止まった所の独白</summary>
        public static readonly string[] DoorLines =
        {
            "家の裏口が開いた。私は隠れる暇もなく、出てきた女性と対峙した。",
        };

        /// <summary>モンタージュ（映った自分の口元と片割れの口元）の上に出す独白</summary>
        public static readonly string[] SameFaceLines =
        {
            "目の前の女性は私と同じ顔をしていた。",
        };

        // ---- 呼ばれた名前 ----------------------------------------------------------

        /// <summary>片割れの一言目。名を呼ぶ所だけ、口の動きに合わせて一字ずつ出す（<see cref="CallUpTo"/>）</summary>
        public static readonly string CallLine = Twin(HeroineName + "？　" + HeroineName + "だよね。倫敦ではぐれてからずっと探してたのに、6年もどこにいたの");

        /// <summary>一言目の後、手が頬から離れるまで</summary>
        public static readonly string[] NameLines =
        {
            HeroineName + "という名前を聞いても、私は何も思い出せなかった。",
            Rose(HeroineName + "って私のこと？　私は6年前より昔のことを何も覚えてなくて、あなたが誰なのかも分からないんだ"),
        };

        /// <summary>片割れが一歩下がって顔を見てから</summary>
        public static readonly string[] DoubtLines =
        {
            Twin("何を言ってるの、私だよ、" + GardenMemory.TwinName + "だよ。ふざけてるんじゃないよね？"),
            "昨日の夜に潜った記憶の持ち主も、" + GardenMemory.TwinName + "という名前だった。私はこの人の記憶の中で、この庭を見ていた。",
            "顔だけでなく、声まで私とそっくりだった。この人と私は、双子なのだろう。",
        };

        /// <summary>片割れが椅子を花のアーチの方へ向けてから</summary>
        public static readonly string[] TeaLines =
        {
            Twin("とにかく、お茶を淹れてくるから、そこに座って待ってて。どこにも行かないでよ"),
        };

        // ---- 同じ椅子 --------------------------------------------------------------

        /// <summary>椅子の案内</summary>
        public const string SitLabel = "椅子に座る";

        /// <summary>一人で椅子に座っている間の独白</summary>
        public static readonly string[] SeatLines =
        {
            "昨日の夜に潜った記憶の中で、" + GardenMemory.TwinName + "はこの椅子に座っていた。腰を下ろすと、ドーム状の木々も小路も、あの記憶で見たのとまったく同じ高さに見えた。",
            "他人の記憶に潜ると、目の高さも手の長さも自分と違うので、戻った後に必ず違和感が残る。だが、" + GardenMemory.TwinName + "の記憶から戻ったときだけは、何も残らなかった。",
            "一卵性の双子なら、背丈も手の長さも視力も同じになる。昨日の夜、私は自分と同じ体に入っていたから、違和感が無かった。",
        };

        // ---- ケーブル --------------------------------------------------------------

        public static readonly string[] CableLines =
        {
            Twin("何も覚えてないのに、どうやってこの家を見つけたの？"),
            Rose("昨日の夜、人の記憶に潜ってたら、この庭が出てきたんだ。途中で切られたけど、場所はログに残ってたから、夜のうちに車で走ってきた"),
            Twin("昨日の夜、" + HeroineName + "が私の記憶を覗いてたの？　知らない人だと思って怖くて切っちゃったけど、今度は切らないから、最後まで見てみて"),
        };

        /// <summary>差し出されたケーブルの案内</summary>
        public const string PlugLabel = "ケーブルを繋ぐ";

        /// <summary>手首に挿した所の独白。送ると片割れの記憶へ移る</summary>
        public static readonly string[] PlugLines =
        {
            "手首のジャックにケーブルを挿す。反対の端は、" + GardenMemory.TwinName + "の手首につながっている。",
        };

        // ---- 片割れの記憶 ----------------------------------------------------------

        /// <summary>夕方の庭が明けた所</summary>
        public static readonly string[] RecallLines =
        {
            "昨日の夜に潜ったときと同じ、夕方の庭だった。私はまた" + GardenMemory.TwinName + "の体で、あの椅子に座っていた。",
        };

        /// <summary>
        /// 場面 6 で聞き取れなかった言葉。庭の記憶の名を呼ぶ一行（<see cref="GardenMemory.CallSource"/>）を崩さずに出す。
        /// 名前の行は出さない（場面 6 の崩れた一行と同じ）
        /// </summary>
        public static string Voice
        {
            get { return "「" + string.Format(GardenMemory.CallSource, GardenMemory.TwinName) + "」"; }
        }

        /// <summary>言葉を聞いた後</summary>
        public static readonly string[] VoiceLines =
        {
            "女性の声は、私の声とそっくりだった。",
        };

        /// <summary>女性の顔から影が外れた後</summary>
        public static readonly string[] FaceLines =
        {
            "影が外れて、女性の顔が見えた。髪の色も口元のほくろも、モニターに映る私の顔と同じだった。",
            GardenMemory.TwinName + "の思い出の中にいたあのワンピースの女性は、6年前の私自身だった。",
            "誰かの記憶の中に私がいれば、きっとその人は私のことを知っている。そう思って探し続けてきた自分の姿が、" + GardenMemory.TwinName + "の記憶の中にあった。",
        };

        // ---- 見つけた家族 ----------------------------------------------------------

        /// <summary>場面 4 の人たちの絵を重ねる独白</summary>
        public static readonly string[] FoundLines =
        {
            "6年間、私は毎日数十人の頭を覗き見てきた。数えきれないほどの他人の記憶を渡り歩いて、私はようやく自分の家族を見つけた。",
        };

        /// <summary>
        /// 記憶から戻った後の会話。片割れの髪の色が違う訳と、冒頭の回想で手をつないでいた母が今どうしているかもここで話す。
        /// 身振りは <see cref="FamilyDirector"/> がページの番号で合わせる
        /// </summary>
        public static readonly string[] InviteLines =
        {
            Twin("どうだった？　昔のことを、少しは思い出せた？"),
            Rose("顔も声も私だったのに、他人を見てるみたいで、まだ何も思い出せないんだ"),
            Rose("そういえば、双子なのに髪の色だけ違うんだね。" + GardenMemory.TwinName + "は昔から茶色いの？"),
            Twin("ううん、元は私も黒かったよ。二人とも黒いとお母さんにまで間違えられるから、16歳のときから私だけ染めてるの"),
            Rose("お母さんもいるんだ。この家で一緒に暮らしてるの？"),
            Twin("うん、二人で暮らしてるよ。三人で倫敦へ行って" + HeroineName + "とはぐれてから、お母さんは今も毎月向こうまで探しに行ってて、昨日からまた留守なんだ"),
            Twin("さっきお茶を淹れながら連絡したら泣いてて、帰りは夜遅くになるって言ってた"),
            Twin("それまで時間があるから、お茶を飲んだら二人で出かけようよ。昔よく行った所を回ったら、何か思い出すかもしれないし"),
            Rose("行きたい。車を表の道に停めてあるから、行き先は" + GardenMemory.TwinName + "が教えて"),
        };

        // ---- 出かける理由 ----------------------------------------------------------

        /// <summary>差し出されたカップの案内</summary>
        public const string DrinkLabel = "お茶を飲む";

        public static readonly string[] LeaveLines =
        {
            GardenMemory.TwinName + "に頼めば、昔の記憶はいくらでも見せてもらえる。だが私はこれまでずっと、部屋の椅子に座って人の記憶ばかり見てきた。",
            "今日は、昔二人でよく行ったという場所を" + GardenMemory.TwinName + "と一緒に回って、自分の目で見たい。",
        };

        /// <summary>差し出された手の案内</summary>
        public const string HandLabel = "手を取る";

        // ---- 右上の行と、名を呼ぶ一言目 --------------------------------------------------

        /// <summary>一言目の、名の頭から shown 字まで入った形。0 なら鉤括弧だけが空く</summary>
        public static string CallUpTo(int shown)
        {
            var n = shown < 0 ? 0 : shown > HeroineName.Length ? HeroineName.Length : shown;
            return Twin(HeroineName.Substring(0, n) + new string('　', HeroineName.Length - n));
        }

        /// <summary>画面の右上に出す主人公の行。記憶の右上の行（<see cref="GardenMemory.Row"/>）と同じ書式</summary>
        public static string Row
        {
            get { return RowAt(Stamp); }
        }

        /// <summary>お茶が来てからの行</summary>
        public static string TeaRow { get { return RowAt(TeaStamp); } }

        static string RowAt(string stamp) { return "女　" + HeroineAge + "　『" + HeroineName + "』　" + stamp; }

        /// <summary>片割れの記憶の中で、顔の見えた女性の板に出す行。場面 6 では名が文字化けしていた（<see cref="GardenMemory.WomanRow"/>）</summary>
        public static string RoseRow
        {
            get { return "女　" + GardenMemory.TwinAge + "　『" + HeroineName + "』"; }
        }
    }
}
