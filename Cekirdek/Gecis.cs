using System;
using System.IO;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace TrayRevive.Cekirdek
{
    /// <summary>
    /// Program 0.5.0'da "Tepsi Koruyucu" (TepsiKoruyucu.exe) adından TrayRevive adına geçti. Bu sınıf eski
    /// sürümün verilerini ve açılış kaydını yeni ada taşır. Hiçbir eski dosya silinmez: eski veri klasörü
    /// yerinde kalır, içine taşındığını anlatan bir not yazılır.
    /// </summary>
    public static class Gecis
    {
        public const string ESKI_AD = "TepsiKoruyucu";
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ONAY = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

        static string EskiKlasor =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), ESKI_AD);

        /// <summary>Eski sürüm şu an çalışıyor mu (kendi tek kopya kilidine bakılır).</summary>
        public static bool EskiSurumCalisiyor()
        {
            if (!Mutex.TryOpenExisting(@"Local\" + ESKI_AD, out var m)) return false;
            m.Dispose();
            return true;
        }

        /// <summary>
        /// Yeni veri klasöründe ayar ya da anlık görüntü yoksa eski klasördeki dosyaları oraya kopyalar.
        /// Günlüğe ilk satır yazılmadan önce çağrılmalı; yoksa yeni klasörde oluşan günlük dosyası kopyalanacak
        /// günlüğün yerini alır.
        /// </summary>
        public static void VerileriTasi()
        {
            string yeni = Depo.Klasor;
            try
            {
                if (!Directory.Exists(EskiKlasor)) return;
                if (File.Exists(Path.Combine(yeni, "ayarlar.json")) || File.Exists(Path.Combine(yeni, "anlik_goruntu.json"))) return;
                Directory.CreateDirectory(yeni);
                int sayi = 0;
                foreach (string f in Directory.GetFiles(EskiKlasor))
                {
                    string hedef = Path.Combine(yeni, Path.GetFileName(f));
                    if (File.Exists(hedef)) continue;
                    File.Copy(f, hedef);
                    sayi++;
                }
                File.WriteAllText(Path.Combine(EskiKlasor, "TASINDI.txt"),
                    Dil.M("The files in this folder were copied by TrayRevive on {0:yyyy-MM-dd HH:mm} to{1}{2}{3}TrayRevive now uses that folder; you can delete this one.{4}", DateTime.Now, Environment.NewLine, yeni, Environment.NewLine, Environment.NewLine),
                    Encoding.UTF8);
                Gunluk.Yaz(Dil.M("Tepsi Koruyucu data copied: {0} files, {1} -> {2}. The old folder was left in place.", sayi, EskiKlasor, yeni));
            }
            catch (Exception e) { Gunluk.Yaz(Dil.M("Could not copy Tepsi Koruyucu data: ") + e.Message); }
        }

        /// <summary>Eski adın kendini yok sayan girdisi varsa yenisini ekler. Değişiklik olduysa true.</summary>
        public static bool AyarlariGuncelle(Ayarlar a)
        {
            if (!a.YokSayiliyorMu(ESKI_AD) || a.YokSayiliyorMu("TrayRevive")) return false;
            Ayarlar.Ayarla(a.YokSayilanlar, "TrayRevive", true);
            return true;
        }

        /// <summary>
        /// Eski Run kaydını yeni adla yeniden yazar. Eski kayıt Görev Yöneticisi'nde devre dışı bırakılmışsa
        /// yenisi eklenmez; kullanıcı açılışta başlamasını istememiş demektir.
        /// </summary>
        public static void BaslangicKaydiniTasi(string yeniAd, string komut)
        {
            try
            {
                using var run = Registry.CurrentUser.OpenSubKey(RUN, true);
                if (run?.GetValue(ESKI_AD) == null) return;
                bool devreDisi;
                using (var onay = Registry.CurrentUser.OpenSubKey(ONAY))
                    devreDisi = onay?.GetValue(ESKI_AD) is byte[] b && b.Length > 0 && (b[0] & 1) != 0;

                run.DeleteValue(ESKI_AD, false);
                using (var onay = Registry.CurrentUser.OpenSubKey(ONAY, true)) onay?.DeleteValue(ESKI_AD, false);
                if (devreDisi)
                {
                    Gunluk.Yaz(Dil.M("The Tepsi Koruyucu startup entry was disabled in Task Manager; it was removed and no new one was added"));
                    return;
                }
                if (run.GetValue(yeniAd) == null) run.SetValue(yeniAd, komut);
                Gunluk.Yaz(Dil.M("Startup entry moved from Tepsi Koruyucu to {0}: {1}", yeniAd, komut));
            }
            catch (Exception e) { Gunluk.Yaz(Dil.M("Could not move the startup entry: ") + e.Message); }
        }
    }
}
