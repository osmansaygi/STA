# Çelik platform statik hesap ve çizim (CelikPlatform)

- Klasör: `CelikPlatform/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). AutoCAD gerekmez.
- Amaç: konferans salonu vb. için mevcut betonarme döşeme üstüne kademeli çelik platform (döşeme yükseltme); tahkikler toplanma kullanımına göre.
- Bağlantıyla derlenen (değiştirilmeyen) ortak dosyalar: `CelikCati/Cizim.cs`, `CizimGdi.cs`, `CizimPdf.cs`, `Profiller.cs`, `CelikAntet.cs`; `GesRaporu/PdfYazici.cs`.
- Çelik merdivenden **kopyalanan** (bağımsız) dosyalar: `Kesit.cs`, `DwgYazici.cs` (ölçü stili "CELIK PLATFORM OLCU (BEYKENT)"). `Cozucu.cs` yeniden yazıldı (aşağıda).
- Kısayol: masaüstü "Çelik Platform.lnk" → `CelikPlatform/bin/Uygulama/CelikPlatform.exe` (Release oraya kopyalanır).

## 1.0 (26.11.2026)

### Altlık (`Altlik.cs`)
- Katmanlar (" (BEYKENT)" ekli ya da eksiz): `MERDIVEN` ya da `PLATFORM` → **kapalı** çoklu çizgi = plan sınırı, **açık** çoklu çizgi = kesit (planın altında, **aynı x hizasında**); `DOSEME` = kesitte mevcut döşeme (zemin kotu ve kalınlık buradan); `KOT YAZI` / `KOT CIZGISI` = kot işareti (mutlak kot).
- Plan x ekseni kademe doğrultusudur. Her plan sınırı, x aralığı en çok örtüşen kesitle eşleşir → bir "parça" (P1, P2 …). Zemine oturan kapalı çokgen de kesit sayılır.
- Kesitin yatay parçaları kademe (x aralığı + bitmiş kot), düşey parçaları rıht. Plan köşelerindeki 3 cm'den küçük sapmalar hizalanır; kesit–plan x farkında plan esas alınır.
- Örnek: `CelikPlatform/ornek/PLATFORM.dwg` (kullanıcının `Desktop\PLATFORM.dwg`'si: 3 parça, 214 m², ana parça 12 kademe + köşe girintisi, sahne, alt döşemede 2 kademeli parça). Önceki işi `Desktop\PLATFORM ORN.dwg` (STASteel düzeni; kolon R100x4, kiriş R80x4, çapraz R80x4).

### Model (`Model.cs`)
- Her **rıht hizasında bir enine aks** (kolon sırası); kolon yüksek kademenin altında, yüzü rıht düzleminden kapama payı kadar içeride. Akslar arasında **boyuna ana kiriş**, ana kirişler arasında **enine tali kiriş** (örnek çizimdeki düzen), üstleri aynı kotta.
- Aralıklar: formdaki en büyük enine / boyuna değerleri aşmayacak eşit bölme; plan köşeleri (girinti) aks üretir. Tali kiriş aralığı otomatik (taşıyıcı levhaya göre 60…20 cm'den uygun en büyük) ya da elle.
- **Çelik plan ve kesit sınırının dışına çıkmaz** (kullanıcı kuralı): kenar aksları `KenarPayi + max(kolon, taban levhası)/2` içeride; çelik üstü = bitmiş kot − kaplama kalınlığı. Taban levhası boyutu ankraj tasarımından sonra kesinleştiği için model en çok 2 tur kurulur. `--test` dökümünde "sınır:" satırı bunu denetler.
- Çapraz gözleri (`Panel`): boyuna (bir hatta iki aks arası) ve enine (bir aksta iki hat arası). Anahtar `P2|X|A|7-8` / `P2|Y|8|A-B`. Düzen: otomatik (kenar hatlar + her n aks, en yüksekten başlayarak) / tüm uygun gözler / yok; üzerine `PlatformGirdi.Caprazlar` elle seçimleri. Tip: X, tek ⟋, tek ⟍.
- Aks adları: enine akslar 1, 2, 3 …; boyuna hatlar A, B, C … — her aksın adı tektir, harfler parçalar arasında sürer (27.11.2026: önce her parçada A'dan başlıyordu, karışıyordu).
- Yük: alan yükü tali kirişlere şerit genişliğiyle, plan kenarına kalan şerit uç düğüme; çevre yükü kenar üyelerine. Toplam, q × plan alanıyla %5'ten fazla farklıysa uyarı.

### Çözücü (`Cozucu.cs`)
- Değişken bantlı (skyline) Cholesky; düğümler x, y, z sırasıyla numaralanır. Merdivendeki yoğun çözücü 8000 serbestlikte kullanılamazdı (≈ 350 MB). Örnekte 1300 düğüm, tüm hesap ≈ 0,3 s (8 modlu titreşim dahil).
- `--test` günlüğünde 4 kapalı çözüm doğrulaması (basit kiriş, konsol + burulma, frekans, eğik kiriş) merdivenle aynı sonuçları verir.

### Hesap (`Hesap.cs`)
- ÇYTHYE 2016 YDKT. Kombinasyonlar: 1,4G; 1,2G+1,6Q; 1,2G+1,6Q±1,6H (kalabalık salınımı, x / y); 1,2G+Q±E; 0,9G±E. E = cs·(G+0,6Q), H = %·Q.
- Kontroller: döşeme levhası (sürekli şerit; kmod·fm/γM, s/300); parça başına tali / ana / kolon / çapraz (etkileşim 11.1, kesme, burulma, birleşik 11.3, KL/r, göreli sehim L/300 ve L/360, **kiriş yüksekliği ≤ en alçak kademe boşluğu**); kolon ayağı (levha + kimyasal ankraj, ACI 318-19 Böl. 17, otomatik ya da elle; **döşemede zımbalama TS 500 8.3.1**); kaynak (a = 0,7·t_min, türe göre); genel stabilite (devrilme, kayma; deprem ve kalabalık yükünden elverişsizi); titreşim (düşey ≥ 5 Hz, yatay ≥ 2,5 Hz, kütle G+0,3Q, modlar düşey enerji payına göre ayrılır).
- Kolon K: iki doğrultuda çapraz varsa 1,0; yoksa mafsallı ayakta 2,0, ankastrede 1,2.
- "Yeterli Kesitleri Öner" (ağırlığa göre ikili arama, et ≥ 3 mm, kiriş yüksekliği boşlukla sınırlı; ≈ 4 s) ve "Yetersizleri Çöz" (üç tur, kaynak için kolon cidarı, ankraj otomatiğe, yatay frekans için çapraz).

### Form (`AnaForm.cs`)
- Kaplama **çoklu seçim** listesi (plywood, OSB, çimentolu levha, tahta, sac; parke, halı, PVC, kauçuk, seramik, şilte) + ilave yük / kalınlık. Kullanım amacı listesi (TS 498) + ilave sabit ve ilave hareketli yük; düz parça (sahne) için ayrı yük.
- **"Plan ve çapraz seçimi" sekmesi**: plandaki göze tıklayınca seçili tip (X / tek ⟋ / tek ⟍ / kaldır) uygulanır; aynı tipe tekrar tıklama ve sağ tık kaldırır. Düğmeler: elle seçimleri sil, tümünü kaldır, otomatik düzen. Elle gözler mavi nokta, üzerine gelinen göz turuncu; alçak gözler reddedilir.
- Diğer sekmeler: kolon ayağı planı, boyuna / enine görünüşler, aksonometri, detaylar, notlar ve metraj, pafta. Son girdi `%APPDATA%\CelikPlatform\son.json` (test kipinde yazılmaz).

### Çıktı
- DWG pafta (4500 sabit yükseklik, çerçeveli görünüşler, çelik antet): plan 1:50, kolon ayağı planı, aksonometri, boyuna görünüşler (aynı düzendeki hatlar tek görünüş), enine görünüşler (çaprazlı akslar + tipik), detaylar 1:10 (kademe kesiti, kolon ayağı + ankraj, kolon–kiriş birleşimi) ve 1:20 çapraz gözü, bilgi / not / metraj tabloları (pozlar S, B, T, BR, L).
- PDF rapor (14 bölüm): konu, sistem, yükler, çözüm, kesitler, levha, elemanlar, kolon ayağı, kaynak, stabilite, titreşim, **mevcut döşemeye aktarılan yükler** (aks bazında kolon tepkileri), metraj, sonuç.
- Simge: Monolit ailesi (fildişi döşeme, kobalt çelik kademe, turuncu rıht kenarı / taban levhası), `Simge.cs` ile üretilir: `CelikPlatform.exe --simge Varliklar\platform.ico`.

## Doğrulama (26.11.2026)
- Release 0 hata. Örnek altlık varsayılanlarla (R80x4 / R80x4 / R80x3 / R60x3, plywood 18 + halı, q = 5): 129 kolon, 38 çapraz, çelik 7,2 t (34 kg/m²), tüm kontroller yeterli (en büyük oran 0,79), f düşey 15,2 / yatay 4,0 Hz, sehim 2,2 mm. Σ tepki = Σ yük (G 120,6 / Q 893,7 kN, P2).
- Varyantlar koşuldu: çaprazsız; OSB + tahta + halı, tali 40 cm, ankastre ayak; elle ankraj; tribün yükü 7,5 + cs 0,4 → "çöz"; zayıf kesitlerden "çöz"; "öner".
- DWG: AutoCAD 2027 Core Console'da açıldı, AUDIT 0 hata (7900 nesne); pafta PNG gözle kontrol.
- PDF: 20 sayfa; kapak, içindekiler, sistem, eleman kontrolleri ve stabilite / titreşim sayfaları görsel olarak incelendi (Windows.Data.Pdf ile PNG'ye çevrilerek; betik `output/celik-platform/pdf2png.ps1`).
- Form: `--ekran` ile ekran görüntüsü; plan tıklaması `PLT_TIKLA` ile fare eşlemesi üzerinden denendi (alçak göz reddedildi, uygun göze X eklendi). Kullanıcı tarafından ve canlı AutoCAD'de denenmedi. STASteel sonuçlarıyla karşılaştırma yapılmadı.

## Açık / sınırlar
- Eleman bazında elle kesit yok (her tür tüm parçalarda tek kesit). Eğik plan kenarında ızgara dik kalır (uyarı verir); eğimli (rampa) kesit yatay kademe kabul edilir.
- TS 498 hareketli yük değerleri ve "%5 kalabalık yatay yükü" kabulü hafızadan yazıldı, belgeden doğrulanmadı. Levha malzeme değerleri ürün grubu tipik değerleridir.
- Mevcut döşemenin platform yüklerini taşıması kontrol edilmez (yalnız zımbalama ve kolon yükleri tablosu).
- Orta parçanın (iki yanında komşu parça olan) hat balonları sol dış kenara taşınır; aks çizgileri komşu parçanın üstünden geçer.
- Tek tali kirişli / tek hatlı dar parçalarda yük aktarılamaz (uyarı). Deprem yalnız kullanıcı katsayılı eşdeğer yatay yük.
- Test: `CelikPlatform.exe --test <altlik.dwg> <cikti.pdf>` (`PLT_TEST="Ad=değer;Capraz.P2|X|A|7-8=X;Kaplamalar=a,b"`, `PLT_ONER=1`, `PLT_COZ=1`, `PLT_PNG_KAT`); `--ekran <png> [dwg]` (`PLT_SEKME`, `PLT_TIKLA`).

## 1.1 (27.11.2026) — kullanıcının ilk deneme notları
- **Kolondan kolona giden kirişler ana kiriş kesitinde** (her iki doğrultuda): aks üzerindeki enine kirişler artık `ElemanTuru.Ana` + `Uye.Enine` (poz B); yalnız ana kirişlerin arasına atılan enine kirişler tali (poz T). Form etiketleri: "Ana kiriş (kolondan kolona)", "Tali kiriş (ana kirişler arası)".
- **Çapraz uçları içeride**: `CaprazUcPayi` (cm, varsayılan 15). Çapraz kolon yüzüne, taban levhasının üstünden ve üst kirişin altından bu kadar içeride bağlanır (levhaya / kirişe değmez); modelde kolon üzerinde ayrı düğüm (`Uye.CizA/CizB` yüz noktaları). Göz alçaksa pay 3 cm'ye iner.
- **X çapraz orta birleşimi**: ilk çubuk sürekli, ikincisi kesişimde iki parça (`Uye.Parca = 2`, `Orta`, `KesimPayi`); modelde ortak düğüm, metrajda parça sayısı ve parça boyu. Görünüşlerde `CaprazCiz`: uçlar kolon yüzünde düşey kesim, kesilen çubuk sürekli olanın kenarlarında biter; detayda uç payı ölçüleri ve kaynak simgeleri.
- **Çaprazlar ankraj planında** gösterilir (platform planında yok); başlık "KOLON AYAĞI (ANKRAJ) VE ÇAPRAZ YERLEŞİM PLANI". Tıklamayla çapraz seçimi de bu sekmede ("Kolon ayağı planı ve çapraz seçimi").
- **Aksonometri**: elemanlar gerçek kesitli kutu; gizli çizgi kaldırma (kenar – ön yüz kırpması + derinlik, ekran ızgarası ile hızlandırılmış; `CizimUret.Aksonometri`); örnek kesit etiketleri (kolon, ana kiriş, tali kiriş, çapraz, taban levhası).
- Doğrulama: Release 0 hata; örnek altlık tümü yeterli (çelik 7,9 t — aks kirişleri R80x4 olduğu için arttı; f düşey 15,6 / yatay 4,1 Hz); sınır satırı değişmedi; DWG Core Console AUDIT 0 hata (13 300 nesne); aksonometri, görünüş, detay PNG'leri ve form ekran görüntüsü (seçim sekmesinde tıklama) gözle kontrol. PDF yeniden üretildi, sayfaları bu turda görsel incelenmedi. Kullanıcı / canlı AutoCAD denemesi yok.
- 1.1 ek (27.11.2026): aksonometri bakışı platformun **alçak (ön) tarafından** (`yukselen` → az = −32°). Kot değişen her rıhtta çift kiriş vardır (alt kademenin arka kirişi kolonun önünde alt kotta + üst kademenin ön kirişi kolon başında); yüksek taraftan bakışta alt kiriş üsttekinin arkasında kalıp gizleniyordu, kullanıcı "kiriş atılmamış" sandı. Model değişmedi. AUDIT 0 hata.
- 1.1 ek (27.11.2026): `RihtKirisiAksta` seçeneği (form: "Kot değişiminde alt kiriş kolon aksında"). Varsayılan **kapalı** (kullanıcı kararı: alt kademenin arka kirişi kolon yüzünün önünde kalsın); açılırsa alt kiriş de kolon aksına alınır, rıht < kiriş yüksekliği ise yine öne alınır. İki durumda da örnek tümü yeterli; AUDIT 0 hata (seçenek açık DWG).

## Ankraj vidası detayı, ankraj açıklamaları, boya metrajı (27.11.2026 — CelikPlatform oturumunda, üç çelik programı)
- **Ortak dosya `CelikCati/AnkrajVidaDetayi.cs`** (çatıda doğrudan, merdiven ve platformda bağlantıyla derlenir): 1:2 ankraj vidası (dişli saplama) detayı — beton, delik, harç, saplama (diş gösterimi, eğik alt uç), levha, pul (ISO 7089), somun (ISO 4032), hef / levha / taşma / toplam boy L ölçüleri, üst görünüş. `Boy()` saplama boyu (5 mm yuvarlama), `DelikCapi()` kimyasal delik çapı (M12 → Ø14 …).
- **Uygulama açıklamaları** (`Notlar`): seçilen harca göre (epoksi / vinilester-hibrit / belirsiz / mekanik) sıralı ve açık metin — harç sınıfı ve τRk,cr alt sınırı, daha düşük sınıf kullanılmaz, saplama, delik çapı ve derinliği, temizlik, enjeksiyon, kürlenme, sıkma, levha. Kürlenme süresi ve tork **sayı olarak verilmez** (ürüne ve sıcaklığa bağlı; ürün föyü esas) — yanlış uygulama olmasın diye.
- **Boya metrajı** (dış ve dış + iç yüzey): pafta tablosu ve raporda. Kutu profilde köşe yarıçaplı dış / iç çevre × boy; levha ve sacda iki yüz. (Çatıda zaten vardı.)
- Doğrulama: üç program Release 0 hata; --test (platform örneği, merdiven `Desktop\MER CIZIM ORN.dwg`, çatı mimarisiz) hatasız; üç DWG Core Console AUDIT 0 hata; platform detay ve platform / merdiven boya tabloları PNG ile gözle kontrol. Çatı paftası ve PDF sayfaları görsel incelenmedi. `bin/Uygulama` üçünde güncel (programlar kapalıydı).

- **Antet yazı hizası (29.11.2026)**: `DwgYazici.SablonYaz` Prefabrik ile aynı — şablondaki tüm hizalı TEXT öğeleri aynı hizalı MTEXT olarak yazılır (eski font başlangıç noktası kaydırması giderildi), değer sütunu taşarsa yazı küçülür, MTEXT değerinde `%%%` → `%`. Release 0 hata; Platform örneği Core Console AUDIT 0 hata, antet PNG ile gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.
