using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;

namespace TrayRevive.Cekirdek
{
    /// <summary>Süreç bulma, simge iletisi gönderme, kapatma ve başlatma.</summary>
    public static class Surecler
    {
        public static readonly uint TaskbarCreated = Yerel.RegisterWindowMessage("TaskbarCreated");
        static readonly int Oturum = Process.GetCurrentProcess().SessionId;

        /// <summary>Bu oturumda verilen exe yolundan çalışan süreçlerin kimlikleri.</summary>
        public static List<int> YoldakiSurecler(string yol)
        {
            var l = new List<int>();
            if (string.IsNullOrEmpty(yol)) return l;
            string ad = Path.GetFileNameWithoutExtension(yol);
            foreach (Process p in Process.GetProcessesByName(ad))
            {
                try
                {
                    if (p.SessionId == Oturum &&
                        string.Equals(Yerel.SurecYolu(p.Id), yol, StringComparison.OrdinalIgnoreCase))
                        l.Add(p.Id);
                }
                catch { }
                finally { p.Dispose(); }
            }
            return l;
        }

        static DateTime BaslamaZamani(int pid)
        {
            try { using var p = Process.GetProcessById(pid); return p.StartTime; }
            catch { return DateTime.MinValue; }
        }

        /// <summary>Tepsiden okunan bir simgeden anlık görüntü kaydı oluşturur.</summary>
        public static KayitliSimge KayitOlustur(TepsiSimgesi s)
        {
            var k = new KayitliSimge
            {
                SurecAdi = s.SurecAdi,
                Kimlik = s.Kimlik,
                Ipucu = s.Ipucu,
                Pencere = s.Pencere.ToInt64(),
                Pid = s.Pid
            };
            if (s.Pid != 0)
            {
                k.Yol = Yerel.SurecYolu(s.Pid);
                k.KomutSatiri = Yerel.KomutSatiri(s.Pid);
                k.SurecBaslangici = BaslamaZamani(s.Pid);
                Paket.Belirle(k, s.Pid);
            }
            return k;
        }

        /// <summary>Komut satırından program yolunu ayırıp yalnızca parametreleri döndürür.</summary>
        public static string ParametreleriAyir(string yol, string komut)
        {
            if (string.IsNullOrWhiteSpace(komut)) return "";
            string k = komut.Trim();
            if (k.StartsWith("\""))
            {
                int son = k.IndexOf('"', 1);
                return son > 0 ? k.Substring(son + 1).Trim() : "";
            }
            if (!string.IsNullOrEmpty(yol) && k.StartsWith(yol, StringComparison.OrdinalIgnoreCase))
                return k.Substring(yol.Length).Trim();
            int i = k.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i > 0) return k.Substring(i + 4).Trim();
            int bosluk = k.IndexOf(' ');
            return bosluk > 0 ? k.Substring(bosluk + 1).Trim() : "";
        }

        public sealed class IletiSonucu
        {
            public int Gonderilen;
            public int Reddedilen;   // genellikle yönetici yetkisiyle çalışan süreç (UIPI)
            public int Pencere;
        }

        /// <summary>
        /// Uygulamaya TaskbarCreated iletisini gönderir; uygulama bu iletiyi alınca simgesini yeniden ekler.
        /// Explorer bu iletiyi yalnızca üst düzey pencerelere yayınlar; burada anlık görüntüdeki simge
        /// penceresine (yalnızca ileti alan bir pencere de olabilir) ve sürecin tüm pencerelerine doğrudan gider.
        /// </summary>
        public static IletiSonucu IletiGonder(KayitliSimge k)
        {
            var sonuc = new IletiSonucu();
            var pidler = YoldakiSurecler(k.Yol);
            var pencereler = new HashSet<IntPtr>();
            var kayitli = new IntPtr(k.Pencere);
            if (k.Pencere != 0 && Yerel.IsWindow(kayitli) && pidler.Contains((int)Yerel.PencereSureci(kayitli)))
                pencereler.Add(kayitli);
            foreach (int pid in pidler)
                foreach (IntPtr h in Yerel.SurecPencereleri(pid))
                    pencereler.Add(h);

            sonuc.Pencere = pencereler.Count;
            foreach (IntPtr h in pencereler)
            {
                if (Yerel.PostMessage(h, TaskbarCreated, IntPtr.Zero, IntPtr.Zero)) sonuc.Gonderilen++;
                else if (Marshal.GetLastWin32Error() == 5) sonuc.Reddedilen++;
            }
            return sonuc;
        }

