# Claude — Kalıp iskelesi metrajı bağımsız araştırma (salt okuma)

- Ajan: Claude. Durum: tamamlandı (22:30) — ayırma yok.
- Görev: Codex'in `KALIPISKELEMETRAJ` işini (kayıt `codex-20261206-210954-kalip-iskele-7c29.md`) izlemek, bitince devralmak; bu arada tarif ve kodu bağımsız incelemek.
- Ayrılan dosyalar: yalnız bu kayıt. Codex'in ayırdığı `ST4_Yardimci/KalipIskeleMetraj*.cs`, `tools/KalipIskele20261206/**`, belgeler ve `NETLOAD/GUNCEL_2027` değiştirilmedi; onun testleri/derlemesi çalıştırılmadı.
- Güncelleme: 06.12.2026 ~22:20 Europe/Istanbul.

## 22:25 — Uygulama (Codex 22:10 tamamlandı, devralındı)
- Kullanıcı: her kat için yükseklik farkına göre (poz numarası yüksekliğe göre) ayrı satırlar + kat toplamı + genel toplam çizilsin.
- Ayrılan dosyalar: `ST4_Yardimci/KalipIskeleMetraj.cs` (altlık + alan 4 düzeltmesi), `ST4_Yardimci/KalipIskeleMetrajRunner.cs` (tablo kat × yükseklik × poz, form özeti), `tools/KalipIskele20261206/**` (test/probe), `docs/kalip-iskele-metraj-kurallari.md`, `docs/modul-durum/KalipIskeleMetraj.md`, `.cursor/rules/kalip-iskele-metraj.mdc`.
- Ortak çıktı: izole `tools/KalipIskele20261206/binYardimci2027/`, `objYardimci2027/`; yayında `NETLOAD/GUNCEL_2027/` (yalnız Yardımcı yenilenir, güncel Plan korunur) + Publisher stage/arşiv. Plan derlenmeyecek.

