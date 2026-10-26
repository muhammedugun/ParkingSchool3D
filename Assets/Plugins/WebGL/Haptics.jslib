mergeInto(LibraryManager.library, {
  // Tek titreşim (ms). navigator.vibrate yoksa (iOS, masaüstü) sessizce atlanır.
  Haptics_Vibrate: function (ms) {
    try {
      if (typeof navigator !== 'undefined' && navigator.vibrate) navigator.vibrate(ms);
    } catch (e) {}
  },
  // Iki vurusluk titresim: on1 ms titre, gap ms bekle, on2 ms titre.
  Haptics_Pattern: function (on1, gap, on2) {
    try {
      if (typeof navigator !== 'undefined' && navigator.vibrate) navigator.vibrate([on1, gap, on2]);
    } catch (e) {}
  }
});
