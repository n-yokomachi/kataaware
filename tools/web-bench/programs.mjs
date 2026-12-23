// 使ったシェーダーの原文を shaders.bin へ書き出す（run.mjs と play.mjs の --shaders）。
import fs from "node:fs";
import zlib from "node:zlib";

/**
 * 全部の場面で使ったシェーダーの原文を、ページが先に用意するためのファイルにする（WebGLTemplates/HalfAware/shaders.js）。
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

export function savePrograms(target, programs, attributes) {
  const file = pack(programs, attributes);
  fs.writeFileSync(target, file);
  const all = new Set(programs.flatMap((p) => [p.vertex, p.fragment]));
  console.log(`シェーダー: ${programs.length} 組、原文 ${all.size} 本 ${([...all].reduce((n, s) => n + s.length, 0) / 1048576).toFixed(1)} MB、${target} ${(file.length / 1024).toFixed(0)} KB`);
}
