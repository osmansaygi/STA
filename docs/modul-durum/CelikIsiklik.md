# Çelik çatı ışıklığı (CelikIsiklik)

- Klasör: `CelikIsiklik/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). AutoCAD gerekmez, altlık DWG istemez.
- Amaç: galeri boşluğunu çevreleyen betonarme parapetlerin üstüne cam / polikarbon kaplamalı çelik ışıklık. Kullanıcı girdisi: alt kot (parapet üstü), alt kottan yükseklik, biçim (tonoz / düz / beşik / kırma), kısa ve uzun açıklık (parapet akslarından).
- Bağlantılı (değiştirilmeyen): `CelikCati/{Cizim,CizimGdi,CizimPdf,Profiller,CelikAntet,AnkrajVidaDetayi,Ruzgar}.cs`, `GesRaporu/PdfYazici.cs`. Parapet'ten kopya: `Kesit.cs`, `DwgYazici.cs` (ölçü stili "CELIK ISIKLIK OLCU (BEYKENT)"), form / pafta iskeleti.
- Kısayol: masaüstü "Çelik Işıklık.lnk" → `CelikIsiklik/bin/Uygulama/CelikIsiklik.exe` (Release derlemesi oraya kendiliğinden kopyalanır). Simge `Varliklar/isiklik.ico` (Monolit: fildişi parapet, turuncu çevre kirişi, kobalt tonoz, cam).

## 1.0 (01.12.2026)
- **Geometri** (`Geometri.cs`): x kısa, y uzun açıklık, z alt kottan. Tepe = çelik üstü (kaplama üstünde). Tonoz: daire yayı (f ≤ L/2), en az 6 parça; camda kemer çokgen (düz cam), polikarbonda gerçek yay (ince nokta, `Eksen`). Düz: kısa açıklık boyunca eğim (%), alçak / yüksek kenarda kısa dikme; yüksek ayak oval delikli kayıcı (itki yok). Beşik: mahyada rijit mertek çifti. Kırma: mahya bölgesinde çerçeveler, 4 kırma merteği, kısa mertekler, aşıklar yatay halka; Lx = Ly → piramit (köşegen çerçeve). İsteğe bağlı yan düşey yüz (yan dikmeler). Alın yüzlerinde dikme + yatay kayıt.
- **Hesap** (`Hesap.cs`, `Cerceve.cs` düzlem çerçeve rijitlik çözücüsü): yükler G (cam 25 kN/m³ / PC tablo + tutucu + aşık), kar TS 498:2021 Çizelge 3 + TS EN 1991-1-3 (tonoz 0,8 / μ3 dengesiz, beşik-kırma μ1 dengesiz), rüzgâr TS EN 1991-1-4 (tonoz Şekil 7.11 yaklaşık, düz Tablo 7.2, beşik 7.4, kırma 7.5; cpi +0,2/−0,3; W1/W2/W3 iki yönden), deprem TBDY 13 (1,2·SDS·Ie·W), bakım Q. 16 dayanım + 6 servis kombinasyonu.
- Kontroller: cam (Roark 4 kenar mesnetli, lamine ω = 0, ısıcam rijitlik payı, ESG 80 / TVG 46,7 MPa, l/100, alt cam lamine), polikarbon (tipik yük tablosu aşık aralığı, panel 1,05 m, Rmin), kemer H1 + B1 (KLx = 0,6 gelişim), aşık çift eksenli, kırma / kısa mertek, alın dikmesi / kaydı, çevre kirişi (burulma, genişlik ≥ kemer + 40, ≥ 100), kaynaklar, kemer ayağı 2 ankraj (ACI 17: parapetin iki yüzü kenar, itki devrilmesi T = H·hck/(bck/2) − V), gergi (yalnız çekme; basınçta iki ayak sabit modele geçer). Yapısal en küçükler: kemer ≥ 60 mm, aşık ≥ 50 (cam) / 40 (PC), dikme ≥ 50, et ≥ 3.
- "Yeterli Kesitleri Öner": iki tur (çevre kirişi değişince geometri değişir).
- **Çıktı**: plan 1:50, A-A enine 1:20, B-B boyuna 1:50, alın görünüşü 1:20, kemer ayağı 1:5, aşık – kemer – kaplama 1:5, kimyasalda ankraj vidası detayı, bilgiler / notlar / kemer düğüm koordinatları / metraj / boya; pafta 4500 cm. PDF rapor 10 bölüm (parapete aktarılan karakteristik tepkiler dahil).
- Test: `CelikIsiklik.exe --test <cikti.pdf>` (`ISK_TEST="Ad=değer;…"`, `ISK_ONER=1`, `ISK_YALNIZ_HESAP=1`); `--ekran <png>` (`ISK_SEKME`); `--simge <ico> [png]`.

## Doğrulama (01.12.2026)
- Release 0 hata / 0 uyarı. Örnekler `CelikIsiklik/ornek/` (tonoz, düz, beşik + gergi + yan yüz, kırma; öneri sonrası): tümü yeterli. Tonoz 4×12 m f 1,0: R 2,50, G itkisi elle wL²/8f ile uyumlu.
- DWG: Core Console 2027 AUDIT 0 hata (4 örnek). Pafta / görünüş PNG, form ekranı ve PDF sayfaları (s1, s6) gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.

## Açık / sınırlar
- Tonoz rüzgâr katsayıları Şekil 7.11'in yaklaşık eğrileri (h/d = 0); kırma mertek yükü sürekli kısa mertek kabulüyle (w = q·t/2).
- Polikarbon aralık tablosu tipik değer — ürün föyüyle teyit. Konya karında (Sk 1,54, μ3 2,0) PC tonozda aşık aralığı ~0,5 m'ye iner.
- Yan yüz camı ve alın camı basitleştirilmiş tek panel kontrolü; alın görünüşünde yan dikmeler çizilmiyor.

## 1.1 (01.12.2026) — kullanıcı istekleri (düz, döşemeye oturan örnek: +23,08, H 0,70, 2,80 × 8,95)
- **Çevre kirişi kaldırıldı**: her dikme / kemer ayağı kendi taban levhasıyla (PL x × y × t, `LevhaT` girdisi, öneride 10–30 mm aranır) 2 ankrajla doğrudan döşemeye ya da parapete bağlanır. Ayak mafsallı: ankraj çekmesi yalnız emmeden. Saçak aşığı ayak / dikme üstü düğümünde.
- **Parapetsiz mesnet**: parapet yüksekliği 0 → alt kot = döşeme üstü; `DosemeKalinlik` (ankraj derinliği), `DosemeTasma` (varsayılan 0,10 m: galeri kenarı verilen aksın içinde, kullanıcı açıklığı her yandan 10 cm fazla veriyor). Ankraj kenar uzaklığı c = 100 mm; levha döşeme kenarından taşmaz kontrolü.
- **Kiriş taşması**: yan dikmeli biçimde kiriş dikme dış yüzünden en az `KirisTasma` (0,05 m) dışarı uzar (analizde konsol), uç kapak levhası; dikme üst ucu kiriş altına kaynaklı, kiriş kesintisiz, kiriş içinde dikme yüzleri hizasında 2 berkitme levhası. Yeni kontrol "Dikme – kiriş birleşimi kaynağı" (N + M + V, gerekirse tam nüfuziyetli).
- **Minimum kesitlerle hesapla** onay kutusu: her hesapta öneri çalışır, seçilen kesitler forma yazılır.
- Yeni detaylar: "DİKME – DÖŞEME (PARAPET) BİRLEŞİMİ (1:5)" kesit + levha planı, "DİKME – KİRİŞ BİRLEŞİMİ (1:5)". Alın yüzünde alt kayıt + dikme ayak levhaları. Uzun not satırları DWG 256 karakter sınırı için bölünür.
- Doğrulama: Release 0 hata / 0 uyarı, `bin/Uygulama` aynı; kullanıcının ölçüleriyle `ornek/ISIKLIK_duz_dosemeye.*` tümü yeterli (RH140x80x4, PL170×190×15, 2 M10 hef 80); 5 örnek Core Console 2027 AUDIT 0 hata; enine kesit, plan, detay ve form gözle. Kullanıcı denemesi yok.
- **1.1.1 (02.12.2026)**: üst şeride "En Az Metraj (Minimum Kesitle Çöz)" düğmesi (öneriyi tüm elemanlara uygular, çelik ağırlığını önce / sonra gösterir; kemer aralığı değiştirilmez). Parapet üstünde eğik kemer ayak izi levhaya sığmazsa levha parapete göre sınırlanır, kemer ucu kuş ağzı kesilir (oturma ≥ kemer genişliği kontrolü). Varsayılan tonoz ve kırma artık yeterli. 5 örnek AUDIT 0 hata.
- **1.1.2 (02.12.2026)**: uç (alın) kemerlerin dikme / ayak levhaları ve alın dikmeleri aks hizasında (önce içe kaydırılıyordu). Döşemeye oturan uç ayakta ankrajlar dikmenin dış yanına alınır (levha dışa uzar; iç kenara uzaklık ≥ 6d kontrolü). Planda aks balonu / aks adı yok (kullanıcı isteği). Release 0 hata, `bin/Uygulama` güncel (kullanıcı programı kapattıktan sonra kopyalandı); örnek DWG AUDIT 0 hata.
