using System.Collections.Generic;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 調べられる物の上に立てるピン。地図のピンのような形を、今できることの上にだけ出す。
    /// 済んだ物と、まだ前提が揃っていない物には立てない。
    /// ピンは常にこちらを向き、遠くても同じ大きさに見えるよう距離で伸ばす
    /// </summary>
    [DefaultExecutionOrder(30)]
    public sealed class PinMarkers : MonoBehaviour
    {
        [SerializeField] SceneFlow flow;
        [Tooltip("複製のもと。切ったまま場面に置いておく")]
        [SerializeField] GameObject pin;
        [Tooltip("対象の上にどれだけ浮かせるか。メートル")]
        [SerializeField] float lift = 0.17f;
        [Tooltip("1 メートル先での高さ。メートル")]
        [SerializeField] float sizeAtOneMetre = 0.075f;
        [Tooltip("これより近いと大きくなりすぎるので、ここで頭打ちにする")]
        [SerializeField] float nearest = 0.8f;
        [Tooltip("上下に揺らす幅。メートル")]
        [SerializeField] float bob = 0.012f;
        [Tooltip("揺れの速さ")]
        [SerializeField] float bobSpeed = 2.2f;

        /// <summary>
        /// 調べる対象ではない所へ、演出が立てるピンの位置。null か空なら立てない。
        /// 演出が調べる操作を止めて自分で操作を受けている間（<see cref="SceneFlow.Frozen"/>）に、選べる物を見せるのに使う（場面 2 の卓のチップ）。
        /// 小さい物が並ぶ所なので、ふだんのピンより小さく（<see cref="ExtraSize"/>）、低く（<see cref="ExtraLift"/>）立てる
        /// </summary>
        public IReadOnlyList<Vector3> Extra { get; set; }

        /// <summary><see cref="Extra"/> の中で、いま目を向けている物の番号。そのピンだけ大きく（<see cref="ExtraPickSize"/>）立てる。無ければ負の数</summary>
        public int ExtraPick { get; set; } = -1;

        /// <summary>演出が立てるピンの大きさ。ふだんのピンに掛ける</summary>
        public const float ExtraSize = 0.45f;
        /// <summary>目を向けている物のピンの大きさ。ふだんのピンに掛ける。並んだ小さい物のどれに目が向いているかを、ピンの大きさで見分けさせる</summary>
        public const float ExtraPickSize = 0.8f;
        /// <summary>演出が立てるピンを、位置の上にどれだけ浮かせるか。m</summary>
        public const float ExtraLift = 0.07f;

        readonly List<GameObject> extras = new List<GameObject>();
        readonly List<IInteractable> items = new List<IInteractable>();
        readonly List<GameObject> pins = new List<GameObject>();
        readonly List<Material> coats = new List<Material>();
        Camera eye;

        /// <summary>
        /// ピンを描く順。接地の影（<see cref="ContactShade"/>）は不透明な物（2500 まで）を描き終えた画面に掛かるので、
        /// その後に描く。影の前に描くと、印のはずのピンの縁が黒ずむ
        /// </summary>
        const int AfterShade = 2501;

        void Start()
        {
            if (flow == null || pin == null)
            {
                enabled = false;
                return;
            }
            pin.SetActive(false);
            foreach (var r in pin.GetComponentsInChildren<Renderer>(true))
            {
                if (r.sharedMaterial == null) continue;
                var coat = new Material(r.sharedMaterial) { renderQueue = AfterShade };
                r.sharedMaterial = coat;
                coats.Add(coat);
            }
            foreach (var item in FindObjectsByType<Interactable>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
            {
                items.Add(item);
                var made = Instantiate(pin, transform);
                made.name = "Pin_" + item.Id;
                made.SetActive(false);
                pins.Add(made);
            }
            eye = Camera.main;
        }

        void OnDestroy()
        {
            foreach (var coat in coats) Destroy(coat);
        }

        void LateUpdate()
        {
            if (eye == null) eye = Camera.main;
            if (eye == null || flow.Progress == null) return;
            var done = flow.Progress.Done;
            var camPos = eye.transform.position;
            // 手が離せない間は出さない。煙草を吸い終わるまでや、独白と二択の途中は用が無い
            var busy = flow.Completed || flow.Frozen || flow.Talking || flow.Choosing || ImplantConsole.IsOpen;
            for (var i = 0; i < items.Count; i++)
            {
                var show = !busy && InteractionPicker.Marked(items[i], done);
                var made = pins[i];
                if (made.activeSelf != show) made.SetActive(show);
                if (!show) continue;
                Stand(made, items[i].Position + Vector3.up * lift, i, 1f, camPos);
            }
            Extras(camPos);
        }

        /// <summary>
        /// ピン made を at に立てる。上下に揺らし、こちらへ向け、遠くても同じ大きさに見えるよう距離で伸ばす。
        /// phase は揺れのずれ、scale はふだんのピンに掛ける大きさ
        /// </summary>
        void Stand(GameObject made, Vector3 at, float phase, float scale, Vector3 camPos)
        {
            at.y += Mathf.Sin(Time.time * bobSpeed + phase) * bob * scale;
            made.transform.position = at;
            var away = camPos - at;
            away.y = 0f;
            if (away.sqrMagnitude > 1e-6f) made.transform.rotation = Quaternion.LookRotation(-away.normalized, Vector3.up);
            made.transform.localScale = Vector3.one * (sizeAtOneMetre * scale * Mathf.Max(nearest, Vector3.Distance(camPos, at)));
        }

        /// <summary>演出が立てるピン（<see cref="Extra"/>）を置く。コンソールを開いている間は出さない</summary>
        void Extras(Vector3 camPos)
        {
            var count = Extra != null && !ImplantConsole.IsOpen && !flow.Completed ? Extra.Count : 0;
            while (extras.Count < count)
            {
                var made = Instantiate(pin, transform);
                made.name = "Pin_Extra" + extras.Count;
                made.SetActive(false);
                extras.Add(made);
            }
            for (var i = 0; i < extras.Count; i++)
            {
                var made = extras[i];
                var show = i < count;
                if (made.activeSelf != show) made.SetActive(show);
                if (!show) continue;
                Stand(made, Extra[i] + Vector3.up * ExtraLift, i, i == ExtraPick ? ExtraPickSize : ExtraSize, camPos);
            }
        }
    }
}
