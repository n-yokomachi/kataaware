using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using UnityEngine;

namespace HalfAware.Tests
{
    /// <summary>場面 9 の終わりと場面 10（対面）の、場面の番号・デバッグの一覧・文字の値・段の進み</summary>
    public class ReunionTests
    {
        [TearDown]
        public void Reset()
        {
            ReunionHandoff.Clear();
            GardenHandoff.Clear();
            SaveStore.Box = null;
        }

        // ---- 場面の番号 ------------------------------------------------------------

        [Test]
        public void TheMouthClosesBeforeTheTwinIsNear()
        {
            Assert.AreEqual(2f, ReunionDirector.PartAt(2f, 2f, 3f, 3.3f), 1e-4f, "手を下ろした所では唇がわずかに離れる");
            Assert.AreEqual(1f, ReunionDirector.PartAt(2f, 2f, 3f, 2.5f), 1e-4f, "近づくほど閉じる");
            Assert.AreEqual(0f, ReunionDirector.PartAt(2f, 2f, 3f, 1.9f), 1e-4f, "2 m より近くでは閉じている");
        }

        [Test]
        public void StageTenIsTheMorningVillage()
        {
            Assert.AreEqual("Village", StageMap.SceneOf(10));
            Assert.AreEqual(StageMap.Morning, StageMap.HourOf(10));
            Assert.IsTrue(StageMap.Playable(10));
            Assert.AreEqual("対面", StageMap.TitleOf(10));
            // 村の朝を読んだだけでは場面 9。場面 10 は卓の前で替わる
            Assert.AreEqual(9, StageMap.StageOf("Village", StageMap.Morning));
            Assert.AreEqual(6, StageMap.StageOf("Village", StageMap.Evening));
        }

        [Test]
        public void TheHandoffIsTakenOnce()
        {
            ReunionHandoff.Pending = true;
            Assert.IsTrue(ReunionHandoff.Take());
            Assert.IsFalse(ReunionHandoff.Take());
        }

        [Test]
        public void TheConsoleSaysTheMorningVillage()
        {
            Assert.AreEqual(ConsolePlace.For("Village"), ConsolePlace.For(SceneMenu.Reunion));
            Assert.AreEqual(ConsolePlace.For("Village"), ConsolePlace.ForStage(10));
        }

        // ---- デバッグの一覧 ---------------------------------------------------------

        [Test]
        public void TheReunionIsTheTenthRowOnTheZeroKey()
        {
            var at = System.Array.IndexOf(SceneMenu.Scenes, SceneMenu.Reunion);
            Assert.AreEqual(9, at, "10 行目");
            Assert.AreEqual("対面", SceneMenu.Titles[at]);
            Assert.AreEqual("0", SceneMenu.KeyOf(at));
            Assert.AreEqual("1", SceneMenu.KeyOf(0));
            // 0 の鍵は 10 行目として渡す
            Assert.AreEqual(SceneMenu.Reunion, SceneMenu.Pick(SceneMenu.Keys));
            Assert.AreEqual("Village", SceneMenu.SceneOf(SceneMenu.Reunion));
        }

        [Test]
        public void TheMenuOpensTheVillageAtTheTable()
        {
            SceneMenu.Prepare(SceneMenu.Reunion);
            Assert.IsTrue(ReunionHandoff.Pending);
            Assert.IsFalse(GardenHandoff.Pending);
            SceneMenu.Prepare(SceneMenu.Garden);
            Assert.IsFalse(ReunionHandoff.Pending);
            Assert.IsTrue(GardenHandoff.Pending);
            SceneMenu.Prepare("Village");
            Assert.IsFalse(ReunionHandoff.Pending);
            Assert.IsFalse(GardenHandoff.Pending);
        }

        [Test]
        public void TheMenuKnowsWhenWeAreFacingTheTwin()
        {
            Assert.AreEqual(SceneMenu.Reunion, SceneMenu.Here("Village", false, true));
            Assert.AreEqual(SceneMenu.Garden, SceneMenu.Here("Village", true, false));
            Assert.AreEqual("Village", SceneMenu.Here("Village", false, false));
            Assert.AreEqual("Room", SceneMenu.Here("Room", false, true));
            // 対面にいる時は対面の行を押しても移らない。村の行は場面 9 の村へ移る
            var reunion = System.Array.IndexOf(SceneMenu.Scenes, SceneMenu.Reunion) + 1;
            var village = System.Array.IndexOf(SceneMenu.Scenes, "Village") + 1;
            Assert.IsNull(SceneMenu.Target(reunion, SceneMenu.Reunion));
            Assert.AreEqual("Village", SceneMenu.Target(village, SceneMenu.Reunion));
        }

