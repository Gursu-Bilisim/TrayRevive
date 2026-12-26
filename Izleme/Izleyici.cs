using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using TrayRevive.Cekirdek;

namespace TrayRevive.Izleme
{
    /// <summary>Explorer yeniden başladıktan sonra yapılanların özeti.</summary>
    public sealed class YenidenBaslamaRaporu
    {
        public DateTime Zaman;
        public string Neden = "";
        public List<string> IlkEksikler = new List<string>();
        public List<string> IletiyleGelenler = new List<string>();
        public List<string> HalaEksikler = new List<string>();
        public List<string> Calismayanlar = new List<string>();
        public List<string> YetkiReddi = new List<string>();
    }

    /// <summary>
    /// Arka planda tepsiyi yoklar: görev çubuğunun donmasını, Explorer'ın yeniden başlamasını ve simge
    /// değişikliklerini günlüğe yazar. Explorer yeniden başlayınca sakinleşmesini bekler, eksik simgelere
    /// TaskbarCreated iletisini gönderir ve sonucu bildirir. Olaylar arayüz iş parçacığında tetiklenir.
    /// </summary>
    public sealed class Izleyici : IDisposable
    {
        readonly SynchronizationContext arayuz;
        readonly Func<Ayarlar> ayarlar;
        readonly SemaphoreSlim okumaKilidi = new SemaphoreSlim(1, 1);
        readonly SemaphoreSlim uyandir = new SemaphoreSlim(0, 1);
        readonly CancellationTokenSource iptal = new CancellationTokenSource();
        TaskbarDinleyici dinleyici;
        readonly EkGorevCubuklari ekCubuklar = new EkGorevCubuklari();
        string sonEkCubukHatasi;

        public ITepsiOkuyucu Okuyucu { get; private set; }
        /// <summary>Bulunan ek görev çubuklarının (DisplayFusion, Windows ikincil) özeti.</summary>
        public string EkGorevCubuguOzeti => ayarlar().EkGorevCubuklariniIzle ? ekCubuklar.Ozet : "izleme kapalı";
        /// <summary>DisplayFusion görev çubuğu bulunan ekranların kısa adları; izleme kapalıysa boş.</summary>
        public IReadOnlyList<string> DisplayFusionEkranlari =>
            ayarlar().EkGorevCubuklariniIzle ? ekCubuklar.DisplayFusionEkranlari : Array.Empty<string>();
        /// <summary>Karşılaştırmada kullanılan anlık görüntü; uygulama tarafından atanır.</summary>
        public AnlikGoruntu Goruntu { get; set; }

        HashSet<string> sonAnahtarlar;
        uint explorerPid;
        DateTime? donmaBaslangici;
        DateTime? yenidenBaslama;
        string yenidenBaslamaIsareti = "";
        int sonEksikSayisi;
        int ardisikEksikArtisi;

        public event Action<string> DurumDegisti;
        public event Action<List<KarsilastirmaSatiri>> Karsilastirildi;
        public event Action<YenidenBaslamaRaporu> YenidenBaslamaIslendi;
        public event Action<List<string>> YeniEksikler;

        public Izleyici(Func<Ayarlar> ayarlar)
        {
            arayuz = SynchronizationContext.Current ?? new SynchronizationContext();
            this.ayarlar = ayarlar;
        }

        void Arayuzde(Action a) => arayuz.Post(_ => a(), null);
        void Durum(string m) => Arayuzde(() => DurumDegisti?.Invoke(m));

        /// <summary>Arayüz iş parçacığından çağrılmalı (TaskbarCreated dinleyicisi orada oluşturulur).</summary>
        public void Baslat()
        {
            dinleyici = new TaskbarDinleyici(() => YenidenBaslamaAlgilandi("TaskbarCreated iletisi alındı"));
            Task.Run(() => Dongu(iptal.Token));
        }

        async Task Dongu(CancellationToken t)
        {
            Okuyucu = await Task.Run(OkuyucuSecici.Sec, t);
            Gunluk.Yaz($"İzleme başladı. Okuyucu: {Okuyucu.Ad}");
            explorerPid = Yerel.PencereSureci(Yerel.GorevCubugu());
            while (!t.IsCancellationRequested)
            {
                try { await Tur(t); }
                catch (OperationCanceledException) { break; }
                catch (Exception e) { Gunluk.Yaz("İzleme hatası: " + e.Message); }

                var a = ayarlar();
                bool donuk = donmaBaslangici != null || yenidenBaslama != null || (a.EkGorevCubuklariniIzle && ekCubuklar.DonukVar);
                int aralik = donuk ? a.DonmaYoklamaAraligiSn : a.YoklamaAraligiSn;
                try { await uyandir.WaitAsync(TimeSpan.FromSeconds(Math.Max(1, aralik)), t); }
                catch (OperationCanceledException) { break; }
            }
        }

