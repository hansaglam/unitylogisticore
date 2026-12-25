# ACHIEVEMENT_CONTRACT — `achievements_v1`: başarımlar (rozetler)

Durum: **ONAYLI** (25 Aralık 2026). Sahip başarımları istedi ("bunların da hepsini yapalım"); on iki başarımın seçimi ve hedef sayıları gece çalışmasında önerildi, sahip aynı gün onayladı. Yalnız emulator (`demo-logisticore-local`); **production/deploy/migration BLOCK devam eder.** `getMyAchievements` canlıda kapalıdır, sahiple birlikte açılır.

CLIENT SENDS INTENT. BACKEND VALIDATES AND DECIDES. İlerlemeyi ve kazanılıp kazanılmadığını yalnız sunucu hesaplar.

## 1. Kurallar

- Başarımlar **ödül vermez**: LGC, XP, Altın ya da Şirket Puanı yok. Yalnız rozettir. Ödül eklenecekse ayrı karar, ekonomi hesabı ve yeni politika kimliği gerekir.
- **Hiçbir şey yazılmaz.** Her başarım, sunucunun zaten tuttuğu durumdan okunur; eski oyuncular hak ettiklerini ilk okumada görür, veri taşıma gerekmez.
- Ölçülerin hepsi yalnız artar. Tek istisna şehirlerdir: bir satın alma iade edilince kilitlenen şehir sayılmaz, o rozet yeniden "kilitli" görünebilir (STORE_PURCHASE_CONTRACT iade kuralı).

## 2. Politika `achievements_v1`

| Sıra | `achievementId` | Ölçü | Hedef | Kaynak |
| --- | --- | --- | --- | --- |
| 1 | `first_delivery` | `deliveries` | 1 | Şirket Puanı belgesindeki teslimat sayısı (COMPANY_SCORE_CONTRACT `inputs.deliveries`) |
| 2 | `trucks_2` | `trucks` | 2 | Şirketin tır varlıkları (FLEET_CONTRACT) |
| 3 | `first_city` | `openedCities` | 1 | Oyuncunun kendi açtığı şehirler: LGC, Altın ya da paketle (CITY_UNLOCK_CONTRACT §6). Başlangıç şehirleri, merkez ve bedava komşular sayılmaz |
| 4 | `cold_room` | `coldRoom` | 1 | Teslim alınmış soğuk oda (FACILITY_CONTRACT §0.9) |
| 5 | `deliveries_25` | `deliveries` | 25 | aynı |
| 6 | `trucks_4` | `trucks` | 4 | aynı |
| 7 | `ramps_5` | `ramps` | 5 | Teslim alınmış rampalar, 2 sabit rampa dahil |
| 8 | `deliveries_100` | `deliveries` | 100 | aynı |
| 9 | `region_full` | en yakın bölge | bölgenin şehir sayısı | Bütün şehirleri açık bir coğrafi bölge (§2a) |
| 10 | `days_30` | `loginDays` | 30 | Alınan günlük giriş ödüllerinin toplamı (DAILY_QUESTS_CONTRACT, seri değil) |
| 11 | `deliveries_500` | `deliveries` | 500 | aynı |
| 12 | `cities_all` | `openCities` | 81 | Bütün açık şehirler; hedef katalogdaki şehir sayısıdır |

Sıra kolaydan zora doğrudur ve ekrandaki sıradır.

Yeni bir şirket, merkezine göre 10–11 açık şehir ve 6–7 bölgeyle başlar. Bu yüzden "10 şehir" ya da "7 bölge" gibi ilk gün kendiliğinden gelecek hedefler yoktur; şehir rozetleri oyuncunun açtığı şehirle başlar.

### 2a. `region_full`

Bölge başına açık ve toplam şehir sayılır. Satır, tamamlanmasına **en az şehir kalan** bölgeyi gösterir: `progress` o bölgenin açık, `target` toplam şehir sayısıdır; `region` alanı bölgenin katalog adıdır (`ege`, `ic_anadolu` …). Eşitlikte açık şehri çok olan, sonra katalogda önce gelen bölge seçilir. Bir bölge tamamlanınca satır hep onu gösterir.

## 3. Okuma: `getMyAchievements`

İstek `{"protocolVersion":1}` (başka alan yok). Salt okunur. Yanıt:

```json
{ "protocolVersion": 1, "serverTime": "2026-12-25T08:00:00.000Z",
  "result": { "hasCompany": true, "achievementsReady": true, "policy": "achievements_v1", "earned": 2,
    "achievements": [ { "achievementId": "first_delivery", "progress": 1, "target": 1, "earned": true } ] } }
```

- `region` yalnız `region_full` satırında vardır.
- `progress` hedefi aşmaz; `earned` ⇔ `progress == target`. `earned` (üst alan) kazanılanların sayısıdır.
- Ekonomi kurulmadıysa `achievementsReady:false` döner, liste yoktur.
- Tesis hazır değilse `ramps` ve `coldRoom` 0'dır; giriş ödülü hiç alınmadıysa `loginDays` 0'dır.
- Bozuk bir belge fail-closed `FAILED_PRECONDITION` verir; tahmini ilerleme gönderilmez.

## 4. İstemci

- Yalnız sunucunun gönderdiği ilerlemeyi gösterir; tanımadığı `achievementId` satırını atlar. Rozet adları ve resimleri istemcidedir.
- "Yeni" işareti, oyuncunun bu cihazda henüz görmediği rozetler içindir (`PlayerPrefs`, görüntü verisi); backend'e gitmez.
