#if HALFAWARE_BENCH
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// ブラウザで速さと画面を計測する道具。HALFAWARE_BENCH を付けて書き出したとき（<c>WebBuild.Bench</c>）だけ入る。公開する書き出しには入らない。
    ///
    /// URL に <c>?bench</c> があると動く。場面を順に読み、決めた位置にカメラを置いて、
    /// 計測の始まりと終わりを <c>[BENCH] {…}</c> の形でコンソールへ出す。
    /// 時間とドローコールの計測、画面の保存はブラウザの側（<c>tools/web-bench/run.mjs</c>）が行う。
    ///
    /// URL の引数:
    /// <c>only=alley</c> 名の頭が一致する位置だけ／<c>vary=noshadow,shadow25x2</c> 同じ位置で設定を変えた計測を追加（<see cref="Change"/>）。最後にそのままの形をもう一度測る（<c>+same</c>）／<c>settle=3</c> 計測の前に待つ秒数／<c>frames=180</c> 計測するフレーム数
    /// </summary>
    [DefaultExecutionOrder(20000)]
    public sealed class WebBench : MonoBehaviour
    {
        struct View
        {
            public string name;
            /// <summary><see cref="SceneMenu"/> の一覧の名</summary>
            public string entry;
            public Vector3 at;
            public float yaw;
            public float pitch;
            /// <summary>カメラを動かさず、場面が決めた画角のまま計測する</summary>
            public bool asIs;
            /// <summary>場面の動きが落ち着くまで、settle に加えて待つ秒数</summary>
            public float wait;
            /// <summary>場面の状態。セーブから戻すときと同じ JSON。車内を走行中の帯から始めるために使う</summary>
            public string state;
            /// <summary>冒頭の回想のカット。計測のあいだ、このカットの中だけを繰り返す。-1 なら回想ではない</summary>
            public int cut;

            public View(PrologueCut cut) : this("prologue_" + ((int)cut + 1).ToString("00") + "_" + cut, PrologueBeats.Scene)
            {
                this.cut = (int)cut;
            }

            public View(string name, string entry, float x, float y, float z, float yaw, float pitch)
            {
                this.name = name;
                this.entry = entry;
                at = new Vector3(x, y, z);
                this.yaw = yaw;
                this.pitch = pitch;
                asIs = false;
                wait = 0f;
                state = null;
                cut = -1;
            }

            public View(string name, string entry, float wait = 0f, string state = null)
            {
                this.name = name;
                this.entry = entry;
                at = Vector3.zero;
                yaw = 0f;
                pitch = 0f;
                asIs = true;
                this.wait = wait;
                this.state = state;
                cut = -1;
            }
        }

        static readonly View[] Views =
        {
            new View("title", "Title"),
            new View(PrologueCut.Called),
            new View(PrologueCut.Hands),
            new View(PrologueCut.City),
            new View(PrologueCut.Stopped),
            new View(PrologueCut.Flight),
            new View(PrologueCut.Parted),
            new View(PrologueCut.Cloud),
            new View(PrologueCut.Refuge),
            new View(PrologueCut.Fallen),
            new View(PrologueCut.Night),
            new View("room", "Room", 1.50f, 1.6f, -0.9f, -12f, 4f),
            new View("alley_wide", "Alley", 0f, 1.7f, -2.9f, 0f, -14f),
            new View("alley_play", "Alley"),
            new View("alley_start", "Alley", 0f, 1.65f, -2.9f, 0f, 4f),
            new View("alley_down", "Alley", 0f, 1.65f, 6f, 0f, 24f),
            new View("alley_back", "Alley", 0f, 1.65f, 22f, 240f, 0f),
            new View("alley_lane", "Alley", 0f, 1.65f, 35.5f, 240f, 0f),
            new View("alley_yard", "Alley", -23f, 1.65f, 35.5f, 165f, 0f),
            new View("alley_stall", "Alley", -28f, 1.65f, 41f, 150f, 0f),
            new View("connect", "Connect"),
            new View("dive", "Dive", 7.0f, 1.6f, -1.8f, 195f, -16f),
            new View("rest", "Rest"),
            new View("garden_evening", SceneMenu.Garden, -1.66f, 1.25f, 17.95f, 18f, 2f),
            new View("notice", "Notice"),
            new View("drive_garage", "Drive", 4.1f, 1.7f, -6.8f, 345f, 6f),
            new View("drive_city", "Drive", 4f, "{\"aboard\":true,\"band\":0}"),
            new View("drive_night", "Drive", 4f, "{\"aboard\":true,\"band\":1}"),
            new View("drive_dawn", "Drive", 4f, "{\"aboard\":true,\"band\":2}"),
            new View("village_lane", "Village", -44f, 1.6f, 0.4f, 80f, 0f),
            new View("village_arch", "Village", -3.85f, 1.6f, 20.6f, 12f, 6f),
            new View("village_terrace", "Village", 3.4f, 1.7f, 19.6f, 325f, 6f),
            new View("reunion", SceneMenu.Reunion, 4f),
            new View("ending", "Ending", 12f),
        };

        string only = string.Empty;
        string[] vary = new string[0];
        float settle = 3f;
        int frames = 180;

        bool placing;
        View view;
        DazeVolume daze;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Begin()
        {
            var url = Application.absoluteURL;
            if (string.IsNullOrEmpty(url) || url.IndexOf("bench", System.StringComparison.Ordinal) < 0) return;
            var go = new GameObject("WebBench");
            DontDestroyOnLoad(go);
            go.AddComponent<WebBench>().Read(url);
        }

        void Read(string url)
        {
            var q = url.IndexOf('?');
            if (q < 0) return;
            foreach (var pair in url.Substring(q + 1).Split('&'))
            {
                var eq = pair.IndexOf('=');
                if (eq < 0) continue;
                var key = pair.Substring(0, eq);
                var value = pair.Substring(eq + 1);
                if (key == "only") only = value;
                else if (key == "vary") vary = value.Split(',');
                else if (key == "settle") float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out settle);
                else if (key == "frames") int.TryParse(value, out frames);
            }
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            Say("ready", "", "\"screen\":\"" + Screen.width + "x" + Screen.height + "\",\"gpu\":\"" + SystemInfo.graphicsDeviceName.Replace('"', '\'')
                + "\",\"seconds\":" + Number(Time.realtimeSinceStartup));
            yield return new WaitForSecondsRealtime(1f);
            string entry = null;
            foreach (var v in Views)
            {
                if (only.Length > 0 && !v.name.StartsWith(only)) continue;
                if (v.entry != entry || v.state != null)
                {
                    entry = v.entry;
                    placing = false;
                    reel = null;
                    yield return Load(entry);
                }
                view = v;
                placing = !v.asIs;
                Quiet(!v.asIs);
                if (v.state != null) Put(v.state);
                Reel(v.cut);
                if (v.wait > 0f) yield return new WaitForSecondsRealtime(v.wait);
                yield return Measure(v.name);
                foreach (var change in vary)
                {
                    var back = Change(change);
                    if (back == null)
                    {
                        Say("skip", v.name + "+" + change, null);
                        continue;
                    }
                    yield return Measure(v.name + "+" + change);
                    back();
                }
                // 後から測った物ほど、読み込みの残りの仕事が終わっていて軽く出る。そのままの形をもう一度測り、差を読む時はこの二つの間を元の値にする
                if (vary.Length > 0) yield return Measure(v.name + "+same");
            }
            Say("done", "", null);
        }

        static IEnumerator Load(string entry)
        {
            SceneMenu.Prepare(entry);
            var from = Time.realtimeSinceStartup;
            Say("load", entry, null);
            SceneManager.LoadScene(SceneMenu.SceneOf(entry));
            yield return null;
            var loaded = Time.realtimeSinceStartup;
            yield return null;
            Say("loaded", entry, "\"load\":" + Number(loaded - from) + ",\"first\":" + Number(Time.realtimeSinceStartup - loaded));
        }

        IEnumerator Measure(string name)
        {
            var until = Time.realtimeSinceStartup + settle;
            while (Time.realtimeSinceStartup < until) yield return null;
            Say("begin", name, Counts());
            for (var i = 0; i < frames; i++) yield return null;
            Say("end", name, null);
            // ブラウザの側が画面を保存し、GPU の時間の結果を受け取る間
            for (var i = 0; i < 12; i++) yield return null;
        }

        /// <summary>UI を隠し、歩く操作を止める。カメラを決めた位置に置いて計測するあいだだけ</summary>
        static void Quiet(bool on)
        {
            var lens = FindFirstObjectByType<UiLens>();
            if (lens != null)
                foreach (var c in lens.GetComponentsInChildren<Canvas>(true)) c.enabled = !on;
            var player = FindFirstObjectByType<PlayerController>();
            if (player != null && on)
            {
                player.CanMove = false;
                player.CanLook = false;
            }
        }

        /// <summary>場面を途中の状態に置く。セーブから戻すときと同じ口を使う</summary>
        static void Put(string state)
        {
            var drive = FindFirstObjectByType<DriveDirector>();
            if (drive != null) drive.Restore(state);
        }

        PrologueDirector reel;
        float reelFrom;

        /// <summary>
        /// 回想を、決めたカットの中だけで流す。回想は時計で先へ進むので、放っておくと計測の途中で次のカットへ替わる。
        /// 自分の時計を止めて（Update を切って）、絵だけをこちらから進める。音は鳴らさない
        /// </summary>
        void Reel(int cut)
        {
            reel = null;
            if (cut < 0) return;
            var found = FindFirstObjectByType<PrologueDirector>();
            if (found == null) return;
            found.enabled = false;
            reel = found;
            reelFrom = Time.realtimeSinceStartup;
        }

        void Update()
        {
            if (reel == null) return;
            var cut = (PrologueCut)view.cut;
            var length = PrologueBeats.Length(cut) - 0.05f;
            reel.Apply(PrologueBeats.From(cut) + Mathf.Repeat(Time.realtimeSinceStartup - reelFrom, length));
        }

        void LateUpdate()
        {
            if (!placing) return;
            // 目覚めの眩暈が残っていると、画面がぼけて見比べられない
            if (daze == null) daze = FindFirstObjectByType<DazeVolume>();
            if (daze != null) daze.Clear();
            var eye = Camera.main;
            if (eye == null) return;
            eye.transform.SetPositionAndRotation(view.at, Quaternion.Euler(view.pitch, view.yaw, 0f));
        }

        // ---- 設定を変えて比べる ------------------------------------------------------

        /// <summary>設定をひとつ変え、元へ戻す手続きを返す。その場面に当たる物が無ければ null</summary>
        static System.Action Change(string what)
        {
            var asset = UniversalRenderPipeline.asset;
            if (asset == null) return null;
            if (what == "noshadow")
            {
                var kept = asset.shadowDistance;
                asset.shadowDistance = 0f;
                return () => asset.shadowDistance = kept;
            }
            if (what.StartsWith("shadow"))
            {
                // shadow25x2 なら、影を 25 m まで、カスケード 2 段で落とす
                var parts = what.Substring(6).Split('x');
                int metres, steps;
                if (parts.Length != 2 || !int.TryParse(parts[0], out metres) || !int.TryParse(parts[1], out steps)) return null;
                var distance = asset.shadowDistance;
                var cascades = asset.shadowCascadeCount;
                asset.shadowDistance = metres;
                asset.shadowCascadeCount = steps;
                return () =>
                {
                    asset.shadowDistance = distance;
                    asset.shadowCascadeCount = cascades;
                };
            }
            if (what == "skin")
            {
                // 止まっている体も毎フレーム計算する（StillSkin を入れる前と同じ）
                StillSkin.Off = true;
                return () => StillSkin.Off = false;
            }
            if (what == "nocopy")
            {
                var opaque = asset.supportsCameraOpaqueTexture;
                var depth = asset.supportsCameraDepthTexture;
                asset.supportsCameraOpaqueTexture = false;
                asset.supportsCameraDepthTexture = false;
                return () =>
                {
                    asset.supportsCameraOpaqueTexture = opaque;
                    asset.supportsCameraDepthTexture = depth;
                };
            }
            if (what.StartsWith("scale"))
            {
                int n;
                if (!int.TryParse(what.Substring(5), out n) || n < 1) return null;
                var kept = asset.renderScale;
                asset.renderScale = 1f / n;
                return () => asset.renderScale = kept;
            }
            if (what.StartsWith("feature"))
            {
                var name = what.Substring(7);
                foreach (var data in asset.rendererDataList)
                    foreach (var f in data.rendererFeatures)
                    {
                        if (f == null || f.name != name || !f.isActive) continue;
                        f.SetActive(false);
                        return () => f.SetActive(true);
                    }
                return null;
            }
            if (what == "nocrowd")
            {
                var crowd = GameObject.Find("Alley/Crowd");
                if (crowd == null) return null;
                crowd.SetActive(false);
                return () => crowd.SetActive(true);
            }
            if (what == "nospot")
            {
                // 平行光のほかの灯りの影だけを切る。影を落とす物を灯りごとに描き直す分の重さを読む
                var cast = new List<KeyValuePair<Light, LightShadows>>();
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional || l.shadows == LightShadows.None) continue;
                    cast.Add(new KeyValuePair<Light, LightShadows>(l, l.shadows));
                    l.shadows = LightShadows.None;
                }
                if (cast.Count == 0) return null;
                return () =>
                {
                    foreach (var c in cast) if (c.Key != null) c.Key.shadows = c.Value;
                };
            }
            if (what == "nolight")
            {
                var off = new List<Light>();
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type == LightType.Directional || !l.enabled) continue;
                    l.enabled = false;
                    off.Add(l);
                }
                if (off.Count == 0) return null;
                return () =>
                {
                    foreach (var l in off) if (l != null) l.enabled = true;
                };
            }
            return null;
        }

        // ---- 書き出し ----------------------------------------------------------------

        /// <summary>視界に入っている物の数。ドローコールの内訳を読むため</summary>
        static string Counts()
        {
            var lights = 0;
            foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) if (l.isActiveAndEnabled) lights++;
            int skinned = 0, plain = 0;
            foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (!r.isVisible) continue;
                if (r is SkinnedMeshRenderer) skinned++;
                else plain++;
            }
            return "\"lights\":" + lights + ",\"visible\":" + plain + ",\"skinned\":" + skinned
                + ",\"heapMB\":" + Number(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576f)
                + ",\"scale\":" + Number(UniversalRenderPipeline.asset != null ? UniversalRenderPipeline.asset.renderScale : 1f);
        }

        static string Number(float v)
        {
            return v.ToString("0.####", CultureInfo.InvariantCulture);
        }

        static void Say(string phase, string name, string more)
        {
            var sb = new StringBuilder("[BENCH] {\"phase\":\"").Append(phase).Append("\",\"name\":\"").Append(name).Append('"');
            if (!string.IsNullOrEmpty(more)) sb.Append(',').Append(more);
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", sb.Append('}').ToString());
        }
    }
}
#endif
