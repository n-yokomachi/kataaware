using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 遠い丘と一本の木（<see cref="FarTree"/>）を、車の向きが変わった分だけ目のまわりに回す。
    ///
    /// 走る道は車を止めたまま道のほうを動かして見せる。曲がりでは道と畑が横へ歪むだけなので（<see cref="DriveWorld.Bend"/>）、
    /// 遠くの物まで止まっていると、道はうねっても車が向きを変えたようには見えない。
    /// 右へ30度曲がったら、遠くの物は左へ30度流れる。
    ///
    /// 空と日は回さない。日の向きで畑と客室の光を決めているので、回すと影が車の向きに付いて動く
    /// </summary>
    [DefaultExecutionOrder(-19)]
    public sealed class FarLand : MonoBehaviour
    {
        DriveWorld world;

        void OnEnable()
        {
            world = GetComponentInParent<DriveWorld>();
            if (world == null) world = FindAnyObjectByType<DriveWorld>();
            if (world == null) { Debug.LogWarning("FarLand: DriveWorld が見つからない。遠い丘は回らない", this); return; }
            Turn(world);
        }

        void Update()
        {
            if (world != null) Turn(world);
        }

        /// <summary>車の向きに合わせて回す。再生せずに絵を撮る時は外から呼ぶ</summary>
        public void Turn(DriveWorld by)
        {
            transform.localRotation = Quaternion.Euler(0f, -Faced(by), 0f);
        }

        /// <summary>帯の走り出しから車の向きが変わった角。度。右が正。道の曲がりと、道に対する車の向きを合わせる</summary>
        public static float Faced(DriveWorld by)
        {
            return by.Heading + (by.Bend != null ? by.Bend.Heading(by.Travelled) : 0f);
        }
    }
}
