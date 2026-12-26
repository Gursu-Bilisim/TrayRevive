using System;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace TrayRevive.Cekirdek
{
    /// <summary>
    /// Okuyucuların bu bilgisayarda nasıl davrandığını gösteren bir metin dosyası üretir. Windows 11
    /// okuyucusu (kayıt defteri + Shell_NotifyIconGetRect) bu dosyadaki gerçek verilerle doğrulanır.
    /// </summary>
    public static class Tani
    {
        public static string Olustur()
        {
            var sb = new StringBuilder();
            sb.AppendLine(Dil.M("TrayRevive diagnostics file, {0:yyyy-MM-dd HH:mm:ss}", DateTime.Now));
            sb.AppendLine(Dil.M("Windows: {0}, build {1}", Environment.OSVersion.VersionString, Environment.OSVersion.Version.Build));
            IntPtr gc = Yerel.GorevCubugu();
            sb.AppendLine(Dil.M("Taskbar: {0}, process {1}, responding: {2}", gc, Yerel.PencereSureci(gc), Yerel.YanitVeriyor(gc, 3000)));
            sb.AppendLine(Dil.M("Selected reader: {0}", OkuyucuSecici.Sec().Ad));
            sb.AppendLine();

            sb.AppendLine(Dil.M("=== Toolbar reader (Windows 10) ==="));
            var w10 = new AracCubuguOkuyucu().Oku(out string u1);
            sb.AppendLine(Dil.M("{0} icons. Warning: {1}", w10.Count, u1));
            sb.AppendLine(Dil.M("Last column: Shell_NotifyIconGetRect result for the same (window, ID). If icons in the overflow area"));
            sb.AppendLine(Dil.M("also show 'yes', the probing method of the Windows 11 reader sees hidden icons too."));
            foreach (var s in w10)
                sb.AppendLine(Dil.M("  {0,-8} {1,-6} {2,-30} ID {3,-6} window {4:X8} class {5,-30} GetRect: {6}  {7}", s.Alan, (s.Gizli ? Dil.M("hidden") : ""), s.SurecAdi, s.Kimlik, s.Pencere.ToInt64(), Yerel.PencereSinifi(s.Pencere), (Yerel.SimgeKayitli(s.Pencere, s.Kimlik) ? Dil.M("yes") : Dil.M("no")), s.Ipucu));
            sb.AppendLine();

            sb.AppendLine(Dil.M("=== Taskbars and displays ==="));
            Izleme.EkGorevCubuklari.TaniYaz(sb);
            sb.AppendLine();

            sb.AppendLine(@"=== HKCU\Control Panel\NotifyIconSettings ===");
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
            {
                if (k == null) sb.AppendLine(Dil.M("  key missing"));
                else
                    foreach (string ad in k.GetSubKeyNames().Take(300))
                    {
                        using var a = k.OpenSubKey(ad);
                        if (a == null) continue;
                        sb.Append($"  {ad}:");
                        foreach (string d in a.GetValueNames())
                        {
                            object v = a.GetValue(d);
                            string g = v is byte[] b ? Dil.M("<{0} bytes>", b.Length) : v?.ToString();
                            sb.Append($" {d}={g};");
                        }
                        sb.AppendLine();
                    }
            }
            sb.AppendLine();

            sb.AppendLine(Dil.M("=== Registry reader (Windows 11, experimental) ==="));
            var w11 = new KayitDefteriOkuyucu().Oku(out string u2);
            sb.AppendLine(Dil.M("{0} icons. Warning: {1}", w11.Count, u2));
            foreach (var s in w11)
                sb.AppendLine(Dil.M("  {0,-30} ID {1,-6} window {2:X8}  {3}", s.SurecAdi, s.Kimlik, s.Pencere.ToInt64(), s.Ipucu));

            Directory.CreateDirectory(Depo.Klasor);
            string yol = Path.Combine(Depo.Klasor, $"tani_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(yol, sb.ToString(), Encoding.UTF8);
            return yol;
        }
    }
}
