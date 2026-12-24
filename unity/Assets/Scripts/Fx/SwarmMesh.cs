using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware
{
    /// <summary>
    /// ナノマシンの黒い群れ（冒頭の回想）。目を向いた小さな板を一枚のメッシュにまとめて描く。
    /// 半透明を重ねるとブラウザで塗りが重いので、点描のテクスチャを α で切り抜いた不透明の板だけにする。
    /// 位置は秒だけで決まるので、撮った一枚と再生の同じ秒が同じ形になる
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class SwarmMesh : MonoBehaviour
    {
        public enum Shape
        {
            /// <summary>箱の中に積もった雲。drift の向きへ流れながら、grow で膨らむ</summary>
            Bank,
            /// <summary>from から to へ吸い込まれる筋。先へ行くほど細い</summary>
            Stream,
            /// <summary>雨。centre と extent の箱の中を drift で落ち、底を抜けたら上へ戻る。size は筋の幅と長さ</summary>
            Rain,
        }

        [System.Serializable]
        public sealed class Spec
        {
            public Shape shape;
            public int count = 300;
            public int seed = 1;
            [Tooltip("板の大きさ。m。細かい方へ寄せて散らす")]
            public Vector2 size = new Vector2(1f, 3f);
            [Header("雲")]
            public Vector3 centre;
            public Vector3 extent = Vector3.one;
            [Tooltip("流れる速さ。m/s")]
            public Vector3 drift;
            [Tooltip("うねりの幅。m")]
            public float churn = 0.3f;
            [Tooltip("縁の丸み。0 で箱のまま、1 で楕円の中に収まる")]
            [Range(0f, 1f)] public float round = 1f;
            [Header("筋")]
            public Vector3 from;
            public Vector3 bend;
            public Vector3 to;
            [Tooltip("吸い込む先。あれば to はこの物から見た点")]
            public Transform into;
            [Tooltip("太い所の半径。m")]
            public float wide = 0.2f;
            [Tooltip("端から端までの秒")]
            public float travel = 1.2f;
            [Tooltip("流れ始める秒と、流れ終える秒")]
            public Vector2 flow = new Vector2(0f, 1e6f);
        }

        [SerializeField] Spec spec = new Spec();

        Mesh mesh;
        Vector3[] at;
        Vector2[] uv;
        float shown = -1f;

        public Spec Plan { get { return spec; } set { spec = value; } }

        /// <summary>秒 time の形にする。eye は板を向ける目</summary>
        public void Pose(float time, Transform eye)
        {
            var t = PrologueBeats.Tick(time, 0f);
            // 目は滑らかに動くが、板の向きの差は粗い画面では見えないので、こまの頭でだけ組み直す
            if (mesh != null && Mathf.Approximately(t, shown)) return;
            shown = t;
            Ready();
            var right = transform.InverseTransformDirection(eye.right);
            var up = transform.InverseTransformDirection(eye.up);
            var from = transform.InverseTransformPoint(eye.position);
            var goal = spec.into != null ? transform.InverseTransformPoint(spec.into.TransformPoint(spec.to)) : spec.to;
            for (var i = 0; i < spec.count; i++)
            {
                float a = Hash(i, 0), b = Hash(i, 1), c = Hash(i, 2), d = Hash(i, 3);
                if (spec.shape == Shape.Rain)
                {
                    Fall(i * 4, a, b, c, d, t, right, from);
                    continue;
                }
                var s = Mathf.Lerp(spec.size.x, spec.size.y, d * d);
                var p = spec.shape == Shape.Bank ? Drift(i, a, b, c, t) : Pull(i, a, b, c, t, goal, ref s);
                // 目の前へ来た大きな板は縮める。寄ると点描の一画素が大きな四角に見える
                if (spec.shape == Shape.Bank) s = Mathf.Min(s, Vector3.Distance(p, from) * 0.45f);
                var spin = (d * 360f + t * (a - 0.5f) * 90f) * Mathf.Deg2Rad;
                var x = (right * Mathf.Cos(spin) + up * Mathf.Sin(spin)) * (s * 0.5f);
                var y = (up * Mathf.Cos(spin) - right * Mathf.Sin(spin)) * (s * 0.5f);
                var k = i * 4;
                at[k] = p - x - y;
                at[k + 1] = p - x + y;
                at[k + 2] = p + x + y;
                at[k + 3] = p + x - y;
            }
            mesh.vertices = at;
            mesh.RecalculateBounds();
        }

        void Fall(int k, float a, float b, float c, float d, float t, Vector3 right, Vector3 from)
        {
            var high = spec.extent.y * 2f;
            var gone = Mathf.Repeat(b * high - spec.drift.y * t, high);
            var p = spec.centre + new Vector3((a * 2f - 1f) * spec.extent.x, spec.extent.y - gone, (c * 2f - 1f) * spec.extent.z);
            var x = right * (spec.size.x * 0.5f);
            var y = spec.drift.normalized * (-spec.size.y * (0.6f + d * 0.8f));
            // 目のすぐ前の筋は、画を縦に切る太い棒に見えるので伏せる
            if ((p + y * 0.5f - from).sqrMagnitude < 1.8f * 1.8f) x = y = Vector3.zero;
            at[k] = p - x;
            at[k + 1] = p - x + y;
            at[k + 2] = p + x + y;
            at[k + 3] = p + x;
        }

        Vector3 Drift(int i, float a, float b, float c, float t)
        {
            var q = new Vector3(a * 2f - 1f, b * 2f - 1f, c * 2f - 1f);
            // 箱の点を楕円の中へ寄せる
            var ball = new Vector3(
                q.x * Mathf.Sqrt(Mathf.Max(0f, 1f - q.y * q.y / 2f - q.z * q.z / 2f + q.y * q.y * q.z * q.z / 3f)),
                q.y * Mathf.Sqrt(Mathf.Max(0f, 1f - q.x * q.x / 2f - q.z * q.z / 2f + q.x * q.x * q.z * q.z / 3f)),
                q.z * Mathf.Sqrt(Mathf.Max(0f, 1f - q.x * q.x / 2f - q.y * q.y / 2f + q.x * q.x * q.y * q.y / 3f)));
            q = Vector3.Lerp(q, ball, spec.round);
            var p = spec.centre + Vector3.Scale(q, spec.extent) + spec.drift * t;
            var w = i * 1.7f;
            return p + new Vector3(Mathf.Sin(t * 1.3f + w), Mathf.Sin(t * 1.7f + w * 1.3f), Mathf.Cos(t * 1.1f + w * 0.7f)) * spec.churn;
        }

        Vector3 Pull(int i, float a, float b, float c, float t, Vector3 goal, ref float s)
        {
            var raw = (t - spec.flow.x) / spec.travel - a;
            var born = Mathf.Floor(raw);
            var u = raw - born;
            // まだ出ていない板と、流れ終わってから生まれる板は伏せる
            if (raw < 0f || spec.flow.x + (born + a) * spec.travel > spec.flow.y) { s = 0f; return goal; }
            u *= u;
            var line = Vector3.Lerp(Vector3.Lerp(spec.from, spec.bend, u), Vector3.Lerp(spec.bend, goal, u), u);
            var spread = spec.wide * (1f - u) + 0.002f;
            var turn = (b + t * 0.35f) * Mathf.PI * 2f + u * 5f;
            line += new Vector3(Mathf.Cos(turn), Mathf.Sin(turn), Mathf.Sin(turn * 0.7f + c * 6f)) * (spread * Mathf.Sqrt(c));
            s *= Mathf.Lerp(1f, 0.22f, u);
            return line;
        }

        void Ready()
        {
            if (mesh != null && at != null && at.Length == spec.count * 4) return;
            Drop();
            mesh = new Mesh { name = name + "Swarm", hideFlags = HideFlags.HideAndDontSave };
            mesh.MarkDynamic();
            if (spec.count * 4 > 65000) mesh.indexFormat = IndexFormat.UInt32;
            at = new Vector3[spec.count * 4];
            uv = new Vector2[spec.count * 4];
            var tris = new int[spec.count * 6];
            for (var i = 0; i < spec.count; i++)
            {
                // 点描の絵は 2×2 に四通り並べてある
                var cell = Mathf.FloorToInt(Hash(i, 4) * 3.999f);
                var o = new Vector2((cell & 1) * 0.5f, (cell >> 1) * 0.5f);
                var k = i * 4;
                uv[k] = o;
                uv[k + 1] = o + new Vector2(0f, 0.5f);
                uv[k + 2] = o + new Vector2(0.5f, 0.5f);
                uv[k + 3] = o + new Vector2(0.5f, 0f);
                var j = i * 6;
                tris[j] = k; tris[j + 1] = k + 1; tris[j + 2] = k + 2;
                tris[j + 3] = k; tris[j + 4] = k + 2; tris[j + 5] = k + 3;
            }
            mesh.vertices = at;
            mesh.uv = uv;
            mesh.triangles = tris;
            GetComponent<MeshFilter>().sharedMesh = mesh;
        }

        /// <summary>板ごとに決まった 0〜1 の値</summary>
        float Hash(int i, int k)
        {
            unchecked
            {
                var h = (uint)(i * 374761393 + k * 668265263 + spec.seed * 1274126177);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xffffff) / 16777216f;
            }
        }

        void OnDestroy() { Drop(); }

        /// <summary>作ったメッシュを捨てる。エディタで撮った後にも呼ぶ</summary>
        public void Drop()
        {
            if (mesh == null) return;
            if (Application.isPlaying) Destroy(mesh);
            else DestroyImmediate(mesh);
            mesh = null;
            shown = -1f;
        }
    }
}
