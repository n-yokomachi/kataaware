using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 身を乗り出す動きの形。目が前へ出て留まってから戻る。
    /// 場面6の聞き返す操作と場面10の聞き返す操作が同じ形を使う。値は<see cref="GardenMemoryDirector"/>が持つ
    /// </summary>
    public readonly struct LeanShape
    {
        /// <summary>乗り出す秒</summary>
        public readonly float Out;
        /// <summary>乗り出したまま留まる秒</summary>
        public readonly float Hold;
        /// <summary>戻す秒</summary>
        public readonly float Back;
        /// <summary>目が前へ出る長さ。m</summary>
        public readonly float Reach;
        /// <summary>目が下がる長さ。m</summary>
        public readonly float Drop;

        public LeanShape(float leanOut, float hold, float back, float reach, float drop)
        {
            Out = leanOut;
            Hold = hold;
            Back = back;
            Reach = reach;
            Drop = drop;
        }

        /// <summary>場面6の演出がシーンに無い時に使う値。GardenMemoryDirectorの既定値と同じ</summary>
        public static readonly LeanShape Default = new LeanShape(0.7f, 0.5f, 0.8f, 0.10f, 0.02f);

        /// <summary>乗り出し始めてから戻りきるまでの秒</summary>
        public float Length { get { return Out + Hold + Back; } }

        /// <summary>乗り出し始めてt秒目の進み。0は元の位置で1は乗り出しきった位置</summary>
        public float Weight(float t)
        {
            if (t < Out) return Gaze.Ease(t / Mathf.Max(1e-3f, Out));
            if (t < Out + Hold) return 1f;
            return 1f - Gaze.Ease(Mathf.Clamp01((t - Out - Hold) / Mathf.Max(1e-3f, Back)));
        }

        /// <summary>乗り出し始めてt秒目に目をずらす量。aheadは乗り出す向きで長さ1</summary>
        public Vector3 Offset(float t, Vector3 ahead)
        {
            var k = Weight(t);
            return ahead * (Reach * k) + Vector3.down * (Drop * k);
        }
    }
}
