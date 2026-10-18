# Parking School 3D: Yapılacaklar Listesi
# Şimdiye kadar yapılanlar [X] olarak işaretlendi.


## AŞAMA 0: Hazırlık
- [X] **0.1** Klasör yapısını oluştur: `Scripts` (Core, Car, Level, UI, Audio, Platform), `Prefabs`, `Scenes`, `Materials`, `ScriptableObjects`, `Resources`.
- [X] **0.2** Sahne yapısını kur: `Bootstrap`, `MainMenu`, `Game`. Tek bir oyun sahnesi olsun, seviyeler prefab olarak yüklensin.

## AŞAMA 1: Araçlar

- [X] **1.1** CarKit modellerinden Pixi (`sedan`), Sedra (`hatchback-sports`), Terra (`suv`) prefab'larını oluştur (ayrı tekerlek objeleri, collider, rigidbody). Vanto (`delivery`) ve Flash (`sedan-sports`) prefab'larını da hazırla ama "Future" olarak işaretle.
- [X] **1.2** Araç verilerini `ScriptableObject` olarak tanımla (`CarData`: isim, model, hız, ivme, direksiyon açısı, fren gücü, kütle, fiyat). Değerler GDD'deki "his" tanımlarına göre girilsin.
- [X] **1.3** Araç kontrol scripti: gaz, fren, geri vites, direksiyon, Space ile el freni. Arcade-gerçekçi, kararlı fizik öncelikli. WheelCollider ya da kararlı bir özel model arasından Claude seçsin ve gerekçesini söylesin.
- [X] **1.4** Girişleri bağla: WASD, ok tuşları, Space, R, C. Tuş atamaları tek yerde toplansın.
- [X] **1.5** Araç davranışını üç araçla da test et ve ayarla (Pixi çevik, Terra ağır ve geniş dönüşlü, vb.).

## AŞAMA 2: Kamera (2 kamera)

- [X] **2.1** 3. kişi takip kamerası (yumuşak takip, araç dönüşüne gecikmeli uyum). Varsayılan kamera.
- [X] **2.2** Kuş bakışı kamera ve C tuşuyla geçiş. Seçim `PlayerPrefs` ile kaydedilsin.
- [X] **2.3** Kamera sarsıntısı (çarpmada kullanılacak, şimdilik fonksiyon olarak hazır olsun).

## AŞAMA 3: Seviye ölçüleri ve park mantığı

- [X] **3.1** Referans ölçüleri belirle: en büyük araç (Vanto) boyutları, dönüş yarıçapı, minimum geçiş genişliği, manevra payı. Değerleri bir `LevelMetrics` ScriptableObject'ine yaz. Tüm seviye parçaları buna göre yapılacak.
- [X] **3.2** Park alanı hedef objesi: yeşil parlayan alan, trigger. Araç içinde mi, ne kadar hizalı (açı toleransı), durdu mu (hız eşiği) kontrol edilsin. Bu şartlar yaklaşık 1 sn tutunca park tamamlanır.
- [X] **3.3** Çarpma sistemi: şiddet eşiği, yaklaşık 1 sn bekleme süresi, çarpma sayacı. 0 çarpma 3 yıldız, 1 çarpma 2 yıldız, 2 çarpma 1 yıldız, 3. çarpmada başarısız.
- [X] **3.4** Çarpma geri bildirimi: çarpılan nesnenin yanıp sönmesi, kamera sarsıntısı. Ses ve parçacık için yer tutucu olay (event) bırak.
- [ ] **3.5** Çarpma parçaları: `debris-*` modelleri ile şiddetli çarpmada kopan parçalar.

## AŞAMA 4: Seviye altyapısı

- [ ] **4.1** `LevelManager`: seviye başlatma, R ile yeniden başlatma, başarı ve başarısızlık durumları, seviyeden seviyeye geçiş.
- [ ] **4.2** `LevelData` yapısı: sınıf no, seviye no, prefab, spawn araç, süreli mi, süre, sınav seviyesi mi.
- [ ] **4.3** Modüler seviye parçaları: park alanı zemini (`RoadTextures` ile asfalt ve çizgiler), çizgili park yeri modülleri (dik, çapraz, dar), kaldırım, çit, duvar, koni, bariyer. Hepsi 3.1'deki ölçülere göre.
- [ ] **4.4** Dekor prefab'ları: okul binası (önce 2 adayı sahneye koy, görsele en yakın olanı seç), ağaç, çalı, ışık direği, bayrak direği, tabela, konteyner, bank, saksı.
- [ ] **4.5** Ortam ışığı ve gökyüzü: parlak mavi gökyüzü, basit yönlü ışık, sahte gölge (blob shadow) ya da baked.
- [ ] **4.6** Park halindeki araçlar: CarKit renk varyantları, `taxi`, `suv-luxury`, `van`. Rastgele renk ve çeşitleme scripti.

