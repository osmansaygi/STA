# Çelik parapet dikme ve kuşakları (CelikParapet)

- Klasör: `CelikParapet/` (net10.0-windows WinForms, PDFsharp 6.2, ACadSharp 3.1.12). AutoCAD gerekmez.
- Amaç: çatı döşemesindeki betonarme babalar üstüne çelik dikme + iki yüzde yatay kutu kuşak; bir yüzde mekanik kaplama (taş vb.), arka yüzde suya dayanıklı örtü (fibercement vb.).
- Bağlantılı (değiştirilmeyen): `CelikCati/{Cizim,CizimGdi,CizimPdf,Profiller,CelikAntet,AnkrajVidaDetayi,Ruzgar}.cs`, `GesRaporu/PdfYazici.cs`. Markiz'den kopya: `Kesit.cs`, `DwgYazici.cs` (ölçü stili "CELIK PARAPET OLCU (BEYKENT)"), form iskeleti.
- Kısayol: masaüstü "Çelik Parapet.lnk" → `CelikParapet/bin/Uygulama/CelikParapet.exe`.

## 1.0 (27.11.2026)
- **Altlık** (`Altlik.cs`, örnek `ornek/PARAPET.dwg` = kullanıcının `D:\projeler\projeler2026\ser_mimarlik\kos_idari\CZM_RPR\PARAPET.dwg`): `PARAPET` katmanında bir ya da iki çoklu çizgi (iki yüz → köşe ortalamasıyla eksen; yaylar bulge ile), hat ekseninden ≤ 0,6 m kapalı dörtgenler = babalar (dikme baba ortasında), "KAPLAMA" geçen yazı = kaplama tarafı; kesit: kot yazısı + KOT CIZGISI, kot çizgisine oturan dörtgen = baba, üstünde en yüksek dar öğe = dikme, küçük kutular = kuşak kotları, ince uzun düşey çizgiler = kaplama alt/üst ucu (bloklar patlatılır). Birim babadan anlaşılır. AutoCAD'de açık dosya geçici kopyadan okunur.
- **Yükler** (`Hesap.cs`): TS EN 1991-1-4 qp(ze = parapet üstü − zemin), 7.4.1 Tablo 7.9 (φ = 1, l/h ara değer) serbest uçtan A/B/C/D, seçenekle köşelerde dönüşlü köşe değerleri; açıklık yükü bölgelerin boy ağırlıklı ortalaması. Kaplama ağırlıkları dışmerkez (dikmede sabit moment, kuşakta burulma). TBDY 2018 Böl. 13: Fe = 0,4·SDS·Ie·(1+2z/H)·W (Be/Re = 1, sınırlı). İnsan itme yükü üst kenarda. Kombinasyonlar Y1…Y7 (±), servis S1/S2.
- **Kuşak**: dikmelerde mesnetli sürekli kiriş (`SurekliKiris`, açı-deplasman, uç konsollar); her yüz net basıncın tamamı; Mx (düşey) + My (yatay, zayıf eksen) + burulma (AISC H3.2), sehim yatay L/(kaplama sınırı), düşey L/300.
- **Dikme**: konsol, taban kuvvetleri kuşak mesnet tepkilerinden; H1, kesme, K = 2 narinlik, üst uç sehimi H/150, dikme + 2 kuşak ≤ baba genişliği (kullanıcı kuralı).
- **Ayak**: taban levhası (basınç bloğu, iki doğrultu), ankraj: kimyasal (ACI 17 tam) ya da **döküm öncesi gömülü (varsayılan)** — ankraj donatısı kabulü (koni yerine baba boyuna donatısına bindirme notu + gerekli As), ankraj – dikme yüzü sıkma aralığı. Kaynaklar: kuşak – dikme köşe kaynağı, dikme – levha (köşe yetmezse tam nüfuziyetli küt).
- **Çıktı**: plan 1:100 (dikme no, bölge/cp, aralık ölçüleri, yay R), tipik kesit 1:10, arka yüz açınımı 1:100 / düşey 1:50, dikme ayağı ve kuşak birleşimi 1:5, kimyasalda ankraj vidası detayı; bilgiler, notlar, dikme taban kuvvetleri, metraj, boya. PDF rapor 9 bölüm (babalara aktarılan yükler + babada gerekli donatı dahil).
- Form: kaplama listeleri (dış: taş, traverten, porselen, HPL, kompozit, GRC, fibercement, alüminyum; arka: fibercement 8/10/12, betopan, kompozit, HPL, sac, yok). "Yeterli Kesitleri Öner": kuşak (aynı parapete dik genişlik, et ≥ 3) ve dikme (doğrusal tarama, geometrik koşullar dahil).

