using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の最後の帯（朝靄の未舗装路）の光。
    ///
    /// 朝の光は四つで作る。
    ///
    ///   - 日の方の靄（HalfAware/SunHaze）。空の内側の筒に、日の円と、日の方ほど明るい靄を描く
    ///   - 車内の日の筋と埃（<see cref="SunAirKit"/>）。右の窓から入る日を見せる
    ///   - 畑に溜まる薄い靄の帯。区切りの子なので道と一緒に流れる
    ///   - 道の際の麦が落とす影（HalfAware/WheatShade）
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>
        /// 日の方の靄が光る色。リニア。空の筒と、麦と畑の地の霧が同じ値を使う。
        /// w は後ろの空気の色を覆い隠す割合で、日の真ん前では靄の色の半分がこの光に替わる。
        /// 覆わずに加えるだけだったときは、青い空に橙が乗って、日のまわりが藤色になった
        /// </summary>
        static readonly Vector4 MorningGlow = new Vector4(0.64f, 0.46f, 0.20f, 0.5f);

        /// <summary>空の筒の半径。m。いちばん遠い畑の端（150 m）と一本木より外、カメラの奥（1000 m）より内</summary>
        const float HazeRadius = 420f;

        /// <summary>空の筒と車内の筋を、帯の空の入れ物（Sky/BandN）へ入れる。帯と一緒に出し入れされる</summary>
        static void MorningLight(Transform band)
        {
            const int steps = 32;
            var bank = new Bank { Texel = 1f };
            for (var i = 0; i < steps; i++)
            {
                var a = i * Mathf.PI * 2f / steps;
                var b = (i + 1) * Mathf.PI * 2f / steps;
                var from = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * HazeRadius;
                var to = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b)) * HazeRadius;
                bank.Patch(from + Vector3.up * 330f, to + Vector3.up * 330f, to + Vector3.down * 12f, from + Vector3.down * 12f,
                    Vector2.up, Vector2.one, Vector2.right, Vector2.zero);
            }
            var go = bank.Emit(band, "SunHaze", SunHazeMat(), false, Generated);
            if (go != null) go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // 客室。前は風防、後ろは荷室の手前まで。低い日が右の窓から左の内張りまで横切る。
            // 目が筋の中にあるので、濃いと窓の外までひと続きに灰色に霞み、家の影を抜けるたびに画面全体が明滅する
            SunAirKit.Place(band, "CabinAir", new Vector3(0f, 1.32f, -0.15f), Quaternion.identity, new Vector3(1.70f, 1.05f, 1.75f), new SunAirKit.Look
            {
                tint = Color.white, density = 0.016f, forward = 0.45f, edge = 0.12f, motes = 90, gain = 0.7f, dot = 0.0011f,
            });
        }

        static Material SunHazeMat()
        {
            var m = Fresh("SunHaze", "HalfAware/SunHaze");
            m.SetVector("_SunHaze", MorningGlow);
            m.SetVector("_Core", new Vector4(0.70f, 0.54f, 0.28f, 0f));
            m.SetVector("_Disc", new Vector4(2.6f, 2.1f, 1.35f, 0f));
            m.SetFloat("_Size", 1.1f);
            // 雲（2950）の後。雲も靄の光の中にある
            m.renderQueue = 2960;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>
        /// 畑の窪みに溜まる靄の帯。道と平行に近い横長の札を、遠さを変えて重ねる。
        ///
        /// 麦のシェーダーの靄は高さと距離だけで決まるので、一様な層になる。
        /// 形のある薄い帯が道の速さで流れると、靄が畑に掛かって見える
        /// </summary>
        static void Vapour(Transform slice, int index)
        {
            var rnd = new System.Random(7100 + index);
            var mesh = Shape("Vapour" + index, 1f, b =>
            {
                for (var k = 0; k < 4; k++)
                {
                    var side = k % 2 == 0 ? -1f : 1f;
                    var from = Mathf.Lerp(13f, 62f, (k + (float)rnd.NextDouble()) / 4f);
                    var at = (float)rnd.NextDouble() * TileLength;
                    var half = Mathf.Lerp(8f, 15f, (float)rnd.NextDouble());
                    var high = Mathf.Lerp(1.5f, 2.9f, (float)rnd.NextDouble());
                    var turn = ((float)rnd.NextDouble() - 0.5f) * 0.7f;
                    var along = new Vector3(Mathf.Sin(turn), 0f, Mathf.Cos(turn)) * half;
                    var foot = new Vector3(Lane(from * side), FieldY + Land(from, at) + 0.25f, at);
                    var up = Vector3.up * high;
                    b.Patch(foot - along + up, foot + along + up, foot + along, foot - along,
                        Vector2.up, Vector2.one, Vector2.right, Vector2.zero);
                }
            });
            Piece(slice, "Vapour", mesh, VapourMat()).GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
        }

        static Material VapourMat()
        {
            var m = Fresh("Vapour", "HalfAware/RoadGlow");
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/Ending/EndingMist.png");
            if (tex == null) Debug.LogWarning("靄の絵が無い: Assets/Textures/Ending/EndingMist.png");
            m.SetTexture("_BaseMap", tex);
            m.SetColor("_BaseColor", new Color(0.125f, 0.104f, 0.068f, 1f));
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>道の際の麦の影だけのマテリアル。揺れと絵は麦と同じ</summary>
        static Material WheatShadeMat(Material wheat)
        {
            var m = Fresh("WheatShade", "HalfAware/WheatShade");
            m.CopyPropertiesFromMaterial(wheat);
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
