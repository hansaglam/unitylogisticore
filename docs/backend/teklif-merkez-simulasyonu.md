# Teklifler merkezden: 81 merkez simülasyonu (22 Aralık 2026)

Sahibin 22 Aralık kararı, seçenek B ([CITY_UNLOCK_CONTRACT §8a](../api-contracts/CITY_UNLOCK_CONTRACT.md)). Soru: merkezi uzak bir ilde olan yeni oyuncunun iş listesi boş ya da çok zayıf kalıyor mu (ör. uzun işlerin 900 km bandı yüzünden)?

## Nasıl ölçüldü

- Betik: `backend/scripts/hq-offer-simulation.mjs` (`npm run build` sonrası `node scripts/hq-offer-simulation.mjs --epochs 24 --markdown`). Emülatör ve ağ kullanmaz; gerçek komut kodu bellek içi Firestore'da, gerçek dev dünyası (`lc_dev_contract_v9`, `lc_tr_roads_v1`, `lc_dev_operating_cost_v3`) üzerinde çalışır.
- Her il için yeni bir oyuncu: istemcinin ilk kurulum zinciri (şirket, ekonomi, başlangıç filosu, tesis, merkez seçimi). Açık şehirler: 8 başlangıç şehri + merkez + 2 ücretsiz komşu. Hiç teslimat yok, yani iki komşu da "bekleyen" şehir.
- 24 havuz (8 saat): ilki `selectHeadquarters`'tan hemen sonra, sonrakiler her epoch'ta `getMyContracts`'ın ilk sayfasıyla.
- Kazanç = teklifteki net talep (`settlement.netReward`, gider düşülmüş) + depo bonusu (`warehouse.bonus`; tesis 2 rampa, soğuk oda yok), LGC. Başlangıç filosu bütün şablonları karşılar (seviye 1, römork gerekmez), yani 5 teklifin hepsi kabul edilebilir.
- Aynı fonksiyonu `tests/offerHeadquarters.unit.test.mjs` 3 havuzla çalıştırır ve tabanları doğrular: her yenilemede 5 teklif, uçların hepsi açık, merkezden 3 iş (81 ilin hepsinde), yeni şehir güvencesi her havuzda tutuyor, merkez slotu bandının dışına düşmüyor, teklif başına en az 300 LGC, yenileme başına en az 7.000 LGC.

## Özet

- **Boş ya da zayıf liste yok.** 81 merkezin hepsinde her yenilemede 5 teklif var, hepsi açık şehirler arasında; yeni şehir güvencesi her havuzda tutuyor.
- **900 km bandı hiçbir merkezde sınır değil:** her ilin 400–900 km'de açık bir başlangıç şehri var; merkezden en uzun iş 561–898 km.
- **Yenileme başına en düşük kazanç** 8.590 LGC (Adana), ortanca 10.947, en yüksek 14.215 LGC (Çanakkale). Ankara merkez 9.432 LGC; uzak doğu illeri (Van 13.133, Şırnak 13.035) daha yüksek, çünkü komşulara giden güvence işleri daha uzun.
- **Teklif başına** en düşük 348 LGC (Bolu ↔ Düzce, ~45 km güvence işi), en yüksek 7.738 LGC (Bingöl).
- **Her merkezden 3 iş (22 Aralık, `city_unlock_v3`).** Burdur, Isparta, İzmir, Kocaeli ve Sakarya'da merkezle bir ücretsiz komşusu arasındaki sürüş süresi (24–36 dk) katalogdaki en kısa teslimat süresinin (30 sn = 37,5 sürüş dk) altında; o rota teklif edilemez. Eskiden (v2) bu güvence işi bir merkez slotunu başka çıkışla alıyordu ve merkezden 2 iş kalıyordu. Şimdi güvence işi bir çeşitlilik slotuna geçer (ör. Kocaeli için Yalova → Sakarya 119 km, slot 3), merkez slotu normal merkez işi olur. Diğer 76 merkezin 24 havuzu bayt bayt aynı kaldı (önce/sonra karşılaştırması). Bu 5 ilde yenileme başına en düşük kazanç en çok ~770 LGC düştü (Kocaeli 9.732 → 8.965), çünkü yerinden edilen çeşitlilik işi genelde daha uzundu. İzmir ve Isparta'da merkezin yakın işi bazen güvence işiyle aynı varışa gider (ör. İzmir → Aydın iki kez).

