using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面 6（庭の記憶）の文字の値と、村を夕方の庭として開く印の受け渡し</summary>
    public class GardenMemoryTests
    {
        [TearDown]
        public void Reset()
        {
            GardenHandoff.Clear();
        }

        // ---- 見出しと板 ------------------------------------------------------------

        [Test]
        public void TheCaptionIsTheTwinsRowInTheDiveFormat()
        {
            // 場面 4 の見出しと同じ書式（「女　6　『メイ』　2156/03/02 07:14」）で、片割れ（記憶の主）の欄
            Assert.AreEqual("女　" + GardenMemory.TwinAge + "　『" + GardenMemory.TwinName + "』　" + GardenMemory.Stamp, GardenMemory.Row);
            Assert.AreEqual("2160/08/16 19:45", ConsolePlace.Stamp(GardenMemory.Row));
        }

        [Test]
        public void TheWomansBoardHasAGarbledName()
        {
            StringAssert.Contains("『" + GardenMemory.Garbled + "』", GardenMemory.WomanRow);
            StringAssert.DoesNotContain(GardenMemory.TwinName, GardenMemory.WomanRow);
            // 板は名前の鉤括弧までを出す。日時は右上の見出しが持つ
            Assert.IsTrue(GardenMemory.WomanRow.EndsWith("』"));
        }

        // ---- 庭を見回す間の考え ----------------------------------------------------

        [Test]
        public void TheSightsAreWithinTheReachOfTheNeckAndApartFromTheWoman()
        {
            // 椅子は 318 度を向き、首は左右 90 度・下 50 度まで。女性は椅子のほぼ正面
            const float seat = 318f;
            var woman = Quaternion.Euler(3f, 317f, 0f) * Vector3.forward;
            foreach (var s in GardenSight.All())
            {
                Assert.That(Mathf.Abs(Mathf.DeltaAngle(seat, s.Yaw)), Is.LessThan(80f), s.Label);
                Assert.That(s.Pitch, Is.LessThanOrEqualTo(50f), s.Label);
                // 女性の板は 12 度の内で出る
                Assert.That(Vector3.Angle(woman, s.Direction), Is.GreaterThan(s.Within + 12f), s.Label + " が女性の板と重なる");
            }
        }

        [Test]
        public void ReadingDoesNotUseUpTheTimeToLookAround()
        {
            var go = new GameObject("GardenMemoryDirector");
            try
            {
                var d = go.AddComponent<GardenMemoryDirector>();
                d.Begin();
                d.Step(5f, false);
                d.Step(0.1f, true);
                d.Step(3f, false);
                Assert.IsTrue(d.Reading);
                // 最初の考えを出したまま長く読んでも、花の考えはすぐには出ない
                d.Step(100f, false);
                d.Step(0.1f, true);
                Assert.IsFalse(d.Reading);
                d.Step(20f, false);
                Assert.IsFalse(d.Reading, "読んでいた時間まで数えている");
                d.Step(20f, false);
                Assert.IsTrue(d.Reading);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void ThePinsPointToTheSights()
        {
            const float fov = 60f, aspect = 16f / 9f;
            Vector2 tip;
            Assert.AreEqual(0f, SightPins.Place(Vector3.forward, fov, aspect, out tip).magnitude, 1e-4f);
            Assert.AreEqual(Vector2.down, tip);
            // 椅子の正面を向いている時、右の花は右の端、足元は下の端に出て、先が外を向く
            var turn = Quaternion.Inverse(Quaternion.Euler(0f, 318f, 0f));
            foreach (var s in GardenSight.All())
            {
                var at = SightPins.Place(turn * s.Direction, fov, aspect, out tip);
                Assert.That(Mathf.Abs(at.x), Is.LessThanOrEqualTo(SightPins.Edge.x + 1e-4f), s.Label);
                Assert.That(Mathf.Abs(at.y), Is.LessThanOrEqualTo(SightPins.Edge.y + 1e-4f), s.Label);
                if (s.Label == GardenMemory.FlowersLabel) { Assert.AreEqual(SightPins.Edge.x, at.x, 1e-4f); Assert.Greater(tip.x, 0.5f); }
                if (s.Label == GardenMemory.FeetLabel) { Assert.AreEqual(-SightPins.Edge.y, at.y, 1e-4f); Assert.Less(tip.y, -0.9f); }
            }
            // 後ろにある所も、近い方の端に出る
            Assert.Greater(SightPins.Place(new Vector3(0.5f, 0f, -1f), fov, aspect, out tip).x, 0.9f);
        }

        [Test]
        public void ASightIsPickedOnceAndThenGone()
        {
            var all = GardenSight.All();
            foreach (var s in all)
            {
                Assert.AreSame(s, GardenSight.Pick(all, s.Direction));
                s.Read = true;
                Assert.IsNull(GardenSight.Pick(all, s.Direction), s.Label + " の案内が読んだ後も出る");
            }
        }

        [Test]
        public void TheFlowersTellThatItIsScotland()
        {
            StringAssert.Contains("スコットランド", string.Join("", GardenMemory.FlowersLines));
        }

        // ---- 名を呼ぶ一行の崩し ----------------------------------------------------

        [Test]
        public void TheHeardLineKeepsTheShapeOfTheSourceAndHidesTheName()
        {
            // 聞き取れた所だけの形は、元の文と字の数と句読点の位置が揃い、残した字は元の文と同じ字
            var source = string.Format(GardenMemory.CallSource, GardenMemory.TwinName);
            var heard = GardenMemory.Heard;
            Assert.AreEqual(source.Length, heard.Length);
            var kept = 0;
            for (var i = 0; i < source.Length; i++)
            {
                if (source[i] == '、' || source[i] == '。') { Assert.AreEqual(source[i], heard[i], i + " 字目の句読点"); continue; }
                if (heard[i] == GardenMemory.Blank) continue;
                Assert.AreEqual(source[i], heard[i], i + " 字目は元の文に無い字");
                kept++;
            }
            // 名の字はすべて空ける。場面 10 で初めて聞こえる
            var at = source.IndexOf(GardenMemory.TwinName, System.StringComparison.Ordinal);
            for (var i = at; i < at + GardenMemory.TwinName.Length; i++)
                Assert.AreEqual(GardenMemory.Blank, heard[i], "名の字 " + source[i] + " が残っている");
            // 話した言葉に見える程度には残し、半分より多くは残さない
            Assert.Greater(kept, 0);
            Assert.Less(kept, (source.Length - GardenMemory.TwinName.Length) / 2);
        }

        [Test]
        public void TheCallComesOutOneLetterAtATimeInTheSameWidth()
        {
            var whole = GardenMemory.Call;
            Assert.AreEqual(whole, GardenMemory.CallUpTo(whole.Length));
            Assert.AreEqual(whole, GardenMemory.CallUpTo(whole.Length + 5));
            // 出していない字は空白で埋め、幅を出し終えた形と揃える
            for (var n = 0; n < whole.Length; n++)
            {
                var part = GardenMemory.CallUpTo(n);
                Assert.AreEqual(whole.Length, part.Length);
                Assert.AreEqual(whole.Substring(0, n), part.Substring(0, n));
                Assert.AreEqual(new string(GardenMemory.Blank, whole.Length - n), part.Substring(n));
            }
        }

        // 女性の名は、板が初めて出て 0.9 秒たつまで右上へ入れない。入れ始めは字の並びを回した形で、0.5 秒たつと文字化けの形で止まる
        [Test]
        public void TheWomansNameEntersTheRowAfterTheBoardIsRead()
        {
            Assert.IsNull(GardenMemory.NameAt(0f));
            Assert.IsNull(GardenMemory.NameAt(GardenMemory.NameAfter - 0.01f));
            Assert.AreNotEqual(GardenMemory.Garbled, GardenMemory.NameAt(GardenMemory.NameAfter));
            Assert.AreEqual(GardenMemory.Garbled, GardenMemory.NameAt(GardenMemory.NameAfter + GardenMemory.NameScramble));
            Assert.AreEqual(GardenMemory.Garbled, GardenMemory.NameAt(60f));
        }

        // 入れ替えている間も、字の数と使う字は文字化けの形と同じ。止まるまで文字化けの形そのものにはならず、同じ並びも続かない
        [Test]
        public void TheScrambledNameKeepsTheSameLetters()
        {
            var want = GardenMemory.Garbled.ToCharArray();
            System.Array.Sort(want);
            string last = null;
            for (var step = 0; (step + 0.5f) * GardenMemory.NameStep < GardenMemory.NameScramble; step++)
            {
                var name = GardenMemory.NameAt(GardenMemory.NameAfter + (step + 0.5f) * GardenMemory.NameStep);
                var letters = name.ToCharArray();
                System.Array.Sort(letters);
                CollectionAssert.AreEqual(want, letters);
                Assert.AreNotEqual(GardenMemory.Garbled, name);
                Assert.AreNotEqual(last, name);
                last = name;
            }
            Assert.IsNotNull(last);
        }

        // 女性が気づくのは板を boardNeed 秒見せた後で、水を止めるのがその stopAfter 秒後。名はその 0.3 秒より前に入れ終える。
        // 秒はゲームが使うシーンの値で見る
        [Test]
        public void TheNameSettlesBeforeTheWomanStopsTheWater()
        {
            var scene = System.IO.File.ReadAllText("Assets/Scenes/Village.unity");
            var earliest = Stored(scene, "boardNeed") + Stored(scene, "stopAfter");
            Assert.That(GardenMemory.NameAfter + GardenMemory.NameScramble, Is.LessThan(earliest - 0.3f));
        }

        /// <summary>シーンのファイルに1つだけある「名前: 数」の数</summary>
        static float Stored(string scene, string name)
        {
            var found = System.Text.RegularExpressions.Regex.Matches(scene, @"^\s*" + name + @":\s*([-0-9.eE]+)\s*$", System.Text.RegularExpressions.RegexOptions.Multiline);
            Assert.AreEqual(1, found.Count, name + " がシーンに1つだけある");
            return float.Parse(found[0].Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture);
        }

        [Test]
        public void TheGarbledNameIsTheHeroinesNameReadInTheWrongEncoding()
        {
            // 主人公の名「ローズ」（Reunion.HeroineName）を UTF-8 で書いた字を Shift_JIS で読み違えた並び
            var bytes = System.Text.Encoding.UTF8.GetBytes("ローズ");
            System.Text.Encoding sjis;
            try { sjis = System.Text.Encoding.GetEncoding(932); }
            catch (System.Exception) { Assert.Ignore("Shift_JIS の符号表が無い"); return; }
            Assert.AreEqual(sjis.GetString(bytes), GardenMemory.Garbled);
        }

        [Test]
        public void TheCallIsSpeechWithoutASpeakerName()
        {
            // 名前の行を出さない。鉤括弧から始まるので、字幕は話し手の名を分けない
            var line = GardenMemory.Call;
            Assert.IsTrue(line.StartsWith("「") && line.EndsWith("」"));
            Assert.AreEqual(string.Empty, Speech.Who(line));
        }

        // ---- 場面の番号と頭の行 -------------------------------------------------------

        [Test]
        public void TheEveningVillageIsStageSix()
        {
            Assert.AreEqual(6, StageMap.StageOf("Village", StageMap.Evening));
            Assert.AreEqual(9, StageMap.StageOf("Village", StageMap.Morning));
            Assert.AreEqual("Village", StageMap.SceneOf(6));
            Assert.AreEqual(StageMap.Evening, StageMap.HourOf(6));
            Assert.IsTrue(StageMap.Playable(6));
        }

        [Test]
        public void TheConsoleSaysDivingWithTheMemorysDate()
        {
            var line = ConsolePlace.Diving + ConsolePlace.Gap + GardenMemory.Stamp + ConsolePlace.Gap + GardenMemory.Place;
            Assert.AreEqual(line, ConsolePlace.Garden);
            Assert.AreEqual(line, ConsolePlace.ForStage(6));
            Assert.AreEqual(line, ConsolePlace.For(SceneMenu.Garden));
            // 朝の村は朝の村のまま
            Assert.AreNotEqual(line, ConsolePlace.For("Village"));
            Assert.AreEqual(ConsolePlace.For("Village"), ConsolePlace.ForStage(9));
        }

        // ---- 村を夕方の庭として開く印 ---------------------------------------------------

        [Test]
        public void TheHandoffIsTakenOnce()
        {
            GardenHandoff.Pending = true;
            Assert.IsTrue(GardenHandoff.Take());
            Assert.IsFalse(GardenHandoff.Take());
        }

        [Test]
        public void TheMenuOpensTheVillageAsTheGarden()
        {
            Assert.AreEqual("Village", SceneMenu.SceneOf(SceneMenu.Garden));
            Assert.AreEqual("Room", SceneMenu.SceneOf("Room"));
            SceneMenu.Prepare(SceneMenu.Garden);
            Assert.IsTrue(GardenHandoff.Pending);
            SceneMenu.Prepare("Village");
            Assert.IsFalse(GardenHandoff.Pending);
        }

        [Test]
        public void TheMenuKnowsWhichVillageWeAreIn()
        {
            var garden = System.Array.IndexOf(SceneMenu.Scenes, SceneMenu.Garden) + 1;
            var village = System.Array.IndexOf(SceneMenu.Scenes, "Village") + 1;
            Assert.Greater(garden, 0);
            Assert.AreEqual("庭の記憶", SceneMenu.Titles[garden - 1]);
            Assert.AreEqual(SceneMenu.Garden, SceneMenu.Here("Village", true));
            Assert.AreEqual("Village", SceneMenu.Here("Village", false));
            Assert.AreEqual("Room", SceneMenu.Here("Room", true));
            // 庭にいる時は庭の行を押しても移らない。村の行は朝の村へ移る
            Assert.IsNull(SceneMenu.Target(garden, SceneMenu.Here("Village", true)));
            Assert.AreEqual("Village", SceneMenu.Target(village, SceneMenu.Here("Village", true)));
            Assert.AreEqual(SceneMenu.Garden, SceneMenu.Target(garden, SceneMenu.Here("Village", false)));
        }

        // ---- 段の進み --------------------------------------------------------------

        [Test]
        public void TheVillageStaysMorningWithoutTheHandoff()
        {
            var go = new GameObject("GardenMemoryDirector");
            try
            {
                var d = go.AddComponent<GardenMemoryDirector>();
                Assert.AreEqual(GardenMemoryDirector.Beat.Off, d.Current);
                // 場面 9 では記憶するを邪魔しない。残す物も無い
                Assert.IsTrue(d.Settled);
                Assert.IsNull(d.Capture());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheMemoryRunsFromTheCallToTheCut()
        {
            var go = new GameObject("GardenMemoryDirector");
            try
            {
                var d = go.AddComponent<GardenMemoryDirector>();
                d.Begin();
                Assert.AreEqual(GardenMemoryDirector.Beat.Calling, d.Current);
                Assert.IsTrue(GardenHandoff.Active);
                // 1 分の受け身の場面なので、流している間は途中の形を残さない（記憶するは場面の頭を書く）
                Assert.IsFalse(d.Settled);
                // 名を呼ぶ一行は E で送るまで残る
                d.Step(5f, false);
                Assert.AreEqual(GardenMemoryDirector.Beat.Calling, d.Current);
                d.Step(0.1f, true);
                Assert.AreEqual(GardenMemoryDirector.Beat.Leaning, d.Current);
                // 乗り出して戻ったら、庭を見る
                d.Step(3f, false);
                Assert.AreEqual(GardenMemoryDirector.Beat.Garden, d.Current);
                // 頭の考えを送る。花を見ないままでも、保険の秒で花の考えが出る
                Assert.IsTrue(d.Reading);
                d.Step(0.1f, true);
                Assert.IsFalse(d.Reading);
                d.Step(60f, false);
                Assert.IsTrue(d.Reading, "花の考えが自動で出る");
                Assert.IsFalse(d.FlowersRead);
                // 読んでいる間は、どれだけ待っても女性は気づかない
                d.Step(120f, false);
                Assert.Less(d.NoticeAt, 0f);
                foreach (var _ in GardenMemory.FlowersLines) d.Step(0.1f, true);
                Assert.IsTrue(d.FlowersRead);
                // 自分で女性へ目を戻す間を残してから、目を向けて同じ流れを始める
                Assert.Less(d.NoticeAt, 0f);
                d.Step(7f, false);
                Assert.IsTrue(d.TurnedToHer);
                Assert.GreaterOrEqual(d.NoticeAt, 0f);
                // 女性が繋がっていなくても、いつかは途切れる
                d.Step(120f, false);
                Assert.AreEqual(GardenMemoryDirector.Beat.Cut, d.Current);
                Assert.IsFalse(d.Settled);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheWomansBoardSaysSheCannotBeDived()
        {
            var go = new GameObject("HoloPanel");
            try
            {
                var panel = go.AddComponent<HoloPanel>();
                panel.Lock(HoloPanel.Locked);
                Assert.IsTrue(panel.IsLocked);
                StringAssert.Contains(HoloPanel.Locked, panel.Action);
                // 潜る・切断の選びも、選んでいる印（▶）も出さない
                StringAssert.DoesNotContain(Choice.Cursor, panel.Action);
                StringAssert.DoesNotContain(HoloPanel.Cut, panel.Action);
                panel.Hide();
                Assert.IsFalse(panel.IsLocked);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheChairTurnsToTheSunsetOnlyInTheGarden()
        {
            var go = new GameObject("GardenMemoryDirector");
            var chair = new GameObject("TurnedChair");
            try
            {
                var toTable = Quaternion.Euler(0f, 170f, 0f);
                chair.transform.rotation = toTable;
                var d = go.AddComponent<GardenMemoryDirector>();
                var so = new UnityEditor.SerializedObject(d);
                so.FindProperty("turnedChair").objectReferenceValue = chair.transform;
                so.FindProperty("turnedChairYaw").floatValue = 305f;
                so.ApplyModifiedPropertiesWithoutUndo();
                // 朝の村（場面 9・10）では、組み立てが保存した卓への向きのまま
                Assert.AreEqual(0f, Quaternion.Angle(toTable, chair.transform.rotation), 1e-3f);
                // 場面 6 として起こすと、夕日の方へ回る
                d.Begin();
                Assert.AreEqual(305f, chair.transform.eulerAngles.y, 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(go);
                Object.DestroyImmediate(chair);
            }
        }

        [Test]
        public void TheTwinsEyeCanLookFurtherDownThanTheHeroines()
        {
            var go = new GameObject("Player");
            try
            {
                var player = go.AddComponent<PlayerController>();
                // ふだんは主人公の決まり（胸を画面に入れない）の 40 度
                Assert.AreEqual(PlayerController.PitchDownLimit, player.PitchDown, 1e-4f);
                player.Pitch = 70f;
                Assert.AreEqual(PlayerController.PitchDownLimit, player.Pitch, 1e-4f);
                // 場面 6 の主は片割れなので、演出が広げる。広げた所までは向け、その先は止まる
                player.PitchDown = 60f;
                player.Pitch = 55f;
                Assert.AreEqual(55f, player.Pitch, 1e-4f);
                player.Pitch = 70f;
                Assert.AreEqual(60f, player.Pitch, 1e-4f);
                // 狭め直すと今の向きも収め直す
                player.PitchDown = PlayerController.PitchDownLimit;
                Assert.AreEqual(PlayerController.PitchDownLimit, player.Pitch, 1e-4f);
                // 場面をまたぐ決まりの式は 40 度のまま
                Assert.AreEqual(PlayerController.PitchDownLimit, PlayerController.ClampPitch(70f), 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void SheNoticesOnlyAfterTheEyeWanderedAndCameBack()
        {
            // 目を離していた時間が足りなければ、見つめていても気づかない
            Assert.IsFalse(GardenMemoryDirector.Notices(3.9f, 4f, 5f, 0.8f, 10f, 35f));
            // 目を離した後で、留めた秒が足りなければまだ
            Assert.IsFalse(GardenMemoryDirector.Notices(4.2f, 4f, 0.7f, 0.8f, 10f, 35f));
            // 両方そろえば気づく
            Assert.IsTrue(GardenMemoryDirector.Notices(4.2f, 4f, 0.8f, 0.8f, 10f, 35f));
            // 目を離さない人にも、保険の秒で同じ流れを始める。止まる道は無い
            Assert.IsTrue(GardenMemoryDirector.Notices(0f, 4f, 0f, 0.8f, 35f, 35f));
        }

        [Test]
        public void TheEveningBirdsSingOnlyInTheEvening()
        {
            Assert.AreEqual(0.25f, VillageAmbience.Birds(VillageHour.Hour.Evening, 0.25f), 1e-6f);
            Assert.AreEqual(0f, VillageAmbience.Birds(VillageHour.Hour.Morning, 0.25f), 1e-6f);
        }

        [Test]
        public void TheCallWaitsForTheWholeLineBeforeAskingAgain()
        {
            var go = new GameObject("GardenMemoryDirector");
            try
            {
                var d = go.AddComponent<GardenMemoryDirector>();
                d.Begin();
                // 口が動いて字幕が出きるまでは、E を押しても聞き返さない
                d.Step(0.5f, true);
                Assert.AreEqual(GardenMemoryDirector.Beat.Calling, d.Current);
                Assert.IsFalse(d.CanAsk);
                d.Step(3f, false);
                Assert.IsTrue(d.CanAsk);
                d.Step(0.1f, true);
                Assert.AreEqual(GardenMemoryDirector.Beat.Leaning, d.Current);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 口元へ寄る画角は、狭まり 0 で元の画角、1 でいちばん狭い画角。狭まるほど小さく、範囲の外の値は端に留まる
        [Test]
        public void TheViewNarrowsTowardTheMouth()
        {
            Assert.AreEqual(70f, GardenMemoryDirector.View(70f, 26f, 0f), 1e-4f);
            Assert.AreEqual(26f, GardenMemoryDirector.View(70f, 26f, 1f), 1e-4f);
            Assert.AreEqual(48f, GardenMemoryDirector.View(70f, 26f, 0.5f), 1e-3f);
            var last = 70f;
            for (var i = 1; i <= 10; i++)
            {
                var view = GardenMemoryDirector.View(70f, 26f, i / 10f);
                Assert.Less(view, last);
                last = view;
            }
            Assert.AreEqual(70f, GardenMemoryDirector.View(70f, 26f, -1f), 1e-4f);
            Assert.AreEqual(26f, GardenMemoryDirector.View(70f, 26f, 2f), 1e-4f);
        }

        // 主の目を回さない時（主が居ない時）は口元へ寄らず、口は遅れずに動き出す
        [Test]
        public void WithoutTheTurnTheCallIsNotDelayed()
        {
            var go = new GameObject("GardenMemoryDirector");
            try
            {
                var d = go.AddComponent<GardenMemoryDirector>();
                var hid = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                var voiceAt = (float)typeof(GardenMemoryDirector).GetField("voiceAt", hid).GetValue(d);
                d.Begin();
                d.Step(voiceAt * 0.9f, false);
                d.Step(voiceAt * 0.2f, false);
                Assert.AreEqual(voiceAt, d.CallAt, 1e-5f);
                Assert.AreEqual(0f, d.CloseUp, 1e-6f);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // 右上は場面 4 と同じ三行。女性の名は入れるまで空で、入れると鉤括弧の中にその字が入る（板が出た後。入れ替えている間の並びも同じ所に入る）。
        // 利用者の行は空の名だけで、結果は付かない
        [Test]
        public void TheRowsShowTheWomanOnlyAfterHerBoardAndNeverAVerdict()
        {
            foreach (var name in new[] { null, GardenMemory.NameAt(GardenMemory.NameAfter), GardenMemory.Garbled })
            {
                var rows = GardenMemoryDirector.RowText(name).Split('\n');
                Assert.AreEqual(3, rows.Length);
                Assert.AreEqual(GardenMemory.Row, rows[0]);
                if (name == null) StringAssert.DoesNotContain(GardenMemory.Garbled, rows[1]);
                else StringAssert.Contains("『" + name + "』", rows[1]);
                Assert.AreEqual(DivePeople.UserLine(false), rows[2]);
            }
        }

        // 口元へ画角を狭めると顔が大きく映る。顔だけをさらに沈めて、目と鼻筋の形が読めないようにする。
        // 狭めていない時は体と同じ沈め方なので、場面10の二度目の記憶の見え方は変わらない
        [Test]
        public void TheFaceSinksDeeperOnlyWhileTheViewIsNarrowed()
        {
            Assert.AreEqual(0.4f, GardenMemoryDirector.FaceShade(0.4f, 0.5f, 0f), 1e-5f, "狭めていない時は体と同じ");
            Assert.AreEqual(0.2f, GardenMemoryDirector.FaceShade(0.4f, 0.5f, 1f), 1e-5f, "狭めきると deep 倍");
            Assert.AreEqual(0.3f, GardenMemoryDirector.FaceShade(0.4f, 0.5f, 0.5f), 1e-5f);
            Assert.AreEqual(0.95f, GardenMemoryDirector.FaceShade(0.95f, 0.5f, 0f), 1e-5f, "二度目の記憶で影が外れた顔はそのまま");
            Assert.AreEqual(0.4f, GardenMemoryDirector.FaceShade(0.4f, 1f, 1f), 1e-5f, "deep が 1 なら変えない");
            Assert.AreEqual(0.4f, GardenMemoryDirector.FaceShade(0.4f, 2f, 1f), 1e-5f, "明るくはしない");

            Assert.IsTrue(GardenMemoryDirector.FaceMaterial("Head_self"));
            Assert.IsTrue(GardenMemoryDirector.FaceMaterial("Head_twin"));
            Assert.IsFalse(GardenMemoryDirector.FaceMaterial("Hair"));
            Assert.IsFalse(GardenMemoryDirector.FaceMaterial("Body"));
            Assert.IsFalse(GardenMemoryDirector.FaceMaterial("Shell"));
            Assert.IsFalse(GardenMemoryDirector.FaceMaterial(null));
        }

        // ピンは薄い杏色で、外との境と頭の穴は暗い色。形の外は透明
        [Test]
        public void ThePinIsPaleWithADarkRimAndHole()
        {
            Assert.AreEqual(0f, SightPins.Paint(0, 0).a, 1e-6f);
            Assert.AreEqual(SightPins.Dark, SightPins.Paint(8, 25), "頭のいちばん上は縁");
            Assert.AreEqual(SightPins.Dark, SightPins.Paint(8, 18), "頭の真ん中は穴");
            Assert.AreEqual(SightPins.Ink, SightPins.Paint(8, 23), "穴と縁の間");
            Assert.AreEqual(SightPins.Ink, SightPins.Paint(8, 8), "尖った所の内");
            Assert.Greater(SightPins.Ink.grayscale - SightPins.Dark.grayscale, 0.5f);
        }

        [Test]
        public void TheGardenComesRightAfterTheRest()
        {
            var rest = System.Array.IndexOf(SceneMenu.Scenes, "Rest");
            Assert.AreEqual(SceneMenu.Garden, SceneMenu.Scenes[rest + 1]);
        }
    }
}
