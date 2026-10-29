# Parking School 3D: Game Design Document

Sürüm 1.0 | Platform: Yandex Games (WebGL, yalnızca PC tarayıcı) | Motor: Unity 6.3

## 1. Vizyon

Parking School 3D, seviye bazlı bir 3D park etme oyunudur. Oyuncu direksiyon, gaz ve fren ile aracı sürerek işaretli park alanına park eder. Okul teması yalnızca sunumdadır: bölümler yani seviyeler "Sınıf" olarak gruplandırılır, her sınıfta 20 seviye vardır, her sınıf yeni bir park konusu öğretir. Oyun kısa oturumlara, hızlı başlangıca ve reklam gelirine uygun tasarlanmıştır.

- **Tür:** Arcade-gerçekçi sürüş / park
- **Seviye süresi:** Yaklaşık 30-120 saniye
- **Seviye sayısı:** İlk sürüm 40 seviye, sonraki güncellemelerle seviye sayısı artırılacak.
- **Platform:** Yalnızca PC tarayıcı (Yandex Games)
- **Diller:** Türkçe, İngilizce, Rusça
- **Input System:** New Input System kullanılacak

## 2. Oynanış

**Hedef:** Aracı engellere çarpmadan park alanına yerleştirmek. Araç alanın içinde, yeterince hizalı ve durmuş olmalıdır.

**Çarpma ve yıldız kuralı**

| Çarpma | Sonuç |
| --- | --- |
| 0 | 3 yıldız |
| 1 | 2 yıldız |
| 2 | 1 yıldız |
| 3 | Seviye başarısız |

- Süreli seviyelerde süre dolarsa seviye başarısız olur. Yıldızlar yalnızca çarpmaya bağlıdır.
- Bir çarpmadan sonra kısa bir süre (yaklaşık 1 sn) yeni çarpma sayılmaz. Çok hafif temaslar için minimum şiddet eşiği olur.
- Çarpmada yıldız kırılma animasyonu, çarpılan nesnenin yanıp sönmesi, ses ve hafif kamera sarsıntısı ile geri bildirim verilir.

**Zorluk öğeleri:** sabit engeller (park halindeki araçlar, koniler, duvarlar), hareketli engeller (geçen araçlar, bariyerler), süre sınırı (seçili seviyelerde), farklı park türleri (dik, çapraz, paralel, dar alan). Her öğe önce kolay bir ders seviyesinde tanıtılır. (Oyunun ilk sürümü için tüm bu zorluk öğeleri kullanılmayacak, sadece bazıları kullanılacak.)

## 3. Kontroller ve Kamera

| Kontrol |
| WASD / ok tuşları, Space (el freni), R (yeniden başlat), C (kamera) |

**Kameralar:** 3. kişi (varsayılan) ve kuş bakışı. Seçim kaydedilir. Her seviye iki kamerayla da oynanabilir olmalıdır.

## 4. Seviye Yapısı

- Seviyeler **Sınıflara** ayrılır, her sınıfta 20 seviye olur ve yeni bir konu işlenir.
- Seviyeler sırayla açılır. Sonraki sınıf için önceki sınıfı bitirmek yeterlidir.
- Her sınıfın son seviyesi **sınav** seviyesidir. Bitirince sınıf rozeti verilir.
- Tam sürüm hedefi: 5 sınıf yani 100 seviye.

**Öğretici:** Karaktersiz, ok işaretleri, ikonlar ve çok kısa metinlerle. Seviye 1 engelsizdir ve oyuncuyu hemen oyuna sokar.

## 5. Arabalar ve Ekonomi

- Arabalar oyun içi parayla açılır. 
- Oyunda toplamda 5 araba olacak.
- Araçlar "daha iyi" değil "farklı" hissettirir.

| # | Araç | Tip | His / fark | Çıkış |
| --- | --- | --- | --- | --- |
| 1 | **Pixi** | Küçük sedan (başlangıç) | Kısa, çevik, dar dönüş. Öğrenmesi en kolay. | İlk sürüm |
| 2 | **Sedra** | Spor hatchback | Dengeli, normal uzunluk ve dönüş yarıçapı. | İlk sürüm |
| 3 | **Terra** | SUV/pickup | Geniş ve yüksek, dönüşü daha geniş, daha ağır. Çapraz ve dik parkta hassasiyet gerektirir. | İlk sürüm |
| 4 | **Vanto** | Uzun minibüs | En uzun aks mesafesi. Paralel parkta zor ama tatmin edici. | Güncelleme 1 (Sınıf 3 ile birlikte) |
| 5 | **Flash** | Özel: kompakt spor coupe | Hızlı ivme, hassas direksiyon, kısa fren mesafesi. Hızlı ama hataya az toleranslı. | Güncelleme 2 |

