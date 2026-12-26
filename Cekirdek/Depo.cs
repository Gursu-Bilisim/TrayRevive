using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrayRevive.Cekirdek
{
    /// <summary>
    /// Kalıcı veriler %LOCALAPPDATA%\TrayRevive altında tutulur (0.5.0'dan önce TepsiKoruyucu; bkz. Gecis). Exe'nin yanında tutulmaz, çünkü
    /// program açılışta, harici sürücüler henüz hazır değilken başlayabilir.
    /// </summary>
    public static class Depo
    {
        public static readonly string Klasor =
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TrayRevive");

        static string GoruntuYolu => Path.Combine(Klasor, "anlik_goruntu.json");
        static string AyarYolu => Path.Combine(Klasor, "ayarlar.json");

        static readonly JsonSerializerOptions Secenekler = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // Türkçe karakterler okunur kalsın
            Converters = { new JsonStringEnumConverter() }
        };

        static T Oku<T>(string yol) where T : class
        {
            try { return File.Exists(yol) ? JsonSerializer.Deserialize<T>(File.ReadAllText(yol, Encoding.UTF8), Secenekler) : null; }
            catch (Exception e) { Gunluk.Yaz(Dil.M("Could not read {0}: {1}", Path.GetFileName(yol), e.Message)); return null; }
        }

        static void Yaz<T>(string yol, T veri)
        {
            Directory.CreateDirectory(Klasor);
            string gecici = yol + ".tmp";
            File.WriteAllText(gecici, JsonSerializer.Serialize(veri, Secenekler), Encoding.UTF8);
            File.Move(gecici, yol, true);
        }

        public static AnlikGoruntu GoruntuyuOku() => Oku<AnlikGoruntu>(GoruntuYolu);
        public static void GoruntuyuYaz(AnlikGoruntu g) => Yaz(GoruntuYolu, g);
        public static Ayarlar AyarlariOku() => Oku<Ayarlar>(AyarYolu) ?? new Ayarlar();
        public static void AyarlariYaz(Ayarlar a) => Yaz(AyarYolu, a);
    }

    public static class Gunluk
    {
        static readonly object Kilit = new object();
        public static string Yol => Path.Combine(Depo.Klasor, "gunluk.txt");
        const long EN_BUYUK = 5L * 1024 * 1024;

        public static event Action<string> Yazildi;

        public static void Yaz(string satir)
        {
            string tam = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {satir}";
            lock (Kilit)
            {
                try
                {
                    Directory.CreateDirectory(Depo.Klasor);
                    var fi = new FileInfo(Yol);
                    if (fi.Exists && fi.Length > EN_BUYUK) File.Move(Yol, Path.Combine(Depo.Klasor, "gunluk.1.txt"), true);
                    File.AppendAllText(Yol, tam + Environment.NewLine, Encoding.UTF8);
                }
                catch { /* günlük yazılamazsa programı durdurmasın */ }
            }
            Yazildi?.Invoke(tam);
        }
    }

    public static class Karsilastirici
    {
        /// <summary>
        /// Anlık görüntüyü tepsinin o anki hâliyle karşılaştırır. Yok sayılan uygulamalar dışarıda bırakılır.
        /// </summary>
        public static List<KarsilastirmaSatiri> Karsilastir(AnlikGoruntu g, List<TepsiSimgesi> tepsi, Ayarlar a)
        {
            var satirlar = new List<KarsilastirmaSatiri>();
            var mevcut = new HashSet<string>(tepsi.Select(t => t.Anahtar), StringComparer.OrdinalIgnoreCase);
            var mevcutSurecler = new HashSet<string>(tepsi.Select(t => t.SurecAdi), StringComparer.OrdinalIgnoreCase);
            // Simgenin okunduğu alan (görünür alan ya da gizli simgeler) satıra taşınır
            var anahtarAlani = tepsi.GroupBy(t => t.Anahtar, StringComparer.OrdinalIgnoreCase)
                                    .ToDictionary(x => x.Key, x => x.First().Alan, StringComparer.OrdinalIgnoreCase);
            var surecAlani = tepsi.GroupBy(t => t.SurecAdi, StringComparer.OrdinalIgnoreCase)
                                  .ToDictionary(x => x.Key, x => x.First().Alan, StringComparer.OrdinalIgnoreCase);
            var kayitliAnahtarlar = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var k in g?.Simgeler ?? new List<KayitliSimge>())
            {
                if (a.YokSayiliyorMu(k.SurecAdi)) continue;
                kayitliAnahtarlar.Add(k.Anahtar);
                var s = new KarsilastirmaSatiri
                {
                    SurecAdi = k.SurecAdi, Kimlik = k.Kimlik, Ipucu = k.Ipucu, Yol = k.Yol,
                    KomutSatiri = k.KomutSatiri, Kayit = k
                };
                if (mevcut.Contains(k.Anahtar)) { s.Durum = SimgeDurumu.Tepside; s.Alan = anahtarAlani[k.Anahtar]; }
                else
                {
                    s.CalisanPidler = Surecler.YoldakiSurecler(k.Yol);
                    // Uygulama yeniden başlayınca kimlik değişmiş olabilir; aynı süreçten bir simge varsa yerinde say
                    if (mevcutSurecler.Contains(k.SurecAdi)) { s.Durum = SimgeDurumu.Tepside; s.Alan = surecAlani[k.SurecAdi]; }
                    else s.Durum = s.CalisanPidler.Count > 0 ? SimgeDurumu.Eksik : SimgeDurumu.Calismiyor;
                }
                satirlar.Add(s);
            }

            foreach (var t in tepsi)
            {
                if (kayitliAnahtarlar.Contains(t.Anahtar) || a.YokSayiliyorMu(t.SurecAdi)) continue;
                if (satirlar.Any(x => string.Equals(x.SurecAdi, t.SurecAdi, StringComparison.OrdinalIgnoreCase))) continue;
                satirlar.Add(new KarsilastirmaSatiri
                {
                    SurecAdi = t.SurecAdi, Kimlik = t.Kimlik, Ipucu = t.Ipucu,
                    Yol = t.Pid != 0 ? Yerel.SurecYolu(t.Pid) : null,
                    Durum = SimgeDurumu.Yeni,
                    Alan = t.Alan,
                    CalisanPidler = t.Pid != 0 ? new List<int> { t.Pid } : new List<int>()
                });
            }
            int Sira(SimgeDurumu d) => d switch
            {
                SimgeDurumu.Eksik => 0, SimgeDurumu.Calismiyor => 1, SimgeDurumu.Yeni => 2, _ => 3
            };
            return satirlar.OrderBy(s => Sira(s.Durum)).ThenBy(s => s.SurecAdi, StringComparer.OrdinalIgnoreCase).ToList();
        }
    }
}
