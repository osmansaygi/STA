# Antetlerde proje adı ve çizim tarihi

- Ajan: Claude Code. Durum: tamamlandı (11.12.2026 11:55 Europe/Istanbul). Ayırma yok.
- İstek: "bütün programlarda tarih kısmını güncel çizimin alındığı tarih ile doldur, proje ismini yaz (antetli çizimlerin hepsinde)".
- Plan ID (`ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs`, küçük ek): `ReplaceAntetTextCore` antet_02 "TARIH" → çizim günü (dd.MM.yyyy); `ReplaceAntetDynamicTexts` tarih yazısını eski yer tutucunun ortasına kaydırır; `BuildAntetValues` ST4 3. satırı boşsa "YAPI SAHIBI" yerine ST4 dosya adı. Temel/kalıp/kolon/kiriş açılımı/perde/bina görünüşü antetlerinin hepsi bu yoldan geçer. CEPHEISKELESI ayrıca kendi "---" alanlarını dolduruyor.
- Çelik programları + İstinat (`CelikCati/CelikAntet.cs` ortak: `ProjeAlani`, `ProjeVar`; her `CizimUret(i).cs` SB_EMN satırı; her `DwgYazici.cs` SablonYaz): antet proje alanı = girilen Proje adı (yoksa Yapı sahibi) [+ " - X BLOK" kısaysa]; ikisi de boşsa eski davranış (DWG'de dosya adı). Tarih zaten `DateTime.Today` yazılıyordu.
- Doğrulama: 8 program Release 0 hata (bin/Uygulama güncellendi; programlar kapalıydı). Çelik Merdiven `--test` (ProjeAdi=Oruç Reis KYK, Blok=A) DWG antet "ORUÇ REİS KYK - A BLOK", 11.12.2026. Plan ID Core Console TEMEL50ST4: antet "OR_A" + 11.12.2026. Gerçek AutoCAD yok.
- Yayın: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261211_115204.dll` (önceki 002316 arşivde).
