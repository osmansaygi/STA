# Çelik merdiven statik hesap ve çizim (CelikMerdiven)

- Klasör: `CelikMerdiven/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). AutoCAD gerekmez.
- Bağlantıyla derlenen (değiştirilmeyen) ortak dosyalar: `CelikCati/Cizim.cs`, `CizimGdi.cs`, `CizimPdf.cs`, `Profiller.cs`, `CelikAntet.cs`; `GesRaporu/PdfYazici.cs`. `DwgYazici.cs` CelikCati'den kopyadır (eksik katmanı kendisi açar, tek ölçü stili, yazı her zaman açık metin).
- Kısayol: masaüstü "Çelik Merdiven.lnk" → `CelikMerdiven/bin/Uygulama/CelikMerdiven.exe` (Release oraya kopyalanır).

## 1.0 (26.11.2026) — Faz 1
- **Altlık (`Altlik.cs`)**: kullanıcının 2B planı, katmanlar (" (BEYKENT)" ekli ya da eksiz): `MERDIVEN` kontur + rıht çizgileri, `MERDIVEN KIRIS` limon/kiriş eksenleri, `MERDIVEN KOLON` daire, `MERDIVEN MESNET` daire (betona mesnet), `MERDIVEN YAZI` çıkış yolu (başında daire, sonunda ok). Birim boyuttan (cm/m/mm). Diğer katmanlar plan zemini. Örnek: `Desktop\MER CIZIM ORN.dwg`.
- **Model (`Model.cs`)**: çıkış yolunu kesen her MERDIVEN çizgisi bir rıht (kullanıcı kuralı); rıht = kat yüksekliği / sayı. Ardışık paralel rıhtlar kol, aradaki bölge sahanlık (zarf). Kiriş kotu: kolda ilk rıhtta alt, son rıhtta üst seviye (doğrusal), sahanlıkta sabit. Hatlar kesişim, kolon, mesnet ve kırık noktalarında bölünür, ~25 cm ağ. İlk basamakta mesnet verilmemişse alt kottaki uç döşemeye oturur (kullanıcı kuralı). Yük: yüzeyin her noktası en yakın kirişe; korkuluk kenar kirişlere.
- **Çözücü (`Cozucu.cs`)**: uzay çubuk, yoğun Cholesky, ters iterasyonla f₁. `--test` günlüğünde 4 kapalı çözüm doğrulaması (basit kiriş, konsol + burulma, frekans, eğik kiriş).
- **Hesap (`Hesap.cs`, `Kesit.cs`)**: ÇYTHYE 2016 YDKT; 1,4G ve 1,2G+1,6Q (isteğe bağlı yatay katsayılı E). Kutu (RH/R) ve UPN limon; kutu kolon. Etkileşim, kesme, burulma, narinlik, sehim L/300 ve L/360, f₁ ≥ 5 Hz uyarısı, bükme sac basamak, levha + 4 ankraj (kolon ayağı, betonarme mesnedi, döşeme mesnedi), kaynak. "Yeterli kesitleri öner".
- **Form**: kesitler, basamak konumu (limon üstünde / arasında) ve tipi, yükler, mesnet kabulleri formdan; anlık hesap ve önizleme.
- **Çıktı**: PDF rapor (12 bölüm + ekler), DWG pafta (plan 1:25, her kiriş hattının görünüşü, izometri, 3 detay 1:10, notlar, metraj, çelik antet).

## Doğrulama (26.11.2026)
- Release 0 hata. `--test` örnek altlık (H = 4,00 m): 23 rıht × 17,39 cm, 3 kol, 6 hat, 4 kolon; ΣRz = Σyük (G 23,52, Q 38,37 kN); RH200x100x5 en büyük oran 0,41, f₁ 9,5 Hz. Öneri: RH120x80x3 + R120x3 (hepsi yeterli).
- DWG: AutoCAD 2027 Core Console'da açıldı, AUDIT 0 hata (2300 nesne). Pafta ve görünüş PNG'leri gözle kontrol edildi; form ekran görüntüsü alındı.
- PDF: üretildi (17 sayfa), metin çıkarımıyla bölümler kontrol edildi; sayfalar görsel olarak incelenmedi. Canlı AutoCAD'de ve kullanıcı tarafından denenmedi. STASteel sonuçlarıyla karşılaştırma yapılmadı.

## Açık / sınırlar
- Döner (yelpaze) basamak, tek orta limon (omurga), eğik/yay planlı kol yok (Faz 2).
- Betonarme mesnedi kirişin yan yüzünde alın levhası kabul edilir; kenar mesafesi (kiriş yüksekliği) kontrolü yok.
- Limon çalışma hattı basitleştirmesi: kısa kollarda çizilen eğim gerçek basamak eğiminden biraz dik; atölye (imalat) detayı değildir.
- Deprem yalnız kullanıcı katsayılı eşdeğer yatay yük; ikinci mertebe ve yük şaşırtması yok. UPN'de kayma merkezi dışmerkezliği ve çarpılma burulması yok.
- Görünüşler paftada tek sütunda dizilir (boş alan kalır).

## 1.1 (26.11.2026) — kullanıcı denemesi sonrası
- **Limon gerçek geometrisi** (`Model.HatlariKur`, `Hat.Ust`): limon basamak eğimine paralel. Basamak limon üstündeyse limon üst kenarı basamak arka (iç) köşelerinin 10 mm altından geçer (basamak detayıyla aynı); aradaysa burun çizgisinden. Kırıklar buna göre kayar: üstte iken ilk rıhttan 56 mm sonra, son rıhttan b + 56 mm sonra (örnekte). Model düğüm kotu = üst kot − H/2. Döşemeye oturan ayak zemin (levha üstü) hizasında yatay kesilir.
- **Birleşim rolleri**: birleşimde sürekli geçen hat ana kiriş (eşitlikte kolon sayısı, sonra boy); tali kiriş ana kirişin yüzünde biter, ana kiriş uçta diğerini / kolonu örter. Kolon – kiriş arasında başlık levhası. Kot farkı > 20 mm olan tali uçta 10 mm bağlantı (askı) levhası çizilir. Plan, görünüş ve izometri aynı çokgenlerden (`CizimUret.HatCokgenleri`) üretilir.
- Görünüşlerde basamak ayakları (lama), sahanlık sacı; yeni detay "Basamak profili ve yerleşimi" (kesit 1:5 + boy görünüşü 1:10).
- Rapor: üst üste binen çok değerli satırlar tek satırlık tablolara / ayrı satırlara çevrildi; "✓/✗" yerine "Uygun / YETERSİZ".
- Form: **Kaplama türü** listesi (ahşap, mermer, granit, seramik… kN/m²; "Elle giriş" serbest) ve "Rıht yüzleri de kaplı" (kolda (b + h)/b artışı).
- Doğrulama: Release 0 hata; örnek altlık hepsi yeterli (en büyük oran 0,42, f₁ 10,7 Hz), ΣRz = Σyük; DWG Core Console AUDIT 0 hata (2500 nesne); görünüş / izometri / plan / detay PNG'leri gözle kontrol edildi. PDF sayfaları yine görsel incelenemedi (metin çıkarımıyla kontrol).
- Açık: limonun ana kirişe kot farkıyla bağlandığı yerlerde (örn. K3–K4, K5–K4) bağlantı levhası hesabı yok; üst sahanlıkta limonun eğik devam ettiği bölgede sahanlık sacı takozları çizilmiyor; eğik limon altındaki kolonda başlık levhası yatay çizilir.

## 1.2 (26.11.2026) — ikinci deneme notları
- **Çizim standardı**: çelik katmanları BEYKENT (KIRIS / KOLON / KIRIS ISMI / KOLON ISMI / AKS CIZGISI), basamak `MERDIVEN (BEYKENT)` ACI 5 – 0,30, yazı `MERDIVEN YAZI (BEYKENT)` ACI 2 (BeykentStilAyar); kot işareti çelik çatı / Plan ID ile aynı YATAY_KOT sembolü (çeyrek dolu daire); kaynak simgesi dolu üçgen (CIZGI katmanı).
- **Görünüş / izometri**: alın (rıht) kapaması yok; basamak, bükme sac kesitiyle çizilir. Basamak ayağı lama değil **profil** (`BasamakAyagiProfil`, formdan: kutu, UPN, IPE; varsayılan RH60x40x3), metraja "BA" pozu. Limon kırık noktalarında gönye çizgisi + kaynak simgesi + "tam nüfuziyetli küt kaynak" etiketi.
- **Ankraj hesabı (ACI 318-19 Böl. 17, çatlamış beton)** `Hesap.Ankraj`: koni kopması kenar etkili (ANc/ANco, ψed), kimyasalda aderans (τcr formdan, varsayılan ACI alt sınırı 2,1 MPa; cNa), kesmede kenar kopması (ön sıra V/2, arka sıra V; ψh), kaldıraçlı kopma = kcp·min(Ncbg, Nag), beton çekme–kesme etkileşimi ≤ 1,2, en küçük aralık / kenar / eleman kalınlığı. Betonarme mesnedinde kenarlar kirişten (`Altlik.BetonKirisBoyut`, üst ankraj sırası derinliği `UstAnkrajDerinligi` ≥ max(6d, 80)); döşemede `KenarMesafesi` (0 = uzak) ve `DosemeKalinligi`.
- **Detaylar**: betonarme mesnedi limonun gerçek eğimi ve kotuyla (kenar mesafeleri, hef ölçüleri); kolon ayağı delik planı ölçüleri; yeni "ANKRAJ DETAYI (1:2)" + uygulama notları.
- Varsayılan levha 300 mm, ankraj aralığı 230 mm (τcr = 2,1 MPa ile örnek yeterli olsun diye). Rapor 9. bölüm: ankraj ara değer tabloları ve kabuller.
- Doğrulama: Release 0 hata; örnek hepsi yeterli (betonarme mesnedi 0,95); DWG AUDIT 0 hata; görünüş ve detay PNG'leri gözle kontrol. PDF görsel kontrolü yine yapılamadı.

## 1.3 (26.11.2026) — otomatik ankraj, kimyasal harç sınıfı, stabilite
- **Ankraj düzeni otomatik** (`Hesap.BaglantiKontrol` → `Adaylar` + `Ankraj`): her mesnet türü (kolon ayağı, betonarme, döşeme) için ayrı `AnkrajDuzeni` (levha B×L×T, 2×Ny ankraj, Sx/Sy, çap, hef); adaylar maliyete göre sıralanır, tüm kontrolleri sağlayan ilk aday seçilir (M12–M20, 2×2 / 2×3, hef 70–250, t 12–25). `h.Duzen(tur)`; çizim, metraj ve rapor bunları kullanır. Formdan kaldırılanlar: levha kenarı/kalınlığı, ankraj çapı/sınıfı/aralığı/derinliği, kimyasal onayı, aderans. Saplama 8.8 sabit.
- **Kimyasal harç sınıfı** (`KimyasalHarclar`, formda liste): epoksi 7,0 / vinilester-hibrit 5,0 (varsayılan) / belirsiz 2,1 MPa (çatlamış beton τRk,cr; sınıf için tutucu değerler — **ürün ETA'sından doğrulanmadı, hafızadan**). Seçilen sınıf, eşik değer ve örnek ürünler formda bilgi satırı, paftada "Merdiven bilgileri" + "Ankraj detayı" notları, raporda 1.2 ve 9. bölüm.
- **Genel stabilite** (`StabiliteKontrol`): dört yönde devrilme (ankrajsız ve ankrajlı güvenlik; 1,5·Mdev ≤ Mkar) ve kayma (1,5·H ≤ ΣφVn). Yatay yük = max(deprem katsayısı, 0,10)·(G+0,3Q) + TS 498 korkuluk yatay yükü (0,5 / 1,0 kN/m, +1,0 m). Aynı yatay yük artık her zaman eleman ve ankraj kombinasyonlarına da girer (Y3…Y10).
- Doğrulama: Release 0 hata; örnek: ankrajlar PL 250×250×12, 4 M12, hef 70–90, oran ≤ 0,90; ankrajsız devrilme güvenliği en az 1,70; DWG AUDIT 0 hata. Sert varyant (τ 2,1, q 5, c 0,4) ve "arasında + kenar 120 mm" varyantı koşuldu. PDF görsel kontrolü yapılamadı.

## 1.4 (26.11.2026) — üçüncü deneme notları
- **hef**: `Hesap.HefSec` — beton eleman kalınlığının %70'i (10 mm'ye yuvarlanır), arkada ≥ 2·d0, en çok 250 mm (kullanıcı sınırı), en az max(60; 4d). Aranan değil, kalınlıktan sabit.
- **Ankraj girdileri kolon / kiriş ayrı**: `KolonAnkrajOto`, `KolonLevhaB/L/T`, `KolonAnkrajCapi/Adet` ve `Kiris…` (betonarme mesnedi + döşeme ayağı). "Otomatik seç" işaretliyse alanlar kilitli ve seçilen değeri gösterir; değilse levha en × boy (kare zorunlu değil), kalınlık, çap, adet (4/6) elle. Aralıklar levha kenar payından türetilir. Ankraj sınıfı formda, varsayılan **5.6**.
- **Kot farklı birleşim**: askı levhası kaldırıldı; tali kirişin ucu ana kirişin altına (ya da üstüne) uzatılıp ağız açılır (`CizimUret.LKirp`): yüzde düşey, ana kirişin alt/üst yüzünde yatay kesim.
- **Kolon – kiriş**: `KolonUstu` — eğik kiriş altında kolon üstü gönye, başlık levhası kiriş eğiminde (görünüş, izometri); yeni detay "Kolon – kiriş birleşimi".
- **Pafta**: görünüşler ve detaylar tek tek yerleşir; gruplar sırayla (plan + izometri, görünüşler, detaylar, tablolar) sütunlara dizilir, pafta yüksekliği içeriğe göre (sabit 4500 kalktı). Form sekmesi / PDF eki için görünüşler 2 sütun ızgara, detaylar akış.
- Doğrulama: Release 0 hata; örnek hepsi yeterli (hef 100 döşeme / 210 kiriş); elle 6 ankraj + UPN + "arasında" varyantı; DWG AUDIT 0 hata; pafta PNG gözle kontrol. Formdaki yeni ankraj alanları ekran görüntüsünde doğrulanmadı (liste altında). PDF görsel kontrolü yok.
- Tuzak: perl `s|…|…|` ayırıcıyla desende `\|\|` boş eşleşme verip dosya başına metin ekledi (düzeltildi) — desende `|` gerekiyorsa başka ayırıcı kullan.

## 1.5 (26.11.2026) — tek profil basamak ayağı
- `BasamakAyagiTek` (form: "Tek profil ayak"): her basamakta limon başına tek geniş profil (ör. RH200x60x3; profilin geniş kenarı kol doğrultusunda, basamak ortasında). `CizimUret.AyakBoyut` / `AyakKonum`; görünüş, basamak detayı, boy görünüşü, metraj (adet yarıya iner) ve notlar buna göre. Profil listesi 200 mm'ye kadar genişletildi; katalog dışı ölçü elle yazılabilir.
- Doğrulama: Release 0 hata; tek profil ve iki ayak örnekleri koşuldu, görünüş PNG gözle kontrol, iki DWG AUDIT 0 hata.
- Açık (görsel): eğik ana kirişin kesit kutusu görünüşte H yüksekliğinde çiziliyor (düşey ölçü H/cos olmalı); altındaki kolon başlığıyla arada küçük boşluk görünüyor.

## 1.6 (26.11.2026) — ağız açma uzatması, ayak kesimi, basamak altı destek
- Kot farklı birleşimde tali kiriş artık ana kirişin uzak yüzünde kesilmez; alt kenarı ana kirişin (ve devamındaki kirişin) alt yüzüyle buluşana kadar altından devam eder (`HatCokgenleri`: alt durumda uzak yüz kırpması kaldırıldı).
- Basamak ayağının alt kesimi limon üst kenarını kırık noktası dahil izler (görünüşte çokgen `hat.Kiriklar` ile).
- **Basamak altı destek profili** (`BasamakDestekProfil`, formda liste + "(yok)"): sacın altında basamak boyunca kutu profil. Basamak kesit hesabına (alan, atalet, alt lif), basamak öz ağırlığına, görünüş / basamak detayı / profil kesiti / boy görünüşüne (ASIK katmanı) ve metraja (BD pozu) girer.
- Doğrulama: Release 0 hata; varsayılan, "tek profil + R30x2 destek" (basamak oranı 0,55 → 0,30) ve "arasında + UPN + destek" varyantları; iki DWG AUDIT 0 hata; görünüş PNG gözle kontrol.

## 1.7 (26.11.2026) — simetri, program simgesi
- **Simetri** (form "Simetri": yok / sağ–sol / alt–üst; `MerdivenGirdi.Simetri`, `Altlik.Aynala`): altlık DWG değişmeden planın aynası alınarak hesap ve çizim yapılır (merdiven + kiriş çizgilerinin kapladığı alanın ortasından). Model `A = a.Aynala(...)`; çıkış yolu da aynalanmış A'dan okunur (ilk denemede `a.YolNoktalari` kalmıştı → rıht sayısı 16 çıkıyordu; düzeltildi). Doğrulama: üç durumda rıht, tepki toplamı, frekans ve tüm oranlar birebir aynı; sağ–sol plan PNG gözle kontrol.
- **Simge**: Monolit tarzı izometrik çelik merdiven (fildişi beton döşeme, kobalt limon + basamak ayakları + basamaklar, turuncu taban levhası), `Varliklar/merdiven.ico` (256/64/48/32/24/16 PNG gömülü) ve `merdiven.png`; csproj ApplicationIcon ve gömülü "CelikMerdiven.Simge" bu dosya. Eski `celik.ico` kopyası kaldırıldı. Masaüstü kısayolu simgesi `bin\Uygulama\Varliklar\merdiven.ico`. Üretici: oturum scratchpad'inde (`simge/Program.cs`), projeye alınmadı.
- **Pafta yüksekliği sabit 4500 cm** (kullanıcı kuralı, 26.11.2026): SheetViewOut her zaman 4500; tek görünüş ya da antet sütunu sığmazsa 500 cm adımlarla büyür (Plan ID ile aynı). Gruplar bu yükseklikte sütunlara dizilir, pafta sağa uzar. Örnek: 5079 × 4500, AUDIT 0 hata.

## 2.0 başlangıç (26.11.2026) — Faz 2: limonlar arasında basamak (yanak merdiven)
- Kullanıcının ilk Faz 2 tercihi: limonlar yanda, basamaklar limonun içinde. `BasamakYeri.LimonArasinda` tamamlandı:
  - Geometri: `Model.UstOfset` — arasında modunda tüm kiriş üstleri yüzey + `LimonUstPayi` (varsayılan 50 mm; limon üst kenarı burun çizgisinin, sahanlık kirişi sahanlık yüzeyinin pay kadar üstünde). `LimonUstFark` arasında = 0 (limon burun çizgisine paralel). Üstünde modu değişmedi (oranlar birebir).
  - Yük: basamak / sahanlık yükü limonun iç yüzünden, kayma merkezine dışmerkezlik `Kesit.DisMerkezlik` (kutu B/2; UPN e0 + tw/2) ile düğüm momenti → burulma hesaba girer.
  - Kontroller: hat sonucunda "Yanak yüksekliği H/cosα ≥ pay + rıht + basamak derinliği + 20"; basamak sonucunda "Köşebent – limon kaynağı" (`BasamakKosebent`, varsayılan L50x50x5, boy b − 40).
  - Çizim: görünüşte basamak ve köşebentler limonun arkasında kesik çizgi; basamak detayında limon burun + pay, köşebentler, pay ölçüsü; boy görünüşünde köşebent kesiti; metraja KB pozu; rapor kabullerine yanak notu. Betonarme mesnet detayında limon eğimi uçtan 3 cm içeriden ölçülür (uçtaki kısa düz parça yüzünden 5,9° çıkıyordu).
  - Form: "Limon üst payı – arasında (mm)", "Basamak köşebendi – arasında".
- Doğrulama: Release 0 hata; örnek altlık arasında + UPN240 → öneri UPN280 + R120x3, hepsi yeterli, f₁ 7,4 Hz; üstünde varsayılanı değişmedi; DWG AUDIT 0 hata; görünüş ve detay PNG gözle kontrol.
- Bekleyen: kullanıcı bu tipte (ara sahanlıklı düz kol, cam korkuluklu) kendi altlık çizimini gönderecek; ölçü ve birleşimler ona göre ayarlanacak. Yelpaze basamak ve tek orta limon sonraki adımlar.

## 2.1 (26.11.2026) — kullanıcının yanak merdiveni (M1: `D:\projeler\projeler2026\ser_mimarlik\kos_idari\CZM_RPR\M1.dwg`)
- M1: tek kollu, ara sahanlıklı düz merdiven, 160 cm, 28 rıht (13 + 15), sahanlık 150 cm, iki limon kiriş çizgisi basamak kenarında, sonda KZ-28 (70/60) mesnedi, kolon yok.
- **Kiriş çizgisi dış yüz** (`KirisCizgisiDisYuz`, form onay kutusu): `Model.KirisleriKaydir` — yalnız bir yanında merdiven / sahanlık alanı olan kiriş, o yana B/2 kaydırılır (kiriş merdiven içine kalınlaşır); çizgi üzerindeki kolon / mesnet noktaları da kayar. `Altlik.Kopya` (önbellekteki altlık değişmez).
- **Betonarme ilk rıhtlar** (`BetonRihtSayisi`): `Bolge.Beton` basamaklar yük vermez; ilk koldaki limon ilk çelik rıhtın hizasında, limonla aynı kesitte düşey ayakla (eksen: rıhttan H/2 geride) döşemeye iner (`HatKol.AyakW`, `Hat.AyakU/AyakDugum/AyakEleman`, Döşeme mesnedi). Görünüşte bant + ayak tek çokgen (`CizimUret.AyakEkle`), beton basamaklar kademeli beton kesit; izometride beton katmanı; metrajda çelik basamak adedi düşülür.
- **Basamak bağ çubukları** (limonlar arasında modu): her çelik basamak, ortasındaki limon düğümlerini bağlayan çubuk (`ElemanTuru.Basamak`, sac + büküm kesiti) — yükü yok, limonları yanal / burulmada bağlar. M1'de f₁ 0,25 → 4,25 Hz; örnek altlıkta (arasında + UPN280) 7,4 → 15,9 Hz. Kaynak gruplarına girmez.
- **Elle limon kesiti**: listede olmayan kutu `yükseklik x genişlik x et` (ör. 400x100x10) yazılabilir (formda bilgi satırı); `Kesit.Bul` → `Profil.Olustur` (soğuk şekillendirilmiş köşe yarıçapıyla; kaynaklı levhadan kutu için biraz tutucu değil — köşe kayıpları küçük).
- Doğrulama: Release 0 hata; M1 (H 4,90; 400x100x10; 2 beton rıht; RH40x20x2 destek; a 8) hepsi yeterli, f₁ 4,2 Hz (< 5 Hz uyarısı), sehim 14 mm; DWG AUDIT 0 hata; görünüş / plan PNG gözle kontrol. Örnek altlık üstünde modu değişmedi. Örnek çıktılar `CelikMerdiven/ornek/M1.*`.
- Açık: öneri düğmesi frekansı ölçüt almıyor (M1'de RH250x150x10'a iniyor, f₁ 3,9 Hz, sehim 33 mm); limon kırık (gönye, küt kaynak) noktaları kaynak kontrolünde köşe kaynağı gibi sayılıyor (tutucu); ayak eksen konumu (ilk çelik rıhttan H/2 geride) kullanıcıyla teyit edilmedi.

## 2.2 (26.11.2026) — M1 kullanıcı denemesi sonrası
- **"Kendi kesitimiz hesaplanmıyor"**: RH400*100*10 aslında hesaplanıyordu (oran 0,60); yetersiz olan kaynaktı (1,18) çünkü limonun gönye kırıkları köşe kaynaklı uç birleşimi sayılıyordu. `KaynakKontrol` artık yalnız gerçek uç birleşimlerine bakar: hat uçları (ayaklıda ayak tabanı) + kolon uçları. Örnek altlıkta kaynak oranı 0,500 → 0,440 (diğer oranlar aynı).
- **Beton rıhtlar altlıkta çizilmez** (kullanıcı: "çizim zaten ilk iki basamağı olmayan çizim"): `RihtH = H / (çizilen + BetonRihtSayisi)`, `BaslangicKotu = AltKot + N·h`; çizimdeki tüm basamaklar çelik. Ayak ilk çizilen rıhtın hemen gerisinde (w 0 … H), beton rıhtlar görünüşte merdiven önünde kademeli beton olarak çizilir. `Bolge.Beton` artık kullanılmıyor.
- **Betonarme kiriş mesnedinde kırım** (`HatKol.Kirim`): limonun yukarı ucu betonarme mesnetteyse ve üst kenarı kiriş üstünü (kat kotu) aşıyorsa, üst kenar kiriş üstü hizasında yatay kırılır (`ZUst = Z1`, `W1` eğik üst kenarın kiriş üstüne indiği yer).
- **Levha ≥ profil + 40 mm** (`BaglantiKontrol.Buyut`): alın / taban levhası her yanda en az 20 mm büyük (betonarme: B ≥ min(B,H)+40, L ≥ max(B,H)+40; ayaklı döşeme aynı; kolon ayağı kare). M1: alın PL 250×440×12, ayak PL 260×440×12 (4 M16).
- M1 (H 5,00, C30, RH400x100x10, 2 beton rıht, R40x4 destek, mermer): hepsi yeterli, f₁ 3,8 Hz (uyarı), sehim 13 mm. Release 0 hata, AUDIT 0 hata.

## 2.3 (26.11.2026) — kaynak a otomatik, ankraj sayısı artırma ve öneri, hef > 250
- **Kaynak boğaz kalınlığı otomatik**: formdaki "Köşe kaynağı a" kaldırıldı (bilgi satırı; `KaynakA` yalnız eski kayıt uyumu). Her uç birleşiminde `MaxA = 0,7·t_min` (0,5 mm'ye aşağı): karşı parça mesnet levhası / kolon başlık levhası / ana kiriş gövdesi (`KaynakKontrol.KarsiT`). Basamak köşebendi: köşebent t ile limon t. Çizim etiketleri `h.KaynakAlin/KolonAyagi/Baslik`. Yetmezse `M.Uyarilar`'a öneri (mafsallı mesnet / küt kaynak). Örnek altlıkta RH200x100x5 → a 3,5 (oran 0,634).
- **Ankraj düzeni genelleştirildi**: `AnkrajDuzeni.Nx` (2 ya da 4 sütun; 4'te dış sütun `Sx2` = 6d), Ny 2–5, M12–M24 (en çok 20 ankraj). Betonarme yan yüzde moment levha eksenlerine ayrılıyor (`MesnetMoment`: Ms sıralar arası kol, Mc sütunlar arası kol, burulma → kesme); önceki `min(sx, sy)` kolu kaldırıldı. Elle adet listesi 4–20.
- **Öneri**: elle düzen yetmiyorsa ilk yeterli otomatik aday önerilir; hiçbiri yetmiyorsa sebep + yapılacak (ankastre → mafsallı, kiriş genişliği, harç) uyarı ve rapor notu olarak yazılır.
- **hef > 250** (kullanıcı: "kesit müsaitse ve hesap kurtarmıyorsa geçebilirsin"): 250 ile yeterli aday yoksa `HefSec(genis)`: ≤ %70 kalınlık, arkada 2·d0, ≤ 20d.
- Betonarme kiriş adı mesnede en yakın boyutlu kiriş yazısından alınıyor (önce ilk yazı).
- M1 (kullanıcının ekranı, RH300x100x10, mesnet ankastre): 87 kN·m ankastre momentte 20 ankraj / hef 400 de yetmiyor (beton koni 2,0, kiriş üst kenarına yakın) → öneri mafsallı; mafsallıda tümü yeterli (limon 0,99, alın 4 M12, ayak 4 M20, kaynak a 7 oran 0,13). Release 0 hata, AUDIT 0 hata (M1, örnek). `bin/Uygulama` güncellendi.

## 2.4 (26.11.2026) — alın levhası konumu, ankraj yerleşim detayı, hef elle, sahanlık sehimi
- **Alın levhası kiriş üstünü aşmaz** (`AlinUstDerinligi`): levha limon ucuna ortalanır, üstü kat kotunu geçerse aşağı kaydırılır; ankraj sıraları levhada ortalı (`UstAnkrajDerinligi` buradan). Levha kirişin altından taşarsa aday elenir. Örnek altlıkta alın PL 250×250 4 M12 → PL 410×240 8 M12 (yine yeterli).
- **Yeni detaylar**: "ALIN LEVHASI ANKRAJ YERLEŞİMİ" (kiriş yüzünden ön görünüş, kiriş üstü/altı, profil izi, delik eksenleri, ölçü zincirleri) ve "LİMON AYAĞI LEVHASI ANKRAJ YERLEŞİMİ" (plan).
- **hef elle**: `KolonHef`, `KirisHef` (0 = otomatik); formda her ankraj bölümünde, otomatik seçimde de geçerli.
- **Öneriler okunur**: form durum alanı çok satırlı kaydırılır kutu, her uyarı ayrı satır, öneriler başta; "Seçenekler: (1) … (2) …".
- **Sahanlık kirişi sehimi**: hat sehimi artık göreli — açıklık uçlarının (hat uçları, mesnet, kolon üstü) çökmesini birleştiren doğruya göre; bağlandığı limonun sehimi eklenmez; serbest uçta konsol.
- **Dış yüz kaydırmasında uç bağlantısı**: kaydırılan kirişe saplanan kirişlerin uçları yeni eksene uzatılır/kısaltılır (önce sahanlık kirişi ucu limondan 6 cm açıkta kalıp "ucu serbest (konsol)" oluyordu → asıl sehim hatası buydu).
- **Kaynak uç birleşimi**: (hat, düğüm) çifti — başka kirişin saplandığı ara düğüm sürekli kiriş için uç sayılmaz (sahanlık kirişli M1'de 1,04 → 0,11).
- Test: `MER_EK_KIRIS="x1,y1,x2,y2;…"` (model m) altlığa ek kiriş. M1 + K3/K4 (x 4,40 / 5,60), mafsallı: tümü yeterli; K3/K4 sehim 0,02 mm. Release 0 hata, AUDIT 0 hata (M1, örnek). `bin/Uygulama` güncellendi.

## 2.5 (26.11.2026) — Yetersizleri Çöz
- Yeni düğme **Yetersizleri Çöz** (`MerdivenHesap.YetersizleriCoz`): kesitleri küçültmeden yetersizleri giderir — ankrajla taşınamayan ankastre beton mesnedi / kolon ayağı → mafsallı; yetmeyen elle levha/ankraj → otomatik; yetmeyen limon/kolon → aynı türde bir üst yeterli kesit; f₁ < 5 Hz ise yalnız bilgi (5 Hz'i sağlayan limon, uygulanmaz). Test: `MER_COZ=1`.
- M1 + K3/K4, RH360x120x10, ankastre: çöz → mafsallı; tümü yeterli (alın PL 250×400×12 4 M12, ayak PL 310×400×12 4 M16, kaynak 0,11), f₁ 4,0 Hz, sehim 21 mm. AUDIT 0 hata. `bin/Uygulama` güncellendi.

## 2.6 (26.11.2026) — eleman bazında elle ayar
- **Girdi**: `MerdivenGirdi.Elle` (anahtar: K1 kiriş, S1 kolon + ayağı, M1/A1 mesnet) → `ElemanAyar` (Profil, Ankastre, LevhaB/L/T, Cap, Sutun, Sira, AralikX/Y, Hef; null = program). JSON'a kaydedilir; `Kopya` derin kopyalar. Test: `MER_TEST="Elle.M2.Hef=200;Elle.K3.Profil=RH200x100x5"`.
- **Model**: `Hat.K` / `Hat.ElleKesit`, `KolonB.K` (elemana özel kesit); düğüm `Ankastre` elle ayardan.
- **Hesap**: mesnet tasarımı `MesnetGruplari` (tür → elle düğüm tek başına, diğerleri bağlanan profile göre grup); `KisitliAdaylar` elle değerleri kısıt olarak uygular (verilmeyeni program seçer); `Duzen(Dugum)`, `KaynakMesnet(d)`, düğüm bazlı kapasite (stabilite). Yetmeyen elle düzene kısıtsız yeterli aday önerilir. `YetersizleriCoz` elle grupları değiştirmez.
- **Çizim / metraj / rapor**: kolon ayağı, betonarme mesnet ve levha yerleşim detayları her mesnet grubu için ayrı; metraj ve notlarda grup adları; elle kesitler tabloda.
- **Form** (`AnaForm.Elle.cs`): sağda "Seçili eleman" paneli; plan önizlemesinde tıklama (mesnet / kolon öncelikli, sonra kiriş) ve sonuç tablosundan seçim; Uygula / Programa bırak / Tüm elle değişiklikleri sil; elle elemanlar tabloda ✎, planda mavi nokta, seçili turuncu.
- **Ayrıca**: betonarme mesnet kotu `MesnetKotu` (basamaklı yüzey; önce yol ara değeriyle ~4,95 çıkıyor, KZ-28 görünüşte alçak, limon üstte kalıyordu); görünüşte alın levhası kiriş üstünü aşmaz.
- Doğrulama: Release 0 hata; elle yokken M1 (kullanıcı çizimi) ve örnek altlık sonuçları değişmedi; elle M2 (6 M16, hef 200) + K3 RH200x100x5 → yalnız onlar değişti, ayrı detaylar; AUDIT 0 hata; form ekran görüntüsü kontrol (`--ekran`, `MER_SEC`). Plan tıklaması canlı denenmedi.

## 2.7 (26.11.2026) — orta açıklık kesitten, dış sütun aralığı elle; kırım düzeltmesi
- **Orta açıklık Sx** (profilin iki yanındaki sütunlar arası) artık her zaman kesitten: `SxOto = ⌈max(6d; min(B,H) + 2d + 30)/10⌉·10`; aday listesindeki 150…330 seçenekleri kaldırıldı; levha eni Sx'i değiştirmez. Kullanıcı ekranında elle Sx = 120 iç ankrajları profil kenarına düşürüyordu.
- **ElemanAyar.AralikX** artık 4 sütunda dış sütun aralığı (Sx2); panelde "Dış sütun aralığı Sx2"; bilgide orta açıklık gösterilir. Yeni kontrol: levha kenar uzaklığı e ≥ 1,2·d0.
- **Kırım**: limon son rıhttan hat ucuna (kirişe) 10 cm'den fazla uzanınca kırım yapılmıyordu (kullanıcı M1: 13 cm → limon +5,05). Koşul: hat ucuna en yakın kol ve uzaklık < 60 cm. M1'de limon ucu +5,00.
- Sonuç değişimi (aday listesi daraldı): M1 alın PL 230×400×12 4 M12 (0,72), ayak PL 260×400×12 4 M20; örnek altlık alın PL 230×240×12 4 M12 (önce 410×240 8 M12). AUDIT 0 hata.

## 2.8 (26.11.2026) — panelde önerilen ölçüler
- Seçili mesnet panelinde çap / sütun / sıra değişince levha eni, boyu, dış sütun aralığı (4 sütunda) ve sıra aralığı `MerdivenHesap.OnerilenOlculer` ile kutulara yazılır (açık mavi; üzerine yazılabilir, Uygula ile kaydedilir). Sy ≥ 6d ve levha boyu ≥ profil + 40; Sx2 = 6d; B = Sx + 2·Sx2 + 2e. Test: `MER_SEC=M2`, `MER_SEC_KOMBO=Cap=20;Sutun=4;Sira=3` (M20 4×3 → 500×410, Sx2 120, Sy 160).

## 2.9 (26.11.2026) — ankrajlar levhaya yayılır
- Levha kenar payı `AnkrajDuzeni.KenarPayi = ⌈1,5·d0/5⌉·5` (en az 25; önce max(35; 2,2d)). Kontrol: e ≥ 1,2·d0.
- `Tasarla.Dagit`: verilmemiş aralıklar levhaya yayılır — sıralar kenarlarda pay bırakıp eşit; betonarme yan yüzde üst sıra kiriş üstünden ≥ max(6d; 80) (levha üstü kiriş üstünde olduğundan); 4 sütunda dış sütunlar levha enine. `AnkrajDuzeni.UstKenar / KenarY0 / KenarY1`; `UstAnkrajDerinligi` buradan; çizimde `Siralar()` üst kenardan.
- Kullanıcı durumu (M2 elle PL 600×450×20, 12 M20, 4×3, hef 400): önce sıralar ortalı → üst sıra kiriş üstünden 45 mm, "kenar mesafesi c ≥ 6d" 2,67 YETERSİZ; şimdi 120/145/145/40, YETERLİ (1,00).
- Hata düzeltmesi: `UstAnkrajDerinligi / AlinUstDerinligi` varsayılan düzeni türden değil düğümden (elle M2 çiziminde M1 düzeni kullanılıyordu).
- Panel önerisi (`OnerilenOlculer`) betonarmede üst payı 6d alır. AUDIT 0 hata.

## 2.10 (26.11.2026) — beton kenarı alt sıra
- `Dagit` betonarme yan yüzde alt sırayı da kiriş altından ≥ max(6d; 80) tutar (önce yalnız üst sıra). Panel önerisi kiriş yüksekliğiyle sınırlı ve 'bu çapla en çok N sıra sığar' bilgisi verir. Kullanıcı: delme sırasında kenar kırılması ve kopma için önemli. M2 PL 600×560, 12 M20: üst/alt 120/120 mm, yeterli. AUDIT 0 hata.

## 2.11 (26.11.2026) — çift basamak destek profili
- `BasamakDestekCift`: basamak altında iki destek profili, bükümlerin hemen içinde (`CizimUret.DestekKonum`: kenardan t + 10 mm + B/2). Hesapta alan ve atalet ×2, ağırlık ×2, metraj ×2; görünüş, basamak detayı ve kesitte iki profil. Form: 'Çift destek (iki yanda)' (bükme sacta açık). M1 R40x4: tek 0,35 → çift 0,20. AUDIT 0 hata.

## 2.12 (26.11.2026) — destek profili varken köşebent yok
- `MerdivenGirdi.KosebentsizBaglanti` (limonlar arası + bükme sac + destek profili): köşebent kaldırılır; destek profili uçları limon gövdesine çevre kaynaklı (a = 0,7·min(t)), sac uçları limona köşe kaynaklı. Hesap: uç tepkisi + basamak bağ çubuğu uç kuvvetleri (N, V, M; yatay yük kombinasyonları) yalnız destek uç kaynağına (sac kaynağı ihmal). M1 R40x4: tek 0,88 (Y6), çift 0,45. Çizimde köşebentler, metrajda KB pozları kalkar; formda köşebent alanı kapanır. AUDIT 0 hata.

## 2.13 (26.11.2026) — izometri, rıht no, yazı katmanı, çerçeveli pafta
- Izometri → aksonometrik (çıkış doğrultusu ekranda sağa, 30° yandan, 25° yukarıdan); limonda yalnız gerçek köşelerde kesit çizgisi (önce her çokgen noktasında, 'yatay çizgiler').
- Plan rıht numarası betonarme rıhtlardan sonra (2 beton rıhtta 3'ten); rıht numaraları ve B.A. yazıları YAZI (BEYKENT).
- Pafta: her görünüş IC ANTET çerçevesinde; sütun → satır yerleşimi (benzer yükseklikteki küçük detaylar yan yana), satır sonu sütun enine, sütun sonu pafta boyuna uzar. 4500 sabit yükseklik korunur. AUDIT 0 hata.
- 2.13 ek: çerçeveler arası 25 cm boşluk; çizim çerçevenin altına hizalı (iç pay 30).
- 2.13 ek: sütundaki artan boy satırlara, satırdaki artan en çerçevelere eşit paylaştırılır (önce son satır / son çerçeve alıyordu).

## 2.14 (26.11.2026) — düşey / yanal titreşim ayrımı, ayak gönyesi
- `Cozucu.Modlar`: ilk 6 mod, alt uzay yinelemesi (K⁻¹M, Rayleigh–Ritz, Cholesky + Jacobi). Test: basit kiriş 9,818 / 39,270 / 88,354 Hz (kapalı çözüm 9,817 / 39,270 / 88,357).
- `MerdivenHesap.Modlar` (frekans, düşey kinetik enerji payı); `FrekansDusey` (ilk düşey, ≥ 5 Hz), `FrekansYanal` (ilk yatay, ≥ 2,5 Hz; Sétra / ISO 10137), `TitresimUygun`. Form durum satırı, uyarı, Yetersizleri Çöz bilgisi ve rapor (mod tablosu) buna göre.
- M1 (RH360x100x10, K3/K4 RH200x100x5): 1. mod 3,49 Hz yanal (%0 düşey), 2. mod 4,94 Hz düşey → yanal uygun, düşey 5 Hz'in biraz altında. RH400x100x10: düşey 5,60 / yanal 3,62 → uygun.
- Rapor: sehim açıklaması göreli sehime göre düzeltildi.
- Görünüş: limon başı ayağı ile eğik limon birleşiminde gönye çizgisi + kaynak sembolü.
- Hesap süresi ~0,4 s (M1). AUDIT 0 hata.

## 2.15 (26.11.2026) — raporda 'elle' yok, ekler kaldırıldı
- Rapor ve paftada 'elle' ifadeleri kaldırıldı (eleman adı, notlar, tablolar); formda ✎ işareti sürüyor. Öneri notları rapora 'Programa bırak / Yetersizleri Çöz' cümlesi olmadan girer.
- PDF rapordan EK 1 (görünüşler) ve EK 2 (detaylar) kaldırıldı; rapor 12. SONUÇ ile biter (plan ve aksonometrik 2. bölümde kalır).

## 2.16 (26.11.2026) — 'limon kirişi' terimi
- Çizim, rapor, sonuç adları ve form metinlerinde 'limon' → 'limon kirişi' (ekleriyle: limonun → limon kirişinin, limonlar → limon kirişleri …); yalnız string literal içi, kod adları ve {…} ifadeleri dokunulmadı. Sonuçlar değişmedi (M1 kuvvetleri aynı). AUDIT 0 hata.

## 2.17 (26.11.2026) — aksonometride gizli çizgi, kesit etiketleri, ayak levhası çizimi
- Aksonometri: kenar + yüzey listesi (basamak üst yüzü ve büküm kenarları, sahanlık, limon kirişi yan yüzleri ve şeritleri, kolon, levhalar); her kenar 1 cm örneklenir, önünde yüz varsa çizilmez (düzlem derinliği A·X + B·Y + C, çokgen içi testi).
- Kesit etiketleri: kirişler (K – tür – kesit), basamak (sac + destek), sahanlık sacı, mesnet grupları (levha, ankraj), kolonlar; çakışmada aynı yönde kaydırılır.
- Ayak (döşeme) taban levhası çizimi plan / aksonometri / görünüşte gerçek ölçüde: limon kirişi boyunca L, enine B, ayak ortasında (`AyakLevha`); önce B × B kare çiziliyordu (profilden küçük görünüyordu; hesaptaki levha zaten L ≥ H + 40). AUDIT 0 hata.

## 2.18 (26.11.2026) — aksonometri düzeltmeleri, sahanlık kirişi kotu
- Aksonometri: limonlar arası basamak / sahanlık çokgeni limon kirişlerinin iç yüzünde kırpılır (altlık çokgeni dış yüze uzanıyordu → basamak uçları öndeki limon yüzünde görünüyordu); büküm yalnız ön / arka kenarda, uçta yok.
- Sahanlık kirişi (eğik olmayan hat) üst kotu her iki modda sacın altında (Hat.Ust: Egimli ? UstOfset : −SacT); önce limonlar arası modda +5 cm üst payı alıp sahanlığın üstüne çıkıyordu. K3/K4 orta düğümü 5,5 cm alçaldı (uçlar limon düğümünde).
- HatCokgenleri: ana kirişten alçak tali kirişin uzantısı ana kirişin uzak yüzünde de kesilir.
- Test aracı MER_PNG_KAT değişmez kültürle okunur. AUDIT 0 hata.

## 2.19 (26.11.2026) — çelik sac kaplamanın alt kotunda
- `KaplamaTurleri` kalınlık (mm, yapıştırıcı / harç dahil); `MerdivenGirdi.KaplamaKalinligi` (listeden otomatik, Elle girişte serbest). Kotlar bitmiş döşeme; `Model.KaplamaH` kadar çelik basamak / sahanlık sacı, limon kirişi (UstOfset) ve sahanlık kirişi iner. Mesnetler (döşeme, kiriş üstü = kat kotu) değişmez; kırım kiriş üstünü aşmaz.
- Çizim: görünüşte sac kaplama altında, kaplama üstü MIMARI çizgisi, kot işareti bitmiş kotta; aksonometri ve betonarme mesnet detayı da. Rapor kaplama satırında kalınlık. M1 mermer 3 cm: K3/K4 3,5 cm indi; sonuçlar değişmedi. AUDIT 0 hata.

## 2.20 (26.11.2026) — 'limonluk kirişi' terimi
- Kullanıcı isteği: tüm metinlerde 'limon kirişi' → 'limonluk kirişi' (ekleriyle). Hesap değişmedi. AUDIT 0 hata.

## Ankraj vidası detayı, ankraj açıklamaları, boya metrajı (27.11.2026 — CelikPlatform oturumunda, üç çelik programı)
- **Ortak dosya `CelikCati/AnkrajVidaDetayi.cs`** (çatıda doğrudan, merdiven ve platformda bağlantıyla derlenir): 1:2 ankraj vidası (dişli saplama) detayı — beton, delik, harç, saplama (diş gösterimi, eğik alt uç), levha, pul (ISO 7089), somun (ISO 4032), hef / levha / taşma / toplam boy L ölçüleri, üst görünüş. `Boy()` saplama boyu (5 mm yuvarlama), `DelikCapi()` kimyasal delik çapı (M12 → Ø14 …).
- **Uygulama açıklamaları** (`Notlar`): seçilen harca göre (epoksi / vinilester-hibrit / belirsiz / mekanik) sıralı ve açık metin — harç sınıfı ve τRk,cr alt sınırı, daha düşük sınıf kullanılmaz, saplama, delik çapı ve derinliği, temizlik, enjeksiyon, kürlenme, sıkma, levha. Kürlenme süresi ve tork **sayı olarak verilmez** (ürüne ve sıcaklığa bağlı; ürün föyü esas) — yanlış uygulama olmasın diye.
- **Boya metrajı** (dış ve dış + iç yüzey): pafta tablosu ve raporda. Kutu profilde köşe yarıçaplı dış / iç çevre × boy; levha ve sacda iki yüz. (Çatıda zaten vardı.)
- Doğrulama: üç program Release 0 hata; --test (platform örneği, merdiven `Desktop\MER CIZIM ORN.dwg`, çatı mimarisiz) hatasız; üç DWG Core Console AUDIT 0 hata; platform detay ve platform / merdiven boya tabloları PNG ile gözle kontrol. Çatı paftası ve PDF sayfaları görsel incelenmedi. `bin/Uygulama` üçünde güncel (programlar kapalıydı).

- **Antet yazı hizası (29.11.2026)**: `DwgYazici.SablonYaz` Prefabrik ile aynı — şablondaki tüm hizalı TEXT öğeleri aynı hizalı MTEXT olarak yazılır (eski font başlangıç noktası kaydırması giderildi), değer sütunu taşarsa yazı küçülür, MTEXT değerinde `%%%` → `%`. Release 0 hata; Platform örneği Core Console AUDIT 0 hata, antet PNG ile gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.

## 3.0 (30.11.2026) — Faz 3: tek omurga, kiriş üstü kolon, kat arası / temel üstü, kat sayısı
- Altlık: `sel_bel\celik_mer\mer1.dwg` (U merdiven, galeride boşta ara sahanlık; birim cm). Tek kat modellenir (alt K1-05, üst kat K2-05 aynı kesit).
- **Tek omurga** (`BasamakYeri.TekOmurga`): her kolda tek limonluk kirişi (omurga). Basamak ortasında omurgadan sac altına aynı profilden yükseltme (B kenarı omurgayla aynı hizada, H kol boyunca); yükseltmenin sağ ve sol yüzünden aynı profilden konsol, konsol altında yükseltme yüzünde aynı profilden kesilmiş kama guse (`GuseH` ≤ profil yüksekliği, 0 = profil; `GuseL`) + eğik yüzde `GuseKapakT` kapak sacı. **Basamak boyunca sürekli destek profili yok** (kullanıcı: "destek profili sadece guseli kiriş olacak"). Sahanlıklarda aynı guseli konsollar en çok `SahanlikKonsolAraligi` arayla (`CizimUret.SahanlikKonsollari`). Omurga üstü = yüzey − kaplama − sac − (konsol H + guse h) (`Model.DestekH`); guse alt ucunun yokuş yukarı kenarında `YukseltmeMin`; sahanlık kirişleri aynı seviyede.
- Yük: nokta yükü dışmerkezliğiyle (r × F) omurgaya burulma; hareketli yük ayrıca omurganın sol / sağ yanında ayrı yük durumları (FQA / FQB) → Y11–Y12 (1,2G + 1,6Q tek yan), S3–S4. Korkuluk eğik omurgada iki uçta (2×, dengeli).
- Kontroller (`TekOmurgaKontrol`): guse ucunda konsol + sac bileşik kesit, guse kökünde derin kutu kesit, yükseltme eğilmesi (tek yan, zayıf eksen), yükseltme – omurga ve konsol + guse – yükseltme yüzü çevre kaynakları.
- Model: ilk rıhtın gerisindeki mesnedin kat kotu başlangıç kotu (`MesnetKotu`; yol tam ilk rıhtta başlıyorsa bir rıht yukarıda sayılıyordu — eski hata).
- **Kiriş üstü kolon** (`KolonB.Bas`, `Altlik.KirisBandi`): MERDIVEN KOLON noktası KIRIS katmanındaki paralel çizgi çiftinin içindeyse kolon alt kat kirişi üstünden sahanlıktan geçip üst kattaki aynı kiriş altına (boy = H − kiriş h, kiriş h "(b/h)" yazısından). Baş düğümü `Tavan` (aşağı çeken tepki ankrajda çekme). Levha kiriş enine L ≤ kiriş genişliği, ankraj sıraları kiriş yan yüzünden ≥ max(6d; 80); sığmazsa kolon ekseni yalnız gerektiği kadar kiriş içine kaydırılır (`KolonB.Kayma`, mer1: 76 mm). Omurga – geçen kolon birleşimi tam nüfuziyetli küt kaynak + kolon içi diyafram (köşe kaynağı kontrolü dışında, notlu).
- **Kat sahanlığı kirişleri** iki ucu farklı kat seviyesindeyse (iki omurga arası) varış seviyesinde yatay, başlangıç ucu "Komşu kat" (KK) mesnedi. Tek omurga + kat arasında ilk rıhtın gerisine "Alt sahanlık" bölgesi.
- **Başlangıç** (`Baslangic`): kat arası / temel üstü (ilk rıhtın gerisindeki mesnet ve kirişler yok sayılır, ilk rıhtı kesen kiriş orada kesilir → döşeme (temel) ayağı). **Kat sayısı** (`KatSayisi`): tip merdiven; metraj ve boya kat sayısıyla çarpılır, rapora not.
- **Radyuslu köşe** (`PahYay`, varsayılan açık): konturdaki 45° eşit kollu pah 8 parçalı yaya çevrilir; sahanlık bölgesi köşeleri de yay (plan, aksonometri, yük alanı).
- Çizim: görünüşte yükseltme + destek kesiti + sahanlık konsolları, geçen kolon ve iki kiriş kesiti; plan kesikli destek / konsol profilleri, kiriş üstü levha ve kaydırılmış kolon; aksonometride destek, yükseltme, konsol, kolon levhaları; yeni detaylar: "Basamak detayı (tek omurga)", "Tek omurga basamak desteği – enine kesit" (h, l, kapak), "Kolon – betonarme kiriş bağlantısı". Metraj: BD (basamak konsolu, 2 adet), SK, YK, YS, KG, KS pozları.
- Yetersizleri Çöz: kaynak kirişle çözülmüyorsa en hafif yeterli limonluk kirişi (önceden en ağıra gidiyordu); geçen kolonda kolon cidarı.
- Doğrulama: Release 0 hata. mer1 (H = 4,00, q = 5, 4 kat, Çöz): RH250x150x10 omurga (0,74), R160x5 kolon (0,97), kolon levhası PL 290×200×12 4 M16 hef 250 (eksen 66 mm kaydı), f 6,0 Hz, hepsi yeterli; temel üstü varyantı yeterli. DWG Core Console AUDIT 0 hata (2612 nesne); plan / görünüş / aksonometri / detay / pafta PNG gözle kontrol; form ekran görüntüsü. M1 (arasında ve üstünde) sonuçları 2.20 ile birebir aynı. PDF sayfaları görsel incelenmedi; canlı AutoCAD ve kullanıcı denemesi yok.
- Açık: guse kökü kutu idealleştirmesi (yaklaşık); geçen kolon cidarı yerel (EN 1993-1-8 7.5) kontrolü yok; KK mesnedi tipik kat kabulü (temel üstü tek katta da kalır); pafta sağ üst sütun boş kalabiliyor.

## 3.1 (30.11.2026) — konsolsuz tek omurga, kısa yükseltme, Çöz önerileri
- Kullanıcı düzeltmesi: konsol profili yok. Basamak sacı omurga üstündeki **kısa yükseltmeye** ve iki yanındaki **kama guselere** oturur. Guse sacın altında, kökü yükseltme ve onunla aynı hizadaki omurga yan yüzüne kaynaklı; `GuseL` = 0 (varsayılan) → basamak / sahanlık ucuna 100 mm kalana kadar (`MerdivenHesap.GuseBoyu`), elle değer bunu aşamaz. Sahanlıkta guseler doğrudan omurga yanından (`Model.DestekH` = 0).
- Omurga basamağın hemen altında: `LimonUstFark` = max(rıht + büküm + 10 mm − sac, YukseltmeMin + (b/2 + H/2)·eğim) — arka büküm altında 10 mm boşluk, yükseltmenin yokuş yukarı kenarı en az `YukseltmeMin`.
- Hesap (`TekOmurgaKontrol`): sac şeridi guse üstünden konsol, kama guse + sac değişken derinlikli konsol (60 kesitte eğilme, birim yük yöntemiyle sehim), yükseltme tek yan eğilmesi, yükseltme – omurga ve guse kökü kaynakları. Genel basamak açıklık kontrolleri tek omurgada yapılmaz.
- Çizimler (plan, görünüş, aksonometri, iki tek omurga detayı) ve metraj (YK yükseltme, KG guse + kapak) yeni düzene göre; konsol pozları kaldırıldı.
- **Yetersizleri Çöz**: yetmeyen elemana özel elle kesit / levha-ankraj ayarları programa bırakılır (önceden elle K1 gibi bir ayar tüm büyütmeyi tıkıyordu); basamak sacı / büküm, guse h-l ve sahanlık guse aralığı adımları; çözülemeyen her eleman için belirleyici kontrole göre somut öneri (`OnerileriEkle`) hem form altındaki listede hem Çöz penceresinde ayrı maddeler. Kiriş üstü kolon levhası için öneri metni düzeltildi.
- Doğrulama: Release 0 hata; mer1 (4 kat, q = 5, Çöz) hepsi yeterli: RH250x150x8 omurga (0,74), R180x6 kolon (0,93), guse h 250 / l 625 (0,08); elle K1 = RH120x60x3 senaryosu Çöz ile çözüldü; DWG AUDIT 0 hata (2694 nesne); detay / aksonometri PNG gözle kontrol; M1 sonuçları değişmedi. Kullanıcı / canlı AutoCAD denemesi yok, PDF sayfaları görsel incelenmedi. `bin/Uygulama` güncel.

## 3.2 (30.11.2026) — kama uç yüksekliği, sahanlıkta hizalı guseler ve düz bağlar
- Kama guse uçta sıfırda bitmez: `GuseUcH` (varsayılan 50 mm) — hesapta derinlik uç → kök doğrusal, çizimde dörtgen, kapak sacı eğik kenarda; metraj ortalama derinlikle.
- Sahanlık (`Model.TekSahanlikBaglari`): iki paralel omurganın birlikte sahanlıkta kaldığı aralıkta guse yerleri iki omurgada aynı hizada (çizilmiş sahanlık kirişleri de yer sayılır, aralar en çok `SahanlikKonsolAraligi`); guseler yalnız dış yanlarda (`Model.TekKonsol`), iki omurga arasında çizilmiş kiriş olmayan yerlere program düz bağ kirişi ekler (`EkBaglar`; mer1: K9 ara sahanlık, K10 kat sahanlığı — KK mesnetli). Dışa devam eden çizilmiş kiriş varsa (K3 / K4) o yanda guse yok.
- Doğrulama: Release 0 hata; mer1 (4 kat, Çöz) hepsi yeterli (RH250x150x8, R180x6; basamak 0,07); AUDIT 0 hata (2733 nesne); plan ve enine kesit PNG gözle kontrol; M1 değişmedi. `bin/Uygulama` güncel (program kapatıldıktan sonra kopyalandı).

## 3.3 (30.11.2026) — kolon – limonluk kirişi birleşimi, hesapların gözden geçirilmesi
- **Kolon – limonluk kirişi birleşimi** (`Hesap.KolonBirlesim.cs`, sahanlıktan geçen kolon): EN 1993-1-8 Tb. 7.14 kolon yüzü plastikleşmesi (MipRd, MopRd, NRd, kn; etkileşim). Yetmezse kolon limonluk kirişi başlıkları hizasında kesilir, **geçme (diyafram) levhaları** (b0 + 50, kolon yüzünden 25 mm taşan, Ø30 havalandırma deliği) tam nüfuziyetli küt kaynakla; kontroller: levha çekme / basınç (Ff = Mip/(h1 − t1) + |N|/2 + Mop/(2b1)), kolon panel bölgesi kayması (2·t0·(b0 − t0)), panel cidar narinliği, küt kaynak / cidar kayması (burulma + kesme). Yeni detay "Kolon – limonluk kirişi birleşimi" (kol boyunca kesit + A-A plan kesiti) ve rapor 9.x bölümü. Çöz: birleşim yetmezse kolon büyütülür. mer1: Mip ≈ 70–78 kN·m → R180x6 yetmedi, Çöz R180x8; td 10 mm.
- **Burkulma boyu**: kırık (gönye) noktaları tutulu sayılmaz; tutulu noktalar mesnet, kolon, başka kirişin bağlandığı düğüm. Tek omurgada yanal burulmalı burkulma boyu da tutulu noktalar arası (basamaklar yanal tutmaz). **İkinci mertebe B1** = 1/(1 − Pr/Pe1) (Cm = 1) kiriş ve kolon etkileşimlerinde.
- **Tek omurga ek kontroller**: kama guse kök kesmesi, gövde narinliği h/tw ≤ 5,70√(E/fy), kapak sacı b/t ≤ 1,40√(E/fy); **basamak ucu çökmesi** = omurga burulma dönmesi × konsol + guse sehimi ≤ L/150 (servis, tek yan); **sahanlık sacı** (mesnet: kiriş eksenleri + guseler; L = 2 × en uzak nokta uzaklığı; σ ≤ 0,9fy, δ ≤ L/200) — tek omurgada kontrol, diğer modlarda uyarı (ara profil aralığı önerisi). mer1: 5 mm sac 70 cm açıklıkta yetmedi → Çöz guse aralığı 50 cm + sac 6 mm.
- Rapor 8. bölüm tek omurgada guse değerleriyle (önceden sıfırlar yazıyordu).
- **Doğrulama düzeltmesi:** csproj her Release derlemesinde `bin/Uygulama`'ya kopyalıyor (`UygulamaKlasorunuGuncelle`); bu oturumda 3.0–3.2 kayıtlarındaki "M1 sonuçları 2.20 ile aynı / değişmedi" karşılaştırmaları **yeni sürümü kendisiyle karşılaştırdığı için geçersizdir**. 2.20 ikilisi / kaynağı yedekte olmadığından gerçek karşılaştırma yapılamadı. Faz 1/2 modlarını etkileyen değişiklikler: burkulma boyu + B1, `MesnetKotu` düzeltmesi (yol tam ilk rıhtta başlıyorsa), `PahYay` (45° pahlar yay), kiriş bandındaki kolonun kiriş üstü kolon olması, Çöz'ün elle ayarları bırakması, sahanlık sacı uyarısı.
- Doğrulama: Release 0 hata; mer1 (4 kat, Çöz) hepsi yeterli; DWG AUDIT 0 hata (2876 nesne); PDF 21 sayfa — 13–16. sayfalar PNG'ye çevrilip gözle kontrol (basamak, birleşim bölümleri); detay PNG gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.

## 3.4 (30.11.2026) — mafsallı çift kesme lamalı kolon birleşimi, kaynaklar, tablo satır kaydırma
- Kullanıcı: geçme levhalı (kolonu kesen) birleşim uygun değil, kolon kesilmeyecek, limonluk kirişi kolonun alnına bağlanacak; tip seçimi bana bırakıldı. Rijit kaynaklı seçenek katalogdaki en kalın kolonla da yetmiyor (yüz dayanımı ~55 < ~70 kN·m); alın levhalı bulona yer yok (üstte sac, yanlarda 15 mm). **Seçim: çift kesme lamalı bulonlu mafsallı** (`KolonLimonMafsalli`, varsayılan açık): kolon yüzüne atölyede iki düşey lama, limonluk kirişi aralarında, yatay bulonlar lamalardan ve kirişin iki gövdesinden (2 kesme düzlemi). Kesme, eksenel kuvvet, burulma (lamalarda T/s kuvvet çifti) aktarılır; eğilme aktarılmaz.
- Çözücü: `Cubuk3D.MafsalI/J` (uç dönmelerinin statik yoğuşturulması); `Model.KolonUclariniMafsalla`.
- Birleşim kontrolleri (`Hesap.KolonBirlesim.cs`, M16–M24 × 2–3 bulon, lama kalınlığı ≤ t0·fu0/fyp): bulon kesme / çekme / etkileşim (ÇYTHYE 13.3), ezilme (gövde, lama), kenar yırtılması, lama gerilmesi (V·e, N), lama düzlem dışı, lama–kolon köşe kaynağı, kolon yüzü (EN 1993-1-8 Tb. 7.13 boyuna levha). Rijit seçenekte yalnız Tb. 7.14 yüz kontrolü (kolon kesilmez). Detay "Kolon – limonluk kirişi birleşimi, çift kesme lamalı" (görünüş + A-A); görünüş / plan / aksonometride limonluk kirişi kolon yüzünde 10 mm boşlukla biter, lama ve bulonlar görünüşte.
- Kaynaklar: kama guse – basamak sacı ve kapak sacı – guse gövdesi boyuna kaynakları (q = V/h) eklendi.
- Çöz: tur tekrarlı (en çok 3); basamak ucu çökmesi limonluk kirişi büyütmesiyle çözülür (sac kalınlaştırma yalnız sac kontrolleri için); sac değişikliği her durumda listelenir. mer1 Çöz: kolon R180x8, limonluk kirişi RH250x150x10, sac 6, guse aralığı 50 cm, birleşim 2 × PL 80×230×12 + 2 M16 8.8 — hepsi yeterli, f 5,6 Hz.
- Pafta tablolarında sığmayan yazı alt satıra geçer (satır yüksekliği artar); Merdiven bilgilerine birleşim satırı; nottaki "l = 0 mm" (girdi değeri) yerine gerçek guse ölçüleri.
- Doğrulama: Release 0 hata; DWG AUDIT 0 hata; PDF 21 sayfa, basamak tablosu sayfası ve detay / görünüş PNG gözle kontrol. Kullanıcı denemesi yok. `bin/Uygulama` derlemeyle güncel.

## 3.5 (30.11.2026) — Çöz katalog dışı kutular, Minimumda Çöz
- Kullanıcı ekranı (mermer, RH250x150x8, R200x8): K1/K2 sehim 1,06/1,15, K4 kaynak 1,15 ve Çöz çözemiyordu — katalogdaki en büyük dikdörtgen kutu RH250x150x10 bile sehimde 1,007. Çöz artık katalog dışı yaygın kutuları da dener (`GenisKutular`: RH300x100…400x200x12,5, R220…300) ve seçince "katalog dışı, bulunurluğunu kontrol edin" yazar. Sonuç: RH300x150x8 + R220x8, hepsi yeterli.
- **Minimumda Çöz (en hafif)** düğmesi (`MerdivenHesap.MinimumCoz`, CelikPrefabrik'teki gibi): kesitler en hafif katalog kutusundan, sac / guse / aralık / ankraj varsayılandan başlar, Yetersizleri Çöz büyütür, sonra limonluk kirişi, kolon ve sac daha hafif adaylarla geri denenir (titreşim sınırı da korunur). Geometri, yük, kaplama, elle ayarlar değişmez; çelik kg önce / sonra ve değişen girdiler gösterilir. Test: `MER_MIN=1`. Kullanıcı girdileriyle: RH300x150x8 + R200x5 (54 s), f 6,2 Hz.
- Birleşim: "lamalar kolon yüzüne sığar" kontrolü (b1 + 2tf + 2√2a ≤ b0 − 4t0) — önce R50x4 kolon geçebiliyordu.
- Tuzak (yine): perl `s|…|…|` deseninde `\|\|` boş eşleşip dosya başına satır ekledi (Hesap.cs; temizlendi). Desende `|` varsa index tabanlı değiştirme kullan.
- Doğrulama: Release 0 hata; AUDIT 0 hata. `bin/Uygulama` derlemeyle güncel (program kapalı). Kullanıcı denemesi yok.

## 3.6 (30.11.2026) — çok katlı merdiven (zemin + tip katlar), notlar tablosu satır kaydırma
- Kullanıcı: "4 kat gösterdiğimde 4 kat çizimini ver, başlangıç temelden veya döşemeden olsun". `Baslangic`: Kat arası / Temel üstü / **Döşeme üstü** (yeni). KatSayisi > 1 iken başlangıç yalnız **en alt katı** belirler; ana hesap tip kat (kat arası, `TipGirdi`), `MerdivenHesap.Zemin` en alt kat (temel / döşeme üstü, KatSayisi = 1). Zemin sonuçları "Zemin kat – " önekiyle `Tumu`, uyarılar "Zemin kat:" önekiyle; HepsiYeterli ve Çöz (HatYeter / KolonYeter) ikisini kapsar.
- Kiriş adları altlık sırasından korunur (`Model.KirisAdlari`; temel / döşeme üstünde kaldırılan kirişin numarası atlanır, ek bağlar ilk kiriş sayısından devam) — tip ve zemin katta aynı ad.
- Çizim: tip kat görünüşleri "TİP KAT – ", zemin katta değişen kirişler (boy ya da mesnet dizisi farklı) "ZEMİN KAT (TEMEL / DÖŞEME ÜSTÜ) – " görünüşleri; **genel aksonometri n kat** (1:50, zemin + tip katlar kat yüksekliğiyle üst üste; `Izometri(h, katlar)`). Plan tek (tip). Metraj / boya zemin + (n − 1) tip (aynı satırlar birleşir, farklılar "(zemin kat)").
- Sahanlık guseleri: hizalı guse olmayan aralıklarda tek omurga yerleşimi, aralık ölçütü planda sahanlık alanı (kırığa kadar eğik omurga da) — zemin katta kat sahanlığı ucunda sac 80 cm konsol kalıyordu.
- Pafta notlar tablosu da satır kaydırmalı (`Satir(new[] {1.0}, n)`).
- Doğrulama: Release 0 hata; mer1 4 kat temel üstü (kullanıcı girdileri, RH300x150x8 / R220x8) hepsi yeterli; döşeme üstü + Çöz ve tek kat + Çöz hatasız; M1 hatasız çalışıyor; DWG AUDIT 0 hata; genel aksonometri ve pafta PNG gözle kontrol. Kullanıcı denemesi yok. `bin/Uygulama` derlemeyle güncel.

## 3.7 (30.11.2026) — aksonometri bakış açısı otomatik
- Kullanıcı: "perspektifi anlaşılır bir açıdan çiz". `Izometri`: bakış açısı sabit (30° / 25°) değil; yatayda 15° adımla 24 yön × düşeyde 25 / 32 / 40° adaylar, kaba örneklemeli gizli çizgi hesabıyla taşıyıcı kenarların (kiriş, kolon, basamak) görünen oranı en yüksek açı seçilir (yüksek bakışa ve tam cepheden bakışa küçük ceza). Genel çok katlı görünüş tek kattaki açıyı kullanır (`_sonAci`). Denenip bırakılanlar: görünen toplam uzunluk (bir kolu kendi eğimi doğrultusunda basık gösterdi) ve "en kötü kol" puanı (iki kolu üst üste bindiren açıyı seçti).
- mer1: iki kol, ara sahanlık, kat sahanlığı ve kolonlar ayrı okunuyor (PNG gözle kontrol); 4 katlı genel görünüş aynı yönden. Hesap süresi değişmedi, çizim ~20 s. AUDIT 0 hata. Kullanıcı denemesi yok.

## 3.8 (30.11.2026) — kat sahanlığı plandan, başlangıç mesnedi detayı, kotlar, genel görünüş
- Kullanıcı: "başlangıçta basamak döşemeye veya temele mesnetlenecek; kat sahanlıkları planla örtüşmüyor; başlangıç mesnetlenmesinin detayını ver; kotları yaz her kat için; genel bir görünüş al (bütün katlar)".
- Kat sahanlığı (tek omurga) plandaki MERDIVEN konturundan kurulur (`Altlik.Konturlar`, `Model.KatSahanligiKonturdan`): son rıhtın ilerisindeki kontur + uzak kenar; kollar arası boşluğun ortasından varış (Üst) / başlangıç (Alt) sahanlığına bölünür. Kontur kenarlarından betonarme yüze (KIRIS / KOLON / PERDE) dayananlar sac için çizgisel mesnet (`KenarDestekleri`, ankrajlı kenar köşebendi kabulü).
- Sahanlık guse erimini (basamak konsolu + 15 cm) aşıp betonarme yüze dayanan yerlerde guse yerine omurgadan o yüze düz kiriş, ucu ankrajlı mesnet (iki omurgalı ve tek omurgalı sahanlık aralıklarında). mer1'de sahanlık sacı oranı 14,7 → 0,91.
- Çöz: kiriş üstü kolona lamalı birleşim varsa limonluk kirişinde önce genişliği artmayan kesitler denenir (RH300x200x8 yerine RH300x150x10; kolon ve ayak levhası gereksiz büyümez).
- Döşeme / temel üstü başlangıç: limonluk kirişi ayağı yatay kesimle taban levhasına oturur; levha boyu kol boyunca oturma izi H / sin α + 40 (önce kısa kenar + 40 idi, iz levhadan uzundu). İlk basamakların kama guseleri betona girmiyor: beton üstünde kesilip oturur (`GuseKok`; görünüş, detay, aksonometri).
- Yeni detay "BAŞLANGIÇ MESNEDİ DETAYI – DÖŞEME / TEMEL ÜSTÜ" (`CizimUret.Baslangic.cs`): yandan limonluk kirişi ayağı, ilk basamaklar + yükseltme + guse, taban levhası, ankrajlar (hef), beton kalınlığı (temel h / döşeme d), kotlar; altında levha planı. Çok katlıda zemin kat hesabından "ZEMİN KAT – " önekiyle paftaya. Eski "LİMON AYAĞI LEVHASI ANKRAJ YERLEŞİMİ" bu detaya katıldı.
- Kotlar: aksonometride başlangıç, her kat sahanlığı ve ara sahanlık bitmiş kotları. Çok katlıda yeni "GENEL GÖRÜNÜŞ (n KAT)" (1:50, yandan, ekran yatayı ilk kol doğrultusunda): kat döşeme hizaları, alt döşeme / temel çizgisi, kotlar.
- Doğrulama: Release 0 hata; mer1 4 kat (RH300x150x8 / R220x8 + Çöz → RH300x150x10 / R250x8) ve tek kat temel üstü hepsi yeterli; detay, genel aksonometri ve genel görünüş PNG gözle kontrol. Kullanıcı denemesi yok.

## 3.9 (01.12.2026) — Minimumda Çöz: kolon ayağı çözülemiyordu
- Kullanıcı: "dün kurtarıyordu, bugün çözüm bulamıyor". Güncel `mer1.dwg` (30.11 21:13) ile temel / döşeme üstü başlangıçta Minimumda Çöz limonluk kirişini en hafif yeterli kesit diye RH300x200x8'e genişletiyordu; lamalı birleşim kolonu R300x10'a, kolon ayağı levhası K1-05 (40/90) genişliğine sığmayınca kolon ayağı (oran 2,4) çözülemiyordu.
- `YetersizleriCoz`: çözüm sonunda kiriş üstü kolonun ayağı yetmiyorsa limonluk kirişi genişliği bir alt kademeyle (en çok 3 kademe) sınırlanıp çözüm baştan tekrarlanır (`_limonBmax`); yeten ilk sonuç alınır.
- mer1 (RH300x150x8 / R200x5, C30, q = 5): kat arası, 1 kat temel üstü, 4 kat temel üstü Minimumda Çöz → RH300x150x10 (kolon R200x5 kalır) hepsi yeterli; 4 kat döşeme üstü Çöz → RH300x150x10 hepsi yeterli. 4 katta Minimumda Çöz süresi ~190 s (önce ~65 s, sonuç yetersizdi). Kullanıcı denemesi yok.
- Rapor tabloları (01.12.2026): hücreye sığmayan yazı alt satıra geçer, satır yüksekliği uzar, sayfa bölününce başlık satırı yinelenir (`RaporTablo.TabloS`; ortak `PdfYazici.Tablo` diğer çelik programları için değiştirilmedi). Sonuç tablosunda "Zemin kat – …" adları kesit sütununa taşıyordu. PDF sayfaları PNG ile gözle kontrol edildi.
- 11.12.2026: antet proje adı + çizim tarihi (ayrıntı: oturumlar/claude-20261211-antet-tarih-proje.md).
