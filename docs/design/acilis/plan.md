# Açılış: plan (30 Aralık 2026)

Durum: asıl oyunda (30 Aralık, sahip: "Evet, koy"); önce deneme kopyasında kuruldu ve denendi. Oyundan kaydedilen hali `acilis-unity.gif`; son önizleme `acilis-deneme-9.html` (5,2 saniye). Yapı ve model beğenildi; 8. turda dönüşüm ve dünya turu yeniden yapıldı, 9. turda isim ve slogan Outfit oldu.

## Akış
Tır L yoldan iner, ışığın içinde uçağa dönüşür, dünyayı dolanır, LogistiCore patlar, altına "Build your route" gelir.

## Yükleme açılışın arkasında olur (sahip, 30 Aralık: "Olur")
- Açılış oynarken oyun sahnesi arkada yüklenir, sunucu bağlantısı da aynı anda kurulur. Ayrı bir yükleme ekranı yoktur.
- Açılış bitti ve ikisi de hazırsa doğrudan oyuna yumuşak geçilir.
- Yükleme sürüyorsa son kare (isim ve dönen dünya) ekranda kalır, altta küçük "Yükleniyor" halkası döner.
- Dokunup geçen oyuncu da yükleme bitmediyse aynı karede bekler.
- Öneri: sunucu cevap vermezse sonsuza kadar beklenmez; oyuna geçilir ve var olan bağlantı kartı ("Tekrar dene") görünür.

## Koddaki yeri (`Assets/Game/Opening/`)
- Yeni ilk sahne `Assets/Game/Scenes/Opening.unity`: yalnız bir kamera ve `OpeningView`. Harita `LoadSceneAsync` ile arkada yüklenir; ana işi alan son adım, isim yerine oturunca (4,9. saniye) yapılır, film takılmaz.
- `OpeningGate`: harita açıksa ve şirket okunduysa, ilk açılış ekranlarından biri (karşılama, şirket adı, merkez, Kurucu, "Tekrar dene") açıksa ya da sunucuya ulaşılamıyorsa oyuna geçilir. En çok 12 saniye beklenir.
- Dokunan oyuncu doğrudan ismin patladığı ana gider.
- Çizim: `OpeningPicture` her kareyi tek seferde çizer (yol, tır, dünya, uçak, ışık, isim). Uçak bizim üç boyutlu modelimizdir (`OpeningPlane`). Kare başına bellek ayrılmaz (testli). Yazma süresi bu bilgisayarda kare başına 1,7 ms; telefonda ölçülmedi.
- Sahneyi ve resim ayarlarını `LogistiCore/Opening/Make Scene` menüsü kurar.
- Değişen testler: `AppShellTests` (ilk sahne açılış, ikinci harita, açık sahne sayısı 4). Yeni testler: `OpeningTests`.
- `MapDeviceBuild` yalnız harita sahnesiyle derler; o deneme build'inde açılış görünmez.

## Kalanlar ve notlar
- Uçak artık kodla çizilen üç boyutlu kendi modelimiz (`kaynak/ucak.js`); Gemini resmi gerekmiyor. Unity'de aynı ölçülerle yeniden kurulur.
- İsim ve slogan Outfit 700 (30 Aralık, sahip seçti; SIL OFL 1.1, `kaynak/outfit/`, Google Fonts deposundan). Oyunda yalnız bu harflerin resmi var (`OpeningLetters.png`), yazı tipi dosyası yok. Lisans kaydı `docs/assets-lisanslar.md`'de. "Yükleniyor" oyunun kendi yazısındadır (Barlow).
- "Made with Unity" ekranı kapatıldı (30 Aralık, sahip: "Evet, kapat"): oyun doğrudan bu filmle başlar.
- Windows'ta derlenmiş oyunda ölçüldü (30 Aralık, sunucu kapalı): ilk kare 1,4 saniyede, film saniyede 60 kare. Takılma yalnız görünmeyen iki yerde: ilk karanlık karede 0,7 saniye ve isim dururken harita açılırken 1,2 saniye. Sunucuya ulaşılamayınca "Yükleniyor", ardından "Tekrar dene" kartı geldi.
- "Yükleniyor" için yeni metin gerekmedi: `ops.hud.loading` üç dilde de var.
- Telefonda denenecek: akıcılık, ilk saniye ve sunucusu hazır, şirketi olan oyuncunun geçişi (bu bilgisayarda yerel sunucuyla birlikte denenemedi).
