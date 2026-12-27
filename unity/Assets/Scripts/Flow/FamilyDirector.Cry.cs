using System;
using System.Collections;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 片割れの泣き顔。6 年探していた姉妹を見つけて名を呼ぶ所と、終わりに笑う所で使う。
    /// 眉と口（<see cref="CryMood"/>）、潤んだ目と頬を流れる涙（<see cref="PersonMotion.Cry"/>）、しゃくり上げる肩（<see cref="Sobs"/>）を、それぞれ別に掛ける。
    /// 眉だけで泣かせると、粗い画では困った顔に見えた
    /// </summary>
    public sealed partial class FamilyDirector
    {
        [Header("泣き顔")]
        [Tooltip("名を呼んだ後に、片割れの顔へ寄せる画角（度）と、寄せる秒")]
        [SerializeField] float cryView = 50f;
        [SerializeField] float crySeconds = 2.8f;

        /// <summary>泣くのをこらえて口を結んだ顔。眉の内の端を寄せて上げ、口角を下げる</summary>
        public const int CryMood = JoyMood + 1;

        /// <summary>泣き具合（<see cref="PersonMotion.Cry"/>）の今と、目の潤みの行き先</summary>
        Vector3 tears;
        float wetGoal;
        /// <summary>目が潤む・乾く速さ。1 秒あたり</summary>
        const float WetSpeed = 0.5f;

        /// <summary>しゃくり上げる強さの今と行き先（0〜1）と、数え始めてからのこま数</summary>
        float sob, sobGoal;
        int sobTick;
        /// <summary>しゃくり上げが強くなる・収まる速さ。1 秒あたり</summary>
        const float SobSpeed = 0.7f;
        /// <summary>息を吸い切った時に、肩を上げる角と胸を起こす角。度</summary>
        const float SobShoulder = 7f, SobChest = 2.5f;
        /// <summary>唇と眉の震え。表情の重みに対する幅</summary>
        const float Quiver = 0.09f;

        /// <summary>
        /// 一度のしゃくり上げで肩の上がる割合。こまごと（12 こま毎秒）。二度に分けて吸い、少し止めてから、震えながら吐く
        /// </summary>
        static readonly float[] SobShape =
        {
            0.35f, 0.7f, 0.55f, 0.5f, 0.85f, 1f, 1f, 0.95f, 0.75f, 0.8f, 0.55f, 0.6f, 0.35f, 0.4f, 0.2f, 0.1f, 0.12f, 0.03f,
        };
        /// <summary>次に吸うまでのこま数と、その一度の大きさ。同じ間と大きさで続けると、機械の動きに見える</summary>
        static readonly int[] SobRest = { 9, 4, 14, 7 };
        static readonly float[] SobSize = { 1f, 0.6f, 0.85f, 0.7f };

        /// <summary>しゃくり上げで肩の上がる割合（0〜1）。tick は数え始めてからのこま数</summary>
        public static float SobAt(int tick)
        {
            if (tick < 0) return 0f;
            var round = 0;
            foreach (var rest in SobRest) round += SobShape.Length + rest;
            tick %= round;
            for (var i = 0; i < SobRest.Length; i++)
            {
                if (tick < SobShape.Length) return SobShape[tick] * SobSize[i];
                tick -= SobShape.Length;
                if (tick < SobRest[i]) return 0f;
                tick -= SobRest[i];
            }
            return 0f;
        }

        /// <summary>目の潤みと、しゃくり上げの強さの行き先</summary>
        void Weeps(float wet, float sobbing)
        {
            wetGoal = wet;
            sobGoal = sobbing;
        }

        /// <summary>涙が乾いた顔にする。画が切り替わって、時間が過ぎている所で呼ぶ</summary>
        void DriesTears(float wet)
        {
            tears = new Vector3(wet, 0f, 0f);
            wetGoal = wet;
            sob = sobGoal = 0f;
        }

        void WeepStep(float dt)
        {
            tears.x = Mathf.MoveTowards(tears.x, wetGoal, WetSpeed * dt);
            sob = Mathf.MoveTowards(sob, sobGoal, SobSpeed * dt);
            twin.Cry(tears, TearBreadth());
        }

        /// <summary>涙を素の太さで見せる、顔の所での画面の高さの半分（m）と、離れた時に太くする上限</summary>
        const float TearNear = 0.28f, TearMost = 1.8f;
        Camera eyeLens;

        /// <summary>
        /// 涙の太さ。顔が画面の中で小さくなった分だけ太くする。
        /// 素の太さは寄った画に合わせてあり、頬から手を離して下がった顔では、頬の筋が画素より細くなって一度に消えて見えた
        /// </summary>
        float TearBreadth()
        {
            // 流れていなければ、瞼の赤みと潤みだけなので素のまま
            if (tears.y <= 0f && tears.z <= 0f) return 1f;
            if (eyeLens == null) eyeLens = player.Eye.GetComponent<Camera>();
            if (eyeLens == null) return 1f;
            var half = Vector3.Distance(player.Eye.position, stage.Face()) * Mathf.Tan(eyeLens.fieldOfView * 0.5f * Mathf.Deg2Rad);
            return Mathf.Clamp(half / TearNear, 1f, TearMost);
        }

        /// <summary>左の目、少し遅れて右の目から、涙が頬を流れる</summary>
        IEnumerator TearsFall(float right)
        {
            Run(Over(2.4f, k => tears.y = Mathf.Max(tears.y, k)));
            yield return Wait(1.5f);
            yield return Over(2.6f, k => tears.z = Mathf.Max(tears.z, right * k));
        }

        /// <summary>泣くのをこらえる唇と眉の細かな震え。表情の重みに掛ける</summary>
        float Trembling()
        {
            var tick = Mathf.Max(0, twinTicks);
            return 1f + Quiver * (Mathf.Sin(tick * 2.1f) + Mathf.Sin(tick * 3.7f + 1f)) * 0.5f - Quiver * 0.5f;
        }

        /// <summary>しゃくり上げる肩と胸。<see cref="PersonMotion"/> が骨を置き直したこまごとに一度だけ、腕を寄せる前に呼ぶ</summary>
        void Sobs(Animator an, int span)
        {
            if (sob <= 0f && sobGoal <= 0f) { sobTick = 0; return; }
            sobTick += span;
            var up = SobAt(sobTick) * sob;
            if (up <= 0f) return;
            var right = twin.Body.right;
            var chest = an.GetBoneTransform(HumanBodyBones.UpperChest) ?? an.GetBoneTransform(HumanBodyBones.Chest);
            var head = an.GetBoneTransform(HumanBodyBones.Head);
            var facing = head.rotation;
            chest.rotation = Quaternion.AngleAxis(-SobChest * up, right) * chest.rotation;
            // 顔は起こさない。鎖骨は首の子なので、頭だけで戻す
            head.rotation = facing;
            foreach (var bone in new[] { HumanBodyBones.LeftShoulder, HumanBodyBones.RightShoulder })
            {
                var clavicle = an.GetBoneTransform(bone);
                var arm = an.GetBoneTransform(bone == HumanBodyBones.LeftShoulder ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
                if (clavicle == null || arm == null) continue;
                var side = Mathf.Sign(Vector3.Dot(arm.position - clavicle.position, right));
                clavicle.rotation = Quaternion.AngleAxis(side * SobShoulder * up, twin.Body.forward) * clavicle.rotation;
            }
        }

        /// <summary>
        /// 主人公の、片割れから見て左の側の頬へ添える左手。右手（<see cref="ReunionDirector.CheekPose"/>）と左右を揃える。
        /// 奥まで伸ばすと届かせるために背が寄って顔が近づきすぎ、肘を下げると前腕が画面に入らず、片手だけで触れて見える
        /// </summary>
        Hold OtherCheek()
        {
            return Grip(() => new Pose(player.Eye.position, Twin().rotation), new Vector3(-0.13f, -0.10f, -0.005f), new Vector3(0.1f, 0.75f, 0.6f), new Vector3(-1f, -0.1f, -0.2f),
                new Vector3(-0.35f, -0.02f, 0.20f), 0.3f, 0.2f, 1f);
        }
    }
}
