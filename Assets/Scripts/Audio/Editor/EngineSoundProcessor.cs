#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// ElevenLabs ile üretilen ham motor seslerini oyuna hazırlar (Yapılacaklar 7.2).
///
/// Menü: Parking School > Audio > Process ElevenLabs Engine Sounds
///
/// Kaynak: Assets/ThirdParty/ElevenLabs/Engine  (ham dosyalara dokunulmaz)
///   Pixi_Loop, Sedra_Loop, Terra_Loop, Vanto_Loop, Flash_Loop, Engine_Stop (Engine_Start oyunda kullanılmaz, işlenmez)
/// Çıktı:  Assets/Audio/Engine
///   Engine_[Araç]_Loop.wav (5 adet), Engine_Stop.wav (tüm araçlar ortak kullanır)
///
/// Yapılanlar:
///  - Mono'ya çevirir (kaynaklar zaten neredeyse mono), 35 Hz altını (DC ve duyulmayan titreşim) keser.
///  - Döngülerin başındaki ve sonundaki ses kısılmasını (fade) kırpar; başı ile sonunu en iyi eşleşen noktada
///    çapraz geçişle birleştirir. Böylece dosya kendiliğinden dikişsiz döner (CarData.engineLoopCrossfade = 0).
///  - Beş döngüyü A-ağırlıklı (kulağın duyduğu) ses düzeyine göre eşitler. Çok bas ağırlıklı kayıtlarda, yani küçük
///    hoparlörde duyulmayacak olanlarda, bas harmoniklerinden türetilen hafif bir "sıcaklık" katmanı eklenir.
///    Miktarı araç başına otomatik seçilir ve raporda yazılır; 0 ise hiç eklenmemiştir.
///  - Kapatma sesinin sessiz kuyruğunu temizler, düzeylerini döngüyle uyumlu yapar.
///  - Hepsini CarData asset'lerine bağlar, pitch ve ses aralıklarını yazar.
/// </summary>
public static class EngineSoundProcessor
{
    private const int Sr = 44100;
    private const string SourceFolder = "Assets/ThirdParty/ElevenLabs/Engine";
    private const string OutputFolder = "Assets/Audio/Engine";
    private const string CarDataFolder = "Assets/ScriptableObjects/Cars";

    // Döngü ayarları
    private const float TrimSeconds = 0.30f;       // Baştan ve sondan kırpılan fade bölgesi
    private const float CrossfadeSeconds = 0.35f;  // Birleştirme çapraz geçişi
    private const float SearchSeconds = 0.15f;     // Birleştirme noktası arama aralığı
    private const float HighpassHz = 35f;

    // Başlatma/kapatma sesinin, rölantideki döngüye göre düzeyi (rölanti ses seviyesi x yük çarpanı ~ 0.36).
    private const float HandoffGain = 0.36f;

    private const float LoopFadeInDelay = 0f; // Başlatma sesi yok: motor döngüsü hemen girer.
    private const float LoopFadeInSeconds = 0.45f;

    private class CarTune
    {
        public string car;
        public float idlePitch, maxPitch;
        public float idleVolume, maxVolume;
    }

    // Kaynak sesler rölantide kaydedildi (çok alçak). Eski değerler (ör. Vanto 0.75) bunları duyulmayacak kadar
    // alçaltırdı; rölanti pitch'i 1.0'a yakın, azami pitch Flash'ta yumuşatıldı (tizlik şikayeti).
    private static readonly CarTune[] Tunes =
    {
        new CarTune { car = "Pixi",  idlePitch = 1.00f, maxPitch = 1.90f, idleVolume = 0.40f, maxVolume = 0.70f },
        new CarTune { car = "Sedra", idlePitch = 0.95f, maxPitch = 1.80f, idleVolume = 0.40f, maxVolume = 0.75f },
        new CarTune { car = "Terra", idlePitch = 0.95f, maxPitch = 1.55f, idleVolume = 0.45f, maxVolume = 0.80f },
        new CarTune { car = "Vanto", idlePitch = 1.00f, maxPitch = 1.50f, idleVolume = 0.45f, maxVolume = 0.80f },
        new CarTune { car = "Flash", idlePitch = 1.00f, maxPitch = 1.90f, idleVolume = 0.40f, maxVolume = 0.75f },
    };

