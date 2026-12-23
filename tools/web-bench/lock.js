// カーソルを掴む動きの代わり。Unity より先に入れる（play.mjs の addInitScript）。
// 本物のマウスには触らないので、窓を出さずに通しプレイができ、その間も PC をふだん通り使える。
(() => {
  let held = null;
  const say = () => setTimeout(() => document.dispatchEvent(new Event("pointerlockchange", { bubbles: true })), 0);
  Object.defineProperty(document, "pointerLockElement", { configurable: true, get: () => held });
  Element.prototype.requestPointerLock = function () {
    held = this;
    say();
    return Promise.resolve();
  };
  document.exitPointerLock = () => {
    if (!held) return;
    held = null;
    say();
  };
})();