## Doğrulama (27.11.2026)
- Release 0 hata. Örnek: 55,31 m hat (2 yay R 14,2 m), 21 baba 30×30×40, kesit +15,00, dikme 240, kaplama 10–245 cm, 6 kuşak (27,4 + 40 cm aralık). qp = 1,03 kN/m² (vb 28, III, ze 17,85), cp A 3,4. Varsayılan RH200x100x6 dikme + RH100x50x3 kuşak, PL260×260×15 + 4 M20 gömülü hef 360: tümü yeterli (dikme 0,98, ankraj kenar mesafesi 60 = sınır). Çelik ≈ 5,9 t. Babada gerekli boyuna donatı her yüzde ≈ 670 mm² (D2/D20).
- Kimyasal ankraj seçilirse 30 cm babada koni kopması ~12 kat yetersiz (beklenen; bu yüzden varsayılan gömülü).
- DWG: Core Console 2027 AUDIT 0 hata (2500 nesne). Pafta / görünüş PNG ve form ekranı gözle kontrol. PDF sayfaları görsel incelenmedi. Kullanıcı / canlı AutoCAD denemesi yok.

## Açık / sınırlar
- Kapalı hatta son–ilk dikme arası kuşak açıklığı hesaba katılmıyor (uyarı verir).
- Yayda eğrilik burulması ihmal; kuşak yay boyu açıklıkla.
- Babanın kendisi (donatı, döşemeye bağlantı) yalnız bilgi olarak: gerekli As tablosu; betonarme kontrolü projede.
- Test: `CelikParapet.exe --test <altlik.dwg> <cikti.pdf>` (`PRP_TEST="Ad=değer;…"`, `PRP_ONER=1`, `PRP_PNG_KAT`); `--ekran <png> [dwg]` (`PRP_SEKME`); `--simge <ico> [png]`.

## 1.0.1 (27.11.2026) — plan çizgisi düzeltmesi (kullanıcı: "çizim bu hatlarda düzgün değil")
- `Hat.Noktalar(ofset)`: her parça kendi normaliyle ofsetlenir, birleşimlerde ofset doğruları kesiştirilir (gönye). Önce parça başı atlanıyordu; köşelerde önceki parçanın normali kullanıldığı için düz parçalar (alt kenar, iniş kolları) eğik çiziliyordu. Hesap etkilenmez (yalnız plan çizimi: yüzler, kuşaklar, kaplamalar). Plan PNG gözle kontrol.

## 1.0.2 (27.11.2026) — kapalı bant parapet hattı (kullanıcının `PARAPET_2.dwg`'si)
- Parapet iki yüz + uç kapaklarıyla tek kapalı çoklu çizgi çizilmişse (bant genişliği 2·Alan/Çevre < 1 m): en kısa iki kenar uç kapağı, aradaki iki yanın karşılıklı köşeleri ortalanarak açık eksen (`Altlik.BantEkseni`). PARAPET katmanındaki diğer çizgiler yok sayılır (uyarı). Önce kapalı bant eksen halkası sanılıyordu: 102,8 m kapalı hat, 45 m hayali açıklık → bütün kesitler yetersiz görünüyordu.
- Örnek `ornek/PARAPET_2.dwg` (L hat 51,10 m, 20 baba): varsayılan kesitlerle tümü yeterli (dikme 0,98+, ankraj M16). `PARAPET.dwg` sonuçları değişmedi.

- **Antet yazı hizası (29.11.2026)**: `DwgYazici.SablonYaz` Prefabrik ile aynı — şablondaki tüm hizalı TEXT öğeleri aynı hizalı MTEXT olarak yazılır (eski font başlangıç noktası kaydırması giderildi), değer sütunu taşarsa yazı küçülür, MTEXT değerinde `%%%` → `%`. Release 0 hata; Platform örneği Core Console AUDIT 0 hata, antet PNG ile gözle kontrol. Kullanıcı / canlı AutoCAD denemesi yok.
