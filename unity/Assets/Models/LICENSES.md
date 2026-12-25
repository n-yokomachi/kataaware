# モデルの出典

| 置き場 | 出典 | 許諾 |
|---|---|---|
| `kenney/` | Kenney Furniture Kit（https://kenney.nl/assets/furniture-kit） | Creative Commons CC0 1.0 |
| `quaternius/` | Quaternius Ultimate Modular Women（https://quaternius.com/packs/ultimatemodularwomen.html） | 下の注記を参照 |
| `quaternius/` | Quaternius Ultimate Modular Men（https://quaternius.com/packs/ultimatemodularcharacters.html） | 下の注記を参照 |
| `rocketbox/` | Microsoft Rocketbox Avatar Library（https://github.com/microsoft/Microsoft-Rocketbox） | MIT。下の注記を参照 |
| `shops/` | `rocketbox/` の群衆の人8人を立たせてポリゴンを減らした、店の中の人の形。体と頭の絵は `Textures/ShopInside.png` へ縮めて並べた | MIT（Rocketbox と同じ） |
| `generated/` | 自作。`Assets/Editor/ProcMesh.cs` で断面を張って作った物と、道具で組んだ物（椅子は `BuildChairShape.cs`、自室の家具は `FurnitureKit.cs`） | 本作の一部 |

Kenney の素材は CC0 なので表示の義務は無いが、どこから来た物かを残すために記録する。

取り込んだのは kit のうち自室で使う分だけで、glTF（`.glb`）の形式を選んだ。同じ kit には OBJ・FBX・DAE・STL も入っている。

この kit は 1 単位 = 0.5 メートルで作られている。実寸にするには 2 倍にする（ドアが高さ 2.02 メートル、机が 0.77 メートルになる）。原点は床に接する面にあり、z の負側へ伸びる。

| ファイル | 使い道 |
|---|---|
| `doorway.glb` | ドア（玄関と、廊下の脇の閉じた部屋） |
| `rugRectangle.glb` | 床の敷物の器。見た目の mesh は自室の家具の道具（`BuildFurniture`）が作ったラグに差し替えてあり、物（当たりと足音の地面が付いている）だけをこの模型から続けて使う |
| `rugDoormat.glb` | 玄関の内側の敷物 |
| `lampSquareTable.glb` | 右の卓の明かり（ジャケットに場所を譲って切ってある） |
| `lampSquareCeiling.glb` | 天井の照明器具 |

机・椅子・卓・本棚・本・長椅子・枕・台所の物・鍵盤・マウス・衣掛け・箱・鉢は、道具で組んだ物（椅子は `BuildChairShape.cs`、ほかは `BuildFurniture*.cs`）に替えて、kit の模型は消した。

使わなくなった分は消してある。場面が参照していない `.glb` は置かない。

壁・天井・床のコンクリートは、この kit ではなく `Assets/Textures/Concrete.png` と `ConcreteFloor.png` で作った。継ぎ目が出ないよう 3x3 に並べてぼかしてから中央を切り出しており、壁には型枠の目地とセパレータの穴、床には打ち継ぎの目地だけを入れてある。作った手順は `docs/` ではなくこの記述に留める。

窓は kit の `wallWindow.glb` を使うのをやめた。壁の板ごと部屋の中へせり出してしまうため、壁を 4 枚に割って穴を空け、枠とガラスを箱で組んでいる。ドアは `doorway.glb` をそのまま使うが、枠が 0.227 メートル厚で壁の前に立ってしまうので、背面の壁を 3 枚に割り、枠より 0.01 メートル小さい穴へ手前の面を揃えて沈めてある。

前の長椅子の革（`Assets/Textures/Leather.png` と `LeatherNormal.png`、`Materials/Room/Leather.mat`）は、長椅子を作り替えたので場面では使っていない（古い主人公の試しの道具 `Editor/Study/OldProtagonist.cs` が読むので残す）。

## Quaternius の許諾について

表記が 2 つ存在する。**パックに同梱されている `License.txt` は CC0 1.0 Universal（パブリックドメインの献呈）**と書いてある。一方、サイトの現行の許諾ページは Quaternius Asset License (QAL) v1.0 に変わっている。

両者に共通するのは、表記不要・商用可・地域の制限なし・完成した作品への同梱は明示的に可、という点。異なるのは QAL だけが「素材そのものを単体の素材集・素材ファイル・雛形として抽出・再梱包・再配布すること」を禁じていること。

