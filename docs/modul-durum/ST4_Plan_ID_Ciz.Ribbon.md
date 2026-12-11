# Plan — BEYKENT sekmesi

Güncelleme: 23.10.2026, Codex / 4 numaralı görsel önerinin uygulaması.

- 07.12.2026 (Claude): `KALIPDUZELT` 20:58 yayınında Deneme grubuna eklenmişti; kullanıcı isteğiyle 21:07 yayınında kaldırıldı (yalnız Yardımcı Home Genel grubunda). Sekme yine 28 komut, PlanRibbonCheck PASS.

- AutoCAD 2027 / net10.0-windows: ayrı **BEYKENT** sekmesi, yedi grup ve 21 mevcut komut. Temel (5), Kolon (4), Kiriş (2), Yapı (4), Detay / İskele (3), Metraj (1), Deneme (2: DENEME1 / Kalıp Deneme, DENEME2 / Kalıp Deneme 2). 32px Monolit simgeleri ve iki satırlı etiketler.
- Mevcut Plan simge sağlayıcısı kullanılır: kişisel simge > Monolit > klasik. Atlas/eşlemeler değiştirilmedi. Simge tercihi değişince yalnız bu sekme komut bağlamında yenilenir.
- Açılışta sekme eklenir; kullanıcının aktif sekmesi korunur. `BEYKENT` sekmeyi açar/seçer; `BEYKENTKAPAT` gizler. CUI veya çalışma alanı dosyası yazılmaz. Workspace/ribbon yeniden açılışında çoğalmadan yeniden kurulur.
- 2027'de eski STA paleti otomatik açılmaz; `STAPANEL` elle çalışır. Sekmede olmayan Kolon Data, ST4 Kesit, Katman temizle komutları eski palet/komut satırından kullanılabilir. ST4 Plan ID, 26.10.2026 itibarıyla Yapı grubundadır. net48 başlangıcı değişmedi; Ribbon kodu yalnız AUTOCAD2027 ile derlenir.
- Çizim/hesap yöntemleri değiştirilmedi. CommandEntry yalnız Initialize/Terminate; csproj yalnız 2027 sabiti ve kopyalanmayan AdWindows referansı. Üç yeni BeykentRibbon*.cs sunum/komut köprüsüdür.

## Doğrulama

- `tools/PlanRibbonCheck/Test.ps1 -Render`: gerçek AdWindows WPF sınıfları ve üretim simge sağlayıcısıyla 19 gerçek komut kaydı, altı grup sırası, 32px frozen simgeler, doğru komut çağrıları, çoğalmama, Home/Yardımcı/aynı başlıklı başka sekme koruma, workspace yenilenmesi, simge yenilemesi, gizleme ve bekleyen otomatik kurulum, abonelik kapanışı PASS. `actual-ribbon.png` ayrı WPF renderıdır; canlı AutoCAD ekran görüntüsü değildir, tema AutoCAD'de hosttan gelir.
- `Test-StaStartup.ps1 -Beykent2027`: yalnız Ribbon bir kez başlar, eski STA paleti kuyruklanmaz, ikinci assembly başlangıcı engellenir. Varsayılan legacy fixture PASS.
- `tools/Verify-Project.ps1`: tüm genel regresyonlar PASS.
- `tools/PlanRibbonCheck/Build.ps1`: gerçek üretim kaynakları, izole build/obj; net10.0-windows 0 hata / 4 mevcut uyarı (NU1510 iki kez, SYSLIB0014 iki kez). Ortak bin/obj ve Yardımcı derlemesi kullanılmadı.
- `tools/PlanRibbonCheck/Run-Native.ps1`: ayrı Core Console 2027 sürecinde iki modülün/NTS'nin doğru klasörden yüklenmesi, üç Ribbon komutunun kaydı ve başlangıçta native palet hostunun yüklenmemesi PASS. CK antetli sürekli temel ve aynı çizimde ikinci çalışma COMPLETE; mevcut beton/donatı/etiketler korunur, exit=0. Kullanıcı kaynak çizimi kaydedilmedi.
- İlk sandbox Core Console denemesi DLL yüklemeden önce profil oluşturma hatasıyla durdu; izinli ayrı test sürecinde kontroller geçti. Kullanıcının çalışan AutoCAD oturumuna DLL yüklenmedi. Canlı koyu tema yerleşimi/tıklama ve tüm çizim komutları kullanıcıda doğrulanmalı.

