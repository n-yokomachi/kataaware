using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 店の中の人（<see cref="ShopInside"/>）の形。群衆と同じ模型を同じ立ち方に曲げ、ポリゴンを減らし、
    /// 体・頭・髪の房の uv を ShopInside.png の升へ移して 1 枚のメッシュにする。形はリポジトリに置くので、
    /// 模型か立ち方を変えた時だけ焼き直せばよい
    /// </summary>
    public static partial class BuildAlleyCrowd
    {
        /// <summary>歩いて近づく店の人と、離れて見る店の人のポリゴン数</summary>
        const int ShopNear = 1300, ShopFar = 420;

        [MenuItem("HalfAware/Shops/Bake the shop people")]
        public static void BakeShopPeople()
        {
            var dir = ShopInside.PeopleFolder.TrimEnd('/');
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/Models", "shops");
            var baked = 0;
            for (var i = 0; i < ShopInside.People.Length; i++)
            {
                var who = FindMob(ShopInside.People[i]);
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(who.Model);
                var mats = src.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterials;
                var slots = new string[mats.Length];
                for (var k = 0; k < slots.Length; k++) slots[k] = mats[k] != null ? mats[k].name : "";
                // 台の奥の人は腕を組むか片脚に預け、客は台や棚へ体を向けて少し振り向く
                var poses = new[] { i % 3 == 0 ? Pose.Crossed : i % 3 == 1 ? Pose.Rest : Pose.Turn, i % 3 == 1 || i % 2 == 1 ? Pose.Stand : Pose.Rest };
                for (var p = 0; p < poses.Length; p++)
                {
                    var full = Posed(who, poses[p], CrowdIdle.Kind.None, null);
                    foreach (var near in new[] { true, false })
                    {
                        if (!near && !ShopInside.Thins(i)) continue;
                        var name = who.Name + "_" + ShopInside.Poses[p] + (near ? "_Near" : "_Far");
                        var thin = Simplify(full, slots, who, near ? ShopNear : ShopFar, false, name);
                        RocketboxJacket.SaveMesh(Together(thin, slots, who, i, name), ShopInside.PeopleFolder + name + ".asset");
                        Object.DestroyImmediate(thin);
                        baked++;
                    }
                    Object.DestroyImmediate(full);
                }
            }
            AssetDatabase.SaveAssets();
            Debug.Log("店の人を焼いた: " + baked + " 個");
        }

        /// <summary>面の組を一つにまとめ、uv を升へ移す。眼鏡のような組は落とす</summary>
        static Mesh Together(Mesh from, string[] slots, RocketboxMob who, int cell, string name)
        {
            var v = from.vertices;
            var n = from.normals;
            var uv = from.uv;
            var outV = new List<Vector3>();
            var outN = new List<Vector3>();
            var outU = new List<Vector2>();
            var outT = new List<int>();
            for (var s = 0; s < from.subMeshCount; s++)
            {
                var part = slots[s] == who.BodySlot ? 0 : slots[s] == who.HeadSlot ? 1 : slots[s] == who.HairSlot ? 2 : -1;
                if (part < 0) continue;
                var r = ShopInside.Face(cell, part);
                var map = new Dictionary<int, int>();
                foreach (var t in from.GetTriangles(s))
                {
                    int k;
                    if (!map.TryGetValue(t, out k))
                    {
                        map[t] = k = outV.Count;
                        outV.Add(v[t]);
                        outN.Add(n[t]);
                        outU.Add(new Vector2(Mathf.Lerp(r.xMin, r.xMax, Mathf.Repeat(uv[t].x, 1.0001f)), Mathf.Lerp(r.yMin, r.yMax, Mathf.Repeat(uv[t].y, 1.0001f))));
                    }
                    outT.Add(k);
                }
            }
            var m = new Mesh { name = name };
            m.SetVertices(outV);
            m.SetNormals(outN);
            m.SetUVs(0, outU);
            m.SetTriangles(outT, 0);
            m.RecalculateBounds();
            return m;
        }
    }
}