## AŞAMA 5: İlk oynanabilir seviyeler

- [ ] **5.1** Seviye 1'i kur: engelsiz, tek park alanı. Baştan sona oynanabilir olsun (başla, park et, bitir).
- [ ] **5.2** Seviye 2-3'ü kur: ilk koni ve sabit araç engelleri. Çarpma ve yıldız sistemini gerçek oyunda dene.
- [ ] **5.3** Pixi, Sedra, Terra ile Seviye 1-3'ü oyna. Park alanı ve geçişler hepsine yetiyor mu kontrol et, ölçüleri düzelt.
- [ ] **5.4** Materyal sorununu çöz: RetroUrbanKit assetlerine (bank, tuğla duvar, bariyer) diğer paketlerin ortak materyalini ata.

## AŞAMA 6: Arayüz ve yerelleştirme

- [ ] **6.1** Font kurulumu: Rubik ana font, NotoSans yedek. TextMeshPro font asset'lerini Türkçe ve Kiril karakter setiyle oluştur.
- [ ] **6.2** Yerelleştirme sistemi: TR/EN/RU, tek bir tablo ve `Localize` bileşeni. Dil algılama için ileride Yandex SDK'ya bağlanacak bir arayüz bırak.
- [ ] **6.3** UI temeli: `UIPack` ile ortak buton, panel, slider, toggle prefab'ları. İkonlar `GameIcons` ile. Rusça uzun metinlere uyumlu esnek paneller.
- [ ] **6.4** Oyun içi HUD: çarpma/yıldız göstergesi, süre (süreli seviyeler için), seviye numarası, duraklat ve yeniden başlat butonları.
- [ ] **6.5** Öğretici ipuçları: `InputPrompts` ile WASD/Space/R/C ikonları, ok işaretleri, çok kısa metin. Sadece Seviye 1'de ve gerektiğinde gösterilsin.
- [ ] **6.6** Seviye sonu ekranı: yıldız animasyonu, kazanılan para, "2x (video)" butonu, sonraki seviye. Reklam butonu şimdilik sahte (mock) çalışsın.
- [ ] **6.7** Başarısız ekranı: tekrar dene, "devam et (video)" butonu (mock).
- [ ] **6.8** Para ikonu: `BoardGameIcons`'a bak, uygun yoksa basit bir yer tutucu ikon belirle.

## AŞAMA 7: Ses ve efektler

- [ ] **7.1** `AudioManager`: müzik ve efekt ayrı kanallar, ayrı kapatma, ayarlara kayıt.
- [ ] **7.2** Motor sesi: hıza göre pitch/volume, araç başına farklı motor loop'u. Başlatma ve kapatma sesleri.
- [ ] **7.3** Çarpma sesleri (şiddete göre hafif/orta/ağır, nesne türüne göre), el freni ve lastik sesi, başarı ve başarısızlık jingle'ları, UI tık sesleri.
- [ ] **7.4** Menü müziği. Sürüşte müzik yok.
- [ ] **7.5** Parçacık efektleri: lastik dumanı, çarpma kıvılcımı, yıldız parlaması. `ParticlePack` içinden uygun dosyaları seç ve bağla.
- [ ] **7.6** Sekme arka plana geçince oyun ve sesin durması (`OnApplicationFocus` + `Time.timeScale` + `AudioListener.pause`).

## AŞAMA 8: Menü, ilerleme ve kayıt

- [ ] **8.1** Kayıt sistemi: yerel kayıt (seviye yıldızları, kilitler, para, açık araçlar, ayarlar, kamera seçimi). Sonradan bulut kaydı eklenebilecek soyut bir yapı kur.
- [ ] **8.2** Ana menü: Oyna, Sınıflar, Garaj, Başarımlar, Liderlik, Ayarlar. Yeni oyuncu doğrudan Seviye 1'e girsin.
- [ ] **8.3** Sınıf ve seviye seçim ekranı: kilit durumu, yıldızlar, sınav seviyesi vurgusu, sınıf rozeti. Seviyeler sırayla açılsın, bir sınıfı bitirmek sonrakini açsın.
- [ ] **8.4** Ayarlar ekranı: müzik/efekt aç-kapat, dil, kamera tercihi.

