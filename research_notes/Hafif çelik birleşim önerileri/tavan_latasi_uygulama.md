# Hafif çelik makas altında tavan taşıyıcı detayı — uygulama araştırması

Tarih: 2026-11-29. Kapsam: tek katlı LGS prefabrik. Mevcut detay: makaslar 1,2 m aralıkta, alt başlıklar arasına 600 mm aralıkla Ω 25x35x15x0,55 lata konuyor, her parça iki ucundan 2+2 adet L40x40x1,5 bağlantı köşebendiyle bağlanıyor (yaklaşık 4 köşebent ve 16 vida/parça). Kullanıcı latayı alt başlığın ALTINA almayı reddetti, çünkü iç duvarlar alt başlık altına kadar çıkıyor.

## 1. Kaynaklardan elde edilen bulgular

**Direkt vidalanan tavan alt başlığı yanal olarak tutar, asma tavan tutmaz.**
- MiTek GN-34: alt başlığa doğrudan vidalanan furring kanalı vida noktalarında yanal tutma sağlar. Ayarlı askıya asılan ya da başlığın yanına geçmeli (snap-on) kelepçeyle tutturulan kanal tutma sağlamaz; bu durumda kalıcı alt başlık bağları gerekir. Bazı eyaletlerde direkt vidalı alçıpan tavanın alt başlığı tuttuğu varsayılır. https://www.mitek.com.au/wp-content/uploads/2021/05/GN-Guideline-34.pdf
- ICC-ES ESR-1774 (ahşap kafes kiriş): alt başlık, tavan doğrudan başlığa uygulanırsa ya da lata aralığı ≤ 24 in (610 mm) ve tavan yükü ≤ 5 psf ise çekme elemanı olarak tasarlanabilir. https://icc-es.org/wp-content/uploads/report-directory/ESR-1774.pdf
- TrusSteel (soğuk şekillendirilmiş çelik): rüzgâr emmesi alt başlıkta basınç oluşturuyorsa başlık tutulmalı; pratik kural CFSBCSI'ya uymak ya da her panel noktasında tutmak. Tutma kuvveti eleman eksenel kuvvetinin en az %2'si. https://trussteel.com/?p=581
- AISI S240'taki ≤ 3,05 m ve S230 F3.5'teki ≤ 2,44 m değerlerini web'de doğrulayamadım. Standart metninden kontrol edilmeli.

**Alçıpan ve lata aralıkları.**
- 12,5 mm (1/2 in) tavan alçıpanı için taşıyıcı aralığı en fazla 24 in, yani yaklaşık 600 mm (ASTM C1395 ve C840, GA-216). https://gypsum.org/?p=13897 · https://www.buildgp.com/wp-content/uploads/2018/12/ToughRock-Span-24-Ceiling-Board-Submittal.pdf
- Stratco çelik tavan latası: en fazla 1200 mm açıklık (en az iki açıklık sürekli olmak şartıyla), en fazla 600 mm aralık. Her mesnette, her flanştan bir adet 10x16 HH matkap uçlu vida. https://www.stratco.com.au/siteassets/pdfs/steel_framing_ceiling_batten.pdf
- BRANZ (Steelformers latası): mesnetler arası 1200 mm sürekli, tek açıklıkta en fazla 900 mm. 10 mm alçıpanda lata aralığı en fazla 450 mm. https://www.branz.co.nz/documents/5330/1143_2025.pdf
- Studco direkt bağlantı: 28 mm kanalda klips aralığı en fazla 1200 mm, 16 mm kanalda en fazla 900 mm. https://irp.cdn-website.com/d407a8c6/files/uploaded/Studco-Ceilings-Design-Manual-Vol-3.2_0323.pdf
- Rondo 311D çift klipsi, alt başlıklar düzgün değilse direkt vida yerine kullanılır. https://www.rondo.com.au/media/2766/tech-brief_76.pdf
- FRAMECAD Structure yazılımında "Ceiling Batten Spacing" (makas altı lata aralığı) ve "ceiling tie" (alt başlık bağ aralığı) ayarları var. Yani sistem üreticisi lata ve bağı makas tasarımına dahil ediyor. https://knowledgehub.framecad.com/hubfs/Knowledge%20Base%20Assets/Manuals/FRAMECAD%20Structure%20Reference%20Guide.pdf?hsLang=en

