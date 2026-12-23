using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 日の筋と埃の箱を置く。場面の組み立てから呼ぶ。同じ名前で呼び直すと置き直す。
    ///
    /// 箱の向きはどう取ってもよい。筋の形と向きは日の影の絵が決める（HalfAware/SunShaft）。
    /// 箱は、日の差す空間がちょうど入る大きさにする。大きいほど一つの刻みが長くなり、細い筋が粗くなる
    /// </summary>
    public static class SunAirKit
    {
        const string Dir = "Assets/Models/generated/air/";
        const string Mats = "Assets/Materials/Air/";

        /// <summary>箱の濃さと色</summary>
        public struct Look
        {
            /// <summary>日の色に掛ける色</summary>
            public Color tint;
            /// <summary>空気の濃さ。1 m で返す光の割合。0 で筋を置かない</summary>
            public float density;
            /// <summary>日の方を向いたときだけ光る度合い</summary>
            public float forward;
            /// <summary>箱の縁で薄める幅</summary>
            public float edge;
            /// <summary>埃の数。0 で置かない</summary>
            public int motes;
            /// <summary>埃の明るさ</summary>
            public float gain;
            /// <summary>埃の粒の半径。m</summary>
            public float dot;
        }

        /// <summary>parent の下に name の箱を置く。size は箱の大きさ（m）</summary>
        public static GameObject Place(Transform parent, string name, Vector3 centre, Quaternion turn, Vector3 size, Look look)
        {
            var old = parent.Find(name);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            Folder("Assets/Models/generated", "air");
            Folder("Assets/Materials", "Air");
            var box = new GameObject(name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = centre;
            box.transform.localRotation = turn;
            box.transform.localScale = size;
            box.AddComponent<SunAir>();
            if (look.density > 0f)
            {
                var m = Mat(name + "Shaft", "HalfAware/SunShaft");
                m.SetColor("_Tint", look.tint);
                m.SetFloat("_Density", look.density);
                m.SetFloat("_Forward", look.forward);
                m.SetFloat("_Edge", look.edge);
                EditorUtility.SetDirty(m);
                Part(box.transform, "Shaft", Cube(), m);
            }
            if (look.motes > 0)
            {
                var m = Mat(name + "Motes", "HalfAware/SunMotes");
                m.SetColor("_Tint", look.tint);
                m.SetFloat("_Gain", look.gain);
                m.SetFloat("_Dot", look.dot);
                EditorUtility.SetDirty(m);
                Part(box.transform, "Motes", Dust(look.motes), m);
            }
            return box;
        }

        static void Part(Transform box, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(box, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
        }

        /// <summary>一辺 1 の立方体。中心が原点</summary>
        static Mesh Cube()
        {
            var mesh = new Mesh { name = "AirBox" };
            var v = new Vector3[8];
            for (var i = 0; i < 8; i++)
                v[i] = new Vector3((i & 1) - 0.5f, ((i >> 1) & 1) - 0.5f, ((i >> 2) & 1) - 0.5f);
            mesh.vertices = v;
            mesh.triangles = new[]
            {
                0, 2, 1, 1, 2, 3, 4, 5, 6, 5, 7, 6,
                0, 1, 4, 1, 5, 4, 2, 6, 3, 3, 6, 7,
                0, 4, 2, 2, 4, 6, 1, 3, 5, 3, 7, 5,
            };
            mesh.RecalculateBounds();
            return Save(mesh, Dir + "AirBox.asset");
        }

        /// <summary>埃の粒 count 個。四隅が同じ位置を持ち、頂点のシェーダーが画面へ向けて広げる</summary>
        static Mesh Dust(int count)
        {
            var rnd = new System.Random(20261222);
            var v = new Vector3[count * 4];
            var corner = new Vector2[count * 4];
            var pick = new Vector2[count * 4];
            var tris = new int[count * 6];
            for (var i = 0; i < count; i++)
            {
                var at = new Vector3((float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f, (float)rnd.NextDouble() - 0.5f);
                var p = new Vector2((float)rnd.NextDouble(), (float)rnd.NextDouble());
                for (var k = 0; k < 4; k++)
                {
                    v[i * 4 + k] = at;
                    corner[i * 4 + k] = new Vector2(k == 0 || k == 3 ? -1f : 1f, k < 2 ? -1f : 1f);
                    pick[i * 4 + k] = p;
                }
                var t = i * 6;
                tris[t] = i * 4; tris[t + 1] = i * 4 + 2; tris[t + 2] = i * 4 + 1;
                tris[t + 3] = i * 4; tris[t + 4] = i * 4 + 3; tris[t + 5] = i * 4 + 2;
            }
            var mesh = new Mesh { name = "Motes" + count };
            mesh.vertices = v;
            mesh.uv = corner;
            mesh.uv2 = pick;
            mesh.triangles = tris;
            // 頂点は箱の中のどこへでも動くので、境は箱ぜんたいに取る
            mesh.bounds = new Bounds(Vector3.zero, Vector3.one);
            return Save(mesh, Dir + "Motes" + count + ".asset");
        }

        static Mesh Save(Mesh mesh, string path)
        {
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, old);
            Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(old);
            return old;
        }

        static Material Mat(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) Debug.LogWarning(shaderName + " が見つからない。日の筋が出ない");
            var path = Mats + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(m, path);
            }
            m.shader = shader;
            return m;
        }

        static void Folder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
