# Poz numarası, adı, birimi ve kapsam denetimi — 06.12.2026

Birincil kaynak [YFK 2026 İnşaat Analizleri](https://webdosya.csb.gov.tr/v2/yfk/2026/01/in-aat-analiz-1-20260115162935-20260120125449.pdf). PDF 195–206 sayfalarının başlıkları ve ilgili ölçü/not metinleri tekrar okundu; 195. sayfa görüntüsü ayrıca incelendi. [Resmî Mayıs 2026 birim fiyat listesi](https://webdosya.csb.gov.tr/v2/yfk/2026/05/n-aat-Birim-Fiyatlar-2026-May-s-20260504130338.pdf) arama kaydı da aynı dört kodu/aralığı içeriyor. Fiyatlar programa alınmıyor.

## Kalıp iskelesi: programın dört pozunun tamamı

- 15.185.1005 — Çelik borudan kalıp iskelesi yapılması (0,00-4,00 m arası); m³; PDF 195 / basılı 190.
- 15.185.1006 — Çelik borudan kalıp iskelesi yapılması (4,01-6,00 m arası); m³; PDF 196 / basılı 191.
- 15.185.1007 — Çelik borudan kalıp iskelesi yapılması (6,01-8,00 m arası); m³; PDF 197 / basılı 192.
- 15.185.1008 — Çelik borudan kalıp iskelesi yapılması (8,01-10,00 m arası); m³; PDF 198 / basılı 193.

1007'de birim öncesi boşluk, 1008'de açılan parantez kaynakta düzensizdir; programda anlamı değiştirmeden yazım düzenlendi. Dört kodun tamamı doğruydu; eski çizimdeki kısaltılmış açıklamalar tam adla değiştirildi. Numara, başlık, eşik ve birim tek salt okunur katalogdadır. Dört kalem de poz özetinde görünür; kullanılmayanların miktarı sıfırdır. Genel toplam, yalnız dört satırın varlığına dayanarak tamamlandı sayılmaz; eksik bölge denetimi devam eder.

## Aynı 15.185 fasikülünün kalan sekiz pozu

PDF 199–202: 15.185.1021 / 1022 / 1023 / 1024 ön yapımlı bileşenlerden tam güvenlikli **dış cephe iş iskelesi** kalemleridir; birimleri m². 1021 ve 1022 genişlik sınıfı 60–90 cm, 1023 ve 1024 genişlik sınıfı 90–120 cm; ilkleri 3,01–51,00 m, ikincileri 51,01 m sonrası içindir. Bunlar kalıp altındaki taşıyıcı boşluk m³ hesabına eklenmez.

PDF 203–204: 15.185.1031 ve 1032 tam güvenlikli **tavan iş iskelesi** kalemleridir; birimleri m³. 1031 başlığı 3,01–21,5 m, 1032 başlığı 21,51 m ve sonrasıdır. Ölçülerinde tavan yüksekliğinden 1,50 m düşme ve iş iskelesine özgü katsayılar bulunur. Kalıp taşıyıcı iskelesinin 10 m üzeri devamı değildir; aynı m³ birimi bunları eşdeğer yapmaz. 1032 gövde metnindeki 21,50 m notu başlığıyla çelişir; bu başka imalat için idare açıklaması olmadan yorum yapılmaz.

PDF 205–206: 15.185.1041 Sistem T güvenlik ağı, 15.185.1042 Sistem S ve Sistem U güvenlik ağı; birimleri m². Kalıp iskelesi boşluk hacmine eklenmez.

Sonuç: bu resmî fasikülde 12 kalem vardır; taşıyıcı çelik boru kalıp iskelesi kapsamı dört kalemdir. Bu kapsamda atlanan devam pozu yoktur. Farklı kurum, ihale özel pozu veya 10 m üstü kurulum için ayrıca onaylı tarif gerekir; program numara tahmin etmez.

## Ölçü ve istisna kontrolü

- Ölçü 1: gerçek altlık–kalıp arası boşluk, eğimli tavanda ortalama yükseklik. Eski sürümün uç yükseklikler farklı sınıflara geçtiğinde hesabı durdurması fazla kısıtlayıcıydı; ortalama net yükseklikten poz seçimine düzeltildi.
- Ölçü 2/3: tünel-galeri kemer altı ve su deposu tavanı için boşluk hükümleri var. ST4'te bulunmayan özel geometri otomatik ölçülmez.
- Ölçü 4: bağımsız çerçeve/kiriş/kolon genişliği idare kararıdır; model eşleşmiyorsa uyarı tam hesabı engeller.
- Not 1: kolon/kiriş/perde/guse vb. ile iskele malzemeleri hacimden düşülmez.
- Not 2: üçgen payanda boşluğu; yatay kol kalıp yüksekliğinin yarısını aşamaz, dikmeli hacme ikinci kez eklenmez.
- Not 3: 1 m altı duvar/ters kiriş, 0,50 m altı portafo/saçak, 1,50 m altı lento istisnaları var. Program bağımsız duvar/lento hacmi üretmez; dar saçak açık seçim ve ölçü kontrolüyle hariçtir.
- Not 4: tabliye iskelesi varken iç kolon/perdeye ayrı iskele eklenmez.
- Not 5: özel kayar kalıp bu pozdan hesaplanmaz; kapsam dışı seçilir.
- Not 6: çıkan malzemenin yükleniciye kalması hacme ek/indirim değildir.
- Komşu PDF 194 / 15.180.1007: tünel kalıp sisteminde kalıp iskelesi bedeli dahildir; ayrıca aynı hacme ikinci bedel yazılmaz. ST4 imalat sistemini kesin bildirmediğinden kullanıcı kapsamı denetler.

## Kanıt ve sınır

Güncellenen çekirdek testleri tam dört ad/birim/kod ile eğimli yüzeyin ortalama yüksekliğini de denetler. Native komut testi çizimde dört kodun ve dört tam başlığın bulunmasını, kullanılmayan üç pozun 0,00 olmasını ve 400 m³ toplamını doğrular. Bu denetim, ST4'te yer almayan uygulama tabanı/kurulum şekli ve özel ihale hükümlerinin otomatik bilindiği anlamına gelmez.
