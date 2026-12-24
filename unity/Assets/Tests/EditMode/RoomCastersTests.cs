using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace HalfAware.Tests
{
    /// <summary>
    /// 自室で影を落とす物の数の上限。影つきの灯りは影を落とす物を灯りごとに描き直すので、小物が増えると描く回数が何倍にもなって増える。
    /// 超えたら `HalfAware/Light the room scenes` で組み直すか、増やした小物の影を切る（BuildRoomCasters）
    /// </summary>
    public class RoomCastersTests
    {
        const int Most = 40;

        [TestCase("Room")]
        [TestCase("Connect")]
        [TestCase("Rest")]
        [TestCase("Notice")]
        public void 自室で影を落とす物は上限に収まる(string scene)
        {
            var count = 0;
            foreach (var block in Regex.Split(File.ReadAllText("Assets/Scenes/" + scene + ".unity"), @"^--- ", RegexOptions.Multiline))
                if (Regex.IsMatch(block, @"^!u!(23|137) ") && block.Contains("\n  m_Enabled: 1") && !block.Contains("\n  m_CastShadows: 0"))
                    count++;
            Assert.LessOrEqual(count, Most, scene + " で影を落とす物");
        }
    }
}
