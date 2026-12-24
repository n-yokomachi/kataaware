using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 回想の主人公の上着の袖。右の袖口を肘の方へたくし上げ、手首の差込口を見せる。
    /// 上着の形のままだと、袖口が差込口（手首から 3 cm）を覆い、黒い粒がどこへ入ったのかが写らない
    /// </summary>
    public static partial class BuildPrologue
    {
        /// <summary>肘から手首までを 1 として、ここから先の布を寄せる</summary>
        const float RollFrom = 0.34f;
        /// <summary>寄せた後の袖口の所</summary>
        const float RollTo = 0.56f;
        /// <summary>寄せた布の、腕の軸からの広がり</summary>
        const float RollWide = 1.12f;

        static void RollSleeve(SkinnedMeshRenderer jacket, Animator an)
        {
            var bones = jacket.bones;
            var lower = System.Array.IndexOf(bones, an.GetBoneTransform(HumanBodyBones.RightLowerArm));
            var hand = System.Array.IndexOf(bones, an.GetBoneTransform(HumanBodyBones.RightHand));
            if (lower < 0) throw new System.InvalidOperationException("上着のボーンに右の前腕が無い");
            var mesh = Object.Instantiate(jacket.sharedMesh);
            mesh.name = "PrologueJacket";
            var binds = mesh.bindposes;
            var forearm = binds[lower].inverse;
            var elbow = forearm.MultiplyPoint3x4(Vector3.zero);
            var wrist = forearm.MultiplyPoint3x4(an.GetBoneTransform(HumanBodyBones.RightHand).localPosition);
            var axis = wrist - elbow;
            var length = axis.magnitude;
            axis /= length;
            var v = mesh.vertices;
            var w = mesh.boneWeights;
            // 袖口の端。手の甲へかかる分があるので、1 を少し越える
            var end = RollFrom;
            var on = new float[v.Length];
            for (var i = 0; i < v.Length; i++)
            {
                on[i] = -1f;
                if (Share(w[i], lower) + Share(w[i], hand) < 0.6f) continue;
                on[i] = Vector3.Dot(v[i] - elbow, axis) / length;
                end = Mathf.Max(end, on[i]);
            }
            var press = (RollTo - RollFrom) / Mathf.Max(0.01f, end - RollFrom);
            for (var i = 0; i < v.Length; i++)
            {
                if (on[i] <= RollFrom) continue;
                var u = (on[i] - RollFrom) / (end - RollFrom);
                var along = RollFrom + (on[i] - RollFrom) * press;
                var foot = elbow + axis * (on[i] * length);
                // 寄せた布は二つ三つのひだになる
                var wide = Mathf.Lerp(1f, RollWide, Mathf.Clamp01(u * 3f)) + Mathf.Sin(u * Mathf.PI * 5f) * 0.05f;
                v[i] = elbow + axis * (along * length) + (v[i] - foot) * wide;
                // 手首を曲げても袖口が引かれないよう、手の重みを前腕へ移す
                if (hand >= 0) w[i] = Move(w[i], hand, lower);
            }
            // 袖口のジッパーの金具は、寄せると潰れて布から突き出るので外す
            var ms = jacket.sharedMaterials;
            for (var m = 0; m < mesh.subMeshCount && m < ms.Length; m++)
            {
                if (ms[m] == null || !(ms[m].name.Contains("Metal") || ms[m].name.Contains("Zipper"))) continue;
                var tris = new System.Collections.Generic.List<int>(mesh.GetTriangles(m));
                for (var i = tris.Count - 3; i >= 0; i -= 3)
                    if (on[tris[i]] > RollFrom || on[tris[i + 1]] > RollFrom || on[tris[i + 2]] > RollFrom) tris.RemoveRange(i, 3);
                mesh.SetTriangles(tris, m, false);
            }
            mesh.vertices = v;
            mesh.boneWeights = w;
            mesh.RecalculateBounds();
            RocketboxJacket.SaveMesh(mesh, Generated + "PrologueJacket.asset");
            jacket.sharedMesh = UnityEditor.AssetDatabase.LoadAssetAtPath<Mesh>(Generated + "PrologueJacket.asset");
        }

        static float Share(BoneWeight w, int bone)
        {
            return (w.boneIndex0 == bone ? w.weight0 : 0f) + (w.boneIndex1 == bone ? w.weight1 : 0f)
                + (w.boneIndex2 == bone ? w.weight2 : 0f) + (w.boneIndex3 == bone ? w.weight3 : 0f);
        }

        static BoneWeight Move(BoneWeight w, int from, int to)
        {
            if (w.boneIndex0 == from) w.boneIndex0 = to;
            if (w.boneIndex1 == from) w.boneIndex1 = to;
            if (w.boneIndex2 == from) w.boneIndex2 = to;
            if (w.boneIndex3 == from) w.boneIndex3 = to;
            return w;
        }
    }
}
