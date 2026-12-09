# Tesis model slotları

Tesis sahnesindeki araç, bina ve konveyör görselleri **model slotlarından** gelir (9 Aralık kararı). Şimdilik her slotta primitive'lerden üretilmiş basit bir varsayılan prefab var; Kenney (CC0) ya da kendi low-poly modellerimiz hazır olunca yalnız slottaki model değişir, kod değişmez.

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

"Orantılı": model oranı korunarak kutuya sığdırılır, kutunun tabanına oturur. "Kutuyu doldurur": her eksende kutu boyutuna gerilir. Prefab köküne `FacilityModelPrefab` bileşeni eklenerek bu davranış değiştirilebilir (Uniform / Stretch / AsAuthored).

Hareketli parçalar isimle bulunur, model ne olursa olsun çalışır:
- Tekerlekler `Wheel…`, ön tekerlekler `WheelFront…` (dönme ve direksiyon).
- Konveyörde `Belt…` adlı renderer'ın dokusu kayar, `Roller…` döner, `Carton…` bant üzerinde ilerler.
- Kapı, çalışan gövdesi, çatallar ve dorse giydirme yüzeyleri slot çapasında durur; modelle birlikte değişmez.

## Model nasıl değiştirilir

1. Modeli projeye al (FBX/OBJ ya da prefab). Kaynağını ve lisansını `docs/assets-lisanslar.md`'ye yaz.
2. İki yoldan biri:
   - Kit'i (`FacilityModelKit.asset`) seç, Inspector'da ilgili slota sürükle. **Ya da**
   - Dosyayı `Assets/Game/Facility/Models/<Slot>.fbx` (veya `.prefab`/`.obj`) adıyla bırak.
3. Bitti. Play'de araçlar, işçiler, kapılar ve konveyörler yeni modeli kullanır. Editörde sahnede de görmek ve sabit sahne parçalarını (bina, park etmiş tırlar, palet yığınları) güncellemek için kurulum menüsünü bir kez çalıştır.

Varsayılana dönmek için slotu boşalt (veya bırakılan dosyayı sil) ve kurulum menüsünü çalıştır. Modelin önü −Z'ye bakmalı (tır ve forklift). Park etmiş başka firma tırları yalnız varsayılan modelde farklı renk alır; özel modelde kendi rengini korur.

## Animasyon notları

Tümü görsel, karede bellek ayırmaz: tır hızlanıp frenlerken kabin hafifçe eğilir, virajda ön tekerlekler döner ve gövde hafif yatar (tırın kökü, yani ayak izi, her zaman sahanın verdiği yerde kalır). Forklift paleti yumuşak kaldırıp indirir, taşırken direği geriye yatar. Rampa kapısı tır yanaşmadan 0,5 sn önce tam açılır, tır ayrıldıktan 0,8 sn sonra kapanır. Konveyör kapı açıkken çalışır. Çalışanlar yürürken zıplar, iki yana sallanır.
