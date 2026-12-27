using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 4 の、手から手へ渡す物の差し出しと受け取り、教室の三人の仕草、身に着けた細かい物。
    ///
    /// 渡す人は行の間に手を差し出し、差し出しきった後の次の行で物が消えて手を下ろす。受け取る人は手を出しきった所で物が現れる。
    /// 教室では、リーがノートを指し、机を叩く。伏せて眠っているマテオは行ごとに段々に起きる（<see cref="Dozes"/>）
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>机に向かって体を起こした形。<see cref="FigurePosture"/> の番号</summary>
        const int DeskUp = 20;

        static void Gives(Transform takes, DiveRoster roster)
        {
            if (takes.childCount < 15) return;
            // メイの記憶。ハンナ「もう。ほら、…」（十行目）で水筒を差し出す
            Give(takes, roster, 0, "Mother", "Bottle", 10, 11, Arm.Stand);
            // ハンナの記憶。メイ「よかったー」（十行目）で体操着の袋を受け取る
            Give(takes, roster, 1, "Daughter", "GymBag", 10, 0, Arm.Take);
            // エミリーの記憶。プリヤ「借りてた本をちょうど持ってて」（三行目）で差し出し、「もう読んだの？」（四行目）で渡る
            Give(takes, roster, 4, "Junior", "Book", 3, 4, Arm.Show);
            // マークの記憶。リンダ「マーク、ランチ忘れてる」（一行目）で差し出し、「助かった」（二行目）で渡る
            Give(takes, roster, 5, "Wife", "Lunch", 1, 2, Arm.Offer);
            // リンダの記憶。リンダ「ダニエルのランチ。…」（十行目）でダニエルが受け取る
            Give(takes, roster, 6, "Son", "Lunch", 10, 0, Arm.Take);
            // プリヤの記憶。エミリー「もう読んだの？」（三行目）で受け取る
            Give(takes, roster, 11, "Senior", "Book", 3, 0, Arm.Show);
            // ダニエルの記憶。リンダ「ダニエルのランチ。…」（六行目）で差し出し、「中身なに？」（七行目）で渡る
            Give(takes, roster, 12, "Mother", "Lunch", 6, 7, Arm.Offer);

            Classes(takes, roster);

            Cowlick(takes.GetChild(6).Find("Son"));
            UnposeFigures(takes.GetChild(6));
            ShoulderBag(takes.GetChild(6).Find("Husband"));
            UnposeFigures(takes.GetChild(6));
            Cowlick(takes.GetChild(5).Find("Son"));
            UnposeFigures(takes.GetChild(5));
            ShoulderBag(takes.GetChild(12).Find("Father"));
            UnposeFigures(takes.GetChild(12));
            HeadGlasses(takes.GetChild(8).Find("Wife"));
            UnposeFigures(takes.GetChild(8));
        }

        /// <summary>
        /// cue の行で手を差し出す。gone が正なら渡す人で、その行で物が消えて手を下ろす。0 なら受け取る人で、
        /// 手を出しきった所で物が現れ、少し持って見せてから下ろす
        /// </summary>
        static void Give(Transform takes, DiveRoster roster, int entry, string name, string item, int cue, int gone, Arm reach)
        {
            var take = takes.GetChild(entry);
            casting = roster[entry];
            var who = take.Find(name);
            var handed = who.Find(item).GetComponent<Handed>();
            Person person;
            if (!CastOf(name, out person)) throw new System.InvalidOperationException("配役に無い: " + name);
            var index = Widen(who);
            // ハンナは手すりに身を乗り出した姿勢で組んである。渡す時は戸口に立っているので、胸と反対の腕は立った形にする
            if (entry == 0) Upright(who, person, index);
            Put(who, index, 2, ArmTurns(person, RocketboxMemory.ById(person.id), reach));
            var g = AddGesture(who, cue, gone > 0 ? 0.1f : 0f, 0.4f, gone > 0 ? 0f : 1.2f, index, false, 0f);
            Until(g, gone);
            var so = new SerializedObject(handed);
            if (gone > 0) so.FindProperty("cue").intValue = gone;
            so.FindProperty("reach").objectReferenceValue = g;
            so.ApplyModifiedPropertiesWithoutUndo();
            UnposeFigures(take);
        }

        /// <summary>形 index の胸と左腕を、ただ立った時の向きにする</summary>
        static void Upright(Transform who, Person person, int index)
        {
            WithFigure(person, (an, mirrored) =>
            {
                var back = Quaternion.Inverse(an.transform.rotation);
                var over = an.GetBoneTransform(HumanBodyBones.UpperChest);
                Put(who, index, 0, new[] { back * an.GetBoneTransform(HumanBodyBones.Chest).rotation, over != null ? back * over.rotation : Quaternion.identity });
                var turns = new List<Quaternion>();
                foreach (var b in LeftArm(!mirrored)) turns.Add(back * an.GetBoneTransform(b).rotation);
                Put(who, index, 5, turns.ToArray());
            });
        }

        static void Until(Gesture g, int until)
        {
            var so = new SerializedObject(g);
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>仕草の形で据えるボーン。胸の二つ、右腕、左腕の順</summary>
        static Transform[] Limbs(Transform who)
        {
            var all = new List<Transform> { FigureBone(who, HumanBodyBones.Chest), FigureBone(who, HumanBodyBones.UpperChest) };
            all.AddRange(GestureArm(who));
            foreach (var b in LeftArm(Hand(who, true) == HumanBodyBones.RightHand)) all.Add(FigureBone(who, b));
            return all.ToArray();
        }

        /// <summary>
        /// 仕草の形のボーンを <see cref="Limbs"/> の八つへ広げ、今の姿の形を一つ末尾に追加して、その番号を返す。
        /// 片腕だけの形を先に持つ人では、ほかのボーンを今の姿の向きで埋める
        /// </summary>
        static int Widen(Transform who)
        {
            var motion = who.GetComponent<PersonMotion>();
            motion.Still();
            var limbs = Limbs(who);
            var n = limbs.Length;
            var rest = new Quaternion[n];
            var back = Quaternion.Inverse(motion.Body.rotation);
            for (var i = 0; i < n; i++) rest[i] = limbs[i] != null ? back * limbs[i].rotation : Quaternion.identity;
            var so = new SerializedObject(motion);
            SerializedProperty bones = so.FindProperty("posed"), turns = so.FindProperty("poses");
            var had = new Transform[bones.arraySize];
            for (var i = 0; i < had.Length; i++) had[i] = (Transform)bones.GetArrayElementAtIndex(i).objectReferenceValue;
            var count = had.Length > 0 ? turns.arraySize / had.Length : 0;
            var all = new List<Quaternion>();
            for (var p = 0; p < count; p++)
                for (var i = 0; i < n; i++)
                {
                    var k = limbs[i] != null ? System.Array.IndexOf(had, limbs[i]) : -1;
                    all.Add(k >= 0 ? turns.GetArrayElementAtIndex(p * had.Length + k).quaternionValue : rest[i]);
                }
            all.AddRange(rest);
            Fill(bones, limbs);
            turns.arraySize = all.Count;
            for (var i = 0; i < all.Count; i++) turns.GetArrayElementAtIndex(i).quaternionValue = all[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return count;
        }

        /// <summary>形 index の、ボーン from 番目からの向きを差し替える</summary>
        static void Put(Transform who, int index, int from, Quaternion[] turns)
        {
            var so = new SerializedObject(who.GetComponent<PersonMotion>());
            var n = so.FindProperty("posed").arraySize;
            var all = so.FindProperty("poses");
            for (var i = 0; i < turns.Length; i++) all.GetArrayElementAtIndex(index * n + from + i).quaternionValue = turns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---- 教室 ------------------------------------------------------------------

        static void Classes(Transform takes, DiveRoster roster)
        {
            // リーの記憶。マテオ「起きてます」（十行目）で顔を上げ、「まぶしくて」（十二行目）で薄目、「起きます」（十四行目）で体を起こす
            casting = roster[7];
            Wake(takes.GetChild(7).Find("Sleeper"), 10, 12, 14, true);
            UnposeFigures(takes.GetChild(7));

            // アイシャの記憶。リー「符号だな。…」（三行目）でノートを指し、「マテオ。起きろ」（九行目）でマテオの側の天板を叩く
            var take = takes.GetChild(13);
            casting = roster[13];
            var teacher = take.Find("Teacher");
            var stood = new Vector3(0.88f, 0f, 0.78f);
            var top = DeskY + 0.02f;
            // 指すのは、開いたノートの字の一行目。先生の右手の側で、机の奥の縁に近い
            Touch(teacher, stood, 220f, true, new Vector3(DeskX[2] - 0.07f, DeskY + 0.03f, DeskZ[1] + 0.10f), 3, 4, 0);
            Touch(teacher, stood, 220f, false, new Vector3(DeskX[2] + 0.22f, top + 0.01f, DeskZ[1] + 0.20f), 9, 10, 2);
            Wake(take.Find("Neighbour"), 10, 12, 14, false);
            UnposeFigures(take);

            // マテオの記憶。リー「マテオ。起きろ」（三行目）でマテオの机を叩く
            take = takes.GetChild(14);
            casting = roster[14];
            Touch(take.Find("Teacher"), new Vector3(DeskX[3], 0f, DeskZ[1] + 0.55f), 215f, true,
                new Vector3(DeskX[3] - 0.10f, top + 0.01f, DeskZ[1] + 0.21f), 3, 4, 2);
            UnposeFigures(take);
        }

        static void Wake(Transform who, int face, int squint, int wake, bool meets)
        {
            Posture(who, 6, DeskUp, Vector3.zero, wake, 0.1f, 0.8f);
            var go = new GameObject(who.name + "Dozes").transform;
            go.SetParent(who.parent, false);
            var so = new SerializedObject(go.gameObject.AddComponent<Dozes>());
            so.FindProperty("who").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.FindProperty("face").intValue = face;
            so.FindProperty("squint").intValue = squint;
            so.FindProperty("wake").intValue = wake;
            so.FindProperty("meets").boolValue = meets;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddGesture(go, 0, 0f, 0.01f, 0f, -1, false, 0f);
        }

        /// <summary>机に向かって座り、体を起こして両手の先を天板の手前の縁に載せた形</summary>
        static void SitAtDesk(Animator an)
        {
            BuildAlleyCrowd.Apply(an, BuildAlleyCrowd.Pose.SitChair);
            for (var i = 0; i < 2; i++)
            {
                var left = i == 0;
                var sign = left ? -1f : 1f;
                var wrist = new Vector3(sign * 0.13f, DeskTop + ForearmHalf + 0.01f, DeskNear + 0.07f);
                var shoulder = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position;
                BodyPoser.Arm(an, left, wrist, shoulder + new Vector3(sign * 0.35f, -0.5f, -0.05f), new Vector3(-sign * 0.45f, 0f, 1f), Vector3.down);
            }
        }

        /// <summary>胸を前へ倒す一段と上限。度</summary>
        const float TouchStep = 2f, TouchMost = 44f;
        /// <summary>指先を下へ向ける傾き（横へ 1 進む間に下がる量）。この中から、指先が届いて手首が折れすぎない傾きを選ぶ</summary>
        static readonly float[] TouchSteep = { 0.4f, 0.6f, 0.87f, 1.4f, 2.2f, 3.4f };
        /// <summary>手首の曲げの目安。度</summary>
        const float TouchBend = 45f;

        /// <summary>
        /// stood に yaw で立つ人が、指先を天板の上の at（Take のローカル）へ下ろす仕草。cue の行で伸ばし、until の行で戻す。
        /// 腕が届くまで胸を前へ倒す。raps が正なら、伸ばしきった後にその回数だけ平手で叩く。0 なら人差し指で指す
        /// </summary>
        static void Touch(Transform who, Vector3 stood, float yaw, bool right, Vector3 at, int cue, int until, int raps)
        {
            Person person;
            if (!CastOf(who.name, out person)) throw new System.InvalidOperationException("配役に無い: " + who.name);
            var tip = Quaternion.Euler(0f, -yaw, 0f) * (at - stood);
            var index = Widen(who);
            WithFigure(person, (an, mirrored) =>
            {
                var left = right == mirrored;
                Transform chest = an.GetBoneTransform(HumanBodyBones.Chest), over = an.GetBoneTransform(HumanBodyBones.UpperChest);
                var upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                var lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
                var hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var points = raps == 0;
                if (points) HandAim.Of(an, !left, right).Point(1f);
                var end = points
                    ? an.GetBoneTransform(left ? HumanBodyBones.LeftIndexDistal : HumanBodyBones.RightIndexDistal)
                    : an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal);
                // 先の節には先の点が無いので、手前の節と同じ向きに 2 cm 伸びているとみなす
                System.Func<Vector3> tipOf = () => end.position + (end.position - end.parent.position).normalized * 0.02f;
                var length = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                var reach = Vector3.Distance(hand.position, tipOf());
                // 倒す軸は、手を伸ばす方へ
                var axis = Vector3.Cross(Vector3.up, Vector3.ProjectOnPlane(tip, Vector3.up).normalized);
                Quaternion upright = chest.rotation, uprightOver = over != null ? over.rotation : Quaternion.identity;
                var sign = right ? 1f : -1f;
                float lean = 0f, miss = 0f, bend = 0f;
                System.Action<float> take = steep =>
                {
                    chest.rotation = upright;
                    if (over != null) over.rotation = uprightOver;
                    Vector3 fingers, wrist;
                    for (lean = 0f; ; lean += TouchStep)
                    {
                        fingers = (Vector3.ProjectOnPlane(tip - upper.position, Vector3.up).normalized + Vector3.down * steep).normalized;
                        wrist = tip - fingers * reach;
                        if (lean >= TouchMost || Vector3.Distance(upper.position, wrist) <= length * 0.95f) break;
                        var both = over != null;
                        FigureTurnBone(chest, axis, both ? TouchStep * 0.5f : TouchStep);
                        if (both) FigureTurnBone(over, axis, TouchStep * 0.5f);
                    }
                    // 指先は手の向きの線から外れているので、その分だけ手首をずらして合わせ直す
                    for (var i = 0; i < 5; i++)
                    {
                        BodyPoser.Arm(an, left, wrist, upper.position + new Vector3(sign * 0.5f, -0.4f, -0.2f), fingers, Vector3.down);
                        wrist += tip - tipOf();
                    }
                    miss = Vector3.Distance(tipOf(), tip);
                    bend = Vector3.Angle(hand.position - lower.position, BodyPoser.FingerDir(an, left));
                };
                // 指先が届き、手首が折れすぎない傾きを選ぶ
                float best = float.MaxValue, chosen = TouchSteep[0];
                foreach (var steep in TouchSteep)
                {
                    take(steep);
                    var cost = Mathf.Max(0f, miss - 0.01f) * 1000f + Mathf.Max(0f, bend - TouchBend) + lean * 0.1f;
                    if (cost >= best) continue;
                    best = cost;
                    chosen = steep;
                }
                take(chosen);
                Debug.Log(string.Format("{0} が机へ手を伸ばす: 傾き {1:0.0}、胸 {2:0} 度、指先と狙いの差 {3:0.000} m、手首の曲げ {4:0} 度", who.name, chosen, lean, miss, bend));
                var back = Quaternion.Inverse(an.transform.rotation);
                Put(who, index, 0, new[] { back * chest.rotation, over != null ? back * over.rotation : Quaternion.identity });
                Put(who, index, right ? 2 : 5, new[] { back * upper.rotation, back * lower.rotation, back * hand.rotation });
            });
            var g = AddGesture(who, cue, 0.15f, 0.5f, 0f, index, false, 0f);
            Until(g, until);
            if (raps == 0)
            {
                var so = new SerializedObject(who.gameObject.AddComponent<PointFinger>());
                so.FindProperty("pose").intValue = index;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            if (raps > 0) Rap(g, 1.0f, raps, 0.34f, 0.18f);
        }

        // ---- 身に着けた細かい物 -----------------------------------------------------

        /// <summary>ダニエルの寝ぐせ。頭の天辺の後ろ寄りから立つ、毛束四つ</summary>
        static void Cowlick(Transform who)
        {
            who.GetComponent<PersonMotion>().Still();
            var k = FigureSpan(who);
            var head = FigureAt(who, HumanBodyBones.Head);
            var root = new Vector3(head.x, 0f, head.z);
            foreach (var p in FigureSkin(who))
                if (p.y > root.y && Mathf.Abs(p.x - head.x - 0.03f) < 0.03f && p.z < head.z + 0.01f && p.z > head.z - 0.07f) root = p;
            var ways = new[] { new Vector3(0.25f, 1f, -0.35f), new Vector3(0.65f, 0.9f, -0.15f), new Vector3(-0.15f, 1f, -0.6f), new Vector3(0.45f, 0.8f, -0.75f) };
            var mesh = Shape("Cowlick" + Stamp(root) + Mathf.RoundToInt(k * 100f), 0.5f, b =>
            {
                for (var i = 0; i < ways.Length; i++)
                {
                    var way = ways[i].normalized;
                    var foot = root + new Vector3((i % 2 - 0.5f) * 0.016f, -0.012f, (i / 2 - 0.5f) * 0.016f);
                    Spike(b, foot, foot + way * (0.062f - 0.006f * i), 0.012f);
                }
            });
            FigureAttach(who, HumanBodyBones.Head, "Cowlick", mesh, Mat("Tuft"));
        }

        /// <summary>foot から tip へ細くなる四角錐</summary>
        static void Spike(Bank b, Vector3 foot, Vector3 tip, float half)
        {
            var way = (tip - foot).normalized;
            var u = Vector3.Cross(way, Vector3.forward).normalized * half;
            var v = Vector3.Cross(way, u).normalized * half * 0.6f;
            var ring = new[] { foot + u, foot + v, foot - u, foot - v };
            for (var i = 0; i < 4; i++)
            {
                Vector3 p = ring[i], q = ring[(i + 1) % 4];
                // 面の表は外
                if (Vector3.Dot(Vector3.Cross(q - p, tip - p), (p + q) * 0.5f - foot) < 0f) { var s = p; p = q; q = s; }
                b.Quad(p, q, tip, tip);
            }
        }

        /// <summary>マークの通勤の鞄。右の肩から斜めに掛け、左の腰の後ろへ下げる</summary>
        static void ShoulderBag(Transform who)
        {
            who.GetComponent<PersonMotion>().Still();
            var k = FigureSpan(who);
            var skin = FigureSkin(who);
            var hips = FigureAt(who, HumanBodyBones.Hips);
            var neck = FigureAt(who, HumanBodyBones.Neck);
            Vector3 high = new Vector3(hips.x + 0.105f * k, neck.y - 0.01f, 0f), low = new Vector3(hips.x - 0.15f * k, hips.y + 0.04f, 0f);
            const int Steps = 9;
            var front = new Vector3[Steps];
            var back = new Vector3[Steps];
            for (var i = 0; i < Steps; i++)
            {
                var at = Vector3.Lerp(high, low, i / (float)(Steps - 1));
                float zf = -9f, zb = 9f;
                foreach (var p in skin)
                {
                    if (Mathf.Abs(p.x - at.x) > 0.035f || Mathf.Abs(p.y - at.y) > 0.035f) continue;
                    zf = Mathf.Max(zf, p.z);
                    zb = Mathf.Min(zb, p.z);
                }
                if (zf < -8f) zf = zb = i > 0 ? (front[i - 1].z + back[i - 1].z) * 0.5f : neck.z;
                front[i] = new Vector3(at.x, at.y, zf + 0.012f);
                back[i] = new Vector3(at.x, at.y, zb - 0.012f);
            }
            var top = 0f;
            foreach (var p in skin)
                if (Mathf.Abs(p.x - high.x) < 0.03f && p.z < front[0].z && p.z > back[0].z && p.y < neck.y + 0.10f) top = Mathf.Max(top, p.y);
            var crest = new Vector3(high.x, top + 0.012f, (front[0].z + back[0].z) * 0.5f);
            var bag = new Vector3(low.x + 0.03f * k, low.y - 0.09f * k, back[Steps - 1].z - 0.045f * k);
            var mesh = Shape("ShoulderBag" + Stamp(bag) + Mathf.RoundToInt(k * 100f), 0.5f, b =>
            {
                for (var i = 0; i + 1 < Steps; i++)
                {
                    Strap(b, front[i], front[i + 1], Vector3.forward);
                    Strap(b, back[i], back[i + 1], Vector3.back);
                }
                Strap(b, front[0], crest, Vector3.up);
                Strap(b, crest, back[0], Vector3.up);
                Strap(b, front[Steps - 1], back[Steps - 1], Vector3.left);
                var turn = Quaternion.Euler(0f, 14f, 0f);
                b.Box(bag, new Vector3(0.34f, 0.25f, 0.08f) * k, turn);
                // かぶせの蓋
                b.Box(bag + turn * new Vector3(0f, 0.045f, -0.043f) * k, new Vector3(0.345f, 0.17f, 0.012f) * k, turn);
            });
            FigureAttach(who, HumanBodyBones.Chest, "ShoulderBag", mesh, Mat("Briefcase"));
        }

        /// <summary>肩紐の一節。from から to まで、out の側を表にした幅 3.6 cm の帯</summary>
        static void Strap(Bank b, Vector3 from, Vector3 to, Vector3 face)
        {
            var way = to - from;
            if (way.sqrMagnitude < 1e-6f) return;
            b.Box((from + to) * 0.5f, new Vector3(0.036f, 0.006f, way.magnitude + 0.008f), Quaternion.LookRotation(way, face));
        }

        /// <summary>エレナの頭の上の眼鏡。額の髪の生え際に載せ、つるは頭の両脇へ回す</summary>
        static void HeadGlasses(Transform who)
        {
            who.GetComponent<PersonMotion>().Still();
            var k = FigureSpan(who);
            var bone = FigureBone(who, HumanBodyBones.Head);
            var eyes = (FigureAt(who, HumanBodyBones.LeftEye) + FigureAt(who, HumanBodyBones.RightEye)) * 0.5f;
            if (bone == null || FigureBone(who, HumanBodyBones.LeftEye) == null) return;
            var y = eyes.y + 0.085f;
            float front = -9f, side = 0f;
            foreach (var p in FigureSkin(who))
            {
                if (Mathf.Abs(p.y - y) < 0.014f && Mathf.Abs(p.x - eyes.x) < 0.05f) front = Mathf.Max(front, p.z);
                if (Mathf.Abs(p.y - y) < 0.03f && Mathf.Abs(p.z - eyes.z + 0.09f) < 0.03f) side = Mathf.Max(side, Mathf.Abs(p.x - eyes.x));
            }
            if (front < -8f) return;
            side = Mathf.Max(side, 0.065f) + 0.004f;
            var tilt = Quaternion.Euler(-38f, 0f, 0f);
            var centre = new Vector3(eyes.x, y, front + 0.012f);
            var mesh = Shape("HeadGlasses" + Stamp(centre) + Mathf.RoundToInt(k * 100f), 0.5f, b =>
            {
                for (var s = -1; s <= 1; s += 2)
                {
                    var lens = new Vector3(s * 0.034f, 0f, 0f);
                    for (var i = 0; i < 8; i++)
                    {
                        var a = Mathf.PI * 2f * (i + 0.5f) / 8f;
                        var at = lens + new Vector3(Mathf.Cos(a) * 0.026f, Mathf.Sin(a) * 0.021f, 0f);
                        b.Box(centre + tilt * at, new Vector3(0.0055f, 0.021f, 0.0055f), tilt * Quaternion.Euler(0f, 0f, a * Mathf.Rad2Deg));
                    }
                    // つる
                    Vector3 hinge = centre + tilt * new Vector3(s * 0.061f, 0.004f, 0f), end = new Vector3(eyes.x + s * side, y - 0.012f, eyes.z - 0.095f);
                    b.Box((hinge + end) * 0.5f, new Vector3(0.005f, 0.006f, Vector3.Distance(hinge, end)), Quaternion.LookRotation(end - hinge));
                }
                b.Box(centre, new Vector3(0.018f, 0.005f, 0.005f), tilt);
            });
            FigureAttach(who, HumanBodyBones.Head, "HeadGlasses", mesh, Mat("Spectacles"));
        }
    }
}