## Teslim

`NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261023_205205.dll` — yayın betiği metadata/bağımlılık/kopya SHA256 doğrulaması PASS. Aynı pakette Claude'un son **ST4_Yardimci_2027_20261023_204332.dll** dosyası SHA256 aynı kalarak korunur. Eski paket NETLOAD/arsiv içindedir; masaüstü kısayolu aynı GUNCEL_2027 klasörünü açar.

Claude'un döşeme kaydı tamamlandı ve ayırmaları kalktıktan sonra entegrasyon/dağıtım yapıldı; döşeme kaynakları değiştirilmedi. net48/ofis/setup bu işte derlenmedi veya dağıtılmadı. Commit/push yapılmadı.


## 24.10.2026 — Deneme grubu
BEYKENT sonuna ayrı Deneme grubu; Kalıp Deneme düğmesi mevcut DENEME1 komutunu ve Monolit simgesini kullanır. Çizim kodu değişmedi. Ribbon regresyonu (7 grup/20 komut, yönlendirme, 32px simge, yaşam döngüsü) PASS; WPF görüntü kontrolü PASS. İzole net10/2027 derleme 0 hata/4 mevcut uyarı; ilk derleyici AccessViolation sonrası DOTNET_PROCESSOR_COUNT=2 ile başarılı. Canlı AutoCAD'de denenmedi.
Teslim: NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261024_145505.dll; Yardımcı213059 değişmeden korundu, publisher metadata/bağımlılık/SHA256 PASS. Otomatik yükleyici sonraki açılışta güncel DLL'yi seçer.

Genel doğrulama: pwsh -NoProfile -File tools/Verify-Project.ps1 PASS (BuildTarget=None); gerçek AutoCAD testi yapılmadı.

## 24.10.2026 — Kalıp Deneme 2 (Claude)

Deneme grubuna DENEME2 / "Kalıp Deneme 2" düğmesi; ayrı gömülü Monolit simgesi `Icons/kalip_deneme2_monolit.png` (atlas değişmedi). Ribbon regresyonu 7 grup/21 komut PASS, görüntü kontrolü PASS. Canlı AutoCAD'de denenmedi.

## 26.10.2026 — ST4 Plan ID düğmesi

BEYKENT / Yapı grubuna mevcut `ST4PLANID` komutu, mevcut onaylı Monolit simgesiyle eklendi; yedi grup/22 komut. Atlas/eşlemeler ve Yardımcı Home menüsü değişmedi. 32px simge, komut yönlendirmesi, Yapı grubunda tek düğme ve yaşam döngüsü regresyonu PASS; WPF görüntü kontrolü PASS. Genel Verify-Project ve Test-StaStartup -Beykent2027 PASS. Önceki CizimIzleyici.Kur çağrısının test fixture karşılığı eksikti; yalnız fixture tamamlandı.