    private static readonly float[] ExciterSteps = { 0f, 0.4f, 0.8f, 1.2f, 1.6f, 2.2f };

    [MenuItem("Parking School/Audio/Process ElevenLabs Engine Sounds")]
    private static void Menu()
    {
        Debug.Log(Process());
    }

    public static string Process()
    {
        var report = new StringBuilder();
        string root = Directory.GetParent(Application.dataPath).FullName;
        Directory.CreateDirectory(Path.Combine(root, OutputFolder));

        // ---------------------------------------------------------- 1) döngüleri hazırla
        var loops = new Dictionary<string, float[]>();
        var loopInfo = new Dictionary<string, string>();
        var baseLevel = new List<float>();

        foreach (CarTune t in Tunes)
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SourceFolder + "/" + t.car + "_Loop.wav");
            if (clip == null) { report.AppendLine(t.car + ": kaynak bulunamadı, atlandı."); continue; }

            float[] mono = ToMono(clip);
            mono = HighPass(mono, HighpassHz, false);

            float corr, shift;
            float[] loop = MakeLoop(mono, TrimSeconds, CrossfadeSeconds, SearchSeconds, out corr, out shift);
            loops[t.car] = loop;
            loopInfo[t.car] = "kırpma " + TrimSeconds.ToString("F2") + "sn, birleştirme benzerliği " + corr.ToString("F2")
                              + ", kaydırma " + shift.ToString("F3") + "sn, uzunluk " + (loop.Length / (float)Sr).ToString("F2") + "sn";

