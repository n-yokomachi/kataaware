// 表示の倍率ごとに、マウスの位置とタイトルの選択肢の反応が合うかを調べる。
//   node pointer.mjs --build <書き出しの場所> --out <保存の場所> [--x 0.5] [--ratios 1,1.25,1.5,2]
// マウスを上から下へ動かし、画面のどこが変わったかを測る。倍率が違っても、同じ高さで同じ所が変われば合っている。
// 保存する物: <倍率>-<高さ>.png（変わった所だけ）、pointer.md（表）
import fs from "node:fs";
import path from "node:path";
import { chromium } from "playwright-core";
import { serve } from "./serve.mjs";

const option = {};
for (let i = 2; i + 1 < process.argv.length; i += 2) option[process.argv[i].slice(2)] = process.argv[i + 1];
const out = path.resolve(option.out || "web-pointer-out");
fs.mkdirSync(out, { recursive: true });
const ratios = String(option.ratios || "1,1.25,1.5,2").split(",").map(Number);
const x = Number(option.x || 0.5);
const heights = Array.from({ length: 25 }, (_, i) => 0.3 + i * 0.027);

const server = await serve(option.build);
const browser = await chromium.launch({
  channel: option.chrome ? undefined : "chrome",
  executablePath: option.chrome || undefined,
  args: ["--ignore-gpu-blocklist", "--enable-gpu", "--mute-audio", ...(process.platform === "win32" ? ["--use-angle=d3d11"] : [])],
});

/** 二枚の画面を 320×180 に縮め、明るさの違いが大きい所の範囲を、縦横の割合で返す */
async function changed(judge, a, b) {
  return judge.evaluate(async ([a, b]) => {
    const read = async (url) => {
      const image = new Image();
      image.src = url;
      await image.decode();
      const c = new OffscreenCanvas(320, 180).getContext("2d");
      c.drawImage(image, 0, 0, 320, 180);
      return c.getImageData(0, 0, 320, 180).data;
    };
    const [p, q] = [await read(a), await read(b)];
    let left = 320, right = -1, top = 180, bottom = -1, count = 0;
    for (let i = 0; i < p.length; i += 4) {
      if (Math.abs(p[i] - q[i]) + Math.abs(p[i + 1] - q[i + 1]) + Math.abs(p[i + 2] - q[i + 2]) < 60) continue;
      const at = i / 4, u = at % 320, v = (at / 320) | 0;
      left = Math.min(left, u); right = Math.max(right, u);
      top = Math.min(top, v); bottom = Math.max(bottom, v);
      count++;
    }
    return count < 12 ? null : { left: left / 320, right: (right + 1) / 320, top: top / 180, bottom: (bottom + 1) / 180, count };
  }, ["data:image/png;base64," + a.toString("base64"), "data:image/png;base64," + b.toString("base64")]);
}

const rows = [];
for (const ratio of ratios) {
  const context = await browser.newContext({ viewport: { width: 1536, height: 864 }, deviceScaleFactor: ratio });
  const page = await context.newPage();
  const judge = await context.newPage();
  await page.goto("http://127.0.0.1:" + server.address().port + "/");
  await page.waitForFunction(() => document.querySelector("#loading").style.display === "none", null, { timeout: 180000 });
  await page.bringToFront();
  await page.waitForTimeout(Number(option.wait || 15) * 1000);
  const canvas = page.locator("#unity-canvas");
  const box = await canvas.boundingBox();
  const size = await canvas.evaluate((c) => c.width + "×" + c.height);
  const move = async (v) => {
    await page.mouse.move(box.x + box.width * x, box.y + box.height * v, { steps: 4 });
    await page.waitForTimeout(400);
    return canvas.screenshot();
  };
  const still = await move(0.02);
  for (const v of heights) {
    const shot = await move(v);
    const area = await changed(judge, still, shot);
    if (area) fs.writeFileSync(path.join(out, `${ratio}-${v.toFixed(3)}.png`), shot);
    rows.push({ ratio, size, v, area });
  }
  await context.close();
}
await browser.close();
server.close();

const table = [
  "| 倍率 | キャンバス | マウスの高さ | 変わった所の上 | 下 | 左 | 右 | マウスが中にあるか |",
  "|--:|---|--:|--:|--:|--:|--:|---|",
  ...rows.map(({ ratio, size, v, area }) => area
    ? `| ${ratio} | ${size} | ${v.toFixed(3)} | ${area.top.toFixed(3)} | ${area.bottom.toFixed(3)} | ${area.left.toFixed(3)} | ${area.right.toFixed(3)} | ${v >= area.top - 0.02 && v <= area.bottom + 0.02 ? "はい" : "いいえ"} |`
    : `| ${ratio} | ${size} | ${v.toFixed(3)} | | | | | 変わらない |`),
].join("\n");
fs.writeFileSync(path.join(out, "pointer.md"), table + "\n");
console.log(table);
