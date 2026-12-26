using System;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using TrayRevive.Arayuz;
using TrayRevive.Cekirdek;

namespace TrayRevive
{
    internal static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            // Yönetici yetkisiyle açılan yardımcı kopya: tek işi yapıp çıkar, tek kopya kilidine takılmamalı
            if (args.Length > 0 && string.Equals(args[0], Yonetici.ANAHTAR, StringComparison.OrdinalIgnoreCase))
                return Yonetici.YardimciOlarakCalis(args);

            // /yeniden: program kendini yeniden başlatıyor (tema değişince); eski kopyanın kapanması beklenir
            bool yeniden = args.Any(a => string.Equals(a, "/yeniden", StringComparison.OrdinalIgnoreCase));
            using var tekKopya = new Mutex(true, @"Local\TrayRevive", out bool ilk);
            if (!ilk && yeniden)
            {
                try { ilk = tekKopya.WaitOne(TimeSpan.FromSeconds(15)); }
                catch (AbandonedMutexException) { ilk = true; }   // eski kopya kilidi bırakmadan kapandı; kilit artık bizde
            }
            if (!ilk)
            {
                MessageBox.Show("TrayRevive zaten çalışıyor. Tepsideki simgesine çift tıklayarak pencereyi açabilirsiniz.",
                                "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return 0;
            }

            // 0.5.0'dan önceki ad: Tepsi Koruyucu. İkisi birlikte çalışırsa aynı uygulamaları birlikte yeniden başlatabilir.
            if (Gecis.EskiSurumCalisiyor())
            {
                MessageBox.Show("Tepsi Koruyucu (bu programın eski adıyla sürümü) çalışıyor. İkisi birlikte aynı uygulamaları " +
                                "yeniden başlatmaya kalkabilir.\n\nÖnce Tepsi Koruyucu'yu tepsi menüsünden Çıkış ile kapatın, " +
                                "sonra TrayRevive'ı yeniden açın. Ayarlarınız ve anlık görüntünüz ilk açılışta taşınır.",
                                "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return 0;
            }
            // Günlüğe ilk satır yazılmadan önce: eski veri klasörünün içeriği yeni klasöre kopyalanır
            Gecis.VerileriTasi();

            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // İlk pencereden önce: açık ya da koyu kip yalnızca burada ayarlanabilir
            Tema.PencereleriAyarla(Depo.AyarlariOku().Tema);
            Application.ThreadException += (s, e) => Gunluk.Yaz("Beklenmeyen hata: " + e.Exception);
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Gunluk.Yaz("Beklenmeyen hata: " + e.ExceptionObject);

            // /arka: Windows açılışında pencere göstermeden tepside başla
            bool arka = args.Any(a => string.Equals(a, "/arka", StringComparison.OrdinalIgnoreCase));
            Gunluk.Yaz("Program başladı" + (arka ? " (arka planda)" : ""));
            Application.Run(new TepsiUygulamasi(!arka));
            return 0;
        }
    }
}
