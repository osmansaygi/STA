# AISI S100-16 (R2020) w/S3-22 — birleşim ve eleman dayanımı: CelikPrefabrik denetimi

Kaynaklar (kullanıcının lisanslı yerel kopyaları; PdfPig ile metin çıkarıldı, kritik sayfalar PNG'ye çevrilip görsel olarak teyit edildi):
- **S3** = `C:\Users\BEYKENT\Desktop\AISI-S100-16-2020-wS3-22.pdf` (ana kaynak, 5. baskı, Ek 1+2+3 işlenmiş). Atıflarda "PDF s." fiziksel sayfa, "bs." basılı sayfadır (bs. = PDF s. − 61).
- **R2020** = `C:\Users\BEYKENT\Desktop\AISI-S100-16-2020.pdf` (Ek'siz 2020 baskısı); **S2** = `AISI-S100-16-2020-wS2-20.pdf`. Yalnız değişiklik karşılaştırması için.
- Program: `CelikPrefabrik/Kesit.cs` (`Dayanim`), `CelikPrefabrik/Hesap.cs`, `CelikPrefabrik/Rapor.cs`.
- İncelenen rapor: `reports/Hafif çelik birleşim önerileri.md`. "Rapor #n" = rapordaki **eylem tablosu** satırı; "Öneri n" = rapor gövdesindeki öneri.

S3 önsözü (PDF s. 10, bs. ix) S3'te şu değişiklikleri açıkça listeliyor: J4'te φ/Ω yeniden kalibre edildi ve çift kesmeli bağlantı için J4.3.2 eklendi, J6.3 blok kesme yeniden yazıldı, G2.1 kesme denklemleri değişti, F4'te DSM çarpılma şapka (hat) kesitlere genişletildi, J2 kaynak φ'leri yeniden kalibre edildi ([S3 önsöz, PDF s. 9–10](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). **Program R2020/S2 düzeyinde kodlanmış görünüyor. S3'ün J4, G2 ve J6 değişikliklerini içermiyor.**

---

## S1. J4 vidalı birleşimler: aralık, kenar mesafesi, kesme, çekip çıkarma, baş sıyrılması, bileşik etkiler, φ değerleri

### Takeaway
S3'te sacın sınır durumlarında φ (yatma/ezilme, pull-out, pull-over) **0,55**, vida gövdesinin kesme ve çekmesinde **0,50**. R2020 ve S2'de ise J4'ün tamamı için tek bir **φ = 0,50** vardı. S3 pull-out denklemine de **1,63(αtc)^0,18** çarpanını ekledi. Bu çarpan tc ≈ 1,7 mm'nin altında 1'den küçük. Sonuçta programın "0,50 × 0,85·t·d·Fu" kombinasyonu 1,0 mm'de S3 ile hemen hemen aynı, 0,75–0,9 mm sacda %2–5 güvensiz, 1,1 mm'nin üstünde güvenli tarafta. Daha önemlisi, `VidaCekme` **hiçbir yerde çağrılmıyor**. Ayrıca J4.3.3 vida gövdesi kesmesi, J4.5 bileşik etkiler ve J6.1 uç yırtılması da kontrol edilmiyor.

### Cited Findings
- **J4 kapsamı:** Hükümler 2,03 mm ≤ d ≤ 6,35 mm vidalar için geçerli. Vida dayanımı "Chapter D ile de sınırlıdır". Deneye dayalı değer K2 ile alınabilir ([S3 §J4, PDF s. 171, bs. 110](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Programın vida listesi (4,2 / 4,8 / 5,5 / 6,3 mm, `Kesit.cs:385`) bu aralıkta.
- **J4.1 en küçük aralık 3d, J4.2 kenar ve uç mesafesi 1,5d** ([S3 §J4.1–J4.2, PDF s. 171](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program bunları yalnız çizim notu olarak veriyor ("aralık ≥ 3d", "kenar / uç mesafesi ≥ 1,5d", `CizimUret.Detay.cs:314`; "kanat kenarından ≥ 10 mm", `CizimUret.Detay.cs:281`). 10 mm, No.10 için gereken 1,5d = 7,2 mm'yi ve 1/4" için gereken 9,45 mm'yi sağlıyor. Hesapta bu kurallarla ilgili bir kontrol yok.
- **J4.3.1 tek kesme (yatma ve ezilme):**
  - t2/t1 ≤ 1,0 için Pnv = min[4,2(t2³d)^½Fu2; 2,7t1dFu1; 2,7t2dFu2].
  - t2/t1 ≥ 2,5 için Pnv = min[2,7t1dFu1; 2,7t2dFu2].
  - Ara değerler doğrusal enterpolasyonla bulunuyor.
  - **S3'te Ω = 2,80, φ = 0,55 (LRFD), 0,45 (LSD)** ([S3 §J4.3.1, Denk. J4.3.1-1…5, PDF s. 172, bs. 111](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
  - R2020'de aynı denklemler J4 girişindeki ortak "Ω = 3,00, φ = 0,50, 0,40 (LSD)" ile kullanılıyordu ([R2020 §J4, PDF s. 165](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020.pdf)). S2 metni bu bakımdan R2020 ile aynı ([S2 §J4](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS2-20.pdf)).
  - **Program:** `VidaKesme` (`Kesit.cs:376–382`) üç denklemi ve enterpolasyonu doğru uyguluyor. Yalnız φ = 0,50 (`Kesit.cs:200`), yani S3'e göre %9 ihtiyatlı.
- **J4.3.2 (S3'te yeni) çift kesme:** Yatmanın engellendiği çift bindirmeli bağlantıda her sac için Pnvi = 2,7·ti·d·Fui alınıyor, φ = 0,55 ([S3 §J4.3.2, PDF s. 172](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Commentary'ye göre bu hüküm üç ve daha fazla katlı bağlantıya yol açıyor. Ancak farklı kalınlıklı veya dört ve daha fazla katlı birleşimlerde "screw tilting effects due to eccentricity" (dışmerkezlikten doğan vida yatması) için ek analiz öneriliyor ([S3 Commentary C-J4.3.2, PDF s. ~401–402](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J4.3.3 vida gövdesi kesmesi:** Pnvs üreticiden veya bağımsız laboratuvar deneyinden alınıyor. **Ω = 3,00, φ = 0,50.** K2.1 ile belirlenirse 1,25 ile düzeltiliyor (φ/1,25 ≥ 0,5) ([S3 §J4.3.3, PDF s. 172–173](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). **Program bu kontrolü yapmıyor.** `VidaKesme` yalnız sacın dayanımını veriyor.
- **J4.4 baş ve pul koşulları:** dh veya dw ≥ 7,94 mm olmalı. Pul kalınlığı t1 > 0,686 mm için ≥ 1,27 mm, 15,9 < dw ≤ 19,1 mm için ≥ 1,60 mm ([S3 §J4.4, PDF s. 173](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Programda No.8 için Dw = 8,0 mm var (`Kesit.cs:385`). Sınırı yalnızca karşılıyor.
- **J4.4.1 pull-out (S3'te değişti):** "Pnot = 0.85 tc d Fu2[1.63(αtc)^0.18]". tc mm cinsinden ise α = 0,0394. **Ω = 2,80, φ = 0,55** ([S3 Denk. J4.4.1-1, PDF s. 173, bs. 112 — görselle teyit edildi](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). R2020 ve S2'de denklem çarpansız "Pnot = 0.85 tc d Fu2" idi ([R2020 PDF s. 166](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020.pdf); [S2 §J4.4.1](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS2-20.pdf)). Commentary çarpanın kaynağını Stevens, Sputo ve Bridge (2020) çalışması olarak gösteriyor ([S3 Commentary J4.4.1, PDF s. 403](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J4.4.2 pull-over:**
  - Pnov = 1,5·t1·d′w·Fu1.
  - Bağımsız pulsuz altıgen veya HWH başlı vidada d′w = dh, ancak 19,1 mm'yi aşamaz. Pullu vidada d′w = dh + 2tw + t1 ≤ dw.
  - **φ = 0,55, Ω = 2,90** ([S3 §J4.4.2, Denk. J4.4.2-1, -3, PDF s. 173–175](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
  - S3'te düşük süneklikli (A3.1.3) ve 0,58 mm'den ince sac için 0,90·t1·d′w·Fu1 istisnası eklendi (Denk. J4.4.2-2). Bu ifade R2020 ve S2 metninde yok.
  - **Programın `VidaCekme`'si (`Kesit.cs:384`) 1,5·t1·dw·Fu1 kullanıyor. Bu, S3 ile uyumlu.**
- **Bileşik kesme + pull-over, J4.5.1:**
  - V/Pnv + 0,71·T/Pnov ≤ 1,10φ. Burada Pnv = 2,7·t1·d·Fu1, Pnov = 1,5·t1·dw·Fu1, **φ = 0,65**.
  - Yalnız şu koşullarda geçerli: 0,724 ≤ t1 ≤ 1,13 mm, No.12 veya No.14 vida, dw ≤ 19,1 mm, Fu1 ≤ 483 MPa, t2/t1 ≥ 2,5.
  - **Dışmerkez yüklü ve pull-over kuvvetinin düzgün yayılmadığı bağlantıda Pnov'un %50'si alınır** ([S3 §J4.5.1, Denk. J4.5.1-1b, PDF s. 175–176 — görselle teyit edildi](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **Bileşik kesme + pull-out, J4.5.2:**
  - V/Pnv + T/Pnot ≤ 1,15φ. Burada Pnv = 4,2(t2³d)^½Fu2, Pnot = 0,85·tc·d·Fu2, **φ = 0,60**.
  - Geçerlilik sınırları: 0,754 ≤ t2 ≤ 1,84 mm, No.8–14 vida, Fu2 ≤ 834 MPa, 1,0 ≤ Fu/Fy ≤ 1,62 ([S3 §J4.5.2, PDF s. 176](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **Vida gövdesinde bileşik etki, J4.5.3:** V/Pnvs + T/Pnts ≤ 1,3φ, **φ = 0,50** ([S3 §J4.5.3, PDF s. 176–177](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J6 rupture vidalı bağlantılara uygulanıyor.** Vida ve PAF'ta Rn, J6.1 (kesme kopması) ile J6.2 (çekme kopması) değerlerinin küçüğü. **J6.3 blok kesme vidalarda istenmiyor**, yalnız kaynak ve bulonda isteniyor. **Tablo J6-1'e göre vida ve PAF için φ = 0,50, Ω = 3,00** ([S3 §J6, Tablo J6-1, PDF s. 182, bs. 121](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). J6, en ince parçası ≤ 4,76 mm olan bağlantılar için geçerli.
- **J6.1 uç ve kenar yırtılması:** Pnv = 0,6·Fu·Anv. Her vidanın kenara doğru tek tek yırttığı durumda Anv = 2·n·t·enet. enet, uç ile delik kenarı arasındaki net mesafe. Başlığı kesilmiş (coped) kiriş ucunda Anv = (hwc − nb·dh)·t ([S3 §J6.1, Denk. J6.1-1…3, PDF s. 182–183](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Programda bu kontrol yok.
- **Rapordaki dw ≤ 12,7 mm iddiası:** S100-16'nın üç baskısında da pull-over çapı sınırı **19,1 mm (3/4 in.)**. 12,7 mm değeri S3 metninde bulunmuyor ([S3 §J4.4.2(b), PDF s. 174](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).

### Inferences
- **φ = 0,50 mi 0,55 mi (Rapor #25, #30):** 2020 baskısında ve S2'de 0,50 doğruydu. Güncel S3'te sac sınır durumları için 0,55, vida gövdesi için 0,50. Rapor #30'un "0,55 isteğe bağlı" değerlendirmesi **S3 ile doğrulanıyor**. Yalnız atıfta S100 sürümü yazılmalı: "S100-16(2020) w/S3-22 §J4.3.1, φ = 0,55". Yönetmelik ekinin (0,55 / 0,5) S3 kalibrasyonunu izlediği anlaşılıyor. **Öncelik: düşük** (program güvenli tarafta). Rapordaki atıfla `Rapor.cs:236` ve `Rapor.cs:478`'deki "φ = 0,50" metni sürümle birlikte güncellenmeli.
- **Pull-out (Rapor gövdesi Öneri 25, "programla aynı"):** Bu değerlendirme **düzeltilmeli**. Programdaki formül (`Kesit.cs:384`) S3'ten eski. Hesaplanan oran φPnot(program) / φPnot(S3) = 0,50 / (0,55 × 1,63(0,0394·tc)^0,18):
  - tc = 0,75 mm'de ≈ 1,05, yani program %5 güvensiz.
  - 0,9 mm'de ≈ 1,02.
  - 1,0 mm'de ≈ 1,00.
  - 1,5 mm'de ≈ 0,93 ve 2,0 mm'de ≈ 0,88, yani program güvenli.

  Yönetmeliğin en küçük dikme kalınlığı 0,9 mm ve ray kalınlığı 0,8 mm. Bu yüzden ince ray ve kaplama vidalarında küçük bir güvensizlik var. **Değişiklik:** `VidaCekme` içinde Pnot'a `* 1.63 * Math.Pow(0.0394 * tc, 0.18)` çarpanı eklensin, φ pull-out ve pull-over için 0,55, Pnts için 0,50 alınsın ve tc = min(gömülme derinliği, t2) olsun. **Öncelik: orta.** Fonksiyon şu an kullanılmadığı için önce çağrılması gerekiyor (aşağıya bakınız).
- **`VidaCekme` hiç çağrılmıyor** (`Hesap.cs` ve diğer dosyalarda grep sonucu boş). Bu yüzden rapor gövdesinin "programın çekip-çıkarma formülü zaten güvenli tarafta" ifadesi yanıltıcı, çünkü bu kontrol hesaba hiç girmiyor. Kalkma bağlantıları bu hesaba muhtaç:
  - Öneri 19 / Rapor #13: Ω aşık klipsi.
  - Öneri 22 / Rapor #16: makas–duvar L60 köşebendi.
  - Makas–üst ray bağlantısı.

  Bu bağlantılarda T için J4.4.1, J4.4.2 ve J4.4.3, V+T için J4.5.1, J4.5.2 ve J4.5.3 uygulanmalı. **Köşebent veya klips kaldıraçla çalıştığından J4.5.1'deki "eccentrically loaded … 50 percent of Pnov" hükmü kullanılmalı.** **Öncelik: yüksek.** Bu, raporu **tamamlıyor**.
- **Vida gövdesi kesmesi (J4.3.3) eksik.** Kalın parçalı birleşimlerde sacın ezilme dayanımı vida gövdesinin dayanımını aşabilir. Örneğin hold-down hesabında `VidaKesme(3.0, 2·t, d, 360, Fu)` kullanılıyor (`Hesap.cs:753`). t1 = 3 mm, t2 = 2 × 1,5 mm için Pnv = 2,7·3·4,8·360 ≈ 14 kN, φPnv ≈ 7 kN eder. Bu değer No.10 vidaların tipik gövde kesme dayanımı mertebesinde. **Değişiklik:** Vida tablosuna Pnvs ve Pnts eklensin (üretici veya AISI S904 deneyi), kapasite min(φsac·Pnv; 0,50·Pnvs) alınsın. **Öncelik: yüksek** (hold-down ve kalın kulak levhası birleşimleri). Bu, raporu **tamamlıyor**.
- **İki katlı t2'nin tek sac sayılması:** `Hesap.cs:676` (şerit) ve `Hesap.cs:753` (hold-down) t2 = 2·t dikme alıyor. J4.3.1 iki sac içindir. Yatma denklemi 4,2(t2³d)^½ ve t2/t1 oranı tek parça sac varsayar. Ayrı iki katı tek sac saymak yatma dayanımını abartır. Commentary çok katlı bağlantıda ek analiz istiyor. **Değişiklik:** t2 olarak vida başına uzak tek katın kalınlığı alınsın (ihtiyatlı). Ya da çift kesme geometrisi gerçekten varsa J4.3.2 uygulansın. **Öncelik: orta.**
- **J6.1 uç yırtılması eksik ve belirleyici olabilir.** 1,5d uç mesafesinde enet ≈ 1,5d − d/2 = d olur. Vida başına 0,6·Fu·2·t·d = 1,2·t·d·Fu eder, bu da J4.3.1'deki 2,7·t·d·Fu'nun yarısından az. Ezilmenin belirleyici kalması için uç mesafesi ≈ 2,75d (No.10 için ≈ 13 mm) olmalı. Bu sonuç J6.1 ile J4.3.1'in karşılaştırılmasından çıkarıldı. **Değişiklik:** Örgü, diyagonal ve şerit uçlarında kuvvet yönündeki uç mesafesi girdi olsun, kapasite min(J4.3.1; J6.1 × n) alınsın, ya da çizimde uç mesafesi ≥ 3d yapılsın. **Öncelik: yüksek.** Bu, raporu **tamamlıyor**.
- **Blok kesme (Rapor #22, Whitmore):** S100 J6.3 vidalı bağlantıyı kapsamıyor. Vidalı kulak levhasında S100'e göre yalnız J6.1 ve J6.2 (Us ile net kesit) uygulanır, φ = 0,50. Whitmore genişliği S100'de tanımlı değil. Bu yöntem S240 veya AISC kaynaklı bir mühendislik yaklaşımı olarak raporda belirtilmeli. Bu, Rapor #22'yi **kapsam yönünden düzeltiyor**.
- **dw sınırı:** Raporun "AISI karşılığı dw ≤ 12,7 mm" ifadesi **düzeltilmeli**. S100-16'da sınır d′w ≤ 19,1 mm. 12,7 mm büyük olasılıkla eski (S100-07 dönemi) bir değer ve yönetmelikteki "13 mm" ile örtüşüyor. Bu ikinci kısım bellekten bir çıkarım, yerel kaynakla teyit edilmedi. Türkiye'de yönetmeliğin daha sıkı olan 13 mm değeri uygulanmalı. Programdaki Dw değerleri (8–12,5 mm) her iki sınırın da altında.

### Gaps
- S100-07 veya S100-12'nin dw ≤ 12,7 mm hükmü yerel olarak doğrulanamadı (PDF'ler eldeki dosyalar arasında yok).
- Programın vidaları için Pnvs ve Pnts üretici değerleri bulunmuyor. Bu değerler üretici belgesinden alınmalı, rapor tahmin vermiyor.

---

## S2. J3 bulonlar (ince sacda ezilme, pul), J5 PAF, J6 kopma (shear lag, blok kesme), J2 kaynak

### Takeaway
Programın ray ankrajı ezilme kontrolü (`Hesap.cs:794`) J3.3.1'i kullanıyor, ancak **C = 3 ve mf = 1 sabit kodlanmış**. M12 ankraj ve 1,0 mm rayda d/t = 12 olduğundan C = 2,8 olmalı. Ray altında pul olmadığından (beton yüzü) mf = 0,75 olmalı. Büyük delikte daha da düşük değerler çıkar. Rapor #19'daki "2,7·t·d·Fu" bir vida formülü. Bulonda doğru formül J3.3.1, φ = 0,60. Vidalı ve bulonlu uç bağlantılarında net kesit kopması da J6.2'ye göre **Us** ile ve vida için **φ = 0,50** ile kontrol edilmeli. Program ise D3'ün φ = 0,75 değerini ve Us = 1'i kullanıyor.

### Cited Findings
- **J3.3.1 ezilme (delik deformasyonu dikkate alınmadan):**
  - Pnb = C·mf·d·t·Fu, **Ω = 2,50, φ = 0,60** (LSD 0,50).
  - Tablo J3.3.1-1, standart delikte: d/t < 10 için C = 3,0; 10 ≤ d/t ≤ 22 için C = 4 − 0,1(d/t); d/t > 22 için C = 1,8. Büyük veya kısa oval delikte d/t < 7 için 3,0; 7–18 arası 1 + 14/(d/t); 18'in üstünde 1,8.
  - Tablo J3.3.1-2: başta ve somunda pul varsa mf = 1,00, pulsuz veya tek pullu standart delikte 0,75, büyük delikte 0,70.
  - ([S3 §J3.3.1, PDF s. 169–170, bs. 108–109](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf))
- **J3.3.2 delik deformasyonu dikkate alınırsa:** Pnb = (4,64αt + 1,53)·d·t·Fu, α = 0,0394 (mm), **φ = 0,65**. Sonuç J3.3.1 değerini aşamaz ([S3 §J3.3.2, PDF s. 170](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). t = 1 mm'de bu (0,18 + 1,53) ≈ 1,71·d·t·Fu eder.
- **Delik ölçüleri (Tablo J3-1M):** 12–20 mm bulon için standart delik d + 2 mm. Kolon tabanı ve betona bağlanan sistemlerde daha büyük delik kullanılabilir. Aralık 3d, kenar mesafesi 1,5d ([S3 §J3, J3.1, J3.2, PDF s. 167–169](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J7 diğer malzemelere bağlantı:** Çelik bileşendeki kesme ve ezilme bu Specification'ı aşmamalı. Bağlayıcının çekme ve gömülme dayanımı ürün onayı veya belgelerinden alınır ([S3 §J7.1.2–J7.1.3, PDF s. 185–186](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J7.2 betona PAF:** Ek 1 ile S100'den **çıkarıldı**. Gerekçe, ray–beton bağlantılarında "unconservative designs" (güvensiz tasarım) riskini önlemek ([S3 önsöz, PDF s. 8, bs. vii](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J5 PAF (çelikten çeliğe):** Başla temas eden sac ≤ 1,52 mm, PAF çapı 2,69–5,23 mm, sertlik HRC 49–61, hesapta pul çapı ≤ 15,2 mm alınır ([S3 §J5, PDF s. 177](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program PAF kullanmıyor.
- **J6.2 çekme kopması:**
  - Pnt = Fu·Ae, Ae = Us·Ant, Ant = Ag − nb·dh·t + tΣs′²/(4g + 2dh).
  - Tablo J6.2-1'e göre düz sac (şerit) için Us = 0,9 + 0,1·d/s. Yük tüm kesit elemanlarına doğrudan aktarılırsa Us = 1,0.
  - Bulonlu C kesitte Us = 1 / [1,1 + bf/(bw + 2bf) + x̄/L]. Kaynaklı C kesitte 1 − 0,36·x̄/L ≤ 0,9, en az 0,5.
  - ([S3 §J6.2, Tablo J6.2-1, PDF s. 183–184 — görselle teyit edildi](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf))
- **J6 φ değerleri (Tablo J6-1):** S3'te kaynak 0,60, **bulon 0,75**, **vida ve PAF 0,50**. R2020'de bulon için 0,65 idi, yani S3'te değişti ([S3 PDF s. 182](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf); [R2020 Tablo J6-1, PDF s. 175](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020.pdf)).
- **J6.3 blok kesme:**
  - S3'te Pnr = 0,6·Fy·Aav + Us·Ubs·Fu·Ant, Aav = (Agv + Anv)/2 (Denk. J6.3-1…4).
  - R2020'de "min(0,6FyAgv + UbsFuAnt; 0,6FuAnv + UbsFuAnt)" biçimindeydi.
  - Kapsamı yalnız kaynaklı ve bulonlu bağlantılar.
  - ([S3 PDF s. 184–185](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf); [R2020 §J6.3](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020.pdf))
- **D1:** Çekme elemanı dayanımı "also be limited by the connection strength … Chapter J" (bağlantı dayanımıyla da sınırlı). **D3** (eleman net kesiti) için φt = 0,75, D2 brüt akma için φt = 0,90 ([S3 §D1–D3, PDF s. 101, bs. 40](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J2 kaynak:** S3'te J2'nin φ ve Ω değerleri yeniden kalibre edildi ve J2.5 (arc plug weld) eklendi ([S3 önsöz, PDF s. 10](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program kaynaklı birleşim hesaplamadığı için değerler ayrıntılı incelenmedi.

### Inferences
- **Ray ezilmesi (`Hesap.cs:794`; Rapor #19 ve Öneri 6):** Kod `0.60 * 3.0 * 1.0 * dk * ray.T * Fu` hesaplıyor. Bu ifade yalnız d/t < 10 ve iki tarafta pul varsa doğru.
  - M12 ve t = 1,0 mm'de C = 2,8. Beton tarafında pul yok, yalnız üstte pul var, bu yüzden mf = 0,75 ("With Only One Washer"). Bu durumda φPnb = 0,60·2,8·0,75·d·t·Fu = 1,26·d·t·Fu olur. Program 1,80·d·t·Fu kullanıyor, yani **%43 güvensiz**.
  - Hesaptaki `ray.T` nominal kalınlıkla verilmişse bu fark da ayrıca eklenir.
  - Ankrajda büyük delik kullanılırsa ("larger holes are permitted … connected to concrete") büyük delik sütunundan C ve mf = 0,70 alınmalı.
  - Deprem ötelemesi önemliyse J3.3.2 (φ = 0,65, ≈ 1,71·d·t·Fu) ile J3.3.1'in küçüğü kullanılmalı.
  - **Değişiklik:** C, Tablo J3.3.1-1'den d/t'ye göre, mf Tablo J3.3.1-2'den alınsın, delik tipi girdi olsun. **Öncelik: yüksek.**
  - Rapor #19'daki "2,7·t·d·Fu" **düzeltiliyor**: bu formül vida ezilmesi içindir (J4.3.1). Bulonda J3.3.1 kullanılır. Raporun önerdiği 50×50 kare pul mf'yi 1,0'a yükseltmez, çünkü iki tarafta pul gerekir. Raporun "orta" önceliği S3 ile birlikte **yüksek** olmalı.
- **Uç bağlantıda net kesit kopması (`Kesit.cs:373` `Cekme` ve `Hesap.cs:564` `phiTs`):** Program φ = 0,75 ve Us = 1 kullanıyor.
  - Kuvvetin tamamı vidalarla aktarılan uçlarda J6.2'ye göre φ = 0,50 ve Us < 1 alınmalı. Bu uçlar: makas örgüsü çekmesi (`Hesap.cs:302/310`), X şerit (`phiTs`), kafes lento örgüsü (`Hesap.cs:498`).
  - Şeritte Us = 0,9 + 0,1·d/s. C örgüde yalnız kanatlardan vidalı bağlantı için bulonlu C formülünün (Denk. J6.2-8) vidaya uyarlanması gerekiyor. S100, Tablo J6.2-1'de vidayı ayrıca yazmıyor, bu yüzden bu bir yorum.
  - D3 (φ = 0,75) bağlantı dışındaki delikli kesitler için geçerli kalır, örneğin sürekli başlığın düğümdeki delikleri.
  - **Değişiklik:** Uç bağlantısı için `CekmeBaglanti(A, t, nDelik, d, Us)` = 0,50·Us·Ant·Fu ayrı fonksiyon olsun, sonuç min(D2, D3, J6.2) alınsın. **Öncelik: yüksek** (X şerit ve makas çekme örgüsü).
  - Bu, Rapor #18'i (X lama net kesit) **tamamlıyor ve sertleştiriyor**. Rapor TBDY ve S400'ın Rt·An·Fu koşulunu öneriyordu. Program TBDY koşulunu kafes örgüde zaten uyguluyor (`Hesap.cs:650–653`). Ancak AISI'nin φ = 0,50 ile tasarım kopma kontrolü şeritte ve makas örgüsünde yok.
- **Blok kesme:** S100 vidalı bağlantılarda J6.3'ü istemediği için programda eksik sayılmaz. Bulonlu hold-down ve ankraj levhalarında J6.3 (S3 biçimi) uygulanmalı. **Öncelik: düşük.**

### Gaps
- Tablo J6.2-1'in vidalı C ve U bağlantılarında hangi satırla uygulanacağı S3 metninde açıkça yazmıyor. Commentary'nin ilgili bölümü (PDF s. ~410–411) ayrıntılı okunmadı.
- J2 kaynak φ değerleri bu çalışmada çıkarılmadı (program kapsamı dışında).

---

## S3. G bölümü: gövde buruşması (G5), berkitmeler, kesme (G2), eğilme + buruşma etkileşimi (H3)

### Takeaway
`GovdeBurusma` (`Kesit.cs:365–370`) Tablo G5-2'deki "C kesit, mesnede bağlı, tek başlık, uç/iç" katsayılarını ve φ değerlerini doğru içeriyor. Ancak **hiçbir yerde çağrılmıyor**. Lento mesnedi, makas topuğu ve lentoya gelen makas yükü gibi tekil yükler kontrolsüz. G2 kesme dayanımı S3'te değişti: φv = 0,95'ten **0,90**'a indi ve yeni denklem geldi. Program eski denklemle φv = 0,95 kullanıyor. Eğilme + kesme (H2) ve eğilme + buruşma (H3) etkileşimleri de yok.

### Cited Findings
- **G1:** Tekil yük veya mesnet tepkisi alan elemanlarda G5 veya G6 buruşma kontrolü "shall be checked" (yapılmalı) ([S3 §G1, PDF s. 115, bs. 54](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **G5-1:** Pn = C·t²·Fy·sinθ·(1 − CR√(R/t))(1 + CN√(N/t))(1 − Ch√(h/t)), N ≥ 19 mm.
  - Tek başlıklı uç yüklemesinde konsol uzantısı varsa Pnc = α·Pn kullanılabilir (Denk. G5-2, G5-3). Sınırlar: 0,5 ≤ Lo/h ≤ 1,5, h/t ≤ 154.
  - C kesitte Pn **tek gövde** içindir, toplam dayanım gövde sayısıyla çarpılır.
  - h/t > 200 olan gövdede yük doğrudan gövdeye aktarılmalı.
  - Tek başlık ve iki başlık yükleme 1,5h net mesafeyle, uç ve iç yükleme de uca 1,5h mesafeyle tanımlanıyor.
  - ([S3 §G5, PDF s. 120–121, bs. 59–60](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf))
- **Tablo G5-2 (tek gövdeli C):** Geçerlilik sınırları h/t ≤ 200, N/t ≤ 210, N/h ≤ 2,0, θ = 90°.

  | Mesnet / yükleme | C | CR | CN | Ch | φ (LRFD) | R/t sınırı |
  |---|---|---|---|---|---|---|
  | Bağlı, tek başlık, uç | 4 | 0,14 | 0,35 | 0,02 | 0,85 | ≤ 9 |
  | Bağlı, tek başlık, iç | 13 | 0,23 | 0,14 | 0,01 | 0,90 | ≤ 5 |
  | Bağlı, iki başlık, uç | 7,5 | 0,08 | 0,12 | 0,048 | 0,85 | ≤ 12 |
  | Bağlı, iki başlık, iç | 20 | 0,10 | 0,08 | 0,031 | 0,85 | ≤ 12 |
  | Bağlı değil, tek başlık, uç | 4 | 0,14 | 0,35 | 0,02 | **0,80** | ≤ 5 |
  | Bağlı değil, tek başlık, iç | 13 | 0,23 | 0,14 | 0,01 | 0,90 | — |
  | Bağlı değil, iki başlık, uç | 13 | 0,32 | 0,05 | 0,04 | 0,90 | ≤ 3 |
  | Bağlı değil, iki başlık, iç | 24 | 0,52 | 0,15 | 0,001 | 0,80 | — |

  Bağlı iki başlıklı iç yüklemede mesnet kenarının uca uzaklığı ≥ 2,5h olmalı ([S3 Tablo G5-2, PDF s. 122, bs. 61](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **Tablo G5-1 (sırt sırta iki C, I kesit):** Bağlı tek başlık uçta C = 10, CR = 0,14, CN = 0,28, Ch = 0,001, φ = 0,75. İçte C = 20,5, φ = 0,85 ([S3 PDF s. 121](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **G2 (S3'te değişti):**
  - Uygun kesitlerde **Ωv = 1,67, φv = 0,90** (LSD 0,75).
  - G2.1'e göre λv ≤ 0,587 ise Vn = Vy. Aksi halde Vn = [1 − 0,25(Vcr/Vy)^0,65](Vcr/Vy)^0,65·Vy, Vy = 0,6·h·t·Fy.
  - Vcr, G2.3'e göre kv = 5,34 ile hesaplanıyor.
  - ([S3 §G2, G2.1, G2.3, PDF s. 115–117](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf))
  - R2020'de değerler **Ωv = 1,60, φv = 0,95** idi. Denklemler λv ≤ 0,815 için Vy, 0,815–1,227 arası 0,815√(VcrVy), 1,227'nin üstünde Vcr idi ([R2020 §G2, PDF s. 114](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020.pdf)).
- **G7 mesnet berkitmeleri:** S3'te F5'ten G7'ye taşındı, Denk. G7.2-1 DSM'ye uyarlandı ([S3 önsöz, PDF s. 9–10](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **H2 eğilme + kesme:** Berkitmesiz gövdede (M/Mao)² + (V/Va)² ≤ 1,0 ([S3 Denk. H2-1, PDF s. 130](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **H3 eğilme + buruşma:** Tek gövdeli kesitte 0,91(P/Pn) + (M/Mno) ≤ 1,33φ, **φ = 0,90** ([S3 Denk. H3-1b, PDF s. 131, bs. 70](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J6.1 başlığı kesilmiş kiriş ucu:** Anv = (hwc − nb·dh)·t ([S3 Denk. J6.1-3, PDF s. 183](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Dudak veya başlık kesilmiş topuk ve düğümler için S100'deki tek doğrudan kopma hükmü bu.

### Inferences
- **`Vn` (`Kesit.cs:357–362`) ve `PhiV = 0,95` (`Kesit.cs:200`) S3'e göre eskimiş.** Fark λv'ye bağlı:
  - λv = 0,815'te S3 φVn ≈ 0,79·Vy, program 0,95·Vy veriyor, yani **%20 güvensiz**.
  - λv = 1,227'de ≈ 0,56 ile 0,63 arasında, **%13 güvensiz**.
  - C100×1,0 gibi narin gövdede (h/t ≈ 94, λv ≈ 1,38) fark %1'in altında.

  Kalın ve kısa lento ve markiz konsollarında (`Markiz.cs:142, 150`, `Hesap.cs:490–491`) fark belirgin. **Değişiklik:** G2.1 yeni denklemi ve φv = 0,90 uygulansın. **Öncelik: yüksek** (lento ve markiz), kolay bir değişiklik. Rapor bu konuyu hiç ele almıyor, yani bu bulgu raporu **tamamlıyor**.
- **Gövde buruşması kontrolü fonksiyon olarak var, ama kullanılmıyor.** Çağrılması gereken yerler:
  - (a) Lentonun jack dikmesi üzerine oturması: uç, tek başlık, N = jack genişliği. Kutu lentoda gövde sayısıyla çarpılır.
  - (b) Lentoya gelen makas tepkisi: iç, tek başlık, ayrıca **H3** etkileşimi.
  - (c) Makas topuğunda alt başlığın üst raya oturması.
  - (d) Ω aşığın makas üst başlığına oturması.

  Klips veya köşebentle bağlı değilse "unfastened" satırı kullanılmalı, uçta φ = 0,80 olur. G5 sınırları (h/t ≤ 200, N/t ≤ 210, N/h ≤ 2, R/t) kodda kontrol edilmiyor. Sınır dışında G7 berkitmesi veya deney gerekir. **Öncelik: yüksek.** Rapor #12'yi (topuk) S100 tarafından **doğruluyor ve genişletiyor**. S240'ın "cope" azaltma katsayısı, bu G5 tabanı üzerine uygulanan bir düzeltme.
- **Lento kontrolü** `Oran(adet)` (`Hesap.cs:491`) M ve V'yi ayrı ayrı karşılaştırıyor. Makas tekil yükü altında aynı kesitte M ve V birlikte bulunduğundan **H2-1** etkileşimi gerekiyor. **Öncelik: orta.**
- **Topuk cope (Rapor #12):** S100'de doğrudan "coped web crippling" hükmü yok. G5 berkitmesiz ve tam gövde için geçerli. Kesilmiş topukta S240 §E4.6.2 R katsayısı (rapordaki) ile J6.1-3 kesme kopması birlikte kullanılmalı. Bu, raporu **doğruluyor**. S100 dayanağı: G1 kontrolü zorunlu kılıyor, G5 taban dayanımı veriyor, J6.1 kopmayı kontrol ediyor.

### Gaps
- G6'nın delikli C gövde buruşma azaltması ve G7 mesnet berkitmesi denklemleri ayrıntılı çıkarılmadı. Gerekirse PDF s. 124–125'e bakılmalı.
- Lentonun kutu (dudak dudağa) mı yoksa sırt sırta (I) mı olduğu kodda kesin anlaşılmadı. G5-1 ile G5-2 arasındaki seçim buna bağlı.

---

## S4. Çekme (D), basınç (E), eğilme (F), bileşik (H1.2) ve uç dikmedeki düğüm dışmerkezliği

### Takeaway
Eleman dayanımları (E2, E3 etkin genişlik, E4 çarpılma; F2, F3, F4; φc = 0,85, φb = 0,90; D2 0,90 ve D3 0,75) S3 ile uyumlu. Asıl eksik, **uç dikme**: devrilme basıncı yalnız eksenel (`Hesap.cs:682–684`), düğüm dışmerkezlik momenti ise ayrı ve **güçlü eksenle** (Mnx) kontrol ediliyor (`Hesap.cs:655–659`). H1.2 bu ikisinin aynı kombinasyonda P/Pa + Mx/Max + My/May ≤ 1 olarak birlikte sağlanmasını istiyor. Duvar düzlemindeki dışmerkezlik dikmeyi büyük olasılıkla zayıf ekseninde eğiyor.

### Cited Findings
- **E2:** Pne = Ag·Fn. λc ≤ 1,5 için Fn = 0,658^(λc²)·Fy, aksi halde 0,877/λc²·Fy. **φc = 0,85** ([S3 §E2, PDF s. 102, bs. 41](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program uyumlu (`Kesit.cs:312`).
- **E3:** Yerel burkulma Etkin Genişlik (E3.1) veya DSM (E3.2) ile hesaplanır. **E4:** Çarpılma burkulmasında λd ≤ 0,561 ise Pnd = Py, aksi halde (1 − 0,25(Pcrd/Py)^0,6)(Pcrd/Py)^0,6·Py. φc = 0,85 ([S3 §E3–E4, PDF s. 103–104](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program uyumlu (`Kesit.cs:313–319`).
- **F1:** Mn, F2–F4 değerlerinin en küçüğü. **F3.1:** Mnℓ = Sec·Fn ≤ Snet·Fy. φb = 0,90 ([S3 §F1, F3.1, PDF s. ~107–110](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program `Mnx` (`Kesit.cs:326–344`) F2'nin Fn bölgelerini, F3 etkin kesiti ve F4 çarpılmasını (λd ≤ 0,673 ise My, aksi halde 0,22'li denklem) uyguluyor.
- **S3, DSM çarpılma hükmünü "U-, Hat, panels" (U, şapka ve panel) kesitlere genişletti** ([S3 önsöz, PDF s. 9](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Program şapka kesitte `Fcrd = ∞` döndürüyor (`Kesit.cs:284`) ve `SapkaMn` çarpılmayı hesaba katmıyor (`Kesit.cs:268, 328`).
- **H1.2:** "P/Pa + Mx/Max + My/May ≤ 1.0" (Denk. H1.2-1). P ve M, **C1'e göre** belirlenen gerekli dayanımlar ([S3 §H1.2, PDF s. 130, bs. 69](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **C1:** İkinci mertebe etkileri, kusurlar ve **"all other component and connection deformations"** (diğer tüm bileşen ve bağlantı şekil değiştirmeleri) dikkate alınmalı. C1.2.1.1'e göre B1 = Cm/(1 − αP/Pe1) ≥ 1,0, LRFD'de α = 1,0 ([S3 §C1, C1.2.1.1, PDF s. 89–90](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Programın `DikmeKontrol` ve makas başlığı kontrolü Cm = 1 ile B1 = 1/(1 − P/Pe) kullanıyor (`Hesap.cs:289, 415`). Bu ihtiyatlı ve uyumlu.
- **D1–D3:** φt = 0,90 brüt, 0,75 net. Bağlantı dayanımıyla sınırlı ([S3 PDF s. 101](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Bağlantı ucu için S2 bölümüne bakınız.

### Inferences
- **Uç dikme (Rapor #4, Öneri 4):** Rapor **S100 ile doğrulanıyor**. Şu an `Hesap.cs:684` yalnız "N ≤ 2·φPn" kontrol ediyor. `Hesap.cs:658`'de ise M = H·e/2 ayrıca "≤ φMnx (Lb = kuşak aralığı)" olarak kontrol ediliyor.
  - **Değişiklik (hesap):** Aynı E·D kombinasyonunda C = V·H/b + makas tepkisi kullanılsın. Me, duvar düzlemi eğilmesi olarak **My** (gövdeye paralel eksen) ile alınsın, hold-down ve tek yüzlü lama dışmerkezliği de **My** veya **Mx** olarak eklensin. Sonuç P/(2φPn) + B1·Mx/(φMnx) + B1·My/(φMny) ≤ 1 olarak kontrol edilsin.
  - `Mny` (`Kesit.cs:348`) zaten var. Çift C ise 2 ile çarpılır. Sırt sırta bağlıysa I1.1 ve I1.2 yapma kesit hükümleri gerekir.
  - Me'nin hangi eksende olduğu çizim geometrisinden teyit edilmeli. Bu bir çıkarım: diyagonal ve dikme kanadı duvar düzleminde, kaçıklık da duvar düzleminde olduğundan eğilme zayıf eksende olur.
  - **Öncelik: yüksek.**
- **Kafes örgüsü basınç çubukları** (`Hesap.cs:642–645`) yalnız eksenel kontrol ediliyor. Tek yüzden kanada vidalı C diyagonalde de bağlantı dışmerkezliği var. S100 bunun için ayrı formül vermiyor (açılar dışında, H1.2'deki L/1000 ilavesi). C1(a) ise bağlantı şekil değiştirmelerinin dikkate alınmasını istiyor. **Öncelik: orta.**
- **Şapka (Ω aşık) çarpılması:** S3, F4'ü şapka kesitlere genişletti. Programda bu kontrol yok. Rüzgâr emmesinde aşığın alt (serbest) kanatları basınçta kalıyor (`Hesap.cs:400`). **Öncelik: orta.** Raporun Öneri 19 ve 20'sini **tamamlıyor**.
- **`Mny` yaklaşımı:** Kod kendini "Güvenli yanda yaklaşım" diye tanımlıyor. S100-16'nın F bölümü zayıf eksen için ayrıca F2 yanal burulmalı burkulma tanımlamıyor ve etkin kesit yöntemi uygulanıyor. Bu yaklaşım S3'e açıkça aykırı değil, ancak DSM ile karşılaştırılarak doğrulanmalı. **Öncelik: düşük.**

### Gaps
- Uç dikmenin çift C'sinin sırt sırta mı yoksa ayrı mı olduğu ve aralarındaki vida aralığı kodda belirsiz. I1.2 (S3'te genelleştirildi) koşulları ayrıntılı çıkarılmadı.
- F2.1'in S3 metni sayfa sayfa görselle teyit edilmedi. Programdaki 10/9·Fy(1 − 10Fy/36Fcre) ifadesinin S3'te aynen bulunduğu metin aramasıyla kesinleştirilemedi. Formül S100-16'nın standart biçimi.

---

## S5. S100 birleşim ve sistemlerin deneyle tasarımına izin veriyor mu (Bölüm K)?

### Takeaway
Evet. A1.2.6, hesabın bu hükümlerle yapılamadığı bileşen, bağlantı ve detaylarda üç yol tanıyor: (a) yalnız deney, (b) doğrulayıcı deneyli rasyonel analiz, (c) deneysiz rasyonel analiz. (c) yolunda bağlantılar için φ = 0,55, elemanlar için φ = 0,80 kullanılıyor. Bölüm K, deney sayısı ve istatistik kurallarını ve AISI S9xx deney standartlarını veriyor. Hükmü bulunan bir sınır durumu için rasyonel analiz, hükümdeki φ'yi aşamaz.

### Cited Findings
- **A1.2.6:** Bu yöntemler hesap "cannot be made in accordance with these provisions" olduğunda, yani hükümlerle hesap yapılamadığında uygulanıyor.
  - (a) Deneyle: φ, K2.1.1(a)'ya göre bulunuyor.
  - (b) Rasyonel analiz + doğrulayıcı deney: K2.1.1(b).
  - (c) Rasyonel analiz: elemanlar için Ω = 2,00 ve φ = 0,80, **bağlantılar için Ω = 3,00 ve φ = 0,55**.
  - ([S3 §A1.2.6, PDF s. 62–63, bs. 1–2](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf))
- **A1.2.7:** Hükmü olan bir sınır durumu rasyonel analizle hesaplanırsa φ, o hükmün φ değerini aşamaz. Bu φ, H bölümü etkileşimlerinde kullanılır ([S3 PDF s. 63](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **K1 deney standartları:** S904 (vida çekme ve kesme), **S905 (bağlantı dayanımı ve şekil değiştirmesi)**, **S913 (hold-down)**, S914 (döşeme kirişi bağlayıcıları), S909 (gövde buruşması), **S921 (makas montajı ve bileşenleri)** ([S3 §K1, PDF s. 187–188, bs. 126–127](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **K2 ve K2.1.1:** Deney bağımsız bir laboratuvarda veya üreticinin laboratuvarında yapılır. En az 3 özdeş numune gerekir, her sonuç ortalamadan en çok ±%15 sapabilir. Bu aşılırsa en az 3 ek deney yapılır. (b) yolunda korelasyon katsayısı Cc ≥ 0,80 olmalı ve deneylenen parametre aralığı dışına ekstrapolasyon yapılamaz ([S3 §K2, K2.1.1, PDF s. 188](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **J4 ve J5 içinde deneye dayalı değer:** Belirli uygulama için deneye dayalı değer K2 ile alınabilir. Vida gövdesi dayanımında φ/1,25 ≥ 0,5 kuralı uygulanır ([S3 §J4, J4.3.3, PDF s. 171–173](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- **S2 ile yapılan değişiklik:** S240, S400 gibi sistem standartlarına atıflar S100 ana metninden çıkarıldı ([S3 önsöz, PDF s. 8](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)). Sistem tasarımı ayrı standartlara bırakılmış.

### Inferences
- Rapor #1'deki "zikzak göz, deneye dayalı tasarım" seçeneği S100 tarafından **ilke olarak destekleniyor**. Göz sistemi (kafes duvar) için K2.1.1(a) uygulanabilir: en az 3 özdeş numune, ±%15. Bağlantılar S905, hold-down S913 ile deneylenir. Raporda "deney raporu olmadan seçilemez" uyarısı açıkça yer almalı. Yönetmelik ekinin sürekli tek diyagonal hükmünün S100'ün deney yoluyla aşılıp aşılamayacağı ise **Türk mevzuatının konusu**. S100 A1.2.8, yerel yapı yönetmeliğinin önce geldiğini söylüyor ([S3 §A1.2.8, PDF s. 63](file:///C:/Users/BEYKENT/Desktop/AISI-S100-16-2020-wS3-22.pdf)).
- Program, hükmü olan sınır durumlarında A1.2.6(c)'ye dayanamaz. Örneğin vida kesmesinde φ, J4.3.1'in 0,55'ini aşamaz (A1.2.7). Kodda bu yönde bir aşım yok.

### Gaps
- K2.1.1'deki Tablo K2.1.1-1 istatistik verileri ve β0 değerleri bu çalışmada çıkarılmadı (PDF s. ~189–190).

---

## Özet eşleme tablosu (rapor yazarı için)

| # | Konu | S3 maddesi (PDF s.) | Program (dosya:satır) | Durum | Değişiklik | Öncelik | Rapora etkisi |
|---|---|---|---|---|---|---|---|
| A | Vida sac kesmesi φ | J4.3.1 φ = 0,55 (172) | `Kesit.cs:200, 381` φ = 0,50 | Güvenli, R2020'ye uygun | İsteğe bağlı 0,55, sürüm atfı | Düşük | Rapor #30'u doğruluyor |
| B | Pull-out formülü | J4.4.1 ×1,63(αtc)^0,18, φ = 0,55 (173) | `Kesit.cs:384`, çağrılmıyor | Eski formül | Çarpan eklensin, φ 0,55 | Orta | Öneri 25'teki "aynı" ifadesini düzeltiyor |
| C | Kalkma bağlantılarında T ve V+T | J4.4, J4.5.1–3, dışmerkezde 0,5·Pnov (173–177) | Hiç yok (`VidaCekme` kullanılmıyor) | Eksik | Klips ve köşebent hesabı | Yüksek | Öneri 19 ve 22'yi tamamlıyor |
| D | Vida gövdesi kesme ve çekmesi | J4.3.3, J4.4.3 φ = 0,50 (172–175) | Yok | Eksik | Pnvs ve Pnts girdisi, min() | Yüksek (hold-down) | Yeni |
| E | Çok katlı t2 = 2t | J4.3.1, J4.3.2, C-J4.3.2 (172, ~402) | `Hesap.cs:676, 753` | Tartışmalı | Tek kat t2 veya J4.3.2 | Orta | Yeni |
| F | Uç yırtılması | J6.1 Anv = 2·n·t·enet, φ = 0,50 (182) | Yok, uç mesafesi 1,5d | Eksik, belirleyici olabilir | Kontrol veya e ≥ 3d | Yüksek | Yeni |
| G | Uçta net kesit (vidalı) | J6.2 Us, φ = 0,50 (182–184) | `Kesit.cs:373`, `Hesap.cs:564` φ = 0,75, Us = 1 | Güvensiz | Uç bağlantısı fonksiyonu | Yüksek | Rapor #18'i sertleştiriyor |
| H | Ray ankraj ezilmesi | J3.3.1 C(d/t), mf (169–170) | `Hesap.cs:794` C = 3, mf = 1 | ≈ %40 güvensiz | Tablolardan alınsın | Yüksek | Rapor #19'u düzeltiyor (2,7tdFu → J3) |
| I | Kesme dayanımı | G2.1 yeni denklem, φv = 0,90 (115–117) | `Kesit.cs:200, 357–362` eski denklem, 0,95 | Güvensiz (λv < 1,2'de %13–20) | S3 denklemi | Yüksek | Yeni |
| J | Gövde buruşması | G5, Tablo G5-2 (120–122) | `Kesit.cs:365`, çağrılmıyor | Eksik | Lento, topuk, aşık mesnetleri | Yüksek | Rapor #12'yi doğruluyor ve genişletiyor |
| K | M + V, M + buruşma | H2-1, H3-1 (130–131) | `Hesap.cs:491` ayrı ayrı | Eksik | Etkileşim | Orta | Yeni |
| L | Uç dikme N + M | H1.2-1, C1 (130, 89) | `Hesap.cs:658` (Mnx), `684` (yalnız N) | Eksik | P/Pa + Mx/Max + My/May | Yüksek | Rapor #4'ü doğruluyor |
| M | Şapka çarpılması | F4 (S3 genişletmesi) | `Kesit.cs:284` ∞ | Eksik | DSM çarpılma | Orta | Öneri 19 ve 20'yi tamamlıyor |
| N | Kulak levhası blok kesme ve Whitmore | J6.3 vidaya uygulanmaz, J6.1 ve J6.2 uygulanır (182) | — | — | Whitmore S100 dışı, kaynak belirtilsin | Düşük | Rapor #22'nin kapsamını düzeltiyor |
| O | Deneye dayalı tasarım | A1.2.6, K2.1.1, S905, S913, S921 (62–63, 187–188) | — | — | Rapor uyarısı | Orta | Rapor #1'i destekliyor |
| P | dw sınırı | J4.4.2(b) ≤ 19,1 mm (174) | Dw ≤ 12,5 mm | Uyumlu | Yönetmelikteki 13 mm uygulanmalı | Düşük | Raporun "12,7 mm" ifadesini düzeltiyor |
