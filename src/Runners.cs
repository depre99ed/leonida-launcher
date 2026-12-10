using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Leonida;

sealed class FichierReglages { public string Id, Nom, Chemin, Format, Definitions; }   // format : larp-ini | kv | env
sealed class ProcessusJeu { public string Nom, Dossier; }
sealed class Outil { public string Nom, Chemin; }
sealed class SourceVersion { public string Fichier, Motif; }
sealed class VariableImposee { public string Variable, Fichier, Cle, Valeur; }
// Pour les tests automatiques : le larp.exe à lancer directement, son cache et ses données (sauvegardes).
// « * » dans un chemin prend le dossier le plus récent (ex. %LOCALAPPDATA%\Causeway\*\bin\larp.exe).
sealed class InfosTest { public string Exe, Cache, Donnees, Aide, Prechauffage; }   // Aide : quoi faire si le moteur manque ; Prechauffage : « oui » / « non » (vide : cherché dans larp.exe)

// Un runner = un fichier JSON dans runners\. Chemins : {dossier}, {installation} et %VARIABLES% Windows.
//   type "larp" : installation LARP Launcher (launcher.ini + Larp\), lancée comme le launcher d'origine.
//   type "exe"  : n'importe quel programme (exe + arguments + variables), ex. Causeway --series-s --no-gui.
sealed class Manifeste
{
    public string Id, Nom, Version, Type, Moteur, Dossier, Installation, Exe, Arguments, DossierTravail, Plantages, DossierJeu, Github, Note;
    // enveloppe : programme qui lance le moteur à sa place (ex. un profileur) ; il reçoit le chemin du moteur puis ses arguments.
    public string Enveloppe;
    [JsonPropertyName("console")] public string ProfilConsole;
    [JsonPropertyName("fiche")] public string NomFiche;
    [JsonPropertyName("journal")] public string CheminJournal;
    public Dictionary<string, string> Variables;
    public List<FichierReglages> Fichiers;
    public ProcessusJeu Processus;
    public SourceVersion VersionDepuis;
    public List<Outil> Outils;
    public List<VariableImposee> Imposees;
    public InfosTest Test;
    public Origine Origine;                 // runner installé par le launcher : d'où il vient

    [JsonIgnore] public string Source;
    // Dossier du jeu choisi dans le launcher : sert quand le runner n'a pas son propre game-dir.txt.
    public static string DossierJeuGlobal;
    [JsonIgnore] internal (long, bool)? CacheT2;
    // « T2's Daddy » (notre fork de LARP) : reconnu par le champ « moteur », BUILD.txt, larp.exe ou le nom (voir T2.Reconnu).
    [JsonIgnore] public bool EstT2 => T2.Reconnu(this);
    [JsonIgnore] public bool EstLarp => string.Equals(Type, "larp", StringComparison.OrdinalIgnoreCase);

    // Remplit ce qui se déduit tout seul pour une installation LARP.
    public void Completer()
    {
        Type ??= "exe";
        ProfilConsole ??= "series-s";
        if (EstVodka) CompleterVodka();
        if (!EstLarp) return;
        if (string.IsNullOrEmpty(Installation))
        {
            var ini = KvIni.Lire(Path.Combine(X(Dossier), "launcher.ini"));
            Installation = ini.TryGetValue("install_dir", out var v) && v.Length > 0 ? v : @"{dossier}\Larp";
        }
        Exe ??= @"{installation}\bin\larp.exe";
        CheminJournal ??= @"{installation}\logs\play.log";
        Plantages ??= @"{installation}\data\7952987A\crashes.log";
        DossierJeu ??= @"{installation}\game-dir.txt";
        NomFiche ??= EstT2 ? "t2" : "larp";
        Processus ??= new ProcessusJeu { Nom = "larp", Dossier = @"{installation}\bin" };
        Test ??= new InfosTest { Exe = @"{installation}\bin\larp.exe", Cache = @"{installation}\cache", Donnees = @"{installation}\data" };
        VersionDepuis ??= new SourceVersion { Fichier = @"{installation}\BUILD.txt", Motif = @"(?:LARP|T2['’]?s Daddy|tk2['’]?s dady) v?(\d+(?:\.\d+)+(?:-[A-Za-z][A-Za-z0-9]*(?:\.\d+)*)?)" };
        Fichiers ??= new()
        {
            new() { Id = "jeu", Nom = "Réglages du jeu", Chemin = @"{installation}\data\7952987A\settings.ini", Format = "larp-ini" },
            new() { Id = "lancement", Nom = "Lancement", Chemin = @"{dossier}\launcher.ini", Format = "kv", Definitions = EstT2 ? "lancement-t2" : "lancement-larp" },
            new() { Id = "options", Nom = "Options", Chemin = @"{installation}\options.ini", Format = "kv", Definitions = "options-larp" },
        };
    }