- 22:45 ara durum (yayın yok, AutoCAD derlemesi yok): kaynakta `/Story/` boş ad satırı düzeltmesi (gerçek V15 ST4'lerin hepsi okunamıyordu), altlık/alan 4 düzeltmesi, tablo KAT|ALAN|YÜKSEKLİK|POZ|m³ + kat toplamı. Çekirdek testi 85 PASS. Gerçek projelerde (E_TK_03, AA_TD_01, MD_*) şerit (≤40 cm) parçaların radyeye kadar ölçülmesi görüldü; düzeltme bekliyor.
- Poz araştırması: YFK 2026 analiz kitabının 704 sayfası tarandı; yüksekliğe bağlı kalıp iskelesi pozu yalnız 15.185.1005–1008 (4 adet, 0–10 m). 1021–1024 dış cephe, 1031–1032 tavan iş iskelesi; kalıp taşıyıcı değil.

## Teslim — 06.12.2026 22:30
- Durum: tamamlandı; dosya/çıktı ayırmaları kaldırıldı.
- Değişen: `ST4_Yardimci/KalipIskeleMetraj.cs` (Story boş satır, altlık = her döşeme + merdiven, subasman iskelesiz, temel üstü tabanı, <40 cm şerit birleştirme, yüksek konsol kontrolü, 10 m üstü → 1008), `ST4_Yardimci/KalipIskeleMetrajRunner.cs` (BETONKALIP düzeninde tablo, form özeti), `tools/KalipIskele20261206/Test/Program.cs`, `missing-base.st4`, yeni `Yayin.ps1`, belgeler/kural/modül durum.
- Test: çekirdek 93 PASS; Core Console normal + eksik taban PASS; E_TK_03 gerçek çizim PNG incelendi. Canlı AutoCAD ve form denenmedi; net48 derlenmedi.
- Yayın: `NETLOAD/GUNCEL_2027` = Yardımcı 20261206_222711 (SHA256 11D8875C…03B9) + Plan 20261206_220244 (korundu); arşiv `GUNCEL_2027_20261206_222736_309`. PdfPig DLL'leri ilk yayında eksik kaldı, arşivden geri kondu (hash eşit), betik düzeltildi.
- Açık: merdiven/sahanlığın kendi iskelesi incelenmeli kalıyor; perde/istinat üçgen iskelesi (Not 2) yok; 4,00–4,01 aralığı; E_TK_03 2. NORMAL'de 0,13 m² parça 15,10 m (1,89 m³) temele iniyor.

## Kaynak doğrulama
YFK 2026 PDF metni (`tools/KalipIskele20261206/poz-kontrol/yfk2026-194-205.txt`, 15.185.1005) okundu. Ölçü 1–4 ve Not 1–6 Codex belgesindeki özetle uyumlu. Kiriş bantlarının döşeme alt kotuyla izdüşüme katılması Not 1 (kiriş/kolon/perde hacmi düşülmez) ile tutarlı.

## Bulgular (kod okuması; test edilmedi)
1. **Önemli — ST4 `Floors Data` alan 4 asmolen bayrağı değil.** `KalipIskeleMetraj.cs:200` `I(f,4)!=0` olan her döşemeyi "asmolen/nervür" sayıp Kontrol yapıyor. 60 örnek ST4'te merdiven olmayan döşemelerde alan 4 = 1/2 olan 12–15 cm normal plaklar yaygın (f4=2 t=15: 964, f4=1 t=15: 474, f4=2 t=12: 297 adet); değer 0–6 arası, büyük olasılıkla döşeme tipi/çalışma doğrultusu. Sonuç: çok sayıda normal döşeme gereksiz inceleme ister.
2. **Önemli — Kontrol döşemeler altlık listesinden çıkıyor** (`:293` `altlik = yuzeyler.Where(s => !s.Kontrol)`, `:322` `!t.Kontrol`). Kontrolün nedeni kalıp *altı* belirsizliği; döşeme *üstü* geçerli bir iskele tabanıdır. Alt katı Kontrol olan normal üst kat döşemesi bir alt kata (iki kat yüksekliği) ya da radyeye kadar ölçülür; bu üst bölge kendisi Kontrol olmadığından **sessizce çift yükseklik ve yanlış poz** (ör. 2,85 → ~5,85 m, 1006) üretebilir. Bulgu 1 ile birleşince sık görülür.
3. **Kapsam eksiği — Not 2 perde/istinat üçgen iskelesi.** Tarif Not 2 "saçak, balkon, istinat duvarları, perdeler ve benzeri imalatın kalıplarını tutan üçgen iskele" hacmini hesaplatır; Not 4 yalnız *bina içinde kalan* perdeleri dışlar. Bodrum çevre perdeleri ve istinat duvarları için 0,5·L·b·H (b ≤ H/2) satırı programda yok; yalnız saçak/konsol için var. 1 m altı duvar Not 3 ile hariç.
4. **Karar konusu — 4,00–4,01 m arası boşluk.** `Poz()` 4,005 m gibi değeri hiçbir poza koymuyor ve tam metrajı engelliyor. Tarif cm hassasiyetinde; poz seçiminde cm'ye yuvarlamak (hacmi yuvarlamadan) uygulamadaki ölçüyle uyumlu. Codex kuralı yuvarlamayı yasaklıyor; kullanıcı kararı gerekir.
5. **Küçük — konsol adayı tespiti yalnız kiriş bantlarına bakıyor** (`:333–339`). Perdeye oturan kenar desteksiz sayılır; perde+kiriş karışık döşemelerde yanlış "konsol adayı", kirişsiz/mantar sistemde gerçek konsol kaçar.
6. **Küçük — `s.Kat == 0` her zaman Kontrol** (`:342`); ST4 kat numaralamasına göre bodrumlu binada yanlış kata denk gelebilir.

## Devralma planı (Codex bitince)
Son kayıtları + `NETLOAD/GUNCEL_2027` + yükleyici hedefini kontrol et; 1–2'yi önce bir ST4 test durumuyla kanıtla (asmolen olmayan f4=2 alt kat → üst kat yüksekliği), sonra kullanıcı onayıyla düzelt. 3 ve 4 kullanıcı kararı.

## Ek — 22:36 (tamamlandı, ayırma yok)
- 06.12.2026 22:35 Claude (kullanıcı kararları): başlık "İŞ İSKELESİ METRAJI"; tablo yalnız KAT | YÜKSEKLİK (aralık) | POZ NO | m³, kat toplamı (çok satırlı katta) ve GENEL TOPLAM — eksik satırı, poz özeti, not yok. Merdiven kolu/sahanlık eğimli düzlemle ortalama yükseklikte dikmeli; üst kat saçak/konsolu (alt katta döşeme yok) otomatik üçgen payanda (H = alt kat kotu → kalıp altı, L uzun kenar, b = min(derinlik, H/2)), satırı kendi pozuna katılır; tabansız bölge kapsam dışı; aynı katta farklı kotlu panel ayrıca sayılır; dar şerit kat atlamaz. E_TK_03 / AA_TD_01 / SEL_BLD_07'de incelenecek bölge 0. Test 93 PASS, Core Console normal/eksik PASS, E_TK_03 PNG incelendi (8219,73 m³). Yayın `ST4_Yardimci_2027_20261206_223453.dll` (SHA256 8370133B…7EFB) + Plan 220244; PdfPig korundu. Canlı AutoCAD denenmedi.
- 06.12.2026 22:40 Claude: kat toplamları kaldırıldı; yükseklik sütunu poz sınıfı (0,00-4,00 / 4,01-6,00 / 6,01-8,00 / 8,01-10,00); GENEL TOPLAM poz/yükseklik sınıfı başına ayrı satır. Yayın ST4_Yardimci_2027_20261206_223948 + Plan 220244. Core Console normal/eksik PASS, E_TK_03 PNG incelendi. Canlı AutoCAD denenmedi.
- 06.12.2026 22:43 Claude: GENEL TOPLAM ana tablodan kesildi, 25 cm aşağıda aynı sütunlarla ayrı ızgara. Yayın ST4_Yardimci_2027_20261206_224123 + Plan 220244 (arşiv GUNCEL_2027_20261206_224253_327). Core Console normal/eksik PASS, E_TK_03 PNG incelendi. Canlı AutoCAD denenmedi.
