using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object = UnityEngine.Object;

namespace HalfAware.EditorTools
{
    /// <summary>場面の中を歩く人の足元を、足を留める前と後で毎こま撮って測る所</summary>
    public static partial class MotionShots
    {
        /// <summary>
        /// -who に twin・garden・buyers・walkers・stroll・stage を並べる。-window に 名前:始め:終わり（こま）を並べると、その間だけ絵を撮る。
        /// -bare を付けると、片割れのスカートを外す
        /// </summary>
        public static void Treading() { Run(ShootTreading); }

        /// <summary>足元の撮影だけに使うレイヤー</summary>
        const int Alone = 31;

        /// <summary>一人を追い、こまごとに表の行を書き、撮る</summary>
        sealed class Trail
        {
            public readonly PersonMotion who;
            readonly string name, folder;
            readonly StringBuilder rows = new StringBuilder("こま\t段\t歩き方\t根x\t根y\t根z\t根yaw\t体yaw\t腰\t傾き\t踏L\t足Lx\t足Ly\t足Lz\t先Lx\t先Ly\t先Lz\t膝L\t膝前L\t膝横L\t先角L\t立ちL\t踏R\t足Rx\t足Ry\t足Rz\t先Rx\t先Ry\t先Rz\t膝R\t膝前R\t膝横R\t先角R\t立ちR\n");
            readonly Animator an;
            readonly List<Vector2Int> windows = new List<Vector2Int>();
            readonly GameObject floor, sun;
            readonly Camera cam;
            readonly Material plain = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            Vector3 heading, last;
            int seen = -1;
            public int made;
            public string beat = "";
            /// <summary>ゲームの目からも撮る</summary>
            public bool eyes;

            public Trail(PersonMotion who, string name)
            {
                this.who = who;
                this.name = name;
                folder = Path.Combine(dir, name);
                Directory.CreateDirectory(folder);
                an = who.Body.GetComponentInChildren<Animator>(true);
                foreach (var s in who.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    s.forceMatrixRecalculationPerRender = true;
                    // 路地の人のメッシュは repo に無いので、元の模型の形で撮る
                    if (s.sharedMesh != null) continue;
                    var source = UnityEditor.PrefabUtility.GetCorrespondingObjectFromSource(s);
                    if (source != null) s.sharedMesh = source.sharedMesh;
                }
                foreach (var w in (Arg("-window", null) ?? "").Split(','))
                {
                    var p = w.Split(':');
                    if (p.Length == 3 && name.StartsWith(p[0], StringComparison.Ordinal)) windows.Add(new Vector2Int(int.Parse(p[1]), int.Parse(p[2])));
                }
                heading = who.transform.forward;
                last = who.transform.position;
                if (windows.Count == 0) return;
                floor = new GameObject("TreadFloor");
                var kept = lines.Count;
                for (var i = -48; i <= 48; i++)
                {
                    var tint = i % 4 == 0 ? new Color(0.1f, 0.11f, 0.13f) : new Color(0.32f, 0.33f, 0.35f);
                    Strip(new Vector3(0f, 0f, i * 0.25f), new Vector3(24f, 0.004f, 0.012f), tint);
                    Strip(new Vector3(i * 0.25f, 0f, 0f), new Vector3(0.012f, 0.004f, 24f), tint);
                }
                Strip(new Vector3(0f, -0.05f, 0f), new Vector3(40f, 0.1f, 40f), new Color(0.5f, 0.51f, 0.52f));
                var light = (sun = new GameObject("TreadSun")).AddComponent<Light>();
                light.type = LightType.Directional;
                light.intensity = 1.6f;
                light.shadows = LightShadows.Soft;
                light.renderingLayerMask = -1;
                light.GetUniversalAdditionalLightData().renderingLayers = uint.MaxValue;
                cam = new GameObject("TreadEye").AddComponent<Camera>();
                cam.enabled = false;
                cam.orthographic = true;
                cam.nearClipPlane = 0.1f;
                cam.farClipPlane = 60f;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.62f, 0.65f, 0.69f);
                cam.cullingMask = 1 << Alone;
                floor.SetActive(false);
                sun.SetActive(false);
            }