    // VODKA (skuza-oss/vodka) : même ligne de commande et mêmes variables LARP_* que larp.exe.
    // Reconnu par son dépôt ou son programme ; aucun code de VODKA n'est utilisé ici.
    [JsonIgnore] public bool EstVodka => !EstLarp && (
        (Github ?? Origine?.Depot ?? "").Contains("skuza-oss/vodka", StringComparison.OrdinalIgnoreCase)
        || string.Equals(Path.GetFileName(Exe ?? ""), "vodka.exe", StringComparison.OrdinalIgnoreCase));

    void CompleterVodka()
    {
        DossierTravail ??= "{dossier}";
        Processus ??= new ProcessusJeu { Nom = "vodka", Dossier = "{dossier}" };
        Test ??= new InfosTest { Exe = @"{dossier}\vodka.exe", Cache = @"{dossier}\cache", Donnees = @"{dossier}\data" };
        Variables ??= new();
        foreach (var (k, v) in new[] { ("LARP_DATA_DIR", @"{dossier}\data"), ("LARP_CACHE_DIR", @"{dossier}\cache"), ("LARP_DLSS_PATH", @"{dossier}\dlss") })
            if (!Variables.Keys.Any(x => string.Equals(x, k, StringComparison.OrdinalIgnoreCase))) Variables[k] = v;
    }

    // Dossier du moteur VODKA (celui de vodka.exe).
    string DossierVodka() => Path.GetDirectoryName(X(Test?.Exe ?? Exe));

    // D3D12\ et dlss\ sont indispensables à côté de vodka.exe : copiés (fichiers officiels identiques) depuis une
    // installation LARP / T2's Daddy du launcher. Rien n'est téléchargé ni exécuté. Renvoie ce qui manque encore.
    public List<string> PreparerVodka()
    {
        var manque = new List<string>();
        var d = DossierVodka();
        if (string.IsNullOrEmpty(d) || !Directory.Exists(d)) return manque;
        foreach (var nom in new[] { "D3D12", "dlss" })
        {
            var cible = Path.Combine(d, nom);
            if (Directory.Exists(cible) && Directory.EnumerateFiles(cible).Any()) continue;
            try
            {
                var source = Registre.Charger().Where(r => r.EstLarp && r.Installe)
                    .OrderByDescending(r => r.EstT2)
                    .Select(r => Path.Combine(Path.GetDirectoryName(r.X(r.Exe)), nom))
                    .FirstOrDefault(c => Directory.Exists(c) && Directory.EnumerateFiles(c).Any());
                if (source != null)
                {
                    Directory.CreateDirectory(cible);
                    foreach (var f in Directory.GetFiles(source)) File.Copy(f, Path.Combine(cible, Path.GetFileName(f)), false);
                }
            }
            catch (Exception ex) { Journal.Ecrire(ex, "runtimes VODKA"); }
            if (!Directory.Exists(cible) || !Directory.EnumerateFiles(cible).Any()) manque.Add(nom);
        }
        return manque;
    }