        // ---- 文字 -----------------------------------------------------------------

        [Test]
        public void TheVoiceIsTheGardenCallUnbroken()
        {
            var voice = Reunion.Voice;
            Assert.AreEqual("「" + string.Format(GardenMemory.CallSource, GardenMemory.TwinName) + "」", voice);
            StringAssert.Contains(GardenMemory.TwinName, voice);
            // 名前の行は出さない（場面 6 の崩れた一行と同じ帯）
            Assert.AreEqual(string.Empty, Speech.Who(voice));
            // 場面 6 で出した崩れた形とは違う（字が欠けていない）
            Assert.AreNotEqual(GardenMemory.Call, voice);
            Assert.AreEqual(GardenMemory.Call.Length, voice.Length);
        }

        /// <summary>場面 10 に出る字の全部。原稿と見比べる</summary>
        static IEnumerable<string> Pages()
        {
            foreach (var lines in new[]
            {
                Reunion.DoorLines, Reunion.SameFaceLines, new[] { Reunion.CallLine }, Reunion.NameLines, Reunion.DoubtLines, Reunion.TeaLines, Reunion.SeatLines,
                Reunion.CableLines, Reunion.PlugLines, Reunion.RecallLines, new[] { Reunion.Voice }, Reunion.VoiceLines, Reunion.FaceLines, Reunion.FoundLines,
                Reunion.InviteLines, Reunion.LeaveLines,
            })
                foreach (var l in lines) yield return l;
        }

