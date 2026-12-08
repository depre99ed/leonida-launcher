using System.Diagnostics;
using System.Text.RegularExpressions;

namespace Leonida;

sealed class CandidatJeu
{
    public string Chemin, Source;
    public long Octets;
    public DateTime Date;
    public bool Courant;
}

sealed class ProgresRecherche
{
    public string Phase, Lecteur;       // phase : connus | habituels | disques
    public int Dossiers;
    public List<CandidatJeu> Trouves;
    public bool Fini;
}

// Recherche du dossier du jeu, du plus rapide au plus lent :
//   1. les endroits connus (choix actuel, dossiers des runners, réglages des autres launchers) : instantané ;
//   2. les dossiers habituels (Games, Téléchargements, Bureau, Documents...) sur quelques niveaux ;
//   3. un parcours complet de chaque disque, tous les disques en parallèle.
// Le premier dossier valide est annoncé tout de suite ; la recherche continue un court instant pour
// trouver d'autres copies (le joueur choisit alors). Jeu.Valide / Jeu.Normaliser ne changent pas.
static class RechercheJeu
{
    static readonly HashSet<string> Ignores = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "$Recycle.Bin", "System Volume Information", "ProgramData", "Recovery", "PerfLogs", "AppData",
        "node_modules", ".git", "Config.Msi", "Windows.old", "$WINDOWS.~BT", "$WinREAgent", "Program Files", "Program Files (x86)",
        "Intel", "AMD", "NVIDIA", "Microsoft", "Common Files", "WindowsApps", "Temp", "cache", "shadercache",
    };

    static readonly EnumerationOptions Options = new() { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint };

    const int ProfondeurComplete = 5;
    static readonly TimeSpan DureeMax = TimeSpan.FromSeconds(30);
    static readonly TimeSpan SursisApresPremier = TimeSpan.FromSeconds(8);

    static IEnumerable<DriveInfo> Lecteurs()
    {
        DriveInfo[] tous = null;
        try { tous = DriveInfo.GetDrives(); } catch { }
        foreach (var l in tous ?? Array.Empty<DriveInfo>())
        {
            bool bon;
            try { bon = (l.DriveType == DriveType.Fixed || l.DriveType == DriveType.Removable) && l.IsReady; } catch { bon = false; }
            if (bon) yield return l;
        }
    }

    // ---------------------------------------------------------------- 1. endroits connus
    // Fichiers de réglages d'autres launchers où le dossier du jeu est enregistré. On ne dépend pas du nom
    // des clés : tout chemin trouvé dans le fichier est essayé, et seuls ceux qui contiennent le jeu comptent.
    //   Americas Launcher : %LOCALAPPDATA%\AmericasLauncher\config.json (GameFolder, GameExe) ;
    //   VILauncher : %APPDATA%\VILauncher\settings.json ; ViceLauncher : %LOCALAPPDATA%\ViceLauncher\settings.json (GameFolder) ;
    //   XSEmu : %LOCALAPPDATA%\XSEmu\settings.ini (library/folders) et %LOCALAPPDATA%\XCL\<titre>\*.toml ;
    //   Causeway : %APPDATA%\Causeway\settings\ (game-dir.txt, fichiers .toml/.ini).
    static IEnumerable<(string fichier, string source)> FichiersAutresLaunchers()
    {
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        yield return (Path.Combine(local, "AmericasLauncher", "config.json"), "Americas Launcher");
        yield return (Path.Combine(roaming, "VILauncher", "settings.json"), "VILauncher");
        foreach (var n in new[] { "ViceLauncher", "VIPorts" })
            yield return (Path.Combine(local, n, "settings.json"), "ViceLauncher");
        yield return (Path.Combine(local, "XSEmu", "settings.ini"), "XSEmu");

        foreach (var d in new[] { Path.Combine(roaming, "Causeway"), Path.Combine(roaming, "Causeway", "settings"), Path.Combine(local, "Causeway") })
            foreach (var f in PetitsFichiers(d, "*")) yield return (f, "Causeway");

        var xcl = Path.Combine(local, "XCL");
        if (Directory.Exists(xcl))
        {
            string[] titres;
            try { titres = Directory.GetDirectories(xcl).Take(30).ToArray(); } catch { titres = Array.Empty<string>(); }
            foreach (var t in titres)
                foreach (var f in PetitsFichiers(t, "*.toml")) yield return (f, "XSEmu");
        }
    }

    // Fichiers texte de réglages (jusqu'à 256 Ko) à la racine d'un dossier.
    static IEnumerable<string> PetitsFichiers(string dossier, string motif)
    {
        string[] fichiers = Array.Empty<string>();
        try { if (!string.IsNullOrEmpty(dossier) && Directory.Exists(dossier)) fichiers = Directory.GetFiles(dossier, motif); }
        catch { }
        foreach (var f in fichiers.Take(30))
        {
            var ext = Path.GetExtension(f).ToLowerInvariant();
            if (ext is not (".toml" or ".ini" or ".txt" or ".json" or ".cfg")) continue;
            bool petit;
            try { petit = new FileInfo(f).Length <= 262144; } catch { petit = false; }
            if (petit) yield return f;
        }
    }

    // Chemins Windows écrits dans un texte (JSON, TOML, INI, simple ligne), avec ou sans doublement des « \ ».
    static IEnumerable<string> CheminsDans(string texte)
    {
        texte = texte.Replace(@"\\", @"\");
        foreach (Match m in Regex.Matches(texte, @"(?<![A-Za-z0-9])[A-Za-z]:[\\/][^\r\n""'<>|*?\t]*"))
            foreach (var morceau in Regex.Split(m.Value, @"[;,]\s*(?=[A-Za-z]:[\\/])"))
            {
                var c = morceau.Trim().TrimEnd('\\', '/', ' ', ',', ';');
                if (c.Length >= 3) yield return c;
            }
    }

    // Le dossier du jeu désigné par ce chemin : lui-même, l'exe, ou un dossier juste en dessous.
    static IEnumerable<string> Resoudre(string chemin)
    {
        string c = null;
        try { c = Path.GetFullPath(chemin.Trim().Trim('"')); } catch { }
        if (c == null) yield break;
        if (File.Exists(c))
        {
            if (Path.GetFileName(c).Equals(Jeu.Exe, StringComparison.OrdinalIgnoreCase)) yield return Path.GetDirectoryName(c);
            yield break;
        }
        if (!Directory.Exists(c)) yield break;
        foreach (var d in Descendre(c, 2)) yield return d;
    }

    // Dossiers valides dans racine et ses sous-dossiers (jusqu'à prof niveaux, 1500 dossiers au plus, sans entrer dans un jeu trouvé).
    static List<string> Descendre(string racine, int prof, CancellationToken ct = default)
    {
        var trouves = new List<string>();
        var file = new Queue<(string d, int p)>();
        file.Enqueue((racine, 0));
        int vus = 0;
        while (file.Count > 0 && vus++ < 1500 && !ct.IsCancellationRequested)
        {
            var (d, p) = file.Dequeue();
            if (Jeu.Valide(d)) { trouves.Add(d); continue; }
            if (p >= prof) continue;
            try
            {
                foreach (var s in Directory.EnumerateDirectories(d, "*", Options))
                    if (!Ignores.Contains(Path.GetFileName(s))) file.Enqueue((s, p + 1));
            }
            catch { }
        }
        return trouves;
    }

    // ---------------------------------------------------------------- 2. dossiers habituels
    static IEnumerable<(string chemin, int prof)> RacinesHabituelles()
    {
        foreach (var l in Lecteurs())
        {
            var r = l.RootDirectory.FullName;
            yield return (r, 1);
            foreach (var n in new[] { "Games", "Jeux", "Game", "XboxGames" })
            {
                var p = Path.Combine(r, n);
                if (Directory.Exists(p)) yield return (p, 3);
            }
        }
        var profil = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        foreach (var p in new[]
        {
            Path.Combine(profil, "Downloads"),
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Games"),
            Path.Combine(profil, "Games"),
        })
            if (!string.IsNullOrEmpty(p) && Directory.Exists(p)) yield return (p, 3);
    }

    // ---------------------------------------------------------------- la recherche
    // connus : chemins déjà connus du launcher (choix actuel, dossiers des runners) avec leur origine ;
    // dossiersRunners : dossiers des runners installés, dont on lit game-dir.txt et les petits fichiers de réglages.
    public static List<CandidatJeu> Chercher(IEnumerable<(string chemin, string source)> connus, IEnumerable<string> dossiersRunners,
        string courant, Action<ProgresRecherche> progres, CancellationToken ct)
    {
        var trouves = new List<CandidatJeu>();
        var verrou = new object();
        int dossiers = 0;
        long premierTicks = 0;
        string phase = "connus", lecteurCourant = null;
        var dernier = Stopwatch.StartNew();

        void Envoyer(bool force, bool fini = false)
        {
            if (progres == null) return;
            ProgresRecherche p;
            lock (verrou)
            {
                if (!force && !fini && dernier.ElapsedMilliseconds < 250) return;
                dernier.Restart();
                p = new ProgresRecherche
                {
                    Phase = phase, Lecteur = lecteurCourant, Dossiers = Volatile.Read(ref dossiers), Fini = fini,
                    Trouves = trouves.Select(t => new CandidatJeu { Chemin = t.Chemin, Source = t.Source, Courant = t.Courant }).ToList(),
                };
            }
            try { progres(p); } catch { }
        }

        bool Ajouter(string d, string source)
        {
            if (string.IsNullOrWhiteSpace(d)) return false;
            try { d = Path.GetFullPath(d).TrimEnd('\\', '/'); } catch { return false; }
            if (!Jeu.Valide(d)) return false;
            lock (verrou)
            {
                if (trouves.Any(t => t.Chemin.Equals(d, StringComparison.OrdinalIgnoreCase))) return false;
                trouves.Add(new CandidatJeu { Chemin = d, Source = source, Courant = courant != null && SameDir(courant, d) });
                Interlocked.CompareExchange(ref premierTicks, DateTime.UtcNow.Ticks, 0);
            }
            Envoyer(true);   // le premier dossier valide est annoncé tout de suite
            return true;
        }

        // 1. endroits connus
        foreach (var (chemin, source) in connus ?? Enumerable.Empty<(string, string)>())
            foreach (var d in chemin == null ? Enumerable.Empty<string>() : Resoudre(chemin)) Ajouter(d, source);

        foreach (var dossier in dossiersRunners ?? Enumerable.Empty<string>())
            foreach (var f in PetitsFichiers(dossier, "*").Concat(PetitsFichiers(Path.Combine(dossier ?? "", "settings"), "*")))
                LireReglage(f, "Runner", Ajouter);

        foreach (var (fichier, source) in FichiersAutresLaunchers())
        {
            if (ct.IsCancellationRequested) break;
            if (File.Exists(fichier)) LireReglage(fichier, source, Ajouter);
        }
        Envoyer(true);

        // 2. dossiers habituels
        phase = "habituels";
        Envoyer(true);
        foreach (var (racine, prof) in RacinesHabituelles())
        {
            if (ct.IsCancellationRequested) break;
            lecteurCourant = racine;
            foreach (var d in Descendre(racine, prof, ct)) Ajouter(d, Langue.T("Dossier habituel", "Usual folder"));
            Interlocked.Increment(ref dossiers);
            Envoyer(false);
        }

        // 3. parcours complet, un disque par tâche
        phase = "disques";
        var debut = DateTime.UtcNow;
        Envoyer(true);
        bool Terminee()
        {
            if (ct.IsCancellationRequested) return true;
            var maintenant = DateTime.UtcNow;
            if (maintenant - debut > DureeMax) return true;
            var p = Interlocked.Read(ref premierTicks);
            if (p == 0) return false;
            var depuis = new DateTime(p, DateTimeKind.Utc);
            return maintenant - (depuis > debut ? depuis : debut) > SursisApresPremier;
        }

        void Parcourir(string racine)
        {
            var file = new Queue<(string d, int prof)>();
            file.Enqueue((racine, 0));
            while (file.Count > 0 && !Terminee())
            {
                var (d, prof) = file.Dequeue();
                Interlocked.Increment(ref dossiers);
                try
                {
                    if (File.Exists(Path.Combine(d, Jeu.Exe))) { Ajouter(d, Langue.T("Parcours du disque", "Disk scan")); continue; }
                    if (prof >= ProfondeurComplete) continue;
                    foreach (var s in Directory.EnumerateDirectories(d, "*", Options))
                    {
                        var nom = Path.GetFileName(s);
                        if (!Ignores.Contains(nom) && !nom.StartsWith('$')) file.Enqueue((s, prof + 1));
                    }
                }
                catch { }
                lecteurCourant = racine;
                Envoyer(false);
            }
        }

        try
        {
            var taches = Lecteurs().Select(l => l.RootDirectory.FullName).Select(r => Task.Run(() => Parcourir(r))).ToArray();
            Task.WaitAll(taches);
        }
        catch (Exception ex) { Journal.Ecrire(ex, "recherche du jeu"); }

        // Taille et date de chaque copie, pour que le joueur puisse choisir.
        List<CandidatJeu> liste;
        lock (verrou) liste = trouves.ToList();
        Parallel.ForEach(liste, c =>
        {
            var (octets, date) = VerifFichiers.Resume(c.Chemin);
            c.Octets = octets;
            c.Date = date;
        });
        liste = liste.OrderByDescending(c => c.Courant).ToList();
        lock (verrou) { trouves.Clear(); trouves.AddRange(liste); }
        Envoyer(true, true);
        return liste;
    }

    static bool SameDir(string a, string b) =>
        string.Equals(a.TrimEnd('\\', '/'), b.TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    static void LireReglage(string fichier, string source, Func<string, string, bool> ajouter)
    {
        try
        {
            if (new FileInfo(fichier).Length > 262144) return;
            var texte = File.ReadAllText(fichier);
            foreach (var c in CheminsDans(texte).Distinct(StringComparer.OrdinalIgnoreCase).Take(60))
                foreach (var d in Resoudre(c)) ajouter(d, source);
        }
        catch { }
    }
}
