using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Programın açık ya da koyu teması (Ayarlar.Tema: "otomatik", "acik", "koyu").
    ///
    /// Pencereler: WinForms'un koyu kipi (Application.SetColorMode) yalnızca program açılırken, ilk pencereden
    /// önce ayarlanabilir; tema değişince program yeniden başlatılır. Otomatik seçimde Windows'un uygulama teması
    /// (AppsUseLightTheme) kayıt defterinden okunur; WinForms'un kendi "System" kipi yalnızca Windows 11'de
    /// çalıştığı için kullanılmaz. Koyu kipin boyamadığı yerler (başlık çubuğu, liste, satır renkleri) burada
    /// ayrıca boyanır.
    ///
    /// Menüler kendi çizicimizle boyanır. Pencerelerdeki menüler pencerelerle aynı temadadır. Tepsi menüsü,
    /// Windows'un kendi tepsi menüleri gibi otomatik seçimde görev çubuğu temasını (SystemUsesLightTheme) izler
    /// ve Windows'ta tema değişince hemen güncellenir. Tepsi simgesinin renk takımı da görev çubuğu temasına bağlıdır.
    /// Yüksek karşıtlık kipinde sistemin renkleri ve çizicisi kullanılır.
    /// </summary>
    internal static class Tema
    {
        const string ANAHTAR = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        /// <summary>Tema seçenekleri: kod ve görünen ad.</summary>
        public static readonly (string Kod, string Ad)[] Secenekler =
        {
            ("otomatik", Dil.M("Follow Windows")),
            ("acik", Dil.M("Light")),
            ("koyu", Dil.M("Dark"))
        };

        /// <summary>Görev çubuğu ve tepsi açık temada mı. Değer yoksa (eski Windows 10) görev çubuğu koyudur.</summary>
        public static bool GorevCubuguAcik => Oku("SystemUsesLightTheme", false);

        /// <summary>Uygulamalar açık temada mı. Değer yoksa açıktır.</summary>
        public static bool UygulamalarAcik => Oku("AppsUseLightTheme", true);

        static bool Oku(string ad, bool varsayilan)
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(ANAHTAR);
                return k?.GetValue(ad) is int v ? v != 0 : varsayilan;
            }
            catch { return varsayilan; }
        }

        /// <summary>Pencereler bu oturumda koyu mu; program açılırken belirlenir ve kapanana kadar değişmez.</summary>
        public static bool PencereKoyu { get; private set; }

        /// <summary>Program açılırken seçilen tema; ayar sonradan değişirse yeniden başlatma gerekir.</summary>
        public static string AcilistakiSecim { get; private set; } = "otomatik";

        static string secim = "otomatik";

        /// <summary>
        /// Program.Main'de, ilk pencere ya da menü oluşturulmadan önce çağrılır: pencerelerin temasını belirler.
        /// </summary>
        public static void PencereleriAyarla(string tema)
        {
            AcilistakiSecim = secim = tema ?? "otomatik";
            PencereKoyu = !SystemInformation.HighContrast &&
                          (secim == "koyu" || (secim != "acik" && !UygulamalarAcik));
#pragma warning disable WFO5001 // WinForms koyu kipi .NET 10'da deneysel
            Application.SetColorMode(PencereKoyu ? SystemColorMode.Dark : SystemColorMode.Classic);
#pragma warning restore WFO5001
        }

        /// <summary>Ayar değişince tepsi menüsünün yeni seçime göre boyanması için.</summary>
        public static void SecimiGuncelle(string tema)
        {
            secim = tema ?? "otomatik";
            MenuleriBoya();
        }

        /// <summary>Görev çubuğu teması değişince arayüz iş parçacığında tetiklenir (tepsi simgesi ve menüsü için).</summary>
        public static event Action Degisti;

        static SynchronizationContext arayuz;
        static bool sonGorevCubugu, sonUygulama;
        static ToolStrip tepsiMenusu;

        /// <summary>Arayüz iş parçacığından, ilk menü oluşturulmadan önce bir kez çağrılır.</summary>
        public static void Baslat()
        {
            arayuz = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
            sonGorevCubugu = GorevCubuguAcik;
            sonUygulama = UygulamalarAcik;
            MenuleriBoya();
            SystemEvents.UserPreferenceChanged += TercihDegisti;
        }

        public static void Durdur() => SystemEvents.UserPreferenceChanged -= TercihDegisti;

        /// <summary>Tepsi menüsü görev çubuğu temasıyla, pencerelerdeki menülerden ayrı boyanır.</summary>
        public static void TepsiMenusunuKaydet(ToolStrip menu)
        {
            tepsiMenusu = menu;
            MenuleriBoya();
        }

        static void TercihDegisti(object s, UserPreferenceChangedEventArgs e)
        {
            // Tema değişikliği "General", yüksek karşıtlık "Accessibility" kategorisinde gelir
            if (e.Category != UserPreferenceCategory.General && e.Category != UserPreferenceCategory.Accessibility) return;
            arayuz.Post(_ =>
            {
                bool g = GorevCubuguAcik, u = UygulamalarAcik;
                if (g == sonGorevCubugu && u == sonUygulama && e.Category == UserPreferenceCategory.General) return;
                sonGorevCubugu = g;
                sonUygulama = u;
                MenuleriBoya();
                Degisti?.Invoke();
            }, null);
        }

        /// <summary>
        /// Pencerelerdeki menüler ToolStripManager'ın çizicisini kullanır; onu değiştirmek hepsini yeniden boyar.
        /// Tepsi menüsünün kendi çizicisi vardır.
        /// </summary>
        public static void MenuleriBoya()
        {
            if (SystemInformation.HighContrast)
            {
                ToolStripManager.RenderMode = ToolStripManagerRenderMode.System;
                if (tepsiMenusu != null) tepsiMenusu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
                return;
            }
            bool tepsiKoyu = secim == "koyu" || (secim != "acik" && !GorevCubuguAcik);
            ToolStripManager.Renderer = Cizici(PencereKoyu);
            if (tepsiMenusu != null) tepsiMenusu.Renderer = Cizici(tepsiKoyu);
        }

        static ToolStripRenderer Cizici(bool koyu) => koyu ? new KoyuCizici() : new ToolStripProfessionalRenderer();

        // ------------------------------------------------------------------ pencere renkleri

        public static readonly Color KoyuZemin = Color.FromArgb(32, 32, 32);
        public static readonly Color KoyuPanel = Color.FromArgb(43, 43, 43);
        public static readonly Color KoyuCizgi = Color.FromArgb(70, 70, 70);
        public static readonly Color KoyuYazi = Color.FromArgb(242, 242, 242);

        /// <summary>Listede "çalışıyor, simgesi yok" satırının zemini.</summary>
        public static Color EksikZemin => PencereKoyu ? Color.FromArgb(92, 40, 44) : Color.MistyRose;

        /// <summary>Listede "anlık görüntüde yok (yeni)" satırının zemini.</summary>
        public static Color YeniZemin => PencereKoyu ? Color.FromArgb(78, 70, 28) : Color.LightYellow;

        /// <summary>Koyu kipte DataGridView'in koyu kipin boyamadığı renklerini ayarlar.</summary>
        public static void Izgara(DataGridView g)
        {
            if (!PencereKoyu) return;
            g.EnableHeadersVisualStyles = false;
            g.BackgroundColor = KoyuZemin;
            g.GridColor = KoyuCizgi;
            g.DefaultCellStyle.BackColor = KoyuZemin;
            g.DefaultCellStyle.ForeColor = KoyuYazi;
            g.DefaultCellStyle.SelectionBackColor = Color.FromArgb(0, 95, 140);
            g.DefaultCellStyle.SelectionForeColor = Color.White;
            g.ColumnHeadersDefaultCellStyle.BackColor = KoyuPanel;
            g.ColumnHeadersDefaultCellStyle.ForeColor = KoyuYazi;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = KoyuPanel;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.Single;
        }

        [DllImport("dwmapi.dll")]
        static extern int DwmSetWindowAttribute(IntPtr hwnd, int ozellik, ref int deger, int boyut);

        /// <summary>
        /// Başlık çubuğunu pencerenin temasına uydurur. DWMWA_USE_IMMERSIVE_DARK_MODE Windows 10 20H1 ve sonrasında 20,
        /// daha eski Windows 10 derlemelerinde 19'dur.
        /// </summary>
        public static void BaslikCubugu(Form f)
        {
            void Uygula()
            {
                int deger = PencereKoyu ? 1 : 0;
                if (DwmSetWindowAttribute(f.Handle, 20, ref deger, sizeof(int)) != 0)
                    DwmSetWindowAttribute(f.Handle, 19, ref deger, sizeof(int));
            }
            if (f.IsHandleCreated) Uygula();
            else f.HandleCreated += (s, e) => Uygula();
        }

        // ------------------------------------------------------------------ koyu menü çizicisi

        static readonly Color Zemin = Color.FromArgb(43, 43, 43);
        static readonly Color Secili = Color.FromArgb(65, 65, 65);
        static readonly Color Cizgi = Color.FromArgb(80, 80, 80);
        static readonly Color Yazi = Color.FromArgb(242, 242, 242);
        static readonly Color SonukYazi = Color.FromArgb(130, 130, 130);

        sealed class KoyuRenkler : ProfessionalColorTable
        {
            public KoyuRenkler() { UseSystemColors = false; }
            public override Color ToolStripDropDownBackground => Zemin;
            public override Color ImageMarginGradientBegin => Zemin;
            public override Color ImageMarginGradientMiddle => Zemin;
            public override Color ImageMarginGradientEnd => Zemin;
            public override Color MenuBorder => Cizgi;
            public override Color MenuItemBorder => Secili;
            public override Color MenuItemSelected => Secili;
            public override Color MenuItemSelectedGradientBegin => Secili;
            public override Color MenuItemSelectedGradientEnd => Secili;
            public override Color MenuItemPressedGradientBegin => Zemin;
            public override Color MenuItemPressedGradientMiddle => Zemin;
            public override Color MenuItemPressedGradientEnd => Zemin;
            public override Color SeparatorDark => Cizgi;
            public override Color SeparatorLight => Zemin;
            public override Color CheckBackground => Secili;
            public override Color CheckSelectedBackground => Cizgi;
            public override Color CheckPressedBackground => Cizgi;
            // Üst menü çubuğu pencerenin zemin rengini alır
            public override Color MenuStripGradientBegin => SystemColors.Control;
            public override Color MenuStripGradientEnd => SystemColors.Control;
            public override Color ToolStripBorder => Zemin;
        }

        sealed class KoyuCizici : ToolStripProfessionalRenderer
        {
            public KoyuCizici() : base(new KoyuRenkler()) { RoundedEdges = false; }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                // Pencere açıkken üst menü çubuğundaki seçili olmayan öğe açık zeminde durur; yazısı koyu kalmalı
                if (e.Item.Owner is MenuStrip && !PencereKoyu && !e.Item.Selected && !e.Item.Pressed)
                    e.TextColor = e.Item.Enabled ? SystemColors.ControlText : SystemColors.GrayText;
                else
                    e.TextColor = e.Item.Enabled ? Yazi : SonukYazi;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = e.Item != null && !e.Item.Enabled ? SonukYazi : Yazi;
                base.OnRenderArrow(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                // Hazır onay işareti siyah çizilir ve koyu zeminde görünmez; açık renkli bir işaret çizilir
                var r = e.ImageRectangle;
                if (r.Width <= 0) return;
                using (var arka = new SolidBrush(Secili)) e.Graphics.FillRectangle(arka, Rectangle.Inflate(r, 1, 1));
                var g = e.Graphics;
                var eski = g.SmoothingMode;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float k = r.Width;
                using (var kalem = new Pen(e.Item.Enabled ? Yazi : SonukYazi, Math.Max(1.5f, k / 8f)))
                {
                    kalem.StartCap = kalem.EndCap = LineCap.Round;
                    g.DrawLines(kalem, new[]
                    {
                        new PointF(r.Left + k * 0.22f, r.Top + k * 0.52f),
                        new PointF(r.Left + k * 0.42f, r.Top + k * 0.72f),
                        new PointF(r.Left + k * 0.80f, r.Top + k * 0.30f)
                    });
                }
                g.SmoothingMode = eski;
            }
        }
    }
}
