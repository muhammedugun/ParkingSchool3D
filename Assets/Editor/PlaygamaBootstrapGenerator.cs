using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// CrazyGames (and any other host that loads the build with its own HTML page) ignores the
/// custom WebGL template, so playgama-bridge-unity.js never runs and every window.* helper
/// the Playgama Bridge plugin calls is missing.
///
/// This generator builds Assets/Plugins/WebGL/PlaygamaBootstrap.jslib from the template files.
/// The jslib ends up inside the build's framework.js, which every host loads, and it:
///   1. loads the Bridge SDK from StreamingAssets/PlaygamaBridge/playgama-bridge.js
///      (copied there by this generator; falls back to ./StreamingAssets/... and the Playgama CDN),
///   2. defines all window.* helpers copied from playgama-bridge-unity.js,
///   3. initializes the Bridge with the embedded config and holds Unity's startup until it is
///      ready (10 s timeout).
/// When the template itself already did the bootstrap (Yandex etc.) the jslib code does nothing.
///
/// NOTE: the SDK must NOT be inlined into the jslib. Emscripten's JS optimizer (acorn) cannot parse
/// the private class fields used by the SDK and the build fails with "SyntaxError: Unexpected token".
///
/// It regenerates automatically before every WebGL build. Menu: Tools > Playgama > Generate CrazyGames Bootstrap.
/// </summary>
public class PlaygamaBootstrapGenerator : IPreprocessBuildWithReport
{
    private const string TemplateDir = "Assets/WebGLTemplates/Bridge";
    private const string OutputPath = "Assets/Plugins/WebGL/PlaygamaBootstrap.jslib";
    private const string SdkStreamingRelativePath = "PlaygamaBridge/playgama-bridge.js";
    private const string SdkStreamingPath = "Assets/StreamingAssets/" + SdkStreamingRelativePath;

    public int callbackOrder { get { return -1000; } }

