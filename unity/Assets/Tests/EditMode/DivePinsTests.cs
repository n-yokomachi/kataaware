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
            // 目は HUD の子にしない。Canvas は自分の位置と大きさを画面に合わせて書き換える
            lens = new GameObject("Lens").AddComponent<Camera>();
            lens.fieldOfView = 60f;
            lens.aspect = 16f / 9f;
            pins = DivePins.Make(root.transform);
        }

        [TearDown]
        public void Clear()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(lens.gameObject);
        }

        RawImage[] Shown(params DivePins.Spot[] spots)
        {
            return Shown(new Rect(), spots);
        }

        RawImage[] Shown(Rect keepOff, params DivePins.Spot[] spots)
        {
            pins.Show(lens, new List<DivePins.Spot>(spots), keepOff, new Rect(), new Rect());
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

        // 次に話す所がある間は、画面の外の潜れる人のピンを端に出さない。端で目立つのは次に話す所だけ
        [Test]
        public void WhileThereIsANextTalkOnlyItShowsAtTheRim()
        {
            var shown = Shown(Behind(true), new DivePins.Spot { at = new Vector3(-1f, 0f, -5f) });
            Assert.IsTrue(shown[0].enabled);
            Assert.IsFalse(shown[1].enabled, "次に話す所が端に出ているのに、後ろの潜れる人のピンも端に出ている");
        }

        // 端に出すピンは、右上の行の字の四角に掛かるなら、その下へ下げる。画面の内に立つピンは動かさない
        [Test]
        public void ARimPinIsLoweredBelowTheCaption()
        {
            var caption = new Rect(0.47f, 0.81f, 0.51f, 0.14f);
            var under = caption.yMin - DivePins.Clear.y;
            // 右上の外。端の枠の右上の角に出る所が、字の四角に掛かる
            var shown = Shown(caption, new DivePins.Spot { at = new Vector3(8f, 4f, 1f), lead = true });
            Assert.AreEqual(under, shown[0].rectTransform.anchorMin.y, 1e-3f, "字の下へ下がっていない");
            Assert.Greater(shown[0].rectTransform.anchorMin.x, caption.xMin, "横の所は変えない");
            // 左上の外。字の四角に掛からないので、端の枠の上のまま
            shown = Shown(caption, new DivePins.Spot { at = new Vector3(-4f, 8f, 1f), lead = true });
            Assert.AreEqual(0.5f + SightPins.Edge.y * 0.5f, shown[0].rectTransform.anchorMin.y, 1e-3f);
            // 画面の内で字の四角の中に見える所。その所の上に立ったまま
            var inside = new Vector3(0.5f, 0.42f, 1f);
            Assert.IsTrue(SightPins.Within(inside, lens.fieldOfView, lens.aspect));
            shown = Shown(caption, new DivePins.Spot { at = inside, lead = true });
            Assert.Greater(shown[0].rectTransform.anchorMin.y, caption.yMin, "画面の内のピンまで下げている");
            Assert.AreEqual(new Vector2(-1f, 0.2f), DivePins.Lower(new Vector2(-1f, 0.2f), new Rect()), "四角が無ければ何もしない");
        }

        // 出ている板と案内の字に重なる潜れる人のピンは出さない。板のすぐ下に立つピンも、絵が板に掛かるので出さない
        [Test]
        public void APinOverTheBoardIsNotShown()
        {
            var board = new Rect(0.55f, 0.5f, 0.2f, 0.2f);
            Assert.IsTrue(DivePins.Covered(new Vector2(0.3f, 0.2f), Vector2.down, board), "板の中");
            Assert.IsTrue(DivePins.Covered(new Vector2(0.3f, -0.1f), Vector2.down, board), "板のすぐ下。ピンの絵は上へ伸びる");
            Assert.IsFalse(DivePins.Covered(new Vector2(0.3f, -0.3f), Vector2.down, board), "板から離れた下");
            Assert.IsFalse(DivePins.Covered(new Vector2(0.3f, 0.5f), Vector2.down, board), "板の上の縁より上");
            Assert.IsFalse(DivePins.Covered(new Vector2(-0.3f, 0.2f), Vector2.down, board), "板の左");
            Assert.IsFalse(DivePins.Covered(new Vector2(0.3f, 0.2f), Vector2.down, new Rect()), "板が出ていない");
            // 右の端のピンは先を右へ向け、絵は画面の内（左）へ伸びる。右の縁まで来ている板には、端のピンも重なる
            var wide = new Rect(0.8f, 0.45f, 0.13f, 0.2f);
            Assert.IsTrue(DivePins.Covered(new Vector2(0.93f, 0f), Vector2.right, wide), "端のピンの絵が板へ伸びる");
            Assert.IsFalse(DivePins.Covered(new Vector2(0.93f, 0f), Vector2.down, wide), "同じ所でも、上へ伸びるピンなら板の右に外れる");
            pins.Show(lens, new List<DivePins.Spot> { Ahead(false) }, new Rect(), new Rect(0.4f, 0.4f, 0.2f, 0.2f), new Rect());
            Assert.IsFalse(pins.GetComponentsInChildren<RawImage>(true)[0].enabled, "板に重なるピンが出ている");
            pins.Show(lens, new List<DivePins.Spot> { Ahead(false) }, new Rect(), new Rect(), new Rect(0.4f, 0.5f, 0.2f, 0.05f));
            Assert.IsFalse(pins.GetComponentsInChildren<RawImage>(true)[0].enabled, "案内の字に重なるピンが出ている");
            pins.Show(lens, new List<DivePins.Spot> { Ahead(false) }, new Rect(), new Rect(), new Rect(0.4f, 0.3f, 0.2f, 0.05f));
            Assert.IsTrue(pins.GetComponentsInChildren<RawImage>(true)[0].enabled, "案内の字から離れたピンが消えている");
        }

        // 流れる行の窓は画面のいちばん下にある。潜れる人のピンは重なれば出さず、次に話す所のピンは端に出すピンも窓の上へ上げる
        [Test]
        public void PinsKeepOffTheBandOfFlowingLines()
        {
            var band = new Rect(0.2f, 0.03f, 0.6f, 0.15f);
            var foot = (band.yMax + DivePins.Gap) * 2f - 1f;
            // 画面の下の端のピンは先を下へ向け、絵は上へ伸びる
            var low = new Vector2(0f, -SightPins.Edge.y);
            Assert.AreEqual(foot, DivePins.Raise(low, Vector2.down, band).y, 1e-4f, "先が窓の上の縁のすぐ上");
            Assert.AreEqual(low, DivePins.Raise(low, Vector2.down, new Rect()), "窓が出ていなければ動かさない");
            // 左の端の低い所のピンは先を左へ向け、絵は右へ伸びる。窓の桁に届かなければ動かさない
            var left = new Vector2(-SightPins.Edge.x, -0.8f);
            Assert.AreEqual(left, DivePins.Raise(left, Vector2.left, band), "窓の左に外れている");
            // 左の端まである窓なら、絵の幅の下の端が窓の上の縁の上に来る
            var wide = new Rect(0f, 0.03f, 1f, 0.15f);
            var half = SightPins.Size.x * 0.5f / 720f;
            Assert.AreEqual((wide.yMax + DivePins.Gap + half) * 2f - 1f, DivePins.Raise(left, Vector2.left, wide).y, 1e-4f, "横を向くピンは幅の半分だけ高く");
            Assert.IsFalse(DivePins.Covered(DivePins.Raise(left, Vector2.left, wide), Vector2.left, wide), "上げた後は重ならない");
            Assert.IsFalse(DivePins.Covered(DivePins.Raise(low, Vector2.down, band), Vector2.down, band), "上げた後は重ならない");

            // 足元の方（画面の下の外）にある次に話す所。端のピンが窓の上へ上がる
            var below = new DivePins.Spot { at = new Vector3(0f, -4f, 1f), lead = true };
            pins.Band = band;
            pins.Show(lens, new List<DivePins.Spot> { below }, new Rect(), new Rect(), new Rect());
            var pin = pins.GetComponentsInChildren<RawImage>(true)[0];
            Assert.IsTrue(pin.enabled, "次に話す所のピンが消えている");
            Assert.AreEqual(band.yMax + DivePins.Gap, pin.rectTransform.anchorMin.y, 1e-3f, "窓の上へ上がっていない");
            // 同じ所の潜れる人のピンは出さない
            pins.Show(lens, new List<DivePins.Spot> { new DivePins.Spot { at = new Vector3(0f, -4f, 1f) } }, new Rect(), new Rect(), new Rect());
            Assert.IsFalse(pin.enabled, "窓に重なる潜れる人のピンが出ている");
            // 窓のすぐ上に案内の字が出ている時は、窓の上へ上げた端のピンを字の上まで上げる
            var prompt = new Rect(0.3f, band.yMax + 0.01f, 0.4f, 0.05f);
            pins.Show(lens, new List<DivePins.Spot> { below }, new Rect(), new Rect(), prompt);
            Assert.AreEqual(prompt.yMax + DivePins.Gap, pin.rectTransform.anchorMin.y, 1e-3f, "窓の上へ上げた端のピンが案内の字に重なる");
            pins.Band = new Rect();
            pins.Show(lens, new List<DivePins.Spot> { below }, new Rect(), new Rect(), prompt);
            Assert.AreEqual((1f - SightPins.Edge.y) * 0.5f, pin.rectTransform.anchorMin.y, 1e-3f, "窓が無ければ画面の下の端");
        }

        // 先がどちらを向くピンも、上げた後は四角に重ならない。上げると絵が画面の上へはみ出す時は動かさない
        [Test]
        public void ARaisedPinClearsTheBoxWhicheverWayItsTipPoints()
        {
            var box = new Rect(0f, 0.03f, 1f, 0.15f);
            var tips = new[] { Vector2.down, Vector2.left, Vector2.right, new Vector2(0.6f, -0.8f), new Vector2(-0.8f, -0.6f), new Vector2(0.8f, 0.6f) };
            var at = new Vector2(0.3f, -0.8f);
            foreach (var tip in tips)
            {
                Assert.IsTrue(DivePins.Covered(at, tip, box), "重なる所から始める " + tip);
                var up = DivePins.Raise(at, tip, box);
                Assert.Greater(up.y, at.y, "上がっていない " + tip);
                Assert.IsFalse(DivePins.Covered(up, tip, box), "上げた後も重なる " + tip);
            }
            var top = new Rect(0f, 0.5f, 1f, 0.45f);
            Assert.AreEqual(new Vector2(0f, 0.2f), DivePins.Raise(new Vector2(0f, 0.2f), Vector2.down, top), "上げると画面の上へはみ出す");
        }

        // 次に話す所のピンは、板や案内の字に重なっても消さない。消すと次に話す所を指す物が無くなる。板と字の上の縁のすぐ上へ上げる
        [Test]
        public void TheNextTalkPinIsRaisedClearOfTheBoardAndThePrompt()
        {
            var prompt = new Rect(0.3f, 0.42f, 0.4f, 0.05f);
            var board = new Rect(0.4f, 0.45f, 0.2f, 0.25f);
            var over = (prompt.yMax + DivePins.Gap) * 2f - 1f;
            Assert.AreEqual(over, DivePins.Raise(new Vector2(0f, -0.1f), prompt).y, 1e-4f, "字の上の縁のすぐ上");
            Assert.AreEqual(new Vector2(0f, 0.2f), DivePins.Raise(new Vector2(0f, 0.2f), prompt), "字に重ならないピンは動かさない");
            Assert.AreEqual(new Vector2(0f, -0.1f), DivePins.Raise(new Vector2(0f, -0.1f), new Rect()), "四角が無ければ何もしない");
            var high = new Rect(0.4f, 0.7f, 0.2f, 0.28f);
            Assert.AreEqual(new Vector2(0f, 0.6f), DivePins.Raise(new Vector2(0f, 0.6f), high), "上げると画面の上へはみ出す時は動かさない");

            // 真ん中の少し下。ピンの絵は上へ伸びて字に掛かる
            var under = new DivePins.Spot { at = new Vector3(0f, -0.25f, 5f), lead = true };
            pins.Show(lens, new List<DivePins.Spot> { under }, new Rect(), new Rect(), prompt);
            var pin = pins.GetComponentsInChildren<RawImage>(true)[0];
            Assert.IsTrue(pin.enabled, "案内の字に重なる次に話す所のピンが消えている");
            Assert.AreEqual(prompt.yMax + DivePins.Gap, pin.rectTransform.anchorMin.y, 1e-3f, "字の上へ上がっていない");
            Assert.AreEqual(0.5f, pin.rectTransform.anchorMin.x, 1e-3f, "横の所は変えない");

            // 字の上へ上げた所が板に掛かるので、板の上まで上げる
            pins.Show(lens, new List<DivePins.Spot> { under }, new Rect(), board, prompt);
            Assert.IsTrue(pin.enabled, "板と字に重なる次に話す所のピンが消えている");
            Assert.AreEqual(board.yMax + DivePins.Gap, pin.rectTransform.anchorMin.y, 1e-3f, "板の上へ上がっていない");

            // 板の上へ上げた所が字に掛かる並び（板が字の下）でも、字の上まで上げる
            var low = new Rect(0.4f, 0.3f, 0.2f, 0.11f);
            pins.Show(lens, new List<DivePins.Spot> { new DivePins.Spot { at = new Vector3(0f, -1.1f, 5f), lead = true } }, new Rect(), low, prompt);
            Assert.IsTrue(pin.enabled);
            Assert.AreEqual(prompt.yMax + DivePins.Gap, pin.rectTransform.anchorMin.y, 1e-3f, "板の上から字の上へ上がっていない");
        }

        // 次に話す所のピンは大きく、潜れる人のピンは小さい。歩いてくる途中の相手のピンは薄い
        [Test]
        public void TheNextTalkIsLargerAndAWaitingOneIsFaint()
        {
            var waiting = Ahead(true);
            waiting.faint = true;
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

        // 照合が進む人が後ろに居ても、どちらへ向けばよいかが画面から分かる
        [Test]
        public void ThePersonWhoAddsTheMostStandsOutEvenOffScreen()
        {
            // 画面の内に別の人のピンがあっても、照合の進む人のピンは端に大きく出る
            var shown = Shown(Ahead(false), new DivePins.Spot { at = new Vector3(1f, 0f, -5f), pull = true });
            Assert.IsTrue(shown[1].enabled);
            Assert.AreEqual(SightPins.Size.y, shown[1].rectTransform.sizeDelta.y, 1e-3f);
            Assert.AreEqual(SightPins.Size.y * DivePins.Small, shown[0].rectTransform.sizeDelta.y, 1e-3f);
        }

        // 行き先が真後ろにある時に、ピンが上の端で真上を指すと、振り向けばよいと分からない
        [Test]
        public void ASpotBehindGoesToTheSideEdgeAndPointsTheWayToTurn()
        {
            const float fov = 60f, aspect = 16f / 9f;
            Vector2 tip;
            var side = 0f;
            var at = SightPins.Place(SightPins.Seen(Quaternion.identity, new Vector3(0.5f, 0.3f, -3f), ref side), fov, aspect, out tip);
            Assert.AreEqual(1f, side);
            Assert.AreEqual(SightPins.Edge.x, at.x, 1e-4f);
            Assert.Less(Mathf.Abs(at.y), SightPins.Edge.y * 0.5f, "頭の上のピンが上の端まで上がらない");
            Assert.Greater(tip.x, 0.9f, "右へ回る");
            // 見下ろしていても、後ろの同じ高さの所は横の端に出る。目から見た向きのままだと下の端に出る
            var down = Quaternion.Euler(40f, 0f, 0f);
            side = 0f;
            var behind = new Vector3(-0.5f, 0f, -3f);
            at = SightPins.Place(SightPins.Seen(down, behind, ref side), fov, aspect, out tip);
            Assert.AreEqual(-1f, side);
            Assert.AreEqual(-SightPins.Edge.x, at.x, 1e-4f);
            Assert.AreEqual(0f, at.y, 1e-3f);
            Assert.Less(tip.x, -0.9f, "左へ回る");
            Assert.AreEqual(-SightPins.Edge.y, SightPins.Place(Quaternion.Inverse(down) * behind, fov, aspect, out tip).y, 1e-4f, "通さなければ下の端");
        }

        // 相手の頭がわずかに揺れるだけで、真後ろのピンが左右の端を行き来しない
        [Test]
        public void ASpotRightBehindKeepsTheSideItWasPutOn()
        {
            var side = -1f;
            Assert.Less(SightPins.Seen(Quaternion.identity, new Vector3(0.1f, 0f, -3f), ref side).x, 0f, "真後ろの近くでは前の側のまま");
            Assert.AreEqual(-1f, side);
            Assert.Greater(SightPins.Seen(Quaternion.identity, new Vector3(0.5f, 0f, -3f), ref side).x, 0f);
            Assert.AreEqual(1f, side);
            side = 0f;
            Assert.Greater(SightPins.Seen(Quaternion.identity, new Vector3(0f, 0f, -3f), ref side).x, 0f, "初めてなら右");
        }

        [Test]
        public void ASpotInFrontOrOverheadIsSeenAsItIs()
        {
            const float fov = 60f, aspect = 16f / 9f;
            Vector2 tip;
            var side = 1f;
            var down = Quaternion.Euler(40f, 0f, 0f);
            var way = new Vector3(1f, 0.2f, 3f);
            var seen = SightPins.Seen(down, way, ref side);
            Assert.AreEqual(0f, side, "前にある所は側を持たない");
            Assert.Less(Vector3.Distance(Quaternion.Inverse(down) * way, seen), 1e-5f);
            // 真横を過ぎて後ろへ回る所で、ピンが飛ばない
            Vector2 other;
            var front = SightPins.Place(SightPins.Seen(Quaternion.identity, new Vector3(3f, 0.5f, 0.01f), ref side), fov, aspect, out tip);
            var back = SightPins.Place(SightPins.Seen(Quaternion.identity, new Vector3(3f, 0.5f, -0.01f), ref side), fov, aspect, out other);
            Assert.Less(Vector2.Distance(front, back), 0.01f);
            Assert.Less(Vector2.Distance(tip, other), 0.01f);
            // 真上と真下は、後ろ寄りでも上と下の端のまま
            side = 0f;
            Assert.AreEqual(SightPins.Edge.y, SightPins.Place(SightPins.Seen(Quaternion.identity, new Vector3(0f, 3f, -0.1f), ref side), fov, aspect, out tip).y, 1e-4f);
            Assert.Greater(tip.y, 0.9f);
            Assert.AreEqual(-SightPins.Edge.y, SightPins.Place(SightPins.Seen(Quaternion.identity, new Vector3(0f, -3f, -0.1f), ref side), fov, aspect, out tip).y, 1e-4f);
        }
    }
}