        public void YenidenBaslamaAlgilandi(string isaret)
        {
            if (yenidenBaslama == null)
            {
                yenidenBaslama = DateTime.Now;
                yenidenBaslamaIsareti = isaret;
                ekCubuklar.YenidenAra();
                Gunluk.Yaz($"EXPLORER YENİDEN BAŞLADI ({isaret})");
                Durum("Explorer yeniden başladı; sakinleşmesi bekleniyor");
            }
            Uyandir();
        }

        public void Uyandir()
        {
            try { uyandir.Release(); } catch (SemaphoreFullException) { }
        }

        public async Task<List<TepsiSimgesi>> OkuAsync()
        {
            await okumaKilidi.WaitAsync();
            try { return await Task.Run(() => Okuyucu?.Oku(out _) ?? new List<TepsiSimgesi>()); }
            finally { okumaKilidi.Release(); }
        }

        public async Task<List<KarsilastirmaSatiri>> KarsilastirAsync()
        {
            var tepsi = await OkuAsync();
            return await Task.Run(() => Karsilastirici.Karsilastir(Goruntu, tepsi, ayarlar()));
        }

        async Task Tur(CancellationToken t)
        {
            if (Okuyucu == null) return;
            IntPtr gorevCubugu = Yerel.GorevCubugu();
            uint pid = Yerel.PencereSureci(gorevCubugu);

            // Diğer ekranlardaki görev çubukları; ana görev çubuğu donmuş olsa da denetlenir
            if (ayarlar().EkGorevCubuklariniIzle)
            {
                try { ekCubuklar.Denetle(Yerel.PencereIsParcacigi(gorevCubugu)); sonEkCubukHatasi = null; }
                catch (Exception e)
                {
                    // Aynı hata her turda günlüğü doldurmasın
                    if (e.Message != sonEkCubukHatasi) Gunluk.Yaz("Ek görev çubuğu denetimi hatası: " + e.Message);
                    sonEkCubukHatasi = e.Message;
                }
            }

            if (!Yerel.YanitVeriyor(gorevCubugu, 5000))
            {
                if (donmaBaslangici == null)
                {
                    donmaBaslangici = DateTime.Now;
                    Gunluk.Yaz(gorevCubugu == IntPtr.Zero ? "Görev çubuğu penceresi yok" : "DONMA BAŞLADI: görev çubuğu 5 saniyede yanıt vermedi");
                    Durum("Görev çubuğu yanıt vermiyor");
                }
                return;
            }
            if (donmaBaslangici != null)
            {
                int sure = (int)(DateTime.Now - donmaBaslangici.Value).TotalSeconds;
                Gunluk.Yaz($"DONMA BİTTİ: yaklaşık {sure} sn sürdü");
                donmaBaslangici = null;
            }
            if (pid != 0 && explorerPid != 0 && pid != explorerPid)
                YenidenBaslamaAlgilandi($"görev çubuğu süreci değişti: {explorerPid} -> {pid}");
            if (pid != 0) explorerPid = pid;

            if (yenidenBaslama != null)
            {
                await YenidenBaslamayiIsle(t);
                return;
            }

            await okumaKilidi.WaitAsync(t);
            List<TepsiSimgesi> liste;
            string uyari;
            try { liste = Okuyucu.Oku(out uyari); }
            finally { okumaKilidi.Release(); }

            if (liste.Count == 0)
            {
                Durum("Tepsi okunamadı: " + uyari);
                return;
            }

            var a = ayarlar();
            var anahtarlar = new HashSet<string>(liste.Where(s => !a.YokSayiliyorMu(s.SurecAdi)).Select(s => s.Anahtar));
            if (sonAnahtarlar != null)
            {
                var giden = sonAnahtarlar.Except(anahtarlar).ToList();
                var gelen = anahtarlar.Except(sonAnahtarlar).ToList();
                if (giden.Count > 0) Gunluk.Yaz("Simgesi kayboldu: " + string.Join(", ", giden));
                if (gelen.Count > 0) Gunluk.Yaz("Simgesi eklendi: " + string.Join(", ", gelen));
            }
            sonAnahtarlar = anahtarlar;

            var satirlar = Karsilastirici.Karsilastir(Goruntu, liste, a);
            Arayuzde(() => Karsilastirildi?.Invoke(satirlar));
            Durum($"{DateTime.Now:HH:mm:ss} itibarıyla tepside {liste.Count} simge");

            // Explorer yeniden başlamadan eksilen simgeler: iki yoklama üst üste artış görülürse bildir
            var eksikler = satirlar.Where(s => s.Durum == SimgeDurumu.Eksik).Select(s => s.SurecAdi).ToList();
            if (eksikler.Count > sonEksikSayisi) ardisikEksikArtisi++;
            else ardisikEksikArtisi = 0;
            if (ardisikEksikArtisi >= 2)
            {
                Gunluk.Yaz("Çalıştığı hâlde simgesi eksik: " + string.Join(", ", eksikler));
                Arayuzde(() => YeniEksikler?.Invoke(eksikler));
                sonEksikSayisi = eksikler.Count;
                ardisikEksikArtisi = 0;
            }
            else if (eksikler.Count < sonEksikSayisi) sonEksikSayisi = eksikler.Count;
        }

