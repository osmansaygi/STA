# Kazı teknik raporu (KaziRaporu)

- Klasör: `KaziRaporu/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). AutoCAD gerekmez.
- Kısayol: masaüstü "Kazı Teknik Raporu.lnk" → `KaziRaporu/bin/Uygulama/KaziRaporu.exe` (Release derlemesi oraya kopyalanır).
- Ortak kod: `GesRaporu/DwgBilgi.cs`, `DwgKapak.cs`, `Tablolar.cs` csproj Link ile (salt okunur; GES'te yapılan kapak düzeltmeleri buraya da gelir). `OrtakDepo.cs` GES'in `Depo.Klasor` karşılığı (%APPDATA%\GesRaporu mahalle-ilçe kaydı ortak).
- Şablon: kullanıcının `KAZI_TEKNIK_RAPOR.docx` örneği (Mehmet Seviç 16555/1) — tek sayfa teknik rapor + imza satırı (proje müellifi / şantiye şefi / yapı denetim) + sayfa altı ek listesi. Rapor görünümü bu sade Word düzeni (Calibri), GES'teki logolu tasarım değil.

## Girdiler
- Statik proje DWG: kapak (il/ilçe/mahalle, pafta/ada/parsel, kat adedi, kullanım, yapı denetim firması). "KONYA / SELÇUKLU / YAZIR" birleşik mahalle ayrılır.
- Temel kotu (`Statik.cs`): "TEMEL APLİKASYON PLANI" başlığının paftası (soldaki komşu pafta başlığı ile bu başlığın antet sütunu arası). Kot yazıları sık dizili yığınlara ayrılır (aynı x ±5h, satır aralığı ≤ 6h). Seçim: grobeton kotu içeren temel kesiti etiketi (üst/…/alt/grobeton altı); yoksa üst kotu başka etiketin alt kotundan aşağıda kalan yığınlar (asansör kuyusu) hariç en derin etiket. 1:25 kesit kotları seyrek dizili olduğundan yığın oluşturmaz. Daha derin kotlar formda not olarak listelenir.
  - Kullanıcı onayı (01.12.2026): Kızılkaya 20827/2'de −5.40 asansör çukuru; kazı kotu temel kesitindeki −4.50 (grobeton dahil).
- Tabii zemin varsayılan ±0.00 (formda değişir). D = tabii zemin − en alt kot (+ grobeton, en alt kot grobeton altı değilse).
- Jeoloji DOCX (`Zemin.cs`): tablolardan γ (kN; t/m³ ×9,807), φ, c (kPa; kg/cm² ×98,07), kritik şev yüksekliği / H(emniyet), açı α, stabilite katsayısı, GK, mahalle, pafta/ada/parsel. Üst simge "0"→°. Ek-1, "ZEMİN VERİLERİ" başlığından sonuna kadar aynen basılır (tablolar, notlar, kaşe/imza resmi). Jeoloji PDF'i okunmaz (değer elle, PDF ek).

## Karar (`Karar.cs`)
- H90: jeolog 90° verdiyse o; değilse Taylor (1937) m(β, φ) tablosu, H = c/(m·γ·GK).
- D ≤ H90 → dik kazı (rapor metni örnekteki gibi). Aksi halde şevli kazı: jeoloğun açısı (90° verdiyse formdaki şevli kazı açısı, varsayılan 70°); kademe = ⌈D/Hα⌉, kademeler arası palye (varsayılan 1,00 m); >2 kademede iksa uyarısı.
- Taylor kontrolü: Mehmet Seviç φ5 c64,72 γ19,33 → 9,34 m (jeolog 9,37); Kızılkaya 70° φ16 → 5,62 (jeolog 5,44, Ns 7,1).

## Çıktı
- PDF: teknik rapor, Ek-1 jeoloji tablosu, (şevli ise) Ek-2 şevli kazı kesiti (standart ölçek, ölçüler, kotlar, özet tablo, şev güvenlik notu), sonra seçilen ekler (PDF; DOCX Word ile PDF'e çevrilir, ilk sayfaya "Ek-n" etiketi).
- Şevli ise `<pdf>_KESIT.dwg` (cm, BEYKENT katmanları, tek satır MTEXT + Arial XData, ölçüler çizgi+yazı).
- Proje girdileri %APPDATA%\KaziRaporu\projeler (DWG yoluna göre), kişi adları kisiler.json.

## Doğrulama (01.12.2026)
- `KaziRaporu.exe --test <dwg|-> <jeoloji.docx|-> <cikti.pdf> [ek…]` (arayüzsüz, .txt özet), `KAZI_ALTKOT=-7.80` ile palyeli deneme, `KAZI_DEBUG=1` kot yığınları; `--formpng <png>` form görüntüsü.
- Kızılkaya SU DWG: −4.50, D 4,50 → şevli 70° palyesiz (H90 Taylor 3,92 < 4,50 ≤ 5,44). Mehmet Seviç A: −3.78 → dik kazı (rapordaki 3,78 ile aynı); B: −3.50 dik.
- PDF sayfaları PNG'ye çevrilip görsel kontrol edildi; kesit DWG AutoCAD 2027 accoreconsole AUDIT 0 hata + PNG plot kontrolü.
- Örnek çıktılar: `output/kazi-raporu/`.
- Açık: proje müellifi/şantiye şefi formda girilir (sonra hatırlanır); kapakta yapı denetim dışında kişi adı okunmuyor. Gerçek kullanıcı arayüz akışı (form → Oku → Rapor) kullanıcı tarafından denenmedi.

## 1.0 ek (01.12.2026) — imza bilgileri
- Formda proje müellifi ve şantiye şefi için ad, meslek (yazılabilir liste: İnşaat Mühendisi, Mimar, …) ve oda sicil no. Müellif varsayılanı Osman Saygı / İnşaat Mühendisi / 60637 (statik kapaktaki sicil); son kullanılan müellif `%APPDATA%\KaziRaporu\muellif.json`'da hatırlanır (eski `kisiler.json` biçimi yanlış eşlendiği için artık okunmaz). Şantiye şefi bilgileri proje kaydında.
- Rapor imza sütunlarında başlık altında ad, meslek, "Oda Sicil No: …"; yapı denetimde firma adı.
- Doğrulama: Release 0 hata; `KAZI_SEF="Ad|Meslek|Sicil"` ile --test, sayfa 1 PNG ve `--formpng` görsel kontrol.
- Simge (01.12.2026): `KaziRaporu/Varliklar/kazi.ico` (16–256 px PNG çerçeveli; kaynak kazi.png) — GES simgesiyle aynı aile: fildişi yuvarlak kare + bej kenar, taramalı toprak, palyeli şev, turuncu kazı çizgisi ve açı yayı, kobalt temel. Exe (ApplicationIcon), form başlığı (gömülü kaynak "KaziRaporu.Simge") ve masaüstü kısayolu bu simgeyi kullanır.

## 1.0 ek (11.12.2026) — proje kartı bağlantısı (ARGE-001 pilot)
- `KartBaglantisi.cs` + csproj'da `Ortak/ProjeKarti/*.cs` bağlantısı. Statik DWG'nin klasöründe / 3 üst klasörde `PROJE.json` varsa: il, ilçe, mahalle, pafta, ada, parsel, yapı denetim, şantiye şefi (ad/meslek/sicil), müellif (ad/meslek/sicil) karttan gelir (öncelik kart > DWG > eski kayıt). Kart yoksa davranış değişmedi.
- Zemin c/φ/γ yalnız jeoloji belgesi değer vermediyse ve kartta onaylıysa alınır.
- Rapor üretilince kartta boş olan ortak alanlar "program: Kazı Raporu" kaynağıyla dolar; karttaki değer ezilmez, fark panelde çelişki olur.
- Formun üstünde "Proje kartı: …" şeridi ve "Proje Paneli…" düğmesi.
- Doğrulama: Release 0 hata; `--test` kartsız (eski çıktıyla aynı alanlar) ve kartlı (10 → 13 bilgi karttan; `KAZI_KARTA_YAZ=1` ile geri yazma). Form şeridi kullanıcı tarafından denenmedi.
- 11.12.2026 ek: "Dosyalardan oku" başında kart kendiliğinden oluşturulur / güncellenir (`KartBaglantisi.KartiGuncelle` → `ProjePaneli.exe --guncelle`). Kart başka statik DWG'den okunmuşsa ya da DWG sonradan değişmişse not düşülür. İlk okuma etüt OCR'ı yüzünden ~20–60 sn uzar; sonrakiler değişiklik yoksa anında.
