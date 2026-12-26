using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 卓の西の高い生け垣（<c>TallHedge</c>）の、テラスの側の面と足元。
    ///
    /// 場面 10 のお茶の間は、椅子に掛けた片割れの後ろにこの面が長く映る。平らな緑の一枚に見えたので、
    /// 葉の塊の起伏と、垣に這うつる、煉瓦で縁取った細い花壇を加える。
    /// 高い垣と同じ朝の入れ物に置く。場面 6 の夕方の庭では点かない
    /// </summary>
    public static partial class BuildVillage
    {
        /// <summary>花壇の広がり。南は隅の鉢の手前、北は垣の折れる所まで。前は垣から 0.32 m で、卓を回る道（卓から 1.4 m）に掛からない</summary>
        const float HedgeBedSouth = 15.85f, HedgeBedNorth = 18.35f, HedgeBedDeep = 0.32f, HedgeBedHigh = 0.13f;

        static void HedgeFoot(Transform morning)
        {
            if (morning == null) return;
            var face = LowHedge[1].x + LowHedgeThick * 0.5f;
            var front = face + HedgeBedDeep;
            var b = new Banks();
            HedgeLumps(b.Leaf, face);

            // 縁の煉瓦。小口を立てて並べ、一つずつ高さと向きを揺らす
            var n = Mathf.RoundToInt((HedgeBedNorth - HedgeBedSouth) / 0.115f);
            for (var i = 0; i < n; i++)
            {
                var z = Mathf.Lerp(HedgeBedSouth, HedgeBedNorth, (i + 0.5f) / n);
                var high = HedgeBedHigh + 0.02f + Hash(811, i) * 0.025f;
                b.Brick.BoxOpenBottom(new Vector3(front, TerraceTop + high * 0.5f, z), new Vector3(0.07f, high, 0.10f), Quaternion.Euler(0f, (Hash(812, i) - 0.5f) * 8f, 0f));
            }
            foreach (var z in new[] { HedgeBedSouth, HedgeBedNorth })
                b.Brick.BoxOpenBottom(new Vector3((face + front) * 0.5f, TerraceTop + HedgeBedHigh * 0.55f, z), new Vector3(HedgeBedDeep, HedgeBedHigh * 1.1f, 0.07f), Quaternion.identity);
            var soil = TerraceTop + HedgeBedHigh;
            b.Soil.FaceY(soil, face - 0.05f, front, HedgeBedSouth, HedgeBedNorth, 1);

            var f = FloraBank();
            // 足元の草花。奥に中くらいの丈、手前に縁へこぼれる低い物。片割れの服が淡い水色なので、後ろは紫と黄緑と葉の色にする
            var low = new[] { Kind.Mantle, Kind.Geranium, Kind.Catmint, Kind.Sage, Kind.Geranium, Kind.Mantle, Kind.Lavender };
            for (var i = 0; i < low.Length; i++)
            {
                var z = Mathf.Lerp(HedgeBedSouth + 0.18f, HedgeBedNorth - 0.18f, i / (low.Length - 1f)) + (Hash(821, i) - 0.5f) * 0.10f;
                Clump(f, low[i], new Vector3(front - 0.13f, soil, z), 0.50f + Hash(822, i) * 0.12f, Hash(823, i) * 180f, Vector3.right * 0.18f);
            }
            var mid = new[] { Kind.EchPink, Kind.Aster, Kind.Filler, Kind.Aster, Kind.EchPink };
            for (var i = 0; i < mid.Length; i++)
            {
                var z = Mathf.Lerp(HedgeBedSouth + 0.25f, HedgeBedNorth - 0.30f, i / (mid.Length - 1f)) + (Hash(824, i) - 0.5f) * 0.14f;
                Clump(f, mid[i], new Vector3(face + 0.09f, soil, z), mid[i] == Kind.Filler ? 0.9f : 0.62f + Hash(825, i) * 0.14f, 70f + Hash(826, i) * 40f, Vector3.right * 0.06f);
            }
            // 垣に這うつる。片割れの顔の後ろ（z 16.9〜17.8）は空け、花と顔を重ねない。
            // 北のハニーサックルは低く留める。頭まで上げると、画の右上に出る人の名と日時の字に淡い花が重なって読みにくい
            f.CardLift = 0.8f;
            Vine(f, Kind.Clematis, new Vector3(face + 0.17f, soil, 16.35f), 1.62f, new Vector3(0f, 0f, -0.34f), Vector3.right, 831);
            Vine(f, Kind.Honeysuckle, new Vector3(face + 0.17f, soil, 18.34f), 1.06f, new Vector3(0f, 0f, -0.30f), Vector3.right, 833);
            // 頭の近くで横へ広がる枝。まっすぐ立つ柱に見せない。片割れの顔から離れる側へ伸ばす
            for (var i = 0; i < 4; i++)
                Flat(f, Kind.Clematis, new Vector3(face + 0.15f, soil + 0.72f + i * 0.17f, 16.12f - i * 0.17f), new Vector3(0f, 0f, -0.27f), Vector3.up * 0.50f);

            NoShadow(Emit(morning, "HedgeFootLeaf", b.Leaf, MeadowMat(false), false));
            NoShadow(Emit(morning, "HedgeFootBrick", b.Brick, Pictured("VillageBrick", "VillageBrick.png", new Color(1.30f, 1.20f, 1.08f), 0.06f), false));
            NoShadow(Emit(morning, "HedgeFootSoil", b.Soil, Paint("VillageSoil", new Color(0.20f, 0.15f, 0.10f), 0.02f), false));
            NoShadow(Emit(morning, "HedgeFootFlora", f, FloraMat(), false));
        }

        /// <summary>
        /// 垣の面から膨らむ葉の塊。一塊を三枚の札で作り、上の札ほど前へ出して明るくする。
        /// 塊の間は元の面が残るので、刈り込んだ垣の浅い起伏に見える
        /// </summary>
        static void HedgeLumps(Bank f, float face)
        {
            f.CardLift = 0.6f;
            var k = 0;
            for (var row = 0; row < 3; row++)
                for (var z = 15.2f + (row % 2) * 0.32f; z < 18.4f; z += 0.62f)
                {
                    k++;
                    if (Hash(840, k) < 0.3f) continue;   // 所々を空け、奥の元の面を窪みに見せる
                    var half = 0.30f + Hash(841, k) * 0.12f;
                    var foot = new Vector3(face + 0.02f, TerraceTop + 0.12f + row * 0.50f + (Hash(842, k) - 0.5f) * 0.16f, z + (Hash(843, k) - 0.5f) * 0.22f);
                    for (var c = 0; c < 3; c++)
                    {
                        var t = c / 2f;
                        // 下の札は奥で陰り、上の札は前へ出て日を受ける
                        f.RootFixed = new Vector2(0.15f + t * 0.45f, 0.45f + t * 0.55f);
                        WildCard(f, Wild.ThornFringe, foot + new Vector3(0.05f + 0.05f * t, 0.17f * c, (Hash(844, k * 3 + c) - 0.5f) * 0.12f),
                            Vector3.back * (half * (1f - 0.22f * t)), new Vector3(0.09f - 0.05f * t, 0.27f, 0f), Hash(845, k * 3 + c) > 0.5f);
                    }
                }
            // 垣の折れる所（テラスの北西の角）の縦の継ぎ目を覆う葉
            for (var i = 0; i < 6; i++)
            {
                f.RootFixed = new Vector2(0.4f, 0.75f + Hash(846, i) * 0.25f);
                WildCard(f, Wild.ThornFringe, new Vector3(face + 0.07f + Hash(847, i) * 0.03f, TerraceTop + 0.10f + i * 0.255f, 18.38f + (Hash(848, i) - 0.5f) * 0.10f),
                    Vector3.back * 0.30f, new Vector3(0.04f, 0.30f, 0f), i % 2 == 0);
            }
            f.RootFixed = null;
        }
    }
}