## AŞAMA 9: Ekonomi, garaj, başarımlar

- [ ] **9.1** Para kazanımı: yıldız sayısına göre. 2x ödül bağlantısı.
- [ ] **9.2** Garaj ekranı: araç önizleme (döndürülebilir model), özellik karşılaştırma, satın alma, seçme. Üç araçla başla, kilitli Vanto/Flash "yakında" olarak görünsün.
- [ ] **9.3** Başarımlar sistemi ve rozet sayfası (örn. hiç çarpmadan 10 seviye, sınıf bitirme rozetleri) ve küçük para ödülleri.

## AŞAMA 10: İçerik üretimi

Seviyeleri 5'er 5'er ürettirmek en verimlisidir. Her partiden sonra test edin.

- [ ] **10.1** Sınıf 1, Seviye 4-10: düz ve dik park, koni ve duvar engelleri, giderek zorlaşan yerleşim.
- [ ] **10.2** Sınıf 1, Seviye 11-19: çapraz park ve daha dar alanlar, karışık engeller.
- [ ] **10.3** Sınıf 1, Seviye 20: sınav seviyesi (bitiş bayrağı ve sınıf rozeti).
- [ ] **10.4** Sınıf 2, Seviye 1-10: çapraz park ve dar alan konularının tanıtımı ve gelişimi.
- [ ] **10.5** Sınıf 2, Seviye 11-19: önceki tüm konular karışık.
- [ ] **10.6** Sınıf 2, Seviye 20: sınav seviyesi.
- [ ] **10.7** Tüm 40 seviyeyi 3 araçla ve iki kamerayla test et. Takılan, imkânsız ya da çok kolay seviyeleri düzelt.

## AŞAMA 11: Yandex Games entegrasyonu

- [ ] **11.1** Yandex Games SDK'nın Unity paketini projeye ekle (bu adımı siz yapın, Claude'a paketin kurulu olduğunu söyleyin).
- [ ] **11.2** `PlatformService` katmanı: editörde sahte, WebGL'de gerçek Yandex çağrıları.
- [ ] **11.3** Ödüllü reklamlar: seviye sonu 2x, başarısızlıkta devam, mağazada deneme/ücretsiz para.
- [ ] **11.4** Geçiş reklamları: 3 seviyede bir ya da 2-3 dakikada bir (hangisi önce gelirse), ilk 3-5 seviyede yok, sadece seviye geçişinde. Ödüllü izlenince sayaç sıfırlansın, reklam sırasında ses kapansın.
- [ ] **11.5** Liderlik tablosu (toplam yıldız), bulut kaydı, dil algılama, giriş isteğe bağlı.
- [ ] **11.6** Yandex oyun yaşam döngüsü olayları (oyun hazır, duraklat/devam).

## AŞAMA 12: Optimizasyon ve yayın

- [ ] **12.1** WebGL build al, boyutu kontrol et (hedef 30-50 MB), gereksiz asset ve dokuları temizle, doku sıkıştırma ve model ayarlarını optimize et.
- [ ] **12.2** Performans: 60 FPS hedefi, draw call azaltma (static batching, GPU instancing), fizik ayarları.
- [ ] **12.3** Tarayıcıda tam test: yükleme süresi, ses, klavye, sekme değiştirme, dil değişimi.
- [ ] **12.4** Yandex yayın gereksinimlerini kontrol et, ikon ve ekran görüntülerini hazırla, taslak olarak yükle.
- [ ] **12.5** Lisans kontrolü: OpenGameArt ve BigSoundBank dosyalarının atıf gereksinimlerini doğrula, gerekiyorsa krediler ekranı ekle.

## AŞAMA 13: Sonraki güncellemeler

- [ ] **13.1 (Güncelleme 1)** Vanto'yu aç, hareketli engeller, süreli seviyeler, paralel park, Sınıf 3'ün 20 seviyesi.
- [ ] **13.2 (Güncelleme 2)** Flash'ı aç, Sınıf 4 ve 5.
