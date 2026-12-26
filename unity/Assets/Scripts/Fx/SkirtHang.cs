using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 腰から吊るした長いスカートの形を決める計算。体の根から見た値（+y が上、+z が前。単位は m）だけで計算し、シーンには触らない。
    ///
    /// 布は、腰の輪から <see cref="Around"/> の向きへ下ろした帯の並びとみなす。帯は腰・腿の付け根・膝・裾の <see cref="Down"/> 段で、段の中はまっすぐ。
    /// どの帯も重さで真下へ下がり、腿や膝や足が外へ押した所だけ、押した点まで斜めに張る。
    /// 脚のボーンに付けた布は脚と一緒に折れて、腰から裾までが管のように曲がる。張った布は、腰から膝の先まで折れずに一本の線になる。
    ///
    /// 裾の回りの長さは変わらないので、前後へ大きく張った分だけ脇を狭める。脚が離れた後は、少し遅れて下がる。
    ///
    /// 腿が前へ上がると（椅子に掛けると）、真下へ下ろす形では膝の前で布が大きく張り出し、尻の後ろへ垂れる。
    /// その時は、二本の腿をまとめて包んで膝から下だけを垂らす形（<see cref="Lap"/>）へ、腿の角に合わせて移す
    /// </summary>
    public sealed class SkirtHang
    {
        /// <summary>腰まわりの帯の数と、上下の段の数</summary>
        public const int Around = 16, Down = 3;
        /// <summary>押す点が、段の付け根からこれより下にある時だけ、その段を押す。m</summary>
        const float Below = 0.02f;
        /// <summary>帯の先からこれだけ離れた点までは押す。m</summary>
        const float Beyond = 0.04f;
        /// <summary>脇を狭める下限。元の広がりへの割合</summary>
        const float Narrowest = 0.3f;
        /// <summary>隣の帯との差に合わせて、帯を横へ寄せる割合。押された所の両脇が、押した点へ向かって引かれる</summary>
        const float Pull = 0.7f;
        /// <summary>脚が離れた後、一こまで元の角へ戻る割合。上の段から順</summary>
        static readonly float[] Back = { 0.7f, 0.6f, 0.5f };
        /// <summary>戻りの残りがこれより小さければ、戻し終える。ラジアン</summary>
        const float Settled = 0.004f;

        /// <summary>帯の節。[段, 向き]。0 段目が腰、最後が裾</summary>
        public readonly Vector3[,] nodes = new Vector3[Down + 1, Around];
        /// <summary>帯の外向き。[段, 向き]。立っている間はどの段も水平で、腿に載せると載った段だけが上を向く</summary>
        public readonly Vector3[,] outward = new Vector3[Down, Around];
        /// <summary>元の丈への割合。[段, 向き]。裾が床に着く分だけ縮め、膝に載せる間は節と節の間に合わせる</summary>
        public readonly float[,] squeeze = new float[Down, Around];
        /// <summary>脇の広がりの、元への割合</summary>
        public float Spread { get; private set; }
        /// <summary>遅れて下がる途中か</summary>
        public bool Falling { get; private set; }

        /// <summary>腰の輪での、帯の外向き。水平</summary>
        readonly Vector3[] facing = new Vector3[Around];
        readonly float[,] length = new float[Down, Around];
        /// <summary>何にも押されない時の、真下からの角。ラジアン</summary>
        readonly float[,] flare = new float[Down, Around];
        /// <summary>足の点までの、段ごとの残りの丈</summary>
        readonly float[,] rest = new float[Down, Around];
        readonly float hem;

        readonly float[,] angle = new float[Down, Around], was = new float[Down, Around];
        readonly float[,] far = new float[Down + 1, Around], deep = new float[Down + 1, Around];
        float[,] push = new float[Around, 0], fall = new float[Around, 0];

        /// <summary>
        /// 何もしない時の形から作る。height は節の高さ（腰から裾へ）、radius は節の、腰の中心からの隔たり [段, 向き]。
        /// 腰から腿の付け根までは体の丸みに沿っているので、広がりは持たせない（体の点を <see cref="Solve"/> で押させる）
        /// </summary>
        public SkirtHang(float[] height, float[,] radius)
        {
            for (var i = 0; i < Around; i++)
            {
                for (var g = 0; g < Down; g++)
                {
                    var wide = radius[g + 1, i] - radius[g, i];
                    var tall = height[g] - height[g + 1];
                    length[g, i] = Mathf.Sqrt(wide * wide + tall * tall);
                    flare[g, i] = g == 0 ? 0f : Mathf.Atan2(wide, tall);
                }
                for (var g = Down - 1; g >= 0; g--) rest[g, i] = length[g, i] + (g + 1 < Down ? rest[g + 1, i] : 0f);
                hem += radius[Down, i] / Around;
            }
        }

        /// <summary>帯の向き。体の前（+z）から +x へ回る</summary>
        public static Vector3 Way(int i)
        {
            var a = i * 2f * Mathf.PI / Around;
            return new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
        }

        /// <summary>
        /// 腰の輪 waist（帯ごとの点）から下ろし、points を避けて張る。pads は点の太さ、floor は裾を着かせない高さ。
        /// ticks は前から進んだこま数で、0 なら遅れを持たずに置く
        /// </summary>
        public void Solve(Vector3[] waist, Vector3[] points, float[] pads, int count, float floor, int ticks)
        {
            var center = Vector3.zero;
            for (var i = 0; i < Around; i++) center += waist[i] / Around;
            if (push.GetLength(1) < count)
            {
                push = new float[Around, count];
                fall = new float[Around, count];
            }
            for (var i = 0; i < Around; i++)
            {
                var d = waist[i] - center;
                d.y = 0f;
                d = d.sqrMagnitude > 1e-8f ? d.normalized : Way(i);
                facing[i] = d;
                far[0, i] = Vector3.Dot(waist[i] - center, d);
                deep[0, i] = 0f;
                for (var j = 0; j < count; j++)
                {
                    push[i, j] = Vector3.Dot(points[j] - center, d) + pads[j];
                    fall[i, j] = waist[i].y - points[j].y;
                }
            }

            // 前後へ張った分だけ脇を狭める。狭めると張る所も変わるので、何度か繰り返す
            Spread = 1f;
            for (var pass = 0; pass < 4; pass++)
            {
                Drape(count, 0);
                var mean = 0f;
                for (var i = 0; i < Around; i++) mean += far[Down, i] / Around;
                var over = mean / hem - 1.03f;
                if (over > 0f) Spread = Mathf.Max(Narrowest, Spread - over * 1.8f);
            }
            Falling = false;
            Drape(count, ticks);
            for (var g = 0; g < Down; g++)
                for (var i = 0; i < Around; i++) was[g, i] = angle[g, i];

            for (var i = 0; i < Around; i++)
            {
                nodes[0, i] = waist[i];
                for (var g = 0; g < Down; g++) outward[g, i] = facing[i];
            }
            for (var g = 1; g <= Down; g++)
                for (var i = 0; i < Around; i++)
                {
                    var side = Vector3.Cross(Vector3.up, facing[i]) * ((Slope(g, i) - Slope(0, i)) * Pull);
                    var at = center + facing[i] * far[g, i] + side;
                    at.y = waist[i].y - deep[g, i];
                    // 横へ寄せた分も含めて、布の丈は変えない
                    var from = nodes[g - 1, i];
                    nodes[g, i] = from + (at - from).normalized * length[g - 1, i];
                }
            for (var i = 0; i < Around; i++)
            {
                var low = nodes[Down, i].y;
                var by = low >= floor || waist[i].y <= floor ? 1f : (waist[i].y - floor) / (waist[i].y - low);
                for (var g = 0; g < Down; g++) squeeze[g, i] = by;
                if (by >= 1f) continue;
                for (var g = 1; g <= Down; g++) nodes[g, i] = waist[i] + (nodes[g, i] - waist[i]) * by;
            }
        }

        /// <summary>膝に載せる形へ移り始める腿の角と、移りきる角。真下から前への度</summary>
        const float LapFrom = 28f, LapTo = 68f;
        /// <summary>腿の付け根の真ん中から、脇・前（腹と腿の間の折れ目）・後ろ（座面）の布まで。m</summary>
        const float HipSide = 0.195f, HipFront = 0.115f, HipBack = 0.125f;
        /// <summary>膝の外側から脇の布まで、膝の真ん中から前の上・裏の布まで。m</summary>
        const float KneeSide = 0.075f, KneeFront = 0.105f, KneeBack = 0.085f;
        /// <summary>膝から垂れる布の、外への開き。ラジアン</summary>
        const float LapFlare = 0.10f;

        /// <summary>
        /// <see cref="Solve"/> の後に呼ぶ。腿が前へ上がっている分だけ、布を腿の上に載せて膝から垂らした形へ移す。
        /// 左右の腿の付け根と膝、垂れる布を押す脛の点（points の first 番から）を、体の根から見た値で渡す。戻り値は移した割合
        /// </summary>
        public float Lap(Vector3 hipL, Vector3 hipR, Vector3 kneeL, Vector3 kneeR, Vector3[] points, float[] pads, int first, int count, float floor)
        {
            Vector3 hip = (hipL + hipR) * 0.5f, knee = (kneeL + kneeR) * 0.5f;
            var along = (knee - hip).normalized;
            var share = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(LapFrom, LapTo, Mathf.Atan2(along.z, -along.y) * Mathf.Rad2Deg));
            if (share <= 0f) return 0f;
            var right = hipR - hipL;
            right.y = 0f;
            right = right.x < 0f ? -right.normalized : right.normalized;
            var ahead = Vector3.Cross(right, Vector3.up);
            // 腿の上の面の向き。前へまっすぐ上げた腿では真上になる
            var top = Vector3.Cross(along, right).normalized;
            var fold = (ahead + top).normalized;
            var spread = Mathf.Abs(Vector3.Dot(kneeR - kneeL, right)) * 0.5f + KneeSide;
            for (var i = 0; i < Around; i++)
            {
                var a = i * 2f * Mathf.PI / Around;
                float sin = Mathf.Sin(a), cos = Mathf.Cos(a);
                var on = hip + right * (sin * HipSide) + fold * (cos * (cos > 0f ? HipFront : HipBack));
                var over = knee + right * (sin * spread) + fold * (cos * (cos > 0f ? KneeFront : KneeBack));
                var way = right * sin + ahead * cos;
                // 膝から下は真下へ垂らし、脛と足が押す分だけ外へ開く
                var lean = LapFlare;
                var reach = length[2, i] + Beyond;
                for (var j = first; j < count; j++)
                {
                    var down = over.y - points[j].y;
                    if (down <= Below) continue;
                    var wide = Vector3.Dot(points[j] - over, way) + pads[j];
                    // 帯の脇に外れた点は押さない
                    if (wide * wide + down * down > reach * reach) continue;
                    lean = Mathf.Max(lean, Mathf.Atan2(wide, down));
                }
                var hang = over + (way * Mathf.Sin(lean) + Vector3.down * Mathf.Cos(lean)) * length[2, i];
                if (hang.y < floor) hang = Vector3.Lerp(over, hang, (over.y - floor) / (over.y - hang.y));
                nodes[1, i] = Vector3.Lerp(nodes[1, i], on, share);
                nodes[2, i] = Vector3.Lerp(nodes[2, i], over, share);
                nodes[3, i] = Vector3.Lerp(nodes[3, i], hang, share);
                outward[1, i] = Vector3.Slerp(facing[i], right * sin + top * cos, share);
                outward[2, i] = Vector3.Slerp(facing[i], way, share);
                for (var g = 0; g < Down; g++) squeeze[g, i] = Vector3.Distance(nodes[g, i], nodes[g + 1, i]) / length[g, i];
            }
            return share;
        }

        /// <summary>隔たりの、向きに沿った変わり方。ラジアンあたり</summary>
        float Slope(int g, int i)
        {
            return (far[g, (i + 1) % Around] - far[g, (i + Around - 1) % Around]) / (4f * Mathf.PI / Around);
        }

        /// <summary>段ごとに、広がりの角と、押す点へ張る角の大きい方を取る。ticks が正なら、前の角から遅れて戻る</summary>
        void Drape(int count, int ticks)
        {
            for (var g = 0; g < Down; g++)
                for (var i = 0; i < Around; i++)
                {
                    var need = -Mathf.PI;
                    var reach = rest[g, i] + Beyond;
                    for (var j = 0; j < count; j++)
                    {
                        var down = fall[i, j] - deep[g, i];
                        if (down <= Below) continue;
                        var wide = push[i, j] - far[g, i];
                        if (wide * wide + down * down > reach * reach) continue;
                        need = Mathf.Max(need, Mathf.Atan2(wide, down));
                    }
                    var a = Mathf.Max(flare[g, i] * Spread, need);
                    if (ticks > 0 && a < was[g, i] - Settled)
                    {
                        a = Mathf.Max(need, Mathf.Lerp(a, was[g, i], Mathf.Pow(1f - Back[g], ticks)));
                        Falling = true;
                    }
                    angle[g, i] = a;
                    far[g + 1, i] = far[g, i] + length[g, i] * Mathf.Sin(a);
                    deep[g + 1, i] = deep[g, i] + length[g, i] * Mathf.Cos(a);
                }
        }
    }
}
