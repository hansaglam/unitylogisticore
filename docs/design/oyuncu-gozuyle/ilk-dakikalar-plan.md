# İlk dakikalar paketi (31 Aralık 2026)

**Durum:** 1 Ocak 2027'de onaylandı ("Evet, koy") ve ana oyuna kondu. Gerçek telefonda henüz denenmedi.

İstek (sahip): "oyun demo gibi olmasın"; paket seçimi: "İlk dakikalar". Önce deneme projesinde kurulur, gerçek oyun
ekranlarıyla gösterilir, "Evet, koy" denirse ana oyuna girer. Sunucu ve ekonomi değişmez.

## Amaç
Yeni oyuncunun ilk 5 dakikası form doldurmak gibi değil, şirket kurmak gibi hissettirsin.

## Yaklaşım
Bakılan yollar: (a) yalnız metin ve hata düzeltmesi: ucuz, ama ekran form gibi kalır; (b) merkez seçimini tam ekran ayrı
bir sahne yapmak: haritayı kapatır, oyunun en güzel yeri kaybolur; (c) harita görünür kalır, sağdaki panel hazır 81
boyalı şehir resmiyle yeniden kurulur. **Seçilen: (c).**

## Ne değişir
1. **İlk açılış perdesi:** karşılama, şirket adı ve merkez seçimi sırasında üst kümeler (seviye, Altın, LGC), bölge
   seçici, alt menü ve "Aktif operasyon yok" görünmez; marka ve Ayarlar kalır. "Demo" ve 95.000 LGC, sunucusu olan
   oyunda hiç görünmez.
2. **Merkez seçimi:** iki sütun resimli şehir kartı (plaka, ad). Karta ya da haritada şehre dokununca panelin üstünde o
   şehrin büyük resmi, adı, bilinen yükleri ve ücretsiz açılacak iki şehir çıkar; "Başka şehir" listeye döner. Bu
   ekranda haritada kilit ve yol olayı görünmez; seçilen şehir halkalanır. Harita seçilen şehrin bölgesine yaklaşır,
   listeye dönünce yeniden ülkeyi gösterir.
3. **Onay ve kutlama:** onayda şehrin resmi durur. "Merkezin: X" kartında büyük resim, konfeti, ücretsiz iki şehrin
   küçük resimleri ve bonusları vardır.
4. **İlk yolculuk:** ilk tır yola çıkınca İşler paneli kendiliğinden kapanır, kamera önce tıra
   yaklaşır, 3 saniye sonra bütün rotayı gösterir. Oyuncu haritayı oynatırsa onun görünümü kalır. Bu sırada şehir adları
   tırın önünden çekilir. Yalnız rehber açıkken; sonraki seferlerde İşler açık kalır.
5. **Bekleyen tır:** boştaki tır haritada merkezden çıkan yolun üstünde hazır bekler (yalnız görüntü; konum iddiası yok).
6. **Metin ve hatalar:** merkez metinleri "kurulur" der; ad önerisi oyuncudan oyuncuya değişir ve yenilenebilir; rehber
   "Gönderiliyor…" düğmesini göstermez; yoldaki tır "Konum bilinmiyor" demez; biten işte "Varmak üzere" yazmaz; listeden
   seçince halka yeni şehre gider, kapanan şehir kartının halkası kalmaz.

## Değişmeyenler
Seçim bir kez ve geri alınamaz; onay ekranı kalır. Hiçbir bilgi ya da düğme kalıcı olarak kalkmaz. Paket, seviye ve XP
kuralları bu pakette değildir.

## Denetim
844×390, 1080p, çentikli telefon, 4:3 tablet; en uzun Almanca ve "Kahramanmaraş". Dokunma alanı en az 44 pt, metin
kesilmez, üst üste binmez.
