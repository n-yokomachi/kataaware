using UnityEngine;

namespace HalfAware
{
    /// <summary>冒頭の回想のカット。並びは流れる順</summary>
    public enum PrologueCut
    {
        /// <summary>母に呼ばれる</summary>
        Called,
        /// <summary>つないだ手</summary>
        Hands,
        /// <summary>ナーヴ・ターミナルの街</summary>
        City,
        /// <summary>うなじの光が橙に替わる</summary>
        Turned,
        /// <summary>焼かれる</summary>
        Burned,
        /// <summary>止まる街</summary>
        Stopped,
        /// <summary>逃げ惑う人</summary>
        Flight,
        /// <summary>離れる手</summary>
        Parted,
        /// <summary>黒い雲</summary>
        Cloud,
        /// <summary>路地へ逃げ込む</summary>
        Refuge,
        /// <summary>手首のジャックへ入り込む</summary>
        Entered,
        /// <summary>倒れて、路地の口を見る</summary>
        Fallen,
        /// <summary>最初の画から消えていく</summary>
        Fading,
        /// <summary>同じ路地の夜</summary>
        Night,
    }

    /// <summary>
    /// 冒頭の回想（docs/scenario/00-prologue.md）の段取り。カットの長さと、字の出し入れの秒を持つ。
    /// 終盤の場面と対になる所（<see cref="Blank"/> の空いた名と、つないだ手のカット）は、終盤の作りが替わったらここと BuildPrologueCast で替える
    /// </summary>
    public static class PrologueBeats
    {
        /// <summary>回想のシーンの名。セーブの場面の番号は持たない（<see cref="StageMap.Unsaved"/>）</summary>
        public const string Scene = "Prologue";

        /// <summary>一秒のこま数。人と粒はこの刻みで動く（<see cref="PersonMotion.Fps"/> と同じ）</summary>
        public const float Fps = PersonMotion.Fps;

        static readonly float[] Lengths = { 4.5f, 2.5f, 3.5f, 1.5f, 1.5f, 3.5f, 4f, 3f, 3.5f, 4.5f, 3f, 5f, 3f, 4f };

        /// <summary>母が呼ぶ名の所。本人が思い出せないので空けてある</summary>
        public const string Blank = "　　　";
        /// <summary>名の後の言葉。この回想のただ一つの台詞</summary>
        public const string Words = "、手を離さないで";
        /// <summary>台詞の出る秒と、読ませる秒。最初のカットの頭から</summary>
        public const float LineAt = 0.8f, LineFor = 3.4f;
        /// <summary>消えていくカットで、字が消え始める秒と消えきる秒</summary>
        public const float LoseFrom = 0.4f, LoseTo = 2.0f;
        /// <summary>終わりに黒へ落とす秒。目覚めの黒へそのまま続く</summary>
        public const float Shut = 0.6f;

        public static int Count { get { return Lengths.Length; } }

        public static float Total
        {
            get
            {
                var sum = 0f;
                for (var i = 0; i < Lengths.Length; i++) sum += Lengths[i];
                return sum;
            }
        }

        public static float Length(PrologueCut cut) { return Lengths[(int)cut]; }

        /// <summary>そのカットが始まる秒</summary>
        public static float From(PrologueCut cut)
        {
            var sum = 0f;
            for (var i = 0; i < (int)cut; i++) sum += Lengths[i];
            return sum;
        }

        /// <summary>回想の秒 clock のカットと、カットの中の秒 local。終わった後は最後のカットの終わり</summary>
        public static PrologueCut At(float clock, out float local)
        {
            local = Mathf.Max(0f, clock);
            for (var i = 0; i < Lengths.Length - 1; i++)
            {
                if (local < Lengths[i]) return (PrologueCut)i;
                local -= Lengths[i];
            }
            local = Mathf.Min(local, Lengths[Lengths.Length - 1]);
            return (PrologueCut)(Lengths.Length - 1);
        }

        /// <summary>
        /// そのカットの秒 local に出す字。無ければ null。
        /// 消えていくカットでは尻から一字ずつ空白に替わり、鉤括弧だけが同じ所に残る
        /// </summary>
        public static string Subtitle(PrologueCut cut, float local)
        {
            if (cut == PrologueCut.Called)
                return local >= LineAt && local < LineAt + LineFor ? "「" + Blank + Words + "」" : null;
            if (cut != PrologueCut.Fading) return null;
            var share = Mathf.Clamp01((local - LoseFrom) / (LoseTo - LoseFrom));
            var kept = Mathf.CeilToInt(Words.Length * (1f - share) - 1e-4f);
            return "「" + Blank + Words.Substring(0, kept) + new string('　', Words.Length - kept) + "」";
        }

        /// <summary>黒の濃さ。最後のカットの終わりだけ黒へ落ちる</summary>
        public static float Cover(float clock)
        {
            return Mathf.Clamp01((clock - (Total - Shut)) / Shut);
        }

        /// <summary>秒を <see cref="Fps"/> の刻みへ落とす。lag（0〜1 こま）で人ごとにこまの頭をずらす</summary>
        public static float Tick(float time, float lag)
        {
            var t = (Mathf.Floor(time * Fps + 1e-3f - lag) + lag) / Fps;
            return Mathf.Max(0f, t);
        }

        const string SeenKey = "HalfAware.PrologueSeen";

        /// <summary>一度見終えたか。見ていれば飛ばせる</summary>
        public static bool Seen { get { return SaveStore.Box.Get(SeenKey) == "1"; } }

        public static void MarkSeen()
        {
            if (Seen) return;
            SaveStore.Box.Set(SeenKey, "1");
            SaveStore.Box.Flush();
        }
    }
}
