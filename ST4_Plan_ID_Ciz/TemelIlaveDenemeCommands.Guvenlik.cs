using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using Autodesk.AutoCAD.EditorInput;
using NetTopologySuite;
using NetTopologySuite.Geometries;

namespace ST4PlanIdCiz
{
    /// <summary>
    /// Radye ilave güvenlik kontrolü (kullanıcı talimatı 30.11.2026: "bina temeli ile ayakta duruyor").
    /// Temel içindeki her GPR düğümünün ilave ihtiyacı (As − genel), aynı doğrultudaki son çizilen zarf kutusunun
    /// yazısındaki donatı alanıyla karşılaştırılır. Karşılanmayan düğüm komut satırında GÜVENLİK uyarısıyla listelenir.
    /// </summary>
    public sealed partial class TemelIlaveDenemeCommands
    {
        private sealed class KontrolNokta
        {
            public double X, Y;
            public bool Yatay;
            public double Gerek;
            public string Yuz;
            public int No;
            public double Xm, Ym, EnYakin;
            public Geometry Temel;
        }

        private static readonly ConditionalWeakTable<List<Isaret>, List<KontrolNokta>> _kontrolNoktalari =
            new ConditionalWeakTable<List<Isaret>, List<KontrolNokta>>();

        /// <summary>Gerçek çizimde KutuYaz'ın yazdığı son kutular (dy'siz).</summary>
        private static List<KutuKayit> _kontrolKutular;

        /// <summary>Son CizYonKutulari çağrısının çizilen kutuları ve düğüm kontrolü (hesap raporu).</summary>
        private static List<KutuKayit> _sonKutular;
        private static int _sonKontrolDugum, _sonKontrolEksik;

        /// <summary>CizYonKutulariIc süresince grupların son kutuları (güvenlik düzeltmesinden sonra yazılır).</summary>
        private static List<KutuKayit> _tumKutular;

        /// <summary>Düğüm temel kenarına (paspay) bu kadar yakın kutuyla karşılanmış sayılır (cm).</summary>
        private const double GuvenlikKenarTolCm = 8.0;

        /// <summary>Son CizBantlar kademesi; düzeltmede yükseltilecek basamak buradan seçilir.</summary>
        private static List<DonatiAdim> _guvenlikAdimlar;

        /// <summary>Kenar düğümünü karşılamak için kutunun en çok uzatılacağı mesafe (cm).</summary>
        private const double GuvenlikUzatmaCm = 60.0;

        /// <summary>CizBantlar: yüzün temel içi düğümlerini kontrol listesine ekler.</summary>
        private static void KontrolNoktaEkle(List<Isaret> isaretler, PlanIdDrawingManager.TemelPlanCopyLayout copy, List<GprRadyeDugumAs> nodes, Face face, bool yatay)
        {
            if (isaretler == null || nodes == null) return;
            List<KontrolNokta> liste = _kontrolNoktalari.GetOrCreateValue(isaretler);
            Geometry temel = copy.TemelGeom;
            var gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            foreach (GprRadyeDugumAs n in nodes)
            {
                double gerek = face.As(n) - face.Sinir;
                if (!(gerek > 0.01)) continue;
                double x = copy.OffsetX + n.X * 100.0, y = copy.OffsetY - n.Y * 100.0;
                if (temel != null && !temel.IsEmpty)
                {
                    try { if (!temel.Covers(gf.CreatePoint(new Coordinate(x, y)))) continue; }
                    catch (Exception) { }
                }
                liste.Add(new KontrolNokta { X = x, Y = y, Yatay = yatay, Gerek = gerek, Yuz = face.Ad, No = n.No, Xm = n.X, Ym = n.Y, Temel = temel });
            }
        }

