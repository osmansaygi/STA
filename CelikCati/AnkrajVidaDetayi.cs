using System.Globalization;

namespace CelikCati
{
    /// <summary>
    /// Ankraj vidası (dişli saplama) detayı, 1:2 — çelik çatı, merdiven ve platform paftalarında ortak. Betondaki delik, harç, saplama (diş gösterimiyle,
    /// alt ucu eğik kesim), taban levhası, pul ve somun; ölçüler: gömme derinliği, levha kalınlığı, taşma, toplam boy, delik çapı. Yanında üst görünüş.
    /// Yerel birim mm (1 mm = 2,5 çizim birimi).
    /// </summary>
    public static class AnkrajVidaDetayi
    {
        private static readonly CultureInfo Tr = new("tr-TR");
        public const string Olcek = "1:2";

        /// <summary>Kimyasal ankrajda delik çapı (mm): M8 10, M10 12, M12 14, M16 18, M20 24, M24 28 (yaygın ETA değerleri); mekanik ankrajda d.</summary>
        public static double DelikCapi(double d, bool kimyasal) => !kimyasal ? d : d <= 8 ? 10 : d <= 10 ? 12 : d <= 12 ? 14 : d <= 16 ? 18 : d <= 20 ? 24 : d <= 24 ? 28 : d + 4;
        /// <summary>Pul (ISO 7089): dış çap ve kalınlık (mm).</summary>
        public static (double D, double T) Pul(double d) => d <= 8 ? (16, 1.6) : d <= 10 ? (20, 2) : d <= 12 ? (24, 2.5) : d <= 16 ? (30, 3) : d <= 20 ? (37, 3) : d <= 24 ? (44, 4) : (2 * d, 0.15 * d);
        /// <summary>Somun (ISO 4032): anahtar ağzı ve yükseklik (mm).</summary>
        public static (double S, double M) Somun(double d) => d <= 8 ? (13, 6.8) : d <= 10 ? (16, 8.4) : d <= 12 ? (18, 10.8) : d <= 16 ? (24, 14.8) : d <= 20 ? (30, 18) : d <= 24 ? (36, 21.5) : (1.5 * d, 0.9 * d);
        /// <summary>Somun üstünden taşma (mm): en az 2 diş adımı, en az 5 mm.</summary>
        public static double Tasma(double d) => Math.Max(5, Math.Ceiling(0.4 * d));
        /// <summary>Saplama toplam boyu (mm), 5 mm'ye yukarı yuvarlanır: gömme + levha + pul + somun + taşma.</summary>
        public static double Boy(double d, double hef, double tLevha) => Math.Ceiling((hef + tLevha + Pul(d).T + Somun(d).M + Tasma(d)) / 5 - 1e-9) * 5;

