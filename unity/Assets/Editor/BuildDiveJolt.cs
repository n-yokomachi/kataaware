using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>電車の「わっ」でよろける人と、腕を差し出すエミリー</summary>
    public static partial class BuildDive
    {
        /// <summary>記憶 5・12。窓の外は -z へ流れるので、揺れると立つ人は +z へ傾く</summary>
        static void Jolts(Transform takes, DiveRoster roster)
        {
            if (takes.childCount < 12) return;
            Leavers(takes);
            // エミリーの記憶。プリヤ「わっ」は八行目
            var take = takes.GetChild(4);
            casting = roster[4];
            Jolted(take.Find("Junior"), 8, 6f, 0.24f);
            // プリヤの記憶。「わっ」は四行目。「大丈夫？　掴まってていいよ」（五行目）で本を持っていない左の腕を差し出し、「じゃあまた来週」（七行目）で下ろす
            take = takes.GetChild(11);
            casting = roster[11];
            var senior = take.Find("Senior");
            Jolted(senior, 4, 5f, 0f);
            OfferLeft(senior, 5, 7, 0.95f, new Vector3(0.02f, 0.06f, 0.60f));
            UnposeFigures(take);
        }

        /// <summary>
        /// 背を向けて出ていく人が、自分の行で主を一度振り返る。ハンナの記憶のメイ「いってきます！」、
        /// リンダの記憶のマーク「鞄に入ってる」とダニエル「いってきます」
        /// </summary>
        static void Leavers(Transform takes)
        {
            // メイは行が出てから 0.35 秒で駆け出すので、背を向けきってから振り返る
            // メイとダニエルは西へ出ていくので、開いた北（中庭と台所）の側の右へ振り返る。左は壁
            Leaver(takes.GetChild(1).Find("Daughter"), 14, 0.9f, 1);
            var kitchen = takes.GetChild(6);
            // マークは戸口でリンダを左に見て通り過ぎるので、見ていた側の左へ振り返る
            Leaver(kitchen.Find("Husband"), 15, 0.15f, -1);
            Leaver(kitchen.Find("Son"), 16, 0.15f, 1);
        }

        /// <summary>cue の行の at 秒後に主を振り返る仕草。side は主が真後ろに居る時に回る側（右が 1、左が -1）</summary>
        static void Leaver(Transform who, int cue, float at, int side)
        {
            var go = new GameObject(who.name + "LooksBack").transform;
            go.SetParent(who.parent, false);
            var so = new SerializedObject(go.gameObject.AddComponent<LooksBack>());
            so.FindProperty("who").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.FindProperty("side").intValue = side;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddGesture(go, cue, at, 0.01f, 0f, -1, false, 0f);
        }

        static void Jolted(Transform who, int cue, float lean, float step)
        {
            var go = new GameObject(who.name + "Jolt").transform;
            go.SetParent(who.parent, false);
            var so = new SerializedObject(go.gameObject.AddComponent<TrainJolt>());
            so.FindProperty("who").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.FindProperty("lean").floatValue = lean;
            so.FindProperty("step").floatValue = step;
            so.ApplyModifiedPropertiesWithoutUndo();
            AddGesture(go, cue, 0f, 0.01f, 0f, -1, false, 0f);
        }

        /// <summary>眠っていた人（<see cref="Aside"/>）が、cue の行から主へ顔を向ける</summary>
        static void Wakes(Transform who, int cue)
        {
            var go = new GameObject(who.name + "Wakes").transform;
            go.SetParent(who.parent, false);
            var so = new SerializedObject(go.gameObject.AddComponent<Attends>());
            so.FindProperty("who").objectReferenceValue = who.GetComponent<PersonMotion>();
            so.ApplyModifiedPropertiesWithoutUndo();
            AddGesture(go, cue, 0f, 0.01f, 0f, -1, false, 0f);
        }

        /// <summary>
        /// 左の前腕を手のひらを下にして差し出す仕草。cue の行で主から near m の所へ寄り、until の行で下ろす。
        /// wrist は肩から見た手首の所で、腕の長さに対する割合（x は体の外が正）
        /// </summary>
        static void OfferLeft(Transform who, int cue, int until, float near, Vector3 wrist)
        {
            Person person;
            if (!CastOf(who.name, out person)) throw new System.InvalidOperationException("配役に無い: " + who.name);
            var turns = new Quaternion[3];
            WithFigure(person, (an, mirrored) =>
            {
                var left = !mirrored;
                var bones = LeftArm(left);
                Transform upper = an.GetBoneTransform(bones[0]), lower = an.GetBoneTransform(bones[1]), hand = an.GetBoneTransform(bones[2]);
                var arm = Vector3.Distance(upper.position, lower.position) + Vector3.Distance(lower.position, hand.position);
                var shoulder = upper.position;
                BodyPoser.Arm(an, left, shoulder + new Vector3(-wrist.x, wrist.y, wrist.z) * arm, shoulder + new Vector3(-0.25f, -0.9f, -0.2f), new Vector3(0.25f, 0.2f, 1f), Vector3.down);
                var back = Quaternion.Inverse(an.transform.rotation);
                for (var i = 0; i < 3; i++) turns[i] = back * an.GetBoneTransform(bones[i]).rotation;
            });
            var limbs = LeftArm(Hand(who, true) == HumanBodyBones.RightHand);
            var so = new SerializedObject(who.GetComponent<PersonMotion>());
            Fill(so.FindProperty("posed"), System.Array.ConvertAll(limbs, b => FigureBone(who, b)));
            var q = so.FindProperty("poses");
            q.arraySize = 3;
            for (var i = 0; i < 3; i++) q.GetArrayElementAtIndex(i).quaternionValue = turns[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            so = new SerializedObject(AddGesture(who, cue, 0.1f, 0.45f, 0f, 0, false, 0f));
            so.FindProperty("near").floatValue = near;
            so.FindProperty("until").intValue = until;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>本人の左の腕のボーン。left は、模型の左が本人の左か</summary>
        static HumanBodyBones[] LeftArm(bool left)
        {
            return left
                ? new[] { HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand }
                : new[] { HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand };
        }
    }
}
