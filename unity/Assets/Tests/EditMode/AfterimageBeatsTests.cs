using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace HalfAware.Tests
{
    /// <summary>場面1の冒頭で目に残っている記憶の景色の段取り（AfterimageBeats）と絵と層</summary>
    public class AfterimageBeatsTests
    {
        /// <summary>黒5秒、開きかけ1秒、止め0.5秒、閉じ1秒、一拍0.5秒、明け2秒。開きかけは5秒、閉じ始めは6.5秒、明け始めは8秒</summary>
        static WakeBlink Blink()
        {
            return new WakeBlink(5f, 1f, 0.35f, 0.5f, 1f, 0.5f, 2f);
        }

        [Test]
        public void TheSightShowsWhileTheEyesPeekAndIsGoneWhileTheyAreShut()
        {
            var b = new AfterimageBeats(Blink(), 0.8f, 0.4f, 2f);
            Assert.AreEqual(0f, b.Alpha(0f), 1e-5f, "黒の間は出さない");
            Assert.AreEqual(0f, b.Alpha(4.99f), 1e-5f);
            Assert.AreEqual(0.4f, b.Alpha(5.5f), 1e-4f, "開きかけの半分");
            Assert.AreEqual(0.8f, b.Alpha(6f), 1e-4f);
            Assert.AreEqual(0.8f, b.Alpha(6.4f), 1e-4f, "止まっている間は上限のまま");
            Assert.AreEqual(0.4f, b.Alpha(7f), 1e-4f, "閉じる半分");
            Assert.AreEqual(0f, b.Alpha(7.5f), 1e-4f);
            Assert.AreEqual(0f, b.Alpha(7.9f), 1e-5f, "閉じてからの一拍は出さない");
        }

        [Test]
        public void TheGreySightComesBackOverTheRoomAndFadesBeforeTheEyesAreOpen()
        {
            var b = new AfterimageBeats(Blink(), 0.8f, 0.4f, 2f);
            Assert.AreEqual(10f, b.End, 1e-5f);
            Assert.AreEqual(0f, b.Alpha(8f), 1e-5f, "明け始めは真っ黒なので0から上げる");
            Assert.AreEqual(0.4f, b.Alpha(8.9f), 1e-4f, "明け始めから0.9秒でいちばん濃い");
            Assert.Less(b.Alpha(9.6f), 0.4f);
            Assert.Greater(b.Alpha(9.6f), 0f);
            Assert.AreEqual(0f, b.Alpha(10f), 1e-5f);
        }

        [Test]
        public void TheColourDrainsAtOneSpeedFromThePeekToTheEnd()
        {
            var b = new AfterimageBeats(Blink(), 0.8f, 0.4f, 2f);
            Assert.AreEqual(1f, b.Colour(0f), 1e-5f);
            Assert.AreEqual(1f, b.Colour(5f), 1e-5f);
            Assert.AreEqual(0.5f, b.Colour(7.5f), 1e-5f);
            Assert.AreEqual(0f, b.Colour(10f), 1e-5f);
            Assert.AreEqual(0f, b.Colour(20f), 1e-5f);
            var last = 1f;
            for (var t = 0f; t < 12f; t += 0.05f)
            {
                Assert.LessOrEqual(b.Colour(t), last + 1e-6f, "色は戻らない");
                last = b.Colour(t);
            }
        }

        [Test]
        public void TheHazeFollowsThePeekAndNeverShowsOverTheRoom()
        {
            var b = new AfterimageBeats(Blink(), 0.8f, 0.4f, 2f);
            Assert.AreEqual(0f, b.Haze(4f), 1e-5f);
            Assert.AreEqual(1f, b.Haze(6.2f), 1e-4f, "景色が上限の時に霞も上限");
            Assert.AreEqual(0.5f, b.Haze(7f), 1e-4f);
            for (var t = 8f; t < 12f; t += 0.05f) Assert.AreEqual(0f, b.Haze(t), 1e-6f, "明け始めてからは出さない");
        }

        [Test]
        public void NothingLeavesTheRange()
        {
            var b = new AfterimageBeats(Blink(), 2f, -1f, 100f);
            Assert.AreEqual(1f, b.Peak, 1e-6f);
            Assert.AreEqual(0f, b.Ghost, 1e-6f);
            Assert.AreEqual(2f, b.GhostSeconds, 1e-6f, "明けきるまでの秒より長くしない");
            Assert.AreEqual(8f, b.End, 1e-5f, "重ねない時は明け始めで終わる");
            for (var t = -1f; t < 12f; t += 0.01f)
            {
                Assert.GreaterOrEqual(b.Alpha(t), 0f);
                Assert.LessOrEqual(b.Alpha(t), 1f);
                Assert.GreaterOrEqual(b.Haze(t), 0f);
                Assert.LessOrEqual(b.Haze(t), 1f);
            }
        }

        [Test]
        public void ZeroSecondsDoNotBreakTheBeats()
        {
            var still = new AfterimageBeats(new WakeBlink(0f, 0f, 0f, 0f, 0f, 0f, 0f), 0.8f, 0.4f, 2f);
            Assert.AreEqual(0f, still.Alpha(0f), 1e-5f);
            Assert.AreEqual(0f, still.Colour(0f), 1e-5f);
            Assert.AreEqual(0f, still.Haze(0f), 1e-5f);
            var none = new AfterimageBeats(Blink(), 0f, 0f, 2f);
            for (var t = 0f; t < 12f; t += 0.1f)
            {
                Assert.AreEqual(0f, none.Alpha(t), 1e-6f);
                Assert.AreEqual(0f, none.Haze(t), 1e-6f);
            }
        }

        // 2枚の絵を下から順に重ねた結果を確認する。覆う割合は濃さと同じになる。色の絵の割合は濃さに残っている色を掛けた値になる
        [Test]
        public void TheTwoPicturesTogetherCoverExactlyTheAlphaAndKeepExactlyTheColour()
        {
            foreach (var alpha in new[] { 0f, 0.2f, 0.45f, 0.75f, 1f })
                foreach (var colour in new[] { 0f, 0.24f, 0.5f, 0.77f, 1f })
                {
                    float grey, coloured;
                    Afterimage.Split(alpha, colour, out grey, out coloured);
                    Assert.GreaterOrEqual(grey, 0f);
                    Assert.LessOrEqual(grey, 1f);
                    // 下の絵に残る割合は上の絵が覆わなかった分に下の絵の濃さを掛けた物
                    var greyShare = (1f - coloured) * grey;
                    Assert.AreEqual(alpha, coloured + greyShare, 1e-5f, "覆う割合。濃さ" + alpha + "で色" + colour);
                    Assert.AreEqual(alpha * colour, coloured, 1e-5f, "色の絵の割合");
                }
        }

        // 場面1のHUDで景色の層が暗転の層のすぐ上で幕の層より下に入る事。
        // 暗転の層がCanvasの直下から動くと景色が並びの最後に入って幕の上に出る
        [Test]
        public void InTheRoomTheSightSitsRightAboveTheFadeAndBelowTheCurtain()
        {
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) Assert.Ignore("開いているシーンに未保存の変更がある");
            var setup = EditorSceneManager.GetSceneManagerSetup();
            Afterimage made = null;
            try
            {
                EditorSceneManager.OpenScene("Assets/Scenes/Room.unity", OpenSceneMode.Single);
                var intro = Object.FindFirstObjectByType<RoomIntroDirector>(FindObjectsInactive.Include);
                Assert.That(intro, Is.Not.Null);
                var hud = (HudView)new SerializedObject(intro).FindProperty("hud").objectReferenceValue;
                Assert.That(hud, Is.Not.Null);
                var layers = new SerializedObject(hud);
                var fade = (Image)layers.FindProperty("fadeLayer").objectReferenceValue;
                var curtain = (Image)layers.FindProperty("curtainLayer").objectReferenceValue;
                Assert.That(fade, Is.Not.Null);
                Assert.That(curtain, Is.Not.Null);

                made = Afterimage.Make(hud);
                Assert.That(made, Is.Not.Null);
                Assert.AreSame(hud.transform, made.transform.parent);
                Assert.AreEqual(fade.transform.GetSiblingIndex() + 1, made.transform.GetSiblingIndex());
                Assert.Less(made.transform.GetSiblingIndex(), curtain.transform.GetSiblingIndex());
            }
            finally
            {
                if (made != null) made.Drop();
                EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
                if (setup != null && setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
            }
        }

        [Test]
        public void ThePictureIsInResourcesAndReadable()
        {
            var picture = Resources.Load<Texture2D>(Afterimage.Picture);
            Assert.IsNotNull(picture, "Resources/" + Afterimage.Picture + " が無い");
            Assert.IsTrue(picture.isReadable, "灰色の絵を作るので読み書きできる設定で取り込む");
        }

        // 絵はタイトルの背景の絵（TitleBackdrop.Dive）と同じファイルを使う。写っているのは場面4の最初の記憶の団地である。
        // タイトルの背景を撮り直した時にこちらだけ古い見た目で残らないように同じ中身である事を確認する
        [Test]
        public void ThePictureIsTheSameAsTheTitleBackdropOfTheDive()
        {
            var title = "Assets/Textures/Title/" + TitleBackdrops.FileName(TitleBackdrop.Dive) + ".png";
            var mine = "Assets/Resources/" + Afterimage.Picture + ".png";
            CollectionAssert.AreEqual(System.IO.File.ReadAllBytes(title), System.IO.File.ReadAllBytes(mine),
                "タイトルの背景を撮り直したら同じファイルを" + mine + "へ写す");
        }

        [Test]
        public void TheLayerSitsRightAboveTheFade()
        {
            var root = new GameObject("Hud", typeof(RectTransform), typeof(Canvas), typeof(HudView));
            Afterimage made = null;
            try
            {
                var hud = root.GetComponent<HudView>();
                var below = new GameObject("Below", typeof(RectTransform));
                below.transform.SetParent(root.transform, false);
                var fade = new GameObject("Fade", typeof(RectTransform), typeof(CanvasRenderer), typeof(Image));
                fade.transform.SetParent(root.transform, false);
                var above = new GameObject("Above", typeof(RectTransform));
                above.transform.SetParent(root.transform, false);
                var so = new SerializedObject(hud);
                so.FindProperty("fadeLayer").objectReferenceValue = fade.GetComponent<Image>();
                so.ApplyModifiedPropertiesWithoutUndo();

                made = Afterimage.Make(hud);
                Assert.IsNotNull(made);
                Assert.AreEqual(fade.transform.GetSiblingIndex() + 1, made.transform.GetSiblingIndex());
                Assert.Less(made.transform.GetSiblingIndex(), above.transform.GetSiblingIndex());
                Assert.IsFalse(made.gameObject.activeSelf, "濃さ0の間は伏せる");

                made.Set(0.6f, 0.5f, 1f);
                Assert.IsTrue(made.gameObject.activeSelf);
                var images = made.GetComponentsInChildren<RawImage>(true);
                Assert.AreEqual(2, images.Length);
                Assert.AreEqual("Grey", images[0].name, "下は灰色の絵");
                Assert.AreEqual("Colour", images[1].name, "上は色の絵");
                Assert.AreEqual(0.3f, images[1].color.a, 1e-5f, "色の絵は濃さに色の残りを掛ける");
                Assert.AreEqual(0.3f / 0.7f, images[0].color.a, 1e-5f, "灰色の絵は色の絵と合わせて濃さ0.6になる分");
                foreach (var image in images) Assert.AreSame(image.defaultMaterial, image.material, "標準のUIのマテリアルで描く");
                var haze = made.GetComponentInChildren<ScreenHaze>(true);
                Assert.AreEqual(1f, haze.Amount, 1e-5f);
                Assert.IsTrue(haze.gameObject.activeSelf);

                made.Set(0.4f, 0.2f, 0f);
                Assert.IsTrue(made.gameObject.activeSelf);
                Assert.IsFalse(haze.gameObject.activeSelf, "霞の濃さ0の間は霞だけ伏せる");

                made.Set(0f, 0f, 0f);
                Assert.IsFalse(made.gameObject.activeSelf);
            }
            finally
            {
                if (made != null) made.Drop();
                Object.DestroyImmediate(root);
            }
        }
    }
}
