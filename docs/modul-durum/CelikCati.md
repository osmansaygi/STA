# Çelik çatı statik hesap raporu (CelikCati)

- Klasör: `CelikCati/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). GesRaporu'nun DwgBilgi/DwgKapak/PdfYazici/Tablolar/Girdi dosyaları bağlantıyla derlenir (değiştirilmez). AutoCAD gerekmez.
- Kısayol: masaüstü "Çelik Çatı Raporu.lnk" → `CelikCati/bin/Uygulama/CelikCati.exe` (Release oraya kopyalanır).
- Kullanıcı tanımı: mevcut betonarme çatı döşemesi üstüne yerinde kaynaklı, basit ama düzgün kutu profil çatı projesi; montaj/parça paftası İSTENMİYOR. Örnekleri: `PR_A_CATI.dwg` (kendi basit çizimi — düzen bundan alındı), `ENS_CEL_SU.dwg` (StaSteel, fazla detaylı), `CELIK CATI.dwg` (tek eğimli GES taşıyıcı).

## 2.0 (24.11.2026) — kırma çatı motoru
- `CatiYuzey.cs`: eşit eğimli çatı yüzeyi = saçak çokgeninin düz iskeleti. Dik açılı çokgende yükseklik = eğim × en yakın saçağa L∞ uzaklık (avlu = delik). Dış köşeden 45° kırım, iç köşeden dere, karşılıklı saçak ortasında mahya; kalkan kenar hesaba katılmaz (beşik = 2 saçak, tek eğimli = 1 saçak). Kırık çizgileri düzlem çiftlerinin kesişimi taranarak çıkarılır, 5 mm ızgaraya oturtulur; sonuç önbelleklenir.
- `MimariCati.cs`: mimari çatı planından saçak çokgeni — 45° çizgilerin uçlarında yatay+düşey çizgi başlayan noktalar köşedir (dış/iç), köşeler yatay/düşey çizgi izlenerek kapatılır (çizgi kesintisi %40 kaplamaya kadar köprülenir, kırımı çizilmemiş köşede tek yöne dönülür). Uyum = mimarideki köşegenlerin hesaplanan kırım/dere ile örtüşme oranı. Plan gerekirse döndürülür.
- `Geometri.cs` (PR_A_CATI düzeni): dikme ızgarası (saçak köşeleri + kırık uçları zorunlu, aralar eşit bölünür), her yüzeyde mertekler ızgara çizgisinde eğim yönünde, kırım/dere/mahya boyunca mertek kesitinde kiriş, aşıklar saçağa paralel ve tüm çatıda aynı kotta (halka). Dikme boyu = mertek alt kotu − levhalar; boy < 8 cm ise mesnet pabucu (MP).
- Hesap (ÇYTHYE 2016 YDKT): aşık → mertek (aşık tepkileri gerçek konumda tekil yük; en uzun mertek esas) → kırım/dere/mahya kirişi (A = a·L/2) → dikme → taban levhası/ankraj (ACI 318 koni, döşeme kalınlığı) → kaynak. Saçakta mertek alt kotu ≤ 15 cm ise üçgen sistem: dikme mafsallı (K=1), rüzgar TS 498 kapalı yapı katsayıları (1,2·sinα−0,4 / −0,4); daha yüksekse konsol dikme (K=2,1) + TS EN 1991-1-4 Tablo 7.6 sundurma katsayıları.
- Çizim: çelik çatı planı (mimari altlık, akslar, eğim okları, B1/K1/D1/M1/A1 pozları), dikme ve ankraj planı (S tipi + h), en yüksek noktadan iki kesit, perspektif, 4 detay, notlar, metraj, antet. DWG AC1032.
- Form: çatı tipi (kırma/beşik/tek eğimli), saçak çokgeni metin kutusu (mimariden dolar, elle düzeltilebilir), kaplama katmanları kataloğu (33 malzeme), anlık oranlar, önizleme; mahya > 5 m uyarısı (PAİY md. 40).

## Doğrulama (24.11.2026)
- Release 0 hata 0 uyarı → `bin/Uygulama`.
- `--yuzey <dwg> <png>`: Adem Taflı (artı planlı kırma, uyum %100), Eskişehir enstitü (avlulu 2 blok, 24 düzlem, 47 kırık, uyum %94 — fark yükseltilmiş hacimlerin kestiği yerlerde). PNG ile mimariye bindirilerek görsel kontrol.
- `--test`: 18×12 kırma, 12×9 beşik, 10×6 tek eğimli (konsol dikme), Adem Taflı ve Eskişehir mimarisi → PDF + DWG; pafta PNG'leri ve rapor sayfaları görsel kontrol.
- AutoCAD 2027 Core Console: üretilen DWG açıldı, AUDIT 0 hata (3200 nesne). Canlı AutoCAD'de kullanıcı denemedi.

## Açık / sınırlar
- Mimaride aynı pafta içindeki alçak ek çatılar (Adem Taflı'da 4 köşe) ve yükseltilmiş hacimlerin kestiği saçaklar otomatik çıkmaz; durum satırında bildirilir, çokgen elle düzeltilir.
- Eğik (dik açılı olmayan) saçak, farklı eğimli yüzeyler, çatı penceresi/baca kasnakları yok.
- Izgara çizgileri saçak girintilerinde 80–100 cm'ye kadar yaklaşabiliyor (sadeleştirme yok).
- Dikme ayaklarının alttaki kiriş/kolon akslarına oturtulması statik projeden okunmuyor (pafta notu var).
- Mertek ve aşık parça boyları (kesim listesi) verilmez; metraj profil bazında toplamdır.

## 2.1 (25.11.2026) — gizli dere + ters eğimli parapet bandı, kesit kotları
- Sorun (Oruç Reis A blok): mimaride iç içe çokgenler (parapet dışı, gizli derenin iki kenarı) vardı; içteki "avlu" sayılıp çatı yalnız kenar bandına kurulmuştu.
- `MimariCati`: çokgen çatı mı avlu mu → dışbükey köşelerinde köşegen içeri gidiyorsa çatı. İç içe çatı çokgenlerinde dıştaki çatı alanı, içtekiler "iç saçak hattı" (`IcSacaklar`). Köşegen ucu köşeye tam değmiyorsa 30 cm içindeki yatay–düşey köşe kullanılır (çift çizgili kırımlar).
- `CatiYuzey`: iç saçak hattı her iki yanına da yükselen saçaktır (içeri asıl çatı, dışarı parapet bandı); iç içe iki iç saçak arası düz dere tabanıdır. Dış kenarlar yüksek kenar olur, kenar boyunca aşık konur. Girdi: `CatiGirdi.IcSacaklar`; formda "ic:" ile başlayan satır.
- Kesit kotları: `MimariYerlesim.Kotlar` "+26.65(MAHYA)", "(SAÇAK)", "(PARAPET)" etiketlerini okur; saçakta çatı başlangıç kotu = (mahya − saçak) − eğim × saçak–mahya mesafesi (0–1,20 m dışındaysa UYUŞMAZLIK notu). Oruç Reis: mahya 26,65 − saçak 23,90 = 2,75 m, %25 → başlangıç 0,55 m; hesaplanan mahya kesitle aynı.
- Kırma çatıda dikmeler saçak kotundan bağımsız mafsallı kabul edilir (`Mafsalli = Kirma || Z0 ≤ 0,15`).
- Doğrulama: Release 0 hata; Oruç Reis --yuzey uyum %99, --test PDF+DWG; plan ve B-B kesiti PNG ile mimari kesitle karşılaştırıldı. Adem Taflı, Eskişehir, 18×12 kırma yeniden koşuldu (değişmedi).
- Açık: parapet bandı asıl çatıyla aynı eğim ve başlangıç kotuyla hesaplanır (kesitteki +24,60 parapet kotuyla eşleştirilmez; hesaplanan ≈ +0,96 m, mimari +0,70 m). Dere genişliği içinde taşıyıcı yok.

## 2.2 (25.11.2026) — parapet bandına ayrı eğim ve kot
- `CatiGirdi.BantEgimYuzde` (0 = çatı eğimi) ve `BantBaslangic` (dere kenarında mertek alt kotu); formda "Parapet bandı eğim % / kot". `CatiYuzey.Bantta`, `DMaxBant`; `Geometri.Z` bantta kendi eğim/kotunu, derede alçak kotu kullanır.
- `KotlariUygula`: parapet kotundan bant üst kotu tutturulur — önce çatı eğimiyle başlangıç kotu çözülür, eksi çıkarsa 10 cm başlangıçla eğim hesaplanır. Oruç Reis: genişlik 1,65 m, %25, dere kenarı 0,29 m → parapet +0,70 m (kesitle aynı).
- Hesaba esas mertek asıl çatıdan seçilir (bant mertekleri hariç). Release 0 hata; Oruç Reis ve 18×12 kırma yeniden koşuldu, B-B kesiti görsel kontrol.
- 2.1'deki "parapet kotu eşleşmiyor" açığı kapandı.

## 2.3 (25.11.2026) — kayıtlı proje yenileme, gerçek kesitli perspektif
- Hata: kayıtlı proje girdisi yüklenince saçak çokgeni mimariden yeniden okunmuyordu (eski "kenar bandı" çokgeni kalıyordu). Artık çokgen, eğim ve kotlar her DWG okumasında mimariden yenilenir; yalnız kullanıcı çokgeni elle düzelttiyse (`CatiGirdi.CokgenElle`) kayıtlı hali korunur.
- Perspektif: elemanlar tek çizgi yerine gerçek kutu kesitiyle (genişlik × yükseklik, 12 kenar), dikmeler kare kesit + taban levhası, döşeme kalınlığıyla; 1:50.
- DAĞITIM UYARISI: program açıkken Release derlemesi `bin/Uygulama`'ya kopyalanamıyor (MSB3021, sessiz uyarı) → kullanıcı eski sürümü görür. Teslimden önce `tasklist | grep CelikCati` ile kontrol et; açıksa kullanıcıdan kapatmasını iste, sonra yeniden derle ve `bin/Release` ile `bin/Uygulama` DLL zamanlarını karşılaştır.
- Durum: 2.3 `bin/Uygulama`ya dağıtıldı (25.11 00:40; DLL `bin/Release` ile aynı).

## 2.4 (25.11.2026) — kullanıcının 11 maddelik çizim düzeltmesi
1. Perspektif: gizli çizgi kaldırma (kutu yüzlerine karşı kenar kırpma + derinlik; ekran ızgarası hızlandırma). Önizlemede yalnız perspektif/pafta seçiliyken çalışır.
2. Gizli dere: oluk şeridinde ve kenarlarında profil yok (iç saçak hattına kiriş konmaz; kesitte şerit boş).
3. Çatı bölgesi kenarındaki (saçak, parapet, dere kenarı) dikmeler taşıdığı eleman boyunca 20 cm içeri (`Geometri.DikmeKenarPayi`); kırığa saplanmayan mertek uçlarına dikme eklenir.
4. Kesitte aşıklar ve mertek kesiti eksene dik çizilir; perspektifte aşık/mertek kutuları çatı normaline göre.
5. Kesitte aşık eksen aralıkları eğik ölçülendirilir.
6. İlk aşık ekseni mertek ucundan 5 cm + b/2 içeride (`AsikKenarPayi`); aralık mahyaya kadar eşit bölünür; yüksek kenar aşığı da aynı payla.
7. Katmanlar BEYKENT tablosuna çekildi (KOLON/KIRIS/KOLON ISMI/KIRIS ISMI/AKS */OLCU/YAZI/KESIT ISMI/KOT YAZI/DOSEME SINIRI/TARAMA/IZDUSUM + ASIK, CELIK LEVHA, ANKRAJ, MIMARI ALTLIK); yazı stili "YAZI (BEYKENT)" (bahnschrift).
8. Antet: örnek "CELIK CATI.dwg" antetinin aynısı (575×300, SheetView/SHEETSUMMARY-10/30/35/TEXT-175, logo `LogoVeri.cs`); pafta çerçeveleri SheetViewOut / SHEETSUMMARY-50 / SheetView; sağ sütunda tablolar + antet.
9. Kotlar: kesitlerde döşeme üstü, mahya, parapet mutlak kotu (döşeme kotu = kesitteki SAÇAK kotu → `BinaYuksekligi`).
10. Akslar Plan düzeninde: balon r=20, yazı 20, dört yanda, 120 cm taşma, AKS OLCU ölçüleri.
11. Aşıklar kırım/derede gönye birleşir (planda uç köşeleri kırık hattına kesilir).
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` = `bin/Release` (program kapalıydı); Oruç Reis, 18×12 kırma, beşik, tek eğimli, Adem Taflı --test hatasız; Oruç Reis DWG AutoCAD 2027 Core Console AUDIT 0 hata (28800 nesne); plan köşesi, B-B kesiti, perspektif ve antet PNG ile kontrol edildi.

