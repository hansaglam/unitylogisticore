# Tesis model slotları

Tesis sahnesindeki araç, bina ve konveyör görselleri **model slotlarından** gelir (9 Aralık kararı). Her slotta primitive'lerden üretilmiş basit bir varsayılan prefab var. 12 Aralık'ta sahibin kararıyla Kenney yerine **kendi low-poly modellerimiz** ProBuilder ile üretilmeye başlandı (aşağıda); bir model değişince yalnız slottaki prefab değişir, kod değişmez.

## Nerede

| Ne | Yol |
|---|---|
| Slot listesi (kit) | `Assets/Game/Facility/Models/FacilityModelKit.asset` (`FacilityModelKit`) |
| Varsayılan prefablar | `Assets/Game/Facility/Models/Default/<Slot>.prefab` |
| Hazır model bırakma klasörü | `Assets/Game/Facility/Models/<Slot>.prefab` / `.fbx` / `.obj` |

Kit ve varsayılan prefablar **LogistiCore → Facility → Setup and Recreate Facility Scene** menüsüyle üretilir. Varsayılanlar her çalıştırmada yeniden yazılır; elle değiştirilmiş bir dosyaya dokunulmaz.

## Slotlar

Kutu: modelin sığdırıldığı sabit kutu (merkez · boyut, metre, slot çapasının yerel uzayında). Kutular ve ayak izleri koddadır (`FacilityModelKit`, `FacilityYardRoutes`); model ne olursa olsun trafik ve çarpışma kuralları değişmez.

| Slot | Ne | Kutu | Yerleşim |
|---|---|---|---|
| `TruckCab` | Tır kabini, şasi, ön tekerlekler; ön yüz −Z | (0, 1.85, 0.6) · 2.5×3.7×3.6 | Orantılı |
| `Trailer` | Dorse ve tekerlekleri; arka +Z | (0, 2, 0) · 2.5×4×12 | Orantılı |
| `Forklift` | Forklift gövdesi (çatal yok) | (0, 1.1, 0.5) · 1.2×2.2×1.6 | Orantılı |
| `Worker` | Ayakta çalışan, ~1.8 m, yüzü +Z | (0, 0.9, 0) · 0.6×1.8×0.4 | Orantılı |
| `Pallet` | Yüklü palet (yığınlar ve çataldaki palet) | 1.2×0.98×1.2 | Orantılı |
| `WarehouseBase` | Ana depo binası (duvar, çatı, kaide) | 24×16 m ayak izi + çatı payı, 9.4 m | Kutuyu doldurur |
| `Wing` | Ek rampanın getirdiği bina kanadı | 8×12 m ayak izi, 9.3 m | Kutuyu doldurur |
| `RampDoor` | Rampanın sarmal kapı kanadı | Birim kutu; kapı açıklığına gerilir | Kutuyu doldurur |
| `ColdRoom` | Soğuk oda ve soğutma ünitesi | 8×12 m ayak izi, 7.95 m | Kutuyu doldurur |
| `Conveyor` | Kapı yanındaki bantlı konveyör, +Z yönünde | (0, 0.4, 0) · 0.7×0.8×2.6 | Kutuyu doldurur |
| `CurtainTrailer` | Başka firmanın tenteli dorsesi (park etmiş süs), arka +Z | `Trailer` ile aynı: (0, 2, 0) · 2.5×4×12 | Orantılı |
| `Van` | Başka firmanın kamyoneti (park etmiş süs), ön −Z | (0, 1.3, 0) · 2.1×2.6×5.6 | Orantılı |
| `TreeRound` | Yuvarlak taçlı ağaç (ağacın kendi ölçeğinden önce) | (0, 2.2, 0) · 3×4.4×3 | Orantılı |
| `TreeConifer` | Kozalaklı ağaç | (0, 2.45, 0) · 2.6×4.9×2.6 | Orantılı |
| `TreePoplar` | Uzun, ince kavak | (0, 3.1, 0) · 1.8×6.2×1.8 | Orantılı |
| `Booth` | Kapı içindeki güvenlik kulübesi; pencere şeritlere (+Z), kapı doğuya (+X) | (0, 1.45, 0) · 3.2×2.9×2.2 (2.6×1.6 m ayak izi + 0.3 m çatı payı) | Kutuyu doldurur |

"Orantılı": model oranı korunarak kutuya sığdırılır, kutunun tabanına oturur. "Kutuyu doldurur": her eksende kutu boyutuna gerilir. Prefab köküne `FacilityModelPrefab` bileşeni eklenerek bu davranış değiştirilebilir (Uniform / Stretch / AsAuthored).

