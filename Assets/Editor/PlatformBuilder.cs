using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Site basina ayri WebGL build. Her site icin:
///  - Yalnizca o sitenin WebGL sablonu (Assets/WebGLTemplates/&lt;Site&gt;, icinde o sitenin platform-adapter.js'i) kullanilir,
///  - Yalnizca o sitenin PLATFORM_* tanimi derlemeye eklenir (PlatformService.cs, birden fazla / hic tanim olursa derlemeyi durdurur),
///  - Build bitince cikti taranir: baska sitenin SDK izi varsa uyarilir.
/// Cikti: Builds/&lt;Site&gt;_&lt;surum&gt;. Proje ayarlari (sablon) build sonrasi eski haline getirilir.
/// Yeni site eklemek icin: WebGLTemplates/&lt;Site&gt; klasoru (index.html + platform-adapter.js) olustur ve Sites listesine bir satir ekle.
/// </summary>
public static class PlatformBuilder
{
    private sealed class Site
    {
        public string Menu;
        public string Template;      // Assets/WebGLTemplates altindaki klasor adi
        public string Define;        // PLATFORM_*
        public string FolderPrefix;  // Builds/<FolderPrefix>_<surum>
        public string[] ForeignMarkers; // Bu sitenin build'inde bulunmamasi gereken baska site izleri
    }

    private static readonly Site GameMonetize = new Site
    {
        Menu = "GameMonetize", Template = "GameMonetize", Define = "PLATFORM_GAMEMONETIZE", FolderPrefix = "GameMonetize",
        ForeignMarkers = new[] { "gamepix", "playgama", "mc.yandex.ru" }
    };

    private static readonly Site GamePix = new Site
    {
        Menu = "GamePix", Template = "GamePix", Define = "PLATFORM_GAMEPIX", FolderPrefix = "GamePix",
        ForeignMarkers = new[] { "gamemonetize", "playgama", "mc.yandex.ru" }
    };

    private static readonly string[] AllDefines = { "PLATFORM_GAMEMONETIZE", "PLATFORM_GAMEPIX" };

    [MenuItem("Parking School/Build/GameMonetize")]
    public static void BuildGameMonetize() { Build(GameMonetize); }

    [MenuItem("Parking School/Build/GamePix")]
    public static void BuildGamePix() { Build(GamePix); }

    private static void Build(Site site)
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        string templateDir = Path.Combine(Application.dataPath, "WebGLTemplates", site.Template);
        if (!File.Exists(Path.Combine(templateDir, "index.html")) || !File.Exists(Path.Combine(templateDir, "platform-adapter.js")))
        {
            Fail(site, "Assets/WebGLTemplates/" + site.Template + " icinde index.html ve platform-adapter.js olmali.");
            return;
        }

        var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        if (scenes.Length == 0) { Fail(site, "Build Settings'te etkin sahne yok."); return; }

        string outDir = Path.Combine(root, "Builds", site.FolderPrefix + "_" + PlayerSettings.bundleVersion);
        if (Directory.Exists(outDir) && !EditorUtility.DisplayDialog(site.Menu + " build", outDir + "\nzaten var, uzerine yazilsin mi?", "Evet", "Iptal")) return;
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);

        string oldTemplate = PlayerSettings.WebGL.template;
        try
        {
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.WebGL &&
                !EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.WebGL, BuildTarget.WebGL))
            { Fail(site, "WebGL platformuna gecilemedi."); return; }

            PlayerSettings.WebGL.template = "PROJECT:" + site.Template;

            var options = new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None,
                extraScriptingDefines = new[] { site.Define }
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded) { Fail(site, "Build basarisiz: " + report.summary.result); return; }

            string leaks = FindForeignMarkers(outDir, site);
            string msg = site.Menu + " build hazir:\n" + outDir + (leaks.Length > 0 ? "\n\nUYARI - baska site izi bulundu:\n" + leaks : "\n\nBaska site SDK izi yok.");
            Debug.Log("[PlatformBuilder] " + msg);
            EditorUtility.DisplayDialog(site.Menu + " build", msg, "Tamam");
            EditorUtility.RevealInFinder(outDir);
        }
        finally
        {
            PlayerSettings.WebGL.template = oldTemplate;
        }
    }

    // Cikti klasorundeki metin dosyalarinda (html, js, framework) baska sitelerin izini arar.
    private static string FindForeignMarkers(string dir, Site site)
    {
        var sb = new System.Text.StringBuilder();
        foreach (string f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
        {
            string ext = Path.GetExtension(f).ToLowerInvariant();
            string text = null;
            try
            {
                if (ext == ".html" || ext == ".js" || ext == ".json") text = File.ReadAllText(f);
                else if (ext == ".gz" && f.Contains(".framework.js"))
                {
                    using (var fs = File.OpenRead(f))
                    using (var gz = new System.IO.Compression.GZipStream(fs, System.IO.Compression.CompressionMode.Decompress))
                    using (var sr = new StreamReader(gz)) text = sr.ReadToEnd();
                }
            }
            catch (Exception) { }
            if (text == null) continue;
            foreach (string m in site.ForeignMarkers)
                if (text.IndexOf(m, StringComparison.OrdinalIgnoreCase) >= 0)
                    sb.AppendLine("- " + Path.GetFileName(f) + ": '" + m + "'");
        }
        return sb.ToString();
    }

    private static void Fail(Site site, string message)
    {
        Debug.LogError("[PlatformBuilder] " + message);
        EditorUtility.DisplayDialog(site.Menu + " build", message, "Tamam");
    }
}
