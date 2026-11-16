mergeInto(LibraryManager.library, {
  // Oyun GameMonetize uzerinde mi calisiyor? (bkz. WebGLTemplates/Bridge/gamemonetize-adapter.js)
  IsGameMonetize_js: function () {
    return window.__gamemonetizeActive ? 1 : 0;
  },

  // GameMonetize reklami su an oynuyor mu? (gamemonetize-adapter.js SDK olaylarindan gunceller)
  IsGameMonetizeAdPlaying_js: function () {
    return window.__gamemonetizeAdPlaying ? 1 : 0;
  }
});
