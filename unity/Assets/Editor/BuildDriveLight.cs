using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 8 の、流れていく灯り。
    ///
    /// 街灯・看板・対向車の前照灯は、これまで光る面と路面へ加算する板だけで描いていた。
    /// 灯りの下をくぐっても、車体も車内も沿道も暗いまま動かない。ここで二組の灯りを足す。
    ///
    ///   - 道の灯り。街灯と看板と対向車に一つずつ、影の無い灯りを付ける。沿道の区切りの子なので
    ///     道と一緒に流れ、ガードレール・植え込み・停めた車・壁・濡れた路面を順に照らす
    ///   - 車の灯り。影つきの灯りを三つ置き、いま一番強く届く道の灯りの位置へ重ねる
    ///     （<see cref="LampSweep"/>）。窓枠と柱の影が計器盤と腕の上を流れる
    ///
    /// **二組は照らす相手を Rendering Layer で分ける。** 道の灯りには影が無いので、
    /// 分けないと屋根を抜けて車内を照らす
    /// </summary>
    public static partial class BuildDrive
    {
        /// <summary>道の灯りが照らす物。道・沿道・対向車（Rendering Layer の 4 番）</summary>
        public const uint StreetLayer = 1u << 4;
        /// <summary>車の灯りが照らす物。車と主人公（Rendering Layer の 5 番）</summary>
        public const uint CarLayer = 1u << 5;
        /// <summary>
        /// ジッポの火が照らす物。車と主人公（Rendering Layer の 3 番）。
        /// 火から 3 cm のくわえた煙草には当てない。距離の二乗で強まり、真っ白に飛ぶ
        /// </summary>
        public const uint FlameLayer = 1u << 3;

        /// <summary>
        /// 道の灯りを当てない素材。街灯の柱と、同じ素材の細い鉄。
        /// 灯りの頭から 1.2 m しか離れていないので、当てると柱の天だけが白く飛ぶ。
        /// 夜の柱は暗い影として立っている方が、灯りの列が読める
        /// </summary>
        static readonly string[] Unlit = { "Metal", "CityIron" };

        // 車を照らす強さ。車までの距離の二乗で弱まる。
        // 街灯は 5 m 先で車まで 7.5 m なので、計器盤に届く光がほぼ 2 になる。
        // 高速は街灯のほかに車内を照らす物が無いので、街より強くして、過ぎるたびに車内が浮かんで沈むようにする
        const float MotorSweep = 104f;
        const float CitySweep = 36f;
        const float NeonSweep = 14f;
        const float OncomingSweep = 48f;

        /// <summary>道の灯りの強さ。街灯の真下の路面で 0.8 ほど</summary>
        const float MotorShine = 36f;
        const float CityShine = 20f;
        /// <summary>看板の灯り。壁と歩道と停めた車に色を付ける</summary>
        const float NeonShine = 3.6f;
        /// <summary>対向車の前照灯。濡れた路面に筋を引く</summary>
        const float OncomingShine = 34f;
        /// <summary>同時に点ける店の光の数。ガレージ・街灯・看板・車を照らす灯りと合わせて 64 に収める</summary>
        const int LeakMost = 16;

        /// <summary>
        /// 流れる灯りを足す。沿道・対向車・車・主人公が揃ってから、まとめる（<see cref="Merge"/>）前に呼ぶ
        /// </summary>
        static void Lights(Transform root)
        {
            var roadsides = root.Find("Roadsides");
            var oncoming = root.Find("Oncoming");
            var car = root.Find("Car");
            if (roadsides == null || oncoming == null || car == null)
            {
                Debug.LogWarning("沿道か対向車か車が無いので、流れる灯りを置かない");
                return;
            }
            CityLanterns(Kids(roadsides.GetChild(0)));
            MotorLanterns(Kids(roadsides.GetChild(1)));
            OncomingLanterns(oncoming.GetChild(1));
            var leaking = new List<Light>();
            foreach (var l in roadsides.GetChild(0).GetComponentsInChildren<Light>(true))
                if (l.name.StartsWith(BuildAlley.LeakName)) leaking.Add(l);
            BuildAlley.Nearby(root, leaking, 45f, 65f, LeakMost);
            Layers(root, car);
            Shadows(root);
            Sweep(root, car);
            Wet(car);
            RearLamps(car);
        }

        /// <summary>帯 1 の街灯。左右の列が別々に車を照らす</summary>
        static void MotorLanterns(Transform[] slices)
        {
            Along(slices, LampStep, (slice, z, k) => Sides("Lantern" + k, LampAt - LampArm, (at, side, name) =>
            {
                // 両側から同じ強さで当てると、ボンネットが一様に明るむだけで影が流れない。右の列を主にする
                var t = Lantern(slice, name, new Vector3(at, 6.78f, z), LampHue, side, side == 1 ? MotorSweep : MotorSweep * 0.35f, 22f);
                Down(t, MotorShine, 15f, 156f, 70f);
            }));
        }

        /// <summary>帯 0 の街灯と看板。街灯は左右交互に立つので一列にまとめ、看板は左右で分ける</summary>
        static void CityLanterns(Transform[] slices)
        {
            Along(slices, CityLampStep, (slice, z, k) =>
            {
                var at = Lane((CityLampAt - CityLampReach) * LampSide(k));
                var t = Lantern(slice, "Lantern" + k, new Vector3(at, CityLampHigh - 0.14f, z), CityLampHue, 0, CitySweep, 18f);
                Down(t, CityShine, 12f, 150f, 60f);
            });
            // 正面の看板の灯りは、板から 1.4 m 離して下げる。板の真ん中のすぐ前に置くと、暗く抜いた字が灯りの色に光って読めない
            Along(slices, 30f, (slice, z, k) => Sides("NeonLantern" + k, CityFace - 1.5f, (at, side, name) =>
            {
                var t = Lantern(slice, name, new Vector3(at, 2.6f, z), NeonHues[(k + side) % NeonHues.Length], 1 + side, NeonSweep, 9f);
                Round(t, NeonShine, 7f);
            }));
            Along(slices, 30f, (slice, z, k) => Sides("BladeLantern" + k, CityFace - 0.95f, (at, side, name) =>
            {
                var t = Lantern(slice, name, new Vector3(at, 4.4f, z + 15f), NeonHues[(k + side + 1) % NeonHues.Length], 1 + side, NeonSweep, 9f);
                Round(t, NeonShine * 0.8f, 6.5f);
            }));
        }

        /// <summary>市街の店の窓と自動販売機からこぼれる光。歩道・停めた車・荷に店の色を乗せる</summary>
        static void CityLeaks(Transform slice, List<BuildAlley.Leak> leaks)
        {
            for (var i = 0; i < leaks.Count; i++)
                BuildAlley.Shine(slice, BuildAlley.LeakName + i, leaks[i], leaks[i].tall ? 5f : 50f).GetUniversalAdditionalLightData().renderingLayers = StreetLayer;
        }

        /// <summary>対向車の前照灯。こちら（-z）を向く。すれ違うと車の後ろへ回るので急に消える</summary>
        static void OncomingLanterns(Transform band)
        {
            foreach (Transform slice in band)
                foreach (Transform other in slice)
                {
                    if (!other.name.StartsWith("Oncoming")) continue;
                    var t = Lantern(other, "Lantern", new Vector3(0f, OncomingLampY + 0.04f, -OncomingNose - 0.15f),
                        new Color(0.88f, 0.92f, 1f), 2, OncomingSweep, 28f);
                    t.localRotation = Quaternion.Euler(3f, 180f, 0f);
                    t.GetComponent<SweepLamp>().lobe = 5f;
                    var l = Source(t, OncomingShine, 24f);
                    l.type = LightType.Spot;
                    l.spotAngle = 60f;
                    l.innerSpotAngle = 20f;
                }
        }

        /// <summary>車を照らす道の灯りを一つ置く</summary>
        static Transform Lantern(Transform parent, string name, Vector3 at, Color hue, int lane, float power, float reach)
        {
            var t = Child(parent, name);
            t.localPosition = at;
            t.localRotation = Quaternion.identity;
            var lamp = t.gameObject.AddComponent<SweepLamp>();
            lamp.hue = hue;
            lamp.lane = lane;
            lamp.power = power;
            lamp.reach = reach;
            return t;
        }

        /// <summary>真下を照らす道の灯り。街灯の笠は横へ光を出さないので、円錐の縁で落とす</summary>
        static void Down(Transform t, float power, float range, float angle, float inner)
        {
            t.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var l = Source(t, power, range);
            l.type = LightType.Spot;
            l.spotAngle = angle;
            l.innerSpotAngle = inner;
        }

        /// <summary>全方向を照らす道の灯り。看板</summary>
        static void Round(Transform t, float power, float range)
        {
            Source(t, power, range).type = LightType.Point;
        }

        static Light Source(Transform t, float power, float range)
        {
            var l = t.gameObject.AddComponent<Light>();
            var data = l.GetUniversalAdditionalLightData();
            data.renderingLayers = StreetLayer;
            l.color = t.GetComponent<SweepLamp>().hue;
            l.intensity = power;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>道の物と車の物に、受ける灯りの番号を付ける。日射しはこれまでどおり全部を照らす</summary>
        static void Layers(Transform root, Transform car)
        {
            foreach (var name in new[] { "Road", "Roadsides", "Oncoming" })
                foreach (var r in root.Find(name).GetComponentsInChildren<Renderer>(true))
                {
                    if (r.sharedMaterial != null && System.Array.IndexOf(Unlit, r.sharedMaterial.name) >= 0) continue;
                    r.renderingLayerMask |= StreetLayer;
                }
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
            {
                // ワイパーは画面で 1〜3 画素の細さなので、当てると縁だけが点線に光ってちらつく。黒い影のまま振らせる
                if (r.name.StartsWith("Wiper")) continue;
                r.renderingLayerMask |= CarLayer | FlameLayer;
            }
            var player = GameObject.Find("Player");
            if (player == null) { Debug.LogWarning("Player が無い。主人公が流れる灯りを受けない"); return; }
            foreach (var r in player.GetComponentsInChildren<Renderer>(true))
                r.renderingLayerMask |= r.GetComponentInParent<LipCigarette>(true) != null ? CarLayer : CarLayer | FlameLayer;
        }

        /// <summary>火を点ける間だけ車内を照らすジッポの火の光を at（世界の位置）に置く。点けるのと揺らすのは <see cref="LipCigarette"/></summary>
        static Light LighterFlame(Transform lips, Vector3 at)
        {
            var go = new GameObject("Flame");
            go.transform.SetParent(lips, false);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.60f, 0.26f);
            l.range = 1.8f;
            l.intensity = 0f;
            l.shadows = LightShadows.None;
            l.GetUniversalAdditionalLightData().renderingLayers = FlameLayer;
            l.enabled = false;
            return l;
        }

        /// <summary>
        /// 影を落とす物を絞る。
        ///
        ///   - 夜の沿道は落とさない。夜の日射し（月明かり）は 0.55 以下で、沿道の影は画面で読めない。
        ///     影の絵を描く回数だけが掛かる
        ///   - 道は平らなので、落とす相手が無い
        /// </summary>
        static void Shadows(Transform root)
        {
            var roadsides = root.Find("Roadsides");
            foreach (var part in new[] { root.Find("Road"), root.Find("Oncoming"), roadsides.GetChild(0), roadsides.GetChild(1) })
                foreach (var r in part.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>
        /// ガラスと雨の板に影を落とさせない。
        ///
        /// 透ける面も影の絵では一枚の板になる。落とさせていたあいだは窓がぜんぶ塞がれていて、
        /// 朝の日射しが車内へ一筋も入っていなかった
        /// </summary>
        static void OpenGlass(Transform car)
        {
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.renderQueue > (int)RenderQueue.GeometryLast)
                    r.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>車を照らす影つきの灯りと、回り込む光を置いて繋ぐ</summary>
        static void Sweep(Transform root, Transform car)
        {
            var holder = Child(root, "Sweep");
            Clear(holder);
            var beams = new Light[LampSweep.Lanes];
            for (var i = 0; i < beams.Length; i++)
            {
                var t = Child(holder, "Beam" + i);
                t.localPosition = new Vector3(0f, 7f, 0f);
                t.localRotation = Quaternion.Euler(90f, 0f, 0f);
                var l = t.gameObject.AddComponent<Light>();
                var data = l.GetUniversalAdditionalLightData();
                data.renderingLayers = CarLayer;
                data.softShadowQuality = SoftShadowQuality.Medium;
                l.type = LightType.Spot;
                l.intensity = 0f;
                l.range = 20f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 1f;
                // 影の絵は 512。円錐を車に絞ってあるので、1 画素が車の上で 1 cm ほど
                var so = new SerializedObject(data);
                var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
                if (tier != null) tier.intValue = 1;
                so.ApplyModifiedPropertiesWithoutUndo();
                l.enabled = false;
                beams[i] = l;
            }

            var round = Child(holder, "Bounce");
            // 座席の間の低い所。天井・内張り・計器盤の下から、どれも 0.6〜0.9 m になる
            round.localPosition = new Vector3(-0.02f, 1.02f, 0.10f);
            var b = round.gameObject.AddComponent<Light>();
            b.GetUniversalAdditionalLightData().renderingLayers = CarLayer;
            b.type = LightType.Point;
            b.range = 2.2f;
            b.intensity = 0f;
            b.shadows = LightShadows.None;
            b.enabled = false;

            var sweep = root.GetComponent<LampSweep>();
            if (sweep == null) sweep = root.gameObject.AddComponent<LampSweep>();
            // 朝の帯は場面の値のまま。月明かりの帯は DriveSky が車のまわりだけに縮める
            ShadowReachKit.Give(root.gameObject, 50f, 4);
            var at = new SerializedObject(sweep);
            var row = at.FindProperty("beams");
            row.arraySize = beams.Length;
            for (var i = 0; i < beams.Length; i++) row.GetArrayElementAtIndex(i).objectReferenceValue = beams[i];
            at.FindProperty("bounce").objectReferenceValue = b;
            at.FindProperty("car").objectReferenceValue = car;
            at.FindProperty("focus").vector3Value = new Vector3(0f, 1.15f, 0.75f);
            at.FindProperty("girth").floatValue = 2.2f;
            at.FindProperty("bounceRate").floatValue = 0.10f;
            at.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(sweep);
        }

        /// <summary>雨の景色で濡れる外板を渡す</summary>
        static void Wet(Transform car)
        {
            var rain = car.Find("Rain");
            if (rain == null) return;
            var sheen = rain.GetComponent<RainSheen>();
            if (sheen == null) sheen = rain.gameObject.AddComponent<RainSheen>();
            var skins = new List<Renderer>();
            foreach (var r in car.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial != null && r.sharedMaterial.name == "CarBody") skins.Add(r);
            var so = new SerializedObject(sheen);
            var row = so.FindProperty("skins");
            row.arraySize = skins.Count;
            for (var i = 0; i < skins.Count; i++) row.GetArrayElementAtIndex(i).objectReferenceValue = skins[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
