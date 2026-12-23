using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 場面 6 で主が目を向けられる所。足元・空・花の三つ。
    ///
    /// 主は椅子から動かないので、所を点ではなく目からの向きで持つ。村を組み直しても、椅子の位置と向きが同じならそのまま使える
    /// </summary>
    public sealed class GardenSight
    {
        public readonly string Label;
        public readonly string[] Lines;
        /// <summary>向き。yaw は +z が 0 で東回り、pitch は下が正。度</summary>
        public readonly float Yaw;
        public readonly float Pitch;
        /// <summary>目の真ん中がこの角度の内に入れば、目を向けたことにする。度</summary>
        public readonly float Within;
        /// <summary>考えと一緒に息を吸うか</summary>
        public readonly bool Breathes;
        /// <summary>読んだか。読んだ所の案内はもう出さない</summary>
        public bool Read;

        public GardenSight(string label, string[] lines, float yaw, float pitch, float within, bool breathes = false)
        {
            Label = label;
            Lines = lines;
            Yaw = yaw;
            Pitch = pitch;
            Within = within;
            Breathes = breathes;
        }

        /// <summary>
        /// 三つの所。椅子は北西（318 度）を向き、正面に女性がいる。空はその左の西で、板塀の上に出る高さ。花は右のラベンダーの列とバラのトンネル、足元は正面の下。
        /// 女性の板（12 度）と重ならないよう、どれも女性から 40 度より離してある
        /// </summary>
        public static GardenSight[] All()
        {
            return new[]
            {
                new GardenSight(GardenMemory.FeetLabel, GardenMemory.FeetLines, 318f, 48f, 16f),
                new GardenSight(GardenMemory.SkyLabel, GardenMemory.SkyLines, 272f, -22f, 16f, true),
                new GardenSight(GardenMemory.FlowersLabel, GardenMemory.FlowersLines, 18f, 18f, 24f),
            };
        }

        public Vector3 Direction { get { return Quaternion.Euler(Pitch, Yaw, 0f) * Vector3.forward; } }

        /// <summary>目の向き forward に入っている、まだ読んでいない所。無ければ null</summary>
        public static GardenSight Pick(GardenSight[] all, Vector3 forward)
        {
            GardenSight best = null;
            var least = float.PositiveInfinity;
            foreach (var s in all)
            {
                if (s.Read) continue;
                var a = Vector3.Angle(forward, s.Direction);
                if (a > s.Within || a >= least) continue;
                least = a;
                best = s;
            }
            return best;
        }
    }
}
