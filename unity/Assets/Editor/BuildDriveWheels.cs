using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 車輪と泥除け。断面を軸のまわりに回して張る。
    ///
    /// 短い箱を円周に並べていた時は、車輪の輪郭が折れ、箱と皿のあいだから向こうが透けて見えた。
    /// 自分の車も、ガレージの隣の車も、奥に積んだ古い車輪も同じ作りにする
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>
        /// 断面を軸のまわりに回した面。profile の x は軸に沿った出、y は半径、z は絵の横の位置（uv の u）。
        ///
        /// 輪の外の面では軸の向きへ、内の面では逆へ進む順に並べると表が外を向く。
        /// 同じ位置の点を続けて二つ並べた所は角が立つ（頂点を分けるので、法線がつながらない）。
        /// from と span は度。軸に直交する最初の基準（上または右）から測る
        /// </summary>
        static void Sweep(Bank bank, Vector3 centre, Vector3 axis, Vector3[] profile, int seg, float from, float span)
        {
            var n = axis.normalized;
            var u = Mathf.Abs(n.y) > 0.9f ? Vector3.forward : Vector3.up;
            u = (u - n * Vector3.Dot(u, n)).normalized;
            var v = Vector3.Cross(n, u);
            var widest = 0f;
            foreach (var p in profile) widest = Mathf.Max(widest, p.y);
            // 一周で絵の継ぎ目が合うように、回る向きの繰り返しは整数にする
            var turns = widest * span * Mathf.Deg2Rad * bank.Texel;
            if (span > 359.9f) turns = Mathf.Max(1f, Mathf.Round(turns));
            var points = new Vector3[(seg + 1) * profile.Length];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r <= seg; r++)
            {
                var a = (from + span * (span > 359.9f ? r % seg : r) / seg) * Mathf.Deg2Rad;
                var radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                for (var c = 0; c < profile.Length; c++)
                {
                    points[r * profile.Length + c] = centre + n * profile[c].x + radial * profile[c].y;
                    uvs[r * profile.Length + c] = new Vector2(profile[c].z, turns * r / seg);
                }
            }
            bank.Sheet(points, uvs, profile.Length);
        }

        /// <summary>断面の道のりを、そのまま絵の横の位置にする。塗った鉄のように向きの無い絵に使う</summary>
        static Vector3[] Run(Bank bank, params Vector2[] profile)
        {
            var list = new Vector3[profile.Length];
            var run = 0f;
            for (var i = 0; i < profile.Length; i++)
            {
                if (i > 0) run += Vector2.Distance(profile[i - 1], profile[i]);
                list[i] = new Vector3(profile[i].x, profile[i].y, run * bank.Texel);
            }
            return list;
        }

        /// <summary>
        /// タイヤ。踏み面・肩・側面。絵（DriveCarTyre.png）の左半分が踏み面、右半分が側面で、
        /// 側面は肩が真ん中、リムに掛かる縁が右の端
        /// </summary>
        static void Tyre(Bank tyre, Vector3 centre, Vector3 axis, float radius, float wide, int seg)
        {
            var w = wide * 0.5f;
            var bead = radius * 0.69f;
            var wall = radius - bead;
            Sweep(tyre, centre, axis, new[]
            {
                new Vector3(-w * 0.70f, bead, 1.00f),
                new Vector3(-w * 0.97f, bead + wall * 0.38f, 0.80f),
                new Vector3(-w * 1.00f, bead + wall * 0.68f, 0.65f),
                new Vector3(-w * 0.88f, radius - wall * 0.05f, 0.50f),
                new Vector3(-w * 0.88f, radius - wall * 0.05f, 0.00f),
                new Vector3(-w * 0.45f, radius, 0.12f),
                new Vector3(w * 0.45f, radius, 0.38f),
                new Vector3(w * 0.88f, radius - wall * 0.05f, 0.50f),
                new Vector3(w * 0.88f, radius - wall * 0.05f, 0.50f),
                new Vector3(w * 1.00f, bead + wall * 0.68f, 0.65f),
                new Vector3(w * 0.97f, bead + wall * 0.38f, 0.80f),
                new Vector3(w * 0.70f, bead, 1.00f)
            }, seg, 0f, 360f);
        }

        /// <summary>
        /// 鉄のホイール。縁の返し・窪んだ皿・軸の蓋・止めねじ・抜き穴。axis の向く側が外。
        /// 裏は暗い蓋で塞ぐ。抜けたままだと、反対側から車の中が見通せる
        /// </summary>
        static void RoadWheel(Bank steel, Bank gap, Vector3 centre, Vector3 axis, float radius, float wide, int seg, bool bolts)
        {
            var n = axis.normalized;
            // 縁の返しはタイヤの内の縁へ少し食い込ませて、あいだを透かさない
            var k = radius / TyreR;
            var lip = wide * 0.5f * 0.72f;
            var profile = new[]
            {
                new Vector2(lip - 0.020f, 0.262f * k), new Vector2(lip + 0.004f, 0.258f * k), new Vector2(lip + 0.004f, 0.246f * k),
                new Vector2(lip - 0.026f, 0.236f * k), new Vector2(lip - 0.062f, 0.218f * k), new Vector2(lip - 0.058f, 0.196f * k),
                new Vector2(lip - 0.026f, 0.140f * k), new Vector2(lip - 0.022f, 0.088f * k), new Vector2(lip - 0.022f, 0.088f * k),
                new Vector2(lip + 0.004f, 0.078f * k), new Vector2(lip + 0.014f, 0.056f * k), new Vector2(lip + 0.016f, 0f)
            };
            Sweep(steel, centre, n, Run(steel, profile), seg, 0f, 360f);
            Sweep(gap, centre, n, Run(gap, new Vector2(0.020f - wide * 0.5f, 0f), new Vector2(0.020f - wide * 0.5f, radius * 0.72f)), 10, 0f, 360f);
            if (!bolts) return;
            var u = Mathf.Abs(n.x) > 0.5f ? Vector3.up : Vector3.right;
            var v = Vector3.Cross(n, u);
            // 止めねじ。五本。輪が回る物だと読めるのはこれがあるから
            for (var i = 0; i < 5; i++)
            {
                var a = i / 5f * Mathf.PI * 2f;
                var at = centre + n * (lip - 0.026f) + (u * Mathf.Cos(a) + v * Mathf.Sin(a)) * 0.114f * k;
                Turned(steel, at, at + n * 0.020f, 6, 0.017f, 0.015f, 0f);
            }
            // 皿の抜き穴。熱を逃がす穴が輪に沿って八つ
            for (var i = 0; i < 8; i++)
            {
                var a = (i + 0.5f) / 8f * Mathf.PI * 2f;
                var radial = u * Mathf.Cos(a) + v * Mathf.Sin(a);
                Disc(gap, centre + n * (lip - 0.0385f) + radial * 0.170f * k, n * 0.87f + radial * 0.50f, 0.020f * k, 6);
            }
        }

        /// <summary>
        /// 泥除けの庇と、抜きの奥。side は車体の左右、z は車軸。
        ///
        /// 外板の抜きは四角く、庇は円いので、四隅に三角の隙が開く。外板と同じ面でそこを埋める
        /// </summary>
        static void WheelArch(Bank body, Bank gap, float side, float z)
        {
            var n = Vector3.right * side;
            var hub = new Vector3(0f, HubY, z);
            // 庇。縁を巻いた薄い鉄板。外板より 6 cm 外へ出る
            Sweep(body, hub + n * BodyHalf, n, Run(body,
                new Vector2(-0.006f, ArchR + 0.070f), new Vector2(0.030f, ArchR + 0.060f), new Vector2(0.054f, ArchR + 0.040f),
                new Vector2(0.062f, ArchR + 0.016f), new Vector2(0.054f, ArchR - 0.002f), new Vector2(0.054f, ArchR - 0.002f),
                new Vector2(0.036f, ArchR + 0.004f), new Vector2(-0.045f, ArchR + 0.004f)), 12, -82f, 164f);
            // 抜きの奥。庇の下の暗がりを車台まで通し、突き当たりを塞ぐ
            Sweep(gap, hub + n * BodyHalf, n, Run(gap, new Vector2(-0.030f, ArchR + 0.002f), new Vector2(-0.300f, ArchR + 0.002f)), 12, -90f, 180f);
            Sweep(gap, hub + n * (BodyHalf - 0.300f), n, Run(gap, new Vector2(0f, ArchR + 0.002f), new Vector2(0f, 0f)), 12, -90f, 180f);
            // 四隅の隙
            const int step = 12;
            for (var i = 0; i < step; i++)
            {
                var a = Corner(i / (float)step);
                var b = Corner((i + 1) / (float)step);
                if (a.Key.y < SillY - HubY && b.Key.y < SillY - HubY) continue;
                System.Func<Vector2, Vector3> at = p => hub + n * BodyHalf + new Vector3(0f, Mathf.Max(p.y, SillY - HubY), p.x);
                System.Func<Vector2, Vector2> uv = p => new Vector2((z + p.x) * body.Texel, p.y * body.Texel);
                // 外を向かせる。左右で並べる順が逆になる
                if (side > 0f) body.Patch(at(a.Key), at(a.Value), at(b.Value), at(b.Key), uv(a.Key), uv(a.Value), uv(b.Value), uv(b.Key));
                else body.Patch(at(b.Key), at(b.Value), at(a.Value), at(a.Key), uv(b.Key), uv(b.Value), uv(a.Value), uv(a.Key));
            }
        }

        /// <summary>抜きの円の上の点と、同じ向きの四角の縁の点。t は後ろの端 0 から前の端 1（x が前後、y が高さ）</summary>
        static System.Collections.Generic.KeyValuePair<Vector2, Vector2> Corner(float t)
        {
            var a = Mathf.PI * (1f - t);
            var way = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            var far = ArchR / Mathf.Max(Mathf.Abs(way.x), Mathf.Abs(way.y));
            return new System.Collections.Generic.KeyValuePair<Vector2, Vector2>(way * ArchR, way * far);
        }
    }
}
