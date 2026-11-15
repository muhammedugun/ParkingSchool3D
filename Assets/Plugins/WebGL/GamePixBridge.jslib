mergeInto(LibraryManager.library, {
  // Oyun GamePix uzerinde mi? (adaptor window.__gamepixActive'i tanimlar; bkz. WebGLTemplates/Bridge/gamepix-adapter.js)
  GamePixIsActive_js: function () {
    return window.__gamepixActive ? 1 : 0;
  },

  // GamePix'e oyun olaylarini bildirir (bkz. WebGLTemplates/Bridge/gamepix-adapter.js).
  // Adaptor yalnizca GamePix'te window.__gamepixReport'u tanimlar; diger platformlarda hicbir sey yapmaz.
  GamePixReport_js: function (typePtr, value) {
    try {
      if (typeof window.__gamepixReport === 'function') {
        window.__gamepixReport(UTF8ToString(typePtr), value);
      }
    } catch (e) {
      console.warn('GamePix report failed', e);
    }
  }
});
