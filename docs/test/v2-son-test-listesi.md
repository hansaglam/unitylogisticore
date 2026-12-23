# v2.0 son test listesi

Sahip kararı (22 Aralık): her işte tam koşu yapılmaz. Bir işte denenmeyen her şey buraya yazılır ve v2.0 işleri bitince bir kez, topluca denenir.

## Tam koşular
- [x] EditMode ve PlayMode testlerinin tamamı — 23 Aralık gecesi: EditMode 2261/2265 (kalan 4'ü düzeltmeden ya da 844×390 görünümden sonra tek tek yeşil), PlayMode 28/28. Oyun görünümü 844×390 iken koş
- [x] Backend: `npm run validate` — 23 Aralık: birim 422/422 (1 atlandı), emülatör 226/230 (3 atlandı, 1 kırmızı: `upcomingEvent.emulators`; test rastgele oyuncu ve en çok 6 havuzla uygun teklif arıyor, tek başına yeşil). Unity Play modundayken koşma: işlevler zaman aşımına düşer
- [ ] iOS ve Android build'i

## Ekran ölçeği (`110bf4a`)
- [x] Son düzeltmelerden sonra 1920×1080, 2400×1080 ve 2532×1170 görüntüleri (Mağaza, araç ve şoför seçimi, personel, kazanç kartı, hedef kartı, Şirket, Günlük ödüller, ödül kartı) — 23 Aralık gecesi, Türkçe ve Almanca
- [ ] Almanca ve İngilizce: rota kartları, yol uyarısı, günlük görevler, Ayarlar
- [ ] Gerçek telefonda dokunma alanları ve çentik payı

## Teslimat ödülünü alma
- [ ] 1920×1080 ve 2400×1080: varış şeridi, İşler satırı, tır kartı, sonuç kartı
- [ ] Almanca ve İngilizce metinlerin sığması (şerit, "Yeni iş bul", bağlantı koptu notu)
- [ ] Unity istemcisinden yerel emülatöre gerçek ödül alma (komut betikle, istemci akışı sahte yanıtlarla denendi)
- [ ] Gerçek telefonda ağ kesikken "Ödülü al", sonra bağlantı gelince yeniden dokunma
- [ ] Depo bonusu, soğuk zincir ve hız primi birlikteyken kartın sığması
- [ ] Şeridin rehber ve ilk açılış ekranlarında gizlendiğinin oyunda görülmesi
- [ ] Karar şeridi ve varan tır aynı andayken sıralama
- [ ] Üç ve daha çok ödül (demoda iki tır var)
- [ ] Uçan paraların gerçek telefonda akıcılığı

## Mağaza: tır + şoför alımı
- [x] 1920×1080 ve 2400×1080: Mağaza (16:9'da ad ve fiyat kesiliyordu, düzeltildi) — 23 Aralık gecesi, Türkçe ve Almanca
- [x] 1920×1080 ve 2400×1080: "bakiye yetmiyor" satırı, Türkçe ve Almanca (23 Aralık)
- [x] Mağaza kapatılıp yeniden açılınca başlık ve yazı boyları (üst üste biniyor ve küçülüyordu; düzeltildi, `TheShopOpenedAgain_…` testi)
- [ ] 1920×1080 ve 2400×1080: onay penceresi, kutlama
- [ ] Almanca ve İngilizce metinlerin sığması (onay penceresindeki hata satırı, kutlama düğmeleri)
- [ ] Unity istemcisinden yerel emülatöre gerçek alım (komut betikle, istemci akışı sahte yanıtlarla denendi; istemcide izin kuralı bilerek kapalı)
- [ ] Gerçek telefonda ağ kesikken "Satın al", sonra bağlantı gelince yeniden dokunma
- [ ] Teklifin süresi Mağaza açıkken dolunca yeni teklifin gelmesi
- [ ] Üçüncü tır paketinden sonra Mağaza'da yalnız şoför kalması (oyunda)
- [ ] Yalnız şoför alımının kutlaması

## Her tır işe çıkabilir
- [ ] 1920×1080, 2400×1080 ve çentikli telefon: "Araç ve şoför" adımında uzun liste (6 ve daha çok araç)
- [ ] Almanca ve İngilizce: "Bu işe uygun değil" ve "başka işte" satırlarının sığması
- [ ] Unity istemcisinden yerel emülatöre kabul ve yola çıkış (betik ve sahte yanıtlarla denendi; istemcide izin kuralı bilerek kapalı)
- [ ] "Boşta şoförün yok" ve "başka işte" uyarılarının oyunda görülmesi (testle denendi)
- [ ] Mağaza'da yalnız şoför alıp "İş bul" ile başlamak
- [ ] Römork isteyen iş (v2.0'da römork satılmıyor)
- [ ] İki tır yoldayken haritada yol kararı şeridinin ikinci tırı da göstermesi
- [ ] Tam test koşusu (backend ve Unity)

## Personel ve çevrimdışı kazanç
- [x] 1920×1080 ve 2400×1080: personel ekranı, kazanç kartı (Almanca etki satırı kesiliyordu, düzeltildi) — 23 Aralık gecesi, Türkçe ve Almanca
- [ ] Çentikli telefon: personel ekranı, kazanç kartı, Tesis'teki düğme
- [ ] Unity istemcisinden yerel emülatöre işe alma, çıkarma ve toplama (betik ve sahte yanıtlarla denendi; istemcide izin kuralı bilerek kapalı)
- [ ] Giriş yapmış oyuncuda Tesis açılırken "Personel yükleniyor…" ve hata ile "Tekrar dene" (testle denendi)
- [ ] Gerçek telefonda ağ kesikken "Topla" ve "İşe al", sonra bağlantı gelince yeniden dokunma
- [ ] Gerçek telefonda uygulamadan çıkıp 15 dakikadan uzun süre sonra dönünce kartın bir kez açılması, kısa çıkışta açılmaması
- [ ] Kartın ilk açılış, rehber, karar şeridi, varış şeridi ve sonuç kartından sonra sırasını beklemesi (oyunda)
- [ ] Depo müdürü varken dolu kartta yalnız "Süre doldu"
- [ ] "Önceden biriken" satırı (personel değiştikten sonra toplama)
- [ ] PlayMode testleri: demo kartı sekme geçişi ve iş akışı testlerini kesmiyor mu
- [ ] Tam test koşusu (backend ve Unity)

## Sonraki hedef kartı, Şirket ve Günlük ödüller
- [x] 1920×1080, 2400×1080 ve 2532×1170: hedef kartı, Şirket, Günlük ödüller (Almanca "Abholen" 16:9'da kesiliyordu, düzeltildi) — 23 Aralık gecesi, Türkçe ve Almanca
- [ ] Çentikli telefon: hedef kartı, Şirket, Günlük ödüller
- [ ] İngilizce metinlerin üç ekranda sığması (Almanca denendi)
- [ ] Oturum açıkken yerel emülatörle: hedef sırası, tır fiyatı ve XP çizgisi sunucudan geliyor, demo değeri hiç görünmüyor (testle denendi)
- [ ] Hedefin gerçek oyunla tamamlanıp yenisine geçmesi (görüntü örnek verilerle çekildi)
- [ ] Kartın rehber, ilk açılış, karar şeridi, varış şeridi, tır kartı ve kazanç kartında gizlenmesi (oyunda yalnız İşler paneliyle denendi)
- [ ] Karttan personel, Mağaza, şehir ve rampa ekranlarının açılması (oyunda yalnız İşler denendi)
- [ ] Gerçek telefonda kartın yanından haritayı sürüklemek ve şehir seçmek
- [ ] Günlük ödülde "Al" ve giriş ödülü sonrası görünüm (alındı durumu)
- [ ] Tam test koşusu (Unity)

## Eski oyuncu ve Kurucu ödülü
- [x] Yerel emülatör: `backend/tests/founder.emulators.test.mjs` 9/9
- [x] Karşılama kartının ve rozetin üç dilde sığması (test, 844×390, 1920×1080, 2532×1170)
- [x] Unity istemcisinden yerel emülatöre: misafir girişi → ad → Kurucu karşılaması (30.000 LGC) → merkez; ardından iş kabulü, sevkiyat, ödül, tır alımı, işe alma, kazanç toplama. Tutarlar sunucu kayıtlarıyla aynı (23 Aralık, 844×390)
- [ ] Aynı akışta rehberin merkezden sonra açılması (bu bilgisayarda daha önce görülmüş sayıldığı için açılmadı)
- [ ] Gerçek telefonda karşılamanın yalnız bir kez açılması
- [ ] Canlıya geçişte madde 3.13
