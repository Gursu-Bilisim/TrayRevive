using System;
using System.Collections;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TrayRevive.Cekirdek;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Anlık görüntü kaydedilmeden önce hangi simgelerin kalacağını ve hangilerinin çıkarılacağını seçtirir.
    /// İşaretli satırlar yeni görüntüye yazılır, işareti kaldırılanlar görüntüden çıkar.
    /// </summary>
    public sealed class AnlikGoruntuForm : Form
    {
        readonly ListView liste = new GrupluListe
        {
            Dock = DockStyle.Fill, View = View.Details, CheckBoxes = true, FullRowSelect = true,
            ShowItemToolTips = true, HideSelection = false
        };
        readonly Label ozet = new Label { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(3, 9, 12, 3) };
        readonly Button kaydet = new Button { Text = Dil.M("Save"), DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 0) };
        bool dolduruluyor;
        readonly Siralayici siralayici = new Siralayici();

        /// <summary>Kaydet'e basıldığında işaretli kayıtlar, listedeki sırayla.</summary>
        public List<KayitliSimge> Secilenler { get; private set; } = new List<KayitliSimge>();

        /// <param name="tepsidekiler">Şu an tepside olan ve yeni görüntüye girecek simgeler.</param>
        /// <param name="tepsideOlmayanlar">Önceki görüntüde olup şu an tepside olmayanlar.</param>
        /// <param name="oncekiSurecler">Önceki görüntüdeki süreç adları; görüntü yoksa null.</param>
        public AnlikGoruntuForm(List<KayitliSimge> tepsidekiler, List<KayitliSimge> tepsideOlmayanlar, HashSet<string> oncekiSurecler)
        {
            Text = Dil.M("Snapshot - choose what to keep");
            AutoScaleMode = AutoScaleMode.Dpi;
            MinimumSize = new Size(560, 360);
            PencereYerleri.Bagla(this, "AnlikGoruntu", new Size(900, 600));
            ShowInTaskbar = false;
            MinimizeBox = false;
            Icon = UygulamaSimgesi.Pencere();
            Tema.BaslikCubugu(this);

            var aciklama = new Label
            {
                AutoSize = true, Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 8),
                Text = Dil.M("Checked icons are saved to the new snapshot; unchecked ones are removed from it. An app removed from the snapshot is not watched: its icon is not brought back when lost, and \"Start missing apps\" does not start it. If it shows up in the tray later, it appears in the list as a yellow (new) row.")
            };

            liste.Columns.Add(Dil.M("App"), 170);
            liste.Columns.Add(Dil.M("Status"), 190);
            liste.Columns.Add(Dil.M("Tooltip"), 220);
            liste.Columns.Add(Dil.M("Path"), 300);
            var gTepside = new ListViewGroup("tepside", Dil.M("In the tray now ({0})", tepsidekiler.Count));
            var gDisarida = new ListViewGroup("disarida", Dil.M("In the previous snapshot, not in the tray now ({0})", tepsideOlmayanlar.Count));
            liste.Groups.Add(gTepside);
            liste.Groups.Add(gDisarida);

            dolduruluyor = true;
            liste.BeginUpdate();
            foreach (var k in tepsidekiler)
            {
                bool yeni = oncekiSurecler != null && !oncekiSurecler.Contains(k.SurecAdi);
                Ekle(k, gTepside, yeni ? Dil.M("In the tray, not in the previous snapshot") : Dil.M("In the tray"), yeni ? Tema.YeniZemin : (Color?)null);
            }
            foreach (var k in tepsideOlmayanlar)
            {
                bool calisiyor = Surecler.YoldakiSurecler(k.Yol).Count > 0;
                Ekle(k, gDisarida, calisiyor ? Dil.M("Running, icon missing") : Dil.M("Not running"),
                     calisiyor ? Tema.EksikZemin : (Color?)null, gri: !calisiyor);
            }
            liste.EndUpdate();
            dolduruluyor = false;
            liste.ItemChecked += (s, e) => { if (!dolduruluyor) OzetiYaz(); };
            liste.ColumnClick += (s, e) => Sirala(e.Column);

            var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
            dugmeler.Controls.Add(Dugme(Dil.M("Check all"), () => Isaretle(_ => true)));
            dugmeler.Controls.Add(Dugme(Dil.M("Check none"), () => Isaretle(_ => false)));
            dugmeler.Controls.Add(Dugme(Dil.M("Uncheck those not in the tray"), () => Isaretle(o => o.Group != gDisarida)));
            dugmeler.Controls.Add(ozet);

            var iptal = new Button { Text = Dil.M("Cancel"), DialogResult = DialogResult.Cancel, AutoSize = true, MinimumSize = new Size(90, 0) };
            var alt = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
            alt.Controls.Add(iptal);
            alt.Controls.Add(kaydet);
            AcceptButton = kaydet;
            CancelButton = iptal;

            var ana = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Padding = new Padding(8) };
            // Sütun pencere genişliğinde kalsın; kural verilmezse uzun bir metin sütunu pencereden taşırır
            ana.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            ana.Controls.Add(aciklama, 0, 0);
            ana.Controls.Add(liste, 0, 1);
            ana.Controls.Add(dugmeler, 0, 2);
            ana.Controls.Add(alt, 0, 3);
            Controls.Add(ana);

            Shown += (s, e) =>
            {
                // Sütun genişlikleri piksel; yüksek DPI'da içeriğe göre yeniden ayarlansın (-2: başlık ve içerik)
                foreach (ColumnHeader c in liste.Columns) c.Width = -2;
                Activate();
            };
            OzetiYaz();
        }

        void Ekle(KayitliSimge k, ListViewGroup grup, string durum, Color? arka, bool gri = false)
        {
            var o = new ListViewItem(new[] { k.SurecAdi, durum, k.Ipucu ?? "", k.Yol ?? "" }, grup)
            {
                Tag = k, Checked = true,
                ToolTipText = string.IsNullOrEmpty(k.KomutSatiri) ? k.Yol : k.KomutSatiri
            };
            if (arka.HasValue) o.BackColor = arka.Value;
            if (gri) o.ForeColor = SystemColors.GrayText;
            liste.Items.Add(o);
        }

        static Button Dugme(string metin, Action is_)
        {
            var b = new Button { Text = metin, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(6, 2, 6, 2) };
            b.Click += (s, e) => is_();
            return b;
        }

        void Isaretle(Func<ListViewItem, bool> kosul)
        {
            dolduruluyor = true;
            liste.BeginUpdate();
            foreach (ListViewItem o in liste.Items) o.Checked = kosul(o);
            liste.EndUpdate();
            dolduruluyor = false;
            OzetiYaz();
        }

        // ------------------------------------------------------------------ sıralama

        /// <summary>Başlığa ilk tıklamada A'dan Z'ye, aynı başlığa yeniden tıklamada Z'den A'ya; satırlar gruplarında kalır.</summary>
        void Sirala(int sutun)
        {
            if (liste.ListViewItemSorter != null && siralayici.Sutun == sutun) siralayici.Artan = !siralayici.Artan;
            else { siralayici.Sutun = sutun; siralayici.Artan = true; }
            liste.BeginUpdate();
            liste.ListViewItemSorter = siralayici;   // atanınca sıralar
            liste.Sort();
            liste.EndUpdate();
            OkuGoster();
        }

        /// <summary>Türkçe alfabeyle, büyük-küçük harf ayırmadan; eşitlikte uygulama adına göre.</summary>
        sealed class Siralayici : IComparer
        {
            static readonly StringComparer Karsilastir = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), true);
            public int Sutun;
            public bool Artan = true;

            public int Compare(object x, object y)
            {
                var a = (ListViewItem)x;
                var b = (ListViewItem)y;
                int r = Karsilastir.Compare(a.SubItems[Sutun].Text, b.SubItems[Sutun].Text);
                if (r == 0 && Sutun != 0) r = Karsilastir.Compare(a.Text, b.Text);
                return Artan ? r : -r;
            }
        }

        // Başlıktaki sıralama oku: WinForms ListView bunu sunmuyor, başlık denetimine doğrudan yazılır
        const int LVM_GETHEADER = 0x101F, HDM_GETITEMW = 0x120B, HDM_SETITEMW = 0x120C;
        const uint HDI_FORMAT = 0x0004;
        const int HDF_SORTDOWN = 0x0200, HDF_SORTUP = 0x0400;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct HDITEM
        {
            public uint mask;
            public int cxy;
            public IntPtr pszText;
            public IntPtr hbm;
            public int cchTextMax;
            public int fmt;
            public IntPtr lParam;
            public int iImage;
            public int iOrder;
            public uint type;
            public IntPtr pvFilter;
            public uint state;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        static extern IntPtr BaslikAl(IntPtr hwnd, int mesaj, IntPtr w, IntPtr l);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        static extern IntPtr BaslikOgesi(IntPtr hwnd, int mesaj, IntPtr w, ref HDITEM l);

        void OkuGoster()
        {
            IntPtr baslik = BaslikAl(liste.Handle, LVM_GETHEADER, IntPtr.Zero, IntPtr.Zero);
            if (baslik == IntPtr.Zero) return;
            for (int i = 0; i < liste.Columns.Count; i++)
            {
                var h = new HDITEM { mask = HDI_FORMAT };
                if (BaslikOgesi(baslik, HDM_GETITEMW, (IntPtr)i, ref h) == IntPtr.Zero) continue;
                h.fmt &= ~(HDF_SORTUP | HDF_SORTDOWN);
                if (i == siralayici.Sutun) h.fmt |= siralayici.Artan ? HDF_SORTUP : HDF_SORTDOWN;
                BaslikOgesi(baslik, HDM_SETITEMW, (IntPtr)i, ref h);
            }
        }

        void OzetiYaz()
        {
            int secili = liste.CheckedItems.Count;
            ozet.Text = Dil.M("To save: {0}   To remove: {1}", secili, liste.Items.Count - secili);
            kaydet.Enabled = secili > 0;
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (DialogResult == DialogResult.OK)
                Secilenler = liste.Items.Cast<ListViewItem>().Where(o => o.Checked).Select(o => (KayitliSimge)o.Tag).ToList();
            base.OnFormClosing(e);
        }
    }
}
