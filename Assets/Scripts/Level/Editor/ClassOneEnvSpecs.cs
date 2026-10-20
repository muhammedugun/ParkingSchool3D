#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Sınıf 1, Seviye 9-12 tanımları (ClassOneEnvBuilder metin biçimi). Her seviye farklı bir arena şekli, park sırası konumu
/// ve doğma yönü kullanır (Yapılacaklar 10: ÇEVRE TASARIMI KURALLARI). Zorluk dar geçitten değil manevradan gelir.
///
/// 9  L arena: şikan kapıları, köşe dönüşü, doğu duvarında dik park (kuzey kapı okul)        beceri: köşe + dar koridorda dik park
/// 10 Γ arena: batı duvarına bakarak doğma, U dönüşü, kuzey çıkıntısında dik park (güney okul)  beceri: U dönüşü
/// 11 S arena: güneye bakarak doğma, kuzey duvarında SOLA çapraz park (doğu okul)            beceri: çapraz park tanıtımı, ters yönden giriş
/// 12 T arena: doğu ucundan doğma, T'nin sapında SAĞA çapraz park (batı okul)                beceri: çapraz park + geri manevra
/// </summary>
public static class ClassOneEnvSpecs
{
    public const string Levels9To12 = @"
# ---------------------------------------------------------------- Seviye 9 (900 m2)
level 9 spawn=-31,-2.5,90 minGears=1
area -35 -5 15 5
area 5 5 15 45
walk N 45 5 15 school
walk E 15 20 45
walk W -35 -5 5
walk S -5 -35 -15
slot perp 5 12 35 90 target=3
wallv -22 -5 1
wallv -12 -1 5
wallh 15 5 11
wallh 24 9 15
decor dumpster 1.8 8.8
decor dumpster 1.8 11.4
decor sign_warning -2.5 -6.2
decor light_modern 7.5 45.9
decor planter 12.5 45.9
decor light_square -27.5 -5.9 180
decor light_modern 15.9 22.5 90
decor planter 15.9 27.5 90
decor bench 15.9 32.5 90
decor light_square 15.9 37.5 90
decor light_modern -35.9 2.5 270
decor planter 7 45.9
decor planter 13 45.9
decor flag_green 14.2 45.9
decor bush_small -31.25 7.18
decor tree_oak -27.84 9.17
decor bush_large -23.01 7.32
decor tree -18.81 8.8
decor tree_simple -11.37 10.73
decor tree_small -7.83 12.29
decor bush_large -0.51 6.68
decor tree_oak -32.29 -11.6
decor bush_large -30.86 -8.71
decor bush_small -25.86 -8.72
decor tree -20.61 -12.08
decor tree_simple -17.45 -10.62
decor tree_small 0.7 -12.08
decor bush 7.74 -7.36
decor tree_oak 23.76 2.59
decor bush 16.99 2.01
decor bush_small 16.74 6.48
decor bush_small 17.12 11.89
decor tree 21.55 17.98
decor tree_simple 20.93 24.49
decor tree_small 21.12 43.19
decor tree_oak -44.01 -2.97
decor bush -38.53 3.72
decor tree -1.73 11.24
decor bush 2.85 22.17
decor tree_simple 0.61 32.16
decor tree_small -0.07 38.11
decor bush_large 2.9 38.78
decor tree_oak -2.89 41.27

# ---------------------------------------------------------------- Seviye 10 (1175 m2)
level 10 spawn=-41,5,0 minGears=1
area -45 0 20 10
area 10 10 25 45
walk S 0 -20 -5 school
walk N 45 10 25
walk E 25 15 45
walk N 10 -45 5
slot perp 3 17.5 42 0 target=2
wallv -27 0 6
wallv -18 4 10
conev -8 0 6
conev 1 4 10
wallh 25 10 20
wallh 33 15 25
decor sign_warning -46.4 5 270
decor bench -17 -0.9 180
decor bench -10 -0.9 180
decor light_modern -42.5 10.9
decor planter -37.5 10.9
decor bench -32.5 10.9
decor light_square -27.5 10.9
decor planter -22.5 10.9
decor light_modern -12.5 10.9
decor light_square 2.5 10.9
decor light_modern 22.5 45.9
decor planter 25.9 17.5 90
decor light_modern 25.9 27.5 90
decor light_square 25.9 42.5 90
decor planter -15.5 -0.9 180
decor planter -9.5 -0.9 180
decor flag_green -5.8 -0.9
decor bush_large -42.75 13.91
decor bush -36.84 13.8
decor bush -26.13 13.42
decor tree_oak -7.59 19.09
decor bush_small -4.28 13.21
decor tree 3.26 18.72
decor bush 8.03 11.63
decor tree_simple 15.67 50.25
decor tree_small 21.61 50.68
decor bush_large 23.88 48.52
decor bush_small -42.92 -1.91
decor tree_oak -39.14 -6.56
decor tree -30.63 -4.24
decor bush 1.71 -2.25
decor tree_simple 7.73 -3.59
decor tree_small 19.06 -6.4
decor bush_small 22.84 7.76
decor bush_large 22.14 1.64
decor tree_oak 27.78 6.53
decor bush_large 28.72 18.61
decor tree 31.17 31.08
decor bush_large 28.65 35.87
decor tree_simple 34.17 42.13
decor tree_small -49.21 1.94
decor tree_oak -50.12 5.52
decor tree 6.1 29.02
decor tree_simple 2.72 41.1
decor bush_small 8.38 42.39

# ---------------------------------------------------------------- Seviye 11 (1500 m2)
level 11 spawn=-41,5,180 minGears=2
area -45 0 5 10
area -5 10 45 30
walk E 45 10 30 school
walk N 30 -5 45
walk W -45 0 10
slot angL 3 12 24.4 0 target=2
wallh 20 -5 35
conev 13 10 16
conev 20 14 20
conev 27 10 16
conev 30 20 26
conev 23 24 30
decor planter 40 30.9
decor planter 28 30.9
decor planter -2 30.9
decor light_square 12.5 30.9
decor bench 32.5 30.9
decor planter 45.9 17.5 90
decor light_modern 45.9 22.5 90
decor light_square -45.9 7.5 270
decor planter 45.9 17 90
decor planter 45.9 23 90
decor flag_green 45.9 29.2
decor bush_large -43.47 11.58
decor tree_oak -39.28 17.45
decor bush -36.17 12.07
decor tree -29.15 17.27
decor tree_simple -20.88 14.6
decor bush_large -16.86 12.13
decor bush_small -13.48 11.61
decor tree_small -3.76 35.46
decor tree_oak 14.04 35.95
decor tree 16.39 39.18
decor bush 18.98 33.14
decor tree_simple 27.18 39.92
decor tree_small 32.97 39.08
decor bush_large 35.6 33.57
decor tree_oak -37.6 -4.65
decor bush_large -35.86 -2.28
decor tree -31.79 -8.34
decor tree_simple -23.86 -5.36
decor bush -24.22 -2.27
decor bush -18.99 -2.2
decor tree_small -11.08 -4.62
decor bush -8.24 -2.27
decor tree_oak 8.07 3.42
decor tree 19.44 1.66
decor bush 18.95 8.39
decor tree_simple 29.43 1.27
decor bush_large 27.63 7.6
decor bush_large 30.71 8.42
decor tree_small 39.36 3.42
decor bush_small 36.75 7.87
decor bush_large 42.94 8.42
decor bush_large 6.96 6.8
decor tree_oak -54.93 6.85
decor tree -9.67 19.27
decor tree_simple -12.86 20.78

# ---------------------------------------------------------------- Seviye 12 (2050 m2)
level 12 spawn=57,5,0 minGears=3
area -45 0 60 10
area -30 -50 -10 0
walk W -45 0 10 school
walk S -50 -30 -10
walk N 10 -10 40
slot angR 3 -20 -44.4 180 target=2
wallv 40 0 6
wallv 30 4 10
conev 16 0 6
conev 8 4 10
wallh -10 -30 -17
wallh -20 -23 -10
wallh -30 -30 -17
decor tree_small -33.5 -6
decor tree_small -33.5 -15
decor tree_small -33.5 -24
decor tree_small -33.5 -33
decor tree_small -33.5 -42
decor tree_small -6.5 -6
decor tree_small -6.5 -15
decor tree_small -6.5 -24
decor tree_small -6.5 -33
decor tree_small -6.5 -42
decor flag_red -12 -50.9 180
decor light_modern -7.5 10.9
decor bench 2.5 10.9
decor light_square 7.5 10.9
decor bench 12.5 10.9
decor light_modern 22.5 10.9
decor light_square 37.5 10.9
decor light_modern -17.5 -50.9 180
decor light_square -45.9 7.5 270
decor planter -45.9 2 270
decor planter -45.9 8 270
decor flag_green -45.9 9.2
decor tree_oak -40.99 18.8
decor tree -35.55 18.21
decor bush -38.19 11.79
decor bush_large -31.09 11.78
decor tree_simple -18.86 13.94
decor tree_small -11.52 18.28
decor tree_oak -6.7 15.51
decor bush_small -8.28 13.38
decor bush_small -3.46 13.71
decor bush 6.45 13.35
decor tree 14.14 16.68
decor bush 15.63 13.63
decor bush 23.07 13.83
decor tree_simple 28.18 18.06
decor bush 26.32 13.74
decor tree_small 36.53 15.63
decor tree_oak 40.8 17.27
decor bush_small 58.27 11.77
decor tree -22.02 -59.47
decor tree_simple -19.22 -55.27
decor tree_small -12.06 -54.73
decor tree_oak -36.8 -4.24
decor bush_large -31.47 -1.57
decor bush 1.75 -2.48
decor tree 12.15 -3.68
decor bush_large 18.02 -1.9
decor bush_large 23.08 -1.95
decor bush_small 25.66 -1.52
decor bush 33.22 -1.89
decor tree_simple 37.58 -4.72
decor tree_small 41.07 -5.86
decor bush_large 41.96 -2.33
decor tree_oak 57.26 -8.82
decor bush 59.2 -2.31
decor tree -2.68 -46.41
decor tree_simple -1.53 -33.02
decor bush -8.48 -28.26
decor bush_large -8.13 -12.99
decor tree_small 64.89 8.24
decor tree_oak -35.63 -27.66
decor bush_small -32.24 -29.05
decor bush_large -32.25 -12

";

    /// <summary>Tek seviye üretir ve kaydeder; rapor döndürür.</summary>
    public static string BuildLevel(int levelNo)
    {
        return ClassOneEnvBuilder.Build(Levels9To12, true, levelNo);
    }

    [MenuItem("Parking School/Level/Build Class 1 Levels 9-12 (Env)")]
    public static void BuildAll()
    {
        string report = ClassOneEnvBuilder.Build(Levels9To12, true);
        Debug.Log("Sınıf 1 Seviye 9-12 üretildi:\n" + report);
    }
}
#endif
