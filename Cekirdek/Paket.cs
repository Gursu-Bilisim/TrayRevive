using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;

namespace TrayRevive.Cekirdek
{
    /// <summary>MSIX paketinden gelen süreçlerin nasıl başlatılacağını manifestten bulur.</summary>
    public static class Paket
    {
        static bool ExeEslesir(string yol, string exe) =>
            !string.IsNullOrEmpty(exe) &&
            yol.EndsWith("\\" + exe.Replace('/', '\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Kaydın Tur, PaketAileAdi, PaketUygulamaKimligi ve PaketBilesenTuru alanlarını doldurur.
        /// Süreç bir paketten gelmiyorsa Tur = Dogrudan kalır.
        /// </summary>
        public static void Belirle(KayitliSimge k, int pid)
        {
            k.Tur = BaslatmaTuru.Dogrudan;
            var (tamAd, aileAdi) = Yerel.PaketKimligi(pid);
            if (aileAdi == null || string.IsNullOrEmpty(k.Yol)) return;
            string klasor = Yerel.PaketKlasoru(tamAd);
            string manifest = klasor == null ? null : Path.Combine(klasor, "AppxManifest.xml");
            if (manifest == null || !File.Exists(manifest)) return;

            XDocument d;
            try { d = XDocument.Load(manifest); } catch { return; }
            var uygulamalar = d.Descendants().Where(e => e.Name.LocalName == "Application").ToList();
            if (uygulamalar.Count == 0) return;
            k.PaketAileAdi = aileAdi;

            var uyg = uygulamalar.FirstOrDefault(u => ExeEslesir(k.Yol, (string)u.Attribute("Executable")));
            if (uyg != null)
            {
                k.Tur = BaslatmaTuru.PaketUygulamasi;
                k.PaketUygulamaKimligi = (string)uyg.Attribute("Id");
                return;
            }
            foreach (var u in uygulamalar)
            {
                var ek = u.Descendants().FirstOrDefault(e => e.Name.LocalName == "Extension" &&
                                                             ExeEslesir(k.Yol, (string)e.Attribute("Executable")));
                if (ek != null)
                {
                    k.Tur = BaslatmaTuru.PaketBileseni;
                    k.PaketUygulamaKimligi = (string)u.Attribute("Id");
                    k.PaketBilesenTuru = (string)ek.Attribute("Category");
                    return;
                }
            }
            // Exe manifestte geçmiyorsa (çok süreçli uygulamaların alt süreçleri) paketin ilk uygulaması açılır
            k.Tur = BaslatmaTuru.PaketUygulamasi;
            k.PaketUygulamaKimligi = (string)uygulamalar[0].Attribute("Id");
        }
    }
}
