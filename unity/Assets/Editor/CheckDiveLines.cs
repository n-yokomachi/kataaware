using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 十六の記憶を頭から終わりまで流し、行ごとに、話している人が主の目から見えるか・こちらを向いているか・近すぎないかを表にする。
    /// 主は会話を始められる所に立ち、会話の間は動かない。行は決めた間で送る。
    ///
    /// -executeMethod HalfAware.EditorTools.MotionShots.Lines -shots 出力先（-only 2,5 で記憶を選ぶ。-stills で一秒後の絵、-film 8_3,11_4 でその記憶と行の毎こまの絵も撮る）
    /// </summary>
    public static partial class MotionShots
    {
        /// <summary>行を送る間。秒。一秒後を測ってから送る</summary>
        const float LineEvery = 2.4f;
        /// <summary>目から頭までの近さの下限。m</summary>
        const float CloseHead = 0.7f;
        /// <summary>話し手の顔と、主の目への向きとの差の上限。度</summary>
        const float FacingMost = 75f;
        /// <summary>頭が画面の高さに占める割合の上限と、頭の高さ。m</summary>
        const float HeadShare = 0.4f, HeadTall = 0.24f;

        public static void Lines() { Run(ShootLines); }

        /// <summary>話している間に話し手の手と頭が動いた長さ。行ごと。cm</summary>
        static readonly StringBuilder handRows = new StringBuilder();

        static void ShootLines()
        {
            handRows.Length = 0;
            handRows.Append("記憶\t行\t台詞\t話し手\t座る\t右手cm\t左手cm\t頭cm\t戻った手cm\n");
            var rows = new StringBuilder("記憶\t行\t台詞\t話し手\t時\t見える\t遮る物\t顔の差\t目から頭\t頭の割合\t画面x\t画面y\t判定\n");
            var close = new StringBuilder("記憶\t人\t行\t秒\t目から頭\t歩き\t話し手\n");
            var count = ((DiveRoster)Of(OpenDive(), "roster")).Count;
            for (var i = 0; i < count; i++)
                if (only == null || Array.IndexOf(only, i.ToString()) >= 0) Follow(i, rows, close);
            File.WriteAllText(Path.Combine(dir, "lines.tsv"), rows.ToString());
            File.WriteAllText(Path.Combine(dir, "close.tsv"), close.ToString());
            File.WriteAllText(Path.Combine(dir, "hands.tsv"), handRows.ToString());
        }

        static void Follow(int index, StringBuilder rows, StringBuilder close)
        {
            var d = OpenDive();
            var type = typeof(DiveDirector);
            var player = (PlayerController)Of(d, "player");
            var takes = (Transform[])Of(d, "takes");
            var roster = (DiveRoster)Of(d, "roster");
            var skies = (PlaceSky[])Of(d, "skies");
            var entry = roster[index];
            var take = takes[index];
            foreach (var n in new[] { "body", "volume", "daze", "feet" }) Put(d, n, null);
            Put(d, "skies", new PlaceSky[0]);
            type.GetMethod("Awake", Any).Invoke(d, null);
            Put(d, "chain", new DiveChain(roster.Count, DiveIds.Listed, 8, new System.Random(1)));
            type.GetMethod("Shut", Any).Invoke(d, null);
            type.GetMethod("Play", Any).Invoke(d, new object[] { index, true });
            var motions = take.GetComponentsInChildren<PersonMotion>(true);
            // 一回の起動の中で何枚も撮るので、撮るたびに肌をボーンへ合わせ直す。無いと最初の一枚の形のまま映る
            foreach (var skin in take.GetComponentsInChildren<SkinnedMeshRenderer>(true)) skin.forceMatrixRecalculationPerRender = true;
            foreach (var m in motions)
            {
                var said = Of(m, "talkAsked");
                m.Restart();
                m.Late();
                Put(m, "talkAsked", said);
            }
            var sky = skies[Array.IndexOf(DiveIds.Places, entry.place)];
            sky.Apply(null);
            Action<Camera> tune = c =>
            {
                c.clearFlags = sky.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
                c.backgroundColor = sky.flat;
            };
            var foot = player.transform;
            var at = player.Eye;
            at.localPosition = new Vector3(0f, entry.eyeHeight, 0.22f);
            player.EyeHeight = entry.eyeHeight;
            var steer = typeof(PlayerController).GetMethod("Steer", Any);
            var aim = typeof(PlayerController).GetMethod("Aim", Any);
            var step = type.GetMethod("Step", Any);
            var walking = type.GetMethod("Walking", Any);
            var talkable = type.GetMethod("Talkable", Any);
            var joined = take.GetComponentInChildren<HandInHand>(true);
            var talks = DiveEntry.Exchanges(entry.said);
            // 出る順の行。頭の声の後に、会話の行が続く
            var order = new List<int> { 0 };
            foreach (var t in talks) order.AddRange(t.lines);
            var stills = Array.IndexOf(Told, "-stills") >= 0;
            var film = Array.IndexOf(Told, "-film");
            var filmed = film >= 0 ? Told[film + 1].Split(',') : new string[0];
            var frame = 0;
            Transform talker = null;
            Vector3[] talkFrom = null, talkMost = null;
            var talkRow = -1;
            var nearest = new Dictionary<Transform, float>();
            var was = new Dictionary<Transform, Vector3>();
            float clock = 0f, since = 0f, wait = 0f, held = -1f, idle = 0f;
            Transform facing = null;
            var tried = new List<Vector3>();
            var began = d.Current;
            var line = 0;
            var later = false;
            while (clock < 400f && idle < 40f)
            {
                // 話しかけられる相手がいない時に押すと、板の出ている人の記憶へ潜ってしまう
                var press = false;
                wait += Dt;
                var ready = d.Talking || d.Leading || held >= 0f && facing != null && (Transform)Of(d, "shown") == facing && (bool)talkable.Invoke(d, new object[] { facing });
                if (wait >= LineEvery && ready) { press = true; wait = 0f; }
                step.Invoke(d, new object[] { Dt, press });
                if (d.Current != began) { log.AppendFormat("記憶 {0} から別の記憶へ移った\n", index); break; }
                var fresh = d.Spoken != line;
                if (fresh) tried.Clear();
                if (fresh) { line = d.Spoken; since = 0f; later = false; wait = 0f; idle = 0f; } else { since += Dt; idle += Dt; }
                steer.Invoke(player, new object[] { Dt });
                Transform next = null;
                if (d.Talking || d.Leading) held = -1f;
                else if (line > 0 && d.Done < talks.Length)
                {
                    next = take.Find(talks[d.Done].partner);
                    if (held < 0f && !(bool)walking.Invoke(d, new object[] { next }) && Seen(d, player, take, talks[d.Done], next, tried)) { held = 0f; wait = 0f; }
                    else if (held >= 0f) held += Dt;
                    // 話しかけられないまま三秒たったら、別の所に立つ
                    if (held > 3f && (Transform)Of(d, "shown") != next) { tried.Add(foot.position); held = -1f; }
                }
                facing = next;
                if (next != null) Face(player, foot, at, next);
                else aim.Invoke(player, null);
                Physics.SyncTransforms();
                foreach (var m in motions) { m.Step(Dt); m.Late(); }
                if (joined != null) joined.LateUpdate();
                clock += Dt;
                var now = Mathf.Max(line - 1, 0);
                if (fresh || talker != null && !d.Talking && !d.Leading)
                {
                    // 前の行で動いた長さを書いて、次の話し手を測り始める
                    if (talker != null) Moved(entry, index, talkRow, talker, talkFrom, talkMost);
                    talker = fresh && now < order.Count && Talker(entry, order, now) != null ? take.Find(Talker(entry, order, now)) : null;
                    if (talker != null) { talkFrom = Limbs(talker); talkMost = new Vector3[1]; talkRow = order[now]; }
                }
                else if (talker != null)
                {
                    var limbs = Limbs(talker);
                    for (var k = 0; k < 3; k++) talkMost[0][k] = Mathf.Max(talkMost[0][k], Vector3.Distance(limbs[k], talkFrom[k]));
                }
                if (fresh) frame = 0;
                if (now < order.Count && Array.IndexOf(filmed, index + "_" + order[now]) >= 0)
                {
                    var tick = Mathf.FloorToInt(since * PersonMotion.Fps);
                    if (tick >= frame)
                    {
                        frame = tick + 1;
                        var shot = (Texture2D)People("Look", at.position, at.rotation, false, 0f, tune);
                        File.WriteAllBytes(Path.Combine(dir, string.Format("film_{0:00}_{1:00}_{2:000}.png", index, order[now], tick)), shot.EncodeToPNG());
                        Object.DestroyImmediate(shot);
                    }
                }
                if (now < order.Count && (fresh || !later && since >= 1f && line > 0))
                {
                    if (!fresh) later = true;
                    Weigh(d, take, entry, index, order[now], fresh ? "0" : "1", at, rows);
                    if (!fresh && stills)
                    {
                        var shot = (Texture2D)People("Look", at.position, at.rotation, false, 0f, tune);
                        File.WriteAllBytes(Path.Combine(dir, string.Format("line_{0:00}_{1:00}.png", index, order[now])), shot.EncodeToPNG());
                        Object.DestroyImmediate(shot);
                    }
                }
                // 近すぎる人は、この行で一番近い所だけ残す
                foreach (var who in take.GetComponent<Take>().People)
                {
                    if (who == null || !who.gameObject.activeInHierarchy || joined != null && joined.isActiveAndEnabled && joined.transform.IsChildOf(who)) continue;
                    Vector3 face, chest, hips, last;
                    DiveDirector.Aims(who, out face, out chest, out hips);
                    var moving = was.TryGetValue(who, out last) && (who.position - last).magnitude > 0.2f * Dt;
                    was[who] = who.position;
                    var far = Vector3.Distance(at.position, face);
                    float best;
                    if (far >= CloseHead || nearest.TryGetValue(who, out best) && far >= best - 0.02f) continue;
                    nearest[who] = far;
                    close.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:0.0}\t{4:0.00}\t{5}\t{6}\n", index, who.name, now < order.Count ? order[now] : -1, clock, far, moving ? "歩く" : "立つ", Talker(entry, order, now) == who.name ? "話し手" : "");
                }
                if (d.Done >= talks.Length && !d.Talking && !d.Leading && line >= order.Count && since > 6f) break;
            }
            log.AppendFormat(CultureInfo.InvariantCulture, "記憶 {0}\t{1}\t出た行 {2}/{3}\t{4:0.0} 秒\n", index, entry.row, line, order.Count, clock);
            foreach (var m in motions) m.Close();
        }

        /// <summary>
        /// next の顔と胸が遮られずに見える所へ立つ。今の所、〔区切り〕の行き先、鍵打ちの所、相手のまわりの順に選ぶ。
        /// tried は話しかけられなかった所で、もう選ばない
        /// </summary>
        static bool Seen(DiveDirector d, PlayerController player, Transform take, Exchange talk, Transform next, List<Vector3> tried)
        {
            var place = (Transform)Of(d, "place");
            var way = take.GetComponent<Take>();
            var foot = player.transform;
            var back = foot.position;
            var spots = new List<Vector3> { back };
            Vector3 goal;
            if (talk.Cut && way.Stop(talk.stop, out goal)) spots.Insert(0, place.TransformPoint(goal));
            foreach (var k in way.Keys) spots.Add(place.TransformPoint(k.position));
            foreach (var wide in new[] { 1.2f, 1.8f, 2.6f })
                for (var a = 0; a < 12; a++)
                {
                    RaycastHit hit;
                    var from = next.position + Quaternion.Euler(0f, a * 30f, 0f) * Vector3.forward * wide + Vector3.up;
                    if (Physics.Raycast(from, Vector3.down, out hit, 1.6f)) spots.Add(hit.point);
                }
            var hull = foot.GetComponent<CharacterController>();
            foreach (var spot in spots)
            {
                var to = spot == back ? back : spot + Vector3.up * 0.06f;
                if (tried.Exists(t => (t - to).magnitude < 0.2f)) continue;
                hull.enabled = false;
                foot.position = to;
                hull.enabled = true;
                Face(player, foot, player.Eye, next);
                Physics.SyncTransforms();
                Vector3 face, chest, hips;
                DiveDirector.Aims(next, out face, out chest, out hips);
                var eye = player.Eye.position;
                if ((face - eye).magnitude >= 0.7f && Veil(d, take, eye, face, next) == null && Veil(d, take, eye, chest, next) == null) return true;
            }
            hull.enabled = false;
            foot.position = back;
            hull.enabled = true;
            return false;
        }

        /// <summary>右手・左手・頭の、人の根から見た所。歩きで動いた分は入れない</summary>
        static Vector3[] Limbs(Transform who)
        {
            var an = who.GetComponentInChildren<Animator>();
            return Array.ConvertAll(new[] { HumanBodyBones.RightHand, HumanBodyBones.LeftHand, HumanBodyBones.Head },
                b => who.InverseTransformPoint(an.GetBoneTransform(b).position));
        }

        static void Moved(DiveEntry entry, int index, int row, Transform who, Vector3[] from, Vector3[] most)
        {
            var end = Limbs(who);
            handRows.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3}\t{4}\t{5:0.0}\t{6:0.0}\t{7:0.0}\t{8:0.0}\n", index, row, entry.said[row].line.Replace('\n', ' '), who.name,
                who.GetComponent<PersonMotion>().Seated ? "座る" : "", most[0].x * 100f, most[0].y * 100f, most[0].z * 100f,
                Mathf.Max(Vector3.Distance(end[0], from[0]), Vector3.Distance(end[1], from[1])) * 100f);
        }

        static string Talker(DiveEntry entry, List<int> order, int now)
        {
            if (now >= order.Count) return null;
            var i = DiveEntry.Speaker(entry.seen, entry.said[order[now]].line);
            return i < 0 ? null : entry.seen[i].name;
        }

        static void Weigh(DiveDirector d, Transform take, DiveEntry entry, int index, int row, string when, Transform at, StringBuilder rows)
        {
            var said = entry.said[row];
            var seat = DiveEntry.Speaker(entry.seen, said.line);
            var who = seat < 0 ? null : take.Find(entry.seen[seat].name);
            var head = string.Format("{0}\t{1}\t{2}\t{3}\t{4}\t", index, row, said.line.Replace('\n', ' '), who != null ? who.name : "主", when);
            if (who == null) { rows.Append(head).Append("\t\t\t\t\t\t\t主の行\n"); return; }
            Vector3 face, chest, hips;
            DiveDirector.Aims(who, out face, out chest, out hips);
            var motion = who.GetComponent<PersonMotion>();
            var veil = Veil(d, take, at.position, face, who);
            var veilChest = Veil(d, take, at.position, chest, who);
            var skull = (Transform)Of(motion, "head");
            var off = -1f;
            if (skull != null)
            {
                var front = skull.rotation * (Vector3)Of(motion, "headAim");
                front.y = 0f;
                var toward = at.position - face;
                toward.y = 0f;
                off = Vector3.Angle(front, toward);
            }
            var far = Vector3.Distance(at.position, face);
            var lens = at.GetComponentInChildren<Camera>(true);
            var tall = 2f * Mathf.Tan(lens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            var local = Quaternion.Inverse(at.rotation) * (face - at.position);
            var share = HeadTall / (far * tall);
            float x = 9f, y = 9f;
            if (local.z > 0.01f) { x = local.x / (local.z * tall * 16f / 9f) + 0.5f; y = local.y / (local.z * tall) + 0.5f; }
            var bad = new List<string>();
            if (veil != null) bad.Add("頭が隠れる");
            if (veilChest != null) bad.Add("胸が隠れる");
            if (off > FacingMost) bad.Add("背を向ける");
            if (far < CloseHead || share > HeadShare) bad.Add("近い");
            if (x < 0f || x > 1f || y < 0f || y > 1f) bad.Add(when == "0" ? "目を向ける途中" : "画面の外");
            rows.Append(head).AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0}\t{3:0.00}\t{4:0.00}\t{5:0.00}\t{6:0.00}\t{7}\n",
                (veil == null ? "頭" : "") + (veilChest == null ? "胸" : ""), veil ?? veilChest ?? "", off, far, share, x, y, bad.Count == 0 ? "○" : string.Join("・", bad.ToArray()));
        }

        /// <summary>目から to までを遮る物か人の名前。無ければ null</summary>
        static string Veil(DiveDirector d, Transform take, Vector3 from, Vector3 to, Transform who)
        {
            var wall = (Collider)typeof(DiveDirector).GetMethod("Blocking", Any).Invoke(d, new object[] { from, to, who });
            if (wall != null) return wall.name;
            foreach (var other in take.GetComponent<Take>().People)
            {
                if (other == null || other == who || !other.gameObject.activeInHierarchy) continue;
                Vector3 face, chest, hips;
                DiveDirector.Aims(other, out face, out chest, out hips);
                if (DiveDirector.Crosses(from, to, hips, face, DiveDirector.BodyRadius)) return other.name;
            }
            return null;
        }
    }
}
