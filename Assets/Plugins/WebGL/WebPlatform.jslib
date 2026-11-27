mergeInto(LibraryManager.library, {
  // C# (WebPlatformNative) -> build'in WebGL sablonundaki platform-adapter.js (window.PlatformAdapter).
  // Bu dosyada hicbir site SDK'si yoktur; yalnizca adaptore yonlendirir. Adaptoru her sitenin sablonu
  // (Assets/WebGLTemplates/<Site>/) kendisi tanimlar; bu yuzden bir build'e yalnizca o sitenin SDK kodu girer.

  WebPlatform_IsInterstitialSupported: function () {
    try { return (window.PlatformAdapter && window.PlatformAdapter.isInterstitialSupported()) ? 1 : 0; } catch (e) { return 0; }
  },

  WebPlatform_IsRewardedSupported: function () {
    try { return (window.PlatformAdapter && window.PlatformAdapter.isRewardedSupported()) ? 1 : 0; } catch (e) { return 0; }
  },

  // Sonuc SendMessage ile gelir (WebPlatformReceiver.OnInterstitialStateChanged). Adaptor yoksa / hata verirse 'failed' bildirilir.
  WebPlatform_ShowInterstitial: function () {
    try {
      window.PlatformAdapter.showInterstitial();
    } catch (e) {
      console.warn('[Platform] showInterstitial failed', e);
      try { window.PlatformHost.send('OnInterstitialStateChanged', 'failed'); } catch (e2) {}
    }
  },

  WebPlatform_ShowRewarded: function () {
    try {
      window.PlatformAdapter.showRewarded();
    } catch (e) {
      console.warn('[Platform] showRewarded failed', e);
      try { window.PlatformHost.send('OnRewardedStateChanged', 'failed'); } catch (e2) {}
    }
  },

  WebPlatform_IsAdPlaying: function () {
    try { return (window.PlatformAdapter && window.PlatformAdapter.isAdPlaying()) ? 1 : 0; } catch (e) { return 0; }
  },

  WebPlatform_GameReady: function () {
    try { if (window.PlatformAdapter) window.PlatformAdapter.gameReady(); } catch (e) { console.warn('[Platform] gameReady failed', e); }
  },

  WebPlatform_GameplayStart: function () {
    try { if (window.PlatformAdapter) window.PlatformAdapter.gameplayStart(); } catch (e) { console.warn('[Platform] gameplayStart failed', e); }
  },

  WebPlatform_GameplayStop: function () {
    try { if (window.PlatformAdapter) window.PlatformAdapter.gameplayStop(); } catch (e) { console.warn('[Platform] gameplayStop failed', e); }
  },

  // Oyun olaylari (seviye bitti / basarisiz / skor / seviye). Sitenin adaptoru ilgilenmiyorsa hicbir sey yapmaz.
  WebPlatform_Report: function (typePtr, value) {
    try {
      if (window.PlatformAdapter && window.PlatformAdapter.report) window.PlatformAdapter.report(UTF8ToString(typePtr), value);
    } catch (e) {
      console.warn('[Platform] report failed', e);
    }
  },

  // Dil kodunun ilk iki harfi tek tamsayida: (ilk harf << 8) | ikinci harf. Bilinmiyorsa 0. (Dizge dondurmemek icin.)
  WebPlatform_GetLanguageCode: function () {
    try {
      var lang = (window.PlatformAdapter && window.PlatformAdapter.language) ? window.PlatformAdapter.language() : (navigator.language || '');
      lang = String(lang || '').toLowerCase();
      if (lang.length < 2) return 0;
      return (lang.charCodeAt(0) << 8) | lang.charCodeAt(1);
    } catch (e) {
      return 0;
    }
  },

  // Mobil / tablet mi? Kullanici ajanindan; iPadOS masaustu gibi gorunur, dokunmatik nokta sayisiyla ayirt edilir.
  WebPlatform_IsMobile: function () {
    try {
      var ua = navigator.userAgent || '';
      if (/Android|iPhone|iPad|iPod|Mobile|Tablet/i.test(ua)) return 1;
      if (/Macintosh/i.test(ua) && navigator.maxTouchPoints > 1) return 1;
    } catch (e) {}
    return 0;
  },

  // Guvenli alan boslugu (centik, sistem cubuklari). side: 0 sol, 1 ust, 2 sag, 3 alt. Cihaz pikseli cinsinden.
  // CSS env(safe-area-inset-*) degeri canvas orani (cihaz pikseli / CSS pikseli) ile carpilir. Sonuc 250 ms onbellekte tutulur.
  WebPlatform_GetSafeAreaInset: function (side) {
    try {
      var cache = window.__webPlatformSafeArea;
      var now = Date.now();
      if (!cache || now - cache.t > 250) {
        var probe = window.__webPlatformSafeProbe;
        if (!probe) {
          probe = document.createElement('div');
          probe.style.cssText = 'position:fixed;left:0;top:0;width:0;height:0;visibility:hidden;pointer-events:none;' +
            'padding:env(safe-area-inset-top,0px) env(safe-area-inset-right,0px) env(safe-area-inset-bottom,0px) env(safe-area-inset-left,0px)';
          document.body.appendChild(probe);
          window.__webPlatformSafeProbe = probe;
        }
        var cs = window.getComputedStyle(probe);
        var canvas = Module['canvas'] || document.getElementById('canvas');
        var ratio = (canvas && canvas.clientWidth > 0) ? canvas.width / canvas.clientWidth : 1;
        cache = {
          t: now,
          v: [
            Math.round((parseFloat(cs.paddingLeft) || 0) * ratio),
            Math.round((parseFloat(cs.paddingTop) || 0) * ratio),
            Math.round((parseFloat(cs.paddingRight) || 0) * ratio),
            Math.round((parseFloat(cs.paddingBottom) || 0) * ratio)
          ]
        };
        window.__webPlatformSafeArea = cache;
      }
      return cache.v[side] | 0;
    } catch (e) {
      return 0;
    }
  }
});
