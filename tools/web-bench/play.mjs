// 計測用の書き出し（WebBuild.Bench）を Chrome で開き、自動で通しプレイする（Scripts/Bench/AutoPlay.cs と WebPlay.cs）。
//   node play.mjs --build <書き出しの場所> --out <保存の場所> [--play Title] [--stop Connect] [--cut 7] [--size 1920x1080] [--kbps 8000] [--timeout 5400] [--stuck 600] [--shaders shaders.bin] [--headed 1] [--chrome <path>]
// --play 始める場面（SceneMenu の一覧の名。Title なら頭から）／--stop この場面へ入ったら終わる／--cut 渡る人数／--kbps 0 で録画をしない
// --stuck その場面でまだ出ていない段・字幕・案内・対象が出ない秒がこれを超えたら、進まないとみなして終わる（同じ案内が点滅しても進んだ事にしない）
// --shaders <file> 通しプレイで使ったシェーダーの組も加えた shaders.bin を書き出す（run.mjs の --shaders で作った物を先にビルドへ入れておく）
// --headed 1 で窓を出す。窓を出しても出さなくても、本物のカーソルは掴まない（lock.js）。音は鳴らさず録画にだけ入れる。
// 保存する物: play.log（操作と字幕とエラー）、play.md（場面ごとの速さと止まったフレーム。場面が終わるたびに書き直す）、<順番_場面>.webm、<番号_場面_きっかけ>.jpg、sheet-<番号>.jpg（絵の一覧）
import fs from "node:fs";
import path from "node:path";
import { fileURLToPath } from "node:url";
import { chromium } from "playwright-core";
import { savePrograms } from "./programs.mjs";
import { serve } from "./serve.mjs";

const here = path.dirname(fileURLToPath(import.meta.url));
const option = {};
for (let i = 2; i + 1 < process.argv.length; i += 2) option[process.argv[i].slice(2)] = process.argv[i + 1];
const [width, height] = String(option.size || "1920x1080").split("x").map(Number);
const out = path.resolve(option.out || "web-play-out");
fs.mkdirSync(out, { recursive: true });

const server = await serve(option.build);
const browser = await chromium.launch({
  channel: option.chrome ? undefined : "chrome",
  executablePath: option.chrome || undefined,
  headless: !option.headed,
  args: [
    "--ignore-gpu-blocklist",
    "--enable-gpu",
    "--autoplay-policy=no-user-gesture-required",
    "--mute-audio",
    // 窓が隠れても、フレームと時計を止めない
    "--disable-background-timer-throttling",
    "--disable-backgrounding-occluded-windows",
    "--disable-renderer-backgrounding",
    ...(option.headed ? ["--disable-features=CalculateNativeWinOcclusion"] : []),
    ...(process.platform === "win32" ? ["--use-angle=d3d11"] : []),
  ],
});
const page = await browser.newPage({ viewport: { width, height }, deviceScaleFactor: 1 });
await page.exposeBinding("__save", (_, name, data, more) => {
  const file = path.join(out, path.basename(name));
  if (more) fs.appendFileSync(file, Buffer.from(data, "base64"));
  else fs.writeFileSync(file, Buffer.from(data, "base64"));
});
await page.addInitScript({ path: path.join(here, "lock.js") });
await page.addInitScript({ path: path.join(here, "hook.js") });
await page.addInitScript(`window.__record = { kbps: ${Number(option.kbps ?? 8000)} };`);
await page.addInitScript({ path: path.join(here, "record.js") });

const log = fs.createWriteStream(path.join(out, "play.log"));
const problems = [];

/** ページの中で計測した値 */
const measured = () => page.evaluate(() => {
  const { shots, programs, ...rest } = window.__bench;
  return { ...rest, prepared: window.preparedShaders };
});
let bench = null;

