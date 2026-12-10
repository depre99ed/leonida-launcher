namespace Leonida;

// Caches d'un runner (dossier « cache » de son installation) : combien ils pèsent, et leur suppression.
//   « shaders » : cache\shaders, cache\pipelines et cache\dstorage (le moteur les recompile au prochain lancement : long, avec des saccades).
//   « autres »  : tout le reste de cache\ (ex. images compilées), refait tout seul et vite.
// Ne touche JAMAIS qu'au contenu de ce dossier « cache » : pas aux sauvegardes (data), ni aux réglages (.ini), ni à la musique,
// qui sont à côté et non dedans. Le dossier doit s'appeler « cache », ne pas être un lien, et ne contenir ni le programme,
// ni les données, ni le jeu du runner.
static class Caches
{
    static readonly string[] DossiersShaders = { "shaders", "pipelines", "dstorage" };

    public static bool EstShaders(string nom) => DossiersShaders.Contains(nom, StringComparer.OrdinalIgnoreCase);

    // Le type de cache d'une entrée de cache\ : « shaders » ou « autres ».
    public static string TypeDe(string nom) => EstShaders(nom) ? "shaders" : "autres";

    // Dossier de cache du runner (sans joker), ou null s'il n'en a pas.
    public static string Dossier(Manifeste r)
    {
        string d;
        try { d = Shaders.DossierCache(r); } catch { return null; }
        if (string.IsNullOrWhiteSpace(d) || d.Contains('*')) return null;
        try { return Path.GetFullPath(d).TrimEnd('\\', '/'); } catch { return null; }
    }

    // Raison pour laquelle on refuse de supprimer dans ce dossier (null : il est sûr).
    public static string Refus(Manifeste r, string dossier)
    {
        if (string.IsNullOrEmpty(dossier)) return Langue.T("Ce runner n'a pas de dossier de cache connu.", "This runner has no known cache folder.");
        if (!string.Equals(Path.GetFileName(dossier), "cache", StringComparison.OrdinalIgnoreCase))
            return Langue.T("Ce dossier ne s'appelle pas « cache » : par prudence, rien n'est supprimé.", "This folder is not named “cache”: to be safe, nothing is deleted.");
        var racine = Path.GetPathRoot(dossier)?.TrimEnd('\\', '/');
        if (string.Equals(racine, dossier, StringComparison.OrdinalIgnoreCase))
            return Langue.T("Dossier de cache invalide.", "Invalid cache folder.");
        try
        {
            if (Directory.Exists(dossier) && new DirectoryInfo(dossier).Attributes.HasFlag(FileAttributes.ReparsePoint))
                return Langue.T("Le dossier de cache est un lien : par prudence, rien n'est supprimé.", "The cache folder is a link: to be safe, nothing is deleted.");
        }
        catch { }
        // Ce qu'il ne doit jamais contenir : le programme, les données (sauvegardes) et le jeu.
        foreach (var protege in new[] { r.X(r.Exe), r.Test?.Donnees == null ? null : r.X(r.Test.Donnees), r.DossierDuJeu() })
        {
            if (string.IsNullOrWhiteSpace(protege) || protege.Contains('*')) continue;
            string p;
            try { p = Path.GetFullPath(protege).TrimEnd('\\', '/'); } catch { continue; }
            if (EstDans(p, dossier))
                return Langue.T("Ce dossier de cache contient les fichiers du runner ou ses données : rien n'est supprimé.", "This cache folder holds the runner's files or data: nothing is deleted.");
        }
        return null;
    }

    static bool EstDans(string chemin, string dossier) =>
        string.Equals(chemin, dossier, StringComparison.OrdinalIgnoreCase) || chemin.StartsWith(dossier + "\\", StringComparison.OrdinalIgnoreCase);

