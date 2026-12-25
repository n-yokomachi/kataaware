using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 机に伏せて眠っている人が、行の合図で段々に起きる。顔を伏せて瞼を閉じ、face の行で瞼を閉じたまま顔を上げ、
    /// squint の行で薄目、wake の行で目を開ける。体を起こすのは同じ人の <see cref="Gesture"/>（もう一つの構え）。
    /// 仕草は同じ物の部品を全部呼ぶので、人とは別の物に付ける
    /// </summary>
    public sealed class Dozes : GesturePart
    {
        [SerializeField] PersonMotion who;
        [SerializeField] int face, squint, wake;
        [Tooltip("顔を上げたら主へ向くか")]
        [SerializeField] bool meets;

        /// <summary>伏せている間と、顔を上げた後の、頭を伏せる度</summary>
        public const float Bowed = 34f, Raised = 4f;
        /// <summary>薄目の瞼の閉じ方。0 で開き、1 で閉じる</summary>
        public const float Narrow = 0.6f;
        /// <summary>一秒に頭を上げる度と、瞼を開く割合</summary>
        const float RaisePerSecond = 50f, LidPerSecond = 3f;

        float bow = Bowed, lids = 1f, last = -1f;

        /// <summary>出た行数 spoken での、頭を伏せる度と瞼の閉じ方</summary>
        public static void Goal(int spoken, int face, int squint, int wake, out float bow, out float lids)
        {
            bow = spoken < face ? Bowed : spoken < wake ? Raised : 0f;
            lids = spoken < squint ? 1f : spoken < wake ? Narrow : 0f;
        }

        public override void Clear()
        {
            bow = Bowed;
            lids = 1f;
            last = -1f;
            Put();
        }

        public override void Place(int spoken, float clock, float weight, float held)
        {
            if (who == null) return;
            var dt = last < 0f ? 0f : Mathf.Max(0f, clock - last);
            last = clock;
            float toBow, toLids;
            Goal(spoken, face, squint, wake, out toBow, out toLids);
            bow = Mathf.MoveTowards(bow, toBow, RaisePerSecond * dt);
            lids = Mathf.MoveTowards(lids, toLids, LidPerSecond * dt);
            if (meets && spoken >= face && !who.Attends) who.Attends = true;
            Put();
        }

        void Put()
        {
            if (who == null) return;
            who.Lean(0f, bow);
            who.LidsDown = lids;
        }
    }
}
