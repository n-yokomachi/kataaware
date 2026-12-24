using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 回想の人の動き。逃げる人の走りと、焼かれて崩れる動きは、モーションキャプチャーから移した物（<see cref="MocapTable"/>）を使う。
    /// 走りは五種あり、人ごとに速さの合う物を選ぶ。同じ走りが並ぶと群衆が行進に見える
    /// </summary>
    public static partial class BuildPrologue
    {
        const string MocapPath = "Assets/Animation/Humanoid/Mocap/MocapTable.asset";
        static readonly string[] Gaits = { "run", "jog", "runC", "runD", "dash" };
        /// <summary>自然な速さから外れてよい比。外れるほど足が遅回しか早回しに見える</summary>
        const float GaitSlack = 0.16f;

        /// <summary>体のクリップの並びの後ろへ、モーションキャプチャーの動きを加える</summary>
        static void AddMocap(StagedActor.Rig rig, bool female)
        {
            var table = AssetDatabase.LoadAssetAtPath<MocapTable>(MocapPath);
            if (table == null) throw new InvalidOperationException("モーションキャプチャーの表が無い: " + MocapPath);
            var clips = new List<AnimationClip>(rig.clips);
            var strides = new List<float>(rig.strides);
            var sex = female ? "_woman" : "_man";
            foreach (var name in new[] { Gaits[0], Gaits[1], Gaits[2], Gaits[3], Gaits[4], "nape" + sex, "back" + sex, "shoveRun", "trip", "lookrun", "crouchrun" })
            {
                var row = table.Of(name);
                if (row == null) throw new InvalidOperationException("モーションキャプチャーの動きが無い: " + name);
                clips.Add(row.clip);
                strides.Add(row.stride * row.Scale(rig.animator));
            }
            rig.clips = clips.ToArray();
            rig.strides = strides.ToArray();
        }

        static int Clip(StagedActor.Rig rig, string name)
        {
            for (var i = 0; i < rig.clips.Length; i++)
                if (rig.clips[i].name == name || rig.clips[i].name == name + "_woman" || rig.clips[i].name == name + "_man") return i;
            throw new InvalidOperationException("動きが無い: " + name);
        }

        /// <summary>speed で走る時の動き。自然な速さが近い物の中から pick（0〜1）で選び、近い物が無ければいちばん近い物</summary>
        static int Gait(StagedActor.Rig rig, float speed, float pick)
        {
            var fit = new List<int>();
            var best = -1;
            var least = float.MaxValue;
            foreach (var name in Gaits)
            {
                var i = Clip(rig, name);
                var off = Mathf.Abs(speed / (rig.strides[i] / rig.clips[i].length) - 1f);
                if (off < GaitSlack) fit.Add(i);
                if (off >= least) continue;
                least = off;
                best = i;
            }
            return fit.Count == 0 ? best : fit[Mathf.Min(fit.Count - 1, (int)(pick * fit.Count))];
        }

        /// <summary>
        /// 録画した動きを一度だけ流す人。動きが体を運ぶので、役の置き場は動かさない。
        /// from はカットの頭で動きのどこにいるか（秒）、place は動きの頭で立っている所
        /// </summary>
        static StagedActor Recorded(Cut c, string model, string clip, Vector3 place, float yaw, float from)
        {
            var a = Role(c, model, new[] { place }, yaw, new StagedActor.Pace[0]);
            var i = Clip(a.Model, clip);
            a.Script.steps = new[]
            {
                new StagedActor.Step { clip = i, from = from / a.Model.clips[i].length, play = StagedActor.Play.Once, rate = 1f },
            };
            return a;
        }
    }
}
