using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;
using TrayRevive.Cekirdek;
using TrayRevive.Izleme;

namespace TrayRevive.Arayuz
{
    /// <summary>Programın tepside yaşayan gövdesi: simge, menü, izleyici ve ana pencere.</summary>
    public sealed class TepsiUygulamasi : ApplicationContext
    {
        const string BASLANGIC_ANAHTARI = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string BASLANGIC_DEGERI = "TrayRevive";

        public Ayarlar Ayar { get; private set; }
        public AnlikGoruntu Goruntu { get; private set; }
        public Izleyici Izleyici { get; }

        readonly NotifyIcon simge;
        readonly ToolStripMenuItem windowsIleBaslat;
        AnaForm form;
        Action balonTiklaninca;
        readonly Timer ilkGoruntuZamanlayici = new Timer();

        public TepsiUygulamasi(bool pencereyiAc)
        {
            Ayar = Depo.AyarlariOku();
            Goruntu = Depo.GoruntuyuOku();
            // Menüler oluşturulmadan önce: Windows'un uygulama temasına göre menü çizicisi
            Tema.Baslat();
            Tema.Degisti += SimgeyiGuncelle;
            PencereYerleri.Baslat(Ayar, AyarlariKaydet);
            // Eski adla (Tepsi Koruyucu) kurulmuş sürümden kalanlar
            if (Gecis.AyarlariGuncelle(Ayar)) AyarlariKaydet();
            Gecis.BaslangicKaydiniTasi(BASLANGIC_DEGERI, $"\"{Application.ExecutablePath}\" /arka");

            var menu = new ContextMenuStrip();
            menu.Items.Add("Pencereyi aç", null, (s, e) => PencereyiGoster());
            menu.Items.Add("Anlık görüntü al", null, async (s, e) => await AnlikGoruntuAl(true));
            menu.Items.Add("Şimdi denetle", null, (s, e) => Izleyici.Uyandir());
            menu.Items.Add("Ayarlar...", null, async (s, e) =>
            {
                PencereyiGoster();
                try { await form.AyarlariAc(AyarlarForm.YOK_SAYILANLAR); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            });
            menu.Items.Add(new ToolStripSeparator());
            windowsIleBaslat = new ToolStripMenuItem("Windows ile başlat") { Checked = BaslangictaMi() };
            windowsIleBaslat.Click += (s, e) => BaslangiciAyarla(!windowsIleBaslat.Checked);
            menu.Items.Add(windowsIleBaslat);
            menu.Items.Add("Veri klasörünü aç", null, (s, e) => KlasoruAc());
            menu.Items.Add("Tanı dosyası oluştur", null, async (s, e) => await TaniOlustur());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Çıkış", null, (s, e) => Cik());

            Tema.TepsiMenusunuKaydet(menu);
            simge = new NotifyIcon
            {
                Icon = UygulamaSimgesi.Tepsi(Ayar.TepsiSimgesiAcikTema, Ayar.TepsiSimgesiKoyuTema),
                Text = "TrayRevive",
                ContextMenuStrip = menu,
                Visible = true
            };
            simge.DoubleClick += (s, e) => PencereyiGoster();
            simge.BalloonTipClicked += (s, e) => { balonTiklaninca?.Invoke(); balonTiklaninca = null; };

            Izleyici = new Izleyici(() => Ayar) { Goruntu = Goruntu };
            Izleyici.DurumDegisti += m => { simge.Text = Kisalt("TrayRevive: " + m, 127); form?.DurumYaz(m); };
            Izleyici.Karsilastirildi += satirlar => form?.SatirlariGoster(satirlar);
            Izleyici.YenidenBaslamaIslendi += RaporuGoster;
            Izleyici.YeniEksikler += eksikler =>
                Balon($"{eksikler.Count} uygulamanın simgesi eksik",
                      string.Join(", ", eksikler.Take(6)) + (eksikler.Count > 6 ? " ..." : ""),
                      ToolTipIcon.Warning, PencereyiGoster);
            Izleyici.Baslat();

            if (Goruntu == null) IlkGoruntuyuZamanla();
            if (pencereyiAc) PencereyiGoster();
        }

        static string Kisalt(string s, int n) => s.Length <= n ? s : s.Substring(0, n - 1) + "…";

        void Balon(string baslik, string metin, ToolTipIcon tur, Action tiklaninca = null)
        {
            balonTiklaninca = tiklaninca;
            simge.ShowBalloonTip(10000, baslik, string.IsNullOrEmpty(metin) ? " " : metin, tur);
        }

        void RaporuGoster(YenidenBaslamaRaporu r)
        {
            form?.RaporYaz(r);
            if (r.HalaEksikler.Count > 0)
                Balon($"Explorer yeniden başladı, {r.HalaEksikler.Count} simge geri gelmedi",
                      r.Neden + ". Ayrıntı için tıklayın.", ToolTipIcon.Warning, PencereyiGoster);
            else if (r.IletiyleGelenler.Count > 0)
                Balon("Explorer yeniden başladı",
                      $"{r.IletiyleGelenler.Count} simge yeniden başlatmadan geri getirildi. {r.Neden}.", ToolTipIcon.Info);
        }

        // ------------------------------------------------------------------ anlık görüntü

        void IlkGoruntuyuZamanla()
        {
            // Açılışta başlayan uygulamalar simgelerini eklesin diye bilgisayar açıldıktan sonra beklenir
            long acikKalma = Environment.TickCount64 / 1000;
            long kalan = Math.Max(5, Ayar.IlkGoruntuBeklemesiSn - acikKalma);
            Gunluk.Yaz($"Anlık görüntü yok; {kalan} saniye sonra ilk görüntü alınacak");
            ilkGoruntuZamanlayici.Interval = (int)(kalan * 1000);
            ilkGoruntuZamanlayici.Tick += async (s, e) =>
            {
                ilkGoruntuZamanlayici.Stop();
                if (Goruntu == null) await AnlikGoruntuAl(false);
            };
            ilkGoruntuZamanlayici.Start();
        }

        /// <summary>
        /// Tepsinin o anki hâlini kaydeder. Eski görüntüde olup şu an tepside olmayan uygulamalar varsa
        /// (soruluyorsa) korunup korunmayacakları sorulur.
        /// </summary>
        public async Task AnlikGoruntuAl(bool sor)
        {
            var tepsi = await Izleyici.OkuAsync();
            if (tepsi.Count == 0)
            {
                if (sor) MessageBox.Show("Tepsi okunamadı; görev çubuğu yanıt vermiyor olabilir.", "TrayRevive",
                                         MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            var yeni = await Task.Run(() => new AnlikGoruntu
            {
                Zaman = DateTime.Now,
                Okuyucu = Izleyici.Okuyucu?.Ad,
                Simgeler = tepsi.Where(t => !Ayar.YokSayiliyorMu(t.SurecAdi)).Select(Surecler.KayitOlustur).ToList()
            });

            if (sor)
            {
                // Kalacakları ve çıkarılacakları kullanıcı ara ekranda seçer
                var oncekiler = Goruntu?.Simgeler ?? new List<KayitliSimge>();
                var simdikiSurecler = new HashSet<string>(yeni.Simgeler.Select(k => k.SurecAdi), StringComparer.OrdinalIgnoreCase);
                var disarida = oncekiler.Where(k => !simdikiSurecler.Contains(k.SurecAdi)).ToList();
                // Yok sayılanlar ekranda gösterilmez ama kayıtları korunur; yok sayma kaldırılınca izleme kaldığı yerden sürer
                var gizliKalanlar = disarida.Where(k => Ayar.YokSayiliyorMu(k.SurecAdi)).ToList();
                disarida = disarida.Except(gizliKalanlar).ToList();
                var oncekiSurecler = Goruntu == null ? null
                    : new HashSet<string>(oncekiler.Select(k => k.SurecAdi), StringComparer.OrdinalIgnoreCase);

                using var secim = new AnlikGoruntuForm(yeni.Simgeler, disarida, oncekiSurecler);
                IWin32Window sahip = form != null && !form.IsDisposed && form.Visible ? form : null;
                if (secim.ShowDialog(sahip) != DialogResult.OK) return;

                var cikarilanlar = yeni.Simgeler.Concat(disarida).Except(secim.Secilenler)
                                       .Select(k => k.Anahtar).ToList();
                yeni.Simgeler = secim.Secilenler.Concat(gizliKalanlar).ToList();
                if (cikarilanlar.Count > 0) Gunluk.Yaz("Anlık görüntüden çıkarılan: " + string.Join(", ", cikarilanlar));
            }

            Goruntu = yeni;
            Izleyici.Goruntu = yeni;
            Depo.GoruntuyuYaz(yeni);
            Gunluk.Yaz($"Anlık görüntü alındı: {yeni.Simgeler.Count} simge ({yeni.Okuyucu})");
            Balon("Anlık görüntü alındı", $"{yeni.Simgeler.Count} simge kaydedildi.", ToolTipIcon.Info);
            form?.GoruntuBilgisiniYaz();
            Izleyici.Uyandir();
        }

        public void AyarlariKaydet() => Depo.AyarlariYaz(Ayar);

        /// <summary>Tepsi simgesini görev çubuğu temasına ve seçilen renk takımına göre yeniden yükler.</summary>
        public void SimgeyiGuncelle()
        {
            Tema.SecimiGuncelle(Ayar.Tema);
            var eski = simge.Icon;
            simge.Icon = UygulamaSimgesi.Tepsi(Ayar.TepsiSimgesiAcikTema, Ayar.TepsiSimgesiKoyuTema);
            eski?.Dispose();
        }

        // ------------------------------------------------------------------ menü işleri

        public void PencereyiGoster()
        {
            if (form == null || form.IsDisposed) form = new AnaForm(this);
            form.Show();
            if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
            form.Activate();
            _ = form.Yenile();
        }

        static bool BaslangictaMi()
        {
            using var k = Registry.CurrentUser.OpenSubKey(BASLANGIC_ANAHTARI);
            return k?.GetValue(BASLANGIC_DEGERI) != null;
        }

        void BaslangiciAyarla(bool ac)
        {
            using var k = Registry.CurrentUser.CreateSubKey(BASLANGIC_ANAHTARI);
            if (ac) k.SetValue(BASLANGIC_DEGERI, $"\"{Application.ExecutablePath}\" /arka");
            else k.DeleteValue(BASLANGIC_DEGERI, false);
            windowsIleBaslat.Checked = BaslangictaMi();
        }

        public static void KlasoruAc()
        {
            System.IO.Directory.CreateDirectory(Depo.Klasor);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Depo.Klasor}\"") { UseShellExecute = false });
        }

