using System.Diagnostics;
using System.Globalization;

namespace Leonida;

// « Fichiers complets ? » : contrôle de structure du dossier du jeu, sans connaître la liste de ses fichiers.
// On ne vérifie que ce qui trahit une copie incomplète ou abîmée : exécutable principal présent et non vide,
// quelques sous-dossiers non vides, plusieurs gros fichiers, taille totale plausible, pas de reste de
// téléchargement, pas de fichier binaire vide, tout est lisible (ni verrouillé, ni fichier « en ligne seulement »).
//
// Seuils tirés de la copie réelle de l'auteur (environ 122 Go de fichiers à la racine dont 6 de plus de 1 Go,
// 2 sous-dossiers) : non vérifiés sur d'autres copies, donc la taille ne donne au pire qu'un « à vérifier ».
static class VerifFichiers
{
    const double Gio = 1073741824.0;
    const long GrosFichier = 1L << 30;                     // 1 Gio
    const double TailleIncomplete = 20, TailleAVerifier = 80;   // Gio
    const int MaxFichiers = 60000;
    static readonly TimeSpan Delai = TimeSpan.FromSeconds(15);

    static readonly string[] Partiels = { ".part", ".!qb", ".crdownload", ".tmp", ".download", ".aria2", ".opdownload", ".partial", ".filepart", ".bc!" };
    // Un binaire de ce genre ne peut pas être vide.
    static readonly string[] Binaires = { ".exe", ".dll", ".rpf", ".xvd", ".xvc", ".pak", ".sys" };

    sealed class Controle
    {
        public string Id, Libelle, Verdict, Detail;
    }

    public static object Verifier(string dossier, CancellationToken ct = default)
    {
        var controles = new List<Controle>();
        void C(string id, string libelle, string verdict, string detail = null) =>
            controles.Add(new Controle { Id = id, Libelle = libelle, Verdict = verdict, Detail = detail });

        if (string.IsNullOrWhiteSpace(dossier) || !Directory.Exists(dossier))
        {
            C("dossier", Langue.T("Dossier", "Folder"), VerifPC.Insuffisant, Langue.T("Le dossier n'existe plus ou n'est pas accessible.", "The folder no longer exists or is not accessible."));
            return Resultat(dossier, controles, 0, 0, 0);
        }

        // ---------- exécutable principal
        var exe = Path.Combine(dossier, Jeu.Exe);
        try
        {
            var fi = new FileInfo(exe);
            if (!fi.Exists) C("exe", Langue.T("Exécutable principal", "Main executable"), VerifPC.Insuffisant, Langue.T("Absent de ce dossier.", "Missing from this folder."));
            else if (fi.Length == 0) C("exe", Langue.T("Exécutable principal", "Main executable"), VerifPC.Insuffisant, Langue.T("Le fichier est vide (0 octet).", "The file is empty (0 bytes)."));
            else C("exe", Langue.T("Exécutable principal", "Main executable"), VerifPC.Ok);
        }
        catch (Exception ex) { C("exe", Langue.T("Exécutable principal", "Main executable"), VerifPC.Insuffisant, ex.Message); }

        // ---------- sous-dossiers
        int sousDossiers = 0, vides = 0;
        try
        {
            foreach (var s in Directory.EnumerateDirectories(dossier, "*", new EnumerationOptions { IgnoreInaccessible = true }))
            {
                sousDossiers++;
                bool vide;
                try { vide = !Directory.EnumerateFileSystemEntries(s).Any(); } catch { vide = false; }
                if (vide) vides++;
            }
        }
        catch { }
        if (sousDossiers - vides >= 2) C("dossiers", Langue.T("Sous-dossiers de données", "Data subfolders"), VerifPC.Ok);
        else C("dossiers", Langue.T("Sous-dossiers de données", "Data subfolders"), sousDossiers - vides == 1 ? VerifPC.Limite : VerifPC.Insuffisant,
            Langue.T($"{sousDossiers - vides} sous-dossier(s) rempli(s) sur 2 attendus au moins.", $"{sousDossiers - vides} filled subfolder(s) out of at least 2 expected."));

        // ---------- parcours des fichiers (au plus 15 s / 60 000 fichiers)
        long total = 0;
        int nbFichiers = 0, gros = 0;
        bool partiel = false, enLigne = false;
        var restes = new List<string>();
        var videsBin = new List<string>();
        var illisibles = new List<string>();
        var enLigneListe = new List<string>();
        var chrono = Stopwatch.StartNew();
        string plusGros = null;
        long tailleMax = -1;
        try
        {
            var opt = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 };
            foreach (var f in new DirectoryInfo(dossier).EnumerateFiles("*", opt))
            {
                if (ct.IsCancellationRequested) { partiel = true; break; }
                if (nbFichiers >= MaxFichiers || chrono.Elapsed > Delai) { partiel = true; break; }
                nbFichiers++;
                long taille;
                FileAttributes at;
                try { taille = f.Length; at = f.Attributes; } catch { continue; }
                total += taille;
                if (taille >= GrosFichier) { gros++; if (taille > tailleMax) { tailleMax = taille; plusGros = f.FullName; } }
                var ext = f.Extension.ToLowerInvariant();
                if (Partiels.Contains(ext) && restes.Count < 5) restes.Add(f.Name);
                if (taille == 0 && Binaires.Contains(ext) && videsBin.Count < 5) videsBin.Add(f.Name);
                // Fichier OneDrive « en ligne seulement » : Offline, RecallOnOpen, RecallOnDataAccess.
                if ((at & (FileAttributes.Offline | (FileAttributes)0x40000 | (FileAttributes)0x400000)) != 0) { enLigne = true; if (enLigneListe.Count < 3) enLigneListe.Add(f.Name); }
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "vérification des fichiers du jeu"); partiel = true; }

