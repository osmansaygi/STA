# Claude — İskele planı iç bahçe yönü

- Ajan: Claude (Code)
- Görev: İç bahçe poligonu seçildiğinde iskelenin dışa (bina tarafına) çizilmesi hatası
- Güncelleme: 2026-12-09 00:16
- Durum: tamamlandı (dosya ayırması yok)
- Değişen: ST4_Plan_ID_Ciz/IskelePlanRunner.cs, ST4_Plan_ID_Ciz/IskelePlanGeometry.cs
- Değişiklik: Bina sınırı (2. seçim) referans poligonun dışında ve onu çevreliyorsa iç bahçe sayılır; ofset içe (OffsetInside, alanı küçülen aday), ara dikme normalleri ve Y etiket/ölçü tarafı ters çevrilir. Normal (dış cephe) davranış değişmedi.
- Doğrulama: 2027 derlemesi hatasız (ST4_Plan_ID_Ciz_2027_20261209_001156). NETLOAD/GUNCEL_2027'ye elle yayınlandı (hash/net10 doğrulandı, eski paket NETLOAD/arsiv/GUNCEL_2027_20261209_0015_plan). Gerçek AutoCAD denemesi yapılmadı.
- Açık: Kullanıcı iç bahçe çiziminde denesin. Aynı polyline iki kez seçilirse yön ayırt edilemez (dışa çizer).