## 2.5 (25.11.2026) — çizim uyumu düzeltmeleri
- Aşık aralığı artık kullanıcının girdiği eğik değerle birebir (eşit bölme kaldırıldı); artan pay mahya tarafında, son aşık mahyadan ≥ 12 cm.
- `Geometri.ZUc`: çubuk uç kotları uçtan içeride iki noktadan uzatılır (bölge sınırında — dere kenarı, saçak — yanlış kot alınıp kırım merteği dikmelerin içine giriyordu).
- Kesit: mertek/mahya parçaları gönye (üst doğruların kesişimi) ile birleşir; dikme üstü mertek alt çizgisini izler (mertek açısında kesim).
- Perspektif: dikme üst yüzü mertek açısında; aşık uçları kırım/derede düşey kırık düzlemine gönye; eğik uçlu yüzler üçgenlenerek gizli çizgi hesabına girer.
- Plan (üstten görünüş): aşıklar tam, mertek/kırım/mahya kirişlerinin aşık altındaki, dikmelerin kiriş/aşık altındaki kısımları çizilmez (`GorunenCiz`).
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` = `bin/Release`; Oruç Reis, 18×12 (a=61 cm), beşik, tek eğimli, Adem Taflı hatasız; Oruç Reis DWG AutoCAD 2027 AUDIT 0 hata; kesit mahya birleşimi, plan, perspektif kırım birleşimi PNG ile kontrol.

## 2.6 (25.11.2026) — DWG açılışı ve standart pafta
- DWG model sekmesinde açılır (TILEMODE=1, CTAB=Model), INSUNITS örnek paftadaki gibi; açılış görünümü tüm paftayı kapsar.
- Pafta Plan ID kalıp/temel antetiyle aynı: SheetViewOut yüksekliği 4500 cm (SheetView 4400), sığmazsa 500 cm adımlarla büyür; görünüşler yukarıdan aşağı sütunlara dizilir, pafta sağa uzar (1:50 betonarme paftaların yanına konabilir).
- Perspektif büyük çatılarda standart ölçeğe (1:75…1:500) küçültülür, başlıkta ölçek yazar.
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` güncel; Oruç Reis (18871 × 4500) ve 18×12 (3970 × 4500) üretildi; Core Console 2027: TILEMODE=1, CTAB=Model, AUDIT 0 hata.
- Home şeridindeki yerli panellerin kaybolması CelikCati'den kaynaklanmıyor olabilir (DWG şeride dokunmaz); canlı AutoCAD'de doğrulanmadı.

## 2.7 (25.11.2026) — sürekli aşık, depremsiz hesap, form
- Aşık sürekli kiriş: her aşık hattı kestiği mertek / kırım / dere elemanlarında mesnetli (≤ 30 cm yakın mesnetler tek), uçlarda konsol olarak rijitlik yöntemiyle çözülür; tüm hatların zarfı (M, V, R, sehim) kullanılır (`CatiHesap.SurekliKiris`, `AsikSureklilik`). Doğrulama: 2 açıklık 0,125 / R 1,25 / δ 0,0054; 3 açıklık 0,100 / R 1,10 / δ 0,0069 (wL⁴/EI).
- İç merteğe gelen aşık yükü: mertek üzerindeki en büyük aşık tepkisi / (w · mertek aralığı) oranıyla büyütülür (Oruç 1,15; 18×12 1,22). Aşık–mertek kaynağı gerçek tepkiyle.
- Sonuç: Oruç Reis, 12×9 beşik, 10×6 tek eğimli ve 18×12 kırmada RH60x40x2.5 aşık yeterli (önceden RH80x40x2 öneriliyordu).
- Deprem kaldırıldı: Y6/Y7 kombinasyonları, kolon deprem kuvveti, rapor 4.4 deprem bölümü, TBDY atıfları, formdaki SDS satırı. `CatiGirdi.Sds` uyumluluk için duruyor (kullanılmıyor).
- Form: "Kar yükü (kontrol)" satırı (Sk, μ1, s kN/m² ve kg/m²); Geometri'de "Mimari altlık (çatı planında)" Çizilsin / Çizilmesin (`CatiGirdi.MimariAltlik`).
- Düzeltme: parapet / yüksek kenar aşığının içeri kaydırma yönü (kenara paralel deneme yüzünden aşık kenar çizgisinde kalıp yanlara kayıyordu).
- Pafta notu 12: aşık ekleri tam nüfuziyetli küt kaynak, mesnetten ~L/5, şaşırtmalı.
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` güncel; Oruç Reis, 18×12, beşik, tek eğimli --test hatasız; rapor sayfası ve form ekran görüntüsü kontrol edildi. Canlı kullanımda denenmedi.

## 2.8 (25.11.2026) — farklı eğimli yüzeyler
- Form: önizleme "Çatı planı"nda yüzeye tıklanır (Ctrl+tık çoklu), "Eğim %" girilip Uygula / Genel eğime döndür / Tümünü sıfırla. Seçili yüzey turuncu, farklı eğimli yüzeyler yeşil boyanır. Kayıt `CatiGirdi.YuzeyEgimleri` (yüzey = saçak çizgisi eksen, C, yükselme yönü); proje kaydıyla saklanır. Parapet bandı eğimi ayrı satırdan.
- Geometri: ağırlıklı düz iskelet — yükseklik = tanα · min(w·uzaklık), w = yüzey eğimi / genel eğim. Kırımlar 45°'den sapar, mahya dik yüzeye doğru kayar (18×12 kırmada uçlar %45 → mahya 4–14 m; 12×9 beşikte bir yüz %45 → mahya y = 3,60). Aşık plan aralığı yüzeyin eğimine göre, mertek / kırım boyu ve eğik alan yerel eğimle.
- Hesap: yük bileşenleri eğime bağlı olduğundan her farklı eğim için hesap yapılır, en büyük kullanım oranını veren eğim esas alınır (`CatiHesap.HesapEgimleri`, `Geo.HesapEgimYuzde`); raporda eğimler ve esas eğim yazılır. Geometri değişip artık olmayan yüzey kayıtları dikkate alınmaz.
- Test: `CATI_YUZEY="eksen,C,işaret,eğim|…"` (--test), `CATI_EKRAN_YUZEY="x,y,eğim|…"` (--ekran, piksel dönüşümüyle tıklama).
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` güncel; değişiklik yokken Oruç Reis sonuçları aynı (aşık 0,807, mertek 0,893); 18×12 kırma ve beşik kontrol örnekleri beklenen kırım / mahya konumunu verdi; form ekran testinde seçim ve boyama doğru. Canlı kullanımda denenmedi.

