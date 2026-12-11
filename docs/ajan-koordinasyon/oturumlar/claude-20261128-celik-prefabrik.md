# claude-20261128-celik-prefabrik

- Ajan: Claude (Code masaüstü, Fable)
- Görev: Yeni bağımsız program **CelikPrefabrik** — tek katlı hafif çelik (soğuk şekillendirilmiş C/U profil) prefabrik yapı: mimari DWG'den duvar + kapı/pencere boşlukları, betonarme temel altlığından hatıl + antet (deprem) bilgileri; duvar panelleri, makaslar, ankraj planı, çatı planı, hesap raporu.
- Güncelleme: 28.11.2026 17:00 (Europe/Istanbul)
- Durum: tamamlandı (1.3 — detaylar, Çelik Çatı tipi perspektif, kot sembolleri). bin\Uygulama kopyası güncellendi. Dosya ayırmaları kaldırıldı.
- Eklenen: `CelikPrefabrik/**` (Mimari, Temel, Girdi, Kesit, Model, Hesap, CizimUret, DwgYazici, Rapor, AnaForm, Simge, Program, ProgramCikti, csproj, Varliklar, ornek), `docs/modul-durum/CelikPrefabrik.md`, `docs/modul-durum/INDEX.md` (tek satır), `output/celik-prefabrik/**`, masaüstü "Çelik Prefabrik.lnk".
- Bağlantıyla derlenen (değiştirilmeyen): `CelikCati/{Cizim,CizimGdi,CizimPdf,Profiller,CelikAntet,AnkrajVidaDetayi,Ruzgar}.cs`, `GesRaporu/{PdfYazici,DwgBilgi,DwgKapak,Girdi,Tablolar}.cs`.
- Ortak çıktı: yalnız `CelikPrefabrik/bin`, `CelikPrefabrik/obj`. NETLOAD / AutoCAD eklentilerine ve otomatik yükleyiciye dokunulmadı (AutoCAD eklentisi değil). Commit yok.
- Doğrulama: Release 0 hata 0 uyarı; `--dogrula` (Cw, kafes kapalı çözüm); örnek mimari + temel ile `--test` tümü yeterli; DWG Core Console 2027 AUDIT 0 hata (15 300 nesne); görünüş PNG, PDF sayfaları (pdf2png) ve form ekranı gözle. Kullanıcı / canlı AutoCAD denemesi yok.
- Açık: markiz çatı çerçevesi ayrıntısız; yalnız dikdörtgen plan; yönetmeliğin yalnız taslak metni okundu. Ayrıntı modül kaydında (1.1). AUDIT 0 hata (17 400 nesne).
- 28.11 akşam: mahya kotu (kaplama payı kaldırıldı), çatı planı kotları ayrı, blok niteliği kotları, 'G/Y - h' işaretli yazı, Yalnız Yetersizleri Büyüt butonu; bin\Uygulama güncellendi.
