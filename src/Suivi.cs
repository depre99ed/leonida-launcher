using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Leonida;

sealed class Stats { public int? Fps, FpsEcran, Draws, Gpu, VramMo, VramTotaleMo; public double? Ms, Watts; }

sealed class Session
{
    public string Runner, RunnerNom, Debut, Fin, Preset, PlantageExtrait;
    public string Diagnostic, Cause;    // dossier des journaux gardés et cause probable (Diagnostic.cs)
    public int? CodeSortie;
    public int DureeMin;
    public double? FpsMoy;
    public int? Fps5;
    public bool Plantage;
}

static class Sessions
{
    static string Chemin => Path.Combine(Dossiers.Donnees, "sessions.json");
    public static List<Session> Toutes() => Json.Lire<List<Session>>(Chemin) ?? new();
    public static Session Derniere() => Toutes().LastOrDefault();

    public static void Ajouter(Session s)
    {
        var l = Toutes();
        l.Add(s);
        if (l.Count > 300) l.RemoveRange(0, l.Count - 300);
        Json.Ecrire(Chemin, l);
    }
}

static class Pc
{
    static object cache;

    public static object Infos()
    {
        if (cache != null) return cache;
        string cpu = null;
        try
        {
            cpu = (Microsoft.Win32.Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string)?.Trim();
            if (cpu != null) cpu = Regex.Replace(cpu, @"\s+\d+-Core Processor$|\s+Processor$|\(R\)|\(TM\)", "").Trim();
        }
        catch { }
        var (gpu, vram) = Nvml.Carte();
        if (gpu != null) gpu = gpu.Replace("NVIDIA GeForce ", "", StringComparison.OrdinalIgnoreCase);
        var (l, h, hz) = Natif.ModeEcran();
        cache = new
        {
            gpu,
            vramGo = vram > 0 ? (int?)Math.Round(vram / 1073741824.0) : null,
            cpu,
            ramGo = (int)Math.Round(Natif.RamTotale() / 1073741824.0),
            ecran = l > 0 ? $"{l}×{h}" : null,
            hz = hz > 0 ? (int?)hz : null,
        };
        return cache;
    }
}

// Surveille le jeu chaque seconde : étapes du lancement, stats, sessions, plantages, mesures.
sealed class Suivi
{
    static readonly Regex RxTitre = new(@"(\d+) fps ?([\d.]+) ms/frame (\d+) draws", RegexOptions.Compiled);
    // LARP 1.2.3 modifié : images réellement envoyées à l'écran (génération d'images comprise).
    static readonly Regex RxEcran = new(@"\| (\d+) fps à l'écran", RegexOptions.Compiled);

    readonly Hote h;
    readonly System.Windows.Forms.Timer minuterie = new() { Interval = 1000 };
    Process jeu, lanceur;
    Manifeste runner, runnerLance;
    DateTime debut;
    DateTime? lanceA;
    long tailleCrashDebut;
    string presetSession, etape = "pret";
    readonly List<int> fpsSession = new();

    public Suivi(Hote h)
    {
        this.h = h;
        minuterie.Tick += (_, _) => Tic();
    }

    public void Demarrer()
    {
        if (minuterie.Enabled) return;
        Tic();
        minuterie.Start();
    }

    public object EtatJeu() => new
    {
        enCours = jeu != null || lanceA != null,
        etape,
        runnerId = runner?.Id ?? runnerLance?.Id,
        depuis = jeu != null ? debut.ToString("o") : null,
    };

    void Changer(string nouvelle)
    {
        if (etape == nouvelle) return;
        etape = nouvelle;
        h.Emettre("jeu", EtatJeu());
    }

    public void Lance(Manifeste r, Process p)
    {
        lanceur = p;
        lanceA = DateTime.Now;
        runnerLance = r;
        Changer("demarrage");
    }

    public void Arreter()
    {
        try { jeu?.Kill(true); } catch (Exception ex) { Journal.Ecrire(ex, "arrêt du jeu"); }
        try { if (lanceur != null && !lanceur.HasExited) lanceur.Kill(true); } catch { }
        if (jeu == null)
        {
            lanceA = null;
            lanceur = null;
            Changer("pret");
        }
        else Changer("arret");
    }

    static bool Fini(Process p)
    {
        try { return p.HasExited; } catch { return true; }
    }

    static long Taille(string chemin)
    {
        try { return !string.IsNullOrEmpty(chemin) && File.Exists(chemin) ? new FileInfo(chemin).Length : 0; } catch { return 0; }
    }

