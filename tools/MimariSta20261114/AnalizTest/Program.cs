// MimariStaAnaliz çekirdek testleri (AutoCAD gerekmez): dotnet run --project tools/MimariSta20261114/AnalizTest
using System;
using System.Collections.Generic;
using System.Linq;
using ST4Yardimci;
using static ST4Yardimci.MimariStaAnaliz;

int hata = 0;
void Esit(object beklenen, object gercek, string ad) { if (!Equals(beklenen, gercek)) { hata++; Console.WriteLine($"FAIL {ad}: beklenen {beklenen}, gerçek {gercek}"); } }

// Katman önerisi
Esit(Sinif.Aks, Oner("med_aks"), "aks");
Esit(Sinif.Aks, Oner("STC-AKS DÜŞEY"), "aks tr");
Esit(Sinif.Kolon, Oner("med_kolontarama"), "kolon tarama");
Esit(Sinif.Kolon, Oner("STC-BETONARME"), "betonarme");
Esit(Sinif.Diger, Oner("STC-KIRIS"), "kiris");
Esit(Sinif.Diger, Oner("STC-ASMATAVAN TAŞIYICI"), "asma tavan");
Esit(Sinif.Duvar, Oner("STC-DUVAR GAZBETON"), "duvar");
Esit(Sinif.Diger, Oner("STC-MAHAL-DUVAR"), "mahal duvar");
Esit(Sinif.Merdiven, Oner("med_merdiven asansör"), "merdiven");
Esit(Sinif.Sil, Oner("KAPLAMA ASANSÖR VE MERDİVEN"), "kaplama merdiven");
Esit(Sinif.Olcu, Oner("med_ölçü"), "olcu");
Esit(Sinif.Sil, Oner("STC-TEFRIS"), "tefris");
Esit(Sinif.Diger, Oner("med_sıva"), "siva");
Esit(Sinif.Kapi, Oner("med_kapı"), "kapi");
Esit(Sinif.Pencere, Oner("med_pencere dograma"), "pencere");
Esit(Sinif.Diger, Oner("STC-YAZI KAPI-PEN"), "kapi yazisi");

// Birim
Esit(1.0, BirimTahmin(new List<double> { 30, 25, 40, 30 }, 0), "birim cm");
Esit(10.0, BirimTahmin(new List<double> { 300, 250, 400 }, 0), "birim mm");
Esit(0.01, BirimTahmin(new List<double> { 0.3, 0.25, 0.4 }, 0), "birim m");
Esit(1.0, BirimTahmin(null, 4500), "birim plan");

// Aks 1: iki balon arası tek çizgi, balon merkezine kadar çizilmiş → balon kenarına kırpılır
var b1 = new List<Balon> { new Balon { X = 0, Y = 0, R = 30, Ad = "A" }, new Balon { X = 3000, Y = 0, R = 30, Ad = "A" } };
var a1 = AksKur(new List<AksParca> { new AksParca { X0 = 0, Y0 = 0, X1 = 3000, Y1 = 0 } }, b1, 1);
Esit(1, a1.Count, "aks1 adet"); Esit(30.0, Math.Round(a1[0].X0), "aks1 bas"); Esit(2970.0, Math.Round(a1[0].X1), "aks1 son"); Esit("A", a1[0].Ad, "aks1 ad");
Esit(false, a1[0].BasYeni || a1[0].SonYeni, "aks1 yeni balon yok");

// Aks 2: karşılıklı uç parçaları (bina içinden geçmeyen aks) tek aksa birleşir
var b2 = new List<Balon> { new Balon { X = -30, Y = 500, R = 30, Ad = "2" }, new Balon { X = 4030, Y = 500, R = 30, Ad = "2" } };
var a2 = AksKur(new List<AksParca> { new AksParca { X0 = 0, Y0 = 500, X1 = 150, Y1 = 500 }, new AksParca { X0 = 3850, Y0 = 500, X1 = 4000, Y1 = 500 } }, b2, 1);
Esit(1, a2.Count, "aks2 adet"); Esit(0.0, Math.Round(a2[0].X0), "aks2 bas"); Esit(4000.0, Math.Round(a2[0].X1), "aks2 son"); Esit(true, a2[0].Birlesti, "aks2 birlesti");

// Aks 3: yan yana iki planın aynı hizadaki aksları birleşmez (aralarında balonlar var)
var b3 = new List<Balon> { new Balon { X = -30, Y = 0, R = 30, Ad = "A" }, new Balon { X = 2030, Y = 0, R = 30, Ad = "A" }, new Balon { X = 2970, Y = 0, R = 30, Ad = "A" }, new Balon { X = 5030, Y = 0, R = 30, Ad = "A" } };
var a3 = AksKur(new List<AksParca> { new AksParca { X0 = 0, Y0 = 0, X1 = 2000, Y1 = 0 }, new AksParca { X0 = 3000, Y0 = 0, X1 = 5000, Y1 = 0 } }, b3, 1);
Esit(2, a3.Count, "aks3 adet");

