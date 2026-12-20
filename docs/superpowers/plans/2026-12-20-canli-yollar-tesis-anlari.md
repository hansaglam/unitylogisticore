# Canlı Yollar ve Tesis Anları — Uygulama Planı

> **Ajanlar için:** Bu plan, terminaldeki Claude Code oturumuna adım adım verilen istemlerle uygulanır (sahibin çalışma biçimi). Adımlar `- [ ]` ile işaretlenir. Her görev kendi filtreli testleriyle biter; tam EditMode + PlayMode koşusu ve diğer ekran boyutları yalnız commit noktalarından hemen önce bir kez yapılır.

**Amaç:** Türkiye haritasında yer adlı, animasyonlu ve karar yaptıran yol olayları (iyi sürprizler dahil) ve tesiste dokunup çözülen küçük anlar; ikisi de günlük görevlere bağlı, v2.0'a tam olarak.

**Mimari:** İki özellik de mevcut yol olaylarının yöntemini izler. Olaylar ve anlar sunucu saatinden ve kimlikten sha256 ile deterministik hesaplanır ve saklanmaz; yalnız ödenen anlar ve günlük sayaç yazılır. İstemci yalnız gösterir ve niyet gönderir.

**Teknoloji:** Firebase Cloud Functions (TypeScript 5.9.3, Node 22), Firestore emulator, Unity 6000.3.23f1 uGUI (koddan kurulan arayüz), node:test.

**Tasarım:** `docs/design/canli-yollar-tesis-anlari.md` (bu plan onu uygular; ikisini birlikte okuyun).

## Genel kısıtlar

- İstemci niyet gönderir, backend karar verir. İstemcide olay, an, ödül, süre ya da gider hesabı yok.
- Finansal komutlar (`resolveFacilityMoment`, `rerouteDelivery`) tek idempotency anahtarı kullanır, asla otomatik yeniden denenmez.
- Sözleşme değişikliği önce `docs/api-contracts/` altında yazılır. Yalnız emulator (`demo-logisticore-local`); deploy, canlı ve migration yok.
- Yeni callable'lar `LIVE_CLOSED_CALLABLES` listesine girer; canlıda sahiple birlikte açılır.
- Eski politika ve katalog sürümleri (`road_events_v1/v2`, `lc_dev_contract_v1..v8`) bayt bayt aynı kalır; eski teslimatlar eskisi gibi okunur ve tamamlanır.
- Yalnız karayolu, yalnız Türkiye içi. Olay türleri ve yer adları veridir; Türkiye'ye özel kod yok.
- Oyuncuya görünen her metin `*Content.cs` + en/tr/de tablolarında. Süreler geri sayım; saat Türkiye (UTC+3, `LocalizedFormatting.GameUtcOffset`).
- Serin cam görünüm; kehribar yalnız ödül tutarı ve birincil düğmede. 44 pt dokunma, safe area, çakışma ve taşma denetimleri gevşetilmez. İkonlar yalnız Material Symbols Rounded (`UiIcons`, lisans satırıyla).
- `Update` içinde alloc ve per-frame log yok; ekranda olmayan olay/an çizilmez.
- `python -I tools/check-unity-messages.py` 0 bulgu; yardımcı metoda Unity mesaj adı verilmez.
- Değişecek mevcut testler önce listelenir, sahibin onayı olmadan değiştirilmez.
- Commit etme: `Localization Settings.asset`, işe ait olmayan tablo satırları, `MapTurkeyCatalog.cs` satır sonları, `.vscode/`, `ProjectSettings/`, `Packages/`, `*.slnx`, tasarım görüntüleri; test yan etkisi yalnız id ise `Facility.unity`/`Pallet.prefab` geri alınır.

## İnceleme odağı (testlerin yakalaması gereken, en olası önce)

