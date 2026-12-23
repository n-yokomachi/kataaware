using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面10のモンタージュの三枚目（場面6の続き）を連続したコマで出すための絵と時刻の計算。
    ///
    /// コマは場面6が途切れた所から先を人の動きと同じ1/12秒ごとに撮った絵である。1枚のテクスチャに左上から右へ並べてある（<see cref="Sheet"/>）。
    /// 最初のコマは場面6が途切れたコマである。<see cref="HoldFirst"/>秒止めてから続きを流す。女性が歩き終えた最後のコマはそのまま残す。
    /// 聞き取れなかった言葉は最後のコマになってから出し始める。場面6で女性の口が動いていた秒（<see cref="VoiceSeconds"/>）で左から1字ずつ出す。
    /// 女性の口は動かさない。この言葉を言ったのは記憶の頭であって歩いてきた後ではない。
    ///
    /// アセットは<c>Resources/GardenReel.asset</c>にあり「HalfAware/Shoot the garden reel」が絵と一緒に書く。
    /// 服や灯りを変えた時はこのメニューを走らせる。アセットが無い時は演出（<see cref="ReunionDirector"/>）が静止画の1枚で代える
    /// </summary>
    public sealed class GardenReel : ScriptableObject
    {
        /// <summary>Resourcesの中の名前</summary>
        public const string Path = "GardenReel";

        /// <summary>途切れたコマを止めておく秒。場面6が切れた絵だと分かる長さ</summary>
        public const float HoldFirst = 0.5f;

        [Tooltip("コマを左上から右へ並べた1枚")]
        [SerializeField] Texture2D sheet;
        [Tooltip("横に並ぶコマの数")]
        [SerializeField] int columns = 1;
        [Tooltip("縦に並ぶコマの数")]
        [SerializeField] int rows = 1;
        [Tooltip("コマの数。最初が途切れたコマで最後が歩き終えたコマ")]
        [SerializeField] int frames = 1;
        [Tooltip("聞き取れなかった言葉を出し切る秒。撮った時に場面6で女性の口が動いていた秒")]
        [SerializeField] float voiceSeconds = 1.8f;

        public Texture2D Sheet { get { return sheet; } }
        public int Frames { get { return frames; } }
        public float VoiceSeconds { get { return voiceSeconds; } }

        /// <summary>絵があってコマの数と並びが合っているか。合っていなければ演出は使わない</summary>
        public bool Usable { get { return sheet != null && frames > 0 && columns > 0 && rows > 0 && frames <= columns * rows; } }

        public void Set(Texture2D sheet, int columns, int rows, int frames, float voiceSeconds)
        {
            this.sheet = sheet;
            this.columns = columns;
            this.rows = rows;
            this.frames = frames;
            this.voiceSeconds = voiceSeconds;
        }

        /// <summary>index番目のコマがテクスチャの中で占める範囲。UVは左下が原点なので上の段ほどyが大きい</summary>
        public Rect Cell(int index)
        {
            index = Mathf.Clamp(index, 0, Mathf.Max(0, frames - 1));
            var column = index % columns;
            var row = index / columns;
            return new Rect(column / (float)columns, 1f - (row + 1) / (float)rows, 1f / columns, 1f / rows);
        }

        /// <summary>三枚目に替わってからt秒で出すコマ。途切れたコマを<see cref="HoldFirst"/>秒止める。その後は1/12秒に1コマ進んで最後のコマで止まる</summary>
        public static int Frame(float t, int frames)
        {
            if (frames <= 1 || t < HoldFirst) return 0;
            return Mathf.Min(frames - 1, 1 + Mathf.FloorToInt((t - HoldFirst) * PersonMotion.Fps + 1e-4f));
        }

        /// <summary>最後のコマになる秒</summary>
        public static float Ends(int frames)
        {
            return frames <= 1 ? 0f : HoldFirst + (frames - 2) * PersonMotion.Tick;
        }

        /// <summary>
        /// 三枚目に替わってからt秒で出ている言葉の字の数。最後のコマになってafter秒おいてから出し始めてseconds秒で出し切る。出し始める前は0
        /// </summary>
        public static int Shown(float t, int frames, float after, float seconds, int length)
        {
            return RowType.Shown(t - Ends(frames) - after, seconds, length);
        }

        /// <summary>
        /// 言葉lineを頭からshown字まで出した形。まだ出していない字は全角の空白にして字幕の幅と折り返しを出し終えた形に揃える
        /// （場面6の<see cref="GardenMemory.CallUpTo"/>と同じ出し方）
        /// </summary>
        public static string Upto(string line, int shown)
        {
            if (string.IsNullOrEmpty(line)) return string.Empty;
            shown = Mathf.Clamp(shown, 0, line.Length);
            return line.Substring(0, shown) + new string(GardenMemory.Blank, line.Length - shown);
        }
    }
}
