# v2.0 son test listesi

Sahip kararı (22 Aralık): her işte tam koşu yapılmaz. Bir işte denenmeyen her şey buraya yazılır ve v2.0 işleri bitince bir kez, topluca denenir.

## Tam koşular
- [ ] EditMode ve PlayMode testlerinin tamamı (`MapTopHudTests.ProtectedFiles` bilinen kırmızı)
- [ ] Backend: `npm run validate` (`routeChoiceV3.emulators` ara sıra rastgele düşer; önce yeniden koş)
- [ ] iOS ve Android build'i

## Ekran ölçeği (`110bf4a`)
- [ ] Son düzeltmelerden sonra 1920×1080, 2400×1080 ve 2532×1170 görüntüleri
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
- [ ] 1920×1080 ve 2400×1080: Mağaza, onay penceresi, kutlama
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
- [ ] 1920×1080, 2400×1080 ve çentikli telefon: personel ekranı, kazanç kartı, Tesis'teki düğme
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
- [ ] 1920×1080, 2400×1080 ve çentikli telefon: hedef kartı, Şirket, Günlük ödüller
- [ ] Almanca ve İngilizce metinlerin üç ekranda sığması
- [ ] Oturum açıkken yerel emülatörle: hedef sırası, tır fiyatı ve XP çizgisi sunucudan geliyor, demo değeri hiç görünmüyor (testle denendi)
- [ ] Hedefin gerçek oyunla tamamlanıp yenisine geçmesi (görüntü örnek verilerle çekildi)
- [ ] Kartın rehber, ilk açılış, karar şeridi, varış şeridi, tır kartı ve kazanç kartında gizlenmesi (oyunda yalnız İşler paneliyle denendi)
- [ ] Karttan personel, Mağaza, şehir ve rampa ekranlarının açılması (oyunda yalnız İşler denendi)
- [ ] Gerçek telefonda kartın yanından haritayı sürüklemek ve şehir seçmek
- [ ] Günlük ödülde "Al" ve giriş ödülü sonrası görünüm (alındı durumu)
- [ ] Tam test koşusu (Unity)
