/*
 * GamePix platform adaptoru (SDK v3, MANUEL yasam dongusu). Bu dosya YALNIZCA GamePix build'inin sablonunda (Assets/WebGLTemplates/GamePix) bulunur.
 * C# (WebPlatform.jslib) window.PlatformAdapter arayuzunu cagirir; sonuclar window.PlatformHost.send ile C#'a doner.
 *
 * Yasam dongusu (window.GamePixConfig = { lifecycle: 'manual' }, index.html'de SDK'dan once tanimlanir):
 *   - GamePix.lifecycle.loading(0..99): yukleme ekranindaki (studio-progress-fill) ilerlemeden bildirilir.
 *   - await GamePix.lifecycle.loaded(): C# ilk gercek sahne (menu) yuklenince gameReady() cagirir; bu gelince cagrilir.
 *   - GamePix.lifecycle.gameStart(): C# ilk kez gercek oynanis basladiginda gameplayStart() cagirir.
 * GamePix hem gecis (interstitial) hem odullu (rewarded) reklam sunar.
 */
(function () {
    'use strict'

    var SDK_URL = 'https://integration.gamepix.com/sdk/v3/gamepix.sdk.js'
    var AD_TIMEOUT_MS = 120000        // Reklam sonucu hic gelmezse oyun kilitli kalmasin.
    var READY_FALLBACK_MS = 15000     // C# 'ready' gelmezse, Unity acildiktan bu kadar sonra loaded() yine de gonderilir.
    var LOAD_WATCH_MAX_MS = 600000

    var sdkReady = false
    var loadedPending = false
    var loadedCalled = false
    var unityReady = false
    var startPending = false
    var interstitialState = ''
    var rewardedBusy = false
    var interstitialTimer = null
    var rewardedTimer = null
    var gamepixLang = ''

    function send(name, value) {
        try { window.PlatformHost.send(name, value) } catch (e) { console.warn('[GamePix] message failed', name, e) }
    }

    function setInterstitial(next) {
        interstitialState = next
        send('OnInterstitialStateChanged', next)
    }

    function setRewarded(next) {
        send('OnRewardedStateChanged', next)
    }

    // ---------------------------------------------------------------- Platform olaylari (pause / resume / dil)

    function setPause(paused) { send('OnPauseStateChanged', paused ? 'true' : 'false') }

    // GamePix pause/resume gonderir; oyunun bunlari tanimlamasi zorunludur.
    function registerHandler(name, fn) {
        var gp = window.GamePix
        try {
            if (gp && gp.events && typeof gp.events.on === 'function') { gp.events.on(name, fn) }
            else { gp[name] = fn }
        } catch (e) { console.warn('[GamePix] could not register ' + name, e) }
    }

    function onSdkReady() {
        registerHandler('pause', function () { setPause(true) })
        registerHandler('resume', function () { setPause(false) })
        // GamePix soundOff / soundOn gonderir (sekme degisimi ve ses dugmesi); oyunun bunlari tanimlamasi zorunludur.
        // Onizleme araci bu ikisini dogrudan GamePix.soundOff / GamePix.soundOn alani olarak arar; events.on kaydi yetmez.
        var muteOn = function () { send('OnMuteStateChanged', 'true') }
        var muteOff = function () { send('OnMuteStateChanged', 'false') }
        try { window.GamePix.soundOff = muteOn; window.GamePix.soundOn = muteOff } catch (e) { console.warn('[GamePix] could not declare soundOff/soundOn', e) }
        registerHandler('soundOff', muteOn)
        registerHandler('soundOn', muteOff)
        try {
            if (typeof window.GamePix.lang === 'function') { gamepixLang = String(window.GamePix.lang() || '') }
        } catch (e) { console.warn('[GamePix] lang() failed', e) }
    }

    // ---------------------------------------------------------------- SDK yukleme

    // Normalde SDK index.html'de, her seyden once (senkron) yuklenir. Yuklenmediyse burada denenir.
    function loadSdk() {
        if (window.GamePix) { sdkReady = true; onSdkReady(); return }
        if (!window.GamePixConfig) window.GamePixConfig = { lifecycle: 'manual' }
        var script = document.createElement('script')
        script.id = 'gamepix-sdk'
        script.src = SDK_URL
        script.onload = function () { sdkReady = !!window.GamePix; if (sdkReady) onSdkReady() }
        script.onerror = function () { console.warn('[GamePix] SDK could not be loaded (ad blocker / network).') }
        document.head.appendChild(script)
    }

    // ---------------------------------------------------------------- Yasam dongusu (manuel)

    function lifecycleCall(name, arg) {
        var gp = window.GamePix
        if (!gp) return undefined
        if (gp.lifecycle && typeof gp.lifecycle[name] === 'function') return gp.lifecycle[name](arg)
        if (name === 'loading' && typeof gp.loading === 'function') return gp.loading(arg)
        if (name === 'loaded' && typeof gp.loaded === 'function') return gp.loaded()
        return undefined
    }

    function splashPercent() {
        var fill = document.getElementById('studio-progress-fill')
        if (!fill) return -1
        var w = parseFloat(fill.style.width)
        return isNaN(w) ? -1 : Math.round(w)
    }

    var lastLoading = -1
    function reportLoading() {
        if (!sdkReady || loadedPending || loadedCalled) return
        var p = splashPercent()
        if (p < 0) return
        p = Math.min(p, 99)   // 100, loaded() oncesinde bir kez gonderilir.
        if (p <= lastLoading) return
        lastLoading = p
        try { lifecycleCall('loading', p) } catch (e) {}
    }

    function reportGameStart() {
        var gp = window.GamePix
        if (!sdkReady || !gp) return
        if (!loadedCalled) { startPending = true; return }   // loaded() tamamlanmadan gonderilmez.
        try {
            if (gp.lifecycle && typeof gp.lifecycle.gameStart === 'function') gp.lifecycle.gameStart()
        } catch (e) { console.warn('[GamePix] gameStart() failed', e) }
    }

    function reportLoaded() {
        if (loadedPending || loadedCalled) return
        loadedPending = true
        try { lifecycleCall('loading', 100) } catch (e) {}

        function done() {
            loadedCalled = true
            console.log('[GamePix] loaded() acknowledged')
            if (startPending) { startPending = false; reportGameStart() }
        }
        try {
            Promise.resolve(lifecycleCall('loaded')).then(done, done)
        } catch (e) {
            console.warn('[GamePix] loaded() failed', e)
            done()
        }
    }

    // Yukleme ilerlemesini bildirir; oyun gercekten acilinca (C# gameReady) loaded() cagirir.
    function watchLoading() {
        var waited = 0
        var unityAt = 0
        var timer = setInterval(function () {
            waited += 250
            reportLoading()
            if (loadedPending || loadedCalled || waited > LOAD_WATCH_MAX_MS) { clearInterval(timer); return }
            if (!sdkReady || !window.unityInstance) return
            if (!unityAt) unityAt = Date.now()
            if (unityReady || Date.now() - unityAt > READY_FALLBACK_MS) {
                clearInterval(timer)
                reportLoaded()
            }
        }, 250)
    }

    function canShowAd() {
        return sdkReady && loadedCalled && window.GamePix
    }

    // ---------------------------------------------------------------- Reklamlar

    function requestAd(kind) {
        var gp = window.GamePix
        if (gp.ads && typeof gp.ads[kind] === 'function') return gp.ads[kind]()
        return kind === 'interstitial' ? gp.interstitialAd() : gp.rewardAd()
    }

    function showInterstitial() {
        if (interstitialState === 'loading' || interstitialState === 'opened') return

        setInterstitial('loading')
        if (!canShowAd()) { setInterstitial('failed'); return }

        var done = false
        function finish(success) {
            if (done) return
            done = true
            if (interstitialTimer) { clearTimeout(interstitialTimer); interstitialTimer = null }
            setInterstitial(success ? 'closed' : 'failed')
        }

        // GamePix reklam baslangic olayi vermez: oyun duraksin diye hemen 'opened' bildirilir.
        setInterstitial('opened')
        interstitialTimer = setTimeout(function () { finish(false) }, AD_TIMEOUT_MS)

        try {
            requestAd('interstitial').then(function (res) {
                finish(!!(res && res.success))
            }).catch(function (e) {
                console.warn('[GamePix] interstitial rejected', e)
                finish(false)
            })
        } catch (e) {
            console.warn('[GamePix] interstitial failed', e)
            finish(false)
        }
    }

    function showRewarded() {
        if (rewardedBusy) return
        rewardedBusy = true

        setRewarded('loading')
        if (!canShowAd()) { rewardedBusy = false; setRewarded('failed'); return }

        var done = false
        function finish(success) {
            if (done) return
            done = true
            rewardedBusy = false
            if (rewardedTimer) { clearTimeout(rewardedTimer); rewardedTimer = null }
            if (success) {
                setRewarded('rewarded')
                setRewarded('closed')
            } else {
                setRewarded('failed')
            }
        }

        setRewarded('opened')
        rewardedTimer = setTimeout(function () { finish(false) }, AD_TIMEOUT_MS)

        try {
            requestAd('reward').then(function (res) {
                finish(!!(res && res.success))   // Odul yalnizca success true ise verilir.
            }).catch(function (e) {
                console.warn('[GamePix] reward rejected', e)
                finish(false)
            })
        } catch (e) {
            console.warn('[GamePix] reward failed', e)
            finish(false)
        }
    }

    // ---------------------------------------------------------------- Oyun olaylari (C# GamePixInfo -> GamePix)
    // happy, sad, score, level sinyalleri GamePix.lifecycle.loaded() tamamlanmadan gonderilmez (SDK hata verir).
    function report(type, value) {
        var gp = window.GamePix
        if (!sdkReady || !loadedCalled || !gp) return
        try {
            if (type === 'happy' && typeof gp.happyMoment === 'function') gp.happyMoment('level_complete')
            else if (type === 'sad' && typeof gp.sadMoment === 'function') gp.sadMoment('level_failed')
            else if (type === 'score' && typeof gp.updateScore === 'function') gp.updateScore(Number(value))
            else if (type === 'level' && typeof gp.updateLevel === 'function') gp.updateLevel(Number(value))
        } catch (e) { console.warn('[GamePix] report failed', type, e) }
    }

    window.PlatformAdapter = {
        name: 'gamepix',
        isInterstitialSupported: function () { return true },
        isRewardedSupported: function () { return true },
        showInterstitial: showInterstitial,
        showRewarded: showRewarded,
        isAdPlaying: function () { return false },
        gameReady: function () { unityReady = true },
        gameplayStart: reportGameStart,
        gameplayStop: function () {},
        report: report,
        language: function () { return gamepixLang || navigator.language || 'en' }
    }

    console.log('[GamePix] adapter active (SDK v3, manual lifecycle)')
    loadSdk()
    watchLoading()
})()
