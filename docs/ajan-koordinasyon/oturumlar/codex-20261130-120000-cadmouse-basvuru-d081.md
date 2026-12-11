# Codex — CadMouse satıcı arıza başvurusu

- Ajan: Codex / bu sohbet. Güncelleme: 30.11.2026 (Europe/Istanbul).
- Durum: tamamlandı; dosya/kaynak ayırması yok.
- Görev: Kullanıcının eklediği yazışmalardan satıcı başvurusu hazırlamak ve bağlı farenin model/seri bilgisini salt okunur kontrol etmek.
- Düzenleme kapsamı: yalnız bu oturum kaydı. Ortak çıktı, yazılım modülü, derleme, DLL ve NETLOAD değişikliği yok.
- Kontrol: koordinasyon protokolü, son iki günün dört kaydı, aktif kayıtların kapsamları, modül indeksi, Ribbon durumu, menü katalogları, kurulu yükleyici hedefi ve GUNCEL_2027 içeriği kontrol edildi. Diğer ajanların dosyaları değiştirilmedi.
- Bulgu: yazışmada satın alma 25.02.2026, satıcı Eastech / Hepsiburada, sorun tekerlek sensörü ve ülke Türkiye. Windows Bluetooth cihaz adı ve kurulu üretici Base.xml içindeki PID C654 eşlemesi modeli CadMouse Pro Wireless olarak doğruluyor.
- Doğrulama: HID üzerinden ürün/üretici/seri dizeleri yalnız okunarak sorgulandı; mevcut Bluetooth arabirimleri boş dize döndürdü. USB kayıtları mevcut fakat arabirimleri açık değil. Windows aygıt kimliği/Bluetooth adresi seri numarası olarak kullanılmadı.
- Sonuç: satıcıya gönderilebilir Türkçe metin sohbet yanıtında hazırlandı; seri numarası alt etiketten tamamlanacak. Farklı bilgisayar/sürücü testi veya kesin değişim hakkı iddiası eklenmedi. Başvuru gönderilmedi.
- Sınır: fiziksel S/N etiketi, fatura/sipariş numarası ve arızanın teknik teşhisi doğrulanmadı. C# testi, derleme, DLL kopyalama ve AutoCAD doğrulaması bu bağımsız yazışma işinin kapsamında değil; yapılmadı.

## Fatura ekiyle devam — 30.11.2026

- Durum: tamamlandı; dosya/kaynak ayırması yok. Kaynak masaüstü PDF'si salt okunur.
- Yeni görev: kullanıcının ilettiği faturadan başvurudaki satın alma bilgilerini doğrulamak ve tamamlamak.
- İlk bulgu: tek sayfalık faturada tarih 28.02.2025; önceki yazışmadaki 25.02.2026 ile uyuşmuyor. Başvuru fatura tarihine göre düzeltilecek; garanti sonucu hakkında kesin iddia eklenmeyecek.
- Sonuç: PDF metni çıkarıldı ve tek sayfa Poppler ile görsel doğrulandı. Fatura ETF2025000000144, sipariş 4411961744, model CadMouse Pro Wireless; S/N yer almıyor. Başvuru sohbet yanıtında bu bilgilerle güncellendi. Geçici önizleme temizlendi. Belge ve başvuru gönderilmedi; yazılım modülü değişmedi.

## TET başvurusu ve ürün fotoğrafı — 30.11.2026

- Kapsam: yalnız bu oturum kaydı. Durum: tamamlandı; rezervasyon yok.
- Kullanıcı servis firmasını TET Endüstriyel olarak belirtti; Eastech'in faaliyetlerini durdurduğunu ve ürünü TET'ten aldığını bildirdi. Bu ticari bilgiler bağımsız doğrulanmış gibi sunulmadı.
- Fotoğraftan S/N U1224160978 ve P/N 3DX-600065 okundu. Ürün adı önceki Windows/fatura doğrulamasıyla aynı.
- Belirti: aşağı kaydırırken bazen yukarı bazen aşağı hareket; yukarı yönde de ters/düzensiz tepkiler. Sensör/enkoder arızası kesin tanı olarak yazılmadı.
- Benzer ters kaydırma şikâyetleri üretici forumunda bulundu (viewtopic.php?t=55809 ve t=57431); kullanıcı kısa form istediğinden forum anlatıları ve teknik teşhis iddiaları başvuruya eklenmedi.
- Teslim: TET'e yönelik kısa arıza formu sohbet yanıtında; e-posta/başvuru gönderimi yok. Kaynak belge ve fotoğraflar değiştirilmedi. Yazılım/test/derleme/DLL/AutoCAD işlemi yok.

