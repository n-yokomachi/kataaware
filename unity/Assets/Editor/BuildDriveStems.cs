using UnityEditor;
using UnityEngine;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 朝の道の路肩に、麦より背の高い野の草を株で置く。
    ///
    /// 麦（0.72〜1.18 m）は窓の下枠（1.32 m）より低く、車が路肩へ出ても戸のすぐ外を通る物が運転席から見えなかった。
    /// 窓から見える高さの草がまばらに立つと、道の真ん中では離れて流れ、路肩へ出た時だけ窓のすぐ脇をかすめる。
    /// 草は八月の農道の物にする。種を付けた背の高い草、花の散りかけたヤナギラン、枯れ色のシャク、ギシギシ、アザミ。
    ///
    /// 絵は村の野の草（VillageMeadow.png）を借り、シェーダーは麦と同じ HalfAware/Wheat で塗る。
    /// 村の草のシェーダー（HalfAware/Foliage）は揺れの位相を世界の座標から取るので、流れてくる区切りに載せると細かく震える
    /// </summary>
    public static partial class BuildDrive
    {
        public const string StemName = "Stems";

        /// <summary>
        /// 草の先が、風で振れてもここより道の側へ来ない距離。m。路肩のいちばん奥（車の芯が 1.83）で、窓の硝子が 0.96、
        /// 車体の傾き（2.2 度）で草が寄る分が 0.06。ドアミラー（1.12）にはわずかに触れる。窓の中へは入らない
        /// </summary>
        public const float StemClear = 2.90f;
        /// <summary>草の先の振れ幅。m。麦（<see cref="WheatWind.Amp"/>）より小さく取り、背の高さで揺れて見せる</summary>
        const float StemAmp = 0.085f;
        /// <summary>重みが 1 に届く高さ。m。いちばん背の高い株と揃える</summary>
        const float StemHigh = 1.95f;
        /// <summary>根から up の高さの草が横へ振れうる最大。m。根元は動かず、先ほど大きい。見直し（CheckDrive）も読む</summary>
        public static float StemReach(float up)
        {
            var w = Mathf.Clamp01(up / StemHigh);
            return StemAmp * (1f + WheatWind.Flutter) * (1f + WheatWind.Gust) * w * w;
        }

        /// <summary>区切りの並びの種類。三種を順に使い、同じ並びが 60 m 戻って来ないようにする</summary>
        const int StemKinds = 3;

        /// <summary>株の真ん中の z（区切りの中）と、左右。片側 6〜10 m に 1 株ほど。左右は揃えない</summary>
        static readonly Vector2[][] StemSpots =
        {
            new[] { new Vector2(2.6f, 1f), new Vector2(11.8f, 1f), new Vector2(18.2f, 1f), new Vector2(6.4f, -1f), new Vector2(14.9f, -1f) },
            new[] { new Vector2(5.1f, 1f), new Vector2(13.9f, 1f), new Vector2(1.9f, -1f), new Vector2(9.3f, -1f), new Vector2(17.6f, -1f) },
            new[] { new Vector2(1.2f, 1f), new Vector2(8.6f, 1f), new Vector2(15.4f, 1f), new Vector2(4.8f, -1f), new Vector2(12.7f, -1f) },
        };

        static void Stems(Transform[] slices)
        {
            var mat = StemMat();
            for (var i = 0; i < slices.Length; i++)
            {
                var kind = i % StemKinds;
                var mesh = Shape(StemName + kind, 1f, b => StemClumps(b, kind));
                Piece(slices[i], StemName, mesh, mat).GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        static void StemClumps(Bank b, int kind)
        {
            var rnd = new System.Random(8161 + kind * 37);
            System.Func<float, float, float> f = (lo, hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            b.Rooted = true;
            b.CardLift = WheatLift;
            var spots = StemSpots[kind];
            for (var k = 0; k < spots.Length; k++)
            {
                var side = spots[k].y;
                var z = spots[k].x;
                // 株の芯に背の高い草を二つか三つ。株ごとに主な種類を替える
                var main = (kind * 2 + k) % 5;
                var tall = main == 1 ? (kind == 0 ? BuildVillage.Wild.Willowherb : BuildVillage.Wild.Meadowsweet)
                    : main == 2 ? BuildVillage.Wild.Parsley : BuildVillage.Wild.GrassTall;
                // 花は一本だけで、桃色のヤナギランは三つの並びのうち一つにだけ置く。束ねると麦の中で桃色の塊が立つ。
                // 株は道に沿って長く散らす。一か所へ寄せると、前から見て丸く刈った低木が並んで見える
                var n = 2 + rnd.Next(2);
                var apart = f(0.32f, 0.62f);
                for (var i = 0; i < n; i++)
                    Stalk(b, i > 0 && main == 1 ? BuildVillage.Wild.GrassTall : tall, side, z + (i - (n - 1) * 0.5f) * apart + f(-0.1f, 0.1f), i == 0 ? f(1.66f, 1.92f) : f(1.40f, 1.80f), f(0f, 0.12f), f(0f, 1f));
                // 間に穂の草。株の輪郭を毛羽立たせる
                Stalk(b, BuildVillage.Wild.GrassTall, side, z + f(-0.25f, 0.25f), f(1.45f, 1.70f), f(0.05f, 0.22f), f(0f, 1f));
                // ギシギシは実物の背が 1.4 m ほどまでなので、草の間に一本だけ混ぜる
                if (main == 4) Stalk(b, BuildVillage.Wild.Dock, side, z + f(-0.2f, 0.2f), f(1.34f, 1.42f), f(0f, 0.08f), f(0f, 1f));
                if (rnd.Next(2) == 0) Stalk(b, BuildVillage.Wild.Thistle, side, z + f(0.35f, 0.55f), f(1.20f, 1.42f), f(0f, 0.2f), f(0f, 1f));
            }
            // 麦の縁に沿う、麦と同じほどの背の草。株の間を途切れさせず、背の高い株が植えた木のように離れて立つのを防ぐ
            foreach (var side in new[] { 1f, -1f })
                for (var z = f(0.2f, 0.8f); z < TileLength; z += f(0.7f, 1.9f))
                    Stalk(b, rnd.Next(3) == 0 ? BuildVillage.Wild.GrassTall : BuildVillage.Wild.GrassSeed, side, z, f(0.55f, 1.15f), f(0f, 0.30f), f(0f, 1f));
        }

        /// <summary>
        /// 一本ぶんの札を二枚、交差させて立てる。back は道から退く余り。
        /// 根の位置は、札の端と風の振れを足しても <see cref="StemClear"/> より道へ寄らないように、札の形から決める
        /// </summary>
        static void Stalk(Bank b, BuildVillage.Wild kind, float side, float z, float high, float back, float turn)
        {
            Vector2 min, max;
            BuildVillage.WildUv(kind, out min, out max);
            var half = high * BuildVillage.WildShape(kind) * 0.5f;
            // 背の高い細い草は幅を絵の比のまま、横に広い草は株が道へ張り出さない幅へ詰める
            half = Mathf.Min(half, 0.42f);
            // 一枚は道に沿わせて窓から正面に見せ、もう一枚は斜めに振って前から見せる
            var a0 = Mathf.Lerp(74f, 104f, turn) * Mathf.Deg2Rad;
            var a1 = a0 + Mathf.Lerp(48f, 62f, turn) * Mathf.Deg2Rad;
            var wide = half * Mathf.Max(Mathf.Abs(Mathf.Cos(a0)), Mathf.Abs(Mathf.Cos(a1)));
            var from = StemClear + StemReach(high) + wide + back;
            b.RootY = EarthY;
            b.RootHigh = high;
            foreach (var a in new[] { a0, a1 })
                b.AtlasCard(new Vector3(Lane(from * side), EarthY - 0.03f, z), new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * half,
                    Vector3.up * (high + 0.03f), min, max);
        }

        /// <summary>
        /// 草のマテリアル。麦と同じシェーダーで、色は絵が持つ。
        /// 根元色と穂先色は 0.5 を基準にした掛け率で、朝の麦の中に置いて浮かないよう緑を枯れ色へ寄せる。
        /// 麦より暗く取り、逆光の透けも弱める。右の畑は逆光で、麦と同じだけ光らせると草が麦に紛れ、花は蛍光の桃色になる
        /// </summary>
        static Material StemMat()
        {
            var m = Crop("Stems", "Village/VillageMeadow", true, new Color(0.56f, 0.54f, 0.42f), new Color(0.76f, 0.71f, 0.52f), 0.20f, 0.35f);
            if (!m.HasProperty("_DetailDeep")) return m;
            m.SetFloat("_Cutoff", 0.50f);
            // 絵の色をそのまま出す。麦のように遠くで均すと草の色が消える
            m.SetFloat("_DetailDeep", 1f);
            m.SetFloat("_DetailFade", 0f);
            // 札は升を一つ貼るので、uv の縦で根元を埋める仕組みは使えない
            m.SetFloat("_FarFill", 0f);
            m.SetFloat("_FarCropGain", 1f);
            m.SetFloat("_SwayAmp", StemAmp);
            m.SetFloat("_SwayHigh", StemHigh);
            m.SetFloat("_ShadeDeep", 0.10f);
            m.SetFloat("_Through", 0.25f);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