    static string LireAjout(string chemin, long depuis)
    {
        try
        {
            using var fs = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            fs.Seek(depuis, SeekOrigin.Begin);
            var b = new byte[Math.Min(4096, fs.Length - depuis)];
            int n = fs.Read(b, 0, b.Length);
            var lignes = Json.Utf8.GetString(b, 0, n).Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).Take(4);
            return string.Join("\n", lignes);
        }
        catch { return null; }
    }

    void Tic()
    {
        try { TicInterne(); } catch (Exception ex) { Journal.Ecrire(ex, "suivi"); }
    }

    void TicInterne()
    {
        // Une partie qui vient de finir : on s'arrête là pour ce tour. Le processus qui se ferme
        // reste parfois listé une seconde ; le reprendre tout de suite enregistrait la même
        // partie une deuxième fois, sans ses fps (et c'est elle que l'accueil affichait).
        if (jeu != null && Fini(jeu)) { FinSession(); return; }
        // Pendant un test automatique, le jeu lancé par le banc n'est pas une partie du joueur.
        if (jeu == null && (h.Banc.Actif || h.PreparationEnCours)) return;

        if (jeu == null)
        {
            foreach (var r in h.Runners.OrderBy(x => x == runnerLance ? 0 : 1))
            {
                var p = r.TrouverJeu();
                if (p != null && (Fini(p) || DejaCompte(p))) { try { p.Dispose(); } catch { } p = null; }
                if (p != null) { DebutSession(r, p); break; }
            }
        }

        if (jeu == null)
        {
            if (lanceA != null)
            {
                double s = (DateTime.Now - lanceA.Value).TotalSeconds;
                if (s > 120 || (lanceur != null && Fini(lanceur) && s > 20))
                {
                    var r = runnerLance;
                    lanceA = null; lanceur = null; runnerLance = null;
                    Changer("pret");
                    h.Emettre("erreur", new { message = "Le jeu ne s'est pas lancé. Son journal en dit plus.", runnerId = r?.Id, journal = r?.CheminJournal != null });
                }
            }
            return;
        }

        jeu.Refresh();
        string titre = "";
        try { titre = jeu.MainWindowTitle ?? ""; } catch { }
        var st = new Stats();
        var m = RxTitre.Match(titre);
        if (m.Success)
        {
            st.Fps = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            st.Ms = double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            st.Draws = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
            var e = RxEcran.Match(titre);
            if (e.Success) st.FpsEcran = int.Parse(e.Groups[1].Value, CultureInfo.InvariantCulture);
        }
        (st.Gpu, st.VramMo, st.VramTotaleMo, st.Watts) = Nvml.Lire();

        if (etape != "arret")
        {
            IntPtr fenetre = IntPtr.Zero;
            try { fenetre = jeu.MainWindowHandle; } catch { }
            Changer(st.Fps != null ? "enjeu" : fenetre != IntPtr.Zero ? "chargement" : "demarrage");
        }
        if (st.Fps is int f && etape == "enjeu") fpsSession.Add(f);
        h.Emettre("stats", st);
    }

    void DebutSession(Manifeste r, Process p)
    {
        jeu = p;
        runner = r;
        fpsSession.Clear();
        try { debut = p.StartTime; } catch { debut = DateTime.Now; }
        tailleCrashDebut = Taille(r.X(r.Plantages));
        presetSession = h.NomPreset(r);
        lanceA = null;
        etape = "";
        Changer("chargement");
        h.SauvegardesDebut(r);
    }

    // Le dernier processus déjà enregistré (identifiant + heure de départ, car Windows réutilise les identifiants).
    int dernierPid = -1;
    DateTime dernierDepart;

    bool DejaCompte(Process p)
    {
        try { return p.Id == dernierPid && p.StartTime == dernierDepart; } catch { return false; }
    }

    void FinSession()
    {
        var r = runner;
        var fin = DateTime.Now;
        try { dernierPid = jeu.Id; dernierDepart = debut; } catch { }
        var s = new Session
        {
            Runner = r.Id, RunnerNom = $"{r.Nom} {r.VersionLue()}".Trim(), Debut = debut.ToString("o"), Fin = fin.ToString("o"),
            DureeMin = (int)Math.Round((fin - debut).TotalMinutes), Preset = presetSession,
        };
        if (fpsSession.Count > 0)
        {
            var tri = fpsSession.OrderBy(x => x).ToList();
            s.FpsMoy = Math.Round(fpsSession.Average(), 1);
            s.Fps5 = tri[(int)Math.Floor((tri.Count - 1) * 0.05)];
        }
        var crash = r.X(r.Plantages);
        if (Taille(crash) > tailleCrashDebut)
        {
            s.Plantage = true;
            s.PlantageExtrait = LireAjout(crash, tailleCrashDebut);
        }
        // Code de sortie, cause probable et copie des journaux (Diagnostic.cs).
        try { Diagnostic.Annoter(r, s, lanceur, tailleCrashDebut); } catch (Exception ex) { Journal.Ecrire(ex, "diagnostic"); }
        try { Sessions.Ajouter(s); } catch (Exception ex) { Journal.Ecrire(ex, "sessions"); }
        try { jeu.Dispose(); } catch { }
        h.SauvegardesFin(r);
        jeu = null; runner = null; lanceur = null; runnerLance = null;
        Changer("pret");
        h.Emettre("session", s);
    }
}
