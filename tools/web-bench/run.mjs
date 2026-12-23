// 書き出したブラウザ版（WebBuild.Bench）を Chrome で開き、場面ごとの速さと画面を保存する。
//   node run.mjs --build <書き出しの場所> --out <保存の場所> [--size 1920x1080] [--only alley] [--vary noshadow,nocopy] [--settle 3] [--frames 180] [--headed] [--profile] [--shaders shaders.bin]
// --shaders は、全部の場面で使ったシェーダーの原文を書き出す。書き出した shaders.bin をビルドの index.html の隣に置くと、
// ページがダウンロードの間に用意する（WebGLTemplates/HalfAware/shaders.js）。シェーダーか Unity を変えたら作り直す
// --profile は、位置ごとに Chrome のプロファイラで関数ごとの時間を数える（profile.md と <位置の名>.cpuprofile）。
// 関数の名前を残した書き出し（WebBuild に -haNames）で使う。プロファイラの分だけ遅くなるので、速さの値は使わない
// 保存する物: result.json（全部の値）、table.md（表）、<位置の名>.png（画面。キャンバスの画素そのまま）
import fs from "node:fs";
import path from "node:path";
import zlib from "node:zlib";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";
import { serve } from "./serve.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const option = {};
for (let i = 2; i < process.argv.length; i++) {
  const a = process.argv[i];
  if (!a.startsWith("--")) continue;
  const value = process.argv[i + 1];
  if (value === undefined || value.startsWith("--")) option[a.slice(2)] = true;
  else {
    option[a.slice(2)] = value;
    i++;
  }
}
const [width, height] = String(option.size || "1920x1080").split("x").map(Number);
const out = path.resolve(option.out || "web-bench-out");
fs.mkdirSync(out, { recursive: true });

const server = await serve(option.build);
const browser = await chromium.launch({
  channel: option.chrome ? undefined : option.channel || "chrome",
  executablePath: option.chrome || undefined,
  headless: !option.headed,
  args: [
    "--ignore-gpu-blocklist",
    "--enable-gpu",
    "--disable-frame-rate-limit",
    "--disable-gpu-vsync",
    "--autoplay-policy=no-user-gesture-required",
    "--mute-audio",
    ...(process.platform === "win32" ? ["--use-angle=d3d11"] : []),
  ],
});
const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: 1 });
await page.addInitScript({ path: path.join(here, "hook.js") });
const messages = [];
page.on("console", (m) => {
  const text = m.text();
  if (m.type() === "error" || m.type() === "warning") messages.push(m.type() + ": " + text);
  if (text.startsWith("[BENCH]")) console.log(text);
});
page.on("pageerror", (e) => messages.push("pageerror: " + e.message));

const profiles = [];
let queue = Promise.resolve();
if (option.profile) {
  const cdp = await page.context().newCDPSession(page);
  await cdp.send("Profiler.enable");
  await cdp.send("Profiler.setSamplingInterval", { interval: 100 });
  let name = null;
  page.on("console", (m) => {
    const text = m.text();
    if (!text.startsWith("[BENCH] ")) return;
    const mark = JSON.parse(text.slice(8));
    queue = queue.then(async () => {
      // 場面の読み込みで止まる間も数える
      if (mark.phase === "load" || mark.phase === "begin") {
        if (name) profiles.push({ name, profile: (await cdp.send("Profiler.stop")).profile });
        name = mark.phase === "load" ? "読み込み " + mark.name : mark.name;
        await cdp.send("Profiler.start");
      } else if ((mark.phase === "end" || mark.phase === "loaded") && name) {
        profiles.push({ name, profile: (await cdp.send("Profiler.stop")).profile });
        name = null;
      }
    });
  });
}

