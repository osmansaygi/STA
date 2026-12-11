# claude-20261129-prefabrik-denge

- Ajan: Claude (Code masaüstü, Opus)
- Görev: CelikPrefabrik — çapraz gözlerini KM / RM dengesine göre seçmek, yalnız altında hatıl olan duvarlara koymak; burulma; kullanıcıya çatı yükü aktarımı ve makas mesnetlerini açıklamak.
- Güncelleme: 29.11.2026 (Europe/Istanbul)
- Durum: tamamlandı (ekler: hatıllı iç duvar çaprazı; hat bazında arama; Minimumda Çöz; makas ağırlıkları; AISI S100 düzeltmeleri; göz uç dikmesi; çapraz vidası göz başına; aşık makas üstünde 1.26). Dosya ayırmaları kaldırıldı.
- Değişen: `CelikPrefabrik/AnaForm.cs` (Minimumda Çöz), `CelikPrefabrik/Kesit.cs`, `CelikPrefabrik/Girdi.cs` (UcT), `CelikPrefabrik/CizimUret.cs`, `CelikPrefabrik/CizimUret.Detay.cs` (makas ağırlıkları), `CelikPrefabrik/Model.cs` (CaprazSec, KutleMerkezi, DengeliSec, HatilUstunde), `CelikPrefabrik/Temel.cs` (OturmaBoyuna), `CelikPrefabrik/Hesap.cs` (göz arama döngüsü, YatayHesap burulma, AnkrajHesap yön oranı, debug), `CelikPrefabrik/Rapor.cs` (9. bölüm paragrafı), `CelikPrefabrik/Program.cs` (txt Denge satırı), `docs/modul-durum/CelikPrefabrik.md` (1.23).
- Doğrulama: Release 0 hata; bin\Uygulama derlemeyle güncellendi (program kapalıydı). Mustafa ve Tuba örnekleri --test: yatay yük ve ankraj kontrolleri yeterli. NETLOAD'a dokunulmadı. Canlı kullanıcı denemesi yok.
- Ek (1.27): yük birleşimleri tam tablo + kullanılmayanlar; Y7/Y8; düşey deprem E1/E2; dik doğrultu %30 (PayDik); rapora rüzgâr şemaları (kesit 2 durum + plan bölgeleri). Değişen: `CelikPrefabrik/Hesap.cs`, `CelikPrefabrik/Rapor.cs`, `docs/modul-durum/CelikPrefabrik.md`. Doğrulama: Release 0 hata, 3 örnek --test yeterli, rapor PNG kontrolü, bin\Uygulama kopyalandı (program kapalıydı).
