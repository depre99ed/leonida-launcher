using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;

namespace Leonida;

// Images récap à partager après un test, toujours en anglais (communauté surtout anglophone) :
//   recap.png          courte : captures, fps moyens en barres, 5 % bas, méthode en une ligne ;
//   recap-complet.png  complète : en plus, points forts du premier et tableau de toutes les mesures.
// Système : neutres + un accent (rose) réservé au premier du test ; une police (Segoe UI 400/600).
static class Recap
{
    static readonly Color Fond = Color.FromArgb(14, 14, 16), Filet = Color.FromArgb(40, 40, 46), Piste = Color.FromArgb(34, 34, 39),
        T1 = Color.FromArgb(237, 237, 240), T2 = Color.FromArgb(160, 160, 168), T3 = Color.FromArgb(112, 112, 120),
        BarreAutre = Color.FromArgb(96, 96, 104), Accent = Color.FromArgb(255, 61, 139);
    static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
    const int L = 1600, M = 48;

    // Ce qu'on montre pour une variante, calculé sur toutes les secondes valides de tous ses essais.
    sealed class Chiffres
    {
        public ResultatVariante V;
        public string Nom => $"{V.Id} · {V.Etiquette}";
        public int Essais, Releves;
        public double? Moy, MoyImm, MoyMar, Min;
        public int? P5, Sous30, P5Imm, P5Mar;
        public double? RamJeuGo, RamPcGo, VramGo, CpuJeu, CpuTotal, CoeurMax, Gpu, Watts, Temp, ChargementS;
        public double? FpsParWatt => Moy != null && Watts > 0 ? Moy / Watts : null;
    }

    static Chiffres Calculer(ResultatVariante v)
    {
        var ok = v.Passages.Where(p => p.Immobile != null || p.Marche != null).ToList();
        var imm = ok.SelectMany(p => p.CourbeImmobile ?? new()).ToList();
        var mar = ok.SelectMany(p => p.CourbeMarche ?? new()).ToList();
        var tout = imm.Concat(mar).OrderBy(x => x).ToList();
        static int? P5De(List<int> l) { var t = l.OrderBy(x => x).ToList(); return t.Count > 0 ? t[(int)Math.Floor((t.Count - 1) * 0.05)] : null; }
        var I = v.Immobile; var Ma = v.Marche;
        double? Moy2(double? a, double? b) => a != null && b != null ? (a + b) / 2 : a ?? b;
        double? Max2(double? a, double? b) => a != null && b != null ? Math.Max(a.Value, b.Value) : a ?? b;
        var c = new Chiffres { V = v, Essais = ok.Count, Releves = tout.Count };
        if (tout.Count > 0)
        {
            c.Moy = tout.Average(); c.Min = tout[0]; c.P5 = P5De(tout);
            c.Sous30 = (int)Math.Round(100.0 * tout.Count(x => x < 30) / tout.Count);
        }
        else if (I != null || Ma != null)
        {
            c.Moy = Moy2(I?.Moy, Ma?.Moy); c.Min = Math.Min(I?.Min ?? int.MaxValue, Ma?.Min ?? int.MaxValue);
            c.P5 = Math.Min(I?.P5 ?? int.MaxValue, Ma?.P5 ?? int.MaxValue); c.Sous30 = (int?)Math.Round(Moy2(I?.Sous30, Ma?.Sous30) ?? 0);
        }
        c.MoyImm = imm.Count > 0 ? imm.Average() : I?.Moy;
        c.MoyMar = mar.Count > 0 ? mar.Average() : Ma?.Moy;
        c.P5Imm = imm.Count > 0 ? P5De(imm) : I?.P5;
        c.P5Mar = mar.Count > 0 ? P5De(mar) : Ma?.P5;
        c.RamJeuGo = Max2(I?.RamJeuMax, Ma?.RamJeuMax) / 1024.0;
        c.RamPcGo = Max2(I?.RamMax, Ma?.RamMax) / 1024.0;
        c.VramGo = Max2(I?.VramMax, Ma?.VramMax) / 1024.0;
        c.CpuJeu = Moy2(I?.CpuJeuMed, Ma?.CpuJeuMed);
        c.CpuTotal = Moy2(I?.CpuMed, Ma?.CpuMed);
        c.CoeurMax = Moy2(I?.CpuMax1, Ma?.CpuMax1);
        c.Gpu = Moy2(I?.GpuMed, Ma?.GpuMed);
        c.Watts = Moy2(I?.WattsMed, Ma?.WattsMed);
        c.Temp = Max2(I?.TempMax, Ma?.TempMax);
        var ch = ok.Where(p => p.ChargementS != null).Select(p => (double)p.ChargementS.Value).ToList();
        c.ChargementS = ch.Count > 0 ? ch.Min() : null;
        if (c.RamJeuGo == 0) c.RamJeuGo = null;
        if (c.RamPcGo == 0) c.RamPcGo = null;
        if (c.VramGo == 0) c.VramGo = null;
        return c;
    }