/** 関数ごとに、その関数だけの時間と、中で呼んだ分も含めた時間を ms で返す */
function functions(profile) {
  const nodes = new Map(profile.nodes.map((n) => [n.id, n]));
  const parent = new Map();
  for (const n of profile.nodes) for (const c of n.children || []) parent.set(c, n.id);
  const self = new Map();
  profile.samples.forEach((id, i) => self.set(id, (self.get(id) || 0) + (profile.timeDeltas[i] || 0) / 1000));
  const label = (n) => n.callFrame.functionName || "(名前無し) " + n.callFrame.url.split("/").pop() + ":" + n.callFrame.lineNumber;
  const rows = new Map();
  for (const [id, ms] of self) {
    const seen = new Set();
    for (let at = id; at !== undefined; at = parent.get(at)) {
      const key = label(nodes.get(at));
      const row = rows.get(key) || { name: key, self: 0, total: 0 };
      if (at === id) row.self += ms;
      if (!seen.has(key)) row.total += ms;
      seen.add(key);
      rows.set(key, row);
    }
  }
  return [...rows.values()];
}

/**
 * 全部の場面で使ったシェーダーの原文を、ページが先に用意するためのファイルにする（index.html の prepare）。
 * シェーダーどうしは大半の行が同じなので、行の表と、行の番号の並びで持つ。中身は gzip の JSON
 */
function pack(programs, attributes) {
  const lines = new Map();
  const texts = new Map();
  const packed = [];
  const text = (source) => {
    if (!texts.has(source))
      texts.set(source, source.split("\n").map((l) => {
        if (!lines.has(l)) lines.set(l, lines.size);
        return lines.get(l);
      }));
    return [...texts.keys()].indexOf(source);
  };
  for (const p of programs) packed.push([text(p.vertex), text(p.fragment), p.bound]);
  return zlib.gzipSync(JSON.stringify({ attributes, lines: [...lines.keys()], texts: [...texts.values()], programs: packed }), { level: 9 });
}

const query = ["bench=1"];
for (const key of ["only", "vary", "settle", "frames"]) if (option[key]) query.push(key + "=" + option[key]);
const started = Date.now();
await page.goto("http://127.0.0.1:" + server.address().port + "/?" + query.join("&"));
await page.waitForFunction(() => window.__bench.done, null, { timeout: Number(option.timeout || 1800) * 1000, polling: 1000 });
await queue;
const bench = await page.evaluate(() => {
  const { shots, programs, ...rest } = window.__bench;
  return { ...rest, prepared: window.preparedShaders, names: Object.keys(shots), memory: performance.memory && performance.memory.usedJSHeapSize };
});
for (const name of bench.names) {
  const url = await page.evaluate((n) => window.__bench.shots[n], name);
  fs.writeFileSync(path.join(out, name + ".png"), Buffer.from(url.split(",")[1], "base64"));
}
if (option.shaders) {
  const [programs, attributes] = await page.evaluate(() => [window.__bench.programs, window.__bench.attributes]);
  const file = pack(programs, attributes);
  fs.writeFileSync(option.shaders, file);
  const all = new Set(programs.flatMap((p) => [p.vertex, p.fragment]));
  console.log(`シェーダー: ${programs.length} 組、原文 ${all.size} 本 ${([...all].reduce((n, s) => n + s.length, 0) / 1048576).toFixed(1)} MB、${option.shaders} ${(file.length / 1024).toFixed(0)} KB`);
}
await browser.close();
server.close();

if (profiles.length) {
  const text = [];
  for (const { name, profile } of profiles) {
    fs.writeFileSync(path.join(out, name.replace(/[^\w\u3000-\u9fff+-]/g, "_") + ".cpuprofile"), JSON.stringify(profile));
    const all = functions(profile);
    const row = (r) => `| ${r.name.slice(0, 110)} | ${r.self.toFixed(1)} | ${r.total.toFixed(1)} |`;
    text.push(`## ${name}（${((profile.endTime - profile.startTime) / 1000).toFixed(0)} ms の間）`, "", "| その関数だけの時間の順 | 自身 ms | 中も含む ms |", "|---|--:|--:|");
    text.push(...all.sort((a, b) => b.self - a.self).slice(0, 25).map(row));
    text.push("", "| 中で呼んだ分も含めた時間の順 | 自身 ms | 中も含む ms |", "|---|--:|--:|");
    text.push(...all.sort((a, b) => b.total - a.total).slice(0, 60).map(row), "");
  }
  fs.writeFileSync(path.join(out, "profile.md"), text.join("\n") + "\n");
}