    public string X(string s)
    {
        if (string.IsNullOrEmpty(s)) return s;
        s = s.Replace("{installation}", Installation ?? "", StringComparison.OrdinalIgnoreCase)
             .Replace("{dossier}", Dossier ?? "", StringComparison.OrdinalIgnoreCase);
        // {version3} : la version sur trois nombres (1.3 → 1.3.0), pour viser le moteur de CETTE version.
        if (s.Contains("{version3}", StringComparison.OrdinalIgnoreCase))
        {
            var n = Regex.Match(Version ?? "", @"\d+(?:\.\d+)*").Value.Split('.', StringSplitOptions.RemoveEmptyEntries).ToList();
            while (n.Count < 3) n.Add("0");
            s = s.Replace("{version3}", string.Join('.', n.Take(3)), StringComparison.OrdinalIgnoreCase);
        }
        return Programme.Choisir(Environment.ExpandEnvironmentVariables(s));
    }

    public FichierReglages Fichier(string id) => Fichiers?.FirstOrDefault(f => f.Id == id);

    public string VersionLue()
    {
        if (VersionDepuis != null)
        {
            try
            {
                var m = Regex.Match(File.ReadAllText(X(VersionDepuis.Fichier)), VersionDepuis.Motif);
                if (m.Success) return m.Groups[1].Value;
            }
            catch { }
        }
        return Version;
    }

    public string Saveur()
    {
        if (!EstLarp) return null;
        try
        {
            var t = File.ReadAllText(X(@"{installation}\BUILD.txt"));
            return Regex.IsMatch(t, @"\bAMD\b", RegexOptions.IgnoreCase) ? "AMD" : "NVIDIA";
        }
        catch { return null; }
    }

    [JsonIgnore] public bool Installe => File.Exists(X(Exe));

    // Dossier du jeu : game-dir.txt du runner, sinon celui choisi dans le launcher.
    public string DossierDuJeu()
    {
        try
        {
            var f = X(DossierJeu);
            if (!string.IsNullOrEmpty(f) && File.Exists(f))
            {
                var d = File.ReadLines(f).FirstOrDefault()?.Trim().TrimStart('﻿');
                if (!string.IsNullOrEmpty(d) && File.Exists(Path.Combine(d, "game_scarlett_master.exe"))) return d;
            }
        }
        catch { }
        return DossierJeuGlobal != null && File.Exists(Path.Combine(DossierJeuGlobal, "game_scarlett_master.exe")) ? DossierJeuGlobal : null;
    }

    // Chemin avec « * » : le dossier correspondant le plus récent.
    static string Joker(string chemin)
    {
        if (string.IsNullOrEmpty(chemin) || !chemin.Contains('*')) return chemin;
        var morceaux = chemin.Split('\\');
        var courant = morceaux[0] + "\\";
        for (int i = 1; i < morceaux.Length; i++)
        {
            var m = morceaux[i];
            if (m.Length == 0) continue;
            if (m.Contains('*'))
            {
                if (!Directory.Exists(courant)) return null;
                var c = Directory.GetDirectories(courant, m).OrderByDescending(Directory.GetLastWriteTimeUtc).FirstOrDefault();
                if (c == null) return null;
                courant = c;
            }
            else courant = Path.Combine(courant, m);
        }
        return courant;
    }

    // Ce qu'il faut pour tester ce runner automatiquement, ou null s'il ne s'y prête pas.
    // Pourquoi ce runner ne peut pas être testé (null s'il peut l'être).
    public string RaisonNonTestable()
    {
        if (MoteurTest() != null) return null;
        if (EstVodka && Test != null && File.Exists(Joker(X(Test.Exe)) ?? ""))
        {
            var m = PreparerVodka();
            if (m.Count > 0)
                return Langue.T($"il manque {string.Join(" et ", m)} à côté de vodka.exe : copie ces dossiers depuis ton installation LARP ou T2's Daddy (dossier bin), ou depuis la version officielle de VODKA",
                    $"{string.Join(" and ", m)} missing next to vodka.exe: copy them from your LARP or T2's Daddy install (bin folder), or from the official VODKA release");
        }
        if (Test == null) return Langue.T("pas de moteur LARP à lancer directement", "no LARP engine to start directly");
        return string.IsNullOrEmpty(Test.Aide) ? Langue.T("moteur introuvable", "engine not found") : X(Test.Aide.Replace("{nom}", Nom ?? ""));
    }