        async Task YenidenBaslamayiIsle(CancellationToken t)
        {
            var a = ayarlar();
            DateTime an = yenidenBaslama.Value;
            double gecen = (DateTime.Now - an).TotalSeconds;
            if (gecen < a.SakinlikBeklemesiSn) return;

            // Sakinlik: iki okuma arasında simge sayısı değişmiyorsa Explorer ve uygulamalar oturmuştur
            var l1 = await OkuAsync();
            await Task.Delay(5000, t);
            var l2 = await OkuAsync();
            if ((l1.Count != l2.Count || l2.Count == 0) && gecen < 120)
            {
                Durum($"Explorer yeniden başladı; simge sayısı henüz oturmadı ({l1.Count} -> {l2.Count})");
                return;
            }
            yenidenBaslama = null;
            sonAnahtarlar = null;

            var rapor = new YenidenBaslamaRaporu { Zaman = an };
            var neden = await Task.Run(() => KesintiNedeni.Bul(an), t);
            rapor.Neden = neden.Ozet;
            Gunluk.Yaz($"Yeniden başlama nedeni: {neden.Ozet}");
            foreach (string s in neden.Ayrintilar) Gunluk.Yaz("    " + s);

            var satirlar = Karsilastirici.Karsilastir(Goruntu, l2, a);
            var eksikler = satirlar.Where(s => s.Durum == SimgeDurumu.Eksik && s.Kayit != null).ToList();
            rapor.IlkEksikler = eksikler.Select(s => s.SurecAdi).ToList();
            rapor.Calismayanlar = satirlar.Where(s => s.Durum == SimgeDurumu.Calismiyor).Select(s => s.SurecAdi).ToList();
            Gunluk.Yaz($"Explorer sakinleşti: tepside {l2.Count} simge; çalıştığı hâlde eksik {eksikler.Count}, " +
                       $"çalışmayan {rapor.Calismayanlar.Count}");
            if (rapor.Calismayanlar.Count > 0) Gunluk.Yaz("    Çalışmayanlar: " + string.Join(", ", rapor.Calismayanlar));

            if (eksikler.Count > 0 && a.OtomatikIleti)
            {
                foreach (var e in eksikler)
                {
                    var r = await Task.Run(() => Surecler.IletiGonder(e.Kayit), t);
                    Gunluk.Yaz($"    TaskbarCreated -> {e.SurecAdi}: {r.Pencere} pencere, {r.Gonderilen} gönderildi" +
                               (r.Reddedilen > 0 ? $", {r.Reddedilen} yetki nedeniyle reddedildi" : ""));
                    if (r.Gonderilen == 0 && r.Reddedilen > 0) rapor.YetkiReddi.Add(e.SurecAdi);
                }
                await Task.Delay(10000, t);
                var l3 = await OkuAsync();
                satirlar = Karsilastirici.Karsilastir(Goruntu, l3, a);
                var hala = new HashSet<string>(satirlar.Where(s => s.Durum == SimgeDurumu.Eksik).Select(s => s.SurecAdi),
                                               StringComparer.OrdinalIgnoreCase);
                rapor.IletiyleGelenler = rapor.IlkEksikler.Where(x => !hala.Contains(x)).ToList();
                rapor.HalaEksikler = rapor.IlkEksikler.Where(x => hala.Contains(x)).ToList();
                Gunluk.Yaz($"İleti sonrası: geri gelen {rapor.IletiyleGelenler.Count}" +
                           (rapor.IletiyleGelenler.Count > 0 ? " (" + string.Join(", ", rapor.IletiyleGelenler) + ")" : "") +
                           $", hâlâ eksik {rapor.HalaEksikler.Count}" +
                           (rapor.HalaEksikler.Count > 0 ? " (" + string.Join(", ", rapor.HalaEksikler) + ")" : ""));
            }
            else
            {
                rapor.HalaEksikler = rapor.IlkEksikler.ToList();
            }

            sonEksikSayisi = rapor.HalaEksikler.Count;
            Arayuzde(() =>
            {
                Karsilastirildi?.Invoke(satirlar);
                YenidenBaslamaIslendi?.Invoke(rapor);
            });
            Durum($"Explorer {an:HH:mm:ss}'de yeniden başladı: {rapor.Neden}");
        }

        public void Dispose()
        {
            iptal.Cancel();
            dinleyici?.DestroyHandle();
        }

        /// <summary>
        /// TaskbarCreated yalnızca üst düzey pencerelere yayınlanır; bu yüzden gizli, üst düzey bir pencere.
        /// </summary>
        sealed class TaskbarDinleyici : NativeWindow
        {
            readonly Action geldi;
            public TaskbarDinleyici(Action geldi)
            {
                this.geldi = geldi;
                CreateHandle(new CreateParams { Caption = "TrayRevive.Dinleyici" });
            }

            protected override void WndProc(ref Message m)
            {
                if ((uint)m.Msg == Surecler.TaskbarCreated) geldi();
                base.WndProc(ref m);
            }
        }
    }
}
