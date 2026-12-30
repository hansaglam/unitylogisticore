# Vitrin taslakları (14 Aralık)

Uygulama ikonu, açılış ekranı ve mağaza ekran görüntüleri için taslaklar. Hepsi kendi işimiz: `tools/vitrin_gen.py` ile koddan çizildi (Python + Pillow). Dış görsel, clip art veya yapay zekâ servisi kullanılmadı. Yazı tipi Noto Sans Bold (SIL OFL 1.1), renkler oyunun paletinden: `ShellPalette`, `MapHudPalette` ve karayolu turuncusu `MapTransportStyle.RoadOrange`. Bu klasör Unity projesine doğrudan girmez. İkonlar (üç konseptin hepsi, seçim yapılmadan) `tools/copy-app-icons.py` ile `Assets/Game/AppIcon/<A-Dock|B-Monogram|C-Crate>/` altına kopyalanır (İ9); diğer dosyaları sahibi gerektiğinde kendisi kopyalar.

Yeniden üretmek için: `python3 docs/design/vitrin/tools/vitrin_gen.py`. Font bulunamazsa `--font /yol/NotoSans-Bold.ttf` ver. Favori ikon betikteki `FAVOURITE` satırıdır. Değiştirilirse açılış ekranı, Android katmanları ve ekran görüntüsü çerçeveleri de onunla yeniden üretilir.

## Dosyalar

