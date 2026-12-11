# Claude — İstinat Duvarı geliştirme (1.1 + 1.2 duvar türleri)

- Güncelleme: 2026-12-09 (gece çalışması)
- Durum: tamamlandı (kullanıcı denemesi bekleniyor)
- Dosyalar: `IstinatDuvari/**`, `docs/modul-durum/IstinatDuvari.md`, `docs/modul-durum/INDEX.md` (tek satır), `docs/istinat-duvari/ARASTIRMA.md` (§10 eklendi)
- Ortak çıktı: `IstinatDuvari/bin/Uygulama/` (yalnız bu program; Release 1.2.0, 09.12.2026)
- Yapılan 1.1: kesit listesi + proje JSON, plan DWG'den duvar boyları ve metraj, zemin etüdü PDF okuma, kalıp önizlemesinde tıklayarak düzenleme, IA_IST_SU.dwg düzeninde pafta.
- Yapılan 1.2: duvar türü seçimi — ağırlık (donatısız), payandalı (A-A plan kesiti), bodrum perdesi, kayma dişi, L / ters L; türe göre hesap, çizim, rapor ve Boyut Öner; 1/25 antet ölçekleme düzeltmesi, bilgi sütunu, plan etiketleri.
- Doğrulama: Debug/Release derleme, beş türde --test/--oner/--cikti, PDF sayfaları gözle, accoreconsole ile DWG çizimi, --karsilastir 200 değer 1.1 ile aynı, --ekran gözle. Gerçek AutoCAD açılışı yapılmadı. Commit yok.

## 1.3 — Plan ID çizim standardı (2026-12-09, öğleden sonra)

- Değişen dosyalar: `IstinatDuvari/CizimUret.cs`, `DwgYazici.cs`, `Hesap.cs`, `Turler.cs`, `Donati.cs`, `Girdi.cs`, `Rapor.cs`, `IstinatDuvari.csproj` (1.3.0). Ortak `CelikCati/*` dosyalarına dokunulmadı.
- Yapılan: ×2 pafta (1/25), `OLCU ACILIM 50-25`, PERDE/ZEMIN/GROBETON/ETIKET CIZGISI/DRENAJ katmanları, iki yaylı donatı noktası, kolon kesiti çirozu, kalıp kesiti kot işareti, paftadan metraj ve poz balonu kaldırıldı, eşit dağıtma donatısı, filizsiz tek parça eşiği, α1 = 1,5 filiz bindirmesi, planda kesit yeri çizgisi.
- Yayın: Release → `IstinatDuvari\bin\Uygulama` (1.3.0). Commit yok. Gerçek AutoCAD ve DONATIMETRAJ denemesi yapılmadı.
- Açık: kullanıcıdan filiz konusunda neyin rahatsız ettiği bekleniyor; Excel dosyaları (toptan göçme) incelemesi arka planda.
- 1.3.1: `Donati.cs` kademe (yarı yarıya kesme + ikinci kademe), `Hesap.cs` (`GovdeUst2Donati`, `Ust2DonatiAlt`), `Rapor.cs` paragrafı. Release → `bin\Uygulama`. Excel incelemesi bitti: rapor scratchpad `excel\RAPOR.md` (toptan göçme = elle daireli Fellenius).
- 1.4.0: yeni `ToptanGocme.cs`; `Girdi.cs` (Toptan göçme grubu), `Hesap.cs`, `Oner.cs`, `Rapor.cs` (4.4), `Program.cs` (`--daire`). Release derlendi, `bin\Uygulama` kopyası program açık olduğu için YAPILMADI.
- 1.4.0 yayınlandı: program kapatıldıktan sonra Release → bin\Uygulama kopyalandı.
- 1.5.0 (zemin etüdü okuma): `ZeminRaporu.cs` yeniden, yeni `ZeminOcr.cs`, `Program.cs` (`--zeminmetin`, `--zemincoz`), `Girdi.cs`, `CizimUret.cs`, `Rapor.cs`, `AnaForm.cs`, `Pencereler.cs`, csproj (TFM 10.0.19041, 1.5.0). 7 raporla doğrulandı. Release/yayın bekliyor: program (bin\Uygulama) açık.
- 1.5.0 yayınlandı: program kapatıldıktan sonra Release → bin\Uygulama (sürüm 1.5.0.0 doğrulandı).
- 1.6.0: sade girdi + ortak/kesit alanları + kullanıcı varsayılanı (`Girdi.cs`, `AnaForm.cs`), donatı aralık kuralları + çiroz ızgarası (`Hesap.cs`, `Turler.cs`, `Donati.cs`, `CizimUret.cs`, `Rapor.cs`), çap seçim formu (`Pencereler.cs`). Release → bin\Uygulama yayınlandı.
- 1.6.1: varsayılanlar tan δ 0,60, qt 294 kPa, sürşarj 10 kPa (kullanıcı onayı). Release → bin\Uygulama yayınlandı.
- 1.7.0: villa_10 Sta4CAD raporlarıyla donatı denetimi (hata yok; farklar 1,6H ve topukta Pv), elle donatı sekmesi (ElleDonati.cs), rapor şekilleri (RaporSekil.cs). Release → bin\Uygulama yayınlandı.
- 1.7.1: "Topuk tasarımında itkinin düşey bileşeni" seçeneği (TopukPv, varsayılan açık; kapalıyken Sta4CAD gibi Pv topuk yükü sayılmaz). Kapalıyken de Sta4CADden ~%25 büyük kalır: Sta4CAD deprem birleşiminde topuk betonunu ve sürşarjı almıyor, bu taklit edilmedi. Release → bin\Uygulama.
