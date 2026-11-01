mergeInto(LibraryManager.library, {
  // Yandex Metrica hedefi gönderir. Sayaç yalnızca Yandex Games üzerinde yüklenir (diğer sitelerde hiçbir şey yapmaz).
  MetricaGoal_js: function (counterId, namePtr, jsonPtr) {
    try {
      var name = UTF8ToString(namePtr);
      var json = UTF8ToString(jsonPtr);
      var params = json ? JSON.parse(json) : undefined;

      var isYandex = false;
      try { isYandex = !!(window.bridge && window.bridge.platform && window.bridge.platform.id === 'yandex'); } catch (e) {}
      if (!isYandex) return;

      if (!window.__metricaReady) {
        window.__metricaReady = true;
        (function (m, e, t, r, i, k, a) {
          m[i] = m[i] || function () { (m[i].a = m[i].a || []).push(arguments); };
          m[i].l = 1 * new Date();
          k = e.createElement(t); a = e.getElementsByTagName(t)[0];
          k.async = 1; k.src = r; a.parentNode.insertBefore(k, a);
        })(window, document, 'script', 'https://mc.yandex.ru/metrika/tag.js', 'ym');
        window.ym(counterId, 'init', { clickmap: true, trackLinks: true, accurateTrackBounce: true });
      }
      window.ym(counterId, 'reachGoal', name, params);
    } catch (e) {
      console.warn('Metrica goal failed', e);
    }
  }
});
