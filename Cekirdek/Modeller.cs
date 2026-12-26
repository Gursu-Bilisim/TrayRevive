using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace TrayRevive.Cekirdek
{
    /// <summary>Tepsiden o an okunan bir simge.</summary>
    public sealed class TepsiSimgesi
    {
        public IntPtr Pencere;
        public uint Kimlik;
        public int Pid;
        public string SurecAdi = "?";
        public string Ipucu = "";
        public string Alan = "";
        public bool Gizli;
        public string Anahtar => SurecAdi + "#" + Kimlik;
    }

    /// <summary>Bir uygulamanın nasıl yeniden başlatılacağı.</summary>
    public enum BaslatmaTuru
    {
        /// <summary>Exe yolu ve komut satırıyla.</summary>
        Dogrudan,
        /// <summary>MSIX paketinin uygulama girdisi: shell:AppsFolder\PFN!Id.</summary>
        PaketUygulamasi,
        /// <summary>MSIX paketindeki startupTask/fullTrustProcess bileşeni: paket kimliğiyle çalıştırılır.</summary>
        PaketBileseni
    }

    /// <summary>Anlık görüntüdeki bir simge kaydı.</summary>
    public sealed class KayitliSimge
    {
        public string SurecAdi { get; set; }
        public uint Kimlik { get; set; }
        public string Ipucu { get; set; }
        public string Yol { get; set; }
        public string KomutSatiri { get; set; }
        public BaslatmaTuru Tur { get; set; }
        public string PaketAileAdi { get; set; }
        public string PaketUygulamaKimligi { get; set; }
        public string PaketBilesenTuru { get; set; }
        /// <summary>Görüntü alındığı andaki pencere; süreç yeniden başlamadıysa hâlâ geçerlidir.</summary>
        public long Pencere { get; set; }
        public int Pid { get; set; }
        public DateTime SurecBaslangici { get; set; }

        [JsonIgnore] public string Anahtar => SurecAdi + "#" + Kimlik;
    }

    public sealed class AnlikGoruntu
    {
        public DateTime Zaman { get; set; }
        public string Okuyucu { get; set; }
        public List<KayitliSimge> Simgeler { get; set; } = new List<KayitliSimge>();
    }

    /// <summary>Bir pencerenin saklanan yeri: konum ekran pikseli, boyut 100% ölçekteki piksel.</summary>
    public sealed class PencereYeri
    {
        public int X { get; set; }
        public int Y { get; set; }
        public int Genislik { get; set; }
        public int Yukseklik { get; set; }
        public bool Buyuk { get; set; }

        public bool Esit(PencereYeri o) =>
            o != null && X == o.X && Y == o.Y && Genislik == o.Genislik && Yukseklik == o.Yukseklik && Buyuk == o.Buyuk;
    }

    public sealed class Ayarlar
    {
        /// <summary>Pencerelerin son boyutu ve konumu; anahtar pencerenin adı (AnaPencere, Ayarlar, AnlikGoruntu).</summary>
        public Dictionary<string, PencereYeri> Pencereler { get; set; } = new Dictionary<string, PencereYeri>();

        /// <summary>Ana penceredeki listenin sütun genişlikleri, 100% ölçekteki piksel olarak; anahtar sütunun adı.</summary>
        public Dictionary<string, int> SutunGenislikleri { get; set; } = new Dictionary<string, int>();

        /// <summary>Kapatılıp açılmaması gereken uygulamalar (süreç adı, .exe olmadan).</summary>
        public List<string> Korumalilar { get; set; } = new List<string>();

        /// <summary>Başlatılırken ve yeniden başlatılırken yönetici yetkisi (UAC onayı) kullanılan uygulamalar.</summary>
        public List<string> YoneticiIleBaslatilanlar { get; set; } = new List<string>();

        /// <summary>Hiç izlenmeyen uygulamalar.</summary>
        public List<string> YokSayilanlar { get; set; } = new List<string>
        {
            "explorer", "Taskmgr", "SecurityHealthSystray", "MicrosoftSecurityApp", "MusNotifyIcon", "TrayRevive"
        };

        public int YoklamaAraligiSn { get; set; } = 30;
        public int DonmaYoklamaAraligiSn { get; set; } = 5;
        /// <summary>Explorer yeniden başladıktan sonra karşılaştırmadan önce beklenecek en az süre.</summary>
        public int SakinlikBeklemesiSn { get; set; } = 20;
        /// <summary>İlk çalıştırmada, anlık görüntü yoksa, açılıştaki uygulamalar başlasın diye beklenecek süre.</summary>
        public int IlkGoruntuBeklemesiSn { get; set; } = 180;
        /// <summary>Explorer yeniden başlayınca eksik simgelere TaskbarCreated iletisini sormadan gönder.</summary>
        public bool OtomatikIleti { get; set; } = true;
        /// <summary>
        /// Programın teması: "otomatik" (pencereler Windows'un uygulama temasını, tepsi menüsü görev çubuğu temasını
        /// izler), "acik" ya da "koyu". Pencerelere program yeniden başlayınca uygulanır.
        /// </summary>
        public string Tema { get; set; } = "otomatik";

        /// <summary>Arayüz dili: "otomatik" (Windows'un dili), "en" ya da Diller klasöründeki bir .po dosyasının kodu.</summary>
        public string Dil { get; set; } = "otomatik";
        /// <summary>Görev çubuğu açık temadayken tepsi simgesinin renk takımı (Simge\Renkler içindeki dosya adı).</summary>
        public string TepsiSimgesiAcikTema { get; set; } = "camgobegi";
        /// <summary>Görev çubuğu koyu temadayken tepsi simgesinin renk takımı.</summary>
        public string TepsiSimgesiKoyuTema { get; set; } = "camgobegi";
        /// <summary>DisplayFusion'ın ve Windows'un diğer ekranlardaki görev çubuklarının donmasını da izle.</summary>
        public bool EkGorevCubuklariniIzle { get; set; } = true;
        /// <summary>Kibar kapatma (WM_CLOSE) sonrası zorla sonlandırmadan önce beklenecek süre.</summary>
        public int KapanmaBeklemesiSn { get; set; } = 10;

        /// <summary>Çalışmayanlar sırayla başlatılırken sıradakine geçmek için toplam işlemci kullanımının inmesi gereken düzey (yüzde).</summary>
        public int SiraliBaslatmaCpuEsigi { get; set; } = 50;
        /// <summary>Sıralı başlatmada iki uygulama arasında en az bekleme.</summary>
        public int SiraliBaslatmaEnAzSn { get; set; } = 5;
        /// <summary>İşlemci eşiğin altına inmese de en çok bu kadar beklenir, sonra sıradaki başlatılır.</summary>
        public int SiraliBaslatmaEnCokSn { get; set; } = 60;

        static bool Icerir(List<string> l, string ad) =>
            l.Any(x => string.Equals(x, ad, StringComparison.OrdinalIgnoreCase));

        public bool KorumaliMi(string ad) => Icerir(Korumalilar, ad);
        public bool YokSayiliyorMu(string ad) => Icerir(YokSayilanlar, ad);
        public bool YoneticiIleMi(string ad) => Icerir(YoneticiIleBaslatilanlar ??= new List<string>(), ad);

        public static void Ayarla(List<string> l, string ad, bool var)
        {
            l.RemoveAll(x => string.Equals(x, ad, StringComparison.OrdinalIgnoreCase));
            if (var) l.Add(ad);
            l.Sort(StringComparer.OrdinalIgnoreCase);
        }
    }

    public enum SimgeDurumu
    {
        Tepside,
        /// <summary>Süreç çalışıyor ama simgesi yok.</summary>
        Eksik,
        /// <summary>Anlık görüntüde var, süreci çalışmıyor.</summary>
        Calismiyor,
        /// <summary>Tepside var ama anlık görüntüde yok.</summary>
        Yeni
    }

    /// <summary>Anlık görüntü ile o anki durumun karşılaştırmasından bir satır.</summary>
    public sealed class KarsilastirmaSatiri
    {
        public string SurecAdi;
        public uint Kimlik;
        public string Ipucu;
        public string Yol;
        public string KomutSatiri;
        public SimgeDurumu Durum;
        public KayitliSimge Kayit;          // anlık görüntüdeki karşılığı (Yeni ise null)
        /// <summary>Simgenin tepside okunduğu alan: "görünür", "taşma" (gizli simgeler) ya da "tepsi" (Windows 11); tepside değilse boş.</summary>
        public string Alan = "";
        public List<int> CalisanPidler = new List<int>();
        public string Anahtar => SurecAdi + "#" + Kimlik;
    }
}
