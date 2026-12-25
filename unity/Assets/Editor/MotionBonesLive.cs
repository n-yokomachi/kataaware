using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 10 の片割れと、庭の記憶の女性を、話の流れのとおりに進めながら <see cref="MotionBones"/> と同じ形で書き出す。
    /// 流れは確認用の道具（<see cref="CheckReunion"/> と <see cref="CheckGarden"/>）の進め方をそのまま借りる
    /// </summary>
    public static class MotionBonesLive
    {
        const BindingFlags Hid = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

        /// <summary>who は twin か woman。forms は切り分けの形（all, noLife, noGaze, noTalk, noArms）。film は絵を撮る形</summary>
        public static string Go(string dir, string who, string forms, string film)
        {
            EditorUtility.audioMasterMute = true;
            Directory.CreateDirectory(dir);
            var async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            var said = new StringBuilder();
            StringBuilder rows = new StringBuilder(), binds = new StringBuilder();
            try
            {
                foreach (var form in forms.Split(','))
                {
                    said.AppendLine(who + " " + form + ": " + Run(dir, who == "twin", form, form == film, rows, binds) + " こま");
                }
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = async;
                GardenHandoff.Clear();
                ReunionHandoff.Clear();
            }
            File.WriteAllText(Path.Combine(dir, "rows.tsv"), rows.ToString());
            File.WriteAllText(Path.Combine(dir, "binds.tsv"), binds.ToString());
            return said.ToString();
        }

        /// <summary>場面 4 の歩く人を平らな台で、立つ・歩き出す・止まるを 2 回続けさせて書き出す。names は人の名。form は書き出す形の名</summary>
        public static string Stride(string dir, string names, string form)
        {
            EditorUtility.audioMasterMute = true;
            Directory.CreateDirectory(dir);
            const BindingFlags any = BindingFlags.Static | BindingFlags.NonPublic;
            var d = (DiveDirector)typeof(MotionShots).GetMethod("OpenDive", any).Invoke(null, null);
            var takes = (Transform[])typeof(DiveDirector).GetField("takes", Hid).GetValue(d);
            StringBuilder rows = new StringBuilder(), binds = new StringBuilder(), said = new StringBuilder();
            var list = names.Split(',');
            for (var a = 0; a < list.Length; a++)
            {
                var take = Array.FindIndex(takes, t => t.Find(list[a]) != null);
                if (take < 0) { said.AppendLine(list[a] + " が居ない"); continue; }
                var who = (PersonMotion)typeof(MotionShots).GetMethod("Copy", any).Invoke(null, new object[] { takes, take, list[a] });
                foreach (var m in who.GetComponents<Mover>()) UnityEngine.Object.DestroyImmediate(m);
                who.Watch(null);
                var at = who.transform.position;
                who.Restart();
                who.Late();
                var body = new MotionBones.Body(who.GetComponentInChildren<Animator>(true), who.Body);
                binds.Append(a).Append("\t0\t").Append(form);
                body.Bind(binds);
                binds.AppendLine();
                int seen = who.Ticks, n = 0;
                const float dt = 1f / 60f;
                for (var t = 0f; t < 8f; t += dt)
                {
                    var k = Mathf.Repeat(t, 4f);
                    var pace = who.Natural * Mathf.Clamp01(Mathf.Min((k - 1f) / 0.3f, (3f - k) / 0.3f));
                    at += who.transform.forward * pace * dt;
                    who.transform.position = at;
                    who.Step(dt);
                    who.Late();
                    if (who.Ticks == seen) continue;
                    seen = who.Ticks;
                    rows.Append(form).Append('\t').Append(a).Append("\t0\t").Append(list[a]).Append('\t').Append(n++).Append("\t0\t1");
                    body.Row(rows);
                    rows.AppendLine();
                }
                said.AppendLine(list[a] + " " + n + " こま。自然な速さ " + who.Natural.ToString("0.00"));
                who.Close();
                UnityEngine.Object.DestroyImmediate(who.gameObject);
            }
            File.WriteAllText(Path.Combine(dir, "rows.tsv"), rows.ToString());
            File.WriteAllText(Path.Combine(dir, "binds.tsv"), binds.ToString());
            return said.ToString();
        }

        static int Run(string dir, bool twin, string form, bool film, StringBuilder rows, StringBuilder binds)
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var run = Activator.CreateInstance((twin ? typeof(CheckReunion) : typeof(CheckGarden)).GetNestedType("Run", BindingFlags.NonPublic), true);
            Func<string, object[], object> call = (name, args) => run.GetType().GetMethod(name, Hid).Invoke(run, args);
            Func<string, object> field = name => run.GetType().GetField(name, Hid).GetValue(run);
            var note = new StringBuilder();
            if (!(bool)call("Ready", new object[] { note })) throw new InvalidOperationException(note.ToString());
            var motion = (PersonMotion)field(twin ? "twin" : "motion");
            // 一度描いた後にボーンを動かしても、皮が前の形のまま写る。描くたびに組み直させる
            foreach (var smr in motion.GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.forceMatrixRecalculationPerRender = true;
            var reunion = twin ? (ReunionDirector)field("D") : null;
            var garden = twin ? null : (GardenMemoryDirector)field("D");
            var key = twin ? "10" : "6";
            var folder = Path.Combine(dir, "c" + key + "_" + form);
            if (film) Directory.CreateDirectory(folder);
            MotionBones.Body body = null;
            Vector3 origin = Vector3.zero;
            int seen = -1, n = 0;
            var saw = Vector3.zero;
            Action<bool> step = press =>
            {
                if (form == "noLife") motion.Life = 0f;
                if (form == "noTalk") motion.Hush();
                if (form == "noGaze") motion.Attends = false;
                if (form == "noArms") motion.Arms = null;
                call("Step", new object[] { press });
                if (!motion.isActiveAndEnabled || motion.Ticks == seen) return;
                seen = motion.Ticks;
                if (body == null)
                {
                    body = new MotionBones.Body(motion.GetComponentInChildren<Animator>(true), motion.Body);
                    binds.Append(key).Append("\t0\t").Append(form);
                    body.Bind(binds);
                    binds.AppendLine();
                }
                rows.Append(form).Append('\t').Append(key).Append("\t0\t").Append(motion.name).Append('\t').Append(n).Append("\t0\t1");
                body.Row(rows);
                rows.AppendFormat(CultureInfo.InvariantCulture, "\t{0}\t{1}", (int)motion.Current, twin ? (int)reunion.Current : (int)garden.Current);
                rows.AppendLine();
                if (film)
                {
                    var eye = TitleShots.Main().transform;
                    MotionBones.Shoot(Path.Combine(folder, string.Format("eye_{0:000}.png", n * 2)), eye.position, eye.rotation, false, 0f);
                    // 横の目は体の向きの真横に据え、向きが変わる間も世界の向きは変えない
                    if (n == 0) saw = motion.Body.right;
                    var at = motion.Body.position + Vector3.up * 0.9f;
                    var from = at + saw * 2.6f + Vector3.up * 0.15f;
                    MotionBones.Shoot(Path.Combine(folder, string.Format("side0_{0:000}.jpg", n)), from, Quaternion.LookRotation(at - from), true, 45f);
                }
                n++;
            };
            Action look = () => { if (motion.isActiveAndEnabled) call("Look", new object[] { twin ? reunion.Face() : (Vector3)call("Face", new object[0]) }); };
            try
            {
                if (twin)
                {
                    Func<bool> never = () => false;
                    call("Place", new object[] { new Vector3(-3.45f, 0.06f, 20.2f), 170f });
                    call("WalkTo", new object[] { new Vector3(-3.1f, 0.06f, 18.3f), never });
                    call("WalkTo", new object[] { new Vector3(-1.05f, 0.16f, 18.25f), never });
                    call("Look", new object[] { BuildVillage.TablePoint });
                    call("Step", new object[] { false });
                    call("Step", new object[] { true });
                    for (var i = 0; reunion.Current == ReunionDirector.Beat.Musing && i < 8; i++)
                    {
                        call("Hold", new object[] { 0.3f });
                        call("Step", new object[] { true });
                    }
                    // 名を呼ばれるまで。それから後は撮らない
                    for (var i = 0; i < 6000 && reunion.Current != ReunionDirector.Beat.Montage; i++)
                    {
                        if (reunion.Current != ReunionDirector.Beat.Door || motion.isActiveAndEnabled) look();
                        step(reunion.Current == ReunionDirector.Beat.Door && i % 60 == 59);
                    }
                }
                else
                {
                    typeof(PersonMotion).GetProperty("Blinks").SetValue(motion, false);
                    for (var i = 0; i < 3000 && !garden.CanAsk; i++) { look(); step(false); }
                    step(true);
                    for (var i = 0; i < 3000 && garden.Current != GardenMemoryDirector.Beat.Cut; i++) { look(); step(false); }
                }
            }
            finally
            {
                if (twin) call("Close", new object[0]);
            }
            return n;
        }
    }
}
