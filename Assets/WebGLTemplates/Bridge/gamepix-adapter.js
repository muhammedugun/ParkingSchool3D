/*
 * GamePix adaptoru (Playgama Bridge'e ek katman).
 *
 * Playgama Bridge (bu projedeki v2.4.0) GamePix'i desteklemez. Bu dosya, oyun GamePix uzerinde calisirken
 * playgama-bridge-unity.js icindeki reklam fonksiyonlarini GamePix SDK v3'e yonlendirir.
 * Diger platformlarda (Yandex, CrazyGames, ...) hicbir sey yapmaz; ayni build hepsinde calisir.
 *
 * C# tarafi degismez: BridgePlatformService ayni window.showInterstitial / showRewarded + durum mesajlarini kullanir.
 * GamePix hem gecis (interstitial) hem odullu (rewarded) reklam sunar.
 *
 * GamePix kurali: reklamdan once oyun durdurulmali, reklam bitince devam ettirilmeli. Bu, C# tarafinda
 * 'opened' / 'closed' durum mesajlariyla (InterstitialAds + FocusPause) zaten yapiliyor.
 */
(function () {
    'use strict'

    var SDK_URL = 'https://integration.gamepix.com/sdk/v3/gamepix.sdk.js'
    var AD_TIMEOUT_MS = 120000   // Reklam sonucu hic gelmezse oyun kilitli kalmasin.

    // gamepix-detect-v2: index.html'deki satir ici betik tespiti zaten yapti; yoksa (baska sablon) ayni mantik burada calisir.
    var active = (typeof window.__gamepixHost === 'boolean') ? window.__gamepixHost : isGamePix()
    window.__gamepixActive = active   // C# tarafi (GamePixInfo) isterse okur.
    if (!active) return   // Baska platform: Bridge kendi reklamlariyla calisir.

    var sdkReady = false
    var loadedCalled = false
    var interstitialState = ''
    var rewardedBusy = false
    var interstitialTimer = null
    var rewardedTimer = null

    function param(name) {
        try { return new URL(window.location.href).searchParams.get(name) } catch (e) { return null }
    }

    function isGamePix() {
        var force = param('gamepix')
        if (force === '1') return true
        if (force === '0') return false
        if (window.__GAMEPIX_BUILD === true) return true
        if ((param('platform_id') || '').toLowerCase() === 'gamepix') return true

        var haystack = [window.location.href, window.location.hostname, document.referrer, String(window.name || '')]
        try { haystack = haystack.concat(Array.prototype.slice.call(window.location.ancestorOrigins || [])) } catch (e) {}
        return haystack.join(' ').toLowerCase().indexOf('gamepix') !== -1
    }

    function send(name, value) {
        try { sendMessageToUnity(name, value) } catch (e) { console.warn('[GamePix] message failed', name, e) }
    }

    function setInterstitial(next) {
        interstitialState = next
        send('OnInterstitialStateChanged', next)
    }

    function setRewarded(next) {
        send('OnRewardedStateChanged', next)
    }

    // ---------------------------------------------------------------- Platform olaylari (pause / resume / ses / dil)

    var gamepixLang = ''

    function setPause(paused) { send('OnPauseStateChanged', paused ? 'true' : 'false') }
    function setAudio(enabled) { send('OnAudioStateChanged', enabled ? 'true' : 'false') }

    // GamePix pause/resume (ve sekme degisince soundOff/soundOn) gonderir; oyunun bunlari tanimlamasi gerekir.
    // 'pause' zaten sesi de kapatir (FocusPause). soundOff/soundOn yalnizca ses durumunu bildirir.
    function registerHandler(name, fn) {
        var gp = window.GamePix
        try {
            if (gp && gp.events && typeof gp.events.on === 'function') { gp.events.on(name, fn) }
            else { gp[name] = fn }   // eski (legacy) tanim
        } catch (e) { console.warn('[GamePix] could not register ' + name, e) }
    }

    function onSdkReady() {
        registerHandler('pause', function () { setPause(true) })
        registerHandler('resume', function () { setPause(false) })
        // Player soundOff/soundOn icin 'GamePix.soundOff' / 'GamePix.soundOn' fonksiyonlarini arar (events.on bunlari kapsamaz).
        try { window.GamePix.soundOff = function () { setAudio(false) } } catch (e) {}
        try { window.GamePix.soundOn = function () { setAudio(true) } } catch (e) {}

        // Dil: oyuncunun GamePix'te sectigi dil (ISO 639-1). Desteklenmiyorsa oyun tarafi Ingilizceye duser.
        try {
            if (typeof window.GamePix.lang === 'function') { gamepixLang = String(window.GamePix.lang() || '') }
        } catch (e) { console.warn('[GamePix] lang() failed', e) }
    }

    // ---------------------------------------------------------------- SDK yukleme

    function loadSdk() {
        var script = document.createElement('script')
        script.id = 'gamepix-sdk'
        script.src = SDK_URL
        script.onload = function () { sdkReady = !!window.GamePix; if (sdkReady) onSdkReady() }
        script.onerror = function () { console.warn('[GamePix] SDK could not be loaded (ad blocker / network).') }
        document.head.appendChild(script)
    }

    // GamePix.loaded(), baska hicbir SDK metodundan once ve oyun gercekten acildiktan sonra cagrilmali.
    function waitAndCallLoaded() {
        var waited = 0
        var timer = setInterval(function () {
            waited += 250
            if (sdkReady && window.unityInstance) {
                clearInterval(timer)
                try {
                    window.GamePix.loaded()
                    loadedCalled = true
                    console.log('[GamePix] loaded() sent')
                } catch (e) { console.warn('[GamePix] loaded() failed', e) }
            } else if (waited > 120000) {
                clearInterval(timer)
            }
        }, 250)
    }

    function canShowAd() {
        return sdkReady && loadedCalled && window.GamePix
    }

    // ---------------------------------------------------------------- Reklamlar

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
            window.GamePix.interstitialAd().then(function (res) {
                finish(!!(res && res.success))
            }).catch(function (e) {
                console.warn('[GamePix] interstitialAd rejected', e)
                finish(false)
            })
        } catch (e) {
            console.warn('[GamePix] interstitialAd failed', e)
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
            window.GamePix.rewardAd().then(function (res) {
                finish(!!(res && res.success))
            }).catch(function (e) {
                console.warn('[GamePix] rewardAd rejected', e)
                finish(false)
            })
        } catch (e) {
            console.warn('[GamePix] rewardAd failed', e)
            finish(false)
        }
    }

    // ---------------------------------------------------------------- Bridge fonksiyonlarini degistir

    console.log('[GamePix] adapter active')
    loadSdk()
    waitAndCallLoaded()

    window.__gamepixOriginals = {
        getInterstitialState: window.getInterstitialState,
        getIsInterstitialSupported: window.getIsInterstitialSupported,
        getIsRewardedSupported: window.getIsRewardedSupported,
        getIsBannerSupported: window.getIsBannerSupported,
        showInterstitial: window.showInterstitial,
        showRewarded: window.showRewarded
    }

    var originalGetPlatformLanguage = window.getPlatformLanguage
    window.getPlatformLanguage = function () {
        if (gamepixLang) return gamepixLang
        return originalGetPlatformLanguage ? originalGetPlatformLanguage() : 'en'
    }

    // ---------------------------------------------------------------- Oyun olaylari (C# GamePixInfo -> GamePix)
    // GamePix.loaded() tamamlanmadan bu cagrilar gonderilmez (SDK hata verir).
    window.__gamepixReport = function (type, value) {
        var gp = window.GamePix
        if (!sdkReady || !loadedCalled || !gp) return
        try {
            if (type === 'score' && typeof gp.updateScore === 'function') gp.updateScore(Number(value))
            else if (type === 'level' && typeof gp.updateLevel === 'function') gp.updateLevel(Number(value))
            else if (type === 'happy' && typeof gp.happyMoment === 'function') gp.happyMoment('level_complete')
            else if (type === 'sad' && typeof gp.sadMoment === 'function') gp.sadMoment('level_failed')
        } catch (e) { console.warn('[GamePix] report failed', type, e) }
    }

    window.getInterstitialState = function () { return interstitialState }
    window.getIsInterstitialSupported = function () { return 'true' }
    window.getIsRewardedSupported = function () { return 'true' }
    window.getIsBannerSupported = function () { return 'false' }

    window.showInterstitial = function (placement) { showInterstitial() }
    window.showRewarded = function (placement) { showRewarded() }
})()
