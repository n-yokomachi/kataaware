using System;
using UnityEngine;

namespace HalfAware
{
    /// <summary>カットの中で動く車。from から to へ、at の秒から seconds かけて動き、終わりで止まる</summary>
    [Serializable]
    public struct PrologueSlide
    {
        public Transform what;
        public Vector3 from, to;
        public float yawFrom, yawTo;
        public float at, seconds;
        [Tooltip("終わりへ向けて緩める。急に止まる車と走り続ける車は下ろす")]
        public bool ease;

        public void Put(float t)
        {
            if (what == null) return;
            var k = seconds > 0f ? Mathf.Clamp01((t - at) / seconds) : 1f;
            // 滑って止まる。始めが速く、終わりで緩む
            if (ease) k = 1f - (1f - k) * (1f - k);
            what.localPosition = Vector3.Lerp(from, to, k);
            what.localRotation = Quaternion.Euler(0f, Mathf.Lerp(yawFrom, yawTo, k), 0f);
        }
    }

    /// <summary>冒頭の回想の一カット。何を出し、どこから撮り、どの光にするか。組み立て（BuildPrologue）が書く</summary>
    [Serializable]
    public sealed class PrologueShot
    {
        public string name;
        [Tooltip("このカットで出す物。ほかのカットの物は伏せる")]
        public GameObject[] show = new GameObject[0];
        [Tooltip("動かす人。手をつなぐ相手や目の持ち主から順")]
        public StagedActor[] cast = new StagedActor[0];
        public SwarmMesh[] swarms = new SwarmMesh[0];
        public PersonDissolve[] dust = new PersonDissolve[0];
        public PrologueSlide[] slides = new PrologueSlide[0];
        [Tooltip("人と群れへ渡す秒に足す。前のカットと同じ人を続けて出す時に、前のカットの長さを入れる")]
        public float carried;
        [Tooltip("人の歩みと車をこの秒で止める。しぐさは進む。負なら止めない")]
        public float held = -1f;

        [Header("目")]
        public Vector3 eyeFrom;
        public Vector3 eyeTo;
        public Vector3 lookFrom;
        public Vector3 lookTo;
        public float fovFrom = 60f;
        public float fovTo = 60f;
        [Tooltip("画面の傾き。度。正で右へ傾く")]
        public float rollFrom;
        public float rollTo;
        [Tooltip("一様に動かす（歩きや走り）。下ろすと始めと終わりを緩める")]
        public bool even = true;
        [Tooltip("進むのは一様のまま、見る所と画角だけを緩める。歩きながら何かへ目を止める時")]
        public bool easedLook;
        [Tooltip("歩調。一秒の歩数。0 で揺らさない")]
        public float steps;
        [Tooltip("歩調の上下の幅。m")]
        public float bob;
        [Tooltip("手持ちの細かい揺れ。度")]
        public float shake;
        [Tooltip("ぶつかる秒と強さ（度）")]
        public Vector2[] jolts = new Vector2[0];

        [Header("光と色")]
        public DriveSky sky;
        [Tooltip("黄・緑・茶を薄める量（LostColor）")]
        public float lostFrom;
        public float lostTo;
        [Tooltip("カットの途中で替わる秒と、そこで伏せる物・出す物")]
        public float swapAt = 1e6f;
        public GameObject[] swapOff = new GameObject[0];
        public GameObject[] swapOn = new GameObject[0];
        [Tooltip("swapAt で光も替える時に立てる")]
        public bool turns;
        public DriveSky skyAfter;

        /// <summary>カットの秒 t（長さ length）の目の置き場と向きと画角</summary>
        public void Eye(float t, float length, out Vector3 at, out Quaternion turn, out float fov)
        {
            var k = length > 0f ? Mathf.Clamp01(t / length) : 0f;
            if (!even) k = Mathf.SmoothStep(0f, 1f, k);
            at = Vector3.LerpUnclamped(eyeFrom, eyeTo, k);
            // 見る所は目からの向きで混ぜる。歩く速さと目を移す速さを分けても、画が前後しない
            var n = easedLook ? Mathf.SmoothStep(0f, 1f, k) : k;
            var gaze = Vector3.LerpUnclamped(lookFrom - eyeFrom, lookTo - eyeTo, n);
            fov = Mathf.Lerp(fovFrom, fovTo, n);
            var roll = Mathf.Lerp(rollFrom, rollTo, k);
            var stride = t * steps * Mathf.PI;
            var pitch = 0f;
            var yaw = 0f;
            if (steps > 0f)
            {
                at += Vector3.up * (-Mathf.Abs(Mathf.Cos(stride)) * bob);
                roll += Mathf.Sin(stride) * bob * 20f;
                yaw += Mathf.Sin(stride) * bob * 14f;
            }
            if (shake > 0f)
            {
                pitch += (Mathf.PerlinNoise(t * 3.1f, 0.3f) - 0.5f) * 2f * shake;
                yaw += (Mathf.PerlinNoise(0.7f, t * 2.7f) - 0.5f) * 2f * shake;
                roll += (Mathf.PerlinNoise(t * 2.3f, 7.1f) - 0.5f) * 2f * shake;
            }
            for (var i = 0; i < jolts.Length; i++)
            {
                var since = t - jolts[i].x;
                if (since < 0f || since > 0.9f) continue;
                var side = i % 2 == 0 ? 1f : -1f;
                var hit = jolts[i].y * Mathf.Exp(-since * 5f);
                roll += side * hit * Mathf.Cos(since * 14f);
                yaw += side * hit * 1.4f * Mathf.Sin(since * 11f);
                pitch += hit * 0.5f * Mathf.Sin(since * 17f);
            }
            turn = Quaternion.LookRotation(gaze, Vector3.up) * Quaternion.Euler(pitch, yaw, -roll);
        }
    }
}
