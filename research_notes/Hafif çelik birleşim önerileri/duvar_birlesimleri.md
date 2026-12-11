# Hafif çelik (CFS/LGS) duvar karkası birleşim detayları — program karşılaştırma notları

Kapsam: tek katlı, az katlı konut/hafif ticari. Ana birincil kaynak **AISI S230-15** (Prescriptive Method for One- and Two-Family Dwellings). PDF'in tam metni çizimler dahil sayfa sayfa okundu: [AISI S230-15 PDF (buildusingsteel.org)](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf). Detay çizimleri için [CFSEI/SFA Low-Rise Residential Construction Details](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf) ve [FRAMECAD FC-W3 Load Bearing Wall Panel Assembly](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Wall%20details%20files/fc-w3-wall-framing-details---load-bearing-wall-panel-assembly.pdf?hsLang=en) kullanıldı. Birim çevirileri: No.8 ≈ 4,2 mm, No.10 ≈ 4,8 mm; 33 mil = 0,84 mm, 43 mil = 1,09 mm, 54 mil = 1,37 mm; 12" = 305 mm, 24" = 610 mm.

Programın mevcut durumu (görevden): dikme–ray (stud–track) bağlantısında başlık (flanş) başına 1 adet No.10 vida; kenar dikmeleri (king/jack) 300 mm aralıkla çift vida; geniş açıklıklarda kutu lento (2C) ve kafes lento; lento–jack bağlantısı L50x50x1.5; yatay kuşak sıraları; panel–panel ek yeri komşu dikmelerde 300 mm aralıkla vida; iç taşıyıcı olmayan duvarlarda düşey oluklu üst ray; dış duvarda C140, iç duvarda C80; t 1,0–3,0 mm; aralık 600 mm.

---

## 1. Dikme–ray bağlantısı (vida sayısı, oturma, boşluk, gövde ezilmesi, gövde berkitmesi)

### Takeaway
S230'un kuralı **her dikme ucunda 2 adet No.8 vida, başlık başına bir adet** şeklinde. Programdaki "başlık başına 1 adet No.10" kuralı bu şartı karşılıyor, hatta daha büyük vida kullanıyor. Kodun dikkat çektiği asıl konular şunlar: dikmenin raya sıkı oturması (taşıyıcı dikmede yaklaşık ≤3 mm boşluk), ray kalınlığının dikme kalınlığından az olmaması ve aynı hizada (in-line) çerçeveleme. Gövde berkitmesi (bearing/web stiffener) S230'da kirişler için tanımlanıyor; duvar dikmesinde ayrıca istenmiyor.