        /// <summary>
        /// Seçilen kimyasal harca göre uygulama açıklamaları (çizime yazılır; yanlış uygulamayı önlemek için sıralı ve açık).
        /// Ürüne bağlı değerler (kürlenme süresi, sıkma torku) sayı olarak verilmez: beton sıcaklığına ve ürüne göre değiştiğinden ürünün teknik föyü / ETA belgesi esas alınır.
        /// tau ≤ 0: harç sınıfı seçilmemiş (genel kimyasal). harc boş: mekanik ankraj.
        /// </summary>
        public static List<string> Notlar(double d, double hef, double tLevha, string sinif, string harc, double tau, string urunler)
        {
            static string N(double v, int o = 0) => v.ToString(o == 0 ? "0" : "0.#", new CultureInfo("tr-TR"));
            bool kimyasal = !string.IsNullOrWhiteSpace(harc);
            double d0 = DelikCapi(d, kimyasal), boy = Boy(d, hef, tLevha);
            var n = new List<string>();
            if (!kimyasal)
            {
                n.Add("ANKRAJ UYGULAMA NOTLARI — MEKANİK (ÇELİK) ANKRAJ");
                n.Add($"1. Ankraj: M{N(d)} sınıf {sinif}, çatlamış beton için ETA belgeli mekanik ankraj; gömme derinliği en az {N(hef)} mm.");
                n.Add("2. Delik çapı ve derinliği, kullanılan ürünün teknik föyündeki değerdir; delik darbeli matkapla açılır, toz üflenerek temizlenir.");
                n.Add("3. Delme öncesi donatı taraması yapılır; donatıya rastlanırsa delik kaydırılır, donatı kesilmez.");
                n.Add("4. Somun, ürün föyündeki kurulum torkuyla tork anahtarı kullanılarak sıkılır (elle / darbeli sıkma yapılmaz).");
                return n;
            }
            string ad = harc.ToUpper(new CultureInfo("tr-TR"));
            bool epoksi = harc.Contains("Epoksi", StringComparison.OrdinalIgnoreCase), vinil = harc.Contains("Vinilester", StringComparison.OrdinalIgnoreCase) || harc.Contains("hibrit", StringComparison.OrdinalIgnoreCase);
            n.Add($"ANKRAJ UYGULAMA NOTLARI — {ad}");
            n.Add(tau > 0
                ? $"1. HARÇ: {harc}. Hesap, çatlamış betonda karakteristik aderans dayanımı τRk,cr ≥ {N(tau, 1)} MPa kabulüyle yapılmıştır;"
                : $"1. HARÇ: {harc}; çatlamış beton için ETA belgeli (epoksi ya da vinilester / hibrit) enjeksiyon harcı kullanılır;");
            n.Add(tau > 0
                ? "    kullanılacak ürünün ETA belgesindeki çatlamış beton değeri bundan KÜÇÜK OLAMAZ. Daha düşük sınıfta harç (ör. polyester) KULLANILMAZ."
                : "    polyester esaslı harç ve belgesiz ürün KULLANILMAZ.");
            if (!string.IsNullOrWhiteSpace(urunler)) n.Add($"    Uygun ürünler: {urunler}.");
            n.Add($"2. SAPLAMA: M{N(d)} dişli çubuk, sınıf {sinif}, boy L = {N(boy)} mm, sıcak daldırma galvanizli; pul (ISO 7089) + somun (ISO 4032). Dişler temiz ve yağsız olacaktır.");
            n.Add($"3. DELİK: çap Ø{N(d0)} mm, derinlik {N(hef + 5)} mm (gömme hef = {N(hef)} mm); darbeli matkapla, yüzeye dik açılır. Delik çapı büyütülmez (harç tüketimi artar, dayanım düşer).");
            n.Add("    Delme öncesi donatı taraması yapılır; donatıya rastlanırsa delik kaydırılır, donatı kesilmez. Derinlik matkap üzerinde işaretlenir.");
            n.Add("4. TEMİZLİK (en sık yapılan hata): 2 kez basınçlı hava ile üfleme → 2 kez tel fırça → 2 kez üfleme. Delikte toz kalırsa harç betona yapışmaz.");
            n.Add("5. ENJEKSİYON: kartuşun ilk 2–3 sıkımı (karışmamış, rengi düzgün olmayan harç) atılır. Harç, karıştırıcı uç delik DİBİNE kadar sokularak dipten yukarı doğru,");
            n.Add("    hava boşluğu bırakmadan, deliğin yaklaşık 2/3'ü dolacak şekilde basılır. Saplama hafifçe döndürülerek işaretli derinliğe kadar itilir; ağızdan harç taşmalıdır.");
            n.Add("6. KÜRLENME: çalışma (jel) süresi içinde saplama yerleştirilir, sonra DOKUNULMAZ. Kürlenme süresi dolmadan levha takılmaz, somun sıkılmaz, yük verilmez.");
            n.Add(epoksi ? "    Epoksi harç yavaş kürlenir (çalışma süresi uzun; tam kürlenme saatler – düşük sıcaklıkta 1–2 gün mertebesinde). Kesin süre, beton sıcaklığına göre ürün föyünden alınır."
                : vinil ? "    Vinilester / hibrit harç hızlı kürlenir (çalışma süresi birkaç dakika; kürlenme yaklaşık 1 saat – soğukta birkaç saat mertebesinde). Kesin süre, beton sıcaklığına göre ürün föyünden alınır."
                : "    Çalışma ve kürlenme süreleri ürüne ve beton sıcaklığına göre değişir; kesin süre ürün föyünden alınır.");
            n.Add("    Ürün föyündeki en düşük uygulama sıcaklığının altında ve su dolu delikte (föy izin vermiyorsa) uygulama yapılmaz.");
            n.Add("7. SIKMA: kürlenme tamamlandıktan sonra somun, ürün föyündeki en büyük kurulum torkunu AŞMAYACAK şekilde tork anahtarıyla sıkılır.");
            n.Add($"8. LEVHA: delik Ø{N(d + 2)} mm; levha altında boşluk kalırsa rötresiz harçla doldurulur. Ankraj, beton kenarına en az {N(6 * d)} mm (6·d) uzakta olacaktır.");
            n.Add("9. Uygulama kartuş etiketindeki son kullanma tarihi kontrol edilerek, ürünün kendi karıştırıcı ucu ve tabancasıyla yapılır.");
            return n;
        }

