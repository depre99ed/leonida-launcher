using System.Diagnostics;

namespace Leonida;

// Trouve le dossier du jeu (celui qui contient game_scarlett_master.exe) sur les disques du PC.
// Le launcher ne fournit jamais les fichiers du jeu : il cherche ceux que le joueur a déjà.
static class Jeu
{
    public const string Exe = "game_scarlett_master.exe";

    static readonly HashSet<string> Ignores = new(StringComparer.OrdinalIgnoreCase)
    {
        "Windows", "$Recycle.Bin", "System Volume Information", "ProgramData", "Recovery", "PerfLogs", "AppData",
        "node_modules", ".git", "Config.Msi", "Windows.old", "$WINDOWS.~BT", "$WinREAgent", "Intel", "AMD", "NVIDIA",
        "Microsoft", "Common Files", "WindowsApps", "Temp", "cache", "shadercache",
    };

    // Nom du jeu tel que l'écrivent ses propres fichiers : MicrosoftGame.Config (ShellVisuals/DefaultDisplayName),
    // sinon appxmanifest.xml (Properties/DisplayName). Rien n'est écrit en dur ; null si introuvable.
    static readonly Dictionary<string, string> titres = new(StringComparer.OrdinalIgnoreCase);

    public static string Titre(string dossier)
    {
        if (string.IsNullOrWhiteSpace(dossier)) return null;
        lock (titres)
        {
            if (titres.TryGetValue(dossier, out var memo)) return memo;
            string t = null;
            try
            {
                var cfg = Path.Combine(dossier, "MicrosoftGame.Config");
                if (File.Exists(cfg))
                    t = System.Xml.Linq.XDocument.Load(cfg).Descendants().FirstOrDefault(e => e.Name.LocalName == "ShellVisuals")?.Attribute("DefaultDisplayName")?.Value;
                var man = Path.Combine(dossier, "appxmanifest.xml");
                if (string.IsNullOrWhiteSpace(t) && File.Exists(man))
                    t = System.Xml.Linq.XDocument.Load(man).Descendants().FirstOrDefault(e => e.Name.LocalName == "Properties")?
                        .Elements().FirstOrDefault(e => e.Name.LocalName == "DisplayName")?.Value;
            }
            catch (Exception e) { Journal.Ecrire(e, "titre du jeu"); }
            t = string.IsNullOrWhiteSpace(t) ? null : t.Trim();
            if (t != null) titres[dossier] = t;
            return t;
        }
    }

    public static bool Valide(string dossier) =>
        !string.IsNullOrWhiteSpace(dossier) && File.Exists(Path.Combine(dossier, Exe));

    // Accepte le dossier du jeu, l'exe lui-même, ou un dossier parent proche (jusqu'à 3 niveaux).
    public static string Normaliser(string chemin)
    {
        if (string.IsNullOrWhiteSpace(chemin)) return null;
        chemin = chemin.Trim().Trim('"');
        if (File.Exists(chemin) && Path.GetFileName(chemin).Equals(Exe, StringComparison.OrdinalIgnoreCase)) return Path.GetDirectoryName(chemin);
        if (Valide(chemin)) return chemin;
        if (!Directory.Exists(chemin)) return null;
        try
        {
            return Directory.EnumerateFiles(chemin, Exe, new EnumerationOptions { RecurseSubdirectories = true, MaxRecursionDepth = 3, IgnoreInaccessible = true })
                .Select(Path.GetDirectoryName).FirstOrDefault();
        }
        catch { return null; }
    }

    // Parcours en largeur des disques fixes, 5 niveaux au plus, 25 secondes au plus.
    public static List<string> Chercher(IEnumerable<string> connus, CancellationToken ct)
    {
        var trouves = new List<string>();
        void Ajouter(string d) { if (d != null && Valide(d) && !trouves.Contains(d, StringComparer.OrdinalIgnoreCase)) trouves.Add(d); }
        foreach (var d in connus ?? Enumerable.Empty<string>()) Ajouter(d);

        var chrono = Stopwatch.StartNew();
        var file = new Queue<(string d, int prof)>();
        foreach (var lecteur in DriveInfo.GetDrives().Where(x => x.DriveType == DriveType.Fixed && x.IsReady))
            file.Enqueue((lecteur.RootDirectory.FullName, 0));
        var options = new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = FileAttributes.System | FileAttributes.ReparsePoint };
        while (file.Count > 0 && chrono.Elapsed.TotalSeconds < 25 && !ct.IsCancellationRequested)
        {
            var (d, prof) = file.Dequeue();
            try
            {
                if (File.Exists(Path.Combine(d, Exe))) { Ajouter(d); continue; }
                if (prof >= 5) continue;
                foreach (var s in Directory.EnumerateDirectories(d, "*", options))
                    if (!Ignores.Contains(Path.GetFileName(s))) file.Enqueue((s, prof + 1));
            }
            catch { }
        }
        return trouves;
    }
}
