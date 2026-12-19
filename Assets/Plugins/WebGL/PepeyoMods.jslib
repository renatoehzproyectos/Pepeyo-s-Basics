mergeInto(LibraryManager.library, {
  // Opens the browser file picker for a .zip and sends it to Unity as base64.
  // Browsers only allow the picker inside a user gesture, so if there is no active gesture
  // we arm a one-shot listener for the next click/touchend (Unity calls this on button press).
  PepeyoMods_PickZip: function (goPtr, okPtr, errPtr, maxBytes) {
    var go = UTF8ToString(goPtr), ok = UTF8ToString(okPtr), err = UTF8ToString(errPtr);
    function open() {
      var input = document.createElement("input");
      input.type = "file"; input.accept = ".zip,application/zip"; input.style.display = "none";
      input.onchange = function () {
        var f = input.files && input.files[0];
        document.body.removeChild(input);
        if (!f) return;
        if (f.size > maxBytes) { SendMessage(go, err, "Zip too big (max " + Math.floor(maxBytes / 1048576) + " MB)."); return; }
        var r = new FileReader();
        r.onload = function () {
          var bytes = new Uint8Array(r.result), bin = "", step = 0x8000;
          for (var i = 0; i < bytes.length; i += step) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + step));
          SendMessage(go, ok, btoa(bin));
        };
        r.onerror = function () { SendMessage(go, err, "Could not read the file."); };
        r.readAsArrayBuffer(f);
      };
      document.body.appendChild(input);
      input.click();
    }
    var active = navigator.userActivation && navigator.userActivation.isActive;
    if (active) { open(); return; }
    var fired = false;
    function once() { if (fired) return; fired = true; cleanup(); open(); }
    function cleanup() { document.removeEventListener("click", once, true); document.removeEventListener("touchend", once, true); }
    document.addEventListener("click", once, true);
    document.addEventListener("touchend", once, true);
    setTimeout(cleanup, 4000);
  },
  // Same as PickZip for any file type. Sends "fileName\nbase64" to Unity (accept = ".png" or ".wav" ...).
  PepeyoMods_PickFile: function (goPtr, okPtr, errPtr, maxBytes, acceptPtr) {
    var go = UTF8ToString(goPtr), ok = UTF8ToString(okPtr), err = UTF8ToString(errPtr), accept = UTF8ToString(acceptPtr);
    function open() {
      var input = document.createElement("input");
      input.type = "file"; input.accept = accept; input.style.display = "none";
      input.onchange = function () {
        var f = input.files && input.files[0];
        document.body.removeChild(input);
        if (!f) return;
        if (f.size > maxBytes) { SendMessage(go, err, "File too big (max " + Math.floor(maxBytes / 1048576) + " MB)."); return; }
        var r = new FileReader();
        r.onload = function () {
          var bytes = new Uint8Array(r.result), bin = "", step = 0x8000;
          for (var i = 0; i < bytes.length; i += step) bin += String.fromCharCode.apply(null, bytes.subarray(i, i + step));
          SendMessage(go, ok, f.name + "\n" + btoa(bin));
        };
        r.onerror = function () { SendMessage(go, err, "Could not read the file."); };
        r.readAsArrayBuffer(f);
      };
      document.body.appendChild(input);
      input.click();
    }
    var active = navigator.userActivation && navigator.userActivation.isActive;
    if (active) { open(); return; }
    var fired = false;
    function once() { if (fired) return; fired = true; cleanup(); open(); }
    function cleanup() { document.removeEventListener("click", once, true); document.removeEventListener("touchend", once, true); }
    document.addEventListener("click", once, true);
    document.addEventListener("touchend", once, true);
    setTimeout(cleanup, 4000);
  },
  PepeyoMods_Download: function (namePtr, dataPtr, length) {
    var name = UTF8ToString(namePtr);
    var blob = new Blob([HEAPU8.slice(dataPtr, dataPtr + length)], { type: name.toLowerCase().endsWith(".png") ? "image/png" : name.toLowerCase().endsWith(".wav") ? "audio/wav" : name.toLowerCase().endsWith(".md") || name.toLowerCase().endsWith(".txt") ? "text/plain" : "application/zip" });
    var a = document.createElement("a");
    a.href = URL.createObjectURL(blob); a.download = name; a.style.display = "none";
    document.body.appendChild(a); a.click();
    setTimeout(function () { URL.revokeObjectURL(a.href); document.body.removeChild(a); }, 1000);
  },
  // Text/number entry: the browser's own prompt works on phones where Unity has no text keyboard.
  PepeyoMods_Prompt: function (goPtr, methodPtr, titlePtr, defPtr) {
    var go = UTF8ToString(goPtr), method = UTF8ToString(methodPtr);
    var r = window.prompt(UTF8ToString(titlePtr), UTF8ToString(defPtr));
    if (r !== null) SendMessage(go, method, r);
  },
  PepeyoMods_Copy: function (ptr) {
    var text = UTF8ToString(ptr);
    function fallback() {
      var ta = document.createElement("textarea"); ta.value = text; ta.style.position = "fixed"; ta.style.opacity = "0";
      document.body.appendChild(ta); ta.focus(); ta.select();
      try { document.execCommand("copy"); } catch (e) {}
      document.body.removeChild(ta);
    }
    try {
      if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).catch(fallback); else fallback();
    } catch (e) { fallback(); }
  },
  PepeyoMods_Sync: function () {
    try { if (typeof FS !== "undefined" && FS.syncfs) FS.syncfs(false, function () {}); } catch (e) {}
  }
});
