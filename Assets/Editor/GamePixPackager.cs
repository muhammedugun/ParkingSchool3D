using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

/// <summary>
/// GamePix'e yüklenecek temiz paketi hazırlar.
///
/// Akış:
///  1. Her zamanki gibi WebGL build al (Builds/ParkingSchool3D).
///  2. Menü: Parking School > Build > Prepare GamePix Package.
///
/// Ne yapar (kaynak build'e dokunmaz; kopya üzerinde çalışır):
///  - Builds/ParkingSchool3D_GamePix klasörünü oluşturur.
///  - index.html'e window.__GAMEPIX_BUILD bayrağını ekler: GamePix tespiti adres/referrer'a bağlı kalmaz, her zaman açık olur.
///  - GameMonetize adaptörünü (dosya, script etiketi ve oyun kimliği) pakete koymaz.
///  - playgama-bridge-unity.js içindeki Playgama CDN adresini yerel dosyayla değiştirir (GamePix'te zaten kullanılmaz).
///  - index.html kökte olacak şekilde Builds/ParkingSchool3D_GamePix.zip üretir.
///
/// Eski bir build'i paketlememek için build'in yeni tespit koduyla alınmış olması gerekir; değilse uyarır.
/// </summary>
public static class GamePixPackager
{
    private const string SourceFolder = "Builds/ParkingSchool3D";
    private const string TargetFolder = "Builds/ParkingSchool3D_GamePix";
    private const string ZipRelativePath = "Builds/ParkingSchool3D_GamePix.zip";

    private const string DetectMarker = "gamepix-detect-v3";
    private const string CdnBridgeUrl = "https://bridge.playgama.com/v2/stable/playgama-bridge.js";

    [MenuItem("Parking School/Build/Prepare GamePix Package")]
    public static void Prepare()
    {
        string root = Directory.GetParent(Application.dataPath).FullName;
        try
        {
            string report = Run(root);
            Debug.Log("[GamePixPackager] " + report);
            EditorUtility.DisplayDialog("GamePix paketi hazır", report, "Tamam");
            EditorUtility.RevealInFinder(Path.Combine(root, ZipRelativePath));
        }
        catch (Exception e)
        {
            Debug.LogError("[GamePixPackager] " + e.Message);
            EditorUtility.DisplayDialog("GamePix paketi hazırlanamadı", e.Message, "Tamam");
        }
    }

