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
    /// <item><term>机のまわり</term><description>机は北の壁に付いていて、日にも天井の明かりにも背を向ける。座った目には黒い板が並ぶだけだったので、
    /// モニターの裏に壁を照らす細い灯り（<see cref="BackName"/>）を入れて輪郭を出し、点いた画面の光（<see cref="ScreenName"/>）を机と手へ届ける。
    /// 北の窓と壁から返る弱い光（<see cref="FillName"/>）で、背中から照らされる体の手前の面を起こす</description></item>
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
        /// <summary>モニターの裏から壁を照らす灯り</summary>
        const string BackName = "MonitorBacklight";
        /// <summary>点いた画面から机と人へ届く光。明るさは <see cref="TerminalScreen"/> が書く</summary>
        const string ScreenName = "ScreenSpill";
        /// <summary>北の窓と壁から体へ返る弱い光</summary>
        const string FillName = "DeskFill";
        /// <summary>天板に映る画面の照り返しの板</summary>
        const string SheenName = "DeskSheen";
        const string SheenPath = "Assets/Materials/Room/DeskSheen.mat";

        /// <summary>沈みかけの日の高さ（度）。低いほど光が部屋の奥まで届く</summary>
        const float SunHigh = 9f;

        /// <summary>
        /// 沈みかけの日の色。現実のロンドンでは黄が薄れる（<see cref="LostColor"/>）ので、ふつうの橙は灰になる。
        /// 薄れない赤みの側へ寄せ、空の絵の薄紅と揃える
        /// </summary>
        static readonly Color SunHue = new Color(1f, 0.37f, 0.24f);

        /// <summary>天井の明かりの強さの合計。場面 1 は日が入る分だけ下げる</summary>
        const float LampDusk = 10f;
        const float LampNight = 11.5f;
        /// <summary>そのうち影を落とす側の割合</summary>
        const float LampDown = 0.56f;
        /// <summary>灯りきった画面から机と手へ届く光の強さ</summary>
        const float ScreenPower = 1.1f;
        /// <summary>机の側から体へ返る光の強さ</summary>
        const float FillDusk = 0.8f;
        const float FillNight = 0.4f;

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
            // 南の壁の日だまりから北の机へ戻る光。点の灯りでは壁の際だけが明るく、机まで届かなかった。
            // 椅子の背と主人公の体が遮るので、影を落とす（落とさないと腕の裏まで赤く染まる）。
            // 廊下へ出る時に体が灯りのすぐ前を通らないよう、頭より上から向ける
            var bounce = Lamp(view, BounceName, new Vector3(0.5f, 2.35f, -1.35f), dusk);
            if (bounce != null)
            {
                bounce.type = LightType.Spot;
                bounce.transform.localRotation = Quaternion.LookRotation(new Vector3(1.4f, 1.2f, 2.5f) - bounce.transform.localPosition);
                bounce.color = new Color(1f, 0.66f, 0.60f);
                bounce.intensity = 9f;
                bounce.range = 8f;
                bounce.spotAngle = 96f;
                bounce.innerSpotAngle = 40f;
                bounce.shadows = LightShadows.Soft;
                bounce.shadowStrength = 0.85f;
                bounce.shadowNearPlane = 0.3f;
                Shadow(bounce, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierLow, SoftShadowQuality.High);
            }

            // ---- 環境の光 ----
            // 一色の環境の光では、影の中の物の面がどれも同じ暗さになる。上・横・下で色を変えて、向きで見分けられるようにする
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = dusk ? new Color(0.170f, 0.148f, 0.215f) : new Color(0.112f, 0.118f, 0.162f);
            RenderSettings.ambientEquatorColor = dusk ? new Color(0.150f, 0.120f, 0.160f) : new Color(0.092f, 0.098f, 0.130f);
            RenderSettings.ambientGroundColor = dusk ? new Color(0.095f, 0.074f, 0.084f) : new Color(0.060f, 0.060f, 0.072f);

            // ---- 机のまわり ----
            notes.Add(Desk(view, room, dusk));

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
            // 前へ出した手だけが頭の影の外に出て、手首を境に肌の明るさが変わって見えた。影の中にも少し残す
            down.shadowStrength = 0.72f;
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

            // ---- 描く回数 ----
            notes.Add(BuildRoomCasters.Apply(room));

            // ---- 映り込み ----
            // 夕暮れは場面 1、夜は場面 3 で撮る。場面 5・7 は同じ部屋なので夜の絵を使い回す
            var name0 = dusk ? "RoomDusk" : "RoomNight";
            var picture = scene.name == "Room" || scene.name == "Connect" ? MirrorKit.Shoot(name0, new Vector3(-0.6f, 1.5f, 0.9f)) : MirrorKit.Load(name0);
            MirrorKit.Use(picture, 1f);
            notes.Add(picture != null ? "映り込み " + name0 : "映り込みが無い");
            return string.Join("、", notes.ToArray());
        }

        /// <summary>
        /// 机のまわりの灯り。モニターの裏の灯りはいつも点いている。画面の光は、画面が点いている間だけ <see cref="TerminalScreen"/> が点ける。
        /// どちらもモニターの本体が光源を隠す所に置く
        /// </summary>
        static string Desk(Transform view, Transform room, bool dusk)
        {
            var monitors = room.Find("Monitors");
            var face = monitors != null ? monitors.Find("Monitor2/Face") : null;
            var screen = monitors != null ? monitors.GetComponent<TerminalScreen>() : null;
            if (face == null || screen == null) return "モニターが無い。机のまわりの灯りを置けない";
            var at = view.InverseTransformPoint(face.position);

            // 上の段の両脇と、棚との間。夕暮れの桃色と反対の青緑。青と青緑はロンドンの場面でも薄れない（LostColor）。
            // 壁の方だけを向ける。点の灯りでは、モニターを抜けて机の手前の縁に青い照り返しが浮いた
            var spots = new[] { new Vector3(-0.86f, 0.60f, 0.12f), new Vector3(0.86f, 0.60f, 0.12f), new Vector3(0f, 0.90f, 0.12f) };
            for (var i = 0; i < spots.Length; i++)
            {
                var back = Lamp(view, BackName + i, at + spots[i], true);
                back.type = LightType.Spot;
                back.transform.localRotation = Quaternion.identity;
                back.spotAngle = 165f;
                back.innerSpotAngle = 120f;
                back.color = new Color(0.34f, 0.66f, 1f);
                back.intensity = dusk ? 0.34f : 0.26f;
                back.range = 1.8f;
                back.shadows = LightShadows.None;
            }

            // 天井の明かりも日も背中の側から来るので、上を向いた手のひらだけが明るく、机へ向かって下がる前腕は環境の光だけになり、
            // 手首で色が切り替わって見えた。北の窓と壁から返る光を、体へ向けて弱く当てる。影は持たせない
            var fill = Lamp(view, FillName, at + new Vector3(0f, 0.78f, -0.12f), true);
            fill.type = LightType.Spot;
            fill.transform.localRotation = Quaternion.Euler(46f, 180f, 0f);
            fill.color = dusk ? new Color(0.66f, 0.70f, 0.88f) : new Color(0.66f, 0.74f, 0.94f);
            fill.intensity = dusk ? FillDusk : FillNight;
            fill.range = 4f;
            fill.spotAngle = 125f;
            fill.innerSpotAngle = 40f;
            fill.shadows = LightShadows.None;

            // 上の段の高さから見下ろす。下の段の高さに入れると、座って机を見下ろした時に、灯りの丸い照り返しが手前の縁に映る
            var spill = Lamp(view, ScreenName, at + new Vector3(0f, 0.78f, -0.12f), true);
            spill.type = LightType.Spot;
            spill.transform.localRotation = Quaternion.Euler(38f, 180f, 0f);
            spill.color = new Color(0.44f, 0.96f, 0.66f);
            spill.range = 4f;
            spill.spotAngle = 150f;
            spill.innerSpotAngle = 80f;
            spill.shadows = LightShadows.Soft;
            spill.shadowStrength = 0.9f;
            spill.shadowNearPlane = 0.15f;
            Shadow(spill, UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium, SoftShadowQuality.Medium);
            var so = new SerializedObject(screen);
            var lit = so.FindProperty("startLit").boolValue;
            so.FindProperty("spill").objectReferenceValue = spill;
            so.FindProperty("spillPower").floatValue = ScreenPower;
            var sheen = Sheen(view, room, monitors);
            so.FindProperty("sheen").objectReferenceValue = sheen;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(screen);
            spill.intensity = ScreenPower;
            spill.enabled = lit;
            return "モニターの裏の灯りと画面の光" + (sheen != null ? "と天板の照り返し" : "（机が無いので天板の照り返しは無い）");
        }

        /// <summary>
        /// 天板のすぐ上に、画面の照り返しだけを加算する板を敷く。天板は机の mesh の一部で、マテリアルは家具で一つなので、分けて重ねる。
        /// 板は伏せて保存し、画面が点いた時に <see cref="TerminalScreen"/> が出す
        /// </summary>
        static DeskSheen Sheen(Transform view, Transform room, Transform monitors)
        {
            var old = view.Find(SheenName);
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var desk = room.Find("Desk");
            var ink = SheenInk();
            if (desk == null || ink == null) return null;
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            go.name = SheenName;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(view, false);
            // Quad の表（−z）を上へ向ける。マウスパッド（厚み 3 mm）より下に敷く
            go.transform.SetPositionAndRotation(desk.position + Vector3.up * (BuildFurniture.DeskTop + 0.001f), Quaternion.Euler(90f, desk.eulerAngles.y, 0f));
            go.transform.localScale = new Vector3(BuildFurniture.DeskLong, BuildFurniture.DeskDeep, 1f);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = ink;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            r.enabled = false;
            var faces = new List<Transform>();
            foreach (Transform m in monitors)
            {
                var face = m.Find("Face");
                if (face != null && faces.Count < DeskSheen.Most) faces.Add(face);
            }
            var sheen = go.AddComponent<DeskSheen>();
            var so = new SerializedObject(sheen);
            so.FindProperty("top").objectReferenceValue = r;
            var row = so.FindProperty("screens");
            row.arraySize = faces.Count;
            for (var i = 0; i < faces.Count; i++) row.GetArrayElementAtIndex(i).objectReferenceValue = faces[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return sheen;
        }

        static Material SheenInk()
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(SheenPath);
            if (m != null) return m;
            var shader = Shader.Find("HalfAware/DeskSheen");
            if (shader == null) { Debug.LogError("天板の照り返しのシェーダーが無い"); return null; }
            m = new Material(shader) { name = SheenName };
            AssetDatabase.CreateAsset(m, SheenPath);
            return m;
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
