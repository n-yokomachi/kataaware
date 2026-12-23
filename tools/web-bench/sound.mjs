// ブラウザ版の音（Unity が AAC へ圧縮した物）が、元の音からどれだけ変わったかを調べる。
//   node sound.mjs --source <元の音のフォルダ> --web <圧縮した音のフォルダ> --out <保存の場所>
// 同じ名前の音どうしを Chrome で展開して比べる。ゲームの中でも展開するのはブラウザなので、同じ波形になる。
// 保存する物: sound.md（表）。1 秒あたりの容量、長さ、頭と終わりの無音、輪にした時の継ぎ目の段差、オクターブごとの大きさの差（dB）
import fs from "node:fs";
import path from "node:path";
import { chromium } from "playwright-core";

const option = {};
for (let i = 2; i + 1 < process.argv.length; i += 2) option[process.argv[i].slice(2)] = process.argv[i + 1];
const out = path.resolve(option.out || "web-sound-out");
fs.mkdirSync(out, { recursive: true });

const files = (dir) => fs.readdirSync(dir, { recursive: true }).map(String).filter((f) => /\.(wav|ogg|m4a|aac|mp4)$/i.test(f));
const stem = (f) => path.basename(f).replace(/\.[^.]+$/, "");
const sources = new Map(files(option.source).map((f) => [stem(f), path.join(option.source, f)]));

const browser = await chromium.launch({
  channel: option.chrome ? undefined : "chrome",
  executablePath: option.chrome || undefined,
});
const page = await browser.newPage();

/** 二つの音を同じ速さで展開して比べる */
async function compare(a, b, rate) {
  return page.evaluate(async ([a, b, rate]) => {
    const open = async (base64) => {
      const bytes = Uint8Array.from(atob(base64), (c) => c.charCodeAt(0));
      const sound = await new OfflineAudioContext(1, 1, rate).decodeAudioData(bytes.buffer);
      const mono = new Float32Array(sound.length);
      for (let c = 0; c < sound.numberOfChannels; c++) {
        const data = sound.getChannelData(c);
        for (let i = 0; i < mono.length; i++) mono[i] += data[i] / sound.numberOfChannels;
      }
      return { mono, seconds: sound.duration, channels: sound.numberOfChannels };
    };
    const size = 4096;
    const fft = (re, im) => {
      for (let i = 1, j = 0; i < size; i++) {
        let bit = size >> 1;
        for (; j & bit; bit >>= 1) j ^= bit;
        j ^= bit;
        if (i < j) [re[i], re[j], im[i], im[j]] = [re[j], re[i], im[j], im[i]];
      }
      for (let n = 2; n <= size; n <<= 1) {
        const step = (-2 * Math.PI) / n;
        for (let k = 0; k < n / 2; k++) {
          const c = Math.cos(step * k), s = Math.sin(step * k);
          for (let i = k; i < size; i += n) {
            const j = i + n / 2;
            const x = re[j] * c - im[j] * s, y = re[j] * s + im[j] * c;
            re[j] = re[i] - x; im[j] = im[i] - y;
            re[i] += x; im[i] += y;
          }
        }
      }
    };
    const centres = [63, 125, 250, 500, 1000, 2000, 4000, 8000, 16000];
    const bands = (mono) => {
      const power = centres.map(() => 0);
      // 長い曲は間を飛ばし、全体から 400 か所を取る
      const hop = Math.max(size / 2, Math.floor((mono.length - size) / 400));
      for (let at = 0; at + size <= mono.length; at += hop) {
        const re = new Float64Array(size), im = new Float64Array(size);
        for (let i = 0; i < size; i++) re[i] = mono[at + i] * (0.5 - 0.5 * Math.cos((2 * Math.PI * i) / size));
        fft(re, im);
        for (let k = 1; k < size / 2; k++) {
          const f = (k * rate) / size;
          const band = Math.round(Math.log2(f / 1000)) + 4;
          if (band >= 0 && band < centres.length) power[band] += re[k] * re[k] + im[k] * im[k];
        }
      }
      return power.map((p) => 10 * Math.log10(p + 1e-12));
    };
    const quiet = (mono, from, step) => {
      let n = 0;
      for (let i = from; i >= 0 && i < mono.length && Math.abs(mono[i]) < 0.0005; i += step) n++;
      return (n / rate) * 1000;
    };
    const describe = (s) => ({
      seconds: s.seconds,
      channels: s.channels,
      head: quiet(s.mono, 0, 1),
      tail: quiet(s.mono, s.mono.length - 1, -1),
      seam: Math.abs(s.mono[0] - s.mono[s.mono.length - 1]),
    });
    const [p, q] = [await open(a), await open(b)];
    const [l, r] = [bands(p.mono), bands(q.mono)];
    const loudest = Math.max(...l);
    // 一番大きいオクターブより 60 dB 小さい所は聞こえないので比べない
    return { from: describe(p), to: describe(q), bands: centres.map((hz, i) => (l[i] < loudest - 60 || hz > rate / 2 ? null : r[i] - l[i])) };
  }, [a, b, rate]);
}

/** WAV と Ogg Vorbis の頭から、元の音の速さを読む */
function rateOf(bytes) {
  if (bytes.toString("latin1", 0, 4) === "RIFF") return bytes.readUInt32LE(24);
  const at = bytes.indexOf("\x01vorbis", 0, "latin1");
  return at < 0 ? 44100 : bytes.readUInt32LE(at + 12);
}

const rows = [];
for (const file of files(option.web).sort()) {
  // 「名前@設定」の形なら、名前の所で元の音と組にする
  const source = sources.get(stem(file).split("@")[0]);
  if (!source) { console.log("元の音が無い: " + file); continue; }
  const [a, b] = [fs.readFileSync(source), fs.readFileSync(path.join(option.web, file))];
  const r = await compare(a.toString("base64"), b.toString("base64"), rateOf(a));
  const n = (v, d = 1) => (v === null ? "-" : v.toFixed(d));
  rows.push([stem(file), n(b.length / 1024, 0), n((b.length * 8) / 1000 / r.to.seconds, 0), r.to.channels, n(r.from.seconds, 3), n(r.to.seconds, 3),
    n(r.from.head) + " → " + n(r.to.head), n(r.from.tail) + " → " + n(r.to.tail), n(r.from.seam, 4) + " → " + n(r.to.seam, 4), ...r.bands.map((v) => n(v))]);
  console.log(rows.at(-1).join(" | "));
}
await browser.close();
const names = ["音", "KB", "kbps", "ch", "元の秒", "秒", "頭の無音 ms", "終わりの無音 ms", "継ぎ目の段差", "63", "125", "250", "500", "1k", "2k", "4k", "8k", "16k"];
fs.writeFileSync(path.join(out, "sound.md"), [names, names.map(() => "---"), ...rows].map((r) => "| " + r.join(" | ") + " |").join("\n") + "\n");
