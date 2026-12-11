# Claude — Kalıp iskelesi projesi (ST4 → hesap + pafta)

- Ajan: Claude Code. Durum: tamamlandı (10.12.2026). Güncelleme: 10.12.2026 Europe/Istanbul. Ayırma yok.
- Görev: ST4 seçilince kalıp iskelesi (döşeme/kiriş/kolon-perde kalıbını taşıyan sistem; cephe iş iskelesi değil) paftası + PDF hesap raporu. Endüstriyel (plywood + H20 + teleskopik/kule) ve ahşap (kadron + ahşap dikme) iki ayrı hesap/çizim. Mevcut `KALIPISKELEMETRAJ` ve `ISKELECIZ` değişmedi.
- Kontrol: PROTOKOL + son 2 gün kayıtları. Aynı gün mantar oturumu Plan DLL yayınlıyordu (son `154905`); yayından önce o yayından sonra yalnız bu işin kaynaklarının değiştiği doğrulandı, AutoCAD kapalıydı.
- Yeni dosyalar: `ST4_Plan_ID_Ciz/KalipIskelesiHesap.cs`, `KalipIskelesiModel.cs`, `KalipIskelesiCommands.cs` (komut + form), `KalipIskelesiRaporPdf.cs`, `PlanIdDrawingManager.KalipIskelesi.cs`, `PlanIdDrawingManager.KalipIskelesiPanel.cs`, `Icons/kalip_iskelesi_monolit.png`, `docs/kalip-iskelesi/ARASTIRMA.md`, `docs/modul-durum/KalipIskelesi.md`.
- Değişen ortak dosyalar: `PlanIdDrawingManager.cs` (Kalip50LayoutFlags.KalipIskelesi + DrawFormworkPlan50Core'da 5 kanca; bayrak boşken davranış aynı), `BeykentRibbonCatalog.cs`, `StaMonolitIcons.cs`, `CommandPaletteManager.cs`, `tools/PlanRibbonCheck/Probe/Program.cs` (28 → 29 komut).
- Araçlar: `tools/KalipIskelesi20261210/` (Build/Run/Plot/Png/Yayin.ps1, Test, Ikon).
- Doğrulama: hesap testi 118/118 PASS (STASteel 3.4.16 KOS raporu sayıları dahil); PlanRibbonCheck PASS; izole Release/net10/2027 derleme 0 hata; Core Console `-KALIPISKELESI`: KOS_D1_02 (endüstriyel, 4 pafta), A_KS_01 ve AT_01 (ahşap), E_TK_03 (ahşap > 500 m² engeli); pafta ve rapor PNG ile gözle denetlendi.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_162119.dll` (Yardımcı `20261209_220145` korundu; önceki `NETLOAD/arsiv/GUNCEL_2027_20261210_162155_898`).
- Açık: canlı AutoCAD'de form, şerit düğmesi ve komut denenmedi. KALIP50ST4 çıktısı eski DLL ile karşılaştırılmadı (kancalar bayrağa bağlı). net48 / ofis paketi derlenmedi. Yalnız 1/50. Tebliğ taslak metne göre.
- Tuzak: komut gövdesinde `acmgd` türü (Application.ShowModalDialog) varsa Core Console'da komut sessizce takılır; form çağrısı NoInlining ayrı yöntemde.
- Ek (10.12, kullanıcı onayı): üçüncü seçenek **ahşap kalıp + çelik dikme (Karma)**. 500 m² kuralı yalnız ahşap dikmeyi (taşıyıcı iskele) yasaklar; 500 m² üstünde artık Karma seçilebilir, tam ahşap yine engelli. `KalipIskelesiAyar.CelikDikme / AhsapDikme / Karma`; form 3 seçenek, komut satırı `Endustriyel/Karma/Ahsap`. Hesap testi 124/124 PASS; Core Console KOS_D1_02 Karma çizildi, Ahsap engellendi. Yayın `ST4_Plan_ID_Ciz_2027_20261210_162513.dll` (önceki `arsiv/GUNCEL_2027_20261210_162550_731`). Canlı AutoCAD denemesi yok.
- Ek (10.12): planda ızgara çizgileri anlaşılmıyordu → tipik ızgara bölgesi her döşeme tipinde bir kez (dikdörtgen, en büyük döşeme) kesik çerçeveyle çiziliyor; yanında oklu "TİPİK IZGARA: H20 / 50 cm" yazısı; yeni katman `KALIP ISKELESI IZGARA TIPIK (BEYKENT)`; gösterim satırı güncellendi. KOS + A_KS_01 Core Console görseli kontrol edildi. Yayın `ST4_Plan_ID_Ciz_2027_20261210_171324.dll` (önceki `arsiv/GUNCEL_2027_20261210_171405_670`).
- Ek (10.12): form iki yeni kutu — "Aksları çiz" ve "Şematik bina kesitlerini çiz (antet üstü X+Y)"; ayar anahtarları AksCiz/SemaKesit. Komut satırı `-KALIPISKELESI` sistemden sonra `[Hepsi/AksYok/KesitYok/Sade]` sorar (Run.ps1 `-Cizim`). Kalip50LayoutFlags.noAxes + KalipIskelesiProje.SemaKesitCiz. A_KS_01 üç seçenekle Core Console'da denendi. Yayın `ST4_Plan_ID_Ciz_2027_20261210_171554.dll`.
- Ek (10.12): her kata ikinci plan "IZGARA YERLEŞİM PLANI" — ızgara kirişleri gerçek genişlikte (H20 8 cm, 5x10 kadron 5 cm; döşemeye kırpılmış), taşıyıcılar kesik çizgi (`KALIP ISKELESI TASIYICI GIZLI`), döşeme tipi başına bir döşemede 3 ızgara + 2 taşıyıcı aralığı ölçüsü (plan ölçü stili 12), maskeli MText etiketler. Form kutusu "Izgara yerleşim planı da çiz" (anahtar IzgaraPlani), komut satırı `[Evet/Hayir]` (Run.ps1 `-Izgara`). Panel en sağdaki kopyanın sağına. KiKesit.BCm eklendi.
- Detaylar: kırık kılavuz (nokta + omuz), dikme yazısı kendi hizasında, zemin taraması (KiZemin).
- PDF rapor şekilleri: Şekil 1 döşeme kalıbı bileşenleri (a1/a3 ölçülü), Şekil 2 yanal basınç diyagramı, Şekil 3 sürekli kiriş + moment, kat başına plan şeması (döşeme, taşıyıcı, dikme). Payanda "boya göre" satırı düzeltildi.
- KOS (endüstriyel, karma, ızgara açık/kapalı) ve A_KS_01 (ahşap) Core Console'da çizildi; rapor PNG'leri incelendi. Yayın `ST4_Plan_ID_Ciz_2027_20261210_172829.dll` (önceki `arsiv/GUNCEL_2027_20261210_172923_971`).

## 17:53 — Ölçüler, perspektif, kesit adları, rapor kayıt yeri (yayın 175201)
- Dikme ve ızgara planlarında çoğu döşemeye ölçü (taşıyıcı hat aralıkları; dikme planında hat boyunca dikme aralıkları; ızgara planında ilk üç ızgara aralığı), `OLCU (BEYKENT)` katmanı, plan ölçü stili. Alanı < 2 m² ve merdiven döşemesi hariç.
- Dikme planı etiketleri: D, a2 x a3, dikme kesiti (ör. "10x10 ahşap dikme"); kiriş etiketi "K1 – <dikme>". Izgara planı: "ızgara: 5x10 kadron @50", "taşıyıcı: … @120"; hepsi maskeli.
- Panelde sol sütun altına döşeme kalıbı perspektif görünüşü (AutoCAD polyline + SOLID tarama, katman `KALIP ISKELESI PERSPEKTIF (BEYKENT)`).
- Rapor kapağına bina perspektifi (kat döşemeleri + kolon/perde, ST4 geometrisi, kot yazıları); İçindekiler 2. sayfaya alındı.
- Rapor kayıt yeri soruluyor: formda Kaydet penceresi, komut satırında yol istemi (Enter = ST4 klasörü).
- Doğrulama: derleme 0 hata; Core Console KOS (endüstriyel, 14 sayfa rapor) ve A_KS_01 (ahşap); pafta ve kapak görüntüyle kontrol. Canlı AutoCAD denenmedi.
- Yayın: AutoCAD açıktı → dosya dosya kopya; `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_175201.dll`, eski 172829 `NETLOAD/arsiv/GUNCEL_2027_20261210_175317_plan`. AutoCAD yeniden açılınca yeni DLL yüklenir.

## 18:05 — Başlık plan altında, kat açıklaması kaldırıldı, detay ölçüleri OLCU katmanında (yayın 180445)
- Kalıp iskelesi ve ızgara planlarında "3. BODRUM (4m)" kat açıklaması ve benzer kat notu çizilmiyor (yalnız kiProje varken; KALIP50 değişmedi). Plan başlığı planın altında, alt aks balonlarının altında, 30 cm yazı; benzer katlar başlığa katılıyor ("ZEMİN VE 1. NORMAL KAT …").
- Panel detay ölçüleri `KALIP ISKELESI OLCU` yerine `OLCU (BEYKENT)` katmanında; eski katman kaldırıldı.
- Doğrulama: derleme 0 hata, KOS Core Console + görüntü. Yayın AutoCAD kapalıyken: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_180445.dll`.

## 18:22 — Antet sağ sütunu (yayın 182157)
- Kalıp iskelesinde antet şablonunun betonarme tabloları ("Metraj Tablosu*" katmanları: yönetmelik, deprem, zemin, malzeme, paspayı) kopyalanmıyor (`TryDrawAntetFromEmbeddedTemplate(..., metrajTablolariAtla)`, varsayılan false; diğer komutlar etkilenmez).
- Malzeme özeti, gösterim, uyarılar ve genel notlar panelden çıkarıldı; antet başlık kutusunun üstündeki sağ sütuna (`DrawKalipIskelesiAntetSutunu`) çiziliyor, uzun satırlar kelimeden bölünüyor.
- Doğrulama: derleme 0 hata, KOS Core Console + görüntü. Yayın AutoCAD kapalıyken: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_182157.dll`.
- Sırada: aksların çizilmiş statik proje DWG'sinden (kata göre) okunması seçeneği — örnek DWG bekleniyor.

## 18:24 � Antet s�tunu s��d�rma (yay�n 0261210_182354)
- S�tun i�eri�i ger�ek yaz� s�n�rlar�yla (GeometricExtents) �l��l�p sa� kenar ve ba�l�k kutusundan 25 birim pay kalacak �ekilde �l�ekleniyor; ta�ma yok. Derleme 0 hata; KOS ve A_KS_01 Core Console + g�r�nt�.


- 18:33 — "Aksları statik projeden al" seçeneği: formda Aksları çiz altında onay kutusu + DWG seçici; komut satırında Evet/Hayir + yol. `PlanIdDrawingManager.KalipIskelesiStatikAks.cs`: DWG'de "… KAT KALIP PLANI" başlıklı pafta bulunur, AKS CIZGISI/BALONU/YAZISI/OLCU nesneleri (kullanıcı adları ve eğik akslar dahil) ST4 düz akslarıyla eşleşen ötelemeyle plana kopyalanır; pafta/eşleşme yoksa ST4 aksları çizilir ve uyarı verilir. KOS_D1_SU_20261127.dwg ile 4 katta 21 aks, 30 balon, 40 ölçü alındı. Yayın: ST4_Plan_ID_Ciz_2027_20261210_183222.dll. Canlı AutoCAD'de denenmedi.
- 18:36 — Statik DWG aksları kopyalanınca yerleşim, kopyalanan nesnelerin gerçek sınırına göre yapılıyor (yan yana planlar arası ≥400 cm, panel aksların sağında). KOS bodrum/zemin görsel kontrol tamam. Yayın: ST4_Plan_ID_Ciz_2027_20261210_183517.dll.
- 18:39 — Statik DWG seçilince kapağı da alınıyor: KAPAK… katmanlarındaki nesneler (KAPAK SINIR çerçevesi içinde) ilk paftanın 300 cm soluna, taban hizasında kopyalanır; "STATİK PROJE" başlığı "KALIP İSKELESİ PROJESİ" yapılıp çerçeveye ortalanır. KOS ile görsel kontrol tamam. Yayın: ST4_Plan_ID_Ciz_2027_20261210_183852.dll.
- 19:10 — Statik aks yerleşimi: aks seçimi kat başına önbellekli (KiStatikAksSec); kat paftası statik aksların sol taşması kadar sağa kayar (önceki antete girmez); aynı katın iki planı arası 175 cm (25 cm yuvarlama); kapak antetten 50 cm solda. KOS 4 kat görsel kontrol tamam. Yayın: ST4_Plan_ID_Ciz_2027_20261210_190942.dll (Yardımcı 20261210_185310 başka oturumdan).
- 19:38 — Statik akslarda plan başlığı aks balonlarının altına (kutu alt − 45); antet tabanı başlığın 175 cm altına; 2. ve sonraki katlarda statik aksların sol ucu antet dış kenarından 225 cm sağda (iç çerçeveden ~175–190 cm). KOS görsel kontrol tamam. Yayın: ST4_Plan_ID_Ciz_2027_20261210_193758.dll.
- 20:01 — Şematik bina kesitleri: önce antet üstüne çizilir, sonra yeni nesnelerin sınırı antet içindeki sol üst boşluğa (planların üstü + 80, yan panelin solu − 80) sığıyorsa oraya taşınır (KiSemaKesitAntetIcineAl); sığmazsa antet üstünde kalır. KOS 4 paftada içeri girdi. Yayın: ST4_Plan_ID_Ciz_2027_20261210_200005.dll.

## 22:12 — OR_A: statik aks eşleşmesi, ST4 aks aralığı, kapak 50 cm
- Statik DWG aks eşleşme eşiği kopya başına (paftadaki plan kopya sayısı yatay akslardan) hesaplanıyor; önceden 2 kopya toplamı sayıldığı için OR_A reddediliyordu. Kısmi eşleşmede bilgi notu: "statik DWG farklı revizyon olabilir" (OR_A'da bazı akslar ST4'ten 20 cm farklı).
- ST4 aksları da (kaydırılmış çift balon sütunu dahil) ölçülüp `_kiSaKutu`'ya giriyor: pafta solu antet zinciri, kopyalar arası 175 cm, antet altı ve başlık bu kutuya göre. Ön ölçüm `KiSt4AksKutu` (geçici çiz-ölç-sil).
- Kapak: ilk antetin dış çerçevesine göre (proje.IlkAntetSol/IlkAntetAlt) 50 cm solda; önceden tüm yeni nesnelerin en solu alınıyordu (taşan nesne → 100 cm).
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_221020.dll. Gerçek AutoCAD'de denenmedi.

## 22:22 — Döşeme ızgara doğrultusu (mantar döşeme)
- Kullanıcı: döşeme kalınlığındaki mantar kirişleri döşemeyi bölmez; döşemeler açılı çizilmesin.
- KiDosemeYerlesim: doğrultu artık kenar boyu ağırlıklı baskın kenar açısından (mod 90°, çevrenin ≥%40'ı); yoksa eski en küçük dikdörtgen. SANER zemin 1-3/B-H döşemesi eğikti → düz.
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_222146.dll. Gerçek AutoCAD'de denenmedi.

## 22:31 — Döşeme kalınlığındaki mantar kirişinde döşeme birleştirme
- Kullanıcı: döşeme kalınlığındaki mantar kirişlerini yok say, iki yandaki döşemeyi tek geometri düşün; ızgara/dikme hatları aradan kesilmesin.
- KiKatOlustur döşeme döngüsü: bitişik (≤2 cm, ≥~30 cm ortak kenar), aynı kalınlık, aynı alt kot (±2 cm), aynı taban, merdiven olmayan döşemeler birleştirilir (union-find, Buffer(2)/(-2)). Derin (çizilen) mantar kirişinin olduğu sınır birleştirilmez. Ad = en büyük döşemenin adı, HM = en yüksek.
- SANER zemin: tüm D1 tek döşeme, hatlar kesilmeden; OR_A: kirişle ayrılanlar ayrı.
- Yayın: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223045.dll. Gerçek AutoCAD'de denenmedi.

## 22:37 — Dikme planında tipik ızgara yok; kapak alt hizası
- DrawKalipIskelesiOnCopy: tipik ızgara örneği/çerçevesi/yazısı dikme planından kaldırıldı (ızgaralar ızgara yerleşim planında); lejanttaki "Tipik ızgara bölgesi" satırı kaldırıldı.
- KapakYerlestir: alt kot = ilk antetin sol kenarından başlayan nesnelerin en altı (SheetViewOut). OR_A: KAPAK SINIR y=30 = SheetViewOut y=30, sağ kenar 50 cm solda.
- AutoCAD açık olduğu için yayın dosya dosya: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223635.dll; eski Plan DLL arşive, surumler.json güncellendi.
