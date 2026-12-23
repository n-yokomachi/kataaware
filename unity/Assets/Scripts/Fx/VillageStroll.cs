using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 朝の村で、主人公の先を犬と歩いていく人（場面 9）。主人公が車を離れたら歩き出し、道の先で脇道へ折れ、見えない所で消える。
    ///
    /// - 話しかけられる距離にしない。主人公が <see cref="keep"/> m より近づいたら足を速める
    /// - 足の運びは <see cref="PersonMotion"/> が根の進みから決める。犬は歩きの四こまを、進んだ距離で差し替える
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class VillageStroll : MonoBehaviour
    {
        [Tooltip("道筋。親のローカル。尻まで着いたら消える")]
        [SerializeField] Vector3[] points = new Vector3[0];
        [Tooltip("ふだんの速さ。m/s")]
        [SerializeField] float speed = 1.25f;
        [Tooltip("主人公に近づかれた時の速さ。m/s")]
        [SerializeField] float brisk = 2.4f;
        [Tooltip("主人公がこの距離の内に入ったら歩き出す。m")]
        [SerializeField] float wake = 20.4f;
        [Tooltip("空けておく距離。これより近いと速める。m")]
        [SerializeField] float keep = 18f;
        [Tooltip("主人公の体。空なら PlayerController を拾う")]
        [SerializeField] Transform player;

        [Header("犬")]
        [SerializeField] MeshFilter dog;
        [Tooltip("頭が立った形、続けて歩きの四こま")]
        [SerializeField] Mesh[] gait = new Mesh[0];
        [Tooltip("人より先を歩く距離（x は右、y は前）。m")]
        [SerializeField] Vector2 lead = new Vector2(-0.75f, 0.9f);

        /// <summary>歩きの一こまで進む距離。m</summary>
        const float DogStep = 0.17f;

        float along;
        float total;
        bool going;

        public float Along { get { return along; } }
        public bool Going { get { return going; } }

        // ---- 決まり（試験から呼ぶ） ------------------------------------------------

        /// <summary>道筋の頭から s m の所と、そこの向き。尻を越えたら尻</summary>
        public static Vector3 At(Vector3[] path, float s, out Vector3 heading)
        {
            heading = Vector3.forward;
            if (path.Length == 0) return Vector3.zero;
            s = Mathf.Max(0f, s);
            for (var i = 1; i < path.Length; i++)
            {
                var d = path[i] - path[i - 1];
                var len = d.magnitude;
                if (len < 1e-4f) continue;
                heading = d / len;
                if (s <= len) return path[i - 1] + heading * s;
                s -= len;
            }
            return path[path.Length - 1];
        }

        /// <summary>主人公までの距離で決める速さ。keep より近いほど brisk へ寄せ、6 m 縮まった所で brisk になる</summary>
        public static float Pace(float distance, float keep, float speed, float brisk)
        {
            return Mathf.Lerp(speed, brisk, Mathf.Clamp01((keep - distance) / 6f));
        }

        // ---- 流れ -----------------------------------------------------------------

        void Awake()
        {
            if (player == null)
            {
                var p = FindFirstObjectByType<PlayerController>();
                if (p != null) player = p.transform;
            }
            total = CrowdWalk.Length(points);
            Place();
        }

        void Update()
        {
            if (player == null || points.Length < 2) return;
            var d = player.position - transform.position;
            d.y = 0f;
            var distance = d.magnitude;
            if (!going)
            {
                if (distance > wake) return;
                going = true;
            }
            along += Pace(distance, keep, speed, brisk) * Time.deltaTime;
            if (along >= total)
            {
                gameObject.SetActive(false);
                return;
            }
            Place();
        }

        void Place()
        {
            Vector3 heading;
            transform.localPosition = At(points, along, out heading);
            transform.localRotation = Quaternion.LookRotation(heading, Vector3.up);
            if (dog == null || gait.Length < 2) return;
            // 犬は人の先を行く。右へ左へ少し振れる
            Vector3 way;
            var spot = At(points, along + lead.y, out way);
            var side = Vector3.Cross(Vector3.up, way);
            var sway = Mathf.Sin(along * 0.55f) * 0.22f;
            dog.transform.position = transform.parent != null
                ? transform.parent.TransformPoint(spot + side * (lead.x + sway)) : spot + side * (lead.x + sway);
            dog.transform.localRotation = Quaternion.Inverse(transform.localRotation) * Quaternion.LookRotation(way, Vector3.up)
                * Quaternion.Euler(0f, Mathf.Cos(along * 0.55f) * 7f, 0f);
            dog.sharedMesh = going ? gait[1 + (int)(along / DogStep) % (gait.Length - 1)] : gait[0];
        }
    }
}
