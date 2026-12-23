using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 雲の影。日の光に雲の形の絵（Light の Cookie）を掛け、影を風と走りに合わせて流す。
    ///
    /// 広い景色の帯では、日がどこにも同じ強さで当たり、丘も畑も一枚の色に見えていた。
    /// 雲の影が丘を渡り、車がその中へ入ると計器盤と膝の日も一緒に陰って、抜けると戻る。
    ///
    /// 影の絵は日の向きに投げるので、日の物の置き場を動かせば影が流れる（日の光そのものは置き場に依らない）。
    /// 道は車の方へ流れるので、走った距離のぶんだけ手前へ送ると、影が地面に貼り付く。その上に風のぶんを足す。
    ///
    /// 雲の無い帯でも絵は外さず、白い絵に替える。外すとシェーダーの組が替わり、帯の替わり目で画面が止まる
    /// </summary>
    [DefaultExecutionOrder(-10)]
    public sealed class CloudShade : MonoBehaviour
    {
        [SerializeField] DriveWorld world;
        [Tooltip("雲の影の絵。白が日なた")]
        [SerializeField] Texture2D shade;
        [Tooltip("絵 1 枚ぶんの大きさ。m。帯と同じ並びで、0 なら雲の影を落とさない")]
        [SerializeField] float[] spans = new float[0];
        [Tooltip("影が風で流れる速さ。m/s（x と z）")]
        [SerializeField] Vector2 wind = new Vector2(-3.5f, -2f);

        Light sun;
        UnityEngine.Rendering.Universal.UniversalAdditionalLightData extra;
        float blown;
        int band = -2;

        void OnEnable()
        {
            sun = GetComponent<Light>();
            extra = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            band = -2;
            Shine();
        }

        void Update()
        {
            blown += Time.deltaTime;
            Shine();
        }

        /// <summary>今の帯と走った距離の影を当てる。エディタで撮る時にも呼ぶ</summary>
        public void Shine()
        {
            if (sun == null) sun = GetComponent<Light>();
            if (extra == null) extra = GetComponent<UnityEngine.Rendering.Universal.UniversalAdditionalLightData>();
            if (sun == null || world == null) return;
            if (band != world.Band)
            {
                band = world.Band;
                var span = band >= 0 && band < spans.Length ? spans[band] : 0f;
                sun.cookie = span > 0f && shade != null ? shade : Texture2D.whiteTexture;
                if (extra != null) extra.lightCookieSize = Vector2.one * Mathf.Max(span, 1f);
            }
            transform.position = Place(wind, blown, world.Travelled);
        }

        /// <summary>日の物の置き場。風に吹かれた秒 blown と、走った距離 travelled から</summary>
        public static Vector3 Place(Vector2 wind, float blown, float travelled)
        {
            return new Vector3(wind.x * blown, 8f, wind.y * blown - travelled);
        }
    }
}