            void Strip(Vector3 at, Vector3 size, Color tint)
            {
                var it = Slab(at, size, tint);
                Object.DestroyImmediate(it.GetComponent<Collider>());
                it.layer = Alone;
                it.transform.SetParent(floor.transform, false);
                it.transform.localPosition = at;
            }

            /// <summary>人が一こま進んでいたら、書いて撮る</summary>
            public bool Look()
            {
                if (who.Ticks == seen) return false;
                seen = who.Ticks;
                var root = who.transform.position;
                var go = root - last;
                go.y = 0f;
                if (go.magnitude * PersonMotion.Fps > 0.4f) heading = Vector3.Slerp(heading, go.normalized, 0.5f).normalized;
                last = root;
                rows.Append(Line()).Append('\n');
                if (windows.Exists(w => made >= w.x && made <= w.y)) Shoot();
                made++;
                return true;
            }

            string Line()
            {
                var hips = an.GetBoneTransform(HumanBodyBones.Hips).position;
                var neck = an.GetBoneTransform(HumanBodyBones.Neck).position;
                var root = who.transform.position;
                var sb = new StringBuilder();
                sb.AppendFormat(CultureInfo.InvariantCulture, "{0}\t{1}\t{2}\t{3:0.0000}\t{4:0.0000}\t{5:0.0000}\t{6:0.0}\t{7:0.0}\t{8:0.0000}\t{9:0.0}", made, beat, who.Acting ? "Act" : who.Current.ToString(),
                    root.x, root.y, root.z, who.transform.eulerAngles.y, who.Body.eulerAngles.y, hips.y, Vector3.SignedAngle(Vector3.up, Vector3.ProjectOnPlane(neck - hips, who.Body.right), who.Body.right));
                var soles = (Array)Of(who, "soles");
                for (var i = 0; i < 2; i++)
                {
                    Vector3 thigh = Bone(i, HumanBodyBones.LeftUpperLeg, HumanBodyBones.RightUpperLeg), knee = Bone(i, HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg);
                    Vector3 foot = Bone(i, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot), toe = Bone(i, HumanBodyBones.LeftToes, HumanBodyBones.RightToes);
                    var off = Vector3.ProjectOnPlane(knee - thigh, foot - thigh);
                    var ahead = toe - foot;
                    ahead.y = 0f;
                    var rest = -1f;
                    if ((bool)Of(who, "rested"))
                    {
                        var ask = new object[] { i, who.Body.eulerAngles.y, null, null };
                        typeof(PersonMotion).GetMethod("RestOf", Any).Invoke(who, ask);
                        rest = ((Vector3)ask[2] - foot).magnitude * 1000f;
                    }
                    var hold = soles.GetValue(i);
                    sb.AppendFormat(CultureInfo.InvariantCulture, "\t{0}\t{1:0.0000}\t{2:0.0000}\t{3:0.0000}\t{4:0.0000}\t{5:0.0000}\t{6:0.0000}\t{7:0}\t{8:0.000}\t{9:0.000}\t{10:0}\t{11:0.0}", Of(hold, "how"),
                        foot.x, foot.y, foot.z, toe.x, toe.y, toe.z, 180f - Vector3.Angle(thigh - knee, foot - knee), Vector3.Dot(off, who.Body.forward), Vector3.Dot(off, who.Body.right),
                        Vector3.SignedAngle(who.Body.forward, ahead, Vector3.up), rest);
                }
                return sb.ToString();
            }

            Vector3 Bone(int side, HumanBodyBones left, HumanBodyBones right) { return an.GetBoneTransform(side == 0 ? left : right).position; }