İzole net10/AutoCAD2027 derleme: 0 hata/4 mevcut uyarı. Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261026_165023.dll`; son Yardımcı `ST4_Yardimci_2027_20261026_164244.dll` korundu. Publisher metadata/bağımlılık/SHA256 PASS; klasörde yalnız bu iki ST4 DLL var. Çalışan AutoCAD'e yüklenmedi; canlı AutoCAD testi yapılmadı. Sonraki AutoCAD açılışında otomatik yükleyici yeni Plan DLL'yi seçer.

## 27.10.2026 — Serbest Kesit (Claude)

Yapı grubuna SERBESTKESIT / "Serbest Kesit" düğmesi; ayrı gömülü Monolit simgesi `Icons/serbest_kesit_monolit.png` (atlas değişmedi; üreteç `tools/SerbestKesit20261027/IkonUret`). STA paletinde AltDeneme listesine satır. Ribbon regresyonu 23 komut, 32px simge ve yönlendirme PASS. Teslim `ST4_Plan_ID_Ciz_2027_20261027_133752.dll` + Yardımcı 205437. Canlı AutoCAD denenmedi.

Temel grubuna RADYELEGANTKARSILASTIRMA / "Radye Legant Karşılaştırma" düğmesi (28.10.2026, Claude); gömülü Monolit simgesi `Icons/radye_legant_karsilastirma_monolit.png` (üreteç `tools/RadyeLegant20261028/IkonUret`). STA paleti S50 listesine satır. Ribbon regresyonu 24 komut PASS (test projesine eksik `BEYKENT_RIBBON` tanımı eklendi). Teslim Plan 20261028_194517 + Yardımcı 205437.

## 02.11.2026 — 1/50 + 1/100 birleşik düğmeler (Claude)

Temel/Kolon/Yapı gruplarında 1/50 ve 1/100 düğme çiftleri tek düğmeye indi: TEMELST4 "Temel Planı", KOLONST4 "Kolon Aplikasyon", KALIPST4 "Kalıp Planı" — ölçek açılışta formda sorulur. Simge `StaMonolitIcons.TryLoad` takma adıyla 1/50 atlas simgesi. STA paletinde "Ölçek 1:50 / 1:100" grupları tek "Planlar (1:50 / 1:100)" grubu. PlanRibbonCheck 23 düğme PASS. Teslim Plan 20261102_150617 + Yardımcı 180538.

## 12.11.2026 — Radye İlave Zarf (Claude)

Temel grubuna RADYEILAVEZARF / "Radye İlave
Zarf" (TEMELDONATI ile RADYELEGANTKARSILASTIRMA arası); Monolit simgesi `Icons/radye_ilave_zarf_monolit.png` (üreteç `tools/RadyeIlaveZarf20261112/IkonUret`), STA paleti satırı "Radye ilave zarf". PlanRibbonCheck koşulmadı.

## 01.12.2026 — GPR Döşeme Değiştir (Claude)

Yapı grubuna MANTARDOSEME sonrasına `GPRDOSEMEDEGISTIR` / "GPR Döşeme Değiştir" düğmesi; ayrı gömülü Monolit simgesi `Icons/gpr_doseme_degistir_monolit.png` (atlas değişmedi). Toplam 26 komut; PlanRibbonCheck (26 komut, 32px simge, yaşam döngüsü) ve WPF görüntü PASS. Canlı AutoCAD'de denenmedi.

## 06.12.2026 — Kalıp İskele Metrajı (Codex)
- Metraj grubuna `KALIPISKELEMETRAJ` / Kalıp İskele Metrajı, ayrı Monolit simge; komut Yardımcı'dadır. Atlas sırası korunur. Yardımcı Home Genel kataloğu da güncellendi.
- PlanRibbonCheck: 27 komut, tek yeni düğme, 32px simge/yönlendirme/yaşam döngüsü PASS; Home 32 araç PASS, iki görüntü üretildi. Canlı AutoCAD şeridi denenmedi.
- Yayın `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261206_214436.dll` + Yardımcı `214421`, Release/net10/2027. Güncel Claude ek 9 kaynakları korundu. [Modül](KalipIskeleMetraj.md).

## 06.12.2026 — Genel Metraj (Claude)
- Metraj grubuna `GENELMETRAJ` / Genel Metraj, ayrı gömülü Monolit simge `Icons/genel_metraj_monolit.png` (atlas sırası korunur); komut Yardımcı'dadır.
- PlanRibbonCheck: 28 komut, GENELMETRAJ Metraj grubunda tek, 32px simge/yönlendirme PASS. Canlı AutoCAD şeridi denenmedi.
- Yayın `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261206_230603.dll` + Yardımcı `230657`.

## 10.12.2026 — Kalıp İskelesi (Claude)
- Yapı grubuna `KALIPISKELESI` / Kalıp İskelesi (Kalıp Planı'ndan sonra), ayrı gömülü Monolit simge `Icons/kalip_iskelesi_monolit.png`; palette Planlar listesine de eklendi.
- PlanRibbonCheck: 29 komut PASS. Canlı AutoCAD şeridi denenmedi.
- Yayın `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_162119.dll`. [Modül](KalipIskelesi.md).