    // Moteur de test : le motif tel quel, puis avec la version écrite dans le nom ou le dossier du runner
    // (ex. « 1.4-pre-release-1.0 »), puis le dossier le plus récent qui commence par « majeur.mineur ».
    string ChercherExeTest()
    {
        var exe = Joker(X(Test.Exe));
        if (exe != null && File.Exists(exe)) return exe;
        if (!Test.Exe.Contains("{version3}", StringComparison.OrdinalIgnoreCase)) return exe;
        var avant = Version;
        try
        {
            var candidats = new List<string>();
            foreach (var texte in new[] { Id, Nom, Path.GetFileName((Dossier ?? "").TrimEnd('\\')), Path.GetFileNameWithoutExtension(Exe ?? "") })
            {
                var m = Regex.Match(texte ?? "", @"\d+(?:\.\d+)+(?:-[A-Za-z][A-Za-z0-9]*(?:[.-]\d+(?:\.\d+)*)*)?");
                if (m.Success && !candidats.Contains(m.Value)) candidats.Add(m.Value);
            }
            foreach (var c in candidats)
            {
                Version = c;
                var t = Joker(X(Test.Exe));
                if (t != null && File.Exists(t)) return t;
            }
            // Dernier recours : « majeur.mineur » seulement.
            var mm = Regex.Match(Version = avant ?? candidats.FirstOrDefault() ?? "", @"\d+(?:\.\d+)?").Value;
            if (mm.Length > 0)
            {
                var motif = Test.Exe.Replace("{version3}", mm, StringComparison.OrdinalIgnoreCase);
                var t = Joker(Programme.Choisir(Environment.ExpandEnvironmentVariables(motif)).Replace("{installation}", Installation ?? "").Replace("{dossier}", Dossier ?? ""));
                if (t != null && File.Exists(t)) return t;
            }
        }
        finally { Version = avant; }
        return exe;
    }

