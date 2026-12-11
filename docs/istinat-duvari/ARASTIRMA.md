# Betonarme istinat duvarı programı — araştırma ve hazırlık (08.12.2026)

Durum: **hazırlık**. Kod yazılmadı, derleme/yayın yok. Bu belge hesap esaslarını, kaynakları, test verisini ve önerilen program yapısını toplar.

## 1. Kaynaklar (okunan)

| Kaynak | Ne alındı | Yer |
|---|---|---|
| TBDY 2018 Bölüm 16 (İMO Ankara sunumu, AFAD resmî metniyle aynı denklemler) | 16.8.3–16.8.4 taşıma gücü / kayma, 16.12 dayanma yapıları, Tablo 16.2, 16.3, 16.7 | `kaynak/tbdy-*.png` |
| AFAD/İMO "Kısım 16 örnekleri" Örnek 1 | Konsol istinat duvarı sayısal çözüm (test verisi) | `kaynak/afad-ornek1-*.png` |
| TS 500:2000 | 6.2.6 yük birleşimleri, 8.1 kesme, 10.3.3 temel, 11.2.3 plak, 12 duvar donatı kuralları | metin (§4) |
| Kullanıcının Sta4CAD istinat hesapları | 13 adet `.ist` + PDF rapor + DXF: Naya Dere (2025) 6 kesit, Nikah Salonu (2024) 7 kesit, Köşk (2022) rapor | §6 |
| Kullanıcının son istinat paftası `ND_IST_SU.dwg` | Pafta düzeni, donatı gösterimi | `kaynak/sta4cad-cizim-ornegi-naya.png` |

Doğrulanamayan: **TS 7994** (Zemin dayanma yapıları) metnine ulaşılamadı; statik durumdaki devrilme/kayma güvenlik sayıları bu standarttan teyit edilmedi (bkz. §3.4, ayar olarak bırakılır).

## 2. Deprem katsayıları ve toprak itkisi (TBDY 16.12)

- **Yatay / düşey eşdeğer deprem katsayısı:** `kh = 0,4·SDS / r`, `kv = 0,5·kh` (± en olumsuz yön; aktif ve pasifte aynı işaret).
- **Tablo 16.7 — r:** en fazla 120·SDS (mm) yerdeğiştirmeye izin verilen ağırlık tipi duvar **2,0**; 80·SDS (mm) **1,5**; ankrajlı / yerdeğiştirmesine izin verilmeyen **1,0**. Yüksek boşluk suyu basıncı artışı olabilecek doygun zeminde r ≤ 1. (Sta4CAD hesaplarında kullanıcı r = 1,5 seçmiş.)
- **Toplam itki (16.23):** `Pt = K·(1 ∓ kv)·(½·γ*·H² + q·H) + Psu + ΔPsu`.
- **Ka / Kp (16.24, Mononobe–Okabe / Coulomb):** ψ duvar arka yüzünün yatayla açısı, β arka zemin eğimi, δd duvar–zemin sürtünmesi, φ′d tasarım kayma direnci açısı.
  - β ≤ φ′d − θ: `Ka = sin²(ψ+φ′d−θ) / { cosθ·sin²ψ·sin(ψ−θ−δd)·[1 + √( sin(φ′d+δd)·sin(φ′d−β−θ) / (sin(ψ−θ−δd)·sin(ψ+β)) )]² }`
  - β > φ′d − θ: `Ka = sin²(ψ+φ′d−θ) / [cosθ·sin²ψ·sin(ψ−θ−δd)]`
  - `Kp = sin²(ψ+φ′d−θ) / { cosθ·sin²ψ·sin(ψ+θ)·[1 − √( sinφ′d·sin(φ′d+β−θ) / (sin(ψ+θ)·sin(ψ+β)) )]² }` (pasifte δ = 0)
