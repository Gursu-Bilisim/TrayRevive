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
        readonly CheckBox tepsidekileriGoster = new CheckBox { Text = "Tepside olanları da göster", AutoSize = true, Checked = true };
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

        const string ILETI_ACIKLAMA =
            "Uygulamayı kapatmadan, Explorer'ın yeniden başlarken yayınladığı TaskbarCreated iletisini " +
            "uygulamanın pencerelerine gönderir. Bu iletiyi işleyen uygulama simgesini tepsiye yeniden ekler. " +
            "İletiyi işlemeyen uygulamada bir şey değişmez; o zaman yeniden başlatmak gerekir. " +
            "Yönetici yetkisiyle çalışan uygulamaya normal yetkiyle ileti gönderilemez; o zaman yönetici izniyle göndermeyi önerir.";
        const string YENIDEN_ACIKLAMA =
            "Uygulamayı kapatıp anlık görüntüdeki komut satırıyla yeniden açar. Önce kapan iletisi gönderilir, " +
            "kapanmazsa zorla sonlandırılır. Korumalı uygulamalara uygulanmaz. Uygulama yönetici yetkisiyle " +
            "çalışıyorsa ya da öyle işaretliyse Windows yönetici izni ister.";
        const string BASLAT_ACIKLAMA =
            "Çalışmayan uygulamayı anlık görüntüdeki komut satırıyla başlatır. Korumalı uygulamalara uygulanmaz. " +
            "Yönetici yetkisiyle başlatılacak olarak işaretliyse Windows yönetici izni ister.";
        const string SIRALI_ACIKLAMA =
            "Anlık görüntüde olup çalışmayan bütün uygulamaları (korumalılar hariç) sırayla başlatır. Her uygulamadan önce " +
            "toplam işlemci kullanımının eşiğin altına inmesini bekler; eşik ve süreler Ayarlar > Süreler'de. " +
            "Sürerken düğme Durdur olur.";
        const string YONETICI_ACIKLAMA =
            "Başlat ve Yeniden başlat bu uygulamayı yönetici yetkisiyle açar; Windows her seferinde yönetici izni (UAC) ister. " +
            "Yönetici yetkisi isteyen uygulamalar için (normal yetkiyle başlatma 740 hatası verir). Mağaza uygulamalarına uygulanmaz.";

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
            Dugme(dugmeler, "Yenile", async () => await Yenile(), false);
            Dugme(dugmeler, "Anlık görüntü al", async () => { await uyg.AnlikGoruntuAl(true); await Yenile(); }, false);
            ipucu.SetToolTip(Dugme(dugmeler, "Simge iletisi gönder", IletiGonder, true), ILETI_ACIKLAMA);
            // İşlem düğmelerinden ayrı tutulur: sürerken Durdur olarak etkin kalmalı
            siraliDugme = Dugme(dugmeler, "Çalışmayanları başlat", SiraliBaslatVeyaDurdur, false);
            ipucu.SetToolTip(siraliDugme, SIRALI_ACIKLAMA);
            tepsidekileriGoster.Margin = new Padding(12, 8, 3, 3);
            tepsidekileriGoster.CheckedChanged += (s, e) => SatirlariGoster(sonSatirlar);
            dugmeler.Controls.Add(tepsidekileriGoster);
            var sagTikNotu = new Label
            {
                Text = "Yeniden başlatma ve başlatma için satıra sağ tıklayın.",
                AutoSize = true, ForeColor = SystemColors.GrayText, Margin = new Padding(12, 9, 3, 3)
            };
            dugmeler.Controls.Add(sagTikNotu);

            IzgarayiKur();
            SatirMenusunuKur();

            var bolme = new SplitContainer { Dock = DockStyle.Fill, Orientation = Orientation.Horizontal };
            bolme.Panel1.Controls.Add(izgara);
            bolme.Panel2.Controls.Add(rapor);

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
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

            var dosya = new ToolStripMenuItem("Dosya");
            dosya.DropDownItems.Add(Oge("Anlık görüntü al", async () => { await uyg.AnlikGoruntuAl(true); await Yenile(); }));
            dosya.DropDownItems.Add(new ToolStripSeparator());
            dosya.DropDownItems.Add(Oge("Günlüğü aç", () => Hemen(TepsiUygulamasi.GunluguAc)));
            dosya.DropDownItems.Add(Oge("Veri klasörünü aç", () => Hemen(TepsiUygulamasi.KlasoruAc)));
            dosya.DropDownItems.Add(new ToolStripSeparator());
            dosya.DropDownItems.Add(Oge("Pencereyi kapat", () => Hemen(Close),
                "Program tepside çalışmaya devam eder. Çıkış tepsi menüsündedir."));

            var islemler = new ToolStripMenuItem("İşlemler");
            umIleti = Oge("Simge iletisi gönder", IletiGonder, ILETI_ACIKLAMA);
            umYeniden = Oge("Yeniden başlat", YenidenBaslat, YENIDEN_ACIKLAMA);
            umBaslat = Oge("Başlat", Baslat, BASLAT_ACIKLAMA);
            islemler.DropDownItems.Add(Oge("Yenile", Yenile, null, Keys.F5));
            islemler.DropDownItems.Add(new ToolStripSeparator());
            umSirali = Oge("Çalışmayanları başlat", SiraliBaslatVeyaDurdur, SIRALI_ACIKLAMA);
            islemler.DropDownItems.AddRange(new ToolStripItem[] { umIleti, umYeniden, umBaslat, new ToolStripSeparator(), umSirali });
            islemler.DropDownOpening += (s, e) =>
            {
                IslemOgeleriniGuncelle(SeciliSatirlar(), umIleti, umYeniden, umBaslat);
                umSirali.Text = siraliIptal != null ? "Sıralı başlatmayı durdur" : "Çalışmayanları başlat";
                umSirali.Enabled = siraliIptal != null ? !siraliIptal.IsCancellationRequested : !mesgul;
            };

            var ayarlar = new ToolStripMenuItem("Ayarlar");
            ayarlar.DropDownItems.Add(Oge("Yok sayılanlar...", () => AyarlariAc(AyarlarForm.YOK_SAYILANLAR),
                "İzlenmeyen uygulamalar. Listede görünmedikleri için geri almak buradan yapılır."));
            ayarlar.DropDownItems.Add(Oge("Korumalılar...", () => AyarlariAc(AyarlarForm.KORUMALILAR)));
            ayarlar.DropDownItems.Add(Oge("Yönetici yetkisiyle başlatılanlar...", () => AyarlariAc(AyarlarForm.YONETICI)));
            ayarlar.DropDownItems.Add(Oge("Süreler ve davranış...", () => AyarlariAc(AyarlarForm.SURELER)));
            ayarlar.DropDownItems.Add(Oge("Görünüm...", () => AyarlariAc(AyarlarForm.GORUNUM),
                "Açık ve koyu görev çubuğu için tepsi simgesinin rengi."));

            // Açılır listesi yok: tek tıkla Hakkında penceresini açar
            var hakkinda = new ToolStripMenuItem("Hakkında");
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

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            // Alt denetimler kendi ölçeklemelerini ana pencereden sonra yapıyor; eşitleme onlardan sonraya bırakılır
            if (IsHandleCreated) BeginInvoke(new Action(MenuYazisiniEsitle));
        }

        void SatirMenusunuKur()
        {
            var m = new ContextMenuStrip { ShowItemToolTips = true };
            m.Opening += (s, e) => { if (!m.Font.Equals(Font)) m.Font = Font; };
            smYeniden = Oge("Yeniden başlat", YenidenBaslat, YENIDEN_ACIKLAMA);
            smBaslat = Oge("Başlat", Baslat, BASLAT_ACIKLAMA);
            smIleti = Oge("Simge iletisi gönder", IletiGonder, ILETI_ACIKLAMA);
            smKorumali = new ToolStripMenuItem("Korumalı")
            {
                ToolTipText = "Kapatılıp açılmaz, çalışmıyorsa başlatılmaz; yalnızca simge iletisi gönderilebilir."
            };
            smKorumali.Click += (s, e) => IsaretleriDegistir(uyg.Ayar.Korumalilar, "korumalı", !smKorumali.Checked);
            smYonetici = new ToolStripMenuItem("Yönetici yetkisiyle başlat") { ToolTipText = YONETICI_ACIKLAMA };
            smYonetici.Click += (s, e) =>
                IsaretleriDegistir(uyg.Ayar.YoneticiIleBaslatilanlar, "yönetici yetkisiyle başlatılanlar", !smYonetici.Checked);
            smYokSay = new ToolStripMenuItem("Yok say")
            {
                ToolTipText = "Uygulama hiç izlenmez ve listeden kalkar. Geri almak için: Ayarlar > Yok sayılanlar."
            };
            smYokSay.Click += (s, e) => IsaretleriDegistir(uyg.Ayar.YokSayilanlar, "yok sayılanlar", true);
            m.Items.AddRange(new ToolStripItem[] { smYeniden, smBaslat, smIleti, new ToolStripSeparator(), smKorumali, smYonetici, smYokSay });

            m.Opening += (s, e) =>
            {
                var secili = SeciliSatirlar();
                if (secili.Count == 0) { e.Cancel = true; return; }
                IslemOgeleriniGuncelle(secili, smIleti, smYeniden, smBaslat);
                var adlar = secili.Select(x => x.SurecAdi).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                string sayi = adlar.Count > 1 ? $" ({adlar.Count})" : "";
                smKorumali.Text = "Korumalı" + sayi;
                smKorumali.Checked = adlar.All(uyg.Ayar.KorumaliMi);
                smKorumali.Enabled = !mesgul;
                smYonetici.Text = "Yönetici yetkisiyle başlat" + sayi;
                smYonetici.Checked = adlar.All(uyg.Ayar.YoneticiIleMi);
                // Görüntüde kaydı olmayan (yeni) ve Mağaza uygulamaları başlatılmadığı ya da yükseltilmediği için işaretlenmez
                smYonetici.Enabled = !mesgul && secili.All(x => Yonetici.Uygun(x.Kayit));
                smYokSay.Text = "Yok say" + sayi;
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
            ileti.Text = Say("Simge iletisi gönder", eksik);
            ileti.Enabled = !mesgul && eksik > 0;
            yeniden.Text = Say("Yeniden başlat", eksikKorumasiz);
            yeniden.Enabled = !mesgul && eksikKorumasiz > 0;
            yeniden.ToolTipText = eksik > 0 && eksikKorumasiz == 0 ? "Seçilenler korumalı." : YENIDEN_ACIKLAMA;
            baslat.Text = Say("Başlat", calismayanKorumasiz);
            baslat.Enabled = !mesgul && calismayanKorumasiz > 0;
            baslat.ToolTipText = calismayan > 0 && calismayanKorumasiz == 0 ? "Seçilenler korumalı; kendiniz başlatın." : BASLAT_ACIKLAMA;
        }

        void IsaretleriDegistir(List<string> liste, string listeAdi, bool deger)
        {
            var adlar = SeciliSatirlar().Select(x => x.SurecAdi).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (adlar.Count == 0) return;
            foreach (var ad in adlar)
            {
                Ayarlar.Ayarla(liste, ad, deger);
                Gunluk.Yaz($"{ad} {listeAdi} listesine {(deger ? "eklendi" : "çıkarıldı")}");
            }
            uyg.AyarlariKaydet();
            SatirlariGoster(sonSatirlar);
            if (ReferenceEquals(liste, uyg.Ayar.YokSayilanlar))
                DurumYaz($"{string.Join(", ", adlar)} yok sayılanlara eklendi. Geri almak için: Ayarlar > Yok sayılanlar.");
        }

        public async Task AyarlariAc(int sekme)
        {
            using var f = new AyarlarForm(uyg.Ayar, sekme);
            if (f.ShowDialog(this) != DialogResult.OK) return;
            var degisenler = f.Uygula(uyg.Ayar);
            if (degisenler.Count == 0) return;
            foreach (var d in degisenler) Gunluk.Yaz("Ayar: " + d);
            uyg.AyarlariKaydet();
            uyg.SimgeyiGuncelle();
            uyg.Izleyici.Uyandir();
            if (uyg.Ayar.Tema != Tema.AcilistakiSecim && Soru(
                    "Yeni tema tepsi menüsüne hemen uygulandı. Pencerelere program yeniden başlayınca uygulanır.\n\n" +
                    "TrayRevive şimdi yeniden başlatılsın mı? İzleme birkaç saniye kesilir; ayarlar ve anlık görüntü korunur."))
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
            Metin("Uygulama", 170);
            Metin("Durum", 150);
            Metin("GorevCubugu", 190, "Görev çubuğu");
            Metin("Ekran", 150);
            izgara.Columns["Ekran"].ToolTipText =
                "İlk ekran simgenin asıl yeri: Windows'un ana görev çubuğu. Diğerleri DisplayFusion görev çubuğu bulunan " +
                "ekranlar; simgenin kopyası oralarda görünür. DisplayFusion'da tepsi alanı çubuk başına kapatılabilir, " +
                "bu ayar okunmaz. Çözünürlükler listenin üstündeki bilgi satırında.";
            izgara.Columns.Add(new DataGridViewCheckBoxColumn { Name = "Korumali", HeaderText = "Korumalı", Width = 70, ToolTipText = "Kapatılıp açılmaz; yalnızca simge iletisi gönderilebilir" });
            Metin("Ipucu", 200, "İpucu");
            Metin("Baslatma", 120, "Başlatma");
            Metin("Yol", 260);
            Metin("Komut", 260, "Komut satırı");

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
            string okuyucu = uyg.Izleyici.Okuyucu?.Ad ?? "seçiliyor";
            goruntuBilgisi.Text = g == null
                ? $"Anlık görüntü yok. \"Anlık görüntü al\" ile tepsinin şu anki hâlini kaydedin.   Okuyucu: {okuyucu}"
                : $"Anlık görüntü: {g.Zaman:dd.MM.yyyy HH:mm}, {g.Simgeler.Count} simge.   Okuyucu: {okuyucu}";
            goruntuBilgisi.Text += Environment.NewLine +
                $"Görev çubukları: Windows ana {EkGorevCubuklari.EkranAdi(Screen.FromHandle(Yerel.GorevCubugu()))}; " +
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
            GunlukSatiri($"--- Explorer {r.Zaman:HH:mm:ss} yeniden başladı: {r.Neden}");
            if (r.HalaEksikler.Count > 0)
                GunlukSatiri("    Hâlâ eksik: " + string.Join(", ", r.HalaEksikler) + "  -> satıra sağ tıklayıp \"Yeniden başlat\" deneyebilirsiniz");
            if (r.YetkiReddi.Count > 0)
                GunlukSatiri("    Yönetici yetkisiyle çalıştığı için ileti gönderilemeyen: " + string.Join(", ", r.YetkiReddi) +
                             "  -> satıra sağ tıklayıp \"Simge iletisi gönder\" ile yönetici izniyle gönderebilirsiniz");
        }

        public async Task Yenile()
        {
            DurumYaz("Tepsi okunuyor...");
            var satirlar = await uyg.Izleyici.KarsilastirAsync();
            SatirlariGoster(satirlar);
            DurumYaz($"{DateTime.Now:HH:mm:ss} itibarıyla: " +
                     $"{satirlar.Count(s => s.Durum == SimgeDurumu.Eksik)} eksik, " +
                     $"{satirlar.Count(s => s.Durum == SimgeDurumu.Calismiyor)} çalışmıyor, " +
                     $"{satirlar.Count(s => s.Durum == SimgeDurumu.Yeni)} görüntüde olmayan");
            GoruntuBilgisiniYaz();
        }

        static string DurumMetni(SimgeDurumu d) => d switch
        {
            SimgeDurumu.Tepside => "Tepside",
            SimgeDurumu.Eksik => "Çalışıyor, simgesi yok",
            SimgeDurumu.Calismiyor => "Çalışmıyor",
            _ => "Görüntüde yok (yeni)"
        };

        static string AlanMetni(string alan) => alan switch
        {
            "görünür" => "Windows, görünür alan",
            "taşma" => "Windows, gizli simgeler",
            "tepsi" => "Windows",
            _ => ""
        };

        static string BaslatmaMetni(KayitliSimge k)
        {
            if (k == null) return "";
            return k.Tur switch
            {
                BaslatmaTuru.PaketUygulamasi => "Mağaza uygulaması",
                BaslatmaTuru.PaketBileseni => "Mağaza bileşeni (" + (k.PaketBilesenTuru ?? "") + ")",
                _ => "Doğrudan"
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
                                        AlanMetni(s.Alan) + (string.IsNullOrEmpty(s.Alan) || !dfVar ? "" : " + DisplayFusion"),
                                        string.IsNullOrEmpty(s.Alan) ? "" : ekranlar,
                                        a.KorumaliMi(s.SurecAdi),
                                        s.Ipucu, BaslatmaMetni(s.Kayit) + (s.Kayit != null && a.YoneticiIleMi(s.SurecAdi) ? ", yönetici" : ""),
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
            Gunluk.Yaz($"{s.SurecAdi} korumalı listesine {(deger ? "eklendi" : "çıkarıldı")}");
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
            if (hedef.Count == 0) { Bilgi("Seçili satırlarda çalıştığı hâlde simgesi eksik bir uygulama yok."); return; }
            Kilitle(true);
            try
            {
                var reddedilenSatirlar = new List<KarsilastirmaSatiri>();
                foreach (var s in hedef)
                {
                    DurumYaz($"{s.SurecAdi}: TaskbarCreated gönderiliyor...");
                    var r = await Task.Run(() => Surecler.IletiGonder(s.Kayit));
                    Gunluk.Yaz($"Elle TaskbarCreated -> {s.SurecAdi}: {r.Pencere} pencere, {r.Gonderilen} gönderildi" +
                               (r.Reddedilen > 0 ? $", {r.Reddedilen} reddedildi" : ""));
                    if (r.Gonderilen == 0 && r.Reddedilen > 0) reddedilenSatirlar.Add(s);
                }

                // Yükseltilmiş sürecin pencerelerine yalnızca yönetici yetkili bir süreç ileti gönderebilir (UIPI)
                var reddedilen = new List<string>();
                var uygunlar = reddedilenSatirlar.Where(x => Yonetici.Uygun(x.Kayit)).ToList();
                reddedilen.AddRange(reddedilenSatirlar.Except(uygunlar).Select(x => x.SurecAdi));
                if (uygunlar.Count > 0 && Soru(
                        "Şu uygulamalar yönetici yetkisiyle çalıştığı için ileti normal yetkiyle gönderilemedi:\n" +
                        Liste(uygunlar.Select(x => x.SurecAdi)) +
                        "\n\nYönetici izniyle gönderilsin mi? Windows her uygulama için izin ister."))
                {
                    foreach (var s in uygunlar)
                    {
                        DurumYaz($"{s.SurecAdi}: yönetici izniyle TaskbarCreated gönderiliyor...");
                        string hata = await YoneticiIle(Yonetici.Islem.Ileti, s.Kayit);
                        Gunluk.Yaz($"Yönetici izniyle TaskbarCreated -> {s.SurecAdi}: {hata ?? "gönderildi"}");
                        if (hata != null) reddedilen.Add($"{s.SurecAdi} ({hata})");
                    }
                }
                else reddedilen.AddRange(uygunlar.Select(x => x.SurecAdi));
                DurumYaz("Simgelerin gelmesi için 8 saniye bekleniyor...");
                await Task.Delay(8000);
                var yeni = await uyg.Izleyici.KarsilastirAsync();
                SatirlariGoster(yeni);
                var hala = new HashSet<string>(yeni.Where(x => x.Durum == SimgeDurumu.Eksik).Select(x => x.SurecAdi), StringComparer.OrdinalIgnoreCase);
                var gelen = hedef.Where(x => !hala.Contains(x.SurecAdi)).Select(x => x.SurecAdi).ToList();
                var kalan = hedef.Where(x => hala.Contains(x.SurecAdi)).Select(x => x.SurecAdi).ToList();
                Gunluk.Yaz($"Elle ileti sonucu: geri gelen {gelen.Count}, hâlâ eksik {kalan.Count}");
                Bilgi((gelen.Count > 0 ? "Simgesi geri gelen:\n" + Liste(gelen) + "\n\n" : "") +
                      (kalan.Count > 0 ? "Hâlâ eksik (yeniden başlatmayı deneyebilirsiniz):\n" + Liste(kalan) + "\n\n" : "") +
                      (reddedilen.Count > 0 ? "Yönetici yetkisi nedeniyle ileti gönderilemeyen:\n" + Liste(reddedilen) : ""));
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
                    ? "Seçilenlerin hepsi korumalı. Korumalı uygulamalar kapatılıp açılmaz:\n" + Liste(korumali)
                    : "Seçili satırlarda çalıştığı hâlde simgesi eksik bir uygulama yok.");
                return;
            }
            string soru = "Şu uygulamalar kapatılıp yeniden açılacak:\n" + Liste(hedef.Select(s => s.SurecAdi)) +
                          $"\n\nÖnce pencerelerine kapan iletisi gönderilir; {uyg.Ayar.KapanmaBeklemesiSn} saniyede kapanmayanlar zorla sonlandırılır." +
                          (korumali.Count > 0 ? "\n\nKorumalı oldukları için atlanacak:\n" + Liste(korumali) : "") +
                          "\n\nDevam edilsin mi?";
            if (MessageBox.Show(soru, "Yeniden başlat", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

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
                        DurumYaz($"{s.SurecAdi} yönetici yetkisiyle yeniden başlatılıyor; Windows izin isteyebilir...");
                        string hata = await YoneticiIle(Yonetici.Islem.YenidenBaslat, s.Kayit);
                        if (hata != null)
                        {
                            Gunluk.Yaz($"Yönetici yetkisiyle yeniden başlatılamadı: {s.SurecAdi} - {hata}");
                            sonuclar.Add($"{s.SurecAdi}: {hata}");
                            continue;
                        }
                        sonuclar.Add(await Denetle(s.Kayit, zaman, "yönetici yetkisiyle yeniden başlatıldı"));
                        baslatilanlar.Add(s.SurecAdi);
                        continue;
                    }

                    DurumYaz($"{s.SurecAdi} kapatılıyor...");
                    var kalan = await Task.Run(() => Surecler.Kapat(pidler, uyg.Ayar.KapanmaBeklemesiSn));
                    if (kalan.Count > 0)
                    {
                        Gunluk.Yaz($"Kapatılamadı, başlatılmadı: {s.SurecAdi} ({string.Join(", ", kalan)})");
                        sonuclar.Add($"{s.SurecAdi}: kapatılamadı" +
                                     (yukseltilmis ? " (yönetici yetkisiyle çalışıyor; Mağaza uygulaması olduğu için yardımcıyla kapatılamaz)" : "") +
                                     ", başlatılmadı");
                        continue;
                    }
                    DurumYaz($"{s.SurecAdi} başlatılıyor...");
                    sonuclar.Add(await BaslatVeDenetle(s.Kayit, zaman, "yeniden başlatıldı"));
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
                    ? "Seçilenlerin hepsi korumalı; onları kendiniz başlatın:\n" + Liste(korumali)
                    : "Seçili satırlarda çalışmayan bir uygulama yok.");
                return;
            }
            string soru = "Şu uygulamalar anlık görüntüdeki komut satırıyla başlatılacak:\n" +
                          string.Join("\n", hedef.Select(s => $"  {s.SurecAdi}: {Kisa(s.KomutSatiri ?? s.Yol)}")) +
                          "\n\nDevam edilsin mi?";
            if (MessageBox.Show(soru, "Başlat", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;

            Kilitle(true);
            var sonuclar = new List<string>();
            try
            {
                foreach (var s in hedef)
                {
                    DurumYaz($"{s.SurecAdi} başlatılıyor...");
                    sonuclar.Add(await BaslatVeDenetle(s.Kayit, DateTime.Now, "başlatıldı"));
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
                DurumYaz("Sıralı başlatma, şu anki uygulama bitince durdurulacak...");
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
                    ? "Çalışmayan uygulamaların hepsi korumalı; onları kendiniz başlatın:\n" + Liste(korumali)
                    : "Anlık görüntüde olup çalışmayan bir uygulama yok.");
                return;
            }

            int esik = Math.Clamp(a.SiraliBaslatmaCpuEsigi, 5, 100);
            int enAz = Math.Max(0, a.SiraliBaslatmaEnAzSn);
            int enCok = Math.Max(enAz, a.SiraliBaslatmaEnCokSn);
            string soru = $"Anlık görüntüde olup çalışmayan {hedef.Count} uygulama bu sırayla başlatılacak:\n" +
                          Liste(hedef.Select(s => s.SurecAdi + (a.YoneticiIleMi(s.SurecAdi) ? " (yönetici izniyle)" : ""))) +
                          $"\n\nHer uygulamadan önce toplam işlemci kullanımının %{esik} altına inmesi beklenir. " +
                          $"İki başlatma arasında en az {enAz}, en çok {enCok} saniye geçer. " +
                          "Sırası gelene kadar kendiliğinden açılan uygulama atlanır. \"Durdur\" ile istediğiniz an durdurabilirsiniz." +
                          (korumali.Count > 0 ? "\n\nKorumalı oldukları için atlanacak:\n" + Liste(korumali) : "") +
                          "\n\nDevam edilsin mi?";
            if (!Soru(soru)) return;

            siraliIptal = new CancellationTokenSource();
            var iptal = siraliIptal.Token;
            Kilitle(true);
            siraliDugme.Text = "Durdur";
            var sonuclar = new List<string>();
            var baslatilanlar = new List<string>();
            int sira = 0;
            Gunluk.Yaz($"Sıralı başlatma başladı: {hedef.Count} uygulama, eşik %{esik}, {enAz}-{enCok} sn");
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
                        Gunluk.Yaz($"Sıralı başlatma: {s.SurecAdi} kendiliğinden açılmış, atlandı");
                        sonuclar.Add($"{s.SurecAdi}: kendiliğinden açılmış, atlandı");
                        continue;
                    }
                    DurumYaz($"{no} {s.SurecAdi} başlatılıyor...");
                    string sonuc = await BaslatVeDenetle(s.Kayit, DateTime.Now, "başlatıldı");
                    sonuclar.Add(sonuc);
                    // BaslatVeDenetle'nin başarılı sonucu "... başlatıldı" ile biter
                    if (sonuc.EndsWith("başlatıldı", StringComparison.Ordinal)) baslatilanlar.Add(s.SurecAdi);
                    olcer.Olc();   // bekleme bu uygulamanın açılışından sonraki ölçümle başlasın
                }
                if (sira < hedef.Count)
                {
                    var kalan = hedef.Skip(sira).Select(s => s.SurecAdi).ToList();
                    Gunluk.Yaz("Sıralı başlatma durduruldu; başlatılmayan: " + string.Join(", ", kalan));
                    sonuclar.Add("\nDurduruldu. Başlatılmayan:\n" + Liste(kalan));
                }
                await SimgeleriBekle(baslatilanlar, sonuclar);
            }
            finally
            {
                siraliIptal.Dispose();
                siraliIptal = null;
                siraliDugme.Text = "Çalışmayanları başlat";
                Kilitle(false);
                DurumYaz("");
            }
            Gunluk.Yaz($"Sıralı başlatma bitti: {baslatilanlar.Count} uygulama başlatıldı");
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
                DurumYaz($"{no} {ad} için bekleniyor: işlemci %{cpu:0} (eşik %{esik}), {gecen}/{enCok} sn");
                if (gecen >= enAz && sakin >= 3) return;
                if (gecen >= enCok)
                {
                    Gunluk.Yaz($"Sıralı başlatma: işlemci {enCok} sn içinde %{esik} altına inmedi (son ölçüm %{cpu:0}); {ad} yine de başlatılıyor");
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

        async Task<string> BaslatVeDenetle(KayitliSimge k, DateTime zaman, string basari)
        {
            string hata;
            if (uyg.Ayar.YoneticiIleMi(k.SurecAdi) && Yonetici.Uygun(k))
            {
                DurumYaz($"{k.SurecAdi} yönetici yetkisiyle başlatılıyor; Windows izin isteyebilir...");
                hata = await YoneticiIle(Yonetici.Islem.Baslat, k);
                basari = "yönetici yetkisiyle " + basari;
            }
            else
            {
                bool gerekli = false;
                hata = await Task.Run(() => Surecler.Baslat(k, out gerekli));
                if (hata != null && gerekli && Yonetici.Uygun(k) && Soru(
                        $"{k.SurecAdi} yönetici yetkisi istiyor; normal yetkiyle başlatılamadı (Windows hata 740).\n\n" +
                        "Yönetici izniyle başlatılsın mı? Evet derseniz bundan sonra da yönetici yetkisiyle başlatılır. " +
                        "Bunu sağ tık menüsünden ya da Ayarlar > Yönetici yetkisiyle başlatılanlar'dan kaldırabilirsiniz."))
                {
                    Ayarlar.Ayarla(uyg.Ayar.YoneticiIleBaslatilanlar, k.SurecAdi, true);
                    uyg.AyarlariKaydet();
                    Gunluk.Yaz($"{k.SurecAdi} yönetici yetkisiyle başlatılanlar listesine eklendi (hata 740)");
                    DurumYaz($"{k.SurecAdi} yönetici yetkisiyle başlatılıyor; Windows izin isteyebilir...");
                    hata = await YoneticiIle(Yonetici.Islem.Baslat, k);
                    basari = "yönetici yetkisiyle " + basari;
                }
            }
            if (hata != null)
            {
                Gunluk.Yaz($"Başlatılamadı: {k.SurecAdi} - {hata}");
                return $"{k.SurecAdi}: başlatılamadı - {hata}";
            }
            return await Denetle(k, zaman, basari);
        }

        /// <summary>Başlatmadan birkaç saniye sonra uygulamanın hâlâ çalıştığını denetler.</summary>
        async Task<string> Denetle(KayitliSimge k, DateTime zaman, string basari)
        {
            await Task.Delay(5000);
            if (!await Task.Run(() => Surecler.YeniSurecVar(k.Yol, zaman)))
            {
                Gunluk.Yaz($"Başlatıldı ama kendini kapattı: {k.SurecAdi}");
                return $"{k.SurecAdi}: başlatıldı ama birkaç saniye içinde kapandı";
            }
            Gunluk.Yaz($"{char.ToUpper(basari[0]) + basari.Substring(1)}: {k.SurecAdi}");
            return $"{k.SurecAdi}: {basari}";
        }

        async Task SimgeleriBekle(List<string> adlar, List<string> sonuclar)
        {
            if (adlar.Count == 0) return;
            DurumYaz("Simgelerin gelmesi için 20 saniye bekleniyor...");
            await Task.Delay(20000);
            var yeni = await uyg.Izleyici.KarsilastirAsync();
            SatirlariGoster(yeni);
            var tepside = new HashSet<string>(yeni.Where(x => x.Durum == SimgeDurumu.Tepside).Select(x => x.SurecAdi), StringComparer.OrdinalIgnoreCase);
            var gelmeyen = adlar.Where(a => !tepside.Contains(a)).ToList();
            if (gelmeyen.Count > 0)
            {
                Gunluk.Yaz("Başlatıldı ama simgesi gelmedi: " + string.Join(", ", gelmeyen));
                sonuclar.Add("\nSimgesi henüz gelmeyen: " + string.Join(", ", gelmeyen) +
                             "\nBazı uygulamalar simgesini geç ekler; bir dakika sonra Yenile ile bakın.");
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
