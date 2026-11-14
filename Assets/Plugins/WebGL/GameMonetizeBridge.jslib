mergeInto(LibraryManager.library, {
  // Oyun GameMonetize uzerinde mi calisiyor? (bkz. WebGLTemplates/Bridge/gamemonetize-adapter.js)
  IsGameMonetize_js: function () {
    return window.__gamemonetizeActive ? 1 : 0;
  }
});
