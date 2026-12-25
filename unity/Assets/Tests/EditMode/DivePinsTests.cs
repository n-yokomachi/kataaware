using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace HalfAware.Tests
{
    /// <summary>場面 4 の、次に話す所と潜れる人に立てるピン（<see cref="DivePins"/>）</summary>
    public sealed class DivePinsTests
    {
        GameObject root;
        Camera lens;
        DivePins pins;

        [SetUp]
        public void Make()
        {
            root = new GameObject("Hud", typeof(RectTransform), typeof(Canvas));
            lens = new GameObject("Lens").AddComponent<Camera>();
            lens.transform.SetParent(root.transform, false);
            lens.fieldOfView = 60f;
            lens.aspect = 16f / 9f;
            pins = DivePins.Make(root.transform);
        }

        [TearDown]
        public void Clear()
        {
            Object.DestroyImmediate(root);
        }

        RawImage[] Shown(params DivePins.Spot[] spots)
        {
            pins.Show(lens, new List<DivePins.Spot>(spots));
            return pins.GetComponentsInChildren<RawImage>(true);
        }

        static DivePins.Spot Ahead(bool lead) { return new DivePins.Spot { at = new Vector3(0f, 0f, 5f), lead = lead }; }
        static DivePins.Spot Behind(bool lead) { return new DivePins.Spot { at = new Vector3(1f, 0f, -5f), lead = lead }; }

        // 次に話す所のピンは、後ろにあっても画面の端に出る。どちらへ向けばよいかがいつも分かる
        [Test]
        public void TheNextTalkShowsAtTheRimWhenItIsOffScreen()
        {
            var shown = Shown(Behind(true));
            Assert.IsTrue(shown[0].enabled);
            var at = shown[0].rectTransform.anchorMin;
            Assert.That(at.x, Is.EqualTo(0.5f + SightPins.Edge.x * 0.5f).Within(1e-3f), "右の後ろなので右の端");
            Assert.IsTrue(DivePins.Rims(true, true));
            Assert.IsTrue(DivePins.Rims(true, false));
        }

        // 潜れる人のピンは、画面の内にピンが1本でもあれば端には出さない。端が潜れる人の数だけ埋まらない
        [Test]
        public void ADivablePersonOffScreenShowsOnlyWhenNoPinIsOnScreen()
        {
            var shown = Shown(Ahead(false), Behind(false));
            Assert.IsTrue(shown[0].enabled);
            Assert.IsFalse(shown[1].enabled, "画面の内にピンがあるのに、後ろの人のピンが端に出ている");
            shown = Shown(Behind(false));
            Assert.IsTrue(shown[0].enabled, "画面の内に1本も無い時は、後ろの人のピンを端に出す");
            Assert.IsFalse(shown[1].enabled, "前の回のピンが残っている");
        }

        // 次に話す所のピンは大きく、潜れる人のピンは小さい。歩いてくる途中の相手のピンは薄い
        [Test]
        public void TheNextTalkIsLargerAndAWaitingOneIsFaint()
        {
            var waiting = Ahead(true);
            waiting.waiting = true;
            var shown = Shown(waiting, new DivePins.Spot { at = new Vector3(1f, 0f, 5f) });
            Assert.AreEqual(SightPins.Size.y, shown[0].rectTransform.sizeDelta.y, 1e-3f);
            Assert.AreEqual(SightPins.Size.y * DivePins.Small, shown[1].rectTransform.sizeDelta.y, 1e-3f);
            Assert.AreEqual(DivePins.Faint, shown[0].color.a, 1e-3f);
            Assert.AreEqual(1f, shown[1].color.a, 1e-3f);
            pins.Hide();
            foreach (var pin in shown) Assert.IsFalse(pin.enabled);
        }

        // 画面の内かの判定は、ピンを置く所の計算と同じ枠で見る
        [Test]
        public void WithinAgreesWithWhereThePinIsPlaced()
        {
            Vector2 tip;
            var inside = new Vector3(0.2f, -0.1f, 1f);
            Assert.IsTrue(SightPins.Within(inside, 60f, 16f / 9f));
            SightPins.Place(inside, 60f, 16f / 9f, out tip);
            Assert.AreEqual(Vector2.down, tip);
            var outside = new Vector3(3f, 0f, 1f);
            Assert.IsFalse(SightPins.Within(outside, 60f, 16f / 9f));
            Assert.AreEqual(SightPins.Edge.x, SightPins.Place(outside, 60f, 16f / 9f, out tip).x, 1e-4f);
            Assert.IsFalse(SightPins.Within(new Vector3(0f, 0f, -1f), 60f, 16f / 9f), "目の後ろ");
        }
    }
}
