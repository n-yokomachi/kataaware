using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 朝の村の鳥。輪を描いて飛び続ける（ツバメ）か、留まっていて人が近づくと飛び去る（ミヤマガラス）。
    /// 羽ばたきは人や鳩と同じ 12 こまで、翼の三枚の形を差し替える
    /// </summary>
    [RequireComponent(typeof(MeshFilter), typeof(MeshRenderer))]
    public sealed class VillageBird : MonoBehaviour
    {
        [Tooltip("翼の形。上げる・平ら・下げる")]
        [SerializeField] Mesh[] wings = new Mesh[0];
        [Tooltip("輪を描いて飛び続ける")]
        [SerializeField] bool circles;
        [Tooltip("輪の x と z の半径。m")]
        [SerializeField] Vector2 reach = new Vector2(10f, 5f);
        [Tooltip("速さ。m/s。輪では負なら逆回り")]
        [SerializeField] float speed = 7f;
        [Tooltip("一羽ずつのずらし")]
        [SerializeField] float phase;
        [Tooltip("留まっている鳥が飛び立つ、人との隔たり。m")]
        [SerializeField] float near = 5f;
        [Tooltip("飛び去る向き")]
        [SerializeField] Vector3 flight = new Vector3(0.6f, 0.4f, -0.8f);

        /// <summary>飛び立ってから消すまでの秒</summary>
        const float GoneAfter = 14f;

        MeshFilter filter;
        Vector3 home;
        float clock;
        bool off;

        void Awake()
        {
            filter = GetComponent<MeshFilter>();
            home = transform.position;
        }

        void Update()
        {
            if (circles)
            {
                clock += Time.deltaTime;
                Circle();
                return;
            }
            if (!off)
            {
                var eye = Camera.main;
                if (eye == null) return;
                var gap = eye.transform.position - home;
                gap.y = 0f;
                if (gap.sqrMagnitude > near * near) return;
                off = true;
                // 一斉に立つと一羽に見えるので、少しずつ遅らせる
                clock = -phase;
            }
            clock += Time.deltaTime;
            if (clock < 0f) return;
            if (clock > GoneAfter) { gameObject.SetActive(false); return; }
            var way = flight.normalized;
            // 頭の一秒で速さに乗る
            var gone = speed * (clock < 1f ? clock * clock * 0.5f : clock - 0.5f);
            transform.SetPositionAndRotation(home + way * gone + Vector3.up * (0.35f * Mathf.Min(clock, 1.5f)),
                Quaternion.LookRotation(way) * Quaternion.Euler(0f, 0f, Mathf.Sin(clock * 1.3f + phase) * 9f));
            Flap(clock < 2.5f || Mathf.Repeat(clock, 3f) < 2.1f, 6);
        }

        void Circle()
        {
            var mean = (reach.x + reach.y) * 0.5f;
            var a = clock * speed / Mathf.Max(mean, 0.1f) + phase;
            var at = At(a);
            var ahead = At(a + Mathf.Sign(speed) * 0.05f);
            var turn = Quaternion.LookRotation(ahead - at) * Quaternion.Euler(0f, 0f, Mathf.Sign(speed) * 24f);
            transform.SetPositionAndRotation(at, turn);
            // 三度ばかり打っては滑る
            Flap(Mathf.Repeat(clock + phase, 1.9f) < 0.9f, 4);
        }

        /// <summary>輪の上の所。二周で一回り上下し、輪の形も少し崩す</summary>
        Vector3 At(float a)
        {
            return home + new Vector3(Mathf.Cos(a) * reach.x, Mathf.Sin(a * 0.5f + phase) * 1.3f, Mathf.Sin(a) * reach.y + Mathf.Sin(a * 0.5f) * 1.5f);
        }

        /// <summary>翼の形を選ぶ。beat こまで一打ち</summary>
        void Flap(bool beating, int beat)
        {
            if (wings.Length < 3) return;
            var k = 1;
            if (beating)
            {
                var t = Mathf.FloorToInt((clock + phase) * PersonMotion.Fps) % beat;
                var u = t / (float)beat;
                k = u < 0.3f ? 0 : u < 0.5f ? 1 : u < 0.8f ? 2 : 1;
            }
            if (wings[k] != null && filter.sharedMesh != wings[k]) filter.sharedMesh = wings[k];
        }
    }
}
