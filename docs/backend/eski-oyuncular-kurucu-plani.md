# Eski oyuncular ve Kurucu ödülü: plan

23 Aralık 2026. **Onaylandı, yerel emülatörde uygulandı.** Canlı projeye bağlanılmadı; canlıya geçiş maddesi 3.13.

**Sahip kararı (23 Aralık):** Eski oyunun kaydı olan oyuncu v2.0'da sıfırdan başlar ve bir kez **+15.000 LGC** ile **Kurucu rozeti** alır. Altın yok (v2.1'de ayrıca).

**25 Aralık'ta değişti:** ödüle **50 Altın** eklendi (5 şehir). Aynı hak, aynı tek sefer, aynı transaction; ayar belgesine `gold` alanı gelir ([ECONOMY_CONTRACT](../api-contracts/ECONOMY_CONTRACT.md) "Kurucu ödülü"). Karşılama metnine Altın eklenecek. Henüz uygulanmadı.

**Sahip cevapları (23 Aralık):** Kesim tarihi canlıya geçiş anıdır; sunucu ayarıdır, canlı değerini geçiş günü sahipler yazar. (30 Aralık'ta değişti: canlı değeri 28 Şubat 2027 gününün sonu.) Değer yoksa ödül verilmez, oyuncu yine oynar. Kurucu parası Şirket Puanı'na sayılmaz. Google/Apple girişi canlı geçişte açılır: bölüm 5'te (a) geçerli, (b) yok.

## Kısaca

- Eski kayıt (`users/{uid}`) şirket kurmayı engellemez; okunur, değiştirilmez.
- Hak, belgenin **Firestore'daki oluşturulma zamanına** bakılarak belirlenir. Belgenin içindeki hiçbir alana güvenilmez.
- Ödül, şirketin ekonomisi ilk kurulurken aynı işlemde yazılır: ayrı düğme ve ayrı komut yok.
- **En büyük risk kodda değil, kimlikte:** eski uygulamadaki misafir oturumu yeni uygulamaya geçmeyebilir (bölüm 5).

## Bugünkü durum

- `company.ts` `readFoundation` şunlardan biri varsa `MIGRATION_REQUIRED` verir: `users/{uid}`, `users/{uid}/serverState/current`, `v2MigrationRecords/{uid}`, oyuncu ya da şirket belgesinde `migration` ile başlayan alan.
- Hemen her okuma ve komut `readFoundation`'dan geçer. Bu yüzden eski oyuncu yalnız şirket kuramamakla kalmaz, hiçbir ekranı okuyamaz.
- Eski kurallar (`logisticoreyeni/firestore.rules`): oyuncu kendi `users/{uid}`, `saves/*` ve `meta/*` belgelerini **doğrudan yazıp silebilir**; `serverState/*` yalnız sunucudan yazılır.

## 1. Sıfırdan başlama

| Bulunan | Bugün | Plan |
|---|---|---|
| `users/{uid}` ve/veya `serverState/current` | Durdurur | **Durdurmaz.** Hak hesabı için yalnız zamanı okunur |
| `v2MigrationRecords/{uid}` | Durdurur | Aynı: `MIGRATION_REQUIRED` |
| Oyuncu/şirket belgesinde `migration*` alanı | Durdurur | Aynı: `MIGRATION_REQUIRED` |
| Eski belgenin içindeki `migration*` alanları | Bakılmaz | Bakılmaz (eski oyunun kendi iç geçişi) |

- Eski para, seviye ve filo okunmaz, çevrilmez, v2'ye taşınmaz. v2 `users/` altına hiç yazmaz.
- **Diğer komutlar:** değişiklik tek yerde (`readFoundation`) olduğu için hepsi kendiliğinden açılır; sahiplik, kimlik ve şirket tutarlılığı kontrolleri aynı kalır.
- **Hesap silme:** `deleteMyAccount` `users/{uid}` ağacını zaten siler; değişmez. "Eski kayıt silinmez" kuralının tek istisnası oyuncunun kendi silme isteğidir. Şirket altında duran Kurucu kaydı da birlikte silinir. Yeni hesap yeni UID alır, yeniden ödül almaz.
- Eski oyunun `users/` dışındaki koleksiyonları (kullanıcı adı, sıralama, ilanlar) bu planın dışında; canlı geçiş listesi 3.6'da.

## 2. Kurucu ödülü

**Hak:** `users/{uid}` ya da `users/{uid}/serverState/current` var **ve** var olanlardan en az birinin sunucu oluşturma zamanı (`DocumentSnapshot.createTime`) kesim tarihinden önce. Kesim tarihi sunucu ayarıdır: `v2WorldConfig/founder_reward` (`cutoffAt`, `amount`, `currency`, `scale`). Canlı değeri **canlıya geçiş anı**. Belge yoksa ödül yok; belge bozuksa eski oyuncunun kurulumu hiçbir şey yazmadan durur, düzeltilince devam eder.

**Verilme:** `initializeCompanyEconomy` içinde, tek transaction'da:

1. Mevcut başlangıç satırı: `initialization`, +15.000, bakiye 15.000.
2. Hak varsa **tek ek satır:** `founder_reward`, +15.000, bakiye 30.000. XP 0.
3. Tek kullanımlık kayıt: `claims/founder_v2`.

- **Bir kez:** kaynak adı sabit, belgeler `create` ile yazılır, şirket kimliği UID'den türer. Tekrar, çift dokunuş ve eşzamanlı istek ikinci satır yazamaz.
- **Yarım kalmaz:** ekonomi ve ödül birlikte yazılır ya da hiçbiri yazılmaz. İstemci tutar göndermez, para komutu otomatik yeniden denenmez.
- 15.000 aynı sunucu ayarındadır (`amount`), istemciye yazılmaz.
- Ekonomisi zaten kurulmuş şirkete sonradan ödül verilmez. v2 canlıda olmadığı için böyle bir oyuncu yok; kural ilk canlı günden önce açık olmalı.

**Şirket Puanı (karar: sayılmaz):** Puanın finans kısmı en yüksek net değere bakar, başlangıç olarak 15.000 sayar. Düşülmeseydi ödül ilk puan olayında yaklaşık **355 puan** getirirdi (7×√30.000 − 7×√15.000). Puan için net değerden Kurucu tutarı düşülür. Bu parayla alınan tır, her alım gibi varlık puanı verir.

**Rozet:** `getMyCompanyState` yanıtına yalnız Kurucu oyuncuda `founder: { grantedAt, amountMinor, currency, scale }` eklenir; kaynağı ödülün defter satırı (`founder_reward`). Şirket belgesine alan **eklenmez**, çünkü okuma beş sabit alan dışında bir şey görürse şirketi geçersiz sayar. v2.0'da rozet Şirket ekranında adın yanında görünür. Sıralama tablosundaki yeri v2.1.

## 3. Kötüye kullanım

| Risk | Çözüm |
|---|---|
| Karardan sonra eski uygulamayla kayıt açıp ödül almak | Oluşturma zamanı kesimden sonra: ödül yok |
| Belgeye sahte tarih yazmak | Belge alanları okunmaz; `createTime`'ı istemci yazamaz |
| Belgeyi silip yeniden oluşturmak | Zaman yenilenir, yalnız hak kaybedilebilir. `serverState/current` duruyorsa hak korunur |
| Hesabı silip yeniden ödül almak | Yeni UID, eski kayıt yok |
| Kesimden önce açılmış birden çok hesap | Her hesap kendi şirketine alır; hesaplar arası para aktarımı yok. Kabul edilir |

- "Kayıt var mı" kontrolü tek başına yetmez. Yalnız `serverState`'e bakmak daha katıdır ama bu kaydı olmayan gerçek oyuncuyu dışarıda bırakabilir; kaç kişi olduğu bilinmiyor.
- **Dikkat:** Firestore yedekten geri yüklenir ya da kayıtlar kopyalanırsa oluşturma zamanı yenilenebilir. Canlı geçişte eski `users` verisi taşınmaz; gerekirse önce hak listesi çıkarılır.
- Kapalı yeni kurallar doğrudan yazmayı bitirir; kesim tarihi o güne kadarki açığı kapatır.

## 4. İlk açılış metni

Ekonomi kurulduktan sonra, yalnız yanıtta `founder` varsa bir kez gösterilir. Tutar sunucudan gelir (`{0}`).

| | Başlık | Metin | Düğme |
|---|---|---|---|
| tr | Tekrar hoş geldin, Kurucu! | LogistiCore baştan yapıldı, bu yüzden herkes sıfırdan başlıyor. İlk oyuncularımızdan olduğun için {0} ve Kurucu rozeti senin. | Başla |
| en | Welcome back, Founder! | LogistiCore has been rebuilt, so everyone starts fresh. As one of our first players, you get {0} and the Founder badge. | Start |
| de | Willkommen zurück, Gründer! | LogistiCore wurde neu gebaut, deshalb fangen alle von vorn an. Als Dank an unsere ersten Spieler bekommst du {0} und das Gründer-Abzeichen. | Los geht's |

"Bir kez" bilgisi cihazda tutulur; uygulama silinip kurulursa metin yeniden görünebilir, ödül yeniden verilmez.

## 5. Kimlik riski: eski oyuncu tanınabilecek mi?

Hak UID'ye bağlıdır. Eski uygulama (React Native, Firebase JS SDK) oturumu kendi yerel deposunda (AsyncStorage) saklar; Unity'deki Firebase başka bir depo kullanır. Bu yüzden:

- **Misafir oynayanlar:** güncellemeden sonra büyük olasılıkla yeni bir misafir UID alır. Sunucu eski kaydı göremez, ödül verilmez. Cihazda doğrulanmadı.
- **Google/Apple bağlayanlar:** aynı hesapla girince aynı UID gelir. Ama v2.0'da giriş arayüzü (`AccountFeatures.SignIn`) varsayılan olarak kapalı.
- Oyuncu önce misafir şirket kurup sonra giriş yaparsa UID değişebilir; giriş seçeneği şirket kurulmadan **önce** gelmeli.

Seçenekler: (a) girişi açıp ilk açılışta "Daha önce oynadın mı? Giriş yap" demek; misafirler ödül alamaz. (b) Buna ek olarak eski uygulamanın oturumunu cihazdan okuyup taşımak; iki platformda yerel kod ve ayrı güvenlik incelemesi ister. **Karar: (a).** Giriş canlı geçişte açılır; (b) yapılmaz. Bağlamamış eski misafirler büyük olasılıkla ödül alamaz.

## 6. Değişecek sözleşmeler ve testler

**Sözleşmeler (koddan önce):** `COMPANY_CONTRACT` (migration kapısı, `founder` alanı), `ECONOMY_CONTRACT` (`founder_reward` satırı, başlangıç sonucu), `COMPANY_SCORE_CONTRACT` (ödül puan vermez), `ACCOUNT_CONTRACT` (Kurucu kaydı silinir). Genel kapıdan söz eden `FACILITY`, `STAFF`, `OFFLINE_EARNINGS` ve benzerlerinde hata kodu aynı kalır.

**Beklentisi değişen test (onaylı):** `backend/tests/emulators.test.mjs` içindeki `legacy:true` ve `legacyState:true` satırları artık "şirket kurulur" bekliyor. `bank.emulators.test.mjs` taşıma işaretini denediği için aynı kaldı. **Planda gözden kaçan, 23 Aralık onayıyla güncellenen:** `logistics`, `contracts`, `deliveries` ve `commerce` emülatör testlerindeki "eski kayıt varsa komut reddedilir" adımı kalktı; eski kayıt artık sıradaki başarılı komut boyunca yerinde duruyor ve sonra birebir aynı olduğu denetleniyor. Taşıma işareti reddi dördünde de aynı kaldı.

**Yeni testler:**
- Eski kayıtla şirket kurulur, eski belge bayt bayt aynı kalır.
- Yarım taşıma işareti, eski kayıt olsa da durdurur.
- Kesimden önce: 30.000 LGC, iki defter satırı, bir claim. Kesimden sonra ve kaydı olmayan: 15.000, tek satır.
- Belgeye sahte eski tarih yazmak hak vermez; sil-yeniden oluştur hak vermez.
- Sekiz eşzamanlı istek ve aynı anahtarla tekrar: tek ödül.
- Ödül puan vermez, XP vermez; hesap silme her şeyi siler.
- Unity: rozet yalnız `founder` varken; metin en/tr/de sığar; alan yoksa hiçbir şey görünmez.

Emülatörde oluşturma zamanı geriye alınamaz; kesim tarihi testte dışarıdan verilir, istekten asla okunmaz.

## 7. Canlı geçiş listesi

`docs/release/canli-gecis-kontrol-listesi.md` madde 3.13 olarak eklendi (zorunlu).
