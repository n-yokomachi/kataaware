using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>庭の二つの場面を、目をゲームの追い方（<see cref="PlayerController.Follow"/>）に任せて、毎こま撮る</summary>
    public static partial class PeopleShots
    {
        static void Followed(bool garden)
        {
            foreach (var life in new[] { 0f, 1f })
            {
                EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
                var tag = (garden ? "garden" : "reunion") + (life > 0f ? "_on" : "_off");
                var folder = Path.Combine(dir, tag);
                Directory.CreateDirectory(folder);
                var rows = new StringBuilder("こま\t段\tyaw\tpitch\t形\t左手\t\t\t右手\t\t\n");
                var run = new Puppet(garden ? typeof(CheckGarden) : typeof(CheckReunion));
                try
                {
                    var note = new StringBuilder();
                    if (!(bool)run.Call("Ready", note)) throw new InvalidOperationException(note.ToString());
                    var player = run.Get<PlayerController>("player");
                    var who = run.Get<PersonMotion>(garden ? "motion" : "twin");
                    who.Life = life;
                    Fresh(who);
                    var steer = typeof(PlayerController).GetMethod("Steer", Hid);
                    var aim = typeof(PlayerController).GetMethod("Aim", Hid);
                    var weight = typeof(PersonMotion).GetField("poseWeight", Hid);
                    var an = who.Body.GetComponentInChildren<Animator>(true);
                    var seen = 0;
                    var made = 0;
                    var shown = "";
                    Action<bool, bool> step = (press, shoot) =>
                    {
                        run.Call("Step", press);
                        steer.Invoke(player, new object[] { 1f / 60f });
                        aim.Invoke(player, null);
                        Physics.SyncTransforms();
                        if (!shoot || who.Ticks == seen) return;
                        seen = who.Ticks;
                        rows.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2:0.000}\t{3:0.000}\t{4:0.00}\t{5}\t{6}\n", made, shown, player.Yaw, player.Pitch, weight.GetValue(who), Tip(an, true), Tip(an, false));
                        var t = TitleShots.Main().transform;
                        var shot = Look(t.position, t.rotation, false);
                        File.WriteAllBytes(Path.Combine(folder, string.Format("eye_{0:000}.png", made++)), shot.EncodeToPNG());
                        Object.DestroyImmediate(shot);
                    };
                    if (garden) Approach(run, step, s => shown = s);
                    else Meet(run, step, s => shown = s);
                }
                finally
                {
                    if (!garden) run.Call("Close");
                    GardenHandoff.Clear();
                    ReunionHandoff.Clear();
                    File.WriteAllText(Path.Combine(folder, "eyes.tsv"), rows.ToString());
                }
            }
        }

        /// <summary>場面 6（garden）か場面 10 を、女性が歩き出す前から止まった後まで流し、一歩ごとに each へ段の名を渡す</summary>
        static void Tread(bool garden, Action<string> each)
        {
            var run = new Puppet(garden ? typeof(CheckGarden) : typeof(CheckReunion));
            try
            {
                var note = new StringBuilder();
                if (!(bool)run.Call("Ready", note)) throw new InvalidOperationException(note.ToString());
                var player = run.Get<PlayerController>("player");
                var steer = typeof(PlayerController).GetMethod("Steer", Hid);
                var aim = typeof(PlayerController).GetMethod("Aim", Hid);
                Action<bool, bool> step = (press, shoot) =>
                {
                    run.Call("Step", press);
                    steer.Invoke(player, new object[] { 1f / 60f });
                    aim.Invoke(player, null);
                    Physics.SyncTransforms();
                    each(garden ? run.Get<GardenMemoryDirector>("D").Current.ToString() : run.Get<ReunionDirector>("D").Current.ToString());
                };
                if (garden) Approach(run, step, s => { });
                else Meet(run, step, s => { });
            }
            finally
            {
                if (!garden) run.Call("Close");
                GardenHandoff.Clear();
                ReunionHandoff.Clear();
            }
        }

        /// <summary>中指の先のボーンの場所。mm</summary>
        static string Tip(Animator an, bool left)
        {
            var t = an.GetBoneTransform(left ? HumanBodyBones.LeftMiddleDistal : HumanBodyBones.RightMiddleDistal) ?? an.GetBoneTransform(left ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var p = t.position * 1000f;
            return string.Format(CultureInfo.InvariantCulture, "{0:0.0}\t{1:0.0}\t{2:0.0}", p.x, p.y, p.z);
        }

        /// <summary>場面 6。女性が歩き出してから細り始めるまで</summary>
        static void Approach(Puppet run, Action<bool, bool> step, Action<string> name)
        {
            var d = run.Get<GardenMemoryDirector>("D");
            run.Until(() => d.CanAsk, true);
            run.Call("Step", true);
            run.Until(() => d.Current == GardenMemoryDirector.Beat.Garden && d.Garden >= 3.5f, true);
            run.Call("Hold", -75f, 8f, 2.5f);
            run.Call("Hold", 70f, 5f, 2f);
            run.Until(() => d.NoticeAt >= 0f || d.Garden >= 40f, true);
            name("歩く");
            for (var i = 0; i < 900 && !d.Thinning && d.Current == GardenMemoryDirector.Beat.Garden; i++) step(false, true);
        }

        /// <summary>場面 10。頬へ手を伸ばす所と、最後の独白</summary>
        static void Meet(Puppet run, Action<bool, bool> step, Action<string> name)
        {
            var d = run.Get<ReunionDirector>("D");
            Func<bool> never = () => false;
            run.Call("Place", new Vector3(-3.45f, 0.06f, 20.2f), 170f);
            run.Call("WalkTo", new Vector3(-3.1f, 0.06f, 18.3f), never);
            run.Call("WalkTo", new Vector3(-1.05f, 0.16f, 18.25f), never);
            run.Call("Look", BuildVillage.TablePoint);
            step(false, false);
            step(true, false);
            for (var i = 0; d.Current == ReunionDirector.Beat.Musing && i < 8; i++)
            {
                for (var k = 0; k < 18; k++) step(false, false);
                step(true, false);
            }
            for (var i = 0; i < 9000 && d.Current < ReunionDirector.Beat.Touch; i++) step(false, false);
            name("頬");
            for (var i = 0; i < 600 && d.Current == ReunionDirector.Beat.Touch; i++) step(false, true);
            for (var i = 0; i < 6000 && d.Current != ReunionDirector.Beat.Words; i++) step(i % 15 == 14, false);
            for (var i = 0; i < 6000 && d.Page < 0; i++) step(false, false);
            name("独白");
            for (var i = 0; i < 180; i++) step(false, true);
        }
    }
}
