# AISI S400-20 (deprem) — "Hafif çelik birleşim önerileri" raporunun kontrolü

Kaynaklar (kullanıcının lisanslı yerel kopyaları; PdfPig ile metin çıkarıldı, tablolar ve denklemler Windows.Data.Pdf ile PNG'ye çevrilip görsel olarak doğrulandı):
- **S400-20** = `C:\Users\BEYKENT\Desktop\AISI-S400-20.pdf` (2020 baskısı, 2. baskı, Mart 2021 erratası dahil; standart + Commentary aynı dosyada, 180 PDF sayfası). Sayfa gösterimi: "s. X" = basılı sayfa numarası, "PDF Y" = PDF sayfası. Standart bölümünde PDF = basılı + 19. Commentary bölümünde ("C-" önekli, basılı numara ayrı başlıyor) PDF = basılı + 98.
- **S400-15/S1-16** = `C:\Users\BEYKENT\Desktop\AISI-S400-15-wS1-16.pdf`. Yalnız farklar için kullanıldı.
- Kaynak bağlantıları aşağıda `file:///` biçiminde yazıldı. Alıntılar kısa tutuldu, kalan kısım özetlenip Türkçeye çevrildi.

Program bağlamı (görevden): "kafes çapraz gözü" (çift uç dikme arasında zikzak C diyagonaller, 900–1800 mm, yatay elemanlı düğümler, uç başına ≤12 vida, 8 vidayı aşınca kulak levhası), seçenek olarak X lama, TBDY'den R=3 ve D=2, uç dikme basıncı = V·H/b + kafes tepkisi, hold-down + RC hatıla M20/M24 ankraj, ≤1200 mm aralıklı M12 ray ankrajı, rijit/esnek diyafram zarfı + burulma, ötelenme kontrolü.

---

## 1. Lamalı (strap-braced) CFS duvar şartları — S400-20 §E3

### Takeaway
S400-20'de lamalı duvar sistemi **§E3**'tür. "Type I" ve "Type II" sınıfları yalnız kaplamalı duvarlar (§E1, §E2) için geçer. §E3 yalnız **yassı lama (strap)** ile oluşturulan, yalnız çekme çalışan çaprazları tanır. Enerji yutan mekanizma lamanın brüt kesitte akmasıdır. Sistemin dayanağı şu öğelerden oluşur: net kesit/bağlantı şartı (Method 1/2/3), h:w > 1,9:1 olduğunda tam ankastre çerçeve analizi, ön germe, ray gövdesine kalkma yüklenmemesi, dışmerkezlik ve diğer tüm elemanların kapasite tasarımı. Lamanın iki yüzde olması **zorunlu değildir**. Tek yüzde ise dışmerkezlik hesaba katılmalıdır.

### Cited Findings
- **Kapsam ve tanım.** S400 lamayı "Flat or coiled sheet steel material … which transfers loads by tension or shear" diye tanımlar. Lamalı çaprazlama, düşey kafes oluşturan çapraz lamalardır. Lamalı duvarda **her duvar parçası ucunda hold-down ve ankraj** bulunur (§A2.1, s. 7 / PDF 26) — [S400-20 §A2.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Tasarım esası.** Sistemin deprem talebini "primarily through tension yielding along the length of the strap bracing" karşıladığı kabul edilir. Belirlenmiş enerji yutma mekanizması lamanın akmasıdır (§E3.2, §E3.2.1, s. 38 / PDF 57) — [S400-20 §E3.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **R değeri.** Standart R'yi yürürlükteki yapı yönetmeliğine bırakır. Kullanıcı notuna göre ASCE 7 Tablo 12.2-1'de bu sistem taşıyıcı duvar sistemi olarak **R=4** ile yer alır (Line A.18). Kanada'da Rd·Ro = 2,47 ("limited ductility") (§E3.2.2, s. 38 / PDF 57). Commentary Tablo C-E3.2.2: **R=4, Ω0=2, Cd=3,5**. SDC B–C'de yükseklik sınırı yok, D/E/F'de 65 ft. Dipnota göre esnek diyaframda Ω0 0,5 azaltılabilir ama **2,0'ın altına inemez** (C s. 34 / PDF 132) — [S400-20 §E3.2.2 + C-E3.2.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Nominal kayma dayanımı.** Vn = Tn·w/√(h²+w²), Tn = Ag·Fy (brüt kesit akması) (Denk. E3.3.1-1, E3.3.1-2, s. 39 / PDF 58). Commentary: hesap çekme lamasının yatay izdüşümüne dayanır, basınçtaki lamalar ihmal edilir, bağlantılar mafsallı kabul edilir. Lama duvarın tüm yüksekliğini ve boyunu kaplamıyorsa lamanın kapladığı h ve w kullanılır, yatay kuvvetler blokajla çözülür (C s. 34 / PDF 132) — [S400-20 §E3.3.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Dayanım katsayıları.** φv = 0,90 (LRFD), 0,90 (LSD), Ωv = 1,67 (ASD) (§E3.3.2, s. 39) — [S400-20 §E3.3.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Beklenen dayanım (S400-20'de yeni).** ABD/Meksika'da beklenen dayanım ΩE·Vn'dir. ΩE = (Ry·Vn/w + v_finish)/(Vn/w) ≤ 1,8 (Denk. E3.3.3-1). v_finish (kaplama/alçı katkısı) **0,2·Vn/w'den az alınamaz**. Kanada'da ΩE = Ry (§E3.3.3, s. 39 / PDF 58). Bu nedenle ΩE ≥ Ry + 0,2 olur. Sac için Fy ≥ 340 MPa'da Ry = 1,1 olduğundan **ΩE ≥ 1,3**, üst sınır 1,8'dir — [S400-20 §E3.3.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary Tablo C-B3.3-1 lamalı duvar için şunları verir: Ωb = Ry, φ = 0,9, Ω0 = 2,0, v_finish ≥ 0,2vn. Lamalı duvarda alt sınırın daha yüksek tutulma gerekçesi, 50 ksi (345 MPa) lamalı ve kaplamasız deney duvarlarında ΩE'nin "commonly exceeded Ry" olmasıdır (C s. 9 / PDF 107). Alçı katkısı için öneri: v_gyp = 0,0146·[520 − 25(s/25,4)] kN/m (Denk. C-B3.3-2b, C s. 10 / PDF 108) — [S400-20 C-B3.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Lama bağlantısı / net kesit, §E3.4.1(a).** Bağlantı üç yöntemden biriyle tasarlanmalıdır. Method 1: kaynaklı bağlantı, brüt kesit akması belirleyici olacak biçimde. Method 2: hem (Rt·Fu)/(Ry·Fy) ≥ 1,2 (Denk. E3.4.1-1) hem Rt·An·Fu > Ry·Ag·Fy (Denk. E3.4.1-2) sağlanmalı. Method 3: ASTM E2126 çevrimsel deneyle brüt kesit akmasının gösterilmesi. Kullanıcı notu: kupon deneyi yapılırsa Rt = Ry = 1,0 alınır (s. 40 / PDF 59) — [S400-20 §E3.4.1(a)](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary: Method 2'nin denklemleri net kesit kırılmasının belirleyici olmamasını sağlar. Bu yüzden "available strength … in net section fracture need not be checked" (C s. 35 / PDF 133). Ara dikmelerde laması delen vidalar (Comeau & Rogers 2008) sünekliği bozmadı, ama deneylerde **ara dikme başına 1 adet No.8** ile sınırlıydı. Çok sayıda vida veya kenara yakın vida sünekliği düşürebilir. İnceltilmiş "sigorta" bölgeli (reduced width fuse) lama Method 2'yi kolaylaştırır (C s. 36 / PDF 134) — [S400-20 C-E3.4.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Narinlik/en-boy, §E3.4.1(b).** h:w > **1,9:1** ise tam düğüm ankastreliği varsayımıyla yanal çerçeve analizi yapılmalıdır. Hold-down gibi bir elemanla rijitleşen uç bölgeleri bileşik eksenel + eğilme kontrolünden muaftır (s. 40). Commentary: 1:1 duvarda eğilme önemsiz, 2:1'de deneyle önemli çıkmıştır. Kritik kesit **hold-down'ın hemen üstüdür** (Mh). Kapalı biçim: Denk. C-E3.4.1-1…-6 (kT, kF, Mb, Mh) (C s. 36–38 / PDF 134–136). **S400-20 §E3'te lamalı duvar için üst en-boy sınırı yoktur.** 2l/h azaltması ve 4:1 tavanı yalnız kaplamalı duvarlarda (§E1.3.1.1, §E2.3.1.1) geçerlidir. Kanada'nın "conventional construction" sisteminde (§E7.2.3) üst sınır 2:1'dir — [S400-20 §E3.4.1(b)](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ön germe, §E3.4.1(c).** "Provisions are made for pretensioning, or other methods of installing tension-only strap bracing to guard against loose strap bracing" (s. 40). Commentary: gevşek lama dirençsiz yer değiştirmeye izin verir, lamalar gergin monte edilmelidir (C s. 39 / PDF 137) — [S400-20 §E3.4.1(c)](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ray ve kalkma, §E3.4.1(d).** Uç dikmeler, alt rayın kalkmayı **ray gövdesinin eğilmesiyle** karşılamayacağı biçimde ankre edilmelidir. Ray yatay kuvveti basınç/çekme ile taşıyacak biçimde tasarlanmamışsa yatay kuvvet doğrudan lamaya bağlı ve doğrudan temele ankre edilmiş bir aygıtla karşılanır (s. 40). Commentary: en verimli çözüm daha kalın raydır, ray takviyesi işçilik ister ve boyu belirsizdir (C s. 36) — [S400-20 §E3.4.1(d)](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Kapasite korumalı elemanlar ve dışmerkezlik, §E3.4.2.** Lama dışındaki her şey kapasite korumalıdır: kollektörler, lama bağlantıları, uç dikmeler, diğer düşey sınır elemanları, hold-down'lar, bunlara bağlı ankrajlar. Ayrıca "The effect of eccentricity … shall be considered in the design" (s. 40–41 / PDF 59–60). Commentary: tek yüzlü lama uç dikmeye dışmerkez basınç verir, **dışmerkezlik dikme derinliğinin yarısıdır**, güçlü eksen momenti doğar, B2 (ve P-δ için B1) ile büyütülür. h:w ≥ 2:1'de ayrıca zayıf eksen momenti vardır. Çift yüzlü ve < 2:1 duvarda uç dikme momentleri genelde sıfırdır (C s. 38–39 / PDF 136–137) — [S400-20 §E3.4.2 + C-E3.4.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Kapasite tasarımı kuralı, §B3 / §B3.4.** ABD/Meksika'da kapasite korumalı elemanın gerekli dayanımı "shall be determined from the expected strength of the seismic force-resisting system, but need not exceed the load effect … including seismic load with overstrength" (s. 14–15 / PDF 33–34). Kanada'da üst sınır Rd·Ro = 1,0 ile elastik yüktür. Commentary C-E3.4.2: lamaya kuvvet ileten elemanlar (diyafram hariç) lamanın beklenen akma dayanımını, bu daha düşükse Ω0 × tasarım deprem yükünü karşılamalıdır (C s. 38) — [S400-20 §B3, §B3.4](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Temeller, §E3.4.3.** ABD/Meksika'da temel gerekli dayanımı deprem yük etkisinden alınır. Yapı yönetmeliği aksini söylemedikçe Ω0'ı veya beklenen dayanımı içermesi gerekmez (s. 41 / PDF 60). Not: "anchorage connected thereto" (§E3.4.2) kapasite korumalıdır, temel elemanının kendisi (betonarme hatıl) değildir — [S400-20 §E3.4.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ötelenme, §E3.4.4.** S400 kapalı bir denklem vermez: "determined by principles of mechanics considering the deformation of the strap, chord studs, hold-downs and anchorage" (s. 41). Commentary ek olarak dikme eksenel boy değişimi, lama uzaması, vidalarda devrilme ve ezilme, hold-down/ankraj deformasyonu ve ahşap taban gibi bileşenlerin hesaba katılmasını söyler. Denk. C-E3.4.1-3'teki δ = V/(kF+kT) ise "not intended to be an approximation of actual system deflection" (C s. 38–39) — [S400-20 §E3.4.4 + C-E3.4.4](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ry/Rt, Tablo A3.2-1** (s. 9 / PDF 28; görselle değil metinle okundu, değerler tutarlı). Sac ve şerit (A606, **A653**, A792, A875, A1003, A1008, A1011):
  - Fy < 255 MPa: Ry 1,5, Rt 1,2
  - 255 ≤ Fy < 275 MPa: Ry 1,4, Rt 1,1
  - 275 ≤ Fy < 340 MPa: Ry 1,3, Rt 1,1
  - **Fy ≥ 340 MPa: Ry 1,1, Rt 1,1**

  Tablodaki Ry/Rt dışındaki değerler, ürünü temsil eden numune deneyleriyle belirlenebilir (§A3.2.1–A3.2.2). Commentary: deney yapılırsa coil başına en az bir çekme deneyi önerilir ve **mill test raporu yeterli sayılmaz**. Deney değeri tablodan büyükse kullanılması zorunludur (C s. 4 / PDF 102) — [S400-20 §A3.2, Tablo A3.2-1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **İzinli malzeme, §A3.1.** A653 SS Grade 33/37/40/50 (Class 1 ve 3) ve HSLAS 40–60 izinlidir. Commentary'ye göre sünekliği korumak için Grade 70/80 sacları dışlanmıştır. Kalan sınıflarda genelde Fu/Fy ≥ 1,15 ve uzama ≥ %12'dir. A1003 ST sınıflarında oran 1,08 ve uzama %10'dur (s. 8 / PDF 27; C s. 2 / PDF 100). EN 10346 (S350GD vb.) listede yoktur — [S400-20 §A3.1 + C-A3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Kalite.** Lamalı duvarlarda QC/QA, AISI S240 Bölüm D'ye göre yapılır (§G3, s. 67) — [S400-20 §G3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)

### Inferences
- **S350GD için Method 2 (benim hesabım, EN kaliteyi Fy'ye göre Tablo A3.2-1 satırına eşleyerek; bu eşleme S400'da yok).**
  - S350GD (Fy 350, Fu 420): Ry = Rt = 1,1 → (1,1·420)/(1,1·350) = **1,20**. Denk. E3.4.1-1 **tam sınırda** sağlanıyor. Denk. E3.4.1-2'den An/Ag > Fy/Fu = **0,833** çıkıyor, yani vida delikleri kesit genişliğinin en fazla ~%16'sını götürebilir.
  - S250GD (250/330): Ry 1,5, Rt 1,2 → 1,06.
  - S280GD (280/360): 1,3/1,1 → 1,09.
  - S320GD (320/390): 1,3/1,1 → 1,03.
  - Bu üç kalite **Method 2'yi tablo değerleriyle sağlamıyor**. Çare: ya kupon deneyi (Rt = Ry = 1,0, gerçek Fu/Fy ≥ 1,2) ya kaynaklı uç (Method 1) ya da deney (Method 3).
  - Karşılaştırma: A653 SS Grade 50 Class 1'de Fu 65 ksi (450 MPa) kabul edilirse oran ≈ 1,32 olur. Fu değeri S400 PDF'inde yok, ASTM A653'ten bilinen değerdir, burada teyit edilmedi.
- **Rapor Öneri 5 / eylem 18 doğrulanıyor ve düzeltiliyor.** Bölüm numarası doğru: §E3.4.1(a) Method 2, Denk. E3.4.1-1 ve -2, s. 40. Raporun "S350GD nominal oranı 1,20, sınırda" tespiti de doğru. Programa eklenmesi gerekenler: (i) "Method 1/2/3" seçimi. (ii) Fy < 340 MPa kalitelerde Method 2'nin tablo değerleriyle **başarısız** olacağının uyarısı. (iii) Commentary'deki ara dikme notu: lamayı ara dikmeye bağlarken dikme başına 1 vida. **Öncelik: yüksek** (X lama seçildiğinde).
- **Rapor Öneri 3 / eylem 3 düzeltiliyor.**
  - (a) S400-20'de lamalı duvarın beklenen dayanımı artık yalnız Ry·Fy·Ag değil, **ΩE·Vn** (Denk. E3.3.3-1). Alt sınırı Ry + 0,2 (S350GD için 1,3), üst sınırı 1,8.
  - (b) "need not exceed … overstrength" tavanı doğru. Ancak programın bugünkü **D·E (D=2) değeri zaten bu tavana eşit** (Ω0 = 2 ile aynı mertebe). Yani min(ΩE·Vn, D·E) **güvenlik düzeltmesi değil, izin verilen bir ekonomi**. Program D·E ile kaldığında S400'a göre güvenli tarafta. Yalnız bu, sistem ve D değerinin TBDY'de geçerli olmasına bağlı.
  - (c) Raporun "Ry ≈ 1,25 ihtiyatlı" önerisi **S350GD için muhafazakâr** (tablo 1,1), **Fy < 340 MPa kaliteler için ise ihtiyatsız** (tablo 1,3–1,5).
  - Rapor bu yüzden "Ry, Tablo A3.2-1'den Fy'ye göre" diye düzeltilmeli. **Öncelik: yüksek** (rapor/hesap metni), **orta** (hesap ekonomisi).
- **Rapor Öneri 2 / eylem 2 kısmen düzeltiliyor.** 2l/h azaltması ve h/l ≤ 4 S400'da **kaplamalı** duvarlar içindir. Raporda bu kurallar Türk ekinden alınmış, o kaynak geçerli kalıyor. S400 §E3 lamalı duvarda en-boy oranına tavan koymaz, onun yerine h:w > 1,9:1'de **uç dikmenin tam ankastre çerçeve analiziyle zayıf eksen eğilmesine** kontrol edilmesini ister (kritik kesit hold-down üstü, Mh). 900 mm × ~2,8 m göz (h:w ≈ 3,1) bu kontrole girer, 1800 mm göz (≈ 1,56) girmez. Program iki kuralı birlikte uygulamalı: Türk eki 2l/h ve S400 §E3.4.1(b) çerçeve analizi (Denk. C-E3.4.1-1…-6). **Öncelik: yüksek.**
- **Rapor Öneri 4 / eylem 4 doğrulanıyor.** Dışmerkezlik §E3.4.2'de zorunlu. Commentary'ye göre tek yüzlü lamada e = d/2, güçlü eksen momenti × B2 (B1). Raporun "iki yüzlü X lama varsayılan olsun" önerisi S400'da **zorunlu değil**, tasarım tercihi. Tek yüzlüde e = d/2 momenti hesaba katılarak kullanılabilir. Ön germe notu doğru (§E3.4.1(c)). **Öncelik: yüksek** (dışmerkezlik), **orta** (iki yüzlü varsayılan).
- **Rapor Öneri 6 / eylem 19 doğrulanıyor.** §E3.4.1(d), raydan yatay kuvvet aktarımını veya lamaya bağlı doğrudan ankrajlı aygıtı şart koşuyor. Hold-down kalkmayı **ray gövdesinin eğilmesine** yüklememeli. Commentary kalın rayı en verimli çözüm olarak gösteriyor. **Öncelik: orta–yüksek.**
- **Rapor Öneri 8 / eylem 20 doğrulanıyor.** S400 lamalı duvar için kapalı bir ötelenme denklemi vermiyor, "principles of mechanics" diyor ve bileşenleri sayıyor. Seri yay modeli bu tarife uyuyor. **Öncelik: orta.**
- **Temel/hatıl.** S400 §E3.4.3'e göre betonarme hatılın kendisi Ω0 veya beklenen dayanımla boyutlandırılmak zorunda değil (yönetmelik aksini istemedikçe). Ankraj ve hold-down ise kapasite korumalı. Program uç dikme, hold-down ve ankraj çeliği için kapasite kuvvetini, hatıl eğilme/kesme hesabı için E'yi kullanabilir. Bunun TBDY ve TS EN 1992-4 ile çelişip çelişmediği ayrıca kontrol edilmeli (bkz. Gaps). **Öncelik: orta.**

### Gaps
- Ry/Rt'nin EN 10346 kaliteleri (S250GD…S350GD) için resmî karşılığı S400'da yok. Tabloyu Fy'ye göre uygulamak bir mühendislik eşlemesidir, birincil kaynakla doğrulanmadı.
- ASTM A653 SS50'nin Fu değeri (65 ksi) S400 PDF'inde geçmiyor. Bu değer ASTM'den bilinen bir değer, burada teyit edilmedi.
- Commentary Denk. C-E3.4.1-1…-6'nın tam yazımı PDF metninden kısmen bozuk okundu. Program koduna aktarılmadan önce C s. 37–38 (PDF 135–136) görselle kontrol edilmeli.

---

## 2. Tanınan diğer CFS yatay yük sistemleri; zikzak/kafes göz ve listede olmayan sistemler

### Takeaway
S400-20'nin tanıdığı CFS deprem sistemleri şunlar: ahşap esaslı panel (OSB/kontrplak) kaplamalı duvar (§E1), çelik sac kaplamalı duvar (§E2), yassı lamalı duvar (§E3), CFS özel bulonlu moment çerçevesi CFS-SBMF (§E4, yalnız ABD/Meksika), bir yüzü ahşap panel öbür yüzü alçı levha kaplamalı duvar (§E5, yalnız Kanada), alçı levha/lif levha kaplamalı duvar (§E6) ve Kanada'ya özgü "conventional construction" lamalı duvar (§E7). **C profil diyagonallerle (basınç + çekme) yapılan zikzak ya da kafes göz, tek parça C diyagonal dahil, hiçbir sistemde tanımlı değil.** Listede olmayan sistem için yol §A1.2.5 (eşdeğer performans), §H (ikame bileşen, AHJ onayı; Commentary FEMA P795'i öneriyor) ya da düşük depremsellikte "seismic detailing'siz" R=3 yaklaşımı. Sonuncusu ABD'de yalnız SDC B–C'de kullanılabiliyor.

### Cited Findings
- İçindekiler ve bölüm başlıkları: E1 ahşap panel kaplamalı, E2 çelik sac kaplamalı, E3 lamalı, E4 CFS-SBMF, E5 ahşap panel + alçı, E6 alçı/lif levha, E7 conventional lamalı (Kanada) (PDF 14–18) — [S400-20 İçindekiler](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary'deki R/Ω0/Cd tabloları:
  - E1 ahşap panel: taşıyıcı duvar R 6,5, Ω0 3, Cd 4; bina çerçevesi R 7, Ω0 2,5, Cd 4,5 (Tablo C-E1.2.2, C s. 14 / PDF 112).
  - E2 çelik sac: aynı değerler (Tablo C-E2.2.2, C s. 30 / PDF 128).
  - E3 lama: R 4, Ω0 2, Cd 3,5.
  - E4 CFS-SBMF: R 3,5 (§E4.2.2 kullanıcı notu, s. 41).
  - E6 alçı/diğer: taşıyıcı duvar R 2, Ω0 2,5, Cd 2; SDC E–F'de NP (Tablo C-E6.2.2, C s. 60 / PDF 158).

  — [S400-20 Commentary tabloları](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§A1.2.3.** ABD/Meksika'da SDC B veya C'de ve R=3 alındığında yatay sistem elemanları yalnız AISI S100/S240'a göre tasarlanabilir. Kullanıcı notu ve Commentary bunu ASCE 7 Tablo 12.2-1 Line H'ye bağlar: "Steel Systems Not Specifically Detailed for Seismic Resistance", yalnız SDC B/C'de izinli. SDC A'da S400 uygulanmaz (s. 1 / PDF 20; C s. 2 / PDF 100). Commentary E7: ABD'de bu tür lamalı duvarlar için "R=3, but only Seismic Design Categories A, B, and C are permitted" (C s. 62 / PDF 160) — [S400-20 §A1.2.3 + C-E7](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Kanada, Ek 1 Tablo 1.2-1** (s. 71 / PDF 90):
  - Limited ductility lamalı duvar: Rd 1,9, Ro 1,3, 20 m.
  - Conventional construction lamalı: Rd 1,2, Ro 1,3; IE·Fa·Sa(0,2) ≥ 0,35'te NP.
  - "Other Cold-Formed Steel Seismic Force-Resisting System(s)": **Rd = Ro = 1,0**, 15 m; IE·Fa·Sa(0,2) ≥ 0,35'te NP.

  Dipnot 3: lamalı sistemlerde tek yüzlü çaprazın dışmerkez etkisi sınıflandırmada ihmal edilir ama E3/E7'ye göre hesaba katılır — [S400-20 Ek 1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§E7, conventional lamalı duvar (yalnız Kanada).** Belirlenmiş enerji yutma mekanizması yok. Dayanım S100/S136'daki belirleyici sınır durumundan alınır. h:w ≤ 2:1. Ön germe ve §E3.4.1(b) ile dışmerkezlik (§E7.4) yine geçerli (s. 56–57 / PDF 75–76) — [S400-20 §E7](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§B2.** Tam yatay sistem Bölüm E'ye göre tasarlanmış bir veya daha fazla belirlenmiş deprem sistemi içermelidir. İstisna: Bölüm E sistemlerine ikame bileşen ve bağlantılar Bölüm H'ye uymalıdır (s. 13–14) — [S400-20 §B2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§A1.2.5.** "This Standard does not preclude the use of other approved materials, assemblies, structures or designs of equivalent performance" (s. 2 / PDF 21) — [S400-20 §A1.2.5](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§H.** Bölüm E sistemlerine bileşen veya bağlantı ikamesi yapı yönetmeliğine uygun olmalı ve AHJ onayına bağlıdır (s. 69 / PDF 88). Commentary H: FEMA P795 yöntemi tercih edilen ispat yoludur (C s. 72 / PDF 170) — [S400-20 §H](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- §B1.1: R, Cd, Ω0, SDC, ötelenme ve düzensizlik koşulları yapı yönetmeliğinden alınır (s. 13). §A1.2.4: yapı yönetmeliğiyle çelişkide **yönetmelik geçerlidir** (s. 1) — [S400-20 §B1.1, §A1.2.4](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)

### Inferences
- **Rapor Öneri 1 / eylem 1 için düzeltme.** Raporun varsayılan önerisi "tek parça C diyagonal (basınç ve çekme) veya iki yüzde gergili X lama". S400'a göre bunlardan **yalnız X lama (tek veya iki yüzlü, §E3 detaylarıyla)** tanınan bir sistem (R=4). Tek parça C diyagonal S400'da tanımlı değil. Bu seçeneğin dayanağı yalnız Türk eki (§6, Şekil 6.4) ve TBDY'den okunan R/D olabilir. Raporda "S400 ile uyumlu sistem" ifadesi yalnız X lama için kullanılmalı. **Öncelik: yüksek** (rapor metni).
- **Zikzak kafes göz.** Raporun "hiçbir kodda kendi R değeriyle tanımlı değil" tespiti S400-20 için **doğrulandı**. S400 çerçevesinde zikzak göz ya §A1.2.5/§H ile (deney, FEMA P795, AHJ onayı) ya da "detaylandırılmamış sistem" olarak düşük R ile kullanılabilir. ABD'de bu ikincisi R=3 ile ve yalnız SDC B–C'de; Kanada'da Rd·Ro = 1,0 ile ve orta-yüksek depremsellikte NP. Programın R=3 değeri ABD karşılığında **"deprem için detaylandırılmamış çelik sistem"** sınıfına denk düşüyor ve orada yüksek depremsellik bölgelerinde izinli değil. Türkiye'deki tasarımda bu, R=3'ün TBDY'deki dayanağının açıkça yazılmasını (rapor eylem 29) ve zikzak gözde yüksek depremsellik bölgeleri için uyarı verilmesini gerektiriyor. **Öncelik: yüksek.**
- **Lamanın tanımı.** Programdaki "X lama" seçeneği §E3 tanımına uyuyor. Uyumlu sayılması için §E3.4.1 (a)–(d) ve §E3.4.2 maddelerinin hepsi programda kontrol edilmeli.

### Gaps
- TBDY 2018 Tablo 4.1'deki hafif çelik satırları bu notun kapsamında değil (aynı klasördeki `tbdy_tablo_4_1.md`'ye bakılmalı). S400'un R=4/Ω0=2 değerinin TBDY'deki R/D ile eşleşmesi burada doğrulanmadı.
- ASCE 7 Line H için Ω0/Cd değerleri S400 PDF'inde verilmiyor.

---

## 3. Kaplamalı duvarlar (OSB/kontrplak, çelik sac): dayanım tabloları, vida aralığı, en-boy, ötelenme

### Takeaway
OSB kaplamalı "Type I" duvar (§E1) için S400-20 tablo değerleri verir. Yüksekliği kaplanmış ve iki ucunda hold-down/ankraj bulunan duvarda h/w ≤ 2 ise Vn = vn·w, 2 < h/w ≤ 4 ise 2w/h ile azaltılır. h/w > 4 hiç izinli değildir. En kısa duvar 610 mm'dir. Değerler yalnız tablodaki dikme kalınlıkları ve vida çaplarıyla geçerlidir. Tabloda "(min)" yazmayan satırlarda daha kalın dikme kullanılamaz. Programdaki 1,0–3,0 mm'lik dikmeler bu sınırla doğrudan karşılaşır. Ötelenme için dört terimli kapalı denklem vardır (Denk. E1.4.1.4-1 ve E2.4.1.4-1).

### Cited Findings
- **Tablo E1.3-1**, ahşap panel, tek yüz, nominal vn (s. 20 / PDF 39, görselle doğrulandı).
  - ABD (lb/ft), kenar vida aralığı 6/4/3/2 in.:
    - 7/16" OSB, 33 mil, No.8: 700/915/–/– (4:1'e kadar)
    - 7/16" OSB, 43 veya 54 mil, No.8: 825/1235/1545/2060 (4:1'e kadar)
    - 7/16" OSB, 54 mil, No.8: 940/1410/1760/2350 (yalnız 2:1)
    - 7/16" OSB, 68 mil, No.10: 1230/1850/2310/3080 (yalnız 2:1)
    - 15/32" Structural 1, 33/43 mil: 780/990
    - 15/32" Structural 1, 43/54 mil No.8 ve 68 mil No.10: 890/1330/1775/2190 (yalnız 2:1)
  - Kanada (kN/m), 150/100/75 mm, hepsi "43 mil (min.)", No.8, 4:1'e kadar:
    - 9 mm OSB: 9,6/14,3/18,2
    - 11 mm OSB: 9,9/14,6/18,5
    - 12,5 mm DFP: 11,6/17,2/22,1
    - 9,5 mm CSP: 8,5/11,8/14,2
    - 12,5 mm CSP: 9,5/13,0/19,4
  - Dipnot 5: yalnız "(min)" yazan kalınlıklarda daha kalın eleman ikame edilebilir.

  — [S400-20 Tablo E1.3-1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary: "thicker studs are not allowed unless specified in the table". Gerekçe, kalın dikmelerde vida kesmesi sınır durumunun öne çıkmasıdır (C s. 24 / PDF 122) — [S400-20 C-E1.4.1.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§E1.3.1.1.** h/w ≤ 2 için Vn = vn·w. Tabloda izin verilen satırlarda 2 < h/w ≤ 4 için Vn = vn·w·(2w/h). "In no case shall the height-to-length aspect ratio (h:w) exceed 4:1". Type I duvar boyu ≥ 24 in. (610 mm). Pencere yanı ayaklar (wall pier) için h:w ≤ 2:1 ve boy ≥ 610 mm (§E1.3.1.1.1). İki yüz aynı malzemeyle kaplıysa dayanımlar toplanır (§E1.3.1.1.2). Farklı malzemede toplama yapılmaz, "zayıfın tamamı" ile "güçlünün kendi yüzü" değerlerinden büyüğü alınır (§E1.3.1.1.3) (s. 18–19 / PDF 37–38) — [S400-20 §E1.3.1.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Type II (boşluklu) duvarlar.** Vn = Ca·vn·ΣLi. Ca, Tablo E1.3.1.2-1'den açıklık yüksekliği oranı ve tam yükseklik kaplama yüzdesiyle okunur, örneğin %50 kaplama ve 2/3 oran için 0,67 (s. 21 / PDF 40). Tablo değerleri en az 4 in. (100 mm) vida aralığına dayanır, kollektör tüm duvar boyunca uzanır, duvar yüksekliği ≤ 6,1 m (§E1.4.2.1). Kollektör kuvveti v = V/(Ca·ΣLi), uç kuvveti C = V·h/(Ca·ΣLi). Burada V beklenen dayanımdır ama aşırı dayanımlı yükü aşmak zorunda değildir (§E1.4.2.2, s. 25) — [S400-20 §E1.3.1.2, §E1.4.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Dayanım katsayıları.** E1 ve E2 için φv = 0,60 (LRFD), 0,70 (LSD), Ωv = 2,50 (§E1.3.2 ve §E2.3.2, s. 21–22, 32–33) — [S400-20 §E1.3.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Beklenen dayanım.** E1 ve E2 için ΩE = (1,1·vn + v_finish)/vn ≤ 1,8, v_finish ≥ 0,1·vn. Kanada'da ΩE OSB/DFP için 1,33, CSP için 1,45, çelik sac için 1,4 (§E1.3.3, §E2.3.3) — [S400-20 §E1.3.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§E1.4.1.1 tablo sistemi sınırları** (s. 22–23):
  - (a) Dikme ve ray A1003: 33/43 mil için Grade 33, 54 mil ve üstü için Grade 50.
  - (b) C dikme başlığı ≥ 41,3 mm, gövdesi ≥ 89 mm, dudağı ≥ 9,5 mm.
  - (c) Ray başlığı ≥ 31,8 mm, gövdesi ≥ 89 mm.
  - (d) Uç dikmeler ray gövdesi eğilmesine kalkma yüklemeyecek biçimde ankre edilir.
  - (e) Vida ≥ No.8, ASTM C1513.
  - (f) Kenar mesafesi ≥ 9,5 mm (ABD) veya 12,5 mm (Kanada).
  - (g) Panel içinde vida aralığı 305 mm.
  - (i) 305 mm'den dar panel kullanılmaz.
  - (j) Dikme aralığı ≤ 610 mm.
  - (k) Tüm panel kenarları elemana veya blokaja bağlanır.
  - (l) Blokaj laması ≥ 33 mil, ≥ 38 mm.
  - (p) Panel vidası No.8 (baş çapı ≥ 7,24 mm) veya No.10 (baş çapı ≥ 8,46 mm).
  - (r) "The pull-out resistance of screws is not used to resist seismic forces".

  — [S400-20 §E1.4.1.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Kapasite korumalı elemanlar (E1/E2).** Kollektörler, uç dikmeler, hold-down'lar, bağlı ankrajlar ve diğer her şey (§E1.4.1.2). Commentary'ye göre buna **taban rayı kayma ankrajları ("sill plate shear anchors")** ve sınır elemanı olarak çalışan **ray ekleri** de girer. Hold-down/ankraj tasarımında uç dikme kuvvetinin B2 ile büyütülmüş hali kullanılmalıdır (C s. 25–26 / PDF 123–124). Temeller E ile tasarlanır, Ω0 gerekmez (§E1.4.1.3) — [S400-20 §E1.4.1.2–3 + C](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ötelenme, Denk. E1.4.1.4-1** (s. 24 / PDF 43, görselle doğrulandı):
  - δ = 2vh³/(3E·Ac·b) + ω1ω2·vh/(ρ·G·t_sheathing) + ω1^(5/4)·ω2·ω3·ω4·(v/β)² + (h/b)·δv
  - SI birimlerinde: v = V/b (N/mm), E = 203.000 MPa, OSB için β = 1,91 ve ρ = 1,05, kontrplak (CSP dışı) için β = 2,35 ve ρ = 1,85.
  - ω1 = s/152,4, ω2 = 0,838/t_stud (mm), ω3 = √((h/b)/2), ω4 = 1.
  - Commentary: dört terim sırasıyla uç dikme eğilmesi, kaplama kayması, doğrusal olmayan etki ve hold-down/ankraj katkısıdır. Denklem nominal dayanımın ötesinde kullanılmamalıdır (C s. 26 / PDF 124).

  — [S400-20 Denk. E1.4.1.4-1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Çelik sac kaplama, §E2.**
  - Tablo E2.3-1 Kanada (kN/m, 150/100/75/50 mm), tek yüz, No.8 vida:
    - 0,46 mm, 43 mil, 2:1: 4,5/6,0/6,8/7,5
    - 0,68 mm, 33 mil, 2:1: 6,5/7,2/7,9/8,7
    - 0,76 mm, 43 mil, **4:1**: 8,9/10,6/11,6/12,5
    - 0,84 mm, 43 mil, 4:1: 10,7/12,0/13,0/14,0
    - Blokajlı satırlar 23,3 kN/m'ye kadar çıkıyor.
  - Bu tablodaki "Max. aspect ratio" sütununda 4:1 görünmesi PDF metin çıkarımından. Tablo görselle kontrol edilmedi.
  - Effective Strip Method (yalnız ABD/Meksika): sac 0,457–0,838 mm, vida aralığı 50,8–152 mm, h:w 1:1–4:1, Fy ≤ 345 MPa.
  - Ek koşullar: dikme blokajı dörtte bir yüksekliklerde, panel ek yerinde tek dikme (birleşim tasarlanmadıkça), Kanada'da yatay ek yok, bindirmeli blokajsız ekte ×0,70 (§E2.4.1.1, s. 33–34).
  - Ötelenme Denk. E2.4.1.4-1 aynı biçimde. Farklar: β = 1,01·(t/0,457), ρ = 0,075·(t/0,457), ω4 = √(227,5/Fy) (MPa) (s. 35–36, görselle doğrulandı).

  — [S400-20 §E2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Rasyonel analiz.** Commentary E1.3.1.1 (2020'de eklendi), vida deneylerine dayalı modelle (Buonopane vd. 2015) ahşap panelli duvar dayanımının tahminine izin verir. Commentary E1.4.1.1: tablo dışı ikameler için §H veya §A1.2.5 gerekir — [S400-20 C-E1.3.1.1, C-E1.4.1.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)

### Inferences
- **Rapor Öneri 9 / eylem 21 için eklenecekler.** OSB seçeneği eklenirse program şunları yapmalı:
  - (i) Tablo E1.3-1 değerlerini φ = 0,60 ile kullanmalı. Kanada satırları SI ve "43 mil (min)" olduğu için daha kalın dikmeye izin veriyor. 9 mm OSB, 150 mm vida aralığında 9,6 kN/m nominal, φVn = 5,76 kN/m (LRFD φ = 0,6; LSD'de 0,7). Bu Türk tasarımına en kolay uyarlanan satır.
  - (ii) h/w > 2'de 2w/h azaltmasını yapmalı, h/w > 4'ü reddetmeli, en kısa boyu 610 mm almalı. Bu kurallar Türk eki kuralıyla aynı yönde.
  - (iii) Dikme 43 mil (1,09 mm) altındaysa uyarı vermeli. Programın 1,0 mm Hekim dikmesi Kanada satırlarında bu minimumun altında kalıyor, ABD'de yalnız 33 mil satırı uygun.
  - (iv) Dikme aralığı ≤ 610 mm olmalı. Türk eki için ≤ 625 mm.
  - (v) Vida çekip-çıkarma dayanımı deprem hesabında kullanılmamalı.
  - (vi) Ötelenme Denk. E1.4.1.4-1 ile hesaplanmalı.
  - (vii) Hold-down ve uç dikme ΩE·Vn (≤ 1,8·Vn) ile ya da Ω0·E ile boyutlanmalı, ikisinden küçüğü alınabilir.

  **Öncelik: orta.** Rapor bunu "ekleme" olarak almalı.
- Avrupa OSB/3 ürünleri S400 tablolarında yok. Tablo değerlerini kullanmak bir eşleme kabulü olur. Rasyonel analiz yolu (C-E1.3.1.1) veya deney gerekir. Bu durum raporda açıkça yazılmalı.

### Gaps
- Tablo E2.3-1 (çelik sac) görselle doğrulanmadı. Metin çıkarımında satır ve sütun hizası güvenilir göründü, yine de en-boy sütunu teyit gerektiriyor.
- Kaplama G modülü değerleri S400'da verilmiyor. Commentary APA/AISI S240'a yönlendiriyor olabilir, bu kontrol edilmedi.

---

## 4. Diyafram, kollektör ve ankraj; aşırı dayanımlı deprem etkisi

### Takeaway
S400-20 Bölüm F diyaframı enerji yutan eleman saymaz. Diyafram ve diyafram kuşakları yapı yönetmeliğinin yükleriyle tasarlanır. **Kollektörler ise yatay sistemin beklenen dayanımıyla tasarlanır, ama aşırı dayanımlı deprem etkisini aşmak zorunda değildir.** Rijit/esnek zarf yaklaşımı Kullanıcı Notu ile açıkça öneriliyor. Ankraj bulonu, pul ve beton ankraj tasarımına dair hiçbir hüküm yok. Ankrajlar yalnız "capacity protected component" olarak geçiyor.

### Cited Findings
- **§F1.2.** Diyaframlar atalet kuvvetlerini toplayıp dağıtır, enerji yutan mekanizma değildir (F3.5 hariç). **§F1.3.** Diyafram rijit, yarı rijit veya esnek diye yönetmeliğe göre sınıflanır. **§F1.3.1 Kullanıcı Notu:** önce rijit, sonra esnek diyaframla hesap yapıp kötü olanı almak "a conservative approach". **§F1.3.2:** yönetmelik istiyorsa aşırı dayanımlı yük etkisi dikkate alınır (s. 58 / PDF 77) — [S400-20 §F1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary F1.3: esnek diyaframda burulma dağılımı gerekmez, rijit diyaframda yönetmeliğe göre kütle-rijitlik merkezi farkından doğan burulma dahil edilir (C s. 63 / PDF 161) — [S400-20 C-F1.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§F1.4.1.** Ahşap panel (F2) ve trapez sac (F3/S310) dışındaki diyaframların dayanımı mekanik ilkelerle bulunur (vida dayanımı + kaplama kayması). Commentary F1.1 çelik sac, beton ve "other approved materials" diyaframlara izin verir. Kalıp hükümleri yalnız ahşap panel için var (s. 58–59; C s. 63–64) — [S400-20 §F1.4](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§F2.3.** "The required strength for collectors shall be determined from the expected strength of the seismic force-resisting system, but need not exceed the seismic load effect including overstrength". Diyafram ve kuşaklar yönetmelik yükleriyle tasarlanır (s. 59 / PDF 78). §B3 Kullanıcı Notu aynı kuralı yineler (s. 14) — [S400-20 §F2.3, §B3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§F2.4.1.1.** Ahşap panel diyaframda en-boy oranı blokajlıda ≤ 4:1, blokajsızda ≤ 3:1. Kiriş aralığı ≤ 610 mm. Vida No.8 (≤ 54 mil) veya No.10. Tablo F2.4-1 (s. 60–61). **§F2.2.1 / §F2.5:** R > 3 ise ek şartlar uygulanır. Rijit diyaframlı açık cepheli yapılarda açık cepheye dik uzunluk ≤ 7,62 m, tek katta en-boy < 1:1; ötelenme tolere edilebiliyorsa ≤ 3:2. Panel genişliği ≥ 610 mm (s. 62 / PDF 81) — [S400-20 §F2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§B1.2.** "Seismic load effects shall be resolved through a complete lateral force-resisting system using a continuous load path to the foundation" (s. 13). Commentary B1.2, yük yolunun diyafram, kuşak, kollektör, hold-down ve ankrajları içermesini ister (C s. 6) — [S400-20 §B1.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **§A4.** Proje çizimlerinde şunlar gösterilmelidir: (a) deprem sisteminin adı, (b) deprem sistemine ait elemanlar ve bağlantılar, (c) diyafram ile sistem arasındaki bağlantı detayları (s. 10 / PDF 29) — [S400-20 §A4](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- Commentary B1.4: ASCE 7 §12.10.2.1 yalnız tümüyle hafif çerçeve kaplamalı duvarla desteklenmeyen yapılarda kollektörler için amplifiye yük ister. S400 yine de kollektörlerin beklenen dayanımla tasarlanmasını şart koşar (C s. 7, C s. 25) — [S400-20 C-B1.4, C-E1.4.1.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **Ankraj ve pul.** S400-20 metninde "anchor bolt", "washer" (vida başı dışında) veya ACI 318 Bölüm 17'ye atıf **yok** (metin taraması). Ankrajlar yalnız kapasite korumalı eleman listesinde geçiyor (§E1.4.1.2, §E2.4.1.2, §E3.4.2). Type II duvarlarda tam yükseklik kaplanmış bölgelerdeki taban rayına v kadar düzgün yayılı kalkma ankrajı gerekir (§E1.4.2.2.3, §E2.4.2.2.3) — [S400-20](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)

### Inferences
- **Rapor Öneri 7 / eylem 8 doğrulanıyor.** Kollektör ve üst ray, min(beklenen dayanım, Ω0·E) ile kontrol edilmeli. Dayanak §F2.3 ve §B3. Rapordaki NIST atfı yerine doğrudan S400-20 §F2.3 ve §E3.4.2 yazılmalı. Diyafram ve diyafram kuşağı için E (aşırı dayanımsız) yeterli. Programın üst raylarına hem kuşak hem kollektör rolü düşüyorsa iki talebin büyüğü alınmalı. **Öncelik: yüksek.**
- **Diyafram zarfı.** Programın rijit/esnek zarf + burulma yaklaşımı §F1.3.1 Kullanıcı Notu ile **birebir doğrulanıyor**. Raporda atıf olarak bu madde kullanılabilir. **Öncelik: düşük** (yalnız atıf).
- **Ankraj.** S400 ankraj göçme modlarını ele almıyor. Raporun TS EN 1992-4 ile ilgili Öneri 24'ü S400'la çelişmiyor ve bu boşluğu dolduruyor. S400'dan gelen tek şart, ankraj ve hold-down'ın kapasite korumalı olması. Ayrıca kaplamalı duvarlarda taban rayı kayma ankrajlarının da kapasite korumalı sayılması (C-E1.4.1.2). Bu yüzden programın M12 ray ankrajları (≤ 1200 mm) da min(ΩE·Vn, Ω0·E) ile kontrol edilmeli. Rapora **ek** olarak yazılmalı. **Öncelik: orta.**
- Proje çizimlerinde §A4 gereği "deprem sistemi: X lamalı duvar (S400 §E3)" ya da "kafes göz (S400 dışı)" ibaresi ve diyafram-duvar bağlantı detayı gösterilmeli. **Öncelik: orta** (çizim/antet notu).

### Gaps
- Ankraj için aşırı dayanım ya da süneklik şartı (ASCE 7 / ACI 318 §17.10 veya TBDY karşılığı) S400 kapsamı dışında. Bu not bunu doğrulamıyor.
- CFS çerçeveli ve çelik sac kaplamalı çatı diyaframı için S400'da tablo yok. Dayanım §F1.4.1'e göre mekanik ilkelerle hesaplanmalı, ötelenme kuralı da verilmemiş.

---

## 5. S400-15/S1-16 ile S400-20 arasındaki önemli farklar

### Takeaway
Lamalı duvar sisteminin geometri ve detay şartları (§E3.4.1 a–d, dışmerkezlik, Ry/Rt tablosu) iki baskıda aynı. Değişenler şunlar: (1) beklenen dayanım tanımı, (2) "capacity protected component" teriminin getirilmesi, (3) yönetmelikle çelişki hükmü (§A1.2.4), (4) ESM kalınlık üst sınırının kaldırılması, (5) çıplak trapez sac diyaframının (F3) eklenmesi. Rapordaki NIST/Structure Magazine atıfları S400-15'e dayandığı için bölüm numaraları ve beklenen dayanım ifadeleri S400-20'ye göre güncellenmeli.

### Cited Findings
- **S400-15 §E3.3.3:** "The expected strength … shall be Ry·Ag·Fy", yani lama kuvveti olarak (s. 38 / PDF 59). **S400-20 §E3.3.3:** ΩE·Vn, ΩE = (Ry·Vn/w + v_finish)/(Vn/w) ≤ 1,8, v_finish ≥ 0,2·Vn/w. Duvar kayması olarak tanımlanmış ve kaplama katkısı eklenmiş (s. 39) — [S400-15](file:///C:/Users/BEYKENT/Desktop/AISI-S400-15-wS1-16.pdf); [S400-20](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **S400-15/S1-16 §E1.3.3:** ahşap panelli duvarda ABD için ΩE = **1,8 sabit**. S400-20: (1,1·vn + v_finish)/vn ≤ 1,8, v_finish ≥ 0,1·vn. Commentary B3.3'e göre 2016'da üst sınır max(φΩ0, 2 − φ) oldu, 2020'de "more precise method" geldi (C s. 8–9) — [S400-15 §E1.3.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-15-wS1-16.pdf); [S400-20 C-B3.3](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **S400-15 §E3.4.2** başlığı "Required Strength … for Seismic Force-Resisting System" ve kapasite korumalı elemanları tek tek sayıyor. Kural aynı: beklenen dayanım, ama yük kombinasyonundaki aşırı dayanımlı yükü aşması gerekmez. Dışmerkezlik cümlesi de aynı. S400-20'de başlık "Capacity Protected Components" oldu. Kural §B3'e taşındı ve terim tanımlandı (Önsöz: "capacity protected component, is introduced to eliminate repetitive list") — [S400-15 §E3.4.2](file:///C:/Users/BEYKENT/Desktop/AISI-S400-15-wS1-16.pdf); [S400-20 Önsöz s. iii](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)
- **S400-15 §E3.4.1 (a)–(d)** metni S400-20 ile aynı: Method 1/2/3, Denk. E3.4.1-1/-2, 1,9:1 çerçeve analizi, ön germe, ray/ankraj (S400-15 s. 38–39) — [S400-15 §E3.4.1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-15-wS1-16.pdf)
- **Tablo A3.2-1** (sac Ry/Rt) iki baskıda aynı — [S400-15 Tablo A3.2-1](file:///C:/Users/BEYKENT/Desktop/AISI-S400-15-wS1-16.pdf)
- **S400-20 Önsöz'deki diğer değişiklikler:**
  - §A1.2.4: yönetmelikle çelişkide yönetmelik geçerli.
  - Yığma/beton duvar ötelenme sınırı artık yönetmeliğe atıfla belirleniyor.
  - Commentary E1.4.1.2 ve E3.4.2'ye ikinci mertebe (B1/B2) açıklaması eklendi.
  - ESM sonucu birim boy başına veriliyor ve dikme/ray kalınlığı üst sınırı kaldırıldı. S400-15'te 33–54 mil aralığı vardı, S400-20'de "minimum 33 mil".
  - F3 (çıplak trapez sac diyafram) eklendi.

  (s. iii / PDF 4; S400-15 ESM sınırı metin taramasıyla görüldü) — [S400-20 Önsöz](file:///C:/Users/BEYKENT/Desktop/AISI-S400-20.pdf)

### Inferences
- Rapordaki "beklenen dayanım = Ry·Fy·Ag" ifadesi S400-15 tanımı. S400-20'ye göre duvar düzeyinde ΩE·Vn kullanılmalı. Bu değer kaplama varsayımıyla en az (Ry + 0,2)·Vn ediyor, yani biraz **daha büyük**. Program beklenen dayanım yolunu seçerse S400-20 formülünü kullanmalı. **Öncelik: orta.**
- Rapordaki "§E3.4.1" atfı iki baskıda da geçerli. "§E3.4.2 required strength" atfı S400-20'de "§B3.4 + §E3.4.2 capacity protected" diye güncellenmeli. **Öncelik: düşük.**

### Gaps
- S400-15 Commentary'si bu karşılaştırmada ayrıntılı okunmadı. Yalnız standart maddeleri karşılaştırıldı.

---

## Özet: rapor kalemleri için düzeltme ve ekleme tablosu

| Rapor kalemi | S400-20 dayanağı (sayfa) | Sonuç | Programa/rapora değişiklik | Öncelik |
|---|---|---|---|---|
| Öneri 1 / eylem 1 (varsayılan çapraz) | §E3 kapsam, §A2.1 "strap" (s. 7, 37–41); §A1.2.5, §H (s. 2, 69) | **Düzeltir** | S400'un tanıdığı tek çapraz sistem yassı lamalı X (§E3, R=4). Tek parça C diyagonal ve zikzak göz S400 dışında. Raporda "S400 uyumlu" ifadesi yalnız X lama için kullanılmalı | Yüksek |
| Öneri 1 (R=3 dayanağı) / eylem 29 | §A1.2.3 (s. 1), C-E7 (C s. 62), Ek 1 Tablo 1.2-1 (s. 71) | **Ekler** | R=3 ABD'de "detaylandırılmamış" sistem karşılığı, yalnız SDC B–C'de izinli. Kanada'da "Other" Rd·Ro=1,0, yüksek depremsellikte NP. Zikzak gözde yüksek depremsellik uyarısı verilmeli | Yüksek |
| Öneri 2 / eylem 2 (en-boy) | §E3.4.1(b) (s. 40); C-E3.4.1 (C s. 36–38); §E1.3.1.1 (s. 18–19) | **Düzeltir ve ekler** | 2l/h ve 4:1 sınırı S400'da kaplamalı duvar kuralı (Türk eki kuralı ayrıca geçerli). Lamalı duvarda h:w > 1,9 ise tam ankastre çerçeve analizi + uç dikmenin hold-down üstü kesitinde bileşik kontrol gerekir | Yüksek |
| Öneri 3 / eylem 3 (kapasite tasarımı) | §B3, §B3.4 (s. 14–15); §E3.3.3 (s. 39); §E3.4.2–3 (s. 40–41); Tablo A3.2-1 (s. 9) | **Kısmen düzeltir** | Kural: min(ΩE·Vn, Ω0·E). ΩE = (Ry·Vn/w + v_f)/(Vn/w), aralığı [Ry + 0,2; 1,8]. Programın D·E'si tavana eşit, güvenli. Ry Fy'ye göre tablodan alınmalı (≥ 340 MPa'da 1,1; altında 1,3–1,5). "1,25" değeri düşük kaliteler için ihtiyatsız. Hatıl (temel) için Ω0 gerekmez | Yüksek |
| Öneri 4 / eylem 4 (dışmerkezlik) | §E3.4.2 (s. 41); C-E3.4.2 (C s. 38–39); §E3.4.1(c) | **Doğrular** | Tek yüzlü lamada e = d/2, güçlü eksen momenti × B2. İki yüzlü lama zorunlu değil. Ön germe zorunlu | Yüksek / orta |
| Öneri 5 / eylem 18 (net kesit) | §E3.4.1(a), Denk. E3.4.1-1/-2 (s. 40); C (C s. 35–36) | **Doğrular ve ekler** | S350GD'de oran 1,20 (sınırda), An/Ag > 0,833. S250–S320GD tablo değerleriyle başarısız: kupon deneyi, kaynak (Method 1) veya deney (Method 3) gerekir. Ara dikmeye 1 vida | Yüksek |
| Öneri 6 / eylem 19 (ray ankrajı) | §E3.4.1(d) (s. 40); C-E1.4.1.2 "sill plate shear anchors" (C s. 25) | **Doğrular ve ekler** | Kalkma ray gövdesinin eğilmesine bırakılmamalı. Yatay kuvvet ray veya doğrudan ankrajlı aygıtla aktarılmalı. Ray ankrajları kapasite korumalı sayılmalı | Orta–yüksek |
| Öneri 7 / eylem 8 (kollektör) | §F2.3 (s. 59); §B3 notu (s. 14); §B1.2; §A4 | **Doğrular** | Kollektör = min(beklenen dayanım, Ω0·E), diyafram ve kuşak = E. Rapor atfı NIST yerine S400-20 olmalı | Yüksek |
| Öneri 8 / eylem 20 (ötelenme) | §E3.4.4 (s. 41); C-E3.4.4 (C s. 39) | **Doğrular** | Lama, uç dikme, hold-down, ankraj ve vida kayması toplamı. C-E3.4.1-3 gerçek ötelenme için kullanılmaz | Orta |
| Öneri 9 / eylem 21 (OSB/sac) | §E1, Tablo E1.3-1 (s. 18–25); §E2 (s. 26–37) | **Ekler** | Tablo, φ = 0,60, 2w/h, h/w ≤ 4, ≥ 610 mm, "(min)" kalınlık kuralı, dikme aralığı ≤ 610 mm, pull-out yasağı, Denk. E1.4.1.4-1 | Orta |
| Diyafram zarfı (program) | §F1.3.1 Kullanıcı Notu (s. 58) | **Doğrular** | Atıf eklenmeli | Düşük |
| Ankraj, pul | S400'da hüküm yok | Boşluk | TS EN 1992-4 önerisi (Öneri 24) S400 ile çelişmiyor | — |