            void Shoot()
            {
                if (eyes)
                {
                    var t = TitleShots.Main().transform;
                    var shot = (Texture2D)People("Look", t.position, t.rotation, false, 0f, null);
                    File.WriteAllBytes(Path.Combine(folder, string.Format("eye_{0:000}.png", made)), shot.EncodeToPNG());
                    Object.DestroyImmediate(shot);
                }
                var layers = new Dictionary<GameObject, int>();
                foreach (var r in who.GetComponentsInChildren<Renderer>()) layers[r.gameObject] = r.gameObject.layer;
                var fog = RenderSettings.fog;
                try
                {
                    foreach (var g in layers.Keys) g.layer = Alone;
                    // 路地の人のマテリアルは repo に無いので、無地で撮る
                    foreach (var r in who.GetComponentsInChildren<Renderer>())
                        if (Array.Exists(r.sharedMaterials, m => m == null)) r.sharedMaterials = Array.ConvertAll(r.sharedMaterials, m => plain);
                    RenderSettings.fog = false;
                    floor.SetActive(true);
                    sun.SetActive(true);
                    var root = who.transform.position;
                    floor.transform.position = new Vector3(Mathf.Round(root.x), root.y, Mathf.Round(root.z));
                    var right = Vector3.Cross(Vector3.up, heading);
                    sun.transform.rotation = Quaternion.LookRotation(-right * 0.7f - heading * 0.4f + Vector3.down);
                    Grab("side", root + right * 6f + Vector3.up * 1.4f, -right * 6f + Vector3.down * 0.55f);
                    var slant = right * 3.6f + heading * 4.4f;
                    Grab("slant", root + slant + Vector3.up * 2.6f, -slant + Vector3.down * 1.75f);
                }
                finally
                {
                    foreach (var g in layers) g.Key.layer = g.Value;
                    RenderSettings.fog = fog;
                    floor.SetActive(false);
                    sun.SetActive(false);
                }
            }

            void Grab(string view, Vector3 at, Vector3 way)
            {
                cam.transform.SetPositionAndRotation(at, Quaternion.LookRotation(way));
                cam.orthographicSize = 1.05f;
                var ps1 = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>(BuildScreenFilter.Ps1Path);
                var pipe = UniversalRenderPipeline.asset;
                var scale = pipe.renderScale;
                var amount = ps1.GetFloat("_Amount");
                try
                {
                    pipe.renderScale = 1f;
                    ps1.SetFloat("_Amount", 0f);
                    var shot = CheckDiveSky.Grab(cam, 480, 600);
                    File.WriteAllBytes(Path.Combine(folder, string.Format("{0}_{1:000}.png", view, made)), shot.EncodeToPNG());
                    Object.DestroyImmediate(shot);
                }
                finally
                {
                    pipe.renderScale = scale;
                    ps1.SetFloat("_Amount", amount);
                }
            }

            public void Close()
            {
                File.WriteAllText(Path.Combine(folder, "tread.tsv"), rows.ToString());
                if (floor != null) Object.DestroyImmediate(floor);
                if (sun != null) Object.DestroyImmediate(sun);
                if (cam != null) Object.DestroyImmediate(cam.gameObject);
            }
        }

        static void ShootTreading()
        {
            var asked = Arg("-who", "twin,garden,buyers,walkers,stroll,stage").Split(',');
            foreach (var held in new[] { false, true })
            {
                var tag = held ? "_on" : "_off";
                if (Array.IndexOf(asked, "twin") >= 0) TreadHome(false, held, tag);
                if (Array.IndexOf(asked, "garden") >= 0) TreadHome(true, held, tag);
                if (Array.IndexOf(asked, "stroll") >= 0) TreadStroll(held, tag);
                if (Array.IndexOf(asked, "buyers") >= 0 || Array.IndexOf(asked, "walkers") >= 0) TreadAlley(held, tag, Array.IndexOf(asked, "buyers") >= 0, Array.IndexOf(asked, "walkers") >= 0);
                if (Array.IndexOf(asked, "stage") >= 0) TreadStage(held, tag);
            }
        }

