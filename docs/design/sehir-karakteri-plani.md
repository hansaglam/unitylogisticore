# Şehir karakteri planı (v2.0)

24 Aralık 2026 · **Durum: sahibin onayı alındı (24 Aralık).** Karar: [yil-sonu-plani.md](yil-sonu-plani.md) "24 Aralık kararları".

## Onaylanan kararlar

- Sıklık %50.
- Yeni yük türü "Kuru gıda"; ücreti diğer kuru yüklerle aynı kuralda.
- Tablo iki değişiklikle kabul edildi: Mersin'in kuru yükü Kuru gıda (bakliyat işleme ve ihracatı), Samsun'unki Makine parçası (yedek parça, tıbbi alet). İkisi de kaynaktan kontrol edildi.
- Öne çıkan yükler hem şehir panelinde hem merkez seçme ekranında görünür.
- "Bölgesel talep" v2.1'deki "şehrin ihtiyacı"na bağlandı.

## Ne değişiyor

Bugün yük, şehre bakılmadan rastgele çekiliyor. Bundan sonra her şehrin bir öne çıkan kuru yükü ve bir öne çıkan soğuk yükü olur; o şehirden **çıkan** işlerde bunlar daha sık gelir. Rota, ücret, XP, gider, süre ve depo bonusu değişmez: ücret yükün türüne bağlı değildir.

## Sıklık (%50)

- Kuru işte öne çıkan yük %50, diğer beş tür %10'ar. Bugün beş türün her biri %20.
- Soğuk işte öne çıkan yük %50, diğer üç tür yaklaşık %17'şer. Bugün dört türün her biri %25.

Sunucunun kendi iş üretimiyle 81 merkez × 24 yenileme (9.720 teklif) üzerinde hesap:

| | Bugün | %40 | %50 | %60 |
| --- | --- | --- | --- | --- |
| Merkezden çıkan işlerde öne çıkan yük (yenileme başına ortalama) | 0,57 | 1,27 | 1,58 | 1,90 |
| En az bir öne çıkan yük gelen yenileme | %47 | %80 | %88 | %95 |
| Merkezden çıkan işlerin hepsi öne çıkan yük | %0,6 | %6 | %12 | %21 |
| Soğuk işlerin payı | %40 | %40 | %40 | %40 |

%50'de Türkiye genelinde her yük türünün payı yaklaşık %8 ile %13 arasında kalır.

## Oyuncu nerede görür

1. Şehir panelinde tek satır: "Öne çıkan: Tekstil · Taze meyve-sebze" (açık ve kilitli şehirde).
2. Merkez seçme ekranında her şehir satırının sağında aynı iki yük.
3. İş kartında yük adı zaten yazıyor; değişmez.

Bilgi sunucudan gelir: `getMyCityState` şehir satırına `typicalCargoIds`. Alan yoksa satır gösterilmez.

## Korunanlar