        /// <param name="d">Ankraj çapı (mm).</param>
        /// <param name="hef">Gömme derinliği (mm).</param>
        /// <param name="tLevha">Taban / alın levhası kalınlığı (mm).</param>
        /// <param name="sinif">Saplama sınıfı (ör. 5.6).</param>
        /// <param name="harc">Kimyasal harç adı; null / boş: mekanik ankraj.</param>
        /// <param name="olcuStil">Ölçü stilinin adı (programın detay ölçü stili).</param>
        /// <param name="notlar">Çizimin altına yazılacak açıklamalar (Notlar ile üretilir); null: yazılmaz.</param>
        public static Cizim Ciz(double d, double hef, double tLevha, string sinif, string harc, string olcuStil, double yh = 9, IEnumerable<string> notlar = null)
        {
            var cz = Ciz0(d, hef, tLevha, sinif, harc, olcuStil, yh);
            if (notlar != null) NotlariYaz(cz, notlar, yh);
            return cz;
        }

        /// <summary>Açıklamaları çizimin altına yazar ("ANKRAJ" ile başlayan satır başlıktır).</summary>
        public static void NotlariYaz(Cizim c, IEnumerable<string> notlar, double yh = 9)
        {
            var sn = c.Sinir(); c.Ox = 0; c.Oy = 0; c.S = 1;
            double y = sn.Y0 - 24;
            foreach (var n in notlar) { c.Yazi(n.StartsWith("ANKRAJ") ? Katmanlar.TabloBaslik1 : Katmanlar.Yazi, sn.X0, y, yh, n); y -= yh * 1.7; }
        }

