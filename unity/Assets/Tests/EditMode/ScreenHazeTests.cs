using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>角の白い膜を持たない場面のHUDが実行時に膜を作る所（HudView.NeedHaze）</summary>
    public class ScreenHazeTests
    {
        [Test]
        public void TheHudMakesItsHazeOnceWhenTheSceneHasNone()
        {
            var root = new GameObject("Hud", typeof(RectTransform), typeof(Canvas), typeof(HudView));
            try
            {
                var hud = root.GetComponent<HudView>();
                var first = new GameObject("First", typeof(RectTransform));
                first.transform.SetParent(root.transform, false);
                hud.SetHaze(1f);
                Assert.IsNull(root.GetComponentInChildren<ScreenHaze>(true), "膜が無い場面では何もしない");

                hud.NeedHaze();
                hud.NeedHaze();
                var hazes = root.GetComponentsInChildren<ScreenHaze>(true);
                Assert.AreEqual(1, hazes.Length);
                Assert.AreEqual(0, hazes[0].transform.GetSiblingIndex(), "並びの先頭に入れる");
                Assert.IsFalse(hazes[0].gameObject.activeSelf);

                hud.SetHaze(0.5f);
                Assert.IsTrue(hazes[0].gameObject.activeSelf);
                Assert.AreEqual(0.5f, hazes[0].Amount, 1e-5f);
                hud.SetHaze(0f);
                Assert.IsFalse(hazes[0].gameObject.activeSelf);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }
    }
}
