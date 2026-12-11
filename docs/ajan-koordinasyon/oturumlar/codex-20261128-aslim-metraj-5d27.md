# Codex — ASLIM metraj PDF alan dağıtımı

- Ajan: Codex. Güncelleme: 28.11.2026 (Europe/Istanbul).
- Durum: tamamlandı; dosya/kaynak ayırması yok. Ek istek tamamlandı: her blok tek A4 sayfaya sığdırıldı.
- Görev: Kullanıcının ASLIM_BA_MTRJ.pdf belgesini 2579 / 504 / 435 m² oranlarında A, B, C bloklarına bölmek; özgün font ve düzeni korumak.
- Düzenlenecek: `tmp/pdfs/aslim-compact-5d27/**`, `output/pdf/ASLIM_A_BLOK_METRAJ.pdf`, `output/pdf/ASLIM_B_BLOK_METRAJ.pdf`, `output/pdf/ASLIM_C_BLOK_METRAJ.pdf`, yalnız bu oturum kaydı. Font/boyutu ve tüm sayısal/metinsel içerik korunarak yalnız düşey yerleşim/satır aralığı/sayfa akışı değişecek.
- Kaynak (salt okunur): `D:/projeler/projeler2026/oncan_mimarlik/aslim/CZM_RPR/ASLIM_BA_MTRJ.pdf`.
- Kontrol: protokol, son iki günün tüm kayıtları, modül indeksi, Ribbon durumu, yükleyici hedefi ve GUNCEL_2027 okundu. Claude CelikPrefabrik kapsamıyla çakışma yok.
- Ortak çıktı: yok; C#, DLL, NETLOAD ve modül kodu değişmeyecek. Bu bağımsız belge işi için yeni yazılım modülü yok.
- Sonuç: üç nihai PDF `output/pdf/` altında oluşturuldu. Blok adı ve alanı mevcut başlık hücrelerinde belirtildi. Toplam alan 3518 m²; oranlar 2579/3518, 504/3518, 435/3518. Beton/kalıp/donatı, ara/genel toplamlar ve keşif miktar/tutarları paylaştırıldı; poz, çap, birim fiyat, yüzde ve özgül oranlar korundu.
- Doğrulama: 201 sayısal hücre için kaynak ondalık hassasiyetinde A+B+C tam eşitliği; her payın tam orana uzaklığı son ondalık biriminden küçük. Gömülü TTF byte eşitliği, her PDF'de aynı 3 A4 sayfa, bütün özgün konum/boyut/renk/dönüşüm ve karakter aralığı operatörlerinin tam eşitliği geçti. 9 çıktı sayfası rasterleştirilip görsel incelendi; taşma yok. Kaynak SHA256 değişmedi. Geçici inceleme/üretim dosyaları temizlendi.
- Sınır: kaynaktaki ara toplam ve satırlar arasında gizli hassasiyetten gelen yuvarlama farkları değiştirilmedi; miktarlar kaynakta gösterilen değerlerden oranlandı.
- Ek istek doğrulaması (28.11.2026): üç PDF yerinde güncellendi; her biri **1 A4 sayfa**. 101 özgün metin satırı birleştirildi, boş aralıklar kaldırıldı ve düşey satır aralığı 8,04 puntoya getirildi. Gömülü fontun baytları, 8,0403 punto yazı boyutu, tüm metin/sayı/kerning/renk operatörleri önceki teslimle aynı. Sadece düşey koordinatlar/sayfa akışı değişti. Üç nihai sayfa PNG olarak incelendi: KDV ve genel toplamlar aynı sayfada; üst üste binme veya alta taşma yok. Nihai dosyaların tek sayfa olduğu ve incelenen dosyalarla bayt eşitliği doğrulandı. Geçici çalışma dosyaları temizlendi.
- C# testi/derleme/DLL kopyalama/AutoCAD doğrulaması bu bağımsız PDF görevinin kapsamında değil; yapılmadı. Yeni yazılım modülü veya modül durum kaydı gerekmiyor.
