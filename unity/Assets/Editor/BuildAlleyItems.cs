using UnityEditor;
using UnityEngine;
using HalfAware.EditorTools.Rocketbox;

namespace HalfAware.EditorTools
{
    /// <summary>
    /// 場面 2 の「調べる対象」と、売り買いに出てくる物を立てる。
    /// 通りの板、小路の口の表示板、自分の露店の看板とテーブル、
    /// テーブルに並べるチップ、買い手が置いていく煙草、買い手そのもの、売るときに立つ場所。
    ///
    /// 位置はここ（シーン）、文はアセット（台詞の原稿から写す。HalfAware/Apply the scenario (alley)、AlleyScenario）、
    /// 読み順と売り買いの進行は AlleyDirector が持つ。BuildAlley から呼ぶ
    /// </summary>
    public static class BuildAlleyItems
    {
        const string ScriptPath = "Assets/Data/AlleyScript.asset";

        /// <summary>
        /// 板を読める距離。判定は 3D の距離と、視線から 0.7 rad の円錐で取る。
        /// 板は目の高さに掛かっているので、近づいて向けば拾える
        /// </summary>
        const float SignRadius = 5.5f;
        const float BoardRadius = 3.2f;
        const float TableRadius = 2.6f;

        /// <summary>板の判定点を、読む人の居る側へ引き出す距離</summary>
        const float ReadReach = 0.75f;

        /// <summary>壁と平行に近づく板で、ピンを横へ寄せる距離</summary>
        const float BoardAside = 1.30f;

        /// <summary>
        /// 案内の矢から、小道の内側へピンを出すずれ。
        /// 矢は歩道の上へ突き出していて、正面に置くと板の裏になる。
        /// 小道（x は -4.3 より西、z 33.1〜36.9）の口へ飛び出させる
        /// </summary>
        /// <summary>
        /// 案内の矢からピンを出すずれ。
        ///
        /// 通りを北へ歩いて近づくので、進む先から見て板の横に出す。
        /// 小道の側へ出すと、通りを歩いている間は目に入らない。
        /// 高さも板（3.05）から目線の辺りまで下げる
        /// </summary>
        static readonly Vector3 LaneSide = new Vector3(1.15f, -0.82f, -0.35f);

        public static void Build(Transform root)
        {
            var script = AssetDatabase.LoadAssetAtPath<RoomScript>(ScriptPath);
            if (script == null)
            {
                Debug.LogWarning("場面 2 の文面が無い。先に HalfAware/Apply the scenario (alley) を走らせる");
                return;
            }
            var parent = Child(root, "Items");
            Clear(parent);

            var signs = 0;
            for (var i = 0; i < BuildAlley.StreetSignCount && i < AlleyIds.Signs; i++)
            {
                var board = Find(root, "Boards/StreetSign" + i);
                if (board == null) continue;
                // 一度読んだ板はそれで終わり。段は 5 つしか無いので、
                // 同じ板を何度も読めると最後の段を繰り返すだけになる
                Put(parent, "Sign" + i, ReadFrom(board), script, AlleyIds.Sign(i), SignRadius, false, true);
                signs++;
            }

            // 小路の口の表示板。ピンは板の正面ではなく、
            // 小路の内側へ飛び出す位置に置く。正面だと板の裏になって見えない
            var yardBoard = Find(root, "Boards/SignYardArrow");
            if (yardBoard != null)
                Put(parent, "YardBoard", yardBoard.position + LaneSide,
                    script, AlleyIds.Board, BoardRadius, false, true);

            var stallSign = Find(root, "Boards/SignMemories");
            if (stallSign != null) Put(parent, "StallSign", ReadFrom(stallSign), script, AlleyIds.StallSign, BoardRadius, false, true);

            Stall(parent, script);

            Wire(root, script);
            Echo();
            Rise();
            Debug.Log(string.Format("場面 2 の対象を立てた。通りの板 {0} 枚、チップ {1} 枚、煙草 {2} 個、買い手 {3} 人",
                signs, MarketSale.Chips, Smokes.Length, Buyers.Length));
        }

        /// <summary>
        /// 板の判定点。板は壁に貼ってあるので、読む人の居る側へ少し引き出す。
        /// BuildAlley の Board は絵の乗る面を -forward に向けているので、そちらが読む側
        /// </summary>
        static Vector3 ReadFrom(Transform board)
        {
            return ReadFrom(board, 0f);
        }