    public (string exe, string cache, string donnees)? MoteurTest()
    {
        if (Test == null) return null;
        var exe = ChercherExeTest();
        if (exe == null || !File.Exists(exe)) return null;
        if (EstVodka && PreparerVodka().Count > 0) return null;
        var cache = Joker(X(Test.Cache)) ?? Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(exe)), "cache");
        var donnees = Joker(X(Test.Donnees));
        return donnees == null ? null : (exe, cache, donnees);
    }

    // Le processus du jeu de ce runner, s'il tourne.
    public Process TrouverJeu()
    {
        if (string.IsNullOrEmpty(Processus?.Nom) || string.IsNullOrEmpty(Processus.Dossier)) return null;
        string dossier;
        try { dossier = Path.GetFullPath(X(Processus.Dossier)).TrimEnd('\\') + "\\"; } catch { return null; }
        Process trouve = null;
        var nomProc = Programme.NomProcessus(Processus.Nom, dossier);
        foreach (var p in Process.GetProcessesByName(nomProc))
        {
            var chemin = trouve == null ? Natif.CheminProcessus(p.Id) : null;
            if (chemin != null && chemin.StartsWith(dossier, StringComparison.OrdinalIgnoreCase)) trouve = p;
            else p.Dispose();
        }
        return trouve;
    }

    // Même commande et mêmes variables que le launcher d'origine (LarpLauncher, GameCommand).
    static void Surcharger(Dictionary<string, string> d, IDictionary<string, string> plus)
    {
        if (plus == null) return;
        foreach (var (k, v) in plus)
            if (string.IsNullOrEmpty(v)) d.Remove(k); else d[k] = v;
    }

    Dictionary<string, string> EnvLarp(out string exe, out string arguments, IDictionary<string, string> lancementPlus = null, IDictionary<string, string> optionsPlus = null)
    {
        var inst = X(Installation);
        exe = Programme.Choisir(Path.Combine(inst, "bin", "larp.exe"));
        var bin = Path.GetDirectoryName(exe);
        var options = KvIni.Lire(Path.Combine(inst, "options.ini"));
        Surcharger(options, optionsPlus);
        var fps = options.TryGetValue("frame_rate", out var f) && f.Length > 0 ? f.ToLowerInvariant() : "60";
        var budget = options.TryGetValue("stream_budget", out var b) && b.Length > 0 ? b.ToLowerInvariant() : "default";
        if (fps != "30" && fps != "40" && fps != "50" && fps != "60") throw new InvalidDataException($"options.ini : frame_rate = {fps} (30, 40, 50 ou 60 attendu).");
        if (budget != "default" && !Regex.IsMatch(budget, @"^[1-9][0-9]{0,6}$")) throw new InvalidDataException($"options.ini : stream_budget = {budget}.");

        var env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LARP_CACHE_DIR"] = Path.Combine(inst, "cache"),
            ["LARP_DATA_DIR"] = Path.Combine(inst, "data"),
            ["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss"),
            ["LARP_FSR_PATH"] = Path.Combine(bin, "fsr"),
            ["LARP_FRAME_RATE"] = fps,
            ["LARP_DS_TRIGGERS"] = "1",
            ["LARP_PROMPTS"] = "auto",
            // Fenêtre du jeu (LARP 1.2.3 modifié, ignoré par l'original) : nom, icône VI, même
            // bouton de barre des tâches que le launcher, pause + son coupé + ralenti en arrière-plan.
            ["LARP_APP_ID"] = Natif.AppId,
            ["LARP_BACKGROUND"] = "pause,mute,slow",
        };
        if (Jeu.Titre(DossierDuJeu()) is string titreJeu) env["LARP_WINDOW_TITLE"] = titreJeu;
        var icone = Marque.Icone;
        if (File.Exists(icone)) env["LARP_WINDOW_ICON"] = icone;
        var ini = KvIni.Lire(Path.Combine(X(Dossier), "launcher.ini"));
        Surcharger(ini, lancementPlus);
        foreach (var (k, v) in ini)
        {
            var cle = k.ToLowerInvariant();
            if (Regex.IsMatch(cle, "^larp_[a-z0-9_]+$") && v.Length > 0 && cle != "larp_preload_threads") env[cle.ToUpperInvariant()] = v;
        }
        if (ini.TryGetValue("compile_threads", out var ct) && int.TryParse(ct, out var n) && n >= 1 && n <= 32)
            env["LARP_PRELOAD_THREADS"] = n.ToString(CultureInfo.InvariantCulture);

        arguments = ArgumentsJeu(budget, IntroDemandee(ini));
        return env;
    }

    // intro : jouer l'intro du jeu (logos et séquence d'ouverture) au lieu de la passer, comme
    // l'option -Intro du launch.ps1 de LARP. Les tests automatiques la passent toujours.
    string ArgumentsJeu(string budget, bool intro = false)
    {
        var dirJeu = DossierDuJeu() ?? throw new FileNotFoundException("Dossier du jeu introuvable : choisis-le dans l'onglet Runners.");
        var jeu = Path.Combine(dirJeu, "game_scarlett_master.exe");
        var a = $"run \"{jeu}\" --execute";
        if (ProfilConsole == "series-s") a += " --console series-s";
        if (!string.IsNullOrEmpty(budget) && budget != "default") a += " --stream-budget " + budget;
        return intro ? a : a + " -- -skipToIIS";
    }

    // « game_intro = 1 » dans launcher.ini : l'intro du jeu est jouée au lancement.
    static bool IntroDemandee(IDictionary<string, string> ini) =>
        ini.TryGetValue("game_intro", out var v) && (v == "1" || v.Equals("oui", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase));

    // Variables que le jeu recevra : sert à signaler les réglages F10 remplacés au lancement.
    public Dictionary<string, (string valeur, string source)> VariablesEffectives()
    {
        var r = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase);
        if (EstLarp)
        {
            var ini = KvIni.Lire(Path.Combine(X(Dossier), "launcher.ini"));
            foreach (var (k, v) in EnvLarp(out _, out _))
            {
                string source = ini.ContainsKey(k) || (k == "LARP_PRELOAD_THREADS") ? "Lancement" : k == "LARP_FRAME_RATE" ? "Options" : "le launcher";
                r[k] = (v, source);
            }
            return r;
        }
        if (Variables != null) foreach (var (k, v) in Variables) r[k] = (X(v), "le runner");
        foreach (var f in Fichiers ?? new())
            if (f.Format == "env")
                foreach (var (k, v) in KvIni.Lire(X(f.Chemin)))
                    if (v.Length > 0) r[k.ToUpperInvariant()] = (v, f.Nom);
        foreach (var i in Imposees ?? new())
        {
            var f = Fichier(i.Fichier);
            var v = i.Valeur;
            if (f != null && i.Cle != null && KvIni.Lire(X(f.Chemin)).TryGetValue(i.Cle, out var lu)) v = lu;
            if (!string.IsNullOrEmpty(v)) r[i.Variable] = (v, f?.Nom ?? "le runner");
        }
        return r;
    }

    // Le moteur entre guillemets, précédé de l'enveloppe si le runner en a une.
    string Envelopper(string exe) => string.IsNullOrEmpty(Enveloppe) ? $"\"{exe}\"" : $"\"{X(Enveloppe)}\" \"{exe}\"";

    public Process Lancer()
    {
        ProcessStartInfo psi;
        Dictionary<string, string> env;
        if (EstLarp)
        {
            if (EstT2) T2.MigrerSauvegardes(this);
            env = EnvLarp(out var exe, out var arguments);
            Sauv.AjouterEnv(env, this);
            if (EstT2) T2.AjouterEnv(env, this);
            if (!File.Exists(exe)) throw new FileNotFoundException(Path.GetFileName(exe) + " introuvable : " + exe);
            Directory.CreateDirectory(env["LARP_CACHE_DIR"]);
            Directory.CreateDirectory(env["LARP_DATA_DIR"]);
            // Sortie du jeu écrite directement dans logs\play.log (comme launch.ps1) : le jeu ne dépend pas du launcher.
            var journal = X(CheminJournal);
            Directory.CreateDirectory(Path.GetDirectoryName(journal));
            try { if (File.Exists(journal)) File.Copy(journal, Path.ChangeExtension(journal, ".precedent.log"), true); } catch { }
            psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
            {
                Arguments = $"/d /s /c \"{Envelopper(exe)} {arguments} > \"{journal}\" 2>&1\"",
                WorkingDirectory = X(Installation),
                UseShellExecute = false,
                CreateNoWindow = true,
            };
        }
        else
        {
            var exe = X(Exe);
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) throw new FileNotFoundException("Programme introuvable : " + exe);
            env = (Variables ?? new()).ToDictionary(kv => kv.Key, kv => X(kv.Value), StringComparer.OrdinalIgnoreCase);
            if (EstVodka) PreparerVodka();
            var args = string.IsNullOrWhiteSpace(Arguments) && EstVodka ? ArgumentsJeu(null, true) : X(Arguments ?? "");
            psi = new ProcessStartInfo(exe, args)
            {
                WorkingDirectory = X(DossierTravail) ?? Path.GetDirectoryName(exe),
                UseShellExecute = false,
            };
        }
        foreach (var k in psi.Environment.Keys.Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToList())
            psi.Environment.Remove(k);
        foreach (var (k, v) in env) psi.Environment[k] = v;
        return Process.Start(psi);
    }

    // Lancement pour un test : larp.exe directement, données = copie de la sauvegarde, réglages de
    // lancement et options de la variante par-dessus, sortie dans le journal du test.
    public (Process lanceur, string exe) LancerTest(string donnees, IDictionary<string, string> lancement, IDictionary<string, string> options,
        IDictionary<string, string> plus, string journal)
    {
        var moteur = MoteurTest() ?? throw new InvalidOperationException($"{Nom} ne peut pas être testé automatiquement.");
        Dictionary<string, string> env;
        string arguments;
        if (EstLarp)
            env = EnvLarp(out _, out arguments, lancement, options);
        else
        {
            var bin = Path.GetDirectoryName(moteur.exe);
            env = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["LARP_DLSS_PATH"] = Path.Combine(bin, "dlss"),
                ["LARP_FSR_PATH"] = Path.Combine(bin, "fsr"),
                ["LARP_DS_TRIGGERS"] = "1",
                ["LARP_PROMPTS"] = "auto",
                ["LARP_APP_ID"] = Natif.AppId,
            };
            if (Jeu.Titre(DossierDuJeu()) is string titreJeu) env["LARP_WINDOW_TITLE"] = titreJeu;
            foreach (var (k, v) in VariablesEffectives()) env[k] = v.valeur;
            foreach (var (k, v) in lancement ?? new Dictionary<string, string>())
                if (string.IsNullOrEmpty(v)) env.Remove(k.ToUpperInvariant()); else env[k.ToUpperInvariant()] = v;
            foreach (var (k, v) in options ?? new Dictionary<string, string>())
            {
                var imp = Imposees?.FirstOrDefault(i => i.Fichier == "options" && string.Equals(i.Cle, k, StringComparison.OrdinalIgnoreCase));
                if (imp != null && !string.IsNullOrEmpty(v)) env[imp.Variable] = v;
            }
            arguments = ArgumentsJeu(options != null && options.TryGetValue("stream_budget", out var b) ? b : null);
        }
        env["LARP_CACHE_DIR"] = moteur.cache;
        env["LARP_DATA_DIR"] = donnees;
        env.Remove("LARP_BACKGROUND");
        if (options != null && options.TryGetValue("frame_rate", out var fr) && !string.IsNullOrEmpty(fr)) env["LARP_FRAME_RATE"] = fr;
        foreach (var (k, v) in plus ?? new Dictionary<string, string>()) env[k] = v;
        Directory.CreateDirectory(moteur.cache);

        var psi = new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe")
        {
            Arguments = $"/d /s /c \"{Envelopper(moteur.exe)} {arguments} > \"{journal}\" 2>&1\"",
            WorkingDirectory = Path.GetDirectoryName(Path.GetDirectoryName(moteur.exe)),
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (var k in psi.Environment.Keys.Where(k => k.StartsWith("LARP_", StringComparison.OrdinalIgnoreCase)).ToList())
            psi.Environment.Remove(k);
        foreach (var (k, v) in env) psi.Environment[k] = v;
        return (Process.Start(psi), moteur.exe);
    }
}

