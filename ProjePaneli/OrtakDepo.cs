namespace GesRaporu
{
    /// <summary>Bağlı GES dosyalarının (Tablolar.cs) kullandığı depo: öğrenilen mahalle→ilçe ve kar bölgesi kayıtları GES raporu ile ortak.</summary>
    public static class Depo
    {
        public static string Klasor
        {
            get
            {
                var k = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GesRaporu");
                Directory.CreateDirectory(k);
                return k;
            }
        }
    }
}
