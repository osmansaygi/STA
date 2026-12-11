# KalÄ±p Ä°skelesi Projesi (`KALIPISKELESI`)

Plan ID (AutoCAD 2027). ST4 seÃ§ilir â†’ her kat iÃ§in 1/50 kalÄ±p iskelesi paftasÄ± + ST4 yanÄ±na PDF hesap raporu. Cephe iÅŸ iskelesi (`ISKELECIZ`) ve kalÄ±p iskele metrajÄ± (`KALIPISKELEMETRAJ`) ayrÄ± komutlardÄ±r.

## 10.12.2026 â€” 1.0 (Claude)
- Sistemler: **EndÃ¼striyel** (plywood 18/21, H20 Ä±zgara + taÅŸÄ±yÄ±cÄ±, TS EN 1065 teleskopik dikme; kalÄ±p altÄ± > 4,0 m'de kule tipi; kolonda H20 + 2UPN80 kuÅŸak + DW15) ve **AhÅŸap** (2,4 cm tahta / plywood, 5x10 Ä±zgara, 10x10 taÅŸÄ±yÄ±cÄ±, 10x10 dikme + yatay baÄŸ, kadron kuÅŸak + Ã˜16 saplama; C14â€“C24). ÃœÃ§Ã¼ncÃ¼ seÃ§enek **AhÅŸap kalÄ±p + Ã§elik dikme (Karma)**: ahÅŸap kalÄ±p, teleskopik / kule dikme, Ã§elik payanda. 500 mÂ² kuralÄ± yalnÄ±z ahÅŸap dikmeyi yasaklar: toplam inÅŸaat alanÄ± > 500 mÂ² ise tam ahÅŸap seÃ§ilemez, Karma seÃ§ilebilir.
- Hesap (`KalipIskelesiHesap.cs`, AutoCAD'siz): Ã‡ÅB KalÄ±p ve TaÅŸÄ±yÄ±cÄ± KalÄ±p Ä°skelesi TebliÄŸ taslaÄŸÄ±; yÃ¼kler katsayÄ±sÄ±z, GK = 2; sÃ¼rekli kiriÅŸ eÄŸilme / sehim (L/240) / kesme / mesnet; yanal basÄ±nÃ§ P = 8,5 + 950R/(T+18) â‰¤ Î³h; ahÅŸap dikme narinlik + Cp; alt kat kapasitesinden dikmeli kat sayÄ±sÄ±. AyrÄ±ntÄ±: `docs/kalip-iskelesi/ARASTIRMA.md`. STASteel 3.4.16 sonuÃ§larÄ±yla aynÄ±.
- Pafta: kalÄ±p planÄ± altyapÄ±sÄ± (`Kalip50LayoutFlags.KalipIskelesi`), tek kopya, kesitsiz. Planda dikme noktalarÄ± + taÅŸÄ±yÄ±cÄ± hatlar, Ä±zgara yalnÄ±z tipik bÃ¶lgede, tip etiketi (D1 + "hat x dikme"), kiriÅŸ altÄ± Ã§ift dikme (K), kolon/perde (S/P). SaÄŸ panel: tip tablolarÄ±, malzeme Ã¶zeti, gÃ¶sterim, genel notlar, 1/20 kesitler (dÃ¶ÅŸeme iki yÃ¶n, kiriÅŸ, kolon planÄ±) + 1/50 kolon gÃ¶rÃ¼nÃ¼ÅŸÃ¼. Benzer katlar hesap imzasÄ±na gÃ¶re birleÅŸir.
- Rapor (`KalipIskelesiRaporPdf.cs`): belgeler, malzeme, yÃ¼kler, yÃ¶ntem, kat kat tablolar (SAÄLANIYOR / SAÄLANMIYOR), uygulama ve sÃ¶kÃ¼m kurallarÄ±.
- Komutlar: `KALIPISKELESI` (form), `-KALIPISKELESI` (ST4 yolu, Endustriyel/Karma/Ahsap, nokta). Åerit: YapÄ± grubu; simge `Icons/kalip_iskelesi_monolit.png`.
- Test: `tools/KalipIskelesi20261210/Test` 124 PASS; Core Console KOS_D1_02, A_KS_01, AT_01, E_TK_03.
- YayÄ±n: `NETLOAD/GUNCEL_2027/ST4_Plan_ID_Ciz_2027_20261210_223635.dll`.
- KÄ±sÄ±t: yalnÄ±z 1/50; canlÄ± AutoCAD denemesi yok; alt katÄ± olmayan Ã§Ä±kma dÃ¶ÅŸemelerde kalÄ±p altÄ± yÃ¼ksekliÄŸi zemine kadar alÄ±nÄ±r (uyarÄ± verir); merdiven baÄŸlÄ± dÃ¶ÅŸeme tipiyle gÃ¶sterilir.
- Plan: tipik Ä±zgara bÃ¶lgesi dÃ¶ÅŸeme tipi baÅŸÄ±na bir kez, kesik Ã§erÃ§eve + "TÄ°PÄ°K IZGARA: <ad> / <aralÄ±k> cm" yazÄ±sÄ± (katman KALIP ISKELESI IZGARA TIPIK).
- SeÃ§enek: aks (Ã§izgi+balon+Ã¶lÃ§Ã¼) ve antet Ã¼stÃ¼ ÅŸematik bina kesitleri ayrÄ± ayrÄ± aÃ§Ä±lÄ±p kapatÄ±lÄ±r (form kutularÄ±; komut satÄ±rÄ±nda Hepsi/AksYok/KesitYok/Sade).
- 1.2: her kata ikinci plan IZGARA YERLEÅÄ°M PLANI (gerÃ§ek geniÅŸlik, seÃ§ili aralÄ±k Ã¶lÃ§Ã¼leri; form kutusu); detaylarda kÄ±rÄ±k kÄ±lavuz + zemin taramasÄ±; PDF raporda 3 genel ÅŸekil + kat baÅŸÄ±na plan ÅŸemasÄ±.
- 1.3: planlarda Ã§oklu Ã¶lÃ§Ã¼ (OLCU (BEYKENT)), dikme/Ä±zgara kesit adlarÄ±, pafta dÃ¶ÅŸeme kalÄ±bÄ± perspektifi, rapor kapaÄŸÄ±nda bina perspektifi, rapor kayÄ±t yeri sorulur.
- BaÅŸlÄ±k planÄ±n altÄ±nda 30 cm, kat aÃ§Ä±klamasÄ± yok; tÃ¼m Ã¶lÃ§Ã¼ler OLCU (BEYKENT).
- Antet saÄŸ sÃ¼tunu: betonarme tablolarÄ± yok; malzeme Ã¶zeti, gÃ¶sterim, notlar orada.
- Akslar statik proje DWG'sinden alınabilir (kata göre, "… KAT KALIP PLANI" paftası; BEYKENT aks katmanları).
- Statik DWG seçilince kapağı da kopyalanır; başlık "KALIP İSKELESİ PROJESİ" olur.
- Şematik bina kesitleri yer varsa antet içine (sol üst), yoksa antet üstüne çizilir.
- 2026-12-10 22:12: OR_A statik aks eşiği kopya başına; ST4 aksları ölçülerek aralık/antet; kapak ilk antetten 50 cm. DLL ST4_Plan_ID_Ciz_2027_20261210_221020.dll
- 2026-12-10 22:22: döşeme ızgara doğrultusu baskın kenar açısından (mantar döşemede eğik ızgara düzeltildi). DLL ST4_Plan_ID_Ciz_2027_20261210_222146.dll
- 2026-12-10 22:31: döşeme kalınlığındaki mantar kirişiyle / kirişsiz ayrılan bitişik döşemeler tek döşeme (ızgara ve dikme hatları kesilmez). DLL ST4_Plan_ID_Ciz_2027_20261210_223045.dll
- 2026-12-10 22:37: dikme planında tipik ızgara çizilmez; kapak alt kenarı antet dış çerçevesine hizalı. DLL ST4_Plan_ID_Ciz_2027_20261210_223635.dll
- 2026-12-12: tüm paftalar aynı antet alt kotunda (en alçak katın gereksinimi; aks kutuları önceden ölçülür), aralık 50 cm. MD_C_02/MD_A_02/KOS Core Console ölçümü. DLL ST4_Plan_ID_Ciz_2027_20261212_023210.dll
