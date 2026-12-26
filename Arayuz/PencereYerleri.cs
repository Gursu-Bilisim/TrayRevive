using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using TrayRevive.Cekirdek;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Pencerelerin boyutunu, konumunu ve tam ekran durumunu ayarlarda (Ayarlar.Pencereler) saklar ve açılışta geri
    /// yükler. Boyut ölçekten bağımsız (96 DPI'ya göre mantıksal piksel), konum ekran pikseli olarak saklanır; ekranlar
    /// farklı ölçekteyse (150% ve 100% gibi) pencere her açılışta büyüyüp küçülmesin diye önce konuma taşınır, sonra
    /// boyutu o ekranın ölçeğiyle hesaplanır. Saklanan konum artık hiçbir ekranda görünmüyorsa (ekran çıkarıldıysa)
    /// pencere varsayılan boyutuyla ortalanır.
    /// </summary>
    internal static class PencereYerleri
    {
        static Ayarlar ayar;
        static Action kaydet;

        public static void Baslat(Ayarlar a, Action kaydetIslemi)
        {
            ayar = a;
            kaydet = kaydetIslemi;
        }

        /// <summary>Pencereyi açılışta yerleştirir, kapanınca ya da gizlenince yerini saklar.</summary>
        /// <param name="varsayilan">İlk açılıştaki boyut, 100% ölçekteki piksel olarak.</param>
        public static void Bagla(Form f, string ad, Size varsayilan)
        {
            f.StartPosition = FormStartPosition.Manual;
            f.Load += (s, e) => Yerlestir(f, ad, varsayilan);
            f.FormClosing += (s, e) => Sakla(f, ad);
            // Ana pencere kapatılınca kapanmaz, gizlenir; o zaman FormClosing'e ulaşılmayabilir
            f.VisibleChanged += (s, e) => { if (!f.Visible && f.IsHandleCreated) Sakla(f, ad); };
        }

        /// <summary>
        /// Listenin sütun genişliklerini saklar ve geri yükler. DataGridView sütunlarını ekranın ölçeğine göre
        /// büyütmez; genişlikler burada 100% ölçekteki piksel olarak tutulur ve pencerenin bulunduğu ekranın ölçeğiyle
        /// uygulanır. Kodda verilen genişlikler varsayılandır. Tutulan değer yalnızca kullanıcı bir sütunu
        /// genişletip daraltınca değişir, bu yüzden ekranlar arasında gidip gelmek yuvarlama hatası biriktirmez.
        /// </summary>
        public static void SutunlariBagla(Form f, DataGridView izgara)
        {
            var genislikler = new Dictionary<string, int>();
            foreach (DataGridViewColumn c in izgara.Columns)
            {
                genislikler[c.Name] = c.Width;
                if (ayar?.SutunGenislikleri != null && ayar.SutunGenislikleri.TryGetValue(c.Name, out int g) && g >= 10 && g <= 4000)
                    genislikler[c.Name] = g;
            }

            bool uygulaniyor = false;
            void Uygula()
            {
                if (f.IsDisposed) return;
                double o = Olcek(f);
                uygulaniyor = true;
                try
                {
                    foreach (DataGridViewColumn c in izgara.Columns)
                        c.Width = Math.Max(c.MinimumWidth, (int)Math.Round(genislikler[c.Name] * o));
                }
                finally { uygulaniyor = false; }
            }

            f.Load += (s, e) => Uygula();
            f.Shown += (s, e) => Uygula();
            // Ölçek değişirken WinForms denetimleri yeniden boyutlar; sütunlar o iş bitince ayarlanır
            f.DpiChanged += (s, e) => { if (f.IsHandleCreated) f.BeginInvoke(new Action(Uygula)); };

            // Sürükleme bitince bir kez gelir. Program dışarıdan kapatılırsa da kaybolmasın diye hemen yazılır.
            izgara.ColumnWidthChanged += (s, e) =>
            {
                if (uygulaniyor || ayar == null) return;
                genislikler[e.Column.Name] = (int)Math.Round(e.Column.Width / Olcek(f));
                ayar.SutunGenislikleri ??= new Dictionary<string, int>();
                ayar.SutunGenislikleri[e.Column.Name] = genislikler[e.Column.Name];
                try { kaydet?.Invoke(); } catch (Exception x) { Gunluk.Yaz(Dil.M("Could not save window position: ") + x.Message); }
            };
        }

        static double Olcek(Form f) => f.DeviceDpi / 96.0;

        [DllImport("user32.dll")]
        static extern IntPtr MonitorFromPoint(Point nokta, uint bayrak);

        [DllImport("shcore.dll")]
        static extern int GetDpiForMonitor(IntPtr ekran, int tur, out uint x, out uint y);

        /// <summary>Noktanın bulunduğu ekranın ölçeği (MDT_EFFECTIVE_DPI); okunamazsa pencerenin ölçeği.</summary>
        static double EkranOlcegi(Point nokta, Form f)
        {
            try
            {
                IntPtr m = MonitorFromPoint(nokta, 2);   // MONITOR_DEFAULTTONEAREST
                if (GetDpiForMonitor(m, 0, out uint dx, out _) == 0 && dx > 0) return dx / 96.0;
            }
            catch { }
            return Olcek(f);
        }

        static Size Boyut(PencereYeri y, double o) =>
            new Size((int)Math.Round(y.Genislik * o), (int)Math.Round(y.Yukseklik * o));

        static void Yerlestir(Form f, string ad, Size varsayilan)
        {
            if (ayar?.Pencereler != null && ayar.Pencereler.TryGetValue(ad, out var y) && Gorunur(y))
            {
                // Boyut hedef ekranın ölçeğiyle: pencere başka ölçekteki bir ekranda açılabilir
                var konum = new Point(y.X, y.Y);
                f.Location = konum;
                f.Size = Boyut(y, EkranOlcegi(new Point(konum.X + 20, konum.Y + 20), f));
                if (y.Buyuk) f.WindowState = FormWindowState.Maximized;
                // Pencere göründükten sonra Windows ölçeği değiştirdiyse (gizli pencere taşınınca bildirilmeyebilir)
                // boyut pencerenin gerçek ölçeğiyle düzeltilir
                void Duzelt(object s, EventArgs e)
                {
                    f.Shown -= Duzelt;
                    if (f.WindowState != FormWindowState.Normal) return;
                    var dogru = Boyut(y, Olcek(f));
                    if (Math.Abs(f.Width - dogru.Width) > 2 || Math.Abs(f.Height - dogru.Height) > 2) f.Size = dogru;
                }
                f.Shown += Duzelt;
                return;
            }

            // İlk açılış: sahibinin ya da farenin bulunduğu ekranda, ölçeğe göre büyütülüp çalışma alanına sığdırılmış
            var ekran = f.Owner != null ? Screen.FromControl(f.Owner) : Screen.FromPoint(Cursor.Position);
            var alan = ekran.WorkingArea;
            double olcek = Olcek(f);
            int g = Math.Min((int)(varsayilan.Width * olcek), (int)(alan.Width * 0.92));
            int h = Math.Min((int)(varsayilan.Height * olcek), (int)(alan.Height * 0.92));
            var merkez = f.Owner != null
                ? new Point(f.Owner.Left + f.Owner.Width / 2, f.Owner.Top + f.Owner.Height / 2)
                : new Point(alan.Left + alan.Width / 2, alan.Top + alan.Height / 2);
            int x = Math.Max(alan.Left, Math.Min(merkez.X - g / 2, alan.Right - g));
            int yy = Math.Max(alan.Top, Math.Min(merkez.Y - h / 2, alan.Bottom - h));
            f.Bounds = new Rectangle(x, yy, g, h);
        }

        /// <summary>Saklanan pencerenin başlık çubuğundan en az 120x40 piksellik bir parça bir ekranda görünüyor mu.</summary>
        static bool Gorunur(PencereYeri y)
        {
            if (y.Genislik < 100 || y.Yukseklik < 60) return false;
            var baslik = new Rectangle(y.X, y.Y, 120, 40);
            return Screen.AllScreens.Any(e => e.WorkingArea.IntersectsWith(baslik) &&
                                              Rectangle.Intersect(e.WorkingArea, baslik).Width >= 60);
        }

        static void Sakla(Form f, string ad)
        {
            if (ayar == null || f.WindowState == FormWindowState.Minimized) return;
            var r = f.WindowState == FormWindowState.Normal ? f.Bounds : f.RestoreBounds;
            if (r.Width <= 0 || r.Height <= 0) return;
            double o = Olcek(f);
            var yeni = new PencereYeri
            {
                X = r.X, Y = r.Y,
                Genislik = (int)Math.Round(r.Width / o), Yukseklik = (int)Math.Round(r.Height / o),
                Buyuk = f.WindowState == FormWindowState.Maximized
            };
            ayar.Pencereler ??= new System.Collections.Generic.Dictionary<string, PencereYeri>();
            if (ayar.Pencereler.TryGetValue(ad, out var eski) && eski.Esit(yeni)) return;
            ayar.Pencereler[ad] = yeni;
            try { kaydet?.Invoke(); } catch (Exception e) { Gunluk.Yaz(Dil.M("Could not save window position: ") + e.Message); }
        }
    }
}
