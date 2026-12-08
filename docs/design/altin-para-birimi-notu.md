# Altın — premium para birimi tasarım notu

8 Aralık 2026. **PROPOSED. Uygulanmadı.** Production/deploy/migration **BLOCK devam eder**; sign-in, mağaza entegrasyonu ve production işleri beklemededir. Premium birimin adı **Altın**'dır ("elmas" kullanılmaz). Kaynak: [yil-sonu-plani.md](yil-sonu-plani.md) "Para birimleri" ve "Gelir modeli".

## Sorun

[ECONOMY_CONTRACT](../api-contracts/ECONOMY_CONTRACT.md) bugün tek wallet tanımlar (`state/finance`), "player/company root'ta ikinci balance yoktur" der ve modüller "ikinci para otoritesi" yaratmaz. Altın bu kuralı LGC için bozmamalı; Altın'ı LGC wallet'ına bir alan olarak eklemek veya LGC ledger'ına karıştırmak yanlış olur.

## Öneri

- **Ayrı cüzdan, ayrı ledger, ayrı config.** Örnek: `v2Companies/{companyId}/state/premium` (`schemaVersion, balance, currency:"ALT" adayı, scale:0, configVersion, configHash, updatedAt`) ve `.../premiumLedger/{operationId}`, `.../premiumClaims/{source}`. Altın integer, scale 0 (kesirli Altın yok). Kendi `planPremiumMutation` yazarı; LGC'nin `planEconomyMutation`'ı Altın'a dokunmaz, tersi de geçerli. "Tek LGC wallet" kuralı korunur; Altın ikinci bir **LGC** otoritesi değil, ayrı bir birimdir. ECONOMY_CONTRACT'a bu ayrımı belirten bir ek gerekir.
- **Kapsam şirket mi oyuncu mu:** Satın alma mağaza hesabına/oyuncuya aittir; v2.0 sıfırlaması ve gelecekteki şirket değişimi düşünülünce `v2Players/{uid}` altında tutmak daha güvenli olabilir (açık soru).
- **Satın alma yalnız server doğrulamasıyla.** İstemci yalnız mağaza makbuzunu (App Store signed transaction / Google Play purchase token) gönderir. Backend makbuzu Apple/Google server API ile doğrular, `transactionId`/`orderId`'yi kalıcı claim olarak tek seferlik tüketir, ürün→Altın miktarını server kataloğundan alır. İade/geri ödeme bildirimleri (App Store Server Notifications, Play RTDN) ledger'a negatif düzeltme olarak işlenir. Makbuz, idempotency key ve durable receipt aynı transaction'dadır; finansal komut asla otomatik yeniden denenmez.
- **LGC'ye çevrilemez.** Altın→LGC dönüşümü, LGC ile Altın satın alma veya oyuncular arası transfer yoktur; ancak ayrıca tasarlanıp onaylanırsa eklenir. Böylece LGC ekonomisi ve sıralama gerçek parayla şişirilemez.
- **Sıralama gücü vermez.** Altın şirket puanını, LGC kazanç oranını, teslimat ödülünü veya çevrimdışı oranını artıramaz. Harcama alanları: süre hızlandırma (FACILITY_CONTRACT §10), kozmetik, konfor. Plan'daki "ek rampa/araç yuvası" Altın'la satılacaksa güç etkisi ayrıca değerlendirilmeli (açık soru).
- **Oyun içi az miktar Altın** (giriş ödülü 7. gün, başarılar, Kurucu ödülü) server'ın tek seferlik kaynak ID'siyle verilir; generic grant endpoint yoktur.

## Açık sorular (kullanıcı kararı)

1. Altın cüzdanı v2.0'a mı giriyor, yoksa v2.1'e mi (mağaza entegrasyonu + server doğrulaması 10 iş gününe sığmayabilir)? Girmezse 7. gün giriş ödülü ve Kurucu Altın'ı ne olacak?
2. Cüzdan oyuncuya mı (`v2Players/{uid}`) yoksa şirkete mi bağlı?
3. Wire kodu (`ALT` adayı) ve scale 0 onayı.
4. Ürün paketleri ve fiyatları (Altın miktarları), Başlangıç Paketi içeriği.
5. Altın ile "ek rampa/araç yuvası" satışı sıralamayı etkiler mi; etkiliyorsa kaldırılsın mı?
6. İade sonrası bakiye negatife düşerse politika (negatif izin, harcamayı geri alma, hesap işareti).
7. Mağaza doğrulaması için gereken server kimlik bilgileri (Apple/Google API anahtarları) nerede ve kimin onayıyla tutulacak — production BLOCK kalktığında ayrı güvenlik incelemesi.
