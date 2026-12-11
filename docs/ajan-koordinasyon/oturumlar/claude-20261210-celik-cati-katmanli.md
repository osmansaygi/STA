# Claude — Çelik Çatı: BEYKENT katmanlı sade çatı planı okuma

- Güncelleme: 10.12.2026
- Durum: tamamlandı
- Görev: `Desktop\CATI_1.dwg` biçimindeki (CIZGI / DOSEME / YAZI / KOT YAZI / KALIP BOSLUK katmanları, pafta-başlıksız) çatı çizimini Çelik Çatı programına okutmak; mahya ve alt döşeme kotları çizimden.
- Dosyalar: `CelikCati/KatmanliCati.cs` (yeni), `CelikCati/MimariCati.cs`, `CelikCati/MimariYerlesim.cs`, `CelikCati/AnaForm.cs`, `CelikCati/Program.cs`, `docs/modul-durum/CelikCati.md`
- Ortak çıktı: `CelikCati/bin/Release`, `CelikCati/bin/Uygulama` (AutoCAD/NETLOAD dışı bağımsız exe)
- Yapılan: KatmanliCati okuyucu, MimariCati.Katmanli (sınır doğrudan çokgen, ok → yüzey eğimi), KotlariUygula katmanlı aşırı yüklemesi, AnaForm / Program bağlantısı.
- Doğrulama: Release derlendi (bin/Uygulama'ya kopyalandı); CATI_1 --test ve --ekran başarılı. Kullanıcı denemesi yok. Ayırma yok.
- Ek (çatı altı döşeme): `CelikCati/CatiGirdi.cs`, `CelikCati/CizimUretici.cs` de değişti; Release yeniden derlendi. Derleme sırasında kullanıcının `bin\Uygulama\CelikCati.exe`'si açıktı (yeniden başlatması gerekir).

## Ek (10.12.2026) — kırma çatıda yüzey bazlı mertek düzeni

- Dosyalar: `CelikCati/Geometri.cs`, `CatiGirdi.cs` (YuzeyBazliMertek), `AnaForm.cs` (seçim kutusu), `Program.cs` (CATI_PNG).
- Release derlendi, `CelikCati\bin\Uygulama` güncel (program kapalıydı). Ayrıntı: `docs/modul-durum/CelikCati.md` 2.32.
- Durum: tamamlandı.

## Ek (10.12.2026) — parapet ve sac oluk
- Dosyalar: `CelikCati/KatmanliCati.cs`, `MimariCati.cs`, `MimariYerlesim.cs`, `CatiGirdi.cs`, `AnaForm.cs`, `Cizim.cs`, `CizimUretici.cs`. Release derlendi, `bin/Uygulama` güncel. Ayrıntı: modül durum 2.33. Durum: tamamlandı.

## Ek (10.12.2026) — oluk profili, sac/levha seçimi, metraj, perspektif, pafta düzeni
- Dosyalar: `CelikCati/CizimUretici.cs`, `CatiRapor.cs`, `CatiGirdi.cs`, `AnaForm.cs`. Debug derleme ve test tamam. Ayrıntı: modül durum 2.34.
- Release derlendi, `bin/Uygulama` güncel. Durum: tamamlandı.
- Ek: detay düzeltmesi, pafta altı yerleşim, antet bilgi tablosu, mimari kapak (modül durum 2.35). Release güncel. Durum: tamamlandı.
- Ek: kapak oku + minimumda çöz düğmeleri (modül durum 2.36). Release güncel. Durum: tamamlandı.
- Ek: ilçe rakım tablosu (modül durum 2.37). Release güncel. Durum: tamamlandı.

### Ek (2.38)
- Kompakt pafta yerleşimi (skyline), şakul mertek ucu, tablo satır kaydırma, detay ölçü ayrımı. Yalnız CelikCati/CizimUretici.cs. Release 20:00 → bin/Uygulama.

### Ek (2.39)
- Parça parapet kotları, oluk parapet tarafı aşık+100, kesitte ayrı döşeme, katı perspektif, aks hizalı planlar. Dosyalar: CelikCati/CizimUretici.cs, KatmanliCati.cs, MimariCati.cs, MimariYerlesim.cs, CatiGirdi.cs, AnaForm.cs, CatiRapor.cs. Debug testleri tamam; Release 20:46 → bin/Uygulama.

### Ek (2.40)
- Baca çerçevesi uç kesimi (perspektif), aşık aralığı 610 sabitleme, ANSI33 tarama, 80 mm oluk şapı. CelikCati/CizimUretici.cs, CatiRapor.cs. Debug testleri tamam; Release 21:17 bin/Uygulama ile aynı.

### Ek (2.41)
- Delik çevresi mertek/kırım uç kesimleri (yan çerçeve taşıyıcı, kenara paralel kesim). CelikCati/CizimUretici.cs. Release bin/Uygulama ile aynı.