// Aks 4: balonsuz uzun çizgi → iki uca balon istenir, ad üretilir; kısa sahipsiz parça aks olmaz
var a4 = AksKur(new List<AksParca> { new AksParca { X0 = 100, Y0 = 0, X1 = 100, Y1 = 2000 }, new AksParca { X0 = 900, Y0 = 0, X1 = 900, Y1 = 2000 }, new AksParca { X0 = 0, Y0 = 700, X1 = 1500, Y1 = 700 }, new AksParca { X0 = 5000, Y0 = 0, X1 = 5150, Y1 = 0 } }, new List<Balon>(), 1);
Esit(3, a4.Count, "aks4 adet"); Esit(true, a4.All(a => a.BasYeni && a.SonYeni), "aks4 balon istenir");
Esit(3, AdUret(a4), "aks4 ad uretildi");
Esit("1,2", string.Join(",", a4.Where(a => a.Dusey).OrderBy(a => a.X0).Select(a => a.Ad)), "aks4 dusey adlar"); Esit("A", a4.First(a => !a.Dusey).Ad, "aks4 yatay ad");

// Aks 6: iki ayrı plan → her biri 1/A'dan başlar; harfler yukarıdan aşağı; orijinal ad korunur
var p6 = new List<AksParca>();
foreach (double ox in new[] { 0.0, 5000 }) { foreach (double x in new[] { 0.0, 600 }) p6.Add(new AksParca { X0 = ox + x, Y0 = -100, X1 = ox + x, Y1 = 1100 }); foreach (double y in new[] { 0.0, 500, 1000 }) p6.Add(new AksParca { X0 = ox - 100, Y0 = y, X1 = ox + 700, Y1 = y }); }
var a6 = AksKur(p6, new List<Balon> { new Balon { X = 5600, Y = 1130, R = 30, Ad = "K" } }, 1);
AdUret(a6);
Esit("1,2,A,B,C", string.Join(",", a6.Where(a => a.X0 < 2000).OrderBy(a => a.Dusey ? 0 : 1).ThenBy(a => a.Dusey ? a.X0 : -a.Y0).Select(a => a.Ad)), "aks6 plan1");
Esit("1,K,A,B,C", string.Join(",", a6.Where(a => a.X0 > 2000 && !(a.X0 < 4950 && a.Dusey)).OrderBy(a => a.Dusey ? 0 : 1).ThenBy(a => a.Dusey ? a.X0 : -a.Y0).Select(a => a.Ad)), "aks6 plan2");

// Aks 5: mm çizimde aynı kurallar (b = 10)
var a5 = AksKur(new List<AksParca> { new AksParca { X0 = 0, Y0 = 0, X1 = 30000, Y1 = 0 } }, new List<Balon> { new Balon { X = -300, Y = 0, R = 300, Ad = "B" } }, 10);
Esit(1, a5.Count, "aks5 adet"); Esit(true, a5[0].SonYeni && !a5[0].BasYeni, "aks5 eksik uc");

// Kapalı çevrim: 4 çizgi → 1 çevrim; açık zincir ve dallanan düğüm çevrim değildir
Yol Y(params double[] p) { var l = new List<double[]>(); for (int i = 0; i < p.Length; i += 2) l.Add(new[] { p[i], p[i + 1] }); return new Yol { Noktalar = l }; }
var c1 = CevrimBul(new List<Yol> { Y(0, 0, 30, 0), Y(30, 0, 30, 60), Y(30, 60, 0, 60), Y(0, 0, 0, 60) }, 0.2);
Esit(1, c1.Count, "cevrim dortgen"); Esit(4, c1[0].Noktalar.Count, "cevrim kose");
Esit(0, CevrimBul(new List<Yol> { Y(0, 0, 30, 0), Y(30, 0, 30, 60), Y(30, 60, 0, 60) }, 0.2).Count, "acik zincir");
Esit(0, CevrimBul(new List<Yol> { Y(0, 0, 30, 0), Y(30, 0, 30, 60), Y(30, 60, 0, 60), Y(0, 60, 0, 0), Y(0, 0, -50, 0) }, 0.2).Count, "dallanan");
var c2 = CevrimBul(new List<Yol> { Y(0, 0, 30, 0, 30, 60), Y(30, 60, 0, 60, 0, 0), Y(100, 0, 130, 0), Y(130, 0, 130, 30), Y(130, 30, 100, 0) }, 0.2);
Esit(2, c2.Count, "iki cevrim"); Esit(4, c2[0].Noktalar.Count, "L yollardan dortgen");

