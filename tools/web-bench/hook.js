// ページの中で動く計測。Unity より先に入れる（run.mjs の addInitScript）。
// - requestAnimationFrame の 1 回の長さ＝1 フレームの CPU の時間
// - EXT_disjoint_timer_query_webgl2 で 1 フレームの GPU の時間
// - WebGL の描く命令の数・ポリゴン数・描く先の切り替えの数
// [BENCH] の begin から end までを一つの計測としてまとめ、end の直後のフレームの画面を保存する
(() => {
  const bench = (window.__bench = { results: [], marks: [], shots: {}, done: false, errors: [] });
  let gl = null;
  let timer = null;
  let now = null;
  let shot = null;
  let polled = [];
  let last = 0;
  const zero = () => ({ draws: 0, tris: 0, passes: 0, programs: 0, upload: 0 });
  let count = zero();

  const context = HTMLCanvasElement.prototype.getContext;
  HTMLCanvasElement.prototype.getContext = function (type, attributes) {
    const made = context.call(this, type, attributes);
    if (made && type === "webgl2" && this.id === "unity-canvas" && !gl) {
      gl = made;
      timer = gl.getExtension("EXT_disjoint_timer_query_webgl2");
      const info = gl.getExtension("WEBGL_debug_renderer_info");
      bench.gpu = info ? gl.getParameter(info.UNMASKED_RENDERER_WEBGL) : gl.getParameter(gl.RENDERER);
      bench.timer = !!timer;
      bench.uniformBlock = gl.getParameter(gl.MAX_UNIFORM_BLOCK_SIZE);
      const wrap = (name, before) => {
        const real = gl[name];
        gl[name] = function (...a) {
          before(a);
          return real.apply(gl, a);
        };
      };
      const tris = (mode, n) => (mode === gl.TRIANGLES ? n / 3 : mode === gl.TRIANGLE_STRIP ? n - 2 : 0);
      wrap("drawElements", (a) => { count.draws++; count.tris += tris(a[0], a[1]); });
      wrap("drawArrays", (a) => { count.draws++; count.tris += tris(a[0], a[2]); });
      wrap("drawElementsInstanced", (a) => { count.draws++; count.tris += tris(a[0], a[1]) * a[4]; });
      wrap("drawArraysInstanced", (a) => { count.draws++; count.tris += tris(a[0], a[2]) * a[3]; });
      wrap("bindFramebuffer", () => { count.passes++; });
      wrap("useProgram", () => { count.programs++; });
      wrap("bufferSubData", (a) => { count.upload += a[4] || (a[2] && a[2].byteLength) || 0; });
    }
    return made;
  };

  const next = window.requestAnimationFrame.bind(window);
  window.requestAnimationFrame = (callback) =>
    next((time) => {
      let query = null;
      // callback の中で計測が終わると now は null になるので、始める前に取っておく
      const into = now;
      if (gl && timer && now) {
        query = gl.createQuery();
        gl.beginQuery(timer.TIME_ELAPSED_EXT, query);
      }
      count = zero();
      const from = performance.now();
      callback(time);
      const took = performance.now() - from;
      if (query) {
        gl.endQuery(timer.TIME_ELAPSED_EXT);
        polled.push({ query, into });
      }
      if (now) {
        // 計測の始まりのフレームは、数を数える処理が混ざるので捨てる
        if (now.skip > 0) now.skip--;
        else {
          now.cpu.push(took);
          now.gap.push(from - last);
          for (const k in count) now[k].push(count[k]);
        }
      } else if (took > 100) bench.marks.push({ phase: "long", ms: took });
      last = from;
      if (shot && gl) {
        bench.shots[shot] = gl.canvas.toDataURL("image/png");
        shot = null;
      }
      polled = polled.filter(({ query: q, into }) => {
        if (!gl.getQueryParameter(q, gl.QUERY_RESULT_AVAILABLE)) return true;
        if (!gl.getParameter(timer.GPU_DISJOINT_EXT)) into.gpu.push(gl.getQueryParameter(q, gl.QUERY_RESULT) / 1e6);
        gl.deleteQuery(q);
        return false;
      });
    });

  const log = console.log.bind(console);
  console.log = (...a) => {
    const text = String(a[0]);
    if (text.startsWith("[BENCH] ")) {
      const m = JSON.parse(text.slice(8));
      m.at = performance.now();
      bench.marks.push(m);
      if (m.phase === "begin") {
        now = { name: m.name, info: m, skip: 2, cpu: [], gpu: [], gap: [], draws: [], tris: [], passes: [], programs: [], upload: [] };
        bench.results.push(now);
      } else if (m.phase === "end") {
        now = null;
        shot = m.name;
      } else if (m.phase === "done") bench.done = true;
    }
    log(...a);
  };
  window.addEventListener("error", (e) => bench.errors.push(String(e.message)));
})();
