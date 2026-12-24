using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools.Rocketbox
{
    /// <summary>
    /// モーションキャプチャーの BVH を、Rocketbox の人の Humanoid の動きへ移す。
    ///
    /// 読むのは CMU のデータを MotionBuilder の名前に直した BVH（cgspeed の 2010 年の変換）。初めのこまが T の字。
    /// T の字の形で元の人の Avatar を作り、一こまずつ筋肉の値を読んで Rocketbox の体へ置く。
    /// 脚の長さの比が人ごとに違うので、筋肉の値だけでは着いている足が滑る。元のつま先の動きを体の大きさの比で写し、足首を IK で合わせてから読み直す。
    ///
    /// 歩きと走りは一周期を切り出して輪にする。進む分は抜き、一周期で進む距離を <see cref="Result.Stride"/> で返す。
    /// 周期の頭は <see cref="PersonMotion"/> の歩きと走りの混ぜ方に揃える（<see cref="LeadAt"/>）
    /// </summary>
    public static class BvhMotion
    {
        public const float Fps = 30f;
        /// <summary>まっすぐ立った時に、腰が足首より前に出る幅（m）</summary>
        const float HipsAhead = 0.04f;
        /// <summary>間引くこまの、筋肉の値の幅。計測の細かい揺れまで持つと一本が何 MB にもなる（0.003 は関節で 0.3 度ほど）</summary>
        const float Tolerance = 0.003f;
        /// <summary>脚のほかの筋肉の値で、落としてよいずれ。脚のずれは足の滑りになるが、腕や背のずれは見えない</summary>
        const float Loose = 0.01f;

        /// <summary>
        /// 保存した動きから、エディタで編集するためのカーブの写しを消す。動きそのもののカーブと同じ中身で、ファイルの半分を占める
        /// </summary>
        public static AnimationClip Slim(AnimationClip clip)
        {
            var it = new SerializedObject(clip);
            it.FindProperty("m_EditorCurves").ClearArray();
            it.FindProperty("m_EulerEditorCurves").ClearArray();
            it.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(clip);
            AssetDatabase.SaveAssets();
            var path = AssetDatabase.GetAssetPath(clip);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            return AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        }

        /// <summary>子どもの歩きと走りの速さ。大人の動きに対する比</summary>
        public const float ChildPace = 1.15f;
        const string MocapFolder = "Assets/Animation/Humanoid/Mocap/";

        /// <summary>基本の歩きと走りのパス。gait は Walk・Run</summary>
        public static string GaitPath(bool child, string gait)
        {
            return MocapFolder + (gait == "Run" ? "run" : "walk") + (child ? "Child" : "") + ".anim";
        }

        /// <summary>大人の基本の歩きと走りを <see cref="ChildPace"/> 倍の速さにした、子どもの動きを書く</summary>
        [MenuItem("HalfAware/Dive people/Quicken the children's gaits")]
        public static void QuickenChildren()
        {
            foreach (var gait in new[] { "Walk", "Run" })
            {
                var from = AssetDatabase.LoadAssetAtPath<AnimationClip>(GaitPath(false, gait));
                var path = GaitPath(true, gait);
                var clip = Object.Instantiate(from);
                clip.name = Path.GetFileNameWithoutExtension(path);
                var end = from.length / ChildPace;
                foreach (var bind in AnimationUtility.GetCurveBindings(from))
                {
                    var keys = AnimationUtility.GetEditorCurve(from, bind).keys;
                    for (var i = 0; i < keys.Length; i++)
                    {
                        keys[i].time /= ChildPace;
                        keys[i].inTangent *= ChildPace;
                        keys[i].outTangent *= ChildPace;
                    }
                    AnimationUtility.SetEditorCurve(clip, bind, new AnimationCurve(keys));
                }
                var set = AnimationUtility.GetAnimationClipSettings(from);
                set.stopTime = end;
                AnimationUtility.SetAnimationClipSettings(clip, set);
                clip = Slim(RocketboxRetarget.Write(clip, path));
                Debug.Log(path + " " + from.length.ToString("0.000") + " 秒から " + clip.length.ToString("0.000") + " 秒");
            }
        }

        /// <summary>動きを folder に書き、同じフォルダーの表（<see cref="MocapTable"/>）の行も書く</summary>
        public static AnimationClip Save(Result made, Kind kind, string folder)
        {
            Directory.CreateDirectory(folder);
            var name = made.Clip.name;
            var clip = made.Clip = Slim(RocketboxRetarget.Write(made.Clip, folder + "/" + name + ".anim"));
            var path = folder + "/MocapTable.asset";
            var table = AssetDatabase.LoadAssetAtPath<MocapTable>(path);
            if (table == null) AssetDatabase.CreateAsset(table = ScriptableObject.CreateInstance<MocapTable>(), path);
            var rows = new List<MocapTable.Entry>(table.entries);
            rows.RemoveAll(e => e.clip == null || e.clip == clip);
            rows.Add(new MocapTable.Entry
            {
                clip = clip, loop = kind != Kind.Once, stride = made.Stride, travel = made.Travel, turn = made.Turn,
                stand = new Vector2(made.Offset.x, made.Offset.z), yaw = made.Yaw, humanScale = made.HumanScale,
            });
            rows.Sort((a, b) => string.CompareOrdinal(a.clip.name, b.clip.name));
            table.entries = rows.ToArray();
            EditorUtility.SetDirty(table);
            AssetDatabase.SaveAssets();
            return clip;
        }

        static float Allowed(string muscle)
        {
            return muscle.Contains("Leg") || muscle.Contains("Foot") || muscle.Contains("Toes") ? Tolerance : Loose;
        }
        /// <summary>
        /// 体を起こしているあいだの顔の上下の向き（度。負で下）。T の字のこまの首の角度は変換した人の見積もりで、
        /// そのまま移すと顎が上がるので、録画ごとに真ん中の値をここへ揃える
        /// </summary>
        const float LevelFace = -3f;
        /// <summary>CMU の長さの単位を m へ直す値（1 単位が 1/0.45 インチ）</summary>
        public const float Unit = 0.0254f / 0.45f;

        public enum Kind
        {
            /// <summary>一周期を切り出して輪にする</summary>
            Walk, Run,
            /// <summary>その場の動きを輪にする</summary>
            Stand,
            /// <summary>一度だけ流す。進む分も残す</summary>
            Once,
        }

        /// <summary>左足が最も前へ出る周期。今の歩きと走りの値（PersonMotion.RunLead の説明を参照）</summary>
        static float LeadAt(Kind kind) { return kind == Kind.Run ? 0.39f : 0.03f; }

        public sealed class Result
        {
            public AnimationClip Clip;
            /// <summary>一周期で進む距離（模型の縮尺が 1 の時の m）</summary>
            public float Stride;
            /// <summary>切り出した所（元の動きの秒）</summary>
            public float From, To;
            /// <summary>輪の始めと終わりの差。関節の平均と最大（度）、腰の高さ（m）</summary>
            public float SeamMean, SeamMost, SeamHeight;
            public string SeamBone = "";
            /// <summary>体の大きさの比と、脚の伸びに合わせて下げた腰（m。上げたら負）</summary>
            public float Scale, Drop;
            /// <summary>体を起こしているこまの顔の上下の向きの、真ん中の値からの差。この分だけ顔を下げる（度）</summary>
            public float Nod;
            /// <summary>元のデータの癖で前へ出ている腰を戻した幅（m）</summary>
            public float Back;
            /// <summary>測った床の高さ（元の m。左、右）と、測れたこまの数</summary>
            public Vector2 Floor, Stops;
            /// <summary>立つ膝を伸ばすために腰を上げた最大（m）と、つなぎ目の秒</summary>
            public float Raise;
            public readonly List<float> Joins = new List<float>();
            /// <summary>足首が目当てに届かなかった最大（m）</summary>
            public float Miss;
            /// <summary>歩きで足の間を広げた幅（m）と、左右のつま先を外へ回した角度（度）</summary>
            public Vector3 Parted;
            /// <summary>始めのこまの、録画の中の場所と、そこでの向きを前へ直す回し</summary>
            public Vector3 Origin;
            public Quaternion Facing = Quaternion.identity;
            /// <summary>二人の動きの二人目の、始めのこまの場所（一人目から見た m。模型の縮尺が 1 の時）と向き（度）</summary>
            public Vector3 Offset;
            public float Yaw;
            /// <summary>始めから終わりまでに腰が動く量（始めの向きから見た右と前。m）と、体の向きの変わり（度）、移した体の humanScale</summary>
            public Vector2 Travel;
            public float Turn, HumanScale;
            /// <summary>合わせた手が、目当てに届かなかった最大（m）</summary>
            public float Gap;
        }

        /// <summary>
        /// 実際の一秒のこま数。どのファイルも 120 と名乗るが、被験者 141 と 143 は 60 で撮ってある
        /// （120 と読むと走りが倍の速さになり、宙に浮いた腰の落ち方が重力の 4 倍になる）
        /// </summary>
        public static float RateOf(string path)
        {
            var subject = Path.GetFileName(path).Split('_')[0];
            return subject == "141" || subject == "143" ? 60f : 120f;
        }

        /// <summary>元の動きの一区間</summary>
        sealed class Part
        {
            public string path;
            public float from, to, speed = 1f;
            public bool exact, mirror;
        }

        /// <summary>
        /// 区間の並びを読む。<c>16_33@0-1.5+79_72@0.1-2.5*1.4</c> のように書く。@ が無ければ全体、* は速さの倍率、
        /// 頭に ~ を付けると左右を入れ替える。f252-f388 のように書けば BVH のこまの番号（0 が T の字）で、歩きと走りはその間をそのまま一周期にする
        /// </summary>
        static List<Part> Parts(string spec, string folder)
        {
            var all = new List<Part>();
            foreach (var one in spec.Split('+'))
            {
                var t = one.Trim();
                var part = new Part { mirror = t.StartsWith("~", StringComparison.Ordinal) };
                if (part.mirror) t = t.Substring(1);
                var star = t.IndexOf('*');
                if (star >= 0) { part.speed = Num(t.Substring(star + 1)); t = t.Substring(0, star); }
                var at = t.IndexOf('@');
                part.path = Path.Combine(folder, (at < 0 ? t : t.Substring(0, at)) + ".bvh");
                if (at >= 0)
                {
                    var range = t.Substring(at + 1).Split('-');
                    part.exact = range[0][0] == 'f';
                    var rate = RateOf(part.path);
                    part.from = part.exact ? (Num(range[0].Substring(1)) - 1f) / rate : Num(range[0]);
                    part.to = part.exact ? (Num(range[1].Substring(1)) - 1f) / rate : Num(range[1]);
                }
                all.Add(part);
            }
            return all;
        }

        /// <summary>体のこまごとの形。一秒に <see cref="Fps"/> こま</summary>
        sealed class Strip
        {
            public readonly List<Vector3> at = new List<Vector3>();
            public readonly List<Quaternion> turn = new List<Quaternion>();
            public readonly List<float[]> muscles = new List<float[]>();
            public int Count { get { return at.Count; } }

            public void Cut(int from, int n)
            {
                at.RemoveRange(from, n);
                turn.RemoveRange(from, n);
                muscles.RemoveRange(from, n);
            }

            public void Add(Vector3 p, Quaternion q, float[] m)
            {
                if (turn.Count > 0 && Quaternion.Dot(q, turn[turn.Count - 1]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                at.Add(p);
                turn.Add(q);
                muscles.Add(m);
            }
        }

        // ---- 読む -----------------------------------------------------------------

        sealed class Bone
        {
            public string name;
            public int parent;
            public Vector3 offset;
            public string[] channels = new string[0];
            public Transform at;
            public Quaternion[] turn;
        }

        sealed class Take
        {
            public readonly List<Bone> bones = new List<Bone>();
            public Vector3[] hips;
            public float step;
            public int Count { get { return hips.Length; } }
        }

        static float Num(string s) { return float.Parse(s, CultureInfo.InvariantCulture); }

        static string Swap(string name)
        {
            return name.StartsWith("Left", StringComparison.Ordinal) ? "Right" + name.Substring(4)
                : name.StartsWith("Right", StringComparison.Ordinal) ? "Left" + name.Substring(5)
                : name == "LThumb" ? "RThumb" : name == "RThumb" ? "LThumb" : name;
        }

        /// <summary>右手系から左手系へ、左右を裏返して読む</summary>
        static Take Read(string path, bool mirror)
        {
            // もう一度裏返して左右の名前を入れ替えると、左右を入れ替えた人になる
            var side = mirror ? 1f : -1f;
            var take = new Take();
            var open = new Stack<int>();
            var lines = File.ReadAllLines(path);
            var i = 0;
            for (; !lines[i].StartsWith("MOTION", StringComparison.Ordinal); i++)
            {
                var w = lines[i].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (w.Length == 0) continue;
                switch (w[0])
                {
                    case "ROOT":
                    case "JOINT":
                    case "End":
                        take.bones.Add(new Bone { name = w[0] == "End" ? take.bones[open.Peek()].name + "End" : mirror ? Swap(w[1]) : w[1], parent = open.Count > 0 ? open.Peek() : -1 });
                        open.Push(take.bones.Count - 1);
                        break;
                    case "OFFSET":
                        take.bones[open.Peek()].offset = new Vector3(side * Num(w[1]), Num(w[2]), Num(w[3])) * Unit;
                        break;
                    case "CHANNELS":
                        take.bones[open.Peek()].channels = w.Skip(2).ToArray();
                        break;
                    case "}":
                        open.Pop();
                        break;
                }
            }
            var rows = new List<string>();
            for (var n = i + 3; n < lines.Length; n++) if (lines[n].Trim().Length > 0) rows.Add(lines[n]);
            take.hips = new Vector3[rows.Count];
            foreach (var b in take.bones) b.turn = new Quaternion[rows.Count];
            for (var f = 0; f < rows.Count; f++)
            {
                var v = rows[f].Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                var c = 0;
                foreach (var b in take.bones)
                {
                    var q = Quaternion.identity;
                    var p = Vector3.zero;
                    foreach (var ch in b.channels)
                    {
                        var x = Num(v[c++]);
                        switch (ch)
                        {
                            case "Xposition": p.x = side * x; break;
                            case "Yposition": p.y = x; break;
                            case "Zposition": p.z = x; break;
                            case "Xrotation": q *= Quaternion.AngleAxis(x, Vector3.right); break;
                            case "Yrotation": q *= Quaternion.AngleAxis(side * x, Vector3.up); break;
                            case "Zrotation": q *= Quaternion.AngleAxis(side * x, Vector3.forward); break;
                        }
                    }
                    b.turn[f] = q;
                    if (b.parent < 0) take.hips[f] = p * Unit;
                }
            }
            return take;
        }

        /// <summary>Humanoid の名前と BVH のボーン。CMU の LowerBack は腰と、Neck は胸と同じ所にあるので使わず、動きは子のボーンに含まれる</summary>
        static readonly string[,] Names =
        {
            { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine1" }, { "Neck", "Neck1" }, { "Head", "Head" },
            { "LeftUpperLeg", "LeftUpLeg" }, { "LeftLowerLeg", "LeftLeg" }, { "LeftFoot", "LeftFoot" }, { "LeftToes", "LeftToeBase" },
            { "RightUpperLeg", "RightUpLeg" }, { "RightLowerLeg", "RightLeg" }, { "RightFoot", "RightFoot" }, { "RightToes", "RightToeBase" },
            { "LeftUpperArm", "LeftArm" }, { "LeftLowerArm", "LeftForeArm" }, { "LeftHand", "LeftHand" },
            { "RightUpperArm", "RightArm" }, { "RightLowerArm", "RightForeArm" }, { "RightHand", "RightHand" },
        };

        /// <summary>T の字のこまの形でボーンを組み、Avatar を作る</summary>
        static Avatar Stand(Take take, GameObject root)
        {
            foreach (var b in take.bones)
            {
                b.at = new GameObject(b.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                b.at.SetParent(b.parent < 0 ? root.transform : take.bones[b.parent].at, false);
                b.at.localPosition = b.parent < 0 ? new Vector3(0f, take.hips[0].y, 0f) : b.offset;
                b.at.localRotation = b.turn[0];
            }
            var human = new HumanBone[Names.GetLength(0)];
            for (var i = 0; i < human.Length; i++)
                human[i] = new HumanBone { humanName = Names[i, 0], boneName = Names[i, 1], limit = new HumanLimit { useDefaultValues = true } };
            var skeleton = new List<SkeletonBone> { new SkeletonBone { name = root.name, rotation = Quaternion.identity, scale = Vector3.one } };
            foreach (var b in take.bones) skeleton.Add(new SkeletonBone { name = b.name, position = b.at.localPosition, rotation = b.at.localRotation, scale = Vector3.one });
            var avatar = AvatarBuilder.BuildHumanAvatar(root, new HumanDescription
            {
                human = human, skeleton = skeleton.ToArray(),
                upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f, armStretch = 0.05f, legStretch = 0.05f,
            });
            avatar.hideFlags = HideFlags.HideAndDontSave;
            if (!avatar.isValid || !avatar.isHuman) throw new InvalidOperationException("BVH の Avatar が作れない");
            return avatar;
        }

        // ---- 移す -----------------------------------------------------------------

        /// <summary>
        /// 区間の並び spec（<see cref="Parts"/>）を model の体へ移し、つないで一本にする。
        /// 歩きと走りは一区間だけで、範囲の中から始めと終わりの形が最も近い一周期を探す。
        /// pins は手の固定（<see cref="Pin"/>）
        /// </summary>
        public static Result Convert(string spec, string folder, string model, Kind kind, string name, string pins = "")
        {
            var made = new Result();
            using (var one = new Dresser(model, Chain(spec, folder, model, kind, made), kind, made, Pin.Read(pins), Vector3.zero, 0f))
            {
                for (var f = 0; f < one.Count; f++)
                {
                    one.Show(f);
                    one.Keep();
                }
                made.Clip = one.Clip(name);
            }
            return made;
        }

        /// <summary>
        /// 二人の動きを一緒に移す。二人目は、録画の中の一人目から見た場所に立たせる（<see cref="Result.Offset"/>、<see cref="Result.Yaw"/>）。
        /// spot に「横,前,向き」（m と度）を渡せばそこに立たせる。joints は手の合わせ方（<see cref="Joint"/>）
        /// </summary>
        public static Result[] ConvertPair(string[] specs, string folder, string[] models, Kind kind, string[] names, string joints, string spot = "")
        {
            var made = new[] { new Result(), new Result() };
            var strips = new Strip[2];
            for (var i = 0; i < 2; i++) strips[i] = Chain(specs[i], folder, models[i], kind, made[i]);
            if (string.IsNullOrEmpty(spot))
            {
                made[1].Offset = made[0].Facing * (made[1].Origin - made[0].Origin) * ((made[0].Scale + made[1].Scale) * 0.5f);
                made[1].Yaw = Mathf.DeltaAngle(0f, (made[0].Facing * Quaternion.Inverse(made[1].Facing)).eulerAngles.y);
            }
            else
            {
                var w = spot.Split(',');
                made[1].Offset = new Vector3(Num(w[0]), 0f, Num(w[1]));
                made[1].Yaw = Num(w[2]);
            }
            var none = new List<Pin>();
            using (var a = new Dresser(models[0], strips[0], kind, made[0], none, Vector3.zero, 0f))
            using (var b = new Dresser(models[1], strips[1], kind, made[1], none, made[1].Offset, made[1].Yaw))
            {
                var all = Joint.Read(joints, a, b);
                var count = Mathf.Min(a.Count, b.Count);
                for (var f = 0; f < count; f++)
                {
                    a.Show(f);
                    b.Show(f);
                    // 手を合わせる間だけ二人を並べる。動きに場所と向きを含めると、並べる側がもう一度掛けて二重になる
                    b.Stand(true);
                    foreach (var joint in all) made[0].Gap = Mathf.Max(made[0].Gap, joint.Set(f / Fps, (count - 1) / Fps));
                    b.Stand(false);
                    a.Keep();
                    b.Keep();
                }
                made[0].Clip = a.Clip(names[0]);
                made[1].Clip = b.Clip(names[1]);
            }
            return made;
        }

        /// <summary>区間を順に移して、一本につなぐ</summary>
        static Strip Chain(string spec, string folder, string model, Kind kind, Result made)
        {
            Strip all = null;
            var parts = Parts(spec, folder);
            for (var i = 0; i < parts.Count; i++)
            {
                var one = Carry(parts[i], model, kind, made, i == 0);
                if (all == null) all = one;
                else Join(all, one, made, i == 1, i > 1 && i == parts.Count - 1);
            }
            return all;
        }

        /// <summary>一区間を体へ移す</summary>
        static Strip Carry(Part part, string model, Kind kind, Result made, bool first)
        {
            float from = part.from, to = part.to;
            var take = Read(part.path, part.mirror);
            take.step = 1f / RateOf(part.path) / part.speed;
            from /= part.speed;
            to /= part.speed;
            var root = new GameObject("Bvh") { hideFlags = HideFlags.HideAndDontSave };
            var body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
            foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
            Avatar avatar = null;
            HumanPoseHandler reads = null, writes = null;
            try
            {
                avatar = Stand(take, root);
                var srcAn = root.AddComponent<Animator>();
                srcAn.avatar = avatar;
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var an = body.GetComponent<Animator>();
                an.enabled = false;
                reads = new HumanPoseHandler(avatar, root.transform);
                writes = new HumanPoseHandler(an.avatar, body.transform);
                var legs = new[] { new Leg(take, an, true), new Leg(take, an, false) };

                // 初めのこまは T の字なので使わない
                var a = Mathf.Clamp(Mathf.RoundToInt(from / take.step) + 1, 1, take.Count - 2);
                var b = to <= 0f ? take.Count - 1 : Mathf.Clamp(Mathf.RoundToInt(to / take.step) + 1, a + 1, take.Count - 1);
                var cyclic = kind == Kind.Walk || kind == Kind.Run;
                if (cyclic && !part.exact) Cycle(take, ref a, ref b);
                made.From = (a - 1) * take.step * part.speed;
                made.To = (b - 1) * take.step * part.speed;
                Seam(take, a, b, made);

                made.Scale = (legs[0].Length + legs[1].Length) / (legs[0].SrcLength + legs[1].SrcLength);
                var travel = Flat(take.hips[b] - take.hips[a]);
                if (cyclic) made.Stride = travel.magnitude * made.Scale;
                var heading = cyclic || (kind == Kind.Once && travel.magnitude > 0.8f)
                    ? travel : Flat(take.bones[0].turn[a] * Quaternion.Inverse(take.bones[0].turn[0]) * Vector3.forward);
                var face = Quaternion.Inverse(Quaternion.LookRotation(heading));
                if (first)
                {
                    made.Origin = Flat(take.hips[a]);
                    made.Facing = face;
                }

                var frames = Mathf.Max(2, Mathf.RoundToInt((b - a) * take.step * Fps)) + 1;
                var shift = cyclic ? Lead(take, a, b, face, root.transform) - LeadAt(kind) : 0f;
                Action<int> pose = f =>
                {
                    var u = f / (float)(frames - 1);
                    if (cyclic) u = f == frames - 1 ? Mathf.Repeat(shift, 1f) : Mathf.Repeat(u + shift, 1f);
                    Place(take, root.transform, a, b, u, face, kind != Kind.Once);
                };

                Settle(take, legs, a, b, root.transform, face, kind != Kind.Once, kind == Kind.Run, made);
                if (kind == Kind.Walk) Widen(legs, frames, pose, made);
                // 脚が最も伸びるこまで伸び切るように、腰の高さを合わせる。足りなければ膝が伸びたまま足が届かず、余ればまっすぐ立っても膝が曲がる
                var hips = an.GetBoneTransform(HumanBodyBones.Hips);
                var up = Quaternion.Inverse(hips.rotation) * Vector3.up;
                var front = Quaternion.Inverse(hips.rotation) * Vector3.forward;
                made.Back = Ahead(take, legs, root.transform) * made.Scale;
                // 歩きと走りで大きく戻すと、後ろの脚に合わせて腰が下がり、着いた脚の膝が曲がる
                if (cyclic) made.Back = Mathf.Min(made.Back, 0.02f);
                var arms = new[] { new Arm(an, true), new Arm(an, false) };
                var face2 = new Face(an);
                var nods = new List<float>();
                var pull = new List<float>();
                for (var f = 0; f < frames; f++)
                {
                    pose(f);
                    Wear(reads, writes, made.Scale, hips, arms, up, front, made.Back, legs, 0f);
                    foreach (var leg in legs) pull.Add(leg.Lack(made.Scale));
                    if (Vector3.Dot(hips.root.up, (face2.Head.position - hips.position).normalized) > 0.94f) nods.Add(face2.Pitch());
                }
                pull.Sort();
                nods.Sort();
                made.Nod = nods.Count > 0 ? nods[nods.Count / 2] - LevelFace : 0f;
                made.Drop = Mathf.Clamp(pull[(int)((pull.Count - 1) * 0.97f)], -0.04f, 0.06f);

                var strip = new Strip();
                var human = new HumanPose();
                for (var f = 0; f < frames; f++)
                {
                    pose(f);
                    Wear(reads, writes, made.Scale, hips, arms, up, front, made.Back, legs, made.Drop);
                    foreach (var leg in legs) made.Miss = Mathf.Max(made.Miss, leg.Reach(made.Scale));
                    face2.Bow(made.Nod);
                    writes.GetHumanPose(ref human);
                    for (var m = 0; m < human.muscles.Length; m++)
                    {
                        float value;
                        if (RocketboxRetarget.Relaxed.Of(HumanTrait.MuscleName[m], out value)) human.muscles[m] = value;
                    }
                    strip.Add(human.bodyPosition, human.bodyRotation, (float[])human.muscles.Clone());
                }
                return strip;
            }
            finally
            {
                if (reads != null) reads.Dispose();
                if (writes != null) writes.Dispose();
                Object.DestroyImmediate(root);
                Object.DestroyImmediate(body);
                if (avatar != null) Object.DestroyImmediate(avatar);
            }
        }

        static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>つなぐ間に、踏んでいる足とみなす速さの上限。m/s</summary>
        const float JoinStill = 1.6f;
        /// <summary>つなぐ時に混ぜる秒</summary>
        const float JoinSeconds = 0.3f;

        /// <summary>つなぐ所を探す時に、端の区間を切ってよい秒。間に挟んだ区間と、二つだけの時の後の区間は、見せたい動きなので切らない</summary>
        const float TrimSeconds = 0.5f;

        /// <summary>
        /// 混ぜる n こまの脚の形が最も近くなるよう、前の区間の終わりと次の区間の始めを切る。
        /// 踏んでいる足が入れ替わったまま混ぜると、着いた足が床を滑る
        /// </summary>
        static void Trim(Strip a, Strip b, int n, bool first, bool final)
        {
            var legs = new List<int>();
            for (var m = 0; m < HumanTrait.MuscleCount; m++)
                if (HumanTrait.MuscleName[m].Contains("Leg") || HumanTrait.MuscleName[m].Contains("Foot")) legs.Add(m);
            int bestA = 0, bestB = 0;
            var best = float.MaxValue;
            for (var i = 0; i <= (first ? Mathf.RoundToInt(TrimSeconds * Fps) : 0) && a.Count - i > n * 2; i++)
                for (var k = 0; k <= (final ? Mathf.RoundToInt(TrimSeconds * Fps) : 0) && b.Count - k > n * 2; k++)
                {
                    var cost = (i + k) * 0.002f;
                    for (var f = 0; f < n; f++)
                        foreach (var m in legs)
                        {
                            var d = a.muscles[a.Count - i - n + f][m] - b.muscles[k + f][m];
                            cost += d * d / n;
                        }
                    if (cost >= best) continue;
                    best = cost;
                    bestA = i;
                    bestB = k;
                }
            a.Cut(a.Count - bestA, bestA);
            b.Cut(0, bestB);
        }

        /// <summary>倒れてから滑り終わるまでの秒</summary>
        const float SlipSeconds = 0.5f;

        /// <summary>体の水平の向き。うつぶせなら頭の方、あおむけなら足の方を前とみなす</summary>
        static Vector3 Heading(Quaternion body)
        {
            var ahead = body * Vector3.forward;
            return Flat(ahead) - Flat(body * Vector3.up) * ahead.y;
        }

        /// <summary>b を a の終わりへつなぐ。混ぜる間の真ん中で体の場所と水平の向きを揃え、姿勢はなだらかに混ぜる</summary>
        static void Join(Strip a, Strip b, Result made, bool first, bool final)
        {
            var n = Mathf.Min(Mathf.RoundToInt(JoinSeconds * Fps), Mathf.Min(a.Count, b.Count) - 1);
            Trim(a, b, n, first, final);
            var start = a.Count - n;
            var mid = n / 2;
            Vector3 fa = Heading(a.turn[start + mid]), fb = Heading(b.turn[mid]);
            var turn = Quaternion.FromToRotation(fb.normalized, fa.normalized);
            var move = Flat(a.at[start + mid]) - turn * Flat(b.at[mid]);
            made.Joins.Add(start / Fps);
            // 走っていて倒れる時は、倒れる動きが止まっていても、走ってきた勢いで少し先まで滑る
            var slip = Vector3.zero;
            if ((b.turn[n] * Vector3.up).y < 0.7f && start > 2)
                slip = (Flat(a.at[start] - a.at[start - 3]) - turn * Flat(b.at[mid + 1] - b.at[mid - 2])) * (Fps / 3f);
            var tail = new Strip();
            for (var i = 0; i < b.Count; i++)
            {
                var p = turn * b.at[i] + move;
                var late = Mathf.Clamp((i - mid) / (SlipSeconds * Fps), -0.5f, 1f);
                p += slip * (SlipSeconds * (late - 0.5f * late * Mathf.Abs(late)));
                var q = turn * b.turn[i];
                var m = b.muscles[i];
                if (i < n)
                {
                    var k = Mathf.SmoothStep(0f, 1f, (i + 1f) / (n + 1f));
                    p = Vector3.Lerp(a.at[start + i], p, k);
                    q = Quaternion.Slerp(a.turn[start + i], q, k);
                    var from = a.muscles[start + i];
                    m = (float[])m.Clone();
                    for (var x = 0; x < m.Length; x++) m[x] = Mathf.Lerp(from[x], m[x], k);
                }
                tail.Add(p, q, m);
            }
            a.Cut(start, n);
            for (var i = 0; i < tail.Count; i++) a.Add(tail.at[i], tail.turn[i], tail.muscles[i]);
        }

        /// <summary>体の側の脚一本。足首の場所を決めて、腿と脛を曲げ直す</summary>
        sealed class Limb
        {
            public readonly Transform hip, knee, foot, toe;
            readonly Vector3 hinge;
            readonly float rest;
            public readonly List<Vector3> feet = new List<Vector3>(), toes = new List<Vector3>();
            public readonly List<Quaternion> turns = new List<Quaternion>();
            /// <summary>こまごとの、着いた足を止めるためのずらし</summary>
            public Vector3[] hold;
            public bool[] on;

            public Limb(Animator an, bool left)
            {
                hip = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                knee = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                foot = an.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                toe = an.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                hinge = Quaternion.Inverse(hip.rotation) * Vector3.left;
                rest = toe.position.y;
            }

            public void Note() { feet.Add(foot.position); toes.Add(toe.position); turns.Add(foot.rotation); }

            /// <summary>つま先が床の近くで止まっているこまを探し、その間は真ん中の場所に留める。前後の数こまでなだらかに戻す</summary>
            public void Plant(bool loop, Vector3 stride, float still, List<float> joins)
            {
                var n = toes.Count;
                hold = new Vector3[n];
                on = new bool[n];
                // 輪では最後のこまが最初のこまと同じ形なので、周期は n - 1
                var round = loop ? n - 1 : n;
                Func<int, Vector3> at = i => !loop ? toes[Mathf.Clamp(i, 0, n - 1)] : toes[(i % round + round) % round] + stride * Mathf.Floor(i / (float)round) + stride * (((i % round + round) % round) / (float)round);
                for (var i = 0; i < round; i++)
                {
                    var v = Flat(at(i + 1) - at(i - 1)).magnitude * Fps * (loop || (i > 0 && i < n - 1) ? 0.5f : 1f);
                    // つなぐ間は、踏んでいる足も混ぜた分だけ動く
                    var most = joins.Exists(j => i / Fps > j - 0.1f && i / Fps < j + JoinSeconds + 0.1f) ? JoinStill : still;
                    on[i] = at(i).y - rest < 0.03f && v < most;
                }
                if (!loop)
                    foreach (var join in joins) Bridge(Mathf.RoundToInt(join * Fps), Mathf.RoundToInt((join + JoinSeconds) * Fps));
                Func<int, bool> down = i => loop ? on[(i % round + round) % round] : i >= 0 && i < n && on[i];
                for (var i = 0; i < round; i++)
                {
                    if (!on[i] || (down(i - 1) && (loop || i > 0))) continue;
                    var last = i;
                    while (down(last + 1) && last - i < round) last++;
                    if (last - i < 2 || last - i >= round) continue;
                    var xs = new List<float>();
                    var zs = new List<float>();
                    for (var k = i; k <= last; k++) { xs.Add(at(k).x); zs.Add(at(k).z); }
                    xs.Sort();
                    zs.Sort();
                    var anchor = new Vector3(xs[xs.Count / 2], 0f, zs[zs.Count / 2]);
                    const int ease = 3;
                    for (var k = i - ease; k <= last + ease; k++)
                    {
                        if (!loop && (k < 0 || k >= n)) continue;
                        var edge = Mathf.Clamp(k, i, last);
                        var w = 1f - Mathf.Abs(k - edge) / (ease + 1f);
                        var index = loop ? (k % round + round) % round : k;
                        if (k != edge && on[index]) continue;
                        hold[index] += (anchor - Flat(at(edge))) * w;
                    }
                }
                if (loop) { hold[n - 1] = hold[0]; on[n - 1] = on[0]; }
            }

            /// <summary>
            /// つなぐ間 a〜b も、踏んでいる足を踏んだままにする。前から踏んでいる足は次の区間でも踏むなら終わりまで、踏まないなら真ん中まで。
            /// 次の区間から踏む足は真ん中から。前後とも浮いている足には何もしない
            /// </summary>
            void Bridge(int a, int b)
            {
                Func<int, bool> any = i => { for (var k = i - 1; k <= i + 1; k++) if (k >= 0 && k < on.Length && on[k]) return true; return false; };
                bool before = any(a), after = any(b);
                var mid = (a + b) / 2;
                for (var i = Mathf.Max(0, before ? a : mid); i <= Mathf.Min(on.Length - 1, after ? b : mid) && (before || after); i++) on[i] = true;
            }

            /// <summary>膝が bend 度になるまで腰を上げられる幅（m）</summary>
            public float Room(int f, float bend)
            {
                float u = Vector3.Distance(hip.position, knee.position), l = Vector3.Distance(knee.position, foot.position);
                var most = Mathf.Sqrt(u * u + l * l + 2f * u * l * Mathf.Cos(bend * Mathf.Deg2Rad));
                var to = hip.position - (feet[f] + hold[f]);
                var flat = Flat(to).sqrMagnitude;
                return flat >= most * most ? 0f : Mathf.Sqrt(most * most - flat) - to.y;
            }

            /// <summary>膝の曲がり。度</summary>
            public float Knee() { return Vector3.Angle(knee.position - hip.position, foot.position - knee.position); }

            public void Set(int f) { Bend(hip, knee, foot, feet[f] + hold[f], turns[f], hinge); }
        }

        /// <summary>立っている間の、膝の曲がりの狙い（度）と、腰を上げる上限（m）。CMU のボーンの当てはめでは、立つ人の膝が 15〜35 度曲がって見える</summary>
        const float StandKnee = 5f, StandRaise = 0.05f;

        /// <summary>つないだ動きを体に着せる。着いた足を止める・立つ膝を伸ばす・手を固定する、の順で掛けて、こまごとに取っておく</summary>
        sealed class Dresser : IDisposable
        {
            readonly GameObject body;
            public readonly Animator an;
            readonly Transform hips;
            readonly Limb[] limbs;
            readonly List<Pin> pins;
            readonly Strip strip, done = new Strip();
            readonly HumanPoseHandler writes;
            readonly Kind kind;
            readonly float[] raise, sink;
            readonly Vector3 at;
            readonly float yaw;
            HumanPose human = new HumanPose { muscles = new float[HumanTrait.MuscleCount] };

            public int Count { get { return strip.Count; } }

            public Dresser(string model, Strip strip, Kind kind, Result made, List<Pin> pins, Vector3 at, float yaw)
            {
                this.strip = strip;
                this.kind = kind;
                this.pins = pins;
                body = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(model));
                foreach (var t in body.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
                an = body.GetComponent<Animator>();
                an.enabled = false;
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                hips = an.GetBoneTransform(HumanBodyBones.Hips);
                limbs = new[] { new Limb(an, true), new Limb(an, false) };
                foreach (var pin in pins) pin.Bind(an);
                Hands = new[] { new Pin(true), new Pin(false) };
                foreach (var hand in Hands) hand.Bind(an);
                this.at = at;
                this.yaw = yaw;
                writes = new HumanPoseHandler(an.avatar, body.transform);

                var loop = kind != Kind.Once;
                var n = strip.Count;
                var seat = new List<Vector3>();
                for (var f = 0; f < n; f++)
                {
                    Lay(f);
                    foreach (var limb in limbs) limb.Note();
                    seat.Add(hips.position);
                }
                made.HumanScale = an.humanScale;
                if (loop) made.Travel = new Vector2(0f, made.Stride);
                else
                {
                    var gone = seat[n - 1] - seat[0];
                    made.Travel = new Vector2(gone.x, gone.z);
                    // 横になって終わる動きは、体の前が上や下を向くので向きを測らない
                    if ((strip.turn[n - 1] * Vector3.up).y > 0.7f) made.Turn = Vector3.SignedAngle(Flat(strip.turn[0] * Vector3.forward), Flat(strip.turn[n - 1] * Vector3.forward), Vector3.up);
                }
                var stride = kind == Kind.Walk || kind == Kind.Run ? Vector3.forward * made.Stride : Vector3.zero;
                foreach (var limb in limbs) limb.Plant(loop, stride, kind == Kind.Run ? 1f : 0.5f, made.Joins);

                raise = new float[n];
                sink = loop ? new float[n] : Sink();
                if (stride != Vector3.zero) return;
                for (var f = 0; f < n; f++)
                {
                    int back = Mathf.Max(0, f - 2), next = Mathf.Min(n - 1, f + 2);
                    var speed = Flat(seat[next] - seat[back]).magnitude / Mathf.Max(1, next - back) * Fps;
                    var w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.7f, speed));
                    if (w <= 0f) continue;
                    Lay(f);
                    var room = float.MaxValue;
                    foreach (var limb in limbs)
                    {
                        if (!limb.on[f]) continue;
                        room = Mathf.Min(room, limb.Room(f, StandKnee));
                        // しゃがむ・膝をつく動きの曲がりは残す
                        w *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(45f, 60f, limb.Knee()));
                    }
                    if (room < float.MaxValue) raise[f] = Mathf.Clamp(room, 0f, StandRaise) * w;
                }
                raise = Smooth(raise, Mathf.RoundToInt(0.15f * Fps), loop);
                made.Raise = Mathf.Max(raise);
            }

            /// <summary>横になった体を下ろす上限。m</summary>
            const float SinkMost = 0.2f;

            /// <summary>
            /// 横になっているこまで、胴が床から浮いている高さ（m）。元の人の体の厚みと録画の床の高さのずれで、倒れた体が浮く
            /// </summary>
            float[] Sink()
            {
                var n = strip.Count;
                var v = new float[n];
                var trunk = new[] { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest };
                var mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                for (var f = 0; f < n; f++)
                {
                    var w = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f, 0.5f, Mathf.Abs((strip.turn[f] * Vector3.up).y)));
                    if (w <= 0f) continue;
                    Lay(f);
                    var low = float.MaxValue;
                    foreach (var skin in body.GetComponentsInChildren<SkinnedMeshRenderer>())
                    {
                        var own = new HashSet<int>();
                        for (var i = 0; i < skin.bones.Length; i++)
                            if (Array.Exists(trunk, b => an.GetBoneTransform(b) == skin.bones[i])) own.Add(i);
                        skin.BakeMesh(mesh, true);
                        var points = mesh.vertices;
                        var weights = skin.sharedMesh.boneWeights;
                        for (var i = 0; i < points.Length; i++)
                            if (own.Contains(weights[i].boneIndex0)) low = Mathf.Min(low, skin.transform.TransformPoint(points[i]).y);
                    }
                    if (low < float.MaxValue) v[f] = Mathf.Clamp(low, 0f, SinkMost) * w;
                }
                Object.DestroyImmediate(mesh);
                return Smooth(v, Mathf.RoundToInt(0.1f * Fps), false);
            }

            /// <summary>左右の手。二人の手を合わせる時に使う</summary>
            public readonly Pin[] Hands;

            void Lay(int f)
            {
                human.bodyPosition = strip.at[f];
                human.bodyRotation = strip.turn[f];
                Array.Copy(strip.muscles[f], human.muscles, human.muscles.Length);
                writes.SetHumanPose(ref human);
            }

            public void Show(int f)
            {
                Lay(f);
                hips.position += Vector3.up * (raise[f] - sink[f]);
                foreach (var pin in pins) pin.Crouch(f / Fps, (Count - 1) / Fps);
                foreach (var limb in limbs) limb.Set(f);
                foreach (var pin in pins) pin.Set(f / Fps, (Count - 1) / Fps);
            }

            /// <summary>録画の中の場所に立たせる（on）か、原点へ戻す</summary>
            public void Stand(bool on)
            {
                if (on) body.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
                else body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            }

            /// <summary>今の形を取っておく</summary>
            public void Keep()
            {
                writes.GetHumanPose(ref human);
                // 指は握り方の値のまま（読み直すと少しずつ変わる）
                for (var m = 0; m < human.muscles.Length; m++)
                {
                    float value;
                    if (RocketboxRetarget.Relaxed.Of(HumanTrait.MuscleName[m], out value)) human.muscles[m] = value;
                }
                done.Add(human.bodyPosition, human.bodyRotation, (float[])human.muscles.Clone());
            }

            public AnimationClip Clip(string name)
            {
                return RocketboxRetarget.Bake(name, Fps, done.at, done.turn, done.muscles, kind != Kind.Once, Allowed);
            }

            public void Dispose()
            {
                writes.Dispose();
                Object.DestroyImmediate(body);
            }
        }

        /// <summary>前後 half こまの平均を二度掛ける</summary>
        static float[] Smooth(float[] v, int half, bool loop)
        {
            for (var pass = 0; pass < 2; pass++)
            {
                var o = new float[v.Length];
                for (var i = 0; i < v.Length; i++)
                {
                    for (var k = -half; k <= half; k++)
                        o[i] += v[loop ? ((i + k) % (v.Length - 1) + v.Length - 1) % (v.Length - 1) : Mathf.Clamp(i + k, 0, v.Length - 1)];
                    o[i] /= half * 2 + 1;
                }
                v = o;
            }
            return v;
        }

        /// <summary>
        /// 二本のボーンを曲げて、先を goal へ、向きを turn へ合わせる。hinge は付け根のボーンのローカルの、曲げる軸
        /// </summary>
        static void Bend(Transform root, Transform mid, Transform tip, Vector3 goal, Quaternion turn, Vector3 hinge)
        {
            float u = Vector3.Distance(root.position, mid.position), l = Vector3.Distance(mid.position, tip.position);
            var to = goal - root.position;
            var d = Mathf.Clamp(to.magnitude, Mathf.Abs(u - l) + 0.001f, (u + l) * 0.9995f);
            // 曲がる向きは付け根の軸で決める。伸びた時は、今の途中の関節の場所からは決まらない
            var axis = Vector3.ProjectOnPlane(root.rotation * hinge, to).normalized;
            var open = Mathf.Acos(Mathf.Clamp((u * u + d * d - l * l) / (2f * u * d), -1f, 1f)) * Mathf.Rad2Deg;
            var dir = to.normalized;
            root.rotation = Quaternion.FromToRotation(mid.position - root.position, Quaternion.AngleAxis(open, axis) * dir) * root.rotation;
            mid.rotation = Quaternion.FromToRotation(tip.position - mid.position, root.position + dir * d - mid.position) * mid.rotation;
            tip.rotation = turn;
        }

        /// <summary>
        /// 手の固定。<c>R:nape:0.9-9</c> のように、手（L・R）・触れる所・出来上がりの動きの秒の範囲を書く。並べる時は ; で区切る。
        /// 入りと出は <see cref="Ease"/> 秒でなだらかに寄せる。
        /// <c>B:crouch:0-9:0.12,25</c> は手ではなく体をかがめる。腰を下げる幅（m）と背を前へ倒す角度（度）を後ろに書く
        /// </summary>
        sealed class Pin
        {
            const float Ease = 0.35f;
            bool left;
            string spot;
            float from, to, drop, lean;
            Transform spine, hips;
            Transform upper, lower, hand, neck, head, chest;
            Quaternion neckRest, headRest, chestRest, hipsRest;
            /// <summary>手のボーンのローカルの、指の向きと手のひらの向き</summary>
            Vector3 fingers, palm;
            float size;

            Pin() { }
            public Pin(bool left) { this.left = left; }

            public static List<Pin> Read(string text)
            {
                var all = new List<Pin>();
                foreach (var one in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var w = one.Trim().Split(':');
                    var range = w[2].Split('-');
                    var pin = new Pin { left = w[0] == "L", spot = w[1], from = Num(range[0]), to = Num(range[1]) };
                    if (w.Length > 3)
                    {
                        var much = w[3].Split(',');
                        pin.drop = Num(much[0]);
                        pin.lean = Num(much[1]);
                    }
                    all.Add(pin);
                }
                return all;
            }

            public void Bind(Animator an)
            {
                upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                hips = an.GetBoneTransform(HumanBodyBones.Hips);
                spine = an.GetBoneTransform(HumanBodyBones.Spine);
                hipsRest = Quaternion.Inverse(hips.rotation);
                neck = an.GetBoneTransform(HumanBodyBones.Neck);
                head = an.GetBoneTransform(HumanBodyBones.Head);
                chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
                neckRest = Quaternion.Inverse(neck.rotation);
                headRest = Quaternion.Inverse(head.rotation);
                chestRest = Quaternion.Inverse(chest.rotation);
                var middle = an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal).position;
                var index = an.GetBoneTransform(left ? HumanBodyBones.LeftIndexProximal : HumanBodyBones.RightIndexProximal).position;
                var little = an.GetBoneTransform(left ? HumanBodyBones.LeftLittleProximal : HumanBodyBones.RightLittleProximal).position;
                var along = middle - hand.position;
                size = along.magnitude;
                var flat = Vector3.Cross(along, index - little).normalized * (left ? 1f : -1f);
                fingers = Quaternion.Inverse(hand.rotation) * along.normalized;
                palm = Quaternion.Inverse(hand.rotation) * flat;
            }

            /// <summary>範囲の入りと出をならした重み。動きの始めや終わりを覆う範囲は、その端ではならさない（輪が途切れない）</summary>
            public static float Weight(float from, float to, float t, float length)
            {
                var a = from <= 0f ? 1f : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, from + Ease, t));
                var b = to >= length ? 1f : 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(to - Ease, to, t));
                return a * b;
            }

            /// <summary>手のひらの真ん中</summary>
            public Vector3 Palm { get { return hand.position + hand.rotation * (fingers * (size * 0.9f) + palm * 0.03f); } }

            /// <summary>手のひらを point へ、facing の向きへ当てる。肘の出る向きは今のまま。届かなかった分（m）を返す</summary>
            public float Touch(Vector3 point, Vector3 facing, float w)
            {
                Quaternion a = upper.rotation, b = lower.rotation, c = hand.rotation;
                var elbow = lower.position - upper.position;
                // 手首が無理に折れないよう、向きは途中までにする
                var turn = Quaternion.RotateTowards(Quaternion.identity, Quaternion.FromToRotation(c * palm, facing), 50f) * c;
                var goal = point - turn * (fingers * (size * 0.9f) + palm * 0.03f);
                var axis = Vector3.Cross(goal - upper.position, elbow);
                if (axis.sqrMagnitude < 1e-6f) axis = Vector3.Cross(goal - upper.position, Vector3.down);
                Bend(upper, lower, hand, goal, turn, Quaternion.Inverse(upper.rotation) * axis.normalized);
                var miss = Vector3.Distance(hand.position, goal);
                // 届かない時は、指を前腕の先へまっすぐ伸ばす。手のひらを合わせる向きのままでは、手首が垂れて見える
                hand.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(hand.rotation * fingers, hand.position - lower.position), Mathf.InverseLerp(0.03f, 0.15f, miss)) * hand.rotation;
                Quaternion want1 = upper.rotation, want2 = lower.rotation, want3 = hand.rotation;
                upper.rotation = Quaternion.Slerp(a, want1, w);
                lower.rotation = Quaternion.Slerp(b, want2, w);
                hand.rotation = Quaternion.Slerp(c, want3, w);
                return w >= 1f ? miss : 0f;
            }

            /// <summary>腰を下げて背を前へ倒し、顔は倒した分の半分だけ起こす。脚はこの後で足に合わせて曲げ直す</summary>
            public void Crouch(float t, float length)
            {
                if (spot != "crouch") return;
                var w = Weight(from, to, t, length);
                var side = Vector3.Cross(Vector3.up, Flat(hips.rotation * hipsRest * Vector3.forward)).normalized;
                hips.position += Vector3.down * (drop * w);
                spine.rotation = Quaternion.AngleAxis(lean * w, side) * spine.rotation;
                neck.rotation = Quaternion.AngleAxis(-lean * w * 0.5f, side) * neck.rotation;
            }

            public void Set(float t, float length)
            {
                if (spot == "crouch") return;
                var w = Weight(from, to, t, length);
                if (w <= 0f) return;
                var side = left ? -1f : 1f;
                Quaternion frame;
                Vector3 touch, along, face, elbow;
                switch (spot)
                {
                    case "nape":
                        // うなじ。指を反対側の首すじへ回し、手のひらを首へ当てる
                        frame = neck.rotation * neckRest;
                        touch = neck.position + frame * new Vector3(0.01f * side, 0.03f, -0.085f);
                        along = frame * new Vector3(-side, 0.25f, 0.1f);
                        face = frame * new Vector3(0f, 0f, 1f);
                        elbow = chest.rotation * chestRest * new Vector3(side, 0.35f, 0.5f);
                        break;
                    case "mouth":
                        frame = head.rotation * headRest;
                        touch = head.position + frame * new Vector3(0.01f * side, 0.02f, 0.13f);
                        along = frame * new Vector3(-side * 0.8f, 0.6f, 0f);
                        face = frame * new Vector3(0f, 0f, -1f);
                        elbow = chest.rotation * chestRest * new Vector3(side * 0.6f, -1f, 0.2f);
                        break;
                    case "chest":
                        // 息を切らして胸を押さえる
                        frame = chest.rotation * chestRest;
                        touch = chest.position + frame * new Vector3(-0.02f * side, 0.04f, 0.105f);
                        along = frame * new Vector3(-side, 0.35f, 0f);
                        face = frame * new Vector3(0f, 0f, -1f);
                        elbow = frame * new Vector3(side, -0.8f, 0.1f);
                        break;
                    case "crown":
                        // 頭をかばう。手のひらを頭の横へ当て、指を後ろの上へ向ける
                        frame = head.rotation * headRest;
                        touch = head.position + frame * new Vector3(0.095f * side, 0.12f, -0.02f);
                        along = frame * new Vector3(-0.25f * side, 0.8f, -0.7f);
                        face = frame * new Vector3(-side, -0.25f, 0f);
                        elbow = chest.rotation * chestRest * new Vector3(side * 0.7f, -0.2f, 1f);
                        break;
                    default:
                        throw new InvalidOperationException("手を当てる所が分からない: " + spot);
                }
                along.Normalize();
                Quaternion a = upper.rotation, b = lower.rotation, c = hand.rotation;
                var turn = Quaternion.LookRotation(along, face) * Quaternion.Inverse(Quaternion.LookRotation(fingers, palm));
                var goal = touch - along * size;
                // 肘を elbow の側へ出す
                var axis = Vector3.Cross(goal - upper.position, elbow).normalized;
                Bend(upper, lower, hand, goal, turn, Quaternion.Inverse(upper.rotation) * axis);
                Quaternion want1 = upper.rotation, want2 = lower.rotation, want3 = hand.rotation;
                upper.rotation = Quaternion.Slerp(a, want1, w);
                lower.rotation = Quaternion.Slerp(b, want2, w);
                hand.rotation = Quaternion.Slerp(c, want3, w);
            }
        }

        /// <summary>
        /// 二人の手の合わせ方。<c>A.R:B.L:0-9</c> なら一人目の右手と二人目の左手を真ん中で合わせ、
        /// <c>A.R:B.LeftLowerArm@0.6:0-9</c> なら一人目の右手で二人目の左の前腕の、肘から 0.6 の所をつかむ。並べる時は ; で区切る
        /// </summary>
        sealed class Joint
        {
            /// <summary>つかむ腕の太さの半分。m</summary>
            const float Thick = 0.045f;
            Pin hand, other;
            Transform root, tip;
            float along, from, to;

            public static List<Joint> Read(string text, Dresser a, Dresser b)
            {
                var all = new List<Joint>();
                foreach (var one in (text ?? "").Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    var w = one.Trim().Split(':');
                    var range = w[2].Split('-');
                    Dresser mine = w[0][0] == 'A' ? a : b, his = w[1][0] == 'A' ? a : b;
                    var joint = new Joint { hand = mine.Hands[w[0][2] == 'L' ? 0 : 1], from = Num(range[0]), to = Num(range[1]) };
                    var spot = w[1].Substring(2).Split('@');
                    if (spot[0].Length == 1) joint.other = his.Hands[spot[0] == "L" ? 0 : 1];
                    else
                    {
                        joint.root = his.an.GetBoneTransform((HumanBodyBones)Enum.Parse(typeof(HumanBodyBones), spot[0]));
                        joint.tip = joint.root.GetChild(0);
                        joint.along = Num(spot[1]);
                    }
                    all.Add(joint);
                }
                return all;
            }

            /// <summary>合わせる。届かなかった分（m）を返す</summary>
            public float Set(float t, float length)
            {
                var w = Pin.Weight(from, to, t, length);
                if (w <= 0f) return 0f;
                if (other == null)
                {
                    var spot = Vector3.Lerp(root.position, tip.position, along);
                    var away = Vector3.ProjectOnPlane(hand.Palm - spot, tip.position - root.position).normalized;
                    return hand.Touch(spot + away * Thick, -away, w);
                }
                Vector3 a = hand.Palm, b = other.Palm;
                var mid = (a + b) * 0.5f;
                var way = (b - a).sqrMagnitude > 1e-6f ? (b - a).normalized : Vector3.right;
                return Mathf.Max(hand.Touch(mid, way, w), other.Touch(mid, -way, w));
            }
        }

        /// <summary>始めと終わりの形の差。どの関節も同じ重みで、向きの差の平均（度）</summary>
        static float Apart(Take take, int a, int b)
        {
            float sum = 0f;
            var n = 0;
            foreach (var bone in take.bones)
            {
                if (bone.channels.Length == 0) continue;
                sum += Quaternion.Angle(bone.turn[a], bone.turn[b]);
                n++;
            }
            return sum / n + Mathf.Abs(take.hips[a].y - take.hips[b].y) * 100f;
        }

        /// <summary>a〜b の中で、始めと終わりの形が最も近い一周期（0.45〜1.6 秒）を探す</summary>
        static void Cycle(Take take, ref int a, ref int b)
        {
            int least = Mathf.RoundToInt(0.45f / take.step), most = Mathf.RoundToInt(1.6f / take.step);
            var best = float.MaxValue;
            int from = a, to = b;
            for (var i = from; i + least <= to; i += 2)
                for (var j = i + least; j <= Mathf.Min(to, i + most); j++)
                {
                    var d = Apart(take, i, j);
                    if (d >= best) continue;
                    best = d;
                    a = i;
                    b = j;
                }
        }

        /// <summary>
        /// 元のデータで、腰が足首より前へ出ている癖の幅（m）。CMU のボーンは足首がかかと寄りにあり、まっすぐ立つ人でも腰が 6〜12 cm 前に出て、
        /// そのまま移すと脚が前へ傾いて見える。体を起こしているこまの真ん中の値から、自然な分（<see cref="HipsAhead"/>）を引く
        /// </summary>
        static float Ahead(Take take, Leg[] legs, Transform root)
        {
            var all = new List<float>();
            for (var f = 1; f < take.Count - 1; f += 6)
            {
                Place(take, root, f, f + 1, 0f, Quaternion.identity, false);
                var hips = take.bones[0].at.rotation * Quaternion.Inverse(take.bones[0].turn[0]);
                if ((hips * Vector3.up).y < 0.9f) continue;
                var gap = Vector3.zero;
                foreach (var leg in legs) gap += (leg.srcFoot.parent.parent.position - leg.srcFoot.position) * 0.5f;
                all.Add(Vector3.Dot(gap, Flat(hips * Vector3.forward).normalized));
            }
            if (all.Count == 0) return 0f;
            all.Sort();
            return Mathf.Clamp(all[all.Count / 2] - HipsAhead, 0f, 0.06f);
        }

        static void Seam(Take take, int a, int b, Result made)
        {
            var n = 0;
            foreach (var bone in take.bones)
            {
                if (bone.channels.Length == 0) continue;
                var d = Quaternion.Angle(bone.turn[a], bone.turn[b]);
                made.SeamMean += d;
                n++;
                if (d > made.SeamMost) { made.SeamMost = d; made.SeamBone = bone.name; }
            }
            made.SeamMean /= n;
            made.SeamHeight = take.hips[b].y - take.hips[a].y;
        }

        /// <summary>
        /// 元の人を a〜b の u（0〜1）の形に置く。輪にする時は、終わりの形が始めに揃うように差を一周期へ均して配り、進む分を抜く
        /// </summary>
        static void Place(Take take, Transform root, int a, int b, float u, Quaternion face, bool loop)
        {
            var x = Mathf.Lerp(a, b, u);
            var i = Mathf.Min((int)x, take.Count - 2);
            var k = x - i;
            foreach (var bone in take.bones)
            {
                var q = Quaternion.Slerp(bone.turn[i], bone.turn[i + 1], k);
                if (loop) q *= Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(bone.turn[b]) * bone.turn[a], u);
                bone.at.localRotation = q;
            }
            var p = Vector3.Lerp(take.hips[i], take.hips[i + 1], k);
            if (loop) p -= (take.hips[b] - take.hips[a]) * u;
            var origin = Flat(take.hips[a]);
            // 進む向きに直す。輪では、腰の前後左右の平均でなく始めの位置を原点にする
            root.SetPositionAndRotation(face * -origin, face);
            take.bones[0].at.localPosition = p;
        }

        /// <summary>左足が右足より最も前に出る周期</summary>
        static float Lead(Take take, int a, int b, Quaternion face, Transform root)
        {
            var left = take.bones.Find(o => o.name == "LeftFoot");
            var right = take.bones.Find(o => o.name == "RightFoot");
            var best = float.MinValue;
            var at = 0f;
            for (var i = 0; i < 100; i++)
            {
                Place(take, root, a, b, i / 100f, face, true);
                var d = left.at.position.z - right.at.position.z;
                if (d <= best) continue;
                best = d;
                at = i / 100f;
            }
            return at;
        }

        /// <summary>
        /// 床の高さと、床に平らに着いた足の傾きを、足が止まっているこまから決める。
        /// CMU の人ごとにマーカーの付け方が違い、T の字の足は平らとは限らない
        /// </summary>
        static void Settle(Take take, Leg[] legs, int a, int b, Transform root, Quaternion face, bool level, bool run, Result made)
        {
            var still = run ? 0.4f : 0.12f;
            // 録画の床は少し傾いていることがあるので、切り出した所から測る。止まる足が足りなければ動き全体から測る
            foreach (var whole in new[] { false, true })
            {
                var toes = new[] { new List<float>(), new List<float>() };
                var pitch = new[] { new List<float>(), new List<float>() };
                // 0.025 秒前との差で速さを測る。短い一周期でも足りるように、どのこまも見る
                var gap = Mathf.Max(1, Mathf.RoundToInt(0.025f / take.step));
                var span = gap * take.step;
                var past = new List<Vector3>[] { new List<Vector3>(), new List<Vector3>(), new List<Vector3>(), new List<Vector3>() };
                int from = whole ? 1 : a, to = whole ? take.Count - 2 : b;
                for (var f = from; f < to; f++)
                {
                    var drift = whole ? 0f : (take.hips[b].y - take.hips[a].y) * (f - a) / (b - a);
                    Place(take, root, f, f + 1, 0f, face, false);
                    var shift = face * Flat(take.hips[f]) - Vector3.up * (level ? drift : 0f);
                    for (var s = 0; s < 2; s++)
                    {
                        var toe = legs[s].srcToe.position + shift;
                        var heel = legs[s].srcFoot.position + shift;
                        past[s].Add(toe);
                        past[s + 2].Add(heel);
                        var n = past[s].Count - 1 - gap;
                        if (n < 0 || (toe - past[s][n]).magnitude / span >= still) continue;
                        toes[s].Add(toe.y);
                        if ((heel - past[s + 2][n]).magnitude / span < still) pitch[s].Add(legs[s].Pitch());
                    }
                }
                if (!whole && (toes[0].Count < 5 || toes[1].Count < 5)) continue;
                made.Stops = new Vector2(whole ? -toes[0].Count : toes[0].Count, toes[1].Count);
                // 一度きりの動きは横になった所も含むので、低い方の端から取る
                for (var s = 0; s < 2; s++)
                {
                    toes[s].Sort();
                    pitch[s].Sort();
                    legs[s].floor = toes[s].Count > 0 ? toes[s][toes[s].Count / (whole || !level ? 20 : 5)] : 0f;
                    legs[s].tip = pitch[s].Count > 3 ? pitch[s][pitch[s].Count / 2] : 0f;
                }
                break;
            }
            made.Floor = new Vector2(legs[0].floor, legs[1].floor);
            // 片足の床を測り損ねた時は、低い方に揃える
            if (Mathf.Abs(legs[0].floor - legs[1].floor) > 0.05f) legs[0].floor = legs[1].floor = Mathf.Min(legs[0].floor, legs[1].floor);
        }

        /// <summary>歩く足首の間の下限（m）と、着いたつま先が外を向く角度の下限（度）</summary>
        const float WalkWidth = 0.1f, WalkSplay = 4f;

        /// <summary>
        /// 歩きの左右の足の間を広げ、内を向いたつま先を外へ回す。元の人の足の間が狭いと、一本の線の上を歩くように見える。
        /// どのこまも同じ量だけずらすので、着いた足は滑らない
        /// </summary>
        static void Widen(Leg[] legs, int frames, Action<int> pose, Result made)
        {
            var sum = new float[2];
            var n = new int[2];
            Action<Func<Leg, float>> measure = read =>
            {
                for (var s = 0; s < 2; s++) { sum[s] = 0f; n[s] = 0; }
                for (var f = 0; f < frames - 1; f++)
                {
                    pose(f);
                    for (var s = 0; s < 2; s++)
                    {
                        // かかとが上がった足は水平の向きが定まらないので、平らに着いたこまだけで測る
                        if (legs[s].srcToe.position.y - legs[s].floor > 0.02f || Mathf.Abs(legs[s].Pitch() - legs[s].tip) > 12f) continue;
                        sum[s] += read(legs[s]);
                        n[s]++;
                    }
                }
            };
            measure(leg => leg.Heading());
            if (n[0] == 0 || n[1] == 0) return;
            // 左の足は負の向きが外
            legs[0].splay = -Mathf.Max(0f, WalkSplay + sum[0] / n[0]);
            legs[1].splay = Mathf.Max(0f, WalkSplay - sum[1] / n[1]);
            measure(leg => leg.Goal(made.Scale).x);
            var gap = sum[1] / n[1] - sum[0] / n[0];
            var half = Mathf.Max(0f, WalkWidth - gap) * 0.5f;
            legs[0].spread = -half;
            legs[1].spread = half;
            made.Parted = new Vector3(half * 2f, -legs[0].splay, legs[1].splay);
        }

        /// <summary>
        /// 元の人の今の形を、筋肉の値で Rocketbox の体へ着せ、腰を脚の付け根の真ん中で合わせる。
        /// Humanoid の体の位置は重心なので、そのまま写すと胴の長さの違いで腰の高さがずれ、膝が曲がったり伸び切ったりする
        /// </summary>
        static void Wear(HumanPoseHandler reads, HumanPoseHandler writes, float scale, Transform hips, Arm[] arms, Vector3 up, Vector3 front, float back, Leg[] legs, float drop)
        {
            var human = new HumanPose();
            reads.GetHumanPose(ref human);
            writes.SetHumanPose(ref human);
            foreach (var arm in arms) arm.Close(hips.rotation * up);
            var ahead = hips.rotation * front;
            hips.position += (legs[0].HipGap(scale) + legs[1].HipGap(scale)) * 0.5f - Vector3.up * drop - Flat(ahead) * back;
        }

        /// <summary>
        /// 下ろした腕を体へ寄せる。変換した人は、腕が腰に刺さらないように T の字の腕を 8 度下げてある（READMEFIRST）。
        /// Rocketbox の人は肩幅が狭く刺さらないので、その分を戻す。横や前へ上げた腕には掛けない
        /// </summary>
        sealed class Arm
        {
            const float In = 10f;
            readonly Transform chest, upper, lower;
            readonly Vector3 ahead;
            readonly float sign;

            public Arm(Animator an, bool left)
            {
                chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
                upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                ahead = Quaternion.Inverse(chest.rotation) * Vector3.forward;
                sign = left ? 1f : -1f;
            }

            public void Close(Vector3 up)
            {
                var down = -Vector3.Dot((lower.position - upper.position).normalized, up);
                var w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.8f, down));
                upper.rotation = Quaternion.AngleAxis(sign * In * w, chest.rotation * ahead) * upper.rotation;
            }
        }

        /// <summary>顔の上下の向き</summary>
        sealed class Face
        {
            public readonly Transform Head;
            readonly Transform neck;
            readonly Vector3 aim;

            public Face(Animator an)
            {
                Head = an.GetBoneTransform(HumanBodyBones.Head);
                neck = an.GetBoneTransform(HumanBodyBones.Neck);
                aim = Quaternion.Inverse(Head.rotation) * Vector3.forward;
            }

            public float Pitch() { return Mathf.Asin((Head.rotation * aim).normalized.y) * Mathf.Rad2Deg; }

            /// <summary>顔を degrees 度だけ下げる。首と頭で半分ずつ</summary>
            public void Bow(float degrees)
            {
                var right = Vector3.Cross(Vector3.up, Head.rotation * aim);
                if (right.sqrMagnitude < 1e-4f) return;
                right.Normalize();
                neck.rotation = Quaternion.AngleAxis(degrees * 0.5f, right) * neck.rotation;
                Head.rotation = Quaternion.AngleAxis(degrees * 0.5f, right) * Head.rotation;
            }
        }

        sealed class Leg
        {
            public readonly Transform srcFoot, srcToe;
            readonly Transform hip, knee, foot, toe;
            /// <summary>T の字の足の向きと、平らに着いた Rocketbox の足の向き</summary>
            readonly Quaternion srcRest, footRest;
            /// <summary>つま先の向き。平らに着いた時（水平の向きから）と、足の形に添わせた時（足首から）</summary>
            readonly Quaternion toeFlat, toeAir;
            readonly Vector3 srcAim, toToe, toToe0, hinge;
            readonly float toeRest;
            readonly float footRestY;
            public float floor, tip;
            /// <summary>足を右へずらす幅（m）と、つま先を右へ回す角度（度）。<see cref="Widen"/> が決める</summary>
            public float spread, splay;
            /// <summary>腿の付け根から足首までの長さ（m）。Rocketbox の人と元の人</summary>
            public readonly float Length, SrcLength;

            public Leg(Take take, Animator an, bool left)
            {
                var side = left ? "Left" : "Right";
                srcFoot = take.bones.Find(o => o.name == side + "Foot").at;
                srcToe = take.bones.Find(o => o.name == side + "ToeBase").at;
                hip = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                knee = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                foot = an.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                toe = an.GetBoneTransform(left ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
                footRestY = foot.position.y;
                Length = Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, foot.position);
                var srcKnee = srcFoot.parent.position;
                SrcLength = Vector3.Distance(srcFoot.parent.parent.position, srcKnee) + Vector3.Distance(srcKnee, srcFoot.position);
                // Rocketbox の束ねた姿勢の足先は少し外を向く。元の T の字の足の向きとの差は、水平の回しで揃える
                var srcYaw = Quaternion.LookRotation(Flat(srcToe.position - srcFoot.position));
                var yaw = Quaternion.LookRotation(Flat(toe.position - foot.position));
                srcRest = Quaternion.Inverse(srcYaw) * srcFoot.rotation;
                footRest = Quaternion.Inverse(yaw) * foot.rotation;
                srcAim = Quaternion.Inverse(srcFoot.rotation) * (srcToe.position - srcFoot.position);
                toToe = Quaternion.Inverse(foot.rotation) * (toe.position - foot.position);
                hinge = Quaternion.Inverse(hip.rotation) * Vector3.left;
                toToe0 = toe.position - foot.position;
                toeRest = toe.position.y;
                toeFlat = Quaternion.Inverse(yaw) * toe.rotation;
                toeAir = Quaternion.Inverse(foot.rotation) * toe.rotation;
            }

            /// <summary>足の甲の傾き。T の字からの差で、つま先が上がる向きが正（度）</summary>
            public float Pitch()
            {
                var now = srcFoot.rotation * srcAim;
                return Elevation(now) - Elevation(srcRest * srcAim);
            }

            static float Elevation(Vector3 v) { return Mathf.Asin(v.normalized.y) * Mathf.Rad2Deg; }

            /// <summary>脚の付け根の、あるべき所までの差。高さは平らに着いた足首から測る</summary>
            public Vector3 HipGap(float scale)
            {
                var srcHip = srcFoot.parent.parent.position;
                var flat = Quaternion.AngleAxis(tip, Vector3.right) * (srcRest * srcAim);
                var want = srcHip * scale;
                want.y = footRestY + (srcHip.y - (floor - flat.y)) * scale;
                return want - hip.position;
            }

            Quaternion FootTurn()
            {
                // 元の足の、水平に前を向いて平らに着いた形からの回し
                var turn = srcFoot.rotation * Quaternion.Inverse(srcRest);
                turn *= Quaternion.AngleAxis(tip, Vector3.right);
                return Quaternion.AngleAxis(splay, Vector3.up) * turn * footRest;
            }

            /// <summary>つま先の水平の向き。右が正（度）</summary>
            public float Heading()
            {
                var v = FootTurn() * toToe;
                return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
            }

            public Vector3 Goal(float scale)
            {
                var t = srcToe.position * scale;
                // 足の長さの違いの分だけ、つま先を前へ出す。平らに着いた足首の場所が元と揃い、腰が足首より前へずれない
                var ahead = Flat(FootTurn() * toToe);
                if (ahead.sqrMagnitude > 1e-6f) t += ahead.normalized * (Flat(toToe0).magnitude - Flat(srcRest * srcAim).magnitude * scale);
                t.y = toeRest + Mathf.Max(0f, (srcToe.position.y - floor) * scale);
                t.x += spread;
                return t - FootTurn() * toToe;
            }

            /// <summary>脚を伸ばし切るまでに腰を下げる幅（m）。脚に余りがあれば負</summary>
            public float Lack(float scale)
            {
                var most = (Vector3.Distance(hip.position, knee.position) + Vector3.Distance(knee.position, foot.position)) * 0.998f;
                var to = Goal(scale) - hip.position;
                var flat = Flat(to).magnitude;
                if (flat >= most) return 0f;
                return -to.y - Mathf.Sqrt(most * most - flat * flat);
            }

            /// <summary>足首を目当てへ合わせる。膝は腿の軸の面で前へ曲げる。届かなかった分（m）を返す</summary>
            public float Reach(float scale)
            {
                var goal = Goal(scale);
                var turn = FootTurn();
                Bend(hip, knee, foot, goal, turn, hinge);
                // 元の人のつま先の角度は、マーカーの付け方で反ったままの人がいる。床に着いたつま先は平らに、浮いたら足の形に添わせる
                var yaw = Quaternion.LookRotation(Flat(turn * toToe));
                var lift = Mathf.Max(0f, (srcToe.position.y - floor) * scale);
                toe.rotation = Quaternion.Slerp(yaw * toeFlat, turn * toeAir, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.01f, 0.04f, lift)));
                return Vector3.Distance(foot.position, goal);
            }
        }
    }
}
