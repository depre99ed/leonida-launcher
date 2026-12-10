using System.Text;
using System.Text.RegularExpressions;

namespace Leonida;

// Versions des releases GitHub : « v1.2.3-t2.3 » → « 1.2.3-t2.3 », et leur comparaison.
static class Versions
{
    static readonly Regex Rx = new(@"\d+(?:\.\d+)+(?:-[A-Za-z][A-Za-z0-9]*(?:\.\d+)*)?", RegexOptions.CultureInvariant);

    // La première version écrite dans le texte (nombres séparés par des points, plus un suffixe « -t2.3 » ou « -rc.2 » s'il y en a un), ou null.
    public static string Extraire(string texte)
    {
        var m = Rx.Match(texte ?? "");
        return m.Success ? m.Value : null;
    }

    static int[] Nombres(string s) => Regex.Matches(s ?? "", @"\d+").Select(x => int.TryParse(x.Value, out var n) ? n : 0).ToArray();
    static int Comparer(int[] a, int[] b)
    {
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int u = i < a.Length ? a[i] : 0, v = i < b.Length ? b[i] : 0;
            if (u != v) return u.CompareTo(v);
        }
        return 0;
    }

    // Vrai si a est strictement plus récente que b. Un suffixe « rc », « beta », « alpha » ou « pre » précède la version
    // sans suffixe ; tout autre suffixe (« t2.3 ») la suit, et les suffixes se comparent par leurs nombres.
    public static bool PlusRecente(string a, string b)
    {
        if (string.IsNullOrEmpty(a)) return false;
        if (string.IsNullOrEmpty(b)) return true;
        static (string principal, string suffixe) Couper(string s) { int i = s.IndexOf('-'); return i < 0 ? (s, "") : (s[..i], s[(i + 1)..]); }
        var (pa, sa) = Couper(a); var (pb, sb) = Couper(b);
        int c = Comparer(Nombres(pa), Nombres(pb));
        if (c != 0) return c > 0;
        static int Rang(string suffixe) => suffixe.Length == 0 ? 0 : Regex.IsMatch(suffixe, "^(rc|beta|alpha|pre)", RegexOptions.IgnoreCase) ? -1 : 1;
        int ra = Rang(sa), rb = Rang(sb);
        if (ra != rb) return ra > rb;
        return Comparer(Nombres(sa), Nombres(sb)) > 0;
    }
}

// Remplacement des fichiers d'un programme par ceux d'une nouvelle version : runner (échange de dossiers,
// rien n'est cassé si une étape échoue) et launcher (petit script lancé après la fermeture).
static class Remplacement
{
    // Gardés tels quels dans un runner, même si la nouvelle archive en contient une version d'origine :
    // sauvegardes et données (data peut être une jonction : jamais parcouru), cache de shaders, réglages,
    // et la musique du joueur (dossier du mode musique de T2's Daddy).
    public static readonly string[] GardesRunner = { "data", "cache", "logs", "musique", "launcher.ini", "options.ini", "controls.ini", "game-dir.txt" };

    static string[] Noms(string dossier) => Directory.GetFileSystemEntries(dossier).Select(Path.GetFileName).ToArray();

    static void Deplacer(string de, string vers)
    {
        if (Directory.Exists(de)) Directory.Move(de, vers); else File.Move(de, vers);
    }

    static void Effacer(string chemin)
    {
        if (Directory.Exists(chemin)) Directory.Delete(chemin, true);
        else if (File.Exists(chemin)) File.Delete(chemin);
    }

    // Remplace les fichiers du programme de « installation » par ceux de « nouveau » (archive déjà décompressée, racine = dossier qui
    // contient bin). Sont gardés : les noms de GardesRunner et tout ce qui n'est pas dans la nouvelle archive (réglages ou fichiers du joueur).
    // Les anciens fichiers du programme sont d'abord mis de côté, puis les nouveaux posés ; au moindre échec, tout est remis comme avant.
    // « nouveau » est vidé de ce qui a été posé. Renvoie le nombre d'éléments remplacés.
    // Runners d'autres auteurs (VODKA…) : en plus, les dossiers de runtimes copiés par le joueur restent tels quels.
    public static readonly string[] GardesGenerique = { "D3D12", "dlss", "streamline", "mfg", "fsr" };

