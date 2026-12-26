using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Grup başlıkları koyu temada okunan ListView. Windows grup başlığını her temada koyu mavi yazar ve WinForms'un koyu
    /// kipi buna dokunmaz; koyu zeminde yazı okunmaz. Koyu temada başlık burada çizilir, açık temada ya da başlığın
    /// yeri veya metni alınamazsa Windows'un kendi çizimi kalır.
    /// </summary>
    internal sealed class GrupluListe : ListView
    {
        const int WM_REFLECT_NOTIFY = 0x2000 + 0x004E;
        const int NM_CUSTOMDRAW = -12;
        const int CDDS_PREPAINT = 1;
        const int CDRF_SKIPDEFAULT = 4;
        const int LVCDI_GROUP = 1;
        const int LVM_GETGROUPRECT = 0x1000 + 98;
        const int LVM_GETGROUPINFO = 0x1000 + 149;
        const int LVGGR_HEADER = 1;
        const uint LVGF_HEADER = 1;

        static readonly Color Yazi = Color.FromArgb(120, 185, 255);
        static readonly Color Cizgi = Color.FromArgb(80, 80, 80);

        [StructLayout(LayoutKind.Sequential)]
        struct NMHDR { public IntPtr hwndFrom; public IntPtr idFrom; public int code; }

        [StructLayout(LayoutKind.Sequential)]
        struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        struct NMLVCUSTOMDRAW
        {
            public NMHDR hdr;
            public int dwDrawStage;
            public IntPtr hdc;
            public RECT rc;
            public IntPtr dwItemSpec;
            public int uItemState;
            public IntPtr lItemlParam;
            public int clrText;
            public int clrTextBk;
            public int iSubItem;
            public int dwItemType;
        }

        // LVGROUP'un ilk (sürüm 5) bölümü; Windows bu boyu da kabul eder
        [StructLayout(LayoutKind.Sequential)]
        struct LVGROUP
        {
            public int cbSize;
            public uint mask;
            public IntPtr pszHeader;
            public int cchHeader;
            public IntPtr pszFooter;
            public int cchFooter;
            public int iGroupId;
            public uint stateMask;
            public uint state;
            public uint uAlign;
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        static extern IntPtr GrupYeri(IntPtr hwnd, int mesaj, IntPtr grup, ref RECT yer);

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        static extern IntPtr GrupBilgisi(IntPtr hwnd, int mesaj, IntPtr grup, ref LVGROUP bilgi);

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_REFLECT_NOTIFY && Tema.PencereKoyu && BaslikCizildi(m.LParam))
            {
                m.Result = (IntPtr)CDRF_SKIPDEFAULT;
                return;
            }
            base.WndProc(ref m);
        }

        bool BaslikCizildi(IntPtr lParam)
        {
            if (Marshal.PtrToStructure<NMHDR>(lParam).code != NM_CUSTOMDRAW) return false;
            var c = Marshal.PtrToStructure<NMLVCUSTOMDRAW>(lParam);
            if (c.dwItemType != LVCDI_GROUP || c.dwDrawStage != CDDS_PREPAINT || c.hdc == IntPtr.Zero) return false;

            var r = new RECT { Top = LVGGR_HEADER };
            if (GrupYeri(Handle, LVM_GETGROUPRECT, c.dwItemSpec, ref r) == IntPtr.Zero) return false;
            var yer = Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom);
            string metin = Metin(c.dwItemSpec);
            if (yer.Width <= 0 || yer.Height <= 0 || string.IsNullOrEmpty(metin)) return false;

            using var g = Graphics.FromHdc(c.hdc);
            using var kalin = new Font(Font, FontStyle.Bold);
            using (var zemin = new SolidBrush(BackColor)) g.FillRectangle(zemin, yer);
            const TextFormatFlags bicim = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            int bosluk = LogicalToDeviceUnits(6);
            var yazi = Rectangle.FromLTRB(yer.Left + bosluk, yer.Top, yer.Right - bosluk, yer.Bottom);
            TextRenderer.DrawText(g, metin, kalin, yazi, Yazi, bicim);
            int x = yazi.Left + TextRenderer.MeasureText(g, metin, kalin, yazi.Size, bicim).Width + bosluk;
            if (x < yazi.Right)
                using (var kalem = new Pen(Cizgi)) g.DrawLine(kalem, x, yer.Top + yer.Height / 2, yazi.Right, yer.Top + yer.Height / 2);
            return true;
        }

        string Metin(IntPtr grup)
        {
            const int UZUNLUK = 512;
            IntPtr bellek = Marshal.AllocHGlobal(UZUNLUK * 2);
            try
            {
                Marshal.WriteInt16(bellek, 0);
                var b = new LVGROUP { cbSize = Marshal.SizeOf<LVGROUP>(), mask = LVGF_HEADER, pszHeader = bellek, cchHeader = UZUNLUK };
                return GrupBilgisi(Handle, LVM_GETGROUPINFO, grup, ref b).ToInt64() < 0 ? null : Marshal.PtrToStringUni(b.pszHeader);
            }
            finally { Marshal.FreeHGlobal(bellek); }
        }
    }
}
