using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Leonida;

// Import de sauvegardes venues d'autres runners ou launchers (lecture seule sur les sources).

sealed class SourceSauv
{
    public string Libelle, Donnees, Origine;
}

// Une sauvegarde proposée : la meilleure version trouvée pour un emplacement.
sealed class CandidatSauv
{
    public string Id, Conteneur, Genre, Titre, EnregistreLe, SourceLibelle, SourceChemin, Etat;
    public long Version, Taille;
    public bool Coche;
    public int Autres;                        // même emplacement trouvé dans d'autres sources
    [JsonIgnore] public VersionJeu V;
    [JsonIgnore] public SourceSauv Source;
    [JsonIgnore] public string Empreinte;
    [JsonIgnore] public DateTime Heure;
}

sealed class ApercuImport
{
    public string Id;
    public int Sources;
    public bool Stockage;                     // des fichiers de stockage (GA411_…) sont disponibles
    public bool SansCible;                    // aucun runner de destination pour l'instant (guide du premier lancement) : tout est « nouveau »
    public List<CandidatSauv> Elements = new();
    [JsonIgnore] public string Temp;          // dossier d'extraction d'un .zip, à effacer ensuite
    [JsonIgnore] public string DonneesCible;
}

static class ImportSauv
{
    const long LimiteOctets = 128L * 1024 * 1024;
    const int LimiteFichiers = 4096;
    static readonly Regex RxStorage = new(@"^GA[48]11_", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    static string Temp => Path.Combine(Dossiers.Donnees, "temp-import");

    // ------------------------------------------------------------------ recherche automatique
    static string Libelle(string donnees)
    {
        var d = new DirectoryInfo(donnees);
        var n = d;
        if (d.Name.Equals("data", StringComparison.OrdinalIgnoreCase) && d.Parent != null)
        {
            n = d.Parent;
            if (n.Name.Equals("Larp", StringComparison.OrdinalIgnoreCase) && n.Parent != null) n = n.Parent;
        }
        return n.Name;
    }

    // Dossiers connus de runners et de launchers, plus un parcours borné des dossiers de jeux.
    public static List<SourceSauv> Chercher(IEnumerable<Manifeste> runners, string cible, CancellationToken ct)
    {
        var chrono = Stopwatch.StartNew();
        var limite = TimeSpan.FromSeconds(8);
        var vus = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var res = new List<SourceSauv>();
        string cibleComplete = null;
        try { cibleComplete = cible == null ? null : Path.GetFullPath(cible).TrimEnd('\\'); } catch { }

        void Essayer(string chemin, string libelle)
        {
            if (string.IsNullOrWhiteSpace(chemin)) return;
            string plein;
            try { plein = Path.GetFullPath(Environment.ExpandEnvironmentVariables(chemin.Trim().Trim('"'))).TrimEnd('\\'); } catch { return; }
            if (!vus.Add(plein)) return;
            if (cibleComplete != null && string.Equals(plein, cibleComplete, StringComparison.OrdinalIgnoreCase)) return;
            if (!Directory.Exists(plein) || !FormatSauv.ADesConteneurs(plein)) return;
            res.Add(new SourceSauv { Donnees = plein, Libelle = libelle ?? Libelle(plein), Origine = plein });
        }
        // Un dossier peut être le dossier de données lui-même ou un dossier d'installation qui le contient.
        void EssayerBase(string racine, string libelle = null)
        {
            if (string.IsNullOrWhiteSpace(racine)) return;
            Essayer(racine, libelle);
            Essayer(Path.Combine(racine, "data"), libelle);
            Essayer(Path.Combine(racine, "Larp", "data"), libelle);
        }

        var local = Environment.GetEnvironmentVariable("LOCALAPPDATA");
        var roaming = Environment.GetEnvironmentVariable("APPDATA");
        if (!string.IsNullOrEmpty(local))
            foreach (var n in new[] { "larp", "victory", "darner", "revictory", "leonida", "kelvaroq", @"Vertex\App", "victory-scarlett", "VIctoryBogdy", "CNF-Larp", "CNF-Larp-Community", "CNF-Larp-AMD", "Ignition" })
                Essayer(Path.Combine(local, n, "data"), null);
        if (!string.IsNullOrEmpty(roaming))
            foreach (var n in new[] { "Causeway", "GimzzyLarp" })
                Essayer(Path.Combine(roaming, n, "data"), null);
        foreach (var v in new[] { "LARP_DATA_DIR", "VICTORY_DATA_DIR", "DARNER_DATA_DIR" })
            Essayer(Environment.GetEnvironmentVariable(v), null);
        foreach (var v in new[] { "VICTORY_HOME", "DARNER_HOME" })
            EssayerBase(Environment.GetEnvironmentVariable(v));
        try
        {
            var dossiers = Path.Combine(local ?? "", "darner", "folders.txt");
            if (!string.IsNullOrEmpty(local) && File.Exists(dossiers))
                foreach (var l in File.ReadLines(dossiers).Take(200)) EssayerBase(l);
        }
        catch { }
        foreach (var racine in new[] { local, roaming })
        {
            if (string.IsNullOrEmpty(racine) || !Directory.Exists(racine)) continue;
            try
            {
                foreach (var d in Directory.EnumerateDirectories(racine))
                    if (Path.GetFileName(d).Contains("larp", StringComparison.OrdinalIgnoreCase)) EssayerBase(d);
            }
            catch { }
        }
        foreach (var r in runners ?? Array.Empty<Manifeste>())
        {
            var d = Sauv.DossierDonnees(r);
            if (d != null) Essayer(d, r.Nom);
        }

        // Parcours borné : dossiers de jeux courants, quatre niveaux, 6000 dossiers, 8 secondes.
        var racines = new List<string>();
        try { foreach (var dr in DriveInfo.GetDrives()) if (dr.DriveType == DriveType.Fixed && dr.IsReady) racines.Add(Path.Combine(dr.Name, "Games")); } catch { }
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        racines.Add(Path.Combine(profil, "Downloads"));
        racines.Add(Path.Combine(profil, "Desktop"));
        var aSauter = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "data", "cache", "saves", FormatSauv.Jeu, "storage", "logs", "$RECYCLE.BIN", "System Volume Information", ".git", "node_modules", "shaders" };
        int visites = 0;
        foreach (var racine in racines)
        {
            if (!Directory.Exists(racine)) continue;
            var file = new Queue<(string dossier, int profondeur)>();
            file.Enqueue((racine, 0));
            while (file.Count > 0 && visites < 6000 && chrono.Elapsed < limite && !ct.IsCancellationRequested)
            {
                var (d, p) = file.Dequeue();
                visites++;
                EssayerBase(d);
                foreach (var exe in new[] { "larp.exe", "T2sDaddy.exe", "victory.exe", "darner.exe" })
                    if (File.Exists(Path.Combine(d, exe)))
                    {
                        var parent = Directory.GetParent(d)?.FullName;
                        if (parent != null) EssayerBase(parent);
                    }
                if (p >= 4) continue;
                try
                {
                    foreach (var s in Directory.EnumerateDirectories(d))
                    {
                        var n = Path.GetFileName(s);
                        if (aSauter.Contains(n)) continue;
                        try { if ((File.GetAttributes(s) & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0) continue; } catch { continue; }
                        file.Enqueue((s, p + 1));
                    }
                }
                catch { }
            }
        }
        return res;
    }

    // Dossier ou .zip choisi par l'utilisateur.
    public static List<SourceSauv> Depuis(string chemin, out string temp)
    {
        temp = null;
        if (string.IsNullOrWhiteSpace(chemin)) throw new InvalidDataException("Rien n'est choisi.");
        if (File.Exists(chemin))
        {
            if (!chemin.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Choisis un dossier ou un fichier .zip.");
            temp = ExtraireZip(chemin);
            return new List<SourceSauv> { new SourceSauv { Donnees = temp, Libelle = Path.GetFileNameWithoutExtension(chemin), Origine = chemin } };
        }
        if (!Directory.Exists(chemin)) throw new FileNotFoundException("Introuvable : " + chemin);
        var donnees = TrouverDonnees(chemin) ?? throw new InvalidDataException("Aucune sauvegarde du jeu dans ce dossier.");
        return new List<SourceSauv> { new SourceSauv { Donnees = donnees, Libelle = Libelle(donnees), Origine = chemin } };
    }

    static string TrouverDonnees(string chemin)
    {
        chemin = Path.GetFullPath(chemin).TrimEnd('\\');
        var candidats = new List<string> { chemin, Path.Combine(chemin, "data"), Path.Combine(chemin, "Larp", "data") };
        var nom = Path.GetFileName(chemin);
        var parent = Directory.GetParent(chemin)?.FullName;
        if (parent != null && nom.Equals("saves", StringComparison.OrdinalIgnoreCase)) candidats.Add(Directory.GetParent(parent)?.FullName);
        if (parent != null && nom.Equals(FormatSauv.Jeu, StringComparison.OrdinalIgnoreCase)) candidats.Add(parent);
        foreach (var c in candidats)
            if (!string.IsNullOrEmpty(c) && FormatSauv.ADesConteneurs(c)) return c;
        // Plus bas dans le dossier (trois niveaux au plus).
        var file = new Queue<(string, int)>();
        file.Enqueue((chemin, 0));
        int visites = 0;
        while (file.Count > 0 && visites++ < 3000)
        {
            var (d, p) = file.Dequeue();
            if (Directory.Exists(Path.Combine(d, FormatSauv.Jeu, "saves")) && FormatSauv.ADesConteneurs(d)) return d;
            if (p >= 3) continue;
            try { foreach (var s in Directory.EnumerateDirectories(d)) file.Enqueue((s, p + 1)); } catch { }
        }
        return null;
    }

    // ------------------------------------------------------------------ .zip
    static string ExtraireZip(string zip)
    {
        NettoyerTemp();
        using var a = ZipFile.OpenRead(zip);
        if (a.Entries.Count > LimiteFichiers) throw new InvalidDataException("Archive refusée : plus de 4096 fichiers.");
        string prefixe = null;
        foreach (var e in a.Entries)
        {
            var n = e.FullName.Replace('\\', '/');
            int i = n.IndexOf(FormatSauv.Jeu + "/saves/", StringComparison.OrdinalIgnoreCase);
            if (i >= 0 && (i == 0 || n[i - 1] == '/')) { prefixe = n[..(i + FormatSauv.Jeu.Length + 1)]; break; }
        }
        if (prefixe == null)
        {
            var rx = new Regex(@"(^|/)(saves/)[^/]+/[^/]+/[^/]+~[0-9a-fA-F]{16}/", RegexOptions.IgnoreCase);
            foreach (var e in a.Entries)
            {
                var m = rx.Match(e.FullName.Replace('\\', '/'));
                if (m.Success) { prefixe = e.FullName.Replace('\\', '/')[..m.Groups[2].Index]; break; }
            }
        }
        if (prefixe == null) throw new InvalidDataException("Aucune sauvegarde du jeu dans cette archive.");

        var racine = Path.Combine(Temp, Guid.NewGuid().ToString("N"));
        var donnees = Path.Combine(racine, FormatSauv.Jeu);
        Directory.CreateDirectory(donnees);
        var base1 = Path.GetFullPath(donnees) + "\\";
        long total = 0;
        try
        {
            foreach (var e in a.Entries)
            {
                if (string.IsNullOrEmpty(e.Name)) continue;                    // dossier
                var n = e.FullName.Replace('\\', '/');
                if (!n.StartsWith(prefixe, StringComparison.OrdinalIgnoreCase)) continue;
                var rel = n[prefixe.Length..];
                bool saves = rel.StartsWith("saves/", StringComparison.OrdinalIgnoreCase);
                bool storage = rel.StartsWith("storage/", StringComparison.OrdinalIgnoreCase);
                if (!saves && !storage) continue;
                var segments = rel.Split('/');
                if (segments.Any(s => s == ".." || s.Contains(':'))) throw new InvalidDataException("Archive refusée : chemin suspect.");
                if (storage && !StockageAutorise(segments)) continue;
                var dest = Path.GetFullPath(Path.Combine(donnees, string.Join("\\", segments)));
                if (!dest.StartsWith(base1, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Archive refusée : chemin suspect.");
                total += e.Length;
                if (total > LimiteOctets) throw new InvalidDataException("Archive refusée : plus de 128 Mio.");
                Directory.CreateDirectory(Path.GetDirectoryName(dest));
                using var src = e.Open();
                using var dst = new FileStream(dest, FileMode.Create, FileAccess.Write, FileShare.None);
                var tampon = new byte[81920];
                long ecrit = 0;
                int lu;
                while ((lu = src.Read(tampon, 0, tampon.Length)) > 0)
                {
                    ecrit += lu;
                    if (ecrit > e.Length + 1024 || ecrit > LimiteOctets) throw new InvalidDataException("Archive refusée : taille incohérente.");
                    dst.Write(tampon, 0, lu);
                }
            }
            if (!FormatSauv.ADesConteneurs(racine)) throw new InvalidDataException("Aucune sauvegarde du jeu dans cette archive.");
        }
        catch
        {
            try { Directory.Delete(racine, true); } catch { }
            throw;
        }
        return racine;
    }

    static void NettoyerTemp()
    {
        try
        {
            if (!Directory.Exists(Temp)) return;
            foreach (var d in Directory.EnumerateDirectories(Temp))
                if ((DateTime.UtcNow - Directory.GetCreationTimeUtc(d)).TotalHours > 1) { try { Directory.Delete(d, true); } catch { } }
        }
        catch { }
    }

    public static void EffacerTemp(string temp)
    {
        try { if (!string.IsNullOrEmpty(temp) && Directory.Exists(temp) && temp.StartsWith(Temp, StringComparison.OrdinalIgnoreCase)) Directory.Delete(temp, true); } catch { }
    }

    // storage\ : seulement les fichiers GA411_ / GA811_ ; jamais settings.ini, temp\, settings\ (settings.xml).
    static bool StockageAutorise(string[] segments)
    {
        // segments : storage / … / fichier
        for (int i = 1; i < segments.Length - 1; i++)
            if (segments[i].Equals("temp", StringComparison.OrdinalIgnoreCase) || segments[i].Equals("settings", StringComparison.OrdinalIgnoreCase)) return false;
        var f = segments[^1];
        if (f.Equals("settings.ini", StringComparison.OrdinalIgnoreCase) || f.Equals("settings.xml", StringComparison.OrdinalIgnoreCase)) return false;
        return RxStorage.IsMatch(f);
    }

    // ------------------------------------------------------------------ aperçu
    public static ApercuImport Apercu(Manifeste cible, List<SourceSauv> sources)
    {
        var donneesCible = cible == null ? null : Sauv.DossierDonnees(cible) ?? throw new InvalidOperationException("Dossier de données du runner introuvable.");
        var actuel = new Dictionary<string, (VersionJeu v, string emp, DateTime heure)>();
        foreach (var c in donneesCible == null ? new List<string>() : FormatSauv.Conteneurs(donneesCible))
        {
            try
            {
                var v = FormatSauv.LireVersion(c);
                if (v != null) actuel[v.Nom] = (v, FormatSauv.Empreinte(v.Dossier), v.Heure ?? File.GetLastWriteTimeUtc(Path.Combine(v.Dossier, "manifest")).ToUniversalTime());
            }
            catch { }
        }
        var tous = new List<CandidatSauv>();
        foreach (var s in sources)
            foreach (var c in FormatSauv.Conteneurs(s.Donnees))
            {
                try
                {
                    var v = FormatSauv.LireVersion(c);
                    if (v == null) continue;
                    tous.Add(new CandidatSauv
                    {
                        Conteneur = v.Nom, Genre = FormatSauv.Genre(v.Nom), Titre = v.Titre ?? v.Affiche ?? v.Nom, Version = v.Numero, Taille = v.Taille,
                        SourceLibelle = s.Libelle, SourceChemin = s.Origine, V = v, Source = s,
                        Heure = v.Heure ?? File.GetLastWriteTimeUtc(Path.Combine(v.Dossier, "manifest")).ToUniversalTime(),
                    });
                }
                catch (Exception ex) { Journal.Ecrire(ex, "import : lecture de " + c); }
            }

        var a = new ApercuImport { Id = Guid.NewGuid().ToString("N"), Sources = sources.Count, DonneesCible = donneesCible, SansCible = cible == null };
        int num = 0;
        foreach (var g in tous.GroupBy(x => x.Conteneur))
        {
            // Même emplacement dans plusieurs sources : heure de sauvegarde dans le jeu, puis taille, puis numéro.
            var meilleur = g.OrderByDescending(x => x.Heure).ThenByDescending(x => x.Taille).ThenByDescending(x => x.Version).First();
            meilleur.Autres = g.Count() - 1;
            meilleur.Empreinte = FormatSauv.Empreinte(meilleur.V.Dossier);
            meilleur.EnregistreLe = meilleur.Heure.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            if (!actuel.TryGetValue(g.Key, out var t)) meilleur.Etat = "nouveau";
            else if (t.emp == meilleur.Empreinte) meilleur.Etat = "identique";
            else if (meilleur.Heure > t.heure) meilleur.Etat = "plusrecent";
            else if (meilleur.Heure < t.heure) meilleur.Etat = "plusancien";
            else meilleur.Etat = "different";
            meilleur.Coche = meilleur.Etat is "nouveau" or "plusrecent" && meilleur.Genre != "reglages";
            meilleur.Id = "c" + (++num).ToString(CultureInfo.InvariantCulture);
            a.Elements.Add(meilleur);
        }
        a.Elements = a.Elements.OrderBy(x => FormatSauv.OrdreGenre(x.Genre)).ThenBy(x => x.Titre, StringComparer.CurrentCultureIgnoreCase).ToList();
        a.Stockage = a.Elements.Any(x => Directory.Exists(Path.Combine(x.Source.Donnees, FormatSauv.Jeu, "storage")));
        return a;
    }

    // ------------------------------------------------------------------ application
    static void CopierArbre(string de, string vers)
    {
        if (!Directory.Exists(de)) return;
        Directory.CreateDirectory(vers);
        foreach (var d in Directory.GetDirectories(de, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(vers, Path.GetRelativePath(de, d)));
        foreach (var f in Directory.GetFiles(de, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(vers, Path.GetRelativePath(de, f)), true);
    }

    // Jeu fermé. Sauvegarde du dossier cible dans le coffre, puis une nouvelle version par conteneur choisi.
    public static object Appliquer(Hote h, Manifeste cible, ApercuImport a, ISet<string> ids, bool stockage)
    {
        if (Garde.JeuEnCours(h.Runners)) throw new InvalidOperationException("Le jeu tourne : ferme-le avant d'importer des sauvegardes.");
        if (a == null) throw new InvalidOperationException("Cet aperçu n'est plus valable : relance la recherche.");
        var donnees = Sauv.DossierDonnees(cible) ?? throw new InvalidOperationException("Dossier de données du runner introuvable.");
        var choisis = a.Elements.Where(x => ids.Contains(x.Id)).ToList();
        if (choisis.Count == 0) throw new InvalidOperationException("Rien n'est choisi.");

        var saves = Path.Combine(donnees, FormatSauv.Jeu, "saves");
        var storageCible = Path.Combine(donnees, FormatSauv.Jeu, "storage");
        var importees = new List<object>();
        var echecs = new List<object>();
        int fichiersStockage = 0;
        string sauvegarde = null;

        h.Coffre.SousVerrou(() =>
        {
            // L'état actuel du jeu entre dans le coffre, puis le dossier cible est copié tel quel.
            try { h.Coffre.Balayer(cible, false); } catch (Exception ex) { Journal.Ecrire(ex, "import : coffre"); }
            var cle = Sauv.Cle(donnees);
            sauvegarde = Path.Combine(Sauv.Racine, cle, "_avant-import-" + DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture));
            CopierArbre(saves, Path.Combine(sauvegarde, "saves"));
            var sourcesStockage = stockage ? choisis.Select(x => x.Source).Distinct().ToList() : new List<SourceSauv>();
            if (sourcesStockage.Count > 0) CopierArbre(storageCible, Path.Combine(sauvegarde, "storage"));

            foreach (var c in choisis)
            {
                try
                {
                    var dossierNom = Path.GetFileName(c.V.Conteneur);
                    var parent = ParentCible(donnees, saves, dossierNom, c);
                    var dest = Path.Combine(parent, dossierNom);
                    var n = FormatSauv.EcrireNouvelleVersion(dest, c.V.Dossier, c.Empreinte);
                    h.Coffre.NoterImport(c.Conteneur, n, c.SourceLibelle);
                    importees.Add(new { conteneur = c.Conteneur, titre = c.Titre, version = n });
                    Journal.Ecrire($"Import de sauvegarde : {c.Conteneur} v{c.Version} de « {c.SourceLibelle} » ({c.SourceChemin}) -> v{n} dans {dest}");
                }
                catch (Exception ex)
                {
                    Journal.Ecrire(ex, "import de " + c.Conteneur);
                    echecs.Add(new { conteneur = c.Conteneur, titre = c.Titre, erreur = ex.Message });
                }
            }

            // storage\ : seulement ce qui n'existe pas encore.
            foreach (var s in sourcesStockage)
            {
                var src = Path.Combine(s.Donnees, FormatSauv.Jeu, "storage");
                if (!Directory.Exists(src)) continue;
                try
                {
                    foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
                    {
                        var rel = Path.GetRelativePath(src, f);
                        var segs = ("storage\\" + rel).Split('\\');
                        if (!StockageAutorise(segs)) continue;
                        var dest = Path.Combine(storageCible, rel);
                        if (File.Exists(dest)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(dest));
                        File.Copy(f, dest, false);
                        fichiersStockage++;
                    }
                }
                catch (Exception ex) { Journal.Ecrire(ex, "import du stockage de " + s.Libelle); }
            }
            return null;
        });
        if (fichiersStockage > 0) Journal.Ecrire($"Import de sauvegarde : {fichiersStockage} fichier(s) de stockage copié(s).");
        // Les nouvelles versions entrent dans le coffre, marquées « importée ».
        try { h.Coffre.Balayer(cible, false); } catch (Exception ex) { Journal.Ecrire(ex, "import : coffre"); }
        EffacerTemp(a.Temp);
        a.Temp = null;
        h.Emettre("sauvegardes", new { type = "maj", importees = importees.Count });
        return new { importees, echecs, stockage = fichiersStockage, sauvegarde };
    }

    // Dossier utilisateur\config de la cible où ranger le conteneur : celui qui contient déjà ce conteneur,
    // sinon celui des autres conteneurs de la cible, sinon celui de la source.
    static string ParentCible(string donnees, string saves, string dossierNom, CandidatSauv c)
    {
        var existants = FormatSauv.Conteneurs(donnees);
        var meme = existants.FirstOrDefault(x => Path.GetFileName(x).Equals(dossierNom, StringComparison.OrdinalIgnoreCase));
        if (meme != null) return Path.GetDirectoryName(meme);
        var recent = existants.OrderByDescending(x => Directory.GetLastWriteTimeUtc(x)).FirstOrDefault();
        if (recent != null) return Path.GetDirectoryName(recent);
        var srcSaves = Path.Combine(c.Source.Donnees, FormatSauv.Jeu, "saves");
        return Path.Combine(saves, Path.GetRelativePath(srcSaves, Path.GetDirectoryName(c.V.Conteneur)));
    }
}
