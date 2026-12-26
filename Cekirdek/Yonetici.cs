using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace TrayRevive.Cekirdek
{
    /// <summary>
    /// Yönetici yetkisi gereken işler. Program normal yetkide çalışır; böyle bir iş gerektiğinde kendi exe'sini
    /// UAC onayıyla yönetici yetkisinde, /yonetici parametresiyle bir kez daha açar. Bu yardımcı kopya tek
    /// işi yapar, sonucu çıkış koduyla bildirir ve kapanır. Normal yetkili program şunları yapamaz:
    /// yönetici yetkisi isteyen bir exe'yi başlatmak (hata 740), yükseltilmiş bir sürecin pencerelerine ileti
    /// göndermek (UIPI) ve onu sonlandırmak (erişim reddedilir).
    /// </summary>
    public static class Yonetici
    {
        public const string ANAHTAR = "/yonetici";

        public enum Islem { Baslat, YenidenBaslat, Ileti }

        /// <summary>Yardımcıya giden iş. Komut satırı kısa kalsın diye kaydın yalnızca gereken alanları.</summary>
        public sealed class Is
        {
            public Islem Islem { get; set; }
            public string SurecAdi { get; set; }
            public string Yol { get; set; }
            public string KomutSatiri { get; set; }
            public long Pencere { get; set; }
            public int KapanmaBeklemesiSn { get; set; } = 10;

            public static Is Olustur(Islem islem, KayitliSimge k, int kapanmaBeklemesiSn) => new Is
            {
                Islem = islem, SurecAdi = k.SurecAdi, Yol = k.Yol, KomutSatiri = k.KomutSatiri,
                Pencere = k.Pencere, KapanmaBeklemesiSn = kapanmaBeklemesiSn
            };

            public KayitliSimge Kayit() => new KayitliSimge
            {
                SurecAdi = SurecAdi, Yol = Yol, KomutSatiri = KomutSatiri, Pencere = Pencere, Tur = BaslatmaTuru.Dogrudan
            };
        }

        /// <summary>Yardımcı yalnızca diskte duran exe'leri açar; Mağaza uygulamaları paket kimliğiyle açılır, yükseltilmez.</summary>
        public static bool Uygun(KayitliSimge k) => k != null && k.Tur == BaslatmaTuru.Dogrudan && !string.IsNullOrEmpty(k.Yol);

        // Yardımcı kopyanın çıkış kodları
        const int TAMAM = 0, KAPATILAMADI = 1, BASLATILAMADI = 2, GECERSIZ = 3, ILETI_ULASMADI = 4, YETKI_YOK = 5;

        static readonly JsonSerializerOptions Secenekler = new JsonSerializerOptions
        {
            DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
        };

        /// <summary>
        /// İşi yönetici yetkisiyle yapar. Program zaten yönetici yetkisiyle çalışıyorsa doğrudan yapar,
        /// değilse yardımcı kopyayı açıp bitmesini bekler. Başarıda null, değilse açıklama döndürür.
        /// Arayüz iş parçacığında çağrılmamalı (bekler).
        /// </summary>
        public static string Yap(Is i)
        {
            if (Environment.IsPrivilegedProcess)
                return Aciklama(Yurut(i));

            // İş komut satırıyla geçer, dosyayla değil: yardımcı yönetici yetkisiyle çalıştığı için
            // okuduğu bilgiyi başka bir normal yetkili sürecin araya girip değiştirmesine yer kalmasın
            string veri = Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(i, Secenekler)));
            if (veri.Length > 30000) return Dil.M("command line too long to pass to the helper");
            var psi = new ProcessStartInfo(Environment.ProcessPath, ANAHTAR + " " + veri)
            {
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = AppContext.BaseDirectory
            };
            try
            {
                using var p = Process.Start(psi);
                if (p == null) return Dil.M("could not open the administrator helper");
                p.WaitForExit();
                return Aciklama(p.ExitCode);
            }
            catch (Win32Exception e) when (e.NativeErrorCode == 1223)   // ERROR_CANCELLED
            {
                return Dil.M("administrator approval was not given");
            }
            catch (Exception e) { return Dil.M("could not open the administrator helper: ") + e.Message; }
        }

        static string Aciklama(int kod) => kod switch
        {
            TAMAM => null,
            KAPATILAMADI => Dil.M("could not be closed even with administrator rights, not started"),
            BASLATILAMADI => Dil.M("could not be started with administrator rights (details in the log)"),
            ILETI_ULASMADI => Dil.M("the message reached no window"),
            YETKI_YOK => Dil.M("the helper did not get administrator rights"),
            GECERSIZ => Dil.M("an invalid job was sent to the helper"),
            _ => Dil.M("the administrator helper ended with an unexpected code: ") + kod
        };

        /// <summary>Program.Main'den, /yonetici parametresiyle açılan kopyada çağrılır.</summary>
        public static int YardimciOlarakCalis(string[] args)
        {
            try
            {
                if (!Environment.IsPrivilegedProcess)
                {
                    Gunluk.Yaz(Dil.M("Administrator helper: no administrator rights, nothing done"));
                    return YETKI_YOK;
                }
                if (args.Length < 2) return GECERSIZ;
                var i = JsonSerializer.Deserialize<Is>(Encoding.UTF8.GetString(Convert.FromBase64String(args[1])), Secenekler);
                return Yurut(i);
            }
            catch (Exception e)
            {
                Gunluk.Yaz(Dil.M("Administrator helper: ") + e.Message);
                return GECERSIZ;
            }
        }

        static int Yurut(Is i)
        {
            if (i == null || string.IsNullOrEmpty(i.Yol) || !Path.IsPathFullyQualified(i.Yol) || !File.Exists(i.Yol))
            {
                Gunluk.Yaz(Dil.M("Administrator helper: invalid job ({0}, {1})", i?.SurecAdi ?? Dil.M("no job"), i?.Yol));
                return GECERSIZ;
            }
            var k = i.Kayit();

            switch (i.Islem)
            {
                case Islem.Ileti:
                {
                    var r = Surecler.IletiGonder(k);
                    Gunluk.Yaz(Dil.M("Administrator helper: TaskbarCreated -> {0}: {1} windows, {2} sent", k.SurecAdi, r.Pencere, r.Gonderilen));
                    return r.Gonderilen > 0 ? TAMAM : ILETI_ULASMADI;
                }

                case Islem.YenidenBaslat:
                {
                    var kalan = Surecler.Kapat(Surecler.YoldakiSurecler(k.Yol), Math.Max(1, i.KapanmaBeklemesiSn));
                    if (kalan.Count > 0)
                    {
                        Gunluk.Yaz(Dil.M("Administrator helper: could not close, not started: {0} ({1})", k.SurecAdi, string.Join(", ", kalan)));
                        return KAPATILAMADI;
                    }
                    goto case Islem.Baslat;
                }

                case Islem.Baslat:
                {
                    string hata = Surecler.Baslat(k);
                    Gunluk.Yaz(hata == null
                        ? Dil.M("Administrator helper: started: {0}", k.SurecAdi)
                        : Dil.M("Administrator helper: could not start: {0} - {1}", k.SurecAdi, hata));
                    return hata == null ? TAMAM : BASLATILAMADI;
                }
            }
            return GECERSIZ;
        }
    }
}