        /// <summary>Son kutularla düğüm ihtiyaçlarını karşılaştırır; karşılanmayan sayısını döner.</summary>
        private static int GuvenlikKontrol(List<Isaret> isaretler, List<KutuKayit> kutular, Editor ed, string komut)
        {
            _sonKontrolDugum = 0; _sonKontrolEksik = 0;
            if (isaretler == null || !_kontrolNoktalari.TryGetValue(isaretler, out List<KontrolNokta> noktalar) || noktalar.Count == 0)
                return 0;
            var gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            var sekil = new List<KeyValuePair<KutuKayit, Geometry>>();
            foreach (KutuKayit k in kutular ?? new List<KutuKayit>())
            {
                Geometry g;
                try
                {
                    if (k.Halkalar == null)
                        g = gf.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1));
                    else
                        g = gf.BuildGeometry(k.Halkalar.Where(h => h != null && h.Length >= 4)
                            .Select(h => (Geometry)gf.CreatePolygon(h[0].Equals2D(h[h.Length - 1]) ? h : h.Concat(new[] { h[0] }).ToArray())).ToList());
                }
                catch (Exception)
                {
                    g = gf.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1));
                }
                sekil.Add(new KeyValuePair<KutuKayit, Geometry>(k, g));
            }
            var eksik = new List<KeyValuePair<KontrolNokta, double>>();
            foreach (KontrolNokta p in noktalar)
            {
                Point pt = gf.CreatePoint(new Coordinate(p.X, p.Y));
                double var = 0;
                foreach (KeyValuePair<KutuKayit, Geometry> s in sekil)
                {
                    if (s.Key.Yatay != p.Yatay) continue;
                    try { double dd = s.Value.Distance(pt); if (p.EnYakin <= 0 || dd < p.EnYakin) p.EnYakin = dd < 1e-9 ? 1e-9 : dd; } catch (Exception) { }
                    double a = YaziAlani(s.Key.Yazi);
                    if (a <= var) continue;
                    try { if (s.Value.Distance(pt) <= GuvenlikKenarTolCm) var = a; }
                    catch (Exception) { }
                }
                if (var < p.Gerek - 0.005) eksik.Add(new KeyValuePair<KontrolNokta, double>(p, var));
            }
            _sonKontrolDugum = noktalar.Count; _sonKontrolEksik = eksik.Count;
            if (ed != null && _guvenlikYeniKutu > 0)
                ed.WriteMessage("\n{0}: güvenlik — zarfı olmayan {1} ısı bölgesine kutu açıldı.", komut, _guvenlikYeniKutu);
            _guvenlikYeniKutu = 0;
            if (ed != null)
            {
                if (eksik.Count == 0)
                    ed.WriteMessage("\n{0}: güvenlik kontrolü tamam — {1} düğümün ilave ihtiyacının hepsi zarflarla karşılanıyor.", komut, noktalar.Count);
                else
                {
                    ed.WriteMessage("\n{0}: GÜVENLİK UYARISI — {1} / {2} düğümde ilave donatı yetersiz:", komut, eksik.Count, noktalar.Count);
                    foreach (KeyValuePair<KontrolNokta, double> e in eksik.OrderByDescending(e => e.Key.Gerek - e.Value).Take(15))
                        ed.WriteMessage(string.Format(CultureInfo.InvariantCulture, "\n  {0} düğüm {1} (X={4:0.00} Y={5:0.00} m): gereken {2:0.00}, zarfta {3:0.00} cm²/m (en yakın kutu {6:0} cm)",
                            e.Key.Yuz, e.Key.No, e.Key.Gerek, e.Value, e.Key.Xm, e.Key.Ym, e.Key.EnYakin));
                }
            }
            return eksik.Count;
        }

        private static Geometry KutuGeom(GeometryFactory gf, KutuKayit k)
        {
            try
            {
                if (k.Halkalar != null)
                    return gf.BuildGeometry(k.Halkalar.Where(h => h != null && h.Length >= 3)
                        .Select(h => (Geometry)gf.CreatePolygon(h[0].Equals2D(h[h.Length - 1]) ? h : h.Concat(new[] { h[0] }).ToArray())).ToList());
            }
            catch (Exception) { }
            return gf.ToGeometry(new Envelope(k.X0, k.X1, k.Y0, k.Y1));
        }

        /// <summary>
        /// Kutular çizilmeden önce: her düğümün ilave ihtiyacı aynı doğrultudaki kutuyla karşılanmıyorsa
        /// 1) düğüme değmeyen (temel kenarı) düğümde en yakın dikdörtgen kutu paspaya kadar uzatılır (≤ 60 cm, temel paspayı içinde);
        /// 2) düğümü içeren kutunun yazısı ihtiyacı karşılayan en küçük kademeye yükseltilir (son kademe de yetmezse "yetmez - yeter").
        /// Küçük tepe bölgeleri (eşik poligonunda atılan) ve aralık katına netleştirme bu yolla güvenli yana alınır.
        /// </summary>
        private static void GuvenlikDuzelt(List<Isaret> isaretler, List<KutuKayit> kutular)
        {
            if (kutular == null || kutular.Count == 0 || isaretler == null) return;
            if (!_kontrolNoktalari.TryGetValue(isaretler, out List<KontrolNokta> noktalar) || noktalar.Count == 0) return;
            var gf = NtsGeometryServices.Instance.CreateGeometryFactory();
            var paspayOnbellek = new Dictionary<Geometry, Geometry>();
            foreach (KontrolNokta p in noktalar.OrderByDescending(n => n.Gerek))
            {
                Point pt = gf.CreatePoint(new Coordinate(p.X, p.Y));
                KutuKayit icinde = null, yakin = null;
                double icindeAlan = -1, yakinMesafe = double.MaxValue;
                foreach (KutuKayit k in kutular)
                {
                    if (k.Yatay != p.Yatay) continue;
                    double d;
                    try { d = KutuGeom(gf, k).Distance(pt); }
                    catch (Exception) { continue; }
                    if (d <= GuvenlikKenarTolCm)
                    {
                        double a = YaziAlani(k.Yazi);
                        if (a > icindeAlan) { icindeAlan = a; icinde = k; }
                    }
                    else if (d < yakinMesafe && k.Halkalar == null) { yakinMesafe = d; yakin = k; }
                }
                if (icinde != null && icindeAlan >= p.Gerek - 0.005) continue;
                if (icinde == null)
                {
                    bool uzadi = false;
                    if (yakin != null && yakinMesafe <= GuvenlikUzatmaCm)
                    {
                        double x0 = Math.Min(yakin.X0, p.X), x1 = Math.Max(yakin.X1, p.X);
                        double y0 = Math.Min(yakin.Y0, p.Y), y1 = Math.Max(yakin.Y1, p.Y);
                        // Düğüm temel kenarında: uzayan kenar paspay kadar geride durur.
                        if (p.X < yakin.X0) x0 = Math.Min(yakin.X0, p.X + TemelPaspayCm);
                        if (p.X > yakin.X1) x1 = Math.Max(yakin.X1, p.X - TemelPaspayCm);
                        if (p.Y < yakin.Y0) y0 = Math.Min(yakin.Y0, p.Y + TemelPaspayCm);
                        if (p.Y > yakin.Y1) y1 = Math.Max(yakin.Y1, p.Y - TemelPaspayCm);
                        Geometry yeni = gf.ToGeometry(new Envelope(x0, x1, y0, y1));
                        bool icte = true;
                        if (p.Temel != null && !p.Temel.IsEmpty)
                        {
                            if (!paspayOnbellek.TryGetValue(p.Temel, out Geometry sinir))
                            {
                                try { sinir = NtsOverlaySafe.PrepareForOverlay(p.Temel)?.Buffer(-(TemelPaspayCm - 0.5)); }
                                catch (Exception) { sinir = null; }
                                paspayOnbellek[p.Temel] = sinir;
                            }
                            try { icte = sinir != null && sinir.Covers(yeni); }
                            catch (Exception) { icte = false; }
                        }
                        if (icte && yeni.Distance(pt) <= GuvenlikKenarTolCm)
                        {
                            yakin.X0 = x0; yakin.X1 = x1; yakin.Y0 = y0; yakin.Y1 = y1;
                            icinde = yakin;
                            icindeAlan = YaziAlani(yakin.Yazi);
                            uzadi = true;
                        }
                    }
                    if (!uzadi)
                    {
                        // Mantar: kutu uzatılamıyor ya da yakında kutu yok (zarf üretiminde düşmüş bölge): ısı bölgesinden yeni kutu.
                        if (!GuvenlikYeniKutuAcik) continue;
                        KutuKayit yeniKutu = GuvenlikYeniKutu(gf, isaretler, p, pt);
                        if (yeniKutu == null) continue;
                        kutular.Add(yeniKutu);
                        _guvenlikYeniKutu++;
                        continue;
                    }
                    if (icindeAlan >= p.Gerek - 0.005) continue;
                }
                string yazi = GerekenYazi(p.Gerek);
                if (yazi != null && YaziAlani(yazi) > icindeAlan) icinde.Yazi = yazi;
            }
        }

        /// <summary>Güvenlik düzeltmesinde ısı bölgesinden açılan yeni kutu sayısı (son çizim).</summary>
        private static int _guvenlikYeniKutu;

        /// <summary>Yalnız MANTARDOSEME ısı kopyalarında açık: radye zarf davranışı değişmez.</summary>
        internal static bool GuvenlikYeniKutuAcik;

        /// <summary>
        /// Düğümü içeren (ya da kenar toleransında değen) aynı doğrultudaki en geniş ısı bölgesinin çerçevesi; temel paspay içine
        /// kırpılır. Yazı düğüm ihtiyacını karşılayan kademe. Bölge yoksa ya da kırpınca düğüm dışarıda kalıyorsa null.
        /// </summary>
        private static KutuKayit GuvenlikYeniKutu(GeometryFactory gf, List<Isaret> isaretler, KontrolNokta p, Point pt)
        {
            // Önce düğüme değen en geniş bölge; yoksa (düğüm kolon/perde içinde, bölge yüzde biter) 100 cm içindeki en yakın bölge.
            Polygon enGenis = null, enYakin = null;
            double yakinD = 100.0;
            foreach (Isaret i in isaretler)
            {
                if (i?.Sekil == null || i.Sekil.IsEmpty || i.Yatay != p.Yatay) continue;
                double d;
                try { d = i.Sekil.Distance(pt); }
                catch (Exception) { continue; }
                if (d <= GuvenlikKenarTolCm) { if (enGenis == null || i.Sekil.Area > enGenis.Area) enGenis = i.Sekil; }
                else if (d < yakinD) { yakinD = d; enYakin = i.Sekil; }
            }
            if (enGenis == null) enGenis = enYakin;
            // Isı bölgesi hiç yoksa (bölge kesilmiş ya da küçük diye atılmış): düğüm çevresinde 100×100 cm kutu.
            Envelope e = enGenis != null ? new Envelope(enGenis.EnvelopeInternal) : new Envelope(p.X - 50.0, p.X + 50.0, p.Y - 50.0, p.Y + 50.0);
            e.ExpandToInclude(p.X, p.Y);
            if (p.Temel != null && !p.Temel.IsEmpty)
            {
                try
                {
                    Geometry ic = NtsOverlaySafe.PrepareForOverlay(p.Temel)?.Buffer(-TemelPaspayCm);
                    if (ic != null && !ic.IsEmpty) e = e.Intersection(ic.EnvelopeInternal);
                }
                catch (Exception) { }
            }
            if (e.IsNull || e.Width < 10.0 || e.Height < 10.0) return null;
            if (gf.ToGeometry(e).Distance(pt) > GuvenlikKenarTolCm) return null;
            string yazi = GerekenYazi(p.Gerek);
            if (yazi == null) return null;
            return new KutuKayit { X0 = e.MinX, X1 = e.MaxX, Y0 = e.MinY, Y1 = e.MaxY, Yatay = p.Yatay, Yazi = yazi };
        }

        /// <summary>İhtiyacı karşılayan en küçük kademe; son kademe de yetmezse "yetmez - yeter" yazısı.</summary>
        private static string GerekenYazi(double gerek)
        {
            List<DonatiAdim> adimlar = _guvenlikAdimlar;
            if (adimlar == null || adimlar.Count == 0) return null;
            DonatiAdim uygun = adimlar.Where(a => a.Alan >= gerek - 0.005).OrderBy(a => a.Alan).FirstOrDefault();
            if (uygun != null) return uygun.Yazi;
            return YetmezYazisi(adimlar[adimlar.Count - 1], gerek);
        }
    }
}
