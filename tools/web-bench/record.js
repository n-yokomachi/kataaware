// ページの中で動く録画。Unity より先に入れる（play.mjs の addInitScript、hook.js の後）。
// - [BENCH] の begin から end まで（場面一つ）を、音の入った動画一つにする
// - [PLAY] shot <名> で、そのフレームの画面を JPEG で保存する
// 受け取るのは window.__save(名, base64, 続きか)
(() => {
  const option = window.__record || {};
  let sound = null;
  // ブラウザの音の出口へ繋ぐ物を、録画にも繋ぐ
  const connect = AudioNode.prototype.connect;
  AudioNode.prototype.connect = function (to, ...rest) {
    if (to instanceof AudioDestinationNode) {
      if (!sound || sound.context !== to.context) sound = to.context.createMediaStreamDestination();
      connect.call(this, sound);
    }
    return connect.call(this, to, ...rest);
  };

  // 頭からではなく途中から鳴らした音を play.log に残す（場面 8 のハンドブレーキの音など）
  const late = (from, whole) => {
    if (from > 0.3) console.log(`[PLAY] log 音を途中から鳴らす ${from.toFixed(2)} s（全体 ${(whole || 0).toFixed(2)} s）`);
  };
  const begin = AudioBufferSourceNode.prototype.start;
  AudioBufferSourceNode.prototype.start = function (when, offset, ...rest) {
    late(offset || 0, this.buffer && this.buffer.duration);
    return begin.apply(this, [when, offset, ...rest].slice(0, arguments.length));
  };
  const play = HTMLMediaElement.prototype.play;
  HTMLMediaElement.prototype.play = function () {
    late(this.currentTime, this.duration);
    return play.call(this);
  };

  const base64 = async (blob) => {
    const bytes = new Uint8Array(await blob.arrayBuffer());
    let text = "";
    for (let i = 0; i < bytes.length; i += 32768) text += String.fromCharCode(...bytes.subarray(i, i + 32768));
    return btoa(text);
  };

  const canvas = () => document.querySelector("#unity-canvas");
  const type = ["video/webm;codecs=h264,opus", "video/webm;codecs=vp8,opus"].find((t) => MediaRecorder.isTypeSupported(t));
  let recorder = null;
  let sending = Promise.resolve();
  const start = (name) => {
    if (!option.kbps) return;
    const stream = canvas().captureStream(30);
    if (sound) for (const t of sound.stream.getAudioTracks()) stream.addTrack(t);
    recorder = new MediaRecorder(stream, { mimeType: type, videoBitsPerSecond: option.kbps * 1000, audioBitsPerSecond: 160000 });
    let more = false;
    recorder.ondataavailable = (e) => {
      if (!e.data.size) return;
      const next = more;
      more = true;
      sending = sending.then(async () => window.__save(name + ".webm", await base64(e.data), next));
    };
    recorder.start(2000);
  };
  const stop = () => {
    if (recorder && recorder.state !== "inactive") recorder.stop();
    recorder = null;
  };
  /** 録画の残りを書き終えるまで待つ */
  window.__flush = async () => {
    stop();
    await new Promise((done) => setTimeout(done, 1000));
    await sending;
  };

  const shots = [];
  const next = window.requestAnimationFrame;
  window.requestAnimationFrame = (callback) =>
    next((time) => {
      callback(time);
      while (shots.length) {
        const name = shots.shift();
        const url = canvas().toDataURL("image/jpeg", 0.92);
        sending = sending.then(() => window.__save(name + ".jpg", url.split(",")[1], false));
      }
    });

  const log = console.log;
  console.log = (...a) => {
    const text = String(a[0]).trimEnd();
    if (text.startsWith("[PLAY] shot ")) shots.push(text.slice(12));
    else if (text.startsWith("[BENCH] ")) {
      const m = JSON.parse(text.slice(8));
      if (m.phase === "begin") start(m.name);
      else if (m.phase === "end") stop();
    }
    log(...a);
  };
})();