    public static void Fabriquer(ResultatTest t, string dossier)
    {
        var cs = t.Variantes.Select(Calculer).Where(c => c.Moy != null).ToList();
        if (cs.Count == 0) return;
        var tete = cs.OrderByDescending(c => c.Moy).First();
        var captures = ChoisirCaptures(cs, dossier);
        Courte(t, cs, tete, captures, Path.Combine(dossier, "recap.png"));
        Complete(t, cs, tete, captures, Path.Combine(dossier, "recap-complet.png"));
    }

    /* ---------- textes ---------- */

    static string F0(double? v) => v == null ? "—" : Math.Round(v.Value).ToString("0", Inv);
    static string F1(double? v) => v == null ? "—" : v.Value.ToString("0.0", Inv);

    static string Titre(List<Chiffres> cs) => string.Join(" vs ", cs.Select(c => c.V.Etiquette));

    // Phrase d'en-tête : le premier, et de combien, sans exagérer un écart dans le bruit (< 2 fps).
    static string Phrase(List<Chiffres> cs, Chiffres tete)
    {
        var autres = cs.Where(c => c != tete).OrderByDescending(c => c.Moy).ToList();
        if (autres.Count == 0) return $"{tete.V.Etiquette}: {F1(tete.Moy)} average fps.";
        var second = autres[0];
        double d = tete.Moy.Value - second.Moy.Value;
        string bas = tete.P5 != null && second.P5 != null && tete.P5 - second.P5 >= 2
            ? $", with steadier lows (5% low {tete.P5} vs {second.P5} fps)" : "";
        return d >= 2
            ? $"{tete.V.Etiquette} is the fastest: {F1(tete.Moy)} average fps, {F1(d)} more than {second.V.Etiquette}{bas}."
            : $"{tete.V.Etiquette} and {second.V.Etiquette} are within {F1(d)} fps on average{bas}.";
    }

    static string Methode(ResultatTest t, List<Chiffres> cs)
    {
        int essais = cs.Max(c => c.Essais), releves = cs.Max(c => c.Releves);
        string ordre = string.Join(", ", Enumerable.Repeat(string.Join(", ", cs.Select(c => c.V.Id)), Math.Min(essais, 2)));
        int pose = Banc.Pose + Banc.Stabilisation;
        return $"Each version ran {essais} time{(essais > 1 ? "s" : "")}, in turns ({ordre}). Each run: a copy of the same save ({(string.IsNullOrEmpty(t.DepartNom) ? "most recent one" : t.DepartNom)}) is loaded, ~{pose} s to settle, " +
               $"then {Banc.DureeImmobile} s standing still and {Banc.DureeMarche} s walking, one reading per second" +
               (cs.All(c => c.Releves == releves) ? $" ({releves} readings per version)." : ".");
    }

