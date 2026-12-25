using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 4 の、台詞に合わせて主と手を合わせる所。記憶 3・4 の白い石と、記憶 3・4・10 の手つなぎ。
    ///
    /// 渡す人は主のそばへ寄って手のひらを上にして差し出し（<see cref="Gesture"/> の near と until）、
    /// 主の手は、主の模型の腕を差し出した形で焼いた物を画面の下から出す（<see cref="HostHand"/>）。
    /// 行ごとの目の行き先（<see cref="Said.look"/>）は WriteDiveRoster にある
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>主の手の名前。行の目の行き先（<see cref="Said.look"/>）と揃える</summary>
        const string HostHandName = "HostHand";
        /// <summary>つないだ手の所の名前。これも行の目の行き先</summary>
        const string JoinedName = "Joined";

        static void HandOver(Transform takes, DiveRoster roster)
        {
            if (takes.childCount < 10) return;
            // 記憶 3。ソフィア「手出して。いいものあげる」（九行目）で寄って差し出し、アルベルト「石か。…」（十行目）で主の手へ移る。
            // 「白いの。…」（十一行目）で手を下ろす。主の手は「よく見えないな。…」（十二行目）で少し上げ、「なくさないでね」（十三行目）で下がる
            var take = takes.GetChild(2);
            casting = roster[2];
            var girl = take.Find("Granddaughter");
            var stone = girl.Find("Stone");
            // 七歳の背で、すぐそばの祖父の顔を見上げる
            LookUp(girl, 40f, 60f);
            // 「はーい。つかまって」（三行目）では、ベンチの主のそばへ来て空の手を出す。主が立って「ゆっくりでいいよ」（五行目）で下ろす
            Offer(girl, 0, 3, 5, 0.70f, new Vector3(-0.10f, 0.17f, 0.72f));
            Offer(girl, 1, 9, 11, 0.95f, new Vector3(-0.10f, 0.26f, 0.80f));
            PalmStone(girl, stone, 9);
            // 石は、池の縁の会話（七行目）まで手に無い
            var so = new SerializedObject(stone.GetComponent<Handed>());
            so.FindProperty("since").intValue = 7;
            so.ApplyModifiedPropertiesWithoutUndo();
            var hand = Palm(take, 2, girl, stone, 10, 13, 12);
            Reaches(stone.GetComponent<Handed>(), hand.GetComponent<Gesture>());
            // ベンチの前の会話（六行目まで）が終わったら主の脇へ来て手をつなぎ、池の縁の会話が始まったら離して向き合う
            var joined = Join(take, 2, girl, null, false, 6, 7, new Vector3(0.23f, 0.86f, 0.24f), new Vector2(0.35f, 0.28f), new Vector3(-1.1f, 0f, 4.3f), null);
            Leads(joined, new Vector3(-1.1f, 0f, 4.3f));
            // 並ぶ所を先に決め、下がる・寄る仕草がその上から動かす
            joined.SetAsFirstSibling();
            Near(AddGesture(girl, 7, 0f, 0.01f, 0f, -1, false, 0f), 0.95f);
            UnposeFigures(take);

            // 記憶 4。同じ行（八行目）でアルベルトが手を差し出し、「ありがとう。大事にするよ」（九行目）でその手に載っている
            take = takes.GetChild(3);
            casting = roster[3];
            var old = take.Find("Grandfather");
            // 形を戻した後なので、立った形にしてから手に付ける
            old.GetComponent<PersonMotion>().Still();
            var given = Prop(old, "Stone", true, "Stone", 9, true, (b, w, k, s) => b.Box(w, Vector3.one * 0.04f));
            var gesture = Offer(old, 0, 8, 10, 1.00f, new Vector3(-0.10f, -0.70f, 0.60f));
            PalmStone(old, given, 8);
            Reaches(given.GetComponent<Handed>(), gesture);
            Lets(gesture);
            // 会話が終わったらソフィアの脇へ来て手をつなぎ、カルラとの会話（十・十一行目）まで並んで歩く。石は上着へしまう
            Join(take, 3, old, null, true, 9, 0, new Vector3(0.24f, 0.80f, 0.38f), new Vector2(0.60f, 0.32f), new Vector3(0.6f, 0f, 5.4f), given);
            UnposeFigures(take);

            // 記憶 10。門の柱に手を置いて振り返っているアルベルトの脇へ、ソフィアが着いた所で手をつなぐ
            take = takes.GetChild(9);
            casting = roster[9];
            var husband = take.Find("Husband");
            Rests(husband, GateSide, Vector3.up, Vector3.forward, new Vector3(0.1f, -1f, -0.35f));
            Join(take, -1, take.Find("Granddaughter"), husband, false, 0, 0, new Vector3(0.25f, 0.84f, 0.20f), Vector2.zero, Vector3.zero, null, 26.6f);
            UnposeFigures(take);

            // 記憶 11。門を閉めに来たアルベルトも、同じ柱に手を掛けたまま孫を振り返る
            take = takes.GetChild(10);
            casting = roster[10];
            // 主は背の低い子どもで、腰の高さの手は台詞の窓に隠れる。肩の近くの高さに掛ける
            Rests(take.Find("Grandfather"), GatePalm + new Vector3(-0.21f, 0.22f, 0f), Vector3.up, Vector3.forward, new Vector3(0.1f, -1f, -0.35f));
            UnposeFigures(take);
            Jolts(takes, roster);
        }

        /// <summary>主が東の内から見る時の所。体に隠れない西寄りに付け、肘は園の内へ逃がす。肘を体の外へ出すと、前腕が柱の中を通る</summary>
        static readonly Vector3 GateSide = new Vector3(-0.95f, 1.22f, GateZ - GatePost * 0.5f - 0.005f);

        /// <summary>門の西の柱の、園の内の面。手のひらを面の 5 mm 手前に付ける</summary>
        static readonly Vector3 GatePalm = new Vector3(-0.74f, 1.06f, GateZ - GatePost * 0.5f - 0.005f);

        /// <summary>座って始まり、until の行で立ち上がる人。根は立った所にあり、腰は back m 後ろの座面へ下ろす</summary>
        static void Rises(Transform who, int pose, float back, int until, float rise)
        {
            // 記憶に入った時にはもう座りきっている
            var g = Posture(who, pose, 5, new Vector3(0f, 0f, -back), 0, -rise, rise);
            var so = new SerializedObject(g);
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>着いたとみなす長さ。DiveDirector の reach（1.6 m）より少し長くして、先に手を離して前へ出る</summary>
        const float LeadsWithin = 1.7f;

        /// <summary>
        /// 手をつないだ相手が立ち入らない所。門へ上がる小径の東の生け垣（ParkHedge の二つ目）と、門の外の歩道。
        /// 生け垣には当たり判定が無く、門は開いているので、先回りの所に選ばれる
        /// </summary>
        static readonly Rect[] Shuns = { Rect.MinMaxRect(1.5f, 3.2f, 2.4f, 8.7f), Rect.MinMaxRect(-12f, GateZ - 0.05f, 12f, GateZ + 8f) };

        /// <summary>手をつないだ相手が知っている行き先。次の会話の行き先（<see cref="Take.Stop"/>）と揃える</summary>
        static void Leads(Transform joined, Vector3 goal)
        {
            var so = new SerializedObject(joined.GetComponent<HandInHand>());
            so.FindProperty("goal").vector3Value = goal;
            so.FindProperty("arrive").floatValue = LeadsWithin;
            var shuns = so.FindProperty("shuns");
            shuns.arraySize = Shuns.Length;
            for (var i = 0; i < Shuns.Length; i++) shuns.GetArrayElementAtIndex(i).rectValue = Shuns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Near(Gesture g, float near)
        {
            var so = new SerializedObject(g);
            so.FindProperty("near").floatValue = near;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Lets(Gesture g)
        {
            var so = new SerializedObject(g);
            so.FindProperty("lets").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 手をつなぐ二人（<see cref="HandInHand"/>）。partner が主（番号 host）の脇へ来る。other があればその人と、立ち位置を変えずにつなぐ。
        /// 主の腕は、右の脇の相手とつなぐ形に焼く
        /// </summary>
        static Transform Join(Transform take, int host, Transform partner, Transform other, bool grown, int cue, int until,
            Vector3 meet, Vector2 stand, Vector3 toward, Transform stowed, float notBefore = 0f)
        {
            var go = new GameObject(JoinedName).transform;
            go.SetParent(take, false);
            var hands = go.gameObject.AddComponent<HandInHand>();
            var so = new SerializedObject(hands);
            if (host >= 0)
            {
                Person person;
                if (!DiveCast.TryByEntry(host, out person)) throw new System.InvalidOperationException("主の体が無い: " + host);
                WithFigure(person, (an, left) =>
                {
                    var palm = new Vector3(meet.x, meet.y, meet.z);
                    new HandGuide(an, true).Apply(HandInHand.Clasp(palm, Quaternion.identity, !grown, 1f, HandInHand.SizeOf(an, !left)), 1f);
                    so.FindProperty("arm").objectReferenceValue = ArmSkin(go, an, left, palm, "HoldArm" + person.id);
                    so.FindProperty("shoulder").vector3Value = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).position - palm;
                });
            }
            so.FindProperty("partner").objectReferenceValue = partner.GetComponent<PersonMotion>();
            so.FindProperty("other").objectReferenceValue = other != null ? other.GetComponent<PersonMotion>() : null;
            so.FindProperty("meet").vector3Value = meet;
            so.FindProperty("beside").floatValue = stand.x;
            so.FindProperty("ahead").floatValue = stand.y;
            so.FindProperty("grown").boolValue = grown;
            so.FindProperty("toward").vector3Value = toward;
            so.FindProperty("stowed").objectReferenceValue = stowed != null ? stowed.GetComponentInChildren<Renderer>(true) : null;
            so.ApplyModifiedPropertiesWithoutUndo();
            var g = AddGesture(go, cue, 0f, other != null ? 0.5f : 0.01f, 0f, -1, false, notBefore);
            so = new SerializedObject(g);
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
            hands.Clear();
            return go;
        }

        /// <summary>右手を物の面に付けたまま立つ。palm は手のひらの所、fingers と into は指と手のひらの向き。どれも Take のローカル</summary>
        static void Rests(Transform who, Vector3 palm, Vector3 fingers, Vector3 into, Vector3? elbow = null)
        {
            Person person;
            if (!CastOf(who.name, out person)) throw new System.InvalidOperationException("配役に無い: " + who.name);
            var turn = Quaternion.Inverse(who.localRotation);
            var at = turn * (palm - who.localPosition);
            var turns = new Quaternion[3];
            var kept = new HandHold();
            WithFigure(person, (an, left) =>
            {
                var size = HandInHand.SizeOf(an, !left);
                var hold = new HandHold { fingers = turn * fingers, back = turn * -into, pole = elbow.HasValue ? turn * elbow.Value : new Vector3(0.6f, -1f, -0.3f), curl = 0.1f, grip = 0.1f, open = 1f };
                hold.wrist = at - hold.fingers * (size * 0.85f) + hold.back * (size * 0.32f);
                var guide = new HandGuide(an, true);
                Debug.Log(string.Format("{0} の手が柱まで届かない長さ {1:0.000} m", who.name, guide.Short(hold)));
                guide.Apply(hold, 1f);
                // 手の頂点のうち面にいちばん近い所が、面のすぐ手前に来る深さへ合わせる
                var push = turn * into;
                hold.wrist += push * (Vector3.Dot(at, push) + 0.002f - Deepest(an, guide.Hand, push));
                guide.Apply(hold, 1f);
                kept = hold;
                Debug.Log(string.Format("{0} の体と腕の頂点のうち、柱の中にある数 {1}", who.name, InGatePost(an, who)));
                var back = Quaternion.Inverse(an.transform.rotation);
                turns[0] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).rotation;
                turns[1] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).rotation;
                turns[2] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).rotation;
            });
            var so = new SerializedObject(who.GetComponent<PersonMotion>());
            Fill(so.FindProperty("posed"), GestureArm(who));
            var q = so.FindProperty("poses");
            q.arraySize = 3;
            for (var i = 0; i < 3; i++) q.GetArrayElementAtIndex(i).quaternionValue = turns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            // 記憶の頭から掛かっていて、戻らない
            so = new SerializedObject(AddGesture(who, 0, -1f, 0.5f, 0f, 0, false, 0f));
            so.FindProperty("until").intValue = 99;
            so.ApplyModifiedPropertiesWithoutUndo();
            // 体がひねっても手のひらが面から離れないよう、置かれた後に寄せ直す
            var go = new GameObject("PalmRest").transform;
            go.SetParent(who.parent, false);
            so = new SerializedObject(go.gameObject.AddComponent<PalmRest>());
            so.FindProperty("who").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.FindProperty("wrist").vector3Value = who.localPosition + who.localRotation * kept.wrist;
            so.FindProperty("fingers").vector3Value = who.localRotation * kept.fingers;
            so.FindProperty("back").vector3Value = who.localRotation * kept.back;
            so.FindProperty("pole").vector3Value = who.localRotation * kept.pole;
            so.ApplyModifiedPropertiesWithoutUndo();
            so = new SerializedObject(AddGesture(go, 0, -1f, 0.5f, 0f, -1, false, 0f));
            so.FindProperty("until").intValue = 99;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>今の形の体の頂点のうち、門の西の柱と根元の石の中にある数</summary>
        static int InGatePost(Animator an, Transform who)
        {
            var skin = BuildDiveCast.Body(an.gameObject);
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var n = 0;
            foreach (var v in mesh.vertices)
            {
                var p = who.localPosition + who.localRotation * skin.transform.TransformPoint(v);
                var half = GatePost * 0.5f + (p.y < 0.30f ? 0.04f : 0f);
                if (Mathf.Abs(p.x - GatePostWest) < half && Mathf.Abs(p.z - GateZ) < half && p.y < 2.1f) n++;
            }
            Object.DestroyImmediate(mesh);
            return n;
        }

        /// <summary>手（手首から 0.2 m の内）の頂点が、into の向きへいちばん出ている所</summary>
        static float Deepest(Animator an, Transform hand, Vector3 into)
        {
            var skin = BuildDiveCast.Body(an.gameObject);
            var mesh = new Mesh();
            skin.BakeMesh(mesh, true);
            var most = float.MinValue;
            foreach (var v in mesh.vertices)
            {
                var p = skin.transform.TransformPoint(v);
                if (Vector3.Distance(p, hand.position) < 0.2f) most = Mathf.Max(most, Vector3.Dot(p, into));
            }
            Object.DestroyImmediate(mesh);
            return most;
        }

        static void Reaches(Handed handed, Gesture reach)
        {
            var so = new SerializedObject(handed);
            so.FindProperty("reach").objectReferenceValue = reach;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>
        /// 右の手のひらを上にして差し出す仕草。cue の行で主から near m の所へ寄り、until の行で下ろす。
        /// wrist は肩から見た手首の所で、腕の長さに対する割合（x は体の外が正）
        /// </summary>
        static Gesture Offer(Transform who, int index, int cue, int until, float near, Vector3 wrist)
        {
            Person person;
            if (!CastOf(who.name, out person)) throw new System.InvalidOperationException("配役に無い: " + who.name);
            var turns = new Quaternion[3];
            WithFigure(person, (an, left) =>
            {
                OfferArm(an, left, wrist);
                var back = Quaternion.Inverse(an.transform.rotation);
                turns[0] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm).rotation;
                turns[1] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm).rotation;
                turns[2] = back * an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand).rotation;
            });
            var so = new SerializedObject(who.GetComponent<PersonMotion>());
            Fill(so.FindProperty("posed"), GestureArm(who));
            var q = so.FindProperty("poses");
            q.arraySize = Mathf.Max(q.arraySize, (index + 1) * 3);
            for (var i = 0; i < 3; i++) q.GetArrayElementAtIndex(index * 3 + i).quaternionValue = turns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            var g = AddGesture(who, cue, 0.1f, 0.45f, 0f, index, false, 0f);
            so = new SerializedObject(g);
            so.FindProperty("near").floatValue = near;
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
            return g;
        }

        static void OfferArm(Animator an, bool left, Vector3 wrist)
        {
            var upper = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var lower = an.GetBoneTransform(left ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var arm = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
            var shoulder = upper.position;
            BodyPoser.Arm(an, left, shoulder + wrist * arm, shoulder + new Vector3(0.18f, -0.9f, -0.1f), new Vector3(-0.12f, 0.08f, 1f), Vector3.up);
        }

        /// <summary>模型の写しを原点に +z 向きで立たせて使う。left は人の根の座で x が正の側の手が、模型の左手か</summary>
        static void WithFigure(Person person, System.Action<Animator, bool> use)
        {
            var m = RocketboxMemory.ById(person.id);
            var scratch = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(BuildDiveCast.PrefabPath(m)));
            scratch.hideFlags = HideFlags.HideAndDontSave;
            scratch.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            try
            {
                var an = scratch.transform.Find("Figure").GetComponent<Animator>();
                an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                an.applyRootMotion = false;
                BodyPoser.Stand(an, BuildDiveCast.Clip(person.female, "Idle"));
                BuildDiveCast.Size(an, m.Proportion);
                BuildDiveCast.Curl(an, person.curl);
                use(an, an.GetBoneTransform(HumanBodyBones.RightHand).position.x < 0f);
            }
            finally
            {
                Object.DestroyImmediate(scratch);
            }
        }

        /// <summary>手のひらの真ん中の、皮のすぐ外</summary>
        static Vector3 PalmAt(Animator an, bool left)
        {
            var hand = an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var mid = an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleProximal : HumanBodyBones.RightMiddleProximal);
            var length = Vector3.Distance(hand.position, mid.position);
            return Vector3.Lerp(hand.position, mid.position, 0.85f) + BodyPoser.PalmDir(an, left) * (length * 0.32f);
        }

        /// <summary>
        /// 白い石を手のひらに載る所へ置き直す。目の行き先の印（子の Mark）も付ける。
        /// 石はボーンに付いて動くので、立った形の手のひらの上に置く
        /// </summary>
        static void PalmStone(Transform who, Transform stone, int seed)
        {
            var motion = who.GetComponent<PersonMotion>();
            motion.Still();
            // 据えた形を歩き出して解く人の持ち物は、立った形の手に付けてある（Prop）。同じ形で測る
            var loose = new SerializedObject(motion).FindProperty("letsGo").boolValue;
            if (loose && motion.Idle != null) motion.Idle.SampleAnimation(motion.Body.gameObject, 0f);
            var an = who.GetComponentInChildren<Animator>(true);
            var left = Hand(who, true) == HumanBodyBones.LeftHand;
            var up = who.InverseTransformDirection(BodyPoser.PalmDir(an, left));
            var along = who.InverseTransformDirection(BodyPoser.FingerDir(an, left));
            var at = who.InverseTransformPoint(PalmAt(an, left)) + up * 0.010f;
            stone.GetComponentInChildren<MeshFilter>(true).sharedMesh = Pebble("Pebble" + Stamp(at), at, Quaternion.LookRotation(along, up));
            var mark = new GameObject("Mark").transform;
            mark.SetParent(stone, false);
            mark.localPosition = at;
            motion.Still();
        }

        /// <summary>石を一回りする頂点の数と、上から下までの段の数。196 ポリゴン</summary>
        const int PebbleRound = 14, PebbleRows = 8;

        /// <summary>
        /// 丸い小石。5.2 × 4.2 × 2.6 cm。頂点を隣の面と共有して、法線をなめらかにつなぐ。
        /// 箱を重ねた形では面ごとに影が切れて、折れた紙に見えた。大きさのゆがみは、球に見えないだけの弱さにする
        /// </summary>
        static Mesh Pebble(string name, Vector3 at, Quaternion turn)
        {
            Mesh mesh;
            if (shapes.TryGetValue(name, out mesh) && mesh != null) return mesh;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            for (var r = 0; r <= PebbleRows; r++)
            {
                var down = Mathf.PI * r / PebbleRows;
                var count = r == 0 || r == PebbleRows ? 1 : PebbleRound;
                for (var k = 0; k < count; k++)
                {
                    var round = 2f * Mathf.PI * k / PebbleRound;
                    var way = new Vector3(Mathf.Sin(down) * Mathf.Cos(round), Mathf.Cos(down), Mathf.Sin(down) * Mathf.Sin(round));
                    var bulge = 1f + 0.05f * Mathf.Sin(way.x * 2.1f + way.z * 1.3f + 0.6f) + 0.03f * Mathf.Cos(way.z * 3.1f - way.y * 1.7f);
                    var p = Vector3.Scale(way, new Vector3(0.0200f, 0.0125f, 0.0250f)) * bulge;
                    verts.Add(at + turn * p);
                    uvs.Add(new Vector2(p.x, p.z));
                }
            }
            for (var r = 0; r < PebbleRows; r++)
                for (var k = 0; k < PebbleRound; k++)
                {
                    int a = PebbleAt(r, k), b = PebbleAt(r, k + 1), c = PebbleAt(r + 1, k), d = PebbleAt(r + 1, k + 1);
                    if (a != b) tris.AddRange(new[] { a, b, c });
                    if (c != d) tris.AddRange(new[] { b, d, c });
                }
            mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var path = Generated + name.Replace('.', '_') + ".asset";
            ProcMesh.Save(mesh, path);
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            shapes[name] = mesh;
            return mesh;
        }

        /// <summary>石の段 row、一回りの round 番目の頂点。いちばん上と下は一点</summary>
        static int PebbleAt(int row, int round)
        {
            if (row == 0) return 0;
            if (row == PebbleRows) return 1 + (PebbleRows - 1) * PebbleRound;
            return 1 + (row - 1) * PebbleRound + round % PebbleRound;
        }

        /// <summary>
        /// 主の右手。cue の行で画面の下から出て、相手の手の石の所で受け取り、体の前へ引く。until の行で下がる。
        /// 主の模型を立たせて腕を前へ出した形で焼くので、肘と袖は体の側へ続く
        /// </summary>
        static Transform Palm(Transform take, int host, Transform partner, Transform stone, int cue, int until, int lift)
        {
            Person person;
            if (!DiveCast.TryByEntry(host, out person)) throw new System.InvalidOperationException("主の体が無い: " + host);
            var go = new GameObject(HostHandName).transform;
            go.SetParent(take, false);
            var rest = Vector3.zero;
            MeshRenderer arm = null;
            WithFigure(person, (an, left) =>
            {
                OfferArm(an, left, new Vector3(-0.28f, -0.32f, 0.72f));
                var palm = PalmAt(an, left);
                rest = palm - BodyPoser.Eyes(an);
                // 目の真ん中から右へ寄せ、向き合う人の顔を隠さない
                rest.x = 0.13f;
                arm = ArmSkin(go, an, left, palm, "HostArm" + person.id);
            });
            var item = Piece(go, "Stone", Pebble("PebbleHost", Vector3.up * 0.010f, Quaternion.identity), Mat("Stone"));
            var hand = go.gameObject.AddComponent<HostHand>();
            var so = new SerializedObject(hand);
            so.FindProperty("arm").objectReferenceValue = arm;
            so.FindProperty("item").objectReferenceValue = item.GetComponent<MeshRenderer>();
            so.FindProperty("partner").objectReferenceValue = partner.GetComponent<PersonMotion>();
            so.FindProperty("meet").objectReferenceValue = stone.Find("Mark");
            so.FindProperty("rest").vector3Value = rest;
            so.FindProperty("liftCue").intValue = lift;
            so.ApplyModifiedPropertiesWithoutUndo();
            var g = AddGesture(go, cue, 0f, 0.4f, 0f, -1, false, 0f);
            so = new SerializedObject(g);
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
            hand.Clear();
            Debug.Log(string.Format("主の手 {0}: 目から見た手のひら {1:0.00}", person.id, rest));
            return go;
        }

        /// <summary>模型の今の形から、右か左の腕の皮だけを抜いて一枚のメッシュに焼く。原点は origin</summary>
        static MeshRenderer ArmSkin(Transform parent, Animator an, bool left, Vector3 origin, string name)
        {
            var top = an.GetBoneTransform(left ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var smr = BuildDiveCast.Body(an.gameObject);
            var src = smr.sharedMesh;
            var bones = smr.bones;
            var mine = new bool[bones.Length];
            for (var i = 0; i < bones.Length; i++) mine[i] = bones[i] != null && bones[i].IsChildOf(top);
            var weights = src.boneWeights;
            var tmp = new Mesh();
            smr.BakeMesh(tmp, true);
            var at = smr.transform.localToWorldMatrix;
            Vector3[] p = tmp.vertices, n = tmp.normals;
            var uv = src.uv;
            var tangents = tmp.tangents;
            var colors = src.colors;
            var map = new int[p.Length];
            for (var i = 0; i < p.Length; i++)
            {
                var w = weights[i];
                var share = (mine[w.boneIndex0] ? w.weight0 : 0f) + (mine[w.boneIndex1] ? w.weight1 : 0f) + (mine[w.boneIndex2] ? w.weight2 : 0f) + (mine[w.boneIndex3] ? w.weight3 : 0f);
                map[i] = share > 0.5f ? -2 : -1;
            }
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tans = new List<Vector4>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            var subs = new List<int[]>();
            var mats = new List<Material>();
            for (var s = 0; s < src.subMeshCount; s++)
            {
                var tri = src.GetTriangles(s);
                var keep = new List<int>();
                for (var i = 0; i < tri.Length; i += 3)
                {
                    if (map[tri[i]] == -1 || map[tri[i + 1]] == -1 || map[tri[i + 2]] == -1) continue;
                    for (var j = 0; j < 3; j++)
                    {
                        var v = tri[i + j];
                        if (map[v] < 0)
                        {
                            map[v] = verts.Count;
                            verts.Add(at.MultiplyPoint3x4(p[v]) - origin);
                            norms.Add(at.MultiplyVector(n[v]).normalized);
                            if (tangents.Length > v)
                            {
                                var t = at.MultiplyVector(tangents[v]).normalized;
                                tans.Add(new Vector4(t.x, t.y, t.z, tangents[v].w));
                            }
                            uvs.Add(uv[v]);
                            if (colors.Length > v) cols.Add(colors[v]);
                        }
                        keep.Add(map[v]);
                    }
                }
                if (keep.Count == 0) continue;
                subs.Add(keep.ToArray());
                mats.Add(smr.sharedMaterials[Mathf.Min(s, smr.sharedMaterials.Length - 1)]);
            }
            Object.DestroyImmediate(tmp);
            var path = Generated + "/" + name + ".asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var made = mesh == null;
            if (made) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            if (tans.Count == verts.Count) mesh.SetTangents(tans);
            mesh.SetUVs(0, uvs);
            if (cols.Count == verts.Count) mesh.SetColors(cols);
            mesh.subMeshCount = subs.Count;
            for (var i = 0; i < subs.Count; i++) mesh.SetTriangles(subs[i], i);
            mesh.RecalculateBounds();
            if (made) AssetDatabase.CreateAsset(mesh, path);
            else EditorUtility.SetDirty(mesh);
            var skin = new GameObject("Arm");
            skin.transform.SetParent(parent, false);
            skin.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = skin.AddComponent<MeshRenderer>();
            r.sharedMaterials = mats.ToArray();
            r.renderingLayerMask = smr.renderingLayerMask;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Debug.Log(name + " ポリゴン数 " + mesh.triangles.Length / 3);
            return r;
        }
    }
}