## 2.9 (25.11.2026) — mahya kotu aşık üstü hattından
- Mimari kesitteki mahya kotu artık aşık üstünden geçen hattın mahyadaki kesişimi kabul edilir (önceden mertek altı). `CatiGirdi.MahyaKotu` (döşeme üstünden, m; 0 = saçak kotundan); verilmişse saçaktaki mertek alt kotu `Z0 = MahyaKotu − (h_mertek + h_aşık)/cos α − tanα·Dmax` ile hesaplanır, kesit değişince (öneri) kendiliğinden güncellenir. Tutmazsa saçak döşemeye oturtulur ve not düşülür.
- Form: Geometri'de "Mahya kotu, aşık üstü (m)" satırı; mimariden okunur. Bu durumda "Saçakta mertek alt kotu" hesaplanan değeri gri gösterir. Özet ve rapor mahyayı aşık üstü (ve mertek altı) verir; kesit kotu "MAHYA (aşık üstü)".
- Oruç Reis: kesit mahya +26,65 → DWG kesitlerinde +26.65 (aşık üstü); mertek altı mahya 2,75 → 2,56 m, saçakta 0,55 → 0,37 m. Hesap oranları değişmedi (kolon 0,438 → 0,408).
- Parapet bandı üst kotu eskisi gibi (mertek altı = kesitteki parapet) bırakıldı.
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` güncel. Canlı kullanımda denenmedi.

## 2.10 (25.11.2026) — köşe aksları ve parapet bandı yüzey eğimi
- Aks yerleşimi: birbirine yakın isteğe bağlı aks koordinatlarından (gizli derenin iki kenarı 5,86 / 6,36 gibi) çatı ortasına yakın olan seçilir. Önceden soldan sağa seçim bir yanda dış, öbür yanda iç kenarı aldığı için sol-üst ve sağ-alt köşede dikme/mertek düzeni bozuluyordu; şimdi dört köşe simetrik (Oruç: GX 6,36 … 69,36, GY 7,47 … 25,07).
- Parapet bandının dış eğimli yüzeyleri de formda seçilip eğimlendirilebilir (`YuzeyEgim.Bant`; oran bant eğimine göre). "Genel eğime döndür" bant yüzeyinde bant eğimine döner.
- Ağırlıklı geometri: nokta yalnız kendi bölgesini sınırlayan iç saçak hattına bakar (gizli derenin karşı kenarı karışmaz); içbükey köşede uzantı ve dik düzlemden yüksek olanı alınır (dere yönü eğimlere göre). Eşit eğimde sonuç değişmez.
- Sürekli aşık: uçtan ≤ 15 cm dışarıdaki kenar merteği de mesnet sayılır (bant köşesinde dere kenara kayınca parapet aşığı 2 m konsol çıkıyordu).
- Test: `CATI_GIRDI=<json>` (kayıtlı form girdisi), `CATI_ONERME=1` (kesit önerisi yapılmaz); `CATI_YUZEY` 5. alan `b` = bant yüzeyi.
- Doğrulama: Release 0 hata; kullanıcının Oruç girdisiyle dört köşe görsel olarak simetrik; kuzey bant %40 ile kırık ve düzlemler doğru, tüm elemanlar yeterli. Program açık olduğu için `bin/Uygulama`ya kopyalanamadı (MSB3021) — kapatılınca yeniden derlenmeli.

## 2.11 (25.11.2026) — Plan ID / Yardımcı çizim standardı
Referans: Oruç Reis A blok statik paftası (`OR_A_SU_20261124.dwg`) ve `Ortak/BeykentStil/BeykentStilAyar.cs`.
- Ölçüler gerçek `DimensionLinear` nesnesi: `OLCU AKS 50 (BEYKENT)` (yazı 12), `OLCU PLAN 50 (BEYKENT)` (yazı 10), `OLCU DETAY 50-10 (BEYKENT)` (DIMLFAC 0,2 — 1:10 detay ×5). Ortak değerler: eğik tik 3, DIMEXO 3, DIMEXE 6, DIMGAP 2, DIMTAD üstte, DIMDEC 1, DIMRND 0,5, yazı rengi 7, stil `YAZI (BEYKENT)`.
- Aks: tek çizgi, `AKS CIZGISI` katmanı DASHED (0,5/−0,25), LTSCALE 10; `IZDUSUM` de DASHED. Aks uzantısı 200 cm; aks ölçüleri dört yanda, balon merkezinden toplam 55 cm, ara ölçüler 75 cm içeride; ölçülen değer (yazı elle değil).
- Kesit kotu: ters dolu üçgen 24 × 12 cm, `KOT CIZGISI` katmanında; kot yazısı 10.
- Görünüş başlıkları "A-A KESİTİ (1:50)" biçiminde, 20 boy, altı çizgisiz, `YAZI` katmanında.
- Etiket kılavuzları `ETIKET CIZGISI (BEYKENT)`, etiket yazısı 12; dikme isimleri Plan ID kolon düzeninde (sağ alt köşeden 10 cm sağ / 22 cm aşağı, ikinci satır 18 cm altta), 12 boy.
- 1:10 detaylar `IC ANTET` çerçevesi + `IC OLCEK` şeridi (yan/alt 15, yükseklik 32), şerit yazısı `TEXT-175` 20 boy (ad solda, ölçek sağda).
- Antet tabloları `ANTET CIZGI / ANTET YAZI / ANTET BASLIK 1-2 (BEYKENT)` katmanlarında (eski "Metraj Tablosu" katmanları kalktı).
- Önizleme ve PDF: ölçü nesnesi aynı geometriyle (tik, uzatma, yazı) çizilir; kesikli katmanlar kesikli kalemle.

## 2.12 (25.11.2026) — kullanıcı geri bildirimi: ölçü, yazı, dikme-aks, perspektif, antet
- Aks ve plan ölçüleri mm (çizim birimi cm; stil DIMLFAC 10, ondalıksız). Ölçü tanım noktası (DXF 10) ikinci uzatma çizgisi üzerinde — önceki sürümde AutoCAD'de çapraz çizgi çıkıyordu. ACadSharp ölçü bloğunda DIMLFAC'ı uygulamadığından ölçü yazısı mm değeriyle verilir.
- Yazı stili `YAZI (BEYKENT)`: ACAD XData'da TrueType aile adı "Bahnschrift Light Condensed" (Plan ID ile aynı; yalnız dosya adı düz Bahnschrift açıyordu).
- Ortalı / sağa yaslı yazılar tek satırlık MTEXT (TEXT'in hizalı konumu açılışta güncellenmiyordu, aks balonu yazıları kayıktı). MTEXT ve ölçü bloğu yazılarında satır aralığı stili "en az" (ACadSharp varsayılanı AUDIT hatası veriyordu).
- Dikme–aks: gizli derenin dış köşesindeki dikme dere boyunca çapraz içeri alınır; kenardan 20 cm kaydırılan dikmelerin çoğunun bulunduğu ızgara hattı o konuma taşınıp mertek/dikme yerleşimi yeniden kurulur. Çizim aksları `Geo.AksX/AksY` = ızgara + ızgara dışı dikme sıraları (≥ 3 dikme); akslar dikme merkezlerinden geçer. Oruç Reis: dikmelerin tamamı aks hatlarında.
- Dikme etiketi `(h=…)` mm. Perspektif başlığı "PERSPEKTİF (ÖLÇEKSİZ)". 1:10 detay şeridi, ad ve ölçek çakışmayacak genişlikte.
- Antet: kullanıcının `CELIK ANTET.dwg` dosyası `Varliklar/celik_antet.dwg` olarak gömülü (`CelikAntet`); sağ sütun tabloları ve antet DWG'ye birebir kopyalanır (logo bloğu patlatılır), önizleme/PDF'de aynı öğeler çizilir. Doldurulan alanlar: kod (DWG dosya adı), başlık, ölçek 1:50 - 1:10, tarih, sayfa, çelik sınıfı. Şablondaki başka projeye ait deprem / zemin değerleri "—". Çeliğe özgü notlar, tasarım yükleri, kesitler ve metraj çizim alanında ayrı tablo.
- ACadSharp notları: LwPolyline/Hatch `ApplyTransform` yok, `Clone()` LwPolyline köşe listesini paylaşır, TextEntity ötelemesinde hizalama noktası taşınmaz — `CelikAntet.Tasi` bunları elle yapar.
- Doğrulama: AutoCAD 2027 Core Console — TILEMODE 1, LTSCALE 10, 289 ölçü (blokları var), AUDIT 0 hata; PNG çıktıda aks ölçüleri mm, balon yazıları ortalı, antet şablonla aynı, dikmeler akslarda. Kırma / beşik / tek eğimli testleri yeterli.

## 2.13 (25.11.2026) — ölçü bloğu Plan ID ile birebir
- Ölçü bloğu ACadSharp `UpdateBlock` yerine `DwgYazici.OlcuBlogu` ile Plan ID paftasındaki yapıda kurulur: uzatma çizgileri (DIMEXO 3 → DIMEXE 6), ölçü çizgisi, 45° tik (±DIMTSZ 3) ölçünün katmanında ByLayer; yazı ölçüye paralel MTEXT `\A1;…`, renk 7, `YAZI (BEYKENT)`, ortası çizgiden DIMGAP + yazı/2 (düşeyde solda); Defpoints noktaları; blok isimsiz (Anonymous — yoksa AUDIT hatası).
- Aks ölçülerinde ölçülen noktalar ölçü çizgisi üzerinde (Plan ID gibi), uzatma çizgisi plana doğru 3 cm çıkıntı. Ölçü değeri mm (stil DIMLFAC 10, entity yazısı boş = ölçülen).
- Kesit: döşeme / eğim notu aks balonlarının altına alındı (aks ölçü satırıyla çakışıyordu), başlık 75 cm altta.
- Doğrulama: AutoCAD 2027 Core Console AUDIT 0 hata; PNG çıktıda düşey ölçü yazıları 90° ve çizginin solunda, tikler Plan ID ile aynı. Release dağıtıldı.

## 2.14 (25.11.2026) — çapraz, kot / kesit sembolü, ilk aşık kotu, toplu eğim, mertek birleşimleri, kenet
- Çapraz: formda "Kolon ankraj planı" önizlemesinde dikme aks hattına tıklanır (tekrar tık kaldırır, "Çaprazları sil"); `CatiGirdi.CaprazHatlari`, `CaprazProfil` (vars. R40x2), `CaprazTekli` (vars. tekli; X seçilebilir). Hattaki komşu dikmeler arası her göze çubuk; uçlar dikme yan yüzünde, ayaktan ve tepeden 20 cm içeride, düşey kesik (dikme ≥ 0,70 m). Tekli: kısa dikmenin ayağından uzun dikmenin tepesine.
- Çapraz hesabı: doğrultu başına H = q·(1,0·A_silüet + 0,04·A_çatı) + dikme rüzgarının yarısı, gözlere eşit; F = V·d/L, Fv = V·h/L. Tekli: çekme ve basınçta F, KL = d; X: çekme F, basınç F/2, KL = d/2; narinlik 200 / 300. İki doğrultuda çapraz varsa dikmeler tutulu (K = 1, moment yok), Fv dikme eksenel kuvvetine, V ankraj kesmesine eklenir. Kesit önerisi çapraz profilini de seçer. Rapor 8.1, metraj Ç1.
- Çizim: dikme planında hat + X işareti + Ç1 pozu; çaprazlı her hattan ek kesit (C-C, D-D…), plana Plan ID kesit işareti; kesitlerde çubuklar, perspektifte kutu.
- Kesit işareti Plan ID `DrawKesitEtiketDxfStyle` ile aynı (R 20 daire KESIT, harf 20 KESIT ISMI, √2R üçgen, kesikli kesit çizgisi); kesit başlıkları KESIT ISMI katmanında.
- Kot sembolü BEYKENT standardı (NETLOAD/YATAY_KOT.dwg): R 6,52 daire, sağ üst + sol alt çeyrek dolu (DWG'de katı tarama), çizgi 40 cm / ±8,70.
- Kesitte dikme etiketi dikmenin dışında (boy mm), örnek mertek (B1 / M1) ve aşık (A1) pozu.
- `CatiGirdi.IlkAsikKotu`: ilk aşık üst kotu verilirse çatı yüksekliğini o belirler (mahya kotundan önce); özet ilk aşık ve mahya kotunu gösterir. Yüzey panelinde "Tümüne uygula" (toplu eğim: genel + bant, yüzeye özel eğimler silinir). Önizleme genişletildi (%50).
- Mertek birleşimleri: mertek / kırım uçları taşıyıcının (mahya > kırım, dere > mertek ya da sürekli geçen eleman) yüzünde gönye kesilir (iki kırımlı düğümde her kenar kendi yanındaki yüzde); perspektifte yüze kadar kısaltılır. Yeni 1:10 detay "MERTEK – MAHYA / KIRIM".
- Kaplama kataloğu: alüminyum, galvaniz/boyalı çelik, paslanmaz kenet sac; kenet klips + ızgara payı.
- Doğrulama: AutoCAD 2027 AUDIT 0; PNG çıktıda kesit C-C tekli çaprazlar, uç kesimleri, mahya düğümü, detay; Oruç (6 hat) çapraz R50x2 %97, kırma / beşik / tek eğimli testleri yeterli.

## 2.15 (25.11.2026) — bacalar / çatıyı kesen hacimler, büyük önizleme
- `CatiGirdi.Delikler` (CatiDeligi: x0,y0,x1,y1, Baca), `DelikPayi` (vars. 0,10 m), `DelikElle`. Mimariden otomatik (`DelikBul.Mimariden`: uçları köşelerde buluşan dört dik parça, 0,2–6 m, çatı içinde, iç içe olanlardan dıştaki; kısa kenar ≤ 1,2 m baca); formda metin listesi ("baca: x0,y0; x1,y1" / "hacim: …"), "Mimariden bul", plan önizlemesinde Shift+tık (iki köşe ekler, içine tık siler).
- Geometri: açıklık = nesne + pay; aşık / mertek / kırık gövdesi (yarım genişlik) açıklığa girmeyecek şekilde kesilir; açıklıkta dikme yok. Kesilen mertek ucuna açıklığın 10 cm dışında dikme. Baca: yan çerçeveler aşık profili (açıklık dışında, komşu sağlam aşıklara ≤ 2 m); daha uzunsa / hacimde yan çerçeve mertek profili, uç ve ara dikmeler (≤ ızgara). Kenar aşığı (yakınında sağlam aşık yoksa). Çerçeveler sürekli aşık analizinde mesnet.
- Hesap "Delik (baca) çerçevesi": yan çerçeve basit kiriş, w = q·L_aşık/2 (+ öz ağırlık), açıklık aşıklar / dikmeler arası. Rapor 7.2, metraj BÇ / BY.
- Çizim: planda nesne (çarpı), pay sınırı kesikli, etiket (BACA 600x400 (çevre payı 100 mm)), çerçeveler; perspektifte çerçeveler ve nesne kutusu (çatının 0,6 m üstüne).
- Form: girdiler | önizleme sürüklenebilir ayraç (önizleme %54), "⛶ Büyüt" (girdileri gizler), "Tamamı"; tekerlekle imleç çevresinde yakınlaştırma, sağ tuşla kaydırma; tüm seçimler yakınlaştırılmış görünümde de çalışır. Önizleme boyut değişiminde yeniden çizim BeginInvoke ile (olay içinde çizim yerleşimi bozuyordu).
- Doğrulama: Oruç Reis mimarisinden 30 delik (29 baca + 1 çatı çıkışı) okundu; tüm elemanlar yeterli (çerçeve %74); AutoCAD 2027 AUDIT 0, PNG çıktıda baca ve çıkış çerçeveleri; kırma / beşik testleri yeterli. Release dağıtıldı.

## 2.16 (25.11.2026) — tam ekran, sekmeli giriş, seçim modları
- Form her zaman tam ekran açılır. Girdi grupları sekmelerde (Proje / kapak, Yükler, Geometri, Kesitler, Kolon ayağı ve ankraj, İlave ekler); başlığın parantez içi kısmı sekmenin üstünde açıklama. Girdi paneli ekranın ~%34'ü (420–620 px).
- Önizleme araç çubuğunda "Tıklayınca:" seçim modu: Yüzey eğimi seç / Çapraz hattı seç / Baca-delik ekle-sil. Çapraz çatı planında da (önceden yalnız kolon ankraj planı) dikme aks hattına tıklanarak seçilir; seçili hatlar önizlemede kırmızı kesikli. Delik modu Shift'siz tıkla çalışır; ilk köşe turuncu noktayla işaretlenir.
- Merdiven evi notu: Eskişehir örneğinde merdiven evi saçak çokgeninin dışında kaldığı için delik olarak bulunamıyor ("12 köşe kapalı saçak çokgenine bağlanamadı"); geçici çözüm saçak çokgenini düzeltip hacmi delik moduyla eklemek.
- Kullanıcının elle hazırladığı K_BLG_CELIK_CATI_20261106.dwg (Bilgehane) karşılaştırma için incelendi: 196 kolon R80x4 tüm aks kesişimlerinde (aks 2,50–2,75 m, köşe kolonları 45°), mertek RH120x80x3 aks hatlarında, aşık RH60x40x3 ~1,21 m, PL8x160 + 4 M12 (Ø13, kenar 27 mm, ankraj 200 mm), kotlar 13,25 / saçak 13,55 / mahya 14,70.
- Doğrulama: Release 0 hata 0 uyarı, `bin/Uygulama` = `bin/Release` (program kapalıydı); --ekran görüntüsünde tam ekran, sekmeler, seçim modu doğru. Çapraz / delik tıklamaları canlı denenmedi.

## 2.17 (25.11.2026) — çatı kenarına oturan merdiven evi, delik birleştirme, her dikmeden aks, RH çapraz
- Bilgehane (Desktop\Drawing2.dwg) A-A kesitinde görünen yangın merdiveni + asansör çekirdeği (485×595 cm, +15.95) çatı kenarını / parapeti 20 cm aşıyordu; `DelikBul.Mimariden` tüm köşelerin çatıda olmasını istediği için reddediyordu. Yeni kural: merkez çatıda, en az iki köşe çatıda / kenarda, taşan köşeler kenardan ≤ 0,60 m. Oruç Reis'te algılama sayısı değişmedi (33).
- Açıklık çatı kenarını aşıyorsa hacim yan çerçevesi kenarda biter (`CatidaKal`), çatı dışına kenar aşığı konmaz. Yan çerçeve uç dikmeleri kesilen mertek uç dikmeleriyle aynı hizada (v0 − B/2 − 0,10); kesilen kırım / dere uç dikmesi 15 cm içindeyse eleman doğrultusunda çerçeve hattına kaydırılır (ayrı aks oluşmaz).
- `DelikBul.Birlestir`: arası < 0,50 m olan baca / hacimler kapsayan tek açıklık (arasına eleman atılmaz); hem mimariden okumada hem geometride uygulanır. Bilgehane'de merdiven evi + yanındaki şaftlar: 5700×5950 tek çatı çıkışı.
- Akslar: ızgara hatları + ızgara dışındaki her dikme sırası (3 cm içindekiler tek aks; önceki ≥ 3 dikme şartı kaldırıldı). Balonlar birbirine değiyorsa 40 cm kademelerle dışarı (`BalonKati`, plan ve kesit); kesit işaretleri / notlar taşma kadar dışarı.
- Çapraz profil listesi kare ve dikdörtgen (RH) kutu birlikte, ağırlık sırasıyla (RH zaten katalogdaydı ama listenin sonundaydı); hesap zayıf eksen yarıçapıyla (RH60x40x3 tekli denendi, %90).
- Doğrulama: Release 0 hata; Bilgehane (14 delik → birleşik 10) tüm elemanlar yeterli; AutoCAD 2027 AUDIT 0; plan PNG'de çıkış, çerçeveler, kademeli balonlar kontrol edildi. Program kapatıldıktan sonra Release dağıtıldı (`bin/Uygulama` = `bin/Release`).

## 2.18 (25.11.2026) — delikler her okumada mimariden yenilenir
- Hata: kayıtlı projede `DelikElle = true` ise program DWG açılışında mimariden yeniden okumuyor, eski listeyi yüklüyordu (Drawing2'de merdiven evleri yine görünmedi). Ayrıca kayıtsız yeni DWG açılınca önceki projenin bacaları / çapraz hatları yeni projeye taşınıyordu (Adem Taflı'ya Bilgehane bacaları geçmişti).
- Düzeltme (`AnaForm.DelikleriBul`, `BlokUygula`): her DWG / plan okumada mimariden yeniden bulunur; elle eklenmiş olup mimaridekilerle çakışmayan açıklıklar korunur. Kayıtsız yeni projede delik ve çapraz listesi sıfırlanır.
- Not: Bilgehane'de merdiven evi aşıkları 1–2 açıklıklı parçalara böldüğünden RH60x40x2.5 aşıkta sehim %107 (16,0 / 15 mm); "Yeterli en hafif kesitleri öner" RH60x40x3 (%87) seçer. 2.17'deki "tüm elemanlar yeterli" bu öneri uygulanmış haliyle idi.
- Test kancaları: `CATI_EKRAN_BEKLE` (ms, gecikmeli hesap bitsin), `CATI_EKRAN_GIRDI` (formdaki girdiyi JSON + oran özetini yazar). `--test` öneriyi uygular; ham girdi için `CATI_ONERME=1`.
- Doğrulama: --ekran Drawing2 (kayıtlı proje) → iki çatı çıkışı önizlemede; Release 0 hata, program kapalıyken dağıtıldı (`bin/Uygulama` = `bin/Release`).

## 2.19 (25.11.2026) — boş açılış, yeni projede temiz girdi, birleşik açıklıkta nesneler ayrı
- Açılışta önceki proje yüklenmez (yalnız hazırlayan firma / mühendis korunur); proje DWG okununca kendi kaydından gelir. Kaydı olmayan DWG okununca girdi baştan kurulur (`YeniGirdi`): baca, çapraz hatları, yüzey eğimleri, kotlar, kesitler önceki projeden taşınmaz.
- Bacalar listede ve çizimde ayrı kalır; 50 cm'den yakınlar yalnız geometride tek açıklık (`Geometri.DelikNesneleri` = tek tek nesneler, `Delikler` = yapısal açıklık). Planda nesneler çarpı + ad (ortak açıklıktakiler içte, küçük yazı), ortak açıklık kesikli sınır + "ORTAK AÇIKLIK 5700x5950 (aralar < 50 cm …)"; perspektifte nesne kutuları ayrı.
- Test kancası `CATI_EKRAN_ONCE` (önce başka DWG yükler; taşınma testi).
- Doğrulama: Drawing2 → K_BLG ardışık yüklemede ikinci projede çapraz / delik / yüzey eğimi boş; Bilgehane planında merdiven evi yanındaki iki baca (850x700, 850x600) görünüyor; AUDIT 0; Release dağıtıldı.

## 2.20 (25.11.2026) — çelik çatıya özel ölçü stili adları
- `Cizim.OlcuAks/OlcuPlan/OlcuDetay`: "CELIK CATI OLCU AKS 50 (BEYKENT)", "CELIK CATI OLCU PLAN 50 (BEYKENT)", "CELIK CATI OLCU DETAY 50-10 (BEYKENT)" (önceki Plan ID adlarıyla aynıydı; aynı çizime alınınca aynı adlı farklı DIMLFAC'lı stillerle karışıyordu). Değerler değişmedi.
- Doğrulama: AutoCAD 2027 Core Console -DIMSTYLE listesinde yalnız Standard + üç yeni ad; AUDIT 0.

## 2.21 (25.11.2026) — rüzgar TS EN 1991-1-4 seçeneği, hesap gözden geçirme
- `CatiGirdi.RuzgarTS498` (false = TS EN 1991-1-4, varsayılan), `RuzgarHizi` vb,0 = 28 m/s (resmî Türkiye haritası bulunamadı; il / Millî Ek değeri kullanıcı kontrol eder), `AraziKategorisi` 0–IV (vars. II). Form: Yükler sekmesi "Rüzgar yönetmeliği", "EN: vb,0 / arazi kat.".
- `Ruzgar.cs` (`EnRuzgar`): qp(z) = [1 + 7Iv]·½ρvm², vm = cr·vb, cr = kr ln(z/z0), co = cdir = cseason = 1, ze = çatı en üst kotu. Kapalı çatı (mafsallı / kırma): cpe,10 Tablo 7.4a/b (beşik, θ = 0°/90°) ve 7.5 (kırma) eğimde doğrusal ara değer; bölge zarfları A = H, I (+M, N), B = F, G, J, C = θ90 F, G (kırmada K, L); net = cpe − cpi (aşağı cpi = −0,3, yukarı +0,2). Açık (konsol dikmeli) çatıda Tablo 7.6 sundurma katsayıları EN qp ile. TS 498 seçeneği önceki davranış.
- Rapor 2.3 ve 4.3: EN adımları (vb,0, z0, kr, cr, vm, Iv, qp, ce) ve bölge cpe / cp,net / w tablosu; cpe,1 (< 10 m² yük alanı) kullanılmadığı notu.
- Piri Reis E (ze 26,25 m, II, 28 m/s): TS 498 q = 1,10 → EN qp = 1,47 kN/m²; kırma çatı %25'te TS 498 kenar bölgesi emmeyi −0,4 alıyordu, EN K/L şeridinde net −1,58. Aşık RH60x40x2.5 %105 (öneri RH80x40x2).
- Gözden geçirme bulguları (değiştirilmedi, kullanıcıya soruldu): (1) mertek kolonlar arasında basit kiriş çözülüyor (sürekli değil) → M ~%25, sehim ~2× güvenli taraf; (2) mertek yüküne tüm aşık hatlarının en büyük iç mesnet büyütmesi (≤ 1,25) uygulanıyor, kolon tepkileri ayrıca ×1,25; (3) kırım / dere / mahya kirişi yük alanı A = a·L/2 gerçek üçgen alanın ≈ 1,4 katı; (4) 2,9 ↔ 3,0 m sıçraması ızgara bölme sayısından (kritik mertek 9,02 m: 4 × 2,25 ↔ 3 × 3,01 m; kırım 3,11 ↔ 4,13 m), hesap tutarlı.
- Doğrulama: Release 0 hata; Piri Reis, beşik, tek eğimli --test; rapor metni PdfPig ile okundu (4.3 bölümü, işaretler); program kapalıyken dağıtıldı.

## 2.22 (25.11.2026) — sürekli mertek, kritik mertek tepki büyütmesi, kırım / mahya gerçek yük alanı
- `CatiHesap.SurekliKirisTekil`: düğüm tekil yükleri + yayılı yük, EI = 1 sonlu eleman kiriş (doğrulama: 2 açıklık M 0,125 / R 1,25 / δ 0,00540; tek açıklık ortada P: M 0,25 / δ 1/48 — test günlüğünde). `MertekSurekli`: mertek uçları, aşık ve dikme konumları düğüm; dikmeler mesnet. Mertek moment, kesme, sehim ve dikme tepkileri artık sürekli kirişten (önceden açıklık bazlı basit kiriş + kolonda ×1,25). Eksenel kuvvet ve tepkilerin eğim boyunca bileşeni açıklık bazlı dağılımdan (değişmedi). Kolon "süreklilik" büyütmesi 1,0.
- Aşık iç mesnet tepki büyütmesi (`AsikSur.RKat`) yalnız hesaba esas merteği kesen aşık hatlarından (`RKatKritik`; yoksa tüm hatların en büyüğü). Piri Reis: 1,149 → 1,118.
- Kırım / dere ve mahya kirişi ayrı: kırım A = Lp²/4 (iki üçgen gözün yarısı; kare gözde ax·ay/2), açıklık eğik Lp·√(1 + (tanα/√2)²); mahya A = L·aşık aralığı. Basit kiriş (güvenli taraf), elverişsiz durum raporlanır. `Geometri.MahyaAciklik` ayrıldı.
- Piri Reis E (TS 498): ızgara 2,9 → 3,0 m'de mertek %65/%117 → %50/%89, kırım %55/%126 → %31/%91. EN ile 3,0 m'de mertek %109 (yetersiz) — kesit önerisi gerekir.
- Rapor 3, 7, 7.1, 8 metinleri yeni modele göre.
- Doğrulama: Release 0 hata; tek eğimli / beşik / kırma varsayılan, Piri Reis, Bilgehane --test; program kapalıyken dağıtıldı.

## 2.23 (25.11.2026) — rakım DWG'den (ortak DwgBilgi)
- Rakım internetten değil DWG'deki ±0,00 mutlak kotundan bulunur (GES ile aynı `DwgBilgi.SifirKotu`). Ortak `GesRaporu/DwgBilgi.cs`'e tek yazıdaki çiftler eklendi: "1053.85 (±0.00)", "SBK : 1054.45 (+0.60)" ve ters sıra "±0.00(1073.05)", "+0.45 (1073.50)" (yazı ve blok öznitelikleri); adaylar (mutlak − bağıl) ortancası.
- Form: kayıtlı projede de DWG okununca rakım DWG değeriyle güncellenir; bulunamazsa durum satırında "rakım (DWG'de ±0,00 mutlak kotu yok; elle girin)". `--test` günlüğünde "Rakım:" satırı.
- Sonuç: Piri Reis E 1054 m (önce bulunamıyordu), Adem Taflı 1073 m (önce yok), Oruç Reis 1055 m, Eskişehir 800 m; Drawing2 (Bilgehane kesit dosyası) mutlak kot içermiyor.
- Doğrulama: Çelik Çatı ve GES Release 0 hata, ikisi de `bin/Uygulama` = `bin/Release` (programlar kapalıydı); GES --test Piri Reis Rakım = 1.054.

## 2.24 (25.11.2026) — dış (bant) yüzey kotu, yüzey seçerek kot, form sadeleştirme, raporda pafta yok
- Hata: ilk aşık üst kotu yalnız ana yüzeylere uygulanıyordu; dış (bant, parapet tarafı) yüzeylerin mertek alt kotu `BantBaslangic`'ten (çoğu projede 0) geliyordu → kenar mertek döşemeye oturuyordu. Artık `CatiGirdi.BantIlkAsikKotu` (0: ana yüzeylerin `IlkAsikKotu`'su) ile Z0B = kot − aşık üstü payı − tanB·d0; `Geometri.BantIlkAsikUstu`.
- Önizleme yüzey paneli: "İlk aşık üst kotu (m)" + "Kotu uygula": seçili ana yüzeyler → İlk aşık üst kotu alanı (mahya kotu sıfırlanır), seçili dış yüzeyler → BantIlkAsikKotu. Aynı gruptaki yüzeyler kırım/mahyada birleştiği için grup ortak kot alır. Seçim bilgisinde yüzeyin ilk aşık üstü kotu gösterilir. Eğim düğmesi "Eğimi uygula" eğim kutusunun yanında.
- Formdan kaldırıldı: "Saçakta mertek alt kotu" (KolonMinBoy mimariden/kayıttan arka planda), "Parapet bandı eğim % / kot" (bant eğimi yüzey seçerek, kotu yukarıdaki gibi), "Profil stok boyu" (hiçbir yerde kullanılmıyordu). Kırma çatıda "Mertek (makas) aralığı" ve "Eğim doğrultusu" pasif.
- Rapor: EK-1 pafta sayfası kaldırıldı (DWG ayrıca teslim); kullanıcı PDF ekleri EK-1'den başlar; 1. bölümde "DWG paftası olarak ayrıca hazırlanmıştır".
- Doğrulama: Oruç Reis (iç saçaklı) ilk aşık 0,30 → bant dikmeleri 0,115 m'den yükseldi, BantIlkAsikKotu 0,50 ayrı uygulandı; --ekran formu; Piri Reis rapor 12 sayfa; Release dağıtıldı.

## 2.25 (25.11.2026) — dilatasyon
- Girdi: `CatiGirdi.Dilatasyon` ("x=37,67; y=12" yerel eksen, m) ve `DilatasyonDerzMm` (vars. 50). Form: Geometri sekmesi "Dilatasyon x=… ; y=… (m) / derz (mm)"; önizleme "Tıklayınca: Dilatasyon (düşey hat / yatay hat)" (tık ekler, 30 cm içindeki hatta tık siler), seçili hatlar mavi çizgi-nokta.
- Geometri (`DilatasyonUygula`): hat ızgaraya zorunlu nokta (aralıklar derzden eşit bölünür; derzdeki ızgara hattı aks olmaz). Aşıklar derz yüzünde (g/2), mertek / kırım / mahya dilatasyon merteği yüzünde (g/2 + B) kesilir; derzin iki yanında (C ± (g/2 + B/2)) mertek profilinden dilatasyon mertekleri (çatı içi aralıklarda; kırık, ızgara ve kesilen eleman noktalarında bölünür, ≤ ızgara aralığı), bu noktalarda dikmeler. Dikme birleştirme kuralları derzin karşı tarafını birleştirmez; derze 25 cm'den yakın ızgara noktaları alınmaz. Dilatasyon mertekleri hesaba esas mertek seçilmez.
- Çapraz: derzi aşan göz kurulmaz; kayıtlı çapraz hattı 15 cm içindeki en yakın dikme sırasına oturur; kuvvet her dilatasyon parçası için ayrı (parça payı = dikme oranı, kendi gözleri); çaprazsız parça `CaprazUyarilari` ile özet ve raporda uyarılır.
- Çizim: planda derz iki çizgi + "DİLATASYON DERZİ 50 mm (x = 37,67 m)"; aks ölçüsü derzin iki yanındaki dikme akslarını verir. Rapor 3. bölüm dilatasyon paragrafı.
- Oruç Reis A: mimaride aks 11 (7. kat x = 42307) ve 12 (42339) arası, çatı planı kat planının +8000 sağında (KESİT işaretlerinden) → mimari 50323 → yerel x = (50323 − 46556,13) × 0,01 = 37,67 m. Plan dönüşümü `--test` günlüğünde ("Plan dönüşümü"). Sonuç: derz iki yanı aks 20/21 (110 mm); sol parçaya x = 37,615'te çapraz eklenince dikme %60, çapraz %75; aşık RH60x40x2.5 %104 (öneri RH80x40x2).
- Doğrulama: Release 0 hata; AutoCAD 2027 AUDIT 0; plan PNG'de derz, dilatasyon mertekleri, dikmeler, aks ölçüsü; varsayılan örnek yetersizsiz. Program kapatıldıktan sonra Release dağıtıldı (`bin/Uygulama` = `bin/Release`).

## 2.26 (25.11.2026) — dilatasyon: 20 cm içeri, mimari akslara göre seçim
- Derz yanındaki dilatasyon merteği ve dikmeleri derz kenarından `DikmeKenarPayi` (20 cm) içeride (u = C ± (g/2 + 0,20)); aşıklar derz yüzüne kadar 20 cm konsol. Kesilen mertek / kırım / mahya dilatasyon merteğinin iç yüzünde biter.
- `MimariAks.cs` (`MimariAksOku.Bul`): çatıya en yakın kat planının (en büyük kat numarası) aks balonları (aks katmanı / aks bloğu yazıları, konum balon dairesi merkezinden) ve aks çizgileri; kat planı → çatı planı ötelemesi önce pafta çerçevesinden (aynı şablondan çoğaltılmış paftalar), olmazsa uzun çizgi çakışmasından (uzunluk ağırlıklı). `CatiGirdi.MimariAkslar` (yerel m). Ortak `DwgBilgi.Belge` (okunan CadDocument) eklendi.
- Dilatasyon girdisi: "aks 11-12" (iki aksın ortası), "aks 11+0,05" (öteleme), "x=…/y=…". Önizlemede dilatasyon modunda mimari akslar mor kesikli çizgi + ad; iki komşu aks 1,0 m'den yakınsa aralarına tık "aks A-B", yoksa 0,4 m içindeki aks, yoksa x değeri. Durum satırında aks okuma notu.
- Oruç Reis A: "7. KAT PLANI" 41 aks, öteleme 80,00 / 0,00 m (pafta çerçevesi); aks 11 = 37,711, aks 12 = 38,011 (aks çizgileri 42327 / 42357) → derz x = 37,861; dikmeler 37,636 / 38,086.
- Test kancaları: `CATI_EKRAN_DILATASYON="x,y"`, `CATI_AKSDEBUG=1`; `--test` günlüğünde "Mimari aks:".
- Doğrulama: Release 0 hata; Oruç --test ve --ekran (tıklama "aks 11-12"); varsayılan örnek yetersizsiz; Çelik Çatı ve GES `bin/Uygulama` güncel (programlar kapalıydı).

## 2.27 (25.11.2026) — dilatasyon aks ölçüsüyle, geri al / ileri al, proje dosyası (.cati)
- Dilatasyon "sol=30000" (mm, ilk sol aksdan sağa; düşey hat) / "ust=12000" (mm, üst ilk aksdan aşağı; yatay hat). Referans `Geometri.AksReferans` = dilatasyonsuz yerleşimin AksX[0] / AksY[^1] (girdi anahtarlı önbellek). Önizleme tıklaması (iki yakın mimari aks arasında ortası) "sol=…" mm (10 mm yuvarlak) yazar.
- Önizleme alt panelinde dilatasyon satırı: liste (düşey/yatay + mm), mm kutusu, "Konumu uygula", −100 / −10 / +10 / +100, "Yeni düşey", "Yeni yatay", "Sil".
- Geri al / İleri al: her başarılı hesapta girdi JSON'u geçmişe (100 adım); üst sağdaki düğmeler ve Ctrl+Z / Ctrl+Y (metin kutusundayken kutunun kendi geri alması). 
- Proje dosyası `.cati` (girdilerin JSON'u): "Proje aç…", "Kaydet" (Ctrl+S), "Farklı kaydet…"; açarken mimari DWG yeniden okunur, girdiler kayıt yerine dosyadan; DWG yoksa girdideki çokgenden kurulur. Kaydetme proje kaydını (AppData) da günceller; test (--ekran) kipinde kullanıcı kayıtlarına yazılmaz.
- Test kancası `CATI_EKRAN_ISLEM="kaydir:100|geri|ileri|kaydet:yol|ac:yol"`.
- Doğrulama: Oruç tık → sol=33450; +100 / −10 / geri / geri / ileri doğru; kaydet → aç geri yükledi; varsayılan örnek yetersizsiz; Release dağıtıldı.
- Not: bu oturumdaki ilk kaydetme testi (21:09) kullanıcının `son-girdi.json` ve Oruç A kaydının (`projeler/C83748CC8728C42C.json`) üzerine test girdisini yazdı; yedekler oturum scratchpad'inde (son-yedek.json 20:51, or.json 20:24), geri yükleme kullanıcı onayına bırakıldı.

## 2.28 (25.11.2026) — dilatasyon kesit / uzatma, perspektif gönye, seç-düzenle, boya metrajı
- Dilatasyonda kesilen mertek / kırım / mahya derz sınırına (g/2) kadar uzar (dilatasyon merteğinin yanından / üstünden geçer); kesilme noktasındaki dikme dilatasyon merteği ekseninde kalır.
- Kesit: kesiti dik kesen derzde çatı yok (Araliklar 1 cm adım), derzin iki yüzü düşey çizgi + "DİLATASYON DERZİ 50 mm".
- Perspektif: mertek / kırım / mahya kutularının uç köşeleri plandaki gönye köşelerinden (`MertekKose`) — birleşimler planla aynı (önceden eksen kısaltması + dik uç).
- "Tıklayınca: Seç / düzenle": çatı planında en yakın dilatasyon (50 cm), baca / boşluk (30 cm) veya çapraz hattı (50 cm) seçilir; özellik penceresi (Uygula / Vazgeç / Sil): dilatasyon doğrultu + mm konum + derz genişliği; boşluk tür + sol kenar / alt kenar / genişlik / derinlik + çevre payı; çapraz hat konumu + tip + profil.
- Boya metrajı: `Profil.DisCevre` = 2(H+B) − (8−2π)Ro, `IcCevre` = 2(H+B−4t) − (8−2π)Ri (m²/m); `Pafta.Boya` (profil satırları + levhalar iki yüz + kenar); paftada "BOYA METRAJI" tablosu, raporda 10.1.
- Doğrulama: Release 0 hata; Oruç (.cati) DWG AutoCAD 2027 AUDIT 0; kesit PNG'de derz; varsayılan kırma yetersizsiz (beşik / tek eğimli EN rüzgarında aşık %102, öneri RH70x40x2); seç-düzenle penceresi elle denenmedi; Release dağıtıldı.

## 2.29 (25.11.2026) — çizim birleşimleri: mertek–mahya, aşık T birleşimleri, kesitte mahya
- Perspektif mertek / kırım / mahya uçları: plandaki gönye köşelerinden geçen düşey kesim düzlemine dört köşe ayrı ayrı oturtulur (üst köşeler çatı normalinde kaydığı için önceden mahya yüzüyle hm·sinα ≈ 2 cm boşluk kalıyordu).
- Aşık seviyesi (aşık, baca yan çerçevesi, kenar aşığı) `SeviyeKose`: uç, o noktadan geçen aynı seviyedeki elemanın yüzünde kesilir (T birleşim); planda ve perspektifte aynı. Baca çerçevelerindeki üst üste binme / iç çizgiler kalktı.
- Mahya / kırım / dere altındaki dikmelerin perspektif üstü kiriş tabanında yatay (önceden iki düzleme göre eğik, köşeleri kirişin altında görünüyordu).
- Kesit: kesiti dik kesen mahya / kırım / dere kirişinin kutu kesiti (genişlik B/|sinθ|, iç yüz çizgili) çizilir, mertek bandı kiriş yüzünde biter. Kesitte kaydırılmış aks balonları not ve başlığın üstüne binmez (not / başlık kaydırma kadar aşağıda).
- Bilinen: mahya kirişi üstü ile mertek üstü arasında eğimden doğan ~6 mm fark (gerçek geometri) perspektifte çok yakında görünür.
- Doğrulama: 12×8 kırma %25 + baca örneğinde B-B kesiti, plan ve perspektif düğümleri PNG ile; Oruç DWG AutoCAD 2027 AUDIT 0; Release dağıtıldı.

## 2.30 (25.11.2026) — çokgen birleşik açıklık
- `DelikBul.Birlestir`: yakın (< 50 cm) boşluklar artık kapsayan dikdörtgene değil çokgene birleşir — her nesne kendi dikdörtgeni kalır, aralarındaki dar aralığa köprü dikdörtgeni (`CatiDeligi.Kopru`, aynı `Grup`) eklenir. Önceki kapsayan kutu, U / L düzenlerde gereksiz çatı alanını açıyordu.
- Geometri: köprü yalnız elemanları keser (çerçeve kurmaz); her açıklığın çerçevesi komşu açıklık / köprü içinde kalan kısmında kırpılır (tamamen içindeyse kalkar); açıklık içindeki delik dikmeleri silinir.
- Çizim: grup başına birleşim çokgeninin yalnız dış sınırı (pay dahil, kesikli; ızgara hücre yöntemi `BirlesikSinir`); "ORTAK AÇIKLIK (aralar < 50 cm köprülendi …)" etiketi; nesne adları içte. Rapor çerçeve sayısı nesne sayısından.
- Doğrulama: 14×12 kırma, 4 baca (üst / alt 3800×1050, sol 2 × 450×2750) → U çokgen, iç bölgede aşık / mertek sürüyor; Oruç DWG AUDIT 0; varsayılan örnek yetersizsiz; Release dağıtıldı.

## Ankraj vidası detayı, ankraj açıklamaları, boya metrajı (27.11.2026 — CelikPlatform oturumunda, üç çelik programı)
- **Ortak dosya `CelikCati/AnkrajVidaDetayi.cs`** (çatıda doğrudan, merdiven ve platformda bağlantıyla derlenir): 1:2 ankraj vidası (dişli saplama) detayı — beton, delik, harç, saplama (diş gösterimi, eğik alt uç), levha, pul (ISO 7089), somun (ISO 4032), hef / levha / taşma / toplam boy L ölçüleri, üst görünüş. `Boy()` saplama boyu (5 mm yuvarlama), `DelikCapi()` kimyasal delik çapı (M12 → Ø14 …).
- **Uygulama açıklamaları** (`Notlar`): seçilen harca göre (epoksi / vinilester-hibrit / belirsiz / mekanik) sıralı ve açık metin — harç sınıfı ve τRk,cr alt sınırı, daha düşük sınıf kullanılmaz, saplama, delik çapı ve derinliği, temizlik, enjeksiyon, kürlenme, sıkma, levha. Kürlenme süresi ve tork **sayı olarak verilmez** (ürüne ve sıcaklığa bağlı; ürün föyü esas) — yanlış uygulama olmasın diye.
- **Boya metrajı** (dış ve dış + iç yüzey): pafta tablosu ve raporda. Kutu profilde köşe yarıçaplı dış / iç çevre × boy; levha ve sacda iki yüz. (Çatıda zaten vardı.)
- Doğrulama: üç program Release 0 hata; --test (platform örneği, merdiven `Desktop\MER CIZIM ORN.dwg`, çatı mimarisiz) hatasız; üç DWG Core Console AUDIT 0 hata; platform detay ve platform / merdiven boya tabloları PNG ile gözle kontrol. Çatı paftası ve PDF sayfaları görsel incelenmedi. `bin/Uygulama` üçünde güncel (programlar kapalıydı).

- **Antet yazı hizası (29.11.2026)**: `DwgYazici.SablonYaz` Prefabrik ile aynı — şablondaki tüm hizalı TEXT öğeleri aynı hizalı MTEXT olarak yazılır (eski font başlangıç noktası kaydırması giderildi), değer sütunu taşarsa yazı küçülür, MTEXT değerinde `%%%` → `%`. Release 0 hata; Platform örneği Core Console AUDIT 0 hata, antet PNG ile gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.

## 2.31 (10.12.2026) — BEYKENT katmanlı sade çatı planı okuma
- `KatmanliCati.cs`: pafta / başlık aranmadan okunan sade çatı çizimi (örnek `Desktop\CATI_1.dwg`). Katmanlar ("(BEYKENT)" eki önemsiz): `CIZGI` kapalı çoklu çizgi = çatı (saçak) sınırı (başka sınırın içindeki = avlu), `CIZGI` çizgileri = mahya / kırım / dere (yalnız uyum denetimi; çatı yüzeyi yine düz iskeletten), `DOSEME` = döşeme sınırı (altlık), `KALIP BOSLUK` = baca / boşluk (mimariden delik bulma ile), `YAZI` üçgen ok + sayı = yüzey eğimi % (ok suyun aktığı yönde; en sık değer genel eğim, farklı olanlar okun yönündeki saçağa göre yüzey eğimi), `KOT YAZI` = mahya ve alt döşeme kotu ("MAHYA" / "DÖŞEME" etiketi varsa o; yoksa çatı içindeki / büyük olan mahya, dışındaki / küçük olan döşeme). Birim: en büyük boyut < 150 → m, < 15000 → cm, üstü mm.
- Çizimde CIZGI kapalı çizgisi varsa "Çatı planı" listesinin başına "ÇATI PLANI (BEYKENT katmanlı çizim)" eklenir ve varsayılan seçilir; eski pafta başlıklı okuma aynen duruyor. Kotlar `MimariYerlesim.KotlariUygula(g, KatmanliCati)` ile (mahya − döşeme farkından saçakta mertek alt kotu; BinaYuksekligi = döşeme kotu). `--test` de aynı yolu izler.
- Doğrulama: Release 0 hata; CATI_1 `--test`: 1 sınır, 6 ok %20, uyum 1,00, mahya +27,55 / döşeme +25,50 → mertek alt kotu 0,11 m, baca 50×75 bulundu, TÜMÜ YETERLİ; `--ekran` form görüntüsü gözle kontrol (L çatı, kırım/dere/mahya, baca). DWG paftası AutoCAD'de açılmadı. `bin/Uygulama` güncel.
- **Çatı altı döşeme (10.12.2026)**: `CatiGirdi.Dosemeler` (DOSEME katmanı yolları, yerel m; her mimari okumada yenilenir, .cati'de saklanır). Çatı planı ve dikme / ankraj planında DOSEME SINIRI katmanında çizilir; üst kenar çatıdan ≥ 35 cm taşıyorsa "ÇATI ALTI BETONARME DÖŞEME (üst kotu +…)" yazısı. Döşeme çatıdan taşarsa aks çizgisi taşması (ölçü / balon) döşemenin en az 90 cm dışına çıkar (`AksUzunlugu`). DOSEME çizgileri mimari altlığa ayrıca çizilmez. Doğrulama: CATI_1 DWG'sinde iki planda döşeme + yazı, önizleme PNG gözle kontrol.

## 2.32 (10.12.2026) — Kırma çatıda yüzey bazlı mertek düzeni

- Yeni girdi `YuzeyBazliMertek` (varsayılan açık; Geometri sekmesi "Kırma çatıda mertek düzeni"). Kapalıyken eski tek ızgara aynen çalışır. Parapet bandı / iç saçak (oluk) olan çatılarda kendiliğinden eski düzen kullanılır.
- Kurgu (`Geometri.YuzeyHatlari`): dikme sıraları saçaktan eşit derinlikte "halka"; her kırım/derede halka düğümünden iki komşu yüzeye birer mertek çıkar → iki yandan gelen kısa mertekler kırımda aynı düğümde, tek dikme üstünde buluşur. Mahya altı iki yüzeyde aynı hatlarla bölünür. Zorunlu hatta 45 cm'den yakın halka düğümü atılır.
- Dikmeler: kırık düğümleri (`KirikDugumleri`) + mertek boyunca yalnız açıklık dikme aralığını aşınca halka hizasında. `IzgarayiKaydir` bu düzende çalışmaz; GX/GY dikme sıralarından yeniden kurulur (aks, kesit, rapor aynı listeyi kullanır).
- CATI_1 karşılaştırma (önerilen kesitlerle): dikme 98 → 73, çelik 4822 → 4365 kg, ızgara dışı dikme 18 → 0; mertek oranı 0,43 → 0,93, kırım 0,52 → 0,72 (açıklıklar büyüdü). Düz dikdörtgen kırmada iki düzen aynı sonucu verir.
- Test yardımcı: `CATI_PNG=<genişlik>` ortam değişkeni `--test` sırasında görünüşleri PNG yazar.
- Doğrulama: Debug + Release derleme, `--test` (CATI_1, mimarisiz 26×14, 17×17, beşik), plan/ankraj PNG gözle kontrol. DWG AutoCAD'de açılmadı; dilatasyonlu ve bacalı kırmada yeni düzen ayrıca denenmedi.

## 2.33 (10.12.2026) — Parapet ve sac oluk (katmanlı çatı planı)

- Okuma (`KatmanliCati`): PARAPET kapalı çizgileri (iç + dış yüz; aradaki şerit duvar), OLUK kapalı çizgileri (iki kenar; aradaki şerit oluk), OLUK daireleri = yağmur iniş borusu, OLUK yazısı "h=15" = oluk derinliği (cm). Parapet şeridine yazılmış ya da "PARAPET" etiketli KOT YAZI = parapet üst kotu (mahya/döşeme seçiminden çıkarılır).
- Girdi: `Parapetler`, `Oluklar`, `Inisler`, `ParapetKotu`, `OlukDerinligi` (0,15 m), `OlukSacKalinligi` (0,8 mm); formda Geometri sekmesinde iki satır.
- Çizim: plan ve dikme planında PARAPET (BEYKENT) / OLUK (BEYKENT) katmanlarında; çatı planında oluk, parapet ve iniş etiketleri. Kesitlerde parapet duvarı, sac oluk (parapet üstüne dönülür), eğimli şap, parapet üstü kotu; döşeme parapet dışına uzar. Birleşim detaylarına "PARAPET – SAC OLUK" (1:10; parapet yoksa iki çatı arası "SAC OLUK"): saçak ucu, kenar dikmesi, ilk aşık, kaplamanın oluğa 80 mm taşması, oluk, harpuşta, iniş borusu, oluk boyu / açınım / sac ağırlığı notu. Oluk sacı çelik metraj toplamına katılmaz.
- Doğrulama: CATI_1 (güncel; parapet +25,80, oluk 30 cm, parapet 15 cm) `--test` hatasız; plan, kesit A, detay PNG ve form ekranı gözle kontrol. DWG AutoCAD'de açılmadı; iki çatı arası oluk örnek çizimle denenmedi.

## 2.34 (10.12.2026) — Oluk profili, sac seçimi, oluk metrajı, perspektif, pafta düzeni
- Oluk sacı mertek ucuna değmez (20 mm boşluk); çatı yanında flanş ilk aşığın üstüne kıvrılır (akıllı vida @300 + mastik). Taban döşeme üstüne iner. Parapet yanında sac parapet üstüne dönülerek harpuşta olur (dübel @500).
- Sac kalınlığı açınıma göre seçilir (`OlukSacKalinligi` = 0 otomatik): ≤500 mm 0,50; ≤800 mm 0,60; ≤1200 mm 0,70; üstü 0,80 mm.
- Levha seçimi (`LevhaSec`): piyasa galvaniz levhaları 1000×2000, 1250×2500 ve 1500×3000 mm. Şerit başına firesi en az olan levha seçilir; parça boyu levha boyu, bindirme 50 mm.
- Detay "PARAPET – SAC OLUK" 1:10: açınım parça ölçüleri, metraj ve levha notu.
- Oluk metrajı ayrı tutulur (`Pafta.Oluk`), çelik toplamına katılmaz. Pafta tablosunda "SAC OLUK METRAJI", raporda 10.2 bölümü.
- Perspektifte döşeme sınırı, parapet duvarları ve oluk iç yüzü çizilir.
- Plan aks ölçü zincirlerine o yandaki döşeme kenarı eklenir.
- Pafta yerleşimi üç satır:
  1. çatı planı | dikme planı | perspektif (üstleri aynı hizada);
  2. A-A planın altında, B-B dikme planının altında;
  3. detaylar altta.
  Tablolar perspektif sütununda, altı antet hizasında.
- Test: `--test` CATI_1 kopyası 0 hata; PNG ile görsel kontrol yapıldı. AutoCAD'de açılmadı. İki çatı arası oluk denenmedi.
- Release derlendi, `CelikCati\bin\Uygulama` güncel (19:23).

## 2.35 (10.12.2026) — Detay düzeltmesi, pafta altı yerleşim, antet bilgi tablosu, mimari kapak
- Oluk detayı:
  - aşık mertek üst yüzüne dik oturur (çatı eğimiyle döner); flanş vidası aşık eksenine diktir;
  - oluk sacı kalınlıklı kapalı şekil olarak çizilir (çizimde 4 mm, iç yüze doğru).
- Pafta düzeni:
  - planlar (çatı planı, dikme planı, perspektif) pafta altında, antetle aynı hizada;
  - kesitler planların üstünde, detaylar en üstte.
- Antet:
  - `CelikAntet.Ogeler` şablondan yalnız antet ve KAYNAK SEMBOLLERİ bölümünü alır (`UstSinir` = 611);
  - şablonun yönetmelik, deprem, malzeme, tork ve proje notları tabloları yerine programın bilgi tablosu sağ sütunda, kaynak sembollerinin üstündedir.
- Mimari kapak:
  - çatı planının yanına konan kapak `DwgBilgi.Kapak` ile okunur; blok veya patlatılmış olabilir;
  - patlatılmış kapağın etiket bölgesi ve onu içine alan kapalı çerçeve `KatmanliCati` okumasından hariç tutulur (`KapakVar`);
  - antetin üst kutusuna yapı sahibi ile il/ilçe, mahalle, pafta, ada, parsel ve blok yazılır.
- Test: CATI_1 kopyası ve yanına patlatılmış kapak (CIZGI çerçeve + YAZI etiketleri) eklenmiş kopya:
  - aynı çatı (1 sınır, 4365 kg), kapak alanları doğru;
  - PNG ile görsel kontrol yapıldı.
- Release derlendi, `bin/Uygulama` güncel (19:34). AutoCAD'de açılmadı.
- Gerçek mimari projeden kopyalanmış kapakla denenmedi.

## 2.36 (10.12.2026) — Kapak okuma ve "Minimumda çöz" düğmeleri
- Proje / kapak sekmesi: "Mimari projeden kapak oku..." düğmesi. Ayrı mimari DWG'yi `DwgBilgi.Oku` ile okur; birden çok kapak varsa blok sorar. Boş olmayan alanları doldurur: yapı sahibi, il/ilçe, mahalle, pafta/ada/parsel, blok, cinsi, kat adedi, kullanım ve rakım (±0,00 mutlak kotu varsa).
- Kesitler sekmesi: "Minimumda çöz" düğmesi, `CatiHesap.Oner(g, out d, minimum: true)`:
  - aşık, mertek, çapraz ve dikmenin her biri katalogdaki yeterli en hafif kesite indirilir (yeterli olanlar da küçültülür);
  - elemanlar birbirini etkilediği için (mertek yüksekliği dikme boyunu değiştirir) değişiklik bitene kadar en çok 6 tur tekrarlanır;
  - kaynak a en küçük yeterli değere çekilir; ankraj yalnız yetersizse büyütülür.
- Test (`CATI_MIN=1`):
  - CATI_1 kopyasında 4365 kg → 4184 kg, tüm elemanlar yeterli (aşık 0,99; dikme 0,89).
  - Kapak okuma Nenehatun mimarisinde yalnız kapaktaki dolu alanları getirdi: il/ilçe, mahalle, kat, cinsi. Pafta-ada-parsel ve yapı sahibi orada boş.
- Release derlendi, `bin/Uygulama` güncel. Düğmeler formda elle tıklanarak denenmedi.

## 2.37 (10.12.2026) — İlçe rakım tablosu
- DWG'de ±0,00 mutlak kotu yoksa rakım 1000 m varsayılanda kalıyordu (Seydişehir 1123 m olmasına rağmen).
- Yeni `RakimDeposu`: kullanıcı klasöründe `ilce-rakim.csv`, tohum değeri KONYA;SEYDİŞEHİR;1123. GES ile ortak `BolgeDeposu`na dokunulmadı.
  - DWG'de ±0,00 yoksa rakım ilçe tablosundan alınır.
  - İl / ilçe değişince de tablodan alınır; DWG kotu varsa öncelik DWG'dedir.
  - Elle girilen rakım (1000 dışı) rapor oluşturulurken ilçe için öğrenilir.
- Tahmini ilçe rakımları gömülmedi; güvenilir tek liste bulunamadı.
- Test: Seydişehir kapaklı kopyada rakım 1123 m, Sk 1,40 → 1,54 kN/m².
- Release derlendi, `bin/Uygulama` güncel.

## 2.38 (2026-12-10) — kompakt pafta, şakul mertek ucu, tablo satır kaydırma
- Pafta yerleşimi kompakt: planlar (çatı | dikme | perspektif) altta antetle aynı hizada; detay şeridi ve kesitler üstteki/yandaki boşluğa skyline yöntemiyle en alçak-en sol yere dizilir; pafta genişliği sığan en küçük değer (50 adım), yükseklik 4500 kuralı korunur.
- Kesitte mertek bantlarının uçları şakulde (düşey) kesilir: saçakta oluk duvarını kesmez, mahya/kırım kirişine yüzden oturur (çentik/bindirme yok).
- Bilgi tablosu, notlar ve metraj hücrelerinde sığmayan yazı kelime bazında ikinci satıra geçer, satır yüksekliği büyür (`Sar`, `Hucre`).
- Kolon ayağı (150 / 200) ve taban levhası (sağ zincir) ölçüleri ayrı sıralara alındı; detay başlık şeridi ad + ölçek sığacak kadar geniş.
- Doğrulama: cati1v2, 6 çaprazlı, kapak, Seydişehir, CATI_MIN testleri 0 istisna; PNG kontrolü yapıldı. Release 20:00, bin/Uygulama aynı. Gerçek AutoCAD açılışı yapılmadı.

## 2.39 (2026-12-10) — parça parapet kotları, oluk parapette aşık+10 cm, ayrı döşemeler, katı perspektif, aks hizalı planlar
- Her PARAPET çizgisinin içine yazılan kot ayrı okunur (`KatmanliCati/MimariCati.ParapetKotlari` → `CatiGirdi.ParapetKotlari {kot,x,y}`); kesitte her şerit kendi yüksekliği ve kotuyla, perspektifte kendi yüksekliğinde, planda parça kotları yazılı; tablo/metraj/detay "+13.70 / +13.85 / +14.05" listesi. Genel ParapetKotu = en büyük (kot yazılmamış parçalar için).
- Sac oluk parapet tarafında parapeti sarmaz: parapet iç yüzünde aşık üstü kotunun 100 mm üstünde biter (`OlukParapetPay`), dübel @500 + mastik; açınım buna göre kısaldı.
- Kesitte döşeme yalnız DOSEME sınırları (+ parapet/oluk şeritleri) içinde çizilir; ayrı döşemeler ayrı, kenarları kapalı.
- Perspektif: tek çizgi parapet parçaları katı prizma (kulak kırpma ile üst yüz, gizli çizgi), iç/dış yüz çifti yalnız tam içerme ile eşleşir; oluk taban sacı, çatı yanı yüzü + flanş, parapet yanı yüzü katı.
- Pafta: çatı planı ile dikme/ankraj planı aynı orijine oturur (akslar aynı yatay hizada).
- Doğrulama: bilgehane CELIK_CATI.dwg (iki döşeme, 22 parapet parçası), cati1v2, kapak testleri 0 istisna; PNG kontrolü. Release 20:46, bin/Uygulama aynı. Gerçek AutoCAD açılışı yapılmadı.

## 2.40 (2026-12-10) — baca birleşimleri, aşık aralığı ölçüsü, ANSI33 beton taraması, 8 cm düzeltme şapı
- Perspektif baca/hacim çerçevesi: aşık seviyesindeki elemanlar mertek üstünde çatı normali yönünde kaydığından (n·h_mertek ≈ 2 cm) uç kesimi plandaki yüz çizgisine göre yapılınca taşıyıcı aşığın içine/üstüne taşıyordu. Artık uç, taşıyıcının gerçek yüzünde (kaymış, çatıya dik düzlem) kesilir (`Cubuk3`, taban > 0 ve düzlemde).
- Kesitte aşık aralığı ölçüsü: plan koordinatlarının mm yuvarlaması 611 gibi sapma veriyordu; girilen eğik aralığa 3 mm yakın ölçülerde uç nokta girilen aralığa oturtulur (610 yazar).
- ANSI33 beton taraması (45°, düz/kesikli sırayla; `Ansi33`) kesitte döşeme ve parapetlerde, detaylarda döşeme, parapet ve kolon ayağı döşemesinde.
- Sac oluk 80 mm düzeltme şapı (`OlukSap`) üstünde: kesit, detay (noktalı şap, 80 ölçüsü, etiket), perspektif (şap prizması), açınım, metraj (ŞP, m²) ve rapor notu güncellendi.
- Test: `CATI_DELIK` ile bilgehane bacaları uygulanarak perspektif yakın plan kontrolü; cati1v2, kapak, CATI_MIN testleri 0 istisna. Release 21:17, bin/Uygulama aynı (cmp). Gerçek AutoCAD açılışı yapılmadı.

## 2.41 (2026-12-10) — delik çevresinde mertek / kırım uç birleşimleri
- Kesilen mertek ve kırım uçları artık delik yan çerçevelerini (mertek profili) taşıyıcı sayar: uç çerçevenin yüzünde gönye kesilir, çerçeve eksenine kadar binmez (`Tasiyicilar`).
- Taşıyıcısız kalan eğik (kırım / dere) uç, açıklık kenarına paralel kesilir (`DelikKenari`); dik kapak yok. Plan ve perspektif aynı köşeleri kullanır.
- Test: bilgehane (tüm bacalar + iki çatı çıkışı) plan yakın görünüşü, cati1v2 bacası, kapak ve CATI_MIN 0 istisna. Release, bin/Uygulama aynı (cmp). Gerçek AutoCAD açılışı yapılmadı.
- 11.12.2026: antet proje adı + çizim tarihi (ayrıntı: oturumlar/claude-20261211-antet-tarih-proje.md).