1. **Oyuncu rota seçerken olay değişir:** seçilen rota artık geçerli değilse sunucu `ROUTE_NOT_AVAILABLE` döner; istemci sözleşmeleri yeniden okur ve kartı tazeler, tekrar göndermez. → Görev 8 testi.
2. **Aynı ana iki kez dokunma / ağ gecikmesi:** tek ödül yazılır; ikinci çağrı aynı anahtarla aynı makbuzu, farklı anahtarla `MOMENT_ALREADY_RESOLVED` alır. → Görev 5 testi.
3. **Süresi dolmuş ana dokunma (uygulama arka planda kalmış):** `MOMENT_NOT_ACTIVE`; istemci işareti sessizce kaldırır, hata penceresi açmaz. → Görev 5 ve Görev 10 testleri.
4. **Günlük sınır oturum ortasında dolar:** sunucu yeni an üretmez; istemci kalan işaretleri kaldırır, "bugünlük bitti" yazısı göstermez. → Görev 5 ve Görev 10 testleri.
5. **Rota değiştirme hakkı bitmiş teslimat:** karar şeridi "Rotayı değiştir" seçeneğini göstermez; yalnız bilgi olarak kalır. → Görev 4 ve Görev 9 testleri.

---

### Görev 1: Sözleşmeler ve belgeler

