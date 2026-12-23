using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 自室の光（場面 1・3・5・7）。
    ///
    /// <list type="table">
    /// <item><term>夕暮れ（場面 1）</term><description>沈みかけの日を北の二つの窓から低く入れる。向きは空の絵の日の沈む側（<see cref="SunAzimuth"/>）に合わせる。
    /// 光は床と作業台を渡り、南の壁と廊下の口に窓の形で落ちる。通り道には光の筋と埃を置く（<see cref="SunAirKit"/>）。
    /// 前は窓の影止め（ShadowStop）が日を止めていて、窓の外は夕焼けなのに部屋の中は一様な紺灰色だった</description></item>
    /// <item><term>夜（場面 3・5・7）</term><description>日の灯りを消す。前は影止めで一筋も入らないまま、影の絵だけを毎フレーム描いていた。
    /// 代わりに、下の通りを車が通るときだけ前照灯が天井を横切る（<see cref="PassingBeam"/>）</description></item>
    /// <item><term>天井の明かり</term><description>影の無い点の明かり（RoomLight）一つで照らしていたので、机や椅子や棚の下に影が無く、物が床から浮いて見えた。
    /// 明るさの三分の二を、同じ所から下へ向けた影つきの明かり（RoomLightDown）に分ける。床の明るさの合計は変えない</description></item>
    /// </list>
    ///
    /// 部屋の形も物も動かさない。何度呼んでも同じになる
    /// </summary>
    public static partial class BuildRoomView
    {
        const string DownName = "RoomLightDown";
        const string BounceName = "SunBounce";
        const string BeamName = "PassingBeam";
        const string AirName = "RoomAir";

        /// <summary>沈みかけの日の高さ（度）。低いほど光が部屋の奥まで届く</summary>
        const float SunHigh = 9f;

        /// <summary>
        /// 沈みかけの日の色。現実のロンドンでは黄が薄れる（<see cref="LostColor"/>）ので、ふつうの橙は灰になる。
        /// 薄れない赤みの側へ寄せ、空の絵の薄紅と揃える
        /// </summary>
        static readonly Color SunHue = new Color(1f, 0.37f, 0.24f);

        /// <summary>天井の明かりの強さの合計。場面 1 は日が入る分だけ下げる</summary>
        const float LampDusk = 8f;
        const float LampNight = 11.5f;
        /// <summary>そのうち影を落とす側の割合</summary>
        const float LampDown = 0.56f;

        static readonly string[] RoomScenes =
        {
            RoomPath, "Assets/Scenes/Connect.unity", "Assets/Scenes/Rest.unity", "Assets/Scenes/Notice.unity",
        };

        /// <summary>
        /// 自室の四つのシーンへ光だけを置き直す。部屋を組み直さなくても効く。
        /// 時刻は窓の外の街並みのマテリアルから読む（<see cref="HourIn"/>）
        /// </summary>
        [MenuItem("HalfAware/Light the room scenes", false, 212)]
        public static void LightMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は置き直さない。止めてからもう一度"); return; }
            for (var i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty)
                {
                    Debug.LogError("開いているシーンに未保存の変更がある。保存するか捨ててからもう一度: " + SceneManager.GetSceneAt(i).path);
                    return;
                }
            foreach (var path in RoomScenes)
            {
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                var hour = HourIn(scene);
                if (hour == null) { Debug.LogWarning("窓の外の景色が無い: " + path); continue; }
                Debug.Log(scene.name + ": " + Relight(scene, hour.Value));
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>開いているシーンの光を hour の姿にする。保存は呼ぶ側</summary>
        static string Relight(Scene scene, RoomView.Hour hour)
        {
            Transform sun = null, lamp = null, view = null, room = null;
            foreach (var r in scene.GetRootGameObjects())
            {
                if (r.name == "Directional Light") sun = r.transform;
                else if (r.name == "RoomLight") lamp = r.transform;
                else if (r.name == RootName) view = r.transform;
                else if (r.name == "Room") room = r.transform;
            }
            if (sun == null || lamp == null || view == null || room == null) return "部屋か日か天井の明かりが無い。光を置けない";
            var dusk = hour == RoomView.Hour.Dusk;
            var notes = new List<string>();

            // ---- 日 ----
            var s = sun.GetComponent<Light>();
            s.enabled = dusk;
            if (dusk)
            {
                sun.rotation = Quaternion.Euler(SunHigh, SunAzimuth + 180f, 0f);
                s.color = SunHue;
                s.intensity = 5f;
                s.shadows = LightShadows.Soft;
                s.shadowStrength = 1f;
            }
            EditorUtility.SetDirty(s);
            foreach (Transform t in view)
                if (t.name.StartsWith("ShadowStop.") && t.name != "ShadowStop.Window")
                {
                    // 夕暮れは日、夜は通りの車の前照灯が北の窓から入る。どちらの時刻も窓を塞がない
                    t.gameObject.SetActive(false);
                    EditorUtility.SetDirty(t.gameObject);
                }
            notes.Add(dusk ? "日 " + sun.eulerAngles.ToString("F0") : "日は消す");
            notes.Add(Eaves(view, room));
            // 部屋の対角は 9 m ほど。窓の外の景色は影を受けない
            ShadowReachKit.Give(view.gameObject, 16f, 1);

            // ---- 光の筋と埃 ----
            var air = view.Find(AirName);
            if (air != null) Object.DestroyImmediate(air.gameObject);
            if (dusk)
            {
                // 窓の内側から南の壁まで。天井と床は少し越えて、縁の薄れを部屋の外へ出す
                SunAirKit.Place(view, AirName, new Vector3(-1f, 1.35f, 0.75f), Quaternion.identity, new Vector3(8.2f, 3.1f, 4.9f), new SunAirKit.Look
                {
                    tint = Color.white,
                    // 日が強く部屋が暗いので、ごく薄くても窓から伸びる筋が読める。0.075 では部屋が赤い霧で埋まった
                    density = 0.0045f,
                    forward = 0.55f,
                    edge = 0.10f,
                    motes = 260,
                    gain = 0.55f,
                    dot = 0.0028f,
                });
                notes.Add("光の筋と埃");
            }

            // ---- 日の照り返し ----
            // 南の壁の日だまりから戻る光。影の側の紺を少しだけ起こす
            var bounce = Lamp(view, BounceName, new Vector3(1.5f, 0.75f, -1.05f), dusk);
            if (bounce != null)
            {
                bounce.type = LightType.Point;
                bounce.color = new Color(1f, 0.42f, 0.32f);
                bounce.intensity = 1.1f;
                bounce.range = 4.5f;
                bounce.shadows = LightShadows.None;
            }

            // ---- 天井の明かり ----
            var total = dusk ? LampDusk : LampNight;
            var l = lamp.GetComponent<Light>();
            l.intensity = total * (1f - LampDown);
            EditorUtility.SetDirty(l);
            var down = Lamp(lamp, DownName, Vector3.zero, true);
            down.type = LightType.Spot;
            down.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            down.color = l.color;
            down.intensity = total * LampDown;
            down.range = l.range;
            down.spotAngle = 158f;
            down.innerSpotAngle = 140f;
            down.shadows = LightShadows.Soft;
            down.shadowStrength = 0.9f;
            down.shadowNearPlane = 0.2f;
            Shadow(down, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh, SoftShadowQuality.Medium);
            notes.Add(string.Format("天井の明かり {0:0.0} + 影つき {1:0.0}", l.intensity, down.intensity));

            // ---- 窓からの空の明かり ----
            // 夕暮れは空の絵の薄紅、夜は街のネオンの藤色
            foreach (var name in new[] { "WindowLightFront", "WindowLightFrontWest" })
            {
                var w = room.Find(name);
                var wl = w != null ? w.GetComponent<Light>() : null;
                if (wl == null) { notes.Add("無い: " + name); continue; }
                wl.color = dusk ? new Color(0.86f, 0.50f, 0.78f) : new Color(0.62f, 0.50f, 1f);
                EditorUtility.SetDirty(wl);
            }

            // ---- 通りを走る車の前照灯 ----
            var old = view.Find(BeamName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            if (!dusk)
            {
                var go = new GameObject(BeamName);
                go.transform.SetParent(view, false);
                var b = Lamp(go.transform, "Beam", new Vector3(-20f, -9f, 13f), true);
                b.type = LightType.Spot;
                b.color = new Color(0.80f, 0.90f, 1f);
                b.range = 34f;
                b.spotAngle = 26f;
                b.innerSpotAngle = 14f;
                b.shadows = LightShadows.Soft;
                b.shadowStrength = 1f;
                b.shadowNearPlane = 4f;
                b.enabled = false;
                Shadow(b, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium, SoftShadowQuality.Medium);
                var pass = go.AddComponent<PassingBeam>();
                var so = new SerializedObject(pass);
                so.FindProperty("beam").objectReferenceValue = b;
                so.ApplyModifiedPropertiesWithoutUndo();
                notes.Add("通りの車の前照灯");
            }

            // ---- 映り込み ----
            // 夕暮れは場面 1、夜は場面 3 で撮る。場面 5・7 は同じ部屋なので夜の絵を使い回す
            var name0 = dusk ? "RoomDusk" : "RoomNight";
            var picture = scene.name == "Room" || scene.name == "Connect" ? MirrorKit.Shoot(name0, new Vector3(-0.6f, 1.5f, 0.9f)) : MirrorKit.Load(name0);
            MirrorKit.Use(picture, 1f);
            notes.Add(picture != null ? "映り込み " + name0 : "映り込みが無い");
            return string.Join("、", notes.ToArray());
        }

        /// <summary>
        /// 壁の上の端の外に、影だけを落とす箱を渡す。壁の頭と天井の下面は同じ高さで触れ合っているだけなので、
        /// 低い日がその境目を抜けて、窓と関係の無い細い帯が南と東の壁に出ていた
        /// </summary>
        static string Eaves(Transform view, Transform room)
        {
            var old = view.Find("Eaves");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var ceiling = Reach(room.Find("Ceiling"));
            var walls = Reach(room.Find("Walls"));
            if (ceiling.size == Vector3.zero || walls.size == Vector3.zero) return "天井か壁が無い。境目を塞げない";
            var root = new GameObject("Eaves").transform;
            root.SetParent(view, false);
            var y = ceiling.min.y;
            const float deep = 0.3f;
            Eave(root, "North", new Vector3(walls.center.x, y, walls.max.z + deep * 0.5f), new Vector3(walls.size.x + deep * 2f, 0.6f, deep));
            Eave(root, "West", new Vector3(walls.min.x - deep * 0.5f, y, walls.center.z), new Vector3(deep, 0.6f, walls.size.z + deep * 2f));
            return "天井の境目を塞ぐ 高さ " + y.ToString("0.00") + " 北 " + walls.max.z.ToString("0.00") + " 西 " + walls.min.x.ToString("0.00");
        }

        static Bounds Reach(Transform of)
        {
            var all = of != null ? of.GetComponentsInChildren<Renderer>() : new Renderer[0];
            if (all.Length == 0) return new Bounds();
            var b = all[0].bounds;
            for (var i = 1; i < all.Length; i++) b.Encapsulate(all[i].bounds);
            return b;
        }

        static void Eave(Transform root, string name, Vector3 at, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.position = at;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Room/Concrete.mat");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            r.receiveShadows = false;
        }

        /// <summary>parent の子の灯りを引く。無ければ作る。on が偽なら捨てて null</summary>
        static Light Lamp(Transform parent, string name, Vector3 at, bool on)
        {
            var t = parent.Find(name);
            if (!on)
            {
                if (t != null) Object.DestroyImmediate(t.gameObject);
                return null;
            }
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }
            t.localPosition = at;
            var l = t.GetComponent<Light>();
            if (l == null) l = t.gameObject.AddComponent<Light>();
            l.lightmapBakeType = LightmapBakeType.Realtime;
            l.renderMode = LightRenderMode.Auto;
            l.GetUniversalAdditionalLightData();
            EditorUtility.SetDirty(l);
            return l;
        }

        /// <summary>影の絵の大きさと柔らかさ</summary>
        static void Shadow(Light l, int tier, SoftShadowQuality soft)
        {
            var data = l.GetUniversalAdditionalLightData();
            var so = new SerializedObject(data);
            var p = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (p != null) p.intValue = tier;
            so.ApplyModifiedPropertiesWithoutUndo();
            data.softShadowQuality = soft;
            EditorUtility.SetDirty(data);
        }
    }
}
