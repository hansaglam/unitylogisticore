# Giriş düğmeleri: Apple ve Google kuralları

Akış 9 (sahibin kararı, 21 Aralık): karşılama ekranındaki "Apple ile giriş yap" ve "Google ile oturum açın" düğmeleri, iki şirketin yayımladığı kurallara göre çizilir. Amaç App Store incelemesinde ve Google'ın OAuth doğrulamasında ret riski bırakmamak. "İkonlar yalnız Material Symbols" kuralının tek istisnası bu iki marka logosudur. Varlıkların kaynağı, koşulları ve SHA-256 değerleri `docs/assets-lisanslar.md` içinde.

Kod: `Assets/Game/UI/SignInBrandButtons.cs` (ölçüler ve renkler sabit olarak, her biri kaynağıyla), yerleşim `AccountSignInPanel.Fit`. Test: `Assets/Game/Tests/AccountWelcomeBrandTests.cs` (844×390, 1920×1080, 2868×1320 × tr/en/de).

## Google: Sign in with Google

Kaynak: https://developers.google.com/identity/branding-guidelines (21 Aralık'ta okundu). Varlıklar aynı sayfadaki paketten: https://developers.google.com/static/identity/images/signin-assets.zip

| Kural (sayfadan) | Nasıl uyuluyor |
| --- | --- |
| Özel düğme kullanılabilir; ölçeklenebilir ama oran korunur | Koddan çizilen özel düğme; G logosu `preserveAspect` ile kare kalır |
| Metin: "Sign in with Google", "Sign up with Google" veya "Continue with Google"; yerelleştirme serbest ve önerilir | en "Sign in with Google", tr "Google ile oturum açın", de "Über Google anmelden" (Google'ın kendi düğmelerinin dil çevirileri). Anahtar `shell.account.google_button` |
| Koyu tema: dolgu #131314, iç kenar çizgisi #8E918F 1 px, yazı #E3E3E3 | `GoogleFill`, `GoogleStrokeColor`, `GoogleInk`; kenar 1 pt çizgi |
| Yazı tipi Google Sans Medium 14/20 | `Brand/GoogleSans-Medium.ttf` (OFL 1.1), 14 pt, satır 20 pt |
| G logosu standart renkte kalır; yeniden renklendirilmez, boyutu değiştirilmez | Paketin PNG'sinden yalnız kırpıldı; beyaz tint (değişiklik yok), sabit 20 pt |
| iOS dolgusu: G'den önce 16, G ile yazı arası 12, yazıdan sonra 16 | `GooglePad` 16, `GoogleGap` 12; test üçünü ölçer |
| Yükseklik ve köşe (paketteki iOS düğmesi 44 pt, kare biçim 4 pt köşe) | 44 pt, 4 pt köşe |
| Diğer üçüncü taraf düğmeleri kadar belirgin (aşağı yukarı aynı boyut) | Apple düğmesiyle aynı genişlik ve yükseklik; test eşitliği ölçer |

## Apple: Sign in with Apple

Kaynak: Human Interface Guidelines, https://developer.apple.com/design/human-interface-guidelines/sign-in-with-apple (21 Aralık'ta okundu). Logo dosyaları: https://developer.apple.com/design/resources/ ("Sign in with Apple").

| Kural (sayfadan) | Nasıl uyuluyor |
| --- | --- |
| Düğme diğer giriş düğmelerinden küçük olmaz, eşit ya da daha belirgin olur | Google'la aynı boyut ve listede ilk sırada; test ölçer |
| Koyu zeminde beyaz stil; logo ve başlık ikisi de siyah (ya da ikisi de beyaz) | Beyaz dolgu, siyah başlık (`AppleFill`, `AppleInk`); logo dosyası boyanmaz |
| Başlık yalnız "Sign in with Apple", "Sign up with Apple" veya "Continue with Apple" | en "Sign in with Apple", tr "Apple ile giriş yap", de "Mit Apple anmelden" (Apple'ın sistem düğmesinin bu dillerdeki karşılıkları). Anahtar `shell.account.apple_button` |
| Başlık yazı tipi serbest; başlık boyu düğme yüksekliğinin %43'ü | 44 pt düğmede 19 pt (`AppleTitleShare`); test ölçer |
| En küçük boyut 140×30 pt; düğmenin çevresinde yüksekliğin en az 1/10'u boşluk | 44 pt yükseklik, ≥140 pt genişlik; düğmeler arası 8 pt ≥ 4,4 pt; test ölçer |
| Başlıkla sağ kenar arası genişliğin en az %8'i | `AppleRightMarginShare`; test ölçer |
| Köşe yarıçapı uygulamanın diğer düğmeleriyle uyumlu olabilir | 4 pt, Google düğmesiyle aynı |
| Özel düğmede yalnız Apple'ın logo dosyası kullanılır; kırpılmaz; logo dosyasının yüksekliği düğmeninkine eşit; dikey dolgu eklenmez; 44 pt düğme için PNG | `FitApple` logoyu düğme yüksekliğinde, oranını koruyarak yerleştirir; test yüksekliği ölçer |

### Açık iş: Apple logosu (sahibin kararı gerekiyor)

Apple'ın logo paketi (`Logo-Sign-in-with-Apple.dmg`) açılırken "Apple Inc. Developer Artwork License Agreement for Sign in with Apple" sözleşmesinin kabulünü ister. Sözleşme şirketi bağlar ve yalnız Apple Developer Program üyesine izin verir; ajan bunu şirket adına kabul etmedi ve DMG'yi açmadı. Bu yüzden düğme şimdilik logosuz çizilir (başlık, renk ve ölçüler kurala uygun). Mağazaya göndermeden önce:

1. Hesap sahibi https://developer.apple.com/design/resources/ sayfasından "Sign in with Apple" paketini indirir ve sözleşmeyi kabul eder.
2. Beyaz stil (siyah logo), 44 pt, logo-yalnız PNG dosyasını değiştirmeden `Assets/Game/UI/Resources/Brand/apple_logo_white.png` olarak koyar (meta: Sprite, mipmap yok).
3. `docs/assets-lisanslar.md` satırına dosya adı ve SHA-256 yazılır. Kod dosyayı kendiliğinden bulur; test o andan itibaren logonun yüksekliğini de ölçer.

Not: HIG sistem düğmesini (`ASAuthorizationAppleIDButton`) önerir; özel düğmeyi App Review değerlendirir. Oyunun arayüzü uGUI olduğundan özel düğme seçildi. App Store Review Guidelines 4.8: Google girişi varsa iOS'ta Apple girişi de sunulmalı; Apple token kaynağı oyuncuda (player) henüz bağlı değil, yayın öncesi `docs/release/giris.md` adımlarıyla tamamlanmalı.

## Karşılama ekranı

- Arka plan düz renk değil, `OverlayWidgets.Dim`: harita karartılmış hâlde görünür. Ayarlar'daki giriş paneli eski arka planını korur.
- Üstte üst barın marka yazısı ("Logisti" mürekkep, "Core" camgöbeği, `UiTopChips.Brand` stili), 1,5 kat büyük. Çevrilmez.
- Sıra: başlık, açıklama, Apple, Google, misafir; düğmeler 44 pt. Kısa ekranda önce açıklama satırı küçülür.
