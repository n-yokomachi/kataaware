#!/usr/bin/env bash
# HALF AWARE 音素材の生成スクリプト（ffmpeg 8.0.1 のみで完結）
# 使い方: bash make-ambience.sh           （全部）
#         bash make-ambience.sh village   （5 節の村と麦畑の 3 つだけ）
#         bash make-ambience.sh gravel    （6 節の村の未舗装の道の足音だけ）
#         bash make-ambience.sh grass     （7 節の芝の足音だけ）
#         bash make-ambience.sh steps     （11 節の足音の四つの組（硬い床・コンクリート・自室・自室のラグ）だけ）
#         bash make-ambience.sh garden    （8 節の場面 6 の庭の 4 つだけ）
#         bash make-ambience.sh evening   （8 節の続きの場面 6 の夕方の鳥の声と吸う息の二つだけ）
#         bash make-ambience.sh bgm       （9 節の場面ごとの BGM の 7 曲だけ）
#         bash make-ambience.sh ending    （10 節のエンディングの曲「HALF AWARE」の二つの版だけ）
#         bash make-ambience.sh breath    （12 節の場面 1 の冒頭の呼吸の輪だけ）
#         bash make-ambience.sh smoke     （13 節の煙草の三つ（箱から一本取る・ジッポ・火が移る）だけ）
#         bash make-ambience.sh foley     （14 節の場面 1 の物音の二つ（椅子から立つ・紙をめくる）だけ）
#         bash make-ambience.sh heels     （15 節の場面 2 の買い手のヒールの足音だけ）
#         bash make-ambience.sh dive      （17 節の場面 4 の音の十個（環境の輪 5・心音・耳鳴り・戸を叩く音・渡る音・断つ音）だけ）
#         bash make-ambience.sh village-life （16 節の場面 9・10 の効果音の四つ（鐘・台所・犬・勝手口）だけ）
# 出力先は OUT_DIR 直下。中間ファイルは OUT_DIR/tmp に置く。
set -euo pipefail

PART="${1:-all}"

# ---------------------------------------------------------------------------
# 入力パス（ここだけ書き換えれば別環境でも動く）
# ---------------------------------------------------------------------------
SRC_ROOMTONE="D:/Downloads/xomxomski-ambient-empty-room-noise-sound-effect-429845.mp3"
SRC_CROWD="D:/Downloads/freesound_community-crowd_talking-6762.mp3"
SRC_OST_DIR="D:/Downloads/HALF_AWARE_OST"

# 村と麦畑の素材は unity/RawAssets/audio/pixabay/ に Pixabay の元の名前のまま置く（git に入れない）
SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
SRC_PIXABAY_DIR="${SRC_PIXABAY_DIR:-$SCRIPT_DIR/../unity/RawAssets/audio/pixabay}"
SRC_WHICHFORD="$SRC_PIXABAY_DIR/freesound_community-030510whichford-18349.mp3"
SRC_WHEAT="$SRC_PIXABAY_DIR/freesound_community-wheat-in-the-wind-7159.mp3"
SRC_GATE="$SRC_PIXABAY_DIR/dobcommunications-creaky-wooden-gate-opens-170210.mp3"
SRC_GRAVEL="$SRC_PIXABAY_DIR/freesound_community-going-on-a-forest-road-gravel-and-grass-6404.mp3"
SRC_GRASS="$SRC_PIXABAY_DIR/freesound_community-walking-through-grass-80308.mp3"
# 11 節（足音の三つの組）の素材
SRC_HARD_FLOOR="$SRC_PIXABAY_DIR/oxidvideos-footsteps-on-hard-floor-356919.mp3"
SRC_CONCRETE="$SRC_PIXABAY_DIR/freesound_community-concrete-footsteps-1-6265.mp3"
SRC_ROOM_STEP="$SRC_PIXABAY_DIR/freesound_community-step_soundwav-14903.mp3"
SRC_RUG_STEP="$SRC_PIXABAY_DIR/freesound_community-footsteps_1-30138.mp3"
# 12 節（場面 1 の冒頭の呼吸）の素材
SRC_BREATH="$SRC_PIXABAY_DIR/freesound_community-breathing-6811.mp3"
# 13 節（煙草の三つ）の素材。切り出す範囲はオーナーの指定（Pixabay の元の名前の尻に付けた時刻）
SRC_PACK="$SRC_PIXABAY_DIR/freesound_community-cigarette-box-handling-shaking-dropping-59285.mp3"
SRC_ZIPPO="$SRC_PIXABAY_DIR/fronbondi_skegs-foley-zippo-cigarette-lighter-open-and-close-sound-effects-235249.mp3"
SRC_LIT="$SRC_PIXABAY_DIR/freesound_community-cigarette-suck-107102.mp3"
# 14 節（場面 1 の物音の二つ）の素材。切り出す範囲はオーナーの指定（Pixabay の元の名前の尻に付けた時刻）
SRC_COUCH="$SRC_PIXABAY_DIR/freesound_community-couch-quick-rise-up-4_bip-35534.mp3"
SRC_PAPER="$SRC_PIXABAY_DIR/freesound_community-paper-turn-40077.mp3"
# 8 節（場面 6 の庭の記憶）の素材
SRC_HOSE="$SRC_PIXABAY_DIR/freesound_community-watering-62546.mp3"
SRC_HOSE_STOP="$SRC_PIXABAY_DIR/freesound_community-hose-sounds-24388.mp3"
SRC_GLITCH="$SRC_PIXABAY_DIR/freesound_community-computer-glitch-corrupted-file-96176.mp3"
SRC_CUT="$SRC_PIXABAY_DIR/freesound_community-glitch-49142.mp3"
# 8 節の続き（場面 6 の夕方の鳥の声）の素材。Freesound の試聴用の高い質の mp3 を元の名前のまま置く（git に入れない）
SRC_FREESOUND_DIR="${SRC_FREESOUND_DIR:-$SCRIPT_DIR/../unity/RawAssets/audio/freesound}"
SRC_BIRDS="$SRC_FREESOUND_DIR/echobones-blackbird-evening-521558-hq.mp3"
# 9 節（場面ごとの BGM）の素材。Pixabay の Music の頁から落とした物
SRC_MELANCHOLIC="$SRC_PIXABAY_DIR/universfield-melancholic-ambient-background-351787.mp3"
SRC_PARKSIDE="$SRC_PIXABAY_DIR/blairellair-parkside-114970.mp3"
SRC_MELLOW="$SRC_PIXABAY_DIR/sharvarion-mellow-ambient-piano-pad-guitar-strings-138801.mp3"
SRC_REMEMBRANCE="$SRC_PIXABAY_DIR/joelfazhari-remembrance-dreamy-emotional-and-melancholic-music-loopable-13943.mp3"
SRC_APPROACH="$SRC_PIXABAY_DIR/leberch-ambient-580528.mp3"
SRC_REUNION="$SRC_PIXABAY_DIR/leberch-ambient-578724.mp3"
SRC_CINEMATIC="$SRC_PIXABAY_DIR/leberch-cinematic-586317.mp3"
# 10 節（エンディングの曲）の素材。オーナーが Suno の Pro プランで生成した曲（repo に置かない）
SRC_SONG="${SRC_SONG:-D:/Music/HALF_AWARE_OST/HALF AWARE.mp3}"
# 6・7・11 節の足音の大きさを揃える相手（一歩あたり −28.5 LUFS）。
# 前は村の既定の足音 Step1〜5（Kenney RPG Audio の柔らかい足音）を毎回測って電力の平均を取っていた（−28.47 LUFS）。
# Step1〜5 はどこでも使わなくなって素材ごと外した（2026-09-28）ので、その値を定数で持つ。今の足音の組はみなこの値に揃っている
STEPS_TARGET_LUFS=-28.47

OUT_DIR="${OUT_DIR:-./out-ambience}"   # 出来た物を unity/Assets/Audio/ と unity/Assets/Audio/Music/ へ写す
TMP_DIR="$OUT_DIR/tmp"
ANALYSIS_DIR="$OUT_DIR/analysis"
mkdir -p "$TMP_DIR" "$ANALYSIS_DIR"

# 一歩あたりの大きさ。0.5 秒に伸ばして 10 回繰り返した物の integrated loudness（LUFS）。
# 6 節（砂利）と 7 節（芝）のどちらからも呼ぶので、PART の分岐の外に置く
step_loudness () {
  ffmpeg -hide_banner -nostats -i "$1" -af "aresample=44100,apad=whole_dur=0.5,aloop=loop=9:size=22050,ebur128" -f null - 2>&1 \
    | grep -E "^\s+I:" | tail -1 | grep -oE '[-0-9.]+' | head -1
}

# 一歩あたりの大きさ（余韻の長い足音の分）。0.5 秒おきに 10 回重ねて鳴らした物の integrated loudness（LUFS）。
# 0.5 秒に収まる音なら step_loudness と同じ値になる（前の Step1〜5・Gravel・Grass で差 0.1 LU 以内）。
# 0.5 秒を越える音は、step_loudness では 0.5 秒で打ち切って繰り返すので余韻が数えられない。
# 重ねて鳴らせば、余韻が次の一歩に重なって鳴る分まで数える（6 節の砂利と 11 節の三つの組が使う）
step_loudness_ola () {
  local fc="[0:a]aresample=44100,asplit=10[s0][s1][s2][s3][s4][s5][s6][s7][s8][s9];" mix="[s0]" k
  for k in 1 2 3 4 5 6 7 8 9; do fc="$fc[s$k]adelay=$((k*500)):all=1[d$k];"; mix="$mix[d$k]"; done
  ffmpeg -hide_banner -nostats -i "$1" -filter_complex "${fc}${mix}amix=inputs=10:normalize=0:duration=longest,ebur128[o]" -map "[o]" -f null - 2>&1 \
    | grep -E "^\s+I:" | tail -1 | grep -oE '[-0-9.]+' | head -1
}

# 6・7・11 節の足音を揃える一歩あたりの大きさ（LUFS）。定数（STEPS_TARGET_LUFS）
steps_target () {
  echo "$STEPS_TARGET_LUFS"
}

