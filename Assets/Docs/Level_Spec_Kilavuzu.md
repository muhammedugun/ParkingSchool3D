# Parking School 3D: Level Spec Kılavuzu

Bu dosya, `Parking School > Level > Level Spec Window` içine yapıştırılan seviye tanımı metninin biçimini anlatır. Claude'un her seferinde builder kodunu baştan okumaması için hazırlanmıştır. Kaynak kodlar: `Assets/Scripts/Level/Editor/` altında `LevelSpecWindow.cs`, `ClassOneEnvBuilder.cs`, `ClassOneEnvSpecs.cs`. Hareketli bariyer: `Assets/Scripts/Level/MovingBarrier.cs` (davranış) ve `Assets/Scripts/Level/Editor/MovingBarrierBuilder.cs` (prefab üretimi).

## 1. Hangi builder çalışır?

| Metinde | Builder | Not |
| --- | --- | --- |
| `area` satırı **var** | `ClassOneEnvBuilder` | Şekilli arena. Bu kılavuz bunu anlatır. |
| `area` satırı **yok** | `ClassOneLevelBuilder` | Sabit 30x25 arena (x -15..15, z -10..15), park sırası z=12. Eski Seviye 2-8 tanımları bunu kullanır. |

Pencerede "LevelData oluştur + kataloga ekle" seçeneği vardır (açık bırakın).

## 2. Koordinat sistemi