- **θ (16.26):** su temel tabanı altında `θ = atan(kh/(1∓kv))`, γ* = γ; su üstte, dinamik geçirimsiz zemin `θ = atan(γd/(γd−γsu)·kh/(1∓kv))`, γ* = γd − γsu; dinamik geçirimli zemin `θ = atan(γ/(γd−γsu)·kh/(1∓kv))`, γ* = γd − γsu. Statikte θ = 0.
- **Dinamik pay:** `Kad = Kat − Ka`; bileşke duvar yüksekliğinin **orta noktasında** (topuk etrafında serbestçe dönebilen duvarda statikle aynı noktada alınabilir).
- **Eğim:** aktif itki duvar arka yüzü normaline en fazla (2/3)·φ′ açıyla; pasif sıfır eğimle.
- **Dinamik su (16.19, geçirimli kohezyonsuz):** `Δpsu = (7/8)·0,4·SDS·γsu·√(z·dsu)`, `ΔPsu = (7/12)·0,4·SDS·γsu·dsu²`, su yüzünden 0,6·dsu aşağıda.
- **Duvar ve üstündeki zemin bloğunun eylemsizliği:** AFAD Örnek 1'de her parçaya yatay `kh·W`, düşey `(1 ∓ kv)·W` uygulanmış; Sta4CAD de "Duvar Kütlesi Deprem Yükü" ve "duvar içinde kalan zemin bölgesi ek deprem yükü" seçeneğiyle aynı şeyi yapıyor. Program bunu varsayılan açık uygular.
- **Bodrum perdeleri (16.11, Tablo 16.6)** ayrı konudur (rijit, `0,2(γHb+q)` + `Δp = 0,4·SDS·γ·Hb`); ilk sürümde kapsam dışı, ileride "bodrum perdesi" modu olarak eklenebilir.

## 3. Stabilite tahkikleri

### 3.1 Devrilme (16.21)
`Edev ≤ Rdev / γRdev`, deprem durumunda **γRdev ≥ 1,3**. Moment noktası ön ampatman ucu (A). Aktif itkinin düşey bileşeni Rdev tarafında (Sta4CAD "devrilme tahkikinde aktif yüklerin düşey bileşenini kullan = Evet").

### 3.2 Kayma (16.8.4, Denk. 16.9)
`Vth ≤ Rth + 0,3·Rpt`; drenajlı `Rth = Ptv·tanδ / γRh`, drenajsız `Rth = Ac·cu / γRh`; `Rpt = Rpk / γRp`.
Tablo 16.2: **γRv = 1,4** (taşıma gücü), **γRh = 1,1** (sürtünme), **γRp = 1,4** (pasif).
Tablo 16.3 tanδ: yerinde dökme beton – sıkıştırılmış taban zemini **0,6**; önüretimli 0,4; beton–beton 0,5; beton–taban kayası 0,5.

### 3.3 Taşıma gücü (16.8.3)
`qo ≤ qt = qk / γRv`; qk Terzaghi–Meyerhof/Hansen genel denklemi (Nq = e^(π tanφ′)·tan²(45+φ′/2), Nc = (Nq−1)cotφ′, Nγ = 2(Nq−1)tanφ′; şekil, derinlik, eğiklik, zemin eğimi, taban eğimi katsayıları). Pratikte kullanıcı **qt'yi zemin etüdünden** girer (Sta4CAD'de "Zemin tasarım taşıma gücü"); program isterse qk'yi parametrelerden de hesaplar. Taban gerilmesi: e ≤ B/6 trapez, aşarsa zeminden ayrılma ile üçgen yeniden dağılım.

### 3.4 Statik (depremsiz) güvenlik sayıları — **ayar**
TBDY yalnız deprem durumunu bağlar. Kullanıcının Sta4CAD ayarları: devrilme 1,5 (deprem 1,3), kayma 1,5 (deprem 1,1), pasif 1,4, toptan göçme 1,1 / 1,1 (TBDY 16.30 akış: γRk ≥ 1,1 deprem). Literatürde TS 7994'e atfen 2,0 / 1,5 / 3,0 geçiyor ama metin doğrulanmadı. **Varsayılan: Sta4CAD değerleri (kullanıcının mevcut uygulaması), formda değiştirilebilir.**

### 3.5 Toptan göçme (16.30 / 16.31, Bishop dilim yöntemi)
`γRk = Σ[c′b + (Ws(1−kv) − c′b·sinα/γRk − ub)·tanφ′ / mα] / Σ[Ws(1−kv)·sinα + kh·Ws·(cosα − Hc/Rd)]`, deprem γRk ≥ 1,1. Sta4CAD raporunda yer alıyor. **İkinci aşama** (ilk sürümde yok; raporda "yapılmadı" notu).

## 4. Betonarme tasarım (TS 500)