**Dosyalar:**
- Değiştir: `docs/api-contracts/ROUTE_CHOICE_CONTRACT.md` (yeni bölüm "İ10 eki — road_events_v3, yer adları, rota değiştirme önizlemesi")
- Oluştur: `docs/api-contracts/FACILITY_MOMENTS_CONTRACT.md`
- Değiştir: `docs/api-contracts/DAILY_QUESTS_CONTRACT.md` (türler `road`, `facility`)
- Değiştir: `Assets/Game/Backend/CLIENT_CONTRACTS.md` (yeni callable'lar, canlıda kapalı)
- Değiştir: `docs/design/yil-sonu-plani.md` (v2.0 kapsamına iki özellik; v2.1 satırından "yol olayları" çıkar)

**Arayüzler (sonraki görevlerin dayandığı adlar):**
- Politika `road_events_v3`, katalog `lc_dev_contract_v9` (v8'in aynısı, yalnız `eventPolicy:"road_events_v3"` ve yeni hash).
- Olay türü `clear_road`: yalnız `motorway` ve `trunk` kenarları, her mevsim; aday 90 bps/saat, süre 60–120 dk, ek sürüş −10…−25 dk. Kenarın süresi taban sürüşün %50'sinin altına inmez.
- Olay DTO'suna isteğe bağlı `placeKey` (ör. `place.tr.bolu_dagi`); yoksa alan yazılmaz.
- Okuma `getMyRerouteOptions` istek `{protocolVersion:1, deliveryId}` → `result:{deliveryId, eventId, edgeId, placeKey?, enterInMs, reroutesLeft, continue:{arrivalDeltaMs}, options:[{routeId, routeKind, arrivalDeltaMs, costDeltaMinor:"<string>", currency:"LGC", scale:2}]}`. Etkileyen olay yoksa `eventId:null`, `options:[]`.
- An politikası `facility_moments_v1`: dilim 20 dk; türler `pallet_tipped`, `truck_at_gate`, `staff_break`; an etkin süresi 30 dk; aynı anda en fazla 3 etkin an; günde (Türkiye günü, 21:00Z sınırı) en fazla 6 ödüllü çözüm; ödül aday `pallet_tipped` 150 LGC + 5 XP, diğerleri 100 LGC + 3 XP.
- Okuma `getMyFacilityMoments` `{protocolVersion:1}` → `result:{policy, dayKey, resolvedToday, dailyLimit, moments:[{momentId, type, anchor:{kind:"ramp"|"gate"|"staff", index}, startsAt, endsAt, rewardMinor:"<string>", rewardXp, currency, scale}]}`.
- Komut `resolveFacilityMoment` `{momentId}` + idempotencyKey → `result:{momentId, status:"resolved", rewardMinor, rewardXp, balance, xp, level, resolvedToday}`. Hatalar `MOMENT_NOT_ACTIVE` (failed-precondition), `MOMENT_ALREADY_RESOLVED` (already-exists), `MOMENT_DAILY_LIMIT` (resource-exhausted); messageKey'ler `errors.moment_not_active` vb.
- Saklama: `v2Companies/{companyId}/facilityMoments/{dayKey}` belgesi `{schemaVersion:1, resolvedIds:[...], count}`; ledger reason `facility_moment`, source `moment_{momentId}`.
- Görev türleri: `road` params `{kind:"avoid_event"|"reroute_event"|"winter_pass"}`, `facility` params `{}`.

- [x] Adım 1: Yukarıdaki adları ve kuralları sözleşme belgelerine yaz; eski sürümlerin değişmediğini açıkça belirt.
- [x] Adım 2: Sahip/Claude incelemesi için rapor ver (kod yok).
- [x] Adım 3: Commit `docs(backend): road events v3, facility moments and quest types contracts` (tasarım belgesi ve bu plan dahil).

### Görev 2: Yer adları

**Dosyalar:** Oluştur `backend/functions/src/roadPlaceNames.ts`; Değiştir `roadEventsModel.ts` (`roadEventDto`), `contracts.ts` (rota seçeneklerindeki olaylar), `Assets/Game/Map/MapContent.cs` + Map tabloları; Test `backend/tests/roadPlaceNames.unit.test.mjs`.

**Arayüzler:** Üretir `ROAD_PLACE_KEYS: Readonly<Record<string, string>>` (edgeId → placeKey) ve `placeKeyForEdge(edgeId: string): string | undefined`. Adlar ağ hash'ine giren `roadNetwork` verisinin dışında tutulur (yeni ağ sürümü gerekmez). `getMyDeliveries` DTO'sundaki `plan.delays[]` öğelerine isteğe bağlı `eventType` ve `placeKey` eklenir (Görev 9'daki gecikme notu için).

- [ ] Adım 1: Test: bütün `mountainPass` kenarlarının bir `placeKey`'i var; her anahtar `trGeoData` içinde var olan bir kenara işaret ediyor; `e-81-14` → `place.tr.bolu_dagi`; `lc_tr_roads_v1` hash'i değişmedi.
- [ ] Adım 2: Koş, başarısız olduğunu gör.
- [ ] Adım 3: Tabloyu yaz (önce dağ geçitleri; Bolu Dağı, Sertavul, Zigana, Kop, İstanbul köprüleri); DTO'ya `placeKey` ekle. Adlar Map tablolarına en/tr/de.
- [ ] Adım 4: `npm run check` geçer.

### Görev 3: `road_events_v3` ve `clear_road`

**Dosyalar:** Değiştir `roadEventsModel.ts`, `devContract.ts`/`devContractIds.ts` (`lc_dev_contract_v9`), seed; Test `backend/tests/roadEventsV3.unit.test.mjs`, `backend/tests/contractV9.emulators.test.mjs`.

**Arayüzler:** Üretir `ROAD_EVENT_POLICY_V3 = "road_events_v3"`, `ROAD_EVENT_RULES_V3`; `activeEventAt(..., policy)` v3'ü tanır. `generateCompanyContractOffers` yeni havuzları v9 ile üretir.

- [ ] Adım 1: Testler: v1/v2 politika hash'leri ve aynı girdideki olaylar değişmedi; v3'te `clear_road` yalnız motorway/trunk kenarlarında; `clear_road` ile kenar süresi taban sürüşün %50'sinin altına inmiyor; aynı girdi → aynı olay; v8 teslimatı tamamlanınca ödeme değişmedi; v9 teklifinde `eventPolicy:"road_events_v3"`.
- [ ] Adım 2: Koş, başarısız olduğunu gör.
- [ ] Adım 3: Uygula.
- [ ] Adım 4: `npm run check` ve `npm run test:emulators` geçer.

### Görev 4: `getMyRerouteOptions`

**Dosyalar:** Oluştur `backend/functions/src/rerouteOptions.ts`; Değiştir `index.ts`, `liveCallables.ts` (kapalı listeye ekle); Test `backend/tests/rerouteOptions.emulators.test.mjs`.

**Arayüzler:** Tüketir Görev 1'deki DTO; mevcut `routePlanModel` ve `rerouteDelivery` kurallarıyla aynı hesap (önizleme ile komut aynı sonucu verir).

- [ ] Adım 1: Testler: önündeki kenarda olay olan teslimat için `eventId` ve `enterInMs > 0`; dönen seçeneği `rerouteDelivery` ile seçince varış ve gider önizlemeyle aynı; `reroutesLeft:0` ise `options:[]`; başka şirketin teslimatı `NOT_FOUND`; olay yoksa `eventId:null`.
- [ ] Adım 2–4: Koş/uygula/koş; `npm run check`, ilgili emulator testleri.

### Görev 5: Tesis Anları backend

**Dosyalar:** Oluştur `backend/functions/src/facilityMomentsModel.ts` (saf hesap), `backend/functions/src/facilityMoments.ts` (callable'lar); Değiştir `index.ts`, `liveCallables.ts`; Test `backend/tests/facilityMoments.unit.test.mjs`, `backend/tests/facilityMoments.emulators.test.mjs`.

**Arayüzler:** Üretir `momentsAt(companyId: string, facility: FacilityCapacity, nowMs: number): FacilityMoment[]` (saf, deterministik; `sha256("facility_moments_v1|" + companyId + "|" + bucket)`). Durum filtresi: `pallet_tipped` yalnız teslim alınmış rampa ≥ 1 ve forklift operatörü ≥ 1; `staff_break` yalnız personel ≥ 1; `truck_at_gate` her tesiste.

- [ ] Adım 1: Unit testler: aynı girdi → aynı anlar; personelsiz tesiste `staff_break` yok; aynı anda en fazla 3; Türkiye günü sınırı 21:00Z.
- [ ] Adım 2: Emulator testleri (İnceleme odağı 2–4): aynı anahtarla iki çağrı → tek ledger kaydı, aynı makbuz; farklı anahtarla ikinci → `MOMENT_ALREADY_RESOLVED`; süresi dolmuş → `MOMENT_NOT_ACTIVE`, bakiye değişmez; 7. çözüm → `MOMENT_DAILY_LIMIT`; sınır dolunca `getMyFacilityMoments` `moments:[]`.
- [ ] Adım 3–4: Uygula; `npm run check`, emulator testleri.

### Görev 6: Görev türleri `road` ve `facility`

**Dosyalar:** Değiştir `dailyQuestsModel.ts`, `dailyQuests.ts`, `devDailyQuests.ts`, `deliveries.ts` (startDelivery/rerouteDelivery ilerleme), `facilityMoments.ts`; Test `backend/tests/dailyQuests.unit.test.mjs`, `dailyQuests.emulators.test.mjs` (yeni testler eklenir, mevcutlar değişmez).

- [ ] Adım 1: Testler: olaylı kenarı içermeyen rota seçilip olaylı rota da varken başlatılan teslimat `avoid_event` ilerletir; olay yüzünden yapılan `rerouteDelivery` `reroute_event` ilerletir; kışın dağ geçidi içeren teslimat ödülü `winter_pass` ilerletir; `resolveFacilityMoment` `facility` ilerletir; eski görev türleri aynı.
- [ ] Adım 2–4: Koş/uygula/koş. **Commit noktası A (backend):** `npm run validate`, sonra commit'ler `feat(backend): ...`.

### Görev 7: Haritada yer adlı, animasyonlu olaylar

**Dosyalar:** Değiştir `Assets/Game/Map/MapRoadEventLayer.cs`, `MapRoadEventChip.cs`, `MapRoadEventsRead.cs` (placeKey, clear_road); Oluştur `Assets/Game/Map/MapRoadEventFx.cs` (+.meta); Değiştir `MapContent.cs`/`OpsContent.cs` ve tablolar; Test `Assets/Game/Tests/MapRoadEventFxTests.cs`, mevcut `MapRoadEvent*` testleri (değişecekler önce listelenir).

**Arayüzler:** `MapRoadEventFx` tür başına döngü animasyonu: `snow` düşen taneler, `pass_closure` dönen uyarı ışığı, `accident` nabız, `road_works` yavaş dönen uyarı, `clear_road` kenar boyunca akan ışık. Kamera uzakken küçülür ya da durur; ekran dışı çizilmez; havuzlanmış nesneler.

- [ ] Adım 1: Testler: `placeKey` varsa etiket yer adını, yoksa uç şehirleri yazar; bilinmeyen tür hata vermeden genel ikona düşer; 50 olayda `Update` alloc 0 (profiler GC marker); ekran dışı olayın görseli kapalı.
- [ ] Adım 2–4: Koş/uygula/koş. 844×390 öneri görüntüleri `docs/design/canli-yollar/` (commit edilmez).

### Görev 8: Rota seçiminde olaylar

**Dosyalar:** Değiştir `MapRouteChoice.cs`, `MapDispatchCard.cs`, `MapDispatchCopy.cs`, `ClientRouteChoice.cs`; Test `Assets/Game/Tests/MapRouteChoice*Tests.cs`.

- [ ] Adım 1: Testler: seçenekte etkin olay varsa ikon + yer adı + ek süre görünür; `clear_road` iyi sürpriz olarak (kehribar değil, camgöbeği) görünür; `ROUTE_NOT_AVAILABLE` sonrası sözleşmeler yeniden okunur ve komut tekrar gönderilmez (İnceleme odağı 1).
- [ ] Adım 2–4: Koş/uygula/koş.

### Görev 9: Yoldaki karar şeridi

**Dosyalar:** Oluştur `Assets/Game/Map/MapRerouteOptionsRead.cs`, `Assets/Game/Map/MapRoadDecisionStrip.cs` (+.meta); Değiştir `ClientProtocol.cs`/`ClientReadModels.cs` (DTO), `MapDispatch.cs` (mevcut reroute komutu); Test `Assets/Game/Tests/MapRoadDecisionStripTests.cs`.

**Arayüzler:** Tetik: `onMyRoutes` içinde bir teslimat + `getMyRerouteOptions.enterInMs ≥ 120000`. Teslimat başına en fazla bir şerit; kapatılan `eventId` oturum boyunca hatırlanır. "Devam et" komut göndermez; "Rotayı değiştir" mevcut `rerouteDelivery`'yi tek anahtarla gönderir, otomatik tekrar yok.

Ayrıca teslimat satırı ve sonuç ekranı, `plan.delays[]`'te olay kaynaklı gecikme varsa tek satır not gösterir: "Bolu Dağı'nda kar yüzünden 1 dk geç vardı" (değerler DTO'dan; `MapRoadDeliveryItem.cs`, `MapDeliveryResult.cs`).

- [ ] Adım 1: Testler: gecikme notu yalnız `plan.delays[]` doluyken ve yer adıyla görünür, `clear_road` için "erken vardı" yazar; `enterInMs < 120000` iken şerit yok; `reroutesLeft:0` iken yalnız bilgi, düğme yok (İnceleme odağı 5); aynı olay için ikinci şerit yok; değerler DTO'dan aynen.
- [ ] Adım 2–4: Koş/uygula/koş.

### Görev 10: Tesis Anları sahnesi

**Dosyalar:** Oluştur `Assets/Game/Facility/FacilityMomentsSource.cs`, `FacilityMomentsDemo.cs`, `FacilityMomentView.cs` (+.meta); Değiştir `FacilityGestures.cs` (palet sürükleme), `FacilityHudAdapter.cs` (ödül uçuşu), `OpsContent.cs` + tablolar, gerekirse yeni ikon (kahve: `coffee`); Test `Assets/Game/Tests/FacilityMoments*Tests.cs`.

**Arayüzler:** Kaynak `getMyFacilityMoments`'i Tesis açılınca ve an çözülünce okur; komut `resolveFacilityMoment`. Bağlantı noktaları `anchor.kind/index` → rampa, kapı, personel konumu (`FacilityV3Layout`). Palet hareketi affedici: yarıya kadar sürükleme ya da tek dokunuş çözer. Animasyon < 1 sn; ödül kehribar tutarla üst bardaki paraya uçar.

- [ ] Adım 1: Testler: ekranda en fazla 3 işaret; `MOMENT_NOT_ACTIVE` ve `MOMENT_DAILY_LIMIT` işareti sessizce kaldırır, pencere açmaz (İnceleme odağı 3–4); çift dokunuş tek komut gönderir; palet %50 sürüklemede çözülür; işaret dokunma alanı ≥ 44 pt.
- [ ] Adım 2–4: Koş/uygula/koş. 844 öneri görüntüleri.

### Görev 11: Günlük görev arayüzü

**Dosyalar:** Değiştir `Assets/Game/UI/DailyPanel.cs`, `ClientDailyModels.cs`, `OpsContent.cs` + tablolar; Test `Assets/Game/Tests/Daily*Tests.cs`.

- [ ] Adım 1: Testler: `road` ve `facility` görevleri doğru metin ve ikonla görünür; bilinmeyen tür eskisi gibi genel satıra düşer.
- [ ] Adım 2–4: Koş/uygula/koş.

### Görev 12: Kapanış

- [ ] Adım 1: Görüntüler 844 / 932 / 1920 / iPad: harita olayları, rota seçimi, karar şeridi, tesis anları (palet hareketi dahil), görev satırları.
- [ ] Adım 2: Tam EditMode + PlayMode; `npm run validate`; kural denetimi (en/tr/de). Bilinen kırmızılar dışında yeni kırmızı varsa commit yok.
- [ ] Adım 3: **Commit noktası B (istemci):** `feat(unity-map): ...`, `feat(unity): facility moments ...`, `test(...)`, `docs(...)`. Push sahibin "push edelim" demesiyle.