本作は game の一部として同梱するので、どちらの読み方でも問題ない。CC0 の献呈は撤回できないため、同梱の License.txt を伴って配られた版は CC0 として扱える。

ただし**この repo を公開する場合は、生の `.fbx` を置いたままにしない**こと。QAL の側で読むと、素材ファイルそのものの再配布に当たりうる。

## 取り込みの注意

人体は **FBX で取り込む**。`.gltf` は glTFast が骨入りの mesh で `SortAndNormalizeBoneWeightsJob` のジョブ安全性の例外を出して失敗する。Kenney の家具は骨が無いので `.glb` のままで通っている。

## Quaternius の人

`W_*.fbx` が Ultimate Modular Women、`M_*.fbx` が Ultimate Modular Men。どちらも CC0。

街に居そうな身なりだけを選んで、男女 6 体ずつ置いてある。
男性パックは `Individual Characters/FBX/` から取った。King・Spacesuit・Swat・
Beach・Farmer はこの街に合わないので入れていない。

今は場面 4（潜る）の記憶の中の人だけが使っている（`Assets/Editor/BuildDivePeople.cs`）。
場面 2（路地裏）の群衆と買い手は 2026-09-25 に Rocketbox の人へ替えた（下の「場面 2 の群衆・売り手・買い手」）。

**骨組みは男女で同じ**（85〜86 本、`UpperLeg.L` などの名前も揃っている）ので、
`BuildDivePeople` の姿勢はどちらにもそのまま使える。

配布の模型は歩いている途中の姿勢で入っていて、素のままだと足首が前後に 0.29 m ずれる。
骨を曲げて立たせるときは、そのぶん腿を寄せて揃える（路地裏の群衆が Quaternius だったときは ±9.5 度で揃えていた）。
**骨を identity へ戻してはいけない。** mesh はこの姿勢に合わせて皮を張ってあるので、
大きくずらすと体が裂ける。

## Microsoft Rocketbox について

- 出どころ: https://github.com/microsoft/Microsoft-Rocketbox の `Assets/Avatars/` の下（`Adults/`・`Children/`・`Professions/`）の人ごとのフォルダ
  - 2026-09-23 に落とした: `Female_Adult_14`、`Female_Adult_08`、`Female_Adult_03`、`Female_Adult_02`、`Female_Adult_11`、`Female_Party_02`
  - 2026-09-24 に落とした: `Sports_Female_02`、`Female_Adult_10`、`Female_Party_01`
  - 2026-09-25 に落とした（場面 2 のモブの色の試し）: `Female_Adult_04`、`Male_Adult_04`、`Male_Adult_17`、`Female_Adult_01`、`Male_Adult_20`、`Male_Adult_03`。FBX と色のテクスチャ（頭・体・透け。男大 17 と男大 20 は透けが無い）
  - 2026-09-25 に落とした（場面 2 の群衆・売り手・買い手）: 下の表の 34 人の残り。FBX と色のテクスチャ（頭・体、あれば透け）。同じ日に取り込んだ（下の「場面 2 の群衆・売り手・買い手」）
  - 2026-09-26 に落とした（場面 4 の記憶の人）: `Female_Child_01`、`Male_Child_01`（`Children/`）、`Business_Female_01`、`Business_Female_02`、`Business_Male_02`、`Business_Male_04`、`Business_Male_06`（`Professions/`）の FBX と色のテクスチャ（頭・体、あれば透け。会社員の女 02 は眼鏡の透けも）と、`Female_Adult_11` の頭のテクスチャ。26 ファイル、243,393,284 バイト。同じ日に取り込んだ（下の「場面 4 の記憶の人」）
- ライセンス: MIT License（同じリポジトリの `LICENSE.md`）。配るものには下の著作権の表示とライセンスの文を添える（`docs/release/THIRD_PARTY_NOTICES.txt` に入れてある）

