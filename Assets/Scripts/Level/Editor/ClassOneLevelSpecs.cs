#if UNITY_EDITOR
/// <summary>
/// Sınıf 1 seviye tanımları (ClassOneLevelBuilder metin biçimi). Tasarım ilkesi: her seviye tek bir beceri öğretir ve
/// engeller ada gibi durmaz, çitten çite uzanıp zorunlu rota oluşturur. Zorluk dar geçitten değil manevradan gelir
/// (tüm ölçüler Vanto'ya göre).
///
/// Ek komutlar (ClassOneLevelBuilder):
///   wallh z x0 x1        yatay tuğla duvar hattı (uç çite değmiyorsa sütun eklenir)
///   wallv x z0 z1        dikey tuğla duvar hattı
///   coneh z x0 x1 [adım] yatay koni hattı        conev x z0 z1 [adım] dikey koni hattı
/// Arena: x -15..15, z -10..15 (kaldırım z 14,1 sonrası), park sırası z = 12.
/// </summary>
public static class ClassOneLevelSpecs
{
    public const string Levels2To8 = @"
# Seviye 2: ilk koni hattı (tek detour)
level 2 bays=1 slotX=0 target=0 spawn=-8,-6,0 minGears=0
coneh 2 -15 7 1.5

# Seviye 3: park halindeki araçlar, iki koni hattı (S rota)
level 3 bays=3 slotX=0 target=0 spawn=-9,-7,0 minGears=0
car -2.5 12
car 2.5 12
coneh -1.5 -15 3 1.5
coneh 3.5 -3 15 1.5

# Seviye 4: hizalama (yan koridordan 90 derece giriş)
level 4 bays=3 slotX=0 target=0 spawn=0,-6,0 minGears=0
car -2.5 12
car 2.5 12
wallh 3.2 -15 7

# Seviye 5: geri girme (dar koridor, kapalı uç; geri girmek 1 yön değişimidir)
level 5 bays=5 slotX=0 target=2.5 spawn=-11,-6,0 minGears=1
car -5 12
car -2.5 12
car 0 12
car 5 12
wallh 5 -7 15
wallv 7 5.3 14

# Seviye 6: gerçek slalom (üç koni sırası, gedikler dönüşümlü)
level 6 bays=3 slotX=7.5 target=7.5 spawn=-11,-7,0 minGears=2
car 5 12
car 10 12
coneh -2 -15 6 1.5
coneh 2.5 -15 -12 1.5
coneh 2.5 -6 15 1.5
coneh 7 -15 3 1.5
coneh 7 9 15 1.5

# Seviye 7: şikan (üst yarım duvarlı S koridor, ardından yan giriş)
level 7 bays=3 slotX=-9 target=-9 spawn=0,-6,0 minGears=1
car -11.5 12
car -6.5 12
wallh 3.2 -15 10
wallv 7 3.4 9
wallv 0 8.5 14

# Seviye 8: karma
level 8 bays=3 slotX=5 target=5 spawn=-11,-7,0 minGears=2
car 2.5 12
car 7.5 12
wallh -3 -15 7
wallh 5 -4 15
wallv 10.5 5.3 14
";
}
#endif
