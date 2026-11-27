/*
 * GameMonetize platform adaptoru. Bu dosya YALNIZCA GameMonetize build'inin sablonunda (Assets/WebGLTemplates/GameMonetize) bulunur.
 * C# (WebPlatform.jslib) window.PlatformAdapter arayuzunu cagirir; sonuclar window.PlatformHost.send ile C#'a doner.
 * GameMonetize yalnizca gecis (interstitial) reklam sunar; odullu reklam yoktur.
 */
(function () {
    'use strict'

    // gamemonetize.com > oyununuz > "Game ID". Bos birakilirsa reklam gosterilmez.
    var GAMEMONETIZE_GAME_ID = 'oebrmrqa1ikt01i97e97k9sn7jwf38w2'

    var SDK_URL = 'https://api.gamemonetize.com/sdk.js'
    var OPEN_TIMEOUT_MS = 6000     // SDK reklami bu surede baslatmazsa (reklam yok / engelli) 'failed' sayilir.
    var CLOSE_TIMEOUT_MS = 120000  // Reklam acildi ama hic kapanmazsa oyun kilitli kalmasin.
    var SDK_WAIT_MS = 5000         // Oyun acilisinda SDK henuz hazir degilse bu sure kadar beklenir.

    var sdkRequested = false
    var sdkReady = false
    var state = ''
    var openTimer = null
    var closeTimer = null
    var adPlaying = false
    var adFlagTimer = null

    function send(name, value) {
        try { window.PlatformHost.send(name, value) } catch (e) { console.warn('[GameMonetize] message failed', name, e) }
    }

    function setState(next) {
        state = next
        send('OnInterstitialStateChanged', next)
    }

    function clearTimers() {
        if (openTimer) { clearTimeout(openTimer); openTimer = null }
        if (closeTimer) { clearTimeout(closeTimer); closeTimer = null }
    }

    // SDK reklam gosterirken (bizim istegimizle ya da kendiliginden, ornegin acilis reklami) true olur. C# her karede okur.
    function setAdPlaying(value) {
        adPlaying = value
        if (adFlagTimer) { clearTimeout(adFlagTimer); adFlagTimer = null }
        if (value) adFlagTimer = setTimeout(function () { adPlaying = false }, CLOSE_TIMEOUT_MS)
    }

    function onSdkEvent(event) {
        var name = event && event.name
        if (name === 'SDK_GAME_PAUSE') setAdPlaying(true)
        else if (name === 'SDK_GAME_START') setAdPlaying(false)

        if (name === 'SDK_READY') {
            sdkReady = true
        } else if (name === 'SDK_GAME_PAUSE') {
            if (state !== 'loading') return
            if (openTimer) { clearTimeout(openTimer); openTimer = null }
            setState('opened')
            closeTimer = setTimeout(function () { clearTimers(); setState('closed') }, CLOSE_TIMEOUT_MS)
        } else if (name === 'SDK_GAME_START') {
            if (state !== 'loading' && state !== 'opened') return
            var wasOpened = state === 'opened'
            clearTimers()
            setState(wasOpened ? 'closed' : 'failed')
        }
    }

    function loadSdk() {
        if (sdkRequested || !GAMEMONETIZE_GAME_ID) return
        sdkRequested = true
        window.SDK_OPTIONS = { gameId: GAMEMONETIZE_GAME_ID, onEvent: onSdkEvent }
        var script = document.createElement('script')
        script.id = 'gamemonetize-sdk'
        script.src = SDK_URL
        script.onerror = function () { console.warn('[GameMonetize] SDK could not be loaded (ad blocker / network).') }
        document.head.appendChild(script)
    }

    function sdkUsable() {
        var sdk = window.sdk
        return sdkReady || !!(sdk && typeof sdk.showBanner === 'function')
    }

    function showInterstitial() {
        if (!GAMEMONETIZE_GAME_ID) { send('OnInterstitialStateChanged', 'failed'); return }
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
        setState('loading')
        openTimer = setTimeout(function () { clearTimers(); setState('failed') }, OPEN_TIMEOUT_MS)
        try {
            window.sdk.showBanner()
        } catch (e) {
            console.warn('[GameMonetize] showBanner failed', e)
            clearTimers()
            setState('failed')
        }
    }

    window.PlatformAdapter = {
        name: 'gamemonetize',
        isInterstitialSupported: function () { return !!GAMEMONETIZE_GAME_ID },
        isRewardedSupported: function () { return false },
        showInterstitial: showInterstitial,
        showRewarded: function () { send('OnRewardedStateChanged', 'failed') },
        isAdPlaying: function () { return adPlaying },
        gameReady: function () {},
        gameplayStart: function () {},
        gameplayStop: function () {},
        report: function () {},
        language: function () { return navigator.language || 'en' }
    }

    console.log('[GameMonetize] adapter active' + (GAMEMONETIZE_GAME_ID ? '' : ' (GAMEMONETIZE_GAME_ID is empty: ads disabled)'))
    loadSdk()
})()
