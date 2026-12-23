using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 石版の屋根の葺き方。斜面を段に割り、一段ごとに下の縁を持ち上げて重ねる。
    ///
    /// **段は形でも出す。** 平らな一枚に淡い段の絵を貼っていた頃は、陰の側を持ち上げる放射（RoofFill）で段が消え、
    /// 粗い画では屋根に雪が積もったように見えた。下の縁の小口を灰色にすると、下から見上げた時に段の線が通る。
    /// 小口は低く淡くする。高さ 6.5 cm の濃い灰では、浅い角度で見上げた屋根が小口だけになり、白と黒の縞が波打った。
    /// 絵（VillageSlate.png）は 5 段で一回りなので、一段の面に一列を丸ごと貼る
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>絵の中の段の数</summary>
        const int SlateRows = 5;
        /// <summary>段の下の縁の持ち上がり。m</summary>
        const float SlateLip = 0.018f;

        /// <summary>
        /// 斜面を一枚葺く。e0 と e1 が軒、k1 と k0 が棟（e0 の上が k0）。軒の段を大きく、棟へ向かって小さくする
        /// </summary>
        static void Slates(Banks b, Vector3 e0, Vector3 e1, Vector3 k1, Vector3 k0, Vector3 outward, int seed)
        {
            var n = outward.normalized;
            var up = (k0 - e0).normalized;
            var slope = (Vector3.Distance(e0, k0) + Vector3.Distance(e1, k1)) * 0.5f;
            var count = Mathf.Max(2, Mathf.RoundToInt(slope / 0.55f));
            var total = 0f;
            for (var i = 0; i < count; i++) total += Course(i, count);
            var t0 = 0f;
            for (var i = 0; i < count; i++)
            {
                var t1 = i == count - 1 ? 1f : t0 + Course(i, count) / total;
                var a0 = Vector3.Lerp(e0, k0, t0);
                var a1 = Vector3.Lerp(e1, k1, t0);
                var lip = n * SlateLip;
                var top = n * 0.012f;
                var p0 = a0 + lip;
                var p1 = a1 + lip;
                var q1 = Vector3.Lerp(e1, k1, t1) + top;
                var q0 = Vector3.Lerp(e0, k0, t1) + top;
                var row = (int)(Hash(seed, i) * SlateRows) % SlateRows;
                var v0 = 1f - (row + 1f) / SlateRows;
                var v1 = 1f - (float)row / SlateRows;
                var u0 = Hash(seed + 1, i);
                var u1 = u0 + Vector3.Distance(p0, p1) * 0.5f;
                Vector2 uv0 = new Vector2(u0, v0), uv1 = new Vector2(u1, v0), uv2 = new Vector2(u1, v1), uv3 = new Vector2(u0, v1);
                if (Vector3.Dot(Vector3.Cross(p1 - p0, q1 - p0), n) >= 0f) b.Slate.Patch(p0, p1, q1, q0, uv0, uv1, uv2, uv3);
                else b.Slate.Patch(p1, p0, q0, q1, uv1, uv0, uv3, uv2);
                // 小口も石版の絵の影の帯で貼る。別の色の升で塗ると放射（RoofFill）が付かず、陰の側で黒い点が並ぶ
                Vector2 dark0 = new Vector2(u0, v1 - 0.02f), dark1 = new Vector2(u1, v1 - 0.02f);
                if (Vector3.Dot(Vector3.Cross(a1 - a0, p1 - a0), -up) >= 0f) b.Slate.Patch(a0, a1, p1, p0, dark0, dark1, dark1, dark0);
                else b.Slate.Patch(a1, a0, p0, p1, dark1, dark0, dark0, dark1);
                t0 = t1;
            }
        }

        static float Course(int i, int count)
        {
            return Mathf.Lerp(1.25f, 0.8f, i / (float)count);
        }

        /// <summary>
        /// 棟石。砂岩の山形の石を一つずつ並べる。白い屋根の頭に、土の色の線が一本通る。所々に苔を載せる
        /// </summary>
        static void RidgeStones(Banks b, Vector3 from, Vector3 to, int seed)
        {
            var run = to - from;
            var len = run.magnitude;
            if (len < 0.2f) return;
            var dir = run / len;
            var rot = Quaternion.LookRotation(dir, Vector3.up);
            var n = Mathf.Max(1, Mathf.RoundToInt(len / 0.62f));
            var step = len / n;
            for (var i = 0; i < n; i++)
            {
                var at = from + dir * (step * (i + 0.5f)) + Vector3.up * (0.02f + Hash(seed, i) * 0.035f);
                b.Dressed.Box(at, new Vector3(0.36f, 0.17f, step - 0.035f), rot * Quaternion.Euler((Hash(seed + 1, i) - 0.5f) * 3f, 0f, 0f));
                if (Hash(seed + 2, i) < 0.26f)
                    Tint(b.Swatch, at + rot * new Vector3((Hash(seed + 3, i) - 0.5f) * 0.2f, 0.09f, 0f), new Vector3(0.20f, 0.05f, step * 0.55f), rot, SwBarrow);
            }
        }
    }
}
