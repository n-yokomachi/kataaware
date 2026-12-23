using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HalfAware
{
    /// <summary>
    /// 日の影を描く距離と段の数を、場面ごとに替える。
    ///
    /// 設定（PC_RPAsset）は 50 m を四段で描く。部屋の中や夜の車では 15 m より先に影を受ける物が無いのに、
    /// 同じ物を四回ずつ影の絵へ描いていて、描く回数とポリゴン数の半分近くを使っていた。
    /// 短い距離を一段で描けば、回数が四分の一になり、影の絵の一画素も細かくなる。
    ///
    /// 設定のアセットそのものを書き換えるので、場面を抜けるときに必ず戻す
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public sealed class ShadowReach : MonoBehaviour
    {
        [Tooltip("影を描く距離。m")]
        [SerializeField] float metres = 50f;
        [Tooltip("段の数。1〜4")]
        [SerializeField, Range(1, 4)] int steps = 4;

        static ShadowReach owner;

        UniversalRenderPipelineAsset asset;
        float keptMetres;
        int keptSteps;

        void OnEnable()
        {
            asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset == null) return;
            keptMetres = asset.shadowDistance;
            keptSteps = asset.shadowCascadeCount;
            owner = this;
            Put(metres, steps);
        }

        void OnDisable()
        {
            if (asset == null) return;
            asset.shadowDistance = keptMetres;
            asset.shadowCascadeCount = keptSteps;
            asset = null;
            if (owner == this) owner = null;
        }

        /// <summary>
        /// 場面の途中で替える（場所や時間帯が切り替わるとき）。far が 0 以下なら場面の値へ戻す。
        /// 場面にこの部品が無ければ何もしない。エディタで組み立てや撮影をしている間も何もしない
        /// </summary>
        public static void Use(float far, int count = 1)
        {
            if (owner == null) return;
            if (far <= 0f) owner.Put(owner.metres, owner.steps);
            else owner.Put(far, count);
        }

        void Put(float far, int count)
        {
            if (asset == null) return;
            asset.shadowDistance = far;
            asset.shadowCascadeCount = Mathf.Clamp(count, 1, 4);
        }
    }
}
