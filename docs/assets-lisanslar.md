# Varlık lisansları

Oyuna giren her model, doku, ses ve yazı tipi bu tabloya yazılır. Tablo, mağaza gönderimi öncesinde lisans kontrolünün tek kaynağıdır.

Kurallar:

- Yalnız ticari kullanıma izin veren lisanslar kabul edilir. **CC0 tercih edilir.** CC-BY gibi atıf isteyen lisanslarda atıf metni "Not" sütununa yazılır ve oyunun künye ekranına eklenir.
- Ücretli paket kullanılmaz. "Yalnız kişisel kullanım", "ticari olmayan" (NC) veya "türev yasak" (ND) lisanslı varlıklar eklenmez.
- Gerçek markalara benzeyen model, logo ve kaplama kullanılmaz; markalar kurgusaldır.
- Varlık projeye eklenmeden önce satır yazılır: indirme sayfasının URL'si, lisans adı ve indirme tarihi (YYYY-AA-GG) birlikte.

## Şu an kullanılanlar

v2.0 tesis sahnesi şu an yalnız Unity'nin yerleşik primitive'lerinden (Cube, Plane, Quad, Cylinder) ve koddan üretilen ızgara mesh'inden oluşur. Dışarıdan alınmış varlık yoktur.

| Varlık | Kaynak | URL | Lisans | Tarih | Not |
| --- | --- | --- | --- | --- | --- |
| Tesis yer tutucuları (zemin, depo, rampa, bekleme alanı, tır) | Unity yerleşik primitive'leri | — | Unity Editor'ün parçası; ayrı varlık değil | 2026-12-08 | `FacilitySceneSetup` ile koddan üretilir |
| Tesis ızgara çizgileri | Kendi kodumuz (`FacilityGridView`) | — | Proje kodu | 2026-12-08 | Çalışma anında üretilen mesh |

## Şablon

Yeni varlık eklerken aşağıdaki satırı kopyalayın:

| Varlık | Kaynak | URL | Lisans | Tarih | Not |
| --- | --- | --- | --- | --- | --- |
| _ör. Çekici modeli A_ | _ör. Kenney / Quaternius / kendi modelimiz_ | _indirme sayfası_ | _ör. CC0 1.0_ | _YYYY-AA-GG_ | _dosya yolu, değişiklikler, gerekiyorsa atıf metni_ |
