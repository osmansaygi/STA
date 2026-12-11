# Hafif çelik (CFS/LGS) bağlantı elemanları, birleşim kuralları, dayanıklılık/ısıl detay ve TR/AB mevzuat bağlamı

Kapsam notu: Bu notların ana birincil kaynağı, 17 Mayıs 2026 tarih ve 33256 sayılı Resmî Gazete'de yayımlanan, **1 Ocak 2027'de yürürlüğe girecek** "Hafif Çelik Binaların Tasarım, Hesap ve Yapım Esasları Hakkında Yönetmelik"in ekidir (125 sayfa, taranmış PDF). Ek, Windows OCR (Türkçe) ile metne çevrildi; kritik sayfalar (s. 83, 84, 110) görüntü olarak da kontrol edildi. Aşağıda "Yönetmelik Eki §x" diye atıf yapılan yerlerin hepsi bu belgedir: [RG 33256 Ek PDF](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf) (ayna: [resmigazete.gov.tr](https://www.resmigazete.gov.tr/eskiler/2026/05/20260517-1-1.pdf)). Yönetmeliğin ana metni (Madde 1–6) için: [Lexpera RG 33256](https://www.lexpera.com.tr/resmi-gazete/metin/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik-33256), [Alomaliye](https://www.alomaliye.com/2026/05/17/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik/).

Program bağlamı (görevden): tek katlı LGS konut, No.10 (4,8 mm) matkap uçlu vida, AISI S100 J4.3'e göre kesme, φ=0,50; zaman zaman kör perçin; S350GD+Z275; Hekim Profil C100–200 t≥1,0, Kare Profil C t≥1,5; beton ankrajı mekanik/kimyasal; ~125 m² ev için 5–7 t çelik.

---

## 1. Vidalı birleşim kuralları (AISI S100 J4, EN 1993-1-3 §8.3, TR Yönetmeliği §8.2)

### Takeaway
Yeni TR Yönetmeliği vidalı birleşim hesabını AISI S100 ile aynı formüllerle (yan yatma 4,2√(t2³dFu2), ezilme 2,7tdFu, çekip çıkarma 0,85tcdFu2, başın sıyrılması 1,5t1dwFu1), aralık ≥3d ve kenar ≥1,5d ile tanımlıyor; ancak bağlantı dayanım katsayısını **φ=0,55** veriyor (vida gövdesi kesme/çekme kırılması için φ=0,5). Programın φ=0,50 kullanımı güvenli tarafta, ama Yönetmelik'e özgü ek kurallar (kaplama vida aralıkları, kuşak bağlantısında en az 2 vida, vida boyu/diş kuralı, vida sertlik/tork şartı) programda henüz yoksa eklenmeli.

### Cited Findings
- **Yönetmelik Eki §8 (Birleşim Tasarımı):** CFS birleşimleri "vidalı ve/veya bulonlu birleşimlerle yapılacaktır"; tasarım dayanımı φPn. — [RG 33256 Ek, s. 83](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.2 Vidalı birleşimler: φ = 0,55** (s. 83 görüntüsünden doğrulandı). — [RG 33256 Ek, s. 83](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.2.1:** vida merkezleri arası s veya p ≥ 3dv; eleman kenarına mesafe le ≥ 1,5dv. — [RG 33256 Ek, s. 84](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.2.2 Kesme:** t2/t1 ≤ 1,0 → Pns = min(Pns1, Pns2, Pns3); t2/t1 ≥ 2,5 → Pns = min(Pns2, Pns3); arada doğrusal enterpolasyon. Pns1 = 4,2·√(t2³·dv)·Fu2 (yan yatma); Pns2 = 2,7·t1·dv·Fu1; Pns3 = 2,7·t2·dv·Fu2 (ezilme). t1: vida başına temas eden eleman, t2: temas etmeyen. Çift kesme düzlemli ve yan yatması engellenmiş birleşimlerde yan yatma ihmal edilebilir. — [RG 33256 Ek, s. 84–85](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Vida gövdesinde kesme kırılması** Pnvs: üretici değeri, **φ=0,5**. — [RG 33256 Ek, s. 85](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.2.3 Çekme:** başın sacdan sıyrılması (pull-over) Pnov = 1,5·t1·dw·Fu1 (dw: pul veya vida başı çapının büyüğü, **dw ≤ 13 mm** alınır; pul kalınlığı ≥ 1,3 mm); vida ucunun çekip çıkarılması (pull-out) Pnot = 0,85·tc·dv·Fu2 (tc: vida başına temas etmeyen sacın kalınlığı); vidanın kendisinin çekme kırılması Pnts üretici değeri, φ=0,5. (OCR metninde "dw, 13 mm'den büyük" diye okunuyor; AISI'deki karşılığı dw ≤ 12,7 mm sınırıdır — orijinal sayfa görselle teyit edilmeli.) — [RG 33256 Ek, s. 85](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Kaplamalı panel (kayma paneli) birleşimleri, §8.2 (a)–(e):** kenar dikmelerde vida aralığı ≤ 200 mm; iç dikmelerde ≤ 300 mm; kayma paneli kenarı boyunca vida kenar mesafesi ≥ 10 mm; panel sacı birleşiminde vida boyu ≥ 2·t_dikme + 10 mm; kaplama bağlantısında vida boyu ≥ t_kaplama + 2·t_dikme + 10 mm; her durumda vida, baş tarafına temas etmeyen sacın içine **en az 3 vida adımı (diş)** geçmeli. — [RG 33256 Ek, s. 83–84](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Kuşak (bridging/blocking) bağlantıları, §6 (s. 75):** dikme yükseklik/derinlik > 50 ise orta yükseklikte en az 1 kuşak; kulakçık boyu ≥ 6d; bağlantı bölgesinde kenar mesafesi ≥ 1,5d, vida aralığı ≥ 3d; kuşak et kalınlığı ≥ 0,8 mm; kuşağın bağlandığı başlık genişliği ≥ 3d; **her bağlantı noktasında en az iki adet No.8 veya üstü vida zorunlu**. — [RG 33256 Ek, s. 75](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.5 Vida uç tipleri:** vidalar TS EN 14566+A1'e göre sınıflandırılır; matkap uçlu (kendinden delme uçlu) vida **0,8 mm ve daha kalın** çelik elemanlarda; kendinden delici (sivri uçlu) vida alçı levha/OSB/ince sacı **≤ 0,8 mm** sacın üzerine tespitte kullanılır. — [RG 33256 Ek, s. 91–92](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§2(g) Vida malzeme şartı, Tablo 2.1** (ASTM C1513 veya eşdeğeri deney): No.6 / 3,5 mm min. tork 2,7 Nm; No.8 / 4,2 mm 6,9 Nm; **No.10 / 4,8 mm 10,4 Nm**; No.12 / 6,3 mm 16,9 Nm; min. Rockwell yüzey sertliği C50, min. çekirdek sertliği C32. **§2(i):** üreticinin karakteristik çekme ve kesme dayanımları deneyle doğrulanıp belgelenecek. — [RG 33256 Ek, s. 23](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- Yönetmelik atıf standartları (Tablo 1.1): AISI S240:2020, AISI S100:2020, AS/NZS 4600:2018, ASTM C1513, BS 5950, TS EN 1993-1-3, TS EN 1993-1-2, TS EN 1992-4, TS EN 14566+A1, TS EN ISO 12944-2, TS EN ISO 1461, TS EN ISO 898-1, TS EN 10346, TS 498, TS EN 1991-1-3/-1-4, ACI 318. Yönetmelikte bulunmayan konularda önce bu kaynaklar, sonra eşdeğer uluslararası dokümanlar kullanılır. — [RG 33256 Ek, s. 20–21](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf); ana metin Madde 4(2)(c): önce TS, yoksa EN — [Lexpera](https://www.lexpera.com.tr/resmi-gazete/metin/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik-33256)
- AISI (eski E4 numaralandırması) vida aralığı ≥ 3d; kenar/uç mesafesi ≥ 3d, ancak yalnız tek yönlü kesmede kuvvete dik doğrultuda 1,5d. (Bu kaynak AISI 2007 dönemi E4 numaralandırmasını kullanıyor; S100-16'da bölüm J4'tür.) — [UFC 3-310-07A, AISI özetleri](https://buildingcriteria1.tpub.com/ufc_3_310_07a/ufc_3_310_07a0049.htm)
- SSMA vida tablo değerleri AISI S100 E4'e dayanır ve çoklu vidada merkezler arası ≥ 3d varsayılır. — [SSMA Fasteners, Screws and Welds Engineering Data](https://www.buildsite.com/pdf/ssma/SSMA-Fasteners-Screws-and-Welds-Engineering-Data-1805826.pdf)
- EN 1993-1-3 (DIN EN 1993-1-3:2010) ince cidarlı elemanlarda vida kenar mesafelerini vida çapı, yüklü/yüksüz kenar ve kuvvet yönüne göre düzenler (tablo + diyagram). — [EJOT edge distances](https://www.ejot.com/construction/self-drilling-screws-guide/edge-distances)
- Alüminyum için farklı kural (aralık ≥ 2,5d, kenar ≥ 1,5d) — çelikte karıştırılmamalı. — [Aluminum Design Manual errata](https://www.aluminum.org:443/sites/default/files/2021-10/ADM2015Errata%238.pdf)

### Inferences
- **φ farkı (öncelik: orta):** Program φ=0,50 kullanıyor; Yönetmelik bağlantı sınır durumları (yan yatma/ezilme/pull-out/pull-over) için φ=0,55, vida gövdesi kırılması için φ=0,50 öngörüyor. Program iki ayrı φ uygulayabilir (sac sınır durumları 0,55; vida gövdesi 0,50) ya da ihtiyatlı 0,50'de kalıp raporda "TR Yönetmeliği φ=0,55'ten daha ihtiyatlı" notunu verebilir. Raporda atıf "AISI S100 J4.3" yerine/yanında "Hafif Çelik Yönetmeliği Ek §8.2.2 (Denk. 8.2.1–8.2.5)" yazılmalı.
- **t2/t1 enterpolasyonu (öncelik: yüksek, kontrol):** Programın 1,0 < t2/t1 < 2,5 aralığında doğrusal enterpolasyon yaptığı ve vida başı tarafındaki elemanı t1 aldığı doğrulanmalı. Hekim t=1,0 ile Kare Profil t=1,5 birleşiminde t2/t1=1,5 → enterpolasyon bölgesi.
- **Pull-out/pull-over (öncelik: orta):** Kalkma (uplift) ve rüzgâr emme altında çatı-duvar, duvar-alt ray birleşimleri için 0,85tcdFu2 ve 1,5t1dwFu1 kontrolleri programda yoksa eklenmeli; ayrıca bileşik kesme+çekme etkileşimi (AISI S100 J4.5'te var, Yönetmelikte OCR'da açık bir formül bulunamadı) en azından AISI'ye atıfla kontrol edilmeli.
- **Detay kuralları (öncelik: yüksek, kolay):** Kuşak bağlantısında "her noktada ≥2 adet ≥No.8 vida", kayma panelinde 200/300 mm aralık ve ≥10 mm kenar, vida boyu ≥ 2t+10 mm ve "en az 3 diş dışarıda" kuralları, programın çizim notlarına ve vida boyu seçim mantığına eklenebilir. No.10 vida için uzunluk: örn. 2×1,5 + 10 = 13 mm → 16 mm vida minimum; kaplama (örn. 12,5 mm alçı) + 2×1,0 + 10 = 24,5 → 25 mm+ vida.
- **Vida şartnamesi (öncelik: yüksek):** Rapor/teknik şartnameye "ASTM C1513 veya eşdeğeri; No.10 Ø4,8 için min. tork 10,4 Nm; yüzey HRC ≥50, çekirdek HRC ≥32; üretici kesme/çekme değerleri deney belgeli" maddesi eklenmeli; programda kullanılan Pnvs/Pnts değerleri hangi üretici belgesinden geldiği yazılmalı.
- Min. aralık 3d = 14,4 mm, kenar 1,5d = 7,2 mm (No.10). Hekim C başlık genişliği ve dudak durumunda iki sıra vidanın sığıp sığmadığı (başlık ≥ 3d kuralı kuşaklar için) program kontrolüne eklenebilir.

### Gaps
- AISI S100-16/-24 J4 metninin birincil kaynağına (φ, Ω, bileşik kesme+çekme denklemi, grup etkisi) erişilemedi; değerler ikincil kaynaklardan ve Yönetmelikten. AISI S100-16'da vidalı bağlantı φ'sinin 0,50 olduğu bilgisi bu araştırmada birincil kaynakla doğrulanamadı.
- EN 1993-1-3 Tablo 8.2 (vida: e1 ≥ 3d, e2 ≥ 1,5d, p1 ≥ 3d, p2 ≥ 3d; geçerlilik 3,0 ≤ d ≤ 8,0 mm) ve Tablo 8.1 (kör perçin) değerleri bellekten bilinmekte ama bu araştırmada kaynakla doğrulanamadı — orijinal standarttan kontrol edilmeli.
- AISI S240 ve ICC-ES AC118 (vida yeterlilik kriteri) özel şartlarına erişilemedi.
- Yönetmelikte grup etkisi (çok vidalı birleşimde azaltma) ve bileşik kesme+çekme formülü OCR metninde bulunamadı; ilgili sayfalar görselle taranmadı.

---

## 2. Alternatif bağlantı elemanları: kör perçin, klinç, bulon, yapıştırıcı, kaynak, beton ankrajları

### Takeaway
Yeni TR Yönetmeliği taşıyıcı birleşimlerde yalnızca **matkap uçlu vida ve/veya bulon** öngörüyor; kör perçin, klinç ve yapıştırıcı yönetmelik metninde taşıyıcı birleşim aracı olarak geçmiyor. Bu, programın ara sıra kullandığı "perçin"in taşıyıcı birleşimlerde 1 Ocak 2027 sonrası sorun olabileceği anlamına geliyor. Beton ankrajları için TS EN ISO 898-1 çelik, TS EN 1992-4 kontrolü, korozyona dayanıklı eleman ve iki taraflı çekme kuvveti aktarma elemanı (hold-down) kuralları var.

### Cited Findings
- **§2(g):** "Birleşimlerde matkap uçlu vidalar ve/veya bulonlar kullanılacaktır." **§8 giriş:** birleşimler "vidalı ve/veya bulonlu birleşimlerle yapılacaktır." OCR metninde "perçin" sözcüğü hiç geçmiyor. — [RG 33256 Ek, s. 23, 83](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§8.3 Bulonlu birleşimler:** birleşen ince parça < 4 mm olan çelik-çelik bulonlu bağlantılar için bu Yönetmelik; ≥ 4 mm için ÇYTHYE-2018. Bulonun **hem baş hem somun altında pul zorunlu**. Tablo 8.1 maksimum delik boyutları (ör. d < 12 için standart delik d+1; kısa oval delik yük doğrultusuna dik; montaj amaçlı uzun oval delikli bulonlar dayanım hesabında dikkate alınmaz). Kolon ayağı ankrajında büyük delik + pul, pul taban levhasına kaynaklı. Blok kesme ÇYTHYE-2018 §13.4.3'e göre. — [RG 33256 Ek, s. 85–86, 91](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- Avrupa'da kör perçinler için ETA'lar, birleşimlerin "prensip olarak EN 1993-1-3:2010 veya EN 1999-1-4:2010 hesap yöntemlerine göre" tasarlanacağını belirtiyor (yani perçin AB'de kabul görüyor, ancak ürün ETA'sı ile). — [DIBt ETA-13/0255](https://www.dibt.de/pdf_storage/2022/ETA-13!0255(8.06.02-495!16)e.pdf)
- **§9.1–9.2 Temel ve ankraj:** temel-çelik bağlantılarında korozyona dayanıklı bağlantı elemanları; kayma ve bağlantı ankrajları TS EN ISO 898-1'e uygun çelikten; ankraj seçimi çekme, kesme, beton dayanımı, sismik tasarım sınıfı, korozyon riski, sıcaklık, montaj ve yangın dayanımına göre; kayma ankrajı kesme kuvvetini aktaracak sayıda; çekme kuvveti aktarma elemanı (hold-down) uç dikmelerde/köşelerde, **iki taraflı bağlantı** olarak; gömülü ankrajların çekme ve sıyrılma dayanımı **TS EN 1992-4**'e göre; alt ankraj döşeme içine kimyasal veya mekanik dübel, üst bağlantı profil deliklerinden yüksek dayanımlı bulon; rijitlik için ek levha. Ankraj kaynak hesapları ÇYTHYE-2018 Bölüm 12–13'e göre. — [RG 33256 Ek, s. 93–95](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Bilgilendirme Eki C:** gömülü ankraj tipleri (başlıklı, L, J, kaynaklı saplama-plaka); sonradan yerleştirilen mekanik ankrajlar (manşonlu, tork kontrollü genişleyen, yüksek kapasiteli manşonlu, alttan genişleyen/undercut) — torka uygun sıkma, beton dayanımı, çatlak durumu ve kenar mesafesine göre yerleşim; C.4 kimyasal ankrajlar. — [RG 33256 Ek, s. 118–120](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- Hilti barutlu çivi (PAF) X-U için izin verilen yükler ICC-ES ESR-2269 Tablo 1'de; değerler yalnız çivi–taban malzemesi içindir, sac sıyrılması (pull-over) ayrıca kontrol edilir. — [ICC-ES ESR-2269](https://www.icc-es.org/wp-content/uploads/report-directory/ESR-2269.pdf)
- Hilti ESR-1663 (çelik raya): çeliğe çakımda min. aralık 25,4 mm, min. kenar 12,7 mm. — [Scribd: ESR-1663](https://www.scribd.com/document/244636958/Esr-1663-Hilti); Hilti forumu, X-U için CFS kalınlık sınırı rehberi olmadığını belirtiyor — [Hilti engineering Q&A](https://www.hilti.com/engineering/question/hilti-x-u-paf-into-concrete-or-concrete-filled-metal-deck/wjwpa8)

### Inferences
- **Perçin (öncelik: yüksek):** Program taşıyıcı birleşimlerde perçin öneriyorsa, 1/1/2027 sonrası Türkiye'de Yönetmelik §2(g) ve §8 ile çelişebilir. Öneri: perçini yalnızca taşıyıcı olmayan (kaplama, flaşing, trim) birleşimlerle sınırlamak; taşıyıcı yerlerde vida veya bulona çevirmek; perçin zorunlu ise "Madde 4(2)(c) eşdeğer standart (EN 1993-1-3 §8.3 + ürün ETA'sı)" gerekçesiyle ve rapora ayrı not ile kullanmak.
- **Barutlu çivi (öncelik: düşük–orta):** Yönetmelik PAF'tan söz etmiyor; ankraj "TS EN ISO 898-1 çelik + TS EN 1992-4" diyor. Alt ray–beton bağlantısında PAF yerine ETA'lı beton vidası veya mekanik/kimyasal ankraj kullanmak, deprem bölgesinde daha savunulabilir.
- **Hold-down (öncelik: yüksek):** Program uç dikme/köşe ankrajını "iki taraflı" (dikmenin her iki tarafına veya sırt sırta çift dikmeye) çözmüyorsa düzeltmeli; TS EN 1992-4 beton koni/kenar kontrolü yapılıp raporlanmalı; ankraj ürünü için ETA/ESR değerleri (çatlak beton, C1/C2 sismik) kullanılmalı.
- **Bulon pulları (öncelik: orta):** Bulonlu birleşimlerde iki tarafta pul zorunlu — metraj ve detaylara eklenmeli.
- **Kaynak (öncelik: düşük):** Yönetmelik ankraj kaynaklarını ÇYTHYE'ye yönlendiriyor; galvanizli ince sac kaynağı birleşim aracı olarak sayılmıyor. Kaynaklı yerlerde (taban levhası pulları vb.) çinko tamir boyası (§2(h)) uygulanmalı.

### Gaps
- Klinç (press-joining) ve yapısal yapıştırıcılar için kaynak bulunamadı; Yönetmelikte geçmiyor.
- Galvanizli ince sacın kaynağının neden önerilmediğine dair (çinko buharı, kaplama kaybı, ısıl çarpılma) kaynaklı bulgu toplanamadı.
- Hilti X-U betona yük/kenar mesafesi değerleri (ESR-2269 PDF şifreli olduğundan okunamadı) ve Simpson Titen HD kapasiteleri alınamadı.
- EN 1993-1-3 Tablo 8.1 kör perçin geçerlilik sınırları (bellekten: 2,6 ≤ d ≤ 6,4 mm) kaynakla doğrulanamadı.

---

## 3. Korozyon koruması (Z275 / AZ150 / Z450, il sınıfları, kesik kenar, beton teması, vida kaplaması, ömür)

### Takeaway
Yönetmelik Ek 1, illeri iki sınıfa ayırıyor: **Düşük korozyon min. 180 g/m²** (ör. Konya, Ankara, Kayseri) ve **Yüksek korozyon min. 275 g/m²** (ör. İstanbul, İzmir, Antalya, Bursa, Samsun); su/toprak/endüstri etkisinde her yerde "yüksek" kabul ediliyor. Dolayısıyla programın Z275'i tüm illerde yeterli; ancak saha deliği/kesik yüzeylere **en az 2 kat çinko esaslı tamir boyası zorunlu**, DX51D taşıyıcı dikmede yasak ve temel teması için kapiler kesici detay şart. İngiliz verileri Z275'in sıcak çerçeve (warm frame) içinde 60 yılın çok üzerinde dayandığını gösteriyor.

### Cited Findings
- **§2 Malzeme:** TS EN 10346'ya uygun yassı mamul; sac kalınlığı 0,45–4 mm, rulo şekillendirme. **DX51D…DX57D taşıyıcı dikmelerde kullanılmaz.** Min. akma 250 MPa; Fu/Fy ≥ 1,08; kopma uzaması ≥ %10 "normal sünek", ≥ %16 "yüksek sünek"; normal sünek malzeme yalnız aşık, cephe kuşağı ve taşıyıcı olmayan dikmelerde (min. 220 MPa olabilir); şartlar deneyle doğrulanır, **deney sonuçları tasarım raporuna eklenir**. — [RG 33256 Ek, s. 22](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§2(f):** galvaniz kaplama Ek 1 Tablo 1'deki il sınıfına göre çinko miktarında veya eşdeğer yüksek dirençli alaşım (ZAM, AZ, ZA vb.), TS EN ISO 1461'e uygun; su, toprak veya endüstri kaynaklı korozyon etkisinde "yüksek korozyon" kabul edilir. — [RG 33256 Ek, s. 22](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Ek 1 Tablo 1** (s. 110, görselle doğrulandı): *Düşük korozyon, min. 180 g/m²:* Adıyaman, Ağrı, Ankara, Batman, Bitlis, Çankırı, Diyarbakır, Erzincan, Gaziantep, Iğdır, Kahramanmaraş, Kayseri, Kırşehir, **Konya**, Malatya, Mardin, Nevşehir, Siirt, Şanlıurfa, Tunceli, Van, Afyonkarahisar, Aksaray, Aydın, Bingöl, Burdur, Denizli, Elazığ, Eskişehir, Hakkari, Isparta, Karaman, Kırıkkale, Kilis, Kütahya, Manisa, Muş, Niğde, Sivas, Şırnak, Uşak. *Yüksek korozyon, min. 275 g/m²:* Adana, Antalya, Artvin, Bartın, Bilecik, Bursa, Çorum, Edirne, Giresun, Hatay, İzmir, Kars, Kırklareli, Mersin, Ordu, Rize, Samsun, Tekirdağ, Trabzon, Yozgat, Amasya, Ardahan, Balıkesir, Bayburt, Bolu, Çanakkale, Düzce, Erzurum, Gümüşhane, İstanbul, Karabük, Kastamonu, Kocaeli, Muğla, Osmaniye, Sakarya, Sinop, Tokat, Yalova, Zonguldak. (Tabloda 81 değil 80 il sayıldı — bir il eksik görünüyor, örn. Kırıkkale/Kilis kontrol edildi; hangi ilin eksik olduğu belirlenemedi.) — [RG 33256 Ek, s. 110](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§2(h):** sahada açılan delikler ve kesimle zarar gören galvanizli yüzeyler, **çinko esaslı sprey boya veya galvaniz tamir boyasıyla en az iki kat** kaplanacak. — [RG 33256 Ek, s. 23](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§7.3:** döşeme profilleri için yüzey koruması (galvaniz, boya, epoksi) çevre koşullarına ve korozyon riskine uygun seçilir. — [RG 33256 Ek, s. 78](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§13.2(ii):** temel ve döşeme birleşimlerinde kapiler su geçişini engelleyen detaylar (su yalıtım membranı, drenaj levhası) kullanılacak. **§13.4(ii):** bakır/bakır alaşımı çelikle doğrudan temas etmez, yalıtkan ara parça kullanılır; (i) tesisat boruları/kablolar taşıyıcı çeliğe doğrudan temas etmez. — [RG 33256 Ek, s. 108–109](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Tablo 10.1 İmalat ve montaj kontrol listesi** ilk maddesi malzemenin TS EN 10346 ve TS EN ISO 1461'e uygunluğu. — [RG 33256 Ek, s. 98](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- SCI P262: sızdırmaz kabuk içindeki (warm frame) Z275 kaplamanın ölçülen çinko kaybına göre tahmini ömrü "200 yılın üzerinde"; başka baskıda "100 yılın çok üzerinde"; yoğuşma riski yüksek uygulamalar için tabloda ~50 yıl. — [SCI P262](https://www.SteelConstruction.info/images/6/6d/SCI_P262.pdf), [SCI P262 arşiv](https://www.steelconstruction.info/images/archive/6/6d/20160104124356%21SCI_P262.pdf)
- SCI Light Steel Forum: warm frame ömrü 250 yılın üzerinde; yalıtımsız çatıda > 100 yıl; NHBC vb. garanti kuruluşları > 60 yıl tasarım ömrü ister ve hafif çeliği kabul eder. — [steel-sci.com durability](https://steel-sci.com/light-steel-forum/advantages/durability/)
- SCI'nın Magnelis (ZM) raporu: zemin seviyesi yakını/altı, zemin döşemeleri, çatı yapıları gibi farklı maruziyetler ayrıca değerlendirilmeli; agresif ortamlarda Z450 veya Z600 gerekebilir. — [ArcelorMittal/SCI RT1892 Magnelis](https://flateurope.arcelormittal.com/repo/fce/transfer/Magnelis_SCI_RT1892report_EN.pdf)
- Edinburgh/Surrey araştırması: konut LSF dayanıklılığı üzerine saha ölçümleri. — [Durability of light steel framing in residential applications](https://www.research.ed.ac.uk/en/publications/durability-of-light-steel-framing-in-residential-applications/)

### Inferences
- **Z275 (öncelik: düşük — değişiklik gerekmez):** Z275 Yönetmelikteki en yüksek sınıfı (275 g/m²) da karşılıyor. Program, il seçimine göre "min. kaplama" çıktısı verebilir (Konya: ≥180 g/m², Z275 kullanılıyor → uygun). Dikkat: Yönetmelik iki yüzey toplamı g/m² diyor (Z275 = 275 g/m² iki yüz toplamı; EN 10346 tanımına uygun) — raporda bu açıkça yazılmalı.
- **Temel teması (öncelik: yüksek):** "Su ve toprak etkisi" varsa il ne olursa olsun yüksek sınıf; alt ray (bottom track) beton üstünde ise membran/bitümlü DPC veya EPDM ray altı contası + kapiler kesici detayı (§13.2) program çizimine standart detay olarak eklenmeli; alt rayın döşeme kotunun üstünde kalması önerilir.
- **Kesik kenar/delik (öncelik: yüksek, kolay):** "Sahada delinen/kesilen yüzeylere en az 2 kat çinko esaslı tamir boyası" notu teknik şartnameye ve paftaya eklenmeli; boya metrajı (çelik programları ortak öğesi) bu tamir boyasını içerebilir.
- **Malzeme sertifikası (öncelik: yüksek):** Program raporu, S350GD için Fy/Fu/uzama deney sertifikasının (Hekim/Kare Profil'den) rapora eklenmesi gerektiğini belirtmeli; Fu/Fy ≥ 1,08 ve uzama ≥ %16 (yüksek sünek) — S350GD'nin bu şartı sağlayıp sağlamadığı üretici sertifikasıyla teyit edilmeli. Kare Profil/Hekim'in taşıyıcı dikmede DX51D kullanmadığı doğrulanmalı.
- **Vida kaplaması (öncelik: orta):** Yönetmelik vidanın kaplama sınıfını belirtmiyor; ancak "temel-çelik bağlantısında korozyona dayanıklı eleman" diyor. Dış kabuk ve zemin temasında en az Class 3 (AS 3566) / ~ C3 sınıfı kaplamalı vida, yüksek korozyon illerinde ve ıslak bölgede Class 4 veya paslanmaz önerisi programda seçenek olabilir.
- **Bakır izolasyonu (öncelik: düşük):** Tesisat detay notlarına "bakır boru çelikle temas etmez, yalıtkan ara parça" eklenebilir.

### Gaps
- ISO 9223/12944 C1–C5 sınıflarıyla Z275/AZ150/Z450 arasındaki yıllık çinko kaybı eşlemesi için birincil kaynak toplanamadı.
- NASH (Avustralya) dayanıklılık rehberi ve SFIA dayanıklılık belgesi bu oturumda incelenemedi.
- Class 3/4 vida kaplamaları (AS 3566.2) için birincil kaynak bulunamadı.
- Ek 1'deki eksik il belirlenemedi; ayrıca kıyıya yakın (deniz < 1–5 km) parsel için ayrı bir sınıf Yönetmelikte yok — bu durumda ISO 12944-2 / ISO 9223 kullanımı Madde 4(2)(c) gereği mantıklı ama yönetmelik metninde açık hüküm bulunamadı.

---

## 4. Isı köprüsü ve TS 825 bağlamı

### Takeaway
Yönetmelik §13.1, ısı yalıtımının TS 825 ve Binalarda Enerji Performansı Yönetmeliği'ne göre hesaplanmasını ve **duvar ve çatı panellerinde ısıl kesinti (thermal break) sağlayan malzeme kullanılmasını zorunlu** kılıyor. Literatür, metal dikmelerin U-değerini belirgin artırdığını ve dikme aralığının 400→600 mm'ye çıkmasının U'yu %23'e kadar düşürdüğünü, ısıl kesici şeritlerin ~%24 iyileşme verdiğini gösteriyor; "warm frame" (dış sürekli yalıtım) temel ilke.

### Cited Findings
- **§13.1:** (i) ısı yalıtımı hesapları TS 825 ve Binalarda Enerji Performansı Yönetmeliği'ne (RG 5.12.2008/27075) uygun; (ii) "Çelik profillerin yüksek ısıl iletkenliği nedeniyle, duvar ve çatı panellerinde ısıl kesinti sağlayan malzemeler kullanılacaktır." — [RG 33256 Ek, s. 108](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **Bilgilendirme Eki D, Şekil D.1** tipik dış duvar: dış cephe kaplaması, buhar geçirgenliği kontrollü dış membran, taşıyıcı dış levha, C-profil iskelet, boşlukta mineral yün, içte servis boşluğu + alçı levha. — [RG 33256 Ek, Ek D](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- SCI P367 "warm frame" kavramı: hafif çelik bileşenler ısıtılmış hacim içinde tutulur (yalıtım çeliğin dışında); dokümanda döşeme/çatı için tipik U-değer tablosu var. — [SCI P367](https://www.SteelConstruction.info/images/1/11/SCI_P367.pdf)
- SCI P402 (Light Steel Framing in Residential Construction) ısıl performans ve ısı köprüsü bölümleri içerir, Eurocode uyumlu. — [SCI P402](https://www.SteelConstruction.info/images/2/23/SCI_P402.pdf)
- İngiltere: yeni konutta ısı köprüleri ısı kaybının %20–30'u olabilir; metal dikme gibi tekrarlayan köprüler U-değerine, birleşim köprüleri ψ-değerleriyle ayrı hesaplanır. — [Thermal bridges briefing note 2024](https://a.storyblok.com/f/289986/x/a63ba06a2c/briefing-note-thermal-bridges-2024.pdf)
- LSF duvar parametrik çalışması: dikme aralığı 400 → 600 mm U'yu %23'e kadar düşürür; geniş başlık U'yu artırır; çift dikmeli duvarların U'su tek dikmeye göre %14–28 yüksek. — [Teesside Univ., single/double stud LSF walls](https://research.tees.ac.uk/en/publications/thermal-transmittance-of-single-and-double-stud-lsf-walls-paramet/)
- LSF iç bölme duvarda ısıl kesici şerit kullanımı U'yu referansa göre %24 düşürdü; basit dikmeli duvarlarda ISO 6946 analitik yöntemi ile 2B FEM iyi uyumlu. — [MDPI Energies 12(14):2671](https://www.mdpi.com/1996-1073/12/14/2671)
- ORNL (Kosny) çelik dikmeli duvar ısıl köprüsü çalışması. — [ORNL Kosny 2010](https://web.ornl.gov/sci/buildings/conf-archive/2010%20B11%20papers/196_Kosny.pdf)

### Inferences
- **Isıl kesinti zorunluluğu (öncelik: yüksek):** Program yalnız boşluk yalıtımı (dikme arası taş yünü) çiziyorsa §13.1(ii)'ye aykırı olabilir. Önerilen standart detay: dış yüzde sürekli yalıtım (EPS/XPS/taş yünü mantolama, TS 825 bölgesine göre kalınlık) veya dikme başlığına ısıl kesici şerit; çatıda kiriş/makas üstünde sürekli yalıtım. Mimari pafta/şartnameye "ısıl kesinti" maddesi eklenmeli.
- **Dikme aralığı (öncelik: orta):** Program 400 mm aralık kullanıyorsa 600 mm'ye çıkmak hem çelik ağırlığını hem U'yu düşürür; ancak Yönetmelik §6 kaplamalı taşıyıcı panelde dikme aralığını **≤ 625 mm** sınırlıyor (§6, Şekil 6.1 civarı: "en büyük dikme aralığı 625 mm") — 600 mm bu sınırın içinde.
- **Hesap yöntemi (öncelik: düşük):** TS 825 hesabında metal dikmeli duvar için ISO 6946 birleşik yöntemi ya da 2B sayısal hesapla eşdeğer U kullanılmalı; boşluk yalıtımını tam kesitte saymak U'yu olduğundan iyi gösterir.

### Gaps
- SCI P402/P367 içindeki sayısal U ve ψ değerleri (PDF sıkıştırılmış, okunamadı) alınamadı.
- Yarıklı (slotted) termal dikmelerin ve TS 825 bölgelerine göre LSF duvar için hazır U-değer tablolarının kaynağı bulunamadı.
- SFIA/Steel Framing Alliance ısıl rehberi incelenemedi.

---

## 5. Avrupa/Türkiye mevzuat bağlamı (EN 1993-1-3, EN 1090-2, SCI P402, TR Yönetmeliği, TBDY 2018)

### Takeaway
Türkiye'de hafif çelik için ilk özel yönetmelik RG 17.05.2026/33256 ile yayımlandı, **1 Ocak 2027'de yürürlüğe giriyor**; AISI S100/S240:2020, TS EN 1993-1-3 ve AS/NZS 4600'e atıf yapıyor, vida+bulonu esas alıyor, malzeme deney raporu, il bazlı galvaniz, ısıl kesinti, TBDY'ye göre deprem ve temel hesabı istiyor. Önceden (TUCSA sunumu) hafif çelik birleşimleri için standart olmadığı tespit edilmişti.

### Cited Findings
- Yönetmelik RG 17.05.2026, sayı 33256; yürürlük 1/1/2027; kapsam: ön üretimli, karma, modüler ve yerinde profille yapım hafif çelik binalar; malzeme Yapı Malzemeleri Yönetmeliği (305/2011/AB) uyumlu; yapı denetimi 4708/3194 sayılı kanunlara göre. — [Alomaliye (ana metin)](https://www.alomaliye.com/2026/05/17/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik/), [Lexpera](https://www.lexpera.com.tr/resmi-gazete/metin/hafif-celik-binalarin-tasarim-hesap-ve-yapim-esaslari-hakkinda-yonetmelik-33256)
- Basın: yönetmelik vida ve bulonla güvenli tasarım esaslarını, yangın tasarımını ve il korozyon sınıfına göre galvaniz miktarını düzenliyor; 1 Ocak 2027'den itibaren zorunlu. — [Dünya](https://www.dunya.com/ekonomi/hafif-celik-yapilar-icin-yeni-donem-basliyor-haberi-825428), [Ekonomim](https://www.ekonomim.com/ekonomi/hafif-celik-bina-yapim-surecinde-duzenleme-resmi-gazetede-yayimlandi-haberi-894560), [Gazete Birlik](https://www.gazetebirlik.com/gundem/hafif-celik-yapilarda-yeni-donem-1-ocak-2027-itibariyla-zorunlu-olacak/997636)
- TUCSA sunumu (2025): hafif çelik profil ve birleşimleri için standart olmadığı, bağlantı elemanlarının bir standarda göre bağlanması önerisi. — [TUCSA PDF](https://www.tucsa.org/images/haber/4653/4653_2_3_19102025152147.pdf)
- **§3 Enkesit/süneklik:** yüksek süneklik = deprem etkisinin tamamı vidalı/bulonlu OSB, kontrplak veya çelik sac kaplamalı panellerle; sınırlı süneklik = çaprazlı panel veya alçı levha kaplamalı panel; karma kullanımda düşük süneklikli panel tipi geçerli. Tablo 3.1 başlık/gövde/dudak narinlik sınırları; c/b < 0,20 veya d/b < 0,10 ise dudak katkısı ihmal. — [RG 33256 Ek, s. 24](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§6:** taşıyıcı sayılan kaplamalı panelde dikme aralığı ≤ 625 mm; panel uçlarında çekme kuvveti aktarma ankrajı (Şekil 6.2); duvar dolabı yükü ≥ 0,5 kN/m yatay çizgisel, eksantrisite eğilmesi dikkate alınır; dolap hizasında takviye profil/OSB. — [RG 33256 Ek, s. 70–77](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§7:** platform veya balon iskelet kullanılabilir; balonda kiriş→dikme eksantrisitesi dikme hesabında; rakım > 400 m'de TS 498 kar yüküne ek **buz yükü** dikkate alınır. — [RG 33256 Ek, s. 78–82](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§9.1:** temel türü radye veya sürekli; sürekli temelde temeller birbirine bağlanır; temel hesabı TBDY esaslarına göre. **§12.1.5:** yalnız modüllerle taşınan sistemlerde bina yüksekliği ≤ 14 m; R ve D katsayıları TBDY'ye göre. — [RG 33256 Ek, s. 93, 104–105](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- **§1.3 Deneye dayalı tasarım:** TS EN 1990 Ek D veya eşdeğer. — [RG 33256 Ek, s. 21](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- 2016 tarihli Çelik Yapılar Yönetmeliği (ÇYTHYE) uygulama kılavuzu bulonlu birleşimler için referans. — [TUCSA kılavuz](https://www.tucsa.org/images/yayinlar/mevzuat/celik_yapilarin_tasarim_hesap_ve_yapim_esaslarina_dair_yonetmelik-uygulama_kilavuzu-cevre_ve_sehircilik_bakanligi.pdf)

### Inferences
- **Rapor uyumu (öncelik: yüksek):** 1/1/2027'den sonra ruhsata girecek projeler için program raporu atıf zincirini "Hafif Çelik Binaların Tasarım, Hesap ve Yapım Esasları Hakkında Yönetmelik (RG 33256)" + AISI S100:2020/S240:2020 + TBDY 2018 olarak güncellemeli; malzeme ve vida deney belgeleri ek olarak listelenmeli; Tablo 10.1 imalat/montaj kontrol listesi rapora eklenebilir.
- **Süneklik sınıfı (öncelik: yüksek):** Program deprem yükünü çapraz (X kayış) veya alçı levha ile karşılıyorsa "süneklik düzeyi sınırlı", OSB/çelik sac kaplamalı vidalı panelle karşılıyorsa "yüksek"; R/D seçimi buna göre yapılmalı.
- **Buz yükü (öncelik: orta):** Konya (~1000 m) gibi rakımı 400 m'yi geçen yerlerde çatı hesabına buz yükü eklenmeli.
- **Ağırlık (öncelik: düşük, bilgi):** 125 m² için 5–7 t = 40–56 kg/m²; karşılaştırma için güvenilir kaynak bulunamadı (bkz. Gaps).

### Gaps
- EN 1090-2'nin ince cidarlı (Ek F? / mekanik bağlantı elemanları) yürütme şartları bu oturumda incelenemedi.
- TBDY 2018'de hafif çeliğe özgü birleşim hükmü aranmadı/bulunamadı; Yönetmelik R/D'yi TBDY'ye bırakıyor.
- LGS konutlarda tipik çelik ağırlığı (kg/m²) için kaynak bulunamadı.
- Yönetmeliğin yangın bölümü (§11) ve çatı/döşeme bağlantı ayrıntıları yalnızca kısmen OCR ile görüldü.

---

## 6. Yangın ve akustik detayların birleşimlere etkisi (kısa)

### Takeaway
Yönetmelik yangın tasarımı için TS EN 1993-1-2'ye, alçı levha bağlantı elemanları için TS EN 14566+A1'e atıf yapıyor; akustik için döşeme kaplaması altında akustik keçe, panel boşluğunda yüksek ses soğurmalı dolgu ve servis kanalı öneriyor.

### Cited Findings
- Alçı levha mekanik bağlantı elemanları TS EN 14566+A1'e göre; ≤ 0,8 mm sacda kendinden delici (sivri uçlu) vida. — [RG 33256 Ek, s. 21, 91–92](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- §13.3: ses geçiş kaybı Binaların Gürültüye Karşı Korunması Hakkında Yönetmelik'e göre; panellerde yüksek ses soğurmalı dolgu; döşemede darbe sesi için akustik malzeme. §7: döşeme titreşimi için döşeme kaplaması altına akustik yalıtım keçesi. — [RG 33256 Ek, s. 82, 108](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)
- §12.1.6 (modüler): modül birleşim yüzeylerinde test edilmiş yangına dayanıklı conta ve çok katmanlı yalıtım. §13.4(iv): kablo/boru geçişlerinde yangın kesici malzeme. — [RG 33256 Ek, s. 105, 109](https://www.lexpera.com.tr/Appendix/PUBLICATION_TR/RG801Y2026N33256P0_32_1.pdf)

### Inferences
- **(Öncelik: düşük–orta)** Program, alçı levha vidaları için "TS EN 14566+A1, sacın ≤0,8 mm olduğu yerde sivri uç, ≥0,8 mm'de matkap uç" seçimini otomatik verebilir; resilient (esnek) kanal kullanılan duvarlarda levha vidasının dikmeye değil kanala gittiği ve kanalın dikmeye bağlantısının ayrı detaylandırılması gerektiği belirtilmeli.

### Gaps
- Yangın dayanımlı levha vida aralığı (örn. kenar 200 / orta 300 mm tipik değerleri) ve resilient bar detayları için birincil kaynak bulunamadı; SCI P402 içeriği okunamadı.
