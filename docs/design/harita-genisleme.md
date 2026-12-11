# Harita genişlemesi: Avrupa, demiryolu, liman ve havalimanı planı

12 Aralık 2026 (İ2). Bu belge yalnız plandır; v2.0'a veri ya da kod eklenmez. v2.0 kapsamı: Türkiye'nin 81 il merkezi ve karayolu ağı ([ROAD_NETWORK_CONTRACT](../api-contracts/ROAD_NETWORK_CONTRACT.md)). Üst plan: [yil-sonu-plani.md](yil-sonu-plani.md) "Harita genişlemesi".

## Genel kurallar

- Her yeni ağ ayrı, değişmez sürüm kimliği alır (ör. `lc_eu_cities_v1`, `lc_rail_tr_v1`). Eski sürümler ve onlara bağlı sözleşmeler okunmaya devam eder.
- Mesafe, süre, gider ve kazanç her modda backend'de hesaplanır; istemci yalnız çizer.
- Kaynak: Natural Earth (kamu malı), gerekirse OpenStreetMap (ODbL, atıf). Euro Truck Simulator 2 verisi ya da görseli kullanılmaz. Her kaynak `docs/assets-lisanslar.md` dosyasına yazılır.
- Kimlik kalıbı İ2 ile aynı: şehir `<ülke iso2>-<kod>-<ad>` (Türkiye'de kod = plaka, ör. `tr-06-ankara`; Avrupa'da NUTS ya da IATA benzeri sabit kod, ör. `bg-sof-sofia`), kavşak `<ülke>-j-<ad>`, kenar `e-...`, rota `rt-...-<tür>`.

## Avrupa (karayolu)

- v2.0: Ülkeler haritada görünür, kilitli ("Yakında"). Şehir ve yol verisi yok.
- 1. adım: Komşu ve yakın ülkelerin büyük şehirleri (Bulgaristan, Yunanistan, Gürcistan, Romanya, Sırbistan, Macaristan, Avusturya, Almanya) ve otoyol koridorları (E80, E90, E70, E75, E60). Natural Earth 10m yolları + populated places, aynı üretici yöntemi.
- Sınır kapıları ayrı düğüm türüdür (`border`): Kapıkule, İpsala, Hamzabeyli, Sarp. Her kapının gümrük bekleme süresi ve ücreti backend kataloğundadır; rota sınır düğümünden geçerse süreye eklenir.
- 2. adım: AB içi ağ (Schengen içinde sınır beklemesi yok).
- Yurt dışı işler önce demiryolu ve denizyolu açıldığında gelir (CLAUDE.md ilk aşama kuralı); karayoluyla yurt dışı iş, sınır kapıları ve gümrük hazır olunca açılır.
- Para birimi aynı (LGC); kur ya da gerçek para yok.

## Demiryolu

- Ağ: TCDD ana hatları ve yük istasyonları (Halkalı, Köseköy, Ankara, Eskişehir, Konya, Kayseri, Sivas, Erzurum, Kars, Mersin, İskenderun, Samsun, Divriği, Malatya). Kenarlar hat koridorlarıdır; elektrikli/elektriksiz ve tek/çift hat bayrağı.
- Haritada mor, traversli çizgi; v2.3'e kadar kilitli.
- Tesis: yük istasyonu (rampa yerine ray yanaşması). Araç: lokomotif ve vagon (römork benzeri kapasite).
- İş akışı: kapıdan kapıya işlerde ilk ve son kilometre karayoludur (karma rota: kara → ray → kara). Backend rotayı modlara böler, her parçanın süresini ve giderini ayrı hesaplar.
- Yurt dışı: Kapıkule üzerinden Bulgaristan, Kars–Tiflis–Bakü hattı, Van gölü feribotu ile İran.

## Denizyolu

- Ağ: büyük limanlar (Ambarlı, Haydarpaşa, Mersin, İzmir/Alsancak, Aliağa, Gemlik, Derince, İskenderun, Samsun, Trabzon) ve hatlar (Karadeniz, Ege, Akdeniz). Yurt dışı limanlar (Köstence, Pire, Trieste) ayrı katalogda gelir.
- Haritada açık mavi, kesik çizgi; kilitli.
- Tesis: liman terminali (konteyner sahası). Araç: gemide yer kiralama (kendi gemisi sonraki aşama), Ro-Ro hatlarında tırın kendisi gemiye biner.
- Süre: deniz mili ve hat sıklığı (gemi kalkış saatleri), liman bekleme süresi.

## Havayolu

- Ağ: kargo havalimanları (İstanbul, Sabiha Gökçen, Ankara Esenboğa, İzmir Adnan Menderes, Antalya, Adana/Çukurova, Trabzon, Kayseri; yurt dışında büyük kargo merkezleri).
- Haritada pembe, noktalı yay; kilitli.
- Tesis: kargo terminali. Araç: uçakta yer kiralama. Yük sınırı ağırlık ve hacim; yüksek değerli ve acil kargo.
- Süre kısa, gider yüksek; ilk ve son kilometre karayolu.

## Sıra ve sürüm

| Sürüm | Kapsam |
| --- | --- |
| v2.0 | Türkiye 81 il, karayolu (İ2). Avrupa görünür, kilitli |
| v2.1–v2.2 | Alternatif rotalar ve yol olayları (İ3), şehir seçimi (v2.2) |
| v2.3 | Demiryolu (Türkiye içi), ilk karma rotalar |
| v2.4 | Denizyolu (Türkiye limanları, Ro-Ro), komşu ülkelere demiryolu |
| v2.5+ | Avrupa karayolu (sınır kapıları, gümrük), havayolu |

Her adım kendi sözleşme belgesiyle başlar (`docs/api-contracts/`), sonra veri üreticisi, sonra backend, en son istemci.