        /// <summary>
        /// 横へ sideways だけずらした判定点。board.right の向きに測る。
        ///
        /// 壁と平行に歩いて近づく板は、正面に置くと板そのものの陰にピンが入って見えない。
        /// 歩いてくる側へ寄せておくと、手前から目に入る
        /// </summary>
        static Vector3 ReadFrom(Transform board, float sideways)
        {
            return ReadFrom(board, sideways, ReadReach);
        }

        /// <summary>前へ出す距離も指定する</summary>
        static Vector3 ReadFrom(Transform board, float sideways, float reach)
        {
            return board.position - board.forward * reach + board.right * sideways;
        }

        /// <summary>自分の露店。テーブル・チップ・煙草・買い手・売るときに立つ場所</summary>
        static void Stall(Transform parent, RoomScript script)
        {
            var yaw = BuildAlley.MyStallYaw;
            var spin = Quaternion.Euler(0f, yaw, 0f);
            var at = new Vector3(BuildAlley.MyStallX, 0f, BuildAlley.MyStallZ);

            // テーブルの天面は 0.81。手前の縁の少し上に置く。
            // 天面に合わせるとピンが卓に埋まって見えない
            Put(parent, "Table", at + spin * new Vector3(0f, 1.06f, -0.62f),
                script, AlleyIds.Table, TableRadius, true, true);

            var chips = Child(parent, "Chips");
            Chips = new GameObject[MarketSale.Chips];
            for (var i = 0; i < Chips.Length; i++)
            {
                var slot = (i - (Chips.Length - 1) * 0.5f) * 0.098f;
                Chips[i] = Chip(chips, "Chip" + i,
                    at + spin * new Vector3(slot, 0.812f, -0.40f),
                    spin * Quaternion.Euler(0f, i % 2 == 0 ? 6f : -7f, 0f));
            }

            // 買い手 B が置いていく煙草。
            // 並べるのではなく、人が卓に置くとおりに 3 × 2 で積む。
            //
            // 売り買いのあいだ、私は卓の売り手側（局所 z +0.95）に立って -z を向く。
            // つまり手前は z の大きい側。卓の手前の縁 z 0.004 のすぐ内側、
            // z -0.10 に置く。奥はチップと帳面で、置かれても目に入らない。
            // x は 0.13〜0.31 の帯で、端末と皿のあいだを空けてある。
            // 数や間隔を動かすと帯もずれるので、CheckAlley が毎回かぶりを見る
            var smokes = Child(parent, "Smokes");
            Smokes = new GameObject[6];
            for (var i = 0; i < Smokes.Length; i++)
            {
                var col = i % 3;
                var tier = i / 3;
                Smokes[i] = Pack(smokes, "Smoke" + i,
                    at + spin * new Vector3(0.130f + col * 0.074f, 0.822f + tier * 0.024f, -0.10f),
                    spin * Quaternion.Euler(0f, 4f - col * 3f + tier * 6f, 0f));
            }

            Dressing(Child(parent, "Dressing"), at, spin);
            Buyers = MakeBuyers(Child(parent, "Buyers"), at, spin, yaw);

            // 売るときに立つ場所。テーブルの向こう、店の内側
            var spot = Child(parent, "SellSpot");
            spot.position = at + spin * new Vector3(0f, 0f, 0.95f);
            spot.rotation = Quaternion.Euler(0f, yaw + 180f, 0f);
            SellSpot = spot;
        }

        static GameObject[] Chips;
        static GameObject[] Smokes;
        static GameObject[] Buyers;
        static Transform SellSpot;
        static BuyerSteps Steps;

