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
            menu.Items.Add(Dil.M("Open window"), null, (s, e) => PencereyiGoster());
            menu.Items.Add(Dil.M("Take snapshot"), null, async (s, e) => await AnlikGoruntuAl(true));
            menu.Items.Add(Dil.M("Check now"), null, (s, e) => Izleyici.Uyandir());
            menu.Items.Add(Dil.M("Settings..."), null, async (s, e) =>
            {
                PencereyiGoster();
                try { await form.AyarlariAc(AyarlarForm.YOK_SAYILANLAR); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            });
            menu.Items.Add(new ToolStripSeparator());
            windowsIleBaslat = new ToolStripMenuItem(Dil.M("Start with Windows")) { Checked = BaslangictaMi() };
            windowsIleBaslat.Click += (s, e) => BaslangiciAyarla(!windowsIleBaslat.Checked);
            menu.Items.Add(windowsIleBaslat);
            menu.Items.Add(Dil.M("Open data folder"), null, (s, e) => KlasoruAc());
            menu.Items.Add(Dil.M("Create diagnostics file"), null, async (s, e) => await TaniOlustur());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Dil.M("Exit"), null, (s, e) => Cik());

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
                Balon(Dil.M("{0} apps have a missing icon", eksikler.Count),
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
                Balon(Dil.M("Explorer restarted, {0} icons did not come back", r.HalaEksikler.Count),
                      r.Neden + Dil.M(". Click for details."), ToolTipIcon.Warning, PencereyiGoster);
            else if (r.IletiyleGelenler.Count > 0)
                Balon(Dil.M("Explorer restarted"),
                      Dil.M("{0} icons came back without restarting the apps. {1}.", r.IletiyleGelenler.Count, r.Neden), ToolTipIcon.Info);
        }

        // ------------------------------------------------------------------ anlık görüntü

        void IlkGoruntuyuZamanla()
        {
            // Açılışta başlayan uygulamalar simgelerini eklesin diye bilgisayar açıldıktan sonra beklenir
            long acikKalma = Environment.TickCount64 / 1000;
            long kalan = Math.Max(5, Ayar.IlkGoruntuBeklemesiSn - acikKalma);
            Gunluk.Yaz(Dil.M("No snapshot; the first snapshot will be taken in {0} seconds", kalan));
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
                if (sor) MessageBox.Show(Dil.M("Could not read the tray; the taskbar may not be responding."), "TrayRevive",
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
                if (cikarilanlar.Count > 0) Gunluk.Yaz(Dil.M("Removed from the snapshot: ") + string.Join(", ", cikarilanlar));
            }

            Goruntu = yeni;
            Izleyici.Goruntu = yeni;
            Depo.GoruntuyuYaz(yeni);
            Gunluk.Yaz(Dil.M("Snapshot taken: {0} icons ({1})", yeni.Simgeler.Count, yeni.Okuyucu));
            Balon(Dil.M("Snapshot taken"), Dil.M("{0} icons saved.", yeni.Simgeler.Count), ToolTipIcon.Info);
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
            if (!System.IO.File.Exists(Gunluk.Yol)) Gunluk.Yaz(Dil.M("Log created"));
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
            Gunluk.Yaz(Dil.M("Restarting the program to apply the new settings"));
            try
            {
                Process.Start(new ProcessStartInfo(Application.ExecutablePath, "/yeniden" + (pencereAcik ? "" : " /arka"))
                { UseShellExecute = false });
            }
            catch (Exception e)
            {
                MessageBox.Show(Dil.M("Could not restart the program: ") + e.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }
            Cik();
        }

        void Cik()
        {
            Gunluk.Yaz(Dil.M("Program closed"));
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