static class Registre
{
    public static List<Manifeste> Charger()
    {
        var l = new List<Manifeste>();
        foreach (var f in Directory.GetFiles(Dossiers.Runners, "*.json").OrderBy(x => x, StringComparer.OrdinalIgnoreCase))
        {
            var m = Json.Lire<Manifeste>(f);
            if (m == null || string.IsNullOrWhiteSpace(m.Id)) continue;
            m.Source = f;
            try { m.Completer(); } catch (Exception ex) { Journal.Ecrire(ex, f); }
            l.Add(m);
        }
        return l;
    }

    public static Manifeste Copie(Manifeste m) =>
        JsonSerializer.Deserialize<Manifeste>(JsonSerializer.Serialize(m, Json.Options), Json.Options);
}

// Programme du runner : bin\T2sDaddy.exe à partir de T2's Daddy 1.2.3-t2.2, sinon bin\larp.exe.
static class Programme
{
    public const string Ancien = "larp.exe", Nouveau = "T2sDaddy.exe";

    // Chemin se terminant par \larp.exe : prend T2sDaddy.exe à côté s'il existe.
    public static string Choisir(string chemin)
    {
        if (string.IsNullOrEmpty(chemin) || !chemin.EndsWith("\\" + Ancien, StringComparison.OrdinalIgnoreCase)) return chemin;
        try
        {
            var autre = chemin[..^Ancien.Length] + Nouveau;
            if (File.Exists(autre)) return autre;
        }
        catch { }
        return chemin;
    }

