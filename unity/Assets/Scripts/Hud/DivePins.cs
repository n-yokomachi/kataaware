using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware
{
    /// <summary>
    /// 場面 4 の記憶の中で、次に話す所と潜れる人に立てるピン。形は場面 6 の見る所のピン（<see cref="SightPins"/>）と同じで、色は端末の緑。
    ///
    /// 次に話す所（相手の頭の上か、歩いて行く先）のピンは大きく、上下に揺れる。画面の外にある時も、その向きの画面の端に先を外へ向けて出す。
    /// 相手が歩いてくる途中でまだ話せない間は、薄くして揺らさない。
    /// 潜れる人のピンは小さく、揺れない。画面の内にピンが1本も無い時だけ、端に出す。
    /// HUD に描くので、壁の向こうの人や階の違う行き先にも立つ。実行時に作り、シーンのファイルには入れない
    /// </summary>
    public sealed class DivePins : MonoBehaviour
    {
        /// <summary>ピンを立てる所ひとつ</summary>
        public struct Spot
        {
            /// <summary>ピンの先が指す所。ワールド</summary>
            public Vector3 at;
            /// <summary>次に話す所か。そうでなければ潜れる人</summary>
            public bool lead;
            /// <summary>まだ話せない（相手が歩いてくる途中）</summary>
            public bool waiting;
        }

        /// <summary>ピンの色。端末の緑（記憶の中の台詞の窓の枠と同じ）</summary>
        public static readonly Color Ink = new Color32(110, 214, 132, 240);
        /// <summary>縁と頭の穴の色。台詞の窓の地と同じ暗い緑</summary>
        public static readonly Color Dark = new Color32(6, 40, 34, 240);
        /// <summary>潜れる人のピンの大きさ。次に話す所のピンを 1 として</summary>
        public const float Small = 0.7f;
        /// <summary>まだ話せない間のピンの濃さ</summary>
        public const float Faint = 0.45f;

        static Texture2D shape;
        readonly List<RawImage> pins = new List<RawImage>();
        Vector2[] at = new Vector2[0];
        Vector2[] tip = new Vector2[0];
        bool[] within = new bool[0];

        /// <summary>HUD の下に作る</summary>
        public static DivePins Make(Transform hud)
        {
            return SightPins.Layer(hud, "DivePins").gameObject.AddComponent<DivePins>();
        }

        /// <summary>画面の外にある所のピンを、画面の端に出すか。次に話す所はいつも出す。潜れる人は、画面の内にピンが1本も無い時だけ出す</summary>
        public static bool Rims(bool lead, bool anyWithin)
        {
            return lead || !anyWithin;
        }

        /// <summary>spots の所にピンを出す。前に出していて今は無い所のピンは消す</summary>
        public void Show(Camera lens, IList<Spot> spots)
        {
            if (lens == null || spots == null) { Hide(); return; }
            if (shape == null) shape = SightPins.Draw("DivePin", Ink, Dark);
            while (pins.Count < spots.Count) pins.Add(SightPins.Pin(transform, shape));
            if (at.Length < spots.Count)
            {
                at = new Vector2[spots.Count];
                tip = new Vector2[spots.Count];
                within = new bool[spots.Count];
            }
            var turn = Quaternion.Inverse(lens.transform.rotation);
            var eye = lens.transform.position;
            var any = false;
            for (var i = 0; i < spots.Count; i++)
            {
                var local = turn * (spots[i].at - eye);
                within[i] = SightPins.Within(local, lens.fieldOfView, lens.aspect);
                at[i] = SightPins.Place(local, lens.fieldOfView, lens.aspect, out tip[i]);
                any |= within[i];
            }
            for (var i = 0; i < pins.Count; i++)
            {
                var on = i < spots.Count && (within[i] || Rims(spots[i].lead, any));
                pins[i].enabled = on;
                if (!on) continue;
                var spot = spots[i];
                var bob = spot.lead && !spot.waiting ? SightPins.Bob * (1f + Mathf.Sin(Time.time * SightPins.BobSpeed)) : 0f;
                var rect = pins[i].rectTransform;
                rect.sizeDelta = SightPins.Size * (spot.lead ? 1f : Small);
                SightPins.Stand(rect, at[i], tip[i], SightPins.Lift + bob);
                pins[i].color = new Color(1f, 1f, 1f, spot.waiting ? Faint : 1f);
            }
        }

        public void Hide()
        {
            foreach (var p in pins) if (p != null) p.enabled = false;
        }
    }
}
