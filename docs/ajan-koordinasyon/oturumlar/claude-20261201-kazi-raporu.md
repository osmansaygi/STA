# Claude — Kazı teknik raporu programı (yeni modül)

- Güncelleme: 01.12.2026
- Durum: tamamlandı — dosya ayırması yok.
- Yeni: `KaziRaporu/**` (csproj, Girdi, Zemin, Statik, Karar, Kesit, KesitCiz, Rapor, AnaForm, Program, OrtakDepo), `docs/modul-durum/KaziRaporu.md`, `docs/modul-durum/INDEX.md` (tek satır), `output/kazi-raporu/` örnek çıktılar, masaüstü "Kazı Teknik Raporu.lnk".
- Salt okunur bağlantı: `GesRaporu/DwgBilgi.cs`, `DwgKapak.cs`, `Tablolar.cs` (değiştirilmedi).
- Doğrulama: Release 0 hata/0 uyarı; 3 proje --test; PDF PNG görsel kontrol; kesit DWG accoreconsole AUDIT 0 hata. NETLOAD/AutoCAD DLL işlemi yok.
- Ek: müellif/şef meslek ve oda sicil no alanları (Girdi, AnaForm, Rapor, Program). Uygulama simgesi `KaziRaporu/Varliklar/kazi.ico` (csproj, AnaForm). Açık: kullanıcı yeni alanlarla rapor almadı.