    // Unity framework dosyasinda GamePix'e uymayan harici/baska platform izleri kalmis mi? (GamePix Build Mode kapaliyken jslib'ler build'e girer.)
    private static void CheckFramework(StringBuilder problems, string dst)
    {
        string build = Path.Combine(dst, "Build");
        if (!Directory.Exists(build)) return;
        string[] needles = { "mc.yandex.ru", "gamemonetize", "bridge.playgama.com" };
        foreach (string f in Directory.GetFiles(build, "*.framework.js*"))
        {
            string text;
            if (f.EndsWith(".framework.js")) text = File.ReadAllText(f);
            else if (f.EndsWith(".gz"))
            {
                using (var fs = File.OpenRead(f))
                using (var gz = new GZipStream(fs, CompressionMode.Decompress))
                using (var sr = new StreamReader(gz)) text = sr.ReadToEnd();
            }
            else { problems.AppendLine("- " + Path.GetFileName(f) + " okunamadi (framework kontrolu atlandi)."); continue; }

            foreach (string needle in needles)
                if (text.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
                    problems.AppendLine("- " + Path.GetFileName(f) + " icinde '" + needle + "' var. 'Parking School > Build > GamePix Build Mode' acikken yeniden build al.");
        }
    }

    private static string Run(string root)
    {
        string src = Path.Combine(root, SourceFolder);
        string dst = Path.Combine(root, TargetFolder);
        string zip = Path.Combine(root, ZipRelativePath);

        string srcIndex = Path.Combine(src, "index.html");
        if (!File.Exists(srcIndex))
            throw new InvalidOperationException("Build bulunamadı: " + SourceFolder + "/index.html\nÖnce WebGL build al.");

        string srcHtml = File.ReadAllText(srcIndex);
        if (!srcHtml.Contains("gamepix-adapter.js"))
            throw new InvalidOperationException("Build'de gamepix-adapter.js yok. WebGL şablonu 'Bridge' seçili mi? Yeniden build al.");
        if (!srcHtml.Contains(DetectMarker))
            throw new InvalidOperationException("Bu build eski (yeni GamePix tespit kodu yok). WebGL build'i yeniden al, sonra bu menüyü çalıştır.");

        // 1) Temiz kopya (kök dizindeki eski .zip dosyaları alınmaz).
        if (Directory.Exists(dst)) Directory.Delete(dst, true);
        CopyDirectory(src, dst, true);

        // 2) index.html: GamePix bayrağı ekle, GameMonetize adaptörünü çıkar.
        string dstIndex = Path.Combine(dst, "index.html");
        string html = File.ReadAllText(dstIndex);

        int head = html.IndexOf("<head>", StringComparison.OrdinalIgnoreCase);
        if (head < 0) throw new InvalidOperationException("index.html içinde <head> bulunamadı.");
        html = html.Insert(head + "<head>".Length, "\n        <script>window.__GAMEPIX_BUILD = true</script>");

        html = Regex.Replace(html, @"[ \t]*<script[^>]*gamemonetize-adapter\.js[^>]*></script>[ \t]*\r?\n?", string.Empty, RegexOptions.IgnoreCase);
        File.WriteAllText(dstIndex, html, new UTF8Encoding(false));

        string gmAdapter = Path.Combine(dst, "gamemonetize-adapter.js");
        if (File.Exists(gmAdapter)) File.Delete(gmAdapter);

        // 2b) index.html: GamePix disi sitelerde calisan preconnect blogu (bridge.playgama.com) pakete girmesin.
        html = File.ReadAllText(dstIndex);
        html = Regex.Replace(html, @"\s*else\s*\{\s*var l = document\.createElement\('link'\)[\s\S]*?document\.head\.appendChild\(l\)\s*\}", string.Empty);
        File.WriteAllText(dstIndex, html, new UTF8Encoding(false));

        // 2c) playgama-bridge-config.json: harici $schema adresi pakete girmesin.
        string bridgeConfig = Path.Combine(dst, "playgama-bridge-config.json");
        if (File.Exists(bridgeConfig))
        {
            var kept = new System.Collections.Generic.List<string>();
            foreach (string line in File.ReadAllLines(bridgeConfig))
                if (line.IndexOf("$schema", StringComparison.Ordinal) < 0) kept.Add(line);
            File.WriteAllText(bridgeConfig, string.Join("\n", kept.ToArray()), new UTF8Encoding(false));
        }

        // 3) Bridge yükleyicisindeki CDN adresi: GamePix'te hiç çalışmaz, yine de pakette görünmesin.
        string bridgeUnity = Path.Combine(dst, "playgama-bridge-unity.js");
        if (File.Exists(bridgeUnity))
        {
            string js = File.ReadAllText(bridgeUnity);
            js = js.Replace(CdnBridgeUrl, "./playgama-bridge.js");
            File.WriteAllText(bridgeUnity, js, new UTF8Encoding(false));
        }

        // 4) Doğrulama.
        // 3b) StreamingAssets/PlaygamaBridge: yalniz PlaygamaBootstrap.jslib'in kullandigi ikinci Bridge kopyasi; GamePix paketinde gerekmez.
        string sa = Path.Combine(dst, "StreamingAssets", "PlaygamaBridge");
        if (Directory.Exists(sa)) Directory.Delete(sa, true);
        string saParent = Path.Combine(dst, "StreamingAssets");
        if (Directory.Exists(saParent) && Directory.GetFileSystemEntries(saParent).Length == 0) Directory.Delete(saParent);

        var problems = new StringBuilder();
        CheckFile(problems, dstIndex, "gamemonetize", "index.html");
        CheckFile(problems, Path.Combine(dst, "gamepix-adapter.js"), "gamemonetize", "gamepix-adapter.js");
        CheckFile(problems, bridgeUnity, "bridge.playgama.com", "playgama-bridge-unity.js");
        CheckFile(problems, dstIndex, "bridge.playgama.com", "index.html");
        CheckFramework(problems, dst);
        if (!html.Contains("__GAMEPIX_BUILD")) problems.AppendLine("- index.html'e GamePix bayrağı eklenemedi.");
        if (!html.Contains("gamepix-adapter.js")) problems.AppendLine("- index.html gamepix-adapter.js'i yüklemiyor.");

        // 5) Zip (index.html kökte, yollar '/' ile).
        if (File.Exists(zip)) File.Delete(zip);
        int count = 0;
        using (ZipArchive archive = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (string file in Directory.GetFiles(dst, "*", SearchOption.AllDirectories))
            {
                string entry = file.Substring(dst.Length).TrimStart('\\', '/').Replace('\\', '/');
                archive.CreateEntryFromFile(file, entry, System.IO.Compression.CompressionLevel.Optimal);
                count++;
            }
        }

        double zipMb = new FileInfo(zip).Length / 1048576.0;
        var sb = new StringBuilder();
        sb.AppendLine("Paket: " + ZipRelativePath);
        sb.AppendLine(count + " dosya, " + zipMb.ToString("F1") + " MB");
        sb.AppendLine("GamePix bayrağı eklendi, GameMonetize adaptörü ve Playgama CDN adresi çıkarıldı.");
        if (problems.Length > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Dikkat:");
            sb.Append(problems);
        }
        return sb.ToString().TrimEnd();
    }

    private static void CheckFile(StringBuilder problems, string path, string needle, string label)
    {
        if (!File.Exists(path)) return;
        if (File.ReadAllText(path).IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0)
            problems.AppendLine("- " + label + " içinde hâlâ '" + needle + "' geçiyor.");
    }

    private static void CopyDirectory(string from, string to, bool isRoot)
    {
        Directory.CreateDirectory(to);
        foreach (string file in Directory.GetFiles(from))
        {
            if (isRoot && file.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(file, Path.Combine(to, Path.GetFileName(file)), true);
        }
        foreach (string dir in Directory.GetDirectories(from))
            CopyDirectory(dir, Path.Combine(to, Path.GetFileName(dir)), false);
    }
}