const sorted = (a) => [...a].sort((x, y) => x - y);
const at = (a, p) => (a.length ? sorted(a)[Math.min(a.length - 1, Math.floor(a.length * p))] : NaN);
const rows = bench.results.map((r) => ({
  name: r.name,
  cpu: at(r.cpu, 0.5),
  cpu95: at(r.cpu, 0.95),
  gpu: at(r.gpu, 0.5),
  gpu95: at(r.gpu, 0.95),
  fps: 1000 / at(r.gap, 0.5),
  draws: at(r.draws, 0.5),
  tris: at(r.tris, 0.5),
  passes: at(r.passes, 0.5),
  uploadKB: at(r.upload, 0.5) / 1024,
  lights: r.info.lights,
  skinned: r.info.skinned,
}));
// 100 ms を超えて止まったフレームを、直前に読んでいた場面ごとに並べる
const kinds = ["compile", "link", "status", "texture", "buffer", "draw", "wait"];
const stops = [];
let place = "起動";
for (const m of bench.marks) {
  if (m.phase === "load") place = m.name;
  if (m.phase === "long") stops.push({ place, ...m });
}
const files = fs.readdirSync(path.join(option.build, "Build")).map((f) => ({ file: f, bytes: fs.statSync(path.join(option.build, "Build", f)).size }));
const table = [
  `GPU: ${bench.gpu}（時間の計測 ${bench.timer ? "あり" : "無し"}）、キャンバス ${width}×${height}、${new Date(started).toISOString()}`,
  ...(bench.prepared && bench.prepared.total ? [`先に用意したシェーダー: ${bench.prepared.total} 組のうち、使った物 ${bench.prepared.used}、合わずにその場でコンパイルした物 ${bench.prepared.missed}`] : []),
  "",
  "| 位置 | CPU ms（中央） | CPU ms（95%） | GPU ms（中央） | GPU ms（95%） | ドローコール | ポリゴン数 | 描く先の切り替え | 転送 KB | ライト | 動く人 |",
  "|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|",
  ...rows.map((r) =>
    `| ${r.name} | ${r.cpu.toFixed(2)} | ${r.cpu95.toFixed(2)} | ${r.gpu.toFixed(2)} | ${r.gpu95.toFixed(2)} | ${r.draws} | ${Math.round(r.tris).toLocaleString("en")} | ${r.passes} | ${Math.round(r.uploadKB)} | ${r.lights} | ${r.skinned} |`),
  "",
  "| 場面 | 読み込みで止まる秒 | 最初のフレームの秒 |",
  "|---|--:|--:|",
  ...bench.marks.filter((m) => m.phase === "loaded").map((m) => `| ${m.name} | ${m.load.toFixed(2)} | ${m.first.toFixed(2)} |`),
  "",
  "| 止まったフレーム（100 ms 以上） | ms | コンパイル | リンク | 結果待ち | テクスチャ | バッファ | 描く命令 | 同期待ち | それ以外 | ドローコール |",
  "|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|",
  ...stops.map((m) => {
    const parts = kinds.map((k) => (m.spent && m.spent[k]) || { ms: 0, n: 0 });
    const rest = m.ms - parts.reduce((sum, p) => sum + p.ms, 0);
    return `| ${m.place} | ${m.ms.toFixed(0)} | ${parts.map((p) => p.ms.toFixed(0) + "（" + p.n + "）").join(" | ")} | ${rest.toFixed(0)} | ${m.draws} |`;
  }),
  "",
  ...files.map((f) => `- ${f.file}: ${(f.bytes / 1048576).toFixed(2)} MB`),
  "",
  ...[...new Set(messages)].slice(0, 40).map((m) => "- " + m.replace(/\s+/g, " ").slice(0, 300)),
].join("\n");
fs.writeFileSync(path.join(out, "result.json"), JSON.stringify({ ...bench, rows, files, messages }, null, 1));
fs.writeFileSync(path.join(out, "table.md"), table + "\n");
console.log(table);