    public void OnPreprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL) { return; }

        try
        {
            Generate(false);
        }
        catch (Exception e)
        {
            throw new BuildFailedException("PlaygamaBootstrap generation failed: " + e.Message);
        }
    }

    [MenuItem("Tools/Playgama/Generate CrazyGames Bootstrap")]
    public static void GenerateFromMenu()
    {
        try
        {
            Generate(true);
        }
        catch (Exception e)
        {
            Debug.LogError("[PlaygamaBootstrap] " + e.Message);
        }
    }

    public static void Generate(bool log)
    {
        string unityJsPath = TemplateDir + "/playgama-bridge-unity.js";
        string sdkPath = TemplateDir + "/playgama-bridge.js";
        string configPath = TemplateDir + "/playgama-bridge-config.json";

        foreach (var p in new[] { unityJsPath, sdkPath, configPath })
        {
            if (!File.Exists(p)) { throw new FileNotFoundException("Template file not found: " + p); }
        }

        string[] lines = File.ReadAllText(unityJsPath).Replace("\r\n", "\n").Split('\n');
        string sdk = File.ReadAllText(sdkPath).Replace("\r\n", "\n").TrimStart('\uFEFF');
        string config = File.ReadAllText(configPath).Replace("\r\n", "\n").Trim().TrimStart('\uFEFF');

        // Everything from "// platform" on is the window.* helper section of the template.
        int tailStart = FindLine(lines, l => l.TrimStart().StartsWith("// platform"), 0);
        if (tailStart < 0) { throw new Exception("Could not find the '// platform' marker in playgama-bridge-unity.js"); }

        // Event subscriptions that the template runs right after bridge.initialize().
        int subMarker = FindLine(lines, l => l.Contains("bridge.setGameLoadingProgress(0)"), 0);
        int subEnd = FindLine(lines, l => l.Contains("let unityLoader"), Math.Max(subMarker, 0));
        if (subMarker < 0 || subEnd < 0 || subEnd <= subMarker)
        {
            throw new Exception("Could not locate the event subscription block in playgama-bridge-unity.js");
        }

        var subscribe = new StringBuilder();
        for (int i = subMarker + 1; i < subEnd; i++) { subscribe.Append(lines[i]).Append('\n'); }

        var storageConsts = new StringBuilder();
        for (int i = 0; i < tailStart; i++)
        {
            if (lines[i].StartsWith("const STORAGE_")) { storageConsts.Append(lines[i]).Append('\n'); }
        }
        if (storageConsts.Length == 0) { throw new Exception("Could not find the STORAGE_* constants in playgama-bridge-unity.js"); }

        string tail = string.Join("\n", lines, tailStart, lines.Length - tailStart);

        if (tail.Contains("{{{") || tail.Contains("\n#if"))
        {
            throw new Exception("The helper section of playgama-bridge-unity.js contains template macros; the generator needs an update.");
        }
        if (config.Contains("{{{"))
        {
            throw new Exception("Bridge config contains '{{{', which Emscripten would treat as a macro.");
        }

        // The SDK travels as a plain file in StreamingAssets (it is copied into the build untouched).
        CopyIfChanged(sdk, SdkStreamingPath);

        string version = (PlayerSettings.bundleVersion ?? "").Replace("\\", "\\\\").Replace("'", "\\'");

        var js = new StringBuilder();
        js.Append(PreludeStart);
        js.Append(storageConsts);
        js.Append(PreludeMessaging);
        js.Append(tail).Append("\n;\n");
        js.Append(InitBlock
            .Replace("__SDK_PATH__", SdkStreamingRelativePath)
            .Replace("__VERSION__", version)
            .Replace("__CONFIG__", config)
            .Replace("__SUBSCRIBE__", subscribe.ToString()));
        js.Append(Footer);

        var lib = new StringBuilder();
        lib.Append("// AUTO-GENERATED by Assets/Editor/PlaygamaBootstrapGenerator.cs - do not edit by hand.\n");
        lib.Append("// Source: ").Append(TemplateDir).Append("/playgama-bridge-unity.js, playgama-bridge-config.json\n");
        lib.Append("mergeInto(LibraryManager.library, {\n");
        lib.Append("    $PlaygamaBootstrapCore: function() {},\n");
        lib.Append("    $PlaygamaBootstrapCore__postset: ").Append(ToJsString(js.ToString())).Append(",\n");
        lib.Append("    PlaygamaBootstrapUnityReady__deps: ['$PlaygamaBootstrapCore'],\n");
        lib.Append("    PlaygamaBootstrapUnityReady: function() {\n");
        lib.Append("        if (typeof window.__playgamaBootstrapUnityReady === 'function') {\n");
        lib.Append("            window.__playgamaBootstrapUnityReady();\n");
        lib.Append("        }\n");
        lib.Append("    }\n");
        lib.Append("});\n");

        string output = lib.ToString();
        if (output.Contains("{{{")) { throw new Exception("Generated jslib contains '{{{'."); }

        if (CopyIfChanged(output, OutputPath) && log)
        {
            Debug.Log("[PlaygamaBootstrap] Generated " + OutputPath + " (" + (output.Length / 1024) + " KB)");
        }
        else if (log)
        {
            Debug.Log("[PlaygamaBootstrap] Already up to date: " + OutputPath);
        }
    }

    // Writes the file only when its content differs. Returns true when the file was written.
    private static bool CopyIfChanged(string content, string path)
    {
        string existing = File.Exists(path) ? File.ReadAllText(path) : null;
        if (existing == content) { return false; }

        Directory.CreateDirectory(Path.GetDirectoryName(path));
        File.WriteAllText(path, content, new UTF8Encoding(false));
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        return true;
    }

    private static int FindLine(string[] lines, Func<string, bool> predicate, int from)
    {
        for (int i = from; i < lines.Length; i++)
        {
            if (predicate(lines[i])) { return i; }
        }
        return -1;
    }

    private static string ToJsString(string value)
    {
        var sb = new StringBuilder(value.Length + value.Length / 8 + 2);
        sb.Append('"');
        foreach (char c in value)
        {
            switch (c)
            {
                case '\\': sb.Append("\\\\"); break;
                case '"': sb.Append("\\\""); break;
                case '\n': sb.Append("\\n"); break;
                case '\r': break;
                case '\t': sb.Append("\\t"); break;
                default:
                    if (c < 32 || c > 126) { sb.Append("\\u").Append(((int)c).ToString("x4")); }
                    else { sb.Append(c); }
                    break;
            }
        }
        sb.Append('"');
        return sb.ToString();
    }

    // ---------------------------------------------------------------- JS building blocks (single quotes only)

    private const string PreludeStart = @"(function () {
