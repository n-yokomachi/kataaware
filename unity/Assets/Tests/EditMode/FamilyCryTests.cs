using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    public class FamilyCryTests
    {
        [Test]
        public void ShouldersStayBetweenRestAndTheFullBreath()
        {
            var most = 0f;
            var resting = 0;
            for (var i = -3; i < 400; i++)
            {
                var up = FamilyDirector.SobAt(i);
                Assert.GreaterOrEqual(up, 0f);
                Assert.LessOrEqual(up, 1f);
                most = Mathf.Max(most, up);
                if (up <= 0f) resting++;
            }
            Assert.AreEqual(1f, most, 1e-4f);
            Assert.Greater(resting, 60);
        }

        /// <summary>一こまに肩が跳ねる幅。大きいと、震えではなくがくつきに見える</summary>
        [Test]
        public void NoTickJumpsMoreThanHalfABreath()
        {
            for (var i = 0; i < 400; i++)
                Assert.LessOrEqual(Mathf.Abs(FamilyDirector.SobAt(i + 1) - FamilyDirector.SobAt(i)), 0.4f, "tick " + i);
        }
    }
}