**Bölme duvar ile tavanın buluşması.**
- Avustralya uygulamasında latalar genellikle makasın altında sürekli gider ve bölme duvar başlığı latalara bağlanır. QBCC denetimi bu tutmalarda yaygın uygunsuzluk buldu ve metal lataya çakma çiviyle bağlantıyı destekleyen test bulamadı. https://www.workshop.bunnings.com.au/discussion/342263/how-to-install-a-plasterboard-wall-with-steel-roof-trusses · https://www.jcu.edu.au/cyclone-testing-station/documents/QBCC-Technical-Feature-Restraints-for-internal-partition-walls-01Nov16.pdf
- Bölme duvar kirişe sıkıştırılmaz; tepesinde sehim başlığı ya da yarıklı (slotted) bağlantı kullanılır. https://nhbc-standards.co.uk/6-superstructure-excluding-roofs/6-3-internal-walls/6-3-10-construction-of-steel-framed-partitions/ · https://www.premierguarantee.com/media/4837/pg-deflection-heads-avoiding-accidental-loading-of-non-loadbearing-internal-partitions.pdf
- Duvar makasa paralelse yarıklı sehim rayı ya da makas aralarına nogging (Las Vegas detayında 48 in, yani yaklaşık 1,2 m aralıkla blokaj) kullanılır. Duvar makasa dikse başlık makas altında kalır. https://www.woodworks.org/resources/detailing-non-bearing-wood-partition-walls-below-floor-or-roof-framing/ · https://files.lasvegasnevada.gov/building-safety/NonBearing-Wood-Stud-Partition-Detail.pdf
- Makas aralığı 600 mm olan sistemlerde (İngiltere'de makaslı çatılar, ABD'de 24 in) tavan alçıpanı alt başlığa doğrudan vidalanır, ayrıca lata kullanılmaz. https://www.premierguarantee.com/insite/truss-rafters-and-attic-trusses · https://nhbc-standards.co.uk/6-superstructure-excluding-roofs/6-10-light-steel-framing/6-10-4-structural-design-of-load-bearing-floors-and-walls/

Türk LGS firmalarına ait yayımlanmış bir tavan detayı bulamadım. Knauf TR'de omega/TC profil ve agraf asma tavan sistemleri var, ancak makasa bağlantı detayı yok. https://knauf.com/tr-TR/p/urun/tc-profil-60-27-0-60-10107_0253

## 2. Seçenekler (iç duvar tepesi çakışmasız olanlar)

| # | Detay | Bağlantı elemanı | Artı | Eksi |
|---|---|---|---|---|
| A | Makas aralığını 600 mm'ye indir; OSB ve alçıpan doğrudan alt başlığa | Lata yok, köşebent yok | En yaygın uygulama; alt başlık tavanla sürekli tutulur | Makas sayısı iki katı (çelik ve montaj artar) |
| B | **Ara tavan kirişi + üst kuşak (strongback)**: iki makasın tam ortasına, makasa paralel C100 ara kiriş; alt yüzü alt başlıkla aynı kotta. Ara kirişler ve alt başlıkların ÜSTÜNE dik yönde C/U kuşak (strongback) | Her kesişimde 2 vida, kuşak flanşından kiriş ve başlık üst flanşına; köşebent yok | Alt yüz düz; duvar makasa dik de paralel de olsa ara kiriş ya da başlık altına oturur; taşıyıcı aralığı 600 mm | Ara kiriş açıklığı kuşak aralığıyla sınırlı; kuşak çatı içinde yalıtımla çakışabilir |
| C | Alt başlık arasındaki lata uç kulaklı ve flanşı kesik: makine C89/C100 "nogging" gibi üretir, kulak alt başlık gövdesine bindirilir | Uç başına 1–2 vida (parça başına 2–4); köşebent yok | Mevcut düzeni korur; makinede tek işlemle üretilir | Parça sayısı aynı kalır; kesme/bükme işlemleri artar (Howick/FRAMECAD makine özelliği kaynakta doğrulanmadı) |
| D | Latalar alt başlık altında sürekli, iç duvar tavan bittikten sonra yapılır ve başlığı latalara/makasa vidalanır | Kesişim başına 2 vida (Stratco) | En az vida | Kullanıcı reddetti; duvar yüksekliği lata kadar düşer |

