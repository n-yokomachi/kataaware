using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 5 の文面を書き出す。<c>Assets/Data/RestScript.asset</c> へ流し込む。**台詞の原稿は docs/scenario/05-rest.md。直したらここへ写して走らせ直す。**
    /// 原稿の `&lt;br/&gt;` は改行（\n）、**リスト** はページの頭にリストの印（<see cref="ListFormat.Mark"/>）を付けて写す（場面 1 の取り込みの道具 <see cref="Manuscript"/> と同じ）。
    ///
    /// 項目は煙草とモニターの二つ。煙草（<see cref="RoomIds.Cigarette"/>、場面 1 と同じ綴り）は 1 ページを持ち、送ると一服が流れる（<see cref="RestDirector"/>）。
    /// モニターは場面 3 と同じ <see cref="ConnectIds.Dive"/> を使う。リスト 3 枚の後に「潜る」の二択を出し、「はい」の後に 1 ページを出してから潜る。
    /// 吸い終わりの独白（<see cref="SmokeLines"/>）は対象に紐づかないので、アセットではなく組み立て（BuildRest）が
    /// <see cref="RestDirector"/> へ書き込む。直したら組み直す
    /// </summary>
    public static class WriteRestScript
    {
        const string Path = "Assets/Data/RestScript.asset";

        /// <summary>煙草を取った時の 1 ページ。送ると一服が始まる</summary>
        public static readonly string[] CigaretteLines =
        {
            "数人の思い出を追体験した私は激しい眩暈を感じて急いでネットワークを切断した。\n煙草に火をつけながら私は目を強く閉じる。",
        };

        /// <summary>吐き終わった後の独白</summary>
        public static readonly string[] SmokeLines =
        {
            "他人の記憶を見るということはその人の身体的特徴を主観的に感じることでもある。\n性差や身長、体重、対象の体癖などをそのままに体験することになるので、対象との身体的特徴の差が大きいほど違和感が強くなる。",
            "顕著なのが視力の違いによる違和感で、酷いときには酔って吐くこともある。",
            "次の記憶で今日は最後にしよう",
        };

        /// <summary>
        /// モニターのリスト 3 枚。場面 3 までと同じ走査条件、E を押して距離と期間の指定を続けて外した走査条件、端末が選んだ相手の行。
        /// 相手の行は場面 6 の右上の行（<see cref="GardenMemory.Row"/>）と同じ物から組むので、名と年と日時はそちらの一か所で持つ
        /// </summary>
        public static string[] MonitorLines
        {
            get
            {
                const string rows = "利用者: 『 』\n条件: 名前を呼ばれた時刻\n対象: 防壁なし\n距離: ";
                return new[]
                {
                    ListFormat.Mark + rows + "ランダム\n期間: 2156/03/02 - 2156/03/03",
                    ListFormat.Mark + rows + "指定なし\n期間: 指定なし",
                    ListFormat.Mark + GardenMemory.Row,
                };
            }
        }

        /// <summary>「潜る」で「はい」を選んだ後の 1 ページ。送ると場面 6 へ</summary>
        public static readonly string[] DiveLines =
        {
            "私は再びネットワークに接続し、適当に選んだ人間のナーヴ・ターミナルに入り込んだ。",
        };

        /// <summary>書き出す項目。見直しがアセットと突き合わせられるように分けてある</summary>
        public static List<ScriptEntry> Entries()
        {
            return new List<ScriptEntry>
            {
                new ScriptEntry
                {
                    id = RoomIds.Cigarette,
                    label = "煙草を取る",
                    lines = CigaretteLines,
                    hints = new ScriptHint[0],
                },
                new ScriptEntry
                {
                    id = ConnectIds.Dive,
                    label = "モニター",
                    lines = MonitorLines,
                    hints = new ScriptHint[0],
                    // 「いいえ」なら座ったまま何も起きず、もう一度調べられる（場面 3 の「潜る」と同じ）
                    choice = new ScriptChoice { question = "潜る", afterYes = DiveLines },
                },
            };
        }

        [MenuItem("HalfAware/Write the rest script", false, 252)]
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
            Debug.Log(string.Format("場面 5 の文面を書き出した。{0} 項目 → {1}", entries.Count, Path));
        }

        static void Fill(SerializedProperty list, string[] values)
        {
            var n = values == null ? 0 : values.Length;
            list.arraySize = n;
            for (var i = 0; i < n; i++) list.GetArrayElementAtIndex(i).stringValue = values[i];
        }
    }
}
