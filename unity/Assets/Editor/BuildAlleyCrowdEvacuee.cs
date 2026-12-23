using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 冒頭の回想の群衆。模型と形の減らし方は路地裏の歩く人と同じで、インプラントは付けない。
    /// 動かすのは <see cref="StagedActor"/> なので、ここでは体と動きのクリップと一周期の歩幅だけを揃えて返す。
    /// 6 年前の街には 20 人余りが出るので、テクスチャは縮めた写しを使う（元のままだと、この場面だけでダウンロードが数 MB 増える）
    /// </summary>
    public static partial class BuildAlleyCrowd
    {
        /// <summary>回想の群衆の一人のポリゴン数。いちばん近い人で 1.5 m</summary>
        const int EvacueeTriangles = 3200;

        /// <summary>体を一つ置いて、動かすのに要る物を揃える。meshes・materials・textures は書く先のフォルダ（末尾に / ）</summary>
        internal static StagedActor.Rig Evacuee(Transform parent, string model, string meshes, string materials, string textures)
        {
            var who = FindMob(model);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(who.Model);
            if (src == null) throw new System.InvalidOperationException("模型が無い: " + who.Model);
            var root = new GameObject(model).transform;
            root.SetParent(parent, false);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(src, root);
            body.name = "Figure";
            var skins = body.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            var shapes = new Mesh[skins.Length];
            var mats = new Material[skins.Length][];
            for (var i = 0; i < skins.Length; i++)
            {
                var from = skins[i].sharedMaterials;
                var slots = new string[from.Length];
                mats[i] = new Material[from.Length];
                for (var k = 0; k < from.Length; k++)
                {
                    slots[k] = from[k] != null ? from[k].name : "";
                    mats[i][k] = EvacueeMat(who, slots[k], materials, textures);
                }
                var key = who.Name + "_Evacuee" + (skins.Length > 1 ? i.ToString() : "");
                RocketboxJacket.SaveMesh(Simplify(skins[i].sharedMesh, slots, who, EvacueeTriangles, true, key, true), meshes + key + ".asset");
                shapes[i] = AssetDatabase.LoadAssetAtPath<Mesh>(meshes + key + ".asset");
            }
            System.Action dress = () =>
            {
                for (var i = 0; i < skins.Length; i++)
                {
                    Dress(skins[i], shapes[i], mats[i]);
                    skins[i].shadowCastingMode = ShadowCastingMode.On;
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skins[i]);
                }
            };
            dress();
            var animator = body.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var rig = Measure(root, body, animator, skins, who.Name.Contains("Female"));
            // 測るために動かしたボーンを模型の素へ戻す（残すとボーンの数だけ上書きがシーンに残る）
            foreach (var t in body.GetComponentsInChildren<Transform>(true))
                if (t != body.transform && PrefabUtility.GetCorrespondingObjectFromSource(t) != null)
                    PrefabUtility.RevertObjectOverride(t, InteractionMode.AutomatedAction);
            dress();
            body.transform.localPosition = Vector3.zero;
            PrefabUtility.RecordPrefabInstancePropertyModifications(body.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            return rig;
        }

        /// <summary>立ち・歩き・走りのクリップを揃え、一周期の歩幅と靴の裏の高さを測る。測り終えたら動きの部品は外す</summary>
        internal static StagedActor.Rig Measure(Transform root, GameObject body, Animator animator, SkinnedMeshRenderer[] skins, bool female)
        {
            var clips = new[] { BuildDiveCast.Clip(female, "Idle"), BuildDiveCast.Clip(female, "Walk"), BuildDiveCast.Clip(female, "Run") };
            var motion = root.gameObject.AddComponent<PersonMotion>();
            RigWalker(motion, animator, body.transform, clips, Vector3.zero, new float[0], 2.4f, 0f);
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };
            var walk = BuildDive.FigureStride(root, body, motion, clips[0], clips[1], 1f, feet);
            var run = BuildDive.FigureStride(root, body, motion, clips[0], clips[2], 1f, feet, true);
            motion.Sample(clips[0], 0f);
            var seat = new Vector3(0f, -Lowest(root, skins), 0f);
            Object.DestroyImmediate(motion);
            return new StagedActor.Rig
            {
                animator = animator,
                body = body.transform,
                seat = seat,
                clips = clips,
                strides = new[] { 0f, walk, run },
            };
        }

        static Material EvacueeMat(RocketboxMob who, string slot, string folder, string textures)
        {
            var hair = slot == who.HairSlot || slot == who.GlassesSlot;
            var file = slot == who.GlassesSlot ? who.GlassesSrc : hair ? who.HairSrc : slot == who.HeadSlot ? who.HeadSrc : slot == who.BodySlot ? who.BodySrc : null;
            if (file == null) throw new System.InvalidOperationException("面の組のマテリアルが決まらない: " + who.Name + " の " + slot);
            var name = "Evacuee_" + slot;
            var small = Shrink(file, textures + name + ".png", 256, hair, slot == who.BodySlot);
            return Save(BuildRocketboxProtagonist.Lit(name, small, hair ? 0.34f : 0.12f, hair), folder + name + ".mat");
        }

        /// <summary>青い服を灰へ寄せる。青い上着は姉妹だけの色なので、群衆には残さない</summary>
        static Color Quiet(Color c)
        {
            float h, s, v;
            Color.RGBToHSV(c, out h, out s, out v);
            var blue = Mathf.Clamp01(1f - Mathf.Abs(h - 0.60f) / 0.12f) * 1.6f;
            var quiet = Color.HSVToRGB(h, s * (1f - 0.8f * Mathf.Clamp01(blue)), v);
            quiet.a = c.a;
            return quiet;
        }

        /// <summary>PNG を一辺 size の写しに縮めて書く。quiet で服の青を抜く</summary>
        internal static Texture2D Shrink(string from, string to, int size, bool alpha, bool quiet = false)
        {
            var full = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            full.LoadImage(File.ReadAllBytes(from));
            var px = full.GetPixels32();
            int w = full.width, h = full.height;
            Object.DestroyImmediate(full);
            var small = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var made = new Color32[size * size];
            for (var y = 0; y < size; y++)
                for (var x = 0; x < size; x++)
                {
                    int x0 = x * w / size, x1 = Mathf.Max(x0 + 1, (x + 1) * w / size);
                    int y0 = y * h / size, y1 = Mathf.Max(y0 + 1, (y + 1) * h / size);
                    float r = 0f, g = 0f, b = 0f, a = 0f, n = 0f, sum = 0f;
                    for (var j = y0; j < y1; j++)
                        for (var i = x0; i < x1; i++)
                        {
                            var c = px[j * w + i];
                            // 透けた所の色を混ぜると、髪の縁が白く浮く
                            var k = alpha ? c.a + 0.5f : 1f;
                            r += c.r * k; g += c.g * k; b += c.b * k; a += c.a; sum += k; n += 1f;
                        }
                    var mean = new Color32((byte)(r / sum), (byte)(g / sum), (byte)(b / sum), alpha ? (byte)(a / n) : (byte)255);
                    made[y * size + x] = quiet ? (Color32)Quiet(mean) : mean;
                }
            small.SetPixels32(made);
            File.WriteAllBytes(to, small.EncodeToPNG());
            Object.DestroyImmediate(small);
            AssetDatabase.ImportAsset(to, ImportAssetOptions.ForceSynchronousImport);
            var imp = (TextureImporter)AssetImporter.GetAtPath(to);
            if (imp.maxTextureSize != size || imp.alphaIsTransparency != alpha)
            {
                imp.maxTextureSize = size;
                imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                imp.alphaIsTransparency = alpha;
                imp.mipmapEnabled = true;
                imp.mipMapsPreserveCoverage = alpha;
                imp.alphaTestReferenceValue = 0.45f;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(to);
        }
    }
}
