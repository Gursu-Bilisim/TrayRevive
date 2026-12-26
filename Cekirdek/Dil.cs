using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

namespace TrayRevive
{
    /// <summary>
    /// Arayüz ve günlük metinlerinin dili. Koddaki metinler İngilizcedir ve gettext'teki msgid'nin karşılığıdır;
    /// diğer diller Diller klasöründeki .po dosyalarından gelir (Diller/tr.po gibi). .po dosyaları programın içine
    /// gömülür; yeni bir dil için Diller klasörüne bir .po dosyası eklemek ve programı derlemek yeter. Çevirisi
    /// olmayan ya da boş bırakılmış metin İngilizce görünür. Dil yalnızca program açılırken seçilir.
    /// </summary>
    public static class Dil
    {
        const string KAYNAK_ONEKI = "Dil.";
        const string KAYNAK_EKI = ".po";

        static Dictionary<string, string> tablo = new Dictionary<string, string>();

        /// <summary>Kullanılan dilin kodu ("en", "tr" ...).</summary>
        public static string Kod { get; private set; } = "en";

        /// <summary>Program açılırken ayarlarda seçili olan dil; değişti mi diye bakmak için.</summary>
        public static string AcilistakiSecim { get; private set; } = "otomatik";

        /// <summary>Seçilebilen diller: "otomatik", İngilizce ve programa gömülü her .po dosyası, kendi dilindeki adıyla.</summary>
        public static List<(string Kod, string Ad)> Secenekler()
        {
            var l = new List<(string, string)> { ("otomatik", M("Follow Windows")), ("en", Ad("en")) };
            foreach (var k in Mevcutlar().OrderBy(k => k, StringComparer.Ordinal))
                if (k != "en") l.Add((k, Ad(k)));
            return l;
        }

        public static void Ayarla(string secim)
        {
            AcilistakiSecim = string.IsNullOrWhiteSpace(secim) ? "otomatik" : secim;
            var mevcut = Mevcutlar().ToList();
            string kod = AcilistakiSecim;
            if (kod == "otomatik")
            {
                var k = CultureInfo.CurrentUICulture;
                kod = mevcut.FirstOrDefault(m => string.Equals(m, k.Name, StringComparison.OrdinalIgnoreCase))
                      ?? mevcut.FirstOrDefault(m => string.Equals(m, k.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase))
                      ?? "en";
            }
            if (kod != "en" && !mevcut.Contains(kod)) kod = "en";
            Kod = kod;
            tablo = kod == "en" ? new Dictionary<string, string>() : Oku(kod);
        }

        /// <summary>Metnin seçili dildeki karşılığı; yoksa metnin kendisi.</summary>
        public static string M(string metin) =>
            metin != null && tablo.TryGetValue(metin, out var c) && c.Length > 0 ? c : metin;

        /// <summary>Biçim dizgesinin seçili dildeki karşılığına değerleri yerleştirir (string.Format).</summary>
        public static string M(string bicim, params object[] degerler)
        {
            string b = M(bicim);
            try { return string.Format(CultureInfo.CurrentCulture, b, degerler); }
            catch (FormatException) { return string.Format(CultureInfo.CurrentCulture, bicim, degerler); }   // bozuk çeviri
        }

        static string Ad(string kod)
        {
            try
            {
                string ad = new CultureInfo(kod).NativeName;
                return ad.Length > 0 ? char.ToUpper(ad[0], new CultureInfo(kod)) + ad.Substring(1) : kod;
            }
            catch (CultureNotFoundException) { return kod; }
        }

        static IEnumerable<string> Mevcutlar() =>
            Assembly.GetExecutingAssembly().GetManifestResourceNames()
                .Where(n => n.StartsWith(KAYNAK_ONEKI, StringComparison.Ordinal) && n.EndsWith(KAYNAK_EKI, StringComparison.Ordinal))
                .Select(n => n.Substring(KAYNAK_ONEKI.Length, n.Length - KAYNAK_ONEKI.Length - KAYNAK_EKI.Length));

        static Dictionary<string, string> Oku(string kod)
        {
            using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(KAYNAK_ONEKI + kod + KAYNAK_EKI);
            if (s == null) return new Dictionary<string, string>();
            using var r = new StreamReader(s, Encoding.UTF8);
            return PoCoz(r.ReadToEnd());
        }

        /// <summary>
        /// gettext .po dosyasını okur: msgctxt, msgid ve msgstr satırları, alt satıra devam eden dizgeler, yorumlar.
        /// "fuzzy" işaretli (gözden geçirilmemiş) çeviriler ve çoğul biçimler alınmaz.
        /// </summary>
        internal static Dictionary<string, string> PoCoz(string metin)
        {
            var t = new Dictionary<string, string>();
            string baglam = null, id = null, str = null, alan = null;
            bool bulanik = false, cogul = false;
            var sb = new StringBuilder();

            void AlaniBitir()
            {
                if (alan == "msgctxt") baglam = sb.ToString();
                else if (alan == "msgid") id = sb.ToString();
                else if (alan == "msgstr") str = sb.ToString();
                sb.Clear();
                alan = null;
            }
            void KaydiBitir()
            {
                AlaniBitir();
                if (!string.IsNullOrEmpty(id) && !string.IsNullOrEmpty(str) && !bulanik && !cogul)
                    t[baglam == null ? id : baglam + "\u0004" + id] = str;
                baglam = id = str = null;
                bulanik = cogul = false;
            }

            foreach (var hamSatir in metin.Split('\n'))
            {
                string satir = hamSatir.Trim();
                if (satir.Length == 0) { KaydiBitir(); continue; }
                if (satir.StartsWith("#"))
                {
                    if (alan != null || id != null) KaydiBitir();
                    if (satir.StartsWith("#,") && satir.Contains("fuzzy")) bulanik = true;
                    continue;
                }
                if (satir.StartsWith("\""))
                {
                    sb.Append(Coz(satir));
                    continue;
                }
                int bosluk = satir.IndexOf(' ');
                if (bosluk < 0) continue;
                string anahtar = satir.Substring(0, bosluk);
                string deger = satir.Substring(bosluk + 1).Trim();
                if (anahtar == "msgctxt" && (alan != null || id != null)) KaydiBitir();
                else if (anahtar == "msgid" && id != null) KaydiBitir();
                else AlaniBitir();
                if (anahtar == "msgid_plural" || anahtar.StartsWith("msgstr[")) { cogul = true; continue; }
                if (anahtar is "msgctxt" or "msgid" or "msgstr")
                {
                    alan = anahtar;
                    sb.Append(Coz(deger));
                }
            }
            KaydiBitir();
            return t;
        }

        static string Coz(string tirnakli)
        {
            if (tirnakli.Length < 2 || tirnakli[0] != '"' || tirnakli[^1] != '"') return "";
            var sb = new StringBuilder();
            for (int i = 1; i < tirnakli.Length - 1; i++)
            {
                char c = tirnakli[i];
                if (c == '\\' && i + 1 < tirnakli.Length - 1)
                {
                    char d = tirnakli[++i];
                    sb.Append(d switch { 'n' => '\n', 't' => '\t', 'r' => '\r', '"' => '"', '\\' => '\\', _ => d });
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
