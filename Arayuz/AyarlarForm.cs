using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TrayRevive.Cekirdek;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Yok sayılan ve korumalı uygulama listeleri ile süreler. Yok sayılan uygulamalar karşılaştırma
    /// listesinde görünmediği için onları geri almanın yolu bu penceredir.
    /// Değişiklikler Tamam'a basılınca uygulanır.
    /// </summary>
    public sealed class AyarlarForm : Form
    {
        public const int YOK_SAYILANLAR = 0, KORUMALILAR = 1, YONETICI = 2, SURELER = 3, GORUNUM = 4;

        readonly ListePaneli yokSayilanlar;
        readonly ListePaneli korumalilar;
        readonly ListePaneli yoneticiIle;
        readonly NumericUpDown yoklama, donmaYoklama, sakinlik, ilkGoruntu, kapanma, siraliEsik, siraliEnAz, siraliEnCok;
        readonly ComboBox acikTakim = TakimKutusu(), koyuTakim = TakimKutusu();
        readonly ComboBox tema = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Anchor = AnchorStyles.Left };
        readonly ComboBox dil = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Anchor = AnchorStyles.Left };
        readonly PictureBox acikOnizleme = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(12, 3, 3, 3) };
        readonly PictureBox koyuOnizleme = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(12, 3, 3, 3) };
        readonly CheckBox ekCubuklar = new CheckBox
        {
            Text = Dil.M("Also log freezes of the DisplayFusion and Windows taskbars on other displays"),
            AutoSize = true, Margin = new Padding(3, 6, 3, 3)
        };
        readonly CheckBox otomatikIleti = new CheckBox
        {
            Text = Dil.M("When Explorer restarts, send the icon message to apps with a missing icon without asking"),
            AutoSize = true, Margin = new Padding(3, 12, 3, 3)
        };

        public AyarlarForm(Ayarlar a, int sekme)
        {
            Text = Dil.M("TrayRevive - Settings");
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(480, 380);
            PencereYerleri.Bagla(this, "Ayarlar", new Size(780, 600));
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowIcon = false;
            Tema.BaslikCubugu(this);

            yokSayilanlar = new ListePaneli(a.YokSayilanlar,
                Dil.M("These apps are never watched: they do not appear in the comparison list, they are not added to the snapshot, and no message is sent to them when Explorer restarts.\n\nAn app removed from this list is watched again if it is in the snapshot. If it is not (the snapshot was taken while it was ignored), it appears as a yellow row while in the tray; take a new snapshot to protect it."));
            korumalilar = new ListePaneli(a.Korumalilar,
                Dil.M("These apps are not closed and reopened, and not started when they are not running. If their icon is missing, only the icon message is sent."));

            yoneticiIle = new ListePaneli(a.YoneticiIleBaslatilanlar ?? new List<string>(),
                Dil.M("Start and Restart open these apps with administrator rights. TrayRevive itself keeps normal rights; for this task it opens an elevated copy of itself, and Windows asks for administrator approval (UAC) each time. An app that runs as administrator is restarted the same way even if it is not in this list, because a program with normal rights cannot close it.\n\nWhen a normal start fails with error 740, the program offers to add the app to this list. Not applied to Store apps."));

            yoklama = Sayi(a.YoklamaAraligiSn, 5, 3600);
            donmaYoklama = Sayi(a.DonmaYoklamaAraligiSn, 1, 600);
            sakinlik = Sayi(a.SakinlikBeklemesiSn, 0, 600);
            ilkGoruntu = Sayi(a.IlkGoruntuBeklemesiSn, 0, 3600);
            kapanma = Sayi(a.KapanmaBeklemesiSn, 1, 300);
            siraliEsik = Sayi(a.SiraliBaslatmaCpuEsigi, 5, 100);
            siraliEnAz = Sayi(a.SiraliBaslatmaEnAzSn, 0, 600);
            siraliEnCok = Sayi(a.SiraliBaslatmaEnCokSn, 5, 3600);
            otomatikIleti.Checked = a.OtomatikIleti;
            ekCubuklar.Checked = a.EkGorevCubuklariniIzle;

            var sureler = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Padding = new Padding(8), AutoScroll = true };
            sureler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            sureler.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            Satir(sureler, Dil.M("Taskbar polling interval (seconds)"), yoklama);
            Satir(sureler, Dil.M("Polling interval while the taskbar is frozen (seconds)"), donmaYoklama);
            Satir(sureler, Dil.M("Minimum wait after Explorer restarts, before comparing (seconds)"), sakinlik);
            Satir(sureler, Dil.M("With no snapshot, wait after startup before the first snapshot (seconds)"), ilkGoruntu);
            Satir(sureler, Dil.M("When restarting, wait after the close message before ending the app (seconds)"), kapanma);
            Satir(sureler, Dil.M("Start missing apps: CPU usage must fall below this to move to the next app (%)"), siraliEsik);
            Satir(sureler, Dil.M("Start missing apps: minimum wait between two apps (seconds)"), siraliEnAz);
            Satir(sureler, Dil.M("Start missing apps: maximum wait even if CPU usage stays high (seconds)"), siraliEnCok);
            sureler.Controls.Add(otomatikIleti, 0, sureler.RowCount);
            sureler.SetColumnSpan(otomatikIleti, 2);
            sureler.RowCount++;
            sureler.Controls.Add(ekCubuklar, 0, sureler.RowCount);
            sureler.SetColumnSpan(ekCubuklar, 2);
            sureler.RowCount++;

            var sekmeler = new TabControl { Dock = DockStyle.Fill };
            sekmeler.TabPages.Add(Sayfa(Dil.M("Ignored"), yokSayilanlar));
            sekmeler.TabPages.Add(Sayfa(Dil.M("Protected apps"), korumalilar));
            sekmeler.TabPages.Add(Sayfa(Dil.M("Administrator"), yoneticiIle));
            sekmeler.TabPages.Add(Sayfa(Dil.M("Timings"), sureler));
            sekmeler.TabPages.Add(Sayfa(Dil.M("Appearance"), GorunumSayfasi(a)));
            sekmeler.SelectedIndex = Math.Clamp(sekme, 0, sekmeler.TabCount - 1);

            var tamam = new Button { Text = Dil.M("OK"), DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(80, 0) };
            var iptal = new Button { Text = Dil.M("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
            var alt = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            alt.Controls.Add(iptal);
            alt.Controls.Add(tamam);
            AcceptButton = tamam;
            CancelButton = iptal;

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
            // Sütun pencere genişliğinde kalsın; kural verilmezse uzun bir metin sütunu pencereden taşırır
            ana.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(sekmeler, 0, 0);
            ana.Controls.Add(alt, 0, 1);
            Controls.Add(ana);
        }

        // ------------------------------------------------------------------ görünüm

        static ComboBox TakimKutusu()
        {
            var k = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 260, Anchor = AnchorStyles.Left };
            foreach (var (kod, ad) in UygulamaSimgesi.Takimlar) k.Items.Add(new TakimOgesi(kod, ad));
            return k;
        }

        sealed class TakimOgesi
        {
            public readonly string Kod, Ad;
            public TakimOgesi(string kod, string ad) { Kod = kod; Ad = ad; }
            public override string ToString() => Ad;
        }

        static void Sec(ComboBox k, string kod)
        {
            foreach (TakimOgesi o in k.Items)
                if (o.Kod == kod) { k.SelectedItem = o; return; }
            k.SelectedIndex = 0;
        }

        static string Secilen(ComboBox k) => (k.SelectedItem as TakimOgesi)?.Kod ?? UygulamaSimgesi.Takimlar[0].Kod;

        /// <summary>Takımın 16, 24 ve 32 piksellik simgeleri görev çubuğu renginde bir zeminde, gerçek boyutlarında.</summary>
        static Bitmap Onizleme(string kod, Color zemin)
        {
            int[] boyutlar = { 16, 24, 32 };
            var b = new Bitmap(16 + 24 + 32 + 4 * 10, 32 + 16);
            using var g = Graphics.FromImage(b);
            g.Clear(zemin);
            int x = 10;
            foreach (int s in boyutlar)
            {
                using (var ic = UygulamaSimgesi.Takim(kod, new Size(s, s)))
                    g.DrawIcon(ic, new Rectangle(x, (b.Height - s) / 2, s, s));
                x += s + 10;
            }
            return b;
        }

        Control GorunumSayfasi(Ayarlar a)
        {
            var t = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, Padding = new Padding(8), AutoScroll = true };
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            t.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            string Ad(bool acik) => acik ? Dil.M("light") : Dil.M("dark");
            var not = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 12),
                Text = Dil.M("The tray icon color is chosen by the taskbar theme and changes when the Windows theme changes. Windows currently shows the taskbar in {0} mode and apps in {1} mode (Windows mode and app mode under Settings > Personalization > Colors). The window and title bar icon is always cyan.", Ad(Tema.GorevCubuguAcik), Ad(Tema.UygulamalarAcik))
            };
            t.Controls.Add(not, 0, 0);
            t.SetColumnSpan(not, 3);
            Satir(t, 1, Dil.M("Taskbar in light mode"), acikTakim, acikOnizleme);
            Satir(t, 2, Dil.M("Taskbar in dark mode"), koyuTakim, koyuOnizleme);

            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = Dil.M("Program theme"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 24, 12, 3) }, 0, 3);
            tema.Margin = new Padding(3, 21, 3, 3);
            t.Controls.Add(tema, 1, 3);
            foreach (var (kod, ad) in Tema.Secenekler) tema.Items.Add(new TakimOgesi(kod, ad));
            Sec(tema, a.Tema);
            var temaNotu = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3), ForeColor = SystemColors.GrayText,
                Text = Dil.M("Sets windows, the list, menus and the title bar together. With \"Follow Windows\" selected, windows follow the Windows app mode and the tray menu follows the taskbar mode, the same way Windows' own tray menus do. The tray menu switches to the new theme at once, windows when the program restarts.")
            };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(temaNotu, 0, 4);
            t.SetColumnSpan(temaNotu, 3);

            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = Dil.M("Language"), AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 24, 12, 3) }, 0, 5);
            dil.Margin = new Padding(3, 21, 3, 3);
            t.Controls.Add(dil, 1, 5);
            foreach (var (kod, ad) in Dil.Secenekler()) dil.Items.Add(new TakimOgesi(kod, ad));
            Sec(dil, a.Dil);
            var dilNotu = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3), ForeColor = SystemColors.GrayText,
                Text = Dil.M("Menus, windows and the log use this language after the program restarts. \"Follow Windows\" uses the Windows display language if TrayRevive has a translation for it, otherwise English.")
            };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(dilNotu, 0, 6);
            t.SetColumnSpan(dilNotu, 3);
            t.RowCount = 8;

            // Önizleme zeminleri Windows 10 ve 11'in görev çubuğu renklerine yakın
            acikTakim.SelectedIndexChanged += (s, e) => Degistir(acikOnizleme, Onizleme(Secilen(acikTakim), Color.FromArgb(238, 238, 238)));
            koyuTakim.SelectedIndexChanged += (s, e) => Degistir(koyuOnizleme, Onizleme(Secilen(koyuTakim), Color.FromArgb(32, 32, 32)));
            Sec(acikTakim, a.TepsiSimgesiAcikTema);
            Sec(koyuTakim, a.TepsiSimgesiKoyuTema);
            return t;
        }

        static void Satir(TableLayoutPanel t, int r, string metin, ComboBox k, PictureBox p)
        {
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = metin, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 8, 12, 3) }, 0, r);
            t.Controls.Add(k, 1, r);
            t.Controls.Add(p, 2, r);
        }

        static void Degistir(PictureBox p, Image yeni)
        {
            var eski = p.Image;
            p.Image = yeni;
            eski?.Dispose();
        }

        static TabPage Sayfa(string baslik, Control icerik)
        {
            var p = new TabPage(baslik) { UseVisualStyleBackColor = true };
            p.Controls.Add(icerik);
            return p;
        }

        static NumericUpDown Sayi(int deger, int en_az, int en_cok) => new NumericUpDown
        {
            Minimum = en_az, Maximum = en_cok, Value = Math.Clamp(deger, en_az, en_cok), Width = 80, Anchor = AnchorStyles.Left
        };

        static void Satir(TableLayoutPanel t, string metin, Control c)
        {
            int r = t.RowCount++;
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = metin, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 7, 12, 3) }, 0, r);
            t.Controls.Add(c, 1, r);
        }

        /// <summary>Penceredeki değerleri ayarlara yazar; günlüğe yazılacak değişiklikleri döndürür.</summary>
        public List<string> Uygula(Ayarlar a)
        {
            var d = new List<string>();
            a.YokSayilanlar = ListeFarki(d, Dil.M("Ignored"), a.YokSayilanlar, yokSayilanlar.Ogeler);
            a.Korumalilar = ListeFarki(d, Dil.M("Protected apps"), a.Korumalilar, korumalilar.Ogeler);
            a.YoneticiIleBaslatilanlar = ListeFarki(d, Dil.M("Apps run as administrator"),
                                                    a.YoneticiIleBaslatilanlar ?? new List<string>(), yoneticiIle.Ogeler);

            int Sure(string ad, int eski, NumericUpDown n)
            {
                int yeni = (int)n.Value;
                if (yeni != eski) d.Add($"{ad}: {eski} -> {yeni}");
                return yeni;
            }
            a.YoklamaAraligiSn = Sure(nameof(a.YoklamaAraligiSn), a.YoklamaAraligiSn, yoklama);
            a.DonmaYoklamaAraligiSn = Sure(nameof(a.DonmaYoklamaAraligiSn), a.DonmaYoklamaAraligiSn, donmaYoklama);
            a.SakinlikBeklemesiSn = Sure(nameof(a.SakinlikBeklemesiSn), a.SakinlikBeklemesiSn, sakinlik);
            a.IlkGoruntuBeklemesiSn = Sure(nameof(a.IlkGoruntuBeklemesiSn), a.IlkGoruntuBeklemesiSn, ilkGoruntu);
            a.KapanmaBeklemesiSn = Sure(nameof(a.KapanmaBeklemesiSn), a.KapanmaBeklemesiSn, kapanma);
            a.SiraliBaslatmaCpuEsigi = Sure(nameof(a.SiraliBaslatmaCpuEsigi), a.SiraliBaslatmaCpuEsigi, siraliEsik);
            a.SiraliBaslatmaEnAzSn = Sure(nameof(a.SiraliBaslatmaEnAzSn), a.SiraliBaslatmaEnAzSn, siraliEnAz);
            a.SiraliBaslatmaEnCokSn = Sure(nameof(a.SiraliBaslatmaEnCokSn), a.SiraliBaslatmaEnCokSn, siraliEnCok);
            string secilenDil = (dil.SelectedItem as TakimOgesi)?.Kod ?? "otomatik";
            if (a.Dil != secilenDil) { d.Add($"{nameof(a.Dil)}: {a.Dil} -> {secilenDil}"); a.Dil = secilenDil; }
            string secilenTema = (tema.SelectedItem as TakimOgesi)?.Kod ?? "otomatik";
            if (a.Tema != secilenTema) { d.Add($"{nameof(a.Tema)}: {a.Tema} -> {secilenTema}"); a.Tema = secilenTema; }
            string acik = Secilen(acikTakim), koyu = Secilen(koyuTakim);
            if (a.TepsiSimgesiAcikTema != acik) { d.Add($"{nameof(a.TepsiSimgesiAcikTema)}: {a.TepsiSimgesiAcikTema} -> {acik}"); a.TepsiSimgesiAcikTema = acik; }
            if (a.TepsiSimgesiKoyuTema != koyu) { d.Add($"{nameof(a.TepsiSimgesiKoyuTema)}: {a.TepsiSimgesiKoyuTema} -> {koyu}"); a.TepsiSimgesiKoyuTema = koyu; }
            if (a.EkGorevCubuklariniIzle != ekCubuklar.Checked)
            {
                d.Add($"{nameof(a.EkGorevCubuklariniIzle)}: {a.EkGorevCubuklariniIzle} -> {ekCubuklar.Checked}");
                a.EkGorevCubuklariniIzle = ekCubuklar.Checked;
            }
            if (a.OtomatikIleti != otomatikIleti.Checked)
            {
                d.Add($"{nameof(a.OtomatikIleti)}: {a.OtomatikIleti} -> {otomatikIleti.Checked}");
                a.OtomatikIleti = otomatikIleti.Checked;
            }
            return d;
        }

        static List<string> ListeFarki(List<string> d, string ad, List<string> eski, List<string> yeni)
        {
            var k = StringComparer.OrdinalIgnoreCase;
            var eklenen = yeni.Except(eski, k).ToList();
            var cikan = eski.Except(yeni, k).ToList();
            if (eklenen.Count > 0) d.Add(Dil.M("Added to the {0} list: {1}", ad, string.Join(", ", eklenen)));
            if (cikan.Count > 0) d.Add(Dil.M("Removed from the {0} list: {1}", ad, string.Join(", ", cikan)));
            return yeni.OrderBy(x => x, k).ToList();
        }
    }

    /// <summary>Süreç adlarından oluşan bir liste: çıkarma ve elle ekleme.</summary>
    sealed class ListePaneli : TableLayoutPanel
    {
        readonly ListBox liste = new ListBox
        {
            Dock = DockStyle.Fill, SelectionMode = SelectionMode.MultiExtended, Sorted = true, IntegralHeight = false
        };
        readonly TextBox ad = new TextBox { Dock = DockStyle.Fill, PlaceholderText = Dil.M("Process name, example: Magician") };
        readonly Button cikar = new Button { Text = Dil.M("Remove selected"), AutoSize = true, Enabled = false };
        readonly Button ekle = new Button { Text = Dil.M("Add"), AutoSize = true, Enabled = false };

        public List<string> Ogeler => liste.Items.Cast<string>().ToList();

        public ListePaneli(IEnumerable<string> ogeler, string aciklama)
        {
            Dock = DockStyle.Fill;
            ColumnCount = 2;
            RowCount = 3;
            Padding = new Padding(6);
            ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));
            RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            RowStyles.Add(new RowStyle(SizeType.AutoSize));

            var not = new Label { Text = aciklama, AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 8) };   // Dock + AutoSize: sütun genişliğinde kaydırır
            Controls.Add(not, 0, 0);
            SetColumnSpan(not, 2);
            Controls.Add(liste, 0, 1);
            Controls.Add(cikar, 1, 1);
            cikar.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            Controls.Add(ad, 0, 2);
            Controls.Add(ekle, 1, 2);

            foreach (var o in ogeler.Distinct(StringComparer.OrdinalIgnoreCase)) liste.Items.Add(o);

            liste.SelectedIndexChanged += (s, e) => cikar.Enabled = liste.SelectedItems.Count > 0;
            liste.KeyDown += (s, e) => { if (e.KeyCode == Keys.Delete) { Cikar(); e.Handled = true; } };
            cikar.Click += (s, e) => Cikar();
            ad.TextChanged += (s, e) => ekle.Enabled = Temiz(ad.Text).Length > 0;
            ad.KeyDown += (s, e) =>
            {
                // Enter pencerenin Tamam düğmesine gitmesin, ekleme yapsın
                if (e.KeyCode == Keys.Enter) { Ekle(); e.SuppressKeyPress = true; }
            };
            ekle.Click += (s, e) => Ekle();
        }

        /// <summary>Program süreç adını .exe olmadan saklar; yazılan yol ya da uzantı temizlenir.</summary>
        static string Temiz(string s)
        {
            s = (s ?? "").Trim().Trim('"');
            int bolu = s.LastIndexOfAny(new[] { '\\', '/' });
            if (bolu >= 0) s = s.Substring(bolu + 1);
            if (s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) s = s.Substring(0, s.Length - 4);
            return s.Trim();
        }

        void Ekle()
        {
            string s = Temiz(ad.Text);
            if (s.Length == 0) return;
            if (!liste.Items.Cast<string>().Any(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase)))
                liste.Items.Add(s);
            liste.ClearSelected();
            liste.SelectedItem = liste.Items.Cast<string>().First(x => string.Equals(x, s, StringComparison.OrdinalIgnoreCase));
            ad.Clear();
        }

        void Cikar()
        {
            foreach (var o in liste.SelectedItems.Cast<string>().ToList()) liste.Items.Remove(o);
        }
    }
}
