namespace KaziRaporu
{
    /// <summary>Kazı yöntemi kararı: dik kazı / tek şev / palyeli şev.</summary>
    public sealed class Karar
    {
        public double D;              // kazı derinliği (m)
        public double H90;            // dik kazı emniyetli yüksekliği
        public bool H90Jeolojiden;
        public double Alfa;           // şevli kazı açısı (°)
        public double HAlfa;          // o açıdaki emniyetli yükseklik
        public bool HAlfaJeolojiden;
        public bool Dik => D <= H90 + 1e-9;
        public int Kademe;            // şev kademe sayısı (1 = palyesiz)
        public int Palye => Math.Max(0, Kademe - 1);
        public double KademeYuksekligi => Kademe > 0 ? D / Kademe : D;
        public double TaylorH90, TaylorHAlfa;   // kontrol
        public List<string> Uyarilar = new();

        public static Karar Ver(Girdi g)
        {
            var k = new Karar { D = g.KaziDerinligi };
            k.TaylorH90 = Taylor.Yukseklik(90, g.Phi, g.C, g.Gamma, g.GK);

            bool jeo90 = g.HKritik > 0 && Math.Abs(g.SevAcisi - 90) < 0.5;
            k.H90 = jeo90 ? g.HKritik : k.TaylorH90;
            k.H90Jeolojiden = jeo90;

            k.Alfa = Math.Abs(g.SevAcisi - 90) < 0.5 ? g.SevliKaziAcisi : g.SevAcisi;
            k.TaylorHAlfa = Taylor.Yukseklik(k.Alfa, g.Phi, g.C, g.Gamma, g.GK);
            bool jeoA = g.HKritik > 0 && Math.Abs(g.SevAcisi - 90) >= 0.5;
            k.HAlfa = jeoA ? g.HKritik : k.TaylorHAlfa;
            k.HAlfaJeolojiden = jeoA;

            if (k.Dik) k.Kademe = 0;
            else
            {
                k.Kademe = double.IsInfinity(k.HAlfa) || k.HAlfa <= 0 ? 1 : Math.Max(1, (int)Math.Ceiling(k.D / k.HAlfa - 1e-9));
                if (k.Kademe > 2) k.Uyarilar.Add($"Kazı {k.Kademe} kademe gerektiriyor ({k.Palye} palye); iksa sistemi değerlendirilmelidir.");
            }

            // Jeolog değeri Taylor kontrolünden belirgin büyükse uyar
            if (jeo90 && !double.IsInfinity(k.TaylorH90) && g.HKritik > 1.15 * k.TaylorH90)
                k.Uyarilar.Add($"Jeoloji 90° kritik yüksekliği {g.HKritik:0.00} m, Taylor kontrolü {k.TaylorH90:0.00} m (GK {g.GK:0.0}).");
            if (jeoA && !double.IsInfinity(k.TaylorHAlfa) && g.HKritik > 1.15 * k.TaylorHAlfa)
                k.Uyarilar.Add($"Jeoloji {g.SevAcisi:0}° kritik yüksekliği {g.HKritik:0.00} m, Taylor kontrolü {k.TaylorHAlfa:0.00} m (GK {g.GK:0.0}).");
            if (k.D <= 0) k.Uyarilar.Add("Kazı derinliği sıfır veya negatif; kotları kontrol edin.");
            return k;
        }
    }
}