// Aks 7: katlar alt kattan yukarı; üst kat ötelenmiş ve küçülmüş (uç akslar yok) → aynı yerdeki aks aynı ad
var p7 = new List<AksParca>();
double[] xs7 = { 0, 400, 800, 1200, 1600 }, ys7 = { 0, 500, 900 };
foreach (double x in xs7) p7.Add(new AksParca { X0 = x, Y0 = -100, X1 = x, Y1 = 1000 });
foreach (double y in ys7) p7.Add(new AksParca { X0 = -100, Y0 = y, X1 = 1700, Y1 = y });
double ux7 = 10000, oy = 300;   // üst kat çizimde başka yerde
foreach (double x in new[] { 400.0, 800, 1200 }) p7.Add(new AksParca { X0 = ux7 + x, Y0 = oy + 400, X1 = ux7 + x, Y1 = oy + 1000 });
foreach (double y in new[] { 500.0, 900 }) p7.Add(new AksParca { X0 = ux7 + 300, Y0 = oy + y, X1 = ux7 + 1300, Y1 = oy + y });
p7.Add(new AksParca { X0 = ux7 + 1000, Y0 = oy + 400, X1 = ux7 + 1000, Y1 = oy + 1000 });  // üst katta yeni ara aks
var a7 = AksKur(p7, new List<Balon>(), 1);
var katlar7 = new List<double[]> { new double[] { -500, -500, 2200, 1500 }, new double[] { 9500, -500, 12200, 1800 } };
var kol7 = new List<double[]>();
foreach (double x in xs7) foreach (double y in ys7) if (!(x == 0 && y == 500)) kol7.Add(new[] { x, y });   // gerçek binada her kesişimde kolon yok
foreach (double x in new[] { 400.0, 800, 1200 }) foreach (double y in new[] { 500.0, 900 }) kol7.Add(new[] { ux7 + x, oy + y });
AdUret(a7, katlar7, 3, kol7, out int es7);
string Ad7(bool ust) => string.Join(",", a7.Where(a => (a.X0 > 5000) == ust).OrderBy(a => a.Dusey ? 0 : 1).ThenBy(a => a.Dusey ? a.X0 : -a.Y0).Select(a => a.Ad));
Esit("1,2,3,4,5,A,B,C", Ad7(false), "aks7 alt kat");
Esit("2,3,6,4,A,B", Ad7(true), "aks7 ust kat");
Esit(5, es7, "aks7 eslesen");

// Aks 8: kolondan geçmeyen aks tamamlanır; adı solundaki aksın asalı (2 ile 3 arası 2'), yatayda üstündekinin (A ile B arası A')
var p8 = new List<AksParca>();
foreach (double x in new[] { 0.0, 500, 1000 }) p8.Add(new AksParca { X0 = x, Y0 = -100, X1 = x, Y1 = 900 });
foreach (double y in new[] { 0.0, 800 }) p8.Add(new AksParca { X0 = -100, Y0 = y, X1 = 1100, Y1 = y });
var a8 = AksKur(p8, new List<Balon>(), 1);
var kol8 = new List<double[]>();
foreach (double x in new[] { 0.0, 500, 1000 }) foreach (double y in new[] { 0.0, 800 }) kol8.Add(new[] { x - 15, y - 15, x + 15, y + 15 });
kol8.Add(new[] { 735.0, 385, 765, 415 });     // aks dışı kolon: x 750 (2-3 arası), y 400 (A-B arası)
kol8.Add(new[] { 200.0, -10, 500, 10 });      // yatay perde: A aksı geçiyor, düşey aks gerekmez
AdUret(a8, null, 3, kol8, true, out _, out int ek8);
Esit(2, ek8, "aks8 eklenen");
Esit("2'", a8.First(a => a.Eklendi && a.Dusey).Ad, "aks8 dusey asal");
Esit("A'", a8.First(a => a.Eklendi && !a.Dusey).Ad, "aks8 yatay asal");
// Eklenen aks kolon yüzünden geçer (15.11.2026): plan ortasının sağındaki kolon → sağ yüz 765; yatayda ortada → üst yüz 415.
Esit(765.0, Math.Round(a8.First(a => a.Eklendi && a.Dusey).X0), "aks8 dusey konum (sag yuz)");
Esit(415.0, Math.Round(a8.First(a => a.Eklendi && !a.Dusey).Y0), "aks8 yatay konum (ust yuz)");
// Hiza: başka kolonun sol yüzü 735 ise sol yüz seçilir.
var yk = YuzKonumu(new List<double> { 750 }, new List<double[]> { new[] { 750.0, 735, 765 } }, new List<double[]> { new[] { 735.0, 385, 765, 415 }, new[] { 735.0, 600, 800, 640 } }, true, 500, 3);
Esit(735.0, yk, "aks8 hiza sol yuz");

Console.WriteLine(hata == 0 ? "PASS" : $"{hata} FAIL");
return hata == 0 ? 0 : 1;
