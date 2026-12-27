# Mağaza formları: hazır cevaplar (v2.0)

27 Aralık 2026. Kodun bugünkü haline göre. Formları sahipler doldurur; beyanın sorumluluğu onlardadır. Bir özellik açılırsa (ölçüm, reklam, hata raporu) ilgili satır değişir.

**Doldurmadan önce bakılacak iki ayar**
- [ ] **Unity'nin kendi veri toplaması.** `ProjectSettings/UnityConnectSettings.asset` içinde motor teşhisi açık görünüyor (`m_EngineDiagnosticsEnabled: 1`), Unity servisleri ise kapalı ve repodaki proje bir Unity Cloud projesine bağlı değil. Build alınan bilgisayarda proje bağlıysa Unity'ye teşhis verisi gidebilir. Build'den önce Unity'de **Project Settings → Services** altında bağlı proje ve veri ayarına bakın; açık kalacaksa aşağıya "Teşhis" satırı eklenir.
- [ ] **Kullanım ölçümü** kapalı mı (`AnalyticsUpload.Enabled`). Bugün kapalı.

## 1. App Store Connect → App Privacy

"Do you or your third-party partners collect data from this app?" → **Yes**. "Tracking" → hiçbir satırda **yok**.

| Veri türü | Toplanıyor mu | Kimliğe bağlı mı | Amaç | Neden |
| --- | --- | --- | --- | --- |
| Contact Info → Email Address | Evet | Evet | App Functionality | Google ile giren oyuncunun e-postası Firebase girişinde durur |
| Contact Info → Name | Evet | Evet | App Functionality | Google adı Firebase girişine iletir |
| Identifiers → User ID | Evet | Evet | App Functionality | Firebase hesap numarası |
| Identifiers → Device ID | Evet | Evet | App Functionality | Bildirim aboneliği için Firebase kurulum numarası ve APNs belirteci. Reklam kimliği değil |
| Purchases → Purchase History | Evet | Evet | App Functionality | Paket ve Altın alımları (mağaza bu sürümdeyse) |
| User Content → Gameplay Content | Evet | Evet | App Functionality | Şirket ve oyun ilerlemesi |
| User Content → Customer Support | Evet | Evet | App Functionality | Oyundan destek e-postası yazılınca |
| Diagnostics → Crash Data | Evet | Hayır | App Functionality | Firebase Crashlytics (`ClientLaunchSwitches.CrashReports` açılırsa). Hesap numarası eklenmez. Anahtar kapalı kalırsa bu satır "Hayır" olur |
| Diagnostics → Other Diagnostic Data | Evet | Hayır | App Functionality | Raporla giden telefon modeli, işletim sistemi, boş bellek. Aynı anahtar |
| Usage Data, Location, Contacts, Browsing, Health, Financial Info, Sensitive Info | **Hayır** | | | Ölçüm kapalı |

## 2. Google Play → Data safety

- Veri topluyor mu: **Evet**. Üçüncü taraflarla **paylaşıyor mu: Hayır** (Google ve Apple hizmet sağlayıcıdır).
- Aktarımda şifreli mi: **Evet**. Oyuncu silinmesini isteyebilir mi: **Evet**; silme adresi: `https://hansaglam.github.io/logisticore-legal/account-deletion/`.

| Veri türü | Zorunlu mu | Amaç |
| --- | --- | --- |
| Personal info → Name, Email address | İsteğe bağlı (Google ile giriş) | Account management |
| Personal info → User IDs | Zorunlu | App functionality, Account management |
| Financial info → Purchase history | İsteğe bağlı | App functionality |
| App activity → Other user-generated content | Zorunlu | App functionality (oyun ilerlemesi, şirket adı) |
| App info and performance → Crash logs, Diagnostics | Zorunlu | App functionality (Firebase Crashlytics; `CrashReports` kapalı kalırsa işaretlenmez) |
| Device or other IDs | Zorunlu | App functionality, Fraud prevention and security (Firebase kurulum numarası) |

- **Reklam kimliği beyanı (Advertising ID):** uygulama kullanıyor mu → **Hayır**. İzin `AndroidManifest.xml` içinde çıkarıldı; yükledikten sonra Play Console'un izin listesinde `AD_ID` görünmemeli.
- **Reklam içeriyor mu:** Hayır.
- **Finansal özellikler:** "My app doesn't provide any financial features". Oyundaki banka kredisi ve LGC kurgusaldır.
- **Uygulama erişimi:** giriş gerekmez. İnceleyene not: "Choose 'Continue as guest' on the first screen."
- **Hedef kitle:** 13 yaş ve üstü. 13 yaş altı işaretlenirse Google'ın aile kuralları da geçerli olur.

## 3. Yaş derecelendirmesi

Google Play (IARC) ve App Store Connect anketleri aynı gerçeklere dayanır:

| Soru | Cevap | Not |
| --- | --- | --- |
| Şiddet, kan, korku, cinsellik, küfür, uyuşturucu, alkol, tütün | Hayır | |
| Kumar ya da taklit kumar | Hayır | Bahis yok. Bazı yol kararlarında şans var ama para yatırılmaz |
| Parayla rastgele içerik (sürpriz kutu) | Hayır | Paketlerin ve Altın'ın içeriği önceden yazar |
| Uygulama içi satın alma | **Evet** | Mağaza bu sürümdeyse |
| Oyuncular arası mesaj, sohbet, paylaşım | Hayır | |
| Oyuncunun yazdığı bir şeyi başkaları görür mü | Hayır | Şirket adını yalnız kendisi görür. Haftalık sıralama gelince cevap değişir |
| Sınırsız internet erişimi, konum paylaşımı | Hayır | |
| Reklam | Hayır | v2.1'de ödüllü reklam gelirse değişir |
| Ebeveyn denetimi, yaş doğrulama | Hayır | |

**Türkiye:** 1 Mayıs 2026'da yayımlanan yasa oyun mağazalarına yaş derecesi yükümlülüğü getiriyor ([Resmî Gazete](https://www.resmigazete.gov.tr/eskiler/2026/05/20260501-1.htm)). İki mağazanın anketini tam doldurmak bunun ilk adımı; bizi ayrıca bağlayan bir şey olup olmadığını hukukçu söylemeli.

## 4. Diğer

| Form | Cevap |
| --- | --- |
| Apple ihracat uyumu (şifreleme) | Oyun yalnız HTTPS kullanır; genelde muaftır. Beyan sahibindir |
| Apple içerik hakları | Üçüncü taraf içerik: yazı tipi, simgeler ve harita verisi; lisanslar `docs/assets-lisanslar.md` |
| Avrupa tüccar bilgisi (Apple ve Google) | Avrupa'da satış yapılacaksa adres, telefon ve e-posta mağazada görünür. Onay haftalar sürebilir |
| Kategori | Oyun → Simülasyon; ikinci: Strateji |
