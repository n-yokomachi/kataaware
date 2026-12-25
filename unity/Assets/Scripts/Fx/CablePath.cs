using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 両端を結ぶケーブルの道筋。端が近づいたぶんだけ下へたるむ。
    /// 張力の計算はしない。見た目が保てば足りる
    /// </summary>
    public static class CablePath
    {
        /// <summary>たるみの深さは、余った長さのこれだけ</summary>
        public const float SagShare = 0.42f;

        /// <summary>
        /// a から b へ into.Length 点を刻む。length はケーブルの長さで、
        /// 端の間が詰まるほど深く垂れる。張りきっていればまっすぐ
        /// </summary>
        public static void Sag(Vector3 a, Vector3 b, float length, Vector3[] into)
        {
            if (into == null || into.Length == 0) return;
            if (into.Length == 1) { into[0] = a; return; }
            var slack = Mathf.Max(0f, length - Vector3.Distance(a, b));
            var depth = slack * SagShare;
            var last = into.Length - 1;
            for (var i = 0; i <= last; i++)
            {
                var t = (float)i / last;
                var p = Vector3.Lerp(a, b, t);
                p.y -= depth * 4f * t * (1f - t);
                into[i] = p;
            }
        }

        /// <summary>
        /// 両端から、それぞれの向き（aOut・bOut）へ stiffness だけまっすぐ出してから曲がる道筋（三次のベジェ）に、
        /// 余った長さのぶんの垂れを重ねる。ジャックの尻からケーブルが軸に沿って出る形になり、
        /// 刺さっている手首の皮膚や、持っている手の指へ寄っていかない。stiffness が 0 なら <see cref="Sag"/> と同じ
        /// </summary>
        public static void Curve(Vector3 a, Vector3 aOut, Vector3 b, Vector3 bOut, float length, float stiffness, Vector3[] into)
        {
            if (into == null || into.Length == 0) return;
            if (stiffness <= 0f || into.Length < 3) { Sag(a, b, length, into); return; }
            var run = Bend(a, aOut, b, bOut, stiffness, into);
            Droop(into, Mathf.Max(0f, length - run) * SagShare);
        }

        /// <summary>
        /// 巻き取り式のケーブル。長さは端の間の道筋に合わせて出し入れされ、いつも slack だけ余って垂れる。
        /// 刺さっているときは短く、抜いて前へ出すと伸びる
        /// </summary>
        public static void Reel(Vector3 a, Vector3 aOut, Vector3 b, Vector3 bOut, float slack, float stiffness, Vector3[] into)
        {
            if (into == null || into.Length == 0) return;
            if (into.Length < 3) { Sag(a, b, Vector3.Distance(a, b) + slack, into); return; }
            Bend(a, aOut, b, bOut, Mathf.Max(0f, stiffness), into);
            Droop(into, Mathf.Max(0f, slack) * SagShare);
        }

        /// <summary>
        /// b の端を高く持ち上げたケーブルの道筋。b から bOut へ少しだけ出て、a の側へ回りながら下へ向き、そのまま a へ落ちる。
        /// b の真下には腕があるので、まっすぐには垂らさない。front は体の前の向きで、胸と上腕の前を通すために使う。
        /// 点は、曲がりのきつい所ほど詰めて刻む。同じ長さずつに刻むと、出口の曲がりが角に見える
        /// </summary>
        public static void Hang(Vector3 a, Vector3 aOut, Vector3 b, Vector3 bOut, Vector3 front, Vector3[] into)
        {
            if (into == null || into.Length == 0) return;
            var side = a - b;
            side.y = 0f;
            side = side.sqrMagnitude > 1e-6f ? side.normalized : Vector3.zero;
            // 腕の横を抜けて、下へ向きを変え終える所
            var knee = b + side * HangAside + Vector3.down * HangDrop + front * HangFront;
            var way = (side * 0.5f + Vector3.down).normalized;
            var before = knee - way * (Vector3.Distance(knee, b) * 0.45f);
            var after = knee + way * (Vector3.Distance(knee, a) * 0.35f);
            var half = fine.Length / 2;
            for (var i = 0; i < fine.Length; i++)
                fine[i] = i < half
                    ? Bezier(a, a + aOut.normalized * HangSocket, after, knee, i / (float)half)
                    : Bezier(knee, before, b + bOut.normalized * HangLead, b, (i - half) / (float)half);
            Resample(fine, into, HangTurns);
        }

        /// <summary>垂らしたケーブルが、終わりの端の軸に沿って出る長さと、始まりの端の軸に沿って入る長さ。m</summary>
        public const float HangLead = 0.03f, HangSocket = 0.12f;
        /// <summary>下へ向きを変え終える所の、終わりの端から見た横・下・前への隔たり。m</summary>
        const float HangAside = 0.10f, HangDrop = 0.10f, HangFront = 0.02f;
        /// <summary>垂らした道筋の点を、曲がりへ配る割合。残りは長さへ配る</summary>
        const float HangTurns = 0.6f;
        static readonly Vector3[] fine = new Vector3[97];
        /// <summary>刻み直す道筋の、始まりから各点までの重み</summary>
        static float[] along = new float[97];

        /// <summary>道筋 from を、点の数の違う into へ刻み直す。turns は点を曲がりへ配る割合で、0 なら同じ長さずつ</summary>
        public static void Resample(Vector3[] from, Vector3[] into, float turns = 0f)
        {
            if (along.Length < from.Length) along = new float[from.Length];
            float length = 0f, bend = 0f;
            for (var i = 1; i < from.Length; i++) { length += Vector3.Distance(from[i - 1], from[i]); bend += Bent(from, i); }
            if (bend < 1f) turns = 0f;
            along[0] = 0f;
            for (var i = 1; i < from.Length; i++)
                along[i] = along[i - 1] + Vector3.Distance(from[i - 1], from[i]) / Mathf.Max(length, 1e-6f) * (1f - turns) + (turns > 0f ? Bent(from, i) / bend * turns : 0f);
            int last = into.Length - 1, k = 1;
            for (var i = 0; i <= last; i++)
            {
                var want = along[from.Length - 1] * i / last;
                while (along[k] < want && k < from.Length - 1) k++;
                into[i] = Vector3.Lerp(from[k - 1], from[k], Mathf.InverseLerp(along[k - 1], along[k], want));
            }
        }

        /// <summary>i 番目の区間が、一つ前の区間から曲がった角。度</summary>
        static float Bent(Vector3[] p, int i) { return i < 2 ? 0f : Vector3.Angle(p[i - 1] - p[i - 2], p[i] - p[i - 1]); }

        /// <summary>両端から向きへ stiffness だけ出るベジェを刻み、その長さを返す</summary>
        static float Bend(Vector3 a, Vector3 aOut, Vector3 b, Vector3 bOut, float stiffness, Vector3[] into)
        {
            var p1 = a + aOut.normalized * stiffness;
            var p2 = b + bOut.normalized * stiffness;
            var last = into.Length - 1;
            var run = 0f;
            var prev = a;
            for (var i = 0; i <= last; i++)
            {
                var p = Bezier(a, p1, p2, b, (float)i / last);
                into[i] = p;
                run += Vector3.Distance(prev, p);
                prev = p;
            }
            return run;
        }

        /// <summary>両端を残して、真ん中ほど深く depth だけ下げる</summary>
        static void Droop(Vector3[] into, float depth)
        {
            var last = into.Length - 1;
            for (var i = 1; i < last; i++)
            {
                var t = (float)i / last;
                into[i].y -= depth * 4f * t * (1f - t);
            }
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            var u = 1f - t;
            return u * u * u * a + 3f * u * u * t * b + 3f * u * t * t * c + t * t * t * d;
        }
    }
}