    public static int Runner(string installation, string nouveau, Func<bool> jeuEnCours = null, bool generique = false)
    {
        installation = installation.TrimEnd('\\');
        var misDeCote = installation + ".maj-ancien";
        if (Directory.Exists(misDeCote))
        {
            // Reste d'une mise à jour interrompue : ce qui manque dans l'installation y est remis, puis le reste est effacé.
            foreach (var n in Noms(misDeCote))
                if (!Directory.Exists(Path.Combine(installation, n)) && !File.Exists(Path.Combine(installation, n))) Deplacer(Path.Combine(misDeCote, n), Path.Combine(installation, n));
            Directory.Delete(misDeCote, true);
        }
        var gardes = new HashSet<string>(generique ? GardesRunner.Concat(GardesGenerique) : GardesRunner, StringComparer.OrdinalIgnoreCase);
        if (generique) foreach (var n in Noms(installation)) if (n.EndsWith(".ini", StringComparison.OrdinalIgnoreCase)) gardes.Add(n);
        var anciens = new HashSet<string>(Noms(installation), StringComparer.OrdinalIgnoreCase);
        var neufs = Noms(nouveau);
        var aRemplacer = neufs.Where(n => anciens.Contains(n) && !gardes.Contains(n)).ToList();
        var aPoser = neufs.Where(n => !anciens.Contains(n) || !gardes.Contains(n)).ToList();

        if (jeuEnCours != null && jeuEnCours()) throw new InvalidOperationException("Le jeu tourne : ferme-le avant de mettre à jour.");
        Directory.CreateDirectory(misDeCote);
        var misAPart = new List<string>();
        var poses = new List<string>();
        try
        {
            foreach (var n in aRemplacer) { Deplacer(Path.Combine(installation, n), Path.Combine(misDeCote, n)); misAPart.Add(n); }
            foreach (var n in aPoser) { Deplacer(Path.Combine(nouveau, n), Path.Combine(installation, n)); poses.Add(n); }
        }
        catch
        {
            // Retour à l'état d'avant : les nouveaux éléments posés sont retirés, les anciens remis.
            foreach (var n in poses) { try { Effacer(Path.Combine(installation, n)); } catch { } }
            foreach (var n in misAPart) { try { Deplacer(Path.Combine(misDeCote, n), Path.Combine(installation, n)); } catch { } }
            try { if (Directory.Exists(misDeCote) && !Directory.EnumerateFileSystemEntries(misDeCote).Any()) Directory.Delete(misDeCote); } catch { }
            throw;
        }
        try { Directory.Delete(misDeCote, true); }
        catch (Exception ex) { Journal.Ecrire(ex, "nettoyage de " + misDeCote); }
        return aRemplacer.Count;
    }

    // Script de remplacement du launcher : attend la fermeture du processus, copie l'ancienne version dans « ancienne-version »,
    // copie la nouvelle par-dessus (jamais donnees, runners, installations, ni le marque.json local si garderMarque), remet l'ancienne
    // si la copie échoue, relance, puis efface son dossier temporaire.
    public static string ScriptLauncher(int pid, string app, string racine, string exe, string temp, bool garderMarque, IEnumerable<string> heritage)
    {
        app = app.TrimEnd('\\');
        const string exclus = "donnees runners installations";
        const string options = "/R:2 /W:1 /NFL /NDL /NJH /NJS /NP >nul";
        var s = new List<string>
        {
            "@echo off",
            "set n=0",
            ":attente",
            $"tasklist /FI \"PID eq {pid}\" 2>nul | find \"{pid}\" >nul",
            "if not errorlevel 1 (",
            "  set /a n+=1",
            "  if %n% lss 120 (timeout /t 1 /nobreak >nul & goto attente)",
            "  goto fin",
            ")",
            $"robocopy \"{app}\" \"{app}\\ancienne-version\" /E /XD {exclus} ancienne-version source {options}",
            "if errorlevel 8 goto relance",
            $"robocopy \"{racine}\" \"{app}\" /E /XD {exclus} {(garderMarque ? "/XF marque.json " : "")}{options}",
            "if errorlevel 8 (",
            $"  robocopy \"{app}\\ancienne-version\" \"{app}\" /E /XD ancienne-version {exclus} {options}",
            ")",
        };
        foreach (var f in heritage) s.Add($"del /q \"{app}\\{f}\" >nul 2>&1");
        s.Add(":relance");
        s.Add($"start \"\" \"{app}\\{exe}\"");
        s.Add(":fin");
        s.Add($"(goto) 2>nul & rmdir /s /q \"{temp}\"");
        s.Add("");
        return string.Join("\r\n", s);
    }

    // Nom du programme (marque.json) d'une copie décompressée ou installée.
    public static string NomDeMarque(string dossier)
    {
        try
        {
            var f = Path.Combine(dossier, "marque.json");
            if (!File.Exists(f)) return null;
            var m = Regex.Match(File.ReadAllText(f, Encoding.UTF8), "\"nom\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }
}
