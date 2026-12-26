using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using TrayRevive.Cekirdek;

namespace TrayRevive.Izleme
{
    /// <summary>
    /// Ana görev çubuğu dışındaki görev çubuklarının donmasını izler: DisplayFusion'ın her ekrana koyduğu
    /// görev çubukları ve Windows'un diğer ekranlardaki kendi görev çubukları (Shell_SecondaryTrayWnd).
    /// Tepsi simgeleri bunlarda yalnızca kopya olarak gösterilir, asıl tepsi Explorer'ın ana görev
    /// çubuğundadır; bu sınıf yalnızca donmaları günlüğe yazar.
    ///
    /// DisplayFusion görev çubukları sınıf adıyla değil konumla bulunur: DisplayFusion sürecinin, bir ekranın
    /// üst ya da alt kenarına yapışık ve o ekran boyunca uzanan (dikey çubukta sol ya da sağ kenar) görünür
    /// pencereleri. Bulunan pencerelerin sınıf adı günlüğe bir kez yazılır.
    ///
    /// Yük: pencereler 5 dakikada bir (ya da biri kapanınca) aranır; her turda aynı iş parçacığındaki
    /// pencerelerden yalnızca biri yoklanır.
    /// </summary>
    internal sealed class EkGorevCubuklari
    {
        // Süreç adı bunlardan biriyle başlayanlar taranır. DisplayFusion 12'de görev çubuklarının süreci
        // DisplayFusion.ui.exe; eski sürümlerde DisplayFusion.exe. Adla başlamak ikisini de kapsar.
        // DisplayFusionService oturum 0'da çalıştığı için, HookApp süreçlerinin de görev çubuğu biçiminde
        // penceresi olmadığı için ayıklanır.
        static readonly string[] Araclar = { "DisplayFusion" };

        /// <summary>Bu oturumda adı araçlardan biriyle başlayan süreçler: (süreç adı, kimlik).</summary>
        static List<(string Ad, uint Pid)> AracSurecleri()
        {
            int oturum = Process.GetCurrentProcess().SessionId;
            var l = new List<(string, uint)>();
            foreach (var p in Process.GetProcesses())
                using (p)
                    try
                    {
                        if (p.SessionId == oturum && Araclar.Any(a => p.ProcessName.StartsWith(a, StringComparison.OrdinalIgnoreCase)))
                            l.Add((p.ProcessName, (uint)p.Id));
                    }
                    catch { }
            return l;
        }
        static readonly TimeSpan AramaAraligi = TimeSpan.FromMinutes(5);

        sealed class Cubuk
        {
            public IntPtr Pencere;
            public uint IsParcacigi;
            public string Arac;     // "DisplayFusion" ya da "Windows"
            public string Sinif;
            public string Ekran;
            public string KisaEkran;
            public string Tanim => Dil.M("{0} taskbar ({1})", Arac, Ekran);
        }

        List<Cubuk> cubuklar = new List<Cubuk>();
        DateTime sonArama = DateTime.MinValue;
        // Donan iş parçacığı -> donmanın başladığı an
        readonly Dictionary<uint, DateTime> donmalar = new Dictionary<uint, DateTime>();

        public bool DonukVar => donmalar.Count > 0;

        /// <summary>Son aramanın tek satırlık özeti; ana pencerede gösterilir.</summary>
        public string Ozet { get; private set; } = Dil.M("not searched yet");

        /// <summary>DisplayFusion görev çubuğu bulunan ekranların kısa adları ("DISPLAY1"); ana pencerenin Ekran sütunu için.</summary>
        public IReadOnlyList<string> DisplayFusionEkranlari { get; private set; } = Array.Empty<string>();
        string sonGunlukOzeti;

        /// <summary>Ekranın adı ve çözünürlüğü: "DISPLAY2 1920x1080", birincil ekransa sonuna "(birincil)".</summary>
        public static string EkranAdi(Screen e)
        {
            if (e == null) return Dil.M("display unknown");
            return $"{AygitAdi(e)} {e.Bounds.Width}x{e.Bounds.Height}" + (e.Primary ? Dil.M(" (primary)") : "");
        }

        /// <summary>Çözünürlüksüz kısa ad: "DISPLAY2 (birincil)", "DISPLAY1".</summary>
        public static string KisaEkranAdi(Screen e) =>
            e == null ? Dil.M("display unknown") : AygitAdi(e) + (e.Primary ? Dil.M(" (primary)") : "");

        static string AygitAdi(Screen e) => e.DeviceName.TrimStart('\\', '.');   // "\\.\DISPLAY2" -> "DISPLAY2"

        /// <summary>Explorer yeniden başlayınca ya da ekran düzeni değişince pencereler yeniden aransın.</summary>
        public void YenidenAra() => sonArama = DateTime.MinValue;

