using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 字幕のウインドウの大きさ。1 ページに何行入っているかで高さを決め、
    /// 入りきらないぶんは字を小さくして収める。既定は 2 行
    /// </summary>
    public static class SubtitleBox
    {
        /// <summary>何も入っていなくてもこの行数ぶんの高さを取る</summary>
        public const int BaseRows = 2;

        /// <summary>
        /// 記憶の中の窓が取るいちばん少ない行数。1行の台詞では窓を1行の高さにする。
        /// 記憶の中では窓の後ろで人が話していて、2行ぶんの窓は1行の台詞でも顔や手元を隠す
        /// </summary>
        public const int MemoryRows = 1;

        /// <summary>これを超えたら字を小さくする</summary>
        public const int ShrinkOver = 4;

        /// <summary>小さくする限度。これ以上は縮めない</summary>
        public const float MinScale = 0.70f;

        /// <summary>この行数を超えたら、それ以上はウインドウを伸ばさない</summary>
        public const int MaxRows = 8;

        // ---- 行の間（オーナー、2026-09-29「字幕でルビがあるときだけ行間が空いたように見えないように、あらかじめルビを含めた行間を常に開けるようにして」） ----
        //
        // 行の間は、ルビの有る無しにかかわらず、いつもルビが入る分を含めた一定の間にする。
        // TMP は、行の頭より高い字（持ち上げたルビ）が行の途中に来ると、その行を下げて上の行とかぶらないようにする。
        // ルビのある行だけが下がり、1 行目にルビがあれば文ごと下がって、ルビのあるページだけ行が広がって見えた。
        // 行の高さを <line-height> で決め打ちにして下げさせず、1 行目の上には見えない字をルビの高さに置いて、いつもルビの分を空ける（Frame）

        /// <summary>
        /// 行の送り（em）。台詞の字（13 Dot）で 26 Dot。ルビの有る無しにかかわらず一定。
        /// 素の行送り（<see cref="Ruby.Advance"/>、1.448 em）とルビのための行間（<see cref="Ruby.ExtraLineSpacing"/>、0.297 em）の上に、さらに 0.255 em 空ける。
        /// 2026-09-29 に 1.845 em（ルビの上に 0.1 em 足した間）で組んだ後、オーナーの「行間はもう少し空けて」で 2.0 em に広げた
        /// </summary>
        public const float LineEm = 2.0f;

        /// <summary>字の上の端の線（ascent）。Noto Sans JP の字の寸法で 1.16 em（TMP の faceInfo、74.24 / 64）</summary>
        public const float AscentEm = 1.16f;

        /// <summary>字の下の端の線（descent）。Noto Sans JP で 0.288 em（18.432 / 64）</summary>
        public const float DescentEm = 0.288f;

        /// <summary>
        /// 字幕の枠の上の縁から 1 行目のベースラインまで（em）。持ち上げたルビの字の上の線（ルビの大きさの ascent ＋ 持ち上げる高さ）。
        /// ルビが無くてもここまで空ける（1 行目の上のルビが名前の行や地の上の縁にかからない）。TMP で測って 1.80 em
        /// </summary>
        public const float TopEm = Ruby.Lift + AscentEm * Ruby.Scale;

        /// <summary>rows 行ぶんの字の枠の高さ（em）。1 行目の上のルビの分 ＋ 行の送り × (rows − 1) ＋ 最後の行の下の端の線</summary>
        public static float BodyEm(int rows)
        {
            return TopEm + LineEm * Mathf.Max(0, rows - 1) + DescentEm;
        }

        /// <summary>1 行目の上にルビの高さを取る、見えない字。ルビと同じ大きさと高さに置き、進んだぶんを戻す</summary>
        public static readonly string Headroom =
            "<voffset=" + Num(Ruby.Lift) + "em><size=" + Num(Ruby.Scale * 100f) + "%><alpha=#00>あ<alpha=#FF></size></voffset>" +
            "<space=" + Num(-Ruby.Scale) + "em>";

        /// <summary>
        /// 書式に直した台詞 expanded（<see cref="Ruby.Expand(string)"/> の後）を、一定の行の間で組む形にする。
        /// 行の高さを決め打ちにし（<see cref="LineEm"/>）、1 行目の上にルビの高さを取る（<see cref="Headroom"/>）。空ならそのまま
        /// </summary>
        public static string Frame(string expanded)
        {
            if (string.IsNullOrEmpty(expanded)) return expanded;
            return "<line-height=" + Num(LineEm) + "em>" + Headroom + expanded;
        }

        static string Num(float value)
        {
            return value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>改行で区切った行数。空なら 0</summary>
        public static int LineCount(string text)
        {
            if (string.IsNullOrEmpty(text)) return 0;
            var n = 1;
            for (var i = 0; i < text.Length; i++) if (text[i] == '\n') n++;
            return n;
        }

        /// <summary>ウインドウが取る行数。least（渡さなければ既定の <see cref="BaseRows"/>）を下回らず、上限も超えない</summary>
        public static int Rows(string text, int least = BaseRows)
        {
            return Mathf.Clamp(LineCount(text), Mathf.Max(1, least), MaxRows);
        }

        /// <summary>字の大きさの倍率。行数が増えるほど小さくする</summary>
        public static float FontScale(string text)
        {
            var lines = LineCount(text);
            if (lines <= ShrinkOver) return 1f;
            return Mathf.Max(MinScale, (float)ShrinkOver / lines);
        }

        /// <summary>
        /// 1 行に入る幅が分からないときの目安。半角いくつぶん。
        /// ふだんはウインドウの実寸から求めた値を渡す
        /// </summary>
        public const int WrapOver = 80;

        /// <summary>割り口として良い字。この後ろで切る</summary>
        const string BreakAfter = "、。！？…」』）";

        /// <summary>行の頭に置きたくない字</summary>
        const string NeverStarts = "、。！？…」』）ー々・ぁぃぅぇぉっゃゅょァィゥェォッャュョ";

        /// <summary>行の尻に置きたくない字。開き括弧だけ残すと次の行と切れて読めない</summary>
        const string NeverEnds = "「『（";

        /// <summary>
        /// 助詞になりやすい字。漢字の後ろにこの一字が来て、次が平仮名でなければ、そこは文節の切れ目と見てよい。
        /// 平仮名の並びの中では「なんと／か」「回るのをや／められない」のように語の途中にも出るので、切れ目の根拠にしない
        /// </summary>
        const string Particles = "をにはがのへとでもやて";

        /// <summary>体言の前に付く平仮名。後ろで切ると「お／茶」になる</summary>
        const string Prefixes = "おご";

        /// <summary>片仮名の語と欧字の語。この並びの途中では切らない</summary>
        static bool Runs(char c)
        {
            if (c >= '゠' && c <= 'ヿ') return true;    // 片仮名・長音符・中黒
            if (c >= 'A' && c <= 'Z') return true;
            if (c >= 'a' && c <= 'z') return true;
            if (c >= 'Ａ' && c <= 'Ｚ') return true;
            if (c >= 'ａ' && c <= 'ｚ') return true;
            return Digit(c);
        }

        static bool Digit(char c)
        {
            return (c >= '0' && c <= '9') || (c >= '０' && c <= '９');
        }

        static bool Kanji(char c)
        {
            return (c >= '一' && c <= '鿿') || c == '々';
        }

        static bool Hira(char c)
        {
            return c >= 'ぁ' && c <= 'ゟ';
        }

        /// <summary>
        /// 字 a と b の間で切るときの悪さ。半角いくつぶん狙いから外れるのと同じ重さかで表す。小さいほど切りたい。
        ///
        /// 日本語の文節は、たいてい漢字か片仮名で始まって平仮名で終わる。平仮名から漢字・片仮名・開き括弧へ移る所を切れ目とし、
        /// 平仮名の並びの中と送り仮名の前では切らない。before は a の一つ前の字（無ければ 0）
        /// </summary>
        static int Cost(char before, char a, char b)
        {
            if (a == '」' || a == '』' || a == '）') return Hira(b) || Kanji(b) ? Bad : -8;   // 「『追憶売ります』／の看板」にしない
            if (a == '。') return -12;
            if (BreakAfter.IndexOf(a) >= 0) return -8;
            if (a == '　' || a == ' ') return -4;
            if (NeverEnds.IndexOf(b) >= 0) return Kanji(a) || Runs(a) ? 2 : -3;
            if (a == 'を') return -2;                                                         // 「を」は助詞にしか使わない
            if (a == 'は' && before != '\0' && !Hira(before)) return 4;                       // 「私は／もっぱら」
            if (Hira(b)) return Bad;                                                          // 平仮名の途中と送り仮名の前
            if (Hira(a))
            {
                if (Prefixes.IndexOf(a) >= 0 && !Hira(before)) return Bad;
                // 「引き／抜く」「書き／込み」。漢字に平仮名が一字だけ付いて次も漢字なら、一つの動詞のことが多い
                if (Kanji(b) && Kanji(before) && Particles.IndexOf(a) < 0) return Poor;
                return a == 'の' ? 4 : 0;                                                     // 「大人の／姿」は繋がって読みたい
            }
            if (Digit(a) || Digit(b)) return Digit(a) ? Bad : Poor;                           // 「200／年」にしない
            if (Runs(a) && Runs(b)) return Bad;
            if (Kanji(a) && Kanji(b)) return Bad;                                             // 熟語の途中
            return Poor;                                                                      // 漢字と片仮名の境目
        }

        /// <summary>語を割る切り口</summary>
        const int Bad = 40;

        /// <summary>割れて見えることのある切り口</summary>
        const int Poor = 10;

        /// <summary>
        /// 字ごとの幅（半角いくつぶん）と、その後ろで切ってはいけないかを拾う。
        ///
        /// ルビと傍点の指定（｜親字《るび》。原稿の書き方は先に Ruby.Normalize で直しておく）は、幅を親字だけで数える。
        /// 記号とルビは画面に出ないので 0。TextMeshPro の書式（&lt;size=…&gt; など）も 0。
        /// 指定の途中で切ると親字とルビが離れてしまうので、そこは繋いでおく
        /// </summary>
        static void Scan(string text, out int[] wide, out bool[] joined)
        {
            wide = new int[text.Length];
            joined = new bool[text.Length];
            var i = 0;
            while (i < text.Length)
            {
                var tag = Ruby.TagEnd(text, i);
                if (tag > i)
                {
                    // 書式の途中では切らない
                    for (var k = i; k < tag; k++) joined[k] = true;
                    i = tag + 1;
                    continue;
                }
                int baseFrom, baseTo, rubyFrom, rubyTo;
                if (!Ruby.Group(text, i, out baseFrom, out baseTo, out rubyFrom, out rubyTo))
                {
                    wide[i] = ListFormat.Units(text.Substring(i, 1));
                    i++;
                    continue;
                }
                for (var k = i; k <= rubyTo; k++)
                {
                    wide[k] = k >= baseFrom && k < baseTo ? ListFormat.Units(text.Substring(k, 1)) : 0;
                    joined[k] = k < rubyTo;
                }
                i = rubyTo + 1;
            }
        }

        /// <summary>画面に出る字のうち、at から step の向きで最初の字。無ければ 0</summary>
        static char Seen(string text, int[] wide, int at, int step)
        {
            for (var i = at; i >= 0 && i < text.Length; i += step) if (wide[i] > 0) return text[i];
            return '\0';
        }

        /// <summary>
        /// この行の切り口を選ぶ。start から fits に収まる範囲で、幅が want に近く、切れ目として良い（<see cref="Cost"/>）ところ。
        /// 切った後の残り（全体 total から切り口までを引いた幅）が room を超える所は選ばない（残りの行に入らない）。
        /// worst は選んだ切り口の悪さ。見つからなければ -1
        /// </summary>
        static int Pick(string text, int[] wide, bool[] joined,
            int start, int carried, int fits, int want, int total, int room, out int worst)
        {
            worst = 0;
            var best = -1;
            var least = int.MaxValue;
            var at = carried;
            for (var i = start; i < text.Length - 1; i++)
            {
                at += wide[i];
                if (at - carried > fits) break;                       // この行にはもう入らない
                if (at == carried) continue;                          // まだ何も入っていない
                if (total - at > room) continue;                      // 残りが後の行に入らない
                if (joined[i]) continue;                              // ルビと書式の指定の途中では切らない
                var b = Seen(text, wide, i + 1, 1);
                if (b == '\0') break;
                var a = Seen(text, wide, i, -1);
                if (NeverStarts.IndexOf(b) >= 0) continue;            // 行頭に来る字を避ける
                if (NeverEnds.IndexOf(a) >= 0) continue;              // 行末に残す字を避ける
                var from = i;
                while (from > 0 && wide[from] == 0) from--;
                var cost = Cost(Seen(text, wide, from - 1, -1), a, b);
                var sum = Mathf.Abs(at - want) + cost;
                if (sum >= least) continue;
                least = sum;
                best = i + 1;
                worst = cost;
            }
            return best;
        }

        /// <summary>
        /// 長い行を割る。短いものはそのまま
        /// </summary>
        public static string Wrap(string text)
        {
            return Wrap(text, WrapOver);
        }

        /// <summary>
        /// 1 行に fits ぶんしか入らないとして、はみ出す行を収まる行数まで割る。
        ///
        /// **書いてある改行（原稿の &lt;br/&gt;）には従う。** 改行で区切った行ごとに見て、窓の幅を超える行だけを割る。
        /// 原稿の書き方（ルビ・傍点・&lt;br/&gt;）は先に前からの書き方に直す（<see cref="Ruby.Normalize"/>）。返すのも直した形。
        ///
        /// 割る数は先に決めてしまい、各行が同じくらいの長さになる position を狙う。
        /// 貪欲に詰めると最後の行だけ極端に短くなって、字幕としてみっともない。
        /// 切り口は句読点の後ろを優先し、行頭に来ると困る字と行末に残すと困る字は避ける
        /// </summary>
        public static string Wrap(string text, int fits)
        {
            text = Ruby.Normalize(text);
            if (string.IsNullOrEmpty(text)) return text;
            if (fits <= 0) return text;
            if (LineCount(text) == 1) return WrapLine(text, fits);
            var lines = text.Split('\n');
            for (var i = 0; i < lines.Length; i++) lines[i] = WrapLine(lines[i], fits);
            return string.Join("\n", lines);
        }

        /// <summary>改行の無い 1 行を、fits に収まる行数まで割る</summary>
        static string WrapLine(string text, int fits)
        {
            if (string.IsNullOrEmpty(text)) return text;
            int[] wide;
            bool[] joined;
            Scan(text, out wide, out joined);
            var units = 0;
            for (var i = 0; i < wide.Length; i++) units += wide[i];
            if (units <= fits) return text;

            // 行数はまず幅で割り切れる数。語を割らないと入らない時と、最後の行が入りきらない時だけ 1 行増やす
            var least = Mathf.CeilToInt((float)units / fits);
            string made = null;
            var bad = int.MaxValue;
            for (var rows = least; rows <= least + 1; rows++)
            {
                bool fitted;
                int worst;
                var tried = Cut(text, wide, joined, units, fits, rows, out fitted, out worst);
                if (!fitted) worst += Bad * 10;
                if (worst >= bad) continue;
                made = tried;
                bad = worst;
                if (bad < Bad) break;
            }
            return made;
        }

        /// <summary>rows 行に割る。各行が同じくらいの長さになる所を狙う。最後の行まで fits に入ったら fitted</summary>
        static string Cut(string text, int[] wide, bool[] joined, int units, int fits, int rows, out bool fitted, out int worst)
        {
            worst = 0;
            var target = (float)units / rows;
            var made = new System.Text.StringBuilder();
            var start = 0;      // 今の行の頭
            var carried = 0;    // 切り終えたぶんの幅
            for (var row = 1; row < rows; row++)
            {
                var want = Mathf.RoundToInt(target * row);
                var room = fits * (rows - row);
                // 残りが後の行に入る所を先に探し、無ければ入らなくても切る
                int cost;
                var best = Pick(text, wide, joined, start, carried, fits, want, units, room, out cost);
                if (best <= start) best = Pick(text, wide, joined, start, carried, fits, want, units, int.MaxValue, out cost);
                if (best <= start || best >= text.Length) break;
                worst = Mathf.Max(worst, cost);
                made.Append(text, start, best - start).Append('\n');
                for (var k = start; k < best; k++) carried += wide[k];
                start = best;
            }
            made.Append(text, start, text.Length - start);
            fitted = units - carried <= fits;
            return made.ToString();
        }
    }
}
