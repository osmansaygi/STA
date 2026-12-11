# claude-20261126-celik-platform

- Ajan: Claude (Code masaüstü)
- Görev: Yeni bağımsız program **CelikPlatform** — konferans salonu vb. için kademeli çelik platform (döşeme yükseltme) statik hesap + çizim; altlık DWG'de kesit + plan sınırları.
- Güncelleme: 26.11.2026 23:35 (Europe/Istanbul)
- Durum: tamamlandı (1.0). Dosya ayırmaları kaldırıldı.
- Değişen / eklenen: `CelikPlatform/**` (yeni: Altlik, Geometri, Model, Cozucu, Kesit, Hesap, CizimUret, DwgYazici, Rapor, AnaForm, Simge, Program, ProgramCikti, Girdi, csproj, Varliklar, ornek), `docs/modul-durum/CelikPlatform.md` (yeni), `docs/modul-durum/INDEX.md` (tek satır), `output/celik-platform/**` (deneme çıktıları), masaüstü "Çelik Platform.lnk".
- Ortak çıktı: yalnız `CelikPlatform/bin`, `CelikPlatform/obj`. NETLOAD / AutoCAD eklentilerine ve otomatik yükleyiciye dokunulmadı (bu görev AutoCAD eklentisi değil).
- Bağlantıyla derlenen (değiştirilmeyen): `CelikCati/Cizim.cs`, `CizimGdi.cs`, `CizimPdf.cs`, `Profiller.cs`, `CelikAntet.cs`; `GesRaporu/PdfYazici.cs`. `CelikMerdiven/Kesit.cs` ve `DwgYazici.cs` kopyalandı (bağlantı değil; merdiven geliştirmesi platformu etkilemez).
- Doğrulama: Release 0 hata; örnek altlık ve 6 varyant `--test`; çözücü kapalı çözüm testleri; DWG Core Console 2027 AUDIT 0 hata (7900 nesne); pafta PNG, PDF sayfaları (PNG'ye çevrilerek) ve form ekran görüntüsü gözle kontrol; plan tıklaması `PLT_TIKLA` ile denendi.
- Yapılmayan: kullanıcı / canlı AutoCAD denemesi; STASteel karşılaştırması; TS 498 değerlerinin belgeden teyidi. Commit yapılmadı (istenmedi).
- Açık işler: `docs/modul-durum/CelikPlatform.md` "Açık / sınırlar".

## Güncelleme 27.11.2026 — 1.1 (kullanıcı notları)
- Durum: tamamlandı. Yalnız `CelikPlatform/**` ve `docs/modul-durum/CelikPlatform.md` değişti.
- Yapılan: aks kirişleri ana kesit; çapraz uç payı ve orta birleşim (model + çizim + metraj); çaprazlar ankraj planında ve seçim sekmesi oraya taşındı; aksonometri 3B kutu + gizli çizgi + etiket.
- Doğrulama: Release 0 hata, `--test` örnek tümü yeterli, AUDIT 0 hata, PNG ve form ekranı gözle kontrol. Commit yok.

## Güncelleme 27.11.2026 — ankraj vidası detayı (üç çelik programı)
- Durum: aktif. Kullanıcı isteği: ankraj detayına ankraj vidası (saplama) detayı; çatı ve merdivende de.
- Düzenlenecek dosyalar: `CelikCati/AnkrajVidaDetayi.cs` (yeni, ortak), `CelikCati/CizimUretici.cs` (detay listesine ekleme), `CelikMerdiven/CizimUret.cs` (ankraj detayı çizimi), `CelikMerdiven/CelikMerdiven.csproj` ve `CelikPlatform/CelikPlatform.csproj` (bağlantı satırı), `CelikPlatform/CizimUret.cs`, ilgili modül kayıtları.
- Ortak çıktı: `CelikCati/bin`, `CelikMerdiven/bin`, `CelikPlatform/bin` (sırayla derlenir).
- 27.11.2026 kapanış: **tamamlandı**, ayırmalar kaldırıldı. Platformda ayrıca: aksonometri alçak taraftan, `RihtKirisiAksta` seçeneği (varsayılan kapalı), boyuna aks adları tekil (harfler parçalar arasında sürer). Üç programda: `CelikCati/AnkrajVidaDetayi.cs` (yeni ortak), ankraj uygulama açıklamaları, merdiven ve platformda boya metrajı. Değişen: `CelikCati/CizimUretici.cs`, `CelikMerdiven/CizimUret.cs`, `Rapor.cs`, `CelikMerdiven.csproj`, `CelikPlatform/**`, üç modül kaydı. Üç DWG AUDIT 0 hata; `bin/Uygulama` üçünde güncel. Commit yok.