```
MIT License

Copyright (c) 2020 Microsoft

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

人の呼び名は Rocketbox の一覧の番号で、`Female_Adult_14` が「女大 14」、`Female_Party_01` が「女大 18」、`Female_Party_02` が「女大 19」、`Sports_Female_02` が「スポーツ 02」。人と組み合わせの定義は `Assets/Editor/Rocketbox/RocketboxPerson.cs`。置き場はどれも `Assets/Models/rocketbox/` の下。

### 今使っている物

主人公と片割れの二人（`docs/superpowers/specs/2026-09-23-protagonist-model.md` の 1 節）。

| 人 | 置き場 | 元の人 | 作り |
|---|---|---|---|
| 主人公 | `Face14_Hair14_BodySports02/` | 女大 14、スポーツ 02 | 女大 14 の頭（黒髪）をスポーツ 02 の体に載せた。服はスポーツ 02 の元のまま（灰のタンクトップ、紺のカーゴパンツ、白いスニーカー、腕時計）。胸元はスポーツ 02 の頭の面から作る。華奢は上半身だけ |
| 片割れ | `Face14_Hair14_MadeDress/` | 女大 14、女大 18、女大 19 | 女大 14 の頭（元の茶髪）に、一から作った白いロングワンピースを着せた。骨と、袖口より先の腕と手は女大 18、膝から下は女大 19 の素足とサンダル。華奢は全身。模型ごと裏返して主人公の鏡像にする |
| 場面 6 の水を撒く女性（過去の主人公） | `Face14_Hair14_GardenWear/` | 女大 14、女大 18、女大 19 | 片割れと同じ体に、女大 14 の頭（黒髪）と、一から作ったオリーブ色の半袖のシャツと生成りの長いスカートを着せた。裏返さない（黒子は主人公と同じ口元の左）。差込口の mesh は `Models/generated/Wrist*_Woman.asset` |

- 置き場の中身: `*_mesh.asset` は組み合わせたメッシュ、`*_nose_mesh.asset` は鼻を低く細くした写し、`*_avatar.asset`（主人公だけ）は華奢に合わせて骨を動かした Humanoid の骨組み、`Painted/` は縮めた写しに組み立ての手順（`Assets/Editor/Rocketbox/RocketboxPaint.cs`）で手を入れたテクスチャとマテリアル
- 主人公の `Painted/`: 髪を黒に、口元に黒子、顔に控えめな手入れ（鼻のまわりの陰影を和らげる）。腕と胸元の肌を頭の肌に揃え、胸元に銀のネックレスを描いた（`Chest.png` はスポーツ 02 の頭のテクスチャの写し）
- 片割れの `Painted/`: 髪は女大 14 の元の茶のまま。黒子と顔の手入れは主人公と同じ（裏返すので左右が入れ替わる）。女大 18 の腕と女大 19 の脚の肌を頭の肌に揃え、サンダルを茶に塗った。`Dress.png` はワンピースの絵
- ワンピース（`Assets/Editor/Rocketbox/RocketboxDress.cs`）、場面 6 の女性のシャツとスカート（`RocketboxGardenWear.cs`）、片割れの麦わら帽子（`RocketboxHat.cs`）、主人公のジャケットは、Rocketbox の素材を使わずにコードで一から作った物（本作の一部）

### 候補として残している物

撮り比べた人。場面には置いていない。候補だけが使う元の人は、女大 08（髪）、女大 03・02・11（体）、女大 10（長衣の下半分）。

| 置き場 | 作り |
|---|---|
| `Female_Adult_14/Painted/`、`Female_Adult_08/Painted/` | 一人のまま手を入れた物（髪を黒に、黒子、顔の手入れ。女大 14 はカーディガンも黒に） |
| `Face14_Hair14/` | 女大 14 の顔と髪と体。服は前の主人公の物（カーディガンと靴を黒、中は白いシャツ） |
| `Face14_Hair14_BodySports02_Slim/` | 主人公と同じ組み合わせで、華奢を脚まで掛けた人 |
| `Face14_Hair14_Twin/` | 前の片割れ（女大 14 の顔と髪と体を裏返した人、茶髪）。今の定義からは作り直されない |
| `Face14_Hair14_Body18_Robe10/` | 女大 14 の顔と髪に女大 18 の上半身、腰から下は女大 10 の長衣の下半分。生成りに塗る |
| `Face14_Hair08/` | 女大 14 の顔と体に女大 08 の髪。前の主人公 |
| `Face14_Hair08_Body03/` | 女大 14 の顔と女大 08 の髪を女大 03 の体に。トップスとパンツを白に |
| `Face14_Hair08_Body02/` | 同じく女大 02 の体に。スカートをベージュに |
| `Face14_Hair08_Body11/` | 同じく女大 11 の体に。ワンピースを生成りに |
| `Face14_Hair08_Body11_Legs22/` | 上の人の膝から下を女大 19 の素足とサンダルに。前の片割れ |
| `Face14_Hair08_BodySports02/` | 女大 14 の顔と女大 08 の髪をスポーツ 02 の体に |
| `FaceSports02_Hair08/` | スポーツ 02 の顔と体に女大 08 の髪 |
| `FaceSports02_Hair08_Body14/` | スポーツ 02 の顔と女大 08 の髪を女大 14 の体に |
| `FaceSports02_Hair14/` | スポーツ 02 の顔に女大 14 の髪をかつらとして合わせ、体は女大 14 |
| `Head08_Body14/` | 女大 08 の頭を女大 14 の体に |

### 場面 2 の群衆・売り手・買い手

路地裏の通りとヤードの人（59 人）、ヤードの売り手、買い手 A・B・C（`docs/superpowers/specs/2026-09-25-alley-mob-design.md`）。
人の定義は `Assets/Editor/Rocketbox/RocketboxMob.cs`（取り込みはメニューの HalfAware/Alley crowd/Import the people）、置き方は `Assets/Editor/BuildAlleyCrowd.cs`（`HalfAware/Build the alley` から呼ぶ）。
主人公と違い、顔や体には手を入れない。肌に描くインプラント、姿勢に曲げて焼いた形、三角を減らした近さの段の形、マテリアルは、組み立てのたびに `Assets/Models/generated/alley/Crowd/` へ作り直す（リポジトリに入れない）。
三角を減らすのは UnityMeshSimplifier（https://github.com/Whinarn/UnityMeshSimplifier 、MIT、v3.1.1）。組み立てのときだけ使うので、`Packages/com.whinarn.unitymeshsimplifier/` に写して（同梱の LICENSE.md ごと）、実行時の assembly もエディタだけに限った（WebGL の書き出しに入らない）。

どの人も FBX は手を加えずに写し、頭・体・透けのテクスチャ（2048 の TGA）は縮めた PNG の写しを置いた。群衆は 256、寄りで見る売り手と買い手は 512。
女大 02・03・19 は、主人公の組み立てが使う 512 の写し（体・透け）がすでにあるので、それを使い、無かった頭だけを 512 で作った。
接頭辞（テクスチャとマテリアルの名前の頭）は人の番号と違う。透けの無い人は、髪が頭の面に描かれている。

| 人 | 置き場 | 接頭辞 | 使い道 | テクスチャ | 透け |
|---|---|---|---|---|---|
| 女大 04 | `Female_Adult_04/` | f004 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 女大 12 | `Female_Adult_12/` | f012 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 女大 07 | `Female_Adult_07/` | f007 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 女大 03 | `Female_Adult_03/` | f003 | 通りの人（サイバーパンカー寄り） | 512 | 有り |
| 女大 13 | `Female_Adult_13/` | f019 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 女大 17 | `Female_Adult_17/` | f006 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 女大 19 | `Female_Party_02/` | f022 | 通りの人（サイバーパンカー寄り） | 512 | 有り |
| 男大 04 | `Male_Adult_04/` | m006 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 男大 09 | `Male_Adult_09/` | m017 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 男大 10 | `Male_Adult_10/` | m024 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 男大 17 | `Male_Adult_17/` | m022 | 通りの人（サイバーパンカー寄り） | 256 | 無し |
| 男大 18 | `Male_Adult_18/` | m023 | 通りの人（サイバーパンカー寄り） | 256 | 無し |
| 男大 12 | `Male_Adult_12/` | m007 | 通りの人（サイバーパンカー寄り） | 256 | 無し |
| 男大 07 | `Male_Adult_07/` | m013 | 通りの人（サイバーパンカー寄り） | 256 | 有り |
| 男大 11 | `Male_Adult_11/` | m001 | 通りの人（サイバーパンカー寄り） | 256 | 無し |
| 配達の男 | `Delivery_Male_01/` | m112 | 通りの人（サイバーパンカー寄り） | 256 | 無し |
| 女大 01 | `Female_Adult_01/` | f001 | 通りの人（ふつうの身なり） | 256 | 有り |
| 女大 05 | `Female_Adult_05/` | f005 | 通りの人（ふつうの身なり） | 256 | 有り |
| 女大 09 | `Female_Adult_09/` | f009 | 通りの人（ふつうの身なり）。場面 4 のエレナ | 256（頭と透けは 512） | 有り |
| 女大 15 | `Female_Adult_15/` | f018 | 買い手 C。通りの人（ふつうの身なり）としては通りにだけ出す | 512 | 有り |
| 男大 01 | `Male_Adult_01/` | m002 | 通りの人（ふつうの身なり） | 256 | 有り |
| 男大 06 | `Male_Adult_06/` | m011 | 通りの人（ふつうの身なり）。場面 4 のダニエル | 256（頭と透けは 512） | 有り |
| 男大 08 | `Male_Adult_08/` | m014 | 通りの人（ふつうの身なり） | 256 | 有り |
| 男大 16 | `Male_Adult_16/` | m019 | 通りの人（ふつうの身なり） | 256 | 無し |
| 男大 20 | `Male_Adult_20/` | m027 | 通りの人（ふつうの身なり） | 256 | 無し |
| 会社員の男 07 | `Business_Male_07/` | m018 | 通りの人（ふつうの身なり） | 256 | 無し |
| 会社員の女 03 | `Business_Female_03/` | f016 | 通りの人（ふつうの身なり） | 256 | 有り |
| 男大 03 | `Male_Adult_03/` | m004 | ヤードの売り手 | 512 | 有り |
| 男大 05 | `Male_Adult_05/` | m009 | ヤードの売り手 | 512 | 有り |
| 男大 13 | `Male_Adult_13/` | m010 | ヤードの売り手 | 512 | 無し |
| 女大 02 | `Female_Adult_02/` | f002 | ヤードの売り手 | 512 | 有り |
| 木工の男 | `Wood_Male_01/` | m110 | ヤードの売り手 | 512 | 無し |
| 男大 14 | `Male_Adult_14/` | m012 | 買い手 A | 512 | 無し |
| 男大 02 | `Male_Adult_02/` | m003 | 買い手 B | 512 | 有り |

男大 03 と男大 09 の透けのテクスチャは元が 2048×1024 で、縦も同じ比で縮めた。女大 17 と男大 10 の透けのテクスチャは元が 1024。

### 場面 4 の記憶の人

潜った記憶の中の人 16 人（`docs/superpowers/specs/2026-09-26-dive-people-design.md`）。
人の定義は `Assets/Editor/Rocketbox/RocketboxMemory.cs`（模型は `RocketboxMob.cs` の `Dive`、取り込みはメニューの HalfAware/Dive people/Import the people）、塗り替えは `RocketboxMemoryPaint.cs`、組み立ては `Assets/Editor/BuildDiveCast.cs`（HalfAware/Dive people/Build the people）。
FBX は手を加えずに写し、頭・透け（と眼鏡）は 512、体は 256 の PNG の写しを置いた。場面 2 と同じ人は同じ写しを使い、女大 09・男大 06 の頭と透けを 512 に取り込み直した（場面 2 の群衆は組み立てで 256 へ縮めて使う）。
服と肌の色は元のまま。年寄りの白髪・灰髪、メイ（黒）とソフィア（焦げ茶）の髪、メイの上の服（黄）は、組み立てのときに写しへ描き込み、骨の縮尺と背の丸みと一緒に、人ごとのテクスチャ・マテリアル・プレハブとして `Assets/Models/generated/dive/People/` へ作り直す。

| 模型 | 置き場 | 接頭辞 | 当てた人 | テクスチャ | 透け |
|---|---|---|---|---|---|
| 女大 11 | `Female_Adult_11/` | f011 | ハンナ | 512（主人公の組み立ての写し。頭だけ足した） | 有り |
| 女子 01 | `Female_Child_01/` | cf001 | メイ、ソフィア | 頭 512・体 256 | 無し（髪は頭の面） |
| 男大 03 | `Male_Adult_03/` | m004 | ジョルジョ | 512（場面 2 の売り手の写し） | 有り |
| 女大 09 | `Female_Adult_09/` | f009 | エレナ | 頭・透け 512、体 256 | 有り |
| 男大 05 | `Male_Adult_05/` | m009 | アルベルト | 512（場面 2 の売り手の写し） | 有り |
| 女大 02 | `Female_Adult_02/` | f002 | ローザ | 512（主人公の組み立ての写し） | 有り |
| 男子 01 | `Male_Child_01/` | cm001 | ルーカス | 頭 512・体 256 | 無し（髪は頭の面） |
| 女大 19 | `Female_Party_02/` | f022 | プリヤ | 512（主人公の組み立ての写し） | 有り |
| 女大 08 | `Female_Adult_08/` | f008 | エミリー | 512（主人公の組み立ての写し） | 有り |
| 会社員の男 04 | `Business_Male_04/` | m015 | マーク | 頭 512・体 256 | 無し |
| 会社員の女 02 | `Business_Female_02/` | f015 | リンダ | 頭・透け・眼鏡 512、体 256 | 有り（眼鏡の透けは元が 512×256） |
| 男大 06 | `Male_Adult_06/` | m011 | ダニエル | 頭・透け 512、体 256 | 有り |
| 会社員の女 01 | `Business_Female_01/` | f014 | アイシャ | 頭・透け 512、体 256 | 有り |
| 会社員の男 06 | `Business_Male_06/` | m025 | マテオ | 頭 512・体 256 | 無し |
| 会社員の男 02 | `Business_Male_02/` | m008 | リー | 頭・透け 512、体 256 | 有り |

子どもの模型は骨の名前の頭が `Bip02`（大人は `Bip01`）。

### 元のファイルとリポジトリに入れた物

落とした元のファイルは `unity/RawAssets/rocketbox/`（人ごとのフォルダ）に置き、リポジトリに入れていない（`Assets` の外で、`unity/.gitignore` で外してある）。表は主人公と片割れのために取り込んだ 9 人の分（場面 2 の人は上の表）。

| 元のファイル | リポジトリに入れた物 |
|---|---|
| `Female_Adult_14.fbx`（0.6 MB） | `rocketbox/Female_Adult_14/Female_Adult_14.fbx`。手を加えずに写した |
| `f017_head_color.tga`（2048、顔・頭皮の髪・首と胸・口の中・目の玉） | `rocketbox/Female_Adult_14/f017_head_color.png`（512 に縮めた写し） |
| `f017_body_color.tga`（2048、服・手・靴） | `rocketbox/Female_Adult_14/f017_body_color.png`（512 に縮めた写し） |
| `f017_opacity_color.tga`（2048、髪の房とまつ毛の色と透け） | `rocketbox/Female_Adult_14/f017_opacity_color.png`（512 に縮めた写し） |
| `Female_Adult_08.fbx`（0.6 MB） | `rocketbox/Female_Adult_08/Female_Adult_08.fbx`。手を加えずに写した |
| `f008_head_color.tga`（2048） | `rocketbox/Female_Adult_08/f008_head_color.png`（512 に縮めた写し） |
| `f008_body_color.tga`（2048） | `rocketbox/Female_Adult_08/f008_body_color.png`（512 に縮めた写し） |
| `f008_opacity_color.tga`（2048） | `rocketbox/Female_Adult_08/f008_opacity_color.png`（512 に縮めた写し） |
| `Female_Adult_03.fbx`（0.8 MB） | `rocketbox/Female_Adult_03/Female_Adult_03.fbx`。手を加えずに写した |
| `f003_body_color.tga`（2048、服・腕と肩・手・靴） | `rocketbox/Female_Adult_03/f003_body_color.png`（512 に縮めた写し） |
| `f003_opacity_color.tga`（2048） | `rocketbox/Female_Adult_03/f003_opacity_color.png`（512 に縮めた写し） |
| `Female_Adult_02.fbx`（0.6 MB） | `rocketbox/Female_Adult_02/Female_Adult_02.fbx`。手を加えずに写した |
| `f002_body_color.tga`（2048） | `rocketbox/Female_Adult_02/f002_body_color.png`（512 に縮めた写し） |
| `f002_opacity_color.tga`（1024） | `rocketbox/Female_Adult_02/f002_opacity_color.png`（512 に縮めた写し） |
| `Female_Adult_11.fbx`（0.6 MB） | `rocketbox/Female_Adult_11/Female_Adult_11.fbx`。手を加えずに写した |
| `f011_body_color.tga`（2048） | `rocketbox/Female_Adult_11/f011_body_color.png`（512 に縮めた写し） |
| `f011_opacity_color.tga`（2048） | `rocketbox/Female_Adult_11/f011_opacity_color.png`（512 に縮めた写し） |
| `Female_Party_02.fbx`（0.7 MB） | `rocketbox/Female_Party_02/Female_Party_02.fbx`。手を加えずに写した |
| `f022_body_color.tga`（2048） | `rocketbox/Female_Party_02/f022_body_color.png`（512 に縮めた写し） |
| `f022_opacity_color.tga`（2048） | `rocketbox/Female_Party_02/f022_opacity_color.png`（512 に縮めた写し） |
| `Sports_Female_02.fbx`（0.6 MB） | `rocketbox/Sports_Female_02/Sports_Female_02.fbx`。手を加えずに写した |
| `f013_head_color.tga`（2048） | `rocketbox/Sports_Female_02/f013_head_color.png`（512 に縮めた写し） |
| `f013_body_color.tga`（2048） | `rocketbox/Sports_Female_02/f013_body_color.png`（512 に縮めた写し） |
| `f013_opacity_color.tga`（2048） | `rocketbox/Sports_Female_02/f013_opacity_color.png`（512 に縮めた写し） |
| `Female_Adult_10.fbx`（0.5 MB） | `rocketbox/Female_Adult_10/Female_Adult_10.fbx`。手を加えずに写した（片割れの候補に長衣の下半分とサンダルを借りる） |
| `f201_body_color.tga`（2048） | `rocketbox/Female_Adult_10/f201_body_color.png`（512 に縮めた写し） |
| `Female_Party_01.fbx`（0.7 MB） | `rocketbox/Female_Party_01/Female_Party_01.fbx`。手を加えずに写した（一覧の女大 18。片割れの候補に上半身を借りる） |
| `f010_body_color.tga`（2048） | `rocketbox/Female_Party_01/f010_body_color.png`（512 に縮めた写し） |
| `f010_opacity_color.tga`（2048） | `rocketbox/Female_Party_01/f010_opacity_color.png`（512 に縮めた写し） |

- 縮めた写しは `Assets/Editor/Rocketbox/RocketboxTextures.cs`（メニューの HalfAware/Rocketbox/Shrink the textures。人は `RocketboxPerson.cs` に並べてある）で、元の TGA から作り直せる。線形の光で 4×4 を平均し、透けのある絵は α で重みを付けた
- 法線と光沢のテクスチャ、付いてくる動き（3ds Max の形式で Unity では読めない）は落としていない
- 取り込みの設定は `Assets/Editor/Rocketbox/RocketboxImport.cs` が `Assets/Models/rocketbox/` の下にだけ掛ける。Rocketbox に同梱の `FixRocketboxMaxImport.cs` はプロジェクトの全部の取り込みに掛かり、Quaternius の模型を取り込むたびに例外を出すので入れていない

## 額の絵（自室の家具）

自室の家具（`Assets/Editor/BuildFurniture*.cs`）の額に入れる絵。どれも作者の没後 70 年を大きく過ぎたパブリックドメインの絵画で、元の画像は `unity/RawAssets/art/`（git に入れない）に置き、`tools/make-paintings.py` で長い辺 128 画素に縮めた物だけを `Assets/Textures/Furniture/Paintings/` に入れた。組み立ての道具が家具のアトラス（`FurnitureAtlas.png`）の右の半分へ写す。

| 絵 | 作者・年 | 所蔵 | 画像の出所 | Assets の写し |
|---|---|---|---|---|
| 『春』（Le Printemps） | ジャン＝フランソワ・ミレー、1868–73 | オルセー美術館 | オーナーが渡した画像（1090×850） | `MilletSpring.png`（128×100） |
| 『戦艦テメレール号』（The Fighting Temeraire） | J. M. W. ターナー、1839 | ナショナル・ギャラリー（ロンドン） | オーナーが渡した画像（2000×1413） | `TurnerTemeraire.png`（128×90） |
| 『開いた窓の前の静物（ラヴィニャン広場）』 | フアン・グリス、1915 | フィラデルフィア美術館 | Wikimedia Commons の幅 960 の縮小版（https://commons.wikimedia.org/wiki/File:Juan_Gris_(Jos%C3%A9_Victoriano_Gonz%C3%A1lez_P%C3%A9rez),_Spanish_-_Still_Life_before_an_Open_Window,_Place_Ravignan_-_Google_Art_Project.jpg 。PD-Art・CC-PD-Mark） | `GrisPlaceRavignan.png`（97×128） |
| 『陽光の中で踊る塵』（Støvkornenes dans i solstrålerne） | ヴィルヘルム・ハマスホイ、1900 | オードロップゴー美術館 | Wikimedia Commons の原寸（https://commons.wikimedia.org/wiki/File:Hammersh%C3%B8i_Dust_motes_dancing.jpg 。1609×1890、CC-PD-Mark） | `HammershoiDustMotes.png`（109×128） |

作者の没年は、ミレー 1875 年、ターナー 1851 年、グリス 1927 年、ハマスホイ 1916 年。絵の写真（平面の絵を正面から写した物）に新しい著作権は生じない扱い（PD-Art）で、Commons でもそう表示されている。

## CMU Graphics Lab Motion Capture Database（人の動き）

- 出典: mocap.cs.cmu.edu（Carnegie Mellon University Graphics Lab）
- 使った形: B. HahneによるBVH変換（cgspeed、2010年）。GitHubのShriinivas/cmubvhから取り、エディタの道具（`Assets/Editor/Rocketbox/BvhMotion.cs`）でRocketboxの人のHumanoidの.animに変換した。BVHはリポジトリに入れていない
- 入れた所: `Assets/Animation/Humanoid/Mocap/`
- 利用の条件（トップページ）: "This data is free for use in research projects. You may include this data in commercially-sold products, but you may not resell this data directly, even in converted form."
- FAQ: "The motion capture data may be copied, modified, or redistributed without permission."
- 謝辞（トップページが求める文）: "The data used in this project was obtained from mocap.cs.cmu.edu. The database was created with funding from NSF EIA-0196217."
- BVH変換の配布者の文（READMEFIRST.txt）: "CMU places no restrictions on the use of the original dataset, and I (Bruce) place no additional restrictions on the use of this particular BVH conversion."

使った動きの番号と範囲。`+`は前後をつないだ所、`×`は速さの倍率を表す。

| .anim | 内容 | CMUの番号と範囲 |
|---|---|---|
| `walk` | 歩き | 07_01の一周期（足の間とつま先の向きは加工） |
| `walkChild` | 子どもの歩き | `walk`と同じ範囲×1.15 |
| `walkB` | 歩き | 02_01の一周期（足の間とつま先の向きは加工） |
| `walkC` | 歩き | 07_02の一周期（足の間とつま先の向きは加工） |
| `walkSlow` | 遅い歩き | 08_04の一周期（足の間とつま先の向きは加工） |
| `walkSlowB` | 遅い歩き（腕の振りが小さい） | 07_04の一周期（足の間とつま先の向きは加工） |
| `walkFast` | 速い歩き | 39_01の一周期（足の間とつま先の向きは加工） |
| `walkFastB` | 速い歩き | 08_01の一周期（足の間とつま先の向きは加工） |
| `run` | 走り | 09_01の一周期 |
| `runChild` | 子どもの走り | `run`と同じ範囲×1.15 |
| `jog` | 軽い走り | 35_17（32〜121こま） |
| `runC` | 走り | 16_35（24〜121こま） |
| `runD` | 走り | 35_20（62〜151こま） |
| `dash` | 速い走り | 16_45（30〜114こま） |
| `nape_woman`・`nape_man` | 歩いて止まり、うなじを押さえて前へ折れる | 16_33（0〜1.55秒）+ 79_72（0.1〜2.5秒、×1.4） |
| `back_woman`・`back_man` | 歩いて止まり、うなじを押さえて後ろへ倒れる | 16_33（0〜1.55秒）+ 90_18（0.5〜1.9秒） |
| `shove` | 歩いていて突かれてよろけ、また歩く | 07_01（0.3〜1.6秒）+ 104_13（0.45〜1.4秒）+ 82_08（9.2〜10.5秒、×1.2） |
| `shove_man` | 歩いていて突かれてよろけ、また歩く（男の体へ移したもの） | 07_01（0.3〜1.6秒）+ 104_13（0.45〜1.4秒）+ 82_08（9.2〜10.5秒、×1.2） |
| `shoveRun` | 走っていて突かれてよろけ、また走る | 09_01（0〜1.4秒）+ 104_13（0.5〜1.4秒）+ 35_17（0.1〜1.2秒） |
| `kneel` | 倒れた人のそばに膝をついて手を伸ばし、立ち上がる | 23_03（0〜5.4秒、×1.2） |
| `pullup_a`・`pullup_b` | 腰を下ろした人の手を取って立たせる（二人） | 22_01と23_01（1.2〜5.4秒、×1.2） |
| `arm_a`・`arm_b` | 腕を取って連れて行く（二人） | 18_07と19_07 |
| `runpull_a`・`runpull_b` | 前の人が後ろの人の腕を引いて走る（二人、一周期） | 35_17（32〜121こま。bは左右を入れ替え） |
| `runhand_a`・`runhand_b` | 手をつないで走る（二人、一周期） | 09_01の一周期 |
| `apart_a`・`apart_b` | 向き合ってつないだ手が離れ、手を伸ばしたまま後ろへ下がる（二人） | 76_11（0.4〜2.6秒） |
| `duck` | しゃがんで頭をかばい、腰を上げる | 77_09（1.8〜3.6秒） |
| `trip` | 走っていてつまずき、うつぶせに倒れる | 09_01（0〜1.2秒）+ 90_16（3.5〜5秒、×0.7） |
| `crouchrun` | 頭をかばい、かがんで走る（一周期。腰・背・腕は加工） | 35_17（32〜121こま） |
| `lookrun` | 走って止まり、口と胸に手を当てて見回し、また走る（手は加工） | 16_57（0〜2秒）+ 77_01（4.8〜7.2秒）+ 143_03（2.2〜3.9秒） |