        [Test]
        public void EveryPageAndPromptIsInTheManuscriptInOrder()
        {
            var file = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "docs/scenario/10-reunion.md"));
            Assert.That(File.Exists(file), Is.True, file + " が無い");
            var written = new List<string>();
            foreach (var line in File.ReadAllText(file, Encoding.UTF8).Replace("\r", string.Empty).Split('\n'))
            {
                if (!line.StartsWith("- ")) continue;
                var page = line.Substring(2);
                if (!page.EndsWith("」")) continue;
                // 独白と聞こえた言葉は外側の「」を外す。会話は話し手の名から
                written.Add((page.StartsWith("「") ? page.Substring(1, page.Length - 2) : page).Replace("<br/>", "\n"));
            }
            CollectionAssert.AreEqual(new List<string>(Pages()), written);
            var prompts = new List<string>();
            foreach (var line in File.ReadAllLines(file, Encoding.UTF8))
                if (line.StartsWith("**対象の名前**: ")) prompts.Add(line.Substring("**対象の名前**: ".Length));
            CollectionAssert.AreEqual(new[] { Reunion.SitLabel, Reunion.PlugLabel, Reunion.DrinkLabel, Reunion.HandLabel }, prompts);
        }

        [Test]
        public void TheSistersSpeakUnderTheirNames()
        {
            Assert.AreEqual(GardenMemory.TwinName, Speech.Who(Reunion.CallLine));
            StringAssert.Contains(Reunion.HeroineName, Reunion.CallLine);
            foreach (var page in Pages())
                Assert.IsTrue(Speech.Who(page) == string.Empty || Speech.Who(page) == GardenMemory.TwinName || Speech.Who(page) == Reunion.HeroineName, page);
        }

        [Test]
        public void TheHeroineRowIsWrittenLikeTheMemoryRows()
        {
            // 記憶の右上の行と同じ書式（性別・年・『名』・日時を全角の空白で区切る）
            Assert.AreEqual("女　24　『ローズ』　2166/08/16 06:34", Reunion.Row);
            Assert.AreEqual(GardenMemory.Row.Split('　').Length, Reunion.Row.Split('　').Length);
            Assert.AreEqual("ローズ", Reunion.HeroineName);
        }

        [Test]
        public void OnlyTheTimeMovesOnWhileTheTeaIsMade()
        {
            // お茶を淹れる間は黒で飛ばす。右上の行は時刻だけが進む
            Assert.AreEqual(Reunion.Row.Replace(Reunion.Stamp, Reunion.TeaStamp), Reunion.TeaRow);
            Assert.Greater(System.DateTime.Parse(Reunion.TeaStamp), System.DateTime.Parse(Reunion.Stamp));
        }

        [Test]
        public void TheNameEntersTheSubtitleAndTheRowTogether()
        {
            var empty = Reunion.CallUpTo(0);
            StringAssert.DoesNotContain(Reunion.HeroineName.Substring(0, 1), empty);
            Assert.AreEqual(GardenMemory.TwinName, Speech.Who(empty));
            Assert.IsFalse(ListFormat.IsList(empty));
            for (var n = 0; n <= Reunion.HeroineName.Length; n++)
            {
                StringAssert.Contains("「" + Reunion.HeroineName.Substring(0, n), Reunion.CallUpTo(n));
                Assert.AreEqual(empty.Length, Reunion.CallUpTo(n).Length, "名が入っても字の幅が動かない");
            }
            StringAssert.StartsWith(Reunion.CallUpTo(Reunion.HeroineName.Length).TrimEnd('」'), Reunion.CallLine, "続きの一言は、呼んだ名から始まる");
            Assert.AreEqual(Reunion.HeroineName.Length, RowType.NameLength(Reunion.Row));
        }

        [Test]
        public void TheGarbledBoardTurnsIntoTheHeroinesName()
        {
            var garbled = GardenMemory.WomanRow;
            var name = Reunion.HeroineName;
            Assert.AreNotEqual(Reunion.RoseRow, garbled);
            Assert.AreEqual(garbled, FamilyDirector.Resolve(garbled, name, 0));
            for (var n = 1; n < name.Length; n++)
                StringAssert.Contains("『" + name.Substring(0, n), FamilyDirector.Resolve(garbled, name, n));
            Assert.AreEqual(Reunion.RoseRow, FamilyDirector.Resolve(garbled, name, name.Length));
            Assert.AreEqual("名が無い", FamilyDirector.Resolve("名が無い", name, 2));
        }

        // ---- 段の進み --------------------------------------------------------------

        [Test]
        public void TheTableZoneIsMeasuredFromAbove()
        {
            var table = new Vector3(-1.8f, 0.1f, 16.9f);
            Assert.IsTrue(ReunionDirector.Within(new Vector3(-3.35f, 0.06f, 16.75f), table, 2.2f));
            // テラスの西の縁の外（格子戸からの小路と低い生け垣の側）では入らない
            Assert.IsFalse(ReunionDirector.Within(new Vector3(-4.2f, 0f, 15.5f), table, 2.2f));
            // 高さは見ない
            Assert.IsTrue(ReunionDirector.Within(new Vector3(-1.8f, 5f, 16.9f), table, 2.2f));
        }

        /// <summary>卓と椅子の広がり（卓の当たり 1.9 m 角に Player の太さと余り）と、卓の前（卓の東）</summary>
        static readonly Vector4 TableBox = new Vector4(-3.2f, -0.4f, 15.5f, 18.3f);
        static readonly Vector3 Head = new Vector3(0.15f, 0.16f, 17.6f);

        [Test]
        public void FromTheWestTheWalkToTheTableGoesRoundItsNorthSide()
        {
            var from = new Vector3(-3.9f, 0.06f, 16.9f);
            Assert.IsTrue(ReunionDirector.Crosses(from, Head, TableBox), "まっすぐ行くと卓を抜ける");
            var path = ReunionDirector.Route(from, Head, TableBox);
            Assert.Greater(path.Count, 1, "角を回る");
            Assert.AreEqual(Head, path[path.Count - 1]);
            var at = from;
            foreach (var p in path)
            {
                Assert.IsFalse(ReunionDirector.Crosses(at, p, TableBox), at + " から " + p + " が卓を抜ける");
                at = p;
            }
            // 回るのは北（テラスの北の縁の側）。南は家の壁との間が狭い
            foreach (var p in path) Assert.GreaterOrEqual(p.z, TableBox.z - 1e-4f);
            Assert.IsTrue(path.Exists(p => Mathf.Abs(p.z - TableBox.w) < 1e-4f));
        }

        /// <summary>
        /// トンネルを抜けた小路がテラスの北西の角に着いた所（2026-09-28 から、卓の区画に入るのはここからだけ）。
        /// 卓の北をなぞって東へ回り、卓の前へ下りる
        /// </summary>
        [Test]
        public void FromTheTunnelWalkTheWalkToTheTableGoesRoundItsNorthSide()
        {
            var from = new Vector3(-3.15f, 0.06f, 18.55f);
            Assert.IsTrue(ReunionDirector.Within(from, new Vector3(-1.8f, 0.1f, 16.9f), 2.2f), "小路がテラスに着く所は区画の内");
            Assert.IsTrue(ReunionDirector.Crosses(from, Head, TableBox), "まっすぐ行くと卓を抜ける");
            var path = ReunionDirector.Route(from, Head, TableBox);
            Assert.AreEqual(2, path.Count, "卓の北東の角を一つ回る");
            Assert.AreEqual(new Vector3(TableBox.y, Head.y, TableBox.w), path[0]);
            Assert.AreEqual(Head, path[1]);
            Assert.IsFalse(ReunionDirector.Crosses(from, path[0], TableBox));
            Assert.IsFalse(ReunionDirector.Crosses(path[0], path[1], TableBox));
        }

        [Test]
        public void FromTheEastTheWalkToTheTableIsStraight()
        {
            var from = new Vector3(1.2f, 0.16f, 16.3f);
            var path = ReunionDirector.Route(from, Head, TableBox);
            Assert.AreEqual(1, path.Count);
            Assert.AreEqual(Head, path[0]);
        }

        // ---- 場面 10 の曲 ------------------------------------------------------------

        [Test]
        public void TheVillageMusicHushesAtTheDoorAndTheReunionMusicComesInAtTheTouch()
        {
            var clip = AudioClip.Create("TestReunion", 44100, 2, 44100, false);
            var village = AudioClip.Create("TestVillage", 44100, 2, 44100, false);
            var table = ScriptableObject.CreateInstance<MusicTable>();
            table.tracks = new[]
            {
                new MusicTable.Track { cue = MusicCue.Reunion, clip = clip, volume = 0.5f, fadeIn = 3f, crossFade = 6f },
                new MusicTable.Track { cue = MusicCue.Village, clip = village, volume = 0.5f, fadeIn = 3f, crossFade = 6f },
            };
            var bed = MusicBed.Make(table);
            var go = new GameObject("ReunionDirector");
            try
            {
                var d = go.AddComponent<ReunionDirector>();
                bed.Request(MusicCue.Village, 0f);
                // テーブルの独白を送った時（場面 10 の頭）は、まだ村の曲のまま
                d.Begin();
                Assert.AreEqual(MusicCue.Village, MusicBed.Current);
                // 裏口が開くと村の曲を絞る（鳥の声だけ残す）
                d.Step(1f, false);
                Assert.AreEqual(MusicCue.None, MusicBed.Current, "戸が開いた所で村の曲が消え始める");
                Assert.IsTrue(bed.Mix.Front.Fading);
                Assert.AreEqual(2f, bed.Mix.Front.Left, 0.05f, "2 秒で絞る");
                // 頬に触れた所で場面 10 の曲が入る
                d.Step(d.ReleaseAt, false);
                ReadTheDoor(d);
                d.Step(0.1f, false);
                Assert.AreEqual(ReunionDirector.Beat.Touch, d.Current);
                Assert.AreNotEqual(MusicCue.Reunion, MusicBed.Current, "手が届くまでは入らない");
                d.Step(2.3f, false);
                Assert.AreEqual(MusicCue.Reunion, MusicBed.Current);
            }
            finally
            {
                Object.DestroyImmediate(go);
                bed.Dispose();
                Object.DestroyImmediate(table);
                Object.DestroyImmediate(clip);
                Object.DestroyImmediate(village);
            }
        }

        [Test]
        public void FromTheHeadTheDoorWaitsForTheFadeIn()
        {
            var go = new GameObject("ReunionDirector");
            try
            {
                var d = go.AddComponent<ReunionDirector>();
                d.OpenAtTable();
                Assert.AreEqual(ReunionDirector.Beat.Door, d.Current);
                Assert.Less(d.Clock, 0f, "黒から明ける間は戸を開けない");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void WithoutTheHandoffTheDirectorDoesNotGetInTheWay()
        {
            var go = new GameObject("ReunionDirector");
            try
            {
                var d = go.AddComponent<ReunionDirector>();
                Assert.IsFalse(d.Running);
                Assert.IsTrue(d.Settled);
                Assert.IsNull(d.Capture());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        [Test]
        public void TheReunionRunsFromTheDoorToTheBlackout()
        {
            var box = new MemoryBox();
            SaveStore.Box = box;
            var go = new GameObject("ReunionDirector");
            try
            {
                var d = go.AddComponent<ReunionDirector>();
                d.Begin();
                Assert.AreEqual(ReunionDirector.Beat.Door, d.Current);
                Assert.IsTrue(ReunionHandoff.Active);
                // 場面 10 を流している間は途中の形を残さない（記憶するは場面 10 の頭を書く）
                Assert.IsFalse(d.Settled);
                // 出てきて立ち止まり、口元を覆い、一歩踏み出す。その順に並ぶ
                Assert.Greater(d.GaspAt, d.StopAt);
                Assert.Greater(d.StepAt, d.GaspAt);
                Assert.Greater(d.ReleaseAt, d.StepAt);
                d.Step(d.StepAt, false);
                Assert.AreEqual(ReunionDirector.Beat.Door, d.Current, "口元を覆って一歩踏み出すまでは封じたまま");
                d.Step(d.ReleaseAt, false);
                Assert.AreEqual(ReunionDirector.Beat.Door, d.Current, "出てきた所の独白を送るまでは封じたまま");
                ReadTheDoor(d);
                Assert.AreEqual(ReunionDirector.Beat.Approach, d.Current);
                // 片割れが繋がっていなければ、そのまま頬の段へ
                d.Step(0.1f, false);
                Assert.AreEqual(ReunionDirector.Beat.Touch, d.Current);
                d.Step(5f, false);
                Assert.AreEqual(ReunionDirector.Beat.Montage, d.Current);
                // 一枚目（場面 1 の映り込み）は決まった秒で二枚目へ
                Assert.AreEqual(0, d.MontageFrame);
                d.Step(1.0f, true);
                Assert.AreEqual(0, d.MontageFrame, "一枚目は送れない");
                d.Step(1.1f, false);
                Assert.AreEqual(1, d.MontageFrame);
                // 二枚目（片割れの口元）は少し置いてから独白を出し、E で送るまで残る
                Assert.AreEqual(-1, d.Page);
                d.Step(1.1f, false);
                Assert.AreEqual(0, d.Page);
                d.Step(10f, false);
                Assert.AreEqual(1, d.MontageFrame);
                for (var i = 0; i < Reunion.SameFaceLines.Length; i++) d.Step(0.1f, true);
                // 後半の進行（FamilyDirector）が繋がっていなければ、そのまま暗転へ
                Assert.AreEqual(-1, d.MontageFrame);
                Assert.AreEqual(ReunionDirector.Beat.Closing, d.Current);
                // 黒へ落として、クリアの印を付ける。タイトルと終わりのクレジットはエンディングの場面が受け持つ
                Assert.Greater(d.EndAt, 0f);
                d.Step(d.EndAt * 0.5f, false);
                Assert.AreEqual(ReunionDirector.Beat.Closing, d.Current);
                Assert.IsFalse(SaveStore.Cleared);
                d.Step(d.EndAt, false);
                Assert.AreEqual(ReunionDirector.Beat.Done, d.Current);
                Assert.IsTrue(d.Cleared);
                Assert.IsTrue(SaveStore.Cleared, "クリアの印");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>片割れが出てきて立ち止まった所の独白を送る</summary>
        static void ReadTheDoor(ReunionDirector d)
        {
            for (var i = 0; i < Reunion.DoorLines.Length; i++) d.Step(0.1f, true);
        }

        // ---- 人の形 ---------------------------------------------------------------

        [Test]
        public void APoseIsHeldOnlyWhileTheDirectorAsks()
        {
            var go = new GameObject("Person");
            try
            {
                var m = go.AddComponent<PersonMotion>();
                Assert.AreEqual(0, m.PoseCount);
                Assert.AreEqual(-1, m.PoseIndex);
                m.Pose(1, 2f);
                Assert.AreEqual(1, m.PoseIndex);
                Assert.AreEqual(1f, m.PoseWeight, 1e-5f);
                m.Pose(-1, 0f);
                Assert.AreEqual(-1, m.PoseIndex);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
