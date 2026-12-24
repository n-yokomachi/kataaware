using UnityEngine;

namespace HalfAware
{
    /// <summary>
    /// 道と沿道を流す。車は原点に置いたままで、世界の方を手前へ送る。
    ///
    /// タイルは組み立てのときに作って渡してもらう。ここでは位置だけ動かす。
    /// 沿道はタイルの子にはせず、帯ごとの入れ物に分けて持つ。
    /// 子にすると帯の出し分けがタイルの数だけ増えるうえ、
    /// 入れ物を切り替えるだけでは済まなくなる。
    /// 入れ物の中身を道と同じ環に乗せれば、継ぎ目は勝手に揃う。
    ///
    /// 対向車だけは同じ環に乗せない。すれ違う車は自分の速さと相手の速さの和で
    /// 近づいてくるので、道と同じ速さで流すと隣を並んで走っているように見える。
    ///
    /// 手動で運転する帯では、車が道の上で左右へ動いた量と向き（<see cref="Lateral"/> と <see cref="Heading"/>）を受け取り、
    /// 道と沿道と対向車の入れ物を逆へ動かして見せる。車と車に付いた灯りは動かさない。
    ///
    /// 道の曲がり（<see cref="Bend"/>）を受け取った帯では、タイルと沿道と対向車の区切りを曲がった線に沿って横へずらす。
    /// 区切りは前後の位置を真っ直ぐな道のまま保ち、手前の端と奥の端が線の上に乗るように横へ歪める（<see cref="RoadSkew"/>）。
    /// 端は横へ動くだけなので隣の区切りと隙間も重なりも無く繋がる。車の所の道の向きはいつも前を向く。
    /// 歪めている間は区切りに回転と拡大が入り、区切りの直下の子に逆の回転が入る。区切り自身のメッシュは代わりの子が描く。
    ///
    /// 沿道の区切りに載っている物を1つだけ環から外して置ける（<see cref="Stand"/>）。
    /// 環の区切りは道の奥へ回ってきた所で初めて出るが、外した物は霧の奥から走った分だけ近づいてくる。場面8の村の入口が使う。
    ///
    /// 車体の傾き（<see cref="Roll"/>）を受け取った帯では、道と沿道と対向車の入れ物を車の前後の軸で回して見せる。
    ///
    /// 車体の揺れもここが出す。走った距離を持っているのがここだけで、
    /// 揺れの位相はその距離から取るため。場面 8 では EyeSway を付けないので、
    /// PlayerController.EyeOffset を書くのはここひとつだけになる。
    ///
    /// 実行順を -20 に置くのは、PlayerController（-10）がそのフレームの EyeOffset を
    /// 読む前に書き終えるため。既定の 0 のままだと揺れが 1 フレーム遅れる。
    /// EyeSway と同じ順で、DriveDirector（-5）より先に走る
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public sealed class DriveWorld : MonoBehaviour
    {
        [Tooltip("道のタイル。環にして流す。i 番目が環の i 番目の枠に入るので、並べ替えると道の出方が変わる")]
        [SerializeField] Transform[] tiles = new Transform[0];
        [Tooltip("タイル 1 枚の長さ。m。mesh の z 方向の長さとぴったり同じにする。ずれると継ぎ目に隙間が開く")]
        [SerializeField] float tileLength = 20f;
        [Tooltip("車の後ろのどこまで残すか。負の値")]
        [SerializeField] float behind = -30f;
        [Tooltip("帯ごとの沿道。今の帯のものだけ出す。中身はタイルと同じ枚数に割って並べる")]
        [SerializeField] Transform[] roadsides = new Transform[0];
        [Tooltip("対向車。帯ごとの入れ物。中身は沿道と同じく区切りに割る")]
        [SerializeField] Transform[] oncoming = new Transform[0];
        [Tooltip("対向車が流れる速さ。帯の速さで走っている時に道の何倍の速さで流れるか。1 だと並んで走っているように見える。" +
            "対向車が自分で進む速さは帯の速さ（Cruise）から決まる。こちらが速さを落としても対向車は同じ速さで来続ける")]
        [SerializeField] float oncomingRate = 2.2f;

        [Header("揺れ")]
        [Tooltip("揺れの幅。m。舗装はごく小さく、未舗装は粗く。組み直すと BuildDrive.Shake に戻る")]
        [SerializeField] float shake = 0.004f;
        [Tooltip("揺れの速さ。走った距離に掛ける。1.0 で基本の波長がおよそ 6.3 m。" +
            "組み直すと BuildDrive.ShakeRate に戻る")]
        [SerializeField] float shakeRate = 1.0f;
        [Tooltip("止まったままの震えが位相を進める速さ。m/s 相当。" +
            "揺れの位相は本来なら走った距離から取るが、止まっているあいだは距離が進まない。" +
            "組み直すと BuildDrive.IdleRate に戻る")]
        [SerializeField] float idleRate = 7f;
        [Tooltip("ずれを渡す先")]
        [SerializeField] PlayerController player;

        /// <summary>走る速さ。m/s。0 で止まる</summary>
        public float Speed { get; set; }

        /// <summary>
        /// 帯の速さ。m/s。対向車が自分で進む速さの元になる（<see cref="Gain"/>）。
        /// 0以下なら <see cref="Speed"/> と同じと読む。その時の対向車は走った距離だけで流れる
        /// </summary>
        public float Cruise { get; set; }

        /// <summary>路面の粗さ。1 が舗装、未舗装はもっと大きい。車体の揺れ幅に掛かる</summary>
        public float Rough { get; set; }

        /// <summary>走り出したか。乗り込むまでは動かさない</summary>
        public bool Rolling { get; set; }

        /// <summary>
        /// エンジンだけ掛かっている震え。<see cref="Rough"/> と同じ扱いで、0で震えない。
        ///
        /// 路面の揺れに重ねて出すので、走っているあいだは0にしておく。重ねたままにすると二重に揺れる。
        /// 手動で運転する帯だけは、速さが落ちるのに合わせて <see cref="DriveDirector"/> が上げる
        /// </summary>
        public float Idling { get; set; }

        /// <summary>車が舗装の左車線の位置から右へ動いた量。m。道と沿道と対向車をこの分だけ左へ動かす</summary>
        public float Lateral { get; set; }

        /// <summary>車が道に対して右へ向いた角。度。道と沿道と対向車を車の位置を軸にこの分だけ左へ回す</summary>
        public float Heading { get; set; }

        /// <summary>
        /// 車体が右へ傾いた角。度。道と沿道と対向車を車の前後の軸でこの分だけ回す。右へ傾くと景色は右が上がって見える。
        /// 空と遠景は回さない
        /// </summary>
        public float Roll { get; set; }

        /// <summary>目の位置に追加するずれ。m。加速やハンドルで体が傾く分。揺れに重ねて渡す</summary>
        public Vector3 Lean { get; set; }

        /// <summary>
        /// 道の曲がり。距離は <see cref="Travelled"/> で読む。null なら真っ直ぐな道。
        /// null へ戻すと歪めた区切りを組み立てた時の形へ戻す。道のタイルはどの帯でも同じ物を使うので歪めたまま次の帯へ渡さない
        /// </summary>
        public RoadBend Bend
        {
            get { return bend; }
            set
            {
                if (value == null && bend != null) Straighten();
                bend = value;
            }
        }

        /// <summary>今の帯に入ってから走った距離。帯を跨ぐと 0 に戻る。揺れがこれを位相に使う</summary>
        public float Travelled { get; private set; }

        /// <summary>今出している沿道の帯の番号。乗る前は -1</summary>
        public int Band { get; private set; } = -1;

        /// <summary>今出している沿道。道と同じ環に乗せるので Place が面倒を見る</summary>
        Transform dressed;

        /// <summary>今出している沿道の区切り。帯を出した時の子の並び。環から外した物を載せる区切り（<see cref="apart"/>）は入らない</summary>
        Transform[] ring = new Transform[0];

        /// <summary>今出している対向車。道より速い環に乗せる</summary>
        Transform rushing;

        /// <summary>
        /// 環から外した物を載せる区切り。今出している沿道の子にするが環には数えない。外していなければ null。
        /// シーンには保存しない
        /// </summary>
        Transform apart;

        /// <summary><see cref="apart"/> に載せた物と、それが元いた区切り</summary>
        Transform apartHeld;
        Transform apartHome;

        /// <summary><see cref="apart"/> の頭の距離。m。<see cref="Travelled"/> と同じく今の帯に入った所から測る</summary>
        float apartAt;

        /// <summary>走った距離を水の面（HalfAware/Sea）へ渡す名前。きらめきの升目を道と一緒に流すため</summary>
        static readonly int Road = Shader.PropertyToID("_HaRoad");

        readonly RoadShake bump = new RoadShake();

        /// <summary>エンジンの震え。路面の揺れとは位相の元が違うので別に持つ</summary>
        readonly RoadShake hum = new RoadShake();

        /// <summary>道と沿道と対向車の入れ物の、組み立てた時の位置と向き</summary>
        struct Rest
        {
            public Transform at;
            public Vector3 position;
            public Quaternion rotation;
        }

        /// <summary>左右へ動かす入れ物。最初に並べる時に拾う</summary>
        Rest[] rests;

        /// <summary>歪めた区切りの組み立てた時の形。区切り自身と直下の子の位置と向きを持つ</summary>
        sealed class Laid
        {
            public Rest slice;
            public Vector3 scale;
            public Rest[] parts;

            /// <summary>区切り自身のレンダラー。歪めている間は止めて <see cref="stand"/> に描かせる。区切り自身がメッシュを持たなければ null</summary>
            public MeshRenderer own;

            /// <summary>区切り自身のメッシュを代わりに描く子。歪めている間だけ居る</summary>
            public GameObject stand;
        }

        RoadBend bend;

        /// <summary>歪めた区切り。初めて歪める時に組み立てた時の形を覚える。曲がりを外す時に戻す</summary>
        readonly System.Collections.Generic.Dictionary<Transform, Laid> laid = new System.Collections.Generic.Dictionary<Transform, Laid>();

        /// <summary>止まったままの震えの位相。時間で進める。走っているあいだは触らない</summary>
        float idlePhase;

        /// <summary>対向車の環を流す距離に追加する分。m。帯の速さより遅く走った間に対向車が自分で進んだ距離</summary>
        float lead;

        void Awake()
        {
            if (player == null) Debug.LogError("DriveWorld: player が未接続。揺れを渡せない", this);
        }

        void Update()
        {
            if (Rolling)
            {
                Travelled += Speed * Time.deltaTime;
                lead += Gain(oncomingRate, Cruise, Speed, Time.deltaTime);
                Place();
            }
            // **位相を時間で進める。** RoadShake は走った距離を位相に使うが、
            // 止まっているあいだ距離は進まない。そのまま渡すと震えが凍りつく
            if (Idling > 0f) idlePhase += idleRate * Time.deltaTime;
            Shake();
        }

        /// <summary>
        /// 目の位置のずれを渡す。自分で eye.localPosition を書かないのは、
        /// PlayerController が毎フレームそこを書き直しているため。直に触ると
        /// 上書きされるか、こちらが勝った場合は EyeHeight を初回の値で固めてしまう
        /// （<see cref="EyeSway"/> の説明文と同じ理由）。
        ///
        /// 走っていない間は粗さ 0 で渡す。ガレージを歩いているあいだ、
        /// 止まっている車の揺れを目に足さない
        /// </summary>
        void Shake()
        {
            if (player == null) return;
            bump.Tick(Travelled, Rolling ? Rough : 0f, shake, shakeRate);
            hum.Tick(idlePhase, Idling, shake, shakeRate);
            player.EyeOffset = bump.Offset + hum.Offset + Lean;
        }

        /// <summary>今の走行距離で、道と沿道と対向車を並べ直す</summary>
        public void Place()
        {
            Shader.SetGlobalFloat(Road, Travelled);
            for (var i = 0; i < tiles.Length; i++) Slide(tiles[i], i, tiles.Length, Travelled);
            // 沿道は出ている帯のぶんだけ。道と同じ環に乗せるので、道との継ぎ目がずれない。
            // 環から外した物は道なりの決まった距離に置く
            for (var i = 0; i < ring.Length; i++) Slide(ring[i], i, ring.Length, Travelled);
            if (apart != null) Lay(apart, apartAt - Travelled);
            // 対向車だけは別の環。速く流さないと、並んで走っているように見える
            if (rushing != null)
            {
                var m = rushing.childCount;
                for (var i = 0; i < m; i++) Slide(rushing.GetChild(i), i, m, Travelled * oncomingRate + lead);
            }
            Veer();
        }

        /// <summary>
        /// 対向車の環を流す距離に追加する分が dt 秒で増える量。m。
        /// 対向車は帯の速さ cruise の (rate - 1) 倍で自分から来る。こちらが speed で走ると走った距離に rate を掛けた分との差がこれになる。
        /// 帯の速さで走っている間は0になる。止まっている間も対向車は流れ続ける。cruise が0以下なら0
        /// </summary>
        public static float Gain(float rate, float cruise, float speed, float dt)
        {
            return cruise > 0f ? (rate - 1f) * (cruise - speed) * dt : 0f;
        }

        /// <summary>
        /// 車が左右へ動いた量と向きと傾きの分だけ、道と沿道と対向車の入れ物を逆へ動かす。
        /// 入れ物は帯ごとに分かれているので、伏せてある帯の物も同じ形にしておく。出した時に前の帯の形が残らない
        /// </summary>
        void Veer()
        {
            if (rests == null) rests = Rests();
            // 向きを変えた後に、車の前後の軸で傾ける
            var turn = Quaternion.Euler(0f, 0f, Roll) * Quaternion.Euler(0f, -Heading, 0f);
            var shift = Vector3.left * Lateral;
            for (var i = 0; i < rests.Length; i++)
            {
                var rest = rests[i];
                if (rest.at == null) continue;
                rest.at.localPosition = turn * (rest.position + shift);
                rest.at.localRotation = turn * rest.rotation;
            }
        }

        /// <summary>道の入れ物（タイルの親）と帯ごとの沿道と対向車の入れ物を、今の位置と向きと一緒に拾う</summary>
        Rest[] Rests()
        {
            var found = new System.Collections.Generic.List<Rest>();
            if (tiles.Length > 0 && tiles[0] != null) Keep(found, tiles[0].parent);
            for (var i = 0; i < roadsides.Length; i++) Keep(found, roadsides[i]);
            for (var i = 0; i < oncoming.Length; i++) Keep(found, oncoming[i]);
            return found.ToArray();
        }

        /// <summary>この物自身（道と沿道を流す側の根）は動かさない。車も一緒に動いてしまう</summary>
        void Keep(System.Collections.Generic.List<Rest> found, Transform at)
        {
            if (at == null || at == transform) return;
            found.Add(Pose(at));
        }

        /// <summary>
        /// 環の i 番目の枠へ置く。x と y は組み立てのときのまま残すので、
        /// 車線のずらしや路面の反りは組み立て側で決められる。
        /// 距離を外から渡すのは、対向車だけ別の速さで流すため
        /// </summary>
        void Slide(Transform what, int i, int n, float travelled)
        {
            if (what == null) return;
            Lay(what, RoadRing.Slot(i, n, tileLength, travelled, behind));
        }

        /// <summary>
        /// 区切り what を、頭が車から道なりに z m先へ来る所に置く。道が曲がっていれば曲がった線に沿って歪める。
        /// 環の外の距離でも同じ線から端を取るので、環の区切りと同じ所に置けば同じ形になる
        /// </summary>
        void Lay(Transform what, float z)
        {
            if (bend == null)
            {
                var at = what.localPosition;
                what.localPosition = new Vector3(at.x, at.y, z);
                return;
            }
            // 手前の端と奥の端を曲がった線の横の位置へ合わせる。隣の区切りも同じ線から端を取るので端どうしが合う
            var rest = Rested(what);
            var near = bend.Shift(Travelled, Travelled + z);
            var far = bend.Shift(Travelled, Travelled + z + tileLength);
            float outer, inner;
            Vector3 scale;
            RoadSkew.Split((far - near) / tileLength, out outer, out scale, out inner);
            what.localPosition = new Vector3(rest.slice.position.x + near, rest.slice.position.y, z);
            what.localRotation = Quaternion.Euler(0f, outer, 0f);
            what.localScale = scale;
            var turn = Quaternion.Euler(0f, inner, 0f) * rest.slice.rotation;
            for (var c = 0; c < rest.parts.Length; c++)
            {
                var part = rest.parts[c];
                if (part.at == null) continue;
                part.at.localPosition = turn * part.position;
                part.at.localRotation = turn * part.rotation;
            }
        }

        /// <summary>
        /// 区切りの組み立てた時の形。初めて歪める時に覚える。区切りは拡大していない物として扱う。
        /// 直下の子は覚えた時に居た物だけを動かす。後から入れた子は歪みの逆の回転を受けない。
        ///
        /// 区切り自身がメッシュを描いている時は同じメッシュを描く子を作って区切り自身のレンダラーを止める。
        /// 歪みは区切りの回転と拡大に子の回転を重ねて作るので、区切り自身のメッシュは子の分の回転を受けられない
        /// </summary>
        Laid Rested(Transform what)
        {
            Laid rest;
            if (laid.TryGetValue(what, out rest)) return rest;
            var kids = what.childCount;
            var own = what.GetComponent<MeshRenderer>();
            var shape = what.GetComponent<MeshFilter>();
            var drawn = own != null && own.enabled && shape != null && shape.sharedMesh != null;
            rest = new Laid
            {
                slice = Pose(what),
                scale = what.localScale,
                parts = new Rest[kids + (drawn ? 1 : 0)],
            };
            for (var c = 0; c < kids; c++) rest.parts[c] = Pose(what.GetChild(c));
            if (drawn)
            {
                rest.own = own;
                rest.stand = Stand(what, shape.sharedMesh, own);
                rest.parts[kids] = Pose(rest.stand.transform);
                own.enabled = false;
            }
            laid.Add(what, rest);
            return rest;
        }

        /// <summary>区切り自身のメッシュを同じ見た目で描く子を作る。区切りの原点に重ねて置く。シーンには保存しない</summary>
        static GameObject Stand(Transform slice, Mesh mesh, MeshRenderer own)
        {
            var go = new GameObject(slice.name + "Skewed") { hideFlags = HideFlags.DontSave, layer = slice.gameObject.layer };
            go.transform.SetParent(slice, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var copy = go.AddComponent<MeshRenderer>();
            copy.sharedMaterials = own.sharedMaterials;
            copy.shadowCastingMode = own.shadowCastingMode;
            copy.receiveShadows = own.receiveShadows;
            copy.lightProbeUsage = own.lightProbeUsage;
            copy.reflectionProbeUsage = own.reflectionProbeUsage;
            copy.renderingLayerMask = own.renderingLayerMask;
            return go;
        }

        static Rest Pose(Transform at)
        {
            return new Rest { at = at, position = at.localPosition, rotation = at.localRotation };
        }

        /// <summary>歪めた区切りと直下の子を組み立てた時の形へ戻す。前後の位置は次に並べる時に決まる</summary>
        void Straighten()
        {
            foreach (var rest in laid.Values)
            {
                var slice = rest.slice.at;
                if (slice == null) continue;
                slice.localPosition = new Vector3(rest.slice.position.x, rest.slice.position.y, slice.localPosition.z);
                slice.localRotation = rest.slice.rotation;
                slice.localScale = rest.scale;
                for (var c = 0; c < rest.parts.Length; c++)
                {
                    var part = rest.parts[c];
                    if (part.at == null) continue;
                    part.at.localPosition = part.position;
                    part.at.localRotation = part.rotation;
                }
                if (rest.own != null) rest.own.enabled = true;
                if (rest.stand == null) continue;
                if (Application.isPlaying) Destroy(rest.stand);
                else DestroyImmediate(rest.stand);
            }
            laid.Clear();
        }

        /// <summary>
        /// 今出している沿道の区切りに載っている held を環から外して、今の帯に入ってから at m走った所へ置く。そこから先は走った分だけ近づく。
        /// 環の区切りに載せたままの物は道の奥へ回ってきた所でいきなり出る。外した物は霧の奥に置けるので少しずつ見えてくる。
        ///
        /// 置く距離は区切りの長さの倍数へ切り上げる。沿道の地面は区切りごとに同じ形を繰り返すので、倍数の所なら元の区切りと同じ地面の上に立つ。
        /// 道が曲がっていれば環の区切りと同じ線に沿って歪める。
        ///
        /// 置いた距離を返す。外せるのは1つだけで、もう外してある時と held が今出している沿道の区切りの直下に無い時は何もせず負の値を返す。
        /// 帯を替えると元の区切りへ戻る（<see cref="Dress"/>）
        /// </summary>
        public float Stand(Transform held, float at)
        {
            if (dressed == null || held == null || apart != null) return -1f;
            var home = held.parent;
            if (home == null || home.parent != dressed) return -1f;
            // 歪めた形を組み立てた時の形へ戻してから載せ替える。下の Place が新しい親子で歪みを覚え直す
            Straighten();
            var go = new GameObject(home.name + "Apart") { hideFlags = HideFlags.DontSave, layer = home.gameObject.layer };
            apart = go.transform;
            apart.SetParent(dressed, false);
            apart.localPosition = home.localPosition;
            apart.localRotation = home.localRotation;
            apart.localScale = home.localScale;
            apartHeld = held;
            apartHome = home;
            held.SetParent(apart, false);
            apartAt = Mathf.Ceil(at / tileLength) * tileLength;
            Place();
            return apartAt;
        }

        /// <summary>環から外した物を元の区切りへ戻す。外していなければ何もしない</summary>
        void Gather()
        {
            if (apart == null) return;
            Straighten();
            if (apartHeld != null && apartHome != null) apartHeld.SetParent(apartHome, false);
            if (Application.isPlaying) Destroy(apart.gameObject);
            else DestroyImmediate(apart.gameObject);
            apart = null;
            apartHeld = null;
            apartHome = null;
        }

        /// <summary>which 番目の帯の沿道と対向車だけ出す。-1 でどれも出さない。環から外した物は元の区切りへ戻す</summary>
        public void Dress(int which)
        {
            Gather();
            Band = which;
            dressed = Only(roadsides, which);
            rushing = Only(oncoming, which);
            ring = new Transform[dressed != null ? dressed.childCount : 0];
            for (var i = 0; i < ring.Length; i++) ring[i] = dressed.GetChild(i);
        }

        /// <summary>which 番目だけ出して、それを返す。-1 でどれも出さない</summary>
        static Transform Only(Transform[] row, int which)
        {
            Transform lit = null;
            for (var i = 0; i < row.Length; i++)
            {
                if (row[i] == null) continue;
                var on = i == which;
                row[i].gameObject.SetActive(on);
                if (on) lit = row[i];
            }
            return lit;
        }

        /// <summary>
        /// 頭から走り直す。帯を跨ぐときに距離を戻すと、沿道の並びも頭から出る。
        /// 明けたときの見え方が毎回同じになるので、オーナーが目で決めた画が再現する
        /// </summary>
        public void Rewind()
        {
            Travelled = 0f;
            lead = 0f;
            Place();
        }
    }
}
