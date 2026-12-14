using NUnit.Framework;
using UnityEditor;

namespace HalfAware.Tests
{
    /// <summary>場面 9 の文面のアセットが、原稿（docs/scenario/09-village.md）と作り込みの設計書 7.3 節のとおりに入っているかを見る</summary>
    public class VillageScriptAssetTests
    {
        const string Path = "Assets/Data/VillageScript.asset";

        static RoomScript Load()
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(Path);
            Assert.That(script, Is.Not.Null, Path + " が無い。HalfAware/Build the village を走らせる");
            return script;
        }

        [Test]
        public void HoldsTheFiveTargetsUnderTheirNames()
        {
            var script = Load();
            Assert.That(script.Ids(), Is.EquivalentTo(new[] { "village.sign", "village.houses", "village.parasol", "village.gate", "village.table" }));
            Assert.That(script.Find("village.sign").Label, Is.EqualTo("看板を読む"));
            Assert.That(script.Find("village.houses").Label, Is.EqualTo("家並み"));
            Assert.That(script.Find("village.parasol").Label, Is.EqualTo("パラソル"));
            Assert.That(script.Find("village.gate").Label, Is.EqualTo("開ける"));
            Assert.That(script.Find("village.table").Label, Is.EqualTo("テーブル"));
        }

        [Test]
        public void PagesFollowTheManuscript()
        {
            var script = Load();
            Assert.That(script.Find("village.sign").Lines.Count, Is.EqualTo(2));
            Assert.That(script.Find("village.houses").Lines.Count, Is.EqualTo(2));
            Assert.That(script.Find("village.parasol").Lines.Count, Is.EqualTo(1));
            Assert.That(script.Find("village.gate").Lines.Count, Is.EqualTo(1));
            Assert.That(script.Find("village.table").Lines.Count, Is.EqualTo(4));
        }

        [Test]
        public void TheSignIsShownInTheMiddleFrame()
        {
            var sign = Load().Find("village.sign").Lines[0];
            Assert.That(ListFormat.IsSign(sign), Is.True, "看板の字は頭に看板の印を付けて真ん中の枠に出す");
            StringAssert.Contains("Lower Hatherwick<ロウアー・ハザーウィック>", sign);
            Assert.That(ListFormat.IsSign(Load().Find("village.sign").Lines[1]), Is.False);
        }

        [Test]
        public void LineBreaksAreWrittenAsNewlines()
        {
            foreach (var id in Load().Ids())
                foreach (var line in Load().Find(id).Lines)
                    StringAssert.DoesNotContain("<br/>", line, id + " の改行は <br/> ではなく改行の字で写す");
            StringAssert.Contains("倫敦<ロンドン>", Load().Find("village.houses").Lines[1]);
        }
    }
}
