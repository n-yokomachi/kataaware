#if HALFAWARE_BENCH
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HalfAware
{
    /// <summary>
    /// ブラウザの自動の通しプレイの口。URL に <c>play=</c> があると <see cref="AutoPlay"/> を動かし、
    /// ログ・画面の保存・カーソルを掴むクリックを <c>[PLAY] …</c> の形でコンソールへ出す。受けるのは <c>tools/web-bench/play.mjs</c>。
    /// 場面ごとのフレームの時間は、計測と同じ <c>[BENCH]</c> の begin と end で数える
    /// </summary>
    public sealed class WebPlay : MonoBehaviour
    {
        static string first;
        static string stop;
        static int entered;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Begin()
        {
            var url = Application.absoluteURL;
            first = Argument(url, "play");
            if (first == null) return;
            stop = Argument(url, "stop");
            int cut;
            if (int.TryParse(Argument(url, "cut"), out cut)) AutoPlay.CutAt = cut;
            Application.runInBackground = true;
            AutoPlay.Write = line => Say("log " + line);
            AutoPlay.Shoot = name => Say("shot " + name);
            AutoPlay.Grab = () => Say("click");
            AutoPlay.Changed = Changed;
            AutoPlay.Begin();
            if (first == "Title") return;
            // 頭の場面を読み終えてから、始める場面へ移る。それまでは操作しない
            AutoPlay.Auto = false;
            var go = new GameObject("WebPlay");
            DontDestroyOnLoad(go);
            go.AddComponent<WebPlay>();
        }

        IEnumerator Start()
        {
            yield return new WaitForSecondsRealtime(1f);
            SceneMenu.Prepare(first);
            yield return SceneManager.LoadSceneAsync(SceneMenu.SceneOf(first));
            AutoPlay.Auto = true;
        }

        /// <summary>場面が替わるたびに計測を区切る。終わりの場面か、一周してタイトルへ戻った所で終わる</summary>
        static void Changed(string from, string to)
        {
            if (entered > 0) Bench("end", entered, from);
            entered++;
            if (to == stop || (to == "Title" && entered > 2))
            {
                AutoPlay.Auto = false;
                Say("done " + to);
                return;
            }
            Bench("begin", entered, to);
        }

        /// <summary>同じシーンへ二度入ることがある（夕方と朝の村）ので、入った順の番号を付ける</summary>
        static void Bench(string phase, int order, string name)
        {
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}",
                "[BENCH] {\"phase\":\"" + phase + "\",\"name\":\"" + order.ToString("00") + "_" + name + "\"}");
        }

        static void Say(string what)
        {
            Debug.LogFormat(LogType.Log, LogOption.NoStacktrace, null, "{0}", "[PLAY] " + what);
        }

        static string Argument(string url, string key)
        {
            var q = url != null ? url.IndexOf('?') : -1;
            if (q < 0) return null;
            foreach (var pair in url.Substring(q + 1).Split('&'))
                if (pair.StartsWith(key + "=", System.StringComparison.Ordinal)) return System.Uri.UnescapeDataString(pair.Substring(key.Length + 1));
            return null;
        }
    }
}
#endif