    static readonly EnumerationOptions Parcours = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        ReturnSpecialDirectories = false,
        AttributesToSkip = FileAttributes.ReparsePoint,   // on ne suit jamais un lien : il n'est ni compté ni suivi
    };

    // (octets, fichiers) d'un dossier ou d'un fichier.
    public static (long octets, long fichiers) Compter(FileSystemInfo e, CancellationToken ct)
    {
        if (e.Attributes.HasFlag(FileAttributes.ReparsePoint)) return (0, 0);
        if (e is FileInfo f) return (f.Length, 1);
        long o = 0, n = 0;
        try
        {
            foreach (var fi in ((DirectoryInfo)e).EnumerateFiles("*", Parcours))
            {
                o += fi.Length;
                n++;
                if ((n & 1023) == 0) ct.ThrowIfCancellationRequested();
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { }
        return (o, n);
    }

    // Poids des deux caches, calculé en lisant seulement les tailles (rien n'est ouvert ni modifié).
    // Les sous-dossiers sont comptés en parallèle (ils contiennent des dizaines de milliers de fichiers).
    public static object Mesurer(Manifeste r, CancellationToken ct = default)
    {
        var d = Dossier(r);
        var refus = d == null ? Langue.T("Pas de dossier de cache connu.", "No known cache folder.") : Refus(r, d);
        if (d == null || !Directory.Exists(d))
            return new { runner = r.Id, dossier = d, existe = false, supprimable = false, shaders = 0L, autres = 0L, fichiersShaders = 0L, fichiersAutres = 0L, raison = refus };
        long sh = 0, au = 0, fsh = 0, fau = 0;
        var entrees = new DirectoryInfo(d).GetFileSystemInfos();
        Parallel.ForEach(entrees, new ParallelOptions { CancellationToken = ct, MaxDegreeOfParallelism = 4 }, e =>
        {
            var (o, n) = Compter(e, ct);
            if (EstShaders(e.Name)) { Interlocked.Add(ref sh, o); Interlocked.Add(ref fsh, n); }
            else { Interlocked.Add(ref au, o); Interlocked.Add(ref fau, n); }
        });
        return new { runner = r.Id, dossier = d, existe = true, supprimable = refus == null, shaders = sh, autres = au, fichiersShaders = fsh, fichiersAutres = fau, raison = refus };
    }

    // Supprime un type de cache (définitivement : plusieurs Go et des dizaines de milliers de fichiers, la corbeille serait très lente).
    // Retourne ce qui a été libéré ; les fichiers verrouillés par un autre programme sont comptés dans « echecs » et laissés.
    public static object Supprimer(Hote h, Manifeste r, string type, CancellationToken ct = default)
    {
        if (type != "shaders" && type != "autres") throw new InvalidDataException(Langue.T("Type de cache inconnu.", "Unknown cache type."));
        if (Garde.JeuEnCours(h.Runners) || h.Banc.Actif || h.PreparationEnCours)
            throw new InvalidOperationException(Langue.T("Ferme le jeu (et attends la fin des tests ou de la préparation des shaders) avant de supprimer un cache.",
                "Close the game (and wait for tests or shader preparation to finish) before deleting a cache."));
        var d = Dossier(r);
        var refus = Refus(r, d);
        if (refus != null) throw new InvalidOperationException(refus);
        if (!Directory.Exists(d)) return new { runner = r.Id, type, liberes = 0L, fichiers = 0L, echecs = 0 };

        long liberes = 0, fichiers = 0;
        int echecs = 0;
        foreach (var e in new DirectoryInfo(d).GetFileSystemInfos())
        {
            ct.ThrowIfCancellationRequested();
            if (TypeDe(e.Name) != type) continue;
            if (e.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                // Un lien dans le cache : on retire le lien lui-même, jamais ce vers quoi il pointe.
                try { if (e is DirectoryInfo dl) dl.Delete(false); else e.Delete(); } catch { echecs++; }
                continue;
            }
            if (e is FileInfo f)
            {
                var taille = f.Length;   // avant la suppression : après, le fichier n'existe plus
                if (EffacerFichier(f)) { liberes += taille; fichiers++; } else echecs++;
                continue;
            }
            ViderDossier((DirectoryInfo)e, ref liberes, ref fichiers, ref echecs, ct);
        }
        Journal.Ecrire($"Cache « {type} » supprimé pour {r.Id} : {liberes / 1048576} Mo, {fichiers} fichiers, {echecs} échec(s) : {d}");
        return new { runner = r.Id, type, liberes, fichiers, echecs };
    }

    static bool EffacerFichier(FileInfo f)
    {
        try { f.Delete(); return true; }
        catch (UnauthorizedAccessException)
        {
            try { f.Attributes = FileAttributes.Normal; f.Delete(); return true; } catch { return false; }
        }
        catch { return false; }
    }

    // Efface le contenu puis le dossier. Les liens sont retirés sans être suivis.
    static void ViderDossier(DirectoryInfo d, ref long liberes, ref long fichiers, ref int echecs, CancellationToken ct)
    {
        try
        {
            foreach (var f in d.EnumerateFiles())
            {
                ct.ThrowIfCancellationRequested();
                if (f.Attributes.HasFlag(FileAttributes.ReparsePoint)) { try { f.Delete(); } catch { echecs++; } continue; }
                var taille = f.Length;
                if (EffacerFichier(f)) { liberes += taille; fichiers++; } else echecs++;
            }
            foreach (var s in d.EnumerateDirectories())
            {
                ct.ThrowIfCancellationRequested();
                if (s.Attributes.HasFlag(FileAttributes.ReparsePoint)) { try { s.Delete(false); } catch { echecs++; } continue; }
                ViderDossier(s, ref liberes, ref fichiers, ref echecs, ct);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch { echecs++; }
        try { d.Delete(false); } catch { }   // reste s'il contient encore un fichier verrouillé
    }
}
