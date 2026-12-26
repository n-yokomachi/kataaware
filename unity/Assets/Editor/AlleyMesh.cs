using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 面を溜めて 1 枚の mesh に焼く入れ物。素材ごとに 1 つ持つ。
    /// 箱を並べるだけだと絵が伸びてしまうので、ここで実寸に合わせた uv を振る。
    /// 立方体を並べる作りから、通りを 1 枚の皮として張る作りへ移すためのもの
    /// </summary>
    public sealed class Bank
    {
        readonly List<Vector3> verts = new List<Vector3>();
        readonly List<Vector2> uvs = new List<Vector2>();
        readonly List<Vector2> roots = new List<Vector2>();
        readonly List<Vector3> norms = new List<Vector3>();
        readonly List<int> tris = new List<int>();

        /// <summary>1 メートルあたり絵を何回繰り返すか</summary>
        public float Texel = 0.5f;

        /// <summary>
        /// 根からの高さを uv1 に持たせる。麦だけが立てる。
        ///
        /// 地面が起伏すると、頂点の y だけでは根からの高さが分からない。丘の上の株は
        /// y が丸ごと持ち上がるので、y を高さとして読むシェーダーは株ぜんたいを
        /// 穂先として扱い、撓むかわりに横へ滑る。
        /// 立てているあいだ、uv1 には (根からの高さ。m, 株の背に対する割合) が入る
        /// </summary>
        public bool Rooted;
        /// <summary>根の高さ。Rooted のあいだ、置く物ごとに書き換える</summary>
        public float RootY;
        /// <summary>その物の背。割合を出すのに使う。0 以下なら割合は 0</summary>
        public float RootHigh = 1f;
        /// <summary>
        /// 根の値を決め打ちする。値があれば、Rooted のあいだ uv1 にこれをそのまま入れる。
        /// 村の庭のアーチの弧に並べる帯の札のように、揺らさず根元の陰りも付けない札に (0, 1) を使う
        /// </summary>
        public Vector2? RootFixed;
        /// <summary>
        /// 吊り下がる物。根（RootY）を上の吊る所に取り、そこから下への隔たりを根からの高さとして uv1 に入れる。
        /// 揺れは吊る所で 0、先ほど大きくなる（村の庭のトンネルの藤の花房）
        /// </summary>
        public bool Hanging;

        /// <summary>
        /// 札の法線を上へ倒す割合。麦だけが使う。
        ///
        /// 札は面が立っているので、そのままの法線では上を向く成分が無い。
        /// 低い朝日は立った穂の横面にも天にも当たるので、真横を向いた法線で塗ると
        /// 畑が板を並べたように平らに沈む。1.0 なら上と横が半々になる
        /// </summary>
        public float CardLift = 1f;

        public int Count { get { return tris.Count / 3; } }

        /// <summary>
        /// 頂点カラーを持たせる。立てているあいだ、溜める頂点に <see cref="Paint"/>（リニア）を付ける。店の中（<see cref="ShopInside"/>）だけが使う。
        /// 明るさは <see cref="Bake"/> で焼き込む。書き出しは 2 で割った値の平方根なので、シェーダーが二乗して戻す
        /// </summary>
        public bool Painted;
        public Color Paint = Color.white;
        readonly List<Color> paints = new List<Color>();

        /// <summary>今までに溜めた頂点の数。<see cref="Bake"/> の始まりを覚えるのに使う</summary>
        public int Mark { get { return verts.Count; } }

        /// <summary>from 番目から後の頂点の色を、場所と面の向きから決め直す。頂点を共有する面（人の形）は向きをならす</summary>
        public void Bake(int from, System.Func<Vector3, Vector3, Color, Color> shade)
        {
            var facing = new Vector3[verts.Count - from];
            for (var i = tris.Count - 3; i >= 0 && tris[i] >= from; i -= 3)
            {
                var n = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
                for (var k = 0; k < 3; k++) facing[tris[i + k] - from] += n;
            }
            for (var i = 0; i < facing.Length; i++) paints[from + i] = shade(verts[from + i], facing[i].normalized, paints[from + i]);
        }

        /// <summary>出来ている形を写す。頂点は共有したまま。colour は頂点の場所（写した後）から色を返す</summary>
        public void Shape(Vector3[] v, Vector2[] uv, int[] t, System.Func<Vector3, Vector3> place, System.Func<Vector3, Color> colour)
        {
            var from = verts.Count;
            for (var i = 0; i < v.Length; i++)
            {
                Paint = colour(v[i]);
                verts.Add(place(v[i]));
                uvs.Add(uv[i]);
                Root(v[i]);
            }
            foreach (var i in t) tris.Add(from + i);
        }

        static Color32 Packed(Color c)
        {
            return new Color(Mathf.Sqrt(Mathf.Clamp01(c.r * 0.5f)), Mathf.Sqrt(Mathf.Clamp01(c.g * 0.5f)), Mathf.Sqrt(Mathf.Clamp01(c.b * 0.5f)), c.a);
        }

        /// <summary>
        /// ほかの入れ物の面をすべて写す。uv は一点に揃える。
        /// 一色の升を引くマテリアル一つに、素材ごとに分けて作った形をまとめる時に使う
        /// </summary>
        public void Absorb(Bank other, Vector2 uv)
        {
            var from = verts.Count;
            foreach (var v in other.verts)
            {
                verts.Add(v);
                uvs.Add(uv);
                Root(v);
            }
            foreach (var i in other.tris) tris.Add(from + i);
        }

        /// <summary>
        /// 4 隅で面を 1 枚。a→b→c→d は表から見て左回り。
        /// uv は a を原点に、ab を横、ad を縦として実寸から振る
        /// </summary>
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uOffset = 0f, float vOffset = 0f)
        {
            var i = verts.Count;
            var wide = Vector3.Distance(a, b) * Texel;
            var high = Vector3.Distance(a, d) * Texel;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(uOffset, vOffset));
            uvs.Add(new Vector2(uOffset + wide, vOffset));
            uvs.Add(new Vector2(uOffset + wide, vOffset + high));
            uvs.Add(new Vector2(uOffset, vOffset + high));
            Root(a); Root(b); Root(c); Root(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>
        /// 四隅で面を 1 枚。uv は呼ぶ側が渡す。
        ///
        /// Quad は隅どうしの距離から uv を振るので、起伏のある面を升目に割ると、
        /// 斜面のぶんだけ uv が伸びて、隣の升と継ぎ目でずれる。
        /// 地面のように升を並べて張る面はこちらを使う
        /// </summary>
        public void Patch(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
            Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
        {
            var i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
            Root(a); Root(b); Root(c); Root(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>
        /// 頂点を共有する格子の面。丸みや膨らみのある物（<see cref="Cushion"/>）に使う。
        ///
        /// Quad と Patch は面ごとに頂点を持つので、法線が面ごとに割れて角が立つ。
        /// こちらは隣の面と頂点を分け合うので、法線の計算（RecalculateNormals）で面がつながって見える。
        /// points は横に wide 個ずつ、横を +X、行の進む向きを +Z に取った時に上が表になる
        /// </summary>
        public void Sheet(Vector3[] points, Vector2[] uv, int wide)
        {
            var i = verts.Count;
            for (var k = 0; k < points.Length; k++)
            {
                verts.Add(points[k]);
                uvs.Add(uv[k]);
                Root(points[k]);
            }
            var rows = points.Length / wide;
            for (var r = 0; r + 1 < rows; r++)
                for (var c = 0; c + 1 < wide; c++)
                {
                    var d = r * wide + c;
                    var a = d + wide;
                    Corner(i, points, a, a + 1, d + 1);
                    Corner(i, points, a, d + 1, d);
                }
        }

        /// <summary>
        /// 別の入れ物の面を丸ごと写す。uv を渡すと、全部の頂点の uv をその一点にする
        /// （色見本の絵の升を指して、素材ごとに分けて作った形を一色ずつ同じ mesh へまとめる時に使う）
        /// </summary>
        public void Pour(Bank from, Vector2? uv = null)
        {
            var i = verts.Count;
            for (var k = 0; k < from.verts.Count; k++)
            {
                verts.Add(from.verts[k]);
                uvs.Add(uv ?? from.uvs[k]);
                Root(from.verts[k]);
            }
            foreach (var t in from.tris) tris.Add(i + t);
        }

        /// <summary>面積の無いポリゴンは張らない。丸めた隅で頂点が重なる所に出る</summary>
        void Corner(int i, Vector3[] p, int a, int b, int c)
        {
            if (Vector3.Cross(p[b] - p[a], p[c] - p[a]).sqrMagnitude < 1e-14f) return;
            tris.Add(i + a); tris.Add(i + b); tris.Add(i + c);
        }

        /// <summary>
        /// 立てた札 1 枚。α で形を抜く絵を貼って、麦のように透けて見える株にする。
        ///
        /// **箱では麦にならない。** 絵をどれだけ描き込んでも輪郭は箱のままで、
        /// 天面が平らに切れ、株のあいだが覗けない。形を絵の α に持たせれば、
        /// 穂先の凸凹も株の隙間も絵の側が持つ。三角も箱の 12 枚から 2 枚へ減る。
        ///
        /// root は札の下辺の中、across は下辺の半分、up は札の丈。
        /// 横の uv は実寸から Texel で繰り返し、uOffset だけずらす。ずらさないと、
        /// 並べた札がどれも同じ株の並びになって、畑が反復模様に見える。
        /// 縦の uv は必ず 0→1。絵が根から穂先までを 1 枚に収めているので、
        /// 札の丈が違っても根が下端、穂先が上端に来る
        /// </summary>
        public void Card(Vector3 root, Vector3 across, Vector3 up, float uOffset)
        {
            var a = root - across;
            var b = root + across;
            var c = b + up;
            var d = a + up;
            var wide = across.magnitude * 2f * Texel;
            var face = Vector3.Cross(across, up);
            if (face.sqrMagnitude < 1e-12f) return;
            var n = (face.normalized + Vector3.up * CardLift).normalized;
            var i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(uOffset, 0f));
            uvs.Add(new Vector2(uOffset + wide, 0f));
            uvs.Add(new Vector2(uOffset + wide, 1f));
            uvs.Add(new Vector2(uOffset, 1f));
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            Root(a); Root(b); Root(c); Root(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>
        /// 立てた札 1 枚に、アトラスの升を一つ貼る。村の庭の花と葉の札（BuildVillagePlants.cs）が使う。
        ///
        /// <see cref="Card"/> と同じく root は下辺の中、across は下辺の半分、up は札の丈で、
        /// 法線は面の向きを <see cref="CardLift"/> だけ上へ倒す。uv は横に繰り返さず、
        /// <paramref name="uvMin"/>（左下）から <paramref name="uvMax"/>（右上）までをそのまま貼る
        /// </summary>
        public void AtlasCard(Vector3 root, Vector3 across, Vector3 up, Vector2 uvMin, Vector2 uvMax)
        {
            var a = root - across;
            var b = root + across;
            var c = b + up;
            var d = a + up;
            var face = Vector3.Cross(across, up);
            if (face.sqrMagnitude < 1e-12f) return;
            var n = (face.normalized + Vector3.up * CardLift).normalized;
            var i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(new Vector2(uvMin.x, uvMin.y));
            uvs.Add(new Vector2(uvMax.x, uvMin.y));
            uvs.Add(new Vector2(uvMax.x, uvMax.y));
            uvs.Add(new Vector2(uvMin.x, uvMax.y));
            norms.Add(n); norms.Add(n); norms.Add(n); norms.Add(n);
            Root(a); Root(b); Root(c); Root(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>
        /// 四隅の法線とアトラスの升を渡して張る面。a が升の左下、c が右上。
        /// 丸い幹や葉の塊のように、隣の面と法線をつなげたい物に使う。<see cref="Card"/> と同じく法線を持つので、
        /// 法線を渡さない面（<see cref="Quad"/> など）と同じ入れ物に混ぜない
        /// </summary>
        public void Skin(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 na, Vector3 nb, Vector3 nc, Vector3 nd, Vector2 uvMin, Vector2 uvMax)
        {
            var i = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
            uvs.Add(uvMin);
            uvs.Add(new Vector2(uvMax.x, uvMin.y));
            uvs.Add(uvMax);
            uvs.Add(new Vector2(uvMin.x, uvMax.y));
            norms.Add(na); norms.Add(nb); norms.Add(nc); norms.Add(nd);
            Root(a); Root(b); Root(c); Root(d);
            tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            tris.Add(i); tris.Add(i + 2); tris.Add(i + 3);
        }

        /// <summary>溜めた面を by だけずらして into へ写す（車輪のように同じ形を並べる物）</summary>
        public void CopyTo(Bank into, Vector3 by)
        {
            var start = into.verts.Count;
            for (var i = 0; i < verts.Count; i++)
            {
                into.verts.Add(verts[i] + by);
                into.uvs.Add(uvs[i]);
                into.Root(verts[i] + by);
            }
            for (var i = 0; i < tris.Count; i++) into.tris.Add(start + tris[i]);
        }

        void Root(Vector3 v)
        {
            if (Painted) paints.Add(Paint);
            if (!Rooted) return;
            if (RootFixed.HasValue)
            {
                roots.Add(RootFixed.Value);
                return;
            }
            var up = Hanging ? RootY - v.y : v.y - RootY;
            roots.Add(new Vector2(up, RootHigh > 0f ? Mathf.Clamp01(up / RootHigh) : 0f));
        }

        /// <summary>
        /// x が一定の面。sign が 1 なら法線は +X。
        /// z を横、y を縦に取るので、壁の絵はまっすぐ立つ
        /// </summary>
        public void FaceX(float x, float z0, float z1, float y0, float y1, int sign)
        {
            if (z1 <= z0 || y1 <= y0) return;
            if (sign > 0)
                Quad(new Vector3(x, y0, z1), new Vector3(x, y0, z0), new Vector3(x, y1, z0), new Vector3(x, y1, z1),
                    z1 * Texel, y0 * Texel);
            else
                Quad(new Vector3(x, y0, z0), new Vector3(x, y0, z1), new Vector3(x, y1, z1), new Vector3(x, y1, z0),
                    z0 * Texel, y0 * Texel);
        }

        /// <summary>z が一定の面。sign が 1 なら法線は +Z</summary>
        public void FaceZ(float z, float x0, float x1, float y0, float y1, int sign)
        {
            if (x1 <= x0 || y1 <= y0) return;
            if (sign > 0)
                Quad(new Vector3(x0, y0, z), new Vector3(x1, y0, z), new Vector3(x1, y1, z), new Vector3(x0, y1, z),
                    x0 * Texel, y0 * Texel);
            else
                Quad(new Vector3(x1, y0, z), new Vector3(x0, y0, z), new Vector3(x0, y1, z), new Vector3(x1, y1, z),
                    x1 * Texel, y0 * Texel);
        }

        /// <summary>y が一定の面。sign が 1 なら法線は +Y（上を向く）</summary>
        public void FaceY(float y, float x0, float x1, float z0, float z1, int sign)
        {
            if (x1 <= x0 || z1 <= z0) return;
            if (sign > 0)
                Quad(new Vector3(x0, y, z1), new Vector3(x1, y, z1), new Vector3(x1, y, z0), new Vector3(x0, y, z0),
                    x0 * Texel, z1 * Texel);
            else
                Quad(new Vector3(x0, y, z0), new Vector3(x1, y, z0), new Vector3(x1, y, z1), new Vector3(x0, y, z1),
                    x0 * Texel, z0 * Texel);
        }

        /// <summary>
        /// 水平に寝かせた多角形。中心と縁の点から扇に張る。
        /// 四角を並べると床に黒い四角が乗っているようにしか見えないので、
        /// 水たまりのような自然な輪郭はこれで作る。縁は上から見て左回りに渡す
        /// </summary>
        public void FanY(Vector3 centre, Vector2[] rim)
        {
            if (rim == null || rim.Length < 3) return;
            var c = verts.Count;
            verts.Add(centre);
            uvs.Add(new Vector2(centre.x * Texel, centre.z * Texel));
            for (var i = 0; i < rim.Length; i++)
            {
                verts.Add(new Vector3(rim[i].x, centre.y, rim[i].y));
                uvs.Add(new Vector2(rim[i].x * Texel, rim[i].y * Texel));
            }
            for (var i = 0; i < rim.Length; i++)
            {
                var a = c + 1 + i;
                var b = c + 1 + (i + 1) % rim.Length;
                // 上を向かせる。FaceY と同じく、上から見て右回りが表
                tris.Add(c); tris.Add(b); tris.Add(a);
            }
        }

        /// <summary>箱ひとつ。6 面とも外を向く</summary>
        public void Box(Vector3 centre, Vector3 size)
        {
            var h = size * 0.5f;
            var x0 = centre.x - h.x; var x1 = centre.x + h.x;
            var y0 = centre.y - h.y; var y1 = centre.y + h.y;
            var z0 = centre.z - h.z; var z1 = centre.z + h.z;
            FaceX(x1, z0, z1, y0, y1, 1);
            FaceX(x0, z0, z1, y0, y1, -1);
            FaceZ(z1, x0, x1, y0, y1, 1);
            FaceZ(z0, x0, x1, y0, y1, -1);
            FaceY(y1, x0, x1, z0, z1, 1);
            FaceY(y0, x0, x1, z0, z1, -1);
        }

        /// <summary>向きを持つ箱。手足を曲げて置いたり、転がった物を散らすのに使う</summary>
        public void Box(Vector3 centre, Vector3 size, Quaternion rot)
        {
            var h = size * 0.5f;
            System.Func<float, float, float, Vector3> c = (sx, sy, sz) =>
                centre + rot * new Vector3(h.x * sx, h.y * sy, h.z * sz);
            Quad(c(1, -1, 1), c(1, -1, -1), c(1, 1, -1), c(1, 1, 1));
            Quad(c(-1, -1, -1), c(-1, -1, 1), c(-1, 1, 1), c(-1, 1, -1));
            Quad(c(-1, 1, 1), c(1, 1, 1), c(1, 1, -1), c(-1, 1, -1));
            Quad(c(-1, -1, -1), c(1, -1, -1), c(1, -1, 1), c(-1, -1, 1));
            Quad(c(-1, -1, 1), c(1, -1, 1), c(1, 1, 1), c(-1, 1, 1));
            Quad(c(1, -1, -1), c(-1, -1, -1), c(-1, 1, -1), c(1, 1, -1));
        }

        /// <summary>
        /// 底を張らない向きを持つ箱。地面や塀の頭に載せて底の見えない物（生け垣の箱と頭の凸凹、塀の笠石）に使う。
        /// 面の並びは <see cref="Box(Vector3, Vector3, Quaternion)"/> から底（-y）の一枚を抜いたもの
        /// </summary>
        public void BoxOpenBottom(Vector3 centre, Vector3 size, Quaternion rot)
        {
            var h = size * 0.5f;
            System.Func<float, float, float, Vector3> c = (sx, sy, sz) =>
                centre + rot * new Vector3(h.x * sx, h.y * sy, h.z * sz);
            Quad(c(1, -1, 1), c(1, -1, -1), c(1, 1, -1), c(1, 1, 1));
            Quad(c(-1, -1, -1), c(-1, -1, 1), c(-1, 1, 1), c(-1, 1, -1));
            Quad(c(-1, 1, 1), c(1, 1, 1), c(1, 1, -1), c(-1, 1, -1));
            Quad(c(-1, -1, 1), c(1, -1, 1), c(1, 1, 1), c(-1, 1, 1));
            Quad(c(1, -1, -1), c(-1, -1, -1), c(-1, 1, -1), c(1, 1, -1));
        }

        /// <summary>
        /// 穴の空いた壁。x が一定の面に、窓の抜けを避けて桟と欄間を張る。
        /// holes は (z0, z1, y0, y1) の並び
        /// </summary>
        public void FaceXHoles(float x, float z0, float z1, float y0, float y1, int sign, List<Vector4> holes)
        {
            if (holes == null || holes.Count == 0) { FaceX(x, z0, z1, y0, y1, sign); return; }
            // 高さを穴の上下で帯に割り、帯ごとに横を切る
            var lines = new List<float> { y0, y1 };
            foreach (var hole in holes)
            {
                if (hole.z > y0 && hole.z < y1) lines.Add(hole.z);
                if (hole.w > y0 && hole.w < y1) lines.Add(hole.w);
            }
            lines.Sort();
            for (var i = 0; i + 1 < lines.Count; i++)
            {
                var a = lines[i]; var b = lines[i + 1];
                if (b - a < 1e-4f) continue;
                var mid = (a + b) * 0.5f;
                var cuts = new List<float> { z0, z1 };
                foreach (var hole in holes)
                {
                    if (mid <= hole.z || mid >= hole.w) continue;
                    if (hole.x > z0 && hole.x < z1) cuts.Add(hole.x);
                    if (hole.y > z0 && hole.y < z1) cuts.Add(hole.y);
                }
                cuts.Sort();
                for (var j = 0; j + 1 < cuts.Count; j++)
                {
                    var c = cuts[j]; var d = cuts[j + 1];
                    if (d - c < 1e-4f) continue;
                    var cz = (c + d) * 0.5f;
                    var inside = false;
                    foreach (var hole in holes)
                    {
                        if (cz > hole.x && cz < hole.y && mid > hole.z && mid < hole.w) { inside = true; break; }
                    }
                    if (!inside) FaceX(x, c, d, a, b, sign);
                }
            }
        }

        /// <summary>
        /// 穴の空いた壁の、z が一定の面。FaceXHoles と同じ考えで、
        /// holes は (x0, x1, y0, y1) の並び
        /// </summary>
        public void FaceZHoles(float z, float x0, float x1, float y0, float y1, int sign, List<Vector4> holes)
        {
            if (holes == null || holes.Count == 0) { FaceZ(z, x0, x1, y0, y1, sign); return; }
            var lines = new List<float> { y0, y1 };
            foreach (var hole in holes)
            {
                if (hole.z > y0 && hole.z < y1) lines.Add(hole.z);
                if (hole.w > y0 && hole.w < y1) lines.Add(hole.w);
            }
            lines.Sort();
            for (var i = 0; i + 1 < lines.Count; i++)
            {
                var a = lines[i]; var b = lines[i + 1];
                if (b - a < 1e-4f) continue;
                var mid = (a + b) * 0.5f;
                var cuts = new List<float> { x0, x1 };
                foreach (var hole in holes)
                {
                    if (mid <= hole.z || mid >= hole.w) continue;
                    if (hole.x > x0 && hole.x < x1) cuts.Add(hole.x);
                    if (hole.y > x0 && hole.y < x1) cuts.Add(hole.y);
                }
                cuts.Sort();
                for (var j = 0; j + 1 < cuts.Count; j++)
                {
                    var c = cuts[j]; var d = cuts[j + 1];
                    if (d - c < 1e-4f) continue;
                    var cx = (c + d) * 0.5f;
                    var inside = false;
                    foreach (var hole in holes)
                    {
                        if (cx > hole.x && cx < hole.y && mid > hole.z && mid < hole.w) { inside = true; break; }
                    }
                    if (!inside) FaceZ(z, c, d, a, b, sign);
                }
            }
        }

        /// <summary>
        /// uv を、面の置かれた座標（m）から振り直す。繰り返しの絵を貼る面だけ、焼く前に呼ぶ。
        ///
        /// <see cref="Quad"/> は面ごとに隅から振るので、窓を抜いて割った壁では、割った面ごとに絵が始まり直して
        /// 煉瓦の段が食い違う。座標から振れば、同じ向きの面はどこで割っても絵がつながる。
        /// 床と天井は (x, z)、壁は (水平, 高さ)。傾いた面は一番近い向きで見る。<see cref="Texel"/> は掛けないので、
        /// 1 枚が覆う大きさはマテリアルの Tiling で決める。
        ///
        /// 書き出すと uv は半精度になり、20 m 先では 1.6 cm 刻みになる。<paramref name="metres"/>（1 枚が覆う大きさ）を渡すと、
        /// 面ごとに絵の枚数の整数倍だけ引いて 0 の近くへ寄せる。絵は繰り返すので見た目は変わらない
        /// </summary>
        public void Planar(Vector2 metres = default(Vector2))
        {
            for (var i = 0; i + 2 < tris.Count; i += 3)
            {
                var n = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
                var ax = Mathf.Abs(n.x);
                var ay = Mathf.Abs(n.y);
                var az = Mathf.Abs(n.z);
                // 45 度に回した箱は二つの向きが並ぶ。丸めの差で同じ面の三角が別の向きを選ばないよう、少しだけ片寄せる
                var flat = ay >= Mathf.Max(ax, az) * 0.99f;
                var side = ax >= az * 1.01f;
                // 引くぶんは面の始まりの隅で決める。Quad の二枚の三角は同じ隅から始まるので、同じだけ動く
                var back = Lay(verts[tris[i]], flat, side);
                back.x = metres.x > 0f ? Mathf.Floor(back.x / metres.x) * metres.x : 0f;
                back.y = metres.y > 0f ? Mathf.Floor(back.y / metres.y) * metres.y : 0f;
                for (var k = 0; k < 3; k++) uvs[tris[i + k]] = Lay(verts[tris[i + k]], flat, side) - back;
            }
        }

        /// <summary>座標を面の向きに合わせて二つに落とす。床は (x, z)、x を向く壁は (z, 高さ)、z を向く壁は (x, 高さ)</summary>
        static Vector2 Lay(Vector3 v, bool flat, bool side)
        {
            return flat ? new Vector2(v.x, v.z) : side ? new Vector2(v.z, v.y) : new Vector2(v.x, v.y);
        }

        /// <summary>溜めた面を mesh にして、場面に置く</summary>
        public GameObject Emit(Transform parent, string name, Material mat, bool collide, string assetDir)
        {
            if (tris.Count == 0) return null;
            var mesh = new Mesh();
            mesh.name = name;
            if (verts.Count > 65000) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            if (roots.Count == verts.Count) mesh.SetUVs(1, roots);
            if (Painted && paints.Count == verts.Count) mesh.SetColors(paints.ConvertAll(Packed));
            mesh.SetTriangles(tris, 0);
            // 札は面の向きどおりの法線では平らに沈むので、置く側が法線を決めている。
            // 札を 1 枚でも混ぜたら数が合わなくなるので、全部が札のときだけ使う
            if (norms.Count == verts.Count) mesh.SetNormals(norms);
            else mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var path = assetDir + name.Replace('.', '_') + ".asset";
            ProcMesh.Save(mesh, path);
            var saved = AssetDatabase.LoadAssetAtPath<Mesh>(path);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = saved;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            if (collide) go.AddComponent<MeshCollider>().sharedMesh = saved;
            return go;
        }
    }
}