        // ---------- gros fichiers
        C("gros", Langue.T("Gros fichiers de données", "Large data files"), gros >= 3 ? VerifPC.Ok : gros >= 1 ? VerifPC.Limite : VerifPC.Insuffisant,
            gros >= 3 ? null : Langue.T($"{gros} fichier(s) de plus de 1 Go trouvé(s) ; il en faut plusieurs.", $"{gros} file(s) over 1 GB found; several are expected."));

        // ---------- taille totale
        double go = total / Gio;
        string vt = go >= TailleAVerifier ? VerifPC.Ok : go >= TailleIncomplete ? VerifPC.Limite : VerifPC.Insuffisant;
        if (partiel && vt == VerifPC.Insuffisant) vt = VerifPC.Limite;   // analyse arrêtée : on ne conclut pas à « incomplet »
        C("taille", Langue.T("Taille totale", "Total size"), vt,
            Langue.T($"{go.ToString("0.0", CultureInfo.InvariantCulture)} Go sur {nbFichiers} fichiers{(partiel ? " (analyse arrêtée avant la fin)" : "")}.",
                     $"{go.ToString("0.0", CultureInfo.InvariantCulture)} GB across {nbFichiers} files{(partiel ? " (scan stopped early)" : "")}.")
            + (vt == VerifPC.Ok ? "" : Langue.T(" Une copie complète fait plus de 80 Go (mesuré sur une seule copie).", " A complete copy is over 80 GB (measured on a single copy).")));

        // ---------- restes de téléchargement
        if (restes.Count == 0) C("partiels", Langue.T("Téléchargement terminé", "Download finished"), VerifPC.Ok);
        else C("partiels", Langue.T("Téléchargement terminé", "Download finished"), VerifPC.Insuffisant,
            Langue.T($"Fichiers temporaires de téléchargement présents : {string.Join(", ", restes)}. Laisse le téléchargement finir.",
                     $"Temporary download files present: {string.Join(", ", restes)}. Let the download finish."));

        // ---------- binaires vides
        if (videsBin.Count == 0) C("vides", Langue.T("Aucun fichier vide", "No empty files"), VerifPC.Ok);
        else C("vides", Langue.T("Aucun fichier vide", "No empty files"), VerifPC.Insuffisant,
            Langue.T($"Fichiers de 0 octet : {string.Join(", ", videsBin)}. La copie est abîmée ou interrompue.", $"0-byte files: {string.Join(", ", videsBin)}. The copy is damaged or was interrupted."));

        // ---------- lisibilité : l'exécutable et le plus gros fichier s'ouvrent-ils ?
        foreach (var chemin in new[] { exe, plusGros }.Where(x => x != null && File.Exists(x)))
        {
            try
            {
                using var fs = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                if (fs.Length > 0) fs.ReadByte();
            }
            catch (Exception ex)
            {
                var raison = ex is UnauthorizedAccessException ? Langue.T("accès refusé", "access denied")
                    : ex is IOException ? Langue.T("verrouillé ou illisible", "locked or unreadable") : ex.GetType().Name;
                illisibles.Add($"{Path.GetFileName(chemin)} ({raison})");
            }
        }
        if (enLigne) C("lisible", Langue.T("Fichiers lisibles", "Readable files"), VerifPC.Insuffisant,
            Langue.T($"Fichiers « en ligne seulement » (OneDrive) : {string.Join(", ", enLigneListe)}. Télécharge-les sur le disque (« Toujours conserver sur cet appareil »).",
                     $"\"Online only\" files (OneDrive): {string.Join(", ", enLigneListe)}. Download them to the disk (\"Always keep on this device\")."));
        else if (illisibles.Count > 0) C("lisible", Langue.T("Fichiers lisibles", "Readable files"), VerifPC.Insuffisant, string.Join(", ", illisibles));
        else C("lisible", Langue.T("Fichiers lisibles", "Readable files"), VerifPC.Ok);

        return Resultat(dossier, controles, total, nbFichiers, gros, partiel);
    }

    static object Resultat(string dossier, List<Controle> c, long total, int nb, int gros, bool partiel = false)
    {
        int pire = c.Select(x => x.Verdict == VerifPC.Insuffisant ? 2 : x.Verdict == VerifPC.Limite ? 1 : 0).DefaultIfEmpty(0).Max();
        string verdict = pire == 2 ? VerifPC.Insuffisant : pire == 1 ? VerifPC.Limite : VerifPC.Ok;
        string titre = verdict == VerifPC.Ok ? Langue.T("Fichiers complets", "Files complete")
            : verdict == VerifPC.Limite ? Langue.T("À vérifier", "Worth checking")
            : Langue.T("Fichiers incomplets", "Files incomplete");
        return new
        {
            chemin = dossier,
            verdict,
            titre,
            tailleOctets = total,
            nbFichiers = nb,
            nbGros = gros,
            partiel,
            controles = c.Select(x => new { id = x.Id, libelle = x.Libelle, verdict = x.Verdict, detail = x.Detail }).ToList(),
        };
    }

    // Taille (au plus 3 s) et date du dossier, pour départager plusieurs copies.
    public static (long octets, DateTime date) Resume(string dossier)
    {
        long total = 0;
        var chrono = Stopwatch.StartNew();
        try
        {
            foreach (var f in new DirectoryInfo(dossier).EnumerateFiles("*", new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true, AttributesToSkip = 0 }))
            {
                try { total += f.Length; } catch { }
                if (chrono.ElapsedMilliseconds > 3000) break;
            }
        }
        catch { }
        DateTime date;
        try { date = Directory.GetLastWriteTime(dossier); } catch { date = default; }
        return (total, date);
    }
}
