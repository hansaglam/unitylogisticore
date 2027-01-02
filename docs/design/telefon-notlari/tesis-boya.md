# Tesis'in boyası

2 Ocak 2027, plan 2.6. **Durum:** ana oyunda (sahip, 2 Ocak akşamı: "Evet, al"). Telefonda denenmedi.

**Duygu:** "Burası resimlerdeki depom, tırım da benim tırım." Oyuncu Mağaza'da gördüğü tırı avluda da görür.

## Ne yapıldı

- **Tır:** kabin, ızgara, cam, kapı ve tekerlekler Mağaza'daki tırın kendi resminden. Dorsede lacivert ve turkuaz iki eğik şerit. Ziyaretçi tırlar aynı boyada, kendi renginde ve kendi jantında; şeridimizi taşımaz.
- **Depo:** saç dalgalı çatı, ışığı yanan tavan pencereleri, fanlı çatı üniteleri, panelli duvar, çizgili kepenk, saçaklar, soğuk oda paneli.
- **Avlu:** beton izli ve derzli, yol asfalt dokulu. Lastik izleri tırların gerçekten döndüğü yerde; kurulmamış rampada iz yok.
- **Ötekiler:** forklift (artık şoförü var), palet ve koliler, brandalı dorse, sarı kamyonet, konteyner, boş dorse, komşu depolar.
- **Yenilenenler (sahibe söylendi):** daha yuvarlak tekerlek; çatı altında ince camgöbeği ışık çizgisi (sahibin kendi resimlerinde var, tek parça, istenirse kalkar); personelde turuncu yerine turkuaz yelek, sarı yerine kırmızı şapka (personel resimleriyle aynı); park eden tırların farı söndü.
- **Kalkış:** son paletten sonra forklift içeri girer, kepenk iner, farlar yanar, tır çıkar. Bu sırada yoluna başka tır girmez. 20 dakikada çıkan tır: 2 rampada 28 → 28, 5 rampada 31 → 30.
- **Değişmeyen:** binaların ve araçların ölçüsü, tır yolları, avlunun düzeni, ışık, kazanç.

Önce/sonra resimleri `tesis-boya/` klasöründe (`2-` ile başlayanlar; repoya girmez).

## Tır özelleştirmeye hazırlık

Sahip ileride ETS'deki gibi tır modifiyesi istiyor. Şimdi ekranı ve satışı yok, yalnız tır buna uygun kuruldu (`FacilityTruckLook`, `FacilityTruckView`):

| Ne değişir | Nasıl | Yeni model ister mi |
| --- | --- | --- |
| Kabin rengi | `SetCabPaint` | Hayır |
| Dorse şeridi | `SetLivery` | Hayır |
| Jant | `SetRims`, sayfada üç jant var | Hayır, yeni jant = sayfada yeni resim |
| Takılan parça | `Spot`: tepe lambası, güneşlik, ön koruma, plaka, iki yan | Yalnız parçanın kendisi |

Yalnız görünümdür; hız ve kazanç vermez. Neyin oyuncuya ait olduğunu sunucu söyler.

## Ölçüm (bu bilgisayarda, aynı avlu, 4 tır)

| | Boyasız | İlk parça | Şimdi (2 forklift fazlasıyla) |
| --- | --- | --- | --- |
| Ekran kartına giden çizim | 397 | 352 | 340 |
| Üçgen | 9.783 | 9.782 | 10.410 |
| Bir karenin süresi (ortanca) | 1,17 ms | 1,25 ve 1,32 ms | 1,41 ms |
| Resim dosyaları | yok | 1,2 MB | 2,0 MB |

Telefonda ölçülmedi.

## Nasıl çalışır

- `tools/tesis-boya/boya.py` dört resmi çizer: `FacilityPaint.png` (2048×2048, bütün yüzeyler), `FacilityConcrete.png`, `FacilityAsphalt.png`, `FacilityTyreMark.png`. Kaynağı sahibin Gemini resimleridir.
- `FacilityPaint.cs` her yüzeyin sayfadaki yerini söyler; iki dosyadaki hücre tablosu aynı olmalıdır.
- Şirket rengi alan yerler sayfada gridir, rengi malzeme verir.
- Modeller kurulurken aynı oturumda resim çekilmez: kayık görünür. Yeni oturumda doğrudur.
