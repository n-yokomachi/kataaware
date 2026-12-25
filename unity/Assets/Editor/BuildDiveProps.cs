using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 4 の記憶の人の小物と仕草（設計書 <c>2026-12-14-scene-polish-design.md</c> 3.2 節の 5 と 8）。
    ///
    /// **小物は相手の手に持たせる。** 台詞が指す物（水筒・体操着の袋・白い石・本・ランチの紙袋・新聞・皿）を、
    /// 手の骨に付けた低ポリの箱で作り、受け渡しの行で手から消すか現れさせる（<see cref="Handed"/>）。主の手は描かない。
    /// 持ち方は手首から下へ提げるか、手のひらに沿わせて体の脇に下げる形だけにする。握った指の形は作らない。
    ///
    /// **仕草は会話を閉じた後に一つ**（<see cref="Gesture"/>）。腕の形（イヤホンを耳に押し込む・戸を叩く）は
    /// 模型の写しを原点に立たせて腕を寄せ、骨の向きを模型の根から見た向きとして取る（<see cref="BodyPoser.Arm"/>）。
    /// 座る・立つは、もう一つの構えの骨の向きと模型の根の置き場を持たせる（<see cref="PersonMotion.Shift"/>）
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>場面 4 の音のフォルダ</summary>
        const string DiveSounds = "Assets/Audio/Dive/";

        // ---- 小物 ------------------------------------------------------------------

        /// <summary>小物の形。手首（人の根の座）と模型の縮尺 k、体の外への向き sign を受け取って面を積む</summary>
        delegate void PropDraw(Bank b, Vector3 wrist, float k, float sign);

        /// <summary>
        /// 手に小物を持たせる。right なら右手（人の根の座で x が正の側の手）。
        /// cue が 0 以上なら、その行数が出たら arrives で現れ、そうでなければ消える（<see cref="Handed"/>）。負なら持ったまま
        /// </summary>
        static Transform Prop(Transform who, string name, bool right, string mat, int cue, bool arrives, PropDraw draw)
        {
            if (who == null) return null;
            var k = FigureSpan(who);
            var hand = Hand(who, right);
            // **据えた形を歩き出して解く人は、立った形の手に付ける。** 手すりに手を掛けた形のまま付けると、
            // 解いて手を下ろした時に、手の向きに連れて小物が体の前や腿の中へ回り込む
            var motion = who.GetComponent<PersonMotion>();
            var loose = motion != null && new SerializedObject(motion).FindProperty("letsGo").boolValue;
            if (loose && motion.Idle != null && motion.Body != null) motion.Idle.SampleAnimation(motion.Body.gameObject, 0f);
            var wrist = FigureAt(who, hand);
            var sign = wrist.x < 0f ? -1f : 1f;
            var mesh = Shape(name + Stamp(wrist) + Mathf.RoundToInt(k * 100f), 0.5f, b => draw(b, wrist, k, sign));
            var item = FigureAttach(who, hand, name, mesh, Mat(mat));
            if (loose) motion.Still();
            if (item == null || cue < 0) return item;
            var handed = item.gameObject.AddComponent<Handed>();
            var so = new SerializedObject(handed);
            so.FindProperty("cue").intValue = cue;
            so.FindProperty("arrives").boolValue = arrives;
            so.ApplyModifiedPropertiesWithoutUndo();
            handed.Show(0);
            return item;
        }

        /// <summary>
        /// 右か左の手の骨。**模型の左右ではなく、人の根の座の x の正負で選ぶ。** 写しの模型には左右の骨が鏡に入った物がある
        /// </summary>
        static HumanBodyBones Hand(Transform who, bool right)
        {
            var r = FigureAt(who, HumanBodyBones.RightHand);
            var isRight = r.x >= 0f;
            return right == isRight ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand;
        }

        /// <summary>水筒。首を握って提げる。青い樹脂（記憶 1 の母）</summary>
        static void Bottle(Transform who, int cue)
        {
            Prop(who, "Bottle", true, "Bottle", cue, false, (b, w, k, s) =>
            {
                var at = new Vector3(w.x + s * 0.035f, w.y - 0.07f * k - 0.10f, w.z + 0.03f * k);
                b.Box(at, new Vector3(0.075f, 0.22f, 0.075f));
                b.Box(at + new Vector3(0f, 0.11f, 0f), new Vector3(0.045f, 0.03f, 0.045f));
            });
        }

        /// <summary>体操着の袋。紐を握って提げる巾着（記憶 2 の娘。受け取ると手に現れる）</summary>
        static void GymBag(Transform who, int cue)
        {
            Prop(who, "GymBag", true, "Bag", cue, true, (b, w, k, s) =>
            {
                var top = w.y - 0.06f * k;
                b.Box(new Vector3(w.x + s * 0.01f, top - 0.16f, w.z + 0.02f), new Vector3(0.05f, 0.24f, 0.22f));
                // 紐。袋の口から握った指まで
                b.Box(new Vector3(w.x + s * 0.01f, top - 0.02f, w.z + 0.02f), new Vector3(0.01f, 0.05f, 0.01f));
            });
        }

        /// <summary>
        /// 餌の袋（<see cref="FeedBag"/>）を受け取る人の手の袋を、口をつまんで提げる形に替え、合図で手を出す仕草を付ける。
        /// 箱のままだと指が袋の中へ 2 cm 入り、下げた手に袋がいきなり現れた
        /// </summary>
        static void HoldFeedBags(Transform takes, DiveRoster roster)
        {
            for (var i = 0; i < takes.childCount && i < roster.Count; i++)
            {
                var take = takes.GetChild(i);
                var found = false;
                foreach (var handed in take.GetComponentsInChildren<Handed>(true))
                {
                    if (handed.name != "FeedBag") continue;
                    // 上着とスカートのどちらの前でも形が読める色の紙にする
                    handed.GetComponentInChildren<MeshRenderer>(true).sharedMaterial = Mat("FeedPaper");
                    found = true;
                    var who = handed.transform.parent;
                    // 袋を骨に付けた時と同じ、立った形で測る
                    who.GetComponent<PersonMotion>().Still();
                    // 指を握った形で袋の口を合わせる
                    Handed.Fist(who.GetComponentInChildren<Animator>(true));
                    handed.GetComponentInChildren<MeshFilter>(true).sharedMesh = PinchedBag(who);
                    casting = roster[i];
                    var so = new SerializedObject(handed);
                    so.FindProperty("fist").objectReferenceValue = who.GetComponent<PersonMotion>();
                    if (handed.Arrives)
                        so.FindProperty("reach").objectReferenceValue = ArmGesture(who, Arm.Take, handed.Cue, 0f, 0.4f, 1.2f);
                    else
                    {
                        // 渡す人は、その行の間は袋を差し出したまま見せる。次の行で主の手へ渡り、手を下ろす
                        var give = new SerializedObject(ArmGesture(who, Arm.Give, handed.Cue, 0f, 0.4f, 0f));
                        give.FindProperty("until").intValue = handed.Cue + 1;
                        give.ApplyModifiedPropertiesWithoutUndo();
                        so.FindProperty("cue").intValue = handed.Cue + 1;
                    }
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
                if (found) UnposeFigures(take);
            }
        }

        /// <summary>
        /// 口を握って提げた紙袋（人の根の座）。口は折って平たくした紙で、握った指の中を通る。
        /// 胴は拳のすぐ下から始めて、握った手が袋の上に載って見えるようにする
        /// </summary>
        static Mesh PinchedBag(Transform who)
        {
            var k = FigureSpan(who);
            var an = who.GetComponentInChildren<Animator>(true);
            var left = Hand(who, true) == HumanBodyBones.LeftHand;
            System.Func<HumanBodyBones, HumanBodyBones, Vector3> at = (l, r) => who.InverseTransformPoint(an.GetBoneTransform(left ? l : r).position);
            var knuckles = new[]
            {
                at(HumanBodyBones.LeftIndexIntermediate, HumanBodyBones.RightIndexIntermediate), at(HumanBodyBones.LeftMiddleIntermediate, HumanBodyBones.RightMiddleIntermediate),
                at(HumanBodyBones.LeftRingIntermediate, HumanBodyBones.RightRingIntermediate), at(HumanBodyBones.LeftLittleIntermediate, HumanBodyBones.RightLittleIntermediate),
            };
            var tips = new[]
            {
                at(HumanBodyBones.LeftIndexDistal, HumanBodyBones.RightIndexDistal), at(HumanBodyBones.LeftMiddleDistal, HumanBodyBones.RightMiddleDistal),
                at(HumanBodyBones.LeftRingDistal, HumanBodyBones.RightRingDistal), at(HumanBodyBones.LeftLittleDistal, HumanBodyBones.RightLittleDistal),
            };
            var low = float.MaxValue;
            Vector3 grip = Vector3.zero, root = at(HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal);
            for (var i = 0; i < 4; i++)
            {
                low = Mathf.Min(low, Mathf.Min(knuckles[i].y, tips[i].y));
                grip += tips[i] * 0.25f;
            }
            grip = (grip + root) * 0.5f;
            // 指の肉の厚み
            low -= 0.012f * k;
            var palm = who.InverseTransformDirection(BodyPoser.PalmDir(an, left));
            palm.y = 0f;
            var turn = palm.sqrMagnitude > 0.04f ? Quaternion.LookRotation(palm.normalized, Vector3.up) : Quaternion.identity;
            return Shape("FeedFist" + Stamp(grip) + Mathf.RoundToInt(k * 100f), 0.5f, b =>
            {
                // 握った口。拳の中から胴まで、上へすぼまる
                b.Box(new Vector3(grip.x, (grip.y + low) * 0.5f, grip.z), new Vector3(0.05f * k, Mathf.Max(0.02f, grip.y - low), 0.012f), turn);
                b.Box(new Vector3(grip.x, low - 0.010f * k, grip.z), new Vector3(0.07f, 0.024f, 0.040f) * k, turn);
                b.Box(new Vector3(grip.x, low - 0.080f * k, grip.z), new Vector3(0.10f, 0.12f, 0.065f) * k, turn);
            });
        }

        /// <summary>白い石。手のひらに載せる（記憶 3 の孫娘。祖父の手へ渡すと消える）</summary>
        static void Stone(Transform who, int cue)
        {
            Prop(who, "Stone", true, "Stone", cue, false, (b, w, k, s) =>
                b.Box(new Vector3(w.x - s * 0.01f, w.y - 0.07f * k, w.z + 0.04f * k), new Vector3(0.045f, 0.03f, 0.04f),
                    Quaternion.Euler(0f, 30f, 15f)));
        }

        /// <summary>本。体の脇に下げ、手のひらに沿わせる（記憶 5 の後輩の手から消える、記憶 12 の先輩の手に現れる）</summary>
        static void Book(Transform who, int cue, bool arrives)
        {
            Prop(who, "Book", true, "Book", cue, arrives, (b, w, k, s) =>
                b.Box(new Vector3(w.x + s * 0.025f, w.y - 0.10f * k, w.z + 0.03f * k), new Vector3(0.03f, 0.22f, 0.15f)));
        }

        /// <summary>ランチの紙袋。口を折った茶色の紙袋（記憶 6・7・13）</summary>
        static void Lunch(Transform who, int cue, bool arrives)
        {
            Prop(who, "Lunch", true, "Paper", cue, arrives, (b, w, k, s) =>
            {
                // 受け取る人は、胴を横から握る。口を握ると、手の下の袋が台詞の窓に隠れる
                var at = arrives
                    ? new Vector3(w.x - s * (0.02f * k + 0.05f), w.y - 0.07f * k + 0.01f, w.z + 0.04f * k)
                    : new Vector3(w.x + s * 0.02f * k, w.y - 0.07f * k - 0.10f, w.z + 0.02f * k);
                b.Box(at, new Vector3(0.10f, 0.18f, 0.13f));
                b.Box(at + new Vector3(0f, 0.10f, 0f), new Vector3(0.105f, 0.025f, 0.135f));
            });
        }

        /// <summary>新聞。畳んで体の脇に下げる（記憶 2・16 のジョルジョ、記憶 5 の向かいの乗客）</summary>
        static void Paper(Transform who, int cue = -1, bool arrives = false)
        {
            Prop(who, "Newspaper", true, "Newsprint", cue, arrives, (b, w, k, s) =>
                b.Box(new Vector3(w.x + s * 0.025f, w.y - 0.12f * k, w.z + 0.03f * k), new Vector3(0.025f, 0.30f, 0.20f)));
        }

        /// <summary>皿。体の脇に縁を下にして下げる。八角の板（正方形を二枚、45 度ずらして重ねる。記憶 7 の夫）</summary>
        static void Plate(Transform who, int cue)
        {
            Prop(who, "Plate", true, "Plate", cue, false, (b, w, k, s) =>
            {
                var at = new Vector3(w.x + s * 0.025f, w.y - 0.10f * k, w.z + 0.04f * k);
                var side = new Vector3(0.015f, 0.19f, 0.19f);
                b.Box(at, side);
                b.Box(at, side, Quaternion.Euler(45f, 0f, 0f));
            });
        }

        /// <summary>
        /// 床に置いた買い物袋。cue の行数が出たら現れる（記憶 16 で戸を叩く前に右の袋を足元へ下ろす）。
        /// 人の根の子に置き、骨には付けない
        /// </summary>
        static void BagDown(Transform who, int cue)
        {
            var at = new Vector3(0.32f, 0.15f, 0.12f);
            var bag = Piece(who, "BagDown", Shape("ShopBagDown", 0.5f, b =>
            {
                b.Box(at, new Vector3(0.24f, 0.30f, 0.11f), Quaternion.Euler(0f, 20f, 0f));
            }), AssetDatabase.LoadAssetAtPath<Material>(Materials + "EstateFrame.mat"));
            var handed = bag.gameObject.AddComponent<Handed>();
            var so = new SerializedObject(handed);
            so.FindProperty("cue").intValue = cue;
            so.FindProperty("arrives").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            handed.Show(0);
        }

        /// <summary>その人の手の物（<see cref="ShopBags"/> の Bag{side}）を cue の行数で消す</summary>
        static void LetDrop(Transform who, string name, int cue)
        {
            var item = who != null ? who.Find(name) : null;
            if (item == null) return;
            var handed = item.gameObject.AddComponent<Handed>();
            var so = new SerializedObject(handed);
            so.FindProperty("cue").intValue = cue;
            so.FindProperty("arrives").boolValue = false;
            so.ApplyModifiedPropertiesWithoutUndo();
            handed.Show(0);
        }

        // ---- 仕草 ------------------------------------------------------------------

        /// <summary>仕草で寄せる腕の骨。右（人の根の座で x が正の側）の上腕・前腕・手</summary>
        static Transform[] GestureArm(Transform who)
        {
            var right = Hand(who, true) == HumanBodyBones.RightHand;
            return new[]
            {
                FigureBone(who, right ? HumanBodyBones.RightUpperArm : HumanBodyBones.LeftUpperArm),
                FigureBone(who, right ? HumanBodyBones.RightLowerArm : HumanBodyBones.LeftLowerArm),
                FigureBone(who, right ? HumanBodyBones.RightHand : HumanBodyBones.LeftHand),
            };
        }

        /// <summary>腕の形の種類</summary>
        enum Arm { Ear, Knock, Take, Give, Show, Offer }

        /// <summary>
        /// 腕の形を一つ作って持たせ、合図の行数 cue で掛ける仕草を付ける。
        /// 耳（イヤホンを押し込む）は手首を右の耳の下へ、戸（叩く）は手首を胸の高さで前へ、受け取る手は腰の前へ出す
        /// </summary>
        static Gesture ArmGesture(Transform who, Arm reach, int cue, float at, float rise, float hold, float notBefore = 0f)
        {
            Person person;
            if (who == null || !CastOf(who.name, out person)) return null;
            var m = RocketboxMemory.ById(person.id);
            var bones = GestureArm(who);
            var turns = ArmTurns(person, m, reach);
            var motion = who.GetComponent<PersonMotion>();
            var so = new SerializedObject(motion);
            Fill(so.FindProperty("posed"), bones);
            var q = so.FindProperty("poses");
            q.arraySize = turns.Length;
            for (var i = 0; i < turns.Length; i++) q.GetArrayElementAtIndex(i).quaternionValue = turns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return AddGesture(who, cue, at, rise, hold, 0, false, notBefore);
        }

        static Gesture AddGesture(Transform who, int cue, float at, float rise, float hold, int pose, bool shifts, float notBefore)
        {
            var g = who.gameObject.AddComponent<Gesture>();
            var so = new SerializedObject(g);
            so.FindProperty("cue").intValue = cue;
            so.FindProperty("at").floatValue = at;
            so.FindProperty("rise").floatValue = rise;
            so.FindProperty("hold").floatValue = hold;
            so.FindProperty("pose").intValue = pose;
            so.FindProperty("shifts").boolValue = shifts;
            so.FindProperty("notBefore").floatValue = notBefore;
            so.ApplyModifiedPropertiesWithoutUndo();
            return g;
        }

        /// <summary>合図の後も、主の目がその人の頭へ within 度の内まで向くのを待たせる</summary>
        static void Seen(Gesture g, float within)
        {
            if (g == null) return;
            var so = new SerializedObject(g);
            so.FindProperty("seen").floatValue = within;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>仕草に音を添える。strikes 回、gap 秒おきに</summary>
        static void Sound(Gesture g, string clip, float at, int strikes, float gap, float volume)
        {
            if (g == null) return;
            var so = new SerializedObject(g);
            so.FindProperty("sound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(clip);
            so.FindProperty("soundAt").floatValue = at;
            so.FindProperty("strikes").intValue = strikes;
            so.FindProperty("gap").floatValue = gap;
            so.FindProperty("volume").floatValue = volume;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>仕草の手を、形へ移りきった後に count 回引いて打ち直させる（戸を叩く）。at は最初に打つ秒（合図から）</summary>
        static void Rap(Gesture g, float at, int count, float gap, float depth)
        {
            if (g == null) return;
            var so = new SerializedObject(g);
            so.FindProperty("raps").intValue = count;
            so.FindProperty("rapAt").floatValue = at;
            so.FindProperty("rapGap").floatValue = gap;
            so.FindProperty("rapDepth").floatValue = depth;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 腕の形の骨の向き。その人のプレハブの写しを原点に +z 向きで立たせ（<see cref="FigureHolds"/> と同じ）、
        /// 右の腕を寄せて、上腕・前腕・手の向きを模型の根から見た向きとして取る
        /// </summary>
        static Quaternion[] ArmTurns(Person person, RocketboxMemory m, Arm reach)
        {
            var all = new Quaternion[3];
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m));
            var scratch = (GameObject)Object.Instantiate(src);
            scratch.hideFlags = HideFlags.HideAndDontSave;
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
                var rightBone = an.GetBoneTransform(HumanBodyBones.RightHand).position.x >= 0f;
                var left = !rightBone;
                var upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var shoulder = upper.position;
                var head = an.GetBoneTransform(HumanBodyBones.Head).position;
                var arm = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                Vector3 wrist, pole, fingers, palm;
                if (reach == Arm.Ear)
                {
                    // 耳は頭の骨の少し上の外。手首はその下で、指を上へ向けて耳に当てる
                    var ear = head + new Vector3(0.075f, 0.06f, 0.0f) * (arm / 0.55f);
                    wrist = ear + new Vector3(0.02f, -0.10f, 0.01f) * (arm / 0.55f);
                    pole = shoulder + new Vector3(0.30f, -0.20f, 0.05f);
                    fingers = new Vector3(-0.15f, 1f, 0.1f);
                    palm = Vector3.left;
                }
                else if (reach == Arm.Take)
                {
                    // 提げる物を受け取る。つまんだ袋がほぼ真下へ下がるように指を下へ向ける。
                    // 腰の前では、台詞の窓に手と袋が隠れる。肩の高さまで上げる
                    wrist = shoulder + new Vector3(-0.03f, 0f, 0.38f * arm);
                    pole = shoulder + new Vector3(0.20f, -0.60f, -0.15f);
                    fingers = new Vector3(0f, -1f, 0.45f);
                    palm = Vector3.left;
                }
                else if (reach == Arm.Give)
                {
                    // 提げた物を差し出す。体の近くの肩の高さで、相手に見せる
                    wrist = shoulder + new Vector3(-0.05f, 0f, 0.36f * arm);
                    pole = shoulder + new Vector3(0.20f, -0.60f, -0.10f);
                    fingers = new Vector3(0f, -1f, 0.45f);
                    palm = Vector3.left;
                }
                else if (reach == Arm.Offer)
                {
                    // 向かい合った相手へ、腕を伸ばして差し出す。肩の高さより下げると、台詞の窓に物が隠れる
                    wrist = shoulder + new Vector3(-0.05f, 0.02f * arm, 0.72f * arm);
                    pole = shoulder + new Vector3(0.25f, -0.60f, -0.05f);
                    fingers = new Vector3(0f, -0.55f, 0.85f);
                    palm = Vector3.left;
                }
                else if (reach == Arm.Show)
                {
                    // 本を差し出す・受け取る。手のひらを体の側へ向け、手の外に沿う本の表紙を相手に見せる
                    wrist = shoulder + new Vector3(-0.02f, -0.20f * arm, 0.62f * arm);
                    pole = shoulder + new Vector3(0.25f, -0.70f, -0.10f);
                    fingers = new Vector3(-0.75f, 0.15f, 0.55f);
                    palm = new Vector3(-0.5f, 0f, -0.8f);
                }
                else
                {
                    // 戸を叩く。胸の前では、正面から見ると手が白い上着に重なって見えない。肩の外の、顔の高さで叩く
                    wrist = shoulder + new Vector3(0.05f, 0.19f, arm * 0.55f);
                    pole = shoulder + new Vector3(0.30f, -0.45f, 0.05f);
                    fingers = new Vector3(0f, 0.9f, 0.6f);
                    palm = Vector3.left;
                }
                BodyPoser.Arm(an, left, wrist, pole, fingers, palm);
                var inverse = Quaternion.Inverse(figure.rotation);
                all[0] = inverse * upper.rotation;
                all[1] = inverse * lower.rotation;
                all[2] = inverse * hand.rotation;
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
            return all;
        }

        /// <summary>
        /// 記憶 16 でジョルジョが座る肘掛け椅子での、腰の前への出し方。m。
        /// 椅子の真ん中の 20 cm 背の側へ下がって座るので、<see cref="ArmchairAhead"/>（12 cm の側）より 8 cm 多い
        /// </summary>
        const float SeatAhead = ArmchairAhead + 0.08f;

        /// <summary>
        /// もう一つの構え（座る・立つ）を持たせ、合図で移る仕草を付ける。
        /// to は移った先の立ち方（<see cref="Cast"/> の pose。0 立つ、5 椅子に座る）、from は今の立ち方。
        /// 据える骨は座る形の骨（<see cref="HeldBones"/> の 5）。移った先の模型の根は、その立ち方で床に下ろした高さに、
        /// offset（人の根の座。前が +z）だけずらす
        /// </summary>
        static Gesture Posture(Transform who, int from, int to, Vector3 offset, int cue, float at, float rise, float notBefore = 0f)
        {
            Person person;
            if (who == null || !CastOf(who.name, out person)) return null;
            var m = RocketboxMemory.ById(person.id);
            // 居間の肘掛け椅子に座る人は、椅子の奥行きに合わせて腰を前へ出す
            if (SeatOf(person, to) == Armchair) offset.z += SeatAhead;
            to = SeatOf(person, to);
            from = PoseOf("", who.name, person, from);
            var boneIds = HeldBones(5);
            var bones = new Transform[boneIds.Length];
            for (var i = 0; i < bones.Length; i++) bones[i] = FigureBone(who, boneIds[i]);
            float dropFrom, dropTo;
            var turns = PostureTurns(person, m, to, boneIds, from, out dropFrom, out dropTo);
            var motion = who.GetComponent<PersonMotion>();
            var seat = motion.Seat;
            var so = new SerializedObject(motion);
            Fill(so.FindProperty("shifted"), bones);
            var q = so.FindProperty("shifts");
            q.arraySize = turns.Length;
            for (var i = 0; i < turns.Length; i++) q.GetArrayElementAtIndex(i).quaternionValue = turns[i];
            // 今の置き場（seat）は from の形で床へ下ろした高さ。写しで測った二つの形の差だけ上下させる
            so.FindProperty("shiftSeat").vector3Value = new Vector3(offset.x, seat.y - dropFrom + dropTo, offset.z);
            so.ApplyModifiedPropertiesWithoutUndo();
            return AddGesture(who, cue, at, rise, 0f, -1, true, notBefore);
        }

        /// <summary>
        /// 立ち方 to での骨の向き（模型の根から見た向き）と、立ち方 from と to で靴の裏を床へ下ろす高さ。
        /// 写しを原点に立たせて測る（<see cref="FigureHolds"/> と同じ手）。立つ形（0）は立ちの動きの頭の一こまのまま
        /// </summary>
        static Quaternion[] PostureTurns(Person person, RocketboxMemory m, int to, HumanBodyBones[] bones, int from,
            out float dropFrom, out float dropTo)
        {
            var all = new Quaternion[bones.Length];
            dropFrom = DropOf(person, m, from);
            dropTo = DropOf(person, m, to);
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m));
            var scratch = (GameObject)Object.Instantiate(src);
            scratch.hideFlags = HideFlags.HideAndDontSave;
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
                FigurePosture(an, to, BuildDiveCast.Body(figure.gameObject));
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
            return all;
        }

        /// <summary>
        /// 立ち方 pose で、模型の根を靴の裏が床に来るまで上げる高さ（写しで測る）。
        /// **骨の向きだけを据えて測る。** 実行時は <see cref="PersonMotion"/> が据える骨の向きだけを置き（腰の骨の位置は動かさない）、
        /// 床へ下ろす高さもその形で測っている（<see cref="DressFigure"/>）。座る形の作り（SitChair）が腰の骨を下げた形のままで測ると、
        /// 座った人の置き場が立った人とほとんど変わらず、座る構えへ移っても腰が椅子より上に浮いた
        /// </summary>
        static float DropOf(Person person, RocketboxMemory m, int pose)
        {
            var src = AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m));
            var scratch = (GameObject)Object.Instantiate(src);
            scratch.hideFlags = HideFlags.HideAndDontSave;
            scratch.transform.position = Vector3.zero;
            scratch.transform.rotation = Quaternion.identity;
            try
            {
                var figure = scratch.transform.Find("Figure");
                var an = figure.GetComponent<Animator>();
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                an.applyRootMotion = false;
                var clip = BuildDiveCast.Clip(person.female, "Idle");
                System.Action stand = () =>
                {
                    figure.localPosition = Vector3.zero;
                    BodyPoser.Stand(an, clip);
                    BuildDiveCast.Size(an, m.Proportion);
                    BuildDiveCast.Curl(an, person.curl);
                };
                stand();
                var bones = HeldBones(pose);
                if (bones.Length > 0)
                {
                    var box = BuildDiveCast.Extent(scratch.transform, BuildDiveCast.Body(figure.gameObject));
                    figure.localPosition -= Vector3.up * box.min.y;
                    FigurePosture(an, pose, BuildDiveCast.Body(figure.gameObject));
                    var turns = new Quaternion[bones.Length];
                    for (var i = 0; i < bones.Length; i++)
                    {
                        var b = an.GetBoneTransform(bones[i]);
                        turns[i] = b != null ? b.rotation : Quaternion.identity;
                    }
                    stand();
                    for (var i = 0; i < bones.Length; i++)
                    {
                        var b = an.GetBoneTransform(bones[i]);
                        if (b != null) b.rotation = turns[i];
                    }
                }
                var after = BuildDiveCast.Extent(scratch.transform, BuildDiveCast.Body(figure.gameObject));
                return -after.min.y;
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }
    }
}