- **Soğuk yük dengesi:** soğuk iş sayısı katalogdaki yerlerle sabittir (5 işten 2'si). Karakter yalnız soğuk işin içindeki türü seçer; soğuk oda ve depo bonusu dengesi oynamaz.
- **İlk işler:** yeni oyuncunun ilk beş işinin çıkışı, varışı ve ücreti bugünküyle aynı kalır; yalnız yük adı ve gösterilen ağırlık değişebilir. En ağır yük yine 5 tondur, başlangıç tırı hepsini taşır.
- **Eski teklifler:** verilmiş teklif, sözleşme ve teslimatlar eski katalogla (`lc_dev_contract_v9`) biter.

## Sözleşme belgelerinde değişecekler

- `CONTRACT_CONTRACT.md`, yeni ek: katalog `lc_dev_contract_v10` (v9 + şehir tablosu), seçim kuralı `cargo_draw_v2` (öne çıkan yükün payı, çıkış şehrine göre), 81 satırlık tablo, doğrulama kuralları, yeni yük `lc_cargo_dry_food_v1` (1.500–5.000 kg), eski katalogların değişmediği.
- `CITY_UNLOCK_CONTRACT.md` §7: `typicalCargoIds` alanı.

## Tablo

"Neden" sütunu genel bilgidir; birkaç şehir kaynaktan kontrol edildi (Mersin ve Samsun dahil). "Genel yük" sınır kapısı, liman (İzmir) ve dağıtım şehirleri içindir.

| Şehir | Kuru yük | Soğuk yük | Neden |
| --- | --- | --- | --- |
| 01 Adana | Tekstil | Taze meyve-sebze | Çukurova pamuğu, narenciye |
| 02 Adıyaman | Tekstil | Taze meyve-sebze | Tekstil atölyeleri, üzüm ve nar |
| 03 Afyonkarahisar | Yapı malzemesi | Dondurulmuş gıda | Mermer; sucuk ve et ürünleri |
| 04 Ağrı | Genel yük | Süt ürünleri | Gürbulak sınır ticareti, hayvancılık |
| 05 Amasya | Yapı malzemesi | Taze meyve-sebze | Mermer ocakları, misket elması |
| 06 Ankara | Makine parçası | İlaç | OSTİM ve savunma sanayisi, ilaç tesisleri |
| 07 Antalya | Yapı malzemesi | Taze meyve-sebze | Mermer ve otel inşaatı, sera sebzesi |
| 08 Artvin | Mobilya | Dondurulmuş gıda | Orman ürünleri, Karadeniz balığı |
| 09 Aydın | Kuru gıda | Süt ürünleri | Kuru incir ve zeytin, süt çiftlikleri |
| 10 Balıkesir | Kuru gıda | Dondurulmuş gıda | Zeytin ve un, piliç |
| 11 Bilecik | Yapı malzemesi | Taze meyve-sebze | Seramik ve mermer, Sakarya vadisi sebzesi |
| 12 Bingöl | Tekstil | Süt ürünleri | Tekstil atölyeleri, hayvancılık |
| 13 Bitlis | Yapı malzemesi | Süt ürünleri | Ahlat taşı ve pomza, hayvancılık |
| 14 Bolu | Mobilya | Dondurulmuş gıda | Orman ürünleri, piliç |
| 15 Burdur | Yapı malzemesi | Süt ürünleri | Mermer, süt çiftlikleri |
| 16 Bursa | Makine parçası | Dondurulmuş gıda | Otomotiv, dondurulmuş gıda kümesi |
| 17 Çanakkale | Yapı malzemesi | Süt ürünleri | Seramik ve çimento, Ezine peyniri |
| 18 Çankırı | Makine parçası | Süt ürünleri | Lastik fabrikası, hayvancılık |
| 19 Çorum | Kuru gıda | Süt ürünleri | Leblebi, hayvancılık |
| 20 Denizli | Tekstil | Taze meyve-sebze | Havlu ve ev tekstili, Çivril elması |
| 21 Diyarbakır | Yapı malzemesi | Taze meyve-sebze | Mermer, karpuz |
| 22 Edirne | Kuru gıda | Süt ürünleri | Pirinç ve ayçiçeği, Edirne peyniri |
| 23 Elazığ | Yapı malzemesi | Dondurulmuş gıda | Elazığ vişne mermeri, Keban alabalığı |
| 24 Erzincan | Genel yük | Süt ürünleri | Demiryolu kavşağı, tulum peyniri |
| 25 Erzurum | Genel yük | Süt ürünleri | Doğunun dağıtım merkezi, süt sığırcılığı |
| 26 Eskişehir | Makine parçası | Süt ürünleri | Lokomotif ve uçak motoru, süt fabrikası |
| 27 Gaziantep | Tekstil | Dondurulmuş gıda | Halı ve iplik, dondurulmuş baklava |
| 28 Giresun | Kuru gıda | Dondurulmuş gıda | Fındık, Karadeniz balığı |
| 29 Gümüşhane | Kuru gıda | Süt ürünleri | Pestil ve köme, yayla hayvancılığı |
| 30 Hakkâri | Genel yük | Süt ürünleri | Sınır ticareti, yayla hayvancılığı |
| 31 Hatay | Yapı malzemesi | Taze meyve-sebze | İskenderun demir-çeliği, narenciye |
| 32 Isparta | Mobilya | Taze meyve-sebze | Orman ürünleri, elma |
| 33 Mersin | Kuru gıda | Taze meyve-sebze | Bakliyat işleme ve ihracatı, narenciye ve muz |
| 34 İstanbul | Tekstil | İlaç | Hazır giyim, ilaç fabrikaları |
| 35 İzmir | Genel yük | Süt ürünleri | Liman, Ödemiş ve Tire sütü |
| 36 Kars | Genel yük | Süt ürünleri | Bakü–Tiflis–Kars demiryolu, kaşar ve gravyer |
| 37 Kastamonu | Mobilya | Süt ürünleri | Orman ürünleri ve levha, hayvancılık |
| 38 Kayseri | Mobilya | Dondurulmuş gıda | Mobilya, pastırma ve mantı |
| 39 Kırklareli | Yapı malzemesi | İlaç | Cam sanayisi, Lüleburgaz ilaç fabrikası |
| 40 Kırşehir | Makine parçası | Süt ürünleri | Lastik fabrikası, hayvancılık |
| 41 Kocaeli | Makine parçası | İlaç | Otomotiv, Gebze ilaç tesisleri |
| 42 Konya | Kuru gıda | Süt ürünleri | Tahıl ve un, Türkiye'nin en büyük süt sığırı varlığı |
| 43 Kütahya | Yapı malzemesi | Süt ürünleri | Seramik ve çini, hayvancılık |
| 44 Malatya | Kuru gıda | Taze meyve-sebze | Kuru kayısı, taze kayısı |
| 45 Manisa | Makine parçası | Dondurulmuş gıda | Beyaz eşya, piliç |
| 46 Kahramanmaraş | Tekstil | Dondurulmuş gıda | İplik ve kumaş, Maraş dondurması |
| 47 Mardin | Kuru gıda | Süt ürünleri | Un, bulgur ve makarna, küçükbaş hayvancılık |
| 48 Muğla | Yapı malzemesi | Dondurulmuş gıda | Mermer, çipura ve levrek |
| 49 Muş | Kuru gıda | Süt ürünleri | Tahıl ve şeker, hayvancılık |
| 50 Nevşehir | Yapı malzemesi | Taze meyve-sebze | Pomza ve bims, yer altı depolarında limon ve patates |
| 51 Niğde | Tekstil | Taze meyve-sebze | Halı, elma ve patates |
| 52 Ordu | Kuru gıda | Taze meyve-sebze | Fındık, kivi |
| 53 Rize | Kuru gıda | Dondurulmuş gıda | Çay, Karadeniz somonu |
| 54 Sakarya | Makine parçası | Taze meyve-sebze | Otomotiv, sebze |
| 55 Samsun | Makine parçası | Taze meyve-sebze | Yedek parça ve tıbbi alet, Bafra ve Çarşamba sebzesi |
| 56 Siirt | Kuru gıda | Süt ürünleri | Siirt fıstığı, küçükbaş hayvancılık |
| 57 Sinop | Mobilya | Dondurulmuş gıda | Orman ürünleri, balık |
| 58 Sivas | Makine parçası | Süt ürünleri | Demiryolu araçları, hayvancılık |
| 59 Tekirdağ | Tekstil | İlaç | Çorlu tekstili, Çerkezköy ilaç tesisleri |
| 60 Tokat | Tekstil | Taze meyve-sebze | Tekstil atölyeleri, Kazova sebzesi ve kirazı |
| 61 Trabzon | Kuru gıda | Dondurulmuş gıda | Fındık ve çay, hamsi ve somon |
| 62 Tunceli | Kuru gıda | Süt ürünleri | Ovacık fasulyesi ve nohudu, Şavak peyniri |
| 63 Şanlıurfa | Tekstil | Taze meyve-sebze | Harran pamuğu, biber ve nar |
| 64 Uşak | Tekstil | Süt ürünleri | Battaniye ve iplik, hayvancılık |
| 65 Van | Genel yük | Süt ürünleri | Kapıköy sınır ticareti, otlu peynir |
| 66 Yozgat | Kuru gıda | Süt ürünleri | Buğday ve mercimek, hayvancılık |
| 67 Zonguldak | Yapı malzemesi | Dondurulmuş gıda | Ereğli demir-çeliği, balık |
| 68 Aksaray | Makine parçası | Süt ürünleri | Kamyon fabrikası, süt fabrikası |
| 69 Bayburt | Yapı malzemesi | Süt ürünleri | Bayburt taşı, hayvancılık |
| 70 Karaman | Kuru gıda | Taze meyve-sebze | Bisküvi ve bulgur, elma |
| 71 Kırıkkale | Makine parçası | Süt ürünleri | Savunma sanayisi, hayvancılık |
| 72 Batman | Tekstil | Taze meyve-sebze | Hazır giyim, Sason çileği |
| 73 Şırnak | Genel yük | Süt ürünleri | Habur sınır ticareti, hayvancılık |
| 74 Bartın | Mobilya | Taze meyve-sebze | Kereste, Bartın çileği |
| 75 Ardahan | Genel yük | Süt ürünleri | Sınır ticareti, kaşar ve yayla sütü |
| 76 Iğdır | Genel yük | Taze meyve-sebze | Dilucu sınır ticareti, kayısı |
| 77 Yalova | Makine parçası | Taze meyve-sebze | Tersaneler, kivi |
| 78 Karabük | Yapı malzemesi | Süt ürünleri | Karabük demir-çeliği, hayvancılık |
| 79 Kilis | Kuru gıda | Taze meyve-sebze | Zeytin ve zeytinyağı, üzüm |
| 80 Osmaniye | Yapı malzemesi | Taze meyve-sebze | Demir-çelik, Kadirli turpu |
| 81 Düzce | Mobilya | Dondurulmuş gıda | Orman ürünleri, piliç |