- **Seviye ölçüleri kuralı:** Park alanları, geçişler ve manevra boşlukları Pixi'ye göre değil, **en büyük araca (boyut ve dönüş yarıçapı bakımından en zor olana) imkân tanıyacak şekilde** hesaplanır. Böylece her seviye oyundaki tüm arabalarla tamamlanabilir olur ve sonradan eklenen araçlar (Terra, Vanto) için seviyeleri yeniden düzenlemek gerekmez.
- Bu kural ilk sürümün Sınıf 1 ve Sınıf 2 seviyeleri için de geçerlidir. Vanto o zaman henüz oyunda olmasa bile ölçüler onun boyutuna ve dönüş yarıçapına göre hazırlanır.
- Daha küçük araçlar aynı alanlarda daha rahat hareket eder. Bu fark "daha kolay" değil, aracın doğal karakteri olarak sunulur.
- Referans ölçüler (en büyük araç boyutları, minimum geçiş genişliği, manevra payı) prototip aşamasında belirlenir ve modüler seviye parçalarına işlenir.
- Kurgusal model isimleri kullanılır, gerçek marka lisansı gerekmez.
- Oyun içi para yıldız sayısına göre kazanılır.
- **Başarımlar:** Rozet sayfası (ör. hiç çarpmadan 10 seviye, sınıf bitirme rozetleri). Küçük para ödülü verir.
- **Liderlik tablosu:** Yandex, toplam yıldız sayısına göre. Giriş isteğe bağlıdır.

## 6. Oyundan Nasıl Para Kazanacağız?

**Ödüllü reklamlar** (her zaman oyuncunun isteğiyle):

| Nokta | Teklif |
| --- | --- |
| Seviye sonu | Kazanılan parayı 2 katına çıkar |
| Başarısız seviye | Güvenli konumdan devam et (haklar / süre yenilenir) |
| Araç mağazası | Aracı süreli dene veya ücretsiz para al |

**Geçiş reklamları:**

- 3 seviyede bir **veya** 2-3 dakikada bir, hangisi önce gelirse
- Yalnızca seviyeler arası geçişte. Sürüş sırasında ve başarısızlık sonrasında asla.
- İlk 3-5 seviyede yok. Ödüllü reklam izlenince sayaç sıfırlanır.
- Reklam sırasında ses kapanır. Reklam yüklenmezse oyuncu cezalandırılmaz.

## 7. Görsel, Ses ve Arayüz

- **Stil:** Low-poly, parlak ve renkli. Basit ışık, mümkünse baked veya sahte gölge.
- **Ortam:** Okul otoparkı, sürücü kursu, kampüs yolu.
- **Arayüz:** Büyük, okunabilir butonlar, ağırlıklı ikon kullanımı. Font, Türkçe karakterleri ve Kiril alfabesini desteklemeli. Rusça metin uzunluğu için esnek paneller.
- **Ses:** Menüde hafif müzik. Sürüş sırasında yalnızca motor ve efekt sesleri. Müzik ve efekt ayrı ayrı kapatılabilir. Sekme arka plana geçince oyun ve ses durur.

**Ekran akışı:** Yeni oyuncu doğrudan Seviye 1'e girer. Sonraki girişlerde ana menü açılır (Oyna, Sınıflar, Garaj, Başarımlar, Liderlik, Ayarlar). Seviye sonunda yıldızlar, para, 2x reklam butonu ve sonraki seviye gösterilir.

## 8. Teknik Hedefler

- **Platform:** Unity 6.3, WebGL, Yandex Games SDK (reklam, liderlik, bulut kaydı, dil algılama)
- **Cihaz hedefi:** Orta seviye, normal bilgisayarlar
- **Kare hızı:** 60 FPS hedefi.
- **Build:** Küçük ve hızlı yüklenen (öneri: 30-50 MB civarı). Yandex limitleri yayın öncesi doğrulanır.
- **Fizik:** Arcade-gerçekçi, kararlılık öncelikli.
- **Kayıt:** Yerel kayıt + Yandex hesabı varsa bulut kaydı.
- **Modüler seviye parçaları:** Çok sayıda seviyenin hızlı üretimi için. Parçaların ölçüleri (park alanı, geçiş, dönüş boşluğu) en büyük araca göre hazırlanır (bkz. Bölüm 5).

## 9. Yayın Planı

| Aşama | İçerik |
| --- | --- |
| **İlk sürüm** | Sınıf 1 ve Sınıf 2 (her biri 20 seviye, toplam 40; düz, dik, çapraz park ve dar alanlar), sınıf sonu sınav seviyeleri, 3 araba (Pixi, Sedra, Terra), 2 kamera, klavye kontrolleri, çarpma/yıldız sistemi, ödüllü ve geçiş reklamları, yerel kayıt, TR/EN/RU, hazır low-poly varlıklar, Liderlik tablosu, başarımlar, bulut kaydı |
| **Güncelleme 1** | Sınıf 3 (paralel park, hareketli engeller, süreli seviyeler), toplamda 4 araba (Vanto eklenir) |
| **Güncelleme 2** | Sınıf 4 ve 5, toplamda 5 araba (Flash eklenir) |

**Başarı ölçütleri:** Seviye 1 tamamlama oranı, oturum süresi, ertesi gün geri dönüş, ödüllü reklam kabul oranı, seviye bazlı oyuncu kaybı.
