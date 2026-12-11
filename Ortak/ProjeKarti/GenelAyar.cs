using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Beykent.Proje
{
    /// <summary>
    /// Projeden bağımsız büro bilgisi: statik proje müellifi. Bir kez girilir, her yeni kartta varsayılan olur.
    /// %APPDATA%\Beykent\ProjeKarti\genel.json
    /// </summary>
    public sealed class GenelAyar
    {
        public string Muellif = "", MuellifMeslek = "İnşaat Mühendisi", MuellifSicil = "", BuroTescil = "";
        /// <summary>Panelde en son açılan proje klasörleri (en yenisi başta).</summary>
        public readonly List<string> SonKlasorler = new List<string>();

        public static string Klasor
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Beykent", "ProjeKarti"); }
        }

        private static string Yol { get { return Path.Combine(Klasor, "genel.json"); } }

        public static GenelAyar Yukle()
        {
            var g = new GenelAyar();
            try
            {
                if (File.Exists(Yol))
                {
                    var d = MiniJson.Coz(File.ReadAllText(Yol, Encoding.UTF8)) as Dictionary<string, object>;
                    if (d != null)
                    {
                        g.Muellif = M(d, "muellif"); g.MuellifSicil = M(d, "muellifSicil"); g.BuroTescil = M(d, "buroTescil");
                        string m = M(d, "muellifMeslek");
                        if (m.Length > 0) g.MuellifMeslek = m;
                        object l;
                        if (d.TryGetValue("sonKlasorler", out l) && l is List<object>)
                            foreach (var o in (List<object>)l) if (o is string) g.SonKlasorler.Add((string)o);
                    }
                    return g;
                }
            }
            catch { }
            g.EskiKayitlardanAl();
            return g;
        }

        public void Kaydet()
        {
            try
            {
                Directory.CreateDirectory(Klasor);
                var d = new Dictionary<string, object>();
                d["muellif"] = Muellif; d["muellifMeslek"] = MuellifMeslek; d["muellifSicil"] = MuellifSicil; d["buroTescil"] = BuroTescil;
                d["sonKlasorler"] = SonKlasorler;
                File.WriteAllText(Yol, MiniJson.Yaz(d) + "\n", new UTF8Encoding(false));
            }
            catch { }
        }

        public void SonKlasorEkle(string klasor)
        {
            SonKlasorler.RemoveAll(k => string.Equals(k, klasor, StringComparison.OrdinalIgnoreCase));
            SonKlasorler.Insert(0, klasor);
            if (SonKlasorler.Count > 12) SonKlasorler.RemoveRange(12, SonKlasorler.Count - 12);
        }

        /// <summary>Kartın müellif alanları boşsa genel ayardan doldurur.</summary>
        public void KartaUygula(ProjeKarti k)
        {
            k.Oner("Taraflar.Muellif", Muellif, Kaynaklar.GenelAyar);
            k.Oner("Taraflar.MuellifMeslek", MuellifMeslek, Kaynaklar.GenelAyar);
            k.Oner("Taraflar.MuellifSicil", MuellifSicil, Kaynaklar.GenelAyar);
            k.Oner("Taraflar.BuroTescil", BuroTescil, Kaynaklar.GenelAyar);
        }

        /// <summary>İlk açılış: müellif bilgisi Kazı Raporu ve Statik Rapor'un eski kayıtlarından alınır (["ad","meslek","sicil"]).</summary>
        private void EskiKayitlardanAl()
        {
            string appdata = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            foreach (var y in new[] { Path.Combine(appdata, "KaziRaporu", "muellif.json"), Path.Combine(appdata, "StatikRaporClaude", "kapak-muellif.json") })
            {
                try
                {
                    if (!File.Exists(y)) continue;
                    var o = MiniJson.Coz(File.ReadAllText(y, Encoding.UTF8));
                    var l = o as List<object>;
                    if (l != null && l.Count >= 3 && Muellif.Length == 0)
                    {
                        Muellif = (l[0] as string ?? "").Trim();
                        string m = (l[1] as string ?? "").Trim();
                        if (m.Length > 0) MuellifMeslek = m;
                        MuellifSicil = (l[2] as string ?? "").Trim();
                    }
                    var d = o as Dictionary<string, object>;
                    if (d != null)
                    {
                        if (Muellif.Length == 0) Muellif = M(d, "MuellifAdi");
                        if (MuellifSicil.Length == 0) MuellifSicil = M(d, "OdaSicilNo");
                        if (BuroTescil.Length == 0) BuroTescil = M(d, "BuroTescilNo");
                    }
                }
                catch { }
            }
        }

        private static string M(Dictionary<string, object> d, string k)
        {
            object o;
            return d.TryGetValue(k, out o) && o != null ? Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture).Trim() : "";
        }
    }
}
