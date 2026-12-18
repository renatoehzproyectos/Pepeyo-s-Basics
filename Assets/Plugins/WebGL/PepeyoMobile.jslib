mergeInto(LibraryManager.library, {
  // 1 when the browser's primary input is touch (phones/tablets, incl. iPadOS which reports as "Mac").
  PepeyoIsTouchDevice: function () {
    try {
      var coarse = window.matchMedia && window.matchMedia("(pointer: coarse)").matches;
      var noHover = window.matchMedia && window.matchMedia("(hover: none)").matches;
      var ipad = navigator.platform === "MacIntel" && navigator.maxTouchPoints > 1;
      return (coarse || noHover || ipad) ? 1 : 0;
    } catch (e) { return 0; }
  },
  PepeyoVibrate: function (ms) {
    try { if (navigator.vibrate) navigator.vibrate(ms); } catch (e) {}
  }
});
