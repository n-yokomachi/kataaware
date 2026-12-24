using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>立っている人の揺れと、人の歩く区間を撮って測る所</summary>
    public static partial class MotionShots
    {
        /// <summary>立っている人を正面と真横から長く撮る。歩いて止まる線も真横から撮る</summary>
        public static void Sways() { Run(ShootSways); }
        /// <summary>場面 4 の歩く区間の速さと、選ばれた歩き方の表</summary>
        public static void Segments() { Run(TableSegments); }
        /// <summary>場面 4 の全員を揺れの有無で流し、頭・足首・手の動いた幅と、手が触れている物の表を書く</summary>
        public static void Touches() { Run(TableTouches); }

        /// <summary>場面 4 のほかの場面の、同じ表</summary>
        public static void Elsewhere() { Run(TableElsewhere); }
        /// <summary>場面 4 の全員の、話す時に身振りを打てる腕と、腕の角の表</summary>
        public static void Arms() { Run(TableArms); }
        /// <summary>座る・立つの途中を真横から撮る。話す身振りも同じ所で撮る</summary>
        public static void Sits() { Run(ShootSits); }

        /// <summary>揺れの大きさ（-life）。渡さなければ組み立てた値のまま</summary>
        static void Enliven(PersonMotion who)
        {
            var asked = Arg("-life", null);
            if (asked != null) who.Life = float.Parse(asked, CultureInfo.InvariantCulture);
        }

        static void TableArms()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var rows = new StringBuilder("記憶\t人\t座る\t打てる腕\t右の上腕\t右の前腕\t右の肘\t左の上腕\t左の前腕\t左の肘\t持ち物\n");
            for (var n = 0; n < takes.Length; n++)
            {
                takes[n].gameObject.SetActive(true);
                foreach (var who in takes[n].GetComponentsInChildren<PersonMotion>(true))
                {
                    for (var t = who.transform; t != takes[n]; t = t.parent) t.gameObject.SetActive(true);
                    who.Restart();
                    who.Late();
                    for (var i = 0; i < 24; i++) { who.Step(Dt); who.Late(); }
                    var arms = (Transform[])Of(who, "talkArms");
                    var free = (int)typeof(PersonMotion).GetMethod("FreeArm", Any).Invoke(who, null);
                    rows.AppendFormat("{0}\t{1}\t{2}\t{3}", n + 1, who.name, who.Seated ? "座る" : "", free == 0 ? "右" : free == 1 ? "左" : "無し");
                    for (var i = 0; i + 2 < arms.Length; i += 3)
                    {
                        Vector3 upper = arms[i + 1].position - arms[i].position, fore = arms[i + 2].position - arms[i + 1].position;
                        rows.AppendFormat("\t{0:0}\t{1:0}\t{2:0}", Vector3.Angle(upper, Vector3.down), Vector3.Angle(fore, Vector3.down), Vector3.Angle(upper, fore));
                    }
                    rows.Append('\t');
                    foreach (var h in (Transform[])Of(who, "carried")) if (h != null) rows.Append(h.name).Append(' ');
                    rows.Append('\n');
                    who.Close();
                }
                takes[n].gameObject.SetActive(false);
            }
            File.WriteAllText(Path.Combine(dir, "arms.tsv"), rows.ToString());
        }

        static void ShootSits()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var found = new List<PersonMotion>();
            for (var n = 0; n < takes.Length; n++)
                foreach (var who in takes[n].GetComponentsInChildren<PersonMotion>(true))
                    if (who.CanShift) { found.Add(Copy(takes, n, who.name)); log.AppendLine("座る・立つ\t記憶" + (n + 1) + "\t" + who.name); }
            var talker = Copy(takes, 8, "Mother");
            Build();
            foreach (var p in found) p.gameObject.SetActive(false);
            // 身振りは割合で打つので、撮る間は必ず打たせる
            Action<PersonMotion, int> talk = (who, i) => { if (i == 0) who.Speak(4f); if (i == 1) Put(who, "handsTalk", true); };
            Pass("talk_side", talker, 40, talk);
            talker.gameObject.SetActive(false);
            foreach (var p in found)
            {
                p.gameObject.SetActive(true);
                // 1.2 秒で移る
                Pass("shift_" + p.name, p, 20, (who, i) => who.Shift(Mathf.SmoothStep(0f, 1f, (i - 2) / 14f)));
                p.gameObject.SetActive(false);
            }
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var twin = Turned();
            if (twin == null) return;
            lines.Clear();
            Build();
            Pass("talk_twin", twin, 40, talk);
        }

        /// <summary>その場で count こま流し、こまごとに each を呼んで真横と斜め前から撮る</summary>
        static void Pass(string name, PersonMotion who, int count, Action<PersonMotion, int> each)
        {
            // 写したばかりの人は、起こし直さないと写らない
            who.gameObject.SetActive(false);
            who.gameObject.SetActive(true);
            who.Life = 0f;
            who.Restart();
            who.Late();
            var folder = Path.Combine(dir, name);
            Directory.CreateDirectory(folder);
            var rows = new StringBuilder(Header());
            var seen = who.Ticks;
            for (var made = 0; made < count;)
            {
                each(who, made);
                while (who.Ticks == seen) { who.Step(Dt); who.Late(); }
                seen = who.Ticks;
                rows.Append(Row(made, made * PersonMotion.Tick, who, Stage, ""));
                Shoot(Side(0f), Path.Combine(folder, string.Format("side_{0:000}.png", made)));
                Shoot(Slant(0f), Path.Combine(folder, string.Format("slant_{0:000}.png", made)));
                made++;
            }
            File.WriteAllText(Path.Combine(folder, "bones.tsv"), rows.ToString());
            who.Close();
        }

        static void ShootSways()
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var all = new[] { Copy(takes, 12, "Mother"), Copy(takes, 15, "Husband"), Copy(takes, 1, "Daughter"), Copy(takes, 11, "Senior") };
            var tags = new[] { "woman", "man", "child", "senior" };
            Build();
            Sway(all, tags);
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var twin = Turned();
            if (twin == null) { log.AppendLine("裏返した人が見つからない"); return; }
            lines.Clear();
            Build();
            Sway(new[] { twin }, new[] { "twin" });
        }

        /// <summary>庭の、体を左右に裏返した人の写しを台に置いて返す</summary>
        static PersonMotion Turned()
        {
            PersonMotion twin = null;
            foreach (var m in Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                if (twin == null && m.Body != null && m.Body.lossyScale.x < 0f) twin = m;
            if (twin == null) return null;
            var copy = Object.Instantiate(twin.gameObject);
            copy.transform.SetParent(null);
            copy.SetActive(true);
            foreach (var s in copy.GetComponentsInChildren<SkinnedMeshRenderer>(true)) { s.forceMatrixRecalculationPerRender = true; s.updateWhenOffscreen = true; }
            copy.transform.SetPositionAndRotation(Stage, Quaternion.identity);
            return copy.GetComponent<PersonMotion>();
        }

        static void Sway(PersonMotion[] all, string[] tags)
        {
            for (var i = 0; i < all.Length; i++)
            {
                foreach (var p in all) p.gameObject.SetActive(p == all[i]);
                Record("sway_" + tags[i], all[i], new Path3(), 0.01f, 240, 2, null, Front(0f), Side(0f));
                if (tags[i] == "twin") continue;
                var walk = new Path3 { to = new Vector3(0f, 0f, all[i].Natural * 1.8f), at = 1f, span = 2.4f, ease = true };
                Record("step_" + tags[i], all[i], walk, 0.01f, 60, 1, null, Side(all[i].Natural * 0.9f, 1.15f));
            }
        }

        static void TableSegments()
        {
            var d = OpenDive();
            var takes = (Transform[])Of(d, "takes");
            var rows = new StringBuilder("記憶\t人\t線\t距離 m\t秒\t平均 m/s\t頂点 m/s\t自然な速さ\t比\t歩き方\t走ったこま\n");
            for (var n = 0; n < takes.Length; n++)
            {
                takes[n].gameObject.SetActive(true);
                foreach (var m in takes[n].GetComponentsInChildren<Mover>(true))
                {
                    var who = m.GetComponent<PersonMotion>();
                    if (who == null) continue;
                    for (var t = who.transform; t != takes[n]; t = t.parent) t.gameObject.SetActive(true);
                    foreach (var s in who.GetComponentsInChildren<SkinnedMeshRenderer>(true)) s.forceMatrixRecalculationPerRender = true;
                    var parted = m.Returns && m.NextCue >= 0;
                    Segment(rows, n, who, m, 1, m.At, m.Span, t => m.Play(t, -1f));
                    if (m.Returns) Segment(rows, n, who, m, 2, m.NextAt, m.NextSpan, t => m.Play(parted ? m.At + m.Span + 1f : t, t));
                }
                takes[n].gameObject.SetActive(false);
            }
            File.WriteAllText(Path.Combine(dir, "segments.tsv"), rows.ToString());
        }

        static void Segment(StringBuilder rows, int take, PersonMotion who, Mover m, int leg, float at, float span, Action<float> place)
        {
            var clock = at - 0.5f;
            place(clock);
            Physics.SyncTransforms();
            who.Restart();
            who.Late();
            int seen = who.Ticks, runs = 0, walks = 0;
            float far = 0f, peak = 0f;
            var was = who.transform.position;
            var last = was;
            while (clock < at + span + 0.3f)
            {
                clock += Dt;
                place(clock);
                Physics.SyncTransforms();
                var now = who.transform.position;
                far += new Vector2(now.x - last.x, now.z - last.z).magnitude;
                last = now;
                who.Step(Dt);
                who.Late();
                if (who.Ticks == seen) continue;
                seen = who.Ticks;
                peak = Mathf.Max(peak, new Vector2(now.x - was.x, now.z - was.z).magnitude * PersonMotion.Fps);
                was = now;
                if (who.Current == PersonMotion.Gait.Run) runs++;
                else if (who.Current == PersonMotion.Gait.Walk) walks++;
            }
            rows.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:0.00}\t{4:0.00}\t{5:0.00}\t{6:0.00}\t{7:0.00}\t{8:0.00}\t{9}\t{10}/{11}\n", take + 1, who.name, leg, far, span, far / span, peak, who.Natural, peak / who.Natural,
                runs > 0 ? "走り" : walks > 0 ? "歩き" : "立ち", runs, runs + walks);
            who.Close();
        }

        const string TouchHeader = "記憶\t人\t座る\t据えた形\t揺らせる\t形の数\t頭の幅 前\t頭の幅 後 最小\t中央\t最大\t足首の幅 後\t止まった秒 前\t後\t左手のずれ\t右手のずれ\t両手の間のずれ\t触れている物\n";

        /// <summary>路地と村の人を、場面 4 と同じ表にする</summary>
        static void TableElsewhere()
        {
            var rows = new StringBuilder(TouchHeader);
            foreach (var scene in new[] { "Assets/Scenes/Alley.unity", BuildVillage.ScenePath })
            {
                EditorSceneManager.OpenScene(scene, OpenSceneMode.Single);
                var people = Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
                foreach (var p in people)
                    for (var t = p.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
                Touched(rows, Path.GetFileNameWithoutExtension(scene), people);
            }
            File.WriteAllText(Path.Combine(dir, "elsewhere.tsv"), rows.ToString());
        }

        /// <summary>people を一人ずつ揺れの有無で流し、表の行を書く</summary>
        static void Touched(StringBuilder rows, string label, PersonMotion[] people)
        {
            foreach (var f in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Exclude, FindObjectsSortMode.InstanceID))
            {
                if (f.sharedMesh == null || f.GetComponent<Collider>() != null) continue;
                var close = false;
                foreach (var p in people) close |= (f.GetComponent<Renderer>() != null) && f.GetComponent<Renderer>().bounds.SqrDistance(p.Body.position + Vector3.up) < 4f;
                if (close) f.gameObject.AddComponent<MeshCollider>();
            }
            Physics.SyncTransforms();
            foreach (var who in people)
            {
                var an = who.Body.GetComponentInChildren<Animator>(true);
                if (an == null || !an.isHuman) continue;
                var life = who.Life;
                // 一度目は体の向きが根へ寄る途中を含むので捨てる
                Trace(who, an);
                who.Life = 0f;
                var still = Trace(who, an);
                var near = Near(who, an, people);
                who.Life = life;
                var alive = Trace(who, an);
                var sways = (bool)Of(who, "swaying");
                who.Close();
                float handL = 0f, handR = 0f, gap = 0f;
                for (var i = 0; i < alive.Count; i++)
                {
                    handL = Mathf.Max(handL, Vector3.Distance(alive[i][13], still[i][13]));
                    handR = Mathf.Max(handR, Vector3.Distance(alive[i][16], still[i][16]));
                    gap = Mathf.Max(gap, Mathf.Abs(Vector3.Distance(alive[i][13], alive[i][16]) - Vector3.Distance(still[i][13], still[i][16])));
                }
                var head = new List<float>();
                for (var i = 0; i + 36 <= alive.Count; i += 6) head.Add(Range(alive, 6, i, 36));
                head.Sort();
                rows.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{15}\t{16}\t{4:0.0}\t{5:0.0}\t{6:0.0}\t{7:0.0}\t{8:0.0}\t{9:0.0}\t{10:0.0}\t{11:0.0}\t{12:0.0}\t{13:0.0}\t{14}\n", label, who.name, who.Seated ? "座る" : "", who.Stance ? "有" : "",
                    Range(still, 6, 0, 36) * 1000f, head[0] * 1000f, head[head.Count / 2] * 1000f, head[head.Count - 1] * 1000f,
                    Mathf.Max(Range(alive, 0, 0, alive.Count), Range(alive, 2, 0, alive.Count)) * 1000f, Frozen(still), Frozen(alive), handL * 1000f, handR * 1000f, gap * 1000f, near, sways ? "揺れる" : "", ((Transform[])Of(who, "posed")).Length > 0 ? ((Quaternion[])Of(who, "poses")).Length / ((Transform[])Of(who, "posed")).Length : 0);
            }
        }

        static void TableTouches()
        {
            var count = ((Transform[])Of(OpenDive(), "takes")).Length;
            var rows = new StringBuilder(TouchHeader);
            for (var n = 0; n < count; n++)
            {
                var d = OpenDive();
                var takes = (Transform[])Of(d, "takes");
                var type = typeof(DiveDirector);
                foreach (var f in new[] { "body", "volume", "daze", "feet" }) Put(d, f, null);
                Put(d, "skies", new PlaceSky[0]);
                type.GetMethod("Awake", Any).Invoke(d, null);
                Put(d, "chain", new DiveChain(((DiveRoster)Of(d, "roster")).Count, DiveIds.Listed, 8, new System.Random(1)));
                type.GetMethod("Shut", Any).Invoke(d, null);
                type.GetMethod("Play", Any).Invoke(d, new object[] { n, true });
                var people = takes[n].GetComponentsInChildren<PersonMotion>(false);
                Touched(rows, (n + 1).ToString(), people);
            }
            File.WriteAllText(Path.Combine(dir, "touches.tsv"), rows.ToString());
        }

        /// <summary>その場で 30 秒流し、こまごとの <see cref="Bones"/> の場所を返す</summary>
        static List<Vector3[]> Trace(PersonMotion who, Animator an)
        {
            who.Restart();
            who.Late();
            var made = new List<Vector3[]>();
            var seen = who.Ticks;
            while (made.Count < 360)
            {
                who.Step(Dt);
                who.Late();
                if (who.Ticks == seen) continue;
                seen = who.Ticks;
                made.Add(Array.ConvertAll(Bones, b => { var t = an.GetBoneTransform(b); return t != null ? t.position : Vector3.zero; }));
            }
            return made;
        }

        /// <summary>ボーンの場所の箱の対角。m</summary>
        static float Range(List<Vector3[]> all, int bone, int from, int count)
        {
            var box = new Bounds(all[from][bone], Vector3.zero);
            for (var i = from; i < from + count; i++) box.Encapsulate(all[i][bone]);
            return box.size.magnitude;
        }

        /// <summary>どのボーンも 3 mm より動かなかった最長の秒</summary>
        static float Frozen(List<Vector3[]> all)
        {
            var most = 0;
            for (var i = 0; i < all.Count; i++)
            {
                var j = i + 1;
                for (; j < all.Count; j++)
                {
                    var moved = false;
                    for (var b = 0; b < all[j].Length && !moved; b++) moved = (all[j][b] - all[i][b]).sqrMagnitude > 9e-6f;
                    if (moved) break;
                }
                most = Mathf.Max(most, j - i - 1);
            }
            return most / PersonMotion.Fps;
        }

        /// <summary>手の 9 cm 以内にある、自分の物でない物と、隣の人の手</summary>
        static string Near(PersonMotion who, Animator an, PersonMotion[] people)
        {
            var found = new List<string>();
            foreach (var b in new[] { HumanBodyBones.LeftMiddleProximal, HumanBodyBones.RightMiddleProximal })
            {
                var hand = an.GetBoneTransform(b);
                if (hand == null) hand = an.GetBoneTransform(b == HumanBodyBones.LeftMiddleProximal ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
                var side = b == HumanBodyBones.LeftMiddleProximal ? "左:" : "右:";
                foreach (var c in Physics.OverlapSphere(hand.position, 0.09f))
                    if (!c.transform.IsChildOf(who.transform)) found.Add(side + c.name);
                foreach (var p in people)
                {
                    if (p == who) continue;
                    foreach (var t in p.Body.GetComponentsInChildren<Transform>())
                        if (Vector3.Distance(t.position, hand.position) < 0.11f) { found.Add(side + p.name + "の" + t.name); break; }
                }
            }
            var hold = who.GetComponentsInChildren<Handed>();
            foreach (var h in hold) found.Add("持ち物:" + h.name);
            return string.Join(" ", found);
        }
    }
}
