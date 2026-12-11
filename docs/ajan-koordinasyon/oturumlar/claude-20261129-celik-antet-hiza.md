# claude-20261129-celik-antet-hiza

- Ajan: Claude (Code masaüstü, Opus)
- Görev: Çelik programlarında (Çatı, Markiz, Merdiven, Parapet, Platform) antet yazı dağınıklığını Prefabrik'teki gibi gidermek.
- Güncelleme: 29.11.2026 (Europe/Istanbul)
- Durum: tamamlandı. Dosya ayırmaları kaldırıldı.
- Düzenlenecek: `Celik{Cati,Markiz,Merdiven,Parapet,Platform,Prefabrik}/DwgYazici.cs` (yalnız `SablonYaz`), ilgili `docs/modul-durum/Celik*.md`.
- Ortak çıktı: her programın kendi `bin/`, `obj/`, `bin/Uygulama`. NETLOAD'a dokunulmaz.
- Yapılan: 5 programın `SablonYaz`'ı Prefabrik'teki hizalı-MTEXT + taşan değer küçültme düzenine getirildi; 6 programda MTEXT değerinde `%%%`→`%` (MTEXT'te "%%%50" aynen görünüyordu).
- Doğrulama: 6 program Release 0 hata, `bin/Uygulama` = `bin/Release` (programlar kapalıydı). Platform örneği `--test` → Core Console AUDIT 0 hata, antet bölgesi PNG ile gözle kontrol (hizalı). Diğer programlar görsel denenmedi (aynı kod). Canlı AutoCAD / kullanıcı denemesi yok. NETLOAD'a dokunulmadı.
