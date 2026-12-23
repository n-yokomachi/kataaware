using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 潜る先（場面 4）の光の筋・埃・線路脇の灯り・映り込み。場所を組み終えた後に置く。
    ///
    /// <list type="table">
    /// <item><term>台所</term><description>流しの窓から入る朝の日が、窓の桟の形のまま卓まで伸びる。埃が日の中だけで光る</description></item>
    /// <item><term>教室</term><description>五つの窓の日が、ブラインドの下から床へ並んで落ちる</description></item>
    /// <item><term>公園</term><description>門の側から差す低い日が、葉の無い枝と柵で割れる。薄い靄だけで、埃は置かない</description></item>
    /// <item><term>電車</term><description>線路脇の灯りが過ぎるたびに、窓の形の光が座席と人の上を通る（<see cref="TrackLamps"/>）</description></item>
    /// <item><term>映り込み</term><description>場所ごとに撮った絵へ替える（<see cref="MirrorKit"/>）。場所と一緒に <see cref="PlaceSky"/> が差し替える</description></item>
    /// </list>
    /// </summary>
    public static partial class BuildDive
    {
        /// <summary>潜る先を組み直さずに、光だけを置き直す</summary>
        [MenuItem("HalfAware/Light the dive", false, 257)]
        public static void LightDiveMenu()
        {
            if (EditorApplication.isPlaying) { Debug.LogError("再生中は置き直さない。止めてからもう一度"); return; }
            var dive = GameObject.Find("Dive");
            var places = dive != null ? dive.transform.Find("Places") : null;
            if (places == null) { Debug.LogError("Dive.unity を開いてから"); return; }
            ShadowReachKit.Give(dive, 50f, 4);
            DiveAir(places);
            var train = places.Find(DiveIds.Train);
            if (train != null) TrainPass(train);
            ShootDiveMirrors(dive.transform);
            EditorSceneManager.MarkSceneDirty(dive.scene);
            EditorSceneManager.SaveScene(dive.scene);
            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// 日の影を描く距離。m。台所と教室は、部屋の対角と窓のすぐ外の木と塀まで入れば足りる。
        /// 0 は場面の値（50 m・四段）
        /// </summary>
        static float ReachOf(string id)
        {
            if (id == DiveIds.Kitchen) return 18f;
            if (id == DiveIds.Classroom) return 24f;
            if (id == DiveIds.Train) return 10f;
            return 0f;
        }

        // ---- 日の筋と埃 ------------------------------------------------------------

        static void DiveAir(Transform places)
        {
            var kitchen = places.Find(DiveIds.Kitchen);
            if (kitchen != null)
            {
                // 東の窓（x 2.5、z 0.7〜1.9）から西の壁まで。日の高さは 27 度で、卓の手前で床に届く
                SunAirKit.Place(kitchen, "KitchenAir", new Vector3(0.35f, 1.2f, 1.45f), Quaternion.identity, new Vector3(4.6f, 2.5f, 3.3f), new SunAirKit.Look
                {
                    tint = Color.white, density = 0.021f, forward = 0.45f, edge = 0.10f, motes = 240, gain = 0.8f, dot = 0.0024f,
                });
            }
            var room = places.Find(DiveIds.Classroom);
            if (room != null)
            {
                SunAirKit.Place(room, "ClassAir", new Vector3(-1.2f, ClassHigh * 0.5f, 0.5f), Quaternion.identity, new Vector3(5.8f, ClassHigh + 0.2f, 9.2f), new SunAirKit.Look
                {
                    tint = Color.white, density = 0.014f, forward = 0.35f, edge = 0.08f, motes = 420, gain = 0.65f, dot = 0.0026f,
                });
            }
            var park = places.Find(DiveIds.Park);
            if (park != null)
            {
                SunAirKit.Place(park, "ParkAir", new Vector3(0f, 2.1f, 2f), Quaternion.identity, new Vector3(18f, 4.6f, 18f), new SunAirKit.Look
                {
                    tint = Color.white, density = 0.0022f, forward = 0.9f, edge = 0.30f, motes = 0,
                });
            }
        }

        // ---- 電車の外を過ぎる灯り ----------------------------------------------------

        /// <summary>近くの層の柱に付けた灯りの、一周の中の位置（流れる向き）。<see cref="TrainNearOnce"/> の柱と揃える</summary>
        const float TrainLampAt = 12.2f;
        const float TrainLampHigh = 2.95f;

        static void TrainPass(Transform place)
        {
            var old = place.Find("TrackLamps");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var stream = place.GetComponentsInChildren<WindowStream>(true);
            WindowStream near = null;
            foreach (var s in stream) if (s.name.EndsWith("OutsideNear")) near = s;
            if (near == null) { Debug.LogWarning("電車の近くの層が無い。先に HalfAware/Shoot the train backdrop"); return; }

            // 殻は内側だけを向いた一枚の面なので、外からの光では裏になる。両面で影を落とさせないと、光が壁を抜ける
            foreach (var name in new[] { "TrainFloor", "TrainShell", "TrainTrim" })
            {
                var t = place.Find(name);
                var r = t != null ? t.GetComponent<Renderer>() : null;
                if (r != null) { r.shadowCastingMode = ShadowCastingMode.TwoSided; EditorUtility.SetDirty(r); }
            }

            var root = new GameObject("TrackLamps").transform;
            root.SetParent(place, false);
            var beam = Lamp(root, "Beam", LightType.Spot, new Vector3(4.25f, TrainLampHigh, 0f), new Vector3(20f, 270f, 0f),
                new Color(1f, 0.63f, 0.30f), 0f, 13f);
            beam.spotAngle = 118f;
            beam.innerSpotAngle = 96f;
            beam.shadows = LightShadows.Soft;
            beam.shadowStrength = 1f;
            // 手前の面は窓の外に置く。外の帯と柱は影を落とさない
            beam.shadowNearPlane = 1.5f;
            beam.shadowBias = 0.03f;
            beam.shadowNormalBias = 0.3f;
            var data = beam.GetUniversalAdditionalLightData();
            data.softShadowQuality = SoftShadowQuality.Medium;
            var tier = new SerializedObject(data);
            var p = tier.FindProperty("m_AdditionalLightsShadowResolutionTier");
            if (p != null) p.intValue = UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh;
            tier.ApplyModifiedPropertiesWithoutUndo();

            var run = root.gameObject.AddComponent<TrackLamps>();
            var so = new SerializedObject(run);
            so.FindProperty("near").objectReferenceValue = near;
            so.FindProperty("beam").objectReferenceValue = beam;
            so.FindProperty("period").floatValue = TrainLayers[0].Period;
            so.FindProperty("mark").floatValue = TrainLampAt;
            so.FindProperty("post").vector2Value = new Vector2(TrainLayers[0].Reach - 0.25f, TrainLampHigh);
            so.ApplyModifiedPropertiesWithoutUndo();
            run.Show(0f);
        }

        // ---- 映り込み ----------------------------------------------------------------

        /// <summary>撮る所。場所のローカル。人が歩く範囲の真ん中で、壁から離れた所</summary>
        static Vector3 MirrorSpot(string id)
        {
            if (id == DiveIds.Estate) return new Vector3(0f, WalkRoof - 1.0f, EstateWalk);
            if (id == DiveIds.Kitchen) return new Vector3(0.1f, 1.45f, 1.2f);
            if (id == DiveIds.Classroom) return new Vector3(0.3f, 1.5f, 0.5f);
            return new Vector3(0f, 1.5f, 0f);
        }

        /// <summary>場所を一つずつ起こして周りを撮り、<see cref="DiveDirector"/> の空の並びへ書く</summary>
        static void ShootDiveMirrors(Transform dive)
        {
            var director = dive.GetComponent<DiveDirector>();
            if (director == null) { Debug.LogWarning("DiveDirector が無い"); return; }
            var so = new SerializedObject(director);
            var skies = so.FindProperty("skies");
            for (var i = 0; i < skies.arraySize && i < DiveIds.Places.Length; i++)
                skies.GetArrayElementAtIndex(i).FindPropertyRelative("reach").floatValue = ReachOf(DiveIds.Places[i]);
            for (var i = 0; i < skies.arraySize && i < DiveIds.Places.Length; i++)
            {
                var id = DiveIds.Places[i];
                Texture picture;
                using (var stage = new CheckDiveSky.Stage(id))
                {
                    if (stage.Place == null) continue;
                    var look = CheckDiveSky.SkyOf(id);
                    look.mirror = null;
                    look.Apply(null);
                    picture = MirrorKit.Shoot("Dive" + id, stage.Place.TransformPoint(MirrorSpot(id)));
                }
                if (picture != null) skies.GetArrayElementAtIndex(i).FindPropertyRelative("mirror").objectReferenceValue = picture;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
        }
    }
}
