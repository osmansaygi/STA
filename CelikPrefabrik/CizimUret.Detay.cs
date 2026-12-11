using CelikCati;

namespace CelikPrefabrik
{
    public static partial class CizimUret
    {
        /// <summary>Soğuk şekillendirilmiş kesitin gerçek biçimi (sac kalınlığıyla): yerel x kesit genişliği (orta 0), y yükseklik (alt 0).</summary>
        internal static (double X, double Y)[] KesitSekli(CKesit k)
        {
            double t = Math.Max(k.T, 0.6), H = k.H, B = k.B, C = k.C, b = B / 2;
            return k.Tur switch
            {
                // dudaklı C: gövde solda, başlıklar sağa, dudaklar içe
                KesitTuru.C => new[] { (-b, 0.0), (b, 0), (b, C), (b - t, C), (b - t, t), (-b + t, t), (-b + t, H - t), (b - t, H - t), (b - t, H - C), (b, H - C), (b, H), (-b, H) },
                // U ray: gövde altta, kanatlar yukarı (genişlik H, kanat B)
                KesitTuru.U => new[] { (-H / 2, 0.0), (H / 2, 0), (H / 2, B), (H / 2 - t, B), (H / 2 - t, t), (-H / 2 + t, t), (-H / 2 + t, B), (-H / 2, B) },
                // şapka (Ω): üst yüz düz, kanatlar altta dışa
                _ => new[] { (-b - C, 0.0), (-b + t, 0), (-b + t, H - t), (b - t, H - t), (b - t, 0), (b + C, 0), (b + C, t), (b, t), (b, H), (-b, H), (-b, t), (-b - C, t) },
            };
        }
        /// <summary>Kesiti (alt orta noktası ox, oy; aci radyan) kapalı çokgen olarak çizer.</summary>
        internal static void KesitCiz(Cizim c, Katman k, CKesit ks, double ox, double oy, double aci = 0)
        {
            double co = Math.Cos(aci), si = Math.Sin(aci);
            c.Coklu(k, true, KesitSekli(ks).Select(p => (ox + p.X * co - p.Y * si, oy + p.X * si + p.Y * co)).ToArray());
        }

