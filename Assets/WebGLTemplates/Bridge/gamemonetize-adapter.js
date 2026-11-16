/*
 * GameMonetize adaptoru (Playgama Bridge'e ek katman).
 *
 * Playgama Bridge gamemonetize.com'u desteklemez. Bu dosya, oyun GameMonetize uzerinde calisirken
 * playgama-bridge-unity.js icindeki reklam fonksiyonlarini GameMonetize SDK'sina yonlendirir.
 * Diger platformlarda (Yandex, CrazyGames, ...) hicbir sey yapmaz; ayni build hepsinde calisir.
 *
 * C# tarafi degismez: BridgePlatformService ayni window.showInterstitial / durum mesajlarini kullanir.
 *
 * GameMonetize yalnizca gecis (interstitial) reklam sunar; odullu reklam yoktur (desteklenmiyor olarak bildirilir).
 */
(function () {
    'use strict'

    // gamemonetize.com > oyununuz > "Game ID". Bos birakilirsa GameMonetize'ta reklam gosterilmez.
    var GAMEMONETIZE_GAME_ID = 'oebrmrqa1ikt01i97e97k9sn7jwf38w2'

    var SDK_URL = 'https://api.gamemonetize.com/sdk.js'
    var OPEN_TIMEOUT_MS = 6000     // SDK reklami bu surede baslatmazsa (reklam yok / engelli) 'failed' sayilir.
    var CLOSE_TIMEOUT_MS = 120000  // Reklam acildi ama hic kapanmazsa oyun kilitli kalmasin.

    var active = isGameMonetize()
    window.__gamemonetizeActive = active   // C# tarafi (GameMonetizeInfo) okur.
    var sdkRequested = false
    var sdkReady = false
    var state = ''
    var openTimer = null
    var closeTimer = null

    function param(name) {
        try { return new URL(window.location.href).searchParams.get(name) } catch (e) { return null }
    }

    function isGameMonetize() {
        var force = param('gamemonetize')
        if (force === '1') return true
        if (force === '0') return false
        if ((param('platform_id') || '').toLowerCase() === 'gamemonetize') return true

        var haystack = [window.location.hostname, document.referrer]
        try { haystack = haystack.concat(Array.prototype.slice.call(window.location.ancestorOrigins || [])) } catch (e) {}
        return haystack.join(' ').toLowerCase().indexOf('gamemonetize') !== -1
    }

    function setState(next) {
        state = next
        try { sendMessageToUnity('OnInterstitialStateChanged', next) } catch (e) { console.warn('[GameMonetize] state send failed', e) }
    }

    function clearTimers() {
        if (openTimer) { clearTimeout(openTimer); openTimer = null }
        if (closeTimer) { clearTimeout(closeTimer); closeTimer = null }
    }

    // SDK reklam gosterirken (bizim istegimizle ya da kendiliginden, ornegin acilis reklami) true olur.
    // C# tarafi (FocusPause) her karede okuyup oyunu ve sesi durdurur.
    window.__gamemonetizeAdPlaying = false
    var adFlagTimer = null

    function setAdPlaying(value) {
        window.__gamemonetizeAdPlaying = value
        if (adFlagTimer) { clearTimeout(adFlagTimer); adFlagTimer = null }
        if (value) adFlagTimer = setTimeout(function () { window.__gamemonetizeAdPlaying = false }, CLOSE_TIMEOUT_MS)
    }

    function onSdkEvent(event) {
        var name = event && event.name
        if (name === 'SDK_GAME_PAUSE') setAdPlaying(true)
        else if (name === 'SDK_GAME_START') setAdPlaying(false)
        if (name === 'SDK_READY') {
            sdkReady = true
        } else if (name === 'SDK_GAME_PAUSE') {
            // Reklam basliyor: oyun/ses durdurma C# tarafinda (InterstitialAds + FocusPause) yapiliyor.
            if (state !== 'loading') return
            if (openTimer) { clearTimeout(openTimer); openTimer = null }
            setState('opened')
            closeTimer = setTimeout(function () { clearTimers(); setState('closed') }, CLOSE_TIMEOUT_MS)
        } else if (name === 'SDK_GAME_START') {
            // Reklam bitti (ya da hic gosterilmedi).
            if (state !== 'loading' && state !== 'opened') return
            var wasOpened = state === 'opened'
            clearTimers()
            setState(wasOpened ? 'closed' : 'failed')
        }
    }

    function loadSdk() {
        if (sdkRequested || !active || !GAMEMONETIZE_GAME_ID) return
        sdkRequested = true
        window.SDK_OPTIONS = { gameId: GAMEMONETIZE_GAME_ID, onEvent: onSdkEvent }
        var script = document.createElement('script')
        script.id = 'gamemonetize-sdk'
        script.src = SDK_URL
        script.onerror = function () { console.warn('[GameMonetize] SDK could not be loaded (ad blocker / network).') }
        document.head.appendChild(script)
    }

    function isAdSupported() {
        return active && !!GAMEMONETIZE_GAME_ID
    }

    var SDK_WAIT_MS = 5000 // Oyun acilisinda SDK henuz hazir degilse bu sure kadar beklenir.

    function sdkUsable() {
        var sdk = window.sdk
        return sdkReady || !!(sdk && typeof sdk.showBanner === 'function')
    }

    function showInterstitial() {
        if (state === 'loading' || state === 'opened') return
        if (!sdkUsable()) {
            setState('loading')
            var waited = 0
            var poll = setInterval(function () {
                waited += 100
                if (sdkUsable()) {
                    clearInterval(poll)
                    state = ''
                    showInterstitial()
                } else if (waited >= SDK_WAIT_MS) {
                    clearInterval(poll)
                    setState('failed')
                }
            }, 100)
            return
        }
        var sdk = window.sdk
        setState('loading')
        openTimer = setTimeout(function () { clearTimers(); setState('failed') }, OPEN_TIMEOUT_MS)
        try {
            sdk.showBanner()
        } catch (e) {
            console.warn('[GameMonetize] showBanner failed', e)
            clearTimers()
            setState('failed')
        }
    }

    if (!active) return   // Baska platform: Bridge kendi reklamlariyla calisir.

    console.log('[GameMonetize] adapter active' + (GAMEMONETIZE_GAME_ID ? '' : ' (GAMEMONETIZE_GAME_ID is empty: ads disabled)'))
    loadSdk()

    var originals = {
        getInterstitialState: window.getInterstitialState,
        getIsInterstitialSupported: window.getIsInterstitialSupported,
        getIsRewardedSupported: window.getIsRewardedSupported,
        getIsBannerSupported: window.getIsBannerSupported,
        showInterstitial: window.showInterstitial,
        showRewarded: window.showRewarded
    }

    window.getInterstitialState = function () { return state }
    window.getIsInterstitialSupported = function () { return isAdSupported().toString() }
    window.getIsRewardedSupported = function () { return 'false' }
    window.getIsBannerSupported = function () { return 'false' }

    window.showInterstitial = function (placement) {
        if (!isAdSupported()) {
            try { sendMessageToUnity('OnInterstitialStateChanged', 'failed') } catch (e) {}
            return
        }
        showInterstitial()
    }

    window.showRewarded = function (placement) {
        // GameMonetize odullu reklam sunmaz.
        try { sendMessageToUnity('OnRewardedStateChanged', 'failed') } catch (e) {}
    }

    window.__gamemonetizeOriginals = originals
})()
