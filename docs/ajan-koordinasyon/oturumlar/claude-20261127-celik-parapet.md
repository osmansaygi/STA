# Claude — Çelik Parapet (yeni program)

- Ajan: Claude (Code tab)
- Güncelleme: 27.11.2026 23:05 (Europe/Istanbul)
- Durum: tamamlandı (dosya ayırması kaldırıldı)
- Görev: babalar (betonarme) üstüne çelik dikme + iki yüzde yatay kuşaklı parapet; kaplama (taş vb. / fibercement) ve rüzgâra göre hesap, PDF rapor + DWG pafta.
- Düzenlenecek dosyalar: `CelikParapet/**` (yeni klasör), `docs/modul-durum/CelikParapet.md` (yeni), `docs/modul-durum/INDEX.md` (tek satır ekleme).
- Ortak çıktı: `CelikParapet/bin/`, `CelikParapet/obj/` (yalnız bu proje). NETLOAD / ST4 DLL'lerine dokunulmaz.
- Bağlantılı (değiştirilmeyen) ortak dosyalar: `CelikCati/{Cizim,CizimGdi,CizimPdf,Profiller,CelikAntet,AnkrajVidaDetayi,Ruzgar}.cs`, `GesRaporu/PdfYazici.cs`.
- Örnek altlık: `CelikParapet/ornek/PARAPET.dwg` (kullanıcının `D:\projeler\projeler2026\ser_mimarlik\kos_idari\CZM_RPR\PARAPET.dwg` kopyası).
- Yapılan: CelikParapet 1.0 kuruldu (Altlik, Hesap + SurekliKiris, CizimUret, Rapor, AnaForm, Simge); masaüstü "Çelik Parapet.lnk"; durum `docs/modul-durum/CelikParapet.md`, INDEX satırı.
- Doğrulama: Release 0 hata; örnekte tüm kontroller yeterli; DWG AUDIT 0 hata; PNG / form gözle. PDF sayfaları ve canlı kullanım denenmedi.
