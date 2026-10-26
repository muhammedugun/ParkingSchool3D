using UnityEngine;

/// <summary>
/// Lastik izi ve hız çizgileri gibi efektlerin ortak yardımcısı (game feel cilalaması).
///
/// Dokular kodla üretilir (ek görsel dosyası gerekmez), materyal ise <see cref="ParticleLibrary"/> içindeki mevcut parçacık
/// materyalinin KOPYASIDIR. Böylece shader zaten oyunun build'indedir (WebGL'de Shader.Find ile aranan shader'ın build'e
/// girmemesi riski yoktur) ve karışım modu (alfa) da kütüphane ile aynı kalır. Dokular ve materyaller bir kez üretilir, paylaşılır.
/// </summary>
public static class EffectMaterials
{
    private static Texture2D softDot;
    private static Texture2D skidStrip;

    /// <summary>
    /// Dolu çekirdekli, kenarı yumuşak yuvarlak leke (alfa merkezde 1, kenarda 0). Uzatılmış (stretched) parçacıkta uçları sivrilen
    /// yumuşak bir çizgiye dönüşür; hız çizgileri bunu kullanır. Yön bağımsızdır (simetrik).
    /// </summary>
    public static Texture2D SoftDot
    {
        get
        {
            if (softDot == null) softDot = BuildSoftDot();
            return softDot;
        }
    }

    /// <summary>
    /// Lastik izi şeridi: alfa yalnızca şerit genişliği (dokunun dikey ekseni) boyunca değişir; kenarlar yumuşak, orta dolu.
    /// Boy boyunca değişmez, bu yüzden iz uzunluğunca düzgün görünür.
    /// </summary>
    public static Texture2D SkidStrip
    {
        get
        {
            if (skidStrip == null) skidStrip = BuildSkidStrip();
            return skidStrip;
        }
    }

    /// <summary>
    /// Verilen şablon materyalin kopyasını, ana dokusu değiştirilmiş olarak üretir. Şablon yoksa null döner.
    /// Kopya sahneden bağımsız yaşar (HideAndDontSave), kullanılmayan varlık temizliğinde silinmez.
    /// </summary>
    public static Material CreateFrom(Material template, Texture2D texture, string materialName)
    {
        if (template == null) return null;

        var material = new Material(template)
        {
            name = materialName,
            hideFlags = HideFlags.HideAndDontSave
        };

        // URP parçacık shader'ı _BaseMap kullanır; eski shader'lar için _MainTex de denenir.
        if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", texture);
        if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", texture);
        if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
        if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

        return material;
    }

private static Texture2D BuildSoftDot()
    {
        const int size = 64;
        var pixels = new Color32[size * size];
        float center = (size - 1) * 0.5f;
        float radius = size * 0.5f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - center) * (x - center) + (y - center) * (y - center)) / radius;
                float a = Mathf.Clamp01((1f - d) / 0.55f); // iç %45 tam dolu, dış %55 yumuşak sönüş
                a = a * a * (3f - 2f * a);                 // smoothstep
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }
        return MakeTexture("EffectSoftDot", pixels, size, size);
    }

    private static Texture2D BuildSkidStrip()
    {
        const int width = 16;
        const int height = 32;
        var pixels = new Color32[width * height];

        for (int y = 0; y < height; y++)
        {
            float v = y / (float)(height - 1);
            float edge = 1f - Mathf.Abs(2f * v - 1f);          // kenarda 0, ortada 1
            float a = Mathf.Clamp01(edge / 0.45f);             // kenarlardan %22 yumuşak, ortası dolu
            a = a * a * (3f - 2f * a);
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = new Color32(255, 255, 255, (byte)(a * 255f));
        }
        return MakeTexture("EffectSkidStrip", pixels, width, height);
    }

    private static Texture2D MakeTexture(string textureName, Color32[] pixels, int width, int height)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
        {
            name = textureName,
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        texture.SetPixels32(pixels);
        texture.Apply(false, true);
        return texture;
    }
}
