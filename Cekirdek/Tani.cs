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
            sb.AppendLine($"TrayRevive tanı dosyası, {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
            sb.AppendLine($"Windows: {Environment.OSVersion.VersionString}, derleme {Environment.OSVersion.Version.Build}");
            IntPtr gc = Yerel.GorevCubugu();
            sb.AppendLine($"Görev çubuğu: {gc}, süreç {Yerel.PencereSureci(gc)}, yanıt veriyor: {Yerel.YanitVeriyor(gc, 3000)}");
            sb.AppendLine($"Seçilen okuyucu: {OkuyucuSecici.Sec().Ad}");
            sb.AppendLine();

            sb.AppendLine("=== Araç çubuğu okuyucusu (Windows 10) ===");
            var w10 = new AracCubuguOkuyucu().Oku(out string u1);
            sb.AppendLine($"{w10.Count} simge. Uyarı: {u1}");
            sb.AppendLine("Son sütun: aynı (pencere, kimlik) için Shell_NotifyIconGetRect sonucu. Taşma alanındaki");
            sb.AppendLine("simgelerde de 'evet' çıkıyorsa Windows 11 okuyucusunun yoklama yöntemi gizli simgeleri de görür.");
            foreach (var s in w10)
                sb.AppendLine($"  {s.Alan,-8} {(s.Gizli ? "gizli" : ""),-6} {s.SurecAdi,-30} kimlik {s.Kimlik,-6} pencere {s.Pencere.ToInt64():X8} " +
                              $"sınıf {Yerel.PencereSinifi(s.Pencere),-30} GetRect: {(Yerel.SimgeKayitli(s.Pencere, s.Kimlik) ? "evet" : "hayır")}  {s.Ipucu}");
            sb.AppendLine();

            sb.AppendLine("=== Görev çubukları ve ekranlar ===");
            Izleme.EkGorevCubuklari.TaniYaz(sb);
            sb.AppendLine();

            sb.AppendLine(@"=== HKCU\Control Panel\NotifyIconSettings ===");
            using (var k = Registry.CurrentUser.OpenSubKey(@"Control Panel\NotifyIconSettings"))
            {
                if (k == null) sb.AppendLine("  anahtar yok");
                else
                    foreach (string ad in k.GetSubKeyNames().Take(300))
                    {
                        using var a = k.OpenSubKey(ad);
                        if (a == null) continue;
                        sb.Append($"  {ad}:");
                        foreach (string d in a.GetValueNames())
                        {
                            object v = a.GetValue(d);
                            string g = v is byte[] b ? $"<{b.Length} bayt>" : v?.ToString();
                            sb.Append($" {d}={g};");
                        }
                        sb.AppendLine();
                    }
            }
            sb.AppendLine();

            sb.AppendLine("=== Kayıt defteri okuyucusu (Windows 11, deneysel) ===");
            var w11 = new KayitDefteriOkuyucu().Oku(out string u2);
            sb.AppendLine($"{w11.Count} simge. Uyarı: {u2}");
            foreach (var s in w11)
                sb.AppendLine($"  {s.SurecAdi,-30} kimlik {s.Kimlik,-6} pencere {s.Pencere.ToInt64():X8}  {s.Ipucu}");

            Directory.CreateDirectory(Depo.Klasor);
            string yol = Path.Combine(Depo.Klasor, $"tani_{DateTime.Now:yyyyMMdd_HHmmss}.txt");
            File.WriteAllText(yol, sb.ToString(), Encoding.UTF8);
            return yol;
        }
    }
}