### Cited Findings
- S230 Tablo E3-18, Wall Fastening Schedule: "Stud to top or bottom track" için **2 No. 8 screws**, "Each end of stud, one per flange". Yarım inç alçıpan levha No.6 vidayla 12" (305 mm) aralıkla bağlanıyor. — [AISI S230-15, s.88](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 Şekil E2-1 ve E2-2'de dikme alt raya "NO. 8 SCREW THROUGH EACH FLANGE" ile bağlanıyor. Alternatif temel bağlantısında ankraj, dikme eksenine en fazla 3" (76 mm) uzaklıkta olmalı (E3). — [AISI S230-15, s.36 ve s.48](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 E3'e göre üst ve alt raylar en az dikmeyle aynı kalınlıkta olmalı ("Top and bottom tracks shall have the same minimum thickness as the wall studs"). — [AISI S230-15, s.36](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 B1'e göre vida boyutları en az değerlerdir. Daha büyük vida ya da daha kalın sac kullanılırsa No.8 vida sayısı Tablo B1-1'deki katsayıyla azaltılabilir. No.10 için katsayı 33 mil sacda 0,93, 43 mil sacda 0,62; No.12 için 0,86 ve 0,56. Sonuç yukarı yuvarlanır. — [AISI S230-15, s.13–14](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 B2'deki bearing stiffener kuralları: C-profil berkitme en az 33 mil; ray berkitme en az 43 mil; klips köşebent berkitme en az 2"x2" (51x51 mm). Berkitme boyu en az **eleman yüksekliği − 3/8" (9,5 mm)**, gövdeye 3 ya da 4 adet No.8 vidayla bağlanıyor (Şekil B2-1). 54 mil'i aşan köşebentte No.10 kullanılıyor. Bu kurallar kiriş (joist) mesnetleri için yazılmış. — [AISI S230-15, s.13–14](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Klips köşebent en az 2"x2"x33 mil (51x51x0,84 mm) olmalı ve bağlanan elemanla en az 1" (25,4 mm) bindirmeli (S230 B3). — [AISI S230-15, s.13](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Oturma toleransı: AISI GP-2001 C3.4.4'e göre taşıyıcı dikmelerin uçları gönyesinde kesilmeli ve raya "seated tight" oturmalı. Bu, en fazla **1/8" (3,2 mm)** boşluk demek. Taşıyıcı olmayan duvarda dikme ucu ile ray gövdesi arasındaki boşluk en fazla 1/4" (6,4 mm). Bu bilgi ikincil kaynaktan (makale) alındı. — [Walls & Ceilings, "Cracking the Code: Attaching Steel Studs"](https://wconline.com/articles/85509-cracking-the-code-attaching-steel-studs)
- Uygulamada ray büküm yarıçapı yüzünden yaklaşık 1/16" (1,6 mm) boşluk kaçınılmaz görülüyor. Vidaların rayın düzleşmesini engellediği savunuluyor. Bu, anekdot niteliğinde bir mühendis tartışması. — [Eng-Tips forumu](https://www.eng-tips.com/threads/tiny-gap-between-steel-stud-and-track.584874/post-9267363)
- Waterloo Üniversitesi'nde 94 jamb dikme–ray birleşimi deneyi yapıldı. İki sınır durum belirlendi: dikmede gövde ezilmesi ve rayda delinme (punch-through). Vida konumunun etkisi (iki başlık ya da tek başlık) incelendi. Gövde ezilmesi ifadesi AISI S100 tabanlı, katsayıları yeniden kalibre edilmiş. — [Waterloo tezi](https://dspacemainprd01.lib.uwaterloo.ca/server/api/core/bitstreams/e74bd34e-b205-429e-83cb-c9743a837251/content)
- İn-line çerçeveleme: CFSEI Detay G8'de yatay elemanın ekseni ile dikme ekseni arasındaki sapma "PER DESIGN". S230 B2, AISI S240 B1.2.3'ün hizalama şartına atıf yapıyor. — [CFSEI Low-Rise Details, s.5](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf); [AISI S230-15, s.13](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- FRAMECAD FC-W3 notu: "Unless noted otherwise, use 1x10g screws for all connections". Dikme ucu raya oturacak şekilde "swaged" (ezilerek daraltılmış), ray dudakları dikmeyi alacak şekilde kesilmiş. — [FRAMECAD FC-W3](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Wall%20details%20files/fc-w3-wall-framing-details---load-bearing-wall-panel-assembly.pdf?hsLang=en)
- FRAMECAD'e göre vida boyu, bağlantının ötesinde en az 3 diş çıkacak kadar olmalı. — [FRAMECAD fastener blog](https://framecad.com/blog/top-4-reasons-to-choose-quality-fasteners-in-cold-formed-steel-cfs-construction)

### Inferences (program için öneriler)
- **[Düşük]** Başlık başına 1 adet No.10 kuralı S230'u karşılıyor, değiştirmeye gerek yok. Rüzgâr emme veya kalkma (uplift) hesabında dikme–ray bağlantısı belirleyici olursa (örneğin hafif çatı ve yüksek rüzgâr), vida sayısını hesaptan türeten bir kontrol eklenebilir.
- **[Orta]** Programda ray kalınlığı en az dikme kalınlığı olacak şekilde zorlanmalı. Örneğin 2,0 mm dikmeye 1,0 mm ray seçilmesi engellenmeli.
- **[Orta]** Taşıyıcı dış duvarda dikme kesim boyu için "ray gövdesine sıkı oturma, boşluk ≤3 mm" notu imalat listesine ya da pafta notuna eklenebilir. Taşıyıcı olmayan duvarda bu sınır ≤6 mm.
- **[Orta]** Çatı makası veya kiriş dikme eksenine denk gelmiyorsa (in-line değilse) üst ray eğilmeye çalışır. Program in-line sapmasını kontrol edip, sapma varsa ray takviyesi ya da yük dağıtıcı (load distribution member) önermeli.
- **[Düşük]** 3,0 mm gibi kalın dikmelerde vida tutmasını sağlamak için vida delme kapasitesi (drill point) ve boyu belirtilmeli.

### Gaps
- AISI S240-20'nin dikme–ray boşluğu ve dikmede gövde ezilmesi (web crippling) maddelerinin tam metnine ulaşılamadı. Standart telifli; ücretsiz PDF bulunamadı.
- Duvar dikmesinde gövde berkitmesinin hangi tekil yük seviyesinde zorunlu olduğuna dair S240 veya S100 eşiği doğrulanamadı.

---

## 2. Lento tipleri (kutu, sırt sırta, L-lento) ve jack/king bağlantıları

### Takeaway
S230 üç lento tipi tanımlıyor ve her birinin bağlantı kuralı farklı:
- **Kutu (box) lento:** iki C profil başlık başına 1 vidayla bağlanıyor, vidalar 24" (610 mm) aralıklı.
- **Sırt sırta (back-to-back) lento:** king dikmeye en az **2"x2" (51x51) klips köşebentle** bağlanıyor. Köşebent kalınlığı en az dikme kalınlığı, boyu lento yüksekliği − 13 mm olmalı.
- **L-lento:** üst raya 12" (305 mm) aralıkla No.8 vidayla bağlanıyor.

Lento–king vida sayısı açıklık ve rüzgâra göre Tablo E7-13'ten alınıyor; en az 4 No.8. Jack ve king dikme sayısı açıklığa göre Tablo E7-71'den alınıyor. Taşıyıcı olmayan duvarlarda lento hiç gerekmiyor.

### Cited Findings
- **Kutu lento (E7.1, Şekil E7-1):** İki eşit C profil kutu biçiminde birleşiyor. Üst ve alt raylar "2 No.8 screws @ 24" o.c., one per flange". Lento, king dikmeye Tablo E7-13'e göre bağlanıyor. Toplam vidaların yarısı lentoya, yarısı king dikmeye, bir C ya da ray parçası üzerinden atılıyor. Bu parça "header depth minus 1/2 inch (13 mm)" boyunda ve en az dikme kalınlığında. Jack ve king dikmeler yapısal kaplama üzerinden No.8 vidayla 12" (305 mm) aralıkla birbirine bağlanıyor. — [AISI S230-15, s.37–38 ve s.53](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **Sırt sırta lento (E7.2, Şekil E7-2):** "2-No.8 screws at 24" on center (2 screws through top flanges and 2 screws through bottom flanges)". King dikmeye bağlantı "minimum 2 x 2 inch (51 x 51 mm) clip angle". Köşebent "shall extend the depth of the header minus 1/2 inch (13 mm) and shall have a minimum thickness not less than the wall studs". Vidaların yarısı lentoya, yarısı king dikmeye. — [AISI S230-15, s.38 ve s.53](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **Tablo E7-13, lento–king dikme vida sayısı (No.8):** En düşük rüzgâr sınıfında (115 mph Exposure B / SDC A–C) bütün açıklıklarda (≤16 ft) **4 adet**. 130 mph Exposure B'de: <4 ft için 4, 4–8 ft için 4, 8–12 ft için 6, 12–16 ft için 8. 130 mph Exposure C'de: 6 / 8 / 10 / 12. Tablo notlarına göre 6:12 ve üzeri çatı eğiminde sayı yarıya indirilebilir, ancak en az 4 kalmalı. Vidaların yerine dayanımı "vida sayısı × 164 lb (729 N)" değerini aşan bir kalkma bağlantı elemanı kullanılabilir. — [AISI S230-15, s.101](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **L-lento (E7.3, Şekil E7-5 ve E7-6):** Soğuk şekillendirilmiş köşebentin kısa kolu üst rayın üstüne biniyor, uzun kolu açıklığın üstünde duvar yüzü boyunca aşağı iniyor. Kurallar:
  - Üst raya "No. 8 screws spaced at 12 inches (305 mm)" ile bağlanıyor.
  - Uzun kol her cripple dikmeye ve uçlarda en az bir king dikmeye, üstte ve altta birer No.8 vidayla bağlanıyor.
  - Yatay kol en az 1-1/2" (38 mm).
  - Her uçta en az 1 taşıyıcı dikmenin üstüne biniyor.
  - Üst vida köşebentin üst kenarından en fazla 1" (25 mm) mesafede.
  - Cripple dikmeler yük noktalarında ve en fazla 24" (610 mm) aralıkla konuyor.

  Çift L-lentoda köşebentler duvarın iki yüzünde, tek L-lentoda tek yüzde. — [AISI S230-15, s.38–39 ve s.55](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **Tek L-lento sınırı (E7.3.2):** Bir kat, çatı ve tavan taşıyan tek L-lento yalnızca ≤115 mph Exposure C rüzgârda kullanılabiliyor. — [AISI S230-15, s.39](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **Açıklık karşılaştırması** (yalnız çatı ve tavan taşıyan, 20 psf zemin karı, 24 ft = 7,3 m bina genişliği):

  | Lento | Açıklık |
  |---|---|
  | Kutu 2-350S162-43 | 4'-2" (1,27 m) |
  | Kutu 2-550S162-43 | 6'-0" (1,83 m) |
  | Kutu 2-550S162-54 | 8'-9" (2,67 m) |
  | Kutu 2-800S162-54 | 10'-10" (3,30 m) |
  | Çift L 2-600L150-43 | 5'-1" (1,55 m) |
  | Çift L 2-600L150-54 | 7'-0" (2,13 m) |
  | Çift L 2-800L150-54 | 8'-11" (2,72 m) |

  Kutu lento değerleri Tablo E7-1'den, L-lento değerleri Tablo E7-14'ten. Sehim sınırları L/360 hareketli, L/240 toplam yük. — [AISI S230-15, s.89 ve s.102](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- **Tablo E7-71, açıklığın her ucunda gereken jack/king dikme sayısı** (dikme aralığı 24" ≈ 600 mm):

  | Açıklık | Jack | King |
  |---|---|---|
  | ≤3'-6" (1,07 m) | 1 | 1 |
  | 3'-6"–8'-0" (1,07–2,44 m) | 1 | 2 |
  | 8'-0"–12'-0" (2,44–3,66 m) | 2 | 2 |
  | 12'-0"–16'-0" (3,66–4,88 m) | 2 | 3 |
  | 16'-0"–18'-0" (4,88–5,49 m) | 3 | 3 |

  — [AISI S230-15, s.133](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- E7.4: Jack, king ve cripple dikmeler komşu duvar dikmeleriyle aynı boyut ve kalınlıkta olmalı. Jack ve king dikmeler yapısal kaplama ile birbirine bağlanıyor (Şekil E7-1/E7-2: No.8 vida, kaplama üzerinden, 12" aralıkla). — [AISI S230-15, s.39](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- FRAMECAD'de çoklu dikmeler (back-to-back stud) **en fazla 6" (150 mm) aralıkla, gövdenin iki yüzünde şaşırtmalı** vidalanıyor. Lento ("webbed header", kafes lento) jamb dikmeye ray dudakları kesilip dikme ucu swage edilerek bağlanıyor. — [FRAMECAD FC-W3](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Wall%20details%20files/fc-w3-wall-framing-details---load-bearing-wall-panel-assembly.pdf?hsLang=en)
- E7: "Headers shall not be required for openings in non-structural walls". — [AISI S230-15, s.37](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Kapı ve pencere üst/alt rayı (head/sill track) için açıklık sınırları Tablo E7-72'de. 115 mph Exposure B'de: 550T125-43 için 9'-1" (2,77 m), 350T125-33 için 5'-9" (1,75 m). Yüksekliği 4 ft'tan küçük ve hem üst hem alt rayı olan açıklıkta bu değerler ×1,75, yüksekliği ≤6 ft olanda ×1,5 alınabiliyor. Sehim sınırı L/240. — [AISI S230-15, s.39 ve s.133](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Simpson ve ClarkDietrich lento–jamb klipsleri yük tablosu ve harfli vida desenleriyle (3A, 5B vb.) seçiliyor. ClarkDietrich'in lento-cripple klipsi lento rayını ortadan kaldırıyor ve en az #10 vidayla bağlanıyor. — [Simpson RCA](https://cdn.shopify.com/s/files/1/0398/5188/4705/files/RCA_Rigid_Connector_Angle.pdf); [Simpson SSC](https://cdn.shopify.com/s/files/1/0398/5188/4705/files/SSC_Steel-Stud_Connector.pdf); [ClarkDietrich Header/Cripple Clip](https://nginx.pr-196.clark-dietrich-drupal.lagoon-prd.acromedia.com/sites/default/files/media/documents/CD_ClipExpressCatalog-HeaderCrippleStudClip.pdf)

### Inferences (program için öneriler)
- **[Yüksek]** L50x50x1.5 köşebent: S230 klips köşebentin kalınlığının **en az dikme kalınlığı** olmasını istiyor. Programda dikme t 1,0–3,0 mm aralığında olduğuna göre köşebent kalınlığı sabit 1,5 mm kalmamalı, `max(1,5; t_dikme)` olmalı. Köşebent boyu = lento yüksekliği − 13 mm olmalı. Vida sayısı lento açıklığı ve rüzgârdan türetilmeli, en az 4 adet olmalı ve yarısı lentoya, yarısı dikmeye atılmalı.
- **[Yüksek]** Jack/king sayısı açıklığa göre otomatik seçilmeli (Tablo E7-71). Program şu an her uçta 1 jack + 1 king kullanıyorsa, 1,07 m'yi aşan açıklıklarda 2 king, 2,44 m'yi aşan açıklıklarda 2 jack + 2 king gerekir.
- **[Orta]** King/jack çift vida aralığı 300 mm, S230'un kaplama üzerinden 305 mm vidalama kuralıyla uyumlu. FRAMECAD'in bitişik dikme pratiği ise ≤150 mm, şaşırtmalı. Yapısal kaplama yoksa (yalnız alçıpan ve sıva) çoklu dikmeyi tek kolon gibi çalıştırmak için 150–200 mm şaşırtmalı vidalama önerilebilir.
- **[Orta, ekonomi]** Tek katlı yapıda ve kısa açıklıklarda (≤1,5–2,1 m) L-lento en az parçalı çözüm. Gerekenler: 1 ya da 2 köşebent, üst raya 305 mm aralıkla vida, cripple dikmeler. Ayrı lento kutusu, klips ve lento rayı gerekmiyor. Kutu lento 2,7–3,3 m'ye kadar uygun. Kafes lento daha geniş açıklıklar için. Program L-lento seçeneği eklerse küçük pencerelerde malzeme ve işçilik azalır. Tek L-lentonun düşük rüzgâr sınırı (≤115 mph Exposure C ≈ 51 m/s) var; Türkiye için hesapla kontrol edilmeli.
- **[Orta, ekonomi]** İç taşıyıcı olmayan duvarlarda lento yerine tek ray yeterli. Rayın ucu bükülüp jamb dikmeye bağlanıyor (CFSEI NL2, bkz. §6). Program iç duvarlarda 2C lento üretiyorsa bu gereksiz.
- **[Orta]** Pencere alt ve üst rayı (sill/head track) açıklık sınırı rüzgâr yüküne göre kontrol edilmeli. Örneğin ~140 mm × 1,09 mm ray için 115 mph'de ~2,77 m. Sınır aşılırsa sill altına C profil ya da kutu konmalı.

### Gaps
- AISI S240'ın lento tasarım hükümleri (madde numaraları, L-lento tasarım denklemleri) ve S100 bağlantı denklemleri doğrudan okunamadı.
- Kafes (truss) lento bağlantıları için kod hükmü bulunamadı. FRAMECAD yalnızca şematik detay veriyor.
- Türkiye rüzgâr ve kar değerleri ile S230 tablo eşleştirmesi bu çalışmada yapılmadı.

---

## 3. Köşe ve T birleşimleri

### Takeaway
S230 dış duvar köşesinde **2 dikme kullanıyor ve iki dikmeyi 24" (610 mm) aralıkla 2 adet No.8 vidayla** birbirine bağlıyor. Raylar köşede bindiriliyor: bindirilen rayın başlığı kesiliyor ve bindirmeye **4 adet No.8 vida** atılıyor. CFSEI'de 3 dikmeli kutu köşe ("screws as required") ve taşıyıcı olmayan T birleşimi için "slammer stud" detayı var.

### Cited Findings
- S230 Şekil E6-1, Corner Framing Detail: "4-NO. 8 SCREWS AT LAPPED TRACK", "CLIP TRACK FLANGE AT LAP JOINT", "2 NO. 8 SCREWS @ 24" O.C. CONNECTING CORNER STUDS". İç alçıpan levha No.6 vidayla bağlanıyor. Planda iki seçenek gösteriliyor: iki dikme açık yüzleri dışa bakacak şekilde, ya da alternatif yerleşim. E6'ya göre başka onaylı köşe detayları da kullanılabilir. — [AISI S230-15, s.37 ve s.52](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- CFSEI Detay W29: köşede iki dikme bir rayla kapatılıp kutu oluşturuluyor, üçüncü dikme dik duvara ait. Hem dış kaplama hem iç alçıpan için vida yüzeyi sağlanıyor. Vidalar "screws as required". — [CFSEI Low-Rise Details, s.70](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)
- CFSEI Şekil NL3: taşıyıcı olmayan köşe, rayların bindirilmesi ve başlığın kesilmesiyle ("clip track flange at lap joint") yapılıyor. Şekil NL4: T birleşiminde ana duvar dikmesine ek bir "slammer stud" konuyor ve dik duvarın uç rayı buna bağlanıyor. — [CFSEI Low-Rise Details, s.73](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)
- Dış duvar köşe dikmeleri kalkma (hold-down) ve çaprazlı duvar uç dikmesi olarak da çalışıyor (S230 Şekil E8-2 Corner Stud Hold-Down Detail; CFSEI W27: "multiple studs @ ends as required", hold-down braketi). — [AISI S230-15, şekil listesi](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf); [CFSEI Low-Rise Details, s.68](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)
- S230 E2: ankraj bulonları köşelere ve alt ray uçlarına en fazla 12" (305 mm) mesafede olmalı. Betona gömülme en az 7" (178 mm). — [AISI S230-15, s.36](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)

### Inferences (program için öneriler)
- **[Yüksek]** Köşe ve T birleşimlerinde **üst rayların bindirilmesi ya da birbirine bağlanması** programda açıkça çizilmeli ve vidalanmalı. S230'da bu bindirme için 4 adet No.8 vida var. Panel bazlı üretimde iki panelin üst rayları ayrıysa, köşede rayları birleştiren bir bindirme ya da üst bağlayıcı ray (cap track) veya düz lama eklenmeli. Aksi halde diyafram yükü ve duvar üstü süreklilik kopar.
- **[Orta]** Köşe dikmeleri arasındaki vida aralığı S230'da 610 mm. Programın 300 mm'si daha sık ve güvenli tarafta; azaltılmasına gerek yok.
- **[Orta]** İç kaplamaya vida yüzeyi bırakmak için 3 dikmeli (kutu) köşe ya da S230 alternatif plan detayı seçeneği eklenebilir. T birleşiminde ana duvarda dik duvar eksenine bir ek dikme (slammer/backing stud) konmalı.
- **[Düşük]** Ankrajın köşeye ve ray ucuna ≤305 mm mesafede olması kontrol edilebilir (temel bağlantısı kapsamında).

### Gaps
- S230'da T birleşimi (taşıyıcı duvar kesişimi) için ayrı bir vida sayısı verilmiyor. NASH ve SCI P402'deki köşe/T detaylarına erişilemedi.

---

## 4. Kuşak (bridging/blocking) gereksinimleri

### Takeaway
S230 taşıyıcı dikmelerin başlıklarının yanal olarak tutulmasını şart koşuyor. Bunun için üç yol var:
1. İki yüzde kaplama ya da alçıpan.
2. **İki yüzde en az 38x0,84 mm yatay lama.** Lama 2,44 m duvarda orta yükseklikte, 2,74–3,05 m duvarda üçte bir noktalarında konuyor. Her dikme başlığına 1 adet No.8 vidayla bağlanıyor. Lama uçlarında ve **en fazla 3,66 m aralıkla** blokaj konuyor; lama blokaja 2 adet No.8 vidayla bağlanıyor.
3. Bir yüzde kaplama, diğer yüzde lama.

### Cited Findings
- S230 E4, yöntem 2: "Horizontal steel straps ... on both sides at mid-height for 8-foot (2.44 m) walls, and at one-third points for 9- and 10-foot (2.74 and 3.05 m) walls ... at least 1-1/2 inches in width and 33 mils in thickness (38 x 0.84 mm) ... attached to the flanges of studs with one No. 8 screw. In-line blocking shall be installed between studs at the termination of all straps and at 12-foot (3.66 m) intervals along the strap. Straps shall be fastened to the blocking with two No. 8 screws." — [AISI S230-15, s.37](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 Şekil E4-2/E4-3: blokaj ray ya da dikme parçasından yapılıyor; ucu bükülerek ya da başlığı kesilerek dikmeye bağlanıyor ("bend section or clip flange to form vertical"). — [AISI S230-15, s.51](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 E4, yöntem 1: kaplamayla tutmada vida başı çapı en az 0,29" (8 mm) olmalı (bugle, flat-head vb.). Kaplama vida aralığı Tablo E3-19'a göre: 115 mph'de 610 mm dikme aralığı için kenarda 6", alanda 12"; köşe bölgesi (köşeden 4 ft içi) Exposure C'de 6/6. — [AISI S230-15, s.37 ve s.88](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Lama ile blokaj yönteminde lama gergin takılmalı, aksi halde burkulmayı tutmaz. Blokaj aralığı mühendis hesabıyla belirlenir; tipik uygulama ilk ve son göz ile 8–12 ft (2,4–3,7 m) aralık. Bağlayıcı kuvvetler birikir, bu yüzden periyodik ankraj gerekir (strongback ya da çapraz lama). — [Simpson SE blog / bracing](https://seblog.strongtie.com/tag/strong-wall-bracing/); [Steel Network, bridging design](https://steelnetwork.com/wp-content/uploads/2021/10/design-of-cold-formed-steel-bridging-and-bridging-anchorage.pdf)
- CFSEI'de üç ayrı detay var: W17 (cold-rolled channel ile, yani dikme delikleri içinden U profil), W19 (lama ile kaplama) ve W20 (lama ile blokaj). Çizim değerleri metin katmanında okunamadı. — [CFSEI Low-Rise Details, dizin s.58–61](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)
- AISI S240'ta duvar dikmesi tutma hükümleri B1.2.2.1'de (tümü çelik ya da kaplamayla tutulan tasarım). — [CFSEI FAQ](https://cfsei.memberclicks.net/faq-of-the-month)
- FRAMECAD'de kuşak (nog) dikmeye "web of nog notched to allow stud to pass", "lips of nog notched out to receive stud" biçiminde, tek 10g vidayla bağlanıyor. — [FRAMECAD FC-W3](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Wall%20details%20files/fc-w3-wall-framing-details---load-bearing-wall-panel-assembly.pdf?hsLang=en)

### Inferences (program için öneriler)
- **[Orta]** Kuşak sırası sayısı duvar yüksekliğinden türetilmeli: ≤2,44 m duvarda 1 sıra (orta), 2,44–3,05 m duvarda 2 sıra (üçte bir noktaları). Programın mevcut sıra mantığı bununla karşılaştırılmalı.
- **[Orta]** Kuşak lama ise: iki yüzde lama, her dikme başlığına 1 vida, lama uçlarında ve en fazla 3,66 m aralıkla blokaj, blokaja 2 vida. Kuşak C ya da U profil ise (FRAMECAD nog tipi), her dikmede gövde ya da başlık vidası ve uçta duvar ucuna ya da köşeye ankraj sağlanmalı.
- **[Düşük]** Dış yüzde OSB veya çimentolu levha gibi yapısal kaplama olan duvarlarda S230 yöntem 1 veya 3 ile lama azaltılabilir. Ekonomi seçeneği olarak sunulabilir.

### Gaps
- U-kanalın (cold-rolled channel) dikme delikleri içinden geçirildiği detayın klips ve vida sayısı (CFSEI W17, ClarkDietrich BridgeClip vb.) okunamadı.
- NASH'ın nogging aralığı bulunamadı.

---

## 5. Sehim (deflection/slip) rayı ve ray ekleri

### Takeaway
ClarkDietrich MaxTrak'ta oluk boyu 1-1/2" (38 mm), toplam hareket ±3/4" (±19 mm). Vida **oluk ortasına** atılıyor, dikme ucu ile ray gövdesi arasında hareket payı bırakılıyor. S230 üst ray ekinde ray içine dikme parçası konuyor; parça her iki yanda en az 6" (152 mm) uzanıyor ve **her iki yana 4'er No.8 vida** atılıyor.

### Cited Findings
- MaxTrak (2-1/2" kollu) için 1-1/2" oluk, toplam 1-1/2" düşey hareket (±3/4"). 3" kollu yapısal tipte 2" oluk ve 2" hareket. Yapısal sayfada oluk ölçüsü 0,22"x1-1/2", oluklar 1" aralıklı. — [ClarkDietrich, deflection performance](https://clarkdietrich.com/node/420); [MaxTrak 3in Leg STR submittal](https://www.itools.clarkdietrich.com/submittalpro/dyn_pdf/%7b%22pdf_type%22:%22individual_product%22,%22project_product_code%22:%22product%7cdeflection_track_structural~product_code%7cMaxTrak-3inLeg-STR%22%7d/CD_MaxTrak-3inLeg-STR.pdf)
- Vida oluk ortasındaki kılavuz çizgiye atılıyor ("guideline at center of vertical slots"). Taşıyıcı olmayan tipte, vida oluk ortasındayken dikme ucu ile ray gövdesi iç yüzü arasında 1-1/8" (29 mm) boşluk isteniyor. Yapısal sayfalarda yanal yükler en fazla 7/8" (22 mm) boşluğa göre verilmiş. Vida: 43 mil ve üzeri dikmede #10 x 9/16" wafer head, 33 mil'de ve taşıyıcı olmayan tipte #8 wafer head. — [MaxTrak DW submittal](https://www.itools.clarkdietrich.com/submittalpro/dyn_pdf/%7b%22pdf_type%22:%22individual_product%22,%22project_product_code%22:%22product%7cdeflection_track_nonstructural~product_code%7cMaxTrak-DW%22%7d/CD_MaxTrak-DW.pdf); [MaxTrak SLT Structural](https://www.buildsite.com/pdf/clarkdietrich/MaxTrak-SLT-Structural-Submittal-Sheet-2975153.pdf); [MaxTrak SLT Non-Structural](https://www.buildsite.com/pdf/clarkdietrich/MaxTrak-SLT-Non-Structural-Submittal-Sheet-2974442.pdf)
- Alternatif olarak Simpson HWSC slide-clip gibi duvar başı kayar klipsler var. — [Simpson HWSC](https://strongtie.com/deflectionconnectors_coldformedsteelconstruction/hwsc_clip/p/hwsc)
- S230 Şekil E5-1, Top Track Splice: "4-NO. 8 SCREWS ON EACH SIDE OF SPLICE", "STUD SECTION INSIDE TRACK", ek parçası her yana "6" MINIMUM" uzanıyor. E5'e göre taşıyıcı dikme ve lentolar onaylı tasarım olmadan eklenemez. — [AISI S230-15, s.37 ve s.52](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- Alt ray eki (S230 Şekil E2-1): ray içine en az dikme kalınlığında bir dikme blokajı konuyor, en az 6" uzanıyor, "4 NO. 8 SCREWS THROUGH EACH FLANGE". — [AISI S230-15, s.48](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 E1'e göre taşıyıcı olmayan duvarlar AISI S220'ye göre yapılır, en az 18 mil (0,45 mm). CFSEI'ye göre taşıyıcı olmayan duvar en fazla 10 psf (0,48 kPa) yanal yük ve eleman başına en fazla 100 plf ya da 200 lb düşey yük taşır. — [AISI S230-15, s.36](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf); [CFSEI Low-Rise Details (tanımlar)](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)

### Inferences (program için öneriler)
- **[Orta]** Oluklu üst ray detayında şunlar tanımlanmalı:
  1. Oluk boyu ≥ 2 × beklenen sehim; tipik 38 mm (±19 mm).
  2. Vida oluk ortasında.
  3. Dikme boyu, ray gövdesine sıkı oturmayacak şekilde kısaltılmış; hareket payı + tolerans.
  4. Dikme üst ucu alt raya vidalı, üst rayda yalnız oluktan wafer-head vida.
  5. Alçıpan üst raya vidalanmamalı.

  Tek katlı yapıda çatı sehimi küçük olacağından 38 mm oluk yeterli. Program pafta notuna bu kurallar yazılmalı.
- **[Yüksek]** Ray ekleri: üst ve alt raylarda ek gerekiyorsa (uzun duvar ya da panel sınırı) S230 Şekil E5-1 detayı uygulanmalı: ray içine dikme parçası, her yana ≥152 mm, her yana 4 vida. Ekler dikme ya da lento altına denk gelmemeli. Program şu an ray ekini panel–panel vidası ile geçiştiriyorsa bu detay eklenmeli.
- **[Düşük]** Sehim rayında oluklu tipte vida No.8/No.10 wafer-head (düz başlı) olmalı; hex-head kayma hareketini engelleyebilir. Bu bir çıkarım; hex-head'in hareketi engellediğine dair açık bir kaynak yok.

### Gaps
- S220 ve S240'ın sehim rayı için zorunlu kod hükmü (en az oluk boyu ya da boşluk) bulunamadı. Mevcut değerler üretici değerleri.

---

## 6. Panel–panel ekleri, jamb, denizlik (sill) ve cripple detayları

### Takeaway
Kodlar panel–panel ekine özel bir vida aralığı vermiyor. Pratikte yan yana gelen dikmeler çoklu dikme gibi vidalanıyor (FRAMECAD'de ≤150 mm, şaşırtmalı). Asıl gereken, **üst ve alt rayın panel sınırında süreklilik kazanması**. Bunun için S230'un ray eki detayı (4+4 vida, ≥152 mm) ya da sürekli bağlayıcı üst ray (cap track) veya lama kullanılıyor. Pencere altında cripple dikmeler en fazla 610 mm aralıklı ve sill rayı açıklık tablosuyla sınırlı.

### Cited Findings
- FRAMECAD FC-W3'te "Studs screwed together at max 6", alternating side of web" yazıyor. Jamb dikme ile sill ve head plakası birleşiminde: ray (plate) gövdesi ve dudakları kesiliyor, dikme ucu swage ediliyor, 10g vida kullanılıyor. — [FRAMECAD FC-W3](https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Software%20and%20Tools/Design%20library/Wall%20details%20files/fc-w3-wall-framing-details---load-bearing-wall-panel-assembly.pdf?hsLang=en)
- CFSEI Şekil NL2, Sill and Head Track Connection Detail üç seçenek gösteriyor:
  1. Ray başlığı kesilip bükülerek jamb dikmeye vidalanıyor.
  2. Ray gövdesi aşağı bükülerek jamb dikmeye vidalanıyor.
  3. Ayrı bir C parçası jamb dikmeye vidalanıyor ("screws as required").

  — [CFSEI Low-Rise Details, s.72](https://cfsei.memberclicks.net/assets/details/PDF/low-rise%20residential%20construction%20details.pdf)
- S230 L-lento şekillerinde cripple dikmeler "required at load points and a maximum of 24" o.c." Kutu ve sırt sırta lentoda cripple dikmeler lento ile açıklık üst rayı arasında. — [AISI S230-15, s.53 ve s.55](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- S230 E7.5 / Tablo E7-72 head ve sill ray açıklıkları (yukarıda, §2). — [AISI S230-15, s.39 ve s.133](https://buildusingsteel-media.s3.amazonaws.com/wp-content/uploads/2023/06/23212324/AISI-S230-15.pdf)
- HUD'ın panelize duvar rehberi ve PATH panel bağlantı raporu, panel–panel ve panel–ray bağlantılarını inceleyen ABD kaynakları. İçerik bu çalışmada okunamadı. — [HUD Panelized Wall Guidelines](https://www.huduser.gov/Publications/PDF/PANELIZE_WALL_GUIDELINES.pdf); [HUD PATH panel connection report](https://www.huduser.gov/Publications/PDF/path_panel_conntn_report.pdf)

### Inferences (program için öneriler)
- **[Yüksek]** Panel sınırında **üst ray sürekliliği** sağlanmalı. Çatı makas yükünün ve diyafram kuvvetinin aktarılması için iki seçenek var:
  - Panel üst raylarının üstüne panel sınırını en az ~300 mm aşan bir bağlayıcı ray ya da lama (her yana ≥4 vida).
  - Panel ekleri ile ray eklerini kaydırmak.

  Komşu dikmeler arasında 300 mm aralıklı vida tek başına rayı birleştirmez.
- **[Orta]** Yan yana iki panel dikmesi tek "çift dikme" olarak hesaplanacaksa vida aralığı ≤150–300 mm ve şaşırtmalı olmalı. Programın 300 mm'si kabul edilebilir. Kalkma hold-down veya çapraz uç dikmesi olarak kullanılıyorsa sıklaştırılmalı.
- **[Orta]** Sill ve head rayının jamb dikmeye bağlantısı (bükülmüş başlık ya da klips) ile cripple aralığı ≤600 mm programda çizilmeli ve vida sayısı verilmeli.

### Gaps
- NASH Standard (Avustralya) ve SCI P402'nin panel eki ve ray eki için sayısal kuralları okunamadı. P402 PDF'i mevcut, ancak bu çalışmada açılmadı: [SCI P402](https://www.SteelConstruction.info/images/2/23/SCI_P402.pdf).
- Howick'e özgü bağlantı detayı (dimple ile bulon/vida) bulunamadı. Simpson FPH vidasının FRAMECAD/Howick dimpled dikmeler için tasarlandığı biliniyor. — [Simpson FPH](https://strongtie.com/metalscrews_screwsandnails/fph_screw/p/fph-flat-pan-head-screw)

---

## Öncelik özeti (programda değişiklik önerileri)

| # | Öneri | Öncelik | Dayanak |
|---|---|---|---|
| 1 | Lento–jack/king klips köşebent kalınlığı ≥ dikme kalınlığı (L50x50x**t**, t = max(1,5; t_dikme)). Boy = lento yüksekliği − 13 mm. Vida sayısı açıklık ve rüzgâra göre, en az 4, yarısı lentoya yarısı dikmeye. | Yüksek | S230 E7.2, Tablo E7-13 |
| 2 | Jack/king sayısı açıklığa göre otomatik (≤1,07 m: 1+1; ≤2,44 m: 1J+2K; ≤3,66 m: 2+2; ≤4,88 m: 2J+3K) | Yüksek | S230 Tablo E7-71 |
| 3 | Ray ekleri: ray içine dikme parçası, her yana ≥152 mm, 4+4 vida. Panel sınırında üst ray sürekliliği için bağlayıcı ray ya da lama | Yüksek | S230 E5, Şekil E5-1, E2-1 |
| 4 | Köşe ve T birleşiminde üst rayların bindirilmesi (4 vida), köşe dikmeleri 2 vida / ≤610 mm | Yüksek | S230 Şekil E6-1 |
| 5 | Kısa açıklıklar için L-lento seçeneği (tek ya da çift, üst raya 305 mm aralıkla vida, cripple ≤610 mm) | Orta | S230 E7.3, Tablo E7-14 |
| 6 | İç taşıyıcı olmayan duvarlarda lento yerine bükülmüş head track | Orta | S230 E7, CFSEI NL2 |
| 7 | Kuşak sırası duvar yüksekliğine göre (≤2,44 m: 1; ≤3,05 m: 2), lama uç blokajı ve ≤3,66 m aralıkla blokaj | Orta | S230 E4 |
| 8 | Oluklu ray: 38 mm oluk, vida oluk ortasında, dikme kısaltma payı, pafta notu | Orta | ClarkDietrich MaxTrak |
| 9 | Ray kalınlığı ≥ dikme kalınlığı zorlaması; dikme oturma boşluğu ≤3 mm notu | Orta | S230 E3; GP-2001 C3.4.4 |
| 10 | Head ve sill ray açıklık kontrolü | Orta | S230 Tablo E7-72 |
| 11 | Dikme–ray başlık başına 1 No.10: mevcut durum yeterli, değişiklik gerekmiyor | Düşük | S230 Tablo E3-18, B1-1 |
