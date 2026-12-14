# Şehir paneli banner denemesi (İ5 ek, taslak)

Şehir panelinin üstündeki görsel alanı (panel genişliği, en/boy ~0,42) için yarı gerçekçi, çizgi film tadında iki şehir manzarası denemesi. Onay bekliyor.

- `06-ankara-banner.svg`: Atakule önde, gün batımı, yanan pencereler, yol ışıkları ve araç ışık izleri.
- `34-istanbul-banner.svg`: Galata Kulesi önde, arkada Haliç: su, köprü, karşı kıyıda kubbe ve minare silüetleri; akşam mavisi.
- Ölçü 1000×420 (oran 0,42). PNG'ler 1000×420 ve 2000×840 (`@2x`).
- Sol taraf metin için koyu ve sade: arayüz kart rengi `#0C1622` soldan sağa yumuşakça açılır.
- Tamamı `make_banners.py` ile koordinatlarla elle kurulmuş şekillerdir; fotoğraf izleme ya da yapay zekâ görseli yoktur. Yeniden üretmek için: `python -I make_banners.py <çıkış klasörü>`.
- Henüz oyuna bağlı değil; panelde 1920×1080 ve 844×390 ekran görüntüleri bekliyor.
