using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// エンディングの運転席の主人公。ハンドルを握って座った形（<see cref="SeatedPose"/>）を当て、走っている間はハンドルを道に合わせて小さく動かす。
    /// 動き方は場面8の自動で走る帯と同じ（<see cref="DriveDirector.AutoWheel"/>）。握った両手は <see cref="WheelHands"/> が輪に付けて動かす。
    ///
    /// 段取りの <see cref="EndingDirector"/> は体もハンドルも知らない。体に付けたこの部品が、走った距離（<see cref="DriveWorld.Travelled"/>）を読んで回す。
    /// WheelHands はシーンのファイルには入れず、場面8と同じく再生中にここで付ける
    /// </summary>
    [DefaultExecutionOrder(21)]
    public sealed class EndingDriver : MonoBehaviour
    {
        [Tooltip("主人公の座った形。組み立てがハンドルを握った形を書く")]
        [SerializeField] SeatedPose pose;
        [Tooltip("車のハンドル")]
        [SerializeField] Transform wheel;
        [Tooltip("走りと、走った距離を読む所")]
        [SerializeField] DriveWorld world;
        [Tooltip("ハンドルが自分で動く幅。度。場面8と同じ")]
        [SerializeField] float drift = 2.5f;
        [Tooltip("ハンドルが動く速さ。走った1mあたり。場面8と同じ")]
        [SerializeField] float driftRate = 0.045f;

        WheelHands hands;

        void Awake()
        {
            if (pose == null) return;
            pose.Seated = true;
            pose.UseAlternate = true;
        }

        void Start()
        {
            hands = WheelHands.On(pose, wheel);
        }

        void Update()
        {
            if (hands != null) hands.Angle = Steer(world != null && world.Rolling, world != null ? world.Travelled : 0f, drift, driftRate);
        }

        /// <summary>ハンドルを回す角。度。正が右。走っていなければ0、走っていれば走った距離 travelled から決める</summary>
        public static float Steer(bool rolling, float travelled, float drift, float rate)
        {
            return rolling ? DriveDirector.AutoWheel(travelled, drift, rate) : 0f;
        }
    }
}
