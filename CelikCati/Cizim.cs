namespace CelikCati
{
    /// <summary>Katman tanımı: DWG renk numarası (ACI), PDF rengi (RGB), çizgi kalınlığı (mm ×100).</summary>
    public sealed record Katman(string Ad, short Aci, int R, int Gr, int B, short Kalinlik, bool Kesik = false, bool Sablon = false);

    /// <summary>
    /// BEYKENT katman tablosu (Ortak/BeykentStil/BeykentStilAyar.cs ile aynı ad/renk/kalınlık); antet ve tablo katmanları örnek paftadan.
    /// Aci: DWG rengi; R,Gr,B: beyaz zeminli PDF / önizleme rengi; Kalinlik: mm × 100.
    /// </summary>
    public static class Katmanlar
    {
        public static readonly Katman Mimari = new("MIMARI ALTLIK (BEYKENT)", 8, 175, 180, 188, 13);
        public static readonly Katman Kolon = new("KOLON (BEYKENT)", 3, 20, 140, 60, 40);
        public static readonly Katman KolonIsmi = new("KOLON ISMI (BEYKENT)", 91, 60, 150, 110, 20);
        public static readonly Katman Mertek = new("KIRIS (BEYKENT)", 2, 190, 130, 0, 30);
        public static readonly Katman MertekIsmi = new("KIRIS ISMI (BEYKENT)", 40, 200, 120, 40, 20);
        public static readonly Katman Asik = new("ASIK (BEYKENT)", 4, 0, 140, 170, 25);
        public static readonly Katman Levha = new("CELIK LEVHA (BEYKENT)", 30, 214, 120, 20, 25);
        public static readonly Katman Ankraj = new("ANKRAJ (BEYKENT)", 1, 200, 40, 40, 25);
        public static readonly Katman Beton = new("DOSEME SINIRI (BEYKENT)", 71, 70, 130, 70, 30);
        public static readonly Katman Tarama = new("TARAMA (BEYKENT)", 8, 185, 185, 185, 15);
        // KATMANYUKLE (Ortak BeykentStil) ile aynı adlar / renkler
        public static readonly Katman Parapet = new("PARAPET (BEYKENT)", 5, 40, 70, 200, 25);
        public static readonly Katman Oluk = new("OLUK (BEYKENT)", 4, 0, 150, 190, 20);
        public static readonly Katman Kaplama = new("CATI KAPLAMA (BEYKENT)", 8, 120, 120, 120, 25);
        public static readonly Katman Aks = new("AKS CIZGISI (BEYKENT)", 252, 150, 150, 150, 20, true);   // DASHED (Plan ID ile aynı)
        public static readonly Katman AksBalon = new("AKS BALONU (BEYKENT)", 7, 30, 30, 30, 30);
        public static readonly Katman AksYazi = new("AKS YAZISI (BEYKENT)", 3, 20, 130, 50, 20);
        public static readonly Katman AksOlcu = new("AKS OLCU (BEYKENT)", 6, 170, 40, 170, 18);
        public static readonly Katman Olcu = new("OLCU (BEYKENT)", 14, 160, 40, 40, 20);
        public static readonly Katman Yazi = new("YAZI (BEYKENT)", 4, 0, 120, 160, 20);
        public static readonly Katman Baslik = new("KESIT ISMI (BEYKENT)", 6, 150, 30, 150, 20);
        public static readonly Katman Kesit = new("KESIT (BEYKENT)", 151, 40, 70, 170, 60);
        public static readonly Katman Capraz = new("CAPRAZ (BEYKENT)", 1, 200, 40, 40, 30);
        /// <summary>Kesit çizgisi: KESIT katmanında, öğe çizgi tipi DASHED (Plan ID gibi).</summary>
        public static readonly Katman KesitKesik = new("KESIT (BEYKENT)", 151, 40, 70, 170, 60, true);
        public static readonly Katman Kot = new("KOT YAZI (BEYKENT)", 7, 30, 30, 30, 20);
        public static readonly Katman KotCizgi = new("KOT CIZGISI (BEYKENT)", 7, 30, 30, 30, 20);
        public static readonly Katman EtiketCizgi = new("ETIKET CIZGISI (BEYKENT)", 64, 90, 150, 60, 15);
        public static readonly Katman IcAntet = new("IC ANTET (BEYKENT)", 151, 120, 130, 200, 30);
        public static readonly Katman IcOlcek = new("IC OLCEK (BEYKENT)", 8, 120, 120, 120, 15);
        public static readonly Katman Kaynak = new("CIZGI (BEYKENT)", 1, 200, 40, 40, 20);
        public static readonly Katman Gizli = new("IZDUSUM (BEYKENT)", 253, 160, 160, 160, 20, true);
        // antet tabloları (yönetmelikler, malzeme, metraj): Plan ID paftasındaki ANTET katmanları
        public static readonly Katman Tablo = new("ANTET CIZGI (BEYKENT)", 163, 120, 130, 200, 20);
        public static readonly Katman TabloYazi = new("ANTET YAZI (BEYKENT)", 253, 65, 65, 65, 20);
        public static readonly Katman TabloBaslik = new("ANTET BASLIK 2 (BEYKENT)", 1, 190, 40, 40, 20);
        public static readonly Katman TabloBaslik1 = new("ANTET BASLIK 1 (BEYKENT)", 1, 190, 40, 40, 20);
        public static readonly Katman Pafta = new("SheetViewOut", 231, 150, 100, 120, 50);
        public static readonly Katman PaftaIc = new("SHEETSUMMARY-50", 152, 90, 110, 160, 35);
        public static readonly Katman PaftaAlan = new("SheetView", 40, 190, 120, 40, 25);
        public static readonly Katman Antet10 = new("SHEETSUMMARY-10", 8, 80, 80, 80, 18);
        public static readonly Katman Antet30 = new("SHEETSUMMARY-30", 82, 90, 150, 90, 18);
        public static readonly Katman Antet35 = new("SHEETSUMMARY-35", 9, 120, 120, 120, 18);
        public static readonly Katman AntetBaslik = new("TEXT-175", 12, 180, 50, 50, 25);
        public static readonly Katman LogoMavi = new("LOGO MAVI (BEYKENT)", 150, 39, 118, 187, 20);
        public static readonly Katman LogoYesil = new("LOGO YESIL (BEYKENT)", 82, 88, 186, 72, 20);
        public static readonly Katman[] Hepsi =
        {
            Mimari, Kolon, KolonIsmi, Mertek, MertekIsmi, Asik, Levha, Ankraj, Beton, Tarama, Parapet, Oluk, Kaplama, Aks, AksBalon, AksYazi, AksOlcu, Olcu, Yazi, Baslik, Kot, KotCizgi, EtiketCizgi, IcAntet, IcOlcek, TabloBaslik1, Kesit, Capraz,
            Kaynak, Gizli, Tablo, TabloYazi, TabloBaslik, Pafta, PaftaIc, PaftaAlan, Antet10, Antet30, Antet35, AntetBaslik, LogoMavi, LogoYesil,
        };
    }

    public abstract record Oge(Katman K);
    /// <summary>Antet şablonunun yeri (DWG'de şablon öğeleri birebir kopyalanır): sütunun sol alt köşesi ve yazı değişiklikleri.</summary>
    public sealed record OSablon(Katman K, double Dx, double Dy, Dictionary<string, string> Degis) : Oge(K);
    public sealed record OCizgi(Katman K, double X1, double Y1, double X2, double Y2) : Oge(K);
    public sealed record OCoklu(Katman K, (double X, double Y)[] N, bool Kapali, bool Dolu = false) : Oge(K);
    public sealed record ODaire(Katman K, double X, double Y, double R) : Oge(K);
    /// <summary>Hiza: 0 sol, 1 orta, 2 sağ (yatay); dikeyde metin tabanı (Orta=false) ya da orta.</summary>
    public sealed record OYazi(Katman K, double X, double Y, double H, string Metin, double Aci = 0, int Hiza = 0, bool Orta = false) : Oge(K);

    /// <summary>
    /// Ölçü (DWG'de gerçek DimensionLinear, Plan ID ölçü stilleriyle). P1, P2 ölçülen noktalar; (LX, LY) ölçü çizgisi üzerinde bir nokta;
    /// Aci ölçü doğrultusu (derece). Metin null → ölçülen değer (Lfac ile); H önizlemede yazı yüksekliği (stilin DIMTXT değeri).
    /// </summary>
    public sealed record OOlcu(Katman K, double X1, double Y1, double X2, double Y2, double LX, double LY, double Aci, string Stil, string Metin, double H, double Lfac = 1, double? EkYon = null) : Oge(K)
    {
        public const double Tik = 3, Exo = 3, Exe = 6, Bosluk = 2;
        /// <summary>Ölçülen değerin yazısı (Plan ID: 0,5 yuvarlama, en çok 1 ondalık).</summary>
        public string Yazi()
        {
            if (Metin != null) return Metin;
            double a = Aci * Math.PI / 180, l = Math.Abs((X2 - X1) * Math.Cos(a) + (Y2 - Y1) * Math.Sin(a)) * Lfac;
            return (Lfac >= 10 ? Math.Round(l) : Math.Round(l * 2) / 2).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
        }
        /// <summary>
        /// AutoCAD / Plan ID ölçü bloğunun geometrisi (önizleme, PDF ve DWG bloğu aynı): uzatma çizgileri (DIMEXO 3 → DIMEXE 6),
        /// ölçü çizgisi, 45° tikler (DIMTSZ 3), yazı ölçü çizgisine paralel, ortası çizgiden DIMGAP + yazı/2 yukarıda (düşeyde solda).
        /// Ölçülen noktalar ölçü çizgisi üzerindeyse (aks ölçüsü) uzatma çizgisi EkYon doğrultusunda kısa çıkıntıdır.
        /// </summary>
        public (List<(double, double, double, double)> Cizgiler, double TX, double TY, double TAci, (double X, double Y)[] Uclar) Parcalar()
        {
            double a = Aci * Math.PI / 180, ux = Math.Cos(a), uy = Math.Sin(a);
            (double, double) Izdus(double px, double py) { double t = (px - LX) * ux + (py - LY) * uy; return (LX + ux * t, LY + uy * t); }
            var (ax, ay) = Izdus(X1, Y1); var (bx, by) = Izdus(X2, Y2);
            var c = new List<(double, double, double, double)>();
            foreach (var (px, py, qx, qy) in new[] { (X1, Y1, ax, ay), (X2, Y2, bx, by) })
            {
                double dx = qx - px, dy = qy - py, l = Math.Sqrt(dx * dx + dy * dy);
                if (l > 1e-6) { double ex = dx / l, ey = dy / l; if (l > Exo) c.Add((px + ex * Exo, py + ey * Exo, qx + ex * Exe, qy + ey * Exe)); }
                else if (EkYon != null)
                {
                    double ey0 = EkYon.Value * Math.PI / 180, ex = Math.Cos(ey0), ey = Math.Sin(ey0);
                    c.Add((qx + ex * Exo, qy + ey * Exo, qx + ex * Exe, qy + ey * Exe));
                }
            }
            c.Add((ax, ay, bx, by));
            // tik: ölçü doğrultusu +45°, her eksende ±DIMTSZ
            double tx = (ux - uy) * Tik, ty = (uy + ux) * Tik;
            foreach (var (px, py) in new[] { (ax, ay), (bx, by) }) c.Add((px + tx, py + ty, px - tx, py - ty));
            double ta = Aci; while (ta > 90.001) ta -= 180; while (ta <= -90.001) ta += 180;
            double tr = ta * Math.PI / 180, o = Bosluk + H / 2;
            return (c, (ax + bx) / 2 - Math.Sin(tr) * o, (ay + by) / 2 + Math.Cos(tr) * o, ta, new[] { (ax, ay), (bx, by) });
        }
    }

    /// <summary>Birim: cm (1:50 paftada 1 cm = 0,2 mm). Detaylar ölçek katsayısıyla büyütülerek aynı birimde çizilir.</summary>
    public sealed class Cizim
    {
        public List<Oge> Ogeler { get; } = new();
        public double Ox, Oy, S = 1;   // aktif dönüşüm: dünya = O + S·yerel

        private (double, double) T(double x, double y) => (Ox + S * x, Oy + S * y);

        public void Cizgi(Katman k, double x1, double y1, double x2, double y2)
        {
            var (a, b) = T(x1, y1); var (c, d) = T(x2, y2);
            Ogeler.Add(new OCizgi(k, a, b, c, d));
        }

        public void Coklu(Katman k, bool kapali, params (double X, double Y)[] n) => Ogeler.Add(new OCoklu(k, n.Select(p => T(p.X, p.Y)).ToArray(), kapali));
        public void Dolu(Katman k, params (double X, double Y)[] n) => Ogeler.Add(new OCoklu(k, n.Select(p => T(p.X, p.Y)).ToArray(), true, true));
        public void Dikdortgen(Katman k, double x1, double y1, double x2, double y2) => Coklu(k, true, (x1, y1), (x2, y1), (x2, y2), (x1, y2));

        public void Daire(Katman k, double x, double y, double r)
        {
            var (a, b) = T(x, y);
            Ogeler.Add(new ODaire(k, a, b, r * S));
        }

        /// <summary>Yazı yüksekliği dünya biriminde verilir (ölçekten bağımsız okunaklılık).</summary>
        public void Yazi(Katman k, double x, double y, double h, string m, double aci = 0, int hiza = 0, bool orta = false)
        {
            var (a, b) = T(x, y);
            Ogeler.Add(new OYazi(k, a, b, h, m, aci, hiza, orta));
        }

        public void Kesikli(Katman k, double x1, double y1, double x2, double y2, double parca = 12, double bosluk = 6)
        {
            if (k.Kesik) { Cizgi(k, x1, y1, x2, y2); return; }   // katman çizgi tipi DASHED: tek çizgi (AutoCAD'de düzenlenebilir)
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-9) return;
            double ux = (x2 - x1) / l, uy = (y2 - y1) / l, p = parca / S, b = bosluk / S;
            for (double t = 0; t < l; t += p + b)
            {
                double e = Math.Min(t + p, l);
                Cizgi(k, x1 + ux * t, y1 + uy * t, x1 + ux * e, y1 + uy * e);
            }
        }

        /// <summary>Aks çizgisi: tek çizgi, kesikli görünüm katmanın DASHED çizgi tipinden (Plan ID ile aynı).</summary>
        public void EksenCizgisi(Katman k, double x1, double y1, double x2, double y2) => Cizgi(k, x1, y1, x2, y2);

        // çelik çatıya özel adlar: Plan ID / Yardımcı paftalarıyla aynı çizime alınınca aynı adlı (farklı DIMLFAC) stillerle karışmasın
        public const string OlcuPlan = "CELIK CATI OLCU PLAN 50 (BEYKENT)", OlcuAks = "CELIK CATI OLCU AKS 50 (BEYKENT)", OlcuDetay = "CELIK CATI OLCU DETAY 50-10 (BEYKENT)";

        /// <summary>Gerçek ölçü nesnesi: p1–p2 arası, ölçü çizgisi (lx, ly) noktasından geçer; aci verilmezse noktalar doğrultusunda (hizalı).</summary>
        public void OlcuNesnesi(Katman k, string stil, double x1, double y1, double x2, double y2, double lx, double ly, double? aci = null, string metin = null, double h = 10, double lfac = 1, double? ekYon = null)
        {
            var (a, b) = T(x1, y1); var (c2, d) = T(x2, y2); var (e, f) = T(lx, ly);
            double ac = aci ?? Math.Atan2(d - b, c2 - a) * 180 / Math.PI;
            Ogeler.Add(new OOlcu(k, a, b, c2, d, e, f, ac, stil, metin, h, lfac, ekYon));
        }

        /// <summary>Ölçü: iki nokta, ölçü çizgisinin yerel uzaklığı (d, nokta doğrusuna dik), metin. Eğik çizgi uçları.</summary>
        public void Olcu(double x1, double y1, double x2, double y2, double d, string metin, double h = 12)
        {
            double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1));
            if (l < 1e-9) return;
            double ux = (x2 - x1) / l, uy = (y2 - y1) / l, nx = -uy, ny = ux;
            double ax = x1 + nx * d, ay = y1 + ny * d;
            // Plan ID ile aynı: gerçek ölçü nesnesi (1:50 görünüşte OLCU PLAN 50, büyütülmüş detayda OLCU DETAY); yazı aynen korunur
            if (S > 20) OlcuNesnesi(Katmanlar.Olcu, OlcuPlan, x1, y1, x2, y2, ax, ay, null, null, 10, 10);   // 1:50: ölçülen değer, mm
            else OlcuNesnesi(Katmanlar.Olcu, OlcuDetay, x1, y1, x2, y2, ax, ay, null, metin, 10);
        }

        /// <summary>Etiket oku: noktadan yazıya kırık çizgi.</summary>
        public void Etiket(double x, double y, double tx, double ty, string metin, double h = 12)
        {
            // kırık çizgi yazının başında kısa yatay uçla biter; yazı bu ucun hizasında (altında uzun çizgi yok)
            Cizgi(Katmanlar.EtiketCizgi, x, y, tx, ty);
            bool sag = tx >= x; double kol = 5 / S;
            Cizgi(Katmanlar.EtiketCizgi, tx, ty, tx + (sag ? kol : -kol), ty);
            Yazi(Katmanlar.Yazi, tx + (sag ? kol + 1.5 / S : -kol - 1.5 / S), ty, h, metin, 0, sag ? 0 : 2, true);
            Daire(Katmanlar.EtiketCizgi, x, y, 1.6 / S);
        }

        /// <summary>Poz balonu (yuvarlak uçlu kutu içinde poz) + açıklama; okla noktaya bağlanır (StaSteel/Tekla düzeni).</summary>
        public void Poz(double x, double y, double tx, double ty, string poz, string aciklama = null, double h = 12)
        {
            var (ax, ay) = T(tx, ty);
            double w = poz.Length * h * 0.62 + h * 0.8, r = h * 0.75;
            bool sag = tx >= x;
            double kx = sag ? ax : ax - w;           // kutu sol kenarı (dünya)
            Cizgi(Katmanlar.EtiketCizgi, x, y, tx, ty);
            var n = new List<(double, double)>();
            for (int i = 0; i <= 8; i++) { double t = Math.PI / 2 + Math.PI * i / 8; n.Add((kx + r + r * Math.Cos(t), ay + r * Math.Sin(t))); }
            for (int i = 0; i <= 8; i++) { double t = -Math.PI / 2 + Math.PI * i / 8; n.Add((kx + w - r + r * Math.Cos(t), ay + r * Math.Sin(t))); }
            Ogeler.Add(new OCoklu(Katmanlar.Yazi, n.ToArray(), true));
            Ogeler.Add(new OYazi(Katmanlar.Yazi, kx + w / 2, ay, h, poz, 0, 1, true));
            if (!string.IsNullOrEmpty(aciklama))
                Ogeler.Add(new OYazi(Katmanlar.Yazi, sag ? kx + w + h * 0.4 : kx - h * 0.4, ay, h, aciklama, 0, sag ? 0 : 2, true));
            Daire(Katmanlar.EtiketCizgi, x, y, 1.2 / S);
        }

        /// <summary>Görünüş başlığı: altı çizili başlık + ölçek.</summary>
        public void Baslik(double x, double y, string metin, string olcek, double h = 20, Katman k = null)
        {
            // Plan ID görünüş başlığı: "A-A KESİTİ (1:50)", ortalı, 20 boy, altı çizilmez
            string m = string.IsNullOrEmpty(olcek) ? metin : $"{metin} ({olcek})";
            Yazi(k ?? Katmanlar.Yazi, x, y, h, m, 0, 1);
        }

        /// <summary>Tüm öğeleri orijine göre <paramref name="f"/> katsayısıyla ölçekler (yazı yükseklikleri dahil).</summary>
        public void Olcekle(double f)
        {
            for (int i = 0; i < Ogeler.Count; i++)
                Ogeler[i] = Ogeler[i] switch
                {
                    OCizgi l => l with { X1 = l.X1 * f, Y1 = l.Y1 * f, X2 = l.X2 * f, Y2 = l.Y2 * f },
                    OCoklu p => p with { N = p.N.Select(n => (n.X * f, n.Y * f)).ToArray() },
                    ODaire d => d with { X = d.X * f, Y = d.Y * f, R = d.R * f },
                    OYazi y => y with { X = y.X * f, Y = y.Y * f, H = y.H * f },
                    OOlcu m => m with { X1 = m.X1 * f, Y1 = m.Y1 * f, X2 = m.X2 * f, Y2 = m.Y2 * f, LX = m.LX * f, LY = m.LY * f, Lfac = m.Lfac / f },
                    var o => o,
                };
        }

        public void Ekle(Cizim c, double dx, double dy)
        {
            foreach (var o in c.Ogeler)
                Ogeler.Add(o switch
                {
                    OCizgi l => l with { X1 = l.X1 + dx, Y1 = l.Y1 + dy, X2 = l.X2 + dx, Y2 = l.Y2 + dy },
                    OCoklu p => p with { N = p.N.Select(n => (n.X + dx, n.Y + dy)).ToArray() },
                    ODaire d => d with { X = d.X + dx, Y = d.Y + dy },
                    OYazi y => y with { X = y.X + dx, Y = y.Y + dy },
                    OSablon sb => sb with { Dx = sb.Dx + dx, Dy = sb.Dy + dy },
                    OOlcu m => m with { X1 = m.X1 + dx, Y1 = m.Y1 + dy, X2 = m.X2 + dx, Y2 = m.Y2 + dy, LX = m.LX + dx, LY = m.LY + dy },
                    _ => o,
                });
        }

        public (double X0, double Y0, double X1, double Y1) Sinir()
        {
            double x0 = double.MaxValue, y0 = double.MaxValue, x1 = double.MinValue, y1 = double.MinValue;
            void P(double x, double y) { x0 = Math.Min(x0, x); y0 = Math.Min(y0, y); x1 = Math.Max(x1, x); y1 = Math.Max(y1, y); }
            foreach (var o in Ogeler)
                switch (o)
                {
                    case OCizgi l: P(l.X1, l.Y1); P(l.X2, l.Y2); break;
                    case OCoklu p: foreach (var n in p.N) P(n.X, n.Y); break;
                    case ODaire d: P(d.X - d.R, d.Y - d.R); P(d.X + d.R, d.Y + d.R); break;
                    case OOlcu m: { var pr = m.Parcalar(); foreach (var (a1, b1, a2, b2) in pr.Cizgiler) { P(a1, b1); P(a2, b2); } P(pr.TX, pr.TY); } break;
                    case OYazi y:
                        double w = y.Metin.Length * y.H * 0.6, ar = y.Aci * Math.PI / 180;
                        double sx = y.Hiza == 1 ? -w / 2 : y.Hiza == 2 ? -w : 0;
                        foreach (var (u, v) in new[] { (sx, 0.0), (sx + w, 0.0), (sx, y.H), (sx + w, y.H) })
                            P(y.X + u * Math.Cos(ar) - v * Math.Sin(ar), y.Y + u * Math.Sin(ar) + v * Math.Cos(ar));
                        break;
                }
            return x0 > x1 ? (0, 0, 0, 0) : (x0, y0, x1, y1);
        }
    }
}
