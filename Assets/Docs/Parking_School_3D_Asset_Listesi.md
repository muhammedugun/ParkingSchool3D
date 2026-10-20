# Parking School 3D: Asset Kullanım Listesi

Tüm yollar `Assets/ThirdParty/` altındadır.

> **Materyal notu:** `Kenney/RetroUrbanKit` içindeki assetlerin materyalleri diğer Kenney paketlerinden farklı durur. Bu klasörden bir asset kullanılacaksa, ona diğer paketlerin (CityKit, CarKit, NatureKit) materyalleri atanacak.

## 1. Oyuncu Araçları (`Kenney/CarKit/Models/FBX format`)

| Araç | Model |
|---|---|
| Pixi | `sedan.fbx` |
| Sedra | `hatchback-sports.fbx` |
| Terra | `suv.fbx` |
| Vanto | `delivery.fbx` (Güncelleme 1) |
| Flash | `sedan-sports.fbx` (Güncelleme 2) |

- Tekerlekler prefab içinde ayrı objeler olarak hazır, ek asset seçilmeyecek.

## 2. Park Halindeki / Hareketli Araçlar

- Oyuncu araçlarının renk varyantları: `sedan`, `hatchback-sports`, `suv`, `delivery`, `sedan-sports`
- Çeşitlilik için ek araçlar (CarKit): `taxi`, `suv-luxury`, `van`
- Hareketli engeller (Sınıf 3): yukarıdaki araçlar

## 3. Engeller ve Ortam

| Amaç | Asset |
|---|---|
| Koni | CarKit `cone` (alternatifler: CityKitRoads `construction-cone`, RacingKit `pylon`) |
| Tuğla duvar | RetroUrbanKit `wall-*`, `detail-bricks-type-a/b` ⚠️ materyal değişecek |
| Metal korkuluk | RacingKit `fenceStraight`, `rail`; CityKitSuburban `fence*` |
| Bariyer | CityKitRoads `construction-barrier`; RacingKit `barrierRed`, `barrierWhite`; RetroUrbanKit `detail-barrier-type-a/b` ⚠️ materyal değişecek |
| Hareketli bariyer (Sınıf 3) | CityKitRoads `construction-barrier` |
| Kaldırım / yol kenarı | CityKitRoads `road-side`, `tile-low` |
| Park alanı zemini | Düz plane + `Kenney/RoadTextures` (asfalt ve çizgi dokuları). Modüler zemin, park alanı ölçüleri en büyük araca göre ayarlanabilsin diye |
| Okul binası | Aday: CityKitCommercial `building-*` / `low-detail-building-*`; ikinci aday: CityKitSuburban `building-type-*`. Görsel onay bekliyor |
| Ağaç | NatureKit `tree_default`, `tree_simple`, `tree_small`, `tree_oak` |
| Çalı | NatureKit `plant_bush`, `plant_bushLarge`, `plant_bushSmall` |
| Bayrak direği | RacingKit `flagRed`, `flagGreen` |
| Işık direği | CityKitRoads `light-square`; RacingKit `lightPostModern` |
| Çöp konteyneri | CityKitRoads `dumpster` |
| Bank | RetroUrbanKit `detail-bench` ⚠️ materyal değişecek |
| Saksı | CityKitSuburban `planter` |
| Tabela | Quaternius `Sign_NoParking`; CityKitRoads `road-sign-*` |
| Sınav seviyesi bitiş bayrağı (isteğe bağlı) | RacingKit `flagCheckers` |

## 4. Ses

| Amaç | Asset |
|---|---|
| Motor döngüsü | ElevenLabs/Engine/Pixi_Loop, Sedra_Loop, Terra_Loop, Vanto_Loop, Flash_Loop (araç başına bir döngü) |
| Motor kapatma | ElevenLabs/Engine/Engine_Stop (tüm araçlar ortak) |
| El freni (Space) | `Car_Parking_Brake` |
| Lastik sesi | `BigSoundBank/TireScreech/TireScreech_Short`, `TireScreech_Long` |
| Çarpma (şiddete göre light/medium/heavy) | Kenney `Audio_ImpactSounds`: `impactSoft` (koni), `impactMetal` ve `impactPlate` (araç, korkuluk), `impactWood` (palet, tahta) |
| Başarı / yıldız | Kenney `Audio_MusicJingles`: `Pizzicato jingles` veya `Steel jingles` |
| Başarısız | Kenney `Audio_MusicJingles/Hit jingles` |
| Başarı sonrası | `Car_Door_Close` |
| Arayüz tıklamaları | Kenney `UIPack/Sounds` veya `Audio_InterfaceSounds` |
| Menü müziği | `OpenGameArt/Music/relax_background1.ogg` |
| Sürüş müziği | Yok (GDD: sürüşte yalnızca motor ve efekt sesleri) |

## 5. Arayüz

- **Font:** `Fonts/Rubik` (ExtraBold/Bold başlıklar, Medium gövde); yedek font: `Fonts/NotoSans` (Türkçe ve Kiril desteği için)
- **Panel, buton, slider, toggle:** `Kenney/UIPack` (Blue, Green, Red, Yellow)
- **İkonlar:** `Kenney/GameIcons/PNG/White/2x`
  - Yıldız, ödül, kilit: `star`, `trophy`, `medal1`, `medal2`, `locked`, `unlocked`
  - Oyun kontrolü: `pause`, `return`, `next`, `previous`, `home`
  - Ayar ve ses: `gear`, `audioOn`, `audioOff`, `musicOn`, `musicOff`
  - Menü: `leaderboardsSimple`, `shoppingCart`
  - Reklam ve eğitim: `video` (ödüllü reklam butonu), `arrowUp/Down/Left/Right`
  - Uyarı: `warning`, `checkmark`, `cross`
- **Öğretici tuş ipuçları:** `Kenney/InputPrompts/Keyboard & Mouse` (WASD, Space, R, C)
- **Efektler:** `Kenney/ParticlePack` (lastik dumanı, çarpma kıvılcımı, yıldız parlaması). Kullanılacak dosyalar sonra seçilecek

## 6. Açık Konular

- Okul binası için görsel önizleme ve seçim.
- ParticlePack içinden kullanılacak dosyaların seçimi.

## 7. Yeni Prefab Eklerken Güncellenecek Scriptler

Scriptler `Assets/Scripts/Level/Editor/` altındadır. `LevelSpecWindow.cs` yalnızca arayüzdür, güncellenmez.

- **Decor prefab:** `ClassOneEnvBuilder.cs` içindeki `DecorPath`'e `case` ekle. Dosya başındaki `decor tür x z [yaw]` yorumuna kısa adı yaz.
- **Level piece prefab (bariyer, duvar, koni vb.):** `ClassOneEnvBuilder.cs` ve `ClassOneLevelBuilder.cs` içindeki `PrefabFor`'a aynı `case`'i ekle. İki dosyanın başındaki komut yorumunu da güncelle.
- **BlobShadow:** Prefab yeni bir klasöre ya da ön eke giriyorsa `BlobShadowBuilder.cs` içindeki `Rules` listesine kural ekle.
- **Builder menüleri:** Prefab elle üretildiyse menüler onu silmez. Menüyle yeniden üretilebilmesi isteniyorsa `LevelDecorBuilder.cs` ya da `LevelPieceBuilder.cs`'e de ekle.