## Zayıf noktalar ve öneriler (karar sahibin)

1. **Çok kısa güvence işleri** (Bolu–Düzce 348 LGC, Ordu–Giresun 528 LGC): yeni oyuncunun ilk işleri az kazandırır. Öneri: güvence işine bir taban ücret (ör. 1.000 LGC) ya da km tabanı (ör. en az 80 km'lik ödeme). Öneri **reddedildi (22 Aralık): ilk sevkiyat bonusu zaten ekleniyor, kısa işe taban dakika başı kazancı bozar.** Kod değişmedi.
2. **Merkezden 2 iş olan 5 il:** çözüldü (22 Aralık, `city_unlock_v3`; yukarıda "Her merkezden 3 iş").
3. İki "her yerden" slotu (3, 4) bilinçli olarak merkezden bağımsızdır: batıdaki yoğun başlangıç şehirleri arasında (Bursa, İstanbul, İzmir) iş verir. Bu oyuncuya uzak bir pazar gösterir ama depo bonusu almaz.

## Tablo (24 havuz, yeni oyuncu)

Sütunlar: ücretsiz komşular; yenileme başına en az teklif; merkezden çıkan en az iş; merkezden en uzun iş (km); teklif başına kazanç (en düşük–en yüksek, LGC); yenileme başına en düşük toplam kazanç (LGC); km bandının dışına düşen teklif (parantezde merkez slotları); güvence işi merkezden çıkmayan durum; uyarı.

| HQ | free neighbours | offers / refresh (min) | from HQ (min) | longest HQ job km | per offer LGC (min–max) | per refresh LGC (min) | band fallbacks (HQ slots) | guarantee job not from HQ | flag |
|---|---|---|---|---|---|---|---|---|---|
| tr-01-adana | tr-33-mersin, tr-80-osmaniye | 5 | 3 | 876 | 638–6,609 | 8,590 | 0 (0) |  |  |
| tr-02-adiyaman | tr-44-malatya, tr-63-sanliurfa | 5 | 3 | 891 | 896–7,381 | 12,521 | 0 (0) |  |  |
| tr-03-afyonkarahisar | tr-43-kutahya, tr-64-usak | 5 | 3 | 624 | 1,115–5,747 | 9,842 | 0 (0) |  |  |
| tr-04-agri | tr-76-igdir, tr-25-erzurum | 5 | 3 | 608 | 1,200–6,491 | 11,052 | 0 (0) |  |  |
| tr-05-amasya | tr-19-corum, tr-60-tokat | 5 | 3 | 832 | 983–7,086 | 11,581 | 0 (0) |  |  |
| tr-06-ankara | tr-71-kirikkale, tr-18-cankiri | 5 | 3 | 751 | 821–6,485 | 9,432 | 0 (0) |  |  |
| tr-07-antalya | tr-15-burdur, tr-32-isparta | 5 | 3 | 715 | 1,200–5,892 | 10,946 | 0 (0) |  |  |
| tr-08-artvin | tr-75-ardahan, tr-53-rize | 5 | 3 | 774 | 1,002–6,585 | 12,969 | 0 (0) |  |  |
| tr-09-aydin | tr-48-mugla, tr-20-denizli | 5 | 3 | 874 | 930–7,419 | 10,203 | 0 (0) |  |  |
| tr-10-balikesir | tr-45-manisa, tr-17-canakkale | 5 | 3 | 654 | 1,196–5,747 | 11,662 | 0 (0) |  |  |
| tr-11-bilecik | tr-26-eskisehir, tr-43-kutahya | 5 | 3 | 811 | 882–6,054 | 10,272 | 0 (0) |  |  |
| tr-12-bingol | tr-49-mus, tr-23-elazig | 5 | 3 | 897 | 1,200–7,738 | 10,362 | 0 (0) |  |  |
| tr-13-bitlis | tr-56-siirt, tr-49-mus | 5 | 3 | 790 | 818–6,142 | 11,926 | 0 (0) |  |  |
| tr-14-bolu | tr-81-duzce, tr-54-sakarya | 5 | 3 | 821 | 348–6,992 | 10,045 | 0 (0) |  |  |
| tr-15-burdur | tr-32-isparta, tr-20-denizli | 5 | 3 | 621 | 1,252–5,747 | 10,331 | 0 (0) | tr-07-antalya → tr-32-isparta (143 km) |  |
| tr-16-bursa | tr-77-yalova, tr-11-bilecik | 5 | 3 | 876 | 712–6,609 | 11,660 | 0 (0) |  |  |
| tr-17-canakkale | tr-59-tekirdag, tr-10-balikesir | 5 | 3 | 757 | 1,196–6,344 | 14,215 | 0 (0) |  |  |
| tr-18-cankiri | tr-37-kastamonu, tr-19-corum | 5 | 3 | 778 | 1,067–6,628 | 11,095 | 0 (0) |  |  |
| tr-19-corum | tr-05-amasya, tr-66-yozgat | 5 | 3 | 885 | 983–7,555 | 10,972 | 0 (0) |  |  |
| tr-20-denizli | tr-48-mugla, tr-09-aydin | 5 | 3 | 785 | 809–6,648 | 11,238 | 0 (0) |  |  |
| tr-21-diyarbakir | tr-47-mardin, tr-72-batman | 5 | 3 | 561 | 951–5,747 | 10,495 | 0 (0) |  |  |
| tr-22-edirne | tr-39-kirklareli, tr-59-tekirdag | 5 | 3 | 711 | 698–5,747 | 10,509 | 0 (0) |  |  |
| tr-23-elazig | tr-62-tunceli, tr-44-malatya | 5 | 3 | 756 | 745–6,521 | 9,659 | 0 (0) |  |  |
| tr-24-erzincan | tr-62-tunceli, tr-29-gumushane | 5 | 3 | 731 | 1,200–6,278 | 12,770 | 0 (0) |  |  |
| tr-25-erzurum | tr-69-bayburt, tr-12-bingol | 5 | 3 | 865 | 1,200–7,465 | 11,630 | 0 (0) |  |  |
| tr-26-eskisehir | tr-43-kutahya, tr-11-bilecik | 5 | 3 | 730 | 805–5,639 | 10,384 | 0 (0) |  |  |
| tr-27-gaziantep | tr-79-kilis, tr-46-kahramanmaras | 5 | 3 | 820 | 630–6,987 | 11,545 | 0 (0) |  |  |
| tr-28-giresun | tr-52-ordu, tr-55-samsun | 5 | 3 | 769 | 528–6,137 | 12,206 | 0 (0) |  |  |
| tr-29-gumushane | tr-69-bayburt, tr-24-erzincan | 5 | 3 | 865 | 773–7,220 | 10,081 | 0 (0) |  |  |
| tr-30-hakkari | tr-73-sirnak, tr-65-van | 5 | 3 | 893 | 1,200–7,221 | 12,316 | 0 (0) |  |  |
| tr-31-hatay | tr-80-osmaniye, tr-27-gaziantep | 5 | 3 | 731 | 987–6,309 | 11,430 | 0 (0) |  |  |
| tr-32-isparta | tr-15-burdur, tr-03-afyonkarahisar | 5 | 3 | 649 | 1,089–5,747 | 10,564 | 0 (0) | tr-07-antalya → tr-15-burdur (115 km) |  |
| tr-33-mersin | tr-80-osmaniye, tr-51-nigde | 5 | 3 | 824 | 823–7,025 | 11,676 | 0 (0) |  |  |
| tr-34-istanbul | tr-77-yalova, tr-41-kocaeli | 5 | 3 | 715 | 774–5,892 | 9,037 | 0 (0) |  |  |
| tr-35-izmir | tr-45-manisa, tr-09-aydin | 5 | 3 | 646 | 849–6,451 | 9,054 | 0 (0) | tr-09-aydin → tr-45-manisa (147 km) |  |
| tr-36-kars | tr-75-ardahan, tr-76-igdir | 5 | 3 | 650 | 924–5,747 | 11,853 | 0 (0) |  |  |
| tr-37-kastamonu | tr-18-cankiri, tr-78-karabuk | 5 | 3 | 880 | 1,067–7,476 | 10,232 | 0 (0) |  |  |
| tr-38-kayseri | tr-50-nevsehir, tr-51-nigde | 5 | 3 | 833 | 875–6,404 | 12,016 | 0 (0) |  |  |
| tr-39-kirklareli | tr-22-edirne, tr-59-tekirdag | 5 | 3 | 735 | 698–5,747 | 9,113 | 0 (0) |  |  |
| tr-40-kirsehir | tr-50-nevsehir, tr-71-kirikkale | 5 | 3 | 834 | 950–7,199 | 11,024 | 0 (0) |  |  |
| tr-41-kocaeli | tr-54-sakarya, tr-77-yalova | 5 | 3 | 854 | 674–5,747 | 8,965 | 0 (0) | tr-77-yalova → tr-54-sakarya (119 km) |  |
| tr-42-konya | tr-70-karaman, tr-68-aksaray | 5 | 3 | 898 | 1,200–7,642 | 11,000 | 0 (0) |  |  |
| tr-43-kutahya | tr-26-eskisehir, tr-03-afyonkarahisar | 5 | 3 | 727 | 875–6,057 | 9,373 | 0 (0) |  |  |
| tr-44-malatya | tr-02-adiyaman, tr-23-elazig | 5 | 3 | 649 | 896–6,418 | 10,433 | 0 (0) |  |  |
| tr-45-manisa | tr-10-balikesir, tr-09-aydin | 5 | 3 | 602 | 809–6,451 | 10,269 | 0 (0) |  |  |
| tr-46-kahramanmaras | tr-27-gaziantep, tr-80-osmaniye | 5 | 3 | 731 | 823–6,218 | 10,788 | 0 (0) |  |  |
| tr-47-mardin | tr-72-batman, tr-56-siirt | 5 | 3 | 649 | 951–5,747 | 10,842 | 0 (0) |  |  |
| tr-48-mugla | tr-09-aydin, tr-20-denizli | 5 | 3 | 769 | 809–6,506 | 10,707 | 0 (0) |  |  |
| tr-49-mus | tr-13-bitlis, tr-12-bingol | 5 | 3 | 795 | 896–6,672 | 10,662 | 0 (0) |  |  |
| tr-50-nevsehir | tr-68-aksaray, tr-38-kayseri | 5 | 3 | 828 | 799–7,060 | 10,805 | 0 (0) |  |  |
| tr-51-nigde | tr-50-nevsehir, tr-68-aksaray | 5 | 3 | 864 | 875–7,375 | 11,665 | 0 (0) |  |  |
| tr-52-ordu | tr-28-giresun, tr-55-samsun | 5 | 3 | 818 | 528–6,562 | 12,736 | 0 (0) |  |  |
| tr-53-rize | tr-08-artvin, tr-29-gumushane | 5 | 3 | 827 | 1,200–7,133 | 13,084 | 0 (0) |  |  |
| tr-54-sakarya | tr-41-kocaeli, tr-81-duzce | 5 | 3 | 803 | 651–6,303 | 9,606 | 0 (0) | tr-34-istanbul → tr-41-kocaeli (113 km) |  |
| tr-55-samsun | tr-05-amasya, tr-60-tokat | 5 | 3 | 786 | 1,052–6,343 | 11,115 | 0 (0) |  |  |
| tr-56-siirt | tr-13-bitlis, tr-72-batman | 5 | 3 | 747 | 850–6,083 | 11,576 | 0 (0) |  |  |
| tr-57-sinop | tr-55-samsun, tr-37-kastamonu | 5 | 3 | 865 | 1,200–7,465 | 11,913 | 0 (0) |  |  |
| tr-58-sivas | tr-60-tokat, tr-38-kayseri | 5 | 3 | 822 | 1,115–7,095 | 11,462 | 0 (0) |  |  |
| tr-59-tekirdag | tr-39-kirklareli, tr-22-edirne | 5 | 3 | 863 | 1,184–7,173 | 10,652 | 0 (0) |  |  |
| tr-60-tokat | tr-58-sivas, tr-05-amasya | 5 | 3 | 847 | 1,104–7,209 | 10,851 | 0 (0) |  |  |
| tr-61-trabzon | tr-53-rize, tr-29-gumushane | 5 | 3 | 751 | 821–6,485 | 10,412 | 0 (0) |  |  |
| tr-62-tunceli | tr-23-elazig, tr-24-erzincan | 5 | 3 | 791 | 745–6,829 | 12,328 | 0 (0) |  |  |
| tr-63-sanliurfa | tr-02-adiyaman, tr-27-gaziantep | 5 | 3 | 882 | 1,184–7,259 | 12,588 | 0 (0) |  |  |
| tr-64-usak | tr-03-afyonkarahisar, tr-43-kutahya | 5 | 3 | 742 | 1,200–6,192 | 10,491 | 0 (0) |  |  |
| tr-65-van | tr-13-bitlis, tr-30-hakkari | 5 | 3 | 681 | 1,200–6,112 | 13,133 | 0 (0) |  |  |
| tr-66-yozgat | tr-19-corum, tr-71-kirikkale | 5 | 3 | 861 | 964–7,351 | 11,910 | 0 (0) |  |  |
| tr-67-zonguldak | tr-74-bartin, tr-81-duzce | 5 | 3 | 833 | 849–6,722 | 12,290 | 0 (0) |  |  |
| tr-68-aksaray | tr-50-nevsehir, tr-51-nigde | 5 | 3 | 821 | 814–6,418 | 11,394 | 0 (0) |  |  |
| tr-69-bayburt | tr-29-gumushane, tr-25-erzurum | 5 | 3 | 878 | 773–7,519 | 10,507 | 0 (0) |  |  |
| tr-70-karaman | tr-42-konya, tr-33-mersin | 5 | 3 | 849 | 1,200–6,427 | 12,560 | 0 (0) |  |  |
| tr-71-kirikkale | tr-40-kirsehir, tr-66-yozgat | 5 | 3 | 828 | 1,200–7,142 | 10,815 | 0 (0) |  |  |
| tr-72-batman | tr-56-siirt, tr-47-mardin | 5 | 3 | 661 | 913–5,747 | 10,947 | 0 (0) |  |  |
| tr-73-sirnak | tr-56-siirt, tr-30-hakkari | 5 | 3 | 802 | 950–6,837 | 13,035 | 0 (0) |  |  |
| tr-74-bartin | tr-67-zonguldak, tr-78-karabuk | 5 | 3 | 844 | 805–7,284 | 10,021 | 0 (0) |  |  |
| tr-75-ardahan | tr-36-kars, tr-08-artvin | 5 | 3 | 735 | 915–6,344 | 12,185 | 0 (0) |  |  |
| tr-76-igdir | tr-36-kars, tr-04-agri | 5 | 3 | 750 | 1,200–6,477 | 11,579 | 0 (0) |  |  |
| tr-77-yalova | tr-41-kocaeli, tr-54-sakarya | 5 | 3 | 629 | 738–5,747 | 8,604 | 0 (0) |  |  |
| tr-78-karabuk | tr-74-bartin, tr-37-kastamonu | 5 | 3 | 775 | 882–6,587 | 9,150 | 0 (0) |  |  |
| tr-79-kilis | tr-27-gaziantep, tr-46-kahramanmaras | 5 | 3 | 878 | 630–7,479 | 12,402 | 0 (0) |  |  |
| tr-80-osmaniye | tr-46-kahramanmaras, tr-31-hatay | 5 | 3 | 851 | 823–7,255 | 10,696 | 0 (0) |  |  |
| tr-81-duzce | tr-14-bolu, tr-54-sakarya | 5 | 3 | 863 | 348–7,248 | 9,788 | 0 (0) |  |  |
