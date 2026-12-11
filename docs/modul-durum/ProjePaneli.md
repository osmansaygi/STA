# Proje kartı + Proje Paneli (ARGE-001)

- Klasörler: `Ortak/ProjeKarti/` (ortak kütüphane, kaynak bağlantısıyla paylaşılır), `ProjePaneli/` (net10.0-windows10.0.19041 WinForms, ACadSharp 3.1.12, PdfPig 0.1.11). AutoCAD gerekmez.
- Kısayol: masaüstü "Proje Paneli.lnk" → `ProjePaneli/bin/Uygulama/ProjePaneli.exe` (Release derlemesi oraya kopyalanır).
- Karar kaydı ve veri modeli: `docs/arge/ARGE-001-proje-karti.md`.

## 1.0 (11.12.2026)
- **Kart:** proje klasöründe `PROJE.json` (UTF-8). Her alan: değer + kaynak + ayrıntı + onay + adaylar. Çok blokta `bloklar` altında yalnız bloğa özel değerler; gerisi ortaktan okunur. Proje dosyaları kart klasörüne göreli yazılır (klasör taşınınca bozulmaz).
- **Alanlar (37):** Kimlik (il, ilçe, mahalle, pafta, ada, parsel, yüzölçümü), Taraflar (yapı sahibi, yapı denetim, şantiye şefi, müellif, büro tescil), Yapı (cinsi, kat adedi, kullanım amacı, inşaat alanı, yapı sınıfı — bloğa özel), Deprem (Ss, S1, SDS, SD1, zemin sınıfı, enlem, boylam), Zemin (qt t/m², yatak katsayısı t/m³, tan δ, c, φ, γ, YASS), İklim (rakım, kar bölgesi). Yeni alan `AlanKatalogu.cs`'e bir satır.
- **Kütüphane (`Beykent.Proje`):** `ProjeKarti` (Bul: dosyanın klasörü + 3 üst klasör; Yukle/Kaydet; Al/Sayi/Gosterim; Yaz = elle; Oner = kaynak önerisi, dolu alanı ezmez; Celiski/Eksik), `AlanKatalogu`, `GenelAyar` (`%APPDATA%\Beykent\ProjeKarti\genel.json`: müellif + son klasörler; ilk açılışta Kazı `muellif.json` / Statik Rapor `kapak-muellif.json`'dan alınır), `St4Deprem` (ST4 14. satır), `MiniJson` (bağımlılıksız; net48'de de derlenecek sade C#).
- **Öneri kuralı:** alan boşsa değer olur; doluysa aday olarak eklenir, farklıysa panelde "çelişki". Sayıda %1 tolerans; metinde harf/boşluk/noktalama önemsiz. Onaylı alanda kaynak sonradan farklı değer verirse onay kalkar.
- **Panel:** klasör seç / sürükle / son projeler; dosyaları addan bulur (`_SU` statik uygulama, `_ZE` zemin etüdü, `_GEO`, adında MİMARİ; en yeni ST4); "Kaynaklardan doldur" (mimari DWG kapağı → statik DWG kapağı → ST4 → zemin etüdü PDF → kar bölgesi tablosu → genel ayar); satırda değer / kaynak / onay / "Adaylar" menüsü; eksik kırmızı, çelişki turuncu, onaylı yeşil; blok seçici; "Tümünü onayla" (çelişkiliyi onaylamaz); Ctrl+S.
- **Okuyucular bağlantıyla:** `GesRaporu/DwgBilgi.cs`, `DwgKapak.cs`, `Tablolar.cs`, `IstinatDuvari/ZeminRaporu.cs`, `ZeminOcr.cs` (salt Link; o dosyalar değiştirilmedi).
- **Korumalar:** kapakta "YAPI SAHİBİ" yanındaki etiket (MÜTEAHHİT FİRMA) değer sayılmaz; etütten SD1 ≥ SDS okunursa önerilmez (başlıktaki "1"); ST4 koordinatı Türkiye sınırı dışındaysa alınmaz.
- **CLI:** `ProjePaneli.exe <klasör>`; `--test <klasör> <cikti.txt> [--kaydet]`; `--formpng <png> [klasör]`; `--simge <ico> [png]`.
- **Simge:** `Varliklar/proje.ico` (Monolit: fildişi levha, kobalt bilgi satırları, turuncu onay bloğu) — `Simge.cs` üretir.

## Bağlı programlar
- Kazı Raporu (pilot, 11.12.2026): bkz. `KaziRaporu.md`.
- Sırada (yapılmadı): GES Raporu, Statik Rapor kapağı, İstinat Duvarı, çelik programların antet/rapor başlıkları, Plan ID antet.

## Doğrulama (11.12.2026)
- Derleme: ProjePaneli ve KaziRaporu Release 0 hata 0 uyarı; `bin\Uygulama` güncel.
- Test: Kızılkaya 20827/2 (gerçek proje, salt okuma) `--test`: 25 alan dolu, 0 eksik, 0 çelişki; mimaride 3 kapak → 3 blok. Kopya klasörde `--kaydet` → Kazı `--test` karttan 10 bilgi aldı, 3 boş alanı (şantiye şefi) geri yazdı, sonraki çalıştırmada 13 bilgi karttan.
- Görsel: `--formpng` (boş ve dolu) ve simge PNG gözle kontrol edildi.
- Kullanıcı arayüz akışı (klasör seç → onay → kaydet → Kazı) kullanıcı tarafından henüz denenmedi.

## Açık
- Rakım otomatik dolmuyor (ilçe-rakım tablosu Çelik Çatı deposunda; bağlanmadı).
- Zemin etüdünden φ, γ, tan δ her raporda okunamıyor; elle girilir.
- `--formpng` klasörle çağrılınca o klasör "son projeler"e eklenir.

## 1.1 (11.12.2026) — kendiliğinden güncel kart
Kullanıcı isteği: kaynak dosyalar proje boyunca sürekli değişiyor, proje başında hepsi yok; kartla uğraşmak istemiyor.
- **Kart kendini günceller:** `ProjePaneli.exe --guncelle <dosya|klasör> [notlar.txt]` (arayüzsüz). Kart yoksa proje kökünde oluşturur (`DosyaBul.KokBul`: dosyadan yukarı en çok 3 klasör; mimari + en az bir kaynak daha ya da ST4 + statik bulunan en alt klasör; Masaüstü / Belgeler / sürücü kökü proje sayılmaz). Kart varsa `DosyaBul.Degisenler` ile yeni gelen, daha yeni sürümü çıkan ya da üzerine kaydedilen kaynağı bulur, yeniden okur, kaydeder.
- Kartta `dosyaZamani` (son okumadaki değişiklik zamanı), `yoksayilan`, `elleSecilen` tutulur. Panelde elle seçilen dosya türü kendiliğinden değiştirilmez; şeritte sorulur ("Yenilerini kullan" / "Şimdilik eskisi kalsın").
- Panel açılışta ve pencere öne gelince (20 sn aralıkla) aynı denetimi yapar; elle seçilmemişleri kendiliğinden okur, neyin değiştiğini not alanına yazar.
- Kaynak değişince: kaynağın kendi koyduğu onaysız değer güncellenir; onaylı alanda farklı değer gelirse onay kalkar ve çelişki görünür.
- Kazı Raporu "Dosyalardan oku" başında `--guncelle` çağırır (en çok 180 sn bekler; panel exe yoksa ya da kök bulunamazsa kartsız devam). `KAZI_KART_OTO=0` kapatır.
- Karar değişikliği: ARGE-001 madde 5 (kartı yalnız Panel oluşturur) kaldırıldı; kart kendiliğinden oluşur.
- Kısıt: kart tek ST4 ve tek statik DWG tutar. Blokları ayrı ST4 / ayrı statik DWG olan projede en yeni dosya alınır; ortak bilgiler (yer, taraflar, deprem, zemin) doğru olur, bloğa özel bilgiler mimari kapaklarından gelir.
- Doğrulama (1.1): kopya klasörde kart yok → proje kökünde oluştu; ST4 + etüt sonradan eklendi → "yeni geldi" ile okundu; yeni tarihli `_SU_` DWG → "daha yeni sürüm" ile geçildi (yalnız o dosya okundu, ~23 sn); değişiklik yokken ek bekleme yok. Panel şeridi ve pencere öne gelince denetim gözle denenmedi.

## 1.2 (11.12.2026) — yatak katsayısı, t-m birimleri
- Yeni alan `Zemin.YatakKatsayisi` (t/m³): etüt okuyucusunun "Düşey yatak katsayısı (bilgi, kN/m³)" satırından, ÷ 9,80665.
- `Zemin.Qt` birimi kPa → **t/m²** (okuyucu kPa verir, panel çevirir). Kart sürümü 2; sürüm 1 kart yüklenirken qt kendiliğinden çevrilir. c (kPa), γ (kN/m³) değişmedi (Kazı hesabı bu birimlerle).
- Doğrulama: Kızılkaya 20827/2 etüdü → qt 35 t/m², k 1960 t/m³; sürüm 1 kopya kartta 343,2 → 35. Release 0 hata (Panel + Kazı).

## 1.3 (11.12.2026) — sismik tehlike haritası
- Yeni kaynak dosya türü `SismikHarita`: klasörde adı "Sismik Tehlike…", "…AFAD…", "TDTH" olan PDF (AFAD Türkiye Deprem Tehlike Haritaları çıktısı; özet ya da "Detay Raporu"). `Okuyucular.SismikOku`: çok düzeyli çıktıda DD-2 bölümü; enlem, boylam, zemin sınıfı, Ss, S1, PGA, SDS, SD1. Kaynak adı "sismik tehlike haritası". Okuma sırası ST4'ten sonra, etütten önce (ST4 değeri geçerli kalır, harita aday olur).
- Yeni alan `Deprem.Pga` (g). İvme katsayılarında eşitlik toleransı %2 + 0,003 (haritanın 3 hane yuvarlaması ST4 ile sahte çelişki üretmesin).
- Doğrulama (salt okuma `--test`): selman_mimar/18171_3 ve ser_mimarlik/harmancik_villa (Detay Raporu), oncan_mimarlik/enstitu (çok düzeyli AFAD çıktısı) → 8'er değer, DD-2; tolerans sonrası ST4 ile çelişki yok. Kopya klasöre sonradan eklenen harita `--guncelle` ile "yeni geldi" olarak okundu.
- Tanılama: `ProjePaneli.exe --pdfmetin <pdf> <txt>`.

## 1.4 — Yalnız istenince okuma, onaylı alan korunur (2026-12-11)

- Panel artık kendiliğinden okumaz: kart açılınca ve pencere öne gelince yalnız klasör taranır (arka planda, form kilitlenmez); değişen kaynak varsa şeritte bildirilir. Okuma yalnız "Kaynaklardan doldur" ya da şeritteki "Yenilerini oku" ile başlar. Kartı olmayan klasör açılınca da dosyalar bulunur ama okunmaz.
- "Yenilerini oku" yalnız değişen dosya türlerini okur.
- Onaylı alan yeniden okunmaz: `ProjeKarti.Oner` onaylı alanda değere, adaya ve onaya dokunmaz (eski davranış: kaynak farklı değer verirse onay kalkardı). Yeniden okutmak için onay kaldırılır.
- Kazı Raporu'ndaki "Oku" sırasında kartın güncellenmesi (`--guncelle`) aynen duruyor; o da onaylı alanlara dokunmaz.
- Doğrulama: iki program 0 hata; kopya projede onaylı "Ada" alanı elle 99999 yapılıp tümü yeniden okutuldu → değer ve onay korundu. Arayüzde tıklanarak denenmedi.

## 1.5 — Blok başına ayrı ST4 / statik / mimari (2026-12-11)

- Kart artık blok başına dosya tutar: `dosyalar` içinde `St4@A`, `StatikDwg@A`, `MimariDwg@A` anahtarları (`ProjeKarti.DosyaAnahtari/DosyaTuru/DosyaBlogu/BlokDosyasi`). Ortak dosya anahtarları aynen durur; tek bloklu işte hiçbir şey değişmez.
- Kendiliğinden bulma (`DosyaBul.Tara`): klasörde birden çok `PROJE_BLOK_SU_tarih.dwg` kökü varsa (MS_A_SU, MS_B_SU, MS_OTP_SU…) her kök bir bloktur; blok kodu ortak ön ek atılarak çıkar (A, B, GV, OTP). Her blok için en yeni statik DWG ve aynı köklü en yeni ST4 (`MS_A_03.ST4`) atanır. Mimari blok blok ayrıysa (≥2 mimari çizim) adında blok kodu ayrı sözcük olarak geçen çizim o bloğa atanır; tek mimaride kapaklardan blok ayrımı eskisi gibi.
- Blok adı eşleme (`ProjeKarti.BlokAdi`): "A" ↔ "A BLOK", kısaltma "GV" ↔ "GÜVENLİK K.", "OTP" ↔ "KAPALI OTOPARK" (tek eşleşme varsa) — dosya kodu ile mimari kapak adı aynı blokta birleşir.
- Okuma: bloğun ST4'ü ve DWG kapağı o bloğa yazılır; ortak değerle aynı olan bloğa ayrıca yazılmaz. Değişiklik izleme ve "Yenilerini oku" blok dosyalarını da kapsar.
- Panel: blok seçilince ST4 / mimari / statik satırları o bloğun dosyasını gösterir, "Seç…" o bloğa atar; bloğun ayrı dosyası yoksa ortak dosya gri görünür.
- Kazı Raporu: açık çizim bir bloğun statik projesiyse "kart başka dosyadan okunmuş" uyarısı verilmez.
- Doğrulama (salt okuma `--test`, gerçek klasörlere yazılmadı): mehmet_sevic → A, B, GV, OTP (4 ST4 + 4 statik, mimarideki 4 kapakla birleşti, 0 çelişki); kos_idari → D1–D5, TML; Kızılkaya 20827/2 (tek statik) eskisi gibi. Arayüzde tıklanarak denenmedi. Ayrı mimari dosyalı gerçek örnek bulunmadığından mimari eşleme gerçek veriyle denenmedi.
- Sınır: kök adı uymayan ST4 (PR_CD ↔ PR_C) kendiliğinden eşleşmez, Panel'den seçilir. Zemin etüdü ve sismik harita ortak kalır.

## 1.6 — AutoCAD KAPAK komutu kartı okuyor (2026-12-11)

- Yardımcı `KAPAK`: boş alanlar karttan dolar, mimari proje yolu karttan gelir, çizimde girilenler karta geri önerilir (`ST4_Yardimci/KapakKart.cs`). Ayrıntı `docs/modul-durum/ST4_Yardimci.md`. Yayın: `ST4_Yardimci_2027_20261211_165029.dll`.
- Sıradaki adaylar: Plan ID anteti, cephe/kalıp iskelesi kapakları, çelik programların "kapak oku" düğmeleri, GES / Statik Rapor.

## 1.7 — Plan ID anteti, iskele formları, denetçi alanları (2026-12-11)

- Yeni alanlar: `Taraflar.YapiDenetimBelge`, `Taraflar.YapiDenetimYetkili`, `Taraflar.StatikDenetci`, `Taraflar.StatikDenetciSicil`. KAPAK formunda "Denetçi / fenni mesul" adı ve sicili ile izin belge no karttan dolar ve karta geri yazılır; yetkili alanı şimdilik yalnız kartta durur.
- Plan ID (`ST4_Plan_ID_Ciz/ProjeKartiBaglanti.cs`, salt okur): antet proje adı ST4 başlığı boşsa karttaki yapı sahibi (+ " - A BLOK"), o da yoksa ST4 dosya adı. Cephe ve kalıp iskelesi formlarında statik proje DWG kutusu karttaki (bloğun) statik projeyle açılır.
- Yayın: Plan `20261211_171014`, Yardımcı `20261211_171007`. Core Console: cephe iskelesi antetinde kart adı doğrulandı. Canlı AutoCAD'de denenmedi.

## 1.8 — Bilgileri aynı kapaklar da blok olur (2026-12-11)

- Sorun (Makam Dekor Emirgazi): mimaride 4 kapak okunuyordu ama bilgileri hepsinde aynı olduğu için kartta blok oluşmuyordu. Artık çok kapaklı mimaride her kapak blok olarak eklenir (`Okuyucular.DwgOku` → `BlokEkle`).
- Adı okunamayan tek kapak ("Kapak 1"): diğerleri tek harfse ve dizide tek boşluk varsa o harf sayılır (A, C, D + adsız → B BLOK); notlara yazılır.
- `DosyaBul.Tara`: statik pafta adları bloklara göre değilse ST4 adlarından blok çıkar (MD_A_01.ST4, MD_C_01.ST4 → A BLOK, C BLOK); kod kısa ve harfle başlamıyorsa (CK_13P / CK_13P_GK) blok sayılmaz. Blok kodları kapaklarla aynı yazımla ("A BLOK") tutulur.
- Doğrulama (salt okuma `--test`, gerçek kart değişmedi — md5 aynı): Makam Dekor → A, B, C, D BLOK + St4@A/C; Mehmet Seviç eskisi gibi 4 blok; İsmil 5176/13 sahte ST4 bloğu yok. Arayüzde denenmedi.
- Not: AutoCAD KAPAK komutu aynı çizimde 4 kapağı okuyor; adsız kapak orada "KAPAK 1" görünür (Yardımcı'ya dokunulmadı).
- 1.9 (12.12.2026): `ProjeKarti.Kaydet` değerleri ortakla aynı (boş) blokları da yazar; önceden yazmıyordu ve bloklar kart yeniden açılınca kayboluyordu (Makam Dekor'da kayıtlı kartta `"bloklar": {}`). Panel + Kazı Release 0 hata; scratchpad kopyasında kaydet → 4 blok yazıldı.
