using System;
using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// ルームミラーと扉の鏡に映る後ろの景色。いまの空と地面の色と、走った距離に合わせて後ろへ去る灯りをシェーダーへ渡す。
    ///
    /// カメラをもう一つ回して映すと、後ろの景色のぶんの描く回数が毎フレーム増える。
    /// 鏡は画面で 80 画素ほどの幅しか無いので、空・地面・道・座席の影・灯りだけを式で描く（HalfAware/RearGlass）
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class RearGlass : MonoBehaviour
    {
        /// <summary>帯の街灯</summary>
        [Serializable]
        public struct Lamps
        {
            [Tooltip("灯りの色。リニア。1 を越えてよい")] [ColorUsage(false, true)] public Color hue;
            [Tooltip("街灯の間隔。m")] public float step;
            [Tooltip("道の真ん中からの距離。m")] public float side;
            [Tooltip("目からの高さ。m")] public float high;
            [Tooltip("路面に映る筋の濃さ")] public float wet;
            [Tooltip("道の脇の看板の明るさ。0 で、看板も建物の影も無い")] public float signs;
            [Tooltip("道の脇の地面の色。a は、空の色から寄せた色と置き替える割合")] public Color ground;
            [Tooltip("道の色。a は、脇の地面から寄せた灰色と置き替える割合")] public Color road;
            [Tooltip("道に覆いかぶさる木立の色。a 0 で、木立は無い")] public Color trees;
            [Tooltip("白線の濃さ。0 で引かない")] public float paint;
            [Tooltip("破線の位置。車の芯から右へ m")] public float lane;
            [Tooltip("道の左の端の実線の位置。車の芯から右へ m")] public float edge;
        }

        /// <summary>看板の間隔と、道の真ん中からの距離。m</summary>
        const float SignStep = 12f, SignSide = 8f;
        /// <summary>看板の色と形の並びが一回りする数。シェーダーと揃える</summary>
        const float SignTurn = 8f;

        [Tooltip("帯ごとの街灯。DriveWorld の沿道の並びと同じ。無い帯は灯りを映さない")]
        [SerializeField] Lamps[] bands = new Lamps[0];

        static readonly int Sky = Shader.PropertyToID("_Sky");
        static readonly int Ground = Shader.PropertyToID("_Ground");
        static readonly int Road = Shader.PropertyToID("_Road");
        static readonly int Trees = Shader.PropertyToID("_Trees");
        static readonly int Lines = Shader.PropertyToID("_Lines");
        static readonly int Hue = Shader.PropertyToID("_Hue");
        static readonly int Row = Shader.PropertyToID("_Row");
        static readonly int Signs = Shader.PropertyToID("_Signs");

        MaterialPropertyBlock paint;
        Renderer face;
        DriveWorld world;

        void OnEnable()
        {
            face = GetComponent<Renderer>();
            world = GetComponentInParent<DriveWorld>();
            paint = new MaterialPropertyBlock();
        }

        void LateUpdate()
        {
            var band = world != null ? world.Band : -1;
            var lamps = band >= 0 && band < bands.Length ? bands[band] : default(Lamps);
            var travelled = world != null ? world.Travelled : 0f;
            var step = Mathf.Max(lamps.step, 1f);
            face.GetPropertyBlock(paint);
            // 色はリニアで渡す
            paint.SetVector(Sky, RenderSettings.fogColor.linear);
            var ground = Color.Lerp(RenderSettings.fogColor, RenderSettings.ambientGroundColor, 0.6f);
            paint.SetVector(Ground, Color.Lerp(ground, lamps.ground, lamps.ground.a).linear);
            paint.SetVector(Road, lamps.road.linear);
            paint.SetVector(Trees, lamps.trees.linear);
            // ガレージ（帯の番号が -1）では濃さが 0 で、線を引かない
            paint.SetVector(Lines, new Vector4(lamps.paint, lamps.lane, lamps.edge, 0f));
            paint.SetVector(Hue, (Vector4)lamps.hue);
            // 割った余りだけを渡す。走った距離のままだと、長く走った後に桁が足りず灯りが震える
            paint.SetVector(Row, new Vector4(Mathf.Repeat(travelled, step), step, lamps.side, lamps.high));
            paint.SetFloat("_Wet", lamps.wet);
            paint.SetVector(Signs, new Vector4(Mathf.Repeat(travelled, SignStep * SignTurn), SignStep, SignSide, lamps.signs));
            face.SetPropertyBlock(paint);
        }
    }
}