- **Yük birleşimleri:** 1,4G + 1,6Q (6.3); yanal toprak itkisinde **1,4G + 1,6Q + 1,6H (6.9)** ve **0,9G + 1,6H (6.10)**; deprem G + Q + E ve 0,9G ± E. Sta4CAD dosyasındaki birleşimler: (1,4 / 1,6 / 0), (1 / 1 / ±1), (0,9 / 0 / ±1). Kullanıcının tercihi (H'nin 1,6 ile çarpılıp çarpılmadığı) sorulacak.
- **Kesitler:** gövde tabanı (kritik), gövde ara kesitleri (donatı kesme kotu), ön ampatman (alt çekme), arka ampatman (üst çekme, üstündeki zemin + sürşarj − taban basıncı), varsa kayma dişi.
- **Eğilme:** TS 500 eşdeğer dikdörtgen blok, 1 m şerit. **Kesme:** etriyesiz `Vd ≤ Vcr = 0,65·fctd·b·d` (kesit d kadar içeride).
- **En az donatı:** duvar düşey ve yatay toplamı ≥ 0,0015·Ag, aralık ≤ 1,5t ve 300 mm, m²'de ≥ 4 çiroz (TS 500 12.3); temel her doğrultuda ≥ 0,002, aralık ≤ 250 mm (10.3.3); tek doğrultulu plak gibi ≥ 0,002, dağıtma ≥ asalın 1/5'i (11.2.3). Kullanıcının Sta4CAD ayarları: en az pursantaj 0,003, rötre düşey 0,0025 / yatay 0,0015, arka yüze 1/3, ana aralık 8–20 cm, dağıtma ≤ 30 cm, Ø12 dağıtma, paspayı 5 cm, kenetlenme 40Ø, kanca 8Ø, en büyük demir boyu 12 m.
- Malzeme: kullanıcı örnekleri C30 / B420C; TBDY binalarda C25 alt sınırı.

## 5. Çizim beklentisi (kullanıcının mevcut paftası)

`ND_IST_SU.dwg` (Naya Dere, Sta4CAD DXF'inden derlenmiş, 6 kesit / 6 çerçeve): her kesitte
- Duvar enkesiti: eğimli gövde (tepe 25 cm), ön/arka ampatman (eğimli üst yüz), donatılar (düz ve noktalı), çirozlar, poz balonları ("⑤ 25ø12/25"), kot / yükseklik ölçüleri, barbakan (dren borusu + filtre).
- Sağda donatı açılımları (poz, adet, çap, aralık, l=…, parça boyları).
- METRAJ bloğu: malzeme, beton m³, kalıp m², duvar uzunluğu, paspayı, notlar ("Geri dolgu malzemesi stabilize dolgu olacaktır", "Barbakanlar ø20/200 cm şaşırtmalı").
- Poz tablosu (Poz, Adet, Çap, Uzunluk, Ağırlık) + çiroz tablosu (b, T) + toplam kg.
- Programda bunlara ek: BEYKENT antet / çerçeve (Çelik programlarındaki `CelikAntet` düzeni, pafta yüksekliği kuralı), kesit anahtar planı (ops.), PDF hesap raporu.

## 6. Test verisi

1. **AFAD Örnek 1** (`kaynak/afad-ornek1-*.png`): SDS 0,5, r 2 → kh 0,1, kv 0,05; φ′d 30°, β 10°, ψ 90°, δd 0, γ 18, H(sanal arka düzlem) 7,158 m; Ka 0,374, Pa 172,46 kN/m; kv yukarı: θ 6,01°, Kat 0,462, Pad 38,55; Edev 684,3 ≤ 1110,2/1,3; Vth 252,1 ≤ 249,1 + 0,3·38,6. Parça ağırlıkları tabloda. (Not: örnek Ka'yı δd = 0 ile hesaplayıp itkiyi β açısıyla bileşenlere ayırıyor; program bunu tutarlı biçimde kendi kuralıyla yapacak, karşılaştırmada bu fark not edilecek.)
2. **Sta4CAD `.ist` dosyaları** (düz metin "anahtar değer"): girdi (γ, φ, δ, Mu = tanδ, SDS → Ao, q, qt → Fzd, Fck/Fyk, güvenlik katsayıları, donatı ayarları) ve geometri (`a1 a3 a4 dp1 dp2 Hz Ht Ht2 dt Hd dd Lt Ho`) + Sta4CAD çözüm sonuçları aynı dosyada. Programa **.ist içe aktarma** eklenirse kullanıcının 13 eski hesabı birebir regresyon testi olur:
   - `D:\projeler\projeler2025\oncan_mimarlik\naya\dere\dere_istinat\statik_ist\{350,380,605,661,858,871}.ist`
   - `D:\projeler\projeler2024\mustafa_suticen\nikah_salonu\ISTINAT\{178,220,282,298,386,755}.ist`
   - Köşk raporu `D:\projeler\projeler2022\mustafa_suticen\kos\CZM_RPR\KOS_ISTINAT_RPR.pdf` (H 5,15 m, SDS 0,665, r 1,5 → kh 0,177; θ 11,01°; Kat 0,449 / 0,419; perde tabanı 10ø22/10).
3. Kullanıcının elindeki Excel hesapları (`D:\projeler\proje yardimcilari\EXCEL_PROGRAM\...\TBDY_2018_istinat_duvarlari\`, üçüncü taraf paketi) ikincil karşılaştırma.

## 7. Önerilen program yapısı

Çelik programları düzeninde bağımsız uygulama (AutoCAD gerekmez): `IstinatDuvari/` net10.0-windows WinForms, ACadSharp 3.1.12 (DWG), PDFsharp 6.2 (rapor); ortak `CelikCati/{Cizim,CizimGdi,CizimPdf,CelikAntet}.cs` ve `GesRaporu/PdfYazici.cs` bağlantılı. Kısayol `bin/Uygulama/IstinatDuvari.exe`.

- `Girdi.cs` — geometri (H, gövde tepe/taban kalınlığı, ön/arka yüz eğimi, ön ampatman, arka ampatman, temel kalınlığı uç/kök, diş, ön dolgu yüksekliği), zemin (γ, γd, φ′, c, δd, tanδ, β, q, YAS kotu, geçirimlilik), deprem (SDS, r), taşıma gücü qt, malzeme, güvenlik katsayıları, donatı ayarları, duvar uzunluğu / derz aralığı.
- `Itki.cs` — Ka/Kp/θ, statik + dinamik + sürşarj + su basınç diyagramları.
- `Stabilite.cs` — devrilme, kayma (+ diş/pasif), taban gerilmesi, eksantrisite; ± kv iki durum, statik + deprem.
- `Betonarme.cs` — kesit iç kuvvetleri (birleşimler), As, Vcr, en az donatı, donatı seçimi (çap/aralık), gövde donatısını kademeli kesme, kenetlenme/bindirme.
- `Donati.cs` — poz üretimi (gövde ön/arka, temel alt/üst, filiz, dağıtma, çiroz), açılım boyları, metraj.
- `CizimUret.cs` + `DwgYazici.cs` — kesit 1/25 (veya 1/50), açılımlar, tablolar, notlar, barbakan, BEYKENT antet; önizleme.
- `Rapor.cs` — PDF: girdiler, katsayılar (denklem numaralı), yük tablosu, stabilite, taban gerilmesi, betonarme, metraj.
- `IstOku.cs` (ops.) — Sta4CAD `.ist` içe aktarma + karşılaştırma testi.
- "Boyut Öner": verilen H için B, ampatman, kalınlıkları tarayıp tüm tahkikleri sağlayan en ekonomik kesit (Çelik programlarındaki "Yeterli kesit öner" gibi).

## 8. Kullanıcıya sorulacak kararlar

1. Bağımsız program (Çelik serisi gibi) mı, AutoCAD komutu mu?
2. İlk sürümün kapsamı: konsol (T / L) yeterli mi; dişli, nervürlü (payandalı), ağırlık/taş duvar, bodrum perdesi, toptan göçme ne zaman?
3. Betonarmede H yük katsayısı: TS 500 1,6H mı, Sta4CAD gibi deprem birleşimleriyle mi?
4. Duvar boyunca kademeli kesitler (Naya'daki gibi birden çok yükseklik) tek dosyada çoklu kesit mi olacak?

## 9. Kullanıcı kararları (08.12.2026)

1. **Bağımsız program** (Çelik serisi gibi, `IstinatDuvari/`).
2. İlk sürüm kapsamı: **konsol T / L** (eğimli gövde, ön/arka ampatman, su, sürşarj, arka zemin eğimi). Kayma dişi, toptan göçme, nervürlü sonraki sürümler.
3. Betonarme: **TS 500 1,4G+1,6Q+1,6H ve 0,9G+1,6H dahil**, deprem birleşimleriyle birlikte en elverişsiz.
4. **Sta4CAD `.ist` içe aktarma** eklenecek; eski kesitler regresyon testi.

## 10. Betonarme istinat duvarı türleri ve programdaki karşılıkları (09.12.2026 gece çalışması)

Dünyada yaygın kullanılan betonarme / beton istinat duvarı biçimleri web araştırmasında bulunan kaynaklarla (Çorum kaynaklı Türkçe "dayanma yapıları" ders notu PDF, PCI prekast payandalı duvar belgesi, MacGinley "Reinforced Concrete Design" payandalı duvar bölümü özetleri, Pamukkale Üniversitesi istinat duvarı tezi) ve TBDY 2018 16.12 ile karşılaştırıldı; payanda plak katsayıları (s²/12, s²/16) bu kaynaklardaki yaygın yaklaşık yöntemdir. Hesap esası her türde TBDY 2018 (itki, deprem, güvenlik katsayıları) ve TS 500 (birleşimler, kesit) olarak kaldı.

| Tür | Uygulama alanı (tipik H) | Programda | Hesap modeli |
|---|---|---|---|
| Konsol T (ön + arka ampatman) | 2–7 m, en yaygın | var (1.0'dan beri) | gövde temele ankastre konsol; ampatmanlar konsol |
| L (yalnız arka ampatman) | ön tarafta komşu / yol sınırı | var: ön ampatman = 0 | aynı; Boyut Öner sıfır ampatmanı korur |
| Ters L (yalnız ön ampatman) | arka tarafta komşu sınırı, kazı içi | var: arka ampatman = 0 | aynı; kayma zorlanır → Boyut Öner kayma dişi önerir |
| Kayma dişli (gövde altında / topuk ucunda) | kayma yetersiz, temel genişletilemiyor | **1.2 yeni** | pasif yükseklik = ön dolgu + diş derinliği, katkı PasifOran·Rpt (TBDY 16.9 varsayılan 0,3); diş kökü 1,4 × azaltılmamış pasif kuvvetle konsol |
| Ağırlık (donatısız beton) | ≤ 3 m, bahçe / yol kenarı | **1.2 yeni** | stabilite aynı; gövde 0, 1/3, 2/3 kesitlerinde σçekme ≤ fctd, σbasınç ≤ 0,85·fcd, V ≤ 0,65·fctd·t; temel çıkıntıları 6M/t² ≤ fctd; donatı yok |
| Payandalı (counterfort, nervürlü) | 6–12 m, yüksek duvar | **1.2 yeni** | gövde ve topuk payandalar arasında sürekli plak (p·s²/12 mesnet, p·s²/16 açıklık); payanda T kesitli konsol kiriş, eğik çekme donatısı; yatay / düşey bağlar plak tepkisiyle; kesit boyu = bir payanda aralığı |
| Bodrum perdesi (üstten döşemeyle tutulu) | bodrum katı çevresi | **1.2 yeni** | K0 = (1 − sinφ′)(1 + sinβ) + M–O artımı, r = 1; altta ankastre üstte mafsallı kiriş (sayısal çözüm); stabilite yapı bütününde |
| Ön payandalı (buttress) | nadir; payanda ön tarafta basınçta | yok | payandalı modelin işaret değiştirmiş hali; talep olursa eklenebilir |
| Kademeli / eğimli gövde | yüksek konsol duvarda ekonomi | var: tepe ≠ taban kalınlığı, arka yüz donatısı kademeli | — |
| Raf (relieving platform), fore kazık, ankrajlı perde, diyafram, palplanş, gabion, donatılı zemin (MSE) | özel zemin / derin kazı | kapsam dışı | temel tipi ya da taşıma sistemi farklı; ayrı program gerektirir |

Notlar:
- Payandalı duvarda payanda betonu ve üstündeki zemin hacmi metre başına dağıtılarak stabiliteye katılır; payanda aralığı değişince kesit boyu da aralığa eşitlenir.
- Bodrum perdesinde r = 1 alınması TBDY Tablo 16.7'deki "yerdeğiştirmesine izin verilmeyen duvar" satırıdır; perde tepkisi R raporda verilir, döşeme / yapı hesabına aktarılmalıdır.
- Ağırlık duvarında temel çıkıntısı temel kalınlığından uzunsa program uyarı verir (donatısız çıkıntıda ≤ kalınlık önerilir).
- Doğrulama: Sta4CAD çözümlü 12 `.ist` dosyasının 200 değeri tür eklemeleri sonrası 1.1 ile birebir aynı (`--karsilastir`). Yeni türler için bağımsız bir yazılım karşılaştırması yapılmadı; elle kontrol edilen ara değerler (payanda M, bodrum R) rapor tablolarında görülebilir.
