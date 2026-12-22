// 全部の場面で使うシェーダーを、ゲームのダウンロードの間に用意しておく。
//
// Unity は、場面の最初のフレームでその場面のシェーダーをまとめてコンパイルする。ブラウザではこの間、画面が数秒止まる。
// ここでは、使うシェーダーの原文を書いたファイル（shaders.bin）を先に読み、Unity と同じ WebGL のコンテキストで、並行してリンクしておく。
// Unity が同じ原文をリンクしようとしたら、用意した物を代わりに渡す。
//
// shaders.bin は、計測用の書き出しで全部の場面を通して作る（tools/web-bench/run.mjs の --shaders）。
// 無い時や、原文が一つも合わない時は、Unity がふだん通りにコンパイルする。
function prepareShaders(canvas, url) {
  // 一度に進める数。多いと、Unity の最初の画面が出るのが遅れる
  var TOGETHER = 6;
  var state = { ready: 0, total: 0, used: 0, missed: 0 };
  if (typeof DecompressionStream == "undefined") return state;

  fetch(url).then(function (response) {
    if (!response.ok) throw new Error("no " + url);
    return new Response(response.body.pipeThrough(new DecompressionStream("gzip"))).json();
  }).then(function (book) {
    // Unity が後から同じ引数で getContext を呼ぶと、ここで作った物が返る
    var gl = canvas.getContext("webgl2", book.attributes);
    if (!gl) return;
    start(gl, book);
  }).catch(function () { });

  function keyOf(vertex, fragment, bound) {
    var names = Object.keys(bound).sort().map(function (n) { return n + "=" + bound[n]; });
    return names.join(",") + "\n" + vertex + "\n" + fragment;
  }

  function start(gl, book) {
    var real = {};
    ["createShader", "shaderSource", "compileShader", "getShaderParameter", "getShaderInfoLog", "createProgram", "attachShader", "detachShader",
      "bindAttribLocation", "linkProgram", "getProgramParameter"].forEach(function (name) { real[name] = gl[name].bind(gl); });
    var parallel = gl.getExtension("KHR_parallel_shader_compile");
    var texts = book.texts.map(function (t) { return t.map(function (i) { return book.lines[i]; }).join("\n"); });
    var pool = new Map();
    var running = [];
    var next = 0;
    state.total = book.programs.length;

    function shader(type, text) {
      var s = real.createShader(type);
      real.shaderSource(s, text);
      real.compileShader(s);
      return s;
    }

    function step() {
      running = running.filter(function (p) {
        if (parallel && !real.getProgramParameter(p, parallel.COMPLETION_STATUS_KHR)) return true;
        state.ready++;
        return false;
      });
      while (running.length < TOGETHER && next < book.programs.length) {
        var one = book.programs[next++];
        var vertex = texts[one[0]], fragment = texts[one[1]];
        var p = real.createProgram();
        real.attachShader(p, shader(gl.VERTEX_SHADER, vertex));
        real.attachShader(p, shader(gl.FRAGMENT_SHADER, fragment));
        for (var name in one[2]) real.bindAttribLocation(p, one[2][name], name);
        real.linkProgram(p);
        running.push(p);
        var key = keyOf(vertex, fragment, one[2]);
        if (!pool.has(key)) pool.set(key, []);
        pool.get(key).push(p);
      }
      if (running.length || next < book.programs.length) setTimeout(step, 8);
    }
    step();

    // ここから下は Unity の呼び出しの受け口。リンクされるまでコンパイルを待たせ、原文が合えば用意した物を渡す
    gl.shaderSource = function (s, text) { s.haText = text; s.haDone = false; };
    gl.compileShader = function (s) { s.haAsked = true; };
    gl.getShaderParameter = function (s, what) {
      if (what == gl.COMPILE_STATUS && s.haAsked && !s.haDone) return true;
      return real.getShaderParameter(s, what);
    };
    gl.getShaderInfoLog = function (s) { return s.haAsked && !s.haDone ? "" : real.getShaderInfoLog(s); };
    gl.attachShader = function (p, s) { (p.haShaders || (p.haShaders = [])).push(s); };
    gl.detachShader = function (p, s) {
      if (p.haShaders) p.haShaders = p.haShaders.filter(function (x) { return x != s; });
      if (p.haAttached && p.haAttached.indexOf(s) >= 0) real.detachShader(p, s);
    };
    gl.bindAttribLocation = function (p, at, name) { (p.haBound || (p.haBound = {}))[name] = at; };
    gl.linkProgram = function (p) {
      var shaders = p.haShaders || [];
      var text = {};
      shaders.forEach(function (s) { text[real.getShaderParameter(s, gl.SHADER_TYPE)] = s.haText; });
      var ready = pool.get(keyOf(text[gl.VERTEX_SHADER], text[gl.FRAGMENT_SHADER], p.haBound || {}));
      var found = ready && ready.shift();
      if (found && !p.haVaryings && real.getProgramParameter(found, gl.LINK_STATUS)) {
        p.haReal = found;
        state.used++;
        return;
      }
      state.missed++;
      p.haReal = null;
      p.haAttached = shaders.slice();
      shaders.forEach(function (s) {
        if (!s.haDone) {
          real.shaderSource(s, s.haText);
          real.compileShader(s);
          s.haDone = true;
        }
        real.attachShader(p, s);
      });
      for (var name in p.haBound || {}) real.bindAttribLocation(p, p.haBound[name], name);
      real.linkProgram(p);
    };
    var varyings = gl.transformFeedbackVaryings.bind(gl);
    gl.transformFeedbackVaryings = function (p, names, mode) { p.haVaryings = true; varyings(p, names, mode); };
    ["useProgram", "getProgramParameter", "getProgramInfoLog", "getActiveUniform", "getActiveUniforms", "getActiveUniformBlockParameter",
      "getActiveUniformBlockName", "getActiveAttrib", "getAttribLocation", "getUniformLocation", "getUniformBlockIndex", "getUniformIndices",
      "uniformBlockBinding", "getFragDataLocation", "getUniform", "validateProgram", "deleteProgram", "isProgram"].forEach(function (name) {
      var call = gl[name].bind(gl);
      gl[name] = function (p, a, b) { return call(p && p.haReal || p, a, b); };
    });
  }
  return state;
}