- Birim metredir. Koordinatlar seviye yereldir (`LevelRoot`'a göre).
- Kuş bakışında **+Z yukarı (kuzey)**, **+X sağ (doğu)**.
- Araç varsayılan olarak +Z'ye bakar.
- **Yaw (derece):** `0` = kuzey (+Z), `90` = doğu (+X), `180` = güney (-Z), `270` = batı (-X).
- Ondalık ayırıcı nokta kullanılır (`17.6`, virgül değil).
- `#` ile başlayan satırlar yorumdur. Boş satırlar yok sayılır.

## 3. Komutlar

Her seviye bir `level` satırıyla başlar. Sonraki satırlar o seviyeye aittir.

### level
```
level N spawn=x,z,yaw minGears=k
```
- `N`: seviye numarası. Çıktı `Assets/Prefabs/Level/Levels/Level_1_NN.prefab` olur. Aynı numara varsa **üzerine yazılır**.
- `spawn`: aracın doğma noktası ve yönü.
- `minGears`: hedeflenen en az vites (yön değişimi) sayısı. Geri manevra gerekmiyorsa `0`.

### area
```
area x0 z0 x1 z1
```
Asfalt dikdörtgeni. **Tüm değerler 5'in katı olmalı**, aksi halde hata verir. Birden fazla `area` birleşerek arenayı oluşturur. İçinde `area` olmayan boşluklar (ada gibi) arenanın dışı sayılır ve kenarları çit/kaldırım alır.

### walk
```
walk N|E|S|W kenarKoordinatı a b [school]
```
Arenanın dışa açık bir kenarına kaldırım koyar. Yön, **asfaltın dışarı baktığı yöndür** (ada kenarlarında yön adanın içine doğrudur).
- `N`/`S`: kenar z=koordinat, a-b x aralığıdır. `E`/`W`: kenar x=koordinat, a-b z aralığıdır.
- `school` verilirse kaldırımın ortasına okul binası, kenardan 3,2 m dışarıya konur.
- **Walk verilmeyen dışa açık kenarlara** yalnızca çit (kenardan 0,1 m dışarıya) konur, kaldırım olmaz.
- Walk verilen kenarlarda: bordür kenardan 0,6 m **içeride**, kaldırım plakası 0,7 m dışarıda (2 m genişlik), çit 2,0 m dışarıdadır.

### slot
```
slot perp|angL|angR adet x z yaw target=i [empty=i,j]
```
Park yeri sırası. Hedef yer (`target`) yeşil alan olur, diğerlerine park halindeki araç gelir (`empty` ile belirtilenler boş kalır).
- `perp` (dik): adet 1, 3 veya 5. `x z` sıranın **merkezidir**.
- `angL` / `angR` (45° çapraz, sola/sağa): adet 1 veya 3. `x z` koridor kenarının ortasıdır.
- Yalnızca "Comfortable" boyutu kullanılır.
- **Paralel park yeri prefab'ı yoktur.** Paralel görünüm gerekiyorsa `perp 1` ile hedef yapılır, çevresine `car` komutuyla araç dizilir (Seviye 4 gibi).

### Duvar, koni, bariyer
```
wallh z x0 x1            yatay tuğla duvar hattı
wallv x z0 z1            dikey tuğla duvar hattı
coneh z x0 x1 [adım]     yatay koni hattı (adım varsayılan 1.5 m)
conev x z0 z1 [adım]     dikey koni hattı
cone x z
car x z [yaw]            tek park halinde araç (renk rastgele)
pillar x z               duvar sütunu
barrier2 x z yaw         2 m çizgili bariyer
barrier3 x z yaw         3 m çizgili bariyer
barrier_construction x z yaw
barrier_moving x z yaw [closed=2] [open=2] [move=0.8] [offset=0]   hareketli bariyer
```
- Duvarlar 5 m parçalarla döşenir. Uçlar çite değmiyorsa sütun otomatik eklenir.

### barrier_moving
```
barrier_moving x z yaw [closed=S] [open=S] [move=S] [offset=S]
```
Sabit bir gövdeden çıkan kırmızı-beyaz çubuk belirli aralıklarla uzayıp kısalır; oyuncunun doğru anda geçmesi gerekir. `area` var ya da yok, iki builder'da da çalışır. Parametreler isteğe bağlıdır ve sırası serbesttir.

- `x z`: parçanın **merkezi**. Parça toplam 3 m uzunluğundadır (merkezden ±1,5 m): 0,4 m sabit gövde + 2,6 m çubuk. Çarpışma yüksekliği yaklaşık 0,9 m'dir.
- `yaw`: **çubuğun uzama yönü** (diğer öğelerin yaw'ı gibi bir bakış yönü değildir). `0` = çubuk doğuya uzar, gövde batıdadır; `90` = çubuk güneye, gövde kuzeyde; `180` = çubuk batıya, gövde doğuda; `270` = çubuk kuzeye, gövde güneyde.
- `closed`: yol kapalıyken (çubuk tam uzamış) bekleme süresi, sn. Varsayılan 2.
- `open`: yol açıkken (çubuk tamamen çekilmiş) bekleme süresi, sn. Varsayılan 2.
- `move`: uzama ya da kısalma süresi, sn. Varsayılan 0,8.
- `offset`: döngünün başlangıç kayması, sn. Varsayılan 0 (kapalı bekleme başlangıcı). `offset` = `closed` verilirse bariyer hemen açılmaya başlar. Birden fazla bariyeri eşzamansız çalıştırmak için farklı `offset` verilir.
- Döngü sırası: `closed` kapalı bekle, `move` açıl, `open` açık bekle, `move` kapan. Döngü her seviye başlangıcında aynı noktadan başlar, oyuncu ritmi öğrenebilir.
- Çubuğun collider'ı o anki uzunluğuna uyar, tamamen çekilince kapanır (açıkken araç çarpmaz).
- Gösterge ışığı (gövdenin üstünde): kapalı kırmızı, açılırken sarı, açık yeşil. Kapanmadan 0,6 sn önce sarı, kapanırken kırmızı yanıp söner.
- Çubuk doğrusal uzar (ölçeklenmez), şeritleri gerilmez.

Örnek (biçim göstermek içindir, koordinatlar uydurmadır): doğuya uzanan, hemen açılmaya başlayan bir bariyer:
```
barrier_moving 0 5 0 closed=2 open=2 move=0.8 offset=2
```

### decor
```
decor tür x z [yaw]
```
Türler:
- Bina: `school`
- Ağaç: `tree_oak`, `tree`, `tree_simple`, `tree_small`
- Çalı: `bush`, `bush_large`, `bush_small`
- Aydınlatma: `light_modern`, `light_square`
- Bayrak: `flag_red`, `flag_green`
- Eşya: `bench`, `dumpster`, `planter`, `container_red`, `container_blue`, `container_green`
- Tabela: `sign_noparking`, `sign_stop`, `sign_street`, `sign_warning`

## 4. Sabit ölçüler

| Öğe | Değer |
| --- | --- |
| Zemin ızgarası | 5 x 5 m |
| `perp` park yeri kutusu | 2,5 m (genişlik) x 4 m (derinlik) |
| `perp` yer aralığı | 2,5 m (x3 için merkezden -2,5 / 0 / +2,5) |
| Park halindeki araç | yaklaşık 2,2 x 4 m |
| Bordür konumu (walk) | kenardan 0,6 m içeride |
| Kaldırım plakası (walk) | kenardan 0,7 m dışarıda, 2 m geniş |
| Çit (walk var) | kenardan 2,0 m dışarıda |
| Çit (walk yok) | kenardan 0,1 m dışarıda |
| Okul binası | kenardan 3,2 m dışarıda |
| Hareketli bariyer boyu | toplam 3 m (gövde 0,4 m + çubuk 2,6 m), merkezden ±1,5 m |
| Hareketli bariyer varsayılan süreleri | kapalı 2 sn, açık 2 sn, hareket 0,8 sn |

## 5. Yerleşim kuralları (pratik)

- **Şerit/koridor genişliği 10 m** (2 hücre). Seviye 9-12 ve Seviye 4 böyledir. Tüm ölçüler en büyük araç Vanto'ya göre olmalıdır.
- Kenara park eden araçların merkezi dış kenardan **en az 2,5 m** içeride olsun (bordür ve çite çarpmaması için).
- Park halindeki araçlar arası aralık yaklaşık 5 m olabilir.
- Köşelerde araç park etmeyin, dönüş alanı boş kalsın.
- **Kenar dekoru** (lamba, bank vb.) kenardan 0,9 m dışarıya konur. Yaw, kenarın dışa bakış yönüdür: N=0, E=90, S=180, W=270. Örnek: `decor light_modern 7.5 45.9` (z=45 kuzey kenarı).
- Ağaç ve çalılar çitin 3-6 m ötesine serpilir. Seviyenin oynanışını etkilemez, istenirse ayrı bir geçişte eklenebilir.
- Hedefin yaw'ı aracın giriş yönüyle uyumlu seçilmelidir. Seviyeyi test ederken araç hedefe uygun yönde girilemiyorsa ilk olarak hedef yaw'ını 180° çevirerek deneyin.

## 6. Seviye kısa tarifi (Claude'a verilecek bilgi)

Yeni seviye için aşağıdakiler yeterlidir. Görsel varsa görsel, yoksa 2-3 cümle:

```
Seviye N
Şekil: (L, T, halka, düz koridor vb.)
Doğma: (konum ve yön)
Park türü: (dik, çapraz sağ/sol, paralel)
Beceri: (köşe dönüşü, U dönüşü, geri manevra vb.)
Araç/engel: (yaklaşık sayı; koni, duvar, bariyer, hareketli bariyer)
```

## 7. Örnek: Seviye 4 (ada çevresinde tur)

Görsel: ortada çitli çim ada ve bayrak, etrafında 10 m'lik halka yol, dış kenarda park halinde araçlar.

```
level 4 spawn=-2.5,-14,90 minGears=0

# Halka yol + güney giriş koridoru
area -25 -20 20 -10
area -25 15 20 25
area -25 -10 -15 15
area 10 -10 20 15
area -5 -25 5 -20

# Dış kenar kaldırımları
walk N 25 -25 20
walk W -25 -20 25
walk E 20 -20 25
walk S -20 -25 -5
walk S -20 5 20

# Ada kenarları
walk S 15 -15 10
walk N -10 -15 10
walk E -15 -10 15
walk W 10 -10 15

# Hedef: kuzey yolunda, adaya yakın şerit, batıya bakar
slot perp 1 -2.5 17.6 270 target=1

# Park halindeki araçlar (dış kenarda, akış yönüne bakar)
car -7.5 22.5 270
car -2.5 22.5 270
car 2.5 22.5 270
car -22.5 7.5 180
car -22.5 2.5 180
car -22.5 -2.5 180
car 17.5 7.5 0
car 17.5 2.5 0
car 17.5 -2.5 0

# Dekor
decor flag_red -2.5 2.5
decor light_modern -17.5 25.9
decor light_square 12.5 25.9
decor tree_oak -20 30.5
decor tree 26 20
```

## 8. Mevcut Sınıf 1 seviyeleri (özet)

| Seviye | Şekil | Beceri |
| --- | --- | --- |
| 4 | Halka yol, ortada ada | Köşe dönüşü, şeritte durma |
| 9 | L arena, şikan kapıları | Köşe + dar koridorda dik park |
| 10 | Γ arena, batıya bakarak doğma | U dönüşü |
| 11 | S arena, güneye bakarak doğma | Çapraz park tanıtımı, ters yönden giriş |
| 12 | T arena, doğu ucundan doğma | Çapraz park + geri manevra |

Seviye 9-12'nin tam metinleri `ClassOneEnvSpecs.cs` içindedir ve biçim için örnek olarak kullanılabilir.

## 9. Dikkat

- Üretim, aynı numaralı `Level_1_NN.prefab` dosyasının üzerine yazar.
- `ClassOneLevelSpecs.cs` içindeki eski Seviye 2-8 tanımları (eski 30x25 arena) "Levels 2-8" menüsüyle üretilirse yeni seviyelerin üzerine yazar. Bu menüyü kullanmadan önce dikkat edin.
- `barrier_moving` yaw'ı çubuğun uzama yönüdür, bakış yönü değildir (Bölüm 3). Yerleştirdikten sonra çubuğun tam uzamış ucunun karşı duvara ya da sütuna yaklaşık boşlukla geldiğini sahnede kontrol edin.
- Hareketli bariyerin süreleri seviye prefabına yazılır. Süreyi değiştirmek için metni güncelleyip seviyeyi yeniden üretin.
