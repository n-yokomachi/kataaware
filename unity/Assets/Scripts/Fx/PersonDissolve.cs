using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware
{
    /// <summary>
    /// 人が粒になって散る（冒頭の回想の、記憶から消えていく母）。
    /// 始まる秒の体の形を焼き、頂点ごとにその所の色の小さな板を置いて、散らしながら縮める。
    /// マテリアルは体の物をそのまま使うので、始まりは元の人と同じ色の輪郭に見える
    /// </summary>
    public sealed class PersonDissolve : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer[] skins = new SkinnedMeshRenderer[0];
        [Tooltip("散り始める秒と、消えきるまでの秒")]
        [SerializeField] float from = 0.5f;
        [SerializeField] float seconds = 1.8f;
        [Tooltip("板の大きさ。m")]
        [SerializeField] float grain = 0.034f;
        [Tooltip("流れる向き。m/s")]
        [SerializeField] Vector3 wind = new Vector3(0.25f, 0.5f, 0.35f);
        [Tooltip("頂点をいくつおきに使うか")]
        [SerializeField] int every = 1;

        sealed class Part
        {
            public Mesh mesh;
            public GameObject view;
            public Vector3[] seeds, normals, at;
        }

        /// <summary>散らす体と、始まる秒と消えきるまでの秒。組み立てが書く</summary>
        public void Set(SkinnedMeshRenderer[] skins, float from, float seconds, int every)
        {
            this.skins = skins;
            this.from = from;
            this.seconds = seconds;
            this.every = every;
        }

        readonly List<Part> parts = new List<Part>();
        float shown = -1f;

        /// <summary>秒 time の形にする。人の姿勢を置いた後に呼ぶ</summary>
        public void Pose(float time, Transform eye)
        {
            var t = PrologueBeats.Tick(time, 0f);
            var gone = t >= from;
            for (var i = 0; i < skins.Length; i++)
                if (skins[i] != null) skins[i].enabled = !gone;
            for (var i = 0; i < parts.Count; i++) parts[i].view.SetActive(gone);
            if (!gone) return;
            if (parts.Count == 0) Bake();
            if (Mathf.Approximately(shown, t)) return;
            shown = t;
            var u = t - from;
            foreach (var p in parts) Scatter(p, u, eye);
        }

        void Bake()
        {
            foreach (var skin in skins)
            {
                if (skin == null) continue;
                var baked = new Mesh();
                skin.BakeMesh(baked, true);
                var v = baked.vertices;
                var n = baked.normals;
                var uv = baked.uv;
                for (var s = 0; s < baked.subMeshCount; s++)
                {
                    var used = new List<int>();
                    var seen = new HashSet<int>();
                    foreach (var i in baked.GetTriangles(s))
                        if (seen.Add(i) && i % Mathf.Max(1, every) == 0) used.Add(i);
                    if (used.Count == 0) continue;
                    var p = new Part
                    {
                        mesh = new Mesh { name = "Dust", hideFlags = HideFlags.HideAndDontSave },
                        seeds = new Vector3[used.Count],
                        normals = new Vector3[used.Count],
                        at = new Vector3[used.Count * 4],
                    };
                    var norms = new Vector3[used.Count * 4];
                    var uvs = new Vector2[used.Count * 4];
                    var tris = new int[used.Count * 6];
                    for (var i = 0; i < used.Count; i++)
                    {
                        p.seeds[i] = skin.transform.TransformPoint(v[used[i]]);
                        p.normals[i] = skin.transform.TransformDirection(n[used[i]]);
                        for (var k = 0; k < 4; k++)
                        {
                            norms[i * 4 + k] = p.normals[i];
                            uvs[i * 4 + k] = uv[used[i]];
                        }
                        var j = i * 6;
                        var q = i * 4;
                        tris[j] = q; tris[j + 1] = q + 1; tris[j + 2] = q + 2;
                        tris[j + 3] = q; tris[j + 4] = q + 2; tris[j + 5] = q + 3;
                    }
                    if (p.at.Length > 65000) p.mesh.indexFormat = IndexFormat.UInt32;
                    p.mesh.vertices = p.at;
                    p.mesh.normals = norms;
                    p.mesh.uv = uvs;
                    p.mesh.triangles = tris;
                    p.view = new GameObject("Dust") { hideFlags = HideFlags.HideAndDontSave };
                    p.view.transform.SetParent(transform.parent, false);
                    p.view.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                    p.view.AddComponent<MeshFilter>().sharedMesh = p.mesh;
                    var r = p.view.AddComponent<MeshRenderer>();
                    r.sharedMaterial = skin.sharedMaterials[Mathf.Min(s, skin.sharedMaterials.Length - 1)];
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    parts.Add(p);
                }
                if (Application.isPlaying) Destroy(baked);
                else DestroyImmediate(baked);
            }
        }

        void Scatter(Part p, float u, Transform eye)
        {
            for (var i = 0; i < p.seeds.Length; i++)
            {
                var a = Mathf.Repeat(i * 0.6180339f, 1f);
                var b = Mathf.Repeat(i * 0.7548777f, 1f);
                // 先に散る板と後から散る板。全部が一度に動くと、体が膨らんで見える
                var own = Mathf.Max(0f, u - a * seconds * 0.55f);
                var life = Mathf.Clamp01(own / (seconds * 0.45f));
                var s = grain * (0.7f + b * 0.6f) * (1f - life) * 0.5f;
                var at = p.seeds[i] + (wind * (0.5f + b) + p.normals[i] * 0.25f) * own
                    + new Vector3(Mathf.Sin(i + own * 5f), Mathf.Cos(i * 1.3f + own * 4f), Mathf.Sin(i * 0.7f)) * (0.06f * own);
                var x = eye.right * s;
                var y = eye.up * s;
                var k = i * 4;
                p.at[k] = at - x - y;
                p.at[k + 1] = at - x + y;
                p.at[k + 2] = at + x + y;
                p.at[k + 3] = at + x - y;
            }
            p.mesh.vertices = p.at;
            p.mesh.RecalculateBounds();
        }

        void OnDestroy() { Drop(); }

        /// <summary>作った物を捨てて元の体に戻す。エディタで撮った後にも呼ぶ</summary>
        public void Drop()
        {
            foreach (var p in parts)
            {
                if (Application.isPlaying) { Destroy(p.mesh); Destroy(p.view); }
                else { DestroyImmediate(p.mesh); DestroyImmediate(p.view); }
            }
            parts.Clear();
            shown = -1f;
            foreach (var s in skins) if (s != null) s.enabled = true;
        }
    }
}