    // Nom de processus (sans .exe) : « larp » devient « T2sDaddy » si ce programme est dans le dossier.
    public static string NomProcessus(string nom, string dossier)
    {
        if (!string.Equals(nom, "larp", StringComparison.OrdinalIgnoreCase) || string.IsNullOrEmpty(dossier)) return nom;
        try { if (File.Exists(Path.Combine(dossier, Nouveau))) return "T2sDaddy"; } catch { }
        return nom;
    }
}

static class Garde
{
    public static bool JeuEnCours(IEnumerable<Manifeste> runners)
    {
        var noms = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "larp", "T2sDaddy" };
        foreach (var r in runners) if (!string.IsNullOrEmpty(r.Processus?.Nom)) noms.Add(r.Processus.Nom);
        foreach (var n in noms)
        {
            var ps = Process.GetProcessesByName(n);
            bool trouve = ps.Length > 0;
            foreach (var p in ps) p.Dispose();
            if (trouve) return true;
        }
        return false;
    }

    public static void VerifierJeuFerme(IEnumerable<Manifeste> runners)
    {
        if (JeuEnCours(runners))
            throw new InvalidOperationException("Le jeu tourne : ferme-le avant de changer les réglages (le menu F10 réécrit ces fichiers).");
    }
}

// Assistant « Ajouter un runner » : devine le type à partir de l'exe choisi.
static class Detection
{
    public static (Manifeste proposition, string typeTexte) Analyser(string exe)
    {
        var dir = Path.GetDirectoryName(exe);
        var nom = Path.GetFileName(exe);

        if (File.Exists(Path.Combine(dir, "launcher.ini")) && (nom.StartsWith("LarpLauncher", StringComparison.OrdinalIgnoreCase) || Directory.Exists(Path.Combine(dir, "Larp"))))
            return (new Manifeste
            {
                Type = "larp", Nom = "LARP", Dossier = dir, Github = "larpcity/larp",
                Outils = new() { new Outil { Nom = "Ancien launcher (mises à jour)", Chemin = @"{dossier}\" + nom } },
            }, "Installation LARP Launcher : lancement, réglages et presets reconnus.");

        if ((nom.Equals(Programme.Ancien, StringComparison.OrdinalIgnoreCase) || nom.Equals(Programme.Nouveau, StringComparison.OrdinalIgnoreCase)) && Path.GetFileName(dir).Equals("bin", StringComparison.OrdinalIgnoreCase))
        {
            var inst = Path.GetDirectoryName(dir);
            if (File.Exists(Path.Combine(inst, "BUILD.txt")))
                return (new Manifeste { Type = "larp", Nom = "LARP", Dossier = Path.GetDirectoryName(inst), Installation = inst, Github = "larpcity/larp" },
                    "Installation LARP : lancement, réglages et presets reconnus.");
        }

        if (nom.StartsWith("Causeway", StringComparison.OrdinalIgnoreCase))
        {
            var m = Json.Lire<Manifeste>(Path.Combine(Dossiers.Fiches, "modele-causeway.json")) ?? new Manifeste { Type = "exe", Nom = "Causeway" };
            var v = Regex.Match(nom, @"(\d+(?:\.\d+)+(?:-[A-Za-z][A-Za-z0-9]*(?:[.-]\d+(?:\.\d+)*)*)?)");
            m.Dossier = dir;
            m.Exe = @"{dossier}\" + nom;
            m.Version = v.Success ? v.Groups[1].Value : m.Version;
            // L'outil « Fenêtre de Causeway » ouvre le programme choisi, quelle que soit sa version.
            foreach (var o in m.Outils ?? new()) o.Chemin = m.Exe;
            return (m, "Causeway : lancé en Series S sans sa fenêtre, réglages reconnus.");
        }

        var info = FileVersionInfo.GetVersionInfo(exe);
        var g = new Manifeste
        {
            Type = "exe",
            Nom = string.IsNullOrWhiteSpace(info.ProductName) ? Path.GetFileNameWithoutExtension(exe) : info.ProductName.Trim(),
            Version = string.IsNullOrWhiteSpace(info.ProductVersion) ? null : info.ProductVersion.Trim(),
            Dossier = dir,
            Exe = @"{dossier}\" + nom,
            Arguments = "",
            Processus = new ProcessusJeu { Nom = Path.GetFileNameWithoutExtension(exe), Dossier = "{dossier}" },
        };
        if (File.Exists(Path.Combine(dir, "data", "7952987A", "settings.ini")))
        {
            g.NomFiche = "larp";
            g.Fichiers = new() { new FichierReglages { Id = "jeu", Nom = "Réglages du jeu", Chemin = @"{dossier}\data\7952987A\settings.ini", Format = "larp-ini" } };
            return (g, "Programme simple, avec des réglages de type LARP trouvés à côté.");
        }
        return (g, "Programme simple : il sera lancé tel quel, sans écran de réglages.");
    }
}
