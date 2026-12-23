// 輪にして鳴らす音の継ぎ目で、音が一瞬途切れないようにする。
//
// Unity はブラウザ向けの音を AAC に圧縮する。AAC を展開すると頭に 10 ミリ秒ほどの無音が付き、終わりにも付くことがある。
// 質を上げても付くので、雨や風を輪で鳴らすと、一周するたびに 10 ミリ秒だけ音が消える。
// 繰り返しの始まりと終わりを、無音の内側へ寄せる。一度だけ鳴らす音には触らない。
(function () {
  if (!window.AudioBufferSourceNode) return;
  var proto = AudioBufferSourceNode.prototype;
  // これより小さい値は無音とみなす。寄せるのは頭も終わりも 40 ミリ秒まで（もとから静かに始まる音を削らない）
  var QUIET = 0.0005, MOST = 0.04;
  var known = new WeakMap();

  function edges(buffer) {
    var found = known.get(buffer);
    if (found) return found;
    var most = Math.min(Math.floor(MOST * buffer.sampleRate), buffer.length >> 2);
    var from = most, to = most;
    for (var c = 0; c < buffer.numberOfChannels; c++) {
      var data = buffer.getChannelData(c), i = 0;
      while (i < from && Math.abs(data[i]) < QUIET) i++;
      from = i;
      i = 0;
      while (i < to && Math.abs(data[data.length - 1 - i]) < QUIET) i++;
      to = i;
    }
    // 端まで無音なら、もとから静かな所なので寄せない
    found = {
      from: from < most ? from / buffer.sampleRate : 0,
      to: buffer.duration - (to < most ? to / buffer.sampleRate : 0),
    };
    known.set(buffer, found);
    return found;
  }

  var real = {};
  ["buffer", "loop", "loopStart", "loopEnd"].forEach(function (name) {
    real[name] = Object.getOwnPropertyDescriptor(proto, name);
  });

  function settle(node) {
    var buffer = real.buffer.get.call(node);
    if (!buffer || !real.loop.get.call(node)) return;
    var edge = edges(buffer);
    if (real.loopStart.get.call(node) < edge.from) real.loopStart.set.call(node, edge.from);
    var end = real.loopEnd.get.call(node);
    if (end <= 0 || end > edge.to) real.loopEnd.set.call(node, edge.to);
  }

  Object.keys(real).forEach(function (name) {
    Object.defineProperty(proto, name, {
      configurable: true,
      enumerable: true,
      get: real[name].get,
      set: function (value) {
        real[name].set.call(this, value);
        settle(this);
      },
    });
  });
})();