        /// <summary>
        /// 買い手。卓の手前に立ち、主人公の方を向く。
        ///
        /// 6.4 のとおり 1 人目と 2 人目は男、3 人目は女（<see cref="RocketboxMob.Buyers"/>）。
        /// A は若い女の記憶を欲しがる常連（男大 14）、B は煙草で払う常連（男大 02）、C は初めての客（女大 15）。
        /// 人の作りは群衆と同じ（服の色は元のまま、肌にインプラント）で、寄りで見るのでテクスチャは 512 のまま、三角も減らさない。
        /// はじめは伏せておき、その買い手の番だけ AlleyDirector が出して、主人公の視界の左右の外から歩かせる（<see cref="BuyerWalk"/>、
        /// オーナー、2026-09-30「画面奥から登場させると時間かかるから、画面の左右から出てくる感じ」）。
        ///
        /// 道筋（露店の座。x は露店の右、z は売り手の側が正）は、入り口（<see cref="BuyerFromSide"/>、<see cref="BuyerFromFront"/>）→
        /// 露店の手前の柱（±1.30、−1.10）の外（±<see cref="BuyerPastSide"/>、<see cref="BuyerPastFront"/>）→ 止まる所。
        /// 入り口は、露店の内側に立って 8 度見下ろした始まりの視界（縦 70 度、キャンバスは 16:9 のままなので横に片側 51 度）の外で、
        /// 足元まで体の半分の幅（0.25 m）より外。主人公の左の入り口はヤードの北の壁（z 44）に 0.35 m まで寄るので、視界の縁から 0.19 m しか余さない。
        /// 入ってくる側は一人ずつ替える（A は主人公の左、B は右、C は左。主人公の左は露店の +x）。去る時は来た側へ戻るので、次の買い手と擦れ違わない
        /// </summary>
        static GameObject[] MakeBuyers(Transform parent, Vector3 at, Quaternion spin, float yaw)
        {
            // 卓の前面はここから -z の側。買い手はそちらに立って、店を向く
            var front = spin * new Vector3(0f, 0f, -1f);
            var made = new GameObject[MarketSale.Count];
            var poses = new[] { BuildAlleyCrowd.Pose.Pocket, BuildAlleyCrowd.Pose.Crossed, BuildAlleyCrowd.Pose.Folded };
            // 看板の幅（1.5 m）の内側に収める。
            // 外へ外れると、看板と人が別々に見えて花が無い
            var sway = new[] { -0.26f, 0.22f, -0.06f };
            // 主人公の立つ所（SellSpot と同じ）。止まった買い手はここを向く
            var seller = at + spin * new Vector3(0f, 0f, 0.95f);
            var sb = new System.Text.StringBuilder("買い手\n");
            for (var i = 0; i < made.Length && i < RocketboxMob.Buyers.Length; i++)
            {
                var who = RocketboxMob.Buyers[i];
                // 卓を浅くしたので、前端は露店の中心から 0.80 m、体が入るのは 1.12 m から。
                // 露店の看板（SignMemories、下の縁 1.77 m）が 1.12 m の所に下がっていて、縁に寄って 1.18 m に立たせると
                // 背の高い A と B（頭のてっぺん 1.80〜1.82 m）の頭を板が切った。板から顔まで空くよう 1.30 m に立たせる
                var spot = at + front * 1.30f + spin * new Vector3(sway[i], 0f, 0f);
                spot.y = Ground(spot);
                var side = BuyerSide(i);
                var route = new[]
                {
                    at + spin * new Vector3(BuyerFromSide(side), 0f, BuyerFromFront),
                    at + spin * new Vector3(side * BuyerPastSide, 0f, BuyerPastFront),
                    spot,
                };
                for (var k = 0; k < route.Length - 1; k++) route[k].y = Ground(route[k]);
                var go = BuildAlleyCrowd.Buyer(parent, "Buyer" + i, who, poses[i % poses.Length], route, seller, 7300 + i, null, sb);
                if (go == null) continue;
                go.SetActive(false);
                made[i] = go;
            }
            Debug.Log(sb.ToString());
            Steps = MakeSteps(parent);
            foreach (var go in made)
            {
                if (go == null) continue;
                var so = new SerializedObject(go.GetComponent<BuyerWalk>());
                so.FindProperty("steps").objectReferenceValue = Steps;
                // ヒールで歩くかは売り買いの形（MarketSale）から。模型の男女と食い違えば知らせる
                var i = System.Array.IndexOf(made, go);
                if (so.FindProperty("heels").boolValue != MarketSale.Woman(i))
                    Debug.LogWarning("買い手 " + go.name + " の模型の男女が、売り買いの形（MarketSale.Woman）と食い違う");
                so.FindProperty("heels").boolValue = MarketSale.Woman(i);
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            return made;
        }

        /// <summary>買い手の入り口の、露店の中心から横への m（露店の座）。side は <see cref="BuyerSide"/>。左は北の壁が近いので短い</summary>
        public static float BuyerFromSide(float side)
        {
            return side > 0f ? 3.55f : -3.7f;
        }

        /// <summary>買い手の入り口の、露店の中心から前後への m（露店の座。負が買い手の側）</summary>
        public const float BuyerFromFront = -1.35f;
        /// <summary>露店の手前の柱の外を通る所。横の m</summary>
        public const float BuyerPastSide = 1.35f;
        /// <summary>露店の手前の柱の外を通る所。前後の m（柱は −1.10 にあり、0.52 m 離れる）</summary>
        public const float BuyerPastFront = -1.62f;

        /// <summary>i 人目の買い手が入ってくる側。1 は主人公の左（露店の +x）、-1 は右。A は左、B は右、C は左</summary>
        public static float BuyerSide(int i)
        {
            return i % 2 == 0 ? 1f : -1f;
        }

        /// <summary>
        /// ヒールの足音の組（Heels1〜6.wav。「Footsteps heels pavement denoised」、YannSauvin、CC0。切り出しは tools/make-ambience.sh の 15 節）。
        /// 買い手 C（女）が歩いてくる時だけ鳴らすので、足音の組の表（StepSets）には入れない
        /// </summary>
        public static readonly string[] HeelSteps =
        {
            "Assets/Audio/Heels1.wav", "Assets/Audio/Heels2.wav", "Assets/Audio/Heels3.wav",
            "Assets/Audio/Heels4.wav", "Assets/Audio/Heels5.wav", "Assets/Audio/Heels6.wav",
        };

        /// <summary>
        /// 買い手が歩いてくる足音の音源（<see cref="BuyerSteps"/>）。買い手と同じ入れ物に置く。3D の音で、近づくほど大きく、来る向きから聞こえる。
        /// 男は通りと同じコンクリートの足音（StepSets.Concrete）、女はヒール（<see cref="HeelSteps"/>）。
        /// いつ鳴らすかは歩く買い手（<see cref="BuyerWalk"/>）が歩きの足の着地に揃えて決める
        /// </summary>
        static BuyerSteps MakeSteps(Transform parent)
        {
            var go = new GameObject("Steps");
            go.transform.SetParent(parent, false);
            var a = go.AddComponent<AudioSource>();
            a.playOnAwake = false;
            a.loop = false;
            a.spatialBlend = 1f;
            // 線形で減らす。卓の向こう 1.2 m で元の大きさ、歩き始めの 3.4 m 先で 8 割ほど
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 1.5f;
            a.maxDistance = 14f;
            a.dopplerLevel = 0f;
            a.volume = 0.6f;
            a.priority = 110;
            var steps = go.AddComponent<BuyerSteps>();
            var so = new SerializedObject(steps);
            so.FindProperty("source").objectReferenceValue = a;
            Fill(so, "shoes", StepSets.Clips(StepSets.Concrete));
            Fill(so, "heels", StepSets.Clips(HeelSteps));
            so.ApplyModifiedPropertiesWithoutUndo();
            return steps;
        }

        static void Fill(SerializedObject so, string field, AudioClip[] clips)
        {
            var list = so.FindProperty(field);
            list.arraySize = clips.Length;
            for (var i = 0; i < clips.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
        }

        /// <summary>
        /// 明けに合わせて環境音と曲をフェードで入れる（<see cref="SoundRise"/>）。雨・雑踏・ヤードのラジオの音源を渡す。
        /// 秒数はオーナーが耳で決めるので、もう付いていれば書き戻さない
        /// </summary>
        static void Rise()
        {
            var flow = Object.FindFirstObjectByType<SceneFlow>();
            if (flow == null) { Debug.LogWarning("SceneFlow が見つからない。明けのフェードを付けられない"); return; }
            var rise = flow.GetComponent<SoundRise>();
            if (rise == null) rise = flow.gameObject.AddComponent<SoundRise>();
            var sounds = new System.Collections.Generic.List<AudioSource>();
            var cover = Object.FindFirstObjectByType<RainCover>();
            if (cover != null)
            {
                var rain = new SerializedObject(cover).FindProperty("sound").objectReferenceValue as AudioSource;
                if (rain != null) sounds.Add(rain);
            }
            var crowd = Object.FindFirstObjectByType<CrowdNoise>();
            if (crowd != null)
            {
                var noise = new SerializedObject(crowd).FindProperty("sound").objectReferenceValue as AudioSource;
                if (noise != null) sounds.Add(noise);
            }
            var radio = Object.FindFirstObjectByType<StallRadio>();
            if (radio != null)
            {
                var music = new SerializedObject(radio).FindProperty("sound").objectReferenceValue as AudioSource;
                if (music != null) sounds.Add(music);
            }
            var so = new SerializedObject(rise);
            var list = so.FindProperty("sounds");
            list.arraySize = sounds.Count;
            for (var i = 0; i < sounds.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sounds[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(rise);
            Debug.Log("明けのフェードに繋いだ音: " + sounds.Count + " 本、" + so.FindProperty("seconds").floatValue + " 秒");
        }

        /// <summary>
        /// 卓の上の小物。市の品を退けたので、代わりに商売の道具を置く。
        /// チップを並べる前から出しっ放しにしておく
        /// </summary>
        static void Dressing(Transform parent, Vector3 at, Quaternion spin)
        {
            // チップを入れておく浅い箱。左奇に置く
            var box = new GameObject("ChipCase");
            box.transform.SetParent(parent, false);
            box.transform.position = at + spin * new Vector3(-0.54f, 0.812f, -0.36f);
            box.transform.rotation = spin * Quaternion.Euler(0f, -11f, 0f);
            Part(box.transform, "Floor", new Vector3(0f, 0.006f, 0f), new Vector3(0.235f, 0.012f, 0.145f), CaseMat());
            for (var i = -1; i <= 1; i += 2)
            {
                Part(box.transform, "Side" + i, new Vector3(i * 0.112f, 0.022f, 0f), new Vector3(0.012f, 0.044f, 0.145f), CaseMat());
                Part(box.transform, "End" + i, new Vector3(0f, 0.022f, i * 0.067f), new Vector3(0.235f, 0.044f, 0.012f), CaseMat());
            }
            // 箱の中に残っているチップ。立てて差してある
            for (var i = 0; i < 4; i++)
            {
                var slot = (i - 1.5f) * 0.038f;
                var chip = new GameObject("Spare" + i);
                chip.transform.SetParent(box.transform, false);
                chip.transform.localPosition = new Vector3(slot, 0.033f, 0f);
                chip.transform.localRotation = Quaternion.Euler(0f, i % 2 == 0 ? 2f : -3f, 0f);
                Part(chip.transform, "Body", Vector3.zero, new Vector3(0.015f, 0.046f, 0.034f), ChipMat());
                Part(chip.transform, "Label", new Vector3(-0.0085f, 0.014f, 0f), new Vector3(0.002f, 0.010f, 0.026f), LabelMat());
            }
            // 数えに使う帳面と、重しのボルト
            var pad = Prop(parent, "Ledger", at, spin, new Vector3(0.62f, 0.812f, -0.62f), 14f);
            Part(pad, "Paper", new Vector3(0f, 0.004f, 0f), new Vector3(0.150f, 0.008f, 0.205f), LabelMat());
            Part(pad, "Weight", new Vector3(0.02f, 0.014f, -0.04f), new Vector3(0.036f, 0.020f, 0.036f), BrassMat());

            // チップを読む端末。小さな画面が点いている
            var reader = Prop(parent, "Reader", at, spin, new Vector3(-0.06f, 0.812f, -0.14f), -8f);
            Part(reader, "Body", new Vector3(0f, 0.022f, 0f), new Vector3(0.215f, 0.044f, 0.145f), CaseMat());
            Part(reader, "Screen", new Vector3(0f, 0.045f, -0.012f), new Vector3(0.150f, 0.003f, 0.082f), ScreenMat());
            Part(reader, "Slot", new Vector3(0f, 0.030f, 0.075f), new Vector3(0.062f, 0.014f, 0.006f), ChipMat());
            // 卓の向こうへ垂れている線
            for (var i = 0; i < 3; i++)
                Part(reader, "Cable" + i, new Vector3(-0.11f - i * 0.075f, 0.010f, 0.03f + i * 0.055f),
                    new Vector3(0.085f, 0.014f, 0.014f), ChipMat());

            // 銀貨を放る皿
            var dish = Prop(parent, "CoinDish", at, spin, new Vector3(0.46f, 0.812f, -0.12f), 22f);
            Part(dish, "Floor", new Vector3(0f, 0.005f, 0f), new Vector3(0.130f, 0.010f, 0.130f), BrassMat());
            for (var i = -1; i <= 1; i += 2)
            {
                Part(dish, "Rim" + i, new Vector3(i * 0.062f, 0.014f, 0f), new Vector3(0.010f, 0.018f, 0.130f), BrassMat());
                Part(dish, "Edge" + i, new Vector3(0f, 0.014f, i * 0.062f), new Vector3(0.130f, 0.018f, 0.010f), BrassMat());
            }
            for (var i = 0; i < 5; i++)
                Part(dish, "Coin" + i, new Vector3((i % 3 - 1) * 0.026f, 0.012f + i * 0.003f, (i / 3) * 0.028f - 0.014f),
                    new Vector3(0.022f, 0.004f, 0.022f), BrassMat());

            // 冷めた茶の入ったマグ
            var mug = Prop(parent, "Mug", at, spin, new Vector3(0.92f, 0.812f, -0.18f), 0f);
            Part(mug, "Body", new Vector3(0f, 0.042f, 0f), new Vector3(0.072f, 0.084f, 0.072f), CaseMat());
            Part(mug, "Handle", new Vector3(0.046f, 0.050f, 0f), new Vector3(0.022f, 0.034f, 0.012f), CaseMat());

            // 予備の箱を重ねてある
            var stack = Prop(parent, "Stack", at, spin, new Vector3(-0.92f, 0.812f, -0.14f), -17f);
            for (var i = 0; i < 3; i++)
                Part(stack, "Case" + i, new Vector3(i * 0.008f, 0.014f + i * 0.026f, i * 0.006f),
                    new Vector3(0.225f, 0.026f, 0.140f), CaseMat());

            // 金をしまう缶。蓋は半ば開いている
            var tin = Prop(parent, "Tin", at, spin, new Vector3(-0.62f, 0.812f, -0.12f), 9f);
            Part(tin, "Body", new Vector3(0f, 0.030f, 0f), new Vector3(0.155f, 0.060f, 0.105f), BrassMat());
            Part(tin, "Lid", new Vector3(0.03f, 0.063f, -0.01f), new Vector3(0.160f, 0.008f, 0.110f), CaseMat());

            // 拭い布と、投げ出した工具
            var rag = Prop(parent, "Rag", at, spin, new Vector3(-0.85f, 0.812f, -0.66f), -31f);
            Part(rag, "Cloth", new Vector3(0f, 0.008f, 0f), new Vector3(0.185f, 0.016f, 0.125f), TarpMat());
            Part(rag, "Fold", new Vector3(0.03f, 0.020f, 0.02f), new Vector3(0.105f, 0.014f, 0.070f), TarpMat());
            // 手前の縁は煙草の置き場に空けておく。工具は左へ寄せる
            var tool = Prop(parent, "Tool", at, spin, new Vector3(-0.33f, 0.812f, -0.68f), 66f);
            Part(tool, "Grip", new Vector3(0f, 0.010f, 0f), new Vector3(0.070f, 0.020f, 0.020f), ChipMat());
            Part(tool, "Shaft", new Vector3(0.068f, 0.008f, 0f), new Vector3(0.075f, 0.007f, 0.007f), BrassMat());
        }

        /// <summary>小物ひとつの入れ物を作る。位置は露店から見た局所で渡す</summary>
        static Transform Prop(Transform parent, string name, Vector3 at, Quaternion spin, Vector3 local, float turn)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at + spin * local;
            go.transform.rotation = spin * Quaternion.Euler(0f, turn, 0f);
            return go.transform;
        }

        /// <summary>端末の画面。卓の上で唯一、自分で光るもの</summary>
        static Material ScreenMat()
        {
            var m = Solid("ChipScreen", new Color(0.075f, 0.130f, 0.120f), 0.55f, 0f);
            m.SetColor("_EmissionColor", new Color(0.090f, 0.520f, 0.430f));
            m.EnableKeyword("_EMISSION");
            // None のままだと、URP のマテリアルの見直し（取り込みのたびに走る）が _EMISSION を落とし、光らなくなる
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>拭い布と敷布。市の帆布と同じ色合い</summary>
        static Material TarpMat()
        {
            return Solid("StallCloth", new Color(0.130f, 0.118f, 0.105f), 0.16f, 0f);
        }

        /// <summary>チップの箱。使い込んだ鉄</summary>
        static Material CaseMat()
        {
            return Shared("Assets/Materials/Room/PanelDark.mat", "ChipCase",
                new Color(0.085f, 0.088f, 0.098f), 0.30f, 0.25f);
        }

        /// <summary>端の接点の金。重しにも使う</summary>
        static Material BrassMat()
        {
            return Solid("ChipContacts", new Color(0.520f, 0.430f, 0.185f), 0.74f, 0.85f);
        }

        /// <summary>そこの床の高さ。中庭の敷石は 0.02 で、素のままだと足が沈む</summary>
        static float Ground(Vector3 at)
        {
            RaycastHit hit;
            return Physics.Raycast(at + Vector3.up * 3f, Vector3.down, out hit, 6f) ? hit.point.y : at.y;
        }

        /// <summary>
        /// メモリーチップ 1 枚。
        ///
        /// 寸法もマテリアルも自室のラックに差さっているものと揃える。
        /// 向こうは 15 × 46 × 34 mm の小さな板で、立てて差してある。
        /// こちらは卓に平らに置くので、同じ板を寝かせて札を上に向ける
        /// </summary>
        static GameObject Chip(Transform parent, string name, Vector3 at, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = rot;
            Part(go.transform, "Body", new Vector3(0f, 0.0075f, 0f), new Vector3(0.046f, 0.015f, 0.034f), ChipMat());
            Part(go.transform, "Label", new Vector3(0.013f, 0.0160f, 0f), new Vector3(0.010f, 0.002f, 0.026f), LabelMat());
            go.SetActive(false);
            return go;
        }

        /// <summary>煙草 1 箱。自室にあるものと同じ絵を巻く</summary>
        static GameObject Pack(Transform parent, string name, Vector3 at, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            go.transform.rotation = rot;
            Part(go.transform, "Box", new Vector3(0f, 0.011f, 0f), new Vector3(0.056f, 0.022f, 0.086f), PackMat());
            go.SetActive(false);
            return go;
        }

        /// <summary>部品ひとつ。当たり判定は要らないので落とす</summary>
        static void Part(Transform parent, string name, Vector3 offset, Vector3 size, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = size;
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.DestroyImmediate(go.GetComponent<Collider>());
        }

        /// <summary>
        /// 小道の響きを繋ぎ直す。
        ///
        /// 一度手で繋いだだけだと、シーンを組み直すたびに外れて黙る。
        /// 実際、繋いだつもりで鳴っていなかった。組み立てのたびにここで揃える
        /// </summary>
        static void Echo()
        {
            var cover = Object.FindFirstObjectByType<RainCover>();
            if (cover == null) { Debug.LogWarning("RainCover が見つからない。足音の響きを繋げない"); return; }
            var steps = Object.FindFirstObjectByType<Footsteps>();
            if (steps == null) { Debug.LogWarning("Footsteps が見つからない"); return; }
            var so = new SerializedObject(steps);
            var src = so.FindProperty("source").objectReferenceValue as AudioSource;
            if (src == null) { Debug.LogWarning("足音の AudioSource が未接続"); return; }

            var filter = src.GetComponent<AudioReverbFilter>();
            if (filter == null) filter = src.gameObject.AddComponent<AudioReverbFilter>();
            filter.reverbPreset = AudioReverbPreset.User;

            var cso = new SerializedObject(cover);
            cso.FindProperty("echo").objectReferenceValue = filter;
            var walls = cso.FindProperty("echoWalls");
            walls.arraySize = 1;
            // 石に囲まれた小道だけ。ヤードの帆布の屋根は音を吸うので入れない
            walls.GetArrayElementAtIndex(0).boundsValue = new Bounds(
                new Vector3((BuildAlley.LaneWest + -BuildAlley.StreetHalf) * 0.5f, 1.6f, BuildAlley.LaneZ),
                new Vector3(Mathf.Abs(BuildAlley.LaneWest + BuildAlley.StreetHalf) + 0.6f, 3.6f, BuildAlley.LaneHalf * 2f + 0.6f));
            // 強さは RainCover の定数が出どころ。
            // シーンに古い値が残っていると効きすぎるので、組み直すたびに書き戻す
            cso.FindProperty("echoRoom").floatValue = RainCover.RoomDefault;
            cso.FindProperty("echoDecay").floatValue = RainCover.DecayDefault;
            cso.FindProperty("echoBright").floatValue = RainCover.BrightDefault;
            cso.FindProperty("echoReflect").floatValue = RainCover.ReflectDefault;
            cso.FindProperty("echoLevel").floatValue = RainCover.LevelDefault;
            cso.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(cover);
            EditorUtility.SetDirty(src.gameObject);
            EditorUtility.SetDirty(filter);
            var b = walls.GetArrayElementAtIndex(0).boundsValue;
            Debug.Log("足音の響きを繋いだ。響く範囲 " + b.min.ToString("F1") + " 〜 " + b.max.ToString("F1"));
        }

        /// <summary>AlleyDirector を SceneFlow の隣に置いて、繋ぎ直す</summary>
        static void Wire(Transform root, RoomScript script)
        {
            var flow = Object.FindFirstObjectByType<SceneFlow>();
            if (flow == null) { Debug.LogWarning("SceneFlow が見つからない。AlleyDirector を繋げない"); return; }
            var director = flow.GetComponent<AlleyDirector>();
            if (director == null) director = flow.gameObject.AddComponent<AlleyDirector>();

            var so = new SerializedObject(director);
            so.FindProperty("flow").objectReferenceValue = flow;
            so.FindProperty("hud").objectReferenceValue = Object.FindFirstObjectByType<HudView>();
            so.FindProperty("player").objectReferenceValue = Object.FindFirstObjectByType<PlayerController>();
            so.FindProperty("script").objectReferenceValue = script;
            so.FindProperty("sellSpot").objectReferenceValue = SellSpot;
            Fill(so, "chips", Chips);
            Fill(so, "buyers", Buyers);
            Fill(so, "smokes", Smokes);
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(director);
        }

        static void Fill(SerializedObject so, string field, GameObject[] made)
        {
            var list = so.FindProperty(field);
            if (list == null) { Debug.LogWarning("AlleyDirector に " + field + " が無い"); return; }
            list.arraySize = made == null ? 0 : made.Length;
            for (var i = 0; i < list.arraySize; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = made[i];
        }

        /// <summary>調べる対象をひとつ立てる</summary>
        static void Put(Transform parent, string name, Vector3 at, RoomScript script,
            string id, float radius, bool required, bool once)
        {
            var go = new GameObject("Interactable_" + name);
            go.transform.SetParent(parent, false);
            go.transform.position = at;
            // Interactable の OnValidate は AddComponent の中で走るので、
            // ここで「id がない」と一度警告が出る。id はこの直後に入れている
            var item = go.AddComponent<Interactable>();
            var so = new SerializedObject(item);
            so.FindProperty("id").stringValue = id;
            so.FindProperty("script").objectReferenceValue = script;
            so.FindProperty("radius").floatValue = radius;
            so.FindProperty("required").boolValue = required;
            so.FindProperty("once").boolValue = once;
            so.FindProperty("after").arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static Material Solid(string name, Color colour, float smooth, float metal)
        {
            var path = "Assets/Materials/Alley/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                if (!AssetDatabase.IsValidFolder("Assets/Materials/Alley"))
                    AssetDatabase.CreateFolder("Assets/Materials", "Alley");
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                m.name = name;
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>チップの本体。自室のラックと同じ物を使う</summary>
        static Material ChipMat()
        {
            return Shared("Assets/Materials/Room/SteelDark.mat", "Chip",
                new Color(0.115f, 0.125f, 0.145f), 0.62f, 0.35f);
        }

        /// <summary>貼った札。これも自室と同じ</summary>
        static Material LabelMat()
        {
            return Shared("Assets/Materials/Room/Steel.mat", "ChipLabel",
                new Color(0.560f, 0.545f, 0.490f), 0.18f, 0f);
        }

        /// <summary>あれば自室のものを使う。無ければ同じ色で作る</summary>
        static Material Shared(string path, string fallback, Color colour, float smooth, float metal)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            Debug.LogWarning("自室のマテリアルが無い: " + path);
            return Solid(fallback, colour, smooth, metal);
        }

        /// <summary>煙草の箱。自室で使っている絵をそのまま巻く</summary>
        static Material PackMat()
        {
            var shared = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Room/CigarettePack.mat");
            if (shared != null) return shared;
            Debug.LogWarning("自室の煙草のマテリアルが無い。無地で置く");
            return Solid("Smoke", new Color(0.320f, 0.180f, 0.155f), 0.24f, 0f);
        }

        static Transform Find(Transform root, string path)
        {
            var t = root.Find(path);
            if (t == null) Debug.LogWarning("見つからない: " + path);
            return t;
        }

        static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t != null) return t;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        static void Clear(Transform parent)
        {
            for (var i = parent.childCount - 1; i >= 0; i--) Object.DestroyImmediate(parent.GetChild(i).gameObject);
        }
    }
}