/** play.md を書く。場面が終わるたびに書き直すので、途中で止めてもそこまでの値が残る */
function write(end) {
  const at = (a, p) => (a.length ? [...a].sort((x, y) => x - y)[Math.min(a.length - 1, Math.floor(a.length * p))] : NaN);
  const lines = [`終わり: ${end}`];
  if (bench) {
    lines.push(`GPU: ${bench.gpu}、${width}×${height}、録画 ${Number(option.kbps ?? 8000)} kbps`);
    if (bench.prepared && bench.prepared.total) lines.push(`先に用意したシェーダー: ${bench.prepared.total} 組のうち、使った物 ${bench.prepared.used}、合わずにその場でコンパイルした物 ${bench.prepared.missed}`);
    lines.push("", "| 場面 | 秒 | fps（中央） | フレームの間隔 95% ms | 33 ms 超え | 100 ms 超え | 一番長い ms | CPU 中央 ms | GPU 中央 ms | ドローコール中央 | ドローコール最大 | ポリゴン数最大 |",
      "|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|");
    for (const r of bench.results) {
      if (!r.gap.length) continue;
      const most = (a) => a.reduce((x, y) => Math.max(x, y), 0);
      lines.push(`| ${r.name} | ${(r.gap.reduce((a, b) => a + b, 0) / 1000).toFixed(0)} | ${(1000 / at(r.gap, 0.5)).toFixed(0)} | ${at(r.gap, 0.95).toFixed(1)} | ${r.gap.filter((g) => g > 33.5).length} | ${r.gap.filter((g) => g > 100).length} | ${most(r.gap).toFixed(0)} | ${at(r.cpu, 0.5).toFixed(2)} | ${at(r.gpu, 0.5).toFixed(2)} | ${at(r.draws, 0.5)} | ${most(r.draws)} | ${Math.round(most(r.tris)).toLocaleString("en")} |`);
    }
    const kinds = ["compile", "link", "status", "texture", "buffer", "draw", "wait"];
    lines.push("", "| 100 ms を超えたフレーム | 場面の頭からの秒 | ms | コンパイル | リンク | 結果待ち | テクスチャ | バッファ | 描く命令 | 同期待ち | それ以外 |", "|---|--:|--:|--:|--:|--:|--:|--:|--:|--:|--:|");
    let place = "起動", began = 0;
    for (const m of bench.marks) {
      if (m.phase === "begin") { place = m.name; began = m.at; }
      if (m.phase !== "long") continue;
      const parts = kinds.map((k) => (m.spent && m.spent[k]) || { ms: 0, n: 0 });
      lines.push(`| ${place} | ${((m.at - began) / 1000).toFixed(1)} | ${m.ms.toFixed(0)} | ${parts.map((p) => `${p.ms.toFixed(0)}（${p.n}）`).join(" | ")} | ${(m.ms - parts.reduce((sum, p) => sum + p.ms, 0)).toFixed(0)} |`);
    }
  }
  lines.push("", `問題 ${problems.length} 件`, ...[...new Set(problems)].slice(0, 80).map((p) => "- " + p.replace(/\s+/g, " ").slice(0, 300)));
  fs.writeFileSync(path.join(out, "play.md"), lines.join("\n") + "\n");
}
let finish;
const finished = new Promise((done) => (finish = done));
let clicked = 0;
let last = Date.now();
let moved = Date.now();
const seen = new Set();
page.on("console", (m) => {
  // Unity のログは終わりに改行が付く
  const text = m.text().trimEnd();
  if (text.startsWith("[BENCH] ") && JSON.parse(text.slice(8)).phase === "end") {
    measured().then((b) => { bench = b; write("途中"); }).catch(() => {});
  } else if (text.startsWith("[PLAY] ")) {
    last = Date.now();
    const what = text.slice(7);
    // 引っかかった時の「!!」と、数秒ごとの位置の行は、進んだ事に数えない
    const step = /\] ((== scene|段 |字幕 |案内 |記憶 |狙う ).*)/.exec(what);
    if (step) {
      if (step[2] === "== scene") seen.clear();
      if (!seen.has(step[1])) moved = Date.now();
      seen.add(step[1]);
    }
    if (what === "click") {
      // 続けて頼まれても、一度押したら掛かるのを待つ
      if (Date.now() - clicked < 2000) return;
      clicked = Date.now();
      page.mouse.click(width / 2, height / 2).catch(() => {});
      return;
    }
    if (what.startsWith("done")) finish(what);
    if (what.startsWith("shot ")) return;
    log.write(what.replace(/^log /, "") + "\n");
    if (what.includes("!!")) problems.push(what.replace(/^log /, ""));
    if (what.includes("== scene") || what.includes("!!")) console.log(what);
  } else if (m.type() === "error" || m.type() === "warning") {
    log.write("console " + m.type() + ": " + text + "\n");
    problems.push(m.type() + ": " + text);
  }
});
page.on("pageerror", (e) => {
  log.write("pageerror: " + e.message + "\n");
  problems.push("pageerror: " + e.message);
});
page.on("crash", () => finish("落ちた"));

const query = ["play=" + (option.play || "Title")];
for (const key of ["stop", "cut"]) if (option[key]) query.push(key + "=" + option[key]);
await page.goto("http://127.0.0.1:" + server.address().port + "/?" + query.join("&"));
await page.bringToFront();
// ログが 3 分途切れたら止まったとみなす
const watch = setInterval(() => {
  if (Date.now() - last > 180000) finish("ログが途切れた");
  if (Date.now() - moved > Number(option.stuck || 600) * 1000) finish("進まない");
}, 5000);
const limit = setTimeout(() => finish("時間切れ"), Number(option.timeout || 5400) * 1000);
const end = await finished;
clearInterval(watch);
clearTimeout(limit);

if (end !== "落ちた") {
  await page.evaluate(() => window.__flush());
  bench = await measured();
  if (option.shaders) {
    const [programs, attributes] = await page.evaluate(() => [window.__bench.programs, window.__bench.attributes]);
    savePrograms(option.shaders, programs, attributes);
  }
}

// 絵の一覧。横 5 枚・縦 6 枚ずつ
const pictures = fs.readdirSync(out).filter((f) => /^\d{4}_.*\.jpg$/.test(f)).sort();
const table = await browser.newPage();
for (let from = 0, n = 1; from < pictures.length; from += 30, n++) {
  const part = pictures.slice(from, from + 30).map((f) => ({ name: f.slice(0, -4), url: "data:image/jpeg;base64," + fs.readFileSync(path.join(out, f)).toString("base64") }));
  const sheet = await table.evaluate(async (part) => {
    const w = 384, h = 216;
    const c = document.createElement("canvas");
    c.width = w * 5;
    c.height = (h + 16) * Math.ceil(part.length / 5);
    const g = c.getContext("2d");
    g.fillStyle = "#000";
    g.fillRect(0, 0, c.width, c.height);
    g.font = "12px sans-serif";
    for (const [i, p] of part.entries()) {
      const image = new Image();
      image.src = p.url;
      await image.decode();
      const x = (i % 5) * w, y = Math.floor(i / 5) * (h + 16);
      g.drawImage(image, x, y + 16, w, h);
      g.fillStyle = "#fff";
      g.fillText(p.name, x + 4, y + 12);
    }
    return c.toDataURL("image/jpeg", 0.85);
  }, part);
  fs.writeFileSync(path.join(out, `sheet-${String(n).padStart(2, "0")}.jpg`), Buffer.from(sheet.split(",")[1], "base64"));
}
await browser.close();
server.close();
log.end();

write(end);
console.log(fs.readFileSync(path.join(out, "play.md"), "utf8"));
