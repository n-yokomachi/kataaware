using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 一人称の煙草の形とマテリアル。フィルターと紙の筒（Body）、火の芯（Ember）、芯を覆う灰の片（Ash）の三つに分ける。
    /// 灰は隙間の空いた片にして、隙間から火の芯を見せる。輪で巻くと、口紅のような赤い帯に見える。
    /// 絵は tools/make-cigarette.py（HandCigarette.png）。帯の並びはあちらの頭に書いてある
    /// </summary>
    public static partial class HandCigarette
    {
        const string Generated = "Assets/Models/generated/";
        const string TexturePath = "Assets/Textures/HandCigarette.png";
        const string HandPath = "Assets/Materials/Room/HandCigarette.mat";
        const string LipPath = "Assets/Materials/Room/LipCigarette.mat";
        const string FirePath = "Assets/Materials/Room/HandCigaretteEmber.mat";

        // エディタから変えて撮り比べられるよう、太さと長さは定数にしない。m

        /// <summary>
        /// 太さ（半径）。実物の 4 mm にすると、目のすぐ前では指より太く映る（主人公の指は細い）。画面の上で指の半分ほどになる太さにする
        /// </summary>
        public static float Radius = 0.0019f;
        /// <summary>手の煙草の、唇の側の端から火の先までの長さ</summary>
        public static float HandLength = 0.070f;
        /// <summary>くわえた煙草の長さ。唇の側の端が画面の下に隠れる長さ</summary>
        public static float LipLength = 0.084f;
        /// <summary>フィルターの長さ</summary>
        const float FilterLength = 0.022f;
        /// <summary>紙の端から灰の先までの長さと、紙の焦げの長さ</summary>
        const float BurnLength = 0.0046f, Scorch = 0.0014f;
        /// <summary>煙草を寄せた指の肌に食い込ませる深さ</summary>
        const float Press = 0.0003f;
        /// <summary>
        /// くわえた煙草の紙と灰に掛ける色。夜の車内は青い弱い光しか届かず、そのままでは紙が灰色の金属の棒に見える。1 を越えた色で明るくし、青みを抜く
        /// </summary>
        static readonly Color LipTint = new Color(1.32f, 1.26f, 1.10f);

        /// <summary>灰の片の並び。まわりの 10 枚ずつを紙の側から三段。点の所を空けて火を見せる。紙の側ほど空ける</summary>
        static readonly string[] Flakes = { "..#...#..#", "#.##.##..#", "###.##.###" };

        /// <summary>絵の縦の画素の、下からの割合</summary>
        static float Row(float pixel) { return pixel / 256f; }

        /// <summary>フィルターと紙の筒。唇の側の端が 0、紙の端が length。両端の面も持つ</summary>
        static Mesh Body(float length)
        {
            const int sides = 12;
            var b = new Lathe();
            b.Turn(sides, new Vector3(0f, Radius, Row(3f)), new Vector3(FilterLength, Radius, Row(53f)));
            b.Turn(sides, new Vector3(FilterLength, Radius * 0.98f, Row(57f)), new Vector3(length - Scorch, Radius * 0.98f, Row(136f)),
                new Vector3(length, Radius * 0.95f, Row(149f)));
            b.Cap(sides, 0f, Radius, Row(235f), Row(253f), false);
            // 火を点ける前に見える葉の断面
            b.Cap(sides, length, Radius * 0.95f, Row(211f), Row(229f), true);
            return b.Make();
        }

        /// <summary>火の芯。紙の端が 0</summary>
        static Mesh Ember()
        {
            const int sides = 10;
            var b = new Lathe();
            b.Turn(sides, new Vector3(-0.0003f, Radius * 0.95f, Row(185f)), new Vector3(0.0013f, Radius * 0.93f, Row(191f)),
                new Vector3(0.0028f, Radius * 0.82f, Row(199f)), new Vector3(0.0039f, Radius * 0.48f, Row(205f)));
            b.Cap(sides, 0.0039f, Radius * 0.48f, Row(205f), Row(204f), true);
            return b.Make();
        }

        /// <summary>灰の片。紙の端が 0</summary>
        static Mesh Ash()
        {
            var b = new Lathe { Flakes = Flakes, Rough = new System.Random(7) };
            b.Turn(Flakes[0].Length, new Vector3(-0.0001f, Radius * 0.99f, Row(157f)), new Vector3(0.0014f, Radius, Row(163f)),
                new Vector3(0.0030f, Radius * 0.92f, Row(171f)), new Vector3(BurnLength, Radius * 0.62f, Row(177f)));
            return b.Make();
        }

        /// <summary>y 軸のまわりに回した形。輪は x が高さ、y が半径、z が絵の縦</summary>
        sealed class Lathe
        {
            readonly List<Vector3> at = new List<Vector3>();
            readonly List<Vector3> normals = new List<Vector3>();
            readonly List<Vector2> uv = new List<Vector2>();
            readonly List<int> tris = new List<int>();
            /// <summary>段ごとの面の有無。点は空ける。null なら全部ある</summary>
            public string[] Flakes;
            /// <summary>輪の点を少しずらす乱数。null ならずらさない</summary>
            public System.Random Rough;

            public void Turn(int sides, params Vector3[] rings)
            {
                var first = at.Count;
                for (var k = 0; k < rings.Length; k++)
                {
                    var before = rings[Mathf.Max(0, k - 1)];
                    var after = rings[Mathf.Min(rings.Length - 1, k + 1)];
                    var slope = new Vector2(after.x - before.x, before.y - after.y).normalized;
                    for (var i = 0; i <= sides; i++)
                    {
                        var round = 2f * Mathf.PI * i / sides;
                        var way = new Vector3(Mathf.Cos(round), 0f, Mathf.Sin(round));
                        var wide = rings[k].y;
                        var high = rings[k].x;
                        if (Rough != null && i < sides)
                        {
                            wide *= 1f + ((float)Rough.NextDouble() - 0.5f) * 0.12f;
                            high += ((float)Rough.NextDouble() - 0.5f) * (k == 0 ? 0.0002f : 0.0007f);
                        }
                        // 継ぎ目は頭の点と同じ所に閉じる
                        at.Add(Rough != null && i == sides ? at[at.Count - sides] : way * wide + Vector3.up * high);
                        normals.Add((way * slope.x + Vector3.up * slope.y).normalized);
                        uv.Add(new Vector2(i / (float)sides, rings[k].z));
                    }
                }
                for (var k = 0; k + 1 < rings.Length; k++)
                    for (var i = 0; i < sides; i++)
                    {
                        if (Flakes != null && Flakes[k][i] == '.') continue;
                        var a = first + k * (sides + 1) + i;
                        var b = a + sides + 1;
                        tris.AddRange(new[] { a, b, b + 1, a, b + 1, a + 1 });
                    }
            }

            /// <summary>高さ high の丸い面。middle と rim は絵の縦の、真ん中と縁</summary>
            public void Cap(int sides, float high, float radius, float middle, float rim, bool up)
            {
                var normal = up ? Vector3.up : Vector3.down;
                for (var i = 0; i < sides; i++)
                {
                    var first = at.Count;
                    at.Add(Vector3.up * high);
                    uv.Add(new Vector2((i + 0.5f) / sides, middle));
                    for (var k = 0; k < 2; k++)
                    {
                        var j = up ? i + 1 - k : i + k;
                        var round = 2f * Mathf.PI * j / sides;
                        at.Add(new Vector3(Mathf.Cos(round) * radius, high, Mathf.Sin(round) * radius));
                        uv.Add(new Vector2(j / (float)sides, rim));
                    }
                    for (var k = 0; k < 3; k++) { normals.Add(normal); tris.Add(first + k); }
                }
            }

            public Mesh Make()
            {
                var mesh = new Mesh();
                mesh.SetVertices(at);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uv);
                mesh.SetTriangles(tris, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        static Material Paper(bool lips) { return Dressed(lips ? LipPath : HandPath, PlaceProtagonist.MirrorPaperMaterial, lips ? LipTint : Color.white); }

        static Material Fire() { return Dressed(FirePath, PlaceProtagonist.MirrorEmberMaterial, Cigarette.EmberDim); }

        /// <summary>
        /// path のマテリアルを用意する。無ければ映り込みの煙草のマテリアル from から写す（シェーダーのキーワードが同じになり、先に用意する組が増えない）
        /// </summary>
        static Material Dressed(string path, string from, Color tint)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                var source = AssetDatabase.LoadAssetAtPath<Material>(from);
                if (source == null) { Debug.LogWarning("煙草のマテリアルが無い: " + from); return null; }
                m = new Material(source) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(m, path);
            }
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(TexturePath);
            if (picture == null) Debug.LogWarning("煙草の絵が無い: " + TexturePath);
            m.SetTexture("_BaseMap", picture);
            m.SetColor("_BaseColor", tint);
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            return m;
        }

        // ---- 指へ寄せる --------------------------------------------------------

        /// <summary>
        /// 挟む所 hold を、中指の肌に触れるまで寄せる（どれも世界の値。ボーンは撮りたい形にしておく）。
        /// 指の間は実物の太さに合わせて空けてあるので、真ん中に置くと細い煙草が指から離れて浮いて見える
        /// </summary>
        public static Vector3 Nestle(Animator an, SkinnedMeshRenderer skin, Vector3 hold, Vector3 axis)
        {
            const float step = 0.0002f, far = 0.010f, reach = 0.010f;
            var root = an.GetBoneTransform(HumanBodyBones.RightMiddleIntermediate);
            var next = an.GetBoneTransform(HumanBodyBones.RightMiddleDistal);
            if (skin == null || root == null || next == null) return hold;
            var along = next.position - root.position;
            var near = root.position + along * Mathf.Clamp01(Vector3.Dot(hold - root.position, along) / Mathf.Max(along.sqrMagnitude, 1e-9f));
            axis = axis.normalized;
            var toward = Vector3.ProjectOnPlane(near - hold, axis).normalized;
            if (toward.sqrMagnitude < 0.5f) return hold;

            // 煙草の筒の横に来る中指の肌の点。煙草の軸に沿って潰し、寄せる向きを x とする
            var side = Vector3.Cross(axis, toward);
            var points = new List<Vector2>();
            foreach (var p in FingerSkin(skin, an.GetBoneTransform(HumanBodyBones.RightMiddleProximal)))
            {
                var d = p - hold;
                if (Mathf.Abs(Vector3.Dot(d, axis)) <= reach) points.Add(new Vector2(Vector3.Dot(d, toward), Vector3.Dot(d, side)));
            }
            var touch = Radius - Press;
            for (var s = 0f; s <= far; s += step)
                foreach (var p in points)
                    if ((p - new Vector2(s, 0f)).sqrMagnitude < touch * touch) return hold + toward * Mathf.Max(0f, s - step);
            Debug.LogWarning("煙草を寄せる指の肌が見つからない。指の真ん中に置いた");
            return hold;
        }

        /// <summary>ボーン finger から先に付いた肌の、今の形の点。面の中も 1 mm より細かく拾う</summary>
        static List<Vector3> FingerSkin(SkinnedMeshRenderer skin, Transform finger)
        {
            const int cuts = 8;
            var list = new List<Vector3>();
            var baked = new Mesh();
            try
            {
                skin.BakeMesh(baked, true);
                var v = baked.vertices;
                var weights = skin.sharedMesh.boneWeights;
                var bones = skin.bones;
                var mine = new bool[v.Length];
                for (var i = 0; i < v.Length; i++)
                {
                    var bone = bones[weights[i].boneIndex0];
                    mine[i] = bone != null && finger != null && bone.IsChildOf(finger);
                    v[i] = skin.transform.TransformPoint(v[i]);
                }
                var t = baked.triangles;
                for (var i = 0; i + 2 < t.Length; i += 3)
                {
                    if (!mine[t[i]] || !mine[t[i + 1]] || !mine[t[i + 2]]) continue;
                    for (var a = 0; a <= cuts; a++)
                        for (var b = 0; b <= cuts - a; b++)
                            list.Add((v[t[i]] * a + v[t[i + 1]] * b + v[t[i + 2]] * (cuts - a - b)) / cuts);
                }
            }
            finally
            {
                Object.DestroyImmediate(baked);
            }
            return list;
        }
    }
}
