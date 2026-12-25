using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面 4 の記憶の一覧が、設計書 6 節のとおりに書き出されているかを見る</summary>
    public class DiveRosterAssetTests
    {
        const string Path = "Assets/Data/DiveRoster.asset";
        const string ConnectPath = "Assets/Data/ConnectScript.asset";

        static DiveRoster Load()
        {
            var roster = AssetDatabase.LoadAssetAtPath<DiveRoster>(Path);
            Assert.That(roster, Is.Not.Null, Path + " が無い。HalfAware/Write the dive roster を走らせる");
            return roster;
        }

        static DiveEntry[] All(DiveRoster roster)
        {
            var all = new DiveEntry[roster.Count];
            for (var i = 0; i < all.Length; i++) all[i] = roster[i];
            return all;
        }

        [Test]
        public void TheRosterAssetIsThere()
        {
            Assert.That(Load().Count, Is.GreaterThan(0), Path + " が空");
        }

        [Test]
        public void SixteenAreListed()
        {
            Assert.That(Load().Count, Is.EqualTo(16));
        }

        // どの記憶も、頭で名を呼ぶ人へ目を向ける。名を呼ぶ人は板の出る人の一人で、一行目の話し手の名前で引ける
        [Test]
        public void EveryMemoryKnowsWhoCallsFirst()
        {
            var roster = Load();
            var expected = new[]
            {
                "Mother", "Neighbour", "Wife", "Grandfather", "Junior", "Wife", "Husband", "Pupil",
                "Wife", "Husband", "Grandmother", "Senior", "Mother", "Teacher", "Neighbour", "Husband",
            };
            for (var i = 0; i < roster.Count; i++)
                Assert.That(DiveEntry.Caller(roster[i]), Is.EqualTo(expected[i]), "記憶 " + i + " の一行目の話し手");
        }

        // 記憶 0 は、名を呼ぶ母との会話へそのまま続ける。流す会話は区切りの前（呼ばれたその場）
        [Test]
        public void MeiAnswersTheCallerStraightAway()
        {
            var roster = Load();
            var talks = DiveEntry.Exchanges(roster[0].said);
            Assert.That(talks.Length, Is.GreaterThan(0));
            Assert.That(talks[0].partner, Is.EqualTo(DiveEntry.Caller(roster[0])));
            Assert.That(talks[0].Cut, Is.False);
            Assert.That(roster[0].approach, Is.False);
        }

        // 目を相手でなくほかへ向ける行。「見て！　鳩がいっせいに飛んだ」は飛び立つ鳩の群れ（Doves、記憶 2・3）、
        // 「うわっ！　全部こっち来た」は足元へ降りてくる同じ群れ（記憶 10）、
        // 「おや。誰か上がってくるぞ」は階段を駆け上がってくる娘（記憶 1）。娘の行は、着くまで流さずに残す。
        // 白い石を渡す行は手の石へ、手をつないでいる行はつないだ手へ向ける
        [Test]
        public void OnlyTheDovesTheDaughterAndTheHandsTurnTheEyes()
        {
            var hands = new System.Collections.Generic.Dictionary<string, string>
            {
                { "2ソフィア「手出して。いいものあげる」", "Granddaughter/Stone" },
                { "2アルベルト「石か。すべすべしてるな」", "HostHand" },
                { "2アルベルト「よく見えないな。でも形がきれいだ」", "HostHand" },
                { "3ソフィア「手出して。いいものあげる」", "Grandfather/Stone" },
                { "3アルベルト「ありがとう。大事にするよ」", "Grandfather/Stone" },
                { "3ソフィア「引っぱってないよ。手つないでるだけ」", "Joined" },
            };
            var held = 0;
            var roster = Load();
            var found = 0;
            var fed = 0;
            var ran = 0;
            for (var i = 0; i < roster.Count; i++)
                foreach (var s in roster[i].said)
                {
                    var flies = s.line == "ソフィア「見て！　鳩がいっせいに飛んだ」";
                    var lands = s.line == "ルーカス「うわっ！　全部こっち来た」";
                    var runs = i == 1 && s.line == "ジョルジョ「おや。誰か上がってくるぞ」";
                    string hand;
                    if (!hands.TryGetValue(i + s.line, out hand)) hand = "";
                    else held++;
                    Assert.That(s.look ?? "", Is.EqualTo(flies || lands ? "Doves" : runs ? "Daughter" : hand), "記憶 " + i + " の " + s.line);
                    Assert.That(s.hold, Is.EqualTo(runs ? 3.9f : 0f).Within(1e-4f), "記憶 " + i + " の " + s.line);
                    if (runs) ran++;
                    if (flies) { found++; Assert.That(i == 2 || i == 3, Is.True); }
                    if (lands) { fed++; Assert.That(i, Is.EqualTo(10)); }
                }
            Assert.That(found, Is.EqualTo(2));
            Assert.That(fed, Is.EqualTo(1));
            Assert.That(ran, Is.EqualTo(1));
            Assert.That(held, Is.EqualTo(hands.Count));
        }

        // 主の目が揺れるのは、同じ電車の同じ揺れの「わっ」だけ。よろけるプリヤの記憶（11）は 6 度、
        // 吊り革に掴まっているエミリーの記憶（4）は 4 度。ほかの行で揺らすと眩暈に見える
        [Test]
        public void OnlyTheJoltOnTheTrainSwaysTheEyes()
        {
            var roster = Load();
            var swayed = 0;
            for (var i = 0; i < roster.Count; i++)
                foreach (var s in roster[i].said)
                {
                    var jolt = s.line == "プリヤ「わっ」";
                    var want = jolt && i == 11 ? 6f : jolt && i == 4 ? 4f : 0f;
                    Assert.That(s.lurch, Is.EqualTo(want).Within(1e-4f), "記憶 " + i + " の " + s.line);
                    if (want > 0f) swayed++;
                }
            Assert.That(swayed, Is.EqualTo(2));
        }

        // 最初の会話を相手のそばまで歩いてからにするのは、記憶 8（ジョルジョは居間まで入ってから、設計書 7 節）だけ
        [Test]
        public void OnlyGiorgioWalksInBeforeTheFirstTalk()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
                Assert.That(roster[i].approach, Is.EqualTo(i == 8), "記憶 " + i);
        }

        [Test]
        public void EveryHopLandsInsideTheRoster()
        {
            Assert.That(DiveRoster.Closed(All(Load())), Is.True, "飛び先が一覧の外を指している");
        }

        // 右上の行も板の一行目も、場面 3 の列の文字をそのまま出す。
        // 書式が一字でも違うと、列で見た人と潜った先の人が同じ人だと読み取れなくなる
        [Test]
        public void TheSixOnTheMonitorKeepTheirRow()
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(ConnectPath);
            Assert.That(script, Is.Not.Null, ConnectPath + " が無い。HalfAware/Write the connect script を走らせる");

            var monitor = script.Find(ConnectIds.Monitor);
            Assert.That(monitor.Lines.Count, Is.GreaterThanOrEqualTo(3), "monitor に三ページ目が無い");

            // ページの頭のリストの印は画面に出ない字なので、落としてから比べる
            var rows = monitor.Lines[2].TrimStart(ListFormat.Mark).Split('\n');
            Assert.That(rows.Length, Is.EqualTo(DiveIds.Listed.Length), "列の行数と DiveIds.Listed の数が違う");

            var roster = Load();
            for (var i = 0; i < DiveIds.Listed.Length; i++)
            {
                Assert.That(roster[DiveIds.Listed[i]].row, Is.EqualTo(rows[i]),
                    "列の " + (i + 1) + " 行目と一覧の " + DiveIds.Listed[i] + " 番の行が違う");
            }
        }

        // 同じ場所を別の体で見る対。片方だけ場所を書き換えると、
        // 渡った先で同じ場所のはずの箱が入れ替わる
        [Test]
        public void ThePairsStandInTheSamePlace()
        {
            var roster = Load();
            Same(roster, DiveIds.Estate, 0, 1, 8, 15);
            Same(roster, DiveIds.Park, 2, 3, 9, 10);
            Same(roster, DiveIds.Train, 4, 11);
            Same(roster, DiveIds.Kitchen, 5, 6, 12);
            Same(roster, DiveIds.Classroom, 7, 13, 14);
        }

        // 会話は設計書 7 節の写し。どの記憶も名前を呼ばれた瞬間から始まる。
        // 一行目は記憶に入った瞬間に勝手に出る声なので、相手を持たない
        [Test]
        public void EveryMemoryOpensWithSomeoneCallingTheName()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
            {
                var said = roster[i].said;
                Assert.That(said, Is.Not.Null.And.Not.Empty, i + " 番に会話が無い");
                Assert.That(said[0].Partnered, Is.False, i + " 番の一行目に相手が付いている");
            }
        }

        // 会話の相手は、その記憶で板の出る人（seen）のどれか。
        // 名前が一字でも違えば、目を留めても `E　話す` が出ず、会話が始まらないまま板も出ない
        [Test]
        public void EveryPartnerIsSomeoneSeenInTheMemory()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
            {
                var names = new System.Collections.Generic.List<string>();
                foreach (var seen in roster[i].seen) names.Add(seen.name);
                var said = roster[i].said;
                for (var k = 1; k < said.Length; k++)
                {
                    if (!said[k].Partnered) continue;
                    Assert.That(names, Does.Contain(said[k].partner),
                        i + " 番の " + k + " 行目の相手 " + said[k].partner + " がその記憶にいない");
                }
            }
        }

        // 十六本とも、二行目から全部に相手を持つ。相手の無い行は流れないので、
        // 一つでも欠けると設計書 7 節の会話が最後まで聞けない
        [Test]
        public void EveryMemoryTalksFromTheSecondLine()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
            {
                var said = roster[i].said;
                Assert.That(said.Length, Is.GreaterThan(1), i + " 番に会話が無い");
                for (var k = 1; k < said.Length; k++)
                    Assert.That(said[k].Partnered, Is.True, i + " 番の " + k + " 行目に相手が無い");
            }
        }

        // ジョルジョは妻と、エレナは夫と、エミリーとプリヤは互いと、一つの会話だけを交わす
        [Test]
        public void GiorgioElenaEmilyAndPriyaEachHaveOneTalk()
        {
            var roster = Load();
            One(roster, 4, "Junior");
            One(roster, 8, "Wife");
            One(roster, 11, "Senior");
            One(roster, 15, "Husband");
        }

        // メイは階段の下から母と四行、〔区切り〕、三階の戸口で母と六行。
        // 区切りの前の会話を終えても、三階まで上がって話し終えるまで母に板は出ない
        [Test]
        public void MeiTalksToHerMotherTwiceAcrossTheCut()
        {
            var talks = DiveEntry.Exchanges(Load()[0].said);
            Assert.That(talks.Length, Is.EqualTo(2));
            Assert.That(talks[0].partner, Is.EqualTo("Mother"));
            Assert.That(talks[0].lines, Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(talks[0].Cut, Is.False);
            Assert.That(talks[1].partner, Is.EqualTo("Mother"));
            Assert.That(talks[1].lines, Is.EqualTo(new[] { 5, 6, 7, 8, 9, 10 }));
            Assert.That(talks[1].stop, Is.EqualTo(0));
            Assert.That(DiveEntry.MayDive(talks, 1, "Mother"), Is.False);
            Assert.That(DiveEntry.MayDive(talks, 2, "Mother"), Is.True);
        }

        // どの記憶のどの進み具合でも、行き先に着いていれば話せる相手か潜れる人が居る。
        // 行き先や相手を見つけられないまま待った後（DiveDirector の diveAfter）は、歩かなくても潜れる人が居る。
        // 見える人が1人の記憶（メイ、プリヤ）では、着いていればその人と話せて、着いていなければ待った後にその人へ潜れる
        [Test]
        public void EveryMemoryAlwaysOffersSomeoneToTalkToOrToDive()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
            {
                var entry = roster[i];
                var talks = DiveEntry.Exchanges(entry.said);
                Assert.That(entry.seen.Length, Is.GreaterThan(0), "記憶 " + i + " に見える人が居ない");
                for (var done = 0; done <= talks.Length; done++)
                    foreach (var here in new[] { true, false })
                    {
                        var now = false;
                        var later = false;
                        foreach (var seen in entry.seen)
                        {
                            now |= DiveEntry.MayDive(talks, done, seen.name, here, false) || (here && DiveEntry.CanTalk(talks, done, seen.name));
                            later |= DiveEntry.MayDive(talks, done, seen.name, here, true) || (here && DiveEntry.CanTalk(talks, done, seen.name));
                        }
                        var at = "記憶 " + i + " 会話 " + done + "/" + talks.Length + (here ? " 着いている" : " 歩く前");
                        if (here) Assert.That(now, Is.True, at);
                        Assert.That(later, Is.True, at + " 待った後");
                    }
                // 会話の相手は、みな板の出る人（見える人）の中に居る。居ないと、ピンも「話す」も出せない
                foreach (var talk in talks)
                    Assert.That(System.Array.Exists(entry.seen, s => s.name == talk.partner), Is.True, "記憶 " + i + " の相手 " + talk.partner);
            }
        }

        // ハンナは隣の老人と四行、次に娘と十行。娘は老人とのやりとりの終わり際
        // （五行目、ジョルジョ「おや。誰か上がってくるぞ」）が出たら階段を上がり始める（Mover の合図 5）。
        // 並びが入れ替わると、まだ上がってきていない娘に話しかけることになる
        [Test]
        public void HannaTalksToTheNeighbourAndThenToTheDaughter()
        {
            var talks = DiveEntry.Exchanges(Load()[1].said);
            Assert.That(talks.Length, Is.EqualTo(2));
            Assert.That(talks[0].partner, Is.EqualTo("Neighbour"));
            Assert.That(talks[0].lines, Is.EqualTo(new[] { 1, 2, 3, 4 }));
            Assert.That(talks[1].partner, Is.EqualTo("Daughter"));
            Assert.That(talks[1].lines, Is.EqualTo(new[] { 5, 6, 7, 8, 9, 10, 11, 12, 13, 14 }));
        }

        // 〔区切り〕の数。設計書 7 節の 1・3・4・6・7・8・10・11（二つ）・13（二つ）
        [Test]
        public void CutsFallWhereTheSpecPutsThem()
        {
            var roster = Load();
            var expected = new[] { 1, 0, 1, 1, 0, 1, 1, 1, 0, 1, 2, 0, 2, 0, 0, 0 };
            for (var i = 0; i < roster.Count; i++)
            {
                var cuts = 0;
                foreach (var t in DiveEntry.Exchanges(roster[i].said)) if (t.Cut) cuts++;
                Assert.That(cuts, Is.EqualTo(expected[i]), i + " 番の区切りの数");
            }
        }

        // 顔は見せないので、誰が喋っているかは話者の名前と鉤括弧でしか伝わらない。
        // 独白は入れない決まりなので、鉤括弧の無い行があってはいけない
        [Test]
        public void EveryLineNamesWhoIsSpeaking()
        {
            var roster = Load();
            for (var i = 0; i < roster.Count; i++)
            {
                var said = roster[i].said;
                for (var k = 0; k < said.Length; k++)
                {
                    var line = said[k].line;
                    Assert.That(line, Is.Not.Null.And.Not.Empty, i + " 番の " + k + " 行目が空");
                    var open = line.IndexOf('「');
                    Assert.That(open, Is.GreaterThan(0), i + " 番の " + k + " 行目に話者が無い: " + line);
                    Assert.That(line.EndsWith("」"), Is.True,
                        i + " 番の " + k + " 行目が鉤括弧で閉じていない: " + line);
                }
            }
        }

        static void One(DiveRoster roster, int i, string partner)
        {
            var talks = DiveEntry.Exchanges(roster[i].said);
            Assert.That(talks.Length, Is.EqualTo(1), i + " 番の会話の数");
            Assert.That(talks[0].partner, Is.EqualTo(partner), i + " 番の会話の相手");
            Assert.That(talks[0].lines.Length, Is.EqualTo(roster[i].said.Length - 1), i + " 番の会話の行数");
        }

        static void Same(DiveRoster roster, string place, params int[] which)
        {
            for (var i = 0; i < which.Length; i++)
            {
                Assert.That(roster[which[i]].place, Is.EqualTo(place),
                    which[i] + " 番が " + place + " を指していない");
            }
        }
    }
}
