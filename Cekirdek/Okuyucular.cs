using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace TrayRevive.Cekirdek
{
    public interface ITepsiOkuyucu
    {
        string Ad { get; }
        /// <summary>Tepsideki simgeleri okur. Tepsi yanıt vermiyorsa ya da bulunamazsa boş liste ve uyarı döner.</summary>
        List<TepsiSimgesi> Oku(out string uyari);
    }

    public static class OkuyucuSecici
    {
        /// <summary>
        /// Windows 10 ve eski görev çubuğu için araç çubuğu okuyucusu; Windows 11 22H2 ve sonrasının XAML
        /// tepsisi için kayıt defteri ve Shell_NotifyIconGetRect üzerine kurulu okuyucu.
        /// </summary>
        public static ITepsiOkuyucu Sec()
        {
            int surum = Environment.OSVersion.Version.Build;
            var w10 = new AracCubuguOkuyucu();
            if (surum < 22000) return w10;
            // Windows 11'de eski görev çubuğu geri getirilmişse (ExplorerPatcher vb.) araç çubuğu hâlâ okunabilir
            if (w10.Oku(out _).Count > 0) return w10;
            return new KayitDefteriOkuyucu();
        }
    }

    /// <summary>
    /// Windows 10: Shell_TrayWnd\TrayNotifyWnd\SysPager\ToolbarWindow32 (görünür alan) ve
    /// NotifyIconOverflowWindow\ToolbarWindow32 (taşma alanı) araç çubuklarını Explorer'ın belleğinden okur.
    /// </summary>
    public sealed class AracCubuguOkuyucu : ITepsiOkuyucu
    {
        public string Ad => Dil.M("Windows 10 toolbar");

        const uint TB_GETBUTTON = 0x0417, TB_BUTTONCOUNT = 0x0418, TB_GETBUTTONTEXTW = 0x044B;
        const uint ZAMAN_ASIMI_MS = 2000;
        const int TAMPON = 4096, METIN_OFSET = 1024;

        static IntPtr Alt(IntPtr ebeveyn, string sinif) =>
            ebeveyn == IntPtr.Zero ? IntPtr.Zero : Yerel.FindWindowEx(ebeveyn, IntPtr.Zero, sinif, null);

        static bool Gonder(IntPtr hwnd, uint mesaj, IntPtr w, IntPtr l, out long sonuc)
        {
            IntPtr ok = Yerel.SendMessageTimeout(hwnd, mesaj, w, l, Yerel.SMTO_ABORTIFHUNG, ZAMAN_ASIMI_MS, out IntPtr r);
            sonuc = r.ToInt64();
            return ok != IntPtr.Zero;
        }

        static byte[] Bellek(IntPtr surec, IntPtr adres, int boyut)
        {
            var b = new byte[boyut];
            return Yerel.ReadProcessMemory(surec, adres, b, (UIntPtr)boyut, out _) ? b : null;
        }

        public List<TepsiSimgesi> Oku(out string uyari)
        {
            var sb = new StringBuilder();
            var liste = new List<TepsiSimgesi>();
            IntPtr pager = Alt(Alt(Yerel.GorevCubugu(), "TrayNotifyWnd"), "SysPager");
            IntPtr gorunur = Alt(pager, "ToolbarWindow32");
            IntPtr tasma = Alt(Yerel.FindWindow("NotifyIconOverflowWindow", null), "ToolbarWindow32");
            if (gorunur == IntPtr.Zero) sb.Append(Dil.M("visible area not found; "));
            if (tasma == IntPtr.Zero) sb.Append(Dil.M("overflow area not found; "));
            AracCubugu(gorunur, "görünür", liste, sb);
            AracCubugu(tasma, "taşma", liste, sb);
            uyari = sb.ToString();
            return liste;
        }

        static void AracCubugu(IntPtr tb, string alan, List<TepsiSimgesi> liste, StringBuilder uyari)
        {
            if (tb == IntPtr.Zero) return;
            uint pid = Yerel.PencereSureci(tb);
            IntPtr hs = Yerel.OpenProcess(Yerel.PROCESS_VM_OPERATION | Yerel.PROCESS_VM_READ, false, pid);
            if (hs == IntPtr.Zero) { uyari.Append(alan + Dil.M(": could not open Explorer; ")); return; }
            IntPtr uzak = Yerel.VirtualAllocEx(hs, IntPtr.Zero, (UIntPtr)TAMPON, 0x3000, 0x04);
            if (uzak == IntPtr.Zero) { uyari.Append(alan + Dil.M(": could not allocate memory; ")); Yerel.CloseHandle(hs); return; }
            try
            {
                if (!Gonder(tb, TB_BUTTONCOUNT, IntPtr.Zero, IntPtr.Zero, out long adet)) { uyari.Append(alan + Dil.M(": no response; ")); return; }
                IntPtr metinAdr = new IntPtr(uzak.ToInt64() + METIN_OFSET);
                for (int i = 0; i < adet; i++)
                {
                    if (!Gonder(tb, TB_GETBUTTON, (IntPtr)i, uzak, out long r) || r == 0) continue;
                    byte[] dugme = Bellek(hs, uzak, 32); // 64 bit TBBUTTON
                    if (dugme == null) continue;
                    int komut = BitConverter.ToInt32(dugme, 4);
                    byte durum = dugme[8];
                    long veri = BitConverter.ToInt64(dugme, 16);

                    var s = new TepsiSimgesi { Alan = alan, Gizli = (durum & 0x08) != 0 }; // TBSTATE_HIDDEN
                    if (veri != 0)
                    {
                        byte[] td = Bellek(hs, new IntPtr(veri), 16); // TRAYDATA: HWND, UINT uID
                        if (td != null)
                        {
                            s.Pencere = new IntPtr(BitConverter.ToInt64(td, 0));
                            s.Kimlik = BitConverter.ToUInt32(td, 8);
                            s.Pid = (int)Yerel.PencereSureci(s.Pencere);
                            if (s.Pid != 0)
                            {
                                try { s.SurecAdi = Process.GetProcessById(s.Pid).ProcessName; }
                                catch { s.SurecAdi = "pid" + s.Pid; }
                            }
                        }
                    }
                    if (Gonder(tb, TB_GETBUTTONTEXTW, (IntPtr)komut, IntPtr.Zero, out long uzunluk)
                        && uzunluk > 0 && uzunluk < (TAMPON - METIN_OFSET) / 2 - 1
                        && Gonder(tb, TB_GETBUTTONTEXTW, (IntPtr)komut, metinAdr, out long y) && y > 0)
                    {
                        byte[] m = Bellek(hs, metinAdr, (int)y * 2);
                        if (m != null) s.Ipucu = Encoding.Unicode.GetString(m).Split('\n')[0].Trim();
                    }
                    liste.Add(s);
                }
            }
            finally
            {
                Yerel.VirtualFreeEx(hs, uzak, UIntPtr.Zero, 0x8000);
                Yerel.CloseHandle(hs);
            }
        }
    }

    /// <summary>
    /// Windows 11 22H2 ve sonrası (deneysel). Tepsi XAML ile çizildiği ve simgeler için desteklenen bir nesne
    /// modeli olmadığı için iki kaynağı birleştirir:
    ///  1. HKCU\Control Panel\NotifyIconSettings: Windows'un gördüğü her tepsi simgesi için exe yolu,
    ///     ilk ipucu ve (varsa) UID değeri.
    ///  2. Shell_NotifyIconGetRect: (pencere, kimlik) çiftinin tepside kayıtlı olup olmadığını sorar.
    /// Kayıttaki exe ile çalışan her sürecin pencereleri, UID biliniyorsa onunla, bilinmiyorsa küçük
    /// kimlik değerleriyle yoklanır.
    /// </summary>
    public sealed class KayitDefteriOkuyucu : ITepsiOkuyucu
    {
        public string Ad => Dil.M("Windows 11 registry + probing (experimental)");

        const string ANAHTAR = @"Control Panel\NotifyIconSettings";
        const uint TAHMIN_UST_SINIR = 8;

        public sealed class KayitGirdisi
        {
            public string AltAnahtar;
            public string Yol;
            public string Ipucu;
            public uint? Uid;
        }

        public static List<KayitGirdisi> KayitlariOku()
        {
            var l = new List<KayitGirdisi>();
            using RegistryKey k = Registry.CurrentUser.OpenSubKey(ANAHTAR);
            if (k == null) return l;
            foreach (string ad in k.GetSubKeyNames())
            {
                using RegistryKey a = k.OpenSubKey(ad);
                if (a == null) continue;
                string yol = Yerel.BilinenKlasoruAc(a.GetValue("ExecutablePath") as string);
                if (string.IsNullOrEmpty(yol)) continue;
                uint? uid = null;
                object u = a.GetValue("UID");
                if (u is int i) uid = unchecked((uint)i);
                l.Add(new KayitGirdisi { AltAnahtar = ad, Yol = yol, Ipucu = a.GetValue("InitialTooltip") as string ?? "", Uid = uid });
            }
            return l;
        }

        public List<TepsiSimgesi> Oku(out string uyari)
        {
            uyari = "";
            var liste = new List<TepsiSimgesi>();
            if (!Yerel.YanitVeriyor(Yerel.GorevCubugu(), 3000)) { uyari = Dil.M("taskbar not responding; "); return liste; }

            var kayitlar = KayitlariOku()
                .GroupBy(x => x.Yol, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
            if (kayitlar.Count == 0) { uyari = Dil.M("NotifyIconSettings empty or missing; "); return liste; }

            int oturum = Process.GetCurrentProcess().SessionId;
            foreach (Process p in Process.GetProcesses())
            {
                try
                {
                    if (p.SessionId != oturum) continue;
                    string yol = Yerel.SurecYolu(p.Id);
                    if (yol == null || !kayitlar.TryGetValue(yol, out var girdiler)) continue;

                    var uidler = girdiler.Where(g => g.Uid.HasValue).Select(g => g.Uid.Value).Distinct().ToList();
                    if (uidler.Count == 0) for (uint u = 0; u < TAHMIN_UST_SINIR; u++) uidler.Add(u);
                    string ipucu = girdiler[0].Ipucu;

                    foreach (IntPtr h in Yerel.SurecPencereleri(p.Id))
                        foreach (uint u in uidler)
                            if (Yerel.SimgeKayitli(h, u))
                                liste.Add(new TepsiSimgesi { Pencere = h, Kimlik = u, Pid = p.Id, SurecAdi = p.ProcessName, Ipucu = ipucu, Alan = "tepsi" });
                }
                catch { /* süreç bu arada kapanmış olabilir */ }
                finally { p.Dispose(); }
            }
            return liste;
        }
    }
}
