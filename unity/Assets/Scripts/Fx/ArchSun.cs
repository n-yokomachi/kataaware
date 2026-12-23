using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 庭のアーチの葉の屋根を抜けた日を、内側の花と葉にも当てる。
    ///
    /// 道の斑は影つきの灯り（ArchDapple）が落とすが、葉の札のシェーダー（HalfAware/Foliage）は灯りを受けない。
    /// 灯りの位置と色とアーチの箱を渡し、シェーダーが道の斑と同じ抜けの式で日の当たる所を求める。
    /// 灯りに付けておき、時刻の切り替えで灯りが入れ替わると値も入れ替わる。エディタの絵にも出す
    /// </summary>
    [ExecuteAlways]
    public sealed class ArchSun : MonoBehaviour
    {
        static readonly int At = Shader.PropertyToID("_HaArchAt");
        static readonly int Hue = Shader.PropertyToID("_HaArchHue");
        static readonly int Box = Shader.PropertyToID("_HaArchBox");

        [Tooltip("アーチの中の箱の真ん中。世界の座標")]
        [SerializeField] Vector3 centre;
        [Tooltip("箱の向き。度")]
        [SerializeField] float yaw;
        [Tooltip("箱の幅・高さ・長さ。m")]
        [SerializeField] Vector3 size = new Vector3(2.1f, 3.2f, 5.7f);
        [Tooltip("日の色")]
        [SerializeField] Color hue = Color.white;
        [Tooltip("強さ。灯りの強さと同じ単位")]
        [SerializeField] float power = 100f;

        static ArchSun owner;

        void OnEnable()
        {
            owner = this;
            var at = transform.position;
            Shader.SetGlobalVector(At, new Vector4(at.x, at.y, at.z, 1f));
            var c = hue.linear * power;
            Shader.SetGlobalVector(Hue, new Vector4(c.r, c.g, c.b, 1f));
            Shader.SetGlobalMatrix(Box, Matrix4x4.TRS(centre, Quaternion.Euler(0f, yaw, 0f), size * 0.5f).inverse);
        }

        void OnDisable()
        {
            if (owner != this) return;
            owner = null;
            Shader.SetGlobalVector(At, Vector4.zero);
        }
    }
}
