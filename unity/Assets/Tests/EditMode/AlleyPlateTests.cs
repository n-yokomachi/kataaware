using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>
    /// 場面 2 で訳が画面の真ん中の枠に出る看板と、枠の上に見せる板の名前の対応を見る。
    /// 板は再生の中でシーンから名前で探すので、シーンに同じ名前の板が無いと看板が枠の後ろに残る
    /// </summary>
    public class AlleyPlateTests
    {
        [Test]
        public void EachStreetSignAndTheYardArrowHaveAPlate()
        {
            for (var i = 0; i < AlleyIds.Signs; i++)
                Assert.AreEqual(AlleyIds.Plate(i), AlleyIds.PlateOf(AlleyIds.Sign(i)));
            Assert.AreEqual(AlleyIds.ArrowPlate, AlleyIds.PlateOf(AlleyIds.Board));
        }

        // 下の帯に文が出るだけの物は、枠が出ないので目を向け直さない
        [Test]
        public void ThingsReadInTheBandHaveNoPlate()
        {
            Assert.IsNull(AlleyIds.PlateOf(AlleyIds.StallSign));
            Assert.IsNull(AlleyIds.PlateOf(AlleyIds.Table));
            Assert.IsNull(AlleyIds.PlateOf(null));
        }

        [Test]
        public void TheSceneHasEveryPlateUnderBoards()
        {
            var scene = File.ReadAllText("Assets/Scenes/Alley.unity");
            for (var i = 0; i < AlleyIds.Signs; i++) Assert.IsTrue(Named(scene, AlleyIds.Plate(i)), AlleyIds.Plate(i) + " がシーンに無い");
            Assert.IsTrue(Named(scene, AlleyIds.ArrowPlate), AlleyIds.ArrowPlate + " がシーンに無い");
        }

        /// <summary>Boards/名前 の名前を持つ物がシーンのファイルにあるか</summary>
        static bool Named(string scene, string path)
        {
            const string parent = "Boards/";
            Assert.IsTrue(path.StartsWith(parent), path);
            return Regex.IsMatch(scene, @"^\s*m_Name: " + Regex.Escape(path.Substring(parent.Length)) + @"\r?$", RegexOptions.Multiline);
        }
    }
}
