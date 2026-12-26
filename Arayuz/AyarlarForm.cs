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
        readonly PictureBox acikOnizleme = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(12, 3, 3, 3) };
        readonly PictureBox koyuOnizleme = new PictureBox { SizeMode = PictureBoxSizeMode.AutoSize, Margin = new Padding(12, 3, 3, 3) };
        readonly CheckBox ekCubuklar = new CheckBox
        {
            Text = "DisplayFusion'ın ve Windows'un diğer ekranlardaki görev çubuklarının donmasını da günlüğe yaz",
            AutoSize = true, Margin = new Padding(3, 6, 3, 3)
        };
        readonly CheckBox otomatikIleti = new CheckBox
        {
            Text = "Explorer yeniden başlayınca simgesi eksik uygulamalara sormadan simge iletisi gönder",
            AutoSize = true, Margin = new Padding(3, 12, 3, 3)
        };

        public AyarlarForm(Ayarlar a, int sekme)
        {
            Text = "TrayRevive - Ayarlar";
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(480, 380);
            PencereYerleri.Bagla(this, "Ayarlar", new Size(780, 600));
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;
            ShowIcon = false;
            Tema.BaslikCubugu(this);

            yokSayilanlar = new ListePaneli(a.YokSayilanlar,
                "Bu uygulamalar hiç izlenmez: karşılaştırma listesinde görünmez, anlık görüntüye alınmaz, " +
                "Explorer yeniden başlayınca onlara ileti gönderilmez.\n\n" +
                "Listeden çıkarılan uygulama anlık görüntüde kayıtlıysa yeniden izlenir. Kayıtlı değilse " +
                "(yok sayılırken görüntü alındıysa) tepsideyken sarı satır olarak görünür; korunması için " +
                "yeni anlık görüntü alın.");
            korumalilar = new ListePaneli(a.Korumalilar,
                "Bu uygulamalar kapatılıp açılmaz, çalışmıyorlarsa başlatılmaz. Simgeleri eksikse yalnızca " +
                "simge iletisi gönderilir.");

            yoneticiIle = new ListePaneli(a.YoneticiIleBaslatilanlar ?? new List<string>(),
                "Bu uygulamalar Başlat ve Yeniden başlat ile yönetici yetkisinde açılır. TrayRevive normal " +
                "yetkide kalır; bu iş için kendisinin yönetici yetkili bir kopyasını açar, Windows her seferinde " +
                "yönetici izni (UAC) ister. Yönetici yetkisiyle çalışan bir uygulama bu listede olmasa da yeniden " +
                "başlatılırken aynı yol kullanılır, çünkü normal yetkili program onu kapatamaz.\n\n" +
                "Normal yetkiyle başlatma 740 hatası verdiğinde program uygulamayı bu listeye eklemeyi önerir. " +
                "Mağaza uygulamalarına uygulanmaz.");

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
            Satir(sureler, "Görev çubuğu yoklama aralığı (saniye)", yoklama);
            Satir(sureler, "Görev çubuğu donmuşken yoklama aralığı (saniye)", donmaYoklama);
            Satir(sureler, "Explorer yeniden başlayınca karşılaştırmadan önce en az bekleme (saniye)", sakinlik);
            Satir(sureler, "Görüntü yoksa, bilgisayar açıldıktan sonra ilk görüntü için bekleme (saniye)", ilkGoruntu);
            Satir(sureler, "Yeniden başlatırken kapan iletisinden sonra zorla sonlandırmaya kadar bekleme (saniye)", kapanma);
            Satir(sureler, "Çalışmayanları başlat: sıradakine geçmek için işlemci kullanımı şunun altına insin (%)", siraliEsik);
            Satir(sureler, "Çalışmayanları başlat: iki uygulama arasında en az bekleme (saniye)", siraliEnAz);
            Satir(sureler, "Çalışmayanları başlat: işlemci inmese de en çok bekleme (saniye)", siraliEnCok);
            sureler.Controls.Add(otomatikIleti, 0, sureler.RowCount);
            sureler.SetColumnSpan(otomatikIleti, 2);
            sureler.RowCount++;
            sureler.Controls.Add(ekCubuklar, 0, sureler.RowCount);
            sureler.SetColumnSpan(ekCubuklar, 2);
            sureler.RowCount++;

            var sekmeler = new TabControl { Dock = DockStyle.Fill };
            sekmeler.TabPages.Add(Sayfa("Yok sayılanlar", yokSayilanlar));
            sekmeler.TabPages.Add(Sayfa("Korumalılar", korumalilar));
            sekmeler.TabPages.Add(Sayfa("Yönetici yetkisiyle", yoneticiIle));
            sekmeler.TabPages.Add(Sayfa("Süreler", sureler));
            sekmeler.TabPages.Add(Sayfa("Görünüm", GorunumSayfasi(a)));
            sekmeler.SelectedIndex = Math.Clamp(sekme, 0, sekmeler.TabCount - 1);

            var tamam = new Button { Text = "Tamam", DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(80, 0) };
            var iptal = new Button { Text = "İptal", DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(80, 0) };
            var alt = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            alt.Controls.Add(iptal);
            alt.Controls.Add(tamam);
            AcceptButton = tamam;
            CancelButton = iptal;

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Padding = new Padding(8) };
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
            string Ad(bool acik) => acik ? "açık" : "koyu";
            var not = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 12),
                Text = "Tepsi simgesinin rengi görev çubuğunun temasına göre seçilir; Windows'ta tema değişince simge de " +
                       $"değişir. Windows şu an görev çubuğunu {Ad(Tema.GorevCubuguAcik)}, uygulamaları {Ad(Tema.UygulamalarAcik)} " +
                       "temada gösteriyor (Ayarlar > Kişiselleştirme > Renkler'deki Windows kipi ve uygulama kipi). " +
                       "Pencerelerin ve başlık çubuğunun simgesi her zaman camgöbeğidir."
            };
            t.Controls.Add(not, 0, 0);
            t.SetColumnSpan(not, 3);
            Satir(t, 1, "Görev çubuğu açık temadayken", acikTakim, acikOnizleme);
            Satir(t, 2, "Görev çubuğu koyu temadayken", koyuTakim, koyuOnizleme);

            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(new Label { Text = "Program teması", AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 24, 12, 3) }, 0, 3);
            tema.Margin = new Padding(3, 21, 3, 3);
            t.Controls.Add(tema, 1, 3);
            foreach (var (kod, ad) in Tema.Secenekler) tema.Items.Add(new TakimOgesi(kod, ad));
            Sec(tema, a.Tema);
            var temaNotu = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 6, 3, 3), ForeColor = SystemColors.GrayText,
                Text = "Pencereleri, listeyi, menüleri ve başlık çubuğunu birlikte belirler. \"Windows'u izle\" seçiliyken " +
                       "pencereler Windows'un uygulama temasını, tepsi menüsü görev çubuğunun temasını izler; Windows'un " +
                       "kendi tepsi menüleri de böyledir. Tepsi menüsü yeni temaya hemen geçer, pencereler program " +
                       "yeniden başlayınca."
            };
            t.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            t.Controls.Add(temaNotu, 0, 4);
            t.SetColumnSpan(temaNotu, 3);
            t.RowCount = 6;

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
            a.YokSayilanlar = ListeFarki(d, "Yok sayılanlar", a.YokSayilanlar, yokSayilanlar.Ogeler);
            a.Korumalilar = ListeFarki(d, "Korumalılar", a.Korumalilar, korumalilar.Ogeler);
            a.YoneticiIleBaslatilanlar = ListeFarki(d, "Yönetici yetkisiyle başlatılanlar",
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
            if (eklenen.Count > 0) d.Add($"{ad} listesine eklendi: {string.Join(", ", eklenen)}");
            if (cikan.Count > 0) d.Add($"{ad} listesinden çıkarıldı: {string.Join(", ", cikan)}");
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
        readonly TextBox ad = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Süreç adı, örnek: Magician" };
        readonly Button cikar = new Button { Text = "Seçilenleri çıkar", AutoSize = true, Enabled = false };
        readonly Button ekle = new Button { Text = "Ekle", AutoSize = true, Enabled = false };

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
