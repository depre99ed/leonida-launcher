using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Leonida;

// Préparation des shaders : le moteur LARP sait compiler à l'avance les pipelines connus (LARP_PRELOAD=1)
// puis se fermer tout seul, sans que le joueur touche à la manette. Le launcher le lance quand le jeu
// ne tourne pas, suit l'avancement et garde de quoi proposer de recommencer après un changement qui
// invalide le cache (nouveau moteur, nouveau pilote graphique).
//
// Ce qu'on sait du moteur (sources LARP 1.2.3 : crates/larp-gpu/src/pipeline/make.rs, docs/environment-variables.md) :
//   - LARP_PRELOAD=1 : fait les pipelines que les parties précédentes ont listés (created-pipelines.bin),
//     écrit la liste et les blobs, puis quitte (code 0) avant toute touche. LARP_PRELOAD_FLUSH_S (120 par
//     défaut) : attente maximale du fil qui écrit les blobs.
//   - Journal (stderr) : « pipelines: those of the title's creations in earlier runs are queued listed=N queued=N »,
//     « pipelines: every queued one is made, the title gets its input made=N … », « pipelines: preload done, leaving ».
//   - Il n'écrit aucun compteur d'avancement ; le launcher estime l'avancement avec le nombre de blobs écrits.
sealed class PrepShaders
{
    public string Version, Impact, Pilote, Date;
    public int DureeS, Pipelines;
    public long Blobs;
    public double Ratio;
}

static class Shaders
{
    static string Chemin => Path.Combine(Dossiers.Donnees, "shaders.json");
    static readonly object verrou = new();

    static Dictionary<string, PrepShaders> Lire() => Json.Lire<Dictionary<string, PrepShaders>>(Chemin) ?? new();

    static void Ecrire(string runner, PrepShaders p)
    {
        lock (verrou)
        {
            var d = Lire();
            d[runner] = p;
            Json.Ecrire(Chemin, d);
        }
    }

    // ------------------------------------------------------------------ capacité du moteur
    static readonly Dictionary<string, bool> memo = new();

    // Le moteur sait-il préparer ses shaders ? Champ « test.prechauffage » du manifeste : « non » (jamais),
    // « oui » (toujours), absent : on cherche le nom de la variable dans larp.exe.
    public static bool Capacite(Manifeste r, out string raison)
    {
        raison = null;
        var mode = r.Test?.Prechauffage?.Trim().ToLowerInvariant();
        if (mode == "non")
        {
            raison = Langue.T("Ce runner est marqué comme ne sachant pas préparer ses shaders.", "This runner is marked as unable to prepare its shaders.");
            return false;
        }
        var m = r.MoteurTest();
        if (m == null)
        {
            raison = r.RaisonNonTestable() is string rn
                ? Langue.T("Le moteur de ce runner n'est pas trouvé : ", "This runner's engine was not found: ") + rn
                : Langue.T("Le moteur de ce runner n'est pas trouvé.", "This runner's engine was not found.");
            return false;
        }
        if (mode == "oui") return true;
        if (ContientTexte(m.Value.exe, "LARP_PRELOAD_FLUSH_S")) return true;
        raison = Langue.T(
            "Ce moteur ne sait pas préparer ses shaders à l'avance (il n'a pas le mode LARP_PRELOAD). Les shaders se compilent pendant que tu joues, comme d'habitude.",
            "This engine cannot prepare its shaders ahead of time (it has no LARP_PRELOAD mode). Shaders are compiled while you play, as usual.");
        return false;
    }