        /// <summary>足首を付け直す模型とみなされた人は、足を留めない</summary>
        static void Loosen(PersonMotion who, bool held) { if (!held) Put(who, "feet", new Transform[1]); }

        /// <summary>頭から一人を流す。place は秒を受け取って根を置く</summary>
        static void Tread(PersonMotion who, string name, bool held, float end, Action<float> place)
        {
            for (var t = who.transform; t != null; t = t.parent) t.gameObject.SetActive(true);
            Loosen(who, held);
            place(0f);
            Physics.SyncTransforms();
            who.Restart();
            who.Late();
            var trail = new Trail(who, name);
            trail.Look();
            for (var clock = 0f; clock < end; clock += Dt)
            {
                place(clock);
                Physics.SyncTransforms();
                who.Step(Dt);
                who.Late();
                trail.Look();
            }
            trail.Close();
            who.Close();
        }

        /// <summary>場面 6 と場面 10。演出の一歩で進め、目はゲームの追い方に任せる</summary>
        static void TreadHome(bool garden, bool held, string tag)
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            PersonMotion who = null;
            foreach (var p in Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID))
                if (garden ? p.GetComponent<Mover>() != null : p.Body.lossyScale.x < 0f) who = p;
            Loosen(who, held);
            var trail = new Trail(who, (garden ? "garden" : "twin") + tag) { eyes = true };
            People("Tread", garden, (Action<string>)(b => { trail.beat = b; if (who.isActiveAndEnabled) trail.Look(); }));
            trail.Close();
        }

        static void TreadStroll(bool held, string tag)
        {
            EditorSceneManager.OpenScene(BuildVillage.ScenePath, OpenSceneMode.Single);
            var all = Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            foreach (var who in all)
            {
                if (who.name != "Walker" && who.name != "Farmer") continue;
                var stroll = who.GetComponent<VillageStroll>();
                if (stroll == null) { Tread(who, who.name + tag, held, 6f, t => { }); continue; }
                var total = CrowdWalk.Length((Vector3[])Of(stroll, "points"));
                Put(stroll, "going", true);
                var pace = (float)Of(stroll, "speed");
                Tread(who, who.name + tag, held, 1f + (total - 0.1f) / pace, t =>
                {
                    Put(stroll, "along", Mathf.Max(0f, t - 1f) * pace);
                    typeof(VillageStroll).GetMethod("Place", Any).Invoke(stroll, null);
                });
            }
        }

        static void TreadAlley(bool held, string tag, bool buyers, bool walkers)
        {
            EditorSceneManager.OpenScene("Assets/Scenes/Alley.unity", OpenSceneMode.Single);
            var all = Object.FindObjectsByType<PersonMotion>(FindObjectsInactive.Include, FindObjectsSortMode.InstanceID);
            foreach (var who in all)
            {
                var buyer = who.GetComponent<BuyerWalk>();
                var crowd = who.GetComponent<CrowdWalk>();
                if (buyer != null && buyers) TreadBuyer(who, buyer, held, tag);
                if (crowd != null && walkers) TreadCrowd(who, crowd, held, tag);
            }
        }

        /// <summary>買い手が入ってきて止まり、立ち姿を掛け、2 秒立って、来た道を戻る</summary>
        static void TreadBuyer(PersonMotion who, BuyerWalk walk, bool held, string tag)
        {
            var path = walk.Path;
            var back = (Vector3[])path.Clone();
            Array.Reverse(back);
            var length = BuyerWalk.Length(path);
            float slowFor = (float)Of(walk, "slowFor"), slowest = (float)Of(walk, "slowest"), settle = (float)Of(walk, "settleSeconds"), loose = (float)Of(walk, "looseSeconds");
            var stance = (int)Of(walk, "stance");
            var keep = (bool)Of(walk, "keepStance");
            float gone = 0f, last = 0f, arrived = -1f;
            Action<float> pose = w => { if (stance >= 0) who.Pose(stance, Mathf.Clamp01(w)); };
            pose(keep ? 1f : 0f);
            Vector3 heading;
            Tread(who, who.name + tag, held, length / walk.Speed * 2f + 6f, t =>
            {
                var dt = t - last;
                last = t;
                if (arrived < 0f)
                {
                    gone = Mathf.Min(length, gone + BuyerWalk.SpeedAt(length - gone, walk.Speed, slowFor, slowest) * dt);
                    who.transform.localPosition = BuyerWalk.Along(path, gone, out heading);
                    if (gone >= length) arrived = t;
                    return;
                }
                var stood = t - arrived;
                var leave = settle + 2f;
                if (!keep) pose(stood < leave ? stood / settle : 1f - (stood - leave) / loose);
                if (stood > leave + (keep ? 0f : loose))
                    who.transform.localPosition = BuyerWalk.Along(back, (stood - leave - (keep ? 0f : loose)) * walk.Speed, out heading);
            });
        }

        /// <summary>道筋を端から端まで歩き、止まる点では長くても 2 秒立ち、端で折り返して戻る</summary>
        static void TreadCrowd(PersonMotion who, CrowdWalk walk, bool held, string tag)
        {
            var points = (Vector3[])Of(walk, "points");
            var waits = (float[])Of(walk, "waits");
            var faces = (float[])Of(walk, "faces");
            var speed = (float)Of(walk, "speed");
            var root = who.transform;
            var parent = root.parent != null ? root.parent.rotation : Quaternion.identity;
            var count = points.Length;
            int at = 0, to = 1, turned = 0;
            float along = 0f, wait = 1f, last = 0f;
            var span = 2f * CrowdWalk.Length(points) / speed;
            foreach (var w in waits) span += 2f * Mathf.Min(2f, w);
            Tread(who, who.transform.parent.name + "_" + who.name + tag, held, Mathf.Min(120f, span + 6f), t =>
            {
                var dt = t - last;
                last = t;
                if (turned >= 2) return;
                if (wait > 0f) { wait -= dt; root.localPosition = points[at]; return; }
                var way = points[to] - points[at];
                var flat = parent * new Vector3(way.x, 0f, way.z);
                if (flat.sqrMagnitude > 1e-6f) root.rotation = Quaternion.LookRotation(flat);
                along += speed * dt;
                if (along >= way.magnitude)
                {
                    along = 0f;
                    var step = to > at ? 1 : -1;
                    at = to;
                    var end = at == 0 || at == count - 1;
                    wait = Mathf.Min(2f, at < waits.Length ? waits[at] : 0f);
                    if (end) { step = -step; turned++; wait = Mathf.Max(wait, 1f); }
                    if (wait > 0f && at < faces.Length && !float.IsNaN(faces[at])) root.rotation = parent * Quaternion.Euler(0f, faces[at], 0f);
                    to = Mathf.Clamp(at + step, 0, count - 1);
                    root.localPosition = points[at];
                    return;
                }
                root.localPosition = points[at] + way.normalized * along;
            });
        }

        /// <summary>記憶の男女を台で 2.6 m 歩かせて止め、2.5 秒立たせてから、来た道を戻らせる</summary>
        static void TreadStage(bool held, string tag)
        {
            var takes = (Transform[])Of(OpenDive(), "takes");
            var all = new[] { Copy(takes, 12, "Mother"), Copy(takes, 6, "Husband") };
            Build();
            foreach (var p in all) p.gameObject.SetActive(false);
            foreach (var who in all)
            {
                who.gameObject.SetActive(true);
                who.Life = 0f;
                Tread(who, "stage" + who.name + tag, held, 8.4f, t => who.transform.SetPositionAndRotation(
                    Stage + Vector3.forward * (2.6f * Mathf.SmoothStep(0f, 1f, (t - 1f) / 2.8f) - 1.2f * Mathf.Max(0f, t - 6.4f)), Quaternion.identity));
                who.gameObject.SetActive(false);
            }
        }
    }
}
