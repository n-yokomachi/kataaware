using System.Collections.Generic;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 車内の柔らかい物と、手の触る丸い物。座席・畳んだ腰掛け・布を掛けた荷・鞄・変速の把手。
    ///
    /// 計器盤と外板は角の立った板で組み、体と手の触れる物だけを丸く作る。
    /// 全部を箱で組んでいた時は、助手席の背もたれが溝を彫った木の板に、布を掛けた荷が石の塊に見えた
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>背もたれを後ろへ倒す角。度</summary>
        const float SeatLean = 5f;

        /// <summary>
        /// 助手席。座面・背もたれ・枕・枠・背の裏の物入れ。
        ///
        /// **背もたれは座面の後ろに立てる。** これまで前（z 0.22）に立っていて、
        /// 座席が後ろを向いていた。脇を向いたときに真っ先に目に入るのがこの席なので、
        /// 向きが逆だと車内ぜんたいが読めなくなる。
        ///
        /// **座面の真ん中は 1.05 で平らに保つ。** チップの束とログの写しがその高さに載っている
        /// </summary>
        static void PassengerSeat(Bank seat, Bank trim, Bank steel, Bank gap)
        {
            const float x = -0.42f;
            var lean = Chair(seat, steel, x, PassengerSeatTop, 0.13f, -0.175f);
            // 床の滑り台に載った枠
            steel.Box(new Vector3(x, 0.905f, 0.06f), new Vector3(0.46f, 0.055f, 0.44f));
            // 背の裏の物入れ。振り返ると背の裏側が正面に来る。口の側を絞って、物を入れて伸びた革に見せる
            var back = Quaternion.LookRotation(lean * Vector3.up, lean * Vector3.back);
            var foot = new Vector3(x, PassengerSeatTop - 0.04f, -0.175f);
            new Cushion
            {
                At = foot + lean * new Vector3(0f, 0.215f, -0.130f - 0.012f),
                Size = new Vector3(0.38f, 0.040f, 0.27f), Turn = back,
                Round = 0.016f, Corner = 0.05f, Crown = 0.008f, Taper = 0.94f, Plain = trim.Texel, Back = false
            }.Into(trim);
            gap.Box(foot + lean * new Vector3(0f, 0.340f, -0.130f - 0.010f), new Vector3(0.33f, 0.016f, 0.036f), lean);
        }

        /// <summary>
        /// 運転席の座面と背もたれ。形は助手席と同じ。
        ///
        /// 主人公の体を目（SeatAt）に合わせて座らせるので、座面は助手席より低く、
        /// 床にじかに据える（<see cref="DriverSeatTop"/>）。下の枠は床に埋まるので作らない。
        /// 下の面は床より 1 cm 沈めて、床と同じ面に重ねない。
        ///
        /// 枕の上の縁は 1.485 で、目（1.55。乗り込む間は 1.55〜1.70）より下にある。
        /// 目は乗り込む間も枕の上を通らない（座った目は枕の 0.37 m 前）が、通っても手前の切り（0.1 m）に掛からない
        /// </summary>
        static void DriverSeat(Bank seat, Bank steel)
        {
            Chair(seat, steel, SeatAt.x, DriverSeatTop, DriverSeatTop - (HoldFloorY - 0.01f), DriverBackFront);
        }

        /// <summary>
        /// 腰掛けひとつ。top は座面の高さ、thick は座面の厚み、front は背もたれの前の面（座面の高さでの z）。
        /// 背もたれの向きを返す
        /// </summary>
        static Quaternion Chair(Bank seat, Bank steel, float x, float top, float thick, float front)
        {
            // 座面。左右の土手が腿を挟み、前の縁は膝の裏へ丸く落ちる
            new Cushion
            {
                At = new Vector3(x, top - thick * 0.5f, 0.06f), Size = new Vector3(0.54f, thick, 0.50f),
                Round = 0.040f, Corner = 0.060f, Crown = 0.014f, Pleats = 4, Panel = 0.385f, Sink = 0.009f, Bolster = 0.026f,
                Back = false
            }.Into(seat);

            var lean = Quaternion.Euler(-SeatLean, 0f, 0f);
            var turn = Quaternion.LookRotation(lean * Vector3.up, lean * Vector3.forward);
            var foot = new Vector3(x, top - 0.04f, front);
            const float deep = 0.13f;
            const float tall = 0.60f;
            new Cushion
            {
                At = foot + lean * new Vector3(0f, tall * 0.5f, -deep * 0.5f), Size = new Vector3(0.51f, deep, tall), Turn = turn,
                Round = 0.042f, Corner = 0.095f, Crown = 0.016f, Pleats = 4, Panel = 0.360f, Sink = 0.009f, Bolster = 0.028f,
                Taper = 0.84f
            }.Into(seat);
            // 枕。背もたれより 2.5 cm 後ろに、二本の脚で立つ
            new Cushion
            {
                At = foot + lean * new Vector3(0f, 0.665f, -0.025f - 0.055f), Size = new Vector3(0.27f, 0.110f, 0.145f), Turn = turn,
                Round = 0.046f, Corner = 0.060f, Crown = 0.010f, Taper = 0.92f
            }.Into(seat);
            for (var i = 0; i < 2; i++)
            {
                var at = foot + lean * new Vector3(i == 0 ? -0.07f : 0.07f, tall - 0.030f, -0.075f);
                Turned(steel, at, at + lean * new Vector3(0f, 0.080f, 0f), 6, 0.008f, 0.008f);
            }
            return lean;
        }

        /// <summary>
        /// 荷室の横向きの腰掛け。運転席側は下ろして座れる形、助手席側は畳んで側面へ立ててある。
        /// 荷を積むときに畳む席なので、畳んだままなのが「荷を積んで出てきた」ことの説明になる
        /// </summary>
        static void Bench(Bank seat, Inside inside, Bank steel, Bank body, float side)
        {
            var inward = new Vector3(-side, 0f, 0f);
            if (side > 0f)
            {
                // タイヤハウスの上に載る座面と背
                new Cushion
                {
                    At = new Vector3(0.665f, 1.035f, AxleRearZ), Size = new Vector3(0.980f, 0.115f, 0.380f),
                    Turn = Quaternion.LookRotation(inward, Vector3.up),
                    Round = 0.034f, Corner = 0.045f, Crown = 0.012f, Pleats = 8, Panel = 0.840f, Bolster = 0.012f, Back = false
                }.Into(seat);
                new Cushion
                {
                    At = new Vector3(0.800f, 1.270f, AxleRearZ), Size = new Vector3(0.960f, 0.110f, 0.360f),
                    Turn = Quaternion.LookRotation(Vector3.up, inward),
                    Round = 0.034f, Corner = 0.060f, Crown = 0.012f, Pleats = 8, Panel = 0.820f, Bolster = 0.012f, Back = false
                }.Into(seat);
                // 前の縁の枠と、床へ下ろした脚。座面が宙に浮かない
                steel.Box(new Vector3(0.490f, 0.985f, AxleRearZ), new Vector3(0.045f, 0.045f, 1.000f));
                for (var i = 0; i < 2; i++)
                    steel.Box(new Vector3(0.490f, 0.820f, AxleRearZ + (i == 0 ? -0.400f : 0.400f)),
                        new Vector3(0.036f, 0.290f, 0.036f));
                return;
            }
            // 背。畳んだ座面の上に頭だけ覗く
            new Cushion
            {
                At = new Vector3(-0.800f, 1.330f, AxleRearZ), Size = new Vector3(0.980f, 0.110f, 0.460f),
                Turn = Quaternion.LookRotation(Vector3.up, inward),
                Round = 0.034f, Corner = 0.060f, Crown = 0.012f, Pleats = 8, Panel = 0.840f, Bolster = 0.012f, Back = false
            }.Into(seat);
            // 座面。起こして背へ合わせてあるので、荷室へ向くのは裏の鉄の受け皿。縁から革の丸みがはみ出す
            var up = Quaternion.Euler(0f, 0f, -4f);
            var at = new Vector3(-0.712f, 1.290f, AxleRearZ);
            new Cushion
            {
                At = at, Size = new Vector3(0.940f, 0.090f, 0.400f),
                Turn = Quaternion.LookRotation(up * Vector3.up, up * -inward),
                Round = 0.030f, Corner = 0.050f, Crown = 0.006f
            }.Into(seat);
            body.Box(at + up * new Vector3(0.050f, 0f, 0f), new Vector3(0.018f, 0.330f, 0.860f), up);
            foreach (var z in new[] { -0.215f, 0.215f })
                body.Box(at + up * new Vector3(0.064f, 0f, z), new Vector3(0.016f, 0.290f, 0.060f), up);
            // 蝶番の側の枠。タイヤハウスの天板（0.977）の上に載る
            steel.Box(new Vector3(-0.760f, 1.000f, AxleRearZ), new Vector3(0.080f, 0.050f, 0.980f));
            // 吊り紐。畳んだ席の上を跨いで、前へ垂らす
            for (var i = 0; i < 2; i++)
            {
                var z = AxleRearZ + (i == 0 ? -0.330f : 0.330f);
                Strap(inside.Pad, 0.048f, z, new Vector2(-0.880f, 1.560f), new Vector2(-0.800f, 1.574f), new Vector2(-0.690f, 1.532f),
                    new Vector2(-0.638f, 1.440f), new Vector2(-0.632f, 1.330f), new Vector2(-0.626f, 1.255f));
                steel.Box(new Vector3(-0.628f, 1.300f, z), new Vector3(0.016f, 0.040f, 0.064f));
            }
        }

        /// <summary>
        /// 変速と副変速の把手と手制動。変速機の覆いの上に立つ。
        /// 握りは手のひらに収まる玉で、根は蛇腹のゴム
        /// </summary>
        static void Levers(Inside inside, Bank steel, Bank gap, Bank chrome, Bank print)
        {
            // 覆いの上の受け板。止めねじを四隅に見せる。左の縁は x -0.141 まで（エンディングで助手席を下ろす範囲に掛けない）
            var top = new Face3 { At = new Vector3(0f, 0.932f, 0f), R = Vector3.right, U = Vector3.forward };
            Plate(steel, top, -0.022f, 0.140f, 0.238f, 0.300f, 0.016f, 0.007f, 0.030f);
            foreach (var x in new[] { -0.122f, 0.078f })
                foreach (var z in new[] { 0.014f, 0.266f }) Screw(chrome, top.P(x, z, 0.0155f), Vector3.up);

            Lever(inside.Pad, chrome, gap, new Vector3(0.030f, 0.946f, 0.186f), new Vector3(0.005f, 1.215f, 0.152f), 0.055f, 0.031f);
            // 握りの頭に変速の図
            Badge(print, new Face3 { At = new Vector3(0.0035f, 1.2455f, 0.148f), R = Vector3.right, U = Quaternion.Euler(-16f, 0f, 0f) * Vector3.forward },
                0f, 0f, 0.0165f, 0.0008f, PrintGate, 3f);
            // 副変速。四輪駆動の車にはこれが二本目として付いている
            Lever(inside.Pad, chrome, gap, new Vector3(-0.092f, 0.946f, 0.110f), new Vector3(-0.118f, 1.140f, 0.088f), 0.042f, 0.025f);

            // 手制動。覆いの上を後ろへ寝かせる。握りの先に解く押しボタン
            var lean = Quaternion.Euler(22f, 0f, 0f);
            var brake = new Vector3(0.055f, 1.010f, -0.10f);
            Cable(steel, new[] { brake + lean * new Vector3(0f, 0f, 0.170f), brake + lean * new Vector3(0f, 0f, -0.150f) }, lean * Vector3.up,
                0.011f, 0.015f, 8, 0.7f);
            var grip = new Vector3(0.055f, 1.078f, -0.238f);
            Turned(inside.Pad, grip + lean * new Vector3(0f, 0f, 0.085f), grip + lean * new Vector3(0f, 0f, -0.070f), 10,
                0.016f, 0.020f, 0.0195f, 0.0205f, 0.0215f, 0.020f, 0f);
            Knob(chrome, grip + lean * new Vector3(0f, 0f, -0.064f), lean * Vector3.back, 0.009f, 0.018f, 8);
            // 根元の蛇腹
            Turned(gap, new Vector3(0.055f, 0.932f, 0.045f), new Vector3(0.055f, 0.985f, -0.010f), 10, 0.045f, 0.036f, 0.040f, 0.028f, 0.030f, 0.018f);
        }

        /// <summary>把手ひとつ。蛇腹・棒・握りの玉。foot は覆いの上の根元、head は玉の中心</summary>
        static void Lever(Bank pad, Bank steel, Bank gap, Vector3 foot, Vector3 head, float boot, float knob)
        {
            var up = (head - foot).normalized;
            Turned(gap, foot, foot + up * (boot * 1.25f), 8,
                boot, boot * 0.80f, boot * 0.86f, boot * 0.58f, boot * 0.62f, boot * 0.34f, 0.013f);
            Turned(steel, foot, head, 6, 0.012f, 0.0095f);
            Turned(pad, head - up * knob * 1.05f, head + up * knob, 12,
                knob * 0.45f, knob * 0.86f, knob, knob * 0.92f, knob * 0.62f, 0f);
        }

        /// <summary>
        /// 布を掛けた荷。中の箱の角が布の下で肩になり、裾はひだを作って床へ垂れる。
        ///
        /// 前は一回り大きい箱を被せて、皺の代わりに細い箱を二本差し込んでいた
        /// </summary>
        static void Tarp(Inside inside, Bank steel, Vector3 floor)
        {
            var half = new Vector2(0.300f, 0.320f);
            var turn = Quaternion.Euler(0f, 3f, 0f);
            const int around = 48;
            const float round = 0.050f;
            // 上の面。奥の左に背の高い箱、手前の右に低い荷があり、布が間でたるむ
            System.Func<float, float, float> high = (x, z) =>
            {
                var box = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.15f, -0.02f, x));
                var sag = Mathf.Sin(x * 17f + z * 9f) * Mathf.Sin(z * 13f - x * 6f) * 0.010f;
                return Mathf.Lerp(0.325f, 0.405f, box) + sag;
            };
            // 輪郭の一点と、外を向く向き。四隅は 7 cm で丸める
            System.Func<float, KeyValuePair<Vector2, Vector2>> rim = t =>
            {
                var a = t * Mathf.PI * 2f;
                var c = Mathf.Cos(a);
                var s = Mathf.Sin(a);
                var n = new Vector2(Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 0.35f), Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 0.35f));
                return new KeyValuePair<Vector2, Vector2>(new Vector2(n.x * half.x, n.y * half.y), new Vector2(c, s).normalized);
            };
            var points = new List<Vector3>();
            var uvs = new List<Vector2>();
            // 内から外へ、裾へ向けて輪を並べる（中心からの割合、肩を下りる割合、裾へ下りる割合）
            var rings = new[]
            {
                new Vector3(0f, 0f, 0f), new Vector3(0.45f, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(1f, 0.5f, 0f),
                new Vector3(1f, 1f, 0f), new Vector3(1f, 1f, 0.35f), new Vector3(1f, 1f, 0.72f), new Vector3(1f, 1f, 1f)
            };
            foreach (var ring in rings)
                for (var k = 0; k <= around; k++)
                {
                    // 輪は上から見て右回り。面の表を外へ向ける
                    var t = 1f - k % around / (float)around;
                    var at = rim(t);
                    var inner = new Vector2(at.Key.x * (1f - round / half.x), at.Key.y * (1f - round / half.y));
                    var p = inner * ring.x;
                    var y = high(p.x, p.y);
                    // 肩の丸み
                    var arc = ring.y * Mathf.PI * 0.5f;
                    p += (at.Key - inner) * Mathf.Sin(arc);
                    y -= round * (1f - Mathf.Cos(arc));
                    // 裾のひだ。下へ行くほど外へ開き、深くなる
                    var fold = Mathf.Sin(t * Mathf.PI * 2f * 9f) * 0.6f + Mathf.Sin(t * Mathf.PI * 2f * 14f + 1.3f) * 0.4f;
                    p += at.Value * (ring.z * (0.022f + 0.020f * fold));
                    var hem = 0.012f + 0.030f * Mathf.Max(0f, Mathf.Sin(t * Mathf.PI * 2f * 3f + 0.7f));
                    y = Mathf.Lerp(y, hem, ring.z);
                    points.Add(floor + turn * new Vector3(p.x, y, p.y));
                    // 布を床に広げた形で貼る。側面へ下りたぶんだけ外へ進める
                    var down = round * 1.57f * ring.y + ring.z * 0.33f;
                    uvs.Add((inner * ring.x + at.Value * down) * inside.Canvas.Texel);
                }
            inside.Canvas.Sheet(points.ToArray(), uvs.ToArray(), around + 1);

            // 荷締めの帯。布の上を跨いで、両脇の床の留め具まで下ろす
            var line = new List<Vector2> { new Vector2(-0.350f, 0.030f), new Vector2(-0.332f, 0.180f) };
            line.Add(new Vector2(-half.x - 0.012f, high(-0.25f, 0f) - round));
            line.Add(new Vector2(-half.x + round * 0.3f, high(-0.25f, 0f) + 0.002f));
            for (var i = 0; i <= 4; i++)
            {
                var x = -0.225f + 0.1125f * i;
                line.Add(new Vector2(x, high(x, 0f) + 0.014f));
            }
            line.Add(new Vector2(half.x - round * 0.3f, high(0.25f, 0f) + 0.002f));
            line.Add(new Vector2(half.x + 0.012f, high(0.25f, 0f) - round));
            line.Add(new Vector2(0.332f, 0.160f));
            line.Add(new Vector2(0.350f, 0.030f));
            var way = new Vector2[line.Count];
            for (var i = 0; i < way.Length; i++) way[i] = new Vector2(floor.x + line[i].x, floor.y + line[i].y);
            Strap(inside.Pad, 0.050f, floor.z, way);
            for (var i = 0; i < 2; i++)
                steel.Box(new Vector3(floor.x + (i == 0 ? -0.350f : 0.350f), floor.y + 0.030f, floor.z), new Vector3(0.070f, 0.040f, 0.060f));
            // 締め金。帯の上の一点だけ鉄
            steel.Box(new Vector3(floor.x + 0.165f, floor.y + high(0.165f, 0f) + 0.020f, floor.z), new Vector3(0.080f, 0.022f, 0.066f));
        }

        /// <summary>革の鞄。中身の重さで底が広がり、口の側が細い。畳んだ席の下の床へ寝かせる</summary>
        static void Holdall(Bank trim, Inside inside, Bank steel, Bank gap, Vector3 at)
        {
            var turn = Quaternion.Euler(0f, -8f, 0f);
            new Cushion
            {
                At = at + turn * new Vector3(0f, 0.105f, 0f), Size = new Vector3(0.520f, 0.210f, 0.320f), Turn = turn,
                Round = 0.085f, Corner = 0.075f, Crown = 0.012f, Plain = trim.Texel, Back = false
            }.Into(trim);
            // 口の合わせ目と、胴を巻く帯二本
            gap.Box(at + turn * new Vector3(0f, 0.206f, 0f), new Vector3(0.300f, 0.010f, 0.014f), turn);
            foreach (var x in new[] { -0.135f, 0.135f })
            {
                var way = new List<Vector3>();
                foreach (var p in new[]
                {
                    new Vector2(-0.164f, 0.010f), new Vector2(-0.165f, 0.120f), new Vector2(-0.139f, 0.184f), new Vector2(-0.076f, 0.211f),
                    new Vector2(0.076f, 0.211f), new Vector2(0.139f, 0.184f), new Vector2(0.165f, 0.120f), new Vector2(0.164f, 0.010f)
                })
                    way.Add(at + turn * new Vector3(x, p.y, p.x));
                Ribbon(inside.Pad, way, turn * new Vector3(0.017f, 0f, 0f));
                steel.Box(at + turn * new Vector3(x, 0.150f, 0.164f), new Vector3(0.050f, 0.036f, 0.018f), turn * Quaternion.Euler(-20f, 0f, 0f));
            }
            // 提げ手。口の上へ倒れている
            var hand = new List<Vector3>();
            for (var i = 0; i <= 6; i++)
            {
                var a = Mathf.PI * i / 6f;
                hand.Add(at + turn * new Vector3(-0.135f * Mathf.Cos(a), 0.214f + 0.022f * Mathf.Sin(a), 0.020f + 0.075f * Mathf.Sin(a)));
            }
            for (var i = 0; i + 1 < hand.Count; i++) Turned(inside.Pad, hand[i], hand[i + 1], 5, 0.010f, 0.010f);
        }

        /// <summary>
        /// 荷を締める帯。z の一定の面の中を (x, y) の点に沿って渡す。表は進む向きの左
        /// </summary>
        static void Strap(Bank bank, float wide, float z, params Vector2[] way)
        {
            var path = new List<Vector3>();
            foreach (var p in way) path.Add(new Vector3(p.x, p.y, z));
            Ribbon(bank, path, new Vector3(0f, 0f, -wide * 0.5f));
        }

        /// <summary>点に沿って渡す薄い帯。side は帯の幅の半分（表から見て進む向きの右）</summary>
        static void Ribbon(Bank bank, List<Vector3> way, Vector3 side)
        {
            var points = new Vector3[way.Count * 2];
            var uvs = new Vector2[points.Length];
            var run = 0f;
            for (var i = 0; i < way.Count; i++)
            {
                if (i > 0) run += Vector3.Distance(way[i - 1], way[i]);
                points[i * 2] = way[i] - side;
                points[i * 2 + 1] = way[i] + side;
                uvs[i * 2] = new Vector2(0f, run * bank.Texel);
                uvs[i * 2 + 1] = new Vector2(side.magnitude * 2f * bank.Texel, run * bank.Texel);
            }
            bank.Sheet(points, uvs, 2);
        }

        /// <summary>
        /// 軸のまわりに回した形。棒・玉・蛇腹。radii は from から to までを等しく分けた所の半径で、両端が 0 でなければ口は開いたまま
        /// </summary>
        static void Turned(Bank bank, Vector3 from, Vector3 to, int sides, params float[] radii)
        {
            var axis = to - from;
            var along = axis.normalized;
            var x = Vector3.Cross(along, Mathf.Abs(along.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            var y = Vector3.Cross(along, x);
            var points = new Vector3[radii.Length * (sides + 1)];
            var uvs = new Vector2[points.Length];
            for (var r = 0; r < radii.Length; r++)
                for (var c = 0; c <= sides; c++)
                {
                    var t = r / (float)(radii.Length - 1);
                    var a = -Mathf.PI * 2f * (c % sides) / sides;
                    var k = r * (sides + 1) + c;
                    points[k] = from + axis * t + (x * Mathf.Cos(a) + y * Mathf.Sin(a)) * radii[r];
                    uvs[k] = new Vector2(c / (float)sides * 0.5f, axis.magnitude * t * bank.Texel);
                }
            bank.Sheet(points, uvs, sides + 1);
        }
    }
}