        public static void GunluguAc()
        {
            if (!System.IO.File.Exists(Gunluk.Yol)) Gunluk.Yaz("Günlük oluşturuldu");
            Process.Start(new ProcessStartInfo(Gunluk.Yol) { UseShellExecute = true });
        }

        async Task TaniOlustur()
        {
            string yol = await Task.Run(Tani.Olustur);
            Process.Start(new ProcessStartInfo(yol) { UseShellExecute = true });
        }

        /// <summary>Kendini yeniden başlatır (pencerelerin teması yalnızca açılışta ayarlanabildiği için).</summary>
        public void KendiniYenidenBaslat()
        {
            bool pencereAcik = form != null && !form.IsDisposed && form.Visible;
            Gunluk.Yaz("Tema değişikliği için program yeniden başlatılıyor");
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/yeniden" + (pencereAcik ? "" : " /arka"))
                { UseShellExecute = false });
            }
            catch (Exception e)
            {
                MessageBox.Show("Program yeniden başlatılamadı: " + e.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cik();
        }

        void Cik()
        {
            Gunluk.Yaz("Program kapatıldı");
            Tema.Degisti -= SimgeyiGuncelle;
            Tema.Durdur();
            Izleyici.Dispose();
            simge.Visible = false;
            simge.Dispose();
            form?.KapatmayaIzinVer();
            form?.Close();
            ExitThread();
        }
    }
}
