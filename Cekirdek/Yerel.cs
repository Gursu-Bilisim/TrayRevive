using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace TrayRevive.Cekirdek
{
    /// <summary>Windows API çağrıları ve bunların üzerine kurulu küçük yardımcılar.</summary>
    internal static class Yerel
    {
        // ------------------------------------------------------------------ user32
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string sinif, string baslik);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindowEx(IntPtr ebeveyn, IntPtr sonra, string sinif, string baslik);

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint mesaj, IntPtr w, IntPtr l,
            uint bayrak, uint sureMs, out IntPtr sonuc);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool PostMessage(IntPtr hwnd, uint mesaj, IntPtr w, IntPtr l);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern uint RegisterWindowMessage(string ad);

        public delegate bool PencereGeriCagir(IntPtr hwnd, IntPtr p);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(PencereGeriCagir cb, IntPtr p);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hwnd);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hwnd, out RECT konum);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hwnd, StringBuilder sb, int max);

        public static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const uint WM_NULL = 0x0000;
        public const uint WM_CLOSE = 0x0010;

        // ------------------------------------------------------------------ kernel32
        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr OpenProcess(uint erisim, bool miras, uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern IntPtr VirtualAllocEx(IntPtr surec, IntPtr adres, UIntPtr boyut, uint tur, uint koruma);

        [DllImport("kernel32.dll")]
        public static extern bool VirtualFreeEx(IntPtr surec, IntPtr adres, UIntPtr boyut, uint tur);

        [DllImport("kernel32.dll")]
        public static extern bool ReadProcessMemory(IntPtr surec, IntPtr adres, byte[] tampon, UIntPtr boyut, out UIntPtr okunan);

        [DllImport("kernel32.dll")]
        public static extern bool CloseHandle(IntPtr h);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool QueryFullProcessImageName(IntPtr surec, uint bayrak, StringBuilder ad, ref uint boyut);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPackageFullName(IntPtr surec, ref uint uzunluk, StringBuilder ad);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPackageFamilyName(IntPtr surec, ref uint uzunluk, StringBuilder ad);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
        static extern int GetPackagePathByFullName(string tamAd, ref uint uzunluk, StringBuilder yol);

        public const uint PROCESS_VM_OPERATION = 0x0008;
        public const uint PROCESS_VM_READ = 0x0010;
        public const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        // ------------------------------------------------------------------ ntdll
        [DllImport("ntdll.dll")]
        static extern int NtQueryInformationProcess(IntPtr surec, int sinif, IntPtr tampon, int boyut, out int donen);

        const int ProcessBasicInformation = 0;
        const int ProcessCommandLineInformation = 60;

        // ------------------------------------------------------------------ shell32
        [StructLayout(LayoutKind.Sequential)]
        public struct NOTIFYICONIDENTIFIER
        {
            public uint cbSize;
            public IntPtr hWnd;
            public uint uID;
            public Guid guidItem;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Sol, Ust, Sag, Alt; }

        [DllImport("shell32.dll")]
        static extern int Shell_NotifyIconGetRect(ref NOTIFYICONIDENTIFIER kimlik, out RECT konum);

        [DllImport("shell32.dll")]
        static extern int SHGetKnownFolderPath(ref Guid klasor, uint bayrak, IntPtr belirtec, out IntPtr yol);

        [DllImport("ole32.dll")]
        static extern void CoTaskMemFree(IntPtr p);

        // ================================================================== yardımcılar

        /// <summary>Görev çubuğunun en üst penceresi.</summary>
        public static IntPtr GorevCubugu() => FindWindow("Shell_TrayWnd", null);

        /// <summary>Pencereye WM_NULL gönderip belirtilen sürede yanıt verip vermediğine bakar.</summary>
        public static bool YanitVeriyor(IntPtr hwnd, uint sureMs)
        {
            if (hwnd == IntPtr.Zero) return false;
            return SendMessageTimeout(hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_ABORTIFHUNG, sureMs, out _) != IntPtr.Zero;
        }

        /// <summary>Pencerenin iletilerini işleyen iş parçacığı.</summary>
        public static uint PencereIsParcacigi(IntPtr hwnd) => hwnd == IntPtr.Zero ? 0 : GetWindowThreadProcessId(hwnd, out _);

        public static uint PencereSureci(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return 0;
            GetWindowThreadProcessId(hwnd, out uint pid);
            return pid;
        }

        /// <summary>Bir sürecin üst düzey ve yalnızca ileti alan (message-only) pencereleri.</summary>
        public static List<IntPtr> SurecPencereleri(int pid)
        {
            var liste = new List<IntPtr>();
            EnumWindows((h, p) =>
            {
                if (PencereSureci(h) == (uint)pid) liste.Add(h);
                return true;
            }, IntPtr.Zero);

            // Yalnızca ileti alan pencereler EnumWindows ile gelmez; tepsi uygulamalarının bir kısmı bunları kullanır
            IntPtr onceki = IntPtr.Zero;
            for (int guvenlik = 0; guvenlik < 20000; guvenlik++)
            {
                IntPtr h = FindWindowEx(HWND_MESSAGE, onceki, null, null);
                if (h == IntPtr.Zero) break;
                if (PencereSureci(h) == (uint)pid) liste.Add(h);
                onceki = h;
            }
            return liste;
        }

        public static string PencereSinifi(IntPtr hwnd)
        {
            var sb = new StringBuilder(256);
            return GetClassName(hwnd, sb, sb.Capacity) > 0 ? sb.ToString() : "";
        }

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool OpenProcessToken(IntPtr surec, uint erisim, out IntPtr belirtec);

        [DllImport("advapi32.dll", SetLastError = true)]
        static extern bool GetTokenInformation(IntPtr belirtec, int sinif, out int bilgi, int boyut, out int donen);

        const uint TOKEN_QUERY = 0x0008;
        const int TokenElevation = 20;

        /// <summary>
        /// Süreç yönetici yetkisiyle (yükseltilmiş) mi çalışıyor. Normal yetkili program böyle bir sürecin
        /// pencerelerine ileti gönderemez ve onu sonlandıramaz. Belirlenemezse false.
        /// </summary>
        public static bool YukseltilmisMi(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return false;
            try
            {
                if (!OpenProcessToken(h, TOKEN_QUERY, out IntPtr b)) return false;
                try { return GetTokenInformation(b, TokenElevation, out int y, sizeof(int), out _) && y != 0; }
                finally { CloseHandle(b); }
            }
            finally { CloseHandle(h); }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool GetSystemTimes(out long bosta, out long cekirdek, out long kullanici);

        /// <summary>
        /// Bütün işlemcilerin toplam kullanımını iki ölçüm arasındaki süre için hesaplar. GetSystemTimes'ın
        /// çekirdek süresi boşta geçen süreyi de içerir; kullanım = 1 - boşta / (çekirdek + kullanıcı).
        /// </summary>
        public sealed class IslemciOlcer
        {
            long oncekiBosta, oncekiToplam;

            public IslemciOlcer() => Oku(out oncekiBosta, out oncekiToplam);

            static void Oku(out long bosta, out long toplam)
            {
                if (!GetSystemTimes(out bosta, out long cekirdek, out long kullanici)) { bosta = 0; toplam = 0; return; }
                toplam = cekirdek + kullanici;
            }

            /// <summary>Bir önceki çağrıdan (ya da oluşturulmadan) bu yana kullanım yüzdesi.</summary>
            public double Olc()
            {
                Oku(out long b, out long t);
                long db = b - oncekiBosta, dt = t - oncekiToplam;
                oncekiBosta = b;
                oncekiToplam = t;
                return dt <= 0 ? 0 : Math.Clamp(100.0 * (dt - db) / dt, 0, 100);
            }
        }

        public static string SurecYolu(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint boyut = (uint)sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref boyut) ? sb.ToString() : null;
            }
            finally { CloseHandle(h); }
        }

        /// <summary>Başka bir sürecin komut satırı (Windows 8.1 ve sonrası).</summary>
        public static string KomutSatiri(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return null;
            IntPtr tampon = IntPtr.Zero;
            try
            {
                NtQueryInformationProcess(h, ProcessCommandLineInformation, IntPtr.Zero, 0, out int gerekli);
                if (gerekli <= 0) return null;
                tampon = Marshal.AllocHGlobal(gerekli);
                if (NtQueryInformationProcess(h, ProcessCommandLineInformation, tampon, gerekli, out _) != 0) return null;
                // UNICODE_STRING: ushort Length, ushort MaximumLength, (hizalama), PWSTR Buffer
                int uzunluk = Marshal.ReadInt16(tampon) & 0xFFFF;
                IntPtr metin = Marshal.ReadIntPtr(tampon, IntPtr.Size);
                return uzunluk > 0 ? Marshal.PtrToStringUni(metin, uzunluk / 2) : "";
            }
            finally
            {
                if (tampon != IntPtr.Zero) Marshal.FreeHGlobal(tampon);
                CloseHandle(h);
            }
        }

        public static int UstSurec(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return 0;
            int boyut = IntPtr.Size * 6;
            IntPtr tampon = Marshal.AllocHGlobal(boyut);
            try
            {
                if (NtQueryInformationProcess(h, ProcessBasicInformation, tampon, boyut, out _) != 0) return 0;
                return (int)Marshal.ReadIntPtr(tampon, IntPtr.Size * 5).ToInt64(); // InheritedFromUniqueProcessId
            }
            finally
            {
                Marshal.FreeHGlobal(tampon);
                CloseHandle(h);
            }
        }

        /// <summary>Süreç bir MSIX paketinden geliyorsa paket tam adı ve aile adı.</summary>
        public static (string TamAd, string AileAdi) PaketKimligi(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, (uint)pid);
            if (h == IntPtr.Zero) return (null, null);
            try
            {
                uint u = 0;
                if (GetPackageFullName(h, ref u, null) == 15700) return (null, null); // APPMODEL_ERROR_NO_PACKAGE
                var tam = new StringBuilder((int)u + 1);
                u = (uint)tam.Capacity;
                if (GetPackageFullName(h, ref u, tam) != 0) return (null, null);

                u = 0;
                GetPackageFamilyName(h, ref u, null);
                var aile = new StringBuilder((int)u + 1);
                u = (uint)aile.Capacity;
                if (GetPackageFamilyName(h, ref u, aile) != 0) return (tam.ToString(), null);
                return (tam.ToString(), aile.ToString());
            }
            finally { CloseHandle(h); }
        }

        public static string PaketKlasoru(string tamAd)
        {
            if (string.IsNullOrEmpty(tamAd)) return null;
            uint u = 0;
            GetPackagePathByFullName(tamAd, ref u, null);
            if (u == 0) return null;
            var sb = new StringBuilder((int)u + 1);
            u = (uint)sb.Capacity;
            return GetPackagePathByFullName(tamAd, ref u, sb) == 0 ? sb.ToString() : null;
        }

        /// <summary>Bir tepsi simgesinin şu an görev çubuğunda kayıtlı olup olmadığını sorar.</summary>
        public static bool SimgeKayitli(IntPtr hwnd, uint kimlik)
        {
            var k = new NOTIFYICONIDENTIFIER
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONIDENTIFIER>(),
                hWnd = hwnd,
                uID = kimlik,
                guidItem = Guid.Empty
            };
            return Shell_NotifyIconGetRect(ref k, out _) == 0;
        }

        /// <summary>"{GUID}\alt\yol" biçimindeki bilinen klasör yollarını açar (NotifyIconSettings bunu kullanır).</summary>
        public static string BilinenKlasoruAc(string yol)
        {
            if (string.IsNullOrEmpty(yol) || yol[0] != '{') return yol;
            int son = yol.IndexOf('}');
            if (son < 0 || !Guid.TryParse(yol.Substring(0, son + 1), out Guid g)) return yol;
            if (SHGetKnownFolderPath(ref g, 0, IntPtr.Zero, out IntPtr p) != 0) return yol;
            try { return Marshal.PtrToStringUni(p) + yol.Substring(son + 1); }
            finally { CoTaskMemFree(p); }
        }
    }
}
