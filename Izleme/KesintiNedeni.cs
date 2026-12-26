using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.Linq;

namespace TrayRevive.Izleme
{
    /// <summary>Explorer'ın neden yeniden başladığını Uygulama olay günlüğünden çıkarır.</summary>
    public static class KesintiNedeni
    {
        public sealed class Sonuc
        {
            public string Ozet;
            public List<string> Ayrintilar = new List<string>();
        }

        static string IlkSatir(EventRecord e)
        {
            try { return (e.FormatDescription() ?? "").Split('\n')[0].Trim(); }
            catch { return ""; }
        }

        /// <summary>Yeniden başlama anından önceki birkaç dakikayı tarar.</summary>
        public static Sonuc Bul(DateTime an)
        {
            var s = new Sonuc();
            DateTime bas = an.AddMinutes(-3).ToUniversalTime(), son = an.AddMinutes(1).ToUniversalTime();
            string sorgu = $"*[System[TimeCreated[@SystemTime>='{bas:yyyy-MM-ddTHH:mm:ss.fffZ}' and @SystemTime<='{son:yyyy-MM-ddTHH:mm:ss.fffZ}']]]";

            bool cokme = false, donma = false, rm = false, kabuk = false;
            var kurulumlar = new List<string>();
            try
            {
                using var okuyucu = new EventLogReader(new EventLogQuery("Application", PathType.LogName, sorgu));
                for (EventRecord e = okuyucu.ReadEvent(); e != null; e = okuyucu.ReadEvent())
                {
                    using (e)
                    {
                        string saglayici = e.ProviderName ?? "";
                        string metin = IlkSatir(e);
                        string zaman = e.TimeCreated?.ToString("HH:mm:ss") ?? "";
                        bool explorer = metin.IndexOf("explorer.exe", StringComparison.OrdinalIgnoreCase) >= 0;

                        if (saglayici == "Application Error" && e.Id == 1000 && explorer)
                        { cokme = true; s.Ayrintilar.Add(Dil.M("{0} Explorer crashed: {1}", zaman, metin)); }
                        else if (saglayici == "Application Hang" && e.Id == 1002 && explorer)
                        { donma = true; s.Ayrintilar.Add(Dil.M("{0} Explorer was closed because it stopped responding: {1}", zaman, metin)); }
                        else if (saglayici == "Microsoft-Windows-RestartManager")
                        { rm = true; s.Ayrintilar.Add(Dil.M("{0} Restart Manager {1}: {2}", zaman, e.Id, metin)); }
                        else if (saglayici == "MsiInstaller" && (e.Id == 1033 || e.Id == 1034 || e.Id == 1035 || e.Id == 1040))
                        { kurulumlar.Add(metin); s.Ayrintilar.Add(Dil.M("{0} Windows Installer {1}: {2}", zaman, e.Id, metin)); }
                        else if (saglayici.IndexOf("Winlogon", StringComparison.OrdinalIgnoreCase) >= 0 && explorer)
                        { kabuk = true; s.Ayrintilar.Add(Dil.M("{0} Winlogon {1}: {2}", zaman, e.Id, metin)); }
                    }
                }
            }
            catch (Exception ex)
            {
                s.Ozet = Dil.M("could not read the event log: ") + ex.Message;
                return s;
            }

            if (cokme) s.Ozet = Dil.M("Explorer crashed");
            else if (donma) s.Ozet = Dil.M("Windows closed Explorer because it froze");
            else if (rm) s.Ozet = Dil.M("an installer restarted Explorer through Restart Manager");
            else if (kabuk) s.Ozet = Dil.M("the Windows shell stopped unexpectedly and was restarted");
            else s.Ozet = Dil.M("no cause recorded in the event log (it may have been restarted by hand)");
            if (rm && kurulumlar.Count > 0) s.Ozet += Dil.M(" ({0} Windows Installer entries)", kurulumlar.Count);
            return s;
        }
    }
}
