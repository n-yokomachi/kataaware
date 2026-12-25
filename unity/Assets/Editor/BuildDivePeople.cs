using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 記憶の中の人を組む（設計書 9.5 節、<c>docs/superpowers/specs/2026-09-26-dive-people-design.md</c> 7 節）。
    ///
    /// **人は一人ずつの登場人物として持つ。** 誰かは一覧（<see cref="DiveRoster"/>）の Seen の飛び先で決まり、
    /// 見た目は <see cref="BuildDiveCast"/> が Rocketbox の模型で組んだ一人ずつのプレハブ（<c>generated/dive/People/{id}.prefab</c>）。
    /// 同じ人はどの記憶に出ても同じプレハブ・同じ背。記憶 0 の母と記憶 8 の隣の母親は、どちらもハンナ（34）。
    ///
    /// **プレハブをそのまま置き、骨で動かす**（<see cref="PersonMotion"/>）。動きは Quaternius の立ち・歩き・走りを
    /// Humanoid へ移した物（<see cref="RocketboxRetarget.BakeMemory"/>）で、女の人は W_Suit、男の人は M_Suit から。
    /// 骨は名前ではなく <see cref="Animator.GetBoneTransform"/> で引く。
    ///
    /// ここで決めるのは次のとおり。どれも人ごとに一度だけ測り、同じ人には同じ値を使う。
    /// - 背: プレハブの縮尺のまま（<see cref="BuildDiveCast"/> が一覧の背に合わせてある）。ここでは測り直さない
    /// - 骨の縮尺と背の丸み: <see cref="RocketboxMemory.Proportion"/> と <see cref="DiveCast"/> の curl を、動きを置くたびに掛け直す。
    ///   **掛けるのは一度だけ。** 区分ごとの年齢の比（<see cref="DiveCast.ProportionOf"/>）は、Rocketbox の模型の上へ直には掛けない
    /// - 立ち方: 場面 2 の姿勢（<see cref="BuildAlleyCrowd.Apply"/> の Rest・Crossed・SitChair）と、手を後ろで組む形（<see cref="HandsBehind"/>）・
    ///   机に肘をつく形（<see cref="LeanOnDesk"/>）を写しの上で作り、その骨の向きを模型の根から見た向きとして据える
    /// - 床: 靴の裏が床に来る高さ
    /// - 歩幅: 歩きの動きを置いて、着いている足が後ろへ流れる速さを測る
    ///
    /// 色は人ごとのテクスチャのマテリアル（プレハブのまま）
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>組んでいる記憶の一覧の行。<see cref="Cast"/> は板の相手の名前から人を引く</summary>
        static DiveEntry casting;

        /// <summary>人ごとに測った値。同じ人は一度だけ測る</summary>
        sealed class FigureFit
        {
            public float[] strides;
            public float runStride;
        }

        static readonly Dictionary<string, FigureFit> figureFits = new Dictionary<string, FigureFit>();
        static readonly Dictionary<string, float> figureSeats = new Dictionary<string, float>();
        static readonly Dictionary<string, Quaternion[]> figureHolds = new Dictionary<string, Quaternion[]>();

        /// <summary>組み直しの頭で、前の組み立ての測りを捨てる</summary>
        static void ForgetFigures()
        {
            figureFits.Clear();
            figureSeats.Clear();
            figureHolds.Clear();
        }

        /// <summary>
        /// 人をひとり置く。名前は一覧の <see cref="Seen.name"/> と揃える。誰かは Seen の飛び先で決まる。
        /// pose は立ち方: 0 立つ／1 片脚に預ける／2 腕組み／3 手を後ろ／4 振り向く／5 椅子に座る／6 机に肘をつく／
        /// 7 手すりから身を乗り出す。
        /// 0 は立ちの動きのまま
        /// </summary>
        static Transform Cast(Transform take, string name, Vector3 at, float yaw, int pose)
        {
            Person person;
            GameObject prefab = null;
            if (!CastOf(name, out person)) Debug.LogWarning("一覧の板の相手に無い人: " + take.name + "/" + name);
            else
            {
                var path = BuildDiveCast.PrefabPath(RocketboxMemory.ById(person.id));
                prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) Debug.LogWarning("人のプレハブが無い（HalfAware/Dive people/Build the people）: " + path);
            }
            var root = prefab != null ? ((GameObject)PrefabUtility.InstantiatePrefab(prefab, take)).transform : new GameObject(name).transform;
            root.SetParent(take, false);
            root.name = name;
            root.localPosition = at;
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (prefab != null) DressFigure(root, person, PoseOf(take.name, name, person, pose), take.name);
            return root;
        }

        /// <summary>
        /// 主の相手をしていない人。首と頭を主の目へ向けない（自分の娘を見ている母親、背を向けて待つ同級生、
        /// 通りすがり、机に伏せて眠っている生徒、新聞を読んでいる乗客）。
        /// 置いた人はどれも相手をしている人として組むので、外す人だけここを呼ぶ
        /// </summary>
        static void Aside(Transform who)
        {
            var motion = who != null ? who.GetComponent<PersonMotion>() : null;
            if (motion == null) return;
            var so = new SerializedObject(motion);
            so.FindProperty("attends").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>板の相手の名前から、飛び先の人を引く</summary>
        static bool CastOf(string name, out Person person)
        {
            person = default(Person);
            var seen = casting.seen ?? new Seen[0];
            for (var i = 0; i < seen.Length; i++)
                if (seen[i].name == name) return DiveCast.TryByEntry(seen[i].target, out person);
            return false;
        }

        static bool IsSeated(int pose)
        {
            return pose == 5 || pose == 6 || pose == DeskUp || pose == Armchair || pose == ArmchairSmall;
        }

        /// <summary>
        /// 記憶が渡した姿勢の番号から、組む姿勢を決める。立ちの動きのまま（0）なら、その人の立ち方（<see cref="RocketboxMemory.Stance"/>）にする。
        /// 両手に買い物袋を提げたカルラ（Shopper）と、先輩に本を差し出すプリヤ（Junior）は、腕を使うので動きのまま。
        /// 居間の肘掛け椅子に座るエレナは、椅子の奥行きに合わせた座り方にする
        /// </summary>
        static int PoseOf(string take, string name, Person person, int pose)
        {
            if (pose == 5) return SeatOf(person, pose);
            if (pose != 0 || name == "Shopper" || name == "Junior") return pose;
            return RocketboxMemory.ById(person.id).Stance;
        }

        /// <summary>座る形の番号。居間の肘掛け椅子に座るのはジョルジョとエレナの夫婦だけ（ほかは電車の座席）</summary>
        static int SeatOf(Person person, int pose)
        {
            return pose != 5 ? pose : person.id == "Giorgio" ? Armchair : person.id == "Elena" ? ArmchairSmall : pose;
        }

        /// <summary>一人ずつの立ち方か（歩くあいだだけ解く）</summary>
        static bool IsStance(int pose)
        {
            return pose >= RocketboxMemory.StancePocket && pose <= RocketboxMemory.StanceBehind;
        }

        static void DressFigure(Transform root, Person person, int pose, string takeName)
        {
            var m = RocketboxMemory.ById(person.id);
            var model = root.Find("Figure").gameObject;
            // 背はプレハブの縮尺のまま。置き場は測ってから決める
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;

            var animator = model.GetComponent<Animator>();
            animator.runtimeAnimatorController = null;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            // 顔の向く向き。プレハブの骨は立ちの頭の一こまで、顔は体の前を向いている
            var neckBone = animator.GetBoneTransform(HumanBodyBones.Neck);
            var headBone = animator.GetBoneTransform(HumanBodyBones.Head);
            var headAim = headBone != null ? Quaternion.Inverse(headBone.rotation) * model.transform.forward : Vector3.forward;
            // 広がりは組み立てで据える（FigureBounds）。毎こま皮から測り直さない
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = false;

            var seated = IsSeated(pose);
            var clips = FigureClips(person.female, person.age <= 12);
            var motion = root.gameObject.AddComponent<PersonMotion>();

            // ---- 骨の組み ----
            // 骨の縮尺（頭・腕・脚）。プレハブの骨にも入っているが、動きを置いたあとに毎こま掛け直す
            var sized = new List<Transform>();
            var sizes = new List<Vector3>();
            System.Action<HumanBodyBones, float> size = (bone, k) =>
            {
                var b = animator.GetBoneTransform(bone);
                if (b == null || Mathf.Abs(k - 1f) < 1e-4f) return;
                sized.Add(b);
                sizes.Add(Vector3.one * k);
            };
            size(HumanBodyBones.Head, m.Proportion.head);
            size(HumanBodyBones.LeftUpperArm, m.Proportion.arm);
            size(HumanBodyBones.RightUpperArm, m.Proportion.arm);
            size(HumanBodyBones.LeftUpperLeg, m.Proportion.leg);
            size(HumanBodyBones.RightUpperLeg, m.Proportion.leg);

            // 背の丸み（年寄り）。BuildDiveCast.Curl と同じ骨と比。親から順に並べる
            var bent = new List<Transform>();
            var bends = new List<float>();
            for (var i = 0; i < BuildDiveCast.CurlBones.Length; i++)
            {
                var b = animator.GetBoneTransform(BuildDiveCast.CurlBones[i]);
                var c = person.curl * BuildDiveCast.CurlShare[i];
                if (b == null || Mathf.Abs(c) < 1e-3f) continue;
                bent.Add(b);
                bends.Add(c);
            }

            var heldBones = HeldBones(pose);
            var held = new List<Transform>();
            foreach (var hb in heldBones) held.Add(animator.GetBoneTransform(hb));
            var holds = FigureHolds(person, m, pose, heldBones);

            // Rocketbox（Biped）の足は脛の子なので、Quaternius の頃のように足首へ付け直さない
            var none = new Transform[0];
            var feet = new[] { animator.GetBoneTransform(HumanBodyBones.LeftFoot), animator.GetBoneTransform(HumanBodyBones.RightFoot) };

            // ---- 歩幅を測る（座る人は歩かない） ----
            FigureFit fit;
            if (!figureFits.TryGetValue(person.id, out fit))
            {
                fit = new FigureFit();
                figureFits[person.id] = fit;
            }
            if (!seated && fit.strides == null)
            {
                RigFigure(motion, animator, model.transform, clips, false, Vector3.zero, null, 0f, 0f,
                    sized, sizes, bent, bends, new List<Transform>(), new Quaternion[0]);
                // 踵から着いてつま先で蹴る歩きでは、足首は着いたまま前へ転がる。床に止まっているつま先で測る
                var toes = new[] { animator.GetBoneTransform(HumanBodyBones.LeftToes), animator.GetBoneTransform(HumanBodyBones.RightToes) };
                fit.strides = new float[PersonMotion.Reaches.Length];
                for (var i = 0; i < fit.strides.Length; i++)
                    fit.strides[i] = FigureStride(root, model, motion, clips[0], clips[1], PersonMotion.Reaches[i], toes);
                fit.runStride = FigureStride(root, model, motion, clips[0], clips[2], 1f, toes, true);
            }

            // ---- 床に下ろす ----
            var seatKey = person.id + "/" + pose;
            float drop;
            if (!figureSeats.TryGetValue(seatKey, out drop))
            {
                RigFigure(motion, animator, model.transform, clips, seated, Vector3.zero, null, 0f, 0f,
                    sized, sizes, bent, bends, held, holds);
                motion.Sample(clips[0], 0f);
                drop = -FigureExtent(root, model).min.y;
                figureSeats[seatKey] = drop;
            }
            var seat = new Vector3(0f, drop, pose == Armchair ? ArmchairAhead : pose == ArmchairSmall ? ArmchairSmallAhead : 0f);
            model.transform.localPosition = seat;

            RigFigure(motion, animator, model.transform, clips, seated, seat,
                seated ? null : fit.strides, fit.runStride, FigureLag(takeName + "/" + root.name),
                sized, sizes, bent, bends, held, holds);
            // 目線。相手をしている人は主の目の方へ首と頭を向ける。相手をしていない人は Aside で外す
            var gso = new SerializedObject(motion);
            gso.FindProperty("attends").boolValue = true;
            gso.FindProperty("stance").boolValue = IsStance(pose);
            gso.FindProperty("neck").objectReferenceValue = neckBone;
            gso.FindProperty("head").objectReferenceValue = headBone;
            gso.FindProperty("headAim").vector3Value = headAim.normalized;
            gso.ApplyModifiedPropertiesWithoutUndo();
            // 立ちの動きの頭の一こまを置いたまま返す。持ち物はこの形で骨に付ける
            motion.Still();
            FigureBounds(root, model);

            // プレハブの上書きとして Unity に知らせる。知らせないまま同じプレハブの別の上書きを戻すと
            // （UnposeFigures）、置き場まで素へ戻ってしまう
            PrefabUtility.RecordPrefabInstancePropertyModifications(root.gameObject);
            PrefabUtility.RecordPrefabInstancePropertyModifications(root);
            PrefabUtility.RecordPrefabInstancePropertyModifications(model.transform);
            PrefabUtility.RecordPrefabInstancePropertyModifications(animator);
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                PrefabUtility.RecordPrefabInstancePropertyModifications(smr);
        }

        /// <summary>
        /// 骨の上書きを消す。測りと持ち物のために置いた形をプレハブの素へ戻してから保存する。
        /// 置いた形のまま保存すると、一人あたり骨の数 × 位置・向き・縮尺の上書きが残り、
        /// シーンが 0.8 MB から 4 MB へ太った。形は実行時に <see cref="PersonMotion"/> が毎こま置く
        /// </summary>
        static void UnposeFigures(Transform take)
        {
            foreach (var motion in take.GetComponentsInChildren<PersonMotion>(true))
            {
                var body = motion.Body;
                if (body == null) continue;
                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                {
                    if (t == body) continue;
                    if (PrefabUtility.GetCorrespondingObjectFromSource(t) == null) continue;
                    PrefabUtility.RevertObjectOverride(t, InteractionMode.AutomatedAction);
                }
            }
        }

        /// <summary>立ち・歩き・走りの動き。立ちは女の人が W_Suit、男の人が M_Suit から Humanoid へ移した物。歩きと走りはモーションキャプチャー</summary>
        internal static AnimationClip[] FigureClips(bool female, bool child)
        {
            return new[]
            {
                BuildDiveCast.Gait(female, child, "Idle"),
                BuildDiveCast.Gait(female, child, "Walk"),
                BuildDiveCast.Gait(female, child, "Run"),
            };
        }

        /// <summary>PersonMotion の中身を書く。private な [SerializeField] なので SerializedObject 越し</summary>
        static void RigFigure(PersonMotion motion, Animator animator, Transform body, AnimationClip[] clips,
            bool seated, Vector3 seat, float[] strides, float runStride, float lag,
            List<Transform> sized, List<Vector3> sizes, List<Transform> bent, List<float> bends,
            List<Transform> held, Quaternion[] holds)
        {
            var so = new SerializedObject(motion);
            so.FindProperty("animator").objectReferenceValue = animator;
            so.FindProperty("body").objectReferenceValue = body;
            so.FindProperty("idle").objectReferenceValue = clips[0];
            so.FindProperty("walk").objectReferenceValue = seated ? null : clips[1];
            so.FindProperty("run").objectReferenceValue = seated ? null : clips[2];
            so.FindProperty("seated").boolValue = seated;
            so.FindProperty("seat").vector3Value = seat;
            FillFloats(so.FindProperty("strides"), strides ?? new float[0]);
            so.FindProperty("runStride").floatValue = runStride > 0f ? runStride : 2.4f;
            so.FindProperty("lag").floatValue = lag;
            Fill(so.FindProperty("sized"), sized.ToArray());
            var ps = so.FindProperty("sizes");
            ps.arraySize = sizes.Count;
            for (var i = 0; i < sizes.Count; i++) ps.GetArrayElementAtIndex(i).vector3Value = sizes[i];
            Fill(so.FindProperty("bent"), bent.ToArray());
            FillFloats(so.FindProperty("bends"), bends.ToArray());
            Fill(so.FindProperty("held"), held.ToArray());
            var ph = so.FindProperty("holds");
            ph.arraySize = holds.Length;
            for (var i = 0; i < holds.Length; i++) ph.GetArrayElementAtIndex(i).quaternionValue = holds[i];
            Fill(so.FindProperty("feet"), new Transform[0]);
            Fill(so.FindProperty("ankles"), new Transform[0]);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void FillFloats(SerializedProperty row, float[] all)
        {
            row.arraySize = all.Length;
            for (var i = 0; i < all.Length; i++) row.GetArrayElementAtIndex(i).floatValue = all[i];
        }

        /// <summary>
        /// 模型の広がりを人の根のローカルで測る。皮を置いた形の頂点から出す。
        /// レンダラーの bounds は骨の素の広がりで、背も床も測れない
        /// </summary>
        static Bounds FigureExtent(Transform root, GameObject model)
        {
            var box = new Bounds();
            var first = true;
            var tmp = new Mesh();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                smr.BakeMesh(tmp, true);
                var at = root.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                var v = tmp.vertices;
                for (var i = 0; i < v.Length; i++)
                {
                    var p = at.MultiplyPoint3x4(v[i]);
                    if (first) { box = new Bounds(p, Vector3.zero); first = false; }
                    else box.Encapsulate(p);
                }
            }
            Object.DestroyImmediate(tmp);
            return box;
        }

        /// <summary>
        /// レンダラーの広がりを、立った（座った）形の皮に合わせて据える。
        ///
        /// **縦は皮の頂点どおり、横と前後だけ歩く脚のぶん広げる。** 目から相手の頭と胸へ撃つ光線
        /// （DiveDirector.Body）は、最初のレンダラーの広がりの上端と高さの比で頭と胸を決める。
        /// 手首の差込口のある人（エミリー・プリヤ）は、差込口の小さな部品が体の皮より先に並ぶので、
        /// 部品にも体と同じ広がりを入れる（どの部品も根の骨は腰）
        /// </summary>
        static void FigureBounds(Transform root, GameObject model)
        {
            var box = FigureExtent(root, model);
            box.Expand(new Vector3(0.6f, 0f, 0.6f));
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var bone = smr.rootBone != null ? smr.rootBone : smr.transform;
                var local = new Bounds();
                for (var i = 0; i < 8; i++)
                {
                    var corner = box.center + Vector3.Scale(box.extents,
                        new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = bone.InverseTransformPoint(root.TransformPoint(corner));
                    if (i == 0) local = new Bounds(p, Vector3.zero);
                    else local.Encapsulate(p);
                }
                smr.localBounds = local;
            }
        }

        /// <summary>
        /// 一周期で進む m。歩きの動きを立ちの動きへ reach だけ寄せて置き、
        /// 着いている足（feet に渡したボーンのうち、いちばん低い所から 1.5 cm 以内の物）が人の根から見て後ろへ流れる速さを測る。
        /// その速さで根を運べば、着いている足は床に止まって見える
        /// </summary>
        internal static float FigureStride(Transform root, GameObject model, PersonMotion motion,
            AnimationClip stand, AnimationClip clip, float reach, Transform[] feet, bool running = false)
        {
            if (clip == null) return running ? 2.4f : 1.8f;
            const int n = 48;
            var all = model.GetComponentsInChildren<Transform>(true);
            var pos = new Vector3[all.Length];
            var rot = new Quaternion[all.Length];
            var scl = new Vector3[all.Length];
            stand.SampleAnimation(model, 0f);
            for (var i = 0; i < all.Length; i++)
            {
                pos[i] = all[i].localPosition;
                rot[i] = all[i].localRotation;
                scl[i] = all[i].localScale;
            }
            var track = new Vector3[feet.Length, n];
            for (var s = 0; s < n; s++)
            {
                clip.SampleAnimation(model, clip.length * s / n);
                if (reach < 1f)
                    for (var i = 1; i < all.Length; i++)
                    {
                        all[i].localPosition = Vector3.Lerp(pos[i], all[i].localPosition, reach);
                        all[i].localRotation = Quaternion.Slerp(rot[i], all[i].localRotation, reach);
                        all[i].localScale = Vector3.Lerp(scl[i], all[i].localScale, reach);
                    }
                motion.Settle();
                for (var f = 0; f < feet.Length; f++)
                    track[f, s] = feet[f] != null ? root.InverseTransformPoint(feet[f].position) : Vector3.zero;
            }
            var low = float.MaxValue;
            for (var f = 0; f < feet.Length; f++)
                for (var s = 0; s < n; s++) low = Mathf.Min(low, track[f, s].y);
            var dt = clip.length / n;
            var speeds = new List<float>();
            for (var f = 0; f < feet.Length; f++)
                for (var s = 0; s < n; s++)
                {
                    var a = track[f, s];
                    var b = track[f, (s + 1) % n];
                    if (a.y > low + 0.015f || b.y > low + 0.015f) continue;
                    speeds.Add(-(b.z - a.z) / dt);
                }
            if (speeds.Count == 0) return running ? 2.4f : 1.8f;
            speeds.Sort();
            return Mathf.Max(0.05f, speeds[speeds.Count / 2] * clip.length);
        }

        /// <summary>こまの頭のずらし。記憶と名前から決めるので、組み直しても入り直しても同じ</summary>
        static float FigureLag(string key)
        {
            unchecked
            {
                var h = 2166136261u;
                for (var i = 0; i < key.Length; i++) h = (h ^ key[i]) * 16777619u;
                return (h % 1000u) / 1000f;
            }
        }

        // ---- 据える姿勢 ----------------------------------------------------------

        static readonly HumanBodyBones[] ArmBones =
        {
            HumanBodyBones.LeftUpperArm, HumanBodyBones.RightUpperArm,
            HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand,
        };

        /// <summary>立ち方で据える左の腕（右手は持ち物を持つ）。記憶の人の模型はどれも、左のボーンが本人の左にある</summary>
        static readonly HumanBodyBones[] LeftArmBones = { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand };
        static readonly HumanBodyBones[] LegBones =
        {
            HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
            HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
        };

        /// <summary>
        /// 姿勢ごとに向きを据える骨。<see cref="BuildAlleyCrowd.Apply"/>（と <see cref="LeanOnDesk"/>）が曲げる骨で、
        /// 親から順に並べる。据えない骨は立ちの動きのまま揺れる（腕を据えた人も胸は息をする）。
        /// 座る形は背骨から頭までと脚と腕を全部据える（腰の高さは床に下ろすときに合う）
        /// </summary>
        static HumanBodyBones[] HeldBones(int pose)
        {
            switch (pose)
            {
                case 1:
                    return new[]
                    {
                        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Head,
                        HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg,
                        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm,
                    };
                case 2:
                case 3:
                    return ArmBones;
                case 4:
                    return new[]
                    {
                        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head,
                        HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.LeftUpperArm,
                    };
                case 7:
                    // 背を倒すと腿が背骨ごと前へ振れるので、脚も据える（LeanOnDesk と同じ）
                    return new[]
                    {
                        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
                        HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
                        HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                        HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand,
                        HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand,
                    };
                case 0:
                    return new HumanBodyBones[0];
                case RocketboxMemory.StanceFolded:
                    return ArmBones;
                case RocketboxMemory.StanceBehind:
                    return LeftArmBones;
                case RocketboxMemory.StancePocket:
                case RocketboxMemory.StanceSlouch:
                case RocketboxMemory.StancePocketWide:
                case RocketboxMemory.StanceHip:
                case RocketboxMemory.StanceAcross:
                case RocketboxMemory.StanceJacket:
                case RocketboxMemory.StanceChild:
                case RocketboxMemory.StanceChildMirrored:
                {
                    // 胸は据えない（立ちの動きの息を残す）。背を丸める形だけは胸と首も据える
                    var stance = new List<HumanBodyBones> { HumanBodyBones.Hips, HumanBodyBones.Spine };
                    if (pose == RocketboxMemory.StanceSlouch)
                        stance.AddRange(new[] { HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head });
                    stance.AddRange(LegBones);
                    stance.AddRange(pose == RocketboxMemory.StanceChild || pose == RocketboxMemory.StanceChildMirrored ? ArmBones : LeftArmBones);
                    return stance.ToArray();
                }
                default:
                    var seated = new List<HumanBodyBones>
                    {
                        HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, HumanBodyBones.Neck, HumanBodyBones.Head,
                        HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg,
                        HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg,
                        HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
                    };
                    seated.AddRange(ArmBones);
                    return seated.ToArray();
            }
        }

        /// <summary>
        /// 据える骨の向き。その人のプレハブの写しを原点に置き、立ちの動きの頭の一こまに骨の縮尺と背の丸みを掛けてから、
        /// 姿勢へ曲げて、模型の根から見た向きとして取る。人ごと（背と骨の縮尺が違う）・姿勢ごとに一度だけ。
        /// 骨の親（背骨）は動きの中でひねられるので、親から見た向きで据えると腕や脚がよそを向く
        /// </summary>
        static Quaternion[] FigureHolds(Person person, RocketboxMemory m, int pose, HumanBodyBones[] bones)
        {
            var key = person.id + "/" + pose;
            Quaternion[] had;
            if (figureHolds.TryGetValue(key, out had)) return had;
            var all = new Quaternion[bones.Length];
            if (bones.Length > 0)
            {
                var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m));
                var scratch = (GameObject)Object.Instantiate(src);
                scratch.hideFlags = HideFlags.HideAndDontSave;
                // 場面 2 の姿勢は、模型が原点で +z を向き、靴の裏が高さ 0 にある前提で世界の位置を狙う（座面の高さなど）
                scratch.transform.position = Vector3.zero;
                scratch.transform.rotation = Quaternion.identity;
                try
                {
                    var figure = scratch.transform.Find("Figure");
                    var an = figure.GetComponent<Animator>();
                    an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                    an.applyRootMotion = false;
                    BodyPoser.Stand(an, BuildDiveCast.Clip(person.female, "Idle"));
                    BuildDiveCast.Size(an, m.Proportion);
                    BuildDiveCast.Curl(an, person.curl);
                    var box = BuildDiveCast.Extent(scratch.transform, BuildDiveCast.Body(figure.gameObject));
                    figure.localPosition -= Vector3.up * box.min.y;
                    FigurePosture(an, pose, BuildDiveCast.Body(figure.gameObject));
                    var inverse = Quaternion.Inverse(figure.rotation);
                    for (var i = 0; i < bones.Length; i++)
                    {
                        var b = an.GetBoneTransform(bones[i]);
                        all[i] = b != null ? inverse * b.rotation : Quaternion.identity;
                    }
                }
                finally
                {
                    Object.DestroyImmediate(scratch);
                }
            }
            figureHolds[key] = all;
            return all;
        }

        /// <summary>
        /// 骨を曲げて姿勢を作る。場面 2 の姿勢（<see cref="BuildAlleyCrowd.Apply"/>）を使い、
        /// 机に肘をつく形（6）と、手を後ろで組む形（3）だけここで作る（<see cref="LeanOnDesk"/>・<see cref="HandsBehind"/>）。
        /// 模型は原点で +z を向いている
        /// </summary>
        static void FigurePosture(Animator an, int pose, SkinnedMeshRenderer skin)
        {
            switch (pose)
            {
                case 1: BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.Rest); break;
                case 2: BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.Crossed); break;
                case 3: HandsBehind(an, skin); break;
                case 4: BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.Turn); break;
                case 6: LeanOnDesk(an); break;
                case DeskUp: SitAtDesk(an); break;
                case 7: LeanOverRail(an); break;
                case Armchair: SitArmchair(an); break;
                case ArmchairSmall: SitArmchairSmall(an); break;
                case RocketboxMemory.StancePocket:
                    StandPoses.Weight(an, 1f);
                    StandPoses.Pocket(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceSlouch:
                    FigureTurnBone(an.GetBoneTransform(HumanBodyBones.Chest), Vector3.right, 6f);
                    FigureTurnBone(an.GetBoneTransform(HumanBodyBones.UpperChest), Vector3.right, 6f);
                    FigureTurnBone(an.GetBoneTransform(HumanBodyBones.Neck), Vector3.right, -3f);
                    FigureTurnBone(an.GetBoneTransform(HumanBodyBones.Head), Vector3.right, -7f);
                    StandPoses.Weight(an, -1f, 6f, 0.07f, 0.10f, 20f);
                    StandPoses.Pocket(an, skin, -1f);
                    break;
                case RocketboxMemory.StancePocketWide:
                    StandPoses.Wide(an);
                    StandPoses.Pocket(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceHip:
                    StandPoses.Weight(an, -1f, 7f);
                    StandPoses.OnHip(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceAcross:
                    StandPoses.Weight(an, 1f, 6f, 0.02f, 0.11f, 12f);
                    StandPoses.Across(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceFolded:
                    StandPoses.Folded(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceChild:
                case RocketboxMemory.StanceChildMirrored:
                {
                    var side = pose == RocketboxMemory.StanceChild ? -1f : 1f;
                    StandPoses.Weight(an, side, 7f, 0.08f, 0.05f, 22f);
                    StandPoses.Loose(an, -side);
                    break;
                }
                case RocketboxMemory.StanceJacket:
                    StandPoses.Wide(an);
                    StandPoses.OnFront(an, skin, -1f);
                    break;
                case RocketboxMemory.StanceBehind:
                    StandPoses.Behind(an, skin, -1f);
                    break;
                default:
                    if (IsSeated(pose)) BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.SitChair);
                    break;
            }
        }

        /// <summary>居間の肘掛け椅子に座る形の番号</summary>
        const int Armchair = 18;
        /// <summary>居間の肘掛け椅子に、背の低い人（エレナ）が座る形の番号</summary>
        const int ArmchairSmall = 19;
        /// <summary>
        /// 肘掛け椅子に座る人の腰を、置いた所（椅子の真ん中の 12 cm 背の側）からどれだけ前に出すか。m。
        /// 座面は奥行きが深く、前の縁が置いた所の <see cref="ArmchairEdge"/> 前にある。腰を置いた所の真上にすると、
        /// 腿の長さでは膝が縁に届かず、脛が座面の中を下りて膝立ちに見えた。膝の裏が縁を越える所まで腰を出す
        /// </summary>
        const float ArmchairAhead = 0.17f;
        /// <summary>置いた所から座面の前の縁まで（BuildDiveEstateRooms の EstateArmchair）</summary>
        const float ArmchairEdge = 0.49f;
        /// <summary>肘掛け椅子の座面と肘の天面の高さ</summary>
        const float ArmchairTop = 0.48f, ArmchairArm = 0.65f;
        /// <summary>背を後ろへ預ける角。度。腰を前に出した分、肩を背もたれへ届かせる</summary>
        const float ArmchairRecline = 17f;

        /// <summary>
        /// 肘掛け椅子に腰掛ける。腰を座面の前へ出して背を背もたれへ預け、膝を前の縁で曲げて、足の裏を椅子の前の床に付ける。
        /// 左の手は肘掛け、右の手は腿の上
        /// </summary>
        static void SitArmchair(Animator an)
        {
            var ankle = an.GetBoneTransform(HumanBodyBones.LeftFoot).position.y;
            var hipsY = ArmchairTop + 0.085f;
            var foot = ArmchairEdge - ArmchairAhead + 0.10f;
            BodyPoser.Pose(an, new BodyPoser.Sit
            {
                hips = new Vector3(0f, hipsY, 0f),
                pelvis = -8f,
                lean = -ArmchairRecline,
                headKeep = 0.9f,
                ankleL = new Vector3(-0.10f, ankle, foot + 0.05f),
                ankleR = new Vector3(0.10f, ankle, foot),
                kneePoleL = new Vector3(-0.12f, 0.9f, 1.4f),
                kneePoleR = new Vector3(0.12f, 0.9f, 1.4f),
                footPoint = 0f,
                wristL = new Vector3(-0.32f, ArmchairArm + 0.045f, 0.14f),
                wristR = new Vector3(0.12f, hipsY + 0.115f, 0.20f),
                elbowPoleL = new Vector3(-0.55f, hipsY + 0.10f, -0.35f),
                elbowPoleR = new Vector3(0.50f, hipsY + 0.05f, -0.28f),
                fingersL = new Vector3(0.05f, -0.10f, 1f),
                palmL = Vector3.down,
                fingersR = new Vector3(-0.35f, -0.15f, 1f),
                palmR = Vector3.down,
            });
        }

        /// <summary>背の低い人の腰を、置いた所からどれだけ前に出すか。m。膝の裏が座面の前の縁を越える所</summary>
        const float ArmchairSmallAhead = 0.18f;

        /// <summary>
        /// 肘掛け椅子に、脚の短い人が浅く腰掛ける。脛をほぼまっすぐ下ろして足の裏を床に付け、膝の高さに合わせて腿を前へ下げる。
        /// 上体は起こす。左の前腕は肘掛けの上に寝かせ、右の手のひらは腿の上に乗せる
        /// </summary>
        static void SitArmchairSmall(Animator an)
        {
            System.Func<HumanBodyBones, Vector3> at = b => an.GetBoneTransform(b).position;
            var flat = at(HumanBodyBones.LeftFoot).y;
            var keep = new[] { an.GetBoneTransform(HumanBodyBones.LeftFoot).rotation, an.GetBoneTransform(HumanBodyBones.RightFoot).rotation };
            // 腿の肉が座面のクッションへ沈む高さ
            var hipsY = ArmchairTop + 0.045f;
            BodyPoser.Pose(an, new BodyPoser.Sit
            {
                hips = new Vector3(0f, hipsY, 0f),
                pelvis = -4f,
                lean = -6f,
                headKeep = 0.9f,
                ankleL = new Vector3(-0.09f, flat, 0.42f),
                ankleR = new Vector3(0.09f, flat, 0.42f),
                kneePoleL = new Vector3(-0.12f, 0.9f, 1.4f),
                kneePoleR = new Vector3(0.12f, 0.9f, 1.4f),
                wristL = new Vector3(-0.335f, ArmchairArm + 0.040f, 0.17f),
                wristR = new Vector3(0.115f, hipsY + 0.082f, 0.15f),
                elbowPoleL = new Vector3(-0.30f, ArmchairArm - 0.20f, -0.45f),
                elbowPoleR = new Vector3(0.32f, hipsY, -0.45f),
                fingersL = new Vector3(0.03f, -0.10f, 1f),
                palmL = Vector3.down,
                fingersR = new Vector3(-0.05f, -0.29f, 1f),
                palmR = Vector3.down,
            });
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
                var lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
                var foot = an.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
                var thigh = Vector3.Distance(upper.position, lower.position);
                var shin = Vector3.Distance(lower.position, foot.position);
                // 脛はほぼ垂直で、左右の足を少しずらす。腿は、足の裏が床に付く膝の高さまで下げる
                var fore = (left ? -2f : -6f) * Mathf.Deg2Rad;
                var fall = Mathf.Clamp(upper.position.y - flat - shin * Mathf.Cos(fore), 0f, thigh * Mathf.Sin(15f * Mathf.Deg2Rad));
                var knee = upper.position + new Vector3(left ? -0.015f : 0.015f, -fall, Mathf.Sqrt(thigh * thigh - fall * fall));
                var ankle = knee + new Vector3(0f, -shin * Mathf.Cos(fore), shin * Mathf.Sin(fore));
                ArmReach.Solve(upper, lower, foot, ankle, knee + new Vector3(0f, 0.5f, 0.5f), 1f);
                foot.rotation = keep[i];
            }
            // 左の腕。上腕を体の脇に下ろした肘の位置を先に決め、そこから前腕を肘掛けの上へ渡す
            var arm = an.GetBoneTransform(HumanBodyBones.LeftUpperArm).position;
            var elbow = an.GetBoneTransform(HumanBodyBones.LeftLowerArm).position;
            var hand = an.GetBoneTransform(HumanBodyBones.LeftHand).position;
            float over = Vector3.Distance(arm, elbow), below = Vector3.Distance(elbow, hand);
            elbow = arm + Quaternion.Euler(-2f, 0f, -18f) * Vector3.down * over;
            var reach = new Vector3(-0.345f - elbow.x, ArmchairArm + 0.056f - elbow.y, 0f);
            reach.z = Mathf.Sqrt(Mathf.Max(1e-4f, below * below - reach.sqrMagnitude));
            BodyPoser.Arm(an, true, elbow + reach, elbow, new Vector3(0.08f, -0.08f, 1f), Vector3.down);
        }

        /// <summary>
        /// 手すりの上の面の高さ。公営住宅のデッキの手すり（<c>EstateRail</c>、デッキの床から 1.11 m）。
        /// 身を乗り出す形（pose 7）は、立つ所から <see cref="RailAhead"/> 先のこの高さに手すりがある前提で組む
        /// </summary>
        public const float RailHigh = 1.11f;
        /// <summary>
        /// 身を乗り出す人の立つ所（根）から、手すりの線まで。m。
        /// デッキの床は手すりの線の 0.075 m 手前（腰壁の内の面）で終わるので、爪先が腰壁に埋まらないだけ離す
        /// </summary>
        public const float RailAhead = 0.23f;
        /// <summary>身を乗り出すときに背を倒す角。度。背骨・胸・胸の上に分けて掛ける</summary>
        const float RailLean = 70f;
        /// <summary>そこからさらに首と頭を下へ向ける角。度。下の庭を覗き込む</summary>
        const float RailLook = 20f;

        /// <summary>
        /// 手すりから身を乗り出す（pose 7）。立った形から背を前へ倒して胸から上を手すりの外へ出し、
        /// 首と頭をさらに下へ向けて庭を覗き込み、両手を手すりの上に掛ける（<see cref="BodyPoser.Arm"/>）。
        ///
        /// **記憶 1 の母が、庭から見上げて誰か分かるように。** 手すりの内に立たせただけでは、
        /// 庭から見上げても手すりの上に頭の天辺が点で出るだけだった（2026-09-26 の差し戻し）。
        /// 背を倒すと Rocketbox（Biped）は腿が背骨ごと前へ振れるので、脚は足首の元の所へ解き直す（<see cref="LeanOnDesk"/> と同じ）
        /// </summary>
        static void LeanOverRail(Animator an)
        {
            System.Func<HumanBodyBones, Transform> B = an.GetBoneTransform;
            var right = Vector3.right;
            var legs = new[]
            {
                new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot },
                new[] { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot },
            };
            var ankles = new Vector3[2];
            var feet = new Quaternion[2];
            var knees = new Vector3[2];
            for (var i = 0; i < 2; i++)
            {
                ankles[i] = B(legs[i][2]).position;
                feet[i] = B(legs[i][2]).rotation;
                knees[i] = B(legs[i][1]).position + Vector3.forward * 0.6f;
            }
            FigureTurnBone(B(HumanBodyBones.Spine), right, RailLean * 0.40f);
            FigureTurnBone(B(HumanBodyBones.Chest), right, RailLean * 0.35f);
            FigureTurnBone(B(HumanBodyBones.UpperChest), right, RailLean * 0.25f);
            FigureTurnBone(B(HumanBodyBones.Neck), right, RailLook * 0.4f);
            FigureTurnBone(B(HumanBodyBones.Head), right, RailLook * 0.6f);
            for (var i = 0; i < 2; i++)
            {
                ArmReach.Solve(B(legs[i][0]), B(legs[i][1]), B(legs[i][2]), ankles[i], knees[i], 1f);
                B(legs[i][2]).rotation = feet[i];
            }
            // 両手を手すりの上に。肩より少し外、手すりの線の上に手首を置き、肘は外の後ろへ逃がす。
            // 両腕を広げて掛けると、見上げたときに肩から腕までの形が手すりの上に出る
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var sign = left ? -1f : 1f;
                var shoulder = B(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
                var wrist = new Vector3(shoulder.x + sign * 0.16f, RailHigh + 0.04f, RailAhead + 0.02f);
                var elbow = new Vector3(shoulder.x + sign * 0.34f, shoulder.y - 0.10f, (shoulder.z + wrist.z) * 0.5f - 0.12f);
                BodyPoser.Arm(an, left, wrist, elbow, new Vector3(sign * 0.2f, -0.3f, 1f).normalized, Vector3.down);
            }
        }

        /// <summary>机に肘をつく形で、上体を椅子に座った形からさらに前へ倒す一段（度）と、その上限</summary>
        const float DeskLeanStep = 2f;
        const float DeskLeanMost = 40f;
        /// <summary>机の天板の高さ（教室の机。<c>BuildDiveClassroom.DeskY</c> の板の上の面）</summary>
        const float DeskTop = DeskY + 0.02f;
        /// <summary>椅子の座面の真ん中から、机の手前の縁まで（教室の机と椅子の並び）</summary>
        const float DeskNear = 0.56f - 0.22f;
        /// <summary>肘を置く所。机の手前の縁からこれだけ奥</summary>
        const float DeskElbowIn = 0.02f;
        /// <summary>前腕の下の面から骨の線まで（天板に食い込まないよう、肘と手首を天板からこれだけ上げる）</summary>
        const float ForearmHalf = 0.035f;

        /// <summary>
        /// 机に肘をつく（pose 6）。椅子に座った形（<see cref="BuildAlleyCrowd.Pose.SitChair"/>。座面の高さは教室の椅子と同じ 0.46 m）から、
        /// 上体を前へ倒し、両の肘を机の手前の縁の少し奥に、前腕を天板の上に置いて、手を前で寄せる（<see cref="BodyPoser.Arm"/>）。
        ///
        /// **倒す角は、肘が天板に届くまで。** 決め打ちの 16° では肩が座面の真上近くに残り、机の縁（座面の真ん中から 0.34 m 先）まで
        /// 上腕（0.23 m ほど）が届かず、腕が伸び切って天板の上に浮いた。肩から上腕の長さだけ離れた天板の上の点が
        /// 机の縁より奥に来るまで、上体を一段ずつ倒す。背丈が違っても肘が天板から浮かない。
        /// 倒したあとで、脚を座った形の足首の置き場へ解き直す（Rocketbox は腿が背骨の一つ目の子で、背骨と一緒に振れる）。
        /// 首と頭は倒した分の半分だけ起こし返し、顔は机の上のノートへ向く
        /// </summary>
        static void LeanOnDesk(Animator an)
        {
            BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.SitChair);
            System.Func<HumanBodyBones, Transform> B = an.GetBoneTransform;
            var right = Vector3.right;
            var y = DeskTop + ForearmHalf;
            var want = DeskNear + DeskElbowIn;
            var upper = new float[2];
            var fore = new float[2];
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var s = B(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
                var e = B(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).position;
                var w = B(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).position;
                upper[i] = Vector3.Distance(s, e);
                fore[i] = Vector3.Distance(e, w);
            }
            // 肘: 肩の真下から少し外、天板の高さで、肩から上腕の長さだけ前
            System.Func<int, Vector3> elbowOf = i =>
            {
                var sign = i == 0 ? -1f : 1f;
                var s = B(i == 0 ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
                var dx = sign * 0.03f;
                var dy = s.y - y;
                var reach = Mathf.Sqrt(Mathf.Max(0f, upper[i] * upper[i] - dy * dy - dx * dx));
                return new Vector3(s.x + dx, y, s.z + reach);
            };
            // 足首の置き場と足の向き。上体を倒したあとで脚を解き直す（Rocketbox（Biped）は腿が背骨の一つ目の子なので、
            // 背骨を曲げると脚ごと前へ振れて、足先が床に沈む）
            var legs = new[]
            {
                new[] { HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot },
                new[] { HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot },
            };
            var ankles = new Vector3[2];
            var feet = new Quaternion[2];
            var knees = new Vector3[2];
            for (var i = 0; i < 2; i++)
            {
                ankles[i] = B(legs[i][2]).position;
                feet[i] = B(legs[i][2]).rotation;
                knees[i] = B(legs[i][1]).position + Vector3.forward * 0.6f;
            }
            for (var lean = 0f; lean < DeskLeanMost; lean += DeskLeanStep)
            {
                if (elbowOf(0).z >= want && elbowOf(1).z >= want) break;
                FigureTurnBone(B(HumanBodyBones.Spine), right, DeskLeanStep * 0.40f);
                FigureTurnBone(B(HumanBodyBones.Chest), right, DeskLeanStep * 0.35f);
                FigureTurnBone(B(HumanBodyBones.UpperChest), right, DeskLeanStep * 0.25f);
                FigureTurnBone(B(HumanBodyBones.Neck), right, -DeskLeanStep * 0.25f);
                FigureTurnBone(B(HumanBodyBones.Head), right, -DeskLeanStep * 0.25f);
            }
            for (var i = 0; i < 2; i++)
            {
                ArmReach.Solve(B(legs[i][0]), B(legs[i][1]), B(legs[i][2]), ankles[i], knees[i], 1f);
                B(legs[i][2]).rotation = feet[i];
            }
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var sign = left ? -1f : 1f;
                var elbow = elbowOf(i);
                // 手首: 肘から前腕の長さだけ、体の真ん中へ寄せながら前へ
                var toward = new Vector3(-sign * 0.55f, 0f, 1f).normalized;
                var wrist = elbow + toward * fore[i];
                BodyPoser.Arm(an, left, wrist, elbow + new Vector3(sign * 0.05f, -0.02f, 0f), toward, Vector3.down);
            }
        }

        /// <summary>手を後ろで組む形で、手首を背中の皮からどれだけ後ろ・腰の骨からどれだけ上に置くか（m）</summary>
        const float BehindOff = 0.07f;
        const float BehindUp = 0.12f;

        /// <summary>
        /// 手を後ろで組む（pose 3）。両の手首を腰の後ろで重ね、肘を外の後ろへ逃がして曲げる（<see cref="BodyPoser.Arm"/>）。
        ///
        /// **場面 2 にあった形（BuildAlleyCrowd の Behind。2026-09-29 に外した）は使わない。** あちらは手首を腰の骨の 17 cm 後ろ・2 cm 上に置くので、
        /// 腕がほとんど伸び切り、肘が肩と手首を結ぶ線の上（胴の中）に来る。背中の厚い人（男大 05 のベスト、背を丸めた年寄り）では、
        /// 肘から先がベストの背中の中に沈んだ。手首を背中の皮の <see cref="BehindOff"/> 後ろ、腰の骨の <see cref="BehindUp"/> 上に置いて、
        /// 腕に曲がる余りを作る
        /// </summary>
        static void HandsBehind(Animator an, SkinnedMeshRenderer skin)
        {
            var hips = an.GetBoneTransform(HumanBodyBones.Hips).position;
            var y = hips.y + BehindUp;
            var elbow = an.GetBoneTransform(HumanBodyBones.LeftLowerArm).position.y;
            // 手首から肘までの高さの、背中のいちばん後ろの面（横 0.15 m の内）。前腕はこの高さを斜めに渡るので、
            // 手首の高さだけを見ると、背の丸い人では前腕がベストの中に沈む。模型は原点にあるので世界の座がそのまま根の座
            var back = hips.z - 0.15f;
            var tmp = new Mesh();
            try
            {
                skin.BakeMesh(tmp, true);
                var at = skin.transform.localToWorldMatrix;
                var first = true;
                foreach (var v in tmp.vertices)
                {
                    var p = at.MultiplyPoint3x4(v);
                    if (p.y < y - 0.05f || p.y > Mathf.Max(elbow, y) + 0.05f || Mathf.Abs(p.x) > 0.15f) continue;
                    if (first || p.z < back) { back = p.z; first = false; }
                }
            }
            finally
            {
                Object.DestroyImmediate(tmp);
            }
            BodyPoser.Arm(an, true, new Vector3(-0.05f, y, back - BehindOff), new Vector3(-0.45f, elbow, back - 0.35f),
                new Vector3(0.6f, -0.6f, -0.2f), new Vector3(0f, 0f, 1f));
            BodyPoser.Arm(an, false, new Vector3(0.05f, y + 0.01f, back - BehindOff - 0.01f), new Vector3(0.45f, elbow, back - 0.35f),
                new Vector3(-0.6f, -0.6f, -0.2f), new Vector3(0f, 0f, 1f));
        }

        static void FigureTurnBone(Transform t, Vector3 axis, float degrees)
        {
            if (t == null || Mathf.Approximately(degrees, 0f)) return;
            t.rotation = Quaternion.AngleAxis(degrees, axis) * t.rotation;
        }

        // ---- 持ち物 ----------------------------------------------------------------
        //
        // 骨に付いて動かす。形は立った形を置いた人の根の座で作り、骨から見た置き場を覚えさせる

        /// <summary>人の Humanoid の骨</summary>
        static Transform FigureBone(Transform who, HumanBodyBones bone)
        {
            var an = who.GetComponentInChildren<Animator>(true);
            return an != null ? an.GetBoneTransform(bone) : null;
        }

        /// <summary>
        /// 人の根の座で形を作り、骨に付ける。形は人の根の子に置いたまま、
        /// <see cref="PersonMotion.Carry"/> でこまの頭ごとに骨の所へ据え直させる
        /// </summary>
        static Transform FigureAttach(Transform who, HumanBodyBones bone, string name, Mesh mesh, Material mat)
        {
            var go = Piece(who, name, mesh, mat);
            go.localPosition = Vector3.zero;
            go.localRotation = Quaternion.identity;
            var b = FigureBone(who, bone);
            var motion = who.GetComponent<PersonMotion>();
            if (b != null && motion != null)
            {
                motion.Carry(go, b);
                // 手に提げた物なら、歩くあいだその腕の振りを小さくする
                if (bone == HumanBodyBones.LeftHand || bone == HumanBodyBones.RightHand)
                {
                    var left = bone == HumanBodyBones.LeftHand;
                    motion.Hang(go.GetComponentInChildren<Renderer>(true),
                        FigureBone(who, left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm),
                        FigureBone(who, left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm), b);
                }
                EditorUtility.SetDirty(motion);
            }
            return go;
        }

        /// <summary>人の根の座での骨の位置</summary>
        static Vector3 FigureAt(Transform who, HumanBodyBones bone)
        {
            var b = FigureBone(who, bone);
            return b != null ? who.InverseTransformPoint(b.position) : Vector3.zero;
        }

        /// <summary>体の皮を置いた形の頂点を、人の根の座で</summary>
        static Vector3[] FigureSkin(Transform who)
        {
            var figure = who.Find("Figure");
            if (figure == null) return new Vector3[0];
            var smr = BuildDiveCast.Body(figure.gameObject);
            var tmp = new Mesh();
            try
            {
                smr.BakeMesh(tmp, true);
                var at = who.worldToLocalMatrix * smr.transform.localToWorldMatrix;
                var v = tmp.vertices;
                for (var i = 0; i < v.Length; i++) v[i] = at.MultiplyPoint3x4(v[i]);
                return v;
            }
            finally
            {
                Object.DestroyImmediate(tmp);
            }
        }
    }
}
