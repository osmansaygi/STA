# Claude — Çelik çatı ışıklığı (galeri boşluğu üstü cam / polikarbon) — yeni masaüstü programı

- Ajan: Claude Code. Güncelleme: 02.12.2026 (Europe/Istanbul). Durum: tamamlandı — dosya ayırması yok. 1.1: çevre kirişi kaldırıldı (ayak levhası + ankraj), parapetsiz döşeme mesneti, kiriş taşması, minimum kesit seçeneği, dikme–döşeme / dikme–kiriş detayları.
- Görev: alt kot, yükseklik, biçim (tonoz / düz / beşik / kırma), kısa ve uzun açıklık (aks) girdisiyle çelik ışıklık hesabı, DWG pafta, PDF rapor, Monolit simge.
- Kontrol: protokol + son 2 gün kayıtları okundu (aktif çakışan iş yok). AutoCAD DLL / NETLOAD / GUNCEL_2027'ye dokunulmadı (masaüstü exe).
- Yeni: `CelikIsiklik/**` (csproj, Girdi, Geometri, Cerceve, Hesap, CizimUret, DwgYazici, Kesit, Rapor, AnaForm, Program, ProgramCikti, Simge, Varliklar/isiklik.ico+png+celik_antet.dwg, ornek/), `docs/modul-durum/CelikIsiklik.md`, `docs/modul-durum/INDEX.md` (tek satır), masaüstü "Çelik Işıklık.lnk".
- Salt okunur bağlantı: `CelikCati/{Cizim,CizimGdi,CizimPdf,Profiller,CelikAntet,AnkrajVidaDetayi,Ruzgar}.cs`, `GesRaporu/PdfYazici.cs` (değiştirilmedi).
- Doğrulama: Release 0 hata/0 uyarı, `bin/Uygulama` güncel; 4 biçim --test yeterli; Core Console 2027 AUDIT 0 hata (4 DWG); PNG / form / PDF sayfaları gözle. Kullanıcı denemesi yok. Commit yok.
