using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 窓の下の通りを走る車の前照灯。夜の自室（場面 3・5・7）の天井と壁を、窓の桟とカーテンの影が横切る。
    ///
    /// 灯りは部屋の外、窓より下に置いた影つきのスポットライト一つ。通りに沿って動かすだけで、影の形と動きは影の絵が作る。
    /// 通っていない間は灯りを消すので、影の絵も描かない。間隔は決まった並びを順に使い、乱数は持たない
    /// （同じ場面を撮り比べると同じ所で通る）
    /// </summary>
    public sealed class PassingBeam : MonoBehaviour
    {
        [Tooltip("前照灯。影つきのスポットライト")]
        [SerializeField] Light beam;
        [Tooltip("走り出す所と走り去る所（世界の座標）")]
        [SerializeField] Vector3 from = new Vector3(-20f, -9f, 13f);
        [SerializeField] Vector3 to = new Vector3(14f, -9f, 11f);
        [Tooltip("狙う所。窓の真ん中のあたり（世界の座標）")]
        [SerializeField] Vector3 aim = new Vector3(-2.5f, 1.7f, 3f);
        [Tooltip("一番明るいときの強さ")]
        [SerializeField] float power = 200f;
        [Tooltip("通り抜ける時間（秒）")]
        [SerializeField] float cross = 4.5f;
        [Tooltip("次の車までの間（秒）。順に使う")]
        [SerializeField] float[] waits = { 9f, 26f, 17f, 38f, 21f };

        int turn;
        float clock;

        void OnEnable()
        {
            turn = 0;
            clock = waits.Length > 0 ? -waits[0] : 0f;
            Show(-1f);
        }

        void Update()
        {
            clock += Time.deltaTime;
            if (clock >= cross)
            {
                turn++;
                clock = waits.Length > 0 ? -waits[turn % waits.Length] : -20f;
            }
            Show(clock < 0f ? -1f : clock / cross);
        }

        /// <summary>通り抜けの t（0〜1）の姿にする。負なら消す。撮影もここを呼ぶ</summary>
        public void Show(float t)
        {
            if (beam == null) return;
            var on = t >= 0f && t <= 1f;
            if (beam.enabled != on) beam.enabled = on;
            if (!on) return;
            // 一台おきに逆へ走る
            var p = turn % 2 == 0 ? t : 1f - t;
            var at = Vector3.Lerp(from, to, p);
            beam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(aim - at));
            beam.intensity = power * Envelope(t);
        }

        /// <summary>現れて消える強さ。真ん中で 1、両端で 0</summary>
        public static float Envelope(float t)
        {
            var s = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
            return s * s * (1.4f - 0.4f * s);
        }
    }
}