        // ------------------------------------------------------------------ detaylar
        private static Cizim Detaylar(PrefabrikHesap h)
        {
            var y = h.Y; var liste = new List<Cizim>(); var vd = Dayanim.VidaBul(h.G.Vida);
            var sc = h.Tumu.FirstOrDefault(e => e.Anahtar == "CekmeAnkraj"); var sp = h.Tumu.FirstOrDefault(e => e.Anahtar == "Capraz");
            int nvH = (int)(sc?.D.GetValueOrDefault("nv", 8) ?? 8), nvS = (int)Math.Max(sp?.D.GetValueOrDefault("Xnv", 4) ?? 4, sp?.D.GetValueOrDefault("Ynv", 4) ?? 4);
            // D1: duvar tabanı – ray ankrajı kesiti 1:5
            {
                var c = new Cizim { S = S5 }; var k = y.DisDikme; double hs = k.H, hg = y.HatilGen, c1 = hs / 2, hef = h.AnkrajK.Hef, d = h.AnkrajK.D, tr = k.T;
                c.Coklu(KHatil, false, (0, -420), (0, 0), (hg, 0), (hg, -420)); BetonTarama(c, 0, -420, hg, 0, 45);
                c.Coklu(KRay, false, (0, 40), (0, 0), (hs, 0), (hs, 40)); c.Coklu(KRay, false, (tr, 40), (tr, tr), (hs - tr, tr), (hs - tr, 40));
                c.Coklu(KDikme, false, (tr, 420), (tr, tr), (hs - tr, tr), (hs - tr, 420)); c.Cizgi(KDikme, tr + 15, tr, tr + 15, 420); c.Cizgi(KDikme, hs - tr - 15, tr, hs - tr - 15, 420);
                c.Dikdortgen(Katmanlar.Ankraj, c1 - d / 2, -hef, c1 + d / 2, 30); c.Dikdortgen(Katmanlar.Ankraj, c1 - 25, tr, c1 + 25, tr + 4); c.Dikdortgen(Katmanlar.Ankraj, c1 - 0.9 * d, tr + 4, c1 + 0.9 * d, tr + 4 + 0.8 * d);
                foreach (double zx in new[] { 0.0, hs }) c.Daire(Katmanlar.Ankraj, zx, 22, 3);        // dikme – ray vidaları
                c.Kesikli(Katmanlar.Gizli, -h.G.DisPay, -60, -h.G.DisPay, 420, 20, 10);
                Olc(c, 0, -440, c1, -440, -40, Mm(c1)); Olc(c, c1, -440, hg, -440, -40, Mm(hg - c1));
                Olc(c, hg + 30, 0, hg + 30, -hef, 40, $"hef {Mm(hef)}");
                c.Etiket(c1, 10, hg + 60, 140, $"M{d:0} ({h.G.AnkrajSinifi}) {(h.G.Kimyasal ? "kimyasal ankraj" : "mekanik dübel")} + 50×50×3 pul");
                c.Etiket(hs - 5, 20, hg + 60, 70, $"Alt ray {y.Duvarlar.First(q => q.Dis).Ray.Gorunen}, altında 3 mm bitümlü / EPDM şerit");
                c.Etiket(hs, 22, hg + 60, 210, "Dikme – ray: her başlıkta 1 vida (iki yüzde)");
                c.Etiket(hs - tr, 330, hg + 60, 330, $"Dikme {k.Gorunen}");
                c.Etiket(-h.G.DisPay, 250, -200, 330, $"dış kaplama yüzü ({h.G.DisPay:0} mm)");
                Not(c, -200, -520, "Çelik dış yüzü = hatıl dış yüzü. Ankraj, ray gövdesi ortasından.", 9);
                KotIsareti(c, hg + 120, 0, 0);
                Baslik(c, "DUVAR TABANI — RAY ANKRAJI (1:5)"); liste.Add(c);
            }
            // D2: çapraz gözü ucu – çekme ankrajı görünüşü 1:10
            {
                var c = new Cizim { S = S10 }; var k = y.DisDikme; double bf = k.B, hef = h.AnkrajC.Hef, d = h.AnkrajC.D;
                var dg = y.Duvarlar.FirstOrDefault(q => q.Capraz.Count > 0 && q.Dis) ?? y.Duvarlar.FirstOrDefault(q => q.Capraz.Count > 0) ?? y.Duvarlar.First(q => q.Dis);
                double kr = dg.Ray.B, tr = dg.Ray.T, b = dg.Capraz.Count > 0 ? dg.Capraz[0].X1 - dg.Capraz[0].X0 : 1200;
                int etriye = (int)(sc?.D.GetValueOrDefault("AnkrajDonatisi", 0) ?? 0);
                var (np, hp, ld) = h.KafesGeo(dg, b);
                double zUst = y.KafesCapraz ? Math.Min(y.H - 200, tr + hp + 350) : 1150, xR = b + 2 * bf, hd = Math.Max(520, hef + 140);
                // beton hatıl, alt ray (görünüş: kanat yüksekliği), göz uçlarında çift dikmeler
                c.Dikdortgen(KHatil, -320, -hd, xR + 220, 0); BetonTarama(c, -320, -hd, xR + 220, 0, 80);
                c.Dikdortgen(KRay, -320, 0, xR + 220, kr);
                foreach (double x0 in new[] { 0.0, bf, b, b + bf }) c.Dikdortgen(KDikme, x0, tr, x0 + bf, zUst);
                // üst kırık çizgisi
                c.Coklu(Katmanlar.Gizli, false, (-320, zUst), (xR * 0.45, zUst), (xR * 0.47, zUst + 30), (xR * 0.49, zUst - 30), (xR * 0.51, zUst), (xR + 220, zUst));
                // çekme elemanı (hold-down) çift dikmenin dış yüzünde, ankraj gözün dışında
                double hx = -60;
                c.Coklu(Katmanlar.Levha, true, (0, tr), (-95, tr), (-95, tr + 8), (-6, tr + 8), (-6, tr + 380), (0, tr + 380));
                c.Dikdortgen(Katmanlar.Ankraj, hx - d / 2, -hef, hx + d / 2, tr + 8 + 1.6 * d);
                c.Dikdortgen(Katmanlar.Ankraj, hx - 1.4 * d, tr + 8, hx + 1.4 * d, tr + 12);                 // pul
                c.Dikdortgen(Katmanlar.Ankraj, hx - 0.9 * d, tr + 12, hx + 0.9 * d, tr + 12 + 0.8 * d);        // somun
                int nvC = Math.Min(Math.Max(nvH, 6), 14);
                for (int i = 0; i < nvC; i++) c.Cizgi(Katmanlar.Ankraj, -12, tr + 50 + i * (310.0 / (nvC - 1)), 12, tr + 50 + i * (310.0 / (nvC - 1)));
                if (y.KafesCapraz)
                {
                    // kafes göz: çaprazlar iç uç dikmelerine bindirilir; düğümde yatay eleman; uçlar birbirinden ve yataydan 40 mm uzak
                    var (cap, yat, hpd) = YapiModel.KafesDuzen(bf, b + bf, tr, y.H - tr, bf, 40);
                    int nvd = Math.Min(Math.Max(nvS, 2), 10);
                    var q0 = new Parca { Tur = ParcaTuru.Capraz, K = k, X0 = cap[0].X0, Z0 = cap[0].Z0, X1 = cap[0].X1, Z1 = cap[0].Z1 };
                    KafesCubuk(c, q0.X0, q0.Z0, q0.X1, q0.Z1, bf); KafesVida(c, q0, bf, nvd);
                    double z1 = yat[0];
                    var qh = new Parca { Tur = ParcaTuru.Capraz, K = k, X0 = bf, Z0 = z1, X1 = b + bf, Z1 = z1 };
                    KafesCubuk(c, qh.X0, z1, qh.X1, z1, bf); KafesVida(c, qh, bf, 2);
                    // ikinci çapraz: kırık çizgisine kadar
                    var q1 = cap[1]; double s1 = (q1.Z1 - q1.Z0) / (q1.X1 - q1.X0), hh1 = bf / 2 * Math.Sqrt(1 + s1 * s1), zk = zUst - 40, xk = q1.X0 + (zk - q1.Z0) / s1;
                    if (zk > q1.Z0 + 60) { c.Coklu(Katmanlar.Capraz, true, (q1.X0, q1.Z0 - hh1), (xk, zk - hh1), (xk, zk + hh1), (q1.X0, q1.Z0 + hh1)); for (int kk = 0; kk < 2; kk++) for (int i = 0; i < Math.Max(2, (nvd + 1) / 2); i++) { double x = q1.X0 - (0.3 + 0.4 * kk) * bf, zc = q1.Z0 + s1 * (x - q1.X0); c.Daire(Katmanlar.Ankraj, x, zc + (-0.55 + 1.1 * i / Math.Max(1, (nvd + 1) / 2 - 1)) * hh1 * 0.75, 3.5); } }
                    double xa = 2 * bf, xb = b;
                    c.Etiket((q0.X0 + q0.X1) / 2, (q0.Z0 + q0.Z1) / 2, xR + 300, q0.Z0 + hpd * 0.75, $"Kafes çapraz {k.Gorunen} (L = {Mm(ld)} mm): ucu iç uç dikmesine bindirilir, bindirmede {nvd} vida (iki sıra)");
                    c.Etiket((qh.X0 + qh.X1) / 2, z1, xR + 300, z1 + 60, $"Düğüm hizasında yatay eleman {k.Gorunen}, iki ucu iç dikmelere bindirili, her ucunda 2 vida (çaprazların yatay bileşenleri düğümde dengelenir; yatay eleman kuvvet taşımaz)");
                    c.Etiket(q0.X1 - 10, q0.Z1 + 30, xR + 300, z1 + 160, "Çapraz uçları yatay elemandan ve birbirinden en az 40 mm uzak (çubuklar birbirine girmez)");
                    c.Etiket(xb + bf, zUst - 200, xR + 300, zUst - 120, $"Göz genişliği b = {Mm(b)} mm (makas aralarına göre), çapraz adımı {Mm(hpd)} mm");
                    Olc(c, 2 * bf, -hd - 40, b, -hd - 40, -60, Mm(b - 2 * bf)); Olc(c, 0, -hd - 40, 2 * bf, -hd - 40, -60, Mm(2 * bf));
                }
                else
                {
                    double teta = Math.Atan2(y.H, 2400);
                    Cubuk(c, Katmanlar.Capraz, bf, kr, bf + 950 * Math.Cos(teta), kr + 950 * Math.Sin(teta), h.G.SeritGen);
                    c.Coklu(Katmanlar.Levha, true, (0, kr), (300, kr), (300, kr + 120), (130, kr + 300), (0, kr + 300));
                    c.Etiket(bf + 500 * Math.Cos(teta), kr + 500 * Math.Sin(teta), 1100, 760, $"Çapraz şerit {h.G.SeritGen:0}×{h.G.SeritT.ToString("0.0#", Inv)} (X, gergin monte edilir)");
                    c.Etiket(150, kr + 200, 1100, 620, $"Düğüm levhası t {Math.Max(h.G.SeritT, 1.5).ToString("0.0#", Inv)} mm; şerit ucunda {nvS} vida, levha – ray / dikme {nvS} vida");
                }
                double xe = xR + 300;
                KotIsareti(c, xR + 120, 0, 0);
                c.Etiket(-6, tr + 250, -560, tr + 420, $"Çekme elemanı (hold-down) t ≥ 3 mm, çift dikmenin dış yüzünde; dikmeye {Math.Max(nvH, 6)} vida");
                c.Etiket(hx, -hef * 0.6, -560, -hef * 0.4, $"M{d:0} ({h.G.AnkrajSinifi}) {(h.G.Kimyasal ? "kimyasal ankraj" : "mekanik dübel")}, hef {Mm(hef)}, pul + somun");
                if (etriye > 0) Not(c, -320, -hd - 260, $"Ankraj donatısı: çekme ankrajının iki yanında toplam {etriye} adet Φ8 kapalı etriye hatıl etriyelerine ek olarak konur (betonarme hatıl donatısıyla birlikte; bu çizimde gösterilmemiştir).", 9);
                c.Etiket(bf, zUst - 120, -560, zUst - 60, $"Uç dikmesi 2×{k.Gorunen} sırt sırta (300 mm'de bir çift vida)");
                c.Etiket(xR + 100, kr / 2, xe, kr / 2 - 120, $"Alt ray {dg.Ray.Gorunen}, temel hatılına ray ankrajlarıyla");
                Baslik(c, "ÇAPRAZ GÖZÜ UCU — ÇEKME ANKRAJI (1:10)"); liste.Add(c);
            }
            // D3: makas mesnedi, saçak ve aşık 1:10
            {
                var c = new Cizim { S = S10 }; var k = y.DisDikme; double hs = k.H, hb = y.BasDer, tp = y.Topuk, eg = y.Egim, ov = Math.Min(y.Sacak, 600), ho = y.MOrgu.B;
                double kos = Math.Sqrt(1 + eg * eg);
                c.Dikdortgen(KDikme, hs / 2 - k.B / 2, -700, hs / 2 + k.B / 2, -40); c.Dikdortgen(KRay, 0, -40, hs, 0);
                c.Dikdortgen(KMakas, -ho / 2, 0, 950, hb);                                   // alt başlık
                Kusak(c, KMakas, new[] { (-ov, hb / 2 + tp - eg * ov), (950.0, hb / 2 + tp + eg * 950) }, hb);   // üst başlık
                c.Dikdortgen(KOrgu, -ho / 2, hb, ho / 2, hb / 2 + tp - hb / 2 * kos);       // topuk dikmesi
                // aşık kesitleri: makas üst başlığının üstünde (alt kanatları başlık üst yüzünde); gerçek kesit biçimi
                var a = y.AsikK;
                double asA = Math.Max(100, y.AsikPlanAralik), as0 = -y.Sacak + YapiModel.AsikUcPay; while (as0 < -ov) as0 += asA;
                for (double u = as0; u < 900; u += asA)
                {
                    double zc = hb / 2 + tp + eg * u, nx = -eg / kos, nz = 1 / kos;      // üst başlık ekseni, çatı normali
                    KesitCiz(c, KAsik, a, u + nx * hb / 2, zc + nz * hb / 2, Math.Atan(eg));   // aşık üst başlığın ÜSTÜNDE
                }
                {
                    // iki aşık arası aralık ölçüsü EĞİM BOYUNCA (aşık alt orta noktaları arası), aşıkların üstünde
                    double u1 = as0 + asA, nxo = -eg / kos, nzo = 1 / kos;
                    if (u1 < 900) Olc(c, as0 + nxo * hb / 2, hb / 2 + tp + eg * as0 + nzo * hb / 2, u1 + nxo * hb / 2, hb / 2 + tp + eg * u1 + nzo * hb / 2, a.H + 70, $"aşık aralığı {Mm(asA * kos)} (eğimli)");
                }
                c.Coklu(Katmanlar.Levha, true, (hs, 0), (hs + 60, 0), (hs + 60, 6), (hs + 6, 6), (hs + 6, hb), (hs, hb));
                foreach (double vz in new[] { 25.0, 60.0 }) c.Daire(Katmanlar.Ankraj, hs + 3, vz, 3);
                foreach (double vx in new[] { 20.0, 45.0 }) c.Daire(Katmanlar.Ankraj, hs + vx, 3, 3);
                c.Etiket(hs + 30, 3, 1050, -150, "Makas – üst ray: iki yanda L 60×60×1,5 köşebent, her kola 4 vida (rüzgâr emmesi)");
                c.Etiket(0, hb + tp / 3, 1050, hb / 2 + tp / 2 - 60, $"Topuk dikmesi {y.MOrgu.Gorunen}, mesnet ekseninde");
                c.Etiket(500, hb / 2 + tp + eg * 500 + hb / 2, 1050, hb / 2 + tp + 470, $"Üst başlık {y.MBaslik.Gorunen}");
                c.Etiket(as0 + asA, hb / 2 + tp + eg * (as0 + asA) + hb / 2, 1050, hb / 2 + tp + 330, $"Aşık {a.Gorunen}, makasların ÜSTÜNDEN sürekli, {Mm(y.AsikPlanAralik)} mm (planda; eğik {Mm(y.AsikPlanAralik * kos)}) arayla; her makasta 2 vida (köşebent yok)");
                c.Etiket(600, hb / 2, 1050, hb / 2 + 130, $"Alt başlık {y.MBaslik.Gorunen}");
                c.Etiket(hs / 2, -400, 1050, -400, $"Makas altı dikme {k.Gorunen} (makas ekseninde; çift makas altında çift)");
                Olc(c, -ov, -760, 0, -760, -60, Mm(y.Sacak)); Olc(c, 0, -760, hs, -760, -60, Mm(hs));
                Olc(c, -ov - 60, hb / 2, -ov - 60, hb / 2 + tp, 60, $"topuk {Mm(tp)}");
                KotIsareti(c, hs + 260, 0, y.H / 1000);
                // tavan aşığı: alt başlıklar arasında, alt yüzü alt başlık alt yüzüyle aynı kotta (kesit ters: açık yüz yukarı)
                if (h.G.TavanAsikAralik > 0.05)
                {
                    var ta = y.TavanK; double xt = 620;
                    if (y.TavanYatik) KesitCiz(c, KAsik, ta, xt + ta.H / 2, ta.B / 2, Math.PI / 2);   // yatık C: gövde altta (alt başlık alt yüzü kotunda), kanatlar yukarı
                    else KesitCiz(c, KAsik, ta, xt, ta.H, Math.PI);
                    c.Etiket(xt, y.TavanYuk / 2, 1050, -40, $"Tavan aşığı {ta.Gorunen}, makaslar arasında {h.G.TavanAsikAralik * 1000:0} mm arayla, alt yüzü alt başlıkla aynı kotta; {(y.TavanYatik ? "yatık C, uçta kanatlar yanlara açılır (her biri 1 vida)" : "uçta kıvrılmış kulak, 2 vida")}");
                }
                Baslik(c, "MAKAS MESNEDİ, SAÇAK VE AŞIK (1:10)"); liste.Add(c);
            }
            // D7: aşık – makas başlığı birleşimi 1:5 (A: aşık doğrultusunda bakış, B: çatı düzleminde plan)
            {
                var c = new Cizim { S = S5 }; var asi = y.AsikK; double hb = y.BasDer, bm = y.BasGen;
                // A görünüşü: üst başlık yandan, aşık kesitte ÜSTÜNDE; her kesişimde iki vida (şapkada iki alt kanattan, C'de alt başlıktan), köşebent yok
                c.Dikdortgen(KMakas, -170, -hb, 170, 0);
                KesitCiz(c, KAsik, asi, 0, 0);
                double bA = asi.B / 2, ta0 = Math.Max(0.8, asi.T);
                var vx = asi.Tur == KesitTuru.Sapka ? new[] { -bA - asi.C / 2, bA + asi.C / 2 } : new[] { -bA / 2, bA / 2 };
                foreach (double xv in vx) { c.Cizgi(Katmanlar.Ankraj, xv, ta0 + 6, xv, -14); c.Cizgi(Katmanlar.Ankraj, xv - 5, ta0 + 6, xv + 5, ta0 + 6); }
                c.Etiket(0, asi.H * 0.7, 260, 90, $"Aşık {asi.Gorunen}, makas üst başlığının ÜSTÜNDEN sürekli geçer");
                c.Etiket(vx[1], ta0 + 6, 260, 20, $"Her makas kesişiminde 2 adet altıgen başlı matkap uçlu vida {h.G.Vida} ({(asi.Tur == KesitTuru.Sapka ? "iki alt kanattan birer" : "alt başlıktan")}) → üst başlık gövdesine; köşebent yok");
                c.Etiket(120, -hb + 15, 260, -60, $"Makas üst başlığı {y.MBaslik.Gorunen} (yandan)");
                Not(c, -170, -hb - 70, $"A — aşık doğrultusunda bakış. Ek: parça boyu {YapiModel.AsikParcaMax:0} mm'yi aşarsa bir makasın üstünde iki parça ≥ 150 mm bindirilir, vidalar iki parçadan birlikte geçer.", 9);
                // B planı (TAVAN AŞIĞI – alt başlık): alt başlık düşey şerit, iki yanda tavan aşıkları; uçta kulak (profilden kıvrılmış dil), 2 vida
                var a = y.TavanK; double b = a.B / 2, t = Math.Max(0.8, a.T);
                double ox = 0, oy = -hb - 420, ga = 3;   // aşık ucu – başlık yüzü arası
                c.Dikdortgen(KMakas, ox - bm / 2, oy - 200, ox + bm / 2, oy + 200);
                foreach (double sg in new[] { -1.0, 1.0 })
                {
                    double x0 = ox + sg * (bm / 2 + ga), x1 = ox + sg * 330, xf = ox + sg * bm / 2;
                    if (y.TavanYatik)
                    {
                        // yatık C (alttan bakış): gövde genişliği H; kanatlar iki kenarda; uçta gövde kesilir, iki kanat 90° yanlara açılıp alt başlık kanadının dış yüzüne oturur
                        double gw = a.H / 2, lk = 35;
                        c.Dikdortgen(KAsik, Math.Min(x0, x1), oy - gw, Math.Max(x0, x1), oy + gw);
                        foreach (double yy in new[] { -gw + t, gw - t }) c.Cizgi(KAsik, Math.Min(x0, x1), oy + yy, Math.Max(x0, x1), oy + yy);   // kanatlar
                        foreach (double ys in new[] { -1.0, 1.0 })
                        {
                            double y0 = oy + ys * gw, y1 = oy + ys * (gw + lk);
                            c.Dikdortgen(KAsik, Math.Min(xf, xf + sg * t), Math.Min(y0, y1), Math.Max(xf, xf + sg * t), Math.Max(y0, y1));   // açılmış kanat (kulak)
                            c.Cizgi(KAsik, xf + sg * t, y0, x0, y0);
                            c.Cizgi(Katmanlar.Ankraj, xf - sg * 14, oy + ys * (gw + lk / 2), xf + sg * 6, oy + ys * (gw + lk / 2));   // kulaktan başlık kanadına 1 vida
                        }
                        continue;
                    }
                    double bd = a.Tur == KesitTuru.Sapka ? b + a.C : b;                                           // planda dış genişlik (şapkada kanatlar)
                    c.Dikdortgen(KAsik, Math.Min(x0, x1), oy - bd, Math.Max(x0, x1), oy + bd);
                    if (a.Tur == KesitTuru.C) c.Cizgi(KAsik, Math.Min(x0, x1), oy - b + t, Math.Max(x0, x1), oy - b + t);   // gövde
                    else foreach (double yy in new[] { -b, b }) c.Cizgi(KAsik, Math.Min(x0, x1), oy + yy, Math.Max(x0, x1), oy + yy);   // şapka gövdeleri
                    // kulak: tavan aşığının ucu profilin kendisinden 90° kıvrılmış dil olarak alt başlık kanadının dış yüzüne bindirilir; 2 vida (köşebent yok)
                    double bdK = a.Tur == KesitTuru.Sapka ? b : b - t;
                    c.Dikdortgen(KAsik, Math.Min(xf, xf + sg * t), oy - bdK, Math.Max(xf, xf + sg * t), oy + bdK);
                    c.Cizgi(KAsik, xf + sg * t, oy - bdK, x0, oy - bdK); c.Cizgi(KAsik, xf + sg * t, oy + bdK, x0, oy + bdK);
                    foreach (double yv in new[] { -0.5, 0.5 }) c.Cizgi(Katmanlar.Ankraj, xf - sg * 14, oy + yv * bdK, xf + sg * 6, oy + yv * bdK);   // kulaktan başlık kanadına vida
                }
                Olc(c, ox + bm / 2, oy + 240, ox + bm / 2 + ga, oy + 240, 30, $"≤{ga:0}");
                c.Etiket(ox + 200, oy, 260, oy + 120, $"Tavan aşığı {a.Gorunen} (iki yanda), uçları alt başlık yüzüne {ga:0} mm boşlukla");
                c.Etiket(ox + bm / 2 + 2, oy + (y.TavanYatik ? a.H / 2 + 17 : b * 0.5), 260, oy - 150, y.TavanYatik ? $"KULAK: uçta gövde kesilir, C'nin iki kanadı 90° yanlara açılıp alt başlık kanadının dış yüzüne oturur; her kanatta 1 vida {h.G.Vida} (ayrı köşebent yok)" : $"KULAK: tavan aşığının ucu profilden 90° kıvrılmış dil, alt başlık kanadının dış yüzüne bindirilir; her uçta 2 vida {h.G.Vida} (ayrı köşebent yok)");
                c.Etiket(ox, oy - 170, 260, oy - 250, $"Makas alt başlığı {y.MBaslik.Gorunen} (alttan)");
                Not(c, -170, oy - 300, "B — tavan aşığı – alt başlık birleşimi (planda). Tavan aşıkları makas alt başlıklarının arasında kalır (iç duvar üst raylarıyla çakışmaması için).", 9);
                Baslik(c, "AŞIK VE TAVAN AŞIĞI – MAKAS BİRLEŞİMİ (1:5)"); liste.Add(c);
            }
            // D4: yarım / kırım makası – çift makas birleşimi (üstten bakış) 1:10
            if (h.G.Kirma)
            {
                var c = new Cizim { S = S10 }; double bm = y.BasGen, t = y.MBaslik.T, ga = 5;
                // taşıyan çift makas (MÇ): iki makas yan yana, üstten başlık genişliği görünür; ortada tepe düğümü
                c.Dikdortgen(KMakas, -900, 0, 900, bm); c.Dikdortgen(KMakas, -900, -bm, 900, 0);
                c.Cizgi(KMakas, -900, bm - y.MBaslik.C, 900, bm - y.MBaslik.C); c.Cizgi(KMakas, -900, -bm + y.MBaslik.C, 900, -bm + y.MBaslik.C);   // dudak çizgileri
                double yf = -bm - ga;                                                     // bağlanan makasların uç yüzü (askı köşebendi kalınlığı kadar boşluk)
                // yarım makas (YM): taşıyan makasa dik, tepe düğümünde
                double xym = bm / 2;
                c.Dikdortgen(KOrgu, -xym, yf - 700, xym, yf);
                // kırım makasları (KM): 45°, uçları taşıyan makas yüzüne paralel kesilir, yarım makasın iki yanında
                double hw = bm / 2 * Math.Sqrt(2);
                foreach (double yon in new[] { -1.0, 1.0 })
                {
                    double xc = yon * (xym + 2 * ga + 6 + hw), L = 760;                   // eksenin uç yüzündeki noktası
                    double x2 = xc + yon * L / Math.Sqrt(2), y2 = yf - L / Math.Sqrt(2);
                    c.Coklu(KMakas, true, (xc - hw, yf), (xc + hw, yf), (x2 + hw, y2), (x2 - hw, y2));
                    // askı köşebendi (L 70×70×2): uç yüzünde, kırım makası tarafında 45° bükülmüş kol
                    double xk = xc + yon * hw;
                    c.Coklu(Katmanlar.Levha, false, (xk - yon * 2 * hw - yon * 4, yf + 0.5), (xk + yon * 10, yf + 0.5), (xk + yon * 10 + yon * 50 / Math.Sqrt(2), yf - 50 / Math.Sqrt(2)));
                    foreach (double tt in new[] { 18.0, 38.0 }) c.Daire(Katmanlar.Ankraj, xk + yon * 10 + yon * tt / Math.Sqrt(2) - yon * 6, yf - tt / Math.Sqrt(2) - 6, 3);
                    foreach (double vx in new[] { 20.0, 45.0 }) c.Daire(Katmanlar.Ankraj, xc - yon * hw + yon * vx * 0.9, yf + 3, 3);
                }
                // yarım makas askı köşebendleri (iki yanda)
                foreach (double yon in new[] { -1.0, 1.0 })
                {
                    double x0 = yon * xym;
                    c.Coklu(Katmanlar.Levha, true, (x0, yf), (x0 + yon * 6, yf), (x0 + yon * 6, yf - 70), (x0, yf - 70));
                    foreach (double vy in new[] { 25.0, 50.0 }) c.Daire(Katmanlar.Ankraj, x0 + yon * 3, yf - vy, 3);
                }
                var cy = h.MakasCozumleri.Where(q => q.Value.M.Tek).Select(q => q.Value).ToList();
                double rEn = cy.Count > 0 ? cy.Max(q => 1.2 * q.RSon["G"] + 1.6 * q.RSon["S"]) : 0, pv = Dayanim.VidaKesme(y.MOrgu.T, y.MBaslik.T, vd.D, y.Sac.Fu, y.Sac.Fu) / 1000; int nv = Math.Max(4, (int)Math.Ceiling(rEn / pv));
                c.Etiket(600, bm / 2, 1050, 220, $"Çift makas (MÇ): 2×{y.MBaslik.Gorunen} yan yana, başlık kanatlarından 300 mm'de bir çift vida");
                c.Etiket(0, yf - 450, 1050, -520, $"Yarım makas (YM) {y.MOrgu.Gorunen} uç dikmesi — taşıyan makasa dik, tepe düğümünde");
                c.Etiket(-(xym + hw) - 330, yf - 330, -1050, -420, "Kırım makası (KM) — köşeden 45° gelir, ucu taşıyan makas yüzüne paralel kesilir");
                c.Etiket(xym + 3, yf - 40, 1050, -110, $"Askı köşebendi L 70×70×2 (yükseklik = uç dikmesi), her kola en az {nv} vida; KM'de kol 45° bükülür (en büyük uç tepkisi {N(rEn, 1)} kN)");
                Olc(c, -xym, yf - 760, xym, yf - 760, -40, Mm(2 * xym));
                Not(c, -900, yf - 900, "Üstten bakış. Yarım makas ve iki kırım makası taşıyan çift makasın tepe düğümünde birleşir; uç dikmeleri düğüm dikmesi hizasındadır. Bağlanan makaslar taşıyan makasa 5 mm boşlukla yaklaşır, yük askı köşebendiyle aktarılır.", 9);
                Baslik(c, "YARIM / KIRIM MAKASI — ÇİFT MAKAS BİRLEŞİMİ (1:10)"); liste.Add(c);
            }
            // D6: makas / kafes lento örgü düğümü (duvar çaprazı düzeni) 1:10
            {
                var c = new Cizim { S = S10 }; double hb = y.BasDer, ho = y.MOrgu.B, L = 1300, zt = 650, ar = 40;
                // tipik düğüm: en sık gereken vida adedi (en az 4, doğrudan en çok 6); daha fazlası gereken uçlar makas görünüşünde düğüm levhalı
                int nvM = h.OrguVida.Count > 0 ? (int)Math.Clamp(Math.Ceiling(h.OrguVida.Values.Select(v => Math.Max(4, v)).GroupBy(v => v).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First().Key / 2), 2, 6) : 2;   // yüz başına
                int nLev = h.OrguVida.Values.Count(v => v > 12);
                // alt başlık (düğüm x = 0)
                c.Dikdortgen(KMakas, -L / 2, -hb / 2, L / 2, hb / 2); c.Cizgi(Katmanlar.Aks, -L / 2 - 60, 0, L / 2 + 60, 0);
                // dikme düğümde, iki yanında çapraz (biri sola biri sağa)
                double ic = hb / 2 - y.MBaslik.T;   // iç içe: örgü ucu başlık gövdesinin iç yüzüne kadar, kanatların arasında
                var (dA, dB) = OrguAyrik(0, 0, true, -ic, _ => zt, _ => 0, ho, ar);
                OrguKesik(c, KOrgu, dA.X, dA.Z, dB.X, dB.Z, ho, 0, 0); OrguVidalari(c, dA.X, dA.Z, 0, 1, ho, 0, 2 * ic, nvM);
                foreach (double yon in new[] { -1.0, 1.0 })
                {
                    var (pA, pB) = OrguAyrik(0, yon * 900, false, -ic, _ => zt + 400, _ => 0, ho, ar);
                    double dx = pB.X - pA.X, dz = pB.Z - pA.Z, l = Math.Sqrt(dx * dx + dz * dz), ux = dx / l, uz = dz / l;
                    // çizim sınırı: çapraz üstte zt'de kesik gösterilir
                    double t = (zt - pA.Z) / uz;
                    OrguKesik(c, KOrgu, pA.X, pA.Z, pA.X + ux * t, zt, ho, 0, 0);
                    OrguVidalari(c, pA.X, pA.Z, ux, uz, ho, 0, 2 * ic, nvM);
                    if (yon > 0)
                    {
                        // dikme kenarı ile çapraz kenarı arasındaki açıklık (alt başlık üst yüzünde)
                        double xk = pA.X + ux * ((hb / 2 + ic) / uz) - ho / 2 / uz;
                        Olc(c, ho / 2, hb / 2 + 25, xk, hb / 2 + 25, 60, Mm(xk - ho / 2));
                    }
                }
                Olc(c, -L / 2, -hb / 2 - 60, L / 2, -hb / 2 - 60, -40, $"alt başlık {y.MBaslik.Gorunen}");
                c.Etiket(0, zt * 0.6, 520, zt + 120, $"Dikme {y.MOrgu.Gorunen} — düğüm ekseninde");
                c.Etiket(-260, zt * 0.55, -760, zt + 120, $"Çapraz {y.MOrgu.Gorunen} — ucu dikmeden ≥ {ar:0} mm uzakta");
                c.Etiket(0, 0, 640, -260, $"İç içe: örgü ucu başlık kanatlarının arasına, başlık gövdesine kadar girer; her yüzde 2 sıra No.10 vida (tipik yüz başına {nvM}, en çok 6); daha fazla vida gereken {nLev} çubuk ucunda iki yüzde t = 1,5 mm düğüm levhası (makas görünüşünde gösterilmiştir)");
                // yan kesit: alt başlık (gövde yatay, ağzı yukarı), örgü kanatlarının arasında; vidalar iki yüzden
                {
                    var bs = y.MBaslik; double Hc = bs.H, tb = bs.T, w0 = 900, kb = hb, tor = y.MOrgu.T;
                    c.Coklu(KMakas, false, (w0 - Hc / 2 + tb, -kb / 2 + 14), (w0 - Hc / 2 + tb, kb / 2), (w0 - Hc / 2, kb / 2), (w0 - Hc / 2, -kb / 2), (w0 + Hc / 2, -kb / 2), (w0 + Hc / 2, kb / 2), (w0 + Hc / 2 - tb, kb / 2), (w0 + Hc / 2 - tb, -kb / 2 + 14));
                    c.Dikdortgen(KMakas, w0 - Hc / 2 + tb, -kb / 2, w0 + Hc / 2 - tb, -kb / 2 + tb);
                    double wo = Hc / 2 - tb;   // örgünün dış yüzü = başlık kanadının iç yüzü
                    c.Dikdortgen(KOrgu, w0 - wo, -ic, w0 - wo + tor, zt * 0.5); c.Dikdortgen(KOrgu, w0 + wo - tor, -ic, w0 + wo, zt * 0.5);
                    c.Cizgi(KOrgu, w0 - wo, -ic, w0 + wo, -ic);
                    foreach (double zz in new[] { -kb / 2 + kb * 0.35, -kb / 2 + kb * 0.72 })
                        foreach (double sg in new[] { -1.0, 1.0 }) c.Cizgi(Katmanlar.Ankraj, w0 + sg * (Hc / 2 + 10), zz, w0 + sg * (wo - tor - 8), zz);
                    c.Cizgi(Katmanlar.Aks, w0, -kb / 2 - 40, w0, zt * 0.5 + 40);
                    c.Etiket(w0 + Hc / 2 + 10, -kb / 2 + kb * 0.72, w0 + 220, zt * 0.45, "Yan kesit: düğümde başlık dudakları kesilmiş (dudak çentiği), örgü kanatlarının arasında; vida iki yüzden; eksenler makas düzleminde");
                }
                Not(c, -L / 2, -hb / 2 - 380, "Makas ve kafes lento örgüsünde çubuk uçları birbirine değmez (duvar çaprazı gibi): düğümde dikme eksende, çaprazlar dikmenin iki yanında en az 40 mm aralıkla başlığa bağlanır. Her uçta vidalar başlıkla bindirilen bölgede, kanat kenarından ≥ 10 mm, birbirinden ≥ 3d uzakta. Örgü ucu başlık kanatlarının arasına girer: örgü ucunda swage, başlıkta düğüm boyunca dudak çentiği (dudaklı C başlığın dudakları arasından aynı ölçü örgü geçemez); örgü – başlık birleşimi iki yüzden vidalı; perçin kullanılacaksa aynı adet ve yerleşimle Ø4,8 kör perçin.", 9);
                Baslik(c, "MAKAS / KAFES LENTO ÖRGÜ DÜĞÜMÜ (1:10)"); liste.Add(c);
            }
            // D5: vida ve perçin tip detayları 1:1
            {
                var c = new Cizim { S = 5 }; double d = vd.D, dw = vd.Dw;
                // (a) altıgen pul başlı matkap uçlu vida
                double x0 = 0, L = 19;
                c.Coklu(Katmanlar.Ankraj, true, (x0 - 4, 0), (x0 + 4, 0), (x0 + 4, 4), (x0 - 4, 4));
                c.Dikdortgen(Katmanlar.Ankraj, x0 - dw / 2, -1, x0 + dw / 2, 0);
                c.Coklu(Katmanlar.Ankraj, true, (x0 - d / 2, -1), (x0 + d / 2, -1), (x0 + d / 2, -L + 5), (x0 + d / 2 - 1, -L + 4), (x0, -L), (x0 - d / 2 + 1, -L + 4), (x0 - d / 2, -L + 5));
                for (double z = -3; z > -L + 6; z -= 1.6) c.Cizgi(Katmanlar.Ankraj, x0 - d / 2, z, x0 + d / 2, z - 0.8);
                Olc(c, x0 - d / 2, -L - 3, x0 + d / 2, -L - 3, -5, $"Ø{d.ToString("0.0", Tr)}"); Olc(c, x0 + dw / 2 + 4, -1, x0 + dw / 2 + 4, -L, 5, $"{L:0}");
                c.Yazi(Katmanlar.Yazi, x0, -L - 22, 9, "V1  Altıgen pul başlı", 0, 1); c.Yazi(Katmanlar.Yazi, x0, -L - 29, 9, "matkap uçlu vida", 0, 1);
                // (b) yassı (düşük profilli) başlı vida
                double x1 = 60;
                c.Coklu(Katmanlar.Ankraj, true, (x1 - 5.5, 0), (x1 + 5.5, 0), (x1 + 4.5, 1.6), (x1 - 4.5, 1.6));
                c.Coklu(Katmanlar.Ankraj, true, (x1 - d / 2, 0), (x1 + d / 2, 0), (x1 + d / 2, -L + 5), (x1 + d / 2 - 1, -L + 4), (x1, -L), (x1 - d / 2 + 1, -L + 4), (x1 - d / 2, -L + 5));
                for (double z = -2; z > -L + 6; z -= 1.6) c.Cizgi(Katmanlar.Ankraj, x1 - d / 2, z, x1 + d / 2, z - 0.8);
                c.Yazi(Katmanlar.Yazi, x1, -L - 22, 9, "V2  Yassı başlı matkap uçlu", 0, 1); c.Yazi(Katmanlar.Yazi, x1, -L - 29, 9, "vida (kaplama altı yüzeyler)", 0, 1);
                // (c) kör perçin
                double x2 = 120;
                c.Coklu(Katmanlar.Ankraj, true, (x2 - 4.8, 0), (x2 + 4.8, 0), (x2 + 3.5, 1.5), (x2 - 3.5, 1.5));
                c.Dikdortgen(Katmanlar.Ankraj, x2 - 2.4, -10, x2 + 2.4, 0);
                c.Coklu(Katmanlar.Ankraj, true, (x2 - 3.4, -10), (x2 + 3.4, -10), (x2 + 2.6, -13), (x2 - 2.6, -13));
                c.Cizgi(Katmanlar.Ankraj, x2, 1.5, x2, 14); c.Dikdortgen(Katmanlar.Levha, x2 - 14, -1.2, x2 + 14, 0); c.Dikdortgen(Katmanlar.Levha, x2 - 14, -2.4, x2 + 14, -1.2);
                Olc(c, x2 - 2.4, -16, x2 + 2.4, -16, -5, "Ø4,8");
                c.Yazi(Katmanlar.Yazi, x2, -L - 22, 9, "P1  Kör perçin Ø4,8 (çelik gövde,", 0, 1); c.Yazi(Katmanlar.Yazi, x2, -L - 29, 9, "çelik çivi) — vidaya eşdeğer", 0, 1);
                // (d) tip vida yerleşimi
                double x3 = 185, e = Math.Ceiling(1.5 * d / 5) * 5, s = Math.Ceiling(3 * d / 5) * 5;
                c.Dikdortgen(KOrgu, x3, -L + 2, x3 + 2 * e + s, 6); c.Dikdortgen(KMakas, x3 - 20, -L + 2 + e - 6, x3 + 2 * e + s + 20, -L + 2 + e + s + 6 > 6 ? 6 : -L + 2 + e + s + 6);
                foreach (double vx in new[] { x3 + e, x3 + e + s }) foreach (double vz in new[] { -L + 2 + e, -L + 2 + e + s }) c.Daire(Katmanlar.Ankraj, vx, Math.Min(vz, 0), 1.6);
                Olc(c, x3, -L - 2, x3 + e, -L - 2, -5, $"{e:0}"); Olc(c, x3 + e, -L - 2, x3 + e + s, -L - 2, -5, $"{s:0}"); Olc(c, x3 + e + s, -L - 2, x3 + 2 * e + s, -L - 2, -5, $"{e:0}");
                c.Yazi(Katmanlar.Yazi, x3 + e + s / 2, -L - 22, 9, "Tip yerleşim: aralık ≥ 3d,", 0, 1); c.Yazi(Katmanlar.Yazi, x3 + e + s / 2, -L - 29, 9, "kenar / uç mesafesi ≥ 1,5d", 0, 1);
                var sn = c.Sinir(); double yy = sn.Y0 - 20;
                double pvT = Dayanim.VidaKesme(y.MOrgu.T, y.MBaslik.T, d, y.Sac.Fu, y.Sac.Fu) / 1000;
                foreach (var n in new[]
                {
                    $"Vida: {h.G.Vida}, TS EN ISO 15480 / 15481, sertleştirilmiş çelik, çinko kaplı (≥ 12 µm) ya da organik kaplamalı; matkap ucu toplam sac kalınlığına uygun (#2 uç ≤ 2,8 mm, #3 uç ≤ 4,4 mm).",
                    "Vida, birleşen sacları geçtikten sonra en az 3 diş dışarı çıkmalıdır. Başı ince sac tarafında kalır (ince sac kalın saca vidalanır). Sıyırmış vida sökülür, 15 mm yanına yenisi atılır.",
                    $"Perçin (P1) yalnız üreticisinin beyan ettiği kesme dayanımı hesapta kullanılan vida dayanımından (φPnv = {N(pvT)} kN, {N(y.MOrgu.T, 1)} / {N(y.MBaslik.T, 1)} mm sac) küçük değilse vida yerine kullanılabilir.",
                    "Kaplama (alçı levha, OSB, betopan) altında kalan yüzeylerde yassı başlı vida (V2) kullanılır; diğer bütün taşıyıcı birleşimlerde V1.",
                }) foreach (var satir in Sar(n, 150)) { c.Ogeler.Add(new OYazi(Katmanlar.Yazi, sn.X0, yy, 9, satir, 0, 0)); yy -= 14; }
                Baslik(c, "VİDA VE PERÇİN TİP DETAYLARI (1:1)"); liste.Add(c);
            }
            if (h.G.Kimyasal)
            {
                var hr = KimyasalHarclar.Bul(h.G.KimyasalHarc);
                var vida = AnkrajVidaDetayi.Ciz(h.AnkrajK.D, h.AnkrajK.Hef, 3, h.G.AnkrajSinifi, hr.Ad, DwgYazici.OlcuStil, 9, AnkrajVidaDetayi.Notlar(h.AnkrajK.D, h.AnkrajK.Hef, 3, h.G.AnkrajSinifi, hr.Ad, hr.Tau, hr.Urunler));
                Baslik(vida, $"ANKRAJ VİDASI DETAYI ({AnkrajVidaDetayi.Olcek})"); liste.Add(vida);
            }
            return AkisSutun(liste, GorunusMaxYuk, 110);   // pafta yüksekliği 4500 sabit: detaylar sütun sütun
        }

        // ------------------------------------------------------------------ metraj
        private static void MetrajHazirla(PrefabrikHesap h, PrefabrikPafta p)
        {
            var y = h.Y; var top = new Dictionary<string, (string Tanim, double Boy, double Kg, double Yuzey)>(); var vd = Dayanim.VidaBul(h.G.Vida);
            void Ekle(CKesit k, string tanim, double boyMm, int adet = 1)
            {
                if (boyMm <= 0) return;
                double m = boyMm / 1000 * adet; string a = k.Gorunen;
                top[a] = top.TryGetValue(a, out var v) ? (v.Tanim.Contains(tanim) ? v.Tanim : v.Tanim + ", " + tanim, v.Boy + m, v.Kg + m * k.G, v.Yuzey + m * k.Yuzey) : (tanim, m, m * k.G, m * k.Yuzey);
            }
            double seritM = 0, seritKg = 0;
            foreach (var pn in y.Paneller)
            {
                foreach (var q in pn.Parcalar)
                {
                    if (q.K == null) { seritM += q.Boy / 1000; seritKg += q.Boy / 1000 * q.Gen * q.Kal * 7850e-6; continue; }
                    Ekle(q.K, q.Tur is ParcaTuru.AltRay or ParcaTuru.UstRay or ParcaTuru.Denizlik or ParcaTuru.Kusak ? "duvar rayı / kuşak" : q.Tur == ParcaTuru.Capraz ? "kafes çapraz örgüsü" : "duvar dikmesi / lento", q.Boy, q.Adet);
                }
                p.PanelListe.Add((pn.Ad, pn.L, y.H, pn.Kg, KesimMetni(pn)));
            }
            foreach (var m in y.Makaslar)
            {
                int kat = m.Cift ? 2 : 1; double kos = Math.Sqrt(1 + m.Egim * m.Egim);
                foreach (var cb in m.Cubuk) Ekle(cb.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik ? y.MBaslik : y.MOrgu, cb.Tur is CubukTuru.UstBaslik or CubukTuru.AltBaslik ? "makas başlığı" : "makas örgüsü", PrefabrikHesap.Boy(m, cb), kat);
                Ekle(y.MBaslik, "makas başlığı", (m.Tek ? 1 : 2) * m.Kuyruk * kos, kat);
            }
            int asikAdet = 0; double kosC = Math.Sqrt(1 + y.Egim * y.Egim);
            foreach (var a in y.Asiklar)
            {
                double l = Math.Sqrt(Math.Pow(a.U1 - a.U0, 2) + Math.Pow(a.V1 - a.V0, 2)); if (l < 60) continue;   // makas üstünden sürekli: tam boy
                Ekle(y.AsikK, "aşık (makas üstünde, sürekli)", l);
            }
            if (y.AsikEk > 0) Ekle(y.AsikK, "aşık eki bindirmesi (makas üstünde)", 150.0 * y.AsikEk);
            foreach (var a in y.TavanAsiklar)
            {
                double l = Math.Sqrt(Math.Pow(a.U1 - a.U0, 2) + Math.Pow(a.V1 - a.V0, 2)) - y.BasGen; if (l < 60) continue;
                Ekle(y.TavanK, "tavan aşığı (alt başlıklar arasında, uçları kulaklı)", l + 2 * 40); asikAdet++;   // iki uçta 40 mm kulak
            }
            foreach (var mk in y.Markizler)
            {
                foreach (var e in mk.Elemanlar)
                {
                    double l = Math.Sqrt(Math.Pow(e.S1 - e.S0, 2) + Math.Pow(e.D1 - e.D0, 2) + Math.Pow(e.Z1 - e.Z0, 2));
                    if (l > 30) Ekle(e.K, "markiz " + e.Ad.Split(' ')[0].ToLower() + (e.Ad.Split(' ').Length > 1 ? " " + e.Ad.Split(' ')[1].ToLower() : ""), l, e.Adet);
                }
            }
            foreach (var kv in top.OrderBy(q => q.Key)) p.Metraj.Add((kv.Key, kv.Value.Tanim, kv.Value.Boy, kv.Value.Kg));
            if (seritM > 0) p.Metraj.Add(($"Şerit {h.G.SeritGen:0}×{h.G.SeritT.ToString("0.0#", Inv)}", "çapraz şerit", seritM, seritKg));
            p.GalvanizM2 = top.Values.Sum(v => v.Yuzey) + seritM * 2 * h.G.SeritGen / 1000;
            _ = kosC;
            // bağlantı elemanları
            int nk = y.Ankrajlar.Count(a => !a.Cekme), nc = y.Ankrajlar.Count(a => a.Cekme);
            var sc = h.Tumu.FirstOrDefault(e => e.Anahtar == "CekmeAnkraj"); var sp = h.Tumu.FirstOrDefault(e => e.Anahtar == "Capraz");
            int nvH = (int)(sc?.D.GetValueOrDefault("nv", 8) ?? 8), nvS = (int)Math.Max(sp?.D.GetValueOrDefault("Xnv", 4) ?? 4, sp?.D.GetValueOrDefault("Ynv", 4) ?? 4);
            p.Baglanti.Add(("AN1", $"Ray ankrajı M{h.AnkrajK.D:0} ({h.G.AnkrajSinifi}) {(h.G.Kimyasal ? "kimyasal, dişli saplama L = " + AnkrajVidaDetayi.Boy(h.AnkrajK.D, h.AnkrajK.Hef, 3).ToString("0", Inv) + " mm" : "mekanik dübel")}, hef {h.AnkrajK.Hef:0} + somun + 50×50×3 pul", nk));
            p.Baglanti.Add(("AN2", $"Çekme ankrajı M{h.AnkrajC.D:0} ({h.G.AnkrajSinifi}) {(h.G.Kimyasal ? "kimyasal, dişli saplama L = " + AnkrajVidaDetayi.Boy(h.AnkrajC.D, h.AnkrajC.Hef, 10).ToString("0", Inv) + " mm" : "mekanik dübel")}, hef {h.AnkrajC.Hef:0} + somun + pul", nc));
            p.Baglanti.Add(("HD", "Çekme elemanı (hold-down köşebendi / hazır eleman, t ≥ 3 mm)", nc));
            if (!y.KafesCapraz) p.Baglanti.Add(("DL", $"Çapraz düğüm levhası 300×300×{Math.Max(h.G.SeritT, 1.5).ToString("0.0#", Inv)} mm", 4 * h.Gozler.Count));
            {
                // makas düğüm levhaları: 6'dan fazla vida gereken örgü uçlarında iki yüzde t = 1,5 mm (görünüşte çizilen boyutlar: ≈ 200 × (hb + 120) mm)
                int nLev = y.Makaslar.Sum(m => (m.Cift ? 2 : 1) * m.Cubuk.Where(cb => cb.Tur is CubukTuru.Dikme or CubukTuru.Capraz).Count(cb => h.OrguVida.GetValueOrDefault((m.Tip, cb.No), 0) > 12) * 2 * 2);
                if (nLev > 0)
                {
                    double lb = 200, lh = y.BasDer + 120, kgL = nLev * lb * lh * 1.5 * 7.85e-6;
                    p.Baglanti.Add(("DL", $"Makas düğüm levhası ≈ {lb:0}×{lh:0}×1,5 mm galvanizli (yüz başına 6.dan fazla vida gereken örgü uçlarında, iki yüzde; ≈ {kgL.ToString("0.0", Inv)} kg)", nLev));
                    p.Metraj.Add(("Levha t = 1,5", "makas düğüm levhası (iki yüzde)", 0, kgL));
                }
            }
            p.Baglanti.Add(("KB2", "Makas – üst ray köşebendi L 60×60×1,5 × 80 mm", 2 * y.Makaslar.Sum(m => (m.Tek ? 1 : 2) * (m.Cift ? 2 : 1))));
            int tekAdet = y.Makaslar.Count(m => m.Tek);
            if (tekAdet > 0) p.Baglanti.Add(("KB3", "Yarım / kırım makası askı köşebendi L 70×70×2, boy = uç dikmesi", tekAdet));
            int vidaDuvar = y.Paneller.Sum(pn => pn.Parcalar.Where(q => q.K != null && q.Tur != ParcaTuru.AltRay && q.Tur != ParcaTuru.UstRay).Sum(q => (q.Tur == ParcaTuru.Capraz ? 2 * h.CaprazVida(pn, q) : 4) * q.Adet));
            int vidaMakas = y.Makaslar.Sum(m => (m.Cift ? 2 : 1) * Enumerable.Range(0, m.Cubuk.Count).Where(e => m.Cubuk[e].Tur is CubukTuru.Dikme or CubukTuru.Capraz).Sum(e => 2 * (h.MakasCozumleri.ContainsKey(m.Tip) ? h.VidaAdedi(m.Tip, e) : 4)));
            int vidaAsik = 2 * y.AsikKesisim + 4 * asikAdet, vidaDiger = nc * nvH + y.Makaslar.Count * 16 + tekAdet * 12;
            p.Baglanti.Add(("V1", $"Matkap uçlu vida {h.G.Vida} (duvar ≈ {vidaDuvar}, makas ≈ {vidaMakas}, aşık ≈ {vidaAsik}, ankraj / mesnet / askı ≈ {vidaDiger}) — yaklaşık", (int)(Math.Ceiling((vidaDuvar + vidaMakas + vidaAsik + vidaDiger) * 1.1 / 100.0) * 100)));
            // bağlantı çizelgesi
            var cy = h.MakasCozumleri.Where(q => q.Value.M.Tek).Select(q => q.Value).ToList();
            double rEn = cy.Count > 0 ? cy.Max(q => 1.2 * q.RSon["G"] + 1.6 * q.RSon["S"]) : 0, pv = Dayanim.VidaKesme(y.MOrgu.T, y.MBaslik.T, vd.D, y.Sac.Fu, y.Sac.Fu) / 1000;
            int nvAski = Math.Max(4, (int)Math.Ceiling(rEn / pv));
            var bc = p.BaglantiCizelgesi;
            bc.Add(("Dikme – alt / üst ray", "V1", "her başlıkta 1 vida (uç başına 2)"));
            bc.Add(("Yatay kuşak – dikme", "V1", "her dikmede 2 vida"));
            bc.Add(("Kenar dikmesi – yastık dikmesi; çift dikme", "V1", "300 mm'de bir çift vida"));
            bc.Add(("Lento – kenar / yastık dikmesi", "L 50×50×1,5 köşebent + V1", "her kola 4 vida"));
            bc.Add(("Kısa dikme – lento / denizlik rayı", "V1", "her başlıkta 1 vida"));
            if (y.KafesCapraz) { bc.Add(("Kafes çapraz örgüsü – uç dikmesi", "V1", $"her uçta {h.Gozler.Select(g => g.Nv).DefaultIfEmpty(2).Min()}–{h.Gozler.Select(g => g.Nv).DefaultIfEmpty(2).Max()} vida (göze göre, duvar görünüşleri)")); bc.Add(("Kafes çapraz düğüm yatayı – uç dikmesi", "V1", "her uçta 2 vida")); }
            else bc.Add(("Çapraz şerit – düğüm levhası; levha – ray / dikme", "V1", $"{nvS} + {nvS} vida; şerit boyunca her dikmeye 1 vida"));
            bc.Add(("Çekme elemanı (hold-down) – uç dikmesi", "V1", $"{Math.Max(nvH, 6)} vida"));
            bc.Add(("Panel – panel (uç dikmeleri)", "V1", "300 mm'de bir vida; üst ray 300 mm bindirme + 4 vida"));
            bc.Add(("Makas örgü çubuğu – başlık", "V1", "makas tablosundaki adet (en az 4)"));
            bc.Add(("Çift makas (iki makas yan yana)", "V1", "başlıklarda 300 mm'de bir çift vida"));
            bc.Add(("Makas – duvar üst rayı", "2 × L 60×60×1,5 köşebent + V1", "her kola 4 vida"));
            if (tekAdet > 0) bc.Add(("Yarım / kırım makası – taşıyan makas", "L 70×70×2 askı köşebendi + V1", $"her kola en az {nvAski} vida"));
            bc.Add(("Aşık – makas üst başlığı (aşık makas üstünden sürekli)", "V1 altıgen başlı", $"her makas kesişiminde 2 vida (≈ {y.AsikKesisim} kesişim); köşebent yok"));
            if (asikAdet > 0) bc.Add(("Tavan aşığı – makas alt başlığı", "uçta profilden kıvrılmış kulak + V1", "her uçta 2 vida; köşebent yok"));
            bc.Add(("Tavan çıtası – alt başlık; kaplama – profil", "V2 (yassı başlı)", "her kesişimde 1 vida; kaplamada kenarda 200, ortada 300 mm"));
        }

        // ------------------------------------------------------------------ tablolar
        private static Cizim Tablolar(PrefabrikHesap h, PrefabrikPafta p)
        {
            var c = new Cizim(); var g = h.G; var y = h.Y;
            double w = SutunGen + 450, yy = 0, sh = 26;
            void Bas(string t) { c.Dikdortgen(Katmanlar.Tablo, 0, yy - sh - 6, w, yy); c.Yazi(Katmanlar.TabloBaslik1, w / 2, yy - (sh + 6) / 2, 15, t, 0, 1, true); yy -= sh + 6; }
            void Satir(double[] oran, params string[] hucre)
            {
                c.Dikdortgen(Katmanlar.Tablo, 0, yy - sh, w, yy); double x = 0;
                for (int i = 0; i < hucre.Length; i++) { if (i > 0) c.Cizgi(Katmanlar.Tablo, x, yy - sh, x, yy); c.Yazi(Katmanlar.TabloYazi, x + 6, yy - sh / 2, 10, hucre[i], 0, 0, true); x += w * oran[i]; }
                yy -= sh;
            }
            void Tek(string m) { foreach (var s in Sar(m, 168)) { c.Dikdortgen(Katmanlar.Tablo, 0, yy - sh, w, yy); c.Yazi(Katmanlar.TabloYazi, 6, yy - sh / 2, 9, s, 0, 0, true); yy -= sh; } }
            var iki = new[] { 0.24, 0.76 };
            Bas("YAPI BİLGİLERİ");
            Satir(iki, "Yapı", $"Tek katlı hafif çelik yapı; çelik dış ölçüsü {Mm(y.Cx1 - y.Cx0)} × {Mm(y.Cy1 - y.Cy0)} mm, duvar yüksekliği {Mm(y.H)} mm, {y.Paneller.Count} duvar paneli");
            Satir(iki, "Duvarlar", $"dış {y.DisDikme.Gorunen}, iç {y.IcDikme.Gorunen}, dikme aralığı {y.Mod:0} mm; raylar U (dikme gövdesi + 2t); {h.KusakSira} sıra yatay kuşak");
            Satir(iki, "Çatı", $"{g.CatiTipi}, eğim %{y.Egim * 100:0.#}, saçak {Mm(y.Sacak)} mm; {y.Makaslar.Count} makas ({string.Join(", ", y.MakasTipleri.Select(m => $"{m.Tip} × {y.MakasAdet(m.Tip)}"))}); aşık {y.AsikK.Gorunen}");
            Satir(iki, "Malzeme", $"Galvanizli yapısal sac {y.Sac.Ad} (TS EN 10346; Fy {y.Sac.Fy:0} / Fu {y.Sac.Fu:0} MPa); vidalar matkap uçlu {g.Vida}; temel betonu C{y.Fck:0}");
            Satir(iki, "Kaplamalar", $"çatı: {g.CatiKaplama}; tavan: {g.Tavan}");
            Satir(iki, "", $"dış duvar: {g.DisKaplama}; iç duvar: {g.IcKaplama}");
            Satir(iki, "Yükler", $"çatı sabit {N(h.GCati)} kN/m² + tavan {N(h.GTavan)}; kar {N(h.Kar)} kN/m² (TS 498, {g.KarBolgesiNo}. bölge, rakım {g.Rakim:0} m: {N(h.Sk0)} × {N(h.KarArtis)}{(g.BuzYuku > 0 ? $", buz {N(g.BuzYuku)}" : "")}); rüzgâr qp {N(h.Qp, 3)} kN/m² (vb,0 {g.RuzgarHizi:0} m/s, arazi {g.Arazi})");
            Satir(iki, "Deprem", $"TBDY 2018: SDS {N(h.Sds, 3)}, SD1 {N(h.Sd1, 3)}, I = {N(g.Ie)}, R = {N(g.R)}, D = {N(g.D)}; W = {N(h.Wdeprem, 1)} kN; Tx / Ty = {N(h.Tx, 3)} / {N(h.Ty, 3)} s; Vtx / Vty = {N(h.VtX, 1)} / {N(h.VtY, 1)} kN" + (h.Tem?.ZeminSinifi != null ? $"; zemin {h.Tem.ZeminSinifi}" : ""));
            Satir(iki, "Yatay yük sistemi", (y.KafesCapraz ? "Kafes çaprazlı gözler (900–1800 mm, zigzag C örgü + yatay elemanlar)" : $"X şerit çaprazlı gözler ({g.SeritGen:0}×{g.SeritT.ToString("0.0#", Inv)} mm şerit)") + $": {h.Gozler.Count} göz (x {h.Gozler.Count(q => q.Yatay)}, y {h.Gozler.Count(q => !q.Yatay)}); göz uçlarında çift dikme + çekme ankrajı");
            yy -= 12;
            Bas("NOTLAR");
            foreach (var n in new[]
            {
                "Tasarım: Hafif Çelik Binaların Tasarım, Hesap ve Yapım Esaslarına Dair Yönetmelik (taslak) esasları, AISI S100-16 (YDKT), TS 498, TS EN 1991-1-4, TBDY 2018.",
                "Bütün profiller en az Z275 galvanizli sacdan rulo şekillendirme ile üretilir; kesim ve delme sonrası açıkta kalan kenarlar çinko boyayla rötuşlanır. Profil başlık ve dudakları kesilmez.",
                "Dikmeler alt ve üst raya her başlıktan birer vidayla, kuşaklar her dikmeye iki vidayla bağlanır. Makaslar dikme hizasına oturur; çift makas altında ve çapraz gözü uçlarında dikme çifttir.",
                "Boşluk kenarında kenar dikmesi + yastık dikmesi birbirine 300 mm'de bir çift vidayla bağlanır; lento yastık dikmelerine oturur ve kenar dikmesine köşebentle vidalanır.",
                y.KafesCapraz ? "Kafes çapraz gözlerinde örgü çubukları uç dikmelerinin gövdesine vidalanır; göz içinde tesisat deliği açılmaz, örgü çubuğu kesilmez." : "Çapraz şeritler gergin monte edilir (gergi aparatı ya da ön gerilmeli sabitleme); şerit boyunca her dikmeye bir vida atılır. Çapraz gözü içinde tesisat deliği açılmaz.",
                "Aşıklar makasların arasına, üst başlık hizasında yerleştirilir ve uçlarından köşebentle bağlanır; çatı kaplaması aşık ve makas üst başlıklarına vidalanır.",
                "Alt ray altına su yalıtım şeridi (bitümlü / EPDM) serilir. Ray ankrajları ray uçlarından ve kapı boşluklarından 150 mm içeride başlar.",
                "Panel adları montaj planındaki adlardır; paneller atölyede kurulup sahaya taşınır, panel birleşimlerinde uç dikmeleri 300 mm'de bir vidayla birbirine bağlanır, üst raylar bindirmeli devam ettirilir.",
                "Tesisat delikleri dikme gövdesi ortasında, yüksekliğin %40'ını ve 150 mm'yi aşmayacak şekilde, uçlardan en az 300 mm uzakta açılır.",
                "İmalattan önce temel hatılı ölçüleri ve köşegenleri yerinde kontrol edilir.",
            }) Tek(n);
            foreach (var n in y.Notlar.Concat(h.Uyarilar).Concat(h.Mim.Uyarilar).Concat(h.Tem?.Uyarilar ?? new())) Tek("• " + n);
            yy -= 12;
            Bas("BAĞLANTI ÇİZELGESİ (V1 / V2 / P1: vida ve perçin tip detayına bakınız)");
            var bc = new[] { 0.40, 0.25, 0.35 };
            Satir(bc, "Birleşim", "Bağlantı elemanı", "Adet / aralık");
            foreach (var b in p.BaglantiCizelgesi) Satir(bc, b.Birlesim, b.Eleman, b.Adet);
            yy -= 12;
            Bas("PROFİL METRAJI");
            var dort = new[] { 0.22, 0.48, 0.15, 0.15 };
            Satir(dort, "Profil", "Kullanım", "Toplam boy (m)", "Ağırlık (kg)");
            foreach (var m in p.Metraj) Satir(dort, m.Profil, m.Tanim, m.Boy.ToString("0.0", Tr), m.Kg.ToString("0.0", Tr));
            Satir(dort, "TOPLAM", "(fire hariç)", "", p.CelikKg.ToString("0.0", Tr));
            Satir(dort, "Galvanizli yüzey", "iki yüz toplamı (boya / rötuş metrajı için)", "", p.GalvanizM2.ToString("0.0", Tr) + " m²");
            yy -= 12;
            Bas("BAĞLANTI ELEMANLARI");
            var uc = new[] { 0.08, 0.80, 0.12 };
            Satir(uc, "Poz", "Tanım", "Adet");
            foreach (var b in p.Baglanti) Satir(uc, b.Poz, b.Tanim, b.Adet.ToString());
            yy -= 12;
            Bas("PANEL LİSTESİ");
            var pl = new[] { 0.10, 0.12, 0.12, 0.16, 0.10, 0.12, 0.12, 0.16 };
            Satir(pl, "Panel", "Boy (mm)", "Ağırlık (kg)", "", "Panel", "Boy (mm)", "Ağırlık (kg)", "");
            for (int i = 0; i < p.PanelListe.Count; i += 2)
            {
                var a = p.PanelListe[i]; var b = i + 1 < p.PanelListe.Count ? p.PanelListe[i + 1] : default;
                Satir(pl, a.Ad, Mm(a.L), a.Kg.ToString("0", Tr), "", b.Ad ?? "", b.Ad != null ? Mm(b.L) : "", b.Ad != null ? b.Kg.ToString("0", Tr) : "", "");
            }
            yy -= 12;
            Bas("MAKAS LİSTESİ");
            var ml = new[] { 0.22, 0.14, 0.22, 0.20, 0.22 };
            Satir(ml, "Makas", "Adet", "Açıklık (mm)", "Ağırlık (kg)", "Toplam (kg)");
            var mlist = y.MakasListe();
            foreach (var q in mlist) Satir(ml, q.Tip, q.Adet.ToString(), Mm(q.Span), q.Kg.ToString("0", Tr), q.Toplam.ToString("0", Tr));
            Satir(ml, "TOPLAM", mlist.Sum(q => q.Adet).ToString(), "", "", mlist.Sum(q => q.Toplam).ToString("0", Tr));
            return c;
        }
    }
}
