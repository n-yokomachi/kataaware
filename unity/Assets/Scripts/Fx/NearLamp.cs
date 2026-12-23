using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 近くに居るときだけ点く影つきの灯り。遠くでは見えない光のために、毎フレーム影の絵を描かない。
    /// 点くのと消えるのが見えないよう、far から near までの間で強さを 0 から上げる
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class NearLamp : MonoBehaviour
    {
        [Tooltip("真ん中（世界の座標）")]
        [SerializeField] Vector3 centre;
        [Tooltip("この距離より近ければいちばん強い。m")]
        [SerializeField] float near = 9f;
        [Tooltip("この距離より遠ければ消す。m")]
        [SerializeField] float far = 15f;
        [Tooltip("いちばん強いとき")]
        [SerializeField] float power = 100f;

        Light lamp;
        Transform eye;

        void OnEnable()
        {
            lamp = GetComponent<Light>();
        }

        void LateUpdate()
        {
            if (eye == null)
            {
                if (Camera.main == null) return;
                eye = Camera.main.transform;
            }
            var k = Mathf.InverseLerp(far, near, Vector3.Distance(eye.position, centre));
            lamp.enabled = k > 0f;
            lamp.intensity = power * Mathf.SmoothStep(0f, 1f, k);
        }
    }
}