            // Tepe 0.9'a getirilseydi A-ağırlıklı düzey ne olurdu? (ortak hedefi belirlemek için)
            baseLevel.Add(AWeightedDb(loop, 0, loop.Length) + 20f * Mathf.Log10(0.9f / Peak(loop)));
        }

        if (loops.Count == 0) return report.ToString() + "Hiç döngü bulunamadı.";

        baseLevel.Sort();
        float target = baseLevel[baseLevel.Count / 2]; // medyan: ne çok zorlanan ne de çok boşta kalan bir düzey
        report.AppendLine("Ortak hedef düzey (A-ağırlıklı, göreli dB): " + target.ToString("F1"));

        // ---------------------------------------------------------- 2) düzey eşitle, yaz
        foreach (CarTune t in Tunes)
        {
            if (!loops.ContainsKey(t.car)) continue;
            float[] loop = loops[t.car];

            float excite, gainDb, peakAfter;
            float levelBefore = AWeightedDb(loop, 0, loop.Length);
            float[] outLoop = LevelWithExciter(loop, 0, loop.Length, target, true, out excite, out gainDb, out peakAfter);

            WriteWav(Path.Combine(root, LoopPath(t.car)), outLoop);

            double step = 0;
            for (int i = 1; i < outLoop.Length; i++) step += Mathf.Abs(outLoop[i] - outLoop[i - 1]);
            report.AppendLine(t.car + " döngü: " + loopInfo[t.car]);
            report.AppendLine("      düzey " + levelBefore.ToString("F1") + " -> " + AWeightedDb(outLoop, 0, outLoop.Length).ToString("F1")
                              + " | kazanç " + gainDb.ToString("+0.0;-0.0") + " dB | sıcaklık katmanı " + excite.ToString("F1")
                              + " | tepe " + Peak(outLoop).ToString("F2") + " rms " + Rms(outLoop, 0, outLoop.Length).ToString("F3")
                              + " | dikiş " + Mathf.Abs(outLoop[outLoop.Length - 1] - outLoop[0]).ToString("F4")
                              + " (ort. adım " + (step / (outLoop.Length - 1)).ToString("F4") + ")");
            report.AppendLine("      bantlar: " + Bands(outLoop));
        }

        float handoffDb = 20f * Mathf.Log10(HandoffGain);

        // Kapatma
        {
            AudioClip clip = AssetDatabase.LoadAssetAtPath<AudioClip>(SourceFolder + "/Engine_Stop.wav");
            if (clip != null)
            {
                float[] x = HighPass(ToMono(clip), HighpassHz, false);

                // Motor söndükten sonraki sessiz kuyruğu at.
                int end = x.Length;
                int win = Sr / 20;
                for (int s = x.Length - win; s > 0; s -= win)
                {
                    if (Rms(x, s, s + win) > 0.03f) { end = Mathf.Min(x.Length, s + win + (int)(0.15f * Sr)); break; }
                }
                var trimmed = new float[end];
                System.Array.Copy(x, trimmed, end);

                float excite, gainDb, peakAfter;
                float[] y = LevelWithExciter(trimmed, 0, Mathf.Min(trimmed.Length, (int)(0.5f * Sr)), target + handoffDb, false, out excite, out gainDb, out peakAfter);
                FadeIn(y, 0.003f);
                FadeOut(y, 0.20f);
                WriteWav(Path.Combine(root, OutputFolder + "/Engine_Stop.wav"), y);
                report.AppendLine("Engine_Stop: " + (y.Length / (float)Sr).ToString("F2") + "sn (ham " + (x.Length / (float)Sr).ToString("F2")
                                  + "sn) | kazanç " + gainDb.ToString("+0.0;-0.0") + " dB | sıcaklık " + excite.ToString("F1")
                                  + " | tepe " + Peak(y).ToString("F2") + " | bantlar: " + Bands(y));
            }
        }

        // ---------------------------------------------------------- 3) içe aktar ve bağla
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (CarTune t in Tunes) ConfigureImporter(LoopPath(t.car), true);
        ConfigureImporter(OutputFolder + "/Engine_Stop.wav", false);
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        AudioClip stopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(OutputFolder + "/Engine_Stop.wav");

        foreach (CarTune t in Tunes)
        {
            CarData data = AssetDatabase.LoadAssetAtPath<CarData>(CarDataFolder + "/CarData_" + t.car + ".asset");
            AudioClip loopClip = AssetDatabase.LoadAssetAtPath<AudioClip>(LoopPath(t.car));
            if (data == null || loopClip == null) { report.AppendLine(t.car + ": CarData veya klip eksik, bağlanmadı."); continue; }

            var so = new SerializedObject(data);
            so.FindProperty("engineLoop").objectReferenceValue = loopClip;
            so.FindProperty("engineStartClip").objectReferenceValue = null; // Başlatma sesi oyunda kullanılmıyor.
            so.FindProperty("engineStopClip").objectReferenceValue = stopClip;
            so.FindProperty("engineLoopCrossfade").floatValue = 0f;
            so.FindProperty("engineIdlePitch").floatValue = t.idlePitch;
            so.FindProperty("engineMaxPitch").floatValue = t.maxPitch;
            so.FindProperty("engineIdleVolume").floatValue = t.idleVolume;
            so.FindProperty("engineMaxVolume").floatValue = t.maxVolume;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(data);

            report.AppendLine(t.car + " CarData: pitch " + t.idlePitch.ToString("F2") + "-" + t.maxPitch.ToString("F2")
                              + ", ses " + t.idleVolume.ToString("F2") + "-" + t.maxVolume.ToString("F2") + ", loop=" + loopClip.name);
        }

        // Motor tutuşma anına göre döngünün giriş zamanı (tüm araç prefab'ları).
        string[] prefabs =
        {
            "Assets/Prefabs/Cars/Car_Pixi.prefab", "Assets/Prefabs/Cars/Car_Sedra.prefab", "Assets/Prefabs/Cars/Car_Terra.prefab",
            "Assets/Prefabs/Cars/Future/Car_Vanto.prefab", "Assets/Prefabs/Cars/Future/Car_Flash.prefab"
        };
        foreach (string p in prefabs)
        {
            GameObject go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            CarEngineAudio comp = go != null ? go.GetComponent<CarEngineAudio>() : null;
            if (comp == null) { report.AppendLine(p + ": CarEngineAudio bulunamadı."); continue; }

            var so = new SerializedObject(comp);
            so.FindProperty("loopFadeInDelay").floatValue = LoopFadeInDelay;
            so.FindProperty("loopFadeInSeconds").floatValue = LoopFadeInSeconds;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(comp);
        }

        AssetDatabase.SaveAssets();
        return report.ToString();
    }

    private static string LoopPath(string car)
    {
        return OutputFolder + "/Engine_" + car + "_Loop.wav";
    }

    // ------------------------------------------------------------------ DÖNGÜ

    private static float[] MakeLoop(float[] x, float trimSec, float xfadeSec, float searchSec, out float corr, out float shiftSec)
    {
        int trim = Mathf.RoundToInt(trimSec * Sr);
        int L = Mathf.RoundToInt(xfadeSec * Sr);
        int S = Mathf.RoundToInt(searchSec * Sr);
        int M = x.Length - 2 * trim;

        var s = new float[M];
        System.Array.Copy(x, trim, s, 0, M);

        double hh = 0;
        for (int i = 0; i < L; i++) hh += s[i] * s[i];

        int bestD = 0;
        double bestC = -2.0;
        for (int d = 0; d <= S; d++)
        {
            int t0 = M - d - L;
            if (t0 < L) break;
            double ht = 0, tt = 0;
            for (int i = 0; i < L; i++)
            {
                float tv = s[t0 + i];
                ht += s[i] * tv;
                tt += tv * tv;
            }
            double c = ht / System.Math.Sqrt(hh * tt + 1e-18);
            if (c > bestC) { bestC = c; bestD = d; }
        }

        corr = (float)bestC;
        shiftSec = bestD / (float)Sr;

        int M2 = M - bestD;
        int outLen = M2 - L;
        var o = new float[outLen];

        // Birbirine çok benzeyen (aynı fazdaki) kısımlar doğrusal, benzemeyenler eşit güçte karıştırılır.
        bool linear = bestC >= 0.7;
        for (int n = 0; n < outLen; n++)
        {
            if (n < L)
            {
                float u = (float)n / L;
                float gIn = linear ? u : Mathf.Sin(0.5f * Mathf.PI * u);
                float gOut = linear ? 1f - u : Mathf.Cos(0.5f * Mathf.PI * u);
                o[n] = s[n] * gIn + s[M2 - L + n] * gOut;
            }
            else
            {
                o[n] = s[n];
            }
        }
        return o;
    }

    // ------------------------------------------------------------------ DÜZEY + SICAKLIK KATMANI

    /// <summary>
    /// Segment [a,b) A-ağırlıklı düzeyi hedefe eşit olacak kazancı bulur. Bu kazanç tepeleri çok aşıyorsa (kayıt çok bas
    /// ağırlıklıysa) bas harmoniklerinden türetilen sıcaklık katmanı kademe kademe artırılır.
    /// </summary>
    private static float[] LevelWithExciter(float[] x, int a, int b, float targetDb, bool circular,
                                            out float exciteUsed, out float gainDb, out float peakAfter)
    {
        float[] best = null;
        float bestGain = 1f;
        exciteUsed = 0f;

        foreach (float amount in ExciterSteps)
        {
            float[] y = Excite(x, amount, circular);
            float level = AWeightedDb(y, a, b);
            float gain = Mathf.Pow(10f, (targetDb - level) / 20f);
            float peak = Peak(y) * gain;

            best = y;
            bestGain = gain;
            exciteUsed = amount;
            peakAfter = peak;
            if (peak <= 1.3f) break;
        }

        var o = new float[best.Length];
        float peakOut = 0f;
        for (int i = 0; i < o.Length; i++)
        {
            float v = best[i] * bestGain;
            o[i] = 0.95f * (float)System.Math.Tanh(v / 0.95f); // yumuşak sınırlayıcı
            peakOut = Mathf.Max(peakOut, Mathf.Abs(o[i]));
        }

        gainDb = 20f * Mathf.Log10(bestGain);
        peakAfter = peakOut;
        return o;
    }

    private static float[] Excite(float[] x, float amount, bool circular)
    {
        if (amount <= 0f) return (float[])x.Clone();

        float[] bass = LowPass(x, 250f, circular);
        float rb = Rms(bass, 0, bass.Length);
        if (rb < 1e-7f) return (float[])x.Clone();

        var h = new float[x.Length];
        for (int i = 0; i < h.Length; i++)
        {
            float u = bass[i] / rb;
            h[i] = (float)System.Math.Tanh(3.0 * u) + 0.5f * (u * u - 1f); // tek ve çift harmonikler
        }

        h = HighPass(h, 110f, circular);
        h = LowPass(h, 2000f, circular);
        float rh = Rms(h, 0, h.Length);
        if (rh < 1e-7f) return (float[])x.Clone();

        float k = amount * rb / rh;
        var y = new float[x.Length];
        for (int i = 0; i < y.Length; i++) y[i] = x[i] + k * h[i];
        return y;
    }

    // ------------------------------------------------------------------ FİLTRELER

    private static float[] HighPass(float[] x, float hz, bool circular)
    {
        float[] y = HighPass1(x, hz, circular);
        return HighPass1(y, hz, circular); // art arda iki kez: 12 dB/okt
    }

    private static float[] HighPass1(float[] x, float hz, bool circular)
    {
        float rc = 1f / (2f * Mathf.PI * hz);
        float a = rc / (rc + 1f / Sr);
        var y = new float[x.Length];
        float prevX = circular ? x[x.Length - 1] : x[0];
        float prevY = 0f;
        int passes = circular ? 2 : 1;
        for (int p = 0; p < passes; p++)
        {
            for (int i = 0; i < x.Length; i++)
            {
                float yi = a * (prevY + x[i] - prevX);
                prevX = x[i];
                prevY = yi;
                if (p == passes - 1) y[i] = yi;
            }
        }
        return y;
    }

    private static float[] LowPass(float[] x, float hz, bool circular)
    {
        float[] y = LowPass1(x, hz, circular);
        return LowPass1(y, hz, circular);
    }

    private static float[] LowPass1(float[] x, float hz, bool circular)
    {
        float a = 1f - Mathf.Exp(-2f * Mathf.PI * hz / Sr);
        var y = new float[x.Length];
        float s = circular ? x[x.Length - 1] : x[0];
        int passes = circular ? 2 : 1;
        for (int p = 0; p < passes; p++)
        {
            for (int i = 0; i < x.Length; i++)
            {
                s += a * (x[i] - s);
                if (p == passes - 1) y[i] = s;
            }
        }
        return y;
    }

    private static void FadeIn(float[] x, float sec)
    {
        int n = Mathf.Min(x.Length, (int)(sec * Sr));
        for (int i = 0; i < n; i++) x[i] *= (float)i / n;
    }

    private static void FadeOut(float[] x, float sec)
    {
        int n = Mathf.Min(x.Length, (int)(sec * Sr));
        for (int i = 0; i < n; i++)
        {
            float u = (float)i / n; // 0 -> 1
            x[x.Length - 1 - i] *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * u) * 1f + 0f; // kosinüs eğrisi: son örnek 0
        }
    }

    // ------------------------------------------------------------------ ÖLÇÜM

    private static float Rms(float[] x, int a, int b)
    {
        a = Mathf.Max(0, a);
        b = Mathf.Min(x.Length, b);
        if (b <= a) return 0f;
        double sum = 0;
        for (int i = a; i < b; i++) sum += x[i] * x[i];
        return (float)System.Math.Sqrt(sum / (b - a));
    }

    private static float Peak(float[] x)
    {
        float p = 0f;
        for (int i = 0; i < x.Length; i++) p = Mathf.Max(p, Mathf.Abs(x[i]));
        return Mathf.Max(p, 1e-9f);
    }

    private static void Fft(double[] re, double[] im)
    {
        int n = re.Length;
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j) { double t = re[i]; re[i] = re[j]; re[j] = t; t = im[i]; im[i] = im[j]; im[j] = t; }
        }
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2.0 * System.Math.PI / len;
            double wr = System.Math.Cos(ang), wi = System.Math.Sin(ang);
            for (int i = 0; i < n; i += len)
            {
                double cr = 1, ci = 0;
                for (int k = 0; k < len / 2; k++)
                {
                    int p = i + k, q = i + k + len / 2;
                    double tr = re[q] * cr - im[q] * ci, ti = re[q] * ci + im[q] * cr;
                    re[q] = re[p] - tr; im[q] = im[p] - ti;
                    re[p] += tr; im[p] += ti;
                    double ncr = cr * wr - ci * wi;
                    ci = cr * wi + ci * wr;
                    cr = ncr;
                }
            }
        }
    }

    private static double AWeightLinear(double f)
    {
        double f2 = f * f;
        double ra = (12194.0 * 12194.0 * f2 * f2)
                    / ((f2 + 20.6 * 20.6) * System.Math.Sqrt((f2 + 107.7 * 107.7) * (f2 + 737.9 * 737.9)) * (f2 + 12194.0 * 12194.0));
        return ra * 1.2589; // 1 kHz'de 0 dB
    }

    /// <summary>Segmentin A-ağırlıklı ortalama güç düzeyi (dBFS benzeri).</summary>
    private static float AWeightedDb(float[] x, int a, int b)
    {
        a = Mathf.Max(0, a);
        b = Mathf.Min(x.Length, b);
        int n = b - a;
        int fn = 1;
        while (fn < n) fn <<= 1;

        var re = new double[fn];
        var im = new double[fn];
        for (int i = 0; i < n; i++)
        {
            double w = 0.5 - 0.5 * System.Math.Cos(2.0 * System.Math.PI * i / System.Math.Max(1, n - 1)); // Hann: kenar sızıntısı olmasın
            re[i] = x[a + i] * w;
        }
        Fft(re, im);

        double winPower = 0.375; // Hann penceresinin ortalama gücü
        double sum = 0;
        for (int k = 1; k < fn / 2; k++)
        {
            double f = k * (double)Sr / fn;
            double w = AWeightLinear(f);
            sum += (re[k] * re[k] + im[k] * im[k]) * w * w;
        }
        double ms = 2.0 * sum / ((double)fn * n * winPower);
        return (float)(10.0 * System.Math.Log10(ms + 1e-20));
    }

    private static string Bands(float[] x)
    {
        double[] edges = { 20, 80, 160, 320, 640, 1300, 2600, 5000, 22050 };
        int fn = 1;
        while (fn < x.Length) fn <<= 1;
        var re = new double[fn];
        var im = new double[fn];
        for (int i = 0; i < x.Length; i++) re[i] = x[i];
        Fft(re, im);

        var band = new double[edges.Length - 1];
        double tot = 0;
        for (int k = 1; k < fn / 2; k++)
        {
            double f = k * (double)Sr / fn;
            double p = re[k] * re[k] + im[k] * im[k];
            tot += p;
            for (int i = 0; i < band.Length; i++)
                if (f >= edges[i] && f < edges[i + 1]) { band[i] += p; break; }
        }

        var sb = new StringBuilder();
        for (int i = 0; i < band.Length; i++)
            sb.Append(edges[i].ToString("F0") + "-" + edges[i + 1].ToString("F0") + ":" + (10.0 * System.Math.Log10(band[i] / tot + 1e-12)).ToString("F0") + " ");
        return sb.ToString();
    }

    // ------------------------------------------------------------------ G/Ç

    private static float[] ToMono(AudioClip clip)
    {
        int ch = clip.channels;
        int n = clip.samples;
        var raw = new float[n * ch];
        clip.GetData(raw, 0);

        var m = new float[n];
        for (int i = 0; i < n; i++)
        {
            float s = 0f;
            for (int c = 0; c < ch; c++) s += raw[i * ch + c];
            m[i] = s / ch;
        }
        return m;
    }

    private static void WriteWav(string path, float[] data)
    {
        using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
        using (var w = new BinaryWriter(fs))
        {
            int n = data.Length;
            w.Write(Encoding.ASCII.GetBytes("RIFF"));
            w.Write(36 + n * 2);
            w.Write(Encoding.ASCII.GetBytes("WAVE"));
            w.Write(Encoding.ASCII.GetBytes("fmt "));
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(Sr);
            w.Write(Sr * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write(Encoding.ASCII.GetBytes("data"));
            w.Write(n * 2);
            for (int i = 0; i < n; i++)
            {
                int v = Mathf.Clamp(Mathf.RoundToInt(data[i] * 32767f), -32767, 32767);
                w.Write((short)v);
            }
        }
    }

    /// <summary>Döngüler sıkıştırılmaz (PCM, dikiş örnek hassasiyetinde kalır). Başlatma/kapatma Vorbis (WebGL build boyutu).</summary>
    private static void ConfigureImporter(string assetPath, bool isLoop)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null) return;

        importer.forceToMono = true;
        importer.loadInBackground = false;

        var settings = new AudioImporterSampleSettings
        {
            loadType = isLoop ? AudioClipLoadType.DecompressOnLoad : AudioClipLoadType.CompressedInMemory,
            compressionFormat = isLoop ? AudioCompressionFormat.PCM : AudioCompressionFormat.Vorbis,
            quality = 0.7f,
            preloadAudioData = true,
            sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate
        };
        importer.defaultSampleSettings = settings;
        importer.SaveAndReimport();
    }
}
#endif