        /// <summary>Arka plan iş parçacığında, izleyicinin her turunda çağrılır.</summary>
        public void Denetle(uint anaGorevCubuguIsParcacigi)
        {
            if (DateTime.Now - sonArama > AramaAraligi || cubuklar.Any(c => !Yerel.IsWindow(c.Pencere)))
                Ara();

            foreach (var grup in cubuklar.GroupBy(c => c.IsParcacigi))
            {
                // Ana görev çubuğuyla aynı iş parçacığındaki pencere (Windows'un ikincil çubuğu çoğunlukla öyle) zaten yoklanıyor
                if (grup.Key == anaGorevCubuguIsParcacigi) continue;
                var c = grup.First();
                string adlar = string.Join(", ", grup.Select(x => x.Tanim));
                bool yanit = Yerel.YanitVeriyor(c.Pencere, 5000);
                if (!yanit && !donmalar.ContainsKey(grup.Key))
                {
                    donmalar[grup.Key] = DateTime.Now;
                    Gunluk.Yaz(Dil.M("FREEZE STARTED: {0} did not respond in 5 seconds", adlar));
                }
                else if (yanit && donmalar.TryGetValue(grup.Key, out var basladi))
                {
                    donmalar.Remove(grup.Key);
                    Gunluk.Yaz(Dil.M("FREEZE ENDED: {0}, lasted about {1} s", adlar, (int)(DateTime.Now - basladi).TotalSeconds));
                }
            }
            // Kapanan pencerelerin donma kaydı kalmasın
            foreach (uint t in donmalar.Keys.Where(t => cubuklar.All(c => c.IsParcacigi != t)).ToList())
            {
                Gunluk.Yaz(Dil.M("A frozen extra taskbar closed (thread {0}); freeze record closed", t));
                donmalar.Remove(t);
            }
        }

