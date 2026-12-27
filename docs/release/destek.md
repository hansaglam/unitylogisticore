# Destek: gelen e-postaya nasıl bakılır

27 Aralık 2026. Oyunda **Ayarlar → Yardım** kartı oyuncu numarasını gösterir, kopyalatır ve destek adresine e-posta açar. E-postada oyuncu numarası, oyun sürümü ve işletim sistemi hazır gelir.

## Oyuncuyu bulmak

Oyuncu numarası şirket kimliğinin ilk 12 karakteridir ve `4F2A-91C0-7B3E` biçiminde görünür. UID değildir, giriş için kullanılamaz.

1. Numarayı küçük harfe çevirin, tireleri silin: `4f2a91c07b3e`.
2. Firebase Console → Firestore → `v2Companies`. Belge kimliği `co_4f2a91c07b3e` ile başlar.
3. Konsolda filtre: belge kimliği ≥ `co_4f2a91c07b3e` ve < `co_4f2a91c07b3f`.

Şirketin altında: `ledger` (LGC hareketleri), `goldLedger` (Altın), `deliveries`, `storePurchases`.

**Kurallar**
- Konsoldan bakiye, Altın ya da şehir **elle değiştirilmez**: defter ile bakiye uyuşmaz olur ve oyuncunun okuması durur. Telafi gerekiyorsa önce birlikte bir komut yazılır.
- Oyuncu numarasını yazan kişinin şirketin sahibi olduğu kanıtlanmış sayılmaz. Hesap silme isteğinde yalnız girişteki e-posta adresinden gelen istek işlenir.
- E-postayla parola, kart bilgisi ya da doğrulama kodu istenmez.

## Sık sorulanlar

| Oyuncu ne yazar | Cevap |
| --- | --- |
| Şirketim kayboldu | Yeni telefonda ya da silip kurduktan sonra aynı Google/Apple hesabıyla giriş yapmalı. Misafir oynadıysa ve uygulamayı sildiyse şirket geri getirilemez; bunu açıkça söyleyin |
| Ödedim, paket gelmedi | Birkaç dakika sonra oyunu açıp Mağaza'ya bakmalı; bekleyen ödeme kendiliğinden tamamlanır. Olmazsa Ayarlar → Satın alımları geri yükle. Yine olmazsa `storePurchases` kaydına ve mağaza konsolundaki siparişe bakın |
| Para iadesi istiyorum | İadeyi Apple ya da Google yapar. Apple: reportaproblem.apple.com. Google Play: Hesap → Sipariş geçmişi. İadede satın alınanlar geri alınır |
| Altın geri yüklenmedi | Doğru davranış: yalnız paketlerin şehirleri ve rozeti geri yüklenir, LGC ve Altın yüklenmez |
| Eski oyundaki param nerede | v2.0'da herkes yeni başlar. Eski hesabıyla girip şirket kuran oyuncu Kurucu ödülü alır; ödül bir kez verilir |
| İşlerim gelmiyor | İşler 20 dakikada bir yenilenir ve açık şehirlerden çıkar. "Bağlantı yok" kartı görünüyorsa sorun bağlantıdadır |
| Hesabımı silin | Oyunda Ayarlar → Hesap → Hesabı sil. Oyunu açamıyorsa e-postayla; en geç 30 gün |

## Sunucu çalışmıyorsa

Oyuncu "Bağlantı yok" kartını ve "Yeniden dene" düğmesini görür; şirketi güvende olduğu yazar. Bakılacak yerler: Firebase Console → Functions → Logs ve [Google Cloud durumu](https://status.cloud.google.com). Geri alma adımları [canli-kurulum.md](canli-kurulum.md) içinde.
