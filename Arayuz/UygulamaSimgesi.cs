using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Programın kendi simgesi: kalkan içinde dönen ok. Simge dosyaları exe'ye gömülüdür ve içlerinde ayrı ayrı
    /// çizilmiş boyutlar vardır (Simge\simge_uret.py). Pencereler TrayRevive.ico'yu (16-256 piksel) kullanır.
    /// Tepsi simgesi görev çubuğu temasına göre ayarlarda seçilen renk takımından (Simge\Renkler\*.ico, 16-48
    /// piksel), ekran ölçeğine uyan hazır boyutta yüklenir; exe'nin 32 piksellik simgesini küçültmek bulanık olurdu.
    /// </summary>
    internal static class UygulamaSimgesi
    {
        const string ANA_KAYNAK = "TrayRevive.ico";

        /// <summary>Renk takımlarının kodu ve görünen adı; kodlar Simge\Renkler içindeki dosya adlarıyla aynı.</summary>
        public static readonly (string Kod, string Ad)[] Takimlar =
        {
            ("camgobegi", Dil.M("Cyan")),
            ("mavi", Dil.M("Blue")),
            ("kehribar", Dil.M("Amber")),
            ("koyugri", Dil.M("Dark gray (for a light taskbar)")),
            ("acikgri", Dil.M("Light gray (for a dark taskbar)"))
        };

        static readonly Dictionary<string, byte[]> veriler = new Dictionary<string, byte[]>();

        static byte[] Veri(string kaynak)
        {
            if (veriler.TryGetValue(kaynak, out var v)) return v;
            using var s = typeof(UygulamaSimgesi).Assembly.GetManifestResourceStream(kaynak);
            if (s == null) return veriler[kaynak] = null;
            using var m = new MemoryStream();
            s.CopyTo(m);
            return veriler[kaynak] = m.ToArray();
        }

        /// <summary>Bütün boyutları içeren simge; pencereler başlık çubuğu ve Alt+Tab için uygun boyutu kendisi seçer.</summary>
        public static Icon Pencere() => Al(ANA_KAYNAK, null);

        /// <summary>
        /// Tepsi için: o anki görev çubuğu temasına göre seçilen renk takımı, sistemin küçük simge boyutunda
        /// (100% ölçekte 16, 125%'te 20, 150%'de 24 piksel).
        /// </summary>
        public static Icon Tepsi(string acikTemaTakimi, string koyuTemaTakimi) =>
            Takim(Tema.GorevCubuguAcik ? acikTemaTakimi : koyuTemaTakimi, SystemInformation.SmallIconSize);

        /// <summary>Renk takımının simgesi; takım bulunamazsa ana simge.</summary>
        public static Icon Takim(string kod, Size boyut)
        {
            string kaynak = $"Renk.{kod}.ico";
            return Veri(kaynak) != null ? Al(kaynak, boyut) : Al(ANA_KAYNAK, boyut);
        }

        static Icon Al(string kaynak, Size? boyut)
        {
            var v = Veri(kaynak);
            if (v == null) return Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application;
            using var m = new MemoryStream(v);
            return boyut.HasValue ? new Icon(m, boyut.Value) : new Icon(m);
        }
    }
}
