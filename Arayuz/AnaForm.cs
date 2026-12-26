using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TrayRevive.Cekirdek;
using TrayRevive.Izleme;

namespace TrayRevive.Arayuz
{
    /// <summary>Anlık görüntü ile tepsinin karşılaştırması, işaretleme ve onarım işlemleri.</summary>
    public sealed class AnaForm : Form
    {
        readonly TepsiUygulamasi uyg;
        readonly Label goruntuBilgisi = new Label { AutoSize = true, Padding = new Padding(0, 4, 0, 4) };
        readonly Label durum = new Label { AutoSize = true, ForeColor = SystemColors.GrayText };
        readonly TextBox rapor = new TextBox
        {
            Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
            Font = new Font(FontFamily.GenericMonospace, 9f)
        };
        readonly DataGridView izgara = new DataGridView();
        readonly CheckBox tepsidekileriGoster = new CheckBox { Text = Dil.M("Also show apps that are in the tray"), AutoSize = true, Checked = true };
        readonly List<Button> islemDugmeleri = new List<Button>();
        readonly Dictionary<string, Image> simgeOnbellegi = new Dictionary<string, Image>(StringComparer.OrdinalIgnoreCase);
        readonly ToolTip ipucu = new ToolTip { AutoPopDelay = 20000 };
        List<KarsilastirmaSatiri> sonSatirlar = new List<KarsilastirmaSatiri>();
        bool kapatmaIzni;
        bool dolduruluyor;
        bool mesgul;

        // Üst menüdeki ve sağ tık menüsündeki işlem öğeleri
        ToolStripMenuItem umIleti, umYeniden, umBaslat, umSirali;
        Button siraliDugme;
        CancellationTokenSource siraliIptal;   // sıralı başlatma sürerken dolu
        ToolStripMenuItem smIleti, smYeniden, smBaslat, smKorumali, smYonetici, smYokSay;

        static string ILETI_ACIKLAMA =>
            Dil.M("Sends the TaskbarCreated message, which Explorer broadcasts when it restarts, to the app's windows without closing the app. An app that handles this message adds its icon back to the tray. Nothing changes for an app that ignores it; that app has to be restarted. A message cannot be sent with normal rights to an app running as administrator; TrayRevive then offers to send it with administrator approval.");
        static string YENIDEN_ACIKLAMA =>
            Dil.M("Closes the app and opens it again with the command line from the snapshot. A close message is sent first; if the app does not close, it is ended. Not applied to protected apps. If the app runs as administrator or is marked for it, Windows asks for administrator approval.");
        static string BASLAT_ACIKLAMA =>
            Dil.M("Starts an app that is not running, with the command line from the snapshot. Not applied to protected apps. If the app is marked to run as administrator, Windows asks for administrator approval.");
        static string SIRALI_ACIKLAMA =>
            Dil.M("Starts every app from the snapshot that is not running (except protected ones), one at a time. Before each app it waits for total CPU usage to fall below the threshold; the threshold and timings are in Settings > Timings. While it runs, the button becomes Stop.");
        static string YONETICI_ACIKLAMA =>
            Dil.M("Start and Restart open this app with administrator rights; Windows asks for administrator approval (UAC) each time. For apps that need administrator rights (a normal start fails with error 740). Not applied to Store apps.");

        public AnaForm(TepsiUygulamasi uyg)
        {
            this.uyg = uyg;
            Text = "TrayRevive";
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(700, 400);
            PencereYerleri.Bagla(this, "AnaPencere", new Size(1100, 650));
            Icon = UygulamaSimgesi.Pencere();
            Tema.BaslikCubugu(this);

            var menu = UstMenuyuKur();

            var dugmeler = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Fill, WrapContents = true };
            Dugme(dugmeler, Dil.M("Refresh"), async () => await Yenile(), false);
            Dugme(dugmeler, Dil.M("Take snapshot"), async () => { await uyg.AnlikGoruntuAl(true); await Yenile(); }, false);
            ipucu.SetToolTip(Dugme(dugmeler, Dil.M("Send icon message"), IletiGonder, true), ILETI_ACIKLAMA);
            // İşlem düğmelerinden ayrı tutulur: sürerken Durdur olarak etkin kalmalı
            siraliDugme = Dugme(dugmeler, Dil.M("Start missing apps"), SiraliBaslatVeyaDurdur, false);
            ipucu.SetToolTip(siraliDugme, SIRALI_ACIKLAMA);
            tepsidekileriGoster.Margin = new Padding(12, 8, 3, 3);
            tepsidekileriGoster.CheckedChanged += (s, e) => SatirlariGoster(sonSatirlar);
            dugmeler.Controls.Add(tepsidekileriGoster);
            var sagTikNotu = new Label
            {
                Text = Dil.M("Right-click a row to restart or start an app."),
                AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(12, 9, 3, 3)
            };
            dugmeler.Controls.Add(sagTikNotu);

            IzgarayiKur();
            PencereYerleri.SutunlariBagla(this, izgara);
            SatirMenusunuKur();

            var bolme = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            bolme.Panel1.Controls.Add(izgara);
            bolme.Panel2.Controls.Add(rapor);

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            // Sütun pencere genişliğinde kalsın; kural verilmezse uzun bir metin sütunu pencereden taşırır
            ana.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(goruntuBilgisi, 0, 0);
            ana.Controls.Add(dugmeler, 0, 1);
            ana.Controls.Add(bolme, 0, 2);
            ana.Controls.Add(durum, 0, 3);
            Controls.Add(ana);
            Controls.Add(menu);   // en son eklenen önce yerleşir: menü en üstte, tablo kalan alanda
            MainMenuStrip = menu;
            ustMenu = menu;

            Shown += (s, e) =>
            {
                MenuYazisiniEsitle();
                bolme.SplitterDistance = (int)(bolme.Height * 0.72);
                GoruntuBilgisiniYaz();
            };
            Gunluk.Yazildi += GunlukSatiri;
            FormClosed += (s, e) => Gunluk.Yazildi -= GunlukSatiri;
        }