## Firma antetli PDF — 30.11.2026

- Durum: tamamlandı. Dosya/kaynak ayırmaları kaldırıldı. Teslim: `output/pdf/TET_ENDUSTRIYEL_CADMOUSE_ARIZA_BILDIRIMI.pdf`.
- Görev: mevcut Beykent logosuyla tek sayfalık antetli PDF; altta Osman Saygı ve kullanıcının vereceği iletişim bilgileri. Fotoğraftaki P/N 3DX-600065 ayrıca belirtilecek.
- Logo kaynağı: `GesRaporu/Varliklar/beykent.png` (salt okunur). Telefon/e-posta kullanıcıya soruldu; kaynaksız iletişim bilgisi eklenmeyecek.
- Ortak kod, derleme, DLL, NETLOAD, modül durumu ve diğer ajan çıktıları değişmez. Bu bağımsız belge işi yeni yazılım modülü oluşturmaz.
- Sonuç: mevcut Beykent logosuyla tek A4 PDF hazırlandı; P/N, S/N, fatura/sipariş bilgileri, belirtilen arıza, garanti talebi, faturadaki adres, kullanıcı teslimat adresi, Osman Saygı ve kullanıcının bildirdiği telefon/e-posta eklendi. Başka kişiye iletilmedi.
- Doğrulama: Türkçe Arial fontları gömüldü; pypdf ile tek A4 sayfa ve gerekli alanların metin karşılıkları doğrulandı. Poppler PNG'si görsel incelendi: taşma/kesilme/üst üste binme yok; logo, adresler ve alttaki iletişim okunaklı. Geçici üretim ve önizleme dosyaları temizlendi. Kaynak fatura/logo/fotoğraflar değiştirilmedi.

## PDF düzeltmeleri — 30.11.2026

- Durum: tamamlandı; dosya/kaynak ayırmaları kaldırıldı. Teslim: `output/pdf/TET_ENDUSTRIYEL_CADMOUSE_ARIZA_BILDIRIMI_GUNCEL.pdf`. Önceki PDF başka süreçte açık olduğundan üzerine yazılamadı; güncel sürüm ayrı adla teslim edildi.
- İstek: eklerden ürün fotoğrafını kaldır, logoyu renkli yap, alım tarihini ekle.
- Uygulama: mevcut onaylı mavi/yeşil vektör logo `ST4_Yardimci/KapakLogoVeri.cs` içinden salt okunur alınacak. Alım tarihi faturaya göre 28.02.2025 ayrı satırda belirtilecek. Kod/DLL/modül durumu değişikliği yok.
- Ek istek: logonun altına faturadaki tam şirket unvanı eklendi: BEYKENT PROJE MİM. MÜH. İNŞ. DAN. SAN. TİC. LTD. ŞTİ.
- Sonuç: logo kurumsal mavi/yeşil vektör oldu; ek satırı yalnız Fatura; alım tarihi ayrı satırda. Adresler, ürün/fatura bilgileri ve iletişim korundu.
- Doğrulama: tek A4 sayfa, gerekli alanların metin eşitliği, fotoğraf ifadesinin kaldırılması ve görsel düzen PASS. Poppler görüntüsü incelendi. Güncel hedefe kopya SHA256 eşitliği PASS; geçici üretim/önizleme dosyaları temizlendi. Kaynak/modül/derleme/DLL/AutoCAD işlemi yok.
