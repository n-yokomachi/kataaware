using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 9 の村の人。路地裏の歩く人（<see cref="MakeWalker"/>）と同じ作りを、インプラント無し・取り込んだテクスチャのままで組む。
    /// いつも 15 m より遠くにいるので、形は 1 段だけにする。路地裏の形の置き場（<see cref="Folder"/>）はリポジトリに入れないので、
    /// 形とマテリアルは呼ぶ側の置き場へ書く
    /// </summary>
    public static partial class BuildAlleyCrowd
    {
        /// <summary>村の人の近づかれない形のポリゴン数</summary>
        const int VillagerTriangles = 1800;

        /// <summary>
        /// 村の人を一人、立ちの頭の一こまで置く。動かす部品は呼ぶ側が足す。
        /// meshes と materials は書く先のフォルダ（末尾に / ）
        /// </summary>
        public static GameObject Villager(Transform parent, string name, string model, float lag, string meshes, string materials)
        {
            var who = FindMob(model);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(who.Model);
            if (src == null) throw new System.InvalidOperationException("模型が無い: " + who.Model);
            var root = new GameObject(name).transform;
            root.SetParent(parent, false);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(src, root);
            body.name = "Figure";
            body.transform.localPosition = Vector3.zero;
            body.transform.localRotation = Quaternion.identity;

            var animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (var i = 0; i < skins.Length; i++)
            {
                var from = skins[i].sharedMaterials;
                var slots = new string[from.Length];
                var mats = new Material[from.Length];
                for (var k = 0; k < from.Length; k++)
                {
                    slots[k] = from[k] != null ? from[k].name : "";
                    mats[k] = VillagerMat(who, slots[k], materials);
                }
                var key = who.Name + "_Villager" + (skins.Length > 1 ? i.ToString() : "");
                var path = meshes + key + ".asset";
                RocketboxJacket.SaveMesh(Simplify(skins[i].sharedMesh, slots, who, VillagerTriangles, false, key, true), path);
                skins[i].sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                skins[i].sharedMaterials = mats;
                skins[i].updateWhenOffscreen = false;
                skins[i].shadowCastingMode = ShadowCastingMode.On;
                PrefabUtility.RecordPrefabInstancePropertyModifications(skins[i]);
            }

            var female = who.Name.Contains("Female");
            var clips = new[] { BuildDiveCast.Clip(female, "Idle"), BuildDiveCast.Clip(female, "Walk"), BuildDiveCast.Clip(female, "Run") };
            var motion = root.gameObject.AddComponent<PersonMotion>();
            RigWalker(motion, animator, body.transform, clips, Vector3.zero, new float[0], 2.4f, 0f);
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var strides = new float[PersonMotion.Reaches.Length];
            for (var i = 0; i < strides.Length; i++)
                strides[i] = BuildDive.FigureStride(root, body, motion, clips[0], clips[1], PersonMotion.Reaches[i], feet);
            motion.Sample(clips[0], 0f);
            var seat = new Vector3(0f, -Lowest(root, skins), 0f);
            body.transform.localPosition = seat;
            RigWalker(motion, animator, body.transform, clips, seat, strides, 2.4f, lag);
            motion.Still();
            PrefabUtility.RecordPrefabInstancePropertyModifications(body.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            return root.gameObject;
        }

        internal static RocketboxMob FindMob(string model)
        {
            foreach (var w in RocketboxMob.All) if (w.Name == model) return w;
            foreach (var w in RocketboxMob.Dive) if (w.Name == model) return w;
            throw new System.ArgumentException("取り込んでいない模型: " + model);
        }

        static Material VillagerMat(RocketboxMob who, string slot, string folder)
        {
            var hair = slot == who.HairSlot;
            var file = hair ? who.HairSrc : slot == who.HeadSlot ? who.HeadSrc : slot == who.BodySlot ? who.BodySrc : null;
            if (file == null) throw new System.InvalidOperationException("面の組のマテリアルが決まらない: " + who.Name + " の " + slot);
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(file);
            if (tex == null) throw new System.InvalidOperationException("テクスチャが無い: " + file);
            var name = "Villager_" + slot;
            return Save(BuildRocketboxProtagonist.Lit(name, tex, hair ? 0.34f : 0.12f, hair), folder + name + ".mat");
        }

        /// <summary>道筋を往復する人にする。waits の点で立ち止まり、faces の向きを向く（<see cref="CrowdWalk"/>）</summary>
        public static void Roam(GameObject who, Vector3[] points, float[] waits, float[] faces, float speed)
        {
            var walk = who.AddComponent<CrowdWalk>();
            var so = new SerializedObject(walk);
            var ps = so.FindProperty("points");
            var ws = so.FindProperty("waits");
            var fs = so.FindProperty("faces");
            ps.arraySize = ws.arraySize = fs.arraySize = points.Length;
            for (var i = 0; i < points.Length; i++)
            {
                ps.GetArrayElementAtIndex(i).vector3Value = points[i];
                ws.GetArrayElementAtIndex(i).floatValue = waits[i];
                fs.GetArrayElementAtIndex(i).floatValue = faces[i];
            }
            so.FindProperty("speed").floatValue = speed;
            so.FindProperty("start").floatValue = 0f;
            so.FindProperty("turnHidden").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            who.transform.localPosition = points[0];
        }
    }
}