try {
if (typeof window === 'undefined') { return; }
if (window.__playgamaBootstrapActive) { return; }
// The WebGL template already ran the bootstrap (e.g. Yandex Games): nothing to do.
if (window.bridge && typeof window.getPlatformId === 'function') { return; }
window.__playgamaBootstrapActive = true;
";

    private const string PreludeMessaging = @"
var unityReady = false;
var pendingMessages = [];

function sendMessageToUnity(name, value) {
    if (unityReady) {
        try {
            Module.SendMessage('PlaygamaBridge', name, value);
        } catch (e) {
            console.error('[PlaygamaBootstrap] SendMessage failed', e);
        }
    } else {
        pendingMessages.push({ name: name, value: value });
    }
}

window.__playgamaBootstrapUnityReady = function () {
    unityReady = true;
    while (pendingMessages.length > 0) {
        var m = pendingMessages.shift();
        sendMessageToUnity(m.name, m.value);
    }
};
";

    private const string InitBlock = @"
var BRIDGE_CONFIG = __CONFIG__;

function loadScript(src) {
    return new Promise(function (resolve, reject) {
        var s = document.createElement('script');
        s.src = src;
        s.async = true;
        s.onload = function () { resolve(); };
        s.onerror = function () {
            if (s.parentNode) { s.parentNode.removeChild(s); }
            reject(new Error('Failed to load ' + src));
        };
        document.head.appendChild(s);
    });
}

// Tries the build's own StreamingAssets first (works on any host), then a relative path, then the CDN.
function loadBridgeSdk() {
    var candidates = [];
    if (Module.streamingAssetsUrl) {
        candidates.push(String(Module.streamingAssetsUrl).replace(/\/+$/, '') + '/__SDK_PATH__');
    }
    candidates.push('./StreamingAssets/__SDK_PATH__');
    candidates.push('https://bridge.playgama.com/v2/stable/playgama-bridge.js');

    var chain = Promise.reject(new Error('start'));
    candidates.forEach(function (src) {
        chain = chain.catch(function () {
            console.log('[PlaygamaBootstrap] Loading Bridge SDK from ' + src);
            return loadScript(src);
        });
    });

    return chain.then(function () {
        if (!window.bridge) { throw new Error('Bridge SDK loaded but window.bridge is missing'); }
    });
}

function initializeBridge() {
    bridge.engine = 'unity';
    bridge.gameVersion = '__VERSION__';
    return bridge.initialize(BRIDGE_CONFIG).then(function () {
__SUBSCRIBE__
    });
}

var bridgePromise = null;

function startBridge() {
    if (bridgePromise === null) {
        bridgePromise = loadBridgeSdk().then(initializeBridge).catch(function (error) {
            console.error('[PlaygamaBootstrap] Bridge initialization failed', error);
        });
    }
    return bridgePromise;
}

var depAdded = false;
var depReleased = false;

function releaseDependency() {
    if (depReleased || !depAdded) { return; }
    depReleased = true;
    if (typeof removeRunDependency === 'function') { removeRunDependency('playgama-bridge'); }
    else if (Module['removeRunDependency']) { Module['removeRunDependency']('playgama-bridge'); }
}

function holdUnityStartup() {
    if (typeof addRunDependency === 'function') { addRunDependency('playgama-bridge'); }
    else if (Module['addRunDependency']) { Module['addRunDependency']('playgama-bridge'); }
    else { console.warn('[PlaygamaBootstrap] addRunDependency is not available, Unity will not wait for the Bridge'); startBridge(); return; }
    depAdded = true;
    var timer = setTimeout(function () {
        console.warn('[PlaygamaBootstrap] Bridge did not initialize within 10 seconds, starting Unity anyway');
        releaseDependency();
    }, 10000);
    startBridge().then(function () {
        clearTimeout(timer);
        releaseDependency();
    });
}

if (!Module['preRun']) { Module['preRun'] = []; }
else if (typeof Module['preRun'] === 'function') { Module['preRun'] = [Module['preRun']]; }
Module['preRun'].push(holdUnityStartup);
";

    private const string Footer = @"
} catch (e) {
    console.error('[PlaygamaBootstrap] Bootstrap failed', e);
}
})();
";
}