## 3. Önerilen detay: B (ara kiriş + üst kuşak)

- Makaslar 1200 mm aralıkta kalır. Her iki makasın tam ortasına (makastan 600 mm) makasa paralel **ara tavan kirişi C100x50x1,0** konur. Alt yüzü alt başlık alt yüzüyle aynı kotta olur. Kirişin uçları dış duvar başlığına oturur ve 2 vidayla bağlanır.
- **Üst kuşak:** C100x50x1,0 (ya da U100 ray) makaslara dik yönde, alt başlık ve ara kiriş üst flanşının üstünde, **≤ 2,4 m aralıkla** (ön değer). Her kesişimde **2 adet 4,8 mm matkap uçlu vida** kullanılır; köşebent yoktur. Kuşak hem ara kirişi asar hem de alt başlığı yanal tutar ve ICC/S230'daki ≈ 2,4–3 m tutma aralığını karşılar.
- **Tavan kaplaması:** OSB 11 mm, uzun kenarı taşıyıcılara dik, ve 12,5 mm alçıpan. Taşıyıcılar arası 600 mm olur (alçıpan sınırı). Vida aralığı alçıpan sisteminin tablosuna göre alınır (genelde kenarda ~200 mm, ortada ~300 mm). Bu yoğun vidalama alt başlığı da sürekli tutar.
- **İç duvarlar:** Makasa dik duvarın sehim rayı alt başlıklar ve ara kirişlerin altına vidalanır (her kesişimde 1 vida, yarıkta). Makasa paralel duvar ya başlık ya ara kiriş altına denk getirilir; denk gelmiyorsa iki taşıyıcı arasına ≤ 1,2 m aralıkla C nogging konur (uç başına 2 vida).
- **Ön boyut kontrolü (doğrulanmalı):** Ara kiriş kuşaklar arasında ≤ 2,4 m açıklığa sahip. Yük: OSB + alçıpan ≈ 0,15 kN/m², taşıma genişliği 0,6 m, yani ≈ 0,1 kN/m. C100x1,0 için bu açıklıkta sehim sorun olmaz. Kuşak her kesişimde ara kiriş tepkisini makaslara aktarır, bu da makasa 1,2 m'de ≈ +0,09 kN/m ek yük demektir. Makas hesabında tavan yükü zaten bulunuyor; dağılım değişir, toplam değişmez.
- **Vida sayısı karşılaştırması** (örnek 10 m x 12 m, makaslar 12 m yönünde aralıkla dizili, açıklık 10 m):
  - Mevcut: 9 makas aralığı x (10/0,6 ≈ 17 lata) = 153 parça; 612 köşebent; ≈ 2450 vida.
  - Öneri B: 9 ara kiriş x 10 m ve 5 kuşak x 12 m. Kesişim sayısı yaklaşık 5 x 19 = 95, yani ≈ 190 vida; ara kiriş uçlarında ≈ 36 vida daha. Toplam ≈ 230 vida, köşebent sıfır.

**Alternatif sıralaması:** C (en küçük program değişikliği; parça başına 16 vida ve 4 köşebent yerine 2–4 vida), sonra A (en basit detay, en fazla çelik), sonra D (yalnızca duvar düzeni değişirse).

## 4. Açık noktalar

- AISI S240 ve S230 maddelerinin sayısal değerleri standart metninden teyit edilmeli. Türk yönetmeliğinde (RG 33256 ekleri) tavan latası ya da alt başlık tutma hükmü ayrıca taranmalı.
- Kuşak aralığı ve ara kiriş kesiti statik hesapla kesinleştirilmeli; rüzgâr emmesinde alt başlık basınca girer.
- Ara kiriş ile kuşak, çatı yalıtımını (12 cm taş yünü) kuşak hattında sıkıştırır. Taş yünü kuşakların arasına serilir.