        private static Cizim Ciz0(double d, double hef, double tLevha, string sinif, string harc, string olcuStil, double yh)
        {
            bool kimyasal = !string.IsNullOrWhiteSpace(harc);
            var c = new Cizim { S = 2.5 };
            double d0 = DelikCapi(d, kimyasal), dl = d + 2;                       // betondaki delik, levhadaki delik
            var (pd, pt) = Pul(d); var (ss, sm) = Somun(d);
            double tas = Tasma(d), boy = Boy(d, hef, tLevha), ust = tLevha + pt + sm + tas, alt = ust - boy;   // saplama üst ve alt ucu (beton yüzü 0)
            double gen = Math.Max(3.2 * d, 46), dip = Math.Min(alt, -hef) - Math.Max(1.5 * d, 18);
            string N(double v, int o = 0) => v.ToString(o == 0 ? "0" : "0.#", Tr);
            void Olc(double x1, double y1, double x2, double y2, double ofs, string metin)
            {
                double l = Math.Sqrt((x2 - x1) * (x2 - x1) + (y2 - y1) * (y2 - y1)); if (l < 1e-6) return;
                double nx = -(y2 - y1) / l, ny = (x2 - x1) / l;
                c.OlcuNesnesi(Katmanlar.Olcu, olcuStil, x1, y1, x2, y2, x1 + nx * ofs, y1 + ny * ofs, null, metin, 10);
            }

            // beton: üst yüz, yanlar, altta kırık çizgi; seyrek tarama
            c.Coklu(Katmanlar.Beton, false, (-gen, dip), (-gen, 0), (-dl / 2 - 0.01, 0));
            c.Coklu(Katmanlar.Beton, false, (dl / 2 + 0.01, 0), (gen, 0), (gen, dip));
            c.Coklu(Katmanlar.Beton, false, (-gen, dip), (-gen / 3, dip - 3), (gen / 3, dip + 3), (gen, dip));
            for (double x = -gen; x < gen - 1; x += gen / 3.5)
            {
                // delik bölgesini kesmeyen kısa tarama çizgileri (yüzeyin hemen altında ve dipte)
                c.Cizgi(Katmanlar.Tarama, x, -8, x + 8, 0);
                c.Cizgi(Katmanlar.Tarama, x, dip + 2, x + 8, dip + 10);
            }
            // delik (harç dolu): cidar çizgileri ve konik dip
            double dd = -hef - (kimyasal ? 5 : 10);
            c.Coklu(Katmanlar.Gizli, false, (-d0 / 2, 0), (-d0 / 2, dd), (0, dd - d0 * 0.3), (d0 / 2, dd), (d0 / 2, 0));
            // taban levhası (delikli kesit)
            c.Dikdortgen(Katmanlar.Levha, -gen * 0.92, 0, -dl / 2, tLevha);
            c.Dikdortgen(Katmanlar.Levha, dl / 2, 0, gen * 0.92, tLevha);
            // saplama: dış çap, diş dibi ince çizgileri, eğik kesilmiş alt uç, üstte pah
            double pah = Math.Max(1, 0.1 * d), dib = 0.42 * d;
            c.Coklu(Katmanlar.Ankraj, true, (-d / 2, alt + d * 0.5), (d / 2, alt), (d / 2, ust - pah), (d / 2 - pah, ust), (-d / 2 + pah, ust), (-d / 2, ust - pah));
            c.Cizgi(Katmanlar.Gizli, -dib, alt + d * 0.5, -dib, ust - pah); c.Cizgi(Katmanlar.Gizli, dib, alt + d * 0.1, dib, ust - pah);
            // diş gösterimi: aralıklı eğik çizgiler (şematik)
            double adim = Math.Max(2.5, 0.25 * d);
            for (double y = alt + d * 0.6; y < ust - pah - adim; y += adim * 2)
            {
                if (y > tLevha - 0.5 && y < tLevha + pt + sm + 0.5) continue;        // pul ve somunun içinde çizilmez
                c.Cizgi(Katmanlar.Tarama, -d / 2, y, d / 2, y + adim * 0.6);
            }
            // pul ve somun (yan görünüş: altıgenin iki kenarı)
            c.Dikdortgen(Katmanlar.Ankraj, -pd / 2, tLevha, pd / 2, tLevha + pt);
            double se = ss / Math.Cos(Math.PI / 6), ys = tLevha + pt;                // köşeden köşeye
            c.Coklu(Katmanlar.Ankraj, true, (-se / 2, ys + sm * 0.12), (-se / 2 + sm * 0.12, ys), (se / 2 - sm * 0.12, ys), (se / 2, ys + sm * 0.12), (se / 2, ys + sm * 0.88), (se / 2 - sm * 0.12, ys + sm), (-se / 2 + sm * 0.12, ys + sm), (-se / 2, ys + sm * 0.88));
            c.Cizgi(Katmanlar.Ankraj, -se / 4, ys, -se / 4, ys + sm); c.Cizgi(Katmanlar.Ankraj, se / 4, ys, se / 4, ys + sm);

            // ölçüler
            double xs = -gen - 6;
            Olc(xs, -hef, xs, 0, 14, $"hef = {N(hef)}");
            Olc(xs, 0, xs, tLevha, 14, N(tLevha));
            Olc(xs - 30, alt, xs - 30, ust, 14, $"L = {N(boy)}");
            double xr = gen + 6;
            Olc(xr, ys + sm, xr, ust, -12, N(tas));
            if (kimyasal) Olc(-d0 / 2, dip - 6, d0 / 2, dip - 6, -10, $"Ø{N(d0)}");
            // etiketler (sağda)
            double tx = gen + 40, ty = ust + 26;
            c.Etiket(d / 2, ust - pah - 1, tx, ty, $"DİŞLİ SAPLAMA M{N(d)} ({sinif}), L = {N(boy)} mm, GALVANİZLİ", yh); ty -= 24;
            c.Etiket(se / 2, ys + sm / 2, tx, ty, $"SOMUN M{N(d)} (ISO 4032), ANAHTAR AĞZI {N(ss)}", yh); ty -= 24;
            c.Etiket(pd / 2, tLevha + pt / 2, tx, ty, $"PUL Ø{N(pd)} × {N(pt, 1)} (ISO 7089)", yh); ty -= 24;
            c.Etiket(gen * 0.7, tLevha / 2, tx, ty, $"LEVHA t = {N(tLevha)}, DELİK Ø{N(dl)}", yh); ty -= 24;
            ty = Math.Min(ty, -hef * 0.35);
            c.Etiket(d0 / 2, -hef * 0.45, tx, ty, kimyasal ? $"DELİK Ø{N(d0)}, DERİNLİK {N(-dd)} mm – TEMİZLENMİŞ" : $"DELİK Ø{N(d0)}, DERİNLİK {N(-dd)} mm", yh); ty -= 24;
            if (kimyasal) c.Etiket((d / 2 + d0 / 2) / 2, -hef * 0.75, tx, Math.Min(ty, -hef * 0.75), $"{harc.ToUpper(Tr)} (DELİK DİBİNDEN ENJEKSİYON)", yh);
            else c.Etiket(d / 2, -hef * 0.75, tx, Math.Min(ty, -hef * 0.75), "MEKANİK (ÇELİK) ANKRAJ – ÜRETİCİ TALİMATINA GÖRE", yh);

            // üst görünüş (solda): pul, altıgen somun, saplama
            double ox = -gen - 85 - pd / 2, oy = tLevha + pt + sm / 2;
            c.Daire(Katmanlar.Ankraj, ox, oy, pd / 2);
            c.Coklu(Katmanlar.Ankraj, true, Enumerable.Range(0, 6).Select(i => (ox + se / 2 * Math.Cos(i * Math.PI / 3), oy + se / 2 * Math.Sin(i * Math.PI / 3))).ToArray());
            c.Daire(Katmanlar.Ankraj, ox, oy, d / 2); c.Daire(Katmanlar.Gizli, ox, oy, dib);
            c.Yazi(Katmanlar.Yazi, ox, oy - pd / 2 - 14, yh, "ÜST GÖRÜNÜŞ", 0, 1);
            return c;
        }
    }
}