        /// <summary>
        /// Önce sürecin pencerelerine WM_CLOSE gönderir, kapanmazsa belirtilen süre sonunda zorla sonlandırır.
        /// Dönen değer hâlâ çalışan süreçlerin adları; boşsa hepsi kapandı.
        /// </summary>
        public static List<string> Kapat(IEnumerable<int> pidler, int beklemeSn)
        {
            var liste = pidler.Distinct().ToList();
            foreach (int pid in liste)
                foreach (IntPtr h in Yerel.SurecPencereleri(pid))
                    Yerel.PostMessage(h, Yerel.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);

            if (!Bekle(liste, beklemeSn * 1000))
            {
                foreach (int pid in liste)
                {
                    try { using var p = Process.GetProcessById(pid); p.Kill(); } catch { }
                }
                Bekle(liste, 10000);
            }
            var kalan = new List<string>();
            foreach (int pid in liste)
            {
                try { using var p = Process.GetProcessById(pid); if (!p.HasExited) kalan.Add(p.ProcessName); }
                catch { }
            }
            return kalan.Distinct().ToList();
        }

        static bool Bekle(List<int> pidler, int ms)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < ms)
            {
                if (pidler.All(Bitti)) return true;
                Thread.Sleep(250);
            }
            return pidler.All(Bitti);
        }

        static bool Bitti(int pid)
        {
            try { using var p = Process.GetProcessById(pid); return p.HasExited; }
            catch { return true; }
        }

        /// <summary>Kayıttaki bilgilerle uygulamayı başlatır. Hata varsa açıklamasını döndürür.</summary>
        public static string Baslat(KayitliSimge k) => Baslat(k, out _);

        /// <summary>
        /// Kayıttaki bilgilerle uygulamayı bu programın yetkisiyle başlatır. Exe yönetici yetkisi istiyorsa
        /// CreateProcess 740 (ERROR_ELEVATION_REQUIRED) ile düşer; o zaman yoneticiGerekli true olur.
        /// </summary>
        public static string Baslat(KayitliSimge k, out bool yoneticiGerekli)
        {
            yoneticiGerekli = false;
            try
            {
                switch (k.Tur)
                {
                    case BaslatmaTuru.PaketUygulamasi:
                        Process.Start(new ProcessStartInfo("explorer.exe",
                            $"shell:AppsFolder\\{k.PaketAileAdi}!{k.PaketUygulamaKimligi}") { UseShellExecute = false });
                        return null;

                    case BaslatmaTuru.PaketBileseni:
                        // Paket içindeki bileşen ancak paket kimliğiyle çalışır; Windows bunu PowerShell cmdlet'iyle sunuyor
                        string betik =
                            $"Invoke-CommandInDesktopPackage -PackageFamilyName '{Kacir(k.PaketAileAdi)}' -AppId '{Kacir(k.PaketUygulamaKimligi)}' -Command '{Kacir(k.Yol)}'";
                        string param = ParametreleriAyir(k.Yol, k.KomutSatiri);
                        if (param.Length > 0) betik += $" -Args '{Kacir(param)}'";
                        string kodlu = Convert.ToBase64String(Encoding.Unicode.GetBytes(betik));
                        var psi = new ProcessStartInfo("powershell.exe",
                            "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + kodlu)
                        { UseShellExecute = false, CreateNoWindow = true };
                        using (var ps = Process.Start(psi))
                        {
                            if (!ps.WaitForExit(30000)) return Dil.M("PowerShell did not finish in 30 seconds");
                            if (ps.ExitCode != 0) return Dil.M("Invoke-CommandInDesktopPackage exit code ") + ps.ExitCode;
                        }
                        return null;

                    default:
                        if (string.IsNullOrEmpty(k.Yol) || !File.Exists(k.Yol)) return Dil.M("program file not found: ") + k.Yol;
                        var bilgi = new ProcessStartInfo(k.Yol, ParametreleriAyir(k.Yol, k.KomutSatiri))
                        {
                            UseShellExecute = false,
                            WorkingDirectory = Path.GetDirectoryName(k.Yol)
                        };
                        Process.Start(bilgi)?.Dispose();
                        return null;
                }
            }
            catch (System.ComponentModel.Win32Exception e) when (e.NativeErrorCode == 740)
            {
                yoneticiGerekli = true;
                return Dil.M("the app needs administrator rights (Windows error 740)");
            }
            catch (Exception e) { return e.Message; }
        }

        static string Kacir(string s) => (s ?? "").Replace("'", "''");

        /// <summary>Verilen zamandan sonra başlamış, bu yoldan çalışan bir süreç var mı.</summary>
        public static bool YeniSurecVar(string yol, DateTime sonra) =>
            YoldakiSurecler(yol).Any(pid => BaslamaZamani(pid) >= sonra);
    }
}
