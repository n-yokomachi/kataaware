using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 詰め物の入った形。座席・枕・鞄のように、縁が丸く中ほどが膨らむ物を <see cref="Bank"/> へ張る。
    ///
    /// 箱に畝の絵を貼るだけだと、座席が溝を彫った木の板に見える。畝を実際の起伏にして、
    /// 縁を丸めて側面までひと続きの皮で包むと、灯りの当たり方が面の中で変わって革の張りに見える。
    ///
    /// 膨らむ面はローカルの +Y。畝はローカルの Z に沿って走り、X に並ぶ
    /// </summary>
    public sealed class Cushion
    {
        /// <summary>包む箱の中心と寸法（X 幅、Y 厚み、Z 長さ）と向き。上の面（+Y）は畝の頂きの高さ</summary>
        public Vector3 At, Size;
        public Quaternion Turn = Quaternion.identity;

        /// <summary>上の縁の丸み。m</summary>
        public float Round = 0.035f;
        /// <summary>上から見た四隅の丸み。m</summary>
        public float Corner = 0.05f;
        /// <summary>前後の端で上の面が下がる量。m。真ん中は平らなまま残るので、上に物を置ける</summary>
        public float Crown = 0.012f;

        /// <summary>畝の数。0 なら無地の革</summary>
        public int Pleats;
        /// <summary>畝を縫った布の幅。残りは左右の土手になる。0 なら幅いっぱい</summary>
        public float Panel;
        /// <summary>縫い目の沈む深さ。m</summary>
        public float Sink = 0.008f;
        /// <summary>左右の土手が畝の頂きより高く出る量。m</summary>
        public float Bolster;
        /// <summary>+Z の端の幅の割合。背もたれの肩をすぼめる</summary>
        public float Taper = 1f;
        /// <summary>裏（-Y）を張るか。床や枠に載って見えない物は張らない</summary>
        public bool Back = true;

        /// <summary>
        /// 値があれば、絵を 1 メートルあたりこの回数だけ繰り返してまっすぐ貼る（鞄のような無地の革）。
        /// 0 なら座席の絵（DriveCarSeat.png）の割り付けで貼る。左半分が畝 4 本、右半分が無地
        /// </summary>
        public float Plain;

        /// <summary>座席の絵 1 枚に並ぶ畝の幅。uv の長さ</summary>
        const float PleatU = 0.125f;
        /// <summary>座席の絵の 1 メートルあたりの繰り返し。畝が 10.4 cm 幅の時に縦横の比が揃う</summary>
        const float SeatTexel = 1.2f;

        /// <summary>格子の 1 列（または 1 行）。Bank へは置いた順に張るので、uv の飛ぶ所は同じ位置の列を二つ並べる</summary>
        struct Knot
        {
            /// <summary>中心からの位置。m</summary>
            public float Pos;
            /// <summary>上の面から下がる量。m。負なら土手のように上へ出る</summary>
            public float Drop;
            public float U;
            /// <summary>この列と次の列のあいだを張らない（uv がここで飛ぶ）</summary>
            public bool Cut;
        }

        public void Into(Bank bank)
        {
            var across = Columns();
            var along = Rows();
            var turn = Turn;
            var top = Size.y * 0.5f;
            for (var i = 0; i + 1 < across.Count; i++)
            {
                // 縫い目から縫い目までを一枚の格子にする。中では頂点を共有して、面が滑らかにつながる
                var from = i;
                while (i + 1 < across.Count && !across[i].Cut) i++;
                var wide = i - from + 1;
                if (wide < 2) continue;
                var points = new Vector3[wide * along.Count];
                var uvs = new Vector2[wide * along.Count];
                for (var r = 0; r < along.Count; r++)
                    for (var c = 0; c < wide; c++)
                    {
                        var x = across[from + c];
                        var z = along[r];
                        var y = Mathf.Max(-top, top - x.Drop - z.Drop);
                        var k = r * wide + c;
                        points[k] = At + turn * Plan(x.Pos, y, z.Pos);
                        uvs[k] = Plain > 0f
                            ? new Vector2(x.U * Plain, z.U * Plain)
                            : new Vector2(x.U, z.U * SeatTexel);
                    }
                bank.Sheet(points, uvs, wide);
            }
            if (Back) Under(bank, across, along);
        }

        /// <summary>裏の一枚。縁は側面の下の縁に合わせる</summary>
        void Under(Bank bank, List<Knot> across, List<Knot> along)
        {
            var low = -Size.y * 0.5f;
            var xs = new List<Knot>();
            foreach (var x in across)
                if (xs.Count == 0 || x.Pos > xs[xs.Count - 1].Pos + 1e-4f) xs.Add(x);
            var zs = new List<Knot>();
            foreach (var z in along)
                if (zs.Count == 0 || z.Pos > zs[zs.Count - 1].Pos + 1e-4f) zs.Add(z);
            var points = new Vector3[xs.Count * zs.Count];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r < zs.Count; r++)
                for (var c = 0; c < xs.Count; c++)
                {
                    // 裏は左右を入れ替えて、下を向いた面にする
                    var x = xs[xs.Count - 1 - c].Pos;
                    var k = r * xs.Count + c;
                    points[k] = At + Turn * Plan(x, low, zs[r].Pos);
                    uvs[k] = Plain > 0f
                        ? new Vector2(x * Plain, zs[r].Pos * Plain)
                        : new Vector2(0.75f + x * 0.8f, zs[r].Pos * SeatTexel);
                }
            bank.Sheet(points, uvs, xs.Count);
        }

        /// <summary>上から見た四隅を丸め、+Z の端へ向けて幅をすぼめる</summary>
        Vector3 Plan(float x, float y, float z)
        {
            var hx = Size.x * 0.5f;
            var hz = Size.z * 0.5f;
            var round = Mathf.Min(Corner, Mathf.Min(hx, hz));
            var dx = Mathf.Abs(x) - (hx - round);
            var dz = Mathf.Abs(z) - (hz - round);
            if (round > 1e-5f && dx > 0f && dz > 0f)
            {
                var pull = Mathf.Max(dx, dz) / Mathf.Sqrt(dx * dx + dz * dz);
                x = Mathf.Sign(x) * (hx - round + dx * pull);
                z = Mathf.Sign(z) * (hz - round + dz * pull);
            }
            var t = Mathf.Clamp01((z + hz) / (hz * 2f));
            return new Vector3(x * Mathf.Lerp(1f, Taper, t * t), y, z);
        }

        /// <summary>
        /// 縁の丸みと側面。外の縁から内へ向けて並べる。side が -1 なら左（並びの頭）、1 なら右（並びの尾）。
        /// lift は丸みの始まる所が上の面より高い量（土手）
        /// </summary>
        static void Edge(List<Knot> into, float half, float deep, float round, float side, float lift,
            System.Func<float, float> u)
        {
            // 皮に沿った長さを uv に取る。側面で絵が伸びない
            var arc = round * Mathf.PI * 0.5f;
            var list = new List<Knot>
            {
                new Knot { Pos = half, Drop = deep, U = half - round + arc + (deep - round) },
                new Knot { Pos = half, Drop = round - lift, U = half - round + arc },
                new Knot { Pos = half - round * 0.293f, Drop = round * 0.293f - lift, U = half - round + arc * 0.5f },
                new Knot { Pos = half - round, Drop = -lift, U = half - round }
            };
            // 丸みの小さい縁は画面の 1 画素に届かないので、途中の列を省く
            if (round < 0.02f) list.RemoveAt(2);
            if (side > 0f) list.Reverse();
            foreach (var k in list)
                into.Add(new Knot { Pos = side * k.Pos, Drop = k.Drop, U = u(side * k.U) });
        }

        List<Knot> Columns()
        {
            var list = new List<Knot>();
            var half = Size.x * 0.5f;
            var deep = Size.y;
            if (Pleats <= 0)
            {
                // 無地。真ん中を少し高くして、縁へなだらかに落とす
                System.Func<float, float> flat = x => Plain > 0f ? x : 0.75f + x * 0.8f;
                Edge(list, half, deep, Round, -1f, -Crown, flat);
                foreach (var t in new[] { -0.5f, 0f, 0.5f })
                {
                    var x = t * (half - Round) * 2f * 0.62f;
                    list.Add(new Knot { Pos = x, Drop = Crown * t * t * 1.5f, U = flat(x) });
                }
                Edge(list, half, deep, Round, 1f, -Crown, flat);
                return list;
            }

            var panel = (Panel > 0f ? Panel : Size.x - Round * 2f) * 0.5f;
            var bank = half - Round - panel;
            // 縫い目を境に、左の土手は絵の右の端から、右の土手は真ん中から外へ向けて貼る
            System.Func<float, float> left = x => 1f - (-x - panel) * SeatTexel;
            System.Func<float, float> right = x => 0.5f + (x - panel) * SeatTexel;
            Edge(list, half, deep, Round, -1f, Bolster * 0.7f, left);
            if (bank > 0.02f)
                list.Add(new Knot { Pos = -(panel + bank * 0.55f), Drop = -Bolster, U = left(-(panel + bank * 0.55f)) });
            list.Add(new Knot { Pos = -panel, Drop = Sink, U = 1f, Cut = true });
            var pitch = panel * 2f / Pleats;
            // 目の前の座席の畝は 4 面、荷室の腰掛けとドアの帯は 3 面で丸める
            var bend = Pleats > 4 ? new[] { 0.28f, 0.72f } : new[] { 0.2f, 0.5f, 0.8f };
            for (var i = 0; i < Pleats; i++)
            {
                var x = -panel + pitch * i;
                var u = i % 4 * PleatU;
                list.Add(new Knot { Pos = x, Drop = Sink, U = u });
                foreach (var t in bend)
                    list.Add(new Knot
                    {
                        Pos = x + pitch * t, Drop = Sink * Mathf.Pow(Mathf.Abs(t - 0.5f) * 2f, 2.8f), U = u + PleatU * t
                    });
                list.Add(new Knot { Pos = x + pitch, Drop = Sink, U = u + PleatU, Cut = true });
            }
            list.Add(new Knot { Pos = panel, Drop = Sink, U = 0.5f });
            if (bank > 0.02f)
                list.Add(new Knot { Pos = panel + bank * 0.55f, Drop = -Bolster, U = right(panel + bank * 0.55f) });
            Edge(list, half, deep, Round, 1f, Bolster * 0.7f, right);
            return list;
        }

        List<Knot> Rows()
        {
            var list = new List<Knot>();
            var half = Size.z * 0.5f;
            System.Func<float, float> same = z => z;
            Edge(list, half, Size.y, Round, -1f, -Crown, same);
            // 真ん中の 6 割は平ら。そこから縁へ向けて落ちる
            foreach (var t in half > 0.1f ? new[] { -0.62f, 0f, 0.62f } : new[] { 0f })
            {
                var z = t * (half - Round);
                list.Add(new Knot { Pos = z, Drop = Crown * t * t * t * t, U = z });
            }
            Edge(list, half, Size.y, Round, 1f, -Crown, same);
            return list;
        }
    }
}
