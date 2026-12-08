using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace LauncherGTA6;

// Captures du jeu pendant un test, étiquette en haut à gauche, comparaison d'images, image récap.
static class Images
{
    [DllImport("user32.dll")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int G, H, D, B; }
    [StructLayout(LayoutKind.Sequential)] struct POINT { public int X, Y; }

    static readonly ImageCodecInfo Jpeg = ImageCodecInfo.GetImageEncoders().First(c => c.FormatID == ImageFormat.Jpeg.Guid);

    // Zone client de la fenêtre du jeu (le jeu doit être devant).
    public static Bitmap Capturer(IntPtr fenetre)
    {
        if (!GetClientRect(fenetre, out var r) || r.D - r.G < 64 || r.B - r.H < 64) return null;
        var p = new POINT();
        ClientToScreen(fenetre, ref p);
        var bmp = new Bitmap(r.D - r.G, r.B - r.H, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(p.X, p.Y, 0, 0, bmp.Size);
        return bmp;
    }

    public static void SauverJpeg(Image img, string chemin, long qualite = 90)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        using var p = new EncoderParameters(1);
        p.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, qualite);
        img.Save(chemin, Jpeg, p);
    }

    static GraphicsPath Arrondi(RectangleF r, float rayon)
    {
        var p = new GraphicsPath();
        float d = rayon * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    static readonly Color Accent = Color.FromArgb(255, 61, 139);

    // Étiquette : lettre de la variante (pastille), ce qui est testé, puis le runner et les fps.
    public static Bitmap Etiqueter(Bitmap source, string lettre, string titre, string ligne2)
    {
        var bmp = new Bitmap(source);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        float k = bmp.Height / 1080f;
        using var fTitre = new Font("Segoe UI Semibold", 22 * k, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fLigne = new Font("Segoe UI", 17 * k, FontStyle.Regular, GraphicsUnit.Pixel);
        using var fLettre = new Font("Segoe UI Semibold", 20 * k, FontStyle.Regular, GraphicsUnit.Pixel);
        var tTitre = g.MeasureString(titre, fTitre);
        var tLigne = g.MeasureString(ligne2 ?? "", fLigne);
        float pastille = 34 * k, marge = 16 * k, ecart = 12 * k;
        float larg = marge + pastille + ecart + Math.Max(tTitre.Width, tLigne.Width) + marge;
        float haut = marge + tTitre.Height + 2 * k + tLigne.Height + marge - 6 * k;
        var cadre = new RectangleF(24 * k, 24 * k, larg, haut);
        using (var fond = Arrondi(cadre, 14 * k))
        using (var b = new SolidBrush(Color.FromArgb(178, 12, 12, 14)))
            g.FillPath(b, fond);
        var rond = new RectangleF(cadre.X + marge, cadre.Y + (haut - pastille) / 2, pastille, pastille);
        using (var b = new SolidBrush(Accent)) g.FillEllipse(b, rond);
        var centre = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        g.DrawString(lettre, fLettre, Brushes.White, rond, centre);
        float x = rond.Right + ecart, y = cadre.Y + marge - 4 * k;
        g.DrawString(titre, fTitre, Brushes.White, x, y);
        using (var b = new SolidBrush(Color.FromArgb(205, 255, 255, 255)))
            g.DrawString(ligne2 ?? "", fLigne, b, x, y + tTitre.Height + 2 * k);
        return bmp;
    }

    // Écart moyen entre deux captures brutes (0 à 255), sur une version réduite en gris.
    public static double? Ecart(string a, string b)
    {
        try
        {
            using var ia = new Bitmap(a);
            using var ib = new Bitmap(b);
            using var pa = new Bitmap(ia, 192, 108);
            using var pb = new Bitmap(ib, 192, 108);
            double somme = 0;
            int n = 0;
            for (int y = 0; y < 108; y++)
                for (int x = 0; x < 192; x++)
                {
                    var ca = pa.GetPixel(x, y); var cb = pb.GetPixel(x, y);
                    double ga = ca.R * .3 + ca.G * .59 + ca.B * .11, gb = cb.R * .3 + cb.G * .59 + cb.B * .11;
                    somme += Math.Abs(ga - gb); n++;
                }
            return somme / n;
        }
        catch { return null; }
    }

    // Image récap à partager : verdict, chiffres par variante, captures étiquetées, PC.
    public static void Recap(ResultatTest t, string dossier, string chemin)
    {
        const int L = 1600, H = 900;
        using var bmp = new Bitmap(L, H, PixelFormat.Format24bppRgb);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.Clear(Color.FromArgb(14, 14, 16));
        using var fTitre = new Font("Segoe UI Semibold", 34, GraphicsUnit.Pixel);
        using var fVerdict = new Font("Segoe UI", 24, GraphicsUnit.Pixel);
        using var fPetit = new Font("Segoe UI", 16, GraphicsUnit.Pixel);
        using var fChiffre = new Font("Segoe UI Semibold", 22, GraphicsUnit.Pixel);
        using var gris = new SolidBrush(Color.FromArgb(160, 160, 168));
        using var clair = new SolidBrush(Color.FromArgb(235, 235, 240));
        using var accent = new SolidBrush(Accent);
        using var piste = new SolidBrush(Color.FromArgb(40, 40, 46));

        g.DrawString(t.Nom, fTitre, clair, 48, 36);
        g.DrawString(t.Verdict?.Texte ?? "", fVerdict, accent, new RectangleF(48, 88, L - 96, 64));

        // Captures immobiles (même vue pour toutes les variantes) : jusqu'à 4.
        var avecCapture = t.Variantes.Select(v => (v, img: v.Passages.Where(p => p.CaptureImmobile != null).Select(p => p.CaptureImmobile).LastOrDefault()))
            .Where(x => x.img != null).Take(4).ToList();
        int nb = Math.Max(1, avecCapture.Count);
        int largImg = nb == 1 ? 900 : (L - 96 - (nb - 1) * 16) / nb;
        int hautImg = largImg * 9 / 16;
        if (nb <= 2) { largImg = Math.Min(largImg, 744); hautImg = largImg * 9 / 16; }
        int xi = 48, yi = 160;
        foreach (var (v, img) in avecCapture)
        {
            try
            {
                using var src = new Bitmap(Path.Combine(dossier, img));
                using var chemin2 = Arrondi(new RectangleF(xi, yi, largImg, hautImg), 12);
                g.SetClip(chemin2);
                g.DrawImage(src, xi, yi, largImg, hautImg);
                g.ResetClip();
            }
            catch { }
            xi += largImg + 16;
        }

        // Chiffres : médiane immobile et en marchant, 5 % bas, par variante.
        int yc = yi + hautImg + 32;
        double max = Math.Max(30, t.Variantes.Max(v => Math.Max(v.Immobile?.Med ?? 0, v.Marche?.Med ?? 0)) * 1.1);
        int ligne = Math.Min(56, (H - 60 - yc) / Math.Max(1, t.Variantes.Count));
        foreach (var v in t.Variantes.Take(8))
        {
            g.DrawString($"{v.Id} · {v.Etiquette}", fPetit, clair, new RectangleF(48, yc + 4, 420, 24));
            double med = v.Immobile?.Med ?? 0, medM = v.Marche?.Med ?? 0;
            float xb = 480, lb = 760;
            g.FillRectangle(piste, xb, yc + 6, lb, 10);
            g.FillRectangle(accent, xb, yc + 6, (float)(lb * Math.Min(1, med / max)), 10);
            g.FillRectangle(piste, xb, yc + 22, lb, 6);
            g.FillRectangle(gris, xb, yc + 22, (float)(lb * Math.Min(1, medM / max)), 6);
            g.DrawString($"{(v.Immobile != null ? v.Immobile.Med : "—")} fps", fChiffre, clair, 1260, yc - 2);
            g.DrawString(Langue.T($"marche {(v.Marche != null ? v.Marche.Med : "—")} · 5 % bas {(v.Immobile != null ? v.Immobile.P5 : "—")}",
                $"walking {(v.Marche != null ? v.Marche.Med : "—")} · 5% low {(v.Immobile != null ? v.Immobile.P5 : "—")}"), fPetit, gris, 1360, yc + 3);
            yc += ligne;
        }

        var date = DateTime.Parse(t.Date).ToString("d MMM yyyy", Langue.Fr ? new System.Globalization.CultureInfo("fr-FR") : System.Globalization.CultureInfo.InvariantCulture);
        var pied = Langue.T($"{Marque.Nom} · {date} · {PcTexte(t.Pc)} · fps de base, avant génération d'images · {t.Passages} passage(s) par variante",
            $"{Marque.Nom} · {date} · {PcTexte(t.Pc)} · base fps, before frame generation · {t.Passages} pass(es) per variant");
        g.DrawString(pied, fPetit, gris, 48, H - 40);
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        bmp.Save(chemin, ImageFormat.Png);
    }

    static string PcTexte(object pc)
    {
        try
        {
            var j = System.Text.Json.JsonSerializer.SerializeToNode(pc, Json.Options);
            return string.Join(" · ", new[] { Json.S(j, "gpu"), Json.S(j, "cpu"), Json.S(j, "ecran") }.Where(s => !string.IsNullOrEmpty(s)));
        }
        catch { return ""; }
    }
}