        void Ara()
        {
            sonArama = DateTime.Now;
            var ekranlar = Screen.AllScreens;
            var yeni = new List<Cubuk>();

            // Windows'un diğer ekranlardaki görev çubukları
            IntPtr h = IntPtr.Zero;
            while ((h = Yerel.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                if (Yerel.IsWindowVisible(h))
                    yeni.Add(Olustur(h, "Windows", ekranlar));

            // DisplayFusion görev çubukları
            var pidler = new HashSet<uint>(AracSurecleri().Select(x => x.Pid));
            var adaylar = new List<IntPtr>();   // DisplayFusion'ın görünür pencereleri; bulunamazsa günlüğe yazılır
            if (pidler.Count > 0)
            {
                Yerel.EnumWindows((w, _) =>
                {
                    if (pidler.Contains(Yerel.PencereSureci(w)) && Yerel.IsWindowVisible(w))
                    {
                        adaylar.Add(w);
                        if (GorevCubuguBicimi(w, ekranlar)) yeni.Add(Olustur(w, "DisplayFusion", ekranlar));
                    }
                    return true;
                }, IntPtr.Zero);
            }

            var df = yeni.Where(c => c.Arac == "DisplayFusion").ToList();
            var win = yeni.Where(c => c.Arac == "Windows").ToList();
            DisplayFusionEkranlari = df.Select(c => c.KisaEkran).Distinct().OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList();
            Ozet = (df.Count > 0 ? "DisplayFusion: " + string.Join(", ", df.Select(c => c.Ekran))
                    : pidler.Count > 0 ? Dil.M("DisplayFusion is running but no taskbar was found")
                    : Dil.M("DisplayFusion is not running")) +
                   (win.Count > 0 ? Dil.M("; Windows secondary: ") + string.Join(", ", win.Select(c => c.Ekran)) : "");
            if (Ozet != sonGunlukOzeti)
            {
                sonGunlukOzeti = Ozet;
                Gunluk.Yaz(Dil.M("Extra taskbars: ") + Ozet);
                if (pidler.Count > 0 && df.Count == 0)
                {
                    // Neden bulunamadığı görülsün: konum ölçütüne uymayan pencereler
                    Gunluk.Yaz(Dil.M("    {0} visible DisplayFusion windows checked; displays: ", adaylar.Count) +
                               string.Join(", ", ekranlar.Select(e => $"{EkranAdi(e)} {Konum(e.Bounds)}")));
                    foreach (var w in adaylar.Take(15))
                        Gunluk.Yaz(Dil.M("    class {0}, position {1}", Yerel.PencereSinifi(w), PencereKonumu(w)));
                }
            }

            // Yalnızca değişiklikleri yaz: ilk bulunuş, kayboluş
            var eski = new HashSet<IntPtr>(cubuklar.Select(c => c.Pencere));
            var simdi = new HashSet<IntPtr>(yeni.Select(c => c.Pencere));
            foreach (var c in yeni.Where(c => !eski.Contains(c.Pencere)))
                Gunluk.Yaz(Dil.M("Watching extra taskbar: {0}, class {1}", c.Tanim, c.Sinif));
            foreach (var c in cubuklar.Where(c => !simdi.Contains(c.Pencere)))
                Gunluk.Yaz(Dil.M("Extra taskbar gone: {0}", c.Tanim));
            cubuklar = yeni;
        }

        static Cubuk Olustur(IntPtr h, string arac, Screen[] ekranlar)
        {
            Yerel.GetWindowRect(h, out var r);
            var ekran = ekranlar.FirstOrDefault(e => e.Bounds.IntersectsWith(Dikdortgen(r)));
            return new Cubuk
            {
                Pencere = h,
                IsParcacigi = Yerel.PencereIsParcacigi(h),
                Arac = arac,
                Sinif = Yerel.PencereSinifi(h),
                Ekran = EkranAdi(ekran),
                KisaEkran = KisaEkranAdi(ekran)
            };
        }

        static string Konum(Rectangle r) => $"({r.Left},{r.Top})-({r.Right},{r.Bottom})";

        static string PencereKonumu(IntPtr h) => Yerel.GetWindowRect(h, out var r) ? Konum(Dikdortgen(r)) : Dil.M("could not be read");

        /// <summary>Tanı dosyası için: ekranlar, Windows görev çubukları ve DisplayFusion'ın bütün görünür pencereleri.</summary>
        public static void TaniYaz(System.Text.StringBuilder sb)
        {
            var ekranlar = Screen.AllScreens;
            sb.AppendLine(Dil.M("Displays:"));
            foreach (var e in ekranlar) sb.AppendLine($"  {EkranAdi(e)} {Konum(e.Bounds)}");
            IntPtr ana = Yerel.GorevCubugu();
            sb.AppendLine(Dil.M("Windows main taskbar: {0}, display {1}, thread {2}", PencereKonumu(ana), EkranAdi(Screen.FromHandle(ana)), Yerel.PencereIsParcacigi(ana)));
            IntPtr h = IntPtr.Zero;
            while ((h = Yerel.FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero)
                sb.AppendLine(Dil.M("Windows secondary taskbar: {0}, visible {1}, thread {2}", PencereKonumu(h), Yerel.IsWindowVisible(h), Yerel.PencereIsParcacigi(h)));
            var surecler = AracSurecleri();
            if (surecler.Count == 0) sb.AppendLine(Dil.M("No process whose name starts with {0} (in this session).", string.Join(", ", Araclar)));
            foreach (var (ad, pid) in surecler)
            {
                sb.AppendLine(Dil.M("{0} process {1}, visible top-level windows:", ad, pid));
                Yerel.EnumWindows((w, _) =>
                {
                    if (Yerel.PencereSureci(w) == pid && Yerel.IsWindowVisible(w))
                        sb.AppendLine(Dil.M("  class {0,-40} position {1,-32} taskbar shape: {2}, thread {3}", Yerel.PencereSinifi(w), PencereKonumu(w), (GorevCubuguBicimi(w, ekranlar) ? Dil.M("yes") : Dil.M("no")), Yerel.PencereIsParcacigi(w)));
                    return true;
                }, IntPtr.Zero);
            }
        }

        static Rectangle Dikdortgen(Yerel.RECT r) => Rectangle.FromLTRB(r.Sol, r.Ust, r.Sag, r.Alt);

        /// <summary>
        /// Pencere bir ekranın bir kenarı boyunca uzanıyor ve ince mi. Otomatik gizlenen çubuk birkaç piksel
        /// görünür kalacak şekilde ekranın dışına kayar; bu yüzden kenara değmesi yeterli sayılır.
        /// </summary>
        static bool GorevCubuguBicimi(IntPtr h, Screen[] ekranlar)
        {
            if (!Yerel.GetWindowRect(h, out var r)) return false;
            var d = Dikdortgen(r);
            if (d.Width <= 0 || d.Height <= 0) return false;
            const int pay = 3;
            foreach (var e in ekranlar)
            {
                var b = e.Bounds;
                if (!b.IntersectsWith(d)) continue;
                bool yatay = Math.Abs(d.Left - b.Left) <= pay && Math.Abs(d.Right - b.Right) <= pay && d.Height <= b.Height / 4 &&
                             (d.Top <= b.Top + pay || d.Bottom >= b.Bottom - pay);
                bool dikey = Math.Abs(d.Top - b.Top) <= pay && Math.Abs(d.Bottom - b.Bottom) <= pay && d.Width <= b.Width / 4 &&
                             (d.Left <= b.Left + pay || d.Right >= b.Right - pay);
                if (yatay || dikey) return true;
            }
            return false;
        }
    }
}