| Dosya | Ne |
| --- | --- |
| `icon/concept-l-road*` | **L, oyunun simgesi (30 Aralık):** turkuaz zeminde L yol ve kırmızı tır. `-kaynak.jpg` Gemini'den gelen resim, `-1024.png` App Store, `-512.png` Google Play. `tools/simge_l.py` üretir |
| `icon/android-adaptive-l/` | L'nin Android katmanları ve maskelerle önizlemesi |
| `icon/concept-a-dock.*` | **A (eski favori):** rampaya geri yanaşan turuncu tır, açık mavi depo, yeşil rampa ışığı |
| `icon/concept-b-monogram.*` | B: "LC" monogramı. C açık mavi bir halka, L ondan çıkan turuncu, kesik çizgili bir yol |
| `icon/concept-c-crate.*` | C: izometrik koli ve etrafında turuncu rota oku |
| `icon/<konsept>.svg` | Vektör kaynak (1024×1024) |
| `icon/<konsept>-1024.png` | App Store ikonu: 1024×1024, alfa kanalı yok, köşeler düz |
| `icon/<konsept>-512.png` | Google Play ikonu: 512×512, 32-bit PNG, tam kare |
| `icon/preview-small-sizes.png` | Üç konsept 180/120/60/40 px boyutlarında, yuvarlatılmış kare ve daire maskeyle |
| `icon/android-adaptive/background-432.*` | Android uyarlanabilir ikon arka planı: 108 dp = 432 px (xxxhdpi), lacivert degrade |
| `icon/android-adaptive/foreground-432.*` | Ön katman (saydam): işaret, ortadaki 66 dp (264 px) güvenli dairenin içinde |
| `icon/android-adaptive/monochrome-432.png` | Tek renk katman (Android 13+ temalı ikon). Beyaz; rampa açıklığı ve tekerlekler oyuk |
| `icon/android-adaptive/preview-masks.png` | Katmanlar üst üste. Kırmızı: 66 dp güvenli daire. Beyaz: 72 dp görünür alan. Yanında daire ve yuvarlatılmış kare maske |
| `splash/splash-2868x1320.*`, `splash/splash-1920x1080.*` | Açılış ekranı taslağı: işaret ve "LogistiCore" yazısı, oyunun arka plan renginde (`#070E18`) |
| `splash/logo-mark-1024.*` | Yalnız işaret, saydam zemin (Unity Splash "Logos" sprite'ı veya iOS Launch Screen görseli) |
| `splash/logo-lockup-2048x640.*` | İşaret ve yazı yan yana, saydam zemin |
| `screenshots/captions.csv` | 8 karenin açıklama yazıları (tr/en/de) ve hangi ekranın çekileceği |
| `screenshots/templates/frame-NN-<boyut>.png` | Boş çerçeveler: 2868×1320, 2796×1290, 2752×2064 (iPad), 1920×1080. Turuncu çizgi güvenli kenar, koyu alan cihaz görüntüsünün yeri |
| `screenshots/previews/frame-NN-<dil>.png` | Açıklama yazısıyla 1920×1080 düzen önizlemesi (tr/en/de) |
| `screenshots/svg/frame-NN-<dil>-2868x1320.svg` | Düzenlenebilir çerçeve, yazısı dile göre |
| `tools/vitrin_gen.py` | Hepsini üreten betik. `compose` komutu gerçek görüntüyü çerçeveye yerleştirir |

## Ekran görüntüsü planı

| # | Çekilecek ekran (cihazda) | tr | en | de |
| --- | --- | --- | --- | --- |
| 01 | Dünya haritası, Türkiye'ye yakın, çizilen bir karayolu rotası | Lojistik şirketini kur | Build your logistics company | Baue dein Logistikunternehmen auf |
| 02 | Tesis: rampaya yanaşan tır, çalışan forklift | Tesisini büyüt | Grow your facility | Erweitere deinen Standort |
| 03 | Sözleşmeler sekmesi, ödüllü yurt içi sözleşmeler | Her şehirden sözleşme al | Take contracts from every city | Nimm Aufträge aus jeder Stadt an |
| 04 | Harita: iki şehir arasında yolda teslimat tırı | Türkiye'nin dört bir yanına teslimat yap | Deliver across Türkiye | Liefere quer durch die Türkei |
| 05 | Tesis inşa paneli: ek rampa, soğuk oda | Rampa ve soğuk oda ekle | Add ramps and cold rooms | Baue Rampen und Kühlräume |
| 06 | Filo sekmesi: tırlar, sürücüler, dorseler | Filonu genişlet | Expand your fleet | Vergrößere deine Flotte |
| 07 | Günlük ödül paneli, ödül alınırken | Her gün ödülünü topla | Collect daily rewards | Hol dir tägliche Belohnungen |
| 08 | Şirket sekmesi: Şirket Puanı ve seviye | Şirket Puanını yükselt | Raise your Company Score | Sammle Firmenpunkte |

v2.0'da olmayan şeyler gösterilmez: haftalık sıralama, reklamlı ödüller, Altın satın alma, yurt dışı rotalar. Görüntüde yalnız kurgusal markalar olmalı. Sahte "1 numara" gibi sıralama iddiaları yazılmaz.

## Mağaza gereksinimleri (12 Aralık 2026'da kontrol edildi)

**App Store**, kaynak: [Screenshot specifications](https://developer.apple.com/help/app-store-connect/reference/app-information/screenshot-specifications)
- Sayfa artık inç yerine cihaz grubu adlarını kullanıyor. "iPhone with Dynamic Island (large display)" grubunun yatay boyutları 2868×1320, 2796×1290 ve 2736×1260. Bu grup yoksa "iPhone with Face ID (large display)" (6,5") zorunlu olur: 2778×1284 veya 2688×1242. Daha küçük cihazlar için App Store Connect büyük görüntüleri kendisi küçültür. Hangi alanın zorunlu olduğunu yükleme ekranında doğrulayın: sayfanın bu kısmı özetten okundu.
- Her boyut için 1–10 görüntü. Biçim .png, .jpg veya .jpeg. **Alfa kanalı ve saydamlık olamaz.** Bu klasördeki çerçeveler ve `compose` çıktısı RGB'dir.
- **iPad:** projede `targetDevice: 2` (iPhone + iPad) ayarlı. Bu durumda 13" iPad görüntüleri de istenir (yatay 2752×2064 veya 2732×2048). Ya iPad'de çekim yapılır ya da Player Settings'te yalnız iPhone seçilir. Karar sahibindir. Canlı uygulama yalnız iPhone'dur (`docs/release/build-ve-yayin.md` bölüm 2); öneri v2.0'da yalnız iPhone.
- İkon: 1024×1024, saydamlık yok, köşeler düz (Apple yuvarlar). Kaynak: [HIG App icons](https://developer.apple.com/design/human-interface-guidelines/app-icons), [Add an app icon](https://developer.apple.com/help/app-store-connect/manage-app-information/add-an-app-icon). HIG sayfası otomatik okunamadı, ölçüler bilinen kurala göre yazıldı. Tarayıcıda bir kez bakın.

**Google Play**, kaynaklar: [Add preview assets](https://support.google.com/googleplay/android-developer/answer/9866151), [Icon design specifications](https://developer.android.com/distribute/google-play/resources/icon-design-specifications)
- İkon: 512×512, 32-bit PNG, sRGB, en fazla 1024 KB. Tam kare yüklenir, köşe yuvarlamayı ve gölgeyi Play ekler. Zemin saydam olmamalı.
- Telefon görüntüleri: 2–8 adet, PNG veya JPEG, her biri en fazla 8 MB. Her kenar 320–3840 px arasında olmalı, uzun kenar kısa kenarın en çok 2,3 katı olabilir. Oyunlar için öneri: en az 3 adet yatay 16:9, en az 1920×1080. iPhone'un 2868×1320 oranı (2,17) Play sınırının içinde kalır, ama Play için 1920×1080 çerçeve kullanılmalı.
- Öne çıkan görsel (feature graphic): 1024×500, JPEG veya 24-bit PNG, alfa yok. Mağaza kaydı için zorunlu. Taslağı burada yok; lockup'tan üretilebilir.

**Android uyarlanabilir ikon**, kaynak: [Adaptive icons](https://developer.android.com/develop/ui/views/launch/icon_design_adaptive)
- Katmanlar 108×108 dp. Güvenli alan ortadaki 66×66 dp; her kenardan 18 dp maskeye gider. Logo 48 dp'den küçük, 66 dp'den büyük olmamalı. Tek renk katman isteğe bağlıdır (Android 13+ temalı ikonlar).

## Sahibin adımları

1. `icon/preview-small-sizes.png` dosyasına bakıp konsepti seçin. Favori A'dan farklıysa betikteki `FAVOURITE` değerini değiştirip betiği yeniden çalıştırın (Pillow gerekir), sonra `python3 -I tools/copy-app-icons.py`: Android katmanları yeni favorinin klasörüne taşınır.
2. **iOS ve Android ikonu (İ9):** Unity'de **LogistiCore → Release → Apply App Icon → A (Dock) / B (Monogram) / C (Crate)**. Onaydan sonra iOS'un bütün ikon alanlarına `ios-marketing-1024.png`, Android Legacy ve Round alanlarına `android-legacy-512.png`, Adaptive alanlarına (yalnız favoride var) `android-adaptive-background/foreground-432.png` atanır. Unity diğer boyutları bunlardan üretir. Ayrıntı `docs/release/build-ve-yayin.md` bölüm 4b.
3. Sonra **LogistiCore → Release → Check Release Settings** ile iki ikon satırının OK olduğuna bakın ve `ProjectSettings.asset` farkını commit edin.
4. **Açılış ekranı:**
   - Player Settings → Splash Image → Splash Screen. Background Color `#070E18`, Logos listesine `logo-lockup-2048x640.png` veya `logo-mark-1024.png` (Sprite olarak içe aktarılır), Draw Mode "All Sequential".
   - "Show Unity Logo" kapatılabilir. Unity 6'da Personal planda kapatılabildiği duyurulmuştu; lisansınızda bir kez doğrulayın.
   - iOS: Player Settings → iOS → Splash Image → Launch Screen. Type "Image and background (relative size)", Landscape Image `logo-lockup-2048x640.png`, Background Color `#070E18`, Fill percentage ~60.
   - Tam ekran görsel isteniyorsa `splash-*.png` Background Image olarak verilebilir.
5. **ProjectSettings:** bu değişiklikler `ProjectSettings.asset` dosyasına yazılır. Ajanlar bu dosyayı commit etmez. Commit ederken bulut proje kimliği ve organizasyon satırlarını dışarıda bırakın.
6. **Ekran görüntüleri:**
   - Cihazda yatay tutup tabloda yazan ekranı açın. Gerçek oyun verisi kullanın, geliştirme menüsü görünmesin. Sistem durum çubuğunu temiz tutun.
   - Görüntüyü yerleştirmek için: `python3 docs/design/vitrin/tools/vitrin_gen.py compose --frame 01 --lang tr --size 2868x1320 --shot cekim.png --out cikti/01-tr.png`. iPhone için 2868x1320 veya 2796x1290, iPad için 2752x2064, Play için 1920x1080 kullanın.
   - Çekim, en/boy oranı korunarak koyu alanı dolduracak kadar büyütülür, taşan kenarları ortadan kırpılır. Çerçeve oranındaki bir cihazdan çekmek kırpmayı önler.
7. Yüklemeden önce: PNG'lerde alfa yok (App Store), Play dosyaları 8 MB altında, ikon 1024 KB altında.

## Google Play tanıtım görseli (1024×500), plan

Henüz üretilmedi: sahibinin ikon seçimini bekliyor (İ8). İkon seçilince:
1. `tools/vitrin_gen.py`'deki `FAVOURITE` seçilen konsepte ayarlanır.
2. Betiğe bir `feature` çıktısı eklenir: 1024×500, RGB (alfa yok), 24-bit PNG ve JPEG. Zemin oyunun arka plan rengi (`#070E18`) ve hafif harita dokusu. Solda işaret ve "LogistiCore" yazısı (lockup), sağda yolda turuncu tır silueti. Yazı yalnız marka adı, böylece tek görsel üç dilde de kullanılabilir.
3. Önemli içerik ortadaki güvenli alanda tutulur, kenarlara küçük yazı konmaz (Play görseli bazı yerlerde kırpar ve üstüne oynat düğmesi koyabilir).
4. Çıktı `feature/feature-1024x500.png` olarak bu klasöre yazılır, kaynak SVG yanında durur. Dış görsel kullanılmaz; yeni bir varlık girerse `docs/assets-lisanslar.md`'ye satır eklenir.