    // Cherche un texte ASCII dans un exe (résultat gardé tant que le fichier ne change pas).
    static bool ContientTexte(string chemin, string texte)
    {
        try
        {
            var fi = new FileInfo(chemin);
            var cle = $"{chemin}|{fi.Length}|{fi.LastWriteTimeUtc.Ticks}|{texte}";
            lock (memo) if (memo.TryGetValue(cle, out var v)) return v;
            var motif = System.Text.Encoding.ASCII.GetBytes(texte);
            bool trouve = false;
            using (var fs = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            {
                var buf = new byte[4 << 20];
                int garde = 0;
                int n;
                while (!trouve && (n = fs.Read(buf, garde, buf.Length - garde)) > 0)
                {
                    int total = garde + n;
                    trouve = buf.AsSpan(0, total).IndexOf(motif) >= 0;
                    garde = Math.Min(motif.Length - 1, total);
                    Array.Copy(buf, total - garde, buf, 0, garde);
                }
            }
            lock (memo) memo[cle] = trouve;
            return trouve;
        }
        catch { return false; }
    }

    // ------------------------------------------------------------------ dossiers
    // Dossier des pipelines compilés : LARP_PIPELINE_CACHE_DIR (réglage de lancement) sinon cache\pipelines.
    public static string DossierCache(Manifeste r)
    {
        var m = r.MoteurTest();
        if (m != null) return m.Value.cache;
        return r.X(r.Test?.Cache);
    }

    public static string DossierPipelines(Manifeste r)
    {
        try
        {
            if (r.VariablesEffectives().TryGetValue("LARP_PIPELINE_CACHE_DIR", out var v) && !string.IsNullOrWhiteSpace(v.valeur)) return v.valeur;
        }
        catch { }
        var c = DossierCache(r);
        return string.IsNullOrEmpty(c) ? null : Path.Combine(c, "pipelines");
    }

    static string Impact(Manifeste r)
    {
        try
        {
            var m = Regex.Match(File.ReadAllText(r.X(@"{installation}\BUILD.txt")), @"Shader Cache Impact vs [^:\r\n]*:\s*(\w+)", RegexOptions.IgnoreCase);
            return m.Success ? m.Groups[1].Value.ToUpperInvariant() : null;
        }
        catch { return null; }
    }

    static (long octets, long fichiers, bool complet) Mesurer(string dossier, int budgetMs)
    {
        long o = 0, f = 0;
        var sw = Stopwatch.StartNew();
        try
        {
            if (string.IsNullOrEmpty(dossier) || !Directory.Exists(dossier)) return (0, 0, true);
            foreach (var fi in new DirectoryInfo(dossier).EnumerateFiles("*", SearchOption.AllDirectories))
            {
                o += fi.Length;
                f++;
                if ((f & 1023) == 0 && sw.ElapsedMilliseconds > budgetMs) return (o, f, false);
            }
        }
        catch { }
        return (o, f, true);
    }

    // Dossier de blobs le plus récent : celui du pilote actuel (un dossier par carte et par version de pilote).
    static DirectoryInfo BlobsActuels(string pipelines)
    {
        try
        {
            if (string.IsNullOrEmpty(pipelines) || !Directory.Exists(pipelines)) return null;
            return new DirectoryInfo(pipelines).GetDirectories("blobs-*").OrderByDescending(d => d.LastWriteTimeUtc).FirstOrDefault();
        }
        catch { return null; }
    }

    static long CompterBlobs(string pipelines)
    {
        var d = BlobsActuels(pipelines);
        return d == null ? 0 : Mesurer(d.FullName, 20000).fichiers;
    }

    // ------------------------------------------------------------------ état du cache
    public static object Etat(Hote h, Manifeste r)
    {
        bool supporte = Capacite(r, out var raison);
        var pipes = DossierPipelines(r);
        var cache = DossierCache(r);
        var actuels = BlobsActuels(pipes);
        long blobs = 0, octets = 0, anciensOctets = 0;
        int anciens = 0;
        bool complet = true;
        if (pipes != null && Directory.Exists(pipes))
        {
            var (o, _, c) = Mesurer(pipes, 6000);
            octets = o; complet = c;
            if (actuels != null)
            {
                var (_, fa, _) = Mesurer(actuels.FullName, 6000);
                blobs = fa;
                foreach (var d in new DirectoryInfo(pipes).GetDirectories("blobs-*").Where(x => x.FullName != actuels.FullName))
                {
                    anciens++;
                    anciensOctets += Mesurer(d.FullName, 3000).octets;
                }
            }
        }
        var shaders = cache == null ? (0L, 0L, true) : Mesurer(Path.Combine(cache, "shaders"), 3000);
        octets += shaders.Item1;

        var liste = pipes == null ? null : Path.Combine(pipes, "created-pipelines.bin");
        DateTime? listeMaj = liste != null && File.Exists(liste) ? File.GetLastWriteTime(liste) : null;
        var prep = Lire().TryGetValue(r.Id, out var p0) ? p0 : null;
        var version = r.VersionLue();
        var pilote = string.Join(" | ", Rapport.Cartes());
        var impact = Impact(r);

        // Faut-il proposer de préparer ? Seulement si le moteur sait le faire.
        string pourquoi = null;
        if (supporte)
        {
            if (blobs == 0) pourquoi = Langue.T("Le cache de shaders est vide : le premier lancement serait long.", "The shader cache is empty: the first launch would be long.");
            else if (prep != null && prep.Pilote != null && prep.Pilote != pilote)
                pourquoi = Langue.T("Le pilote graphique a changé : le moteur refait ses shaders pour cette version du pilote.", "The graphics driver changed: the engine rebuilds its shaders for this driver version.");
            else if (prep != null && prep.Version != null && prep.Version != version && impact != "NONE")
                pourquoi = Langue.T("Le moteur a changé de version" + (impact != null ? $" (cache : {impact})" : "") + " : une partie des shaders est à refaire.",
                    "The engine changed version" + (impact != null ? $" (cache: {impact})" : "") + ": some shaders must be rebuilt.");
        }
        // Mémorise l'état actuel comme point de départ pour repérer les prochains changements.
        if (supporte && blobs > 0 && (prep == null || (pourquoi == null && (prep.Version != version || prep.Pilote != pilote))))
            Ecrire(r.Id, new PrepShaders
            {
                Version = version, Impact = impact, Pilote = pilote, Date = prep?.Date, DureeS = prep?.DureeS ?? 0,
                Pipelines = prep?.Pipelines ?? 0, Blobs = blobs, Ratio = prep?.Ratio ?? 0,
            });

        return new
        {
            runner = r.Id,
            nom = $"{r.Nom} {version}".Trim(),
            supporte,
            raison,
            dossier = cache,
            octets,
            complet,
            blobs,
            anciens,
            anciensOctets,
            liste = listeMaj?.ToString("o"),
            ecriture = actuels?.LastWriteTime.ToString("o"),
            derniere = prep?.Date,
            dureeS = prep?.DureeS,
            propose = pourquoi != null,
            pourquoi,
            jeuEnCours = Garde.JeuEnCours(h.Runners) || h.Banc.Actif,
            enCours = h.PreparationEnCours,
            impact,
        };
    }

    // ------------------------------------------------------------------ vider les blobs
    public static object ViderBlobs(Hote h, Manifeste r)
    {
        if (Garde.JeuEnCours(h.Runners)) throw new InvalidOperationException(Langue.T("Ferme le jeu avant de vider les shaders.", "Close the game before clearing the shaders."));
        var pipes = DossierPipelines(r);
        if (string.IsNullOrEmpty(pipes) || !Directory.Exists(pipes)) return new { liberesMo = 0L };
        long octets = 0;
        foreach (var d in new DirectoryInfo(pipes).GetDirectories("blobs-*"))
        {
            octets += Mesurer(d.FullName, 10000).octets;
            d.Delete(true);
        }
        Journal.Ecrire($"Shaders compilés supprimés ({octets / 1048576} Mo) : {pipes}");
        return new { liberesMo = octets / 1048576 };
    }

    // ------------------------------------------------------------------ préparation
    static void Tuer(Process lanceur, string exe)
    {
        try { if (lanceur != null && !lanceur.HasExited) lanceur.Kill(true); } catch { }
        try
        {
            foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
            {
                try
                {
                    if (string.Equals(Natif.CheminProcessus(p.Id), exe, StringComparison.OrdinalIgnoreCase)) p.Kill(true);
                }
                catch { }
                finally { p.Dispose(); }
            }
        }
        catch { }
    }

    public static async Task<object> Preparer(Hote h, Manifeste r, CancellationToken ct)
    {
        if (Garde.JeuEnCours(h.Runners)) throw new InvalidOperationException(Langue.T("Ferme le jeu avant de préparer les shaders.", "Close the game before preparing shaders."));
        if (h.Banc.Actif) throw new InvalidOperationException(Langue.T("Un test automatique est en cours : attends sa fin.", "An automatic test is running: wait for it to finish."));
        if (!Capacite(r, out var raison)) throw new InvalidOperationException(raison);
        var moteur = r.MoteurTest().Value;
        var pipes = DossierPipelines(r);
        var dossierJournal = Path.Combine(Dossiers.Donnees, "shaders");
        Directory.CreateDirectory(dossierJournal);
        var journal = Path.Combine(dossierJournal, $"preparation-{Dossiers.Nom(r.Id)}.log");
        var plantages = r.X(r.Plantages);
        long crash0 = 0;
        try { if (!string.IsNullOrEmpty(plantages) && File.Exists(plantages)) crash0 = new FileInfo(plantages).Length; } catch { }
        var ancien = Lire().TryGetValue(r.Id, out var a0) ? a0 : null;
        double ratio = ancien != null && ancien.Ratio > 0.2 && ancien.Ratio < 1.5 ? ancien.Ratio : 0.85;

        var plus = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LARP_PRELOAD"] = "1",
            ["LARP_PRELOAD_FLUSH_S"] = "300",
        };
        long blobs0 = await Task.Run(() => CompterBlobs(pipes), ct);
        var debut = DateTime.Now;
        var (lanceur, exe) = r.LancerTest(moteur.donnees, null, null, plus, journal);

        int? total = null;
        string etape = "demarrage";
        long blobsMaintenant = blobs0;
        Task<long> comptage = null;
        DateTime dernierCompte = DateTime.MinValue;
        string texteJournal = "";
        try
        {
            while (true)
            {
                await Task.Delay(1000);
                if (ct.IsCancellationRequested) throw new OperationCanceledException(ct);
                texteJournal = Diagnostic.LireFin(journal, 1_000_000);
                var q = Regex.Match(texteJournal, @"are queued listed=\d+ queued=(\d+)");
                if (q.Success) { total = int.Parse(q.Groups[1].Value, CultureInfo.InvariantCulture); etape = "compilation"; }
                if (texteJournal.Contains("every queued one is made", StringComparison.Ordinal)) etape = "ecriture";
                bool fini = lanceur.HasExited;

                if (comptage != null && comptage.IsCompleted)
                {
                    try { blobsMaintenant = comptage.Result; } catch { }
                    comptage = null;
                }
                if (comptage == null && !fini && (DateTime.Now - dernierCompte).TotalSeconds >= 5)
                {
                    dernierCompte = DateTime.Now;
                    comptage = Task.Run(() => CompterBlobs(pipes));
                }
                var secondes = (int)(DateTime.Now - debut).TotalSeconds;
                if (secondes > 45 * 60) throw new TimeoutException(Langue.T("La préparation dure plus de 45 minutes : arrêtée.", "Preparation has been running for more than 45 minutes: stopped."));

                double? pct = null;
                if (total is int t && t > 0)
                {
                    double estimation = t * ratio;
                    if (etape == "ecriture") pct = 0.97;
                    else if (blobs0 < estimation * 0.5) pct = Math.Clamp((blobsMaintenant - blobs0) / Math.Max(1.0, estimation - blobs0), 0, 0.96);
                }
                h.Emettre("shaders", new
                {
                    runner = r.Id, enCours = true, etape, pct,
                    texte = etape switch
                    {
                        "compilation" => Langue.T("Compilation des shaders", "Compiling shaders"),
                        "ecriture" => Langue.T("Écriture du cache sur le disque", "Writing the cache to disk"),
                        _ => Langue.T("Démarrage du moteur", "Starting the engine"),
                    },
                    ecoule = secondes, total, ecrits = Math.Max(0, blobsMaintenant - blobs0),
                });
                if (fini) break;
            }
        }
        catch
        {
            Tuer(lanceur, exe);
            h.Emettre("shaders", new { runner = r.Id, enCours = false, fin = true, ok = false, texte = "" });
            throw;
        }

        int code;
        try { code = lanceur.ExitCode; } catch { code = 0; }
        texteJournal = Diagnostic.LireFin(journal, 1_000_000);
        bool confirme = texteJournal.Contains("preload done", StringComparison.Ordinal);
        Tuer(null, exe);   // un processus resté ouvert ne doit pas rester caché
        long blobsFin = await Task.Run(() => CompterBlobs(pipes));
        var secondesFin = (int)(DateTime.Now - debut).TotalSeconds;

        if (code == 0 && confirme)
        {
            var made = Regex.Match(texteJournal, @"every queued one is made[^\r\n]*?\bmade=(\d+)");
            int pipelines = made.Success ? int.Parse(made.Groups[1].Value, CultureInfo.InvariantCulture) : total ?? 0;
            var neuf = new PrepShaders
            {
                Version = r.VersionLue(), Impact = Impact(r), Pilote = string.Join(" | ", Rapport.Cartes()), Date = DateTime.Now.ToString("o"),
                DureeS = secondesFin, Pipelines = pipelines, Blobs = blobsFin,
                Ratio = total is int t2 && t2 > 0 && blobsFin > 0 ? Math.Round(blobsFin / (double)t2, 3) : ancien?.Ratio ?? 0,
            };
            Ecrire(r.Id, neuf);
            var texte = Langue.T($"Shaders prêts en {secondesFin / 60} min {secondesFin % 60:00} s ({pipelines} pipelines).", $"Shaders ready in {secondesFin / 60} min {secondesFin % 60:00} s ({pipelines} pipelines).");
            h.Emettre("shaders", new { runner = r.Id, enCours = false, fin = true, ok = true, texte });
            return new { ok = true, texte, secondes = secondesFin, pipelines, blobs = blobsFin };
        }

        // Échec : le diagnostic donne une cause si le moteur a planté.
        string detail = null;
        try
        {
            long tailleCrash = !string.IsNullOrEmpty(plantages) && File.Exists(plantages) ? new FileInfo(plantages).Length : 0;
            var c = Diagnostic.Construire(r, code, null, texteJournal, Diagnostic.LireFin(plantages, 200_000, crash0 <= tailleCrash ? crash0 : 0));
            var cause = Diagnostic.Evaluer(c).Causes.FirstOrDefault(x => x.Id != "inconnue");
            if (cause != null) detail = cause.Titre + " : " + cause.Explication;
        }
        catch (Exception ex) { Journal.Ecrire(ex, "préparation des shaders : diagnostic"); }
        var msg = Langue.T($"Le moteur s'est arrêté avant la fin (code {Diagnostic.Hex(code)}).", $"The engine stopped before the end (code {Diagnostic.Hex(code)}).")
            + (confirme ? "" : Langue.T(" Il n'a pas confirmé la fin de la préparation.", " It did not confirm the end of the preparation."))
            + (detail != null ? " " + detail : "");
        h.Emettre("shaders", new { runner = r.Id, enCours = false, fin = true, ok = false, texte = msg });
        throw new InvalidOperationException(msg);
    }
}
