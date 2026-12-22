// 書き出したブラウザ版を手元で配る。Unity の .br / .gz を、圧縮されたまま正しい種類で返す。
//   node serve.mjs <書き出しの場所> [ポート]
import http from "node:http";
import fs from "node:fs";
import path from "node:path";
import { pathToFileURL } from "node:url";

const TYPES = {
  ".html": "text/html; charset=utf-8",
  ".js": "application/javascript",
  ".wasm": "application/wasm",
  ".data": "application/octet-stream",
  ".json": "application/json",
  ".css": "text/css",
  ".png": "image/png",
};

export function serve(root, port = 0) {
  const base = path.resolve(root);
  const server = http.createServer((req, res) => {
    const name = decodeURIComponent(new URL(req.url, "http://localhost").pathname);
    let file = path.join(base, name);
    if (file !== base && !file.startsWith(base + path.sep)) {
      res.writeHead(403).end();
      return;
    }
    if (fs.existsSync(file) && fs.statSync(file).isDirectory()) file = path.join(file, "index.html");
    if (!fs.existsSync(file)) {
      res.writeHead(404).end();
      return;
    }
    let plain = file;
    const head = {
      "Cache-Control": "no-store",
      // performance.now() の刻みを細かくする（5 マイクロ秒）
      "Cross-Origin-Opener-Policy": "same-origin",
      "Cross-Origin-Embedder-Policy": "require-corp",
    };
    if (file.endsWith(".br")) {
      head["Content-Encoding"] = "br";
      plain = file.slice(0, -3);
    } else if (file.endsWith(".gz")) {
      head["Content-Encoding"] = "gzip";
      plain = file.slice(0, -3);
    }
    head["Content-Type"] = TYPES[path.extname(plain)] || "application/octet-stream";
    head["Content-Length"] = fs.statSync(file).size;
    res.writeHead(200, head);
    fs.createReadStream(file).pipe(res);
  });
  return new Promise((done) => server.listen(port, "127.0.0.1", () => done(server)));
}

if (import.meta.url === pathToFileURL(process.argv[1]).href) {
  const server = await serve(process.argv[2], Number(process.argv[3] || 8123));
  console.log("http://127.0.0.1:" + server.address().port + "/");
}
