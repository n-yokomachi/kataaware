using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 7（自室・気づき）の文面を書き出す。**台詞の原稿は docs/scenario/07-notice.md。直したらここへ写して走らせ直す。**
    /// `Assets/Data/NoticeScript.asset` へ流し込む。
    /// 原稿の `&lt;br/&gt;` は改行（\n）、**リスト** はページの頭にリストの印（<see cref="ListFormat.Mark"/>）を付けて写す（場面 1 の取り込みの道具と同じ）。
    /// 冒頭の 1 ページ（<see cref="OpeningLines"/>）と、煙草をふかした後の気づく独白（<see cref="NoticeLines"/>）は対象に紐づかないので、
    /// アセットではなく組み立て（BuildNotice）が <see cref="NoticeDirector"/> へ書き込む。直したら組み直す。
    ///
    /// ジャックとジャケットは文を持たず、抜く・着るのしぐさと音だけで表す
    /// </summary>
    public static class WriteNoticeScript
    {
        const string Path = "Assets/Data/NoticeScript.asset";

        /// <summary>
        /// 庭の記憶の主の端末の場所。原作の「エディンバラから少し離れた田舎町」に合わせた、イースト・ロージアンの架空の町
        /// （docs/superpowers/specs/2026-12-22-original-text-design.md の 1 節）
        /// </summary>
        public const string Village = "ラマーカーク";
        /// <summary>町のある州。エディンバラの東の麦畑の丘</summary>
        public const string County = "イースト・ロージアン";
        /// <summary>明けたところで出す 1 ページ（場面 1 の冒頭と同じ出し方。NoticeDirector が出す）</summary>
        public static readonly string[] OpeningLines =
        {
            "強制的に自分のモニターの画面に戻された私は思わずため息をついた。\nおそらく向こうがネットワークから切断したのだろう。こうなればもう私からできることはない。",
        };

        /// <summary>煙草を調べた時の 1 ページ。送ると一服する</summary>
        public static readonly string[] SmokeLines =
        {
            "吸いさしの煙草をふかしながらまた自分の体の感覚を取り戻そうとする。",
        };

        /// <summary>一服を吐き終わったところで出す、気づく独白（NoticeDirector が出す）</summary>
        public static readonly string[] NoticeLines =
        {
            "そして気づく。今までになかった違和感が私を包む。\nいや、違和感ならいつものことだ。他人の思い出から帰ってきたときの違和感。",
            "それが今の私に襲い掛かるはずなのだ。\nそれとは違う違和感。あの違和感がないという違和感。",
            "そうだ、あの人の感覚と私の感覚にほとんどギャップがなかったのだ。",
            "視力の違いも、伸ばした手の距離感も、体重や口の中の歯の位置も、\nまるで私自身の記憶を観たかのように、今の私には自然すぎる思い出だった。",
        };

        /// <summary>
        /// アクセスログの 1 ページ目の独白、リスト（場面 1 と同じ「項目: 値」の形）、その後の独白。
        /// 接続先と記憶の日時は場面 6 の右上の行と同じ値（<see cref="GardenMemory"/>）から組む
        /// </summary>
        public static string[] LogLines
        {
            get
            {
                return new[]
                {
                    "初めての感覚に戸惑いながら、非同期でダウンロードしていた個人情報を読み込む。",
                    ListFormat.Mark + "接続先: 女 " + GardenMemory.TwinAge + " 『" + GardenMemory.TwinName + "』\n" +
                    "記憶の日時: " + GardenMemory.Stamp + "\n" +
                    "所在地: " + Village + "（" + County + "）\n" +
                    "切断: 接続先から",
                    "アクセスログを見るとやはりスコットランド、エディンバラから少し離れた田舎町だ。",
                };
            }
        }

        /// <summary>ドアを調べた時の 1 ページ。二択の前に出す。場面 8 はガレージから始まる</summary>
        public static readonly string[] DoorLines =
        {
            "ナーヴ・ターミナルのローカルストレージにデータを保存した。\nアパートメントの共有ガレージから車を出そう。",
        };

        /// <summary>
        /// 書き出す項目をそのまま組んで返す。Write はこれをアセットへ流し込むだけにしてある。
        /// 分けてあるのは、見直しが「いま書き出すもの」とアセットの中身を突き合わせられるようにするため
        /// </summary>
        public static List<ScriptEntry> Entries()
        {
            var entries = new List<ScriptEntry>();
            // 吸いさしを一度ふかす。1 ページを送ると一服し、吐き終わりの独白は NoticeDirector が出す
            entries.Add(Say(NoticeIds.Smoke, "煙草をふかす", SmokeLines));
            entries.Add(Say(NoticeIds.Log, "アクセスログを見る", LogLines));
            // 場面 1 と同じ抜き方と対象の名前。文は持たない
            entries.Add(Say(NoticeIds.Jack, "ケーブルを抜く", new string[0]));
            // 場面 3 で掛けたジャケットを取って着る。文は持たず、着る音と見た目は NoticeDirector が出す
            entries.Add(Say(NoticeIds.Coat, "ジャケットを着る", new string[0]));
            // 出れば場面が閉じて戻れないので、場面 1 のドアと同じく二択で問う。1 ページは二択の前に出る
            var door = Say(NoticeIds.Door, "ドア", DoorLines);
            door.choice = new ScriptChoice { question = "家を出る", afterYes = new string[0] };
            entries.Add(door);
            return entries;
        }

        static ScriptEntry Say(string id, string label, string[] lines)
        {
            return new ScriptEntry
            {
                id = id,
                label = label,
                lines = lines,
                hints = new ScriptHint[0],
            };
        }

        [MenuItem("HalfAware/Write the notice script", false, 260)]
        public static void Write()
        {
            var asset = AssetDatabase.LoadAssetAtPath<RoomScript>(Path);
            var made = asset == null;
            if (made) asset = ScriptableObject.CreateInstance<RoomScript>();

            var entries = Entries();
            var so = new SerializedObject(asset);
            var list = so.FindProperty("entries");
            list.arraySize = entries.Count;
            for (var i = 0; i < entries.Count; i++)
            {
                var e = list.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("id").stringValue = entries[i].id;
                e.FindPropertyRelative("label").stringValue = entries[i].label;
                Fill(e.FindPropertyRelative("lines"), entries[i].lines);
                e.FindPropertyRelative("hints").arraySize = 0;
                var choice = e.FindPropertyRelative("choice");
                choice.FindPropertyRelative("question").stringValue = entries[i].choice.question ?? "";
                Fill(choice.FindPropertyRelative("afterYes"), entries[i].choice.afterYes);
            }
            so.ApplyModifiedPropertiesWithoutUndo();

            if (made)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Data")) AssetDatabase.CreateFolder("Assets", "Data");
                AssetDatabase.CreateAsset(asset, Path);
            }
            EditorUtility.SetDirty(asset);
            AssetDatabase.SaveAssets();
            Debug.Log(string.Format("場面 7 の文面を書き出した。{0} 項目 → {1}", entries.Count, Path));
        }

        static void Fill(SerializedProperty list, string[] values)
        {
            var n = values == null ? 0 : values.Length;
            list.arraySize = n;
            for (var i = 0; i < n; i++) list.GetArrayElementAtIndex(i).stringValue = values[i];
        }
    }
}