# 一歩ずつ切り出して大きさを揃え、OUT_DIR/<名前><番号>.wav に書き出す（6 節と 11 節）。
#   $1 名前  $2 下ごしらえの済んだ 44.1kHz モノラルの wav  $3 "頭-尻 頭-尻 ..."（秒）  $4 目標（LUFS）  $5 頂点の天井（dB）
# 頭 3ms をなだらかに入れ、尻 8ms だけなだらかに消す（余韻はそのまま残す）
cut_steps () {
  local name="$1" src="$2" cuts="$3" target="$4" ceil="$5"
  local n=0 c s e len fo l pk gain out
  for c in $cuts; do
    n=$((n+1)); s=${c%-*}; e=${c#*-}
    len=$(awk "BEGIN{printf \"%.3f\", $e-$s}")
    fo=$(awk "BEGIN{printf \"%.3f\", $len-0.008}")
    ffmpeg -y -v error -ss "$s" -t "$len" -i "$src" \
      -af "afade=t=in:st=0:d=0.003,afade=t=out:st=${fo}:d=0.008" -c:a pcm_f32le "$TMP_DIR/${name}${n}_cut.wav"
    l=$(step_loudness_ola "$TMP_DIR/${name}${n}_cut.wav")
    pk=$(ffmpeg -hide_banner -i "$TMP_DIR/${name}${n}_cut.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
    gain=$(awk "BEGIN{g=$target - ($l); c=$ceil - ($pk); printf \"%.2f\", (g < c ? g : c)}")
    out="$OUT_DIR/${name}${n}.wav"
    ffmpeg -y -v error -i "$TMP_DIR/${name}${n}_cut.wav" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$out"
    ffmpeg -y -v error -sseof -0.1 -i "$out" -c:a pcm_f32le "$TMP_DIR/${name}${n}_end.wav"
    printf "  %-11s %7.3f〜%7.3f 秒  %.3f 秒  切り出し %6s LUFS / 頂点 %6.1f dB → %+6.2f dB → %6s LUFS / 頂点 %6.1f dB / 尻 0.1 秒 %6.1f dB\n" \
      "${name}${n}" "$s" "$e" "$len" "$l" "$pk" "$gain" "$(step_loudness_ola "$out")" \
      "$(ffmpeg -hide_banner -i "$out" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')" \
      "$(band_rms "$TMP_DIR/${name}${n}_end.wav")"
  done
  # 確かめ用に、組の全部を 0.1 秒の間を挟んで並べた波形（線形と対数）とスペクトルを書き出す
  local ins="" fc="" k
  for k in $(seq 1 $n); do ins="$ins -i $OUT_DIR/${name}${k}.wav"; fc="$fc[$((k-1)):a]apad=pad_dur=0.1[p$k];"; done
  local cat=""; for k in $(seq 1 $n); do cat="$cat[p$k]"; done
  # shellcheck disable=SC2086
  ffmpeg -y -v error $ins -filter_complex "${fc}${cat}concat=n=$n:v=0:a=1,asplit=3[a][b][c];
[a]showwavespic=s=1600x200:colors=0x3070c0[w1];[b]showwavespic=s=1600x200:colors=0xc07030:scale=log[w2];
[c]showspectrumpic=s=1600x360:fscale=lin:legend=0:color=intensity:gain=2:stop=16000[sp];[w1][w2][sp]vstack=inputs=3[o]" \
    -map "[o]" -frames:v 1 "$ANALYSIS_DIR/${name}_sheet.png"
}

# 帯域ごとの実効値（dB）。$1 ファイル  $2 フィルター（空なら全帯域）
band_rms () {
  ffmpeg -hide_banner -i "$1" -af "${2:+$2,}astats=metadata=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$'
}

# 1〜4 節は PART=all のときだけ（字下げはせず、4 節の末尾で閉じる）
if [ "$PART" = "all" ]; then

# ---------------------------------------------------------------------------
# 1. RoomTone.wav — 自室の空気の音（ループ）
#    元は 59.7秒。スペクトルと1秒/0.05秒窓のピーク値を調べた結果、目立つ「事件」
#    （足音・ドア等の広帯域ピーク）は無し。8kHz以上の帯域にごく微弱な
#    （ノイズフロアから10~15dBほどの)高域ティックが約18.6/28.0/33.75/53.5秒に
#    存在するが、いずれもブロードバンドのピークレベルには表れないレベル
#    （-54~-66dBFS、全体ノイズフロア-90dB付近からすると無視できる）。
#    3.0〜33.5秒（30.5秒）を採用: 冒頭2秒の録音開始アーティファクトと、
#    33.75秒・53.5秒のティック、末尾の編集点を避けている。
# ---------------------------------------------------------------------------
echo "=== RoomTone.wav ==="
ROOM_START=3.0
ROOM_LEN=30.5
ROOM_FADE=1.5
ROOM_BODYEND=$(awk "BEGIN{print $ROOM_LEN-$ROOM_FADE}")

ffmpeg -y -v error -i "$SRC_ROOMTONE" -ss $ROOM_START -t $ROOM_LEN -ac 1 -ar 22050 -c:a pcm_s16le "$TMP_DIR/room_seg.wav"

# 末尾1.5秒を頭に重ねる等パワー(qsin)クロスフェードで輪にする
ffmpeg -y -v error -i "$TMP_DIR/room_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${ROOM_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${ROOM_BODYEND}:end=${ROOM_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${ROOM_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_s16le "$TMP_DIR/room_loop.wav"

# 実効値(RMS)を-24dBFS前後に揃える
ROOM_RMS=$(ffmpeg -hide_banner -i "$TMP_DIR/room_loop.wav" -af "astats=metadata=0:reset=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
ROOM_GAIN=$(awk "BEGIN{print -24 - ($ROOM_RMS)}")
echo "RoomTone: measured RMS=${ROOM_RMS}dB, applying gain=${ROOM_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/room_loop.wav" -af "volume=${ROOM_GAIN}dB" -c:a pcm_s16le "$OUT_DIR/RoomTone.wav"

# ---------------------------------------------------------------------------
# 2. CrowdLoop.wav — 群衆のざわめき（ループ）
#    元は89.9秒。ピーク値の解析で目立つ出来事（笑い声・掛け声等と思われる
#    ブロードバンドの単発ピーク）を4箇所検出: 約6.6~6.7秒(-18.1dBFS、最大)、
#    24.3秒(-21.5dBFS)、49.8秒(-19.3dBFS)、62.2秒(-20.7dBFS)。いずれも
#    0.1~0.2秒ほどの短い単発ピークで、周辺の-25~-28dBFSに対し3~9dBほど
#    突出している。45~60秒の切り出しでは全てを避けることは不可能（最大の
#    間隔でも25秒しかない）ため、最大のピーク(6.6~6.7秒)と末尾の
#    フェードアウト(86秒以降)を避け、7.0〜57.0秒(50秒)を採用。
#    この区間には24.3秒・49.8秒の2箇所の中程度のピークが含まれる
#    （群衆の中の短い笑い声・掛け声程度で、ループ音として不自然ではない
#    範囲と判断）。スペクトルは低域に密集した連続的な帯域で、個々の単語が
#    識別できる構造は見られず、典型的な"クラウドウォラ"（不明瞭な群衆の声）
#    の特徴。再生確認はできないため言語の聞き取りはできなかったが、
#    素材名(crowd_talking, Pixabay)と収録意図から英語の群衆と考えて矛盾はない。
# ---------------------------------------------------------------------------
echo "=== CrowdLoop.wav ==="
CROWD_START=7.0
CROWD_LEN=50.0
CROWD_FADE=2.0
CROWD_BODYEND=$(awk "BEGIN{print $CROWD_LEN-$CROWD_FADE}")

ffmpeg -y -v error -i "$SRC_CROWD" -ss $CROWD_START -t $CROWD_LEN -ac 1 -ar 22050 -c:a pcm_s16le "$TMP_DIR/crowd_seg.wav"

ffmpeg -y -v error -i "$TMP_DIR/crowd_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${CROWD_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${CROWD_BODYEND}:end=${CROWD_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${CROWD_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_s16le "$TMP_DIR/crowd_loop.wav"

# 実効値(RMS)を-22dBFS前後に揃える
CROWD_RMS=$(ffmpeg -hide_banner -i "$TMP_DIR/crowd_loop.wav" -af "astats=metadata=0:reset=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
CROWD_GAIN=$(awk "BEGIN{print -22 - ($CROWD_RMS)}")
echo "CrowdLoop: measured RMS=${CROWD_RMS}dB, applying gain=${CROWD_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/crowd_loop.wav" -af "volume=${CROWD_GAIN}dB" -c:a pcm_s16le "$OUT_DIR/CrowdLoop.wav"

# ---------------------------------------------------------------------------
# 3. 蚤の市スピーカー用インパルス応答(IR)を合成
#    レンガ壁の広場を想定: 初期反射5本(3/9/17/28/42ms) + 拡散する残響尾部
#    (ピンクノイズ, 指数減衰 RT60 ~0.7秒)。すべて ffmpeg のフィルタのみで生成。
# ---------------------------------------------------------------------------
echo "=== ir.wav（畳み込み用インパルス応答）==="
ffmpeg -y -v error -filter_complex "
anoisesrc=d=1.0:c=pink:r=44100:a=1,volume=eval=frame:volume='pow(10,-3.0*t)',adelay=8|8:all=1,volume=0.5[tail];
anoisesrc=d=0.003:c=white:r=44100:a=1[t1s];
[t1s]afade=t=out:st=0:d=0.003:curve=exp,adelay=3|3:all=1,volume=0.9[t1];
anoisesrc=d=0.003:c=white:r=44100:a=1[t2s];
[t2s]afade=t=out:st=0:d=0.003:curve=exp,adelay=9|9:all=1,volume=0.6[t2];
anoisesrc=d=0.003:c=white:r=44100:a=1[t3s];
[t3s]afade=t=out:st=0:d=0.003:curve=exp,adelay=17|17:all=1,volume=0.42[t3];
anoisesrc=d=0.003:c=white:r=44100:a=1[t4s];
[t4s]afade=t=out:st=0:d=0.003:curve=exp,adelay=28|28:all=1,volume=0.28[t4];
anoisesrc=d=0.003:c=white:r=44100:a=1[t5s];
[t5s]afade=t=out:st=0:d=0.003:curve=exp,adelay=42|42:all=1,volume=0.18[t5];
[tail][t1][t2][t3][t4][t5]amix=inputs=6:normalize=0[mixed];
[mixed]atrim=0:1.0,asetpts=PTS-STARTPTS,alimiter=limit=0.95[ir]
" -map "[ir]" -c:a pcm_f32le "$TMP_DIR/ir.wav"

# ---------------------------------------------------------------------------
# 4. 蚤の市 BGM 4曲
#    モノラル化 → 帯域を絞る(200Hz以下/24dB oct, 5000Hz以上/24dB oct)
#    → 1.8kHzを+3dB → 軽い圧縮(acompressor) → 軽いサチュレーション(asoftclip)
#    → afir で ir.wav を畳み込んだものを+28dBして原音に足す(dry+wet手動ミックス。
#      afir の dry/wet 引数は ffmpeg 8.0.1 のこのビルドでは正規化まわりの
#      挙動が不安定で単純な線形ミックスにならなかったため、afir はデフォルト
#      設定のまま畳み込みだけに使い、ウェット量は外側の amix で作る)
#    → loudnorm 2passで integrated -18 LUFS / true peak -1.5dBTP に揃える
#    → 22.05kHz mono の Ogg Vorbis (-q:a 5) で書き出す
#    頭と尻は一切トリムしない(元のフェードのまま、曲の全長を使う)。
# ---------------------------------------------------------------------------
process_bgm () {
  local name="$1"       # 出力ファイル名 (拡張子なし)
  local srcfile="$2"    # 元mp3のパス

  echo "=== ${name}.ogg ==="
  local fx="$TMP_DIR/${name}_fx.wav"
  local norm="$TMP_DIR/${name}_norm.wav"

  ffmpeg -y -v error -i "$srcfile" -i "$TMP_DIR/ir.wav" -filter_complex "
[0:a]pan=mono|c0=0.5*c0+0.5*c1[dry0];
[dry0]highpass=f=200:poles=2,highpass=f=200:poles=2,lowpass=f=5000:poles=2,lowpass=f=5000:poles=2,equalizer=f=1800:t=q:w=1.4:g=3[eq];
[eq]acompressor=threshold=0.1:ratio=3:attack=5:release=80:makeup=1.2[comp];
[comp]asoftclip=type=tanh:threshold=0.9,asplit=2[satA][satB];
[satB][1:a]afir[Rraw];
[Rraw]volume=28dB[Rboost];
[satA][Rboost]amix=inputs=2:duration=first:normalize=0[fxout]
" -map "[fxout]" -c:a pcm_f32le "$fx"

  # loudnorm 1st pass: 測定
  local json
  json=$(ffmpeg -hide_banner -i "$fx" -af "loudnorm=I=-18:TP=-1.5:LRA=11:print_format=json" -f null - 2>&1 | tail -20)
  local mI mTP mLRA mThresh mOffset
  mI=$(echo "$json" | grep -oE '"input_i"\s*:\s*"[-0-9.]+"' | grep -oE '[-0-9.]+')
  mTP=$(echo "$json" | grep -oE '"input_tp"\s*:\s*"[-0-9.]+"' | grep -oE '[-0-9.]+')
  mLRA=$(echo "$json" | grep -oE '"input_lra"\s*:\s*"[-0-9.]+"' | grep -oE '[-0-9.]+')
  mThresh=$(echo "$json" | grep -oE '"input_thresh"\s*:\s*"[-0-9.]+"' | grep -oE '[-0-9.]+')
  mOffset=$(echo "$json" | grep -oE '"target_offset"\s*:\s*"[-0-9.]+"' | grep -oE '[-0-9.]+')
  echo "  measured: I=${mI} TP=${mTP} LRA=${mLRA} thresh=${mThresh} offset=${mOffset}"

  # loudnorm 2nd pass: 適用（線形ゲインで自然に、22.05kHz/monoへ）
  ffmpeg -y -v error -i "$fx" -af "loudnorm=I=-18:TP=-1.5:LRA=11:measured_I=${mI}:measured_TP=${mTP}:measured_LRA=${mLRA}:measured_thresh=${mThresh}:offset=${mOffset}:linear=true:print_format=summary" -ar 22050 -ac 1 -c:a pcm_s16le "$norm"

  # Ogg Vorbis で書き出し
  ffmpeg -y -v error -i "$norm" -c:a libvorbis -q:a 5 -ar 22050 -ac 1 "$OUT_DIR/${name}.ogg"
}

process_bgm "SlowCountry"     "$SRC_OST_DIR/Slow Country.mp3"
process_bgm "PeachLight"      "$SRC_OST_DIR/Peach Light.mp3"
process_bgm "TheOnesWhoStayed" "$SRC_OST_DIR/The Ones Who Stayed.mp3"
process_bgm "CopperHeart"     "$SRC_OST_DIR/Copper Heart.mp3"

fi   # PART=all

# 5 節は PART=all か village のとき（字下げはせず、5 節の末尾で閉じる）
if [ "$PART" = "all" ] || [ "$PART" = "village" ]; then

# ---------------------------------------------------------------------------
# 5. 村と麦畑の 3 つ（VillageMorning.wav / WheatWind.wav / GateCreak.wav）
#    輪の 2 つはモノラル 22.05kHz / 16bit。末尾 2 秒を頭に重ねる等パワー(qsin)
#    クロスフェードで輪にし、実効値(RMS)を -24dBFS 前後に揃える。
#    継ぎ目の確かめ用に、末尾 2 秒 + 頭 2 秒をつないだ 4 秒の波形とスペクトルを
#    ANALYSIS_DIR に書き出す。
# ---------------------------------------------------------------------------
make_ambient_loop () {
  local name="$1" src="$2" start="$3" len="$4" fade="$5" target="$6"
  local bodyend
  bodyend=$(awk "BEGIN{print $len-$fade}")
  echo "=== ${name}.wav ==="

  ffmpeg -y -v error -i "$src" -ss "$start" -t "$len" -ac 1 -ar 22050 -c:a pcm_s16le "$TMP_DIR/${name}_seg.wav"

  ffmpeg -y -v error -i "$TMP_DIR/${name}_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${bodyend},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${bodyend}:end=${len},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${fade}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_s16le "$TMP_DIR/${name}_loop.wav"

  local rms gain
  rms=$(ffmpeg -hide_banner -i "$TMP_DIR/${name}_loop.wav" -af "astats=metadata=0:reset=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
  gain=$(awk "BEGIN{print $target - ($rms)}")
  echo "${name}: measured RMS=${rms}dB, applying gain=${gain}dB"
  ffmpeg -y -v error -i "$TMP_DIR/${name}_loop.wav" -af "volume=${gain}dB" -c:a pcm_s16le "$OUT_DIR/${name}.wav"

  # 継ぎ目: 輪の末尾 2 秒のあとに頭 2 秒をつなぐ（loop で鳴らしたときと同じ並び）
  local dur tailst
  dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/${name}.wav")
  tailst=$(awk "BEGIN{print $dur-2}")
  ffmpeg -y -v error -i "$OUT_DIR/${name}.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=${tailst},asetpts=PTS-STARTPTS[t];
[b]atrim=end=2,asetpts=PTS-STARTPTS[h];
[t][h]concat=n=2:v=0:a=1[s]
" -map "[s]" -c:a pcm_s16le "$ANALYSIS_DIR/${name}_seam.wav"
  ffmpeg -y -v error -i "$ANALYSIS_DIR/${name}_seam.wav" -lavfi "showwavespic=s=1600x300:colors=0x3070c0" -frames:v 1 "$ANALYSIS_DIR/${name}_seam_wave.png"
  ffmpeg -y -v error -i "$ANALYSIS_DIR/${name}_seam.wav" -lavfi "showspectrumpic=s=1600x420:fscale=lin:legend=1:color=intensity:gain=2:start=0:stop=11025:win_func=hann" "$ANALYSIS_DIR/${name}_seam_spec.png"
}

# 5-1. VillageMorning.wav — 朝の村（whichford。イギリスの村の夜明けの録音。名前の 030510 は 5 月の日付と読める）
#    元は 309.2 秒。0〜3kHz の帯のスペクトルと、0.5 秒窓の帯域別の実効値
#    （25〜150 / 150〜450 / 450〜1100 / 1100〜3000Hz）で調べた。避けた物:
#    - 0〜4 秒: 録り始めの低い揺れ（150Hz 以下が中央値より +11dB）
#    - 48.5〜53 秒・56〜60 秒: 大きな鳴き声（450〜1100Hz が +14〜17dB。しわがれた
#      鳥の声と思われる）
#    - 124〜234 秒: 150Hz 以下の唸りが +6〜11dB で続く区間（風か遠くの車か
#      見分けられない）。218 秒に +21dB の低い衝撃音
#    - 186〜200 秒: 520〜560Hz のかすかな音が約 2.5 秒おきに続く（遠くのカッコウか
#      鳩の候補。はっきりした「高→低」の二音は見分けられなかったが、念のため避けた）
#    - 256〜259 秒・302〜304 秒: 倍音の山がそろった声（ミヤマガラスか羊の声と思われる）
#    - 268〜300 秒: 380〜1300Hz に長く伸びる音程が重なる（教会の鐘）
#    カッコウらしい「高→低」の二音の繰り返しは全体で見つからなかった。
#    60.5〜122.5 秒（62 秒）を採用。区間内に残る目立つ物は 106.8〜109 秒の倍音の
#    ある鳴き声 3〜4 回（全帯域では +2.5dB ほど）と、112.5〜114 秒の弱い音程のある声。
#    輪は 60.0 秒。
make_ambient_loop "VillageMorning" "$SRC_WHICHFORD" 60.5 62.0 2.0 -24

# 5-2. WheatWind.wav — 麦の風（Wheat in the Wind。虫の声入り、オーナーの了承済み）
#    元は 137.7 秒。頭 0.6 秒のフェードインと 134 秒からのフェードアウトがある。
#    全体に 5.2kHz の短い鳴き声が約 10 秒おきに入る（虫。残す）。
#    37.0 秒と 106.0 秒に 1〜3.5kHz の乾いたクリック（450〜3000Hz が +5〜7dB）があるので、
#    その間の 37.8〜105.8 秒（68 秒）を採用。輪は 66.0 秒。
make_ambient_loop "WheatWind" "$SRC_WHEAT" 37.8 68.0 2.0 -24

# 5-3. GateCreak.wav — 格子戸を開ける軋み（Creaky Wooden Gate Opens、2.35 秒）
#    前後の無音（-60dB 未満）を落とし、頂点を -6dB に揃える。モノラル 44.1kHz。
echo "=== GateCreak.wav ==="
ffmpeg -y -v error -i "$SRC_GATE" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,silenceremove=start_periods=1:start_threshold=-60dB:start_silence=0.005,areverse,silenceremove=start_periods=1:start_threshold=-60dB:start_silence=0.02,areverse" -c:a pcm_s16le "$TMP_DIR/gate_trim.wav"
GATE_PEAK=$(ffmpeg -hide_banner -i "$TMP_DIR/gate_trim.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
GATE_GAIN=$(awk "BEGIN{print -6 - ($GATE_PEAK)}")
echo "GateCreak: measured peak=${GATE_PEAK}dB, applying gain=${GATE_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/gate_trim.wav" -af "volume=${GATE_GAIN}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$OUT_DIR/GateCreak.wav"

fi   # PART=all か village

# ---------------------------------------------------------------------------
# 6. Gravel1〜6.wav — 村の未舗装の道の足音（Going on a forest road gravel and grass、freesound_community）
#    元は 31.32 秒、48kHz のモノラル mp3。林道の砂利と草の上を 0.45〜0.6 秒の歩調で歩いた録音で、
#    0〜14 秒と 22〜31 秒が砂利を踏む大きな一歩、14〜22 秒は草に入って小さい。
#    一歩は 0.3〜16kHz に広がる砂利の擦れの塊が 0.05〜0.15 秒続き、塊の前に小さな擦りが来ることが多い。
#    （前は「Walking on a road with gravel 01」から切っていた。オーナーの指示で素材ごと替えた）
#
#    **切り出す前に、全体に乗っている広い帯域の雑音（シャーという音）を除く。**
#    足音の間の床は −45dB 前後で、0.5〜16kHz の各オクターブが −51〜−54dB とほぼ平らに並ぶ。
#    44.1kHz へ落として 100Hz より下を切り（元から −90dB 台でほぼ何も無いが、前の砂利と同じ下ごしらえ）、
#    ffmpeg の afftdn（FFT の雑音除去）に、雑音だけの所から雑音の型を取らせてから掛ける:
#    - 雑音だけの所は、5ms 窓の実効値が下から 2 割の値 +2dB に収まって 0.09 秒以上続く所。24 か所あり、
#      一つおきに二組に分けた。A 組（12 か所、1.61 秒）をつないで録音の頭に置き、そこを sample_noise で
#      覚えさせる。B 組（12 か所、1.77 秒）は型に使わず、除いた後の床を測り直すのにだけ使う
#      （型を取った所で測ると、その所だけ深く効いて甘く出る）
#    - 強さは nf（雑音の床の見積もり）で決める。nr（一つの帯で落とす量の上限）は 24dB で、nf を
#      −50 / −45 / −42 / −40 / −38 と振ると、B 組の床は 7.1 / 14.7 / 19.3 / 21.7 / 23.1dB 下がり、
#      足音の芯（使う六つの、塊の立ち上がりから 0.1 秒の 200Hz〜4kHz の実効値）は最大で 0.1 / 0.5 / 0.9 / 1.3 / 1.8dB、
#      頂点は最大で 0.1 / 0.3 / 0.7 / 1.0 / 1.4dB 削れる。芯が 1dB より削れない −42 で止めた。
#      −42 の床は −45.6 → −64.9dB。オクターブごとに 250Hz〜4kHz は 22dB 前後、8kHz は 19dB、16kHz は 14dB 下がる
#    - afftdn は 44.1kHz で 1102 サンプル（25ms）遅れて出す（ffmpeg 8.0.1。クリックを通して測った）。
#      頭に置いた A 組の分と合わせて切り落とし、元の秒と揃える（除いた後の頂点の位置が元と同じ標本に来るのを確かめた）
#    除いた後で、一つの塊で終わる一歩を六つ切り出す（切り出しの決まりは 11 節と同じ。頭は塊の前の擦りの 10ms ほど手前、
#    尻は次の一歩の前の擦りの手前まで取り、余韻を残す）。採った六つ（秒）: 0.675〜1.035 / 4.125〜4.540 / 23.360〜23.850 /
#    24.980〜25.380 / 26.050〜26.580 / 29.860〜30.340（0.36〜0.53 秒）。避けた物:
#    - 一歩の後ろに二つ目の塊が続く所（2.20・3.62・8.43・8.93・13.25・13.73・22.32・22.84 秒）
#    - 塊の前に 0.1 秒を越える擦りが続く所（5.18・6.85 秒）
#    - 草に入って小さい 14〜22 秒（床との差が 10〜15dB しかなく、雑音を除いても芯が細る）
#    大きさは 11 節と同じ（0.5 秒おきに 10 回重ねた一歩あたりの大きさを −28.5 LUFS（STEPS_TARGET_LUFS）へ、頂点 −1dB の天井）。輪にはしない単発
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "gravel" ]; then

echo "=== Gravel1〜6.wav（未舗装の道）==="
GRAVEL_CUTS="0.675-1.035 4.125-4.540 23.360-23.850 24.980-25.380 26.050-26.580 29.860-30.340"
# 塊の立ち上がり（芯を測る所。切り出しの頭の擦りより後）
GRAVEL_CORE="0.713 4.141 23.412 25.018 26.106 29.882"
# 雑音だけの所。A 組は型を取る、B 組は測る
GRAVEL_NOISE_A="0.229-0.419 2.424-2.519 11.978-12.102 17.750-17.944 19.321-19.416 19.915-20.064 22.110-22.210 25.153-25.248 26.884-27.068 28.410-28.590 29.219-29.323 30.271-30.371"
GRAVEL_NOISE_B="1.811-2.025 2.963-3.078 16.093-16.188 18.847-18.992 19.421-19.576 21.022-21.127 24.669-24.769 26.470-26.600 27.971-28.091 29.064-29.194 30.122-30.256 30.585-30.915"
GRAVEL_NR=24
GRAVEL_NF=-42
AFFTDN_LAG=1102

ffmpeg -y -v error -i "$SRC_GRAVEL" -af "aresample=44100,highpass=f=100:poles=2" -ac 1 -c:a pcm_f32le "$TMP_DIR/gravel_src.wav"

# 区間の並びをつないで一つの wav にする（継ぎ目は 5ms ずつなだらかに）
join_spans () {
  local src="$1" spans="$2" out="$3" fc="" lab="" n=0 r s e
  for r in $spans; do
    s=${r%-*}; e=${r#*-}
    fc="$fc[0:a]atrim=$s:$e,asetpts=PTS-STARTPTS,afade=t=in:d=0.005,afade=t=out:st=$(awk "BEGIN{print $e-$s-0.005}"):d=0.005[q$n];"
    lab="$lab[q$n]"; n=$((n+1))
  done
  ffmpeg -y -v error -i "$src" -filter_complex "${fc}${lab}concat=n=$n:v=0:a=1[o]" -map "[o]" -c:a pcm_f32le "$out"
}
join_spans "$TMP_DIR/gravel_src.wav" "$GRAVEL_NOISE_A" "$TMP_DIR/gravel_noiseA.wav"
GRAVEL_NA=$(ffprobe -v error -show_entries stream=duration_ts -of csv=p=0 "$TMP_DIR/gravel_noiseA.wav")
GRAVEL_NA_SEC=$(awk "BEGIN{printf \"%.4f\", ($GRAVEL_NA-1)/44100}")
ffmpeg -y -v error -i "$TMP_DIR/gravel_noiseA.wav" -i "$TMP_DIR/gravel_src.wav" -filter_complex "
[0:a][1:a]concat=n=2:v=0:a=1,apad=pad_len=${AFFTDN_LAG},
asendcmd=c='0.0 afftdn@dn sn start; ${GRAVEL_NA_SEC} afftdn@dn sn stop',
afftdn@dn=nr=${GRAVEL_NR}:nf=${GRAVEL_NF},
atrim=start_sample=$((GRAVEL_NA + AFFTDN_LAG)),asetpts=PTS-STARTPTS[o]
" -map "[o]" -c:a pcm_f32le "$TMP_DIR/gravel_clean.wav"

# 除く前と後の数。B 組の床（全帯域とオクターブごと）と、使う六つの足音の芯（塊の立ち上がりから 0.1 秒の
# 200Hz〜4kHz の実効値）・切り出し全体の頂点・一歩あたりの大きさ
join_spans "$TMP_DIR/gravel_src.wav" "$GRAVEL_NOISE_B" "$TMP_DIR/gravel_noiseB_before.wav"
join_spans "$TMP_DIR/gravel_clean.wav" "$GRAVEL_NOISE_B" "$TMP_DIR/gravel_noiseB_after.wav"
for w in before after; do
  printf "  床（B 組）%-6s 全帯域 %6.1f dB |" "$w" "$(band_rms "$TMP_DIR/gravel_noiseB_$w.wav")"
  for b in 250 500 1000 2000 4000 8000 16000; do
    printf " %s:%.1f" "$b" "$(band_rms "$TMP_DIR/gravel_noiseB_$w.wav" "bandpass=f=$b:width_type=o:w=1")"
  done
  echo
done
k=0
for c in $GRAVEL_CUTS; do
  k=$((k+1)); s=${c%-*}; e=${c#*-}; core=$(echo $GRAVEL_CORE | cut -d' ' -f$k)
  for w in src clean; do
    ffmpeg -y -v error -ss "$core" -t 0.1 -i "$TMP_DIR/gravel_$w.wav" -c:a pcm_f32le "$TMP_DIR/gravel_core_$w.wav"
    ffmpeg -y -v error -ss "$s" -t "$(awk "BEGIN{print $e-$s}")" -i "$TMP_DIR/gravel_$w.wav" -c:a pcm_f32le "$TMP_DIR/gravel_step_$w.wav"
  done
  printf "  %7.3f〜%7.3f 秒  芯 %6.1f → %6.1f dB  頂点 %6.1f → %6.1f dB  一歩 %6s → %6s LUFS\n" "$s" "$e" \
    "$(band_rms "$TMP_DIR/gravel_core_src.wav" "highpass=f=200,lowpass=f=4000")" \
    "$(band_rms "$TMP_DIR/gravel_core_clean.wav" "highpass=f=200,lowpass=f=4000")" \
    "$(ffmpeg -hide_banner -i "$TMP_DIR/gravel_step_src.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')" \
    "$(ffmpeg -hide_banner -i "$TMP_DIR/gravel_step_clean.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')" \
    "$(step_loudness_ola "$TMP_DIR/gravel_step_src.wav")" "$(step_loudness_ola "$TMP_DIR/gravel_step_clean.wav")"
done

GRAVEL_TARGET=$(steps_target)
echo "  目標 ${GRAVEL_TARGET} LUFS（足音の組の揃え先）"
cut_steps Gravel "$TMP_DIR/gravel_clean.wav" "$GRAVEL_CUTS" "$GRAVEL_TARGET" -1

fi   # PART=all か gravel

# ---------------------------------------------------------------------------
# 7. Grass1〜6.wav — 芝と草むらの足音（Walking through grass、freesound_community、Pixabay Content License）
#    元は 12.38 秒、44.1kHz のモノラル mp3。歩調は一定でなく、一歩ごとに録った単発が並ぶ
#    （足の重なりや長い擦りが無い代わりに、一歩の中でも草を踏む音の強さがまちまち）。
#    numpy が無いので、ffmpeg で 16bit の生 PCM に落としてから素の Python（wave の実効値を
#    4ms 窓・2ms 送りで自前に積む）で包絡線を追った。実効値が -28dBFS を上回ってから
#    16ms 途切れず下回るまでを一つの塊とし、次の九つを見つけた（秒、塊の長さ、頂点）:
#      1.805(0.03s,-6.1dB) 2.505(0.06s,-7.4dB) 5.125(0.19s,-4.9dB) 5.785(0.06s,-10.8dB)
#      8.925(0.05s,-8.9dB) 9.405(0.18s,-1.1dB) 10.025(0.19s,-8.5dB) 10.465(0.40s,-6.3dB) 11.345(0.09s,-14.3dB)
#    このうち、次の塊まで 0.34 秒の切り出しが届かない三つは避けた:
#    - 9.405（頂点が -1.1dB とほぼ天井で、直前の 8.925 と直後の 10.025 のどちらとも間が狭く、
#      二歩分が重なった塊の疑い）
#    - 10.465（塊の長さ自体が 0.40 秒あり、一歩には長すぎる。二歩の重なりの疑い）
#    - 11.345（残り一つだけ採っても数が増えないので、前の六つで足りるとして見送った）
#    残った六つを採用。切り出しは塊の頭の 15ms 前から 0.34 秒（砂利と同じ切り出しの型）。
#    左右は最初からモノラルなので畳まず、100Hz より下の唸りを落とし、頭 4ms をなだらかにして、
#    0.20 秒から 0.14 秒かけて消す（qsin）。大きさは砂利と同じ揃え先（一歩あたり −28.5 LUFS、STEPS_TARGET_LUFS）に、
#    頂点 -3dB の天井を添えて。輪にはしない単発
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "grass" ]; then

GRASS_STARTS="1.790 2.490 5.110 5.770 8.910 10.010"
GRASS_LEN=0.34
GRASS_FADE_AT=0.20
GRASS_FADE=0.14
GRASS_CEIL=-3

GRASS_TARGET=$(steps_target)
echo "Grass: target ${GRASS_TARGET} LUFS（足音の組の揃え先）"

n=0
for st in $GRASS_STARTS; do
  n=$((n+1))
  name="Grass$n"
  echo "=== ${name}.wav（${st} 秒から）==="
  ffmpeg -y -v error -ss "$st" -t 0.40 -i "$SRC_GRASS" \
    -af "aresample=44100,highpass=f=100:poles=2,atrim=0:${GRASS_LEN},afade=t=in:st=0:d=0.004,afade=t=out:st=${GRASS_FADE_AT}:d=${GRASS_FADE}:curve=qsin" \
    -c:a pcm_s16le "$TMP_DIR/${name}_cut.wav"
  l=$(step_loudness "$TMP_DIR/${name}_cut.wav")
  pk=$(ffmpeg -hide_banner -i "$TMP_DIR/${name}_cut.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
  gain=$(awk "BEGIN{g=$GRASS_TARGET - ($l); c=$GRASS_CEIL - ($pk); printf \"%.2f\", (g < c ? g : c)}")
  echo "${name}: measured ${l} LUFS, peak ${pk}dB, applying gain=${gain}dB"
  ffmpeg -y -v error -i "$TMP_DIR/${name}_cut.wav" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$OUT_DIR/${name}.wav"
done

# 確かめ用に、六つを 0.45 秒ずつ並べた波形とスペクトルを書き出す
ffmpeg -y -v error -i "$OUT_DIR/Grass1.wav" -i "$OUT_DIR/Grass2.wav" -i "$OUT_DIR/Grass3.wav" \
  -i "$OUT_DIR/Grass4.wav" -i "$OUT_DIR/Grass5.wav" -i "$OUT_DIR/Grass6.wav" -filter_complex "
[0:a]apad=whole_dur=0.45[a0];[1:a]apad=whole_dur=0.45[a1];[2:a]apad=whole_dur=0.45[a2];
[3:a]apad=whole_dur=0.45[a3];[4:a]apad=whole_dur=0.45[a4];[5:a]apad=whole_dur=0.45[a5];
[a0][a1][a2][a3][a4][a5]concat=n=6:v=0:a=1,asplit=2[w][s];
[w]showwavespic=s=1600x300:colors=0x3070c0[wv];
[s]showspectrumpic=s=1600x420:fscale=lin:legend=0:color=intensity:gain=2:stop=12000[sp];
[wv][sp]vstack=inputs=2[out]
" -map "[out]" -frames:v 1 "$ANALYSIS_DIR/Grass_sheet.png"

fi   # PART=all か grass

# ---------------------------------------------------------------------------
# 8. 場面 6（庭の記憶）の 4 つ（GardenHose.wav / GardenHoseStop.wav / SignalGlitch.wav / SignalCut.wav）
#    夕方の英国の田舎の庭で、女性がホースで花に水を撒き、振り返って名を呼ぶ。その声は途切れと雑音に
#    かき消され、記憶がぶつっと途切れる。
#    4 つとも Pixabay の freesound_community（Freesound から移された物）。作品の頁に AI generated の
#    表示もタグも無く、説明にも AI の言葉は無い。ゲームの音を抜き出した物でもない（8-3 の注を参照）。
#    どれもモノラル 44.1kHz / 16bit。中間ファイルは頭打ちを避けて 32bit の浮動小数で持つ。
#    単発は -ss を -i の前に置く（afade の時刻を切り口から数えるため。後ろに置くと元の頭から数えて全部消える）。
#    確かめ用の絵（波形とスペクトル）を ANALYSIS_DIR に書き出す。
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "garden" ]; then

# 頂点を target（dB）に揃えて OUT_DIR へ書き出す（8-2〜8-4 の単発。どれも -6dB）
garden_peak_to () {
  local name="$1" in="$2" target="$3"
  local pk gain
  pk=$(ffmpeg -hide_banner -i "$in" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
  gain=$(awk "BEGIN{printf \"%.2f\", $target - ($pk)}")
  echo "${name}: measured peak=${pk}dB, applying gain=${gain}dB"
  ffmpeg -y -v error -i "$in" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$OUT_DIR/${name}.wav"
}

# 出来た物の長さ・実効値・頂点を表示し、波形とスペクトルの絵を書き出す
garden_report () {
  local name="$1" dur rms pk
  dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/${name}.wav")
  rms=$(ffmpeg -hide_banner -i "$OUT_DIR/${name}.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
  pk=$(ffmpeg -hide_banner -i "$OUT_DIR/${name}.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
  echo "${name}: ${dur}s, RMS ${rms}dB, peak ${pk}dB"
  ffmpeg -y -v error -i "$OUT_DIR/${name}.wav" -filter_complex "
[0:a]asplit=2[w][s];
[w]showwavespic=s=1600x300:colors=0x3070c0[wv];
[s]showspectrumpic=s=1600x420:fscale=lin:legend=0:color=intensity:gain=2:stop=16000[sp];
[wv][sp]vstack=inputs=2[out]
" -map "[out]" -frames:v 1 "$ANALYSIS_DIR/${name}_sheet.png"
}

# 8-1. GardenHose.wav — ホースで植え込みに水を撒く音（輪。女性の手元から 3D で鳴らす）
#    「Watering」（elittle13。Freesound の説明は、早朝に自分の庭のホースで植木に水をやった音、
#    Tascam DR-05X で録音）。元は 25.22 秒、24kHz のステレオ mp3。左右の差は和より 36dB 低く、
#    実質モノラルなので左右を平均して畳む。近くで録っていて、噴く「しゃー」と葉に当たる粒が主。
#    0.25 秒窓の実効値と、250Hz より下の帯の実効値で調べた。避けた物:
#    - 0.25〜1.1 秒: 出し始め。周りより 5〜7dB 大きい
#    - 14.55〜15.1 秒: 何かに当たった低い音（250Hz より下が周りより 17dB 跳ねる）
#    - 24.5 秒から: 録音の側のフェードアウト
#    1.15〜14.50 秒（13.35 秒）を採用。5.25 秒と 11.75 秒に 250Hz より下が +7dB の小さな揺れが残るが、
#    その帯は全体より 20dB 低く、全帯域の実効値には表れない。人の声・車・犬・鳥のさえずりらしい
#    音程の筋はスペクトルに見当たらない。頭 1.5 秒と尻 1.5 秒では 3kHz より上が 3dB ほど違う
#    （ホースの向きが動いたぶん）が、2 秒の等パワーのクロスフェードの中でなだらかに移る。
#    見送った候補: Watering the garden（ほかの人が撒くのを離れて録った物で、実効値が -37dB。-24dBFS まで
#    13dB 上げると周りの音ごと持ち上がる。3D の音源として鳴らすなら近くで録った方がよい）、
#    Garden Hose Spraying（ノズルの鳴りの筋が 1〜3.6kHz に並び、桶に溜める音に寄る。途中に短い当たりがいくつかある）、
#    07-1 Watering, hose（まばらで、低い揺れが 2 回ある）、Watering Plants（13 秒で終わり、あとは無音）。
#    いちばん強いのが 6〜11kHz の帯なので、22.05kHz にせず 44.1kHz にする（22.05kHz では
#    リサンプルの低域通過が 10.7kHz あたりから削る）。
#    末尾 2 秒を頭に重ねる等パワー(qsin)クロスフェードで輪にし、実効値を -24dBFS 前後に揃える。輪は 11.35 秒。
echo "=== GardenHose.wav ==="
HOSE_START=1.15
HOSE_LEN=13.35
HOSE_FADE=2.0
HOSE_BODYEND=$(awk "BEGIN{print $HOSE_LEN-$HOSE_FADE}")

ffmpeg -y -v error -i "$SRC_HOSE" -ss $HOSE_START -t $HOSE_LEN -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100" -c:a pcm_f32le "$TMP_DIR/hose_seg.wav"

ffmpeg -y -v error -i "$TMP_DIR/hose_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${HOSE_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${HOSE_BODYEND}:end=${HOSE_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${HOSE_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/hose_loop.wav"

HOSE_RMS=$(ffmpeg -hide_banner -i "$TMP_DIR/hose_loop.wav" -af "astats=metadata=0:reset=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
HOSE_GAIN=$(awk "BEGIN{printf \"%.2f\", -24 - ($HOSE_RMS)}")
echo "GardenHose: measured RMS=${HOSE_RMS}dB, applying gain=${HOSE_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/hose_loop.wav" -af "volume=${HOSE_GAIN}dB" -c:a pcm_s16le "$OUT_DIR/GardenHose.wav"
garden_report GardenHose

# 継ぎ目: 輪の末尾 2 秒のあとに頭 2 秒をつなぐ（loop で鳴らしたときと同じ並び）
HOSE_DUR=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/GardenHose.wav")
HOSE_TAILST=$(awk "BEGIN{print $HOSE_DUR-2}")
ffmpeg -y -v error -i "$OUT_DIR/GardenHose.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=${HOSE_TAILST},asetpts=PTS-STARTPTS[t];
[b]atrim=end=2,asetpts=PTS-STARTPTS[h];
[t][h]concat=n=2:v=0:a=1[s]
" -map "[s]" -c:a pcm_s16le "$ANALYSIS_DIR/GardenHose_seam.wav"
ffmpeg -y -v error -i "$ANALYSIS_DIR/GardenHose_seam.wav" -lavfi "showwavespic=s=1600x300:colors=0x3070c0" -frames:v 1 "$ANALYSIS_DIR/GardenHose_seam_wave.png"
ffmpeg -y -v error -i "$ANALYSIS_DIR/GardenHose_seam.wav" -lavfi "showspectrumpic=s=1600x420:fscale=lin:legend=1:color=intensity:gain=2:start=0:stop=12000:win_func=hann" "$ANALYSIS_DIR/GardenHose_seam_spec.png"

# 8-2. GardenHoseStop.wav — ノズルを離して水が止まる音（単発）
#    「Hose Sounds」（JazzyBay。Freesound の説明は、よく軋む水の栓を開け、広い吹きさらしの車庫に
#    置いてあるホースでコンクリートに水を撒いた、短く何度か出し、閉めたあとは滴るに任せた、というもの）。
#    元は 128.93 秒、48kHz のモノラル mp3。短く出しては止めた所のうち、101.35 秒の止まり方がいちばんはっきりしている:
#    - 101.20〜101.40 秒で 18dB 落ちる（ノズルを離した所）
#    - 101.40〜101.84 秒は弱い噴き残りが続き、101.86 秒で小さく「しゅっ」と鳴って止みきる
#    - そのあとは 102.28 / 102.60 / 102.72 / 102.84 秒に滴り
#    101.22〜102.32 秒（1.10 秒）を採用。止まる前の噴きは 0.13 秒だけ入れる（コンクリートに当たる音を
#    長く残さないため）。100.9〜101.2 秒は頂点が 0dB を超える（元で頭打ちしていると思われる）ので、その後ろから切る。
#    ほかの止め所は、62.5 秒（栓の「キュッ」という軋みが 8kHz 前後の筋で 8 回ほど続き、長い）、
#    76.9 秒と 119.5 秒（0.5〜2 秒かけてなだらかに細り、止まった感じが薄い）で見送った。
#    ほかの素材では「Garden Hose Spraying」の末尾（18.2 秒で止まって滴りが続く。庭で録った物）が次点。
#    ただし 0.4 秒かけて 12dB しか落ちず、止まり方がこちらほどはっきりしない。
#    蛇口の音は、「Squeak Rusty Metal Water Tap」は軋みだけで水の音が無く、室内の流しの物は流しに溜まる音が
#    入るので見送った。
#    120Hz より下の車庫の唸りを落とし、頭 50ms をなだらかに入れて、0.80 秒から 0.30 秒かけて消す（qsin）。
#    44.1kHz モノラルへ、頂点を -6dB に揃える。
echo "=== GardenHoseStop.wav ==="
ffmpeg -y -v error -ss 101.22 -t 1.10 -i "$SRC_HOSE_STOP" \
  -af "aresample=44100,highpass=f=120:poles=2,afade=t=in:st=0:d=0.05:curve=qsin,afade=t=out:st=0.80:d=0.30:curve=qsin" \
  -c:a pcm_f32le "$TMP_DIR/hose_stop_cut.wav"
garden_peak_to GardenHoseStop "$TMP_DIR/hose_stop_cut.wav" -6
garden_report GardenHoseStop

# 8-3. SignalGlitch.wav — 途切れと雑音（名を呼ぶ口元が動く 2〜3 秒の単発）
#    「Computer Glitch, Corrupted File」（Diicorp95。Freesound の側は利用者ごと消えていて説明は読めない。
#    Pixabay のタグは Noise / Corrupted / Glitch / Computer / Digital / Weird / Electronic）。
#    元は 6.17 秒、24kHz のステレオ mp3（左右は同じ）。40ms 前後の雑音の粒が並び、粒と粒の間は
#    デジタルの無音（-100dB 未満）へ落ちる。データが欠けて飛ぶ感じ。粒の芯は 1.6kHz より下にあり、
#    1.9kHz おきに細い谷（櫛の目）が入る。音程の並び（旋律）や一定の拍は無い。20ms 窓の実効値で粒と無音を追った。避けた物:
#    - 0.08〜0.14 秒: 頭の一発。400Hz / 1.3kHz に音程の筋があり、周りより 8〜10dB 大きい（電子音の「ピッ」に近い）
#    - 4.72 秒から: 粒がまばらになり、ぽつぽつ鳴るだけになる
#    1.68〜4.62 秒（2.94 秒）を採用。まばらな所（1.7〜2.1 秒）から入り、2.1〜4.46 秒で粒が詰まり、4.52 秒の粒で終わる。
#    切り口はどちらもデジタルの無音の中なので継ぎ目の音は出ない（念のため頭と尻を 3ms ずつなだらかにする）。
#    見送った候補: 「TV glitch」（頂点が 0dB を超えて割れている。タグに FNAF があり、ゲームの音の疑いもある）、
#    「No Signal」と Alex_Jauk の「Static Noise」（途切れの無い一様な砂嵐）、「Speaker Phone Call Interference Sound」
#    （携帯の電波の「ジジジ」で、拍がそろっていて律動に聞こえる）、「DR2 Digital Noise」（うねる雑音で途切れが無い）、
#    「Sound interference」（頂点が 0dB を超えて割れている。砂嵐が段々に強まるだけで途切れが無い）、
#    「glitch_databending_04」（実効値 -3dB の、ほぼ全部が頭打ちの雑音）。
#    「Digital Glitch」（PWLPL）は頁に AI generated の表示とタグがあるので外した。
#    44.1kHz モノラルへ、頂点を -6dB に揃える。
echo "=== SignalGlitch.wav ==="
ffmpeg -y -v error -ss 1.68 -t 2.94 -i "$SRC_GLITCH" \
  -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,afade=t=in:st=0:d=0.003,afade=t=out:st=2.937:d=0.003" \
  -c:a pcm_f32le "$TMP_DIR/signal_glitch_cut.wav"
garden_peak_to SignalGlitch "$TMP_DIR/signal_glitch_cut.wav" -6
garden_report SignalGlitch

# 8-4. SignalCut.wav — 記憶が途切れる瞬間の「ぶつっ」（単発）
#    「Glitch」（smokenweewALT、いまの名は smokevhstapes。Freesound の説明は、動画を Audacity で
#    データベンディングし、それを Audacity で録り直した、というもの。2016 年）。
#    元は 0.50 秒、44.1kHz のモノラル mp3。全帯域の砂嵐のような雑音が 0.024 秒に立ち上がり、
#    0.23 秒に 20ms ほど細り、0.490 秒でそのまま断ち切られる。この断ち切れを「ぶつっ」として使う。
#    0.020〜0.490 秒（0.47 秒）を採用。頭 2ms と尻 3ms だけなだらかにして、断ち切れの鋭さは残す。
#    8-3 と同じ素材から切ると、粒の間の無音と区別がつかず「切れた」感じが出ないので、別の素材にした。
#    同じ作者の「Glitch」（82312）は、低い「ぼん」という減衰音が真ん中にあって断ち切れが目立たないので見送った。
#    44.1kHz モノラルへ、頂点を -6dB に揃える（元の頂点は 0dB 近く）。
echo "=== SignalCut.wav ==="
ffmpeg -y -v error -ss 0.020 -t 0.470 -i "$SRC_CUT" \
  -af "aresample=44100,afade=t=in:st=0:d=0.002,afade=t=out:st=0.467:d=0.003" \
  -c:a pcm_f32le "$TMP_DIR/signal_cut_cut.wav"
garden_peak_to SignalCut "$TMP_DIR/signal_cut_cut.wav" -6
garden_report SignalCut

fi   # PART=all か garden

# ---------------------------------------------------------------------------
# 8 節の続き。場面 6（庭の記憶）の夕方の鳥の声と、記憶が明ける所の吸う息
#    （EveningBirds.wav / GardenInhale.wav）。PART=all か evening で作る
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "evening" ]; then

# 8-5. EveningBirds.wav — 夕方の庭の遠くの鳥の声（輪。村の環境音が夕方だけ 2D で鳴らす）
#    「blackbird-evening.wav」（echobones、Freesound 521558、CC0。英国ウェールズの Llandudno で録った夕方のクロウタドリ）。
#    Freesound の試聴用の mp3（-hq、48kHz のステレオ 184kbps）を使う。元は 62.35 秒。
#    クロウタドリが 7〜8 秒ごとに 1〜3 秒さえずり、その間は −36〜−39dB の静かな所になる（1 秒窓の実効値）。
#    7.2〜30.8 秒（23.6 秒）を採用。頭も尻もさえずりの間の静かな所で、三つのさえずり（8・16・25 秒ごろ）を含む。
#    尻 0.8 秒を頭 0.8 秒へ等パワー(qsin)で重ねて輪にする（どちらも静かな所なので継ぎ目は聞こえない）。輪は 22.8 秒。
#    近くで録っているので、遠くで鳴っている聞こえ方にするため 300Hz より下（風と遠い車）と 6.5kHz より上を落とす。
#    22.05kHz のモノラルへ（村の輪と同じ）。実効値を −26dBFS 前後に揃える（ゲームでは 0.25 で鳴らす）。
echo "=== EveningBirds.wav ==="
BIRDS_START=7.2
BIRDS_LEN=23.6
BIRDS_FADE=0.8
BIRDS_BODYEND=$(awk "BEGIN{print $BIRDS_LEN-$BIRDS_FADE}")
ffmpeg -y -v error -i "$SRC_BIRDS" -ss $BIRDS_START -t $BIRDS_LEN \
  -af "pan=mono|c0=0.5*c0+0.5*c1,highpass=f=300:poles=2,lowpass=f=6500:poles=2,aresample=22050" \
  -c:a pcm_f32le "$TMP_DIR/birds_seg.wav"
ffmpeg -y -v error -i "$TMP_DIR/birds_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${BIRDS_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${BIRDS_BODYEND}:end=${BIRDS_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${BIRDS_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/birds_loop.wav"
BIRDS_RMS=$(ffmpeg -hide_banner -i "$TMP_DIR/birds_loop.wav" -af "astats=metadata=0:reset=0" -f null - 2>&1 | grep "RMS level dB" | tail -1 | grep -oE '[-0-9.]+$')
BIRDS_GAIN=$(awk "BEGIN{printf \"%.2f\", -26 - ($BIRDS_RMS)}")
echo "EveningBirds: measured RMS=${BIRDS_RMS}dB, applying gain=${BIRDS_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/birds_loop.wav" -af "volume=${BIRDS_GAIN}dB,alimiter=limit=0.7:attack=2:release=50:level=false" -c:a pcm_s16le "$OUT_DIR/EveningBirds.wav"
printf "  EveningBirds.wav %s 秒 / 頂点 %s dB\n" \
  "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/EveningBirds.wav")" \
  "$(ffmpeg -hide_banner -i "$OUT_DIR/EveningBirds.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')"

# 8-6. GardenInhale.wav — 記憶が明ける所の、主（片割れ）の深い吸う息（単発）
#    12 節の Breathing.wav（場面 1 の冒頭の呼吸の輪）の頭の吸う息を一つ切り出す。場面 1 の主人公の息と同じ息で、
#    気づく人だけが気づく体の一致にする。Breathing.wav は吐き終わりの静かな所から始まり、0.1〜1.4 秒が吸う息
#    （0.1 秒窓の実効値で −17〜−22dB）、1.5 秒から吐く息（−27〜−30dB）。
#    0.05〜1.45 秒（1.40 秒）を採用。頭 10ms と尻 0.12 秒をなだらかにする。大きさは輪のまま（鳴らす側の大きさで決める）。
#    OUT_DIR に Breathing.wav があればそれを、無ければ unity/Assets/Audio の Breathing.wav を読む
echo "=== GardenInhale.wav ==="
BREATH_SRC="$OUT_DIR/Breathing.wav"
[ -f "$BREATH_SRC" ] || BREATH_SRC="$SCRIPT_DIR/../unity/Assets/Audio/Breathing.wav"
ffmpeg -y -v error -ss 0.05 -t 1.40 -i "$BREATH_SRC" \
  -af "afade=t=in:st=0:d=0.01,afade=t=out:st=1.28:d=0.12" -ar 44100 -ac 1 -c:a pcm_s16le "$OUT_DIR/GardenInhale.wav"
printf "  GardenInhale.wav %s 秒\n" "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/GardenInhale.wav")"

fi   # PART=all か evening

# ---------------------------------------------------------------------------
# 9. 場面ごとの BGM（音楽の設計書 5 節）。場の外から鳴る曲で、MusicBed が 2D で流す
#    7 曲とも Pixabay の Music（Pixabay Content License）。頁に AI generated の表示もタグも無く、歌も無い
#    （頁のタグとジャンルで確かめた。耳では確かめていない）。
#    - MelancholicAmbient.ogg — 場面 4 の前半（Melancholic Ambient Background、Universfield）
#    - Parkside.ogg           — 場面 4 の切断が押せるようになってから（Parkside、blairellair）
#    - MellowAmbient.ogg      — 場面 6 の庭の記憶（Mellow Ambient (Piano Pad, Guitar, Strings)、sharvarion）
#    - Remembrance.ogg        — 場面 8 のチップの独白から（Remembrance (Loopable)、JoelFazhari。Content ID に登録あり）
#    - Ambient580528.ogg      — 場面 9 の村に近づく所（Ambient、leberch。Content ID に登録あり）
#    - Ambient578724.ogg      — 場面 10 の対面（Ambient、leberch。Content ID に登録あり）
#    - Cinematic586317.ogg    — 場面 7 の気づき（Cinematic、leberch。Content ID に登録あり）
#
#    どれもステレオ 44.1kHz のまま（場の外の曲なので畳まない）。元の mp3 を 32bit の浮動小数へ全部展開し、
#    切り口は atrim で標本単位に合わせる。
#
#    **輪の作りは曲ごとに三つ。** どれも AudioSource の loop で、クリップの尻から頭へそのまま戻る:
#    - 前へ重ねる（bgm_preroll）: S から P 秒を切り、末尾 F 秒を S の直前 F 秒へ渡す。P は曲の周期の倍数にし、
#      末尾と S の直前が同じ所になるようにする。尻から頭へ戻る所で鳴るのは S の直前の続き（素のまま）なので段が付かない。
#      クリップの頭は S の素のまま（MusicBed がそこからフェードインする）
#    - 尻を頭へ重ねる（bgm_headcross）: 5 節の輪と同じ作り。頭の F 秒に尻の F 秒が重なる
#    - 頭から弾き直す（bgm_restart）: 尻を消して、無音から曲の頭へ戻る。頭が曲の入りそのものである曲に使う
#    周期と継ぎ目の位置は、numpy で 12 音の色（chroma）と 24 帯の大きさの自己相似を取り、
#    最後は 44.1kHz の波形の相互相関で標本単位まで詰めた（手元の作業。ここには結果の秒だけを書く）。
#    重ねる二つの相関が高い（0.9 を超える、同じ素材の繰り返し）ときは足して 1 になる hsin、
#    中くらい（0.5 前後）のときは電力を保つ qsin で渡す。
#
#    **大きさは積分ラウドネス（輪にしたクリップ一つ分）を −22 LUFS に揃える。** 頂点（true peak）が −1.5dBTP を
#    超えるなら、そこで止める。4 節のヤードの曲（−18 LUFS）より 4dB 下: Parkside は波の幅が広く（LRA 11.7）、
#    −18 まで上げると頂点が +2dBTP になって、圧縮なしでは揃えられないため。村・麦・雑踏の輪の素材（−22〜−23 LUFS）と同じ所に置き、
#    台詞と環境音の下に敷く大きさは MusicBed の曲ごとの音量（MusicTable）で決める。
#    書き出しは Ogg Vorbis（-q:a 6）。Unity が取り込みで作り直す（Web では AAC）。
#    継ぎ目の確かめ用に、尻 3 秒 + 頭 3 秒をつないだ波形とスペクトルを ANALYSIS_DIR に書き出す
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "bgm" ]; then

BGM_TARGET=-22
BGM_CEIL=-1.5

# 元の mp3 を 44.1kHz ステレオの 32bit 浮動小数へ全部展開する
bgm_decode () {
  local name="$1" src="$2"
  echo "=== ${name}.ogg ==="
  ffmpeg -y -v error -i "$src" -ar 44100 -ac 2 -c:a pcm_f32le "$TMP_DIR/${name}_full.wav"
}

# 前へ重ねる。S から P 秒。末尾 F 秒を S の直前 F 秒へ curve（hsin か qsin）で渡す。長さは P
bgm_preroll () {
  local name="$1" s="$2" p="$3" f="$4" curve="$5"
  local pre end
  pre=$(awk "BEGIN{printf \"%.6f\", $s-$f}")
  end=$(awk "BEGIN{printf \"%.6f\", $s+$p}")
  ffmpeg -y -v error -i "$TMP_DIR/${name}_full.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=${s}:end=${end},asetpts=PTS-STARTPTS[main];
[b]atrim=start=${pre}:end=${s},asetpts=PTS-STARTPTS[pre];
[main][pre]acrossfade=d=${f}:c1=${curve}:c2=${curve}[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/${name}_loop.wav"
}

# 尻を頭へ重ねる。S から E。末尾 F 秒を頭の F 秒へ等電力（qsin）で重ねる。長さは E - S - F
bgm_headcross () {
  local name="$1" s="$2" e="$3" f="$4"
  local bodyend
  bodyend=$(awk "BEGIN{printf \"%.6f\", $e-$f}")
  ffmpeg -y -v error -i "$TMP_DIR/${name}_full.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=${s}:end=${bodyend},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${bodyend}:end=${e},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${f}:c1=qsin:c2=qsin[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/${name}_loop.wav"
}

# 頭から弾き直す。S から E。頭 10ms をなだらかにし、尻を D 秒で消す（qsin）。長さは E - S
bgm_restart () {
  local name="$1" s="$2" e="$3" d="$4"
  local st
  st=$(awk "BEGIN{printf \"%.6f\", $e-$s-$d}")
  ffmpeg -y -v error -i "$TMP_DIR/${name}_full.wav" \
    -af "atrim=start=${s}:end=${e},asetpts=PTS-STARTPTS,afade=t=in:st=0:d=0.01,afade=t=out:st=${st}:d=${d}:curve=qsin" \
    -c:a pcm_f32le "$TMP_DIR/${name}_loop.wav"
}

# 積分ラウドネスと true peak（ebur128）。"I TP" の形で返す
bgm_measure () {
  ffmpeg -hide_banner -nostats -i "$1" -af "ebur128=peak=true" -f null - 2>&1 | sed -n '/Summary/,$p' \
    | awk '/ I:/{i=$2} /Peak:/{p=$2} END{print i, p}'
}

# 大きさを揃えて Ogg Vorbis へ。継ぎ目の確かめ用の絵も書く
bgm_level () {
  local name="$1"
  local m mi mtp gain
  m=$(bgm_measure "$TMP_DIR/${name}_loop.wav")
  mi=${m% *}; mtp=${m#* }
  gain=$(awk "BEGIN{g=$BGM_TARGET - ($mi); c=$BGM_CEIL - ($mtp); printf \"%.2f\", (g < c ? g : c)}")
  echo "${name}: loop I=${mi} LUFS, TP=${mtp} dBTP, applying gain=${gain}dB"
  ffmpeg -y -v error -i "$TMP_DIR/${name}_loop.wav" -af "volume=${gain}dB" -c:a libvorbis -q:a 6 -ar 44100 -ac 2 "$OUT_DIR/${name}.ogg"
  local dur o
  dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/${name}.ogg")
  o=$(bgm_measure "$OUT_DIR/${name}.ogg")
  echo "${name}.ogg: ${dur}s, I=${o% *} LUFS, TP=${o#* } dBTP"
  # 継ぎ目: 尻 3 秒のあとに頭 3 秒（loop で鳴らしたときと同じ並び）
  local tailst
  tailst=$(awk "BEGIN{print $dur-3}")
  ffmpeg -y -v error -i "$OUT_DIR/${name}.ogg" -filter_complex "
[0:a]aformat=channel_layouts=mono,asplit=2[a][b];
[a]atrim=start=${tailst},asetpts=PTS-STARTPTS[t];
[b]atrim=end=3,asetpts=PTS-STARTPTS[h];
[t][h]concat=n=2:v=0:a=1,asplit=2[w][s];
[w]showwavespic=s=1600x300:colors=0x3070c0[wv];
[s]showspectrumpic=s=1600x420:fscale=lin:legend=0:color=intensity:gain=2:stop=8000:win_func=hann[sp];
[wv][sp]vstack=inputs=2[out]
" -map "[out]" -frames:v 1 "$ANALYSIS_DIR/${name}_seam.png"
}

# 9-1. MelancholicAmbient.ogg — 場面 4 の前半。元は 132.07 秒、48kHz のステレオ mp3、−17.6 LUFS、LRA 2.0（ほぼ平らに続く）。
#    頭 12 秒ほどがフェードイン、124.5 秒からフェードアウトと残響の尾。その間は同じ素材の繰り返しで、
#    波形の相関が 95.94 秒おきに 0.92〜0.94（9.6 秒ほどの型が 10 回）。
#    S = 23.70 秒から P = 95.94245 秒（19.70〜23.70 秒と 115.64245〜119.64245 秒の相関が 0.922 で最大になる所）、
#    F = 4 秒を hsin で渡す。尻 119.64 秒はフェードアウトの手前。輪は 95.94 秒
bgm_decode MelancholicAmbient "$SRC_MELANCHOLIC"
bgm_preroll MelancholicAmbient 23.70 95.94245 4 hsin
bgm_level MelancholicAmbient

# 9-2. Parkside.ogg — 場面 4 の切断が押せるようになってから。元は 238.03 秒、44.1kHz のステレオ mp3、−26.8 LUFS、LRA 11.7。
#    決まった周期の無い曲（色の自己相似に 0.6 を超える山が無い）。頭 3.96 秒が無音で、3.8 秒から 1.4 秒かけて立ち上がる。
#    214 秒からは −41dB の持続音だけになり、228.0 秒過ぎで録音の側が 0.5 秒ほどで断ち、229.07 秒から無音。
#    3.80〜228.00 秒を使い、尻 3 秒（持続音）を頭の立ち上がりへ重ねる。輪は 221.2 秒。
#    MusicBed はここへ前の曲からクロスフェードで入るので、頭に持続音が 3 秒重なっていても前の曲の尾に紛れる
bgm_decode Parkside "$SRC_PARKSIDE"
bgm_headcross Parkside 3.80 228.00 3
bgm_level Parkside

# 9-3. MellowAmbient.ogg — 場面 6 の庭の記憶。元は 270.89 秒、44.1kHz のステレオ mp3、−24.6 LUFS、LRA 12.9。
#    まばらなピアノから始まり、28 秒・52 秒・67 秒・82 秒で層が増え、90.0 秒で次の区切り（色と帯の新しさが最大）。後半ほど大きい。
#    **場面 6 は 1 分ほどで途切れる**（名を呼ぶ行を送ってから 70 秒で必ず切れる）ので、頭の 0.80〜90.00 秒だけを使う。
#    まるごとだと Web で展開して 100MB を超える（48kHz の浮動小数で 1 秒 384KB）。記憶の頭は曲の入りそのものにしたいので、
#    輪は頭から弾き直す作りにし、尻の 6 秒を消す。場面 6 を 84 秒より長く引き延ばした時だけ、曲が頭へ戻る。輪は 89.2 秒
bgm_decode MellowAmbient "$SRC_MELLOW"
bgm_restart MellowAmbient 0.80 90.00 6
bgm_level MellowAmbient

# 9-4. Remembrance.ogg — 場面 8 のチップの独白から村へ着くまで。元は 65.49 秒、44.1kHz のステレオ mp3、−15.7 LUFS。
#    「Loopable」の曲だが、そのまま loop に掛けると継ぎ目で段が付く: 頭に 918 標本（21ms）の無音があり、
#    頭 1 秒は前の周の残響が無いので尻より 4〜6dB 小さい。
#    曲は前半と後半が同じ物（32.72728 秒ずれた波形の相関が 0.989〜0.993）。そこで後半だけを輪にする:
#    後半の頭 S = 32.748096 秒（前半の頭 0.020816 秒 + 32.72728 秒）から P = 32.72728 秒、末尾 F = 2 秒を
#    前半の尻（S の直前 2 秒、相関 0.99）へ hsin で渡す。頭には前半からの残響が乗っていて、聞こえる曲は元と同じ。輪は 32.73 秒
bgm_decode Remembrance "$SRC_REMEMBRANCE"
bgm_preroll Remembrance 32.748096 32.72728 2 hsin
bgm_level Remembrance

# 9-5. Ambient580528.ogg — 場面 9 の村に近づく所。元は 140.04 秒、44.1kHz のステレオ mp3、−19.8 LUFS、LRA 7.6。
#    ピアノの句が鳴っては −50dB 前後まで減衰して次の句が来る、息継ぎのある曲。69.4 秒で頭の形へ戻る二部の形
#    （69.4 秒ずれた色の相似 0.83）。頭 0.45 秒が無音、尻は 137.3 秒から減衰し 138.75 秒で −60dB。
#    尻の減衰から頭の句の入りへ戻るのは、曲の中の息継ぎ（6.4〜8.9 秒、74.2〜78.4 秒）と同じ形なので、
#    輪は頭から弾き直す作りにする。0.40〜138.80 秒、尻 0.30 秒を消す（もう −55dB を切っている）。輪は 138.4 秒
bgm_decode Ambient580528 "$SRC_APPROACH"
bgm_restart Ambient580528 0.40 138.80 0.30
bgm_level Ambient580528

# 9-6. Ambient578724.ogg — 場面 10 の対面。元は 152.03 秒、44.1kHz のステレオ mp3、−20.5 LUFS、LRA 3.5。
#    8.889 秒おき（108 BPM の 4 小節）に句の頭の打ちがあり、35.56 秒（その 4 回）で色が揃う（0.86）。142 秒からフェードアウト。
#    S = 13.75 秒から P = 106.7542 秒（12 回ぶん。9.75〜13.75 秒と 116.5042〜120.5042 秒の波形の相関が 0.50 で最大、色の相似 0.88）、
#    F = 4 秒を qsin で渡す。71.11 秒（8 回ぶん）の方が色は揃う（0.90）が、対面の場面は長い会話なので、繰り返しの目立たない長い方にした。
#    輪は 106.75 秒。MusicBed は村の曲からクロスフェードで入る
bgm_decode Ambient578724 "$SRC_REUNION"
bgm_preroll Ambient578724 13.75 106.7542 4 qsin
bgm_level Ambient578724

# 9-7. Cinematic586317.ogg — 場面 7 の気づき。元は 146.05 秒、44.1kHz のステレオ mp3、−18.3 LUFS、LRA 15.2（波の幅がいちばん広い）。
#    頭 0.61 秒が無音、0.7 秒の打ちから始まるまばらな入り（30 秒まで）、31〜111 秒が厚い所（−14〜−17dB）、112 秒からまたまばらになり、
#    尻は 141 秒から減衰して 145.25 秒で −60dB。場面 7 は独白の頭から入るので、曲の入りはそのまま使いたい。
#    尻の減衰から頭のまばらな入りへ戻るのは、曲の終わりと始まりの形そのものなので、輪は頭から弾き直す作りにする。
#    0.55〜145.80 秒、尻 0.30 秒を消す（もう −70dB を切っている）。輪は 145.25 秒
bgm_decode Cinematic586317 "$SRC_CINEMATIC"
bgm_restart Cinematic586317 0.55 145.80 0.30
bgm_level Cinematic586317

fi   # PART=all か bgm

# 10 節は PART=all か ending のとき（字下げはせず、10 節の末尾で閉じる）
if [ "$PART" = "all" ] || [ "$PART" = "ending" ]; then

# ---------------------------------------------------------------------------
# 10. エンディングの曲の二つの版（Music/HalfAware.ogg / Music/HalfAwareCar.ogg）
#
#    エンディング（シナリオ設計 13 節）は、黒から明けると車のオーディオから流れているような音で始まり、
#    曲のドロップで走行音が消えて、素の曲へ切り替わる。二つの版は同じ頭（元の 0 秒）から切り出してあり、
#    EndingDirector が同じ時刻に鳴らし始めて、ドロップの手前で大きさを入れ替える。
#
#    元は 215.43 秒、44.1kHz のステレオ mp3、integrated −10.2 LUFS、true peak +0.7dBTP。
#
#    **ドロップの時刻（波形から）**
#    元をモノラルに落とし、全帯域・150Hz より下・3kHz より上の実効値を 50ms と 4ms の窓で並べた。
#    - 35.18 秒で低音が抜ける（150Hz 以下が −15 → −54dB）。そこから 36.0 秒まで、低音の無い溜め（0.2 秒おきの軽い打ち）
#    - **36.012 秒でドロップの頭の打ち**（頂点が −17 → −0.4dBFS、150Hz 以下の実効値が −50 → −8dB へ 50ms で立つ。
#      書き出した ogg を読み戻すと 36.018 秒）
#    - 切り替えは溜めの中（35.90〜35.96 秒）で済ませ、頭の打ちは素の版で鳴らす。値は EndingClock の DropAt と SwitchFrom
#
#    **曲の終わり**: 最後の打ちが 207.4 秒。そこから尾が下がり、212.5 秒で −60dB。213 秒から先は無音。
#    絵のフェードアウトは尾に合わせる（EndingClock の FadeOutFrom と FadeOutTo）
#
#    **頭は切らない**: 元の 0〜1.4 秒はほぼ無音（−50dB 以下）で、曲は 1.5 秒から鳴る。
#    オーナーが「36 秒前後」と元の曲の秒で言っているので、秒をずらさない
#
#    素の版: 0〜213.0 秒（尾の後の無音を落とし、尻 0.5 秒をなだらかに）。ステレオ 44.1kHz のまま、
#            線形の増減だけで integrated −18 LUFS（−7.8dB。true peak は −7dBTP ほど）、Ogg Vorbis（q6）。
#            ほかの BGM（−22 LUFS、鳴らす大きさ 0.5）より前に出す。場面の最後の主役なので
#    車の版: 0〜40.0 秒（ドロップの 4 秒後まで。尻 0.5 秒をなだらかに）。**素の版と同じ長さにはしない。**
#            ドロップの後は鳴らさないので、Web で展開した時の重さ（モノラル 48kHz の浮動小数で 1 分 11 MB）を切る。
#            同じ長さにしたいときは CAR_END を 213.0 にする。
#            車の古いスピーカーの音: モノラルに畳み、160Hz より下と 5.5kHz より上を 24dB/oct で落とし、
#            1.5kHz を +4dB、350Hz を −2dB。軽く圧縮して軽く歪ませ、車内の短い響き（cabin_ir。初期反射 5 本 0.9〜5.6ms と、
#            0.12 秒で消える尾）を原音より 9dB ほど下で足した。
#            0〜36 秒の大きさを素の版の同じ所（−21.3 LUFS）に揃え、頂点を −1.5dB で止めて、22.05kHz の Ogg Vorbis（q5）
#    響きの雑音は種を決めてある（組み直しても同じ物になる）。
#    WebGL では Unity のオーディオのフィルターが効かないので、スピーカーらしさと響きはファイルに焼く（4 節のヤードの曲と同じ）
# ---------------------------------------------------------------------------
SONG_END="${SONG_END:-213.0}"
CAR_END="${CAR_END:-40.0}"
# 素の版の積分ラウドネス（曲の全体）と、車の版を揃える区間（ドロップの前）
SONG_LUFS=-18
SONG_MATCH=36.0

song_loudness () {   # $1: ファイル, $2: 頭から測る長さ（秒。空なら全体）
  local lim=()
  if [ -n "${2:-}" ]; then lim=(-t "$2"); fi
  ffmpeg -hide_banner -nostats "${lim[@]}" -i "$1" -af ebur128 -f null - 2>&1 \
    | grep -E "^\s+I:" | tail -1 | grep -oE '[-0-9.]+' | head -1
}

echo "=== cabin_ir.wav（車内の短い響き）==="
ffmpeg -y -v error -filter_complex "
anoisesrc=d=0.25:c=pink:r=44100:a=1:seed=1001,volume=eval=frame:volume='pow(10,-3.0*t/0.12)',adelay=2|2:all=1,volume=0.35[tail];
anoisesrc=d=0.002:c=white:r=44100:a=1:seed=1002[a1];[a1]adelay=0.9|0.9:all=1,volume=0.9[t1];
anoisesrc=d=0.002:c=white:r=44100:a=1:seed=1003[a2];[a2]adelay=1.8|1.8:all=1,volume=0.7[t2];
anoisesrc=d=0.002:c=white:r=44100:a=1:seed=1004[a3];[a3]adelay=2.9|2.9:all=1,volume=0.55[t3];
anoisesrc=d=0.002:c=white:r=44100:a=1:seed=1005[a4];[a4]adelay=4.1|4.1:all=1,volume=0.4[t4];
anoisesrc=d=0.002:c=white:r=44100:a=1:seed=1006[a5];[a5]adelay=5.6|5.6:all=1,volume=0.3[t5];
[tail][t1][t2][t3][t4][t5]amix=inputs=6:normalize=0,atrim=0:0.25,asetpts=PTS-STARTPTS,lowpass=f=6000,alimiter=limit=0.95[ir]
" -map "[ir]" -c:a pcm_f32le "$TMP_DIR/cabin_ir.wav"

echo "=== HalfAware.ogg（素の版）==="
song_i=$(song_loudness "$SRC_SONG")
song_gain=$(awk -v a="$SONG_LUFS" -v b="$song_i" 'BEGIN{printf "%.2f", a-b}')
echo "  元 ${song_i} LUFS → ${song_gain} dB"
song_fade=$(awk -v e="$SONG_END" 'BEGIN{printf "%.3f", e-0.5}')
ffmpeg -y -v error -i "$SRC_SONG" -af "atrim=0:${SONG_END},asetpts=PTS-STARTPTS,volume=${song_gain}dB,afade=t=out:st=${song_fade}:d=0.5" \
  -ar 44100 -ac 2 -c:a pcm_s16le "$TMP_DIR/HalfAware_norm.wav"
ffmpeg -y -v error -i "$TMP_DIR/HalfAware_norm.wav" -c:a libvorbis -q:a 6 "$OUT_DIR/HalfAware.ogg"
song_head=$(song_loudness "$TMP_DIR/HalfAware_norm.wav" "$SONG_MATCH")
echo "  全体 $(song_loudness "$TMP_DIR/HalfAware_norm.wav") LUFS、頭 ${SONG_MATCH} 秒 ${song_head} LUFS"

echo "=== HalfAwareCar.ogg（車のスピーカーの版）==="
ffmpeg -y -v error -i "$SRC_SONG" -filter_complex "
[0:a]atrim=0:${CAR_END},asetpts=PTS-STARTPTS,pan=mono|c0=0.5*c0+0.5*c1,
highpass=f=160:poles=2,highpass=f=160:poles=2,lowpass=f=5500:poles=2,lowpass=f=5500:poles=2,
equalizer=f=1500:t=q:w=1.2:g=4,equalizer=f=350:t=q:w=1.0:g=-2,
acompressor=threshold=0.125:ratio=3:attack=5:release=90:makeup=1.2,asoftclip=type=tanh:threshold=0.85[d]
" -map "[d]" -c:a pcm_f32le "$TMP_DIR/HalfAwareCar_dry.wav"
# 畳み込みだけ afir に任せ、響きの量は外で決める（4 節と同じ。afir の dry/wet は正規化が読めない）。
# 響きは畳んだままだと原音より 22dB ほど低いので、+13dB で原音の 9dB 下へ
ffmpeg -y -v error -i "$TMP_DIR/HalfAwareCar_dry.wav" -i "$TMP_DIR/cabin_ir.wav" -filter_complex "
[0:a]asplit=2[dryA][dryB];
[dryB][1:a]afir[wet0];
[wet0]volume=13dB[wet];
[dryA][wet]amix=inputs=2:duration=first:normalize=0[fx]
" -map "[fx]" -c:a pcm_f32le "$TMP_DIR/HalfAwareCar_fx.wav"
car_head=$(song_loudness "$TMP_DIR/HalfAwareCar_fx.wav" "$SONG_MATCH")
car_gain=$(awk -v a="$song_head" -v b="$car_head" 'BEGIN{printf "%.2f", a-b}')
echo "  頭 ${SONG_MATCH} 秒 ${car_head} LUFS → ${car_gain} dB（素の版の同じ所に揃える）"
car_fade=$(awk -v e="$CAR_END" 'BEGIN{printf "%.3f", e-0.5}')
ffmpeg -y -v error -i "$TMP_DIR/HalfAwareCar_fx.wav" -af "volume=${car_gain}dB,alimiter=limit=0.84:level=false,afade=t=out:st=${car_fade}:d=0.5" \
  -ar 22050 -ac 1 -c:a pcm_s16le "$TMP_DIR/HalfAwareCar_norm.wav"
ffmpeg -y -v error -i "$TMP_DIR/HalfAwareCar_norm.wav" -c:a libvorbis -q:a 5 -ar 22050 -ac 1 "$OUT_DIR/HalfAwareCar.ogg"
echo "  頭 ${SONG_MATCH} 秒 $(song_loudness "$TMP_DIR/HalfAwareCar_norm.wav" "$SONG_MATCH") LUFS"
for f in HalfAware HalfAwareCar; do
  printf "  %s.ogg %s 秒\n" "$f" "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/$f.ogg")"
done

fi   # PART=all か ending

# ---------------------------------------------------------------------------
# 11. 足音の四つの組（HardFloor1〜7.wav / Concrete1〜4.wav / Room1〜6.wav / Rug1〜6.wav）
#    四つとも Pixabay の、同じ人が同じ床を何歩も歩いた録音。一歩ずつ切り出して単発にし、
#    Footsteps が組の中から直前と違う物を選び、音量と高さを少し振って鳴らす（足音のランダムさはそちらで出す）。
#    どれもモノラル 44.1kHz / 16bit。中間は 32bit の浮動小数で持つ。
#
#    **切り出しの決まり（6 節の砂利も同じ）**
#    - 一歩の立ち上がりは、2ms と 5ms の窓の実効値で、頂点の 20dB 下を越える所。numpy が無いので、ffmpeg で
#      16bit の生 PCM に落としてから素の Python で包絡を積んで見た（窓の送りは窓の長さの標本数で数える。
#      5ms を 0.005 秒として数えると、30 秒の録音の尻で 70ms ずれる）
#    - 頭は立ち上がりの 10ms ほど手前（踵が先に当たる一歩は、その当たりの手前）。頭 3ms をなだらかに入れる
#    - 尻は次の一歩の立ち上がりの 15ms 手前まで取り、余韻（床の響きと部屋の空気）を残す。尻 8ms だけなだらかに消す。
#      次の一歩の前に擦りや小さな当たりが先に来る物は、その手前で切る
#    - 外す物: 一歩の 0.06〜0.2 秒後に頂点の 20dB 以内の二つ目の当たりが来る物、塊の前に長い擦りが続く物、
#      尾の中に頂点の 30dB 以内の物音が混じる物、床との差が小さい弱い一歩（揃えると雑音まで持ち上がる）
#    **大きさ**: 0.5 秒おきに 10 回重ねて鳴らした物の integrated loudness（step_loudness_ola）を、
#    −28.5 LUFS（STEPS_TARGET_LUFS。前の村の既定の足音 Step1〜5 の電力の平均）に揃える。頂点が −1dB を越えるならそこで止める（前の足音は −3dB。
#    硬い床の鋭い当たりは頂点と大きさの差が 25〜30dB あり、−3dB では目標に届かない物が組の半分出た。
#    鳴らす側の音量は 0.28〜0.55 で、振れを足しても 0.62 倍なので、鳴った所では −5dB より下）。
#    今までの足音（Step・前の Gravel・Grass）は 0.5 秒に伸ばして繰り返して測っていたが、余韻が 0.5 秒を越えると
#    尻が数えられない。重ねて鳴らす測り方は、0.5 秒に収まる音では前と同じ値になり（差 0.1 LU 以内）、
#    越える音は余韻が次の一歩の頭に重なって鳴る分まで数える。余韻は頂点（5ms 窓の実効値）より 28〜50dB 低いので、数えても 0.1 LU ほどしか変わらない
#    確かめ用に、組ごとに並べた波形（線形と対数）とスペクトルを ANALYSIS_DIR に書き出す
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "steps" ]; then

STEPS_TARGET=$(steps_target)
echo "=== 足音の四つの組（目標 ${STEPS_TARGET} LUFS）==="

# 11-1. HardFloor1〜7.wav — 場面 8 の共用ガレージ、場面 4 の電車・教室・台所の床（Footsteps on hard floor、OxidVideos）
#    元は 13.80 秒、48kHz のステレオ mp3。左右の差は和より 19dB 低いので、平均してモノラルに畳む。
#    硬い床を 0.55〜0.65 秒の歩調で歩いた録音。一歩は 10ms ほどの鋭い当たりに 250〜500Hz の胴が付き、
#    0.1 秒ほどで床（頂点より 40〜45dB 下、−68dB 前後）まで落ちる。床には部屋の空気が残る。
#    40Hz より下はほぼ無い（−85dB）が、念のため 50Hz より下を落とす（2 次）。
#    採った七つ（秒）: 0.229 / 1.391 / 3.215 / 4.484 / 7.012 / 10.674 / 11.290 から、それぞれ次の一歩の 15ms 手前まで。
#    避けた物: 0.80 秒（弱い。床との差が小さい）、1.95〜2.9 秒（1.95 の一歩のあと 2.19 に擦り、2.54 と 2.73 に二つ当たる）、
#    3.85 秒（4.03 に二つ目）、5.13 秒（5.25 に二つ目）、5.78 秒（尾の 6.16・6.28 に物音）、6.37 秒（6.49 に二つ目）、
#    7.56 秒（7.63・7.71 に二つ目）、8.20 秒（尾の 8.63 に次の一歩の擦り）、8.76 秒（8.88 に擦り）、9.39・10.03 秒（擦りが続く）、
#    11.92 秒から後（12.25 の擦りと、12.79 の二つ目、13.3 からは録音の尻）
echo "--- HardFloor ---"
ffmpeg -y -v error -i "$SRC_HARD_FLOOR" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=50:poles=2" -c:a pcm_f32le "$TMP_DIR/hard_src.wav"
cut_steps HardFloor "$TMP_DIR/hard_src.wav" \
  "0.229-0.787 1.391-1.937 3.215-3.838 4.484-5.115 7.012-7.544 10.674-11.285 11.290-11.906" "$STEPS_TARGET" -1

# 11-2. Concrete1〜4.wav — 場面 2 の通りと路地裏、村の庭の煉瓦の小路とテラス、場面 4 の公営住宅の外階段とデッキ・公園の小径
#    （concrete footsteps 1、freesound_community）。前の Concrete1〜4（Kenney の Step から tools/make-steps.py で作った物。make-steps.py は消した）を置き替える。
#    元は 7.58 秒、24kHz のステレオ mp3（12kHz より上は無い）。左は右より 6dB 大きく、左右の差は和より 7dB 低い。
#    平均してモノラルに畳む（片方だけにすると胴が痩せる）。硬い靴でコンクリートを 0.45〜0.7 秒の歩調で歩いた録音。
#    一歩は 250〜500Hz の胴の厚い当たりで、0.1 秒ほどで床（頂点より 45〜50dB 下）まで落ちる。50Hz より下を落とす（2 次）。
#    採った四つ（秒）: 0.287 / 3.181 / 4.127 / 6.078。6.078 は尾の 6.44 に小さな物音があり、6.60 から次の一歩の擦りが始まるので 6.420 で切る。
#    **四つしか採れなかった。** 7.58 秒に 14 歩あるが、ほかは 0.98・1.64・2.62・4.58・6.71・7.20 秒（0.07〜0.16 秒後に
#    頂点の 5〜14dB 下の二つ目）、2.105 秒（0.10 秒後に 17dB 下の二つ目。しかも ほかより 12dB 弱く、揃えると床の雑音が
#    12dB 持ち上がる）、5.41・5.77 秒（ほかより 25dB 弱い）。村の庭（BuildVillageSound.HardSteps）が 1〜4 を指しているので、数もそのまま
echo "--- Concrete ---"
ffmpeg -y -v error -i "$SRC_CONCRETE" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=50:poles=2" -c:a pcm_f32le "$TMP_DIR/concrete_src.wav"
cut_steps Concrete "$TMP_DIR/concrete_src.wav" \
  "0.287-0.969 3.181-3.669 4.127-4.555 6.078-6.420" "$STEPS_TARGET" -1

# 11-3. Room1〜6.wav — 自室（場面 1・3・5・7）、場面 4 の公営住宅の部屋の中と台所の家の板と階段（step_sound.wav、freesound_community）
#    元は 15.50 秒、24kHz のステレオ mp3（左右は同じ。12kHz より上は無い）。部屋の床を 0.55〜0.65 秒の歩調で歩いた録音。
#    **40Hz より下に −44dB の揺れがずっと乗っている**（マイクの揺れか空調。60〜160Hz も足音の頭と 4〜10dB しか違わない）。
#    足音の芯は 160Hz〜2kHz にあるので、100Hz より下を 24dB/oct で落とす（2 次を二段）。落とした後の床は −60dB 前後で、
#    頂点より 30〜40dB 下（三つの組の中でいちばん床が近い。雑音の除去はしていない）。
#    採った六つ（秒）: 1.656 / 4.117 / 8.111 / 9.245 / 11.001 / 11.524。8.111 と 9.245 は踵が 15〜35ms 先に当たるので、その手前から。
#    4.117 は 4.66 から次の一歩の擦りが始まるのでその手前で切る。
#    避けた物: 9.84 秒（鋭い当たりが突き出て、頂点の天井で目標より 2dB 足りない）、0.24 秒（0.09 秒後に 8dB 下の二つ目）、1.01 秒（0.2 秒後に二つ目）、2.34・2.94・3.53・5.80 秒（0.07〜0.1 秒後に
#    二つ目か擦り）、5.28 秒（塊が 60ms 続けて擦れる）、4.73・6.45・7.01・7.64・12.09・12.64 秒（弱いか、頭の前に当たり）、
#    13.2 秒から後（歩調が乱れ、録音の尻へ向けて弱まる）
echo "--- Room ---"
ffmpeg -y -v error -i "$SRC_ROOM_STEP" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=100:poles=2,highpass=f=100:poles=2" -c:a pcm_f32le "$TMP_DIR/room_step_src.wav"
cut_steps Room "$TMP_DIR/room_step_src.wav" \
  "1.656-2.326 4.117-4.660 8.111-8.747 9.245-9.835 11.001-11.519 11.524-12.078" "$STEPS_TARGET" -1

# 11-4. Rug1〜6.wav — 自室（場面 1・3・5・7）のラグの上（footsteps_1、freesound_community）。オーナー、2026-09-29
#    「自室のラグの上を歩く時の音を変更」。前はラグの上も板の床と同じ Room1〜6 が鳴っていた。
#    元は 13.87 秒、24kHz のステレオ mp3（左右は同じ。12kHz より上は無い）。頭の 3 秒は無音（−85dB より下）で、
#    その後に柔らかい床を 0.6 秒ほどの歩調で 17 歩。一歩は踵から爪先へ転がる擦れ（630Hz〜5kHz）が 0.2 秒ほど続く。
#    **一歩ごとに 40Hz より下の大きな揺れ（足が床に着いた時の揺れと思われる。中身の帯より 30dB 上）が乗る。**
#    70Hz より下を 24dB/oct で落とす（2 次を二段）。落とした後、一歩の頂点（5ms 窓の実効値）は −44.6〜−50.5dB、
#    歩の間の床は −70〜−85dB。
#    採った六つ（秒）: 3.316 / 3.877 / 4.519 / 5.108 / 9.474 / 10.733 の 10ms 手前から、それぞれ次の一歩の 15ms 手前まで。
#    避けた物: 5.762・6.371・7.604・8.233・10.068・13.221 秒（擦れが引いた 0.17〜0.25 秒後に二つ目の当たり）、
#    6.980 秒（ほかより 3〜8dB 弱い）、8.864 秒（頂点の前に 0.2 秒の擦り）、11.323・11.967・12.574 秒（尾の床が
#    −57〜−65dB。次の一歩の前に擦りが来る）
echo "--- Rug ---"
ffmpeg -y -v error -i "$SRC_RUG_STEP" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=70:poles=2,highpass=f=70:poles=2" -c:a pcm_f32le "$TMP_DIR/rug_step_src.wav"
cut_steps Rug "$TMP_DIR/rug_step_src.wav" \
  "3.306-3.862 3.867-4.504 4.509-5.093 5.098-5.747 9.464-10.053 10.723-11.308" "$STEPS_TARGET" -1

fi   # PART=all か steps

# ---------------------------------------------------------------------------
# 12. Breathing.wav — 場面 1 の冒頭の呼吸（輪。黒いうちから鳴らし、ジャックを抜いたら薄れて止む）
#    「Breathing」（freesound_community。作者 SofieHolmark（Freesound）。Pixabay のタグは Mouth / Human / Breath /
#    Breathing / Female。頁に AI generated の表示もタグも無い）。元は 20.74 秒、24kHz のステレオ mp3。
#    元がとても小さい（左 −48.7dB・右 −49.1dB の実効値、頂点 −33dB）。
#    **モノラルへは左右の平均で畳む。** 左右の和と差を測って決めた:
#    - 丸ごとの平均は左右より 5dB 小さく、差のほうが和より大きい（位相の相関の平均 −0.21）。削れているのは
#      20Hz より下の、左右で逆向きに揺れる低い揺れ（差 −53dB・和 −67dB。マイクの揺れと思われる）で、息ではない
#    - 20Hz より上では差は和より 2dB 下、80Hz より上では 5dB 下。オクターブごとの和と左右の平均の差は
#      500Hz〜8kHz（息の芯）で −0.6〜−1.0dB、250Hz で −2.4dB、125Hz 以下で −3.8〜−5.4dB（低い帯は部屋の揺れで、息と関わりが薄い）
#    - 200Hz より上の左右の相互相関は、ずれ 0 で 0.67 がいちばん高い（±1 標本で 0.59〜0.67）。左右に時間のずれが無いので、
#      平均しても櫛形の欠けは出ない（0.67 の相関なら平均で落ちるのは 0.8dB だけ）
#    - 片側だけにしないのは、息ごとに左右の大きさが 3〜7dB 入れ替わる（「左右に振れている」）ため。片側では息ごとの大きさがばらつく
#    150Hz より下は息のあいだの静かな所でも −61〜−66dB あり、息の間（−58dB）と大差ない部屋の揺れなので、100Hz より下を
#    24dB/oct で落とす（2 次を二段）。
#    息の並び: 高域寄りで短い吸う息（1.0〜1.2 秒。2.5kHz より上が 200Hz〜1kHz より 11〜15dB 下）と、低域寄りで長く細る
#    吐く息（1.3〜1.4 秒。同じ比で 14〜19dB 下）が、3.1 秒ほどで一巡する。吐き終わりに 0.1 秒ほどの静かな所（20ms 窓の実効値で
#    −77〜−82dB）がある: 3.34 / 6.51 / 9.73 / 12.85 / 15.80 / 18.61 秒。頭の一巡（0.4〜3.2 秒）は吸う息が明るすぎ（同じ比 −3dB）て外す。
#    3.28〜18.66 秒を切り出し、尻 0.08 秒（18.58〜18.66 秒、吐き終わりの静かな所）を頭 0.08 秒（3.28〜3.36 秒、同じく静かな所）へ
#    等パワー(qsin)で重ねて輪にする。輪は 15.30 秒で、吸って吐くのが 5 回（4 回目の吸う息だけ 6dB 弱い）。継ぎ目は静かな所の中なので聞こえない。
#    44.1kHz のモノラルへ。大きさは integrated −24 LUFS に、頂点 −1dB の天井を添えて揃える（鳴らす側の大きさは
#    RoomIntroDirector の breathVolume。自室の空気の音 RoomTone（−26.6 LUFS を 0.5 で鳴らす）と並べて決める）
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "breath" ]; then

echo "=== Breathing.wav ==="
BREATH_START=3.28
BREATH_END=18.66
BREATH_FADE=0.08
BREATH_TARGET=-24
BREATH_CEIL=-1
BREATH_LEN=$(awk "BEGIN{print $BREATH_END-$BREATH_START}")
BREATH_BODYEND=$(awk "BEGIN{print $BREATH_LEN-$BREATH_FADE}")

# 丸ごと畳んでから切る（mp3 の頭で探すより、切り口が標本の単位で決まる）
ffmpeg -y -v error -i "$SRC_BREATH" \
  -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=100:poles=2,highpass=f=100:poles=2,atrim=start=${BREATH_START}:end=${BREATH_END},asetpts=PTS-STARTPTS" \
  -c:a pcm_f32le "$TMP_DIR/breath_seg.wav"

ffmpeg -y -v error -i "$TMP_DIR/breath_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${BREATH_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${BREATH_BODYEND}:end=${BREATH_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${BREATH_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/breath_loop.wav"

BREATH_I=$(ffmpeg -hide_banner -nostats -i "$TMP_DIR/breath_loop.wav" -af ebur128 -f null - 2>&1 | grep -E "^\s+I:" | tail -1 | grep -oE '[-0-9.]+' | head -1)
BREATH_PK=$(ffmpeg -hide_banner -i "$TMP_DIR/breath_loop.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
BREATH_GAIN=$(awk "BEGIN{g=$BREATH_TARGET - ($BREATH_I); c=$BREATH_CEIL - ($BREATH_PK); printf \"%.2f\", (g < c ? g : c)}")
echo "Breathing: measured I=${BREATH_I} LUFS, peak=${BREATH_PK}dB, applying gain=${BREATH_GAIN}dB"
ffmpeg -y -v error -i "$TMP_DIR/breath_loop.wav" -af "volume=${BREATH_GAIN}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$OUT_DIR/Breathing.wav"
printf "  Breathing.wav %s 秒 / %s LUFS / 頂点 %s dB\n" \
  "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/Breathing.wav")" \
  "$(ffmpeg -hide_banner -nostats -i "$OUT_DIR/Breathing.wav" -af ebur128 -f null - 2>&1 | grep -E "^\s+I:" | tail -1 | grep -oE '[-0-9.]+' | head -1)" \
  "$(ffmpeg -hide_banner -i "$OUT_DIR/Breathing.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')"

# 継ぎ目: 輪の末尾 1 秒のあとに頭 1 秒をつなぐ（loop で鳴らしたときと同じ並び）
BREATH_DUR=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/Breathing.wav")
BREATH_TAILST=$(awk "BEGIN{print $BREATH_DUR-1}")
ffmpeg -y -v error -i "$OUT_DIR/Breathing.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=${BREATH_TAILST},asetpts=PTS-STARTPTS[t];
[b]atrim=end=1,asetpts=PTS-STARTPTS[h];
[t][h]concat=n=2:v=0:a=1[s]
" -map "[s]" -c:a pcm_s16le "$ANALYSIS_DIR/Breathing_seam.wav"
ffmpeg -y -v error -i "$ANALYSIS_DIR/Breathing_seam.wav" -lavfi "showwavespic=s=1600x300:colors=0x3070c0:scale=log" -frames:v 1 "$ANALYSIS_DIR/Breathing_seam_wave.png"
ffmpeg -y -v error -i "$ANALYSIS_DIR/Breathing_seam.wav" -lavfi "showspectrumpic=s=1600x420:fscale=lin:legend=1:color=intensity:gain=2:start=0:stop=12000:win_func=hann" "$ANALYSIS_DIR/Breathing_seam_spec.png"
ffmpeg -y -v error -i "$OUT_DIR/Breathing.wav" -filter_complex "
[0:a]asplit=2[w][s];
[w]showwavespic=s=1600x300:colors=0x3070c0:scale=log[wv];
[s]showspectrumpic=s=1600x420:fscale=lin:legend=0:color=intensity:gain=2:stop=12000[sp];
[wv][sp]vstack=inputs=2[out]
" -map "[out]" -frames:v 1 "$ANALYSIS_DIR/Breathing_sheet.png"

fi   # PART=all か breath

# ---------------------------------------------------------------------------
# 13・14 節の単発の音を切り出して揃える道具。どちらからも呼ぶので、PART の分岐の外に置く
# 揃える大きさは Drag.wav（吸う息）の momentary の最大、頂点の天井は −3dB（13 節の頭に書いた決まり）
# ---------------------------------------------------------------------------
SMOKE_TARGET_M=-30.6
SMOKE_CEIL=-3

# 一番大きい momentary（400ms の窓）の大きさ。後ろに 1 秒の無音を足して、尻の窓まで数える
momentary_max () {
  ffmpeg -hide_banner -nostats -i "$1" -af "apad=pad_dur=1,ebur128=metadata=1,ametadata=print:key=lavfi.r128.M" -f null - 2>&1 \
    | grep -oE "lavfi.r128.M=[-0-9.]+" | cut -d= -f2 | sort -g | tail -1
}
peak_db () {
  ffmpeg -hide_banner -i "$1" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$'
}

# $1 名前  $2 元  $3 頭（秒）  $4 尻（秒）  $5 低域を落とすフィルター（空なら落とさない）  $6 尻をなだらかにする秒
# $7 揃える大きさから上げる分（dB。無ければ 0）  $8 頂点の天井（dB。無ければ SMOKE_CEIL）
smoke_cut () {
  local name="$1" src="$2" s="$3" e="$4" lo="$5" tail="$6" raise="${7:-0}" ceil="${8:-$SMOKE_CEIL}" len fo m pk gain out
  len=$(awk "BEGIN{printf \"%.3f\", $e-$s}")
  fo=$(awk "BEGIN{printf \"%.3f\", $len-$tail}")
  # 丸ごと 44.1kHz に直してから切る（mp3 の頭で探すより、切り口が標本の単位で決まる）
  ffmpeg -y -v error -i "$src" \
    -af "aresample=44100${lo:+,$lo},atrim=start=${s}:end=${e},asetpts=PTS-STARTPTS,afade=t=in:st=0:d=0.005,afade=t=out:st=${fo}:d=${tail}" \
    -ac 1 -c:a pcm_f32le "$TMP_DIR/${name}_cut.wav"
  m=$(momentary_max "$TMP_DIR/${name}_cut.wav")
  pk=$(peak_db "$TMP_DIR/${name}_cut.wav")
  gain=$(awk "BEGIN{g=$SMOKE_TARGET_M + ($raise) - ($m); c=$ceil - ($pk); printf \"%.2f\", (g < c ? g : c)}")
  out="$OUT_DIR/${name}.wav"
  ffmpeg -y -v error -i "$TMP_DIR/${name}_cut.wav" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$out"
  printf "  %-13s %6.3f〜%6.3f 秒  %s 秒  momentary 最大 %6s LUFS / 頂点 %6.1f dB → %+6.2f dB → %6s LUFS / 頂点 %6.1f dB\n" \
    "$name" "$s" "$e" "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$out")" "$m" "$pk" "$gain" \
    "$(momentary_max "$out")" "$(peak_db "$out")"
  ffmpeg -y -v error -i "$out" -filter_complex "
[0:a]asplit=2[w][s];
[w]showwavespic=s=1600x300:colors=0x3070c0:scale=log[wv];
[s]showspectrumpic=s=1600x420:fscale=lin:legend=0:color=intensity:gain=2:stop=20000[sp];
[wv][sp]vstack=inputs=2[o]
" -map "[o]" -frames:v 1 "$ANALYSIS_DIR/${name}_sheet.png"
}

# ---------------------------------------------------------------------------
# 13. 煙草の三つ（PackPull.wav / Zippo.wav / CigaretteLit.wav）— 場面 1 で煙草を取って火を点けるまで（オーナー、2026-09-28）
#    「煙草を箱からとる音を追加」「ライターの音にZippoの開閉音を追加する。…開いて、点火して、閉じるまでの音が入っている。
#    点火したタイミングで、煙草に火が移った音を鳴らして」。切り出す範囲はオーナーの指定（元の名前の尻に付けた時刻）。
#    前の LighterClick.wav（OpenGameArt の Zippo の金属音）と LighterFlame.wav（Pixabay の flint）は、ジッポの一本に置き替えた。
#    - PackPull.wav: 「cigarette box handling shaking dropping」（freesound_community）の 0〜2.434 秒。元は 133.51 秒、48kHz のモノラル mp3。
#      頭はデジタルの無音、尻（2.42 秒）は次の物音の手前の静かな所（−74dB）。低い揺れはほとんど無いので低域は落とさない
#    - Zippo.wav: 「FOLEY - Zippo Cigarette Lighter Open and Close Sound Effects」（Fronbondi_Skegs）の 1.630〜5.321 秒。
#      元は 18.74 秒、48kHz のモノラル mp3。切り出しの中に、蓋を開ける金属音（0.35 秒、響きの線が残る）・フリントを擦る音
#      （0.954 秒から 50ms ほどの雑音の塊。点火した瞬間）・蓋を閉じる音（2.43 秒と 2.55 秒の二段）が入っている。
#      地に 40〜160Hz の揺れ（静かな所で −53dB）が乗っているので、250Hz より下を 24dB/oct で落とした（静かな所 −63.5dB、
#      三つの音は 0.1dB も削れない）。**点火の時刻は SmokeBeats.StrikeInZippo が持つ**（下で測って表示する。素材や切り出しを替えたら合わせる）
#    - CigaretteLit.wav: 「Cigarette suck」（freesound_community）の 0〜3.142 秒。元は 3.53 秒、44.1kHz のモノラル mp3。
#      40Hz より下に大きな揺れ（吸う息がマイクに当たった物と思われる。全体の実効値の大半）があり、中身（0.72 秒の口元の当たり、
#      0.88〜1.84 秒の葉が燃える小さなはぜ、その後の細い尾）は 5〜20kHz にある。250Hz より下を 24dB/oct で落とした
#      （頭の静かな所 −68.6dB、はぜは 0.3dB しか削れない）。聞こえ始めは頭から 0.72 秒
#    大きさは三つとも、一番大きい 400ms の窓の大きさ（momentary の最大）を Drag.wav（−30.6 LUFS。吸う息。はぜの音で、
#    前の LighterFlame.wav も −30.3 で並んでいた）に揃え、頂点 −3dB の天井を添えた。Blow.wav（吐く息）は −20.1 で一段大きい。
#    ジッポだけは別に揃える（下の ZIPPO_*）。44.1kHz のモノラル、頭 5ms と尻 20〜50ms をなだらかにした
#
#    **ジッポの大きさ**（オーナー、2026-09-29「ライターの音を大きく」、同日「ジッポの音自体まだ小さい」）
#    一度目は揃えた所から 6dB 上げた（momentary の最大 −24.6 LUFS）が、まだ小さく聞こえた。鳴らす道は三つとも同じ
#    （Player/Main Camera/Voice、音量 0.4、2D、ミキサー無し）なので、差は素材の中身にある。ジッポの中身は短い当たりが
#    三つ（蓋を開ける 0.35 秒の金属音・フリントを擦る 50ms・蓋を閉じる 2.43 秒と 2.55 秒の二段）で、間は静か。
#    400ms の窓で揃えると、短い当たりは窓の中で薄まって数えられ、当たりの胴（響きの尾）は頂点より 20〜30dB 低いまま残る。
#    100ms の窓の一番大きい所で比べると、箱の音（2.4 秒続く紙と指の擦れ）の −27.9dB に対して、6dB 上げた後でも
#    蓋を開ける音 −22.0・点火 −34.6・蓋を閉じる音 −24.5dB。**点火は箱の音より 7dB 小さかった**（部屋の空気の音に紛れる）。
#    そこで当たりの頭を 4 分の 1 に潰して（−30dB から上、アタック 0.3ms、リリース 60ms）胴を持ち上げ、
#    頂点が天井の −1dB に当たるまで上げる（ほかの二つの天井は −3dB。momentary の最大は −17.1 LUFS）。
#    100ms の窓で、蓋を開ける音 −15.2・点火 −22.9・蓋を閉じる音 −20.3dB（箱の音より 12.7・5.0・7.6dB 上）。
#    閾値を −36・−40dB に下げても点火と蓋を開ける音の差は 0.4dB しか縮まず、間の静かな所が 4〜7dB 持ち上がるだけなので −30dB
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "smoke" ]; then

echo "=== PackPull.wav / Zippo.wav / CigaretteLit.wav ==="
# ジッポだけの揃え方。当たりを潰す圧縮、揃える大きさから上げる分（dB）、頂点の天井（dB）。
# 上げる分は天井で止まるように多めに取る（今は天井で止まって、揃える所から 13.5dB 上）
ZIPPO_COMP="acompressor=threshold=-30dB:ratio=4:attack=0.3:release=60:knee=4"
ZIPPO_RAISE=14
ZIPPO_CEIL=-1

LOW_CUT="highpass=f=250:poles=2,highpass=f=250:poles=2"
smoke_cut PackPull     "$SRC_PACK"  0     2.434 ""          0.030
smoke_cut Zippo        "$SRC_ZIPPO" 1.630 5.321 "$LOW_CUT,$ZIPPO_COMP"  0.020 "$ZIPPO_RAISE" "$ZIPPO_CEIL"
smoke_cut CigaretteLit "$SRC_LIT"   0     3.142 "$LOW_CUT"  0.050

# 点火の時刻: 蓋を開ける音が引いた後（0.6 秒から）で、4ms の窓の実効値が初めて −45dB を越える所（静かな所は −63dB）。
# SmokeBeats.StrikeInZippo と合わせる。大きさを揃える前の切り出しで測る（揃えた後だと閾値がずれる。
# 圧縮は −30dB より上しか触らないので、−45dB の越え目は変わらない）
STRIKE=$(ffmpeg -hide_banner -nostats -i "$TMP_DIR/Zippo_cut.wav" \
  -af "asetnsamples=n=176:p=0,astats=metadata=1:reset=1,ametadata=print:key=lavfi.astats.Overall.RMS_level" -f null - 2>&1 \
  | awk '/pts_time/{t=$NF; sub(/.*pts_time:/,"",t)} /RMS_level/{split($0,a,"="); print t, a[2]}' \
  | awk '$1>=0.6 && $2>-45 {printf "%.3f", $1; exit}')
echo "  Zippo の点火（フリントを擦る音の頭）: ${STRIKE} 秒"

fi   # PART=all か smoke

# ---------------------------------------------------------------------------
# 14. 場面 1 の物音の二つ（ChairRise.wav / PaperTurn.wav）（オーナー、2026-09-29）
#    切り出す範囲はオーナーの指定（Pixabay の元の名前の尻に付けた時刻）。
#    - ChairRise.wav: 「椅子から立ち上がる際の音を追加」。「couch quick rise up 4」（freesound_community）の 4.982〜7.730 秒。
#      元は 13.70 秒、24kHz のステレオ mp3（左右は同じ。12kHz より上は無い）。ソファのクッションが沈みから戻って
#      軋む音で、中身は 0.1〜0.9 秒（一番大きいのは 0.5〜0.6 秒）の 80〜600Hz、その後は部屋の静かな所（−62〜−72dB）。
#      低い揺れは無く（40Hz より下は −78dB）、80Hz より下の分も沈みの音なので、低域は落とさない。
#      自室の椅子から立つたびに鳴らす（SceneFlow.PlayRise。場面 1 のジャケットの後、場面 7 のジャックの後）
#    - PaperTurn.wav: 「メモにインタラクトしたときの紙の音を追加」。「paper turn」（freesound_community）の 4.043〜6.474 秒。
#      元は 10.75 秒、24kHz のステレオ mp3（左右は同じ）。紙をめくる擦れと返る音（0.4〜1.2 秒の 1.2〜5kHz）に、
#      紙か手がマイクに当たった低い揺れ（40〜80Hz、中身の帯より 6〜10dB 上）が乗る。150Hz より下を 24dB/oct で落とす（2 次を二段）。
#      クリップボードのメモを調べた時に鳴らす（Interactable.sound。場面 1 と、同じ部屋を組み直す場面 3・5・7）
#    大きさは、一番大きい 400ms の窓（momentary の最大）を −26 LUFS にする（箱から一本取る音の −30.6 より 4.6dB 上。
#    体ごと動く音と、手元で鳴る紙の音なので、指先の箱の音より一段大きく）。頂点の天井は −3dB。
#    椅子は −26.0 LUFS・頂点 −9.8dB。紙はめくる瞬間の当たりが鋭く、天井で止まって −26.8 LUFS・頂点 −3.0dB。
#    鳴らす道は煙草の三つと同じ（Player/Main Camera/Voice、音量 0.4、2D）。44.1kHz のモノラル、頭 5ms と尻 50ms をなだらかにした
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "foley" ]; then

echo "=== ChairRise.wav / PaperTurn.wav ==="
# 揃える大きさ（−26 LUFS）の、SMOKE_TARGET_M（−30.6 LUFS）から上の分（dB）
FOLEY_RAISE=4.6
smoke_cut ChairRise "$SRC_COUCH" 4.982 7.730 "pan=mono|c0=0.5*c0+0.5*c1"                                                 0.050 "$FOLEY_RAISE"
smoke_cut PaperTurn "$SRC_PAPER" 4.043 6.474 "pan=mono|c0=0.5*c0+0.5*c1,highpass=f=150:poles=2,highpass=f=150:poles=2" 0.050 "$FOLEY_RAISE"

fi   # PART=all か foley

# ---------------------------------------------------------------------------
# 15. Heels1〜6.wav — 場面 2 の売り買いで、買い手 C（女）が卓の向こうへ歩いてくるヒールの足音
#    （オーナー、2026-09-29「買い手が現れるときは足音と一緒に。女性の足音はヒールっぽくしてほしい」）。男の買い手は通りと同じ Concrete1〜4。
#    「Footsteps heels pavement denoised」（YannSauvin、Freesound、CC0 1.0。https://freesound.org/people/YannSauvin/sounds/778103/）。
#    Freesound の試聴用の mp3（高い方。48kHz のモノラル、52.5 秒、188kbps）を落として使う（元の wav を落とすには会員の登録が要る）。
#    unity/RawAssets/audio/freesound/ に置く（git に入れない）。
#    ヒールで舗道を 0.545 秒ほどの歩調で歩いた録音。雑音を除いてあり、歩の間の床は −57〜−63dB（一歩の頂点の 40〜45dB 下）。
#    一歩は踵の鋭い当たりに、72〜80ms 後の爪先の当たり（頂点の 7〜24dB 下）が続く。ヒールの「カツ」の形なので、二つ目も一歩に含める
#    （6・11 節の「二つ目の当たりがある物は外す」は、靴底が二度鳴る物を外す決まりで、ここには当てない）。
#    100Hz より下は中身より 28dB 低い（−67dB）。ほかの組と揃えて 50Hz より下を落とす（2 次）。
#    採った六つ（秒）: 2.974 / 3.520 / 4.063 / 4.608 / 5.695 / 6.242 の 10ms 手前から、それぞれ次の一歩の 15ms 手前まで。
#    避けた物: 5.149 秒（尾の 5.6 秒に −44dB の物音）、6.773・7.364 秒（尾に −44〜−46dB の物音）、
#    7.852 秒から後（歩調が乱れ、弱い物音が混じる）。大きさは 11 節と同じ（一歩あたり −28.5 LUFS、頂点 −1dB の天井）
# ---------------------------------------------------------------------------
SRC_HEELS="${SRC_FREESOUND_DIR:-$SCRIPT_DIR/../unity/RawAssets/audio/freesound}/YannSauvin-footsteps-heels-pavement-denoised-778103-hq.mp3"
if [ "$PART" = "all" ] || [ "$PART" = "heels" ]; then

echo "=== Heels1〜6.wav（目標 $(steps_target) LUFS）==="
ffmpeg -y -v error -i "$SRC_HEELS" -af "aresample=44100,highpass=f=50:poles=2" -ac 1 -c:a pcm_f32le "$TMP_DIR/heels_src.wav"
cut_steps Heels "$TMP_DIR/heels_src.wav" \
  "2.964-3.505 3.510-4.048 4.053-4.593 4.598-5.134 5.685-6.227 6.232-6.758" "$(steps_target)" -1

fi   # PART=all か heels

# ---------------------------------------------------------------------------
# 16. 場面 9・10（イングランドの田舎の村の朝と対面）の短い効果音の四つ
#    （VillageBell.wav / VillageKitchen.wav / VillageDog.wav / BackDoor.wav）。PART=all か village-life で作る。
#    どれも録音の素材だけで作る（合成音は使わない）。44.1kHz のモノラル。ワンショットは頂点 −6dB、輪（台所）は実効値 −30dBFS。
#    Unity 側の音源の音量でさらに絞る前提なので、波形は小さすぎなくてよい。
#    Freesound の素材は試聴用の mp3（-hq）を元の名前（<音の番号>_<作者の番号>-hq.mp3）のまま SRC_FREESOUND_DIR に置く（git に入れない）。
#    どれも CC0 1.0（頁の表示を確認した）。
# ---------------------------------------------------------------------------
if [ "$PART" = "all" ] || [ "$PART" = "village-life" ]; then

SRC_FS_DIR="${SRC_FREESOUND_DIR:-$SCRIPT_DIR/../unity/RawAssets/audio/freesound}"
SRC_KETTLE_BED="$SRC_FS_DIR/476441_8644110-hq.mp3"   # shelbyshark「TeaKettleBoilThenWhistle.wav」（88.8 秒、44.1kHz ステレオ）
SRC_KETTLE_WHISTLE="$SRC_FS_DIR/265017_4101863-hq.mp3"   # sethlind「Tea kettle boiling whistling.wav」（27.7 秒、48kHz モノラル）
SRC_PLATES="$SRC_FS_DIR/144185_544580-hq.mp3"   # lolamadeus「plates clanking.wav」（10.4 秒、44.1kHz ステレオ）
SRC_DOG="$SRC_FS_DIR/163459_2965892-hq.mp3"   # LittleBigSounds「LBS_FX DOG Small Alert Bark001.wav」（1.95 秒、48kHz モノラル）
SRC_BACKDOOR="$SRC_FS_DIR/125958_981397-hq.mp3"   # Ryding「Wooden door open-close」（2.87 秒、48kHz ステレオ）

# 頂点（dB）
peak_db () {
  ffmpeg -hide_banner -i "$1" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$'
}
# 頂点を $3 dB に揃えて 16bit の wav に書く。$1 入力  $2 出力
write_at_peak () {
  local pk gain
  pk=$(peak_db "$1")
  gain=$(awk "BEGIN{printf \"%.2f\", $3 - ($pk)}")
  ffmpeg -y -v error -i "$1" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$2"
  printf "  %s %s 秒 / 頂点 %s dB → %s dB（ゲイン %+.2f dB） / 実効値 %s dB\n" "$(basename "$2")" \
    "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$2")" "$pk" "$(peak_db "$2")" "$gain" "$(band_rms "$2" "")"
}
# 実効値を $3 dB に揃えた wav を書く。$1 入力  $2 出力
write_at_rms () {
  local r gain
  r=$(band_rms "$1" "")
  gain=$(awk "BEGIN{printf \"%.2f\", $3 - ($r)}")
  ffmpeg -y -v error -i "$1" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_f32le "$2"
}

# 16-1. VillageBell.wav — 遠くの教会の鐘が数打ち鳴る一続き
#    素材は 5 節の VillageMorning と同じ whichford（309.2 秒）の 268〜300 秒の鐘。1 秒窓の実効値が低い（−45dB 台）ので、
#    スペクトルで見ると、鐘の打ち（480・560・720・850・1100・1240Hz の長く伸びる音程）は 286〜297 秒に約 2.7 秒おきに 5 回並ぶ
#    （285.8・288.4・291.2・293.9・296.7 秒ごろ）。それより前は鳥の声に隠れ、後は途切れる。
#    285.4〜297.0 秒（11.6 秒）を採用。ステレオを 1 つに畳み、150Hz より下の唸りを 24dB/oct で落とす（2 次を二段）。
#    鳥の声（1.5〜2.5kHz の上り下りの鳴き声）は鐘より大きいので、1400Hz より上も 24dB/oct で落とす（鐘の音程は 1240Hz まで）。
#    頭 0.15 秒と尻 3 秒をなだらかにする。頂点を −6dB に揃える。
echo "=== VillageBell.wav ==="
ffmpeg -y -v error -ss 285.4 -t 11.6 -i "$SRC_WHICHFORD" \
  -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=150:poles=2,highpass=f=150:poles=2,lowpass=f=1400:poles=2,lowpass=f=1400:poles=2,afade=t=in:st=0:d=0.15:curve=qsin,afade=t=out:st=8.6:d=3.0:curve=qsin" \
  -c:a pcm_f32le "$TMP_DIR/bell_cut.wav"
write_at_peak "$TMP_DIR/bell_cut.wav" "$OUT_DIR/VillageBell.wav" -6

# 16-2. VillageKitchen.wav — 開いた台所の窓から漏れる、薬缶の湯が鳴る音と食器が触れ合う音（輪、14 秒）
#    三つの素材を重ねる。
#    - 湯の音の床: shelbyshark の「TeaKettleBoilThenWhistle」の 26〜42 秒（16 秒）。0〜60 秒は −45〜−47dB で平らな、
#      コンロの火と湯の鳴りの広い帯域の音（60 秒から後は笛が立ち上がるので使わない）。120Hz より下を落とす。
#      末尾 2 秒を頭へ等パワー(qsin)で重ねて輪にする（14 秒）
#    - 薬缶の笛: sethlind の「Tea kettle boiling whistling」の 13.3〜16.3 秒（3 秒）。笛は 10.5〜15.5 秒に 5.5kHz で平らになり、
#      15.5 秒から下がる。頭 0.6 秒と尻 1.2 秒をなだらかにして短く小さく、輪の 4.2 秒から入れる（実効値は床より 3dB 上）
#    - 食器の触れ合い: lolamadeus の「plates clanking」から三つ（0.3〜1.35 / 6.0〜6.9 / 8.0〜8.7 秒）。台所の外へ漏れて
#      聞こえるように 400Hz より下と 6kHz より上を落とし、輪の 1.8 / 8.6 / 11.2 秒へ入れる（頂点は床の実効値より 16dB 上）
#    重ねた後、実効値を −30dBFS に揃える。笛と食器は輪の継ぎ目（末尾 2 秒）にかからない
echo "=== VillageKitchen.wav ==="
K_LEN=16; K_FADE=2; K_BODYEND=$((K_LEN-K_FADE))
ffmpeg -y -v error -ss 26 -t $K_LEN -i "$SRC_KETTLE_BED" -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=120:poles=2" -c:a pcm_f32le "$TMP_DIR/kitchen_bed_seg.wav"
ffmpeg -y -v error -i "$TMP_DIR/kitchen_bed_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${K_BODYEND},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${K_BODYEND}:end=${K_LEN},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${K_FADE}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_f32le "$TMP_DIR/kitchen_bed_loop.wav"
write_at_rms "$TMP_DIR/kitchen_bed_loop.wav" "$TMP_DIR/kitchen_bed.wav" -32
KITCHEN_BED_RMS=-32
KITCHEN_DUR=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$TMP_DIR/kitchen_bed.wav")

ffmpeg -y -v error -ss 13.3 -t 3.0 -i "$SRC_KETTLE_WHISTLE" -af "aresample=44100,afade=t=in:st=0:d=0.6:curve=qsin,afade=t=out:st=1.8:d=1.2:curve=qsin" -c:a pcm_f32le "$TMP_DIR/kitchen_whistle_cut.wav"
write_at_rms "$TMP_DIR/kitchen_whistle_cut.wav" "$TMP_DIR/kitchen_whistle.wav" $((KITCHEN_BED_RMS+3))

k=0
for c in "0.3-1.35" "6.0-6.9" "8.0-8.7"; do
  k=$((k+1)); s=${c%-*}; e=${c#*-}; len=$(awk "BEGIN{print $e-$s}")
  ffmpeg -y -v error -ss "$s" -t "$len" -i "$SRC_PLATES" \
    -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=400:poles=2,lowpass=f=6000:poles=2,afade=t=in:st=0:d=0.02,afade=t=out:st=$(awk "BEGIN{print $len-0.1}"):d=0.1" \
    -c:a pcm_f32le "$TMP_DIR/kitchen_plate${k}_cut.wav"
  # 頂点を床の実効値より 16dB 上に
  write_at_peak "$TMP_DIR/kitchen_plate${k}_cut.wav" "$TMP_DIR/kitchen_plate${k}.wav" $((KITCHEN_BED_RMS+16)) > /dev/null
done

ffmpeg -y -v error -i "$TMP_DIR/kitchen_bed.wav" -i "$TMP_DIR/kitchen_whistle.wav" \
  -i "$TMP_DIR/kitchen_plate1.wav" -i "$TMP_DIR/kitchen_plate2.wav" -i "$TMP_DIR/kitchen_plate3.wav" -filter_complex "
[1:a]adelay=4200:all=1[w];
[2:a]adelay=1800:all=1[p1];
[3:a]adelay=8600:all=1[p2];
[4:a]adelay=11200:all=1[p3];
[0:a][w][p1][p2][p3]amix=inputs=5:normalize=0:duration=first[o]
" -map "[o]" -c:a pcm_f32le "$TMP_DIR/kitchen_mix.wav"
write_at_rms "$TMP_DIR/kitchen_mix.wav" "$TMP_DIR/kitchen_final.wav" -30
ffmpeg -y -v error -i "$TMP_DIR/kitchen_final.wav" -c:a pcm_s16le "$OUT_DIR/VillageKitchen.wav"
printf "  VillageKitchen.wav %s 秒 / 実効値 %s dB / 頂点 %s dB\n" "$KITCHEN_DUR" "$(band_rms "$OUT_DIR/VillageKitchen.wav" "")" "$(peak_db "$OUT_DIR/VillageKitchen.wav")"

# 16-3. VillageDog.wav — 遠くの庭で犬が二度吠える（2.6 秒）
#    LittleBigSounds の「LBS_FX DOG Small Alert Bark001」（小型犬の警戒の吠え。1.95 秒。0.30〜0.72 秒と 0.72〜1.0 秒の二度。
#    1〜3.2kHz が中身）。近くで録っているので、200Hz より下を落とし、3.4kHz より上を落として遠くの聞こえ方にし、
#    0.11 秒後と 0.23 秒後の弱い反響（庭の塀や家の壁）を足す。尻に 0.65 秒の静かな所を足して 2.6 秒にし、尻 0.5 秒をなだらかにする。
#    頂点を −6dB に揃える
echo "=== VillageDog.wav ==="
ffmpeg -y -v error -i "$SRC_DOG" \
  -af "aresample=44100,highpass=f=200:poles=2,lowpass=f=3400:poles=2,aecho=0.8:0.6:110|230:0.30|0.15,apad=whole_dur=2.6,atrim=0:2.6,afade=t=in:st=0:d=0.02,afade=t=out:st=2.1:d=0.5:curve=qsin" \
  -c:a pcm_f32le "$TMP_DIR/dog_cut.wav"
write_at_peak "$TMP_DIR/dog_cut.wav" "$OUT_DIR/VillageDog.wav" -6

# 16-4. BackDoor.wav — 木の勝手口の掛け金を外して開ける音（1.84 秒）
#    Ryding の「Wooden door open-close」（2.87 秒、48kHz のステレオ）の頭の 1.84 秒。0〜0.3 秒に掛け金の小さな金属の音が続き、
#    0.38〜0.6 秒に戸が掛け金から外れる音、1.07 秒と 1.68 秒に戸の軋みの小さな音が並ぶ。1.93 秒から戸を閉める音（0〜8kHz に広がる
#    大きな当たりと、その後の跳ね返り）が来るので、その手前の 1.84 秒で切って閉める音は入れない（切った所の 1.84 秒には何も鳴っていない）。
#    頭 5ms と尻 0.12 秒をなだらかにし、60Hz より下を落とす。頂点を −6dB に揃える
echo "=== BackDoor.wav ==="
ffmpeg -y -v error -t 1.84 -i "$SRC_BACKDOOR" \
  -af "pan=mono|c0=0.5*c0+0.5*c1,aresample=44100,highpass=f=60:poles=2,afade=t=in:st=0:d=0.005,afade=t=out:st=1.72:d=0.12:curve=qsin" \
  -c:a pcm_f32le "$TMP_DIR/backdoor_cut.wav"
write_at_peak "$TMP_DIR/backdoor_cut.wav" "$OUT_DIR/BackDoor.wav" -6

fi   # PART=all か village-life

# ---------------------------------------------------------------------------
# 17. Dive*.wav — 場面 4（他人の記憶に潜る。2156 年のロンドン）の音の十個
#    素材は Freesound の CC0 の試聴用 mp3（高い方）。Pixabay の二つ（DiveCut）は SRC_PIXABAY_DIR にある物。
#    Freesound の素材は SRC_FREESOUND_DIR（既定は unity/RawAssets/audio/freesound/）に、頁の試聴 URL の名前
#    （https://cdn.freesound.org/previews/<頭 3 桁>/<番号>_<作者番号>-hq.mp3）のまま置く（git に入れない）。
#    環境の輪（DiveEstate・DivePark・DiveTrain・DiveKitchen・DiveClassroom）はモノラル 22.05kHz。
#    素材ごとに「頭 len 秒を切り出す → 尻 fade 秒を頭へ等パワー(qsin)で重ねて輪にする → 実効値を揃える」を行い（dive_layer）、
#    重ねる物は同じ長さの輪を足して全体を −24dBFS に揃える（dive_mix。VillageMorning と同じ）。
#    時計の秒針だけは輪にせず、秒針の間の静かな所から針の数の整数倍で切る（継ぎ目で針の間隔が崩れない）。
#    DiveHeart・DiveKnock・DiveHop・DiveCut はモノラル 44.1kHz の単発（心音は数拍の輪）、DiveRing は 22.05kHz の輪。
# ---------------------------------------------------------------------------
DIVE_FS_DIR="${SRC_FREESOUND_DIR:-$SCRIPT_DIR/../unity/RawAssets/audio/freesound}"

# $1 名前  $2 素材  $3 頭（秒）  $4 切り出す長さ  $5 重ねる長さ（0 なら輪にせず切るだけ）  $6 目標の実効値（dBFS）  $7 フィルター（省略可）
# 出来た輪（長さ $4-$5）は $TMP_DIR/dive_<名前>_layer.wav。素材が長さ $4 に足りないと失敗する
dive_layer () {
  local name="$1" src="$2" start="$3" len="$4" fade="$5" target="$6" filt="${7:-anull}"
  local t="$TMP_DIR/dive_${name}"
  ffmpeg -y -v error -ss "$start" -t "$len" -i "$src" -af "$filt,aresample=22050" -ac 1 -c:a pcm_f32le "${t}_seg.wav"
  if [ "$fade" = "0" ]; then
    ffmpeg -y -v error -i "${t}_seg.wav" -af "afade=t=in:st=0:d=0.005,afade=t=out:st=$(awk "BEGIN{print $len-0.005}"):d=0.005" -c:a pcm_f32le "${t}_loop.wav"
  else
    local bodyend; bodyend=$(awk "BEGIN{print $len-$fade}")
    ffmpeg -y -v error -i "${t}_seg.wav" -filter_complex "
[0:a]asplit=2[a][b];
[a]atrim=start=0:end=${bodyend},asetpts=PTS-STARTPTS[body];
[b]atrim=start=${bodyend}:end=${len},asetpts=PTS-STARTPTS[tail];
[tail][body]acrossfade=d=${fade}:curve1=qsin:curve2=qsin[out]
" -map "[out]" -c:a pcm_f32le "${t}_loop.wav"
  fi
  local rms gain
  rms=$(band_rms "${t}_loop.wav" "")
  gain=$(awk "BEGIN{print $target - ($rms)}")
  ffmpeg -y -v error -i "${t}_loop.wav" -af "volume=${gain}dB" -c:a pcm_f32le "${t}_layer.wav"
  printf "  %-14s %7.2f 秒から %5.2f 秒  素材の実効値 %6.1f dB → 目標 %s dB（%+.1f dB）\n" "$name" "$start" "$(awk "BEGIN{print $len-$fade}")" "$rms" "$target" "$gain"
}

# $1 出力名  $2... 重ねる輪の名前。同じ長さの輪を足して実効値を −24dBFS に揃え、頂点が −1.5dBFS を越えるなら頂点で止める。
# 継ぎ目（輪の尻 2 秒＋頭 2 秒）を ANALYSIS_DIR/<出力名>_seam.wav に書く
dive_mix () {
  local out="$1"; shift
  local ins="" lab="" n=0 l
  for l in "$@"; do ins="$ins -i $TMP_DIR/dive_${l}_layer.wav"; lab="$lab[$n:a]"; n=$((n+1)); done
  # shellcheck disable=SC2086
  ffmpeg -y -v error $ins -filter_complex "${lab}amix=inputs=$n:normalize=0:duration=longest[o]" -map "[o]" -c:a pcm_f32le "$TMP_DIR/dive_${out}_mix.wav"
  local rms pk gain
  rms=$(band_rms "$TMP_DIR/dive_${out}_mix.wav" "")
  pk=$(ffmpeg -hide_banner -i "$TMP_DIR/dive_${out}_mix.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
  gain=$(awk "BEGIN{g=-24 - ($rms); c=-1.5 - ($pk); printf \"%.2f\", (g < c ? g : c)}")
  ffmpeg -y -v error -i "$TMP_DIR/dive_${out}_mix.wav" -af "volume=${gain}dB" -ar 22050 -ac 1 -c:a pcm_s16le "$OUT_DIR/${out}.wav"
  local dur; dur=$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$OUT_DIR/${out}.wav")
  ffmpeg -y -v error -i "$OUT_DIR/${out}.wav" -filter_complex "
[0:a]asplit=2[a][b];[a]atrim=start=$(awk "BEGIN{print $dur-2}"),asetpts=PTS-STARTPTS[t];[b]atrim=end=2,asetpts=PTS-STARTPTS[h];[t][h]concat=n=2:v=0:a=1[s]
" -map "[s]" -c:a pcm_s16le "$ANALYSIS_DIR/${out}_seam.wav"
  printf "  %s.wav  %s 秒 / 実効値 %s dB / 頂点 %s dB（混ぜた後 %+.1f dB）\n" "$out" "$dur" "$(band_rms "$OUT_DIR/${out}.wav" "")" \
    "$(ffmpeg -hide_banner -i "$OUT_DIR/${out}.wav" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')" "$gain"
}

# $1 入力  $2 出力  $3 頂点（dBFS）。頂点を揃えて 16bit にする
dive_peak () {
  local pk gain
  pk=$(ffmpeg -hide_banner -i "$1" -af "astats=metadata=0" -f null - 2>&1 | grep "Peak level dB" | tail -1 | grep -oE '[-0-9.]+$')
  gain=$(awk "BEGIN{print $3 - ($pk)}")
  ffmpeg -y -v error -i "$1" -af "volume=${gain}dB" -ar 44100 -ac 1 -c:a pcm_s16le "$2"
  printf "  %s  %s 秒 / 頂点 %s → %s dB（%+.1f dB）/ 実効値 %s dB\n" "$(basename "$2")" "$(ffprobe -v error -show_entries format=duration -of csv=p=0 "$2")" "$pk" "$3" "$gain" "$(band_rms "$2" "")"
}

if [ "$PART" = "all" ] || [ "$PART" = "dive" ]; then

DIVE_ESTATE="$DIVE_FS_DIR/665073_3727883-hq.mp3"       # 「Morning birds in Barnet」AppleCorey。ロンドン北部の朝。164.2 秒、44.1kHz ステレオ
DIVE_PARK_BASE="$DIVE_FS_DIR/330286_2104797-hq.mp3"    # 「EXT Park urban morning」deleted_user_2104797。328.2 秒、48kHz ステレオ
DIVE_PIGEON="$DIVE_FS_DIR/795558_14886990-hq.mp3"      # 「Pigeon cooing」Fsu2001。21.0 秒、48kHz モノラル
DIVE_CHILDREN="$DIVE_FS_DIR/274988_3620380-hq.mp3"     # 「Distant suburban children playing nature sounds」myserval。135.1 秒、44.1kHz ステレオ
DIVE_LEAVES="$DIVE_FS_DIR/575645_2061858-hq.mp3"       # 「large leaves rustle in the wind sound effect」Garuda1982。57.4 秒、48kHz ステレオ
DIVE_TRAIN="$DIVE_FS_DIR/525058_3562198-hq.mp3"        # 「Riding Train interior recording」gecop。66.0 秒、48kHz ステレオ
DIVE_FRIDGE="$DIVE_FS_DIR/877268_1501590-hq.mp3"       # 「Refrigerator Hum」adamdavidsmith。61.1 秒、48kHz ステレオ
DIVE_CLOCK="$DIVE_FS_DIR/666582_12618274-hq.mp3"       # 「clock_ticking_mono.wav」Greaseball。30.0 秒、48kHz モノラル
DIVE_FLUORO="$DIVE_FS_DIR/454098_612689-hq.mp3"        # 「neon tube fluorescent light hum cu2.flac」kyles。81.6 秒、48kHz ステレオ
DIVE_HALL="$DIVE_FS_DIR/706989_15203576-hq.mp3"        # 「High school hallway ambience.wav」SEF7。139.5 秒、48kHz ステレオ
DIVE_HEART="$DIVE_FS_DIR/333486_2278647-hq.mp3"        # 「Heartbeat.wav」Jeffreys2。10.6 秒、44.1kHz ステレオ
DIVE_BOWL="$DIVE_FS_DIR/573805_5309408-hq.mp3"         # 「Singing Bowl, long without reverb」hollandm。127.0 秒、44.1kHz ステレオ
DIVE_KNOCK="$DIVE_FS_DIR/728289_14191618-hq.mp3"       # 「Toc toc (knocking on wooden door)」aoimotion。1.08 秒、48kHz モノラル
DIVE_CUT="$SRC_PIXABAY_DIR/freesound_community-interference-91383.mp3"   # 「interference」freesound_community。0.648 秒、24kHz ステレオ
DIVE_PLUG="$SCRIPT_DIR/../unity/Assets/Audio/JackPlug.wav"

# 17-1. DiveEstate.wav — 公営住宅の朝（遠い道路と鳥）。24 秒の輪
#    Barnet（ロンドン北部）の朝。300Hz より下に −28dB の遠い車の低い音が一定に続き、2〜9kHz の鳥の声が 4〜10 秒おきに入る。
#    58.0〜84.0 秒の 26 秒を採った（声や大きな物音は無い。鳥の声が 62.7・71.9・79.2 秒にある）。40Hz より下を落とす。尻 2 秒を頭へ重ねる
echo "=== DiveEstate.wav ==="
dive_layer estate "$DIVE_ESTATE" 58.0 26 2 -30 "highpass=f=40:poles=2"
dive_mix DiveEstate estate

# 17-2. DivePark.wav — 公園の午後（鳩・木の葉・遠い子どもの声）。19 秒の輪
#    四つを重ねる（いずれも 21 秒を切って尻 2 秒を重ねる）。公園の空気（EXT Park urban morning の 57.0〜78.0 秒）−30dB、
#    鳩（Pigeon cooing の頭 21 秒。200Hz より下を落とす）−32dB、木の葉（large leaves rustle の 23.0〜44.0 秒。風の強まりが無い所）−34dB、
#    遠い子どもの声（Distant suburban children の 60.0〜81.0 秒。300Hz〜3.5kHz に絞って遠くする）−36dB
echo "=== DivePark.wav ==="
dive_layer park_base "$DIVE_PARK_BASE" 57.0 21 2 -30 "highpass=f=60:poles=2"
dive_layer park_pigeon "$DIVE_PIGEON" 0 21 2 -32 "highpass=f=200:poles=2"
dive_layer park_leaves "$DIVE_LEAVES" 23.0 21 2 -34 "highpass=f=200:poles=2"
dive_layer park_children "$DIVE_CHILDREN" 60.0 21 2 -36 "highpass=f=300:poles=2,lowpass=f=3500:poles=2"
dive_mix DivePark park_base park_pigeon park_leaves park_children

# 17-3. DiveTrain.wav — 電車の車内の走行音。20 秒の輪
#    Riding Train interior の 20.5〜41.5 秒。60〜400Hz の車内のうなりに、レールの継ぎ目の音が 0.21 秒おきに続く（21〜32 秒は特に揃う）。
#    アナウンスや人の声は無い。継ぎ目の間隔を崩さないよう重ねは 1 秒だけにした
echo "=== DiveTrain.wav ==="
dive_layer train "$DIVE_TRAIN" 20.5 21 1 -30 "highpass=f=30:poles=2"
dive_mix DiveTrain train

# 17-4. DiveKitchen.wav — 台所の朝（冷蔵庫のうなりと時計の秒針）。20.05 秒の輪
#    冷蔵庫は Refrigerator Hum の 24.0〜46.05 秒（−30dB。尻 2 秒を重ねる）。秒針は clock_ticking_mono の秒針（間隔 1.0025 秒）で、
#    秒針と秒針の間（8.58 秒）から 20 針分の 20.05 秒（重ねない）。秒針は、針の頂点が冷蔵庫の実効値より 6dB 上に来るように揃えた（実効値 −52dB）
echo "=== DiveKitchen.wav ==="
dive_layer kitchen_fridge "$DIVE_FRIDGE" 24.0 22.05 2 -30 "highpass=f=30:poles=2"
dive_layer kitchen_clock "$DIVE_CLOCK" 8.58 20.05 0 -52 "highpass=f=300:poles=2"
dive_mix DiveKitchen kitchen_fridge kitchen_clock

# 17-5. DiveClassroom.wav — 教室の昼（蛍光灯のうなりと廊下の遠いざわめき）。17.014 秒の輪
#    蛍光灯は neon tube fluorescent light hum の 20.0〜39.0 秒（−30dB）、廊下は High school hallway ambience の 49.0〜68.0 秒
#    （−34dB。300Hz〜3kHz に絞って遠くする）。廊下の素材には 97〜102 秒に大きな物音があるので避けた。蛍光灯の 60・120Hz のうなりが継ぎ目で打ち消し合わないよう、輪の長さを 17.014 秒に合わせた
#    （長さを 17.000〜17.018 秒で変えて継ぎ目の 300Hz より下の落ち込みを測り、最も浅い所を採った。17.000 秒は 3dB 落ち、17.014 秒は 0.2dB）
echo "=== DiveClassroom.wav ==="
dive_layer class_fluoro "$DIVE_FLUORO" 20.0 19.014 2 -30 "anull"
dive_layer class_hall "$DIVE_HALL" 49.0 19.014 2 -34 "highpass=f=300:poles=2,lowpass=f=3000:poles=2"
dive_mix DiveClassroom class_fluoro class_hall

# 17-6. DiveHeart.wav — 心音の輪。100 拍/分（0.6 秒）の 5 拍、3.0 秒
#    「Heartbeat.wav」（Jeffreys2。10.6 秒、44.1kHz ステレオ）。床の雑音は −68dB で、一拍は第一音（0.25 秒ほど。40〜150Hz が中身）に
#    0.65 秒後の第二音（0.15 秒ほど）が続く。元は 1.6 秒に一拍（37 拍/分）と遅く、子どもの毎分 100 前後にならない。
#    速度は変えずに（変えると低域が上へずれる）、五つの拍から第一音と第二音を切り出して（第一音は拍の 0.04 秒前から 0.28 秒、
#    第二音は 0.04 秒前から 0.24 秒、頭 6ms と尻 30ms をなだらかに）、第二音を第一音の 0.27 秒後（0.26〜0.28 秒）に重ね、
#    0.6 秒（0.59〜0.61 秒）ごとに並べ直した。拍は元の 0.67 / 2.27 / 3.97 / 5.60 / 7.195 秒（第二音 1.32 / 2.945 / 4.55 / 6.195 / 7.835 秒）。
#    25Hz より下を落とし、頂点を −9dB に揃える。モノラル 44.1kHz
# ---------------------------------------------------------------------------
echo "=== DiveHeart.wav ==="
HEART_BEATS="0.67-1.32-0.60-0.27 2.27-2.945-0.61-0.27 3.97-4.55-0.59-0.28 5.60-6.195-0.60-0.26 7.195-7.835-0.60-0.27"
n=0; HEART_CAT=""; HEART_INS=""
for b in $HEART_BEATS; do
  IFS=- read -r hl hd hp hg <<< "$b"
  n=$((n+1))
  ffmpeg -y -v error -i "$DIVE_HEART" -filter_complex "
[0:a]pan=mono|c0=0.5*c0+0.5*c1,highpass=f=25:poles=2,asplit=2[a][b];
[a]atrim=start=$(awk "BEGIN{print $hl-0.04}"):end=$(awk "BEGIN{print $hl+0.24}"),asetpts=PTS-STARTPTS,afade=t=in:d=0.006,afade=t=out:st=0.25:d=0.03[lub];
[b]atrim=start=$(awk "BEGIN{print $hd-0.04}"):end=$(awk "BEGIN{print $hd+0.20}"),asetpts=PTS-STARTPTS,afade=t=in:d=0.006,afade=t=out:st=0.21:d=0.03,adelay=$(awk "BEGIN{printf \"%d\", $hg*1000}"):all=1[dub];
[lub][dub]amix=inputs=2:normalize=0:duration=longest,apad=whole_dur=${hp},atrim=0:${hp}[o]
" -map "[o]" -c:a pcm_f32le "$TMP_DIR/dive_heart_beat$n.wav"
  HEART_INS="$HEART_INS -i $TMP_DIR/dive_heart_beat$n.wav"; HEART_CAT="$HEART_CAT[$((n-1)):a]"
done
# shellcheck disable=SC2086
ffmpeg -y -v error $HEART_INS -filter_complex "${HEART_CAT}concat=n=$n:v=0:a=1[o]" -map "[o]" -c:a pcm_f32le "$TMP_DIR/dive_heart_loop.wav"
dive_peak "$TMP_DIR/dive_heart_loop.wav" "$OUT_DIR/DiveHeart.wav" -9

# 17-7. DiveRing.wav — 低い耳鳴りの輪。7.0008 秒
#    「Singing Bowl, long without reverb」（hollandm。127 秒、44.1kHz ステレオ）。擦って鳴らし続けた鉢で、546.5Hz の基音が
#    −16dB（次の 1〜4kHz の倍音は −48dB 以下）と飛び抜けて強い。基音の 546.5Hz に 1.5Hz 幅の帯域通過を掛けると
#    ほぼ一本の細い音が残る（鉢の二つの振動の唸りで 10dB ほど揺れていたのを、コンプレッサー（比 20）で ±2dB に均した）。
#    20.0〜29.0 秒の 9 秒を切り、尻 2 秒を頭へ重ねる。継ぎ目の落ち込みは長さを 9.0000〜9.0028 秒で変えて測り 3.4dB の所を採った
#    （帯域が狭く、継ぎ目の位相で数 dB 落ちる）。−24dBFS に揃える（頂点 −1.5dB の天井）。モノラル 22.05kHz
# ---------------------------------------------------------------------------
echo "=== DiveRing.wav ==="
dive_layer ring "$DIVE_BOWL" 20.0 9.0008 2 -30 "bandpass=f=546.5:width_type=h:w=1.5,acompressor=threshold=0.01:ratio=20:attack=30:release=400:makeup=8"
dive_mix DiveRing ring

# 17-8. DiveKnock.wav — 木の戸を二度叩く音（こん、こん）。0.93 秒
#    「Toc toc (knocking on wooden door)」（aoimotion。1.08 秒、48kHz モノラル）。0.23 秒と 0.64 秒に二度の当たり（200Hz〜）、
#    床は −88dB。0.15〜1.08 秒を切り、60Hz より下を落とし、頭 3ms と尻 60ms をなだらかにして頂点を −6dB に揃える。44.1kHz
echo "=== DiveKnock.wav ==="
ffmpeg -y -v error -ss 0.15 -t 0.93 -i "$DIVE_KNOCK" -af "highpass=f=60:poles=2,aresample=44100,afade=t=in:st=0:d=0.003,afade=t=out:st=0.87:d=0.06" -ac 1 -c:a pcm_f32le "$TMP_DIR/dive_knock.wav"
dive_peak "$TMP_DIR/dive_knock.wav" "$OUT_DIR/DiveKnock.wav" -6

# 17-9. DiveHop.wav — 記憶から記憶へ渡る時の金属の当たり。0.12 秒
#    JackPlug.wav（0.224 秒）の頭の金属の当たり（0.03〜0.12 秒）だけ。0.14 秒から差し込みの終わりの二つ目の当たりが続くので、
#    その手前の 0.02〜0.14 秒を切り、頭 2ms と尻 25ms をなだらかにして頂点を −6dB に揃える。44.1kHz
echo "=== DiveHop.wav ==="
ffmpeg -y -v error -ss 0.02 -t 0.12 -i "$DIVE_PLUG" -af "afade=t=in:st=0:d=0.002,afade=t=out:st=0.095:d=0.025" -ac 1 -c:a pcm_f32le "$TMP_DIR/dive_hop.wav"
dive_peak "$TMP_DIR/dive_hop.wav" "$OUT_DIR/DiveHop.wav" -6

# 17-10. DiveCut.wav — 記憶から切断して抜ける時の断ち切る音。0.415 秒
#    Pixabay「interference」（freesound_community。0.648 秒、24kHz ステレオ）。全帯域の雑音が 0.04 秒から立ち上がり、0.62 秒で断ち切られる。
#    場面 6 の `SignalCut.wav`（glitch-49142）とは別の録音。断ち切れの前の 0.18〜0.595 秒を切り、頭 2ms と尻 2ms だけなだらかにして
#    断ち切れの鋭さを残し、頂点を −6dB に揃える。44.1kHz
echo "=== DiveCut.wav ==="
ffmpeg -y -v error -ss 0.18 -t 0.415 -i "$DIVE_CUT" -af "aresample=44100,afade=t=in:st=0:d=0.002,afade=t=out:st=0.413:d=0.002" -ac 1 -c:a pcm_f32le "$TMP_DIR/dive_cut.wav"
dive_peak "$TMP_DIR/dive_cut.wav" "$OUT_DIR/DiveCut.wav" -6

# 17-11. DiveEstateDull.wav・DiveParkDull.wav — 年寄りの耳で聞く公営住宅と公園。
#    Web の書き出しでは音の効果（AudioLowPassFilter）が掛からないので、耳の詰まりは素材の側で作る。
#    出来た DiveEstate.wav と DivePark.wav に 1.2kHz の低域通過（12dB/oct を二段）を掛け、全体を 4dB 下げる。長さは元の輪のまま
for n in DiveEstate DivePark; do
  echo "=== ${n}Dull.wav ==="
  ffmpeg -y -v error -i "$OUT_DIR/${n}.wav" -af "lowpass=f=1200:poles=2,lowpass=f=1200:poles=2,volume=-4dB" -ar 22050 -ac 1 -c:a pcm_s16le "$OUT_DIR/${n}Dull.wav"
done

fi   # PART=all か dive

echo "=== done ==="
