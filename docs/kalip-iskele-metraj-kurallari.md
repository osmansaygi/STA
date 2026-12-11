# ST4 kalıp iskelesi metrajı

`KALIPISKELEMETRAJ`, Yardımcı / Genel ve BEYKENT / Metraj menülerindedir. ST4 seçilir, Metrajı çiz düğmesine basılır ve çizimde yer seçilir. Açılış ekranı kat özetidir; taban ve özel bölge düzenlemeleri Bölge ayarları sekmesindedir. Komut satırı sürümü `-KALIPISKELEMETRAJ`, aynı dosya için kaydedilmiş kararları kullanır. Kaynak ST4 değiştirilmez.

## Tarif dayanağı ve poz seçimi

Dayanak [YFK 2026 İnşaat Birim Fiyat Analizleri](https://webdosya.csb.gov.tr/v2/yfk/2026/01/in-aat-analiz-1-20260115162935-20260120125449.pdf), basılı sayfa 190–193 / PDF sayfa 195–198, çelik borudan kalıp iskelesi 15.185.1005–1008 tariflerinin ölçü ve notlarıdır. Bu sürüm 2026 tarif kataloğudur; otomatik fiyat veya farklı kurum/yıl uyarlaması yapmaz. Sözleşmedeki özel ölçü hükümleri ayrıca değerlendirilmelidir.

- 15.185.1005 — Çelik borudan kalıp iskelesi yapılması (0,00-4,00 m arası), m³.
- 15.185.1006 — Çelik borudan kalıp iskelesi yapılması (4,01-6,00 m arası), m³.
- 15.185.1007 — Çelik borudan kalıp iskelesi yapılması (6,01-8,00 m arası), m³.
- 15.185.1008 — Çelik borudan kalıp iskelesi yapılması (8,01-10,00 m arası), m³.

Tam adlar tek katalogdan hem poz atamasına hem çizime aktarılır; kaynak PDF'deki boşluk ve eksik açılan parantez yazımı düzeltilmiştir. Sade poz toplamında yalnız kullanılan kalemler gösterilir. Ayrıntılı hesap dökümü seçilirse dört pozun tamamı, kullanılmayanlar 0,00 olacak şekilde çizilir. [06.12.2026 poz tamlık denetimi](../tools/KalipIskele20261206/poz-kontrol/denetim.md) aynı fasiküldeki diğer sekiz pozun neden bu hesaba eklenmediğini açıklar.

Poz kurulum yüksekliğine atanır; hacim kademelere bölünmez. Örneğin 100 m² × 5,20 m = 520 m³, tamamı 15.185.1006'dır. Hesaptan önce yüksekliği yuvarlama yapılmaz. Tarifte açık kalan santimetre aralıkları (ör. 4,005 m) otomatik poza sokulmaz; eksik/kontrol olarak kalır. YFK 2026 kitabının tamamında (704 sayfa) 10 m üstü kalıp iskelesi pozu yoktur; **kullanıcı kararı (06.12.2026): 10 m'yi aşan kurulum 15.185.1008 (8,01-10,00 m) pozuna yazılır** ve tabloya not düşülür. 1009 gibi numara üretilmez, 1031 tavan iş iskelesine geçilmez.

## Taban ve subasman (kullanıcı kuralı, 06.12.2026)

- Subasman döşemesine iskele yazılmaz: kat 0 (temel üstü) ve adı SUBASMAN / SU BASMAN olan kat. Bu döşemeler üst katın tabanıdır.
- İlk kat, altında subasman döşemesi varsa ona, yoksa radye üstüne, o da yoksa temel üstüne (ST4 kat 0 kotu) kadar ölçülür. Kat 0 yoksa taban uydurulmaz, eksik kalır.
- Her döşemenin, ST4 alan 4 tipi (tek doğrultu/asmolen/dişli) ne olursa olsun, üst yüzü altlıktır; merdiven/sahanlık da altlıktır (not düşülür). Merdiven/sahanlığın kendi iskelesi incelenmeli olarak kalır.
- 40 cm'den dar şerit parçalar (kiriş bandı/kaçıklık artığı) aynı döşemenin bitişik parçasının tabanını alır.
- Saçak/konsol adayı bir alt kattaki döşemeye oturuyorsa dikmeli hesaplanır; kat atlayıp temele/çok alttaki döşemeye iniyorsa "yüksek saçak-konsol" olarak inceleme ister.

## Ölçü hesabı

Ölçü, iskelenin bastığı gerçek yüzey ile kalıp alt yüzeyi arasındaki boşluktur. Dikmeli bölge için V = yatay izdüşüm alanı × ortalama net yükseklik. Eğimli düzlemde alan ağırlık merkezindeki yükseklik, doğrusal yükseklik alanının tam ortalamasıdır. Ölçü 1'de belirtilen vasati irtifa nedeniyle eğimli bölgenin pozu da bu ortalamadan seçilir; uç yükseklikler 4/6/8 m sınırını geçse bile sırf bu nedenle bölge dışlanmaz. Bütün bölgede tabanın kalıp altında kalması ayrıca denetlenir.

Ölçü 2 tünel/galeri kemer altı boşluğunu, Ölçü 3 su deposunda tavan ile gerçek taban arasını kapsar. Bu tariflerin bulunması ST4'te olmayan kemer geometrisinin otomatik üretildiği anlamına gelmez; mevcut program dört akslı döşeme/radye geometrisiyle sınırlıdır. Tünel kalıp sistemi 15.180.1007 ise ayrı bir imalattır: tarifinde kalıp iskelesi bedeli dahildir. Bu sistemle yapılan bölgeler ayrıca 15.185.1005–1008'de sayılmamalı, formda kapsam dışı seçilmelidir.

Tarife göre kolon, kiriş, perde, guse, depo betonları ile çelik/ahşap malzeme hacimleri boşluktan düşülmez. Birlikte dökülen döşemenin altındaki kolon/perde için ikinci iskele hacmi eklenmez. Kiriş ve kolon geometrileri alan zarfını tamamlamak, altlık ve destek ilişkilerini belirlemek içindir; beton metrajını iskele hacminden çıkarmak için değildir. Döşemeyle birlikte dökülmeyen bağımsız kiriş/çerçeve/kolon iskele genişliği idarece belirlenir; program eşleşmeyen kiriş bantlarını uyarı olarak gösterir ve tam metrajı engeller.

## Saçak, balkon ve konsol

Konsol olması tek başına üçgen payanda kararı değildir. Gerçek kurulum dikmeli ise izdüşüm × net yükseklik; üçgen payandalıysa V = 0,5 × L × b × H kullanılır. Üçgen hacim aynı bölgenin dikmeli hacminin yerine geçer. L cephe boyunca net boy, b üçgenin yatay kolu, H düşey kalıp yüksekliğidir; b ≤ H/2 olmalıdır. Köşe ortak hacimlerinin çıkarılmış olduğu net L kullanıcı tarafından girilir; üçgenlerin mekânsal çakışmasını bu sürüm otomatik çözmez.

Tarifteki 0,50 m'den küçük portafo/saçak için ayrıca ödeme yapılmaması, bütün balkonları hariç bırakmak anlamına gelmez. Formda bu tür açıkça seçilmeli, 0 < b < 0,50 m girilmeli ve incelendi işaretlenmelidir; tam 0,50 m kendiliğinden hariç tutulmaz. Zemine oturan veya kapsam dışı bölgeler ayrı gösterilir.

Tarif ayrıca 1 m'den alçak beton duvar/ters kiriş ve 1,50 m'den dar lento boşluklarının ayrı ödenmemesini belirtir. Bu sürüm bunlardan bağımsız ek hacim üretmez. Kayar kalıp gibi özel kalıp sistemi bu pozlarla otomatik ölçülmez.

## ST4 verisi ve kullanıcı kararı

Kat kotları `/Story/`, sınırlar `/Axis data/`, kalınlık/kot farkı/eğim/merdiven bilgisi `/Floors Data/`, kiriş bantları `/Beams Data/`, kolon/perde izleri kolon bölümlerinden okunur. 100 ve 1000 kat anahtarları ayrı değerlendirilir. Aynı alan aynı katta bir kez sayılır. Üst üste farklı kotlu paneller kontrol ister.

Altlık, kesişen gerçek alt kat döşeme üstleri ve radye üst yüzeylerinden bulunur. Bina taban kotu sıfır diye otomatik zemin kabul edilmez. Altlık bulunmayan zemin kat/saçak bölgesinde taban kotu girilmelidir. Kotların tamamı bina tabanına göre metredir. ST4, imalat aşamasını ve iskele kurulum projesini taşımaz; bulunan altlık uygulama sırasına göre kontrol edilmelidir. Üst katın altlığa bastığı varsayımı gerekiyorsa formdan değiştirilir.

Merdiven/sahanlık, özel döşeme ve konsol adayları incelendi kararı ister. Kurulum, kalıp altı, taban kotu ve üçgen boyutları düzenlenebilir; seçili satırlara toplu tür/taban uygulanabilir. Kararlar dosya yolu + boyut + son yazılma zamanına bağlı yerel INI kaydında tutulur; ST4 değişince eski kararlar otomatik uygulanmaz.

Desteklenmeyen/geçersiz ST4 geometrisi (ör. yaylı kiriş, dört sınır aksıyla oluşturulamayan döşeme) açık hata verir. Bağımsız iskele genişliği ve 10 m üstü özel poz tanımlama arayüzü bu sürümde yoktur. Böyle dosyalar tam metraj olarak sunulmaz; bağımsız hesabın ayrıca tamamlanması gerekir.

## Tablo ve eksik hesap davranışı

Metrajı çiz düğmesi, inceleme bekleyen bölge var diye çizimi durdurmaz ve kısmi metraj için ek onay istemez. Geçerli ST4 yüklenmişse form kapanır ve doğrudan yerleşim noktası sorulur. Düzenlenen hücrede sayı/tür hatası varsa düzeltilebilmesi için formda açık hata gösterilir; ST4 okuma hatası veya kullanıcının nokta seçiminden vazgeçmesi ayrı durumlardır.

Kullanıcı kararı (06.12.2026 22:35): başlık İŞ İSKELESİ METRAJI; yalnız kat × yükseklik/poz satırları, kat toplamı ve genel toplam çizilir; eksik satırı, poz özeti ve açıklama notu yoktur. Merdiven ortalama yükseklikle dikmeli, üst kat saçak/konsolu otomatik üçgen payanda, tabansız bölge kapsam dışıdır. Tablo BETONKALIP düzenindedir: başlık kutusu, sütun başlığı kutusu (KAT | YÜKSEKLİK (m) | POZ NO | İSKELE (m³), 155/140/140/140 cm; 295 ve 435 çizgileri BETONKALIP ile aynı), tek veri ızgarası. Her katta poz başına tek satır; yükseklik sütunu o pozdaki bölgelerin ortalama net yükseklik aralığıdır. Altında POZ ÖZETİ (tam poz adı | poz no | m³). Varsayılan çizim kat × kullanılan poz, genel toplam ve kullanılan pozların tam açıklamalı toplamlarından oluşur. Tek pozlu katın miktarı ikinci bir kat toplamı satırında tekrarlanmaz. Uzun mevzuat notları, kullanılmayan sıfır pozlar ve bölge başına hesaplar sade çıktıya eklenmez. Bunlar için Ayrıntılı hesap dökümü seçilir.

Eksik miktar varsa ilgili katta bir EKSİK BÖLGE satırı ve — miktarı çizilir; başlığa EKSİK, toplam satırına HESAPLANAN TOPLAM yazılır. Altta yalnız kısa bir eksik sayısı bulunur. Eksik miktarlar toplama katılmaz ve sıfırmış gibi sunulmaz. Hiçbir miktar hesaplanamıyorsa toplam da — gösterilir. Tam hesap yapabilmek için Bölge ayarları sekmesinde gerekli taban/kurulum kararları tamamlanabilir.

BETONKALIP tablosuyla aynı 575 cm genişlik, 295/140/140 kolon düzeni, 20 cm satır, 25 cm başlık, Beykent yazı stili ve mevcut ortak katmanlar kullanılır. 1/50–1/100 pafta ölçeği mevcut tablo sistemiyle ortaktır. Birim fiyat veya hakediş tutarı eklenmez.

## Doğrulama

`tools/KalipIskele20261206/Test` hesap ve ST4 okuma sınırlarını; `FormProbe` üretim formunun veri yükleme, üçgen düzenleme ve karar kaydını; `Run-Native.ps1` gerçek AutoCAD 2027 Core Console komutunu doğrular. Normal örnek 100 m² × 4 m = 400 m³, 15.185.1005. Menü/simge denetimleri `HomeRibbonCheck` ve `PlanRibbonCheck` içindedir. Gerçek projelerde otomatik bulunan bölgeler keşif sonucu değildir; yukarıdaki kararlar tamamlandıktan sonra projeye göre kontrol edilir.