Hareketli parçalar isimle bulunur, model ne olursa olsun çalışır:
- Tekerlekler `Wheel…`, ön tekerlekler `WheelFront…` (dönme ve direksiyon).
- Konveyörde `Belt…` adlı renderer'ın dokusu kayar, `Roller…` döner, `Carton…` bant üzerinde ilerler.
- Kapı, çalışan gövdesi, çatallar ve dorse giydirme yüzeyleri slot çapasında durur; modelle birlikte değişmez.

## Kendi low-poly modellerimiz (ProBuilder, 12 Aralık)

Menü: **LogistiCore → Facility → Build Low-Poly Models** (`FacilityModelBuilder`). Paket: `com.unity.probuilder` 6.1.2 (Unity 6000.3'ün doğruladığı sürüm).

- Üretilenler (12 Aralık): `WarehouseBase`, `Wing`, `RampDoor`, `TruckCab`, `Trailer`, `Forklift`.
- Üretilenler (13 Aralık, ikinci tur): `Pallet` (yüklü palet: üç kızak, tabla, iki farklı boy koli bloğu, çember), `CurtainTrailer` (tenteli dorse, yanlarda dikey kayışlar), `Van` (kamyonet: kasa, eğik ön cam, yan şerit, farlar), `TreeRound`, `TreeConifer`, `TreePoplar` (altı yüzlü gövde/taç ve koniler) ve `Booth` (kulübe: kaide, duvar, pencere şeridi, kapı, düz çatı). Çit modeli yapılmadı: uzun kenarlar boyunca tekrar eden panel üçgen bütçesini zorluyor, mevcut çit kalıyor.
- Yeni şekiller: dik silindir (`Column`) ve koni (`Cone`); ağaçlar bunlarla, altı yüzle yapılır.
- Şekiller veri olarak `FacilityModelBlueprints` içinde (kutu, kama, üçgen prizma çatı, çok yüzlü silindir tekerlek). ProBuilder şekilleri parça kutularına oturtulur, gruplar `CombineMeshes` ile birleştirilir. Pah yok, düz renk, tesisin ortak paleti (`Generated/Facility*.mat`); yeni malzeme yok.
- Prefablar bırakma klasörüne yazılır: `Assets/Game/Facility/Models/<Slot>.prefab`, `LogistiCoreBuiltModel` etiketiyle. Kit bu slotları onlara bağlar; primitive varsayılanlar yedek olarak kalır.
- ProBuilder bileşeni prefabda kalır, sahip modeli ProBuilder'da düzenlemeye devam edebilir. Elle değiştirilmiş (etiketsiz) bir dosyanın üstüne yazılmaz.
- Menü ardından tesis kurulumunu da çalıştırır; sahne yeni modellerle açılır. Modelleri silip kurulum menüsünü çalıştırınca primitive'lere dönülür.
- Ölçü: araçlar slot kutularında olduğu gibi yazılır (AsAuthored). Kabin önü −1.2 m'de, dorse arkası +6 m'de. Binalar standart ayak izindeki kutuda yazılır ve ayak izine gerilir (Stretch). Kapı birim kutudadır.
- Dock yüzü rampa kapılarının önünde boş kalır: kaide bandı rampa yüksekliğinin altında, pencereler kanopinin üstünde, kapı önlerinde pilaster yok.
- Hareketli parçalar ayrı gruplardır: tekerlekler (`Wheel…`, kabinde `WheelFront…`), forkliftte `Mast` ve `Beacon`.
- Bütçe: tam bahçe (5 tır, 5 forklift, 5 kapı, depo, 3 kanat) yaklaşık 14 bin üçgenin altında. Her grup bir renderer'dır, primitive varsayılanlardan azdır. Collider yok.
- Süs bütçesi (13 Aralık): palet 84, ağaç 48 (eski primitive ağaç 24–36), kamyonet 448, tenteli dorse 508, kulübe 84 üçgen. Bütün süs (65 ağaç, 20 palet katı, 3 tır, 2 kutu + 2 tenteli dorse, 1 kamyonet, kulübe) 9 068 üçgen; önceki hâli yaklaşık 6 400. Süsler statik birleştirildiği için renderer sayısı artmaz. Sahnenin tamamı için 20 bin sınırı `FacilityPerformanceTests` ile Unity'de doğrulanır.
- Süs araçların renkleri: kamyonetin kasası oyuncunun kabin boyasıyla, tenteli dorsenin tentesi dorse boyasıyla yazılır; sahne kurulumu bunları her firmanın rengine boyar (5 firma, 5 renk çifti; kamyonet sarı). Ağaçların yarısı koyu yeşile boyanır. Dışarıdan gelen bir model kendi rengini korur.

## Model nasıl değiştirilir

1. Modeli projeye al (FBX/OBJ ya da prefab). Kaynağını ve lisansını `docs/assets-lisanslar.md`'ye yaz.
2. İki yoldan biri:
   - Kit'i (`FacilityModelKit.asset`) seç, Inspector'da ilgili slota sürükle. **Ya da**
   - Dosyayı `Assets/Game/Facility/Models/<Slot>.fbx` (veya `.prefab`/`.obj`) adıyla bırak.
3. Bitti. Play'de araçlar, işçiler, kapılar ve konveyörler yeni modeli kullanır. Editörde sahnede de görmek ve sabit sahne parçalarını (bina, park etmiş tırlar, palet yığınları) güncellemek için kurulum menüsünü bir kez çalıştır.

Süs araçlar, ağaçlar ve palet yığınları birleştirilmiş statik sahnenin parçasıdır; kulübe çitin altında kendi slot çapasıyla durur. Bunlar oyun sırasında değişmez, yeni model için kurulum menüsünü çalıştırmak gerekir.

Varsayılana dönmek için slotu boşalt (veya bırakılan dosyayı sil) ve kurulum menüsünü çalıştır. Modelin önü −Z'ye bakmalı (tır ve forklift). Park etmiş başka firma tırları varsayılan modelde ve kendi low-poly modellerimizde farklı renk alır; dışarıdan gelen bir model kendi rengini korur.

## Animasyon notları

Tümü görsel ve karede bellek ayırmaz.

- Tır: hızlanıp frenlerken kabin hafifçe eğilir. Virajda ön tekerlekler döner, gövde hafif yatar. Tırın kökü, yani ayak izi, her zaman sahanın verdiği yerde kalır.
- Tır mafsalı (12 Aralık): kabin dorseden ayrı döner, king pin'in (kökten 5 m önde) gittiği yöne bakar. Kazanç 0,65, en çok 34°, ±1,5 m'de yumuşatılır. Her hareketin iki ucunda 2,5 m içinde düzelir; park etmiş, beklemedeki ve yanaşmış tır düz durur.
- Mafsal çarpışmaya katılır. Kapladığı alan dorse kutusuyla kabin kutusunun birleşimidir (kabin kutusu king pin'in 0,6 m arkasından kabin önüne). Bölge talepleri ve trafik testleri bu iki kutuyla yapılır; kurallar aynı kalır (iç içe geçme yok, aynı anda tek yanaşma).
- Hızlanma ve yavaşlama yumuşaktır (yükseltilmiş kosinüs). Süre ve mesafe eskisiyle aynıdır.
- Forklift: paleti yumuşak kaldırıp indirir, taşırken direği geriye yatar. Bizim modelde ayrıca tekerlekler gidilen yola göre döner, gövde kalkışta ve frende hafif eğilir (en çok 2,5°). Sürerken tepe lambası yanıp söner.
- Rampa kapısı: tır yanaşmadan 0,5 sn önce tam açılır, tır ayrıldıktan 0,8 sn sonra kapanır. Kapanınca 4 cm hafifçe sekip oturur. Konveyör kapı açıkken çalışır.
- Çalışanlar: yürürken zıplar, iki yana sallanır. Köşelerde yumuşak döner, kol ve bacaklarını sallar (`LegLeft/LegRight/ArmLeft/ArmRight` adlı parçalar).
- Eski cihaz ayarı: `FacilityForkliftView.DetailMotion` ve `FacilityWorkers.DetailMotion` kapatılınca ek hareketler durur. Kameranın yumuşatma ve ataleti `FacilityCameraRig.ConfigureFeel(0, 0, 0, 0)` ile kapanır.

## Kamera (12 Aralık)

- Tekerlek zoomu 0,12 sn, pinch 0,05 sn ile yumuşatılır. Zoom noktası sabit kalır.
- Pan ve pinch bırakılınca hız korunur ve 0,28 sn'lik sönümle durur. Sınıra değen eksen hemen durur.
- Dokunuş, ataleti ve süzülmeyi keser.
- Tesis açılınca görüş 1,3 kat geniş başlar, 0,9 sn'de başlangıç kadrajına süzülür.
- Sınırlar ve kadraj değişmedi.
