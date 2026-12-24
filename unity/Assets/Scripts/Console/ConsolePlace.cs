using System.Text.RegularExpressions;

namespace HalfAware
{
    /// <summary>
    /// コンソールの頭の行の左に出す、いまの日時と場所（設計書 3 節）。場面ごとに持たせる。
    ///
    /// 記憶の中（場面 4・6）は、いまの時刻ではなく「潜行中」と記憶の日時と場所を出す。
    /// 記憶は潜るたびに替わるので、そちらは DiveDirector が記憶を流し始めるたびに
    /// <see cref="ImplantConsole.SetPlace"/> で渡す
    /// </summary>
    public static class ConsolePlace
    {
        public const string Diving = "潜行中";

        /// <summary>場面ごとの日時と場所。<see cref="SceneMenu.Scenes"/> と同じ名で引く</summary>
        static readonly string[,] Table =
        {
            // 冒頭の回想。いつの、どこの記憶かは本人にも分からないので空けておく
            { "Prologue", "", "" },
            // 場面 1。冒頭のカードの 19:35 から一服したあと（2026-09-28 にオーナーがカードを 18:35 から 19:35 へ直したので、場面 2 と一緒に 1 時間後ろへずらした）
            { "Room", "2166/08/15 19:42", "倫敦・自室" },
            // 場面 2
            { "Alley", "2166/08/15 20:26", "倫敦・路地裏" },
            // 場面 3。路地裏から戻った夜
            { "Connect", "2166/08/15 21:04", "倫敦・自室" },
            // 場面 4 の頭。記憶を流し始めたら DiveDirector が記憶の日時へ差し替える
            { "Dive", "", "" },
            // 場面 5。潜って戻ってきた直後
            { "Rest", "2166/08/15 21:52", "倫敦・自室" },
            // 場面 7。庭の記憶が途切れて戻った直後（時刻は仮）
            { "Notice", "2166/08/15 22:06", "倫敦・自室" },
            // 場面 8
            { "Drive", "2166/08/15 22:20", "車内" },
            // 場面 9・10。朝
            { "Village", "2166/08/16 06:20", "村" },
            // エンディング。片割れを乗せて村の近くの森を走る（時刻は仮。シナリオ設計 13.2 節）
            { "Ending", "2166/08/16 10:30", "村の近くの森" },
        };

        /// <summary>記憶の場所の名。DiveIds の順</summary>
        static readonly string[,] Places =
        {
            { DiveIds.Estate, "公営住宅" },
            { DiveIds.Park, "公園" },
            { DiveIds.Train, "電車" },
            { DiveIds.Kitchen, "台所" },
            { DiveIds.Classroom, "教室" },
        };

        /// <summary>日時と場所のあいだ</summary>
        public const string Gap = "　";

        /// <summary>場面 6（庭の記憶）の頭の行。「潜行中」と、記憶の日時と場所（<see cref="GardenMemory"/>）</summary>
        public static string Garden
        {
            get { return Diving + Gap + GardenMemory.Stamp + Gap + GardenMemory.Place; }
        }

        /// <summary>場面の名から頭の行の左。表に無い場面は場面の名だけ</summary>
        public static string For(string scene)
        {
            // 場面 6（庭の記憶）は村のシーンの中の記憶。デバッグの一覧では別の名（SceneMenu.Garden）で持つ
            if (scene == SceneMenu.Garden) return Garden;
            // 場面 10（対面）は場面 9 と同じ朝の村
            if (scene == SceneMenu.Reunion) scene = SceneMenu.GardenScene;
            for (var i = 0; i < Table.GetLength(0); i++)
            {
                if (Table[i, 0] != scene) continue;
                if (scene == "Dive") return Diving;
                return Table[i, 1] + Gap + Table[i, 2];
            }
            return scene ?? string.Empty;
        }

        /// <summary>
        /// 場面の番号から頭の行の左。タイトルの画面の起動の表示にも使う。
        /// シーンのある場面はそのシーンの物。まだシーンの無い場面は、分かっている所だけ
        /// </summary>
        public static string ForStage(int stage)
        {
            // 場面 6 は村のシーンの夕方。村の行（朝）ではなく、記憶の日時
            if (stage == GardenHandoff.Stage) return Garden;
            var scene = StageMap.SceneOf(stage);
            if (scene != null) return For(scene);
            switch (stage)
            {
                // 場面 7。潜って戻った夜の自室。時刻は場面 7 を作る時に決める
                case 7: return "倫敦・自室";
                default: return string.Empty;
            }
        }

        /// <summary>
        /// 記憶の中の頭の行。row は場面 3 のモニターの列と同じ書式（「女　6　『メイ』　2156/03/02 07:14」）で、
        /// そこから日時を拾う。place は DiveIds の場所
        /// </summary>
        public static string Dive(string row, string place)
        {
            var stamp = Stamp(row);
            var name = PlaceName(place);
            var line = Diving;
            if (stamp.Length > 0) line += Gap + stamp;
            if (name.Length > 0) line += Gap + name;
            return line;
        }

        /// <summary>文の中の「年/月/日 時:分」。無ければ空</summary>
        public static string Stamp(string text)
        {
            if (string.IsNullOrEmpty(text)) return string.Empty;
            var m = Regex.Match(text, @"\d{4}/\d{2}/\d{2} \d{1,2}:\d{2}");
            return m.Success ? m.Value : string.Empty;
        }

        public static string PlaceName(string place)
        {
            for (var i = 0; i < Places.GetLength(0); i++)
                if (Places[i, 0] == place) return Places[i, 1];
            return string.Empty;
        }
    }
}
