using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 人の関節の動きを1こまずつ書き出す。関節が柔らかく曲がって見える所や、揺れ続けて見える所の原因を数字で探すための道具。
    ///
    /// 1行が1人の1こま。体の根と <see cref="Bones"/> の、世界の位置と向きをそのまま書く。角や速さの計算は書き出した後で行う。
    /// 同じ秒をしぐさの一部を切った形でも書き出すので、どのしぐさがどれだけ曲げているかを引き算で出せる
    /// </summary>
    public static class MotionBones
    {
        public static readonly HumanBodyBones[] Bones =
        {
            HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
            HumanBodyBones.LeftShoulder, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
            HumanBodyBones.RightShoulder, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot, HumanBodyBones.LeftToes,
            HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.RightToes,
        };

        /// <summary>一人ぶんのボーン。束ねた姿勢の向き（模型の根から見た向き）も持つ</summary>
        public sealed class Body
        {
            public readonly Transform root;
            readonly Transform[] bones = new Transform[Bones.Length];
            readonly Quaternion[] binds = new Quaternion[Bones.Length];

            public Body(Animator an, Transform root)
            {
                this.root = root;
                for (var i = 0; i < Bones.Length; i++) { bones[i] = an.GetBoneTransform(Bones[i]); binds[i] = Quaternion.identity; }
                SkinnedMeshRenderer most = null;
                foreach (var smr in an.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr.sharedMesh != null && (most == null || smr.bones.Length > most.bones.Length)) most = smr;
                if (most == null) return;
                var turn = Quaternion.Inverse(root.rotation) * most.transform.rotation;
                var poses = most.sharedMesh.bindposes;
                for (var i = 0; i < Bones.Length; i++)
                {
                    var k = Array.IndexOf(most.bones, bones[i]);
                    if (k >= 0 && k < poses.Length) binds[i] = turn * poses[k].inverse.rotation;
                }
            }

            public Vector3 At(HumanBodyBones bone) { var t = bones[Array.IndexOf(Bones, bone)]; return t != null ? t.position : root.position; }

            public void Bind(StringBuilder to) { foreach (var q in binds) Put(to, q); }

            public void Row(StringBuilder to)
            {
                Put(to, root.position);
                Put(to, root.rotation);
                foreach (var t in bones)
                {
                    Put(to, t != null ? t.position : Vector3.zero);
                    Put(to, t != null ? t.rotation : Quaternion.identity);
                }
            }
        }

        static void Put(StringBuilder to, Vector3 v) { to.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.00000}\t{1:0.00000}\t{2:0.00000}", v.x, v.y, v.z); }
        static void Put(StringBuilder to, Quaternion q) { to.AppendFormat(CultureInfo.InvariantCulture, "\t{0:0.000000}\t{1:0.000000}\t{2:0.000000}\t{3:0.000000}", q.x, q.y, q.z, q.w); }

        // ---- 冒頭の回想 ------------------------------------------------------------------

        /// <summary>切り分けの形。名と、切るしぐさ</summary>
        static readonly Dictionary<string, StagedActor.Kind[]> Without = new Dictionary<string, StagedActor.Kind[]>
        {
            { "all", new StagedActor.Kind[0] },
            { "clip", (StagedActor.Kind[])Enum.GetValues(typeof(StagedActor.Kind)) },
            { "noTremble", new[] { StagedActor.Kind.Tremble } },
            { "noLean", new[] { StagedActor.Kind.Lean, StagedActor.Kind.Head } },
            { "noKneel", new[] { StagedActor.Kind.Kneel, StagedActor.Kind.Fall } },
            { "noHands", new[] { StagedActor.Kind.Reach, StagedActor.Kind.Nape, StagedActor.Kind.Shield } },
        };

        /// <summary>
        /// 回想の人を書き出して撮る。cuts はカットの番号（1 から。空なら全部）、forms は切り分けの形、
        /// film は絵を撮る形（空なら撮らない）、sides は横から撮る人の数
        /// </summary>
        public static string Prologue(string dir, string cuts, string forms, string film, int sides)
        {
            EditorUtility.audioMasterMute = true;
            Directory.CreateDirectory(dir);
            var log = new StringBuilder();
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var d = CheckPrologue.Open();
            var rows = new StringBuilder();
            var binds = new StringBuilder();
            var plan = new StringBuilder();
            try
            {
                for (var i = 0; i < PrologueBeats.Count; i++)
                {
                    if (cuts.Length > 0 && Array.IndexOf(cuts.Split(','), "" + (i + 1)) < 0) continue;
                    var cut = (PrologueCut)i;
                    var from = PrologueBeats.From(cut);
                    d.Apply(from + 1e-3f);
                    var shot = d.Shots[i];
                    if (shot.cast.Length == 0) continue;
                    var n = Mathf.RoundToInt(PrologueBeats.Length(cut) * PrologueBeats.Fps);
                    var bodies = new Body[shot.cast.Length];
                    var kept = new StagedActor.Act[shot.cast.Length][];
                    var grounded = new bool[shot.cast.Length];
                    var size = new float[shot.cast.Length];
                    for (var a = 0; a < bodies.Length; a++)
                    {
                        var actor = shot.cast[a];
                        bodies[a] = new Body(actor.Model.animator, actor.Model.body);
                        kept[a] = actor.Script.acts;
                        grounded[a] = actor.Script.grounded;
                        binds.Append(i + 1).Append('\t').Append(a).Append('\t').Append(actor.name);
                        bodies[a].Bind(binds);
                        binds.AppendLine();
                        plan.AppendLine(string.Format("{0}\t{1}\t{2}\tsmooth {3} lag {4:0.00} grounded {5} mirrored {6}", i + 1, a, actor.name, actor.Script.smooth, actor.Script.lag, actor.Script.grounded, actor.Model.mirrored));
                        foreach (var s in actor.Script.steps) plan.AppendLine(string.Format("\t\tstep {0:0.00} {1} {2} fade {3:0.00} rate {4:0.00}", s.at, actor.Model.clips[s.clip] != null ? actor.Model.clips[s.clip].name : "-", s.play, s.fade, s.rate));
                        foreach (var x in actor.Script.acts) plan.AppendLine(string.Format("\t\tact {0} at {1:0.00} rise {2:0.00} hold {3:0.00} fall {4:0.00} x{5:0.0} {6} {7}", x.kind, x.at, x.rise, x.hold, x.fall, x.amount, x.left ? "左" : "", x.a));
                    }
                    // 出したばかりの体は、一度描くまでクリップの姿勢がボーンへ書かれない。書かれないまま測ると、しぐさが前のこまの上に重なり続ける
                    var lens = TitleShots.Main().transform;
                    Shoot(Path.Combine(dir, "warm.png"), lens.position, lens.rotation, false, 0f);
                    foreach (var form in forms.Split(','))
                    {
                        var off = Without[form];
                        for (var a = 0; a < bodies.Length; a++)
                        {
                            var actor = shot.cast[a];
                            actor.Script.acts = Array.FindAll(kept[a], x => Array.IndexOf(off, x.kind) < 0);
                            actor.Script.grounded = grounded[a] && Array.IndexOf(off, StagedActor.Kind.Kneel) < 0;
                        }
                        for (var k = 0; k < n; k++)
                            for (var a = 0; a < bodies.Length; a++)
                            {
                                var actor = shot.cast[a];
                                // こまは人ごとにずれているので、どの人も次へ替わる前の、同じ秒で読む。根がなめらかに進む人どうしの隔たりが、画面と同じになる
                                var t = (k + 0.99f) / PrologueBeats.Fps + shot.carried;
                                actor.Pose(t, shot.held);
                                var clock = shot.held >= 0f ? shot.held : t;
                                var fading = false;
                                for (var s = 1; s < actor.Script.steps.Length; s++) fading |= clock >= actor.Script.steps[s].at && clock <= actor.Script.steps[s].at + actor.Script.steps[s].fade + 0.09f;
                                rows.Append(form).Append('\t').Append(i + 1).Append('\t').Append(a).Append('\t').Append(actor.name).Append('\t').Append(k).Append('\t').Append(fading ? 1 : 0).Append('\t').Append(actor.Script.smooth ? 1 : 0);
                                bodies[a].Row(rows);
                                rows.AppendLine();
                                if (form == "all") size[a] += Seen(d.GetComponentInChildren<Camera>(true) != null ? d.GetComponentInChildren<Camera>(true) : TitleShots.Main(), bodies[a]);
                            }
                        if (Array.IndexOf(film.Split(','), form) >= 0)
                        {
                            var folder = Path.Combine(dir, string.Format("c{0:00}_{1}", i + 1, form));
                            Directory.CreateDirectory(folder);
                            for (var k = -1; k < n * 2; k++)
                            {
                                d.Apply(from + (Mathf.Max(k, 0) + 0.5f) / (PrologueBeats.Fps * 2f));
                                var eye = TitleShots.Main().transform;
                                // 出したばかりの人は一度描くまで前の姿勢で写るので、初めの1枚は捨てる
                                Shoot(k < 0 ? Path.Combine(dir, "warm.png") : Path.Combine(folder, string.Format("eye_{0:000}.png", k)), eye.position, eye.rotation, false, 0f);
                            }
                            var order = new int[size.Length];
                            for (var a = 0; a < order.Length; a++) order[a] = a;
                            Array.Sort(order, (x, y) => size[y].CompareTo(size[x]));
                            for (var o = 0; o < Mathf.Min(sides, order.Length); o++)
                            {
                                var a = order[o];
                                var actor = shot.cast[a];
                                log.AppendLine(string.Format("カット{0} {1}: 横から {2} {3}（画面での大きさ {4:0.00}）", i + 1, form, a, actor.name, size[a] / n));
                                var hidden = new List<Renderer>();
                                foreach (var other in shot.cast)
                                    if (other != actor)
                                        foreach (var r in other.Model.body.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; hidden.Add(r); }
                                var turn = Quaternion.identity;
                                for (var k = -1; k < n; k++)
                                {
                                    actor.Pose((Mathf.Max(k, 0) + actor.Script.lag) / PrologueBeats.Fps + 2e-3f + shot.carried, shot.held);
                                    if (k < 0) turn = actor.transform.rotation;
                                    var at = actor.transform.position + Vector3.up * 0.85f;
                                    // 路地では斜め前が箱に遮られるので、反対の側から見る
                                    foreach (var side in new[] { 90f, cut == PrologueCut.Fallen ? -35f : 35f })
                                    {
                                        var p = at + turn * Quaternion.Euler(0f, side, 0f) * Vector3.forward * 2.4f + Vector3.up * 0.15f;
                                        Shoot(k < 0 ? Path.Combine(dir, "warm.png") : Path.Combine(folder, string.Format("{0}{1}_{2:000}.jpg", side > 60f ? "side" : "front", o, k)), p, Quaternion.LookRotation(at - p), true, 50f);
                                    }
                                }
                                foreach (var r in hidden) r.enabled = true;
                            }
                        }
                    }
                    for (var a = 0; a < bodies.Length; a++) { shot.cast[a].Script.acts = kept[a]; shot.cast[a].Script.grounded = grounded[a]; }
                }
                d.Drop();
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                Shader.SetGlobalFloat(LostColor.GlobalName, 0f);
                File.WriteAllText(Path.Combine(dir, "rows.tsv"), rows.ToString());
                File.WriteAllText(Path.Combine(dir, "binds.tsv"), binds.ToString());
                File.WriteAllText(Path.Combine(dir, "plan.txt"), plan.ToString());
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            return log.ToString();
        }

        /// <summary>画面の高さに対する、写っている頭から足までの長さ。写っていなければ 0</summary>
        static float Seen(Camera cam, Body body)
        {
            var head = cam.WorldToViewportPoint(body.At(HumanBodyBones.Head));
            var hips = cam.WorldToViewportPoint(body.At(HumanBodyBones.Hips));
            Func<Vector3, bool> within = p => p.z > 0.1f && p.x > 0f && p.x < 1f && p.y > 0f && p.y < 1f;
            return within(head) || within(hips) ? Mathf.Min(1f, Vector3.Distance(head, new Vector3(hips.x, hips.y, head.z)) * 2f) : 0f;
        }

        static readonly MethodInfo Look = typeof(PeopleShots).GetMethod("Look", BindingFlags.Static | BindingFlags.NonPublic);

        /// <summary>1枚撮る。plain なら画面のフィルターを通さず 640×360 で書く</summary>
        public static void Shoot(string path, Vector3 at, Quaternion turn, bool plain, float fov)
        {
            var t = (Texture2D)Look.Invoke(null, new object[] { at, turn, plain, fov, null });
            if (plain && t.width > 640) t = Shrink(t, 640, 360);
            File.WriteAllBytes(path, plain ? t.EncodeToJPG(88) : t.EncodeToPNG());
            Object.DestroyImmediate(t);
        }

        static Texture2D Shrink(Texture2D from, int w, int h)
        {
            var rt = RenderTexture.GetTemporary(w, h, 0);
            var kept = RenderTexture.active;
            from.filterMode = FilterMode.Bilinear;
            Graphics.Blit(from, rt);
            RenderTexture.active = rt;
            var to = new Texture2D(w, h, TextureFormat.RGB24, false);
            to.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            to.Apply();
            RenderTexture.active = kept;
            RenderTexture.ReleaseTemporary(rt);
            Object.DestroyImmediate(from);
            return to;
        }
    }
}
