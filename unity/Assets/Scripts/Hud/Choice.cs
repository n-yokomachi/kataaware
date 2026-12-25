using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 選ぶ物を横に並べた問い。文を読み終えた後に出し、既定の はい / いいえ では「はい」で先へ進める。
    /// 「いいえ」なら何も起きず、対象はもう一度選べるまま残る。
    ///
    /// 選ぶ物はいくつでも持てる。並びの左から 0, 1, 2…。
    /// 行を縦に並べた問い（<see cref="Rows"/>）は上から 0, 1, 2… で、どの行を選んでも先へ進める。場面 3 で潜る相手をリストから選ぶ所が使う。
    /// 見せ方は <see cref="ChoiceView"/>、マウスの出入りは <see cref="ChoicePointer"/>
    /// </summary>
    public sealed class Choice
    {
        public const string Yes = "はい";
        public const string No = "いいえ";

        /// <summary>選んでいる方に付ける印。場面 4 の板と画面の下の案内が使う</summary>
        public const string Cursor = "▶ ";

        static readonly string[] YesNo = { Yes, No };

        readonly string[] options;
        /// <summary>行の後ろの小さい字。持たない問いでは null</summary>
        IReadOnlyList<string> notes;
        /// <summary>前のフレームの倒れ具合。倒した瞬間だけ動かすのに使う</summary>
        int held;

        public string Question { get; private set; }

        /// <summary>選ぶ物。左から並べる順</summary>
        public IReadOnlyList<string> Options { get { return options; } }

        public int Count { get { return options.Length; } }

        /// <summary>選んでいる物の番号。0 が左端（既定の二択では「はい」）</summary>
        public int Index { get; private set; }

        /// <summary>選んでいる物の文字</summary>
        public string Label { get { return options[Index]; } }

        /// <summary>行を縦に並べた問いか。左右の代わりに上下で選ぶ</summary>
        public bool Stacked { get; private set; }

        /// <summary>問いと行のあいだに出す1行。無ければ空。行を縦に並べた問いだけが持つ。場面 3 のリストの「利用者　『　　』　照合　0/9人」</summary>
        public string Heading { get; private set; } = "";

        /// <summary>先へ進める物を選んでいるか。横に並べた問いでは左端（既定の二択では「はい」）だけ。縦に並べた問いではどの行でも進める</summary>
        public bool Accepted { get { return Stacked || Index == 0; } }

        /// <summary>はい / いいえ の二択</summary>
        public Choice(string question) : this(question, YesNo)
        {
        }

        /// <summary>選ぶ物を並べた問い。空なら はい / いいえ にする。左端を選んだ状態で始まる</summary>
        public Choice(string question, IReadOnlyList<string> options)
        {
            Question = question ?? "";
            if (options == null || options.Count == 0) options = YesNo;
            this.options = new string[options.Count];
            for (var i = 0; i < options.Count; i++) this.options[i] = options[i] ?? "";
            Index = 0;
        }

        /// <summary>
        /// 行を縦に並べた問い。一番上を選んだ状態で始まる。どの行を選んでも先へ進める。行が無ければ はい / いいえ の二択になる。
        /// notes は行ごとの後ろに小さく出す字（<see cref="Note"/>）。行の文には入らないので、選んだ行をログへ残す時は付かない。
        /// heading は問いと行のあいだに出す1行（<see cref="Heading"/>）
        /// </summary>
        public static Choice Rows(string question, IReadOnlyList<string> rows, IReadOnlyList<string> notes = null, string heading = null)
        {
            var c = new Choice(question, rows);
            c.Stacked = rows != null && rows.Count > 0;
            if (!c.Stacked) return c;
            c.notes = notes;
            c.Heading = heading ?? "";
            return c;
        }

        /// <summary>i 番の行の後ろに小さく出す字。無ければ空。場面 3 と場面 4 のリストの「未照合　N人」</summary>
        public string Note(int i)
        {
            return notes != null && i >= 0 && i < notes.Count && i < options.Length ? notes[i] ?? "" : "";
        }

        /// <summary>左右（縦に並べた問いでは上下）の入力。-1 で左か上へ、+1 で右か下へ。両端で止まる</summary>
        public void Move(int step)
        {
            Index = Mathf.Clamp(Index + step, 0, options.Length - 1);
        }

        /// <summary>
        /// 左右の倒れ具合（<see cref="PlayerController.ChoiceStep"/>）を毎フレーム渡す。縦に並べた問いには上下の倒れ具合（<see cref="PlayerController.ChoiceRowStep"/>）を渡す。
        /// 倒した瞬間にだけ一つ動かす。倒したままでは流れない
        /// </summary>
        public void Tilt(int step)
        {
            if (step != 0 && step != held) Move(step);
            held = step;
        }

        /// <summary>
        /// 出した時にもう倒してあった向きを渡す。その向きは倒し直すまで数えない。
        /// 後ろへ歩きながら問いを開いても、一番上の行が選ばれたまま始まる
        /// </summary>
        public void Hold(int step)
        {
            held = step;
        }

        /// <summary>マウスが札に入った。範囲の外なら何もしない</summary>
        public void Hover(int index)
        {
            if (index >= 0 && index < options.Length) Index = index;
        }
    }
}
