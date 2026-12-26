using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace TrayRevive.Arayuz
{
    /// <summary>
    /// Sürüm, telif ve bağlantılar. Gürsu Bilişim logosu Simge\GursuBilisim.png derlemede varsa exe'ye "Logo.png"
    /// adıyla gömülür (TrayRevive.csproj); yoksa yerine program simgesi gösterilir.
    /// </summary>
    public sealed class HakkindaForm : Form
    {
        public const string ORGANIZASYON = "https://github.com/Gursu-Bilisim";
        public const string DEPO = ORGANIZASYON + "/TrayRevive";

        /// <summary>"0.5.0" gibi; derleme kimliği varsa (git ile derlenince "+abc1234...") ayrıca.</summary>
        public static string Surum(out string derleme)
        {
            var asm = typeof(HakkindaForm).Assembly;
            string bilgi = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
            int arti = bilgi.IndexOf('+');
            derleme = arti >= 0 && bilgi.Length > arti + 1 ? bilgi.Substring(arti + 1, Math.Min(7, bilgi.Length - arti - 1)) : null;
            var v = asm.GetName().Version;
            return v == null ? (arti >= 0 ? bilgi.Substring(0, arti) : bilgi) : $"{v.Major}.{v.Minor}.{v.Build}";
        }

        public HakkindaForm()
        {
            Text = Dil.M("About TrayRevive");
            AutoScaleMode = AutoScaleMode.Dpi;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Icon = UygulamaSimgesi.Pencere();
            Tema.BaslikCubugu(this);
            // Logo beyaz zeminli ve saydamlıksız: açık temada pencere zemini beyaz olur, koyu temada logo beyaz bir
            // kartın içinde durur
            BackColor = Tema.PencereKoyu ? Tema.KoyuZemin : SystemColors.Window;

            string surum = Surum(out string derleme);
            string ortam = $"{RuntimeInformation.FrameworkDescription}, {RuntimeInformation.OSDescription} {RuntimeInformation.OSArchitecture}";

            var ana = new TableLayoutPanel
            {
                AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
                Padding = new Padding(20, 16, 20, 12), Dock = DockStyle.Fill
            };

            // Organizasyon logosu ya da program simgesi
            var resim = new PictureBox { SizeMode = PictureBoxSizeMode.Zoom, Anchor = AnchorStyles.None, Margin = new Padding(3, 3, 3, 12) };
            var logo = Logo();
            if (logo != null)
            {
                resim.Image = logo;
                // Logo en çok 280x144 mantıksal piksel; oran korunur, büyütülmez
                double oran = Math.Min(280.0 / logo.Width, 144.0 / logo.Height);
                oran = Math.Min(oran, 1.0);
                var boyut = new Size((int)(logo.Width * oran), (int)(logo.Height * oran));
                if (Tema.PencereKoyu)
                {
                    // Zoom kipinde resim ortalanır; büyütülen kutunun kenarları beyaz kart olur
                    resim.BackColor = Color.White;
                    boyut = new Size(boyut.Width + 24, boyut.Height + 16);
                }
                resim.Size = LogicalToDeviceUnits(boyut);
            }
            else
            {
                var boyut = LogicalToDeviceUnits(new Size(64, 64));
                using var tum = UygulamaSimgesi.Pencere();
                using var ic = new Icon(tum, boyut);
                resim.Image = ic.ToBitmap();
                resim.Size = boyut;
            }
            ana.Controls.Add(resim);

            ana.Controls.Add(Etiket("TrayRevive", new Font(Font.FontFamily, Font.Size * 1.6f, FontStyle.Bold), 0));
            ana.Controls.Add(Etiket(Dil.M("Version {0}", surum) + (derleme != null ? Dil.M(" (build {0})", derleme) : ""), Font, 6));
            ana.Controls.Add(Etiket(Dil.M("Brings back tray icons that disappeared, without restarting the app when possible."), Font, 10));
            ana.Controls.Add(Etiket(Dil.M("Copyright (c) 2026 Gürsu Bilişim. Distributed under the MIT license."), Font, 10));
            ana.Controls.Add(Baglanti(Dil.M("GitHub repository"), DEPO));
            ana.Controls.Add(Baglanti(Dil.M("Releases and downloads"), DEPO + "/releases"));
            ana.Controls.Add(Baglanti(Dil.M("Report a problem"), DEPO + "/issues"));
            ana.Controls.Add(Baglanti("Gürsu Bilişim", ORGANIZASYON));
            var ortamEtiketi = Etiket(ortam, Font, 10);
            ortamEtiketi.ForeColor = SystemColors.GrayText;
            ortamEtiketi.Margin = new Padding(3, 12, 3, 10);
            ana.Controls.Add(ortamEtiketi);

            var kopyala = new Button { Text = Dil.M("Copy version info"), AutoSize = true, Padding = new Padding(6, 2, 6, 2), UseVisualStyleBackColor = true };
            kopyala.Click += (s, e) =>
            {
                // Sorun bildirirken yapıştırmak için
                try { Clipboard.SetText($"TrayRevive {surum}" + (derleme != null ? $" ({derleme})" : "") + Environment.NewLine + ortam); }
                catch { }
            };
            var kapat = new Button { Text = Dil.M("Close"), DialogResult = DialogResult.OK, AutoSize = true, MinimumSize = new Size(90, 0), UseVisualStyleBackColor = true };
            var alt = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Dock = DockStyle.Fill };
            alt.Controls.Add(kapat);
            alt.Controls.Add(kopyala);
            ana.Controls.Add(alt);
            AcceptButton = kapat;
            CancelButton = kapat;
            Controls.Add(ana);
        }

        static Image Logo()
        {
            try
            {
                using var s = typeof(HakkindaForm).Assembly.GetManifestResourceStream("Logo.png");
                if (s == null) return null;
                using var m = new MemoryStream();
                s.CopyTo(m);
                m.Position = 0;
                // Akıştan açılan Bitmap akış açık kaldıkça geçerlidir; kopyası alınıp akış kapatılır
                using var gecici = new Bitmap(m);
                return new Bitmap(gecici);
            }
            catch { return null; }
        }

        static Label Etiket(string metin, Font yazi, int altBosluk) => new Label
        {
            Text = metin, Font = yazi, AutoSize = true, Anchor = AnchorStyles.None,
            MaximumSize = new Size(460, 0), TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(3, 0, 3, altBosluk)
        };

        static LinkLabel Baglanti(string metin, string adres)
        {
            // Varsayılan bağlantı mavisi koyu zeminde okunmuyor; koyu temada açık mavi, açıkta belirgin mavi
            var renk = Tema.PencereKoyu ? Color.FromArgb(110, 185, 255) : Color.FromArgb(0, 95, 184);
            var l = new LinkLabel
            {
                Text = metin, AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(3, 3, 3, 3),
                LinkBehavior = LinkBehavior.AlwaysUnderline,
                LinkColor = renk, VisitedLinkColor = renk,
                ActiveLinkColor = Tema.PencereKoyu ? Color.FromArgb(170, 215, 255) : Color.FromArgb(0, 60, 130)
            };
            l.LinkClicked += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo(adres) { UseShellExecute = true }); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "TrayRevive", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            return l;
        }
    }
}
