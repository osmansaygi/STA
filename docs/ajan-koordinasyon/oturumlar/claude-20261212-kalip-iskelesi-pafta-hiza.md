# Claude — KALIPISKELESI pafta/antet hizası
- Ajan: Claude Code (Opus 5.5). Durum: tamamlandı. Ayırma yok. Güncelleme: 12.12.2026 Europe/Istanbul.
- Görev: KALIPISKELESI paftalarında antet alt kenarları aynı Y'de, paftalar arası aralık sabit olsun (yalnız yerleşim).
- Neden: antet altı her katta o katın aks kutusu alt Y'sinden (−280) ayrı hesaplanıyordu; katların aks kutuları farklı olunca paftalar 200 cm'ye kadar kayıyordu. Yatay aralık zaten 50 cm sabitti.
- Değişiklik: `ST4_Plan_ID_Ciz/PlanIdDrawingManager.cs` (DrawFormworkPlan50Core): kat döngüsünden önce tüm katların aks kutusu ölçülüp önbelleğe alınır, ortak antet alt kotu = en alçak gereksinim; her pafta bu kotta. Yan panel kendi katının alt sınırıyla çizilir (içerik değişmez). Yalnız kiProje varken; KALIP50 vb. etkilenmez.
- Doğrulama: izole derleme `tools/KalipIskelesiHiza20261212/binPlan2027/ST4_Plan_ID_Ciz_2027_20261212_023210.dll` 0 hata. Core Console eski (015742) / yeni: MD_C_02 alt Y 40/−80/−30/−30/120 → hepsi −80; MD_A_02 aynı; KOS (statik DWG) zaten −20, değişmedi. Aralık her yerde 50 cm. Katman başına nesne sayıları eski = yeni (3 proje). PNG: `tools/KalipIskelesiHiza20261212/out/png_mdc_*`.
- Yayın: ana oturum (local_cdb03f93) `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261212_023210.dll` yayımladı (AutoCAD kapalı, hash doğrulandı; eski 015742 `NETLOAD/arsiv/GUNCEL_2027_Plan_20261212_023210_oncesi`, surumler.json güncellendi). Canlı AutoCAD denenmedi. Commit yok.
- Not: ilk ölçüm koşusu rapor PDF'ini `D:\projeler\projeler2026\tecen\makam_dekor_emirgazi\STATIK\MD_C_02_KALIP_ISKELESI_ENDUSTRIYEL.pdf` üzerine yazdı (eski DLL ile, aynı girdiler).
- Kullanıcı canlı AutoCAD'de doğruladı (12.12.2026): paftalar aynı hizada.