        async void Calistir(Func<Task> is_)
        {
            try { await is_(); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        Button Dugme(FlowLayoutPanel p, string metin, Func<Task> is_, bool islem)
        {
            var b = new Button { Text = metin, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
            b.Click += (s, e) => Calistir(is_);
            p.Controls.Add(b);
            if (islem) islemDugmeleri.Add(b);
            return b;
        }

        ToolStripMenuItem Oge(string metin, Func<Task> is_, string aciklama = null, Keys kisayol = Keys.None)
        {
            var o = new ToolStripMenuItem(metin) { ToolTipText = aciklama, ShortcutKeys = kisayol };
            o.Click += (s, e) => Calistir(is_);
            return o;
        }

        static Task Hemen(Action a) { a(); return Task.CompletedTask; }

        MenuStrip UstMenuyuKur()
        {
            var menu = new MenuStrip { ShowItemToolTips = true };

            var dosya = new ToolStripMenuItem(Dil.M("File"));
            dosya.DropDownItems.Add(Oge(Dil.M("Take snapshot"), async () => { await uyg.AnlikGoruntuAl(true); await Yenile(); }));
            dosya.DropDownItems.Add(new ToolStripSeparator());
            dosya.DropDownItems.Add(Oge(Dil.M("Open log"), () => Hemen(TepsiUygulamasi.GunluguAc)));
            dosya.DropDownItems.Add(Oge(Dil.M("Open data folder"), () => Hemen(TepsiUygulamasi.KlasoruAc)));
            dosya.DropDownItems.Add(new ToolStripSeparator());
            dosya.DropDownItems.Add(Oge(Dil.M("Close window"), () => Hemen(Close),
                Dil.M("The program keeps running in the tray. Exit is in the tray menu.")));

            var islemler = new ToolStripMenuItem(Dil.M("Actions"));
            umIleti = Oge(Dil.M("Send icon message"), IletiGonder, ILETI_ACIKLAMA);
            umYeniden = Oge(Dil.M("Restart"), YenidenBaslat, YENIDEN_ACIKLAMA);
            umBaslat = Oge(Dil.M("Start"), Baslat, BASLAT_ACIKLAMA);
            islemler.DropDownItems.Add(Oge(Dil.M("Refresh"), Yenile, null, Keys.F5));
            islemler.DropDownItems.Add(new ToolStripSeparator());
            umSirali = Oge(Dil.M("Start missing apps"), SiraliBaslatVeyaDurdur, SIRALI_ACIKLAMA);
            islemler.DropDownItems.AddRange(new ToolStripItem[] { umIleti, umYeniden, umBaslat, new ToolStripSeparator(), umSirali });
            islemler.DropDownOpening += (s, e) =>
            {
                IslemOgeleriniGuncelle(SeciliSatirlar(), umIleti, umYeniden, umBaslat);
                umSirali.Text = siraliIptal != null ? Dil.M("Stop sequential start") : Dil.M("Start missing apps");
                umSirali.Enabled = siraliIptal != null ? !siraliIptal.IsCancellationRequested : !mesgul;
            };

            var ayarlar = new ToolStripMenuItem(Dil.M("Settings"));
            ayarlar.DropDownItems.Add(Oge(Dil.M("Ignored apps..."), () => AyarlariAc(AyarlarForm.YOK_SAYILANLAR),
                Dil.M("Apps that are not watched. They do not appear in the list, so they are restored from here.")));
            ayarlar.DropDownItems.Add(Oge(Dil.M("Protected apps..."), () => AyarlariAc(AyarlarForm.KORUMALILAR)));
            ayarlar.DropDownItems.Add(Oge(Dil.M("Apps run as administrator..."), () => AyarlariAc(AyarlarForm.YONETICI)));
            ayarlar.DropDownItems.Add(Oge(Dil.M("Timings and behavior..."), () => AyarlariAc(AyarlarForm.SURELER)));
            ayarlar.DropDownItems.Add(Oge(Dil.M("Appearance..."), () => AyarlariAc(AyarlarForm.GORUNUM),
                Dil.M("Tray icon color for a light and a dark taskbar.")));

            // Açılır listesi yok: tek tıkla Hakkında penceresini açar
            var hakkinda = new ToolStripMenuItem(Dil.M("About"));
            hakkinda.Click += (s, e) => { using var f = new HakkindaForm(); f.ShowDialog(this); };

            foreach (var m in new[] { dosya, islemler, ayarlar }) m.DropDown.ShowItemToolTips = true;
            menu.Items.AddRange(new ToolStripItem[] { dosya, islemler, ayarlar, hakkinda });
            return menu;
        }

        MenuStrip ustMenu;

        /// <summary>
        /// Menülerin yazısını pencerenin yazısına eşitler. MenuStrip kendi yazı tipini ilk ekranın (birincil ekran)
        /// ölçeğiyle kurar ve pencere başka ölçekteki bir ekranda açılınca bunu düzeltmiyor; menü ya iri ya da ufak
        /// kalıyor. Pencerenin yazısı her ekranda doğru ölçeklendiği için menü ona bağlanır.
        /// </summary>
        void MenuYazisiniEsitle()
        {
            if (ustMenu != null && !ustMenu.Font.Equals(Font)) ustMenu.Font = Font;
        }

        /// <summary>
        /// Sağ tık menüsünün yazısını, açılınca pencerenin yazısıyla aynı boyda olacak biçimde ayarlar. ContextMenuStrip
        /// görünür olduktan sonra ekranın ölçeği kendi DeviceDpi değerinden farklıysa penceresini yeniden kurar ve
        /// yazısını iki ölçeğin oranıyla çarpar. Pencerenin zaten ölçeklenmiş yazısı doğrudan verilirse yazı ikinci kez
        /// ölçeklenir (150% birincil ekrandan 100% ekrana: 9 -> 6 -> 4 punto). Bu yüzden yazı menünün o anki DeviceDpi
        /// değerine göre verilir; ölçekler aynıysa oran 1'dir.
        /// </summary>
        void SagTikYazisiniHazirla(ContextMenuStrip m)
        {
            float boy = Font.Size * m.DeviceDpi / DeviceDpi;
            if (sagTikYazisiVerildi && Math.Abs(m.Font.Size - boy) < 0.05f) return;
            m.Font = new Font(Font.FontFamily, boy, Font.Style, Font.Unit);
            sagTikYazisiVerildi = true;
        }

        bool sagTikYazisiVerildi;

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            // Alt denetimler kendi ölçeklemelerini ana pencereden sonra yapıyor; eşitleme onlardan sonraya bırakılır
            if (IsHandleCreated) BeginInvoke(new Action(MenuYazisiniEsitle));
        }

        void SatirMenusunuKur()
        {
            var m = new ContextMenuStrip { ShowItemToolTips = true };
            m.Opening += (s, e) => SagTikYazisiniHazirla(m);
            smYeniden = Oge(Dil.M("Restart"), YenidenBaslat, YENIDEN_ACIKLAMA);
            smBaslat = Oge(Dil.M("Start"), Baslat, BASLAT_ACIKLAMA);
            smIleti = Oge(Dil.M("Send icon message"), IletiGonder, ILETI_ACIKLAMA);
            smKorumali = new ToolStripMenuItem(Dil.M("Protected"))
            {
                ToolTipText = Dil.M("Not closed and reopened, not started when it is not running; only the icon message can be sent.")
            };
            smKorumali.Click += (s, e) => IsaretleriDegistir(uyg.Ayar.Korumalilar, Dil.M("protected"), !smKorumali.Checked);
            smYonetici = new ToolStripMenuItem(Dil.M("Run as administrator")) { ToolTipText = YONETICI_ACIKLAMA };
            smYonetici.Click += (s, e) =>
                IsaretleriDegistir(uyg.Ayar.YoneticiIleBaslatilanlar, Dil.M("run as administrator"), !smYonetici.Checked);
            smYokSay = new ToolStripMenuItem(Dil.M("Ignore"))
            {
                ToolTipText = Dil.M("The app is no longer watched and leaves the list. To undo: Settings > Ignored apps.")
            };
            smYokSay.Click += (s, e) => IsaretleriDegistir(uyg.Ayar.YokSayilanlar, Dil.M("ignored"), true);
            m.Items.AddRange(new ToolStripItem[] { smYeniden, smBaslat, smIleti, new ToolStripSeparator(), smKorumali, smYonetici, smYokSay });

            m.Opening += (s, e) =>
            {
                var secili = SeciliSatirlar();
                if (secili.Count == 0) { e.Cancel = true; return; }
                IslemOgeleriniGuncelle(secili, smIleti, smYeniden, smBaslat);
                var adlar = secili.Select(x => x.SurecAdi).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                string sayi = adlar.Count > 1 ? $" ({adlar.Count})" : "";
                smKorumali.Text = Dil.M("Protected") + sayi;
                smKorumali.Checked = adlar.All(uyg.Ayar.KorumaliMi);
                smKorumali.Enabled = !mesgul;
                smYonetici.Text = Dil.M("Run as administrator") + sayi;
                smYonetici.Checked = adlar.All(uyg.Ayar.YoneticiIleMi);
                // Görüntüde kaydı olmayan (yeni) ve Mağaza uygulamaları başlatılmadığı ya da yükseltilmediği için işaretlenmez
                smYonetici.Enabled = !mesgul && secili.All(x => Yonetici.Uygun(x.Kayit));
                smYokSay.Text = Dil.M("Ignore") + sayi;
                smYokSay.Enabled = !mesgul;
            };

            // Sağ tıklanan satır seçili değilse yalnızca onu seç; boş alana sağ tıklanırsa menü açılmasın
            izgara.MouseDown += (s, e) =>
            {
                if (e.Button != MouseButtons.Right) return;
                var h = izgara.HitTest(e.X, e.Y);
                if (h.RowIndex < 0) { izgara.ClearSelection(); return; }
                var r = izgara.Rows[h.RowIndex];
                if (!r.Selected)
                {
                    izgara.ClearSelection();
                    izgara.CurrentCell = r.Cells["Uygulama"];
                    r.Selected = true;
                }
            };
            izgara.ContextMenuStrip = m;
        }

        /// <summary>İşlem öğelerini seçime göre etkinleştirir; uygun satır sayısını metne ekler.</summary>
        void IslemOgeleriniGuncelle(List<KarsilastirmaSatiri> secili, ToolStripMenuItem ileti, ToolStripMenuItem yeniden, ToolStripMenuItem baslat)
        {
            var a = uyg.Ayar;
            int eksik = secili.Count(s => s.Durum == SimgeDurumu.Eksik && s.Kayit != null);
            int eksikKorumasiz = secili.Count(s => s.Durum == SimgeDurumu.Eksik && s.Kayit != null && !a.KorumaliMi(s.SurecAdi));
            int calismayan = secili.Count(s => s.Durum == SimgeDurumu.Calismiyor && s.Kayit != null);
            int calismayanKorumasiz = secili.Count(s => s.Durum == SimgeDurumu.Calismiyor && s.Kayit != null && !a.KorumaliMi(s.SurecAdi));

            static string Say(string m, int n) => n > 1 ? $"{m} ({n})" : m;
            ileti.Text = Say(Dil.M("Send icon message"), eksik);
            ileti.Enabled = !mesgul && eksik > 0;
            yeniden.Text = Say(Dil.M("Restart"), eksikKorumasiz);
            yeniden.Enabled = !mesgul && eksikKorumasiz > 0;
            yeniden.ToolTipText = eksik > 0 && eksikKorumasiz == 0 ? Dil.M("The selected apps are protected.") : YENIDEN_ACIKLAMA;
            baslat.Text = Say(Dil.M("Start"), calismayanKorumasiz);
            baslat.Enabled = !mesgul && calismayanKorumasiz > 0;
            baslat.ToolTipText = calismayan > 0 && calismayanKorumasiz == 0 ? Dil.M("The selected apps are protected; start them yourself.") : BASLAT_ACIKLAMA;
        }

        void IsaretleriDegistir(List<string> liste, string listeAdi, bool deger)
        {
            var adlar = SeciliSatirlar().Select(x => x.SurecAdi).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (adlar.Count == 0) return;
            foreach (var ad in adlar)
            {
                Ayarlar.Ayarla(liste, ad, deger);
                Gunluk.Yaz(Dil.M("{0} {2} the {1} list", ad, listeAdi, (deger ? Dil.M("added to") : Dil.M("removed from"))));
            }
            uyg.AyarlariKaydet();
            SatirlariGoster(sonSatirlar);
            if (ReferenceEquals(liste, uyg.Ayar.YokSayilanlar))
                DurumYaz(Dil.M("{0} added to the ignored apps. To undo: Settings > Ignored apps.", string.Join(", ", adlar)));
        }

        public async Task AyarlariAc(int sekme)
        {
            using var f = new AyarlarForm(uyg.Ayar, sekme);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            var degisenler = f.Uygula(uyg.Ayar);
            if (degisenler.Count == 0) return;
            foreach (var d in degisenler) Gunluk.Yaz(Dil.M("Setting: ") + d);
            uyg.AyarlariKaydet();
            uyg.SimgeyiGuncelle();
            uyg.Izleyici.Uyandir();
            bool temaDegisti = uyg.Ayar.Tema != Tema.AcilistakiSecim;
            bool dilDegisti = uyg.Ayar.Dil != Dil.AcilistakiSecim;
            string neden = dilDegisti
                ? Dil.M("The new language is applied when the program restarts.")
                : Dil.M("The new theme was applied to the tray menu at once. Windows get it when the program restarts.");
            if ((temaDegisti || dilDegisti) && Soru(neden + "\n\n" +
                    Dil.M("Restart TrayRevive now? Watching stops for a few seconds; settings and the snapshot are kept.")))
            {
                uyg.KendiniYenidenBaslat();
                return;
            }
            await Yenile();
        }

        void IzgarayiKur()
        {
            izgara.Dock = DockStyle.Fill;
            izgara.AllowUserToAddRows = false;
            izgara.AllowUserToDeleteRows = false;
            izgara.AllowUserToResizeRows = false;
            izgara.RowHeadersVisible = false;
            izgara.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            izgara.MultiSelect = true;
            izgara.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCells;
            izgara.BackgroundColor = SystemColors.Window;
            izgara.BorderStyle = BorderStyle.None;
            Tema.Izgara(izgara);

            izgara.Columns.Add(new DataGridViewImageColumn { Name = "Simge", HeaderText = "", Width = 28, ReadOnly = true, ImageLayout = DataGridViewImageCellLayout.Zoom });
            Metin("Uygulama", 170, Dil.M("App"));
            Metin("Durum", 150, Dil.M("Status"));
            Metin("GorevCubugu", 190, Dil.M("Taskbar"));
            Metin("Ekran", 150, Dil.M("Display"));
            izgara.Columns["Ekran"].ToolTipText =
                Dil.M("The first display is where the icon really is: the Windows main taskbar. The others are displays with a DisplayFusion taskbar, where a copy of the icon appears. DisplayFusion can turn off the tray area per taskbar; that setting is not read. Resolutions are in the information line above the list.");
            izgara.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Korumali", HeaderText = Dil.M("Protected"), Width = 70, ToolTipText = Dil.M("Not closed and reopened; only the icon message can be sent") });
            Metin("Ipucu", 200, Dil.M("Tooltip"));
            Metin("Baslatma", 120, Dil.M("Start type"));
            Metin("Yol", 260, Dil.M("Path"));
            Metin("Komut", 260, Dil.M("Command line"));

            izgara.CurrentCellDirtyStateChanged += (s, e) =>
            {
                if (izgara.IsCurrentCellDirty && izgara.CurrentCell is DataGridViewCheckBoxCell)
                    izgara.CommitEdit(DataGridViewDataErrorContexts.Commit);
            };
            izgara.CellValueChanged += IsaretDegisti;
        }

        void Metin(string ad, int genislik, string baslik = null) =>
            izgara.Columns.Add(new DataGridViewTextBoxColumn { Name = ad, HeaderText = baslik ?? ad, Width = genislik, ReadOnly = true });

        // ------------------------------------------------------------------ gösterim

        public void DurumYaz(string m) => durum.Text = m;

        public void GoruntuBilgisiniYaz()
        {
            var g = uyg.Goruntu;
            string okuyucu = uyg.Izleyici.Okuyucu?.Ad ?? Dil.M("choosing");
            goruntuBilgisi.Text = g == null
                ? Dil.M("No snapshot. Use \"Take snapshot\" to save the current state of the tray.   Reader: {0}", okuyucu)
                : Dil.M("Snapshot: {0:dd.MM.yyyy HH:mm}, {1} icons.   Reader: {2}", g.Zaman, g.Simgeler.Count, okuyucu);
            goruntuBilgisi.Text += Environment.NewLine +
                Dil.M("Taskbars: Windows main {0}; ", EkGorevCubuklari.EkranAdi(Screen.FromHandle(Yerel.GorevCubugu()))) +
                uyg.Izleyici.EkGorevCubuguOzeti;
        }

        void GunlukSatiri(string satir)
        {
            if (IsDisposed) return;
            if (InvokeRequired) { BeginInvoke(new Action<string>(GunlukSatiri), satir); return; }
            rapor.AppendText(satir + Environment.NewLine);
        }

        public void RaporYaz(YenidenBaslamaRaporu r)
        {
            GunlukSatiri(Dil.M("--- Explorer restarted at {0:HH:mm:ss}: {1}", r.Zaman, r.Neden));
            if (r.HalaEksikler.Count > 0)
                GunlukSatiri(Dil.M("    Still missing: ") + string.Join(", ", r.HalaEksikler) + Dil.M("  -> right-click the row and try \"Restart\""));
            if (r.YetkiReddi.Count > 0)
                GunlukSatiri(Dil.M("    Message could not be sent because the app runs as administrator: ") + string.Join(", ", r.YetkiReddi) +
                             Dil.M("  -> right-click the row and use \"Send icon message\" to send it with administrator approval"));
        }

        public async Task Yenile()
        {
            DurumYaz(Dil.M("Reading the tray..."));
            var satirlar = await uyg.Izleyici.KarsilastirAsync();
            SatirlariGoster(satirlar);
            DurumYaz(Dil.M("As of {0:HH:mm:ss}: {1} missing, {2} not running, {3} not in the snapshot", DateTime.Now, satirlar.Count(s => s.Durum == SimgeDurumu.Eksik), satirlar.Count(s => s.Durum == SimgeDurumu.Calismiyor), satirlar.Count(s => s.Durum == SimgeDurumu.Yeni)));
            GoruntuBilgisiniYaz();
        }

        static string DurumMetni(SimgeDurumu d) => d switch
        {
            SimgeDurumu.Tepside => Dil.M("In the tray"),
            SimgeDurumu.Eksik => Dil.M("Running, icon missing"),
            SimgeDurumu.Calismiyor => Dil.M("Not running"),
            _ => Dil.M("Not in the snapshot (new)")
        };

        static string AlanMetni(string alan) => alan switch
        {
            "görünür" => Dil.M("Windows, visible area"),
            "taşma" => Dil.M("Windows, hidden icons"),
            "tepsi" => "Windows",
            _ => ""
        };

        static string BaslatmaMetni(KayitliSimge k)
        {
            if (k == null) return "";
            return k.Tur switch
            {
                BaslatmaTuru.PaketUygulamasi => Dil.M("Store app"),
                BaslatmaTuru.PaketBileseni => Dil.M("Store component ({0})", k.PaketBilesenTuru ?? ""),
                _ => Dil.M("Direct")
            };
        }

        Image SimgeGetir(string yol)
        {
            if (string.IsNullOrEmpty(yol)) return null;
            if (simgeOnbellegi.TryGetValue(yol, out var i)) return i;
            Image resim = null;
            try
            {
                if (File.Exists(yol))
                    using (var ic = Icon.ExtractAssociatedIcon(yol))
                        if (ic != null) resim = new Bitmap(ic.ToBitmap(), LogicalToDeviceUnits(new Size(16, 16)));
            }
            catch { }
            simgeOnbellegi[yol] = resim;
            return resim;
        }

        public void SatirlariGoster(List<KarsilastirmaSatiri> satirlar)
        {
            if (IsDisposed || satirlar == null) return;
            sonSatirlar = satirlar;
            var secili = new HashSet<string>(SeciliSatirlar().Select(s => s.Anahtar));
            dolduruluyor = true;
            izgara.SuspendLayout();
            izgara.Rows.Clear();
            var a = uyg.Ayar;
            // Simgeler her zaman Windows'un ana görev çubuğundan okunur; gizli simgeler penceresi de onun ekranında açılır.
            // Ardından DisplayFusion çubuğu bulunan ekranlar gelir: simgenin kopyası oralarda gösterilir.
            string anaEkran = EkGorevCubuklari.KisaEkranAdi(Screen.FromHandle(Yerel.GorevCubugu()));
            var dfEkranlari = uyg.Izleyici.DisplayFusionEkranlari;
            bool dfVar = dfEkranlari.Count > 0;
            string ekranlar = string.Join(", ", new[] { anaEkran }.Concat(dfEkranlari).Distinct());
            Font kalin = new Font(izgara.Font, FontStyle.Bold);
            foreach (var s in satirlar)
            {
                if (!tepsidekileriGoster.Checked && s.Durum == SimgeDurumu.Tepside) continue;
                if (a.YokSayiliyorMu(s.SurecAdi)) continue;   // sağ tıkla yeni yok sayılanlar bir sonraki okumayı beklemesin
                int i = izgara.Rows.Add(SimgeGetir(s.Yol), s.SurecAdi, DurumMetni(s.Durum),
                                        AlanMetni(s.Alan) + (string.IsNullOrEmpty(s.Alan) || !dfVar ? "" : Dil.M(" + DisplayFusion")),
                                        string.IsNullOrEmpty(s.Alan) ? "" : ekranlar,
                                        a.KorumaliMi(s.SurecAdi),
                                        s.Ipucu, BaslatmaMetni(s.Kayit) + (s.Kayit != null && a.YoneticiIleMi(s.SurecAdi) ? Dil.M(", admin") : ""),
                                        s.Yol, s.KomutSatiri);
                var r = izgara.Rows[i];
                r.Tag = s;
                switch (s.Durum)
                {
                    case SimgeDurumu.Eksik: r.DefaultCellStyle.BackColor = Tema.EksikZemin; break;
                    case SimgeDurumu.Calismiyor: r.DefaultCellStyle.ForeColor = SystemColors.GrayText; break;
                    case SimgeDurumu.Yeni: r.DefaultCellStyle.BackColor = Tema.YeniZemin; break;
                }
                if (a.KorumaliMi(s.SurecAdi)) r.Cells["Uygulama"].Style.Font = kalin;
                r.Selected = secili.Contains(s.Anahtar);
            }
            izgara.ResumeLayout();
            dolduruluyor = false;
        }

        List<KarsilastirmaSatiri> SeciliSatirlar() =>
            izgara.SelectedRows.Cast<DataGridViewRow>().Select(r => r.Tag as KarsilastirmaSatiri).Where(s => s != null).ToList();

        void IsaretDegisti(object sender, DataGridViewCellEventArgs e)
        {
            if (dolduruluyor || e.RowIndex < 0) return;
            var r = izgara.Rows[e.RowIndex];
            if (r.Tag is not KarsilastirmaSatiri s) return;
            bool deger = r.Cells[e.ColumnIndex].Value is true;
            string sutun = izgara.Columns[e.ColumnIndex].Name;
            if (sutun != "Korumali") return;
            Ayarlar.Ayarla(uyg.Ayar.Korumalilar, s.SurecAdi, deger);
            Gunluk.Yaz(Dil.M("{0} {1} the protected list", s.SurecAdi, (deger ? Dil.M("added to") : Dil.M("removed from"))));
            uyg.AyarlariKaydet();
            BeginInvoke(new Action(() => SatirlariGoster(sonSatirlar)));
        }

        // ------------------------------------------------------------------ işlemler

        void Kilitle(bool kilit)
        {
            mesgul = kilit;
            foreach (var b in islemDugmeleri) b.Enabled = !kilit;
            if (siraliDugme != null) siraliDugme.Enabled = !kilit || siraliIptal != null;
            UseWaitCursor = kilit;
        }

        static string Liste(IEnumerable<string> l) => string.Join("\n", l.Select(x => "  " + x));

        async Task IletiGonder()
        {
            var hedef = SeciliSatirlar().Where(s => s.Durum == SimgeDurumu.Eksik && s.Kayit != null).ToList();
            if (hedef.Count == 0) { Bilgi(Dil.M("No selected row has an app that is running with its icon missing.")); return; }
            Kilitle(true);
            try
            {
                var reddedilenSatirlar = new List<KarsilastirmaSatiri>();
                foreach (var s in hedef)
                {
                    DurumYaz(Dil.M("{0}: sending TaskbarCreated...", s.SurecAdi));
                    var r = await Task.Run(() => Surecler.IletiGonder(s.Kayit));
                    Gunluk.Yaz(Dil.M("Manual TaskbarCreated -> {0}: {1} windows, {2} sent", s.SurecAdi, r.Pencere, r.Gonderilen) +
                               (r.Reddedilen > 0 ? Dil.M(", {0} refused", r.Reddedilen) : ""));
                    if (r.Gonderilen == 0 && r.Reddedilen > 0) reddedilenSatirlar.Add(s);
                }

                // Yükseltilmiş sürecin pencerelerine yalnızca yönetici yetkili bir süreç ileti gönderebilir (UIPI)
                var reddedilen = new List<string>();
                var uygunlar = reddedilenSatirlar.Where(x => Yonetici.Uygun(x.Kayit)).ToList();
                reddedilen.AddRange(reddedilenSatirlar.Except(uygunlar).Select(x => x.SurecAdi));
                if (uygunlar.Count > 0 && Soru(
                        Dil.M("These apps run as administrator, so the message could not be sent with normal rights:\n") +
                        Liste(uygunlar.Select(x => x.SurecAdi)) +
                        Dil.M("\n\nSend it with administrator approval? Windows asks for approval for each app.")))
                {
                    foreach (var s in uygunlar)
                    {
                        DurumYaz(Dil.M("{0}: sending TaskbarCreated with administrator approval...", s.SurecAdi));
                        string hata = await YoneticiIle(Yonetici.Islem.Ileti, s.Kayit);
                        Gunluk.Yaz(Dil.M("TaskbarCreated with administrator approval -> {0}: {1}", s.SurecAdi, hata ?? Dil.M("sent")));
                        if (hata != null) reddedilen.Add($"{s.SurecAdi} ({hata})");
                    }
                }
                else reddedilen.AddRange(uygunlar.Select(x => x.SurecAdi));
                DurumYaz(Dil.M("Waiting 8 seconds for the icons to come back..."));
                await Task.Delay(8000);
                var yeni = await uyg.Izleyici.KarsilastirAsync();
                SatirlariGoster(yeni);
                var hala = new HashSet<string>(yeni.Where(x => x.Durum == SimgeDurumu.Eksik).Select(x => x.SurecAdi), StringComparer.OrdinalIgnoreCase);
                var gelen = hedef.Where(x => !hala.Contains(x.SurecAdi)).Select(x => x.SurecAdi).ToList();
                var kalan = hedef.Where(x => hala.Contains(x.SurecAdi)).Select(x => x.SurecAdi).ToList();
                Gunluk.Yaz(Dil.M("Manual message result: {0} came back, {1} still missing", gelen.Count, kalan.Count));
                Bilgi((gelen.Count > 0 ? Dil.M("Icon came back:\n") + Liste(gelen) + "\n\n" : "") +
                      (kalan.Count > 0 ? Dil.M("Still missing (you can try restarting):\n") + Liste(kalan) + "\n\n" : "") +
                      (reddedilen.Count > 0 ? Dil.M("Message not sent because of administrator rights:\n") + Liste(reddedilen) : ""));
            }
            finally { Kilitle(false); DurumYaz(""); }
        }

        async Task YenidenBaslat()
        {
            var secili = SeciliSatirlar().Where(s => s.Durum == SimgeDurumu.Eksik && s.Kayit != null).ToList();
            var korumali = secili.Where(s => uyg.Ayar.KorumaliMi(s.SurecAdi)).Select(s => s.SurecAdi).ToList();
            var hedef = secili.Where(s => !uyg.Ayar.KorumaliMi(s.SurecAdi)).ToList();
            if (hedef.Count == 0)
            {
                Bilgi(korumali.Count > 0
                    ? Dil.M("All selected apps are protected. Protected apps are not closed and reopened:\n") + Liste(korumali)
                    : Dil.M("No selected row has an app that is running with its icon missing."));
                return;
            }
            string soru = Dil.M("These apps will be closed and opened again:\n") + Liste(hedef.Select(s => s.SurecAdi)) +
                          Dil.M("\n\nA close message is sent to their windows first; apps that do not close within {0} seconds are ended.", uyg.Ayar.KapanmaBeklemesiSn) +
                          (korumali.Count > 0 ? Dil.M("\n\nSkipped because they are protected:\n") + Liste(korumali) : "") +
                          Dil.M("\n\nContinue?");
            if (MessageBox.Show(soru, Dil.M("Restart"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Kilitle(true);
            var sonuclar = new List<string>();
            var baslatilanlar = new List<string>();
            try
            {
                foreach (var s in hedef)
                {
                    DateTime zaman = DateTime.Now;
                    var pidler = await Task.Run(() => Surecler.YoldakiSurecler(s.Yol));
                    bool yukseltilmis = await Task.Run(() => pidler.Any(Yerel.YukseltilmisMi));

                    // Yükseltilmiş süreci normal yetkili program kapatamaz: kapatma ve başlatma yönetici yardımcısında
                    if ((yukseltilmis || uyg.Ayar.YoneticiIleMi(s.SurecAdi)) && Yonetici.Uygun(s.Kayit))
                    {
                        DurumYaz(Dil.M("Restarting {0} as administrator; Windows may ask for approval...", s.SurecAdi));
                        string hata = await YoneticiIle(Yonetici.Islem.YenidenBaslat, s.Kayit);
                        if (hata != null)
                        {
                            Gunluk.Yaz(Dil.M("Could not restart as administrator: {0} - {1}", s.SurecAdi, hata));
                            sonuclar.Add($"{s.SurecAdi}: {hata}");
                            continue;
                        }
                        sonuclar.Add(await Denetle(s.Kayit, zaman, Dil.M("restarted with administrator rights")));
                        baslatilanlar.Add(s.SurecAdi);
                        continue;
                    }

                    DurumYaz(Dil.M("Closing {0}...", s.SurecAdi));
                    var kalan = await Task.Run(() => Surecler.Kapat(pidler, uyg.Ayar.KapanmaBeklemesiSn));
                    if (kalan.Count > 0)
                    {
                        Gunluk.Yaz(Dil.M("Could not close, not started: {0} ({1})", s.SurecAdi, string.Join(", ", kalan)));
                        sonuclar.Add(Dil.M("{0}: could not be closed", s.SurecAdi) +
                                     (yukseltilmis ? Dil.M(" (runs as administrator; it is a Store app, so the helper cannot close it)") : "") +
                                     Dil.M(", not started"));
                        continue;
                    }
                    DurumYaz(Dil.M("Starting {0}...", s.SurecAdi));
                    sonuclar.Add(await BaslatVeDenetle(s.Kayit, zaman, Dil.M("restarted")));
                    baslatilanlar.Add(s.SurecAdi);
                }
                await SimgeleriBekle(baslatilanlar, sonuclar);
            }
            finally { Kilitle(false); DurumYaz(""); }
            Bilgi(string.Join("\n", sonuclar));
        }

        async Task Baslat()
        {
            var secili = SeciliSatirlar().Where(s => s.Durum == SimgeDurumu.Calismiyor && s.Kayit != null).ToList();
            var korumali = secili.Where(s => uyg.Ayar.KorumaliMi(s.SurecAdi)).Select(s => s.SurecAdi).ToList();
            var hedef = secili.Where(s => !uyg.Ayar.KorumaliMi(s.SurecAdi)).ToList();
            if (hedef.Count == 0)
            {
                Bilgi(korumali.Count > 0
                    ? Dil.M("All selected apps are protected; start them yourself:\n") + Liste(korumali)
                    : Dil.M("No selected row has an app that is not running."));
                return;
            }
            string soru = Dil.M("These apps will be started with the command line from the snapshot:\n") +
                          string.Join("\n", hedef.Select(s => $"  {s.SurecAdi}: {Kisa(s.KomutSatiri ?? s.Yol)}")) +
                          Dil.M("\n\nContinue?");
            if (MessageBox.Show(soru, Dil.M("Start"), MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Kilitle(true);
            var sonuclar = new List<string>();
            try
            {
                foreach (var s in hedef)
                {
                    DurumYaz(Dil.M("Starting {0}...", s.SurecAdi));
                    sonuclar.Add(await BaslatVeDenetle(s.Kayit, DateTime.Now, Dil.M("started")));
                }
                await SimgeleriBekle(hedef.Select(s => s.SurecAdi).ToList(), sonuclar);
            }
            finally { Kilitle(false); DurumYaz(""); }
            Bilgi(string.Join("\n", sonuclar));
        }

        // ------------------------------------------------------------------ sıralı başlatma

        async Task SiraliBaslatVeyaDurdur()
        {
            if (siraliIptal != null)
            {
                siraliIptal.Cancel();
                siraliDugme.Enabled = false;
                DurumYaz(Dil.M("Sequential start will stop after the current app..."));
                return;
            }
            if (mesgul) return;

            var satirlar = await uyg.Izleyici.KarsilastirAsync();
            SatirlariGoster(satirlar);
            var a = uyg.Ayar;
            var calismayan = satirlar.Where(s => s.Durum == SimgeDurumu.Calismiyor && s.Kayit != null).ToList();
            var korumali = calismayan.Where(s => a.KorumaliMi(s.SurecAdi)).Select(s => s.SurecAdi)
                                     .Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            // Aynı süreçten birden çok simge kayıtlı olabilir (ArgusMonitor gibi); her exe bir kez başlatılır
            var hedef = calismayan.Where(s => !a.KorumaliMi(s.SurecAdi))
                                  .GroupBy(s => s.Yol ?? s.SurecAdi, StringComparer.OrdinalIgnoreCase)
                                  .Select(g => g.First()).ToList();
            if (hedef.Count == 0)
            {
                Bilgi(korumali.Count > 0
                    ? Dil.M("All apps that are not running are protected; start them yourself:\n") + Liste(korumali)
                    : Dil.M("Every app in the snapshot is running."));
                return;
            }

            int esik = Math.Clamp(a.SiraliBaslatmaCpuEsigi, 5, 100);
            int enAz = Math.Max(0, a.SiraliBaslatmaEnAzSn);
            int enCok = Math.Max(enAz, a.SiraliBaslatmaEnCokSn);
            string soru = Dil.M("{0} apps from the snapshot are not running and will be started in this order:\n", hedef.Count) +
                          Liste(hedef.Select(s => s.SurecAdi + (a.YoneticiIleMi(s.SurecAdi) ? Dil.M(" (with administrator approval)") : ""))) +
                          Dil.M("\n\nBefore each app, TrayRevive waits for total CPU usage to fall below {0}%. ", esik) +
                          Dil.M("At least {0} and at most {1} seconds pass between two starts. ", enAz, enCok) +
                          Dil.M("An app that starts by itself before its turn is skipped. You can stop at any time with \"Stop\".") +
                          (korumali.Count > 0 ? Dil.M("\n\nSkipped because they are protected:\n") + Liste(korumali) : "") +
                          Dil.M("\n\nContinue?");
            if (!Soru(soru)) return;

            siraliIptal = new CancellationTokenSource();
            var iptal = siraliIptal.Token;
            Kilitle(true);
            siraliDugme.Text = Dil.M("Stop");
            var sonuclar = new List<string>();
            var baslatilanlar = new List<string>();
            int sira = 0;
            Gunluk.Yaz(Dil.M("Sequential start began: {0} apps, threshold {1}%, {2}-{3} s", hedef.Count, esik, enAz, enCok));
            try
            {
                var olcer = new Yerel.IslemciOlcer();
                for (; sira < hedef.Count && !iptal.IsCancellationRequested; sira++)
                {
                    var s = hedef[sira];
                    string no = $"({sira + 1}/{hedef.Count})";
                    await SakinlesmeyiBekle(olcer, s.SurecAdi, no, esik, enAz, enCok, iptal);
                    if (iptal.IsCancellationRequested) break;

                    if ((await Task.Run(() => Surecler.YoldakiSurecler(s.Yol))).Count > 0)
                    {
                        Gunluk.Yaz(Dil.M("Sequential start: {0} started by itself, skipped", s.SurecAdi));
                        sonuclar.Add(Dil.M("{0}: started by itself, skipped", s.SurecAdi));
                        continue;
                    }
                    DurumYaz(Dil.M("{0} Starting {1}...", no, s.SurecAdi));
                    string sonuc = await BaslatVeDenetle(s.Kayit, DateTime.Now, Dil.M("started"));
                    sonuclar.Add(sonuc);
                    if (sonBaslatmaBasarili) baslatilanlar.Add(s.SurecAdi);
                    olcer.Olc();   // bekleme bu uygulamanın açılışından sonraki ölçümle başlasın
                }
                if (sira < hedef.Count)
                {
                    var kalan = hedef.Skip(sira).Select(s => s.SurecAdi).ToList();
                    Gunluk.Yaz(Dil.M("Sequential start stopped; not started: ") + string.Join(", ", kalan));
                    sonuclar.Add(Dil.M("\nStopped. Not started:\n") + Liste(kalan));
                }
                await SimgeleriBekle(baslatilanlar, sonuclar);
            }
            finally
            {
                siraliIptal.Dispose();
                siraliIptal = null;
                siraliDugme.Text = Dil.M("Start missing apps");
                Kilitle(false);
                DurumYaz("");
            }
            Gunluk.Yaz(Dil.M("Sequential start finished: {0} apps started", baslatilanlar.Count));
            Bilgi(string.Join("\n", sonuclar));
        }

        /// <summary>
        /// Toplam işlemci kullanımı üst üste 3 saniye eşiğin altında kalana kadar bekler; en az enAz, en çok enCok saniye.
        /// </summary>
        async Task SakinlesmeyiBekle(Yerel.IslemciOlcer olcer, string ad, string no, int esik, int enAz, int enCok,
                                     CancellationToken iptal)
        {
            var sure = Stopwatch.StartNew();
            int sakin = 0;
            while (!iptal.IsCancellationRequested)
            {
                try { await Task.Delay(1000, iptal); }
                catch (OperationCanceledException) { return; }
                double cpu = olcer.Olc();   // GetSystemTimes anında döner
                int gecen = (int)sure.Elapsed.TotalSeconds;
                sakin = cpu < esik ? sakin + 1 : 0;
                DurumYaz(Dil.M("{0} Waiting for {1}: CPU {2:0}% (threshold {3}%), {4}/{5} s", no, ad, cpu, esik, gecen, enCok));
                if (gecen >= enAz && sakin >= 3) return;
                if (gecen >= enCok)
                {
                    Gunluk.Yaz(Dil.M("Sequential start: CPU did not fall below {1}% within {0} s (last reading {2:0}%); starting {3} anyway", enCok, esik, cpu, ad));
                    return;
                }
            }
        }

        static string Kisa(string s) => s == null ? "" : (s.Length > 90 ? s.Substring(0, 89) + "…" : s);

        bool Soru(string m) =>
            MessageBox.Show(this, m, "TrayRevive", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;

        Task<string> YoneticiIle(Yonetici.Islem islem, KayitliSimge k)
        {
            var i = Yonetici.Is.Olustur(islem, k, uyg.Ayar.KapanmaBeklemesiSn);
            return Task.Run(() => Yonetici.Yap(i));
        }

        /// <summary>Son BaslatVeDenetle çağrısı uygulamayı başlattı ve uygulama birkaç saniye sonra hâlâ çalışıyordu.</summary>
        bool sonBaslatmaBasarili;

        async Task<string> BaslatVeDenetle(KayitliSimge k, DateTime zaman, string basari)
        {
            sonBaslatmaBasarili = false;
            string hata;
            if (uyg.Ayar.YoneticiIleMi(k.SurecAdi) && Yonetici.Uygun(k))
            {
                DurumYaz(Dil.M("Starting {0} as administrator; Windows may ask for approval...", k.SurecAdi));
                hata = await YoneticiIle(Yonetici.Islem.Baslat, k);
                basari = Dil.M("{0} with administrator rights", basari);
            }
            else
            {
                bool gerekli = false;
                hata = await Task.Run(() => Surecler.Baslat(k, out gerekli));
                if (hata != null && gerekli && Yonetici.Uygun(k) && Soru(
                        Dil.M("{0} needs administrator rights; it could not be started with normal rights (Windows error 740).\n\nStart it with administrator approval? If you choose Yes, it will also be started as administrator from now on. You can remove this from the right-click menu or from Settings > Apps run as administrator.", k.SurecAdi)))
                {
                    Ayarlar.Ayarla(uyg.Ayar.YoneticiIleBaslatilanlar, k.SurecAdi, true);
                    uyg.AyarlariKaydet();
                    Gunluk.Yaz(Dil.M("{0} added to the apps run as administrator (error 740)", k.SurecAdi));
                    DurumYaz(Dil.M("Starting {0} as administrator; Windows may ask for approval...", k.SurecAdi));
                    hata = await YoneticiIle(Yonetici.Islem.Baslat, k);
                    basari = Dil.M("{0} with administrator rights", basari);
                }
            }
            if (hata != null)
            {
                Gunluk.Yaz(Dil.M("Could not start: {0} - {1}", k.SurecAdi, hata));
                return Dil.M("{0}: could not be started - {1}", k.SurecAdi, hata);
            }
            return await Denetle(k, zaman, basari);
        }

        /// <summary>Başlatmadan birkaç saniye sonra uygulamanın hâlâ çalıştığını denetler.</summary>
        async Task<string> Denetle(KayitliSimge k, DateTime zaman, string basari)
        {
            await Task.Delay(5000);
            if (!await Task.Run(() => Surecler.YeniSurecVar(k.Yol, zaman)))
            {
                Gunluk.Yaz(Dil.M("Started but closed itself: {0}", k.SurecAdi));
                return Dil.M("{0}: started but closed within a few seconds", k.SurecAdi);
            }
            sonBaslatmaBasarili = true;
            Gunluk.Yaz($"{char.ToUpper(basari[0]) + basari.Substring(1)}: {k.SurecAdi}");
            return $"{k.SurecAdi}: {basari}";
        }

        async Task SimgeleriBekle(List<string> adlar, List<string> sonuclar)
        {
            if (adlar.Count == 0) return;
            DurumYaz(Dil.M("Waiting 20 seconds for the icons to come back..."));
            await Task.Delay(20000);
            var yeni = await uyg.Izleyici.KarsilastirAsync();
            SatirlariGoster(yeni);
            var tepside = new HashSet<string>(yeni.Where(x => x.Durum == SimgeDurumu.Tepside).Select(x => x.SurecAdi), StringComparer.OrdinalIgnoreCase);
            var gelmeyen = adlar.Where(a => !tepside.Contains(a)).ToList();
            if (gelmeyen.Count > 0)
            {
                Gunluk.Yaz(Dil.M("Started but the icon did not appear: ") + string.Join(", ", gelmeyen));
                sonuclar.Add(Dil.M("\nIcon not back yet: ") + string.Join(", ", gelmeyen) +
                             Dil.M("\nSome apps add their icon late; check again with Refresh in a minute."));
            }
        }

        static void Bilgi(string m)
        {
            if (string.IsNullOrWhiteSpace(m)) return;
            MessageBox.Show(m.Trim(), "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        // ------------------------------------------------------------------ kapatma

        public void KapatmayaIzinVer() => kapatmaIzni = true;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            // Pencereyi kapatmak programı kapatmaz; tepside çalışmaya devam eder
            if (!kapatmaIzni && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            base.OnFormClosing(e);
        }
    }
}