    static string Pied(ResultatTest t)
    {
        var date = DateTime.TryParse(t.Date, out var d) ? d.ToString("d MMM yyyy", Inv) : "";
        var pc = PcTexte(t.Pc);
        return string.Join("  ·  ", new[] { Marque.Nom, date, pc, "base fps, before frame generation" }.Where(s => !string.IsNullOrEmpty(s)));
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

    /* ---------- captures ---------- */

    // Une capture immobile par variante (brute, sans étiquette), en prenant celles qui se
    // ressemblent le plus : la caméra n'est pas toujours au même endroit d'un essai à l'autre.
    static List<(Chiffres c, string img)> ChoisirCaptures(List<Chiffres> cs, string dossier)
    {
        var cand = cs.Take(4).Select(c => (c, l: c.V.Passages.Select(p => p.BrutImmobile ?? p.CaptureImmobile).Where(x => x != null)
            .Select(x => Path.Combine(dossier, x)).Where(File.Exists).ToList())).Where(x => x.l.Count > 0).ToList();
        var choix = new List<(Chiffres, string)>();
        var empreintes = cand.SelectMany(x => x.l).Distinct().ToDictionary(f => f, Empreinte);
        // Distance de forme : 1 - corrélation des gris (insensible à la luminosité d'ensemble,
        // qui varie d'un runner à l'autre ; c'est le cadrage qui doit se ressembler).
        double E(string a, string b)
        {
            var x = empreintes[a]; var y = empreintes[b];
            if (x == null || y == null) return 2;
            double s = 0;
            for (int i = 0; i < x.Length; i++) s += x[i] * y[i];
            return 1 - s / x.Length;
        }
        // Toutes les combinaisons (une capture par variante), la plus homogène gagne.
        long combinaisons = cand.Aggregate(1L, (a, x) => a * x.l.Count);
        if (cand.Count > 1 && combinaisons <= 256)
        {
            string[] meilleure = null, courante = new string[cand.Count];
            double coutMin = double.MaxValue;
            void Essayer(int i)
            {
                if (i == cand.Count)
                {
                    double cout = 0;
                    for (int a = 0; a < courante.Length; a++)
                        for (int b = a + 1; b < courante.Length; b++) cout += E(courante[a], courante[b]);
                    if (cout < coutMin) { coutMin = cout; meilleure = (string[])courante.Clone(); }
                    return;
                }
                foreach (var img in cand[i].l) { courante[i] = img; Essayer(i + 1); }
            }
            Essayer(0);
            for (int i = 0; i < cand.Count; i++) choix.Add((cand[i].c, meilleure[i]));
            return choix;
        }
        foreach (var (c, l) in cand) choix.Add((c, l.Last()));
        return choix;
    }

    // Gris réduits à 64 × 36, centrés et normés (moyenne 0, écart type 1).
    static double[] Empreinte(string fichier)
    {
        try
        {
            using var src = new Bitmap(fichier);
            using var p = new Bitmap(src, 64, 36);
            var v = new double[64 * 36];
            for (int y = 0; y < 36; y++)
                for (int x = 0; x < 64; x++) { var c = p.GetPixel(x, y); v[y * 64 + x] = c.R * .3 + c.G * .59 + c.B * .11; }
            double m = v.Average(), e = Math.Sqrt(v.Average(a => (a - m) * (a - m)));
            if (e < 1e-6) return null;
            for (int i = 0; i < v.Length; i++) v[i] = (v[i] - m) / e;
            return v;
        }
        catch { return null; }
    }

    /* ---------- dessin ---------- */

    sealed class Toile : IDisposable
    {
        public readonly Bitmap Bmp;
        public readonly Graphics G;
        readonly Dictionary<(float, bool), Font> polices = new();
        public Toile(int haut)
        {
            Bmp = new Bitmap(L, haut, PixelFormat.Format24bppRgb);
            G = Graphics.FromImage(Bmp);
            G.SmoothingMode = SmoothingMode.AntiAlias;
            G.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            G.InterpolationMode = InterpolationMode.HighQualityBicubic;
            G.Clear(Fond);
        }
        public Font P(float taille, bool gras = false)
        {
            if (!polices.TryGetValue((taille, gras), out var f))
                polices[(taille, gras)] = f = new Font(gras ? "Segoe UI Semibold" : "Segoe UI", taille, GraphicsUnit.Pixel);
            return f;
        }
        // Texte à gauche (ou à droite de x si droite) ; renvoie la hauteur prise.
        public float Ecrire(string s, float x, float y, float taille, Color c, bool gras = false, bool droite = false, float largeur = 0)
        {
            var f = P(taille, gras);
            using var b = new SolidBrush(c);
            if (largeur > 0)
            {
                // Typographique : pas de marge ajoutée à gauche, même alignement que le reste.
                using var fl = new StringFormat(StringFormat.GenericTypographic);
                var h = G.MeasureString(s, f, new SizeF(largeur, 2000), fl).Height;
                G.DrawString(s, f, b, new RectangleF(x, y, largeur, 2000), fl);
                return h + taille * 0.25f;
            }
            var fmt = new StringFormat(StringFormat.GenericTypographic) { FormatFlags = StringFormatFlags.MeasureTrailingSpaces };
            if (droite) { fmt.Alignment = StringAlignment.Far; G.DrawString(s, f, b, new RectangleF(x - 600, y, 600, taille * 2), fmt); }
            else G.DrawString(s, f, b, x, y, fmt);
            return f.GetHeight();
        }
        public void Trait(float x1, float y, float x2, Color c, float ep = 1)
        {
            using var p = new Pen(c, ep);
            G.DrawLine(p, x1, y, x2, y);
        }
        public void Barre(float x, float y, float l, float h, Color c)
        {
            if (l <= 0) return;
            using var chemin = Images.Arrondi(new RectangleF(x, y, Math.Max(l, h), h), h / 2);
            using var b = new SolidBrush(c);
            G.FillPath(b, chemin);
        }
        public void Image(string fichier, float x, float y, float l, float h)
        {
            try
            {
                using var src = new Bitmap(fichier);
                // Recadrage 16:9 au centre si besoin.
                float ratio = l / h, rs = (float)src.Width / src.Height;
                RectangleF s = rs > ratio ? new RectangleF((src.Width - src.Height * ratio) / 2, 0, src.Height * ratio, src.Height)
                                          : new RectangleF(0, (src.Height - src.Width / ratio) / 2, src.Width, src.Width / ratio);
                using var chemin = Images.Arrondi(new RectangleF(x, y, l, h), 8);
                G.SetClip(chemin);
                G.DrawImage(src, new RectangleF(x, y, l, h), s, GraphicsUnit.Pixel);
                G.ResetClip();
            }
            catch { }
        }
        public void Sauver(string chemin, int haut)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(chemin));
            if (haut >= Bmp.Height) { Bmp.Save(chemin, ImageFormat.Png); return; }
            using var coupe = Bmp.Clone(new Rectangle(0, 0, L, haut), Bmp.PixelFormat);
            coupe.Save(chemin, ImageFormat.Png);
        }
        public void Dispose() { foreach (var f in polices.Values) f.Dispose(); G.Dispose(); Bmp.Dispose(); }
    }

    // En-tête commun : sur-titre, titre, phrase. Renvoie le y suivant.
    static float Entete(Toile T, List<Chiffres> cs, Chiffres tete)
    {
        float y = 40;
        T.Ecrire("AUTOMATED PERFORMANCE TEST", M, y, 15, T3, true);
        y += 26;
        // Titre sur une ligne : au-delà de ce qui tient, « N runners compared » (les noms sont dans le tableau).
        var titre = Titre(cs);
        if (T.G.MeasureString(titre, T.P(40, true)).Width > L - 2 * M) titre = $"{cs.Count} runners compared, fastest: {tete.Nom}";
        T.Ecrire(titre, M, y, 40, T1, true);
        y += 60;
        y += T.Ecrire(Phrase(cs, tete), M, y, 21, T1, largeur: L - 2 * M);
        return y + 20;
    }

    // Rangée de captures avec le nom de la variante dessous. Renvoie le y suivant.
    static float Captures(Toile T, List<(Chiffres c, string img)> caps, float y, float hautMax)
    {
        if (caps.Count == 0) return y;
        T.Ecrire("Screenshots taken during the test runs (standing still)", M, y, 15, T3);
        y += 26;
        int n = caps.Count;
        // Toute la largeur ; si la hauteur manque, l'image est recadrée au centre (plus panoramique).
        float l = (L - 2 * M - (n - 1) * 16f) / n, h = Math.Min(l * 9 / 16, hautMax);
        float x = M;
        foreach (var (c, img) in caps)
        {
            T.Image(img, x, y, l, h);
            T.Ecrire(c.Nom, x, y + h + 10, 17, T1, true);
            x += l + 16;
        }
        return y + h + 10 + 30;
    }

    /* ---------- image courte ---------- */

    static void Courte(ResultatTest t, List<Chiffres> cs, Chiffres tete, List<(Chiffres c, string img)> caps, string chemin)
    {
        // Une ligne par runner mesuré, sans limite : l'image grandit au-delà de cinq.
        int lignes = cs.Count;
        int H = 900 + Math.Max(0, lignes - 5) * 52;
        using var T = new Toile(H);
        float y = Entete(T, cs, tete);
        float hautTableau = 48 + lignes * 52, bas = 200;
        y = Captures(T, caps, y + 4, Math.Min(280, H - y - 26 - 40 - hautTableau - bas));

        // Tableau : barre = fps moyens sur tout le test ; colonnes chiffrées à droite.
        float xBarre = 380, lBarre = 520, cMoy = xBarre + lBarre + 96;
        float[] col = { 1150, 1290, 1420, L - M };
        y += 6;
        T.Ecrire("Average fps (whole test)", xBarre, y, 15, T3, true);
        T.Ecrire("Standing", col[0], y, 15, T3, true, droite: true);
        T.Ecrire("Walking", col[1], y, 15, T3, true, droite: true);
        T.Ecrire("5% low", col[2], y, 15, T3, true, droite: true);
        T.Ecrire("Time < 30 fps", col[3], y, 15, T3, true, droite: true);
        y += 30;
        T.Trait(M, y, L - M, Filet);
        y += 12;
        double max = Math.Max(30, cs.Max(c => c.Moy ?? 0) * 1.08);
        foreach (var c in cs.Take(lignes))
        {
            bool premier = c == tete;
            T.Ecrire(c.Nom, M, y + 8, 19, premier ? T1 : T2, premier);
            T.Barre(xBarre, y + 15, lBarre, 10, Piste);
            T.Barre(xBarre, y + 15, (float)(lBarre * Math.Min(1, (c.Moy ?? 0) / max)), 10, premier ? Accent : BarreAutre);
            T.Ecrire(F1(c.Moy), cMoy, y + 2, 26, premier ? T1 : T2, true, droite: true);
            T.Ecrire(F1(c.MoyImm), col[0], y + 6, 20, T2, droite: true);
            T.Ecrire(F1(c.MoyMar), col[1], y + 6, 20, T2, droite: true);
            T.Ecrire(c.P5?.ToString(Inv) ?? "—", col[2], y + 6, 20, T2, droite: true);
            T.Ecrire(c.Sous30 != null ? $"{c.Sous30} %" : "—", col[3], y + 6, 20, T2, droite: true);
            y += 52;
        }
        y += 8;
        T.Ecrire("All numbers are base fps (before frame generation), averaged over every second measured. 5% low: 95% of the seconds were above it.", M, y, 15, T3);
        y += 34;
        T.Trait(M, y, L - M, Filet);
        y += 14;
        T.Ecrire("HOW IT WAS TESTED", M, y, 15, T3, true);
        y += 24;
        y += T.Ecrire(Methode(t, cs), M, y, 17, T2, largeur: L - 2 * M);
        T.Ecrire(Pied(t), M, Math.Max(y + 12, H - 40), 15, T3);
        T.Sauver(chemin, H);
    }

    /* ---------- image complète ---------- */

    // Une ligne du tableau : libellé, valeur affichée par variante, valeur pour comparer,
    // sens (+1 plus haut = mieux, -1 plus bas = mieux, 0 = pas de « meilleur »).
    sealed record Ligne(string Libelle, Func<Chiffres, string> Texte, Func<Chiffres, double?> Valeur, int Sens);

    static readonly (string section, Ligne[] lignes)[] Tableau =
    {
        ("SMOOTHNESS (BASE FPS)", new[]
        {
            new Ligne("Average fps, whole test", c => F1(c.Moy), c => c.Moy, +1),
            new Ligne("Average fps, standing still", c => F1(c.MoyImm), c => c.MoyImm, +1),
            new Ligne("Average fps, walking", c => F1(c.MoyMar), c => c.MoyMar, +1),
            new Ligne("5% low", c => c.P5 != null ? $"{c.P5}" : "—", c => c.P5, +1),
            new Ligne("Lowest second", c => F0(c.Min), c => c.Min, +1),
            new Ligne("Time under 30 fps", c => c.Sous30 != null ? $"{c.Sous30} %" : "—", c => c.Sous30, -1),
        }),
        ("MEMORY (PEAK)", new[]
        {
            new Ligne("RAM used by the game", c => c.RamJeuGo != null ? $"{F1(c.RamJeuGo)} GB" : "—", c => c.RamJeuGo, -1),
            new Ligne("RAM used by the whole PC", c => c.RamPcGo != null ? $"{F1(c.RamPcGo)} GB" : "—", c => c.RamPcGo, -1),
            new Ligne("Video memory", c => c.VramGo != null ? $"{F1(c.VramGo)} GB" : "—", c => c.VramGo, -1),
        }),
        ("PROCESSOR (MEDIAN)", new[]
        {
            new Ligne("CPU used by the game", c => c.CpuJeu != null ? $"{F0(c.CpuJeu)} %" : "—", c => c.CpuJeu, -1),
            new Ligne("CPU used by the whole PC", c => c.CpuTotal != null ? $"{F0(c.CpuTotal)} %" : "—", c => c.CpuTotal, -1),
            new Ligne("Busiest core", c => c.CoeurMax != null ? $"{F0(c.CoeurMax)} %" : "—", c => c.CoeurMax, -1),
        }),
        ("GRAPHICS CARD", new[]
        {
            new Ligne("GPU load (median)", c => c.Gpu != null ? $"{F0(c.Gpu)} %" : "—", c => c.Gpu, 0),
            new Ligne("Power draw (median)", c => c.Watts != null ? $"{F0(c.Watts)} W" : "—", c => c.Watts, -1),
            new Ligne("Fps per 100 W", c => c.FpsParWatt != null ? F1(c.FpsParWatt * 100) : "—", c => c.FpsParWatt, +1),
            new Ligne("Peak temperature", c => c.Temp != null ? $"{F0(c.Temp)} °C" : "—", c => c.Temp, -1),
        }),
        ("LOADING", new[]
        {
            new Ligne("Save loaded, best run", c => c.ChargementS != null ? $"{F0(c.ChargementS)} s" : "—", c => c.ChargementS, -1),
        }),
    };

    // Points forts du premier : seulement les écarts nets avec le meilleur des autres.
    static List<(string libelle, string valeur, string ecart)> PointsForts(List<Chiffres> cs, Chiffres tete)
    {
        var l = new List<(string, string, string)>();
        var autres = cs.Where(c => c != tete).ToList();
        if (autres.Count == 0) return l;
        void Tester(string libelle, Func<Chiffres, double?> f, int sens, double seuil, Func<double, string> valeur, Func<double, string, string> ecart)
        {
            var v = f(tete);
            var meilleurAutre = autres.Where(c => f(c) != null).OrderBy(c => sens * -f(c).Value).FirstOrDefault();
            if (v == null || meilleurAutre == null) return;
            double d = (v.Value - f(meilleurAutre).Value) * sens;
            if (d >= seuil) l.Add((libelle, valeur(v.Value), ecart(d, meilleurAutre.V.Etiquette)));
        }
        Tester("Average fps", c => c.Moy, +1, 2, v => F1(v), (d, n) => $"+{F1(d)} vs {n}");
        Tester("5% low", c => c.P5, +1, 2, v => $"{v:0} fps", (d, n) => $"+{d:0} fps vs {n}");
        Tester("RAM used by the game", c => c.RamJeuGo, -1, 0.5, v => $"{F1(v)} GB", (d, n) => $"{F1(d)} GB less than {n}");
        Tester("RAM used by the whole PC", c => c.RamPcGo, -1, 0.5, v => $"{F1(v)} GB", (d, n) => $"{F1(d)} GB less than {n}");
        Tester("CPU used by the game", c => c.CpuJeu, -1, 5, v => $"{v:0} %", (d, n) => $"{d:0} points less than {n}");
        Tester("Time under 30 fps", c => c.Sous30, -1, 3, v => $"{v:0} %", (d, n) => $"{d:0} points less than {n}");
        Tester("Power draw", c => c.Watts, -1, 5, v => $"{v:0} W", (d, n) => $"{d:0} W less than {n}");
        return l.Take(5).ToList();
    }

    static void Complete(ResultatTest t, List<Chiffres> cs, Chiffres tete, List<(Chiffres c, string img)> caps, string chemin)
    {
        using var T = new Toile(3000 + (cs.Count - 1) / 5 * 1600);
        float y = Entete(T, cs, tete);
        y = Captures(T, caps, y + 4, 276);

        // Points forts du premier.
        var forts = PointsForts(cs, tete);
        if (forts.Count > 0)
        {
            T.Trait(M, y, L - M, Filet);
            y += 16;
            T.Ecrire($"WHERE {tete.V.Etiquette.ToUpperInvariant()} STANDS OUT", M, y, 15, T3, true);
            y += 34;
            float l = (L - 2 * M - (forts.Count - 1) * 24f) / forts.Count, x = M;
            foreach (var (libelle, valeur, ecart) in forts)
            {
                T.Ecrire(libelle, x, y, 16, T2);
                T.Ecrire(valeur, x, y + 24, 40, T1, true);
                T.Ecrire(ecart, x, y + 82, 17, Accent, largeur: l);
                x += l + 24;
            }
            y += 130;
        }

        // Cinq runners par tableau ; au-delà, les tableaux suivants s'empilent dessous.
        for (int d0 = 0; d0 < cs.Count; d0 += 5)
        {
            var bloc = cs.Skip(d0).Take(5).ToList();
            // Tableau de toutes les mesures, une colonne par variante.
            int n = bloc.Count;
            float xLib = M, xCol0 = 600, lc = (L - M - xCol0) / n;
            T.Trait(M, y, L - M, Filet);
            y += 18;
            T.Ecrire("ALL MEASUREMENTS", M, y, 15, T3, true);
            for (int i = 0; i < n; i++)
            {
                var c = bloc[i];
                float xd = xCol0 + lc * (i + 1);
                T.Ecrire(c.Nom, xd, y - 2, 17, c == tete ? T1 : T2, true, droite: true);
                if (c == tete) { var w = T.G.MeasureString(c.Nom, T.P(17, true)).Width; T.Trait(xd - w + 4, y + 26, xd, Accent, 2); }
            }
            y += 34;
            foreach (var (section, lignes) in Tableau)
            {
                y += 14;
                T.Ecrire(section, xLib, y, 14, T3, true);
                y += 26;
                foreach (var ln in lignes)
                {
                    var vals = bloc.Select(ln.Valeur).ToList();
                    double? best = ln.Sens == 0 || vals.Count(v => v != null) < 2 ? null
                        : ln.Sens > 0 ? vals.Where(v => v != null).Max() : vals.Where(v => v != null).Min();
                    T.Trait(M, y, L - M, Filet);
                    T.Ecrire(ln.Libelle, xLib, y + 9, 17, T2);
                    for (int i = 0; i < n; i++)
                    {
                        bool meilleur = best != null && vals[i] != null && Math.Abs(vals[i].Value - best.Value) < 1e-9;
                        T.Ecrire(ln.Texte(bloc[i]), xCol0 + lc * (i + 1), y + 8, 18, meilleur ? T1 : T2, meilleur, droite: true);
                    }
                    y += 38;
                }
            }
            y += 24;
        }
        y += 16;
        T.Ecrire("Brighter value = best of the row. Fps are base fps (before frame generation), averaged over every second measured; 5% low: 95% of the seconds were above it.",
            M, y, 15, T3, largeur: L - 2 * M);
        y += 30;

        T.Trait(M, y, L - M, Filet);
        y += 16;
        T.Ecrire("HOW IT WAS TESTED", M, y, 15, T3, true);
        y += 26;
        var reglages = t.Type == "runners" ? "same in-game settings for every version" : "only the settings named in each version change";
        y += T.Ecrire(Methode(t, cs) + $" Same PC, {reglages}; seconds when the game was not in the foreground are left out. "
            + "Memory: highest value seen. Processor, GPU load and power: median.", M, y, 17, T2, largeur: L - 2 * M);
        y += 24;
        T.Ecrire(Pied(t), M, y, 15, T3);
        y += 48;
        T.Sauver(chemin, (int)y);
    }
}
