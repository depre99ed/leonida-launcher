using System.Diagnostics;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// Le cœur du launcher, sans fenêtre : commandes de l'interface, runners, état.
sealed partial class Hote
{
    public readonly Etat Etat = Etat.Charger();
    public List<Manifeste> Runners = Registre.Charger();
    readonly Dictionary<string, Fiche> fiches = new();
    public Action<string, object> Emettre = (_, _) => { };
    // Exécute sur le fil de l'interface (la fenêtre le remplace ; sans fenêtre, tout de suite).
    public Action<Action> SurFil = a => a();
    public readonly Suivi Suivi;
    public readonly Banc Banc;

    public Hote()
    {
        Suivi = new Suivi(this);
        Banc = new Banc(this);
        Manifeste.DossierJeuGlobal = Etat.DossierJeu;
        // Pas de dossier du jeu choisi dans le launcher : celui qu'un runner connaît déjà (son game-dir.txt), pour les runners qui n'en ont pas (ex. VODKA).
        Manifeste.DossierJeuGlobal ??= Runners.Select(r => r.DossierDuJeu()).FirstOrDefault(d => d != null);
        Langue.Definir(Etat.Langue);
    }

    public Manifeste Actif =>
        Runners.FirstOrDefault(r => r.Id == Etat.RunnerActif) ?? Runners.FirstOrDefault(r => r.EstLarp) ?? Runners.FirstOrDefault();

    public Manifeste Runner(string id) =>
        (string.IsNullOrEmpty(id) ? Actif : Runners.FirstOrDefault(r => r.Id == id)) ?? throw new InvalidOperationException("Runner introuvable.");

    public Fiche FicheDe(Manifeste m)
    {
        var n = m?.NomFiche ?? "";
        if (!fiches.TryGetValue(n, out var f)) fiches[n] = f = Fiche.Charger(n, Langue.Code);
        return f;
    }

    public string NomPreset(Manifeste m) =>
        m != null && Etat.PresetActif.TryGetValue(m.Id, out var id) ? Presets.Nom(m, FicheDe(m), id) : null;

    public string DossierJeu() =>
        (Actif != null ? Actif.DossierDuJeu() : null) ?? Runners.Select(r => r.DossierDuJeu()).FirstOrDefault(d => d != null)
        ?? (Jeu.Valide(Manifeste.DossierJeuGlobal) ? Manifeste.DossierJeuGlobal : null);

    // Nom montré dans l'interface : celui choisi par le joueur, sinon celui du runner.
    public string NomAffiche(Manifeste r) =>
        r != null && Etat.NomsAffiches.TryGetValue(r.Id, out var n) && !string.IsNullOrWhiteSpace(n) ? n : r?.Nom;

    // Renomme un runner à l'affichage seulement : ni son identifiant, ni son dossier, ni sa fiche ne changent
    // (les mises à jour, les presets et l'historique le retrouvent par son identifiant). Nom vide : on revient au nom d'origine.
    public object RenommerRunner(string id, string nom)
    {
        var r = Runner(id);
        nom = new string((nom ?? "").Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (nom.Length > 40) throw new InvalidDataException(Langue.T("Nom trop long (40 caractères au plus).", "Name too long (40 characters at most)."));
        if (nom.Length == 0 || nom == r.Nom) Etat.NomsAffiches.Remove(r.Id); else Etat.NomsAffiches[r.Id] = nom;
        Etat.Sauver();
        return Init();
    }

    // Le launcher sait mettre ce runner à jour : LARP/T2 installé par lui, ou programme GitHub (VODKA…) venu d'un zip de release.
    static bool MajAutomatique(Manifeste r) =>
        r.Origine?.Depot != null && (r.EstLarp || (string.Equals(r.Origine.Type, "github", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(r.Origine.Fichier) && !string.IsNullOrEmpty(r.Exe)));

    object VueRunner(Manifeste r, Manifeste actif) => new
    {
        id = r.Id,
        nom = NomAffiche(r),
        nomOrigine = r.Nom,
        renomme = Etat.NomsAffiches.ContainsKey(r.Id),
        version = r.VersionLue(),
        saveur = r.Saveur(),
        type = r.EstLarp ? "larp" : "exe",
        dossier = r.X(r.Dossier),
        installe = r.Installe,
        actif = r == actif,
        maj = Etat.MajDispo.TryGetValue(r.Id, out var v) ? v : null,
        preset = NomPreset(r),
        presetId = Etat.PresetActif.TryGetValue(r.Id, out var pid) ? pid : null,
        journal = !string.IsNullOrEmpty(r.CheminJournal),
        plantages = !string.IsNullOrEmpty(r.Plantages),
        outils = (r.Outils ?? new()).Select(o => o.Nom).ToList(),
        note = r.Note,
        console = r.ProfilConsole == "series-x" ? "Series X" : "Series S",
        testable = r.MoteurTest() != null,
        origine = r.Origine?.Type,
        majAuto = MajAutomatique(r),
    };

    public object Init()
    {
        var actif = Actif;
        return new
        {
            runners = Runners.Select(r => VueRunner(r, actif)).ToList(),
            actif = actif?.Id,
            pc = Pc.Infos(),
            jeu = Suivi.EtatJeu(),
            derniereSession = Sessions.Derniere(),
            fond = DossierJeu() != null,
            dossierJeu = DossierJeu(),
            titreJeu = Jeu.Titre(DossierJeu()),
            banc = Banc.Actif ? new { enCours = true, id = Banc.Courant?.Id, progression = Banc.Progression } : null,
            marque = Marque.Nom,
            version = Version,
            majLauncher = Etat.MajLauncher != null ? new { version = Etat.MajLauncher.Version, nom = Etat.MajLauncher.Nom } : null,
            majs = Majs.Where(m => m.Auto).Select(VueMaj).ToList(),
            accueilli = Etat.Accueilli,
            sauvegardesProposees = Etat.ImportSauvegardesPropose,
            importDiffere = Etat.ImportDiffere?.Count > 0,
            langue = Langue.Code,
            depot = Marque.Depot,
            runnerDefaut = Marque.RunnerDefaut,
        };
    }

    public static string Version => typeof(Hote).Assembly.GetName().Version is Version v ? $"{v.Major}.{v.Minor}.{v.Build}" : "1.0.0";

    public void Lancer()
    {
        var r = Actif ?? throw new InvalidOperationException("Aucun runner : ajoute-en un dans l'onglet Runners.");
        if (Banc.Actif) throw new InvalidOperationException("Un test automatique est en cours : attends sa fin ou annule-le.");
        if (Garde.JeuEnCours(Runners)) throw new InvalidOperationException("Le jeu tourne déjà.");
        var p = r.Lancer();
        Suivi.Lance(r, p);
    }

    public void Recharger()
    {
        Runners = Registre.Charger();
        fiches.Clear();
    }

    static readonly HttpClient http = CreerHttp();

    static HttpClient CreerHttp()
    {
        var c = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("Leonida/1.0");
        c.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
        return c;
    }

    public string CheminAOuvrir(JsonNode p)
    {
        var quoi = Json.S(p, "quoi") ?? "";
        if (quoi == "donnees") return Dossiers.Donnees;
        if (quoi == "tests") return Dossiers.Tests;
        if (quoi.StartsWith("test:")) return Banc.CheminTest(quoi[5..]);
        if (quoi.StartsWith("recap:")) return Path.Combine(Banc.CheminTest(quoi[6..]), "recap.png");
        var r = Runner(Json.S(p, "runner"));
        if (quoi == "dossier") return r.X(r.Dossier);
        if (quoi == "journal") return r.X(r.CheminJournal);
        if (quoi == "plantages") return r.X(r.Plantages);
        if (quoi.StartsWith("fichier:")) return r.X(r.Fichier(quoi[8..])?.Chemin);
        if (quoi.StartsWith("outil:") && int.TryParse(quoi[6..], out var i) && r.Outils != null && i >= 0 && i < r.Outils.Count) return r.X(r.Outils[i].Chemin);
        return null;
    }

    public void Ouvrir(JsonNode p)
    {
        var chemin = CheminAOuvrir(p);
        if (string.IsNullOrEmpty(chemin) || !(File.Exists(chemin) || Directory.Exists(chemin)))
            throw new FileNotFoundException("Introuvable : " + (chemin ?? "?"));
        var ext = Path.GetExtension(chemin).ToLowerInvariant();
        if (ext is ".log" or ".ini" or ".txt")
            Process.Start(new ProcessStartInfo("notepad.exe", "\"" + chemin + "\"") { UseShellExecute = true });
        else
            Process.Start(new ProcessStartInfo(chemin) { UseShellExecute = true, WorkingDirectory = Directory.Exists(chemin) ? chemin : Path.GetDirectoryName(chemin) });
    }

    public object AjouterRunner(JsonNode p)
    {
        var m = p?["proposition"].Deserialize<Manifeste>(Json.Options) ?? throw new InvalidDataException("Proposition manquante.");
        var nom = (Json.S(p, "nom") ?? m.Nom ?? "").Trim();
        if (nom.Length == 0) throw new InvalidDataException("Donne un nom au runner.");
        m.Nom = nom;
        if (!m.EstLarp)
        {
            var v = (Json.S(p, "version") ?? "").Trim();
            m.Version = v.Length > 0 ? v : null;
            if (p?["arguments"] != null) m.Arguments = Json.S(p, "arguments");
        }
        var copie = Registre.Copie(m);
        copie.Completer();
        var id = IdUnique($"{nom}-{copie.VersionLue()}", Runners);
        m.Id = id;
        Json.Ecrire(Path.Combine(Dossiers.Runners, id + ".json"), m);
        Recharger();
        if (Runners.Count == 1) { Etat.RunnerActif = id; Etat.Sauver(); }
        AppliquerImportDiffere(Runner(id));
        return Init();
    }

    public object RetirerRunner(string id)
    {
        var r = Runner(id);
        if (r.Source != null && File.Exists(r.Source))
            File.Move(r.Source, Path.Combine(Dossiers.Corbeille, $"{DateTime.Now:yyyyMMdd-HHmmss} runner {Path.GetFileName(r.Source)}"));
        if (Etat.NomsAffiches.Remove(r.Id)) Etat.Sauver();
        Recharger();
        return Init();
    }

    // Commandes qui n'ont pas besoin de la fenêtre.
    public object Executer(string m, JsonNode p)
    {
        Manifeste R() => Runner(Json.S(p, "runner"));
        switch (m)
        {
            case "runner.choisir":
                Etat.RunnerActif = Runner(Json.S(p, "id")).Id;
                Etat.Sauver();
                return Init();
            case "jeu.lancer": Lancer(); return null;
            case "jeu.arreter": Suivi.Arreter(); return null;

            case "reglages.lire": { var r = R(); return Reglages.Vue(r, FicheDe(r), Runners); }
            case "reglages.appliquer":
            {
                var r = R();
                var ch = p?["changements"].Deserialize<List<Changement>>(Json.Options) ?? new();
                var n = Reglages.Appliquer(r, FicheDe(r), ch, "Réglages", Runners);
                if (n > 0) { Etat.PresetActif.Remove(r.Id); Etat.Sauver(); }
                return n;
            }
            case "panneau.lire": { var r = R(); return PanneauF9.Vue(r, Runners); }
            case "panneau.ecrire": { var r = R(); return PanneauF9.Ecrire(r, p, Runners); }
            case "historique.lister": return Reglages.Historique(R());
            case "historique.restaurer":
            {
                var r = R();
                var n = Reglages.Restaurer(r, FicheDe(r), Json.S(p, "id"), Runners);
                if (n > 0) { Etat.PresetActif.Remove(r.Id); Etat.Sauver(); }
                return n;
            }

            case "presets.lister": { var r = R(); return Presets.Lister(r, FicheDe(r), Etat); }
            case "presets.apercu": { var r = R(); return Presets.Apercu(r, FicheDe(r), Json.S(p, "id")); }
            case "presets.charger": { var r = R(); return Presets.Charger(r, FicheDe(r), Json.S(p, "id"), Etat, Runners); }
            case "presets.enregistrer":
            {
                var r = R();
                var id = Presets.Enregistrer(r, FicheDe(r), Json.S(p, "nom"));
                Etat.PresetActif[r.Id] = id;
                Etat.Sauver();
                return id;
            }
            case "presets.remplacer":
            {
                var r = R();
                var id = Json.S(p, "id");
                Presets.Remplacer(r, FicheDe(r), id);
                Etat.PresetActif[r.Id] = id;
                Etat.Sauver();
                return id;
            }
            case "presets.renommer":
            {
                var r = R();
                var ancien = Json.S(p, "id");
                var id = Presets.Renommer(r, ancien, Json.S(p, "nom"));
                if (Etat.PresetActif.TryGetValue(r.Id, out var a) && a == ancien) { Etat.PresetActif[r.Id] = id; Etat.Sauver(); }
                return id;
            }
            case "presets.dupliquer": { var r = R(); return Presets.Dupliquer(r, FicheDe(r), Json.S(p, "id")); }
            case "presets.supprimer":
            {
                var r = R();
                var id = Json.S(p, "id");
                Presets.Supprimer(r, id);
                if (Etat.PresetActif.TryGetValue(r.Id, out var a) && a == id) { Etat.PresetActif.Remove(r.Id); Etat.Sauver(); }
                return null;
            }

            case "tests.options": return OptionsTests();
            case "tests.lancer":
            {
                var plan = p?["plan"].Deserialize<PlanTest>(Json.Options) ?? throw new InvalidDataException("Plan de test manquant.");
                if (plan.Type == "auto") plan = PlanAuto(Json.S(p, "runner"));
                return Banc.Lancer(plan);
            }
            case "tests.departs":
            {
                var r = Runner(Json.S(p, "runner"));
                return Depart.Lister(r.MoteurTest()?.donnees ?? Sauv.DossierDonnees(r));
            }
            case "tests.garder":
            {
                if (Garde.JeuEnCours(Runners)) throw new InvalidOperationException(Langue.T("Le jeu tourne : ferme-le avant de garder une sauvegarde.", "The game is running: close it before keeping a save."));
                var r = Runner(Json.S(p, "runner"));
                var donnees = r.MoteurTest()?.donnees ?? Sauv.DossierDonnees(r) ?? throw new InvalidOperationException("Dossier de données introuvable.");
                var depart = Json.S(p, "depart");
                var nom = Json.S(p, "nom");
                return Depart.GarderEmplacement(donnees, depart, nom, $"{r.Nom} {r.VersionLue()}".Trim());
            }
            case "tests.oublierDepart": Depart.Oublier(Json.S(p, "depart")); return null;
            case "tests.annuler": Banc.Annuler(); return null;
            case "tests.lister": return Banc.Lister();
            case "tests.lire": return Banc.Lire(Json.S(p, "id"));
            case "tests.supprimer": Banc.Supprimer(Json.S(p, "id")); return Banc.Lister();

            case "runners.ajouter": return AjouterRunner(p);
            case "runners.retirer": return RetirerRunner(Json.S(p, "id"));
            case "runners.renommer": return RenommerRunner(Json.S(p, "id"), Json.S(p, "nom"));
            case "systeme.ouvrir": Ouvrir(p); return null;
            case "jeu.choisir": return ChoisirJeu(Json.S(p, "dossier"));
            case "accueil.terminer": Etat.Accueilli = true; Etat.Sauver(); return Init();
            case "langue.choisir":
                Etat.Langue = Json.S(p, "langue") == "en" ? "en" : "fr";
                Etat.Sauver();
                Langue.Definir(Etat.Langue);
                fiches.Clear();
                return Init();
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }

    // Mode sans fenêtre : écrit ce que l'interface recevrait (sert à vérifier et à préparer la maquette).
    public void Exporter(string dossier)
    {
        Directory.CreateDirectory(dossier);
        void E(string nom, Func<object> f)
        {
            object v;
            try { v = f(); } catch (Exception ex) { v = new { erreur = ex.ToString() }; }
            File.WriteAllText(Path.Combine(dossier, nom + ".json"), JsonSerializer.Serialize(v, Json.Options), Json.Utf8);
        }
        E("init", Init);
        foreach (var r in Runners)
        {
            var fi = FicheDe(r);
            E("reglages-" + r.Id, () => Reglages.Vue(r, fi, Runners));
            E("presets-" + r.Id, () => Presets.Lister(r, fi, Etat));
            E("historique-" + r.Id, () => Reglages.Historique(r));
            E("variables-" + r.Id, () => r.VariablesEffectives().ToDictionary(k => k.Key, k => k.Value.valeur + " (" + k.Value.source + ")"));
            foreach (var pr in Presets.Lister(r, fi, Etat))
                E("apercu-" + r.Id + "-" + pr.Id.Replace(':', '-'), () => Presets.Apercu(r, fi, pr.Id));
        }
        E("tests-options", OptionsTests);
        E("tests", Banc.Lister);
        foreach (var t in Banc.Lister()) E("test-" + t.Id, () => Banc.Lire(t.Id));
    }

    // Ce que l'écran « Nouveau test » propose : runners testables et presets de chacun.
    public object OptionsTests() => new
    {
        runners = Runners.Select(r => new
        {
            id = r.Id, nom = NomAffiche(r), version = r.VersionLue(), testable = r.MoteurTest() != null, raison = r.RaisonNonTestable(),
            presets = Presets.Lister(r, FicheDe(r), Etat).Select(x => new { id = x.Id, nom = x.Nom, type = x.Type, actif = x.Actif }).ToList(),
        }).ToList(),
        actif = Actif?.Id,
        secondesParEssai = Banc.SecondesParEssai,
        dureesPhases = new { immobile = Banc.DureeImmobile, marche = Banc.DureeMarche },
    };

    // Test du premier lancement : les profils prêts, du plus léger au plus beau, un passage chacun ;
    // le plus beau qui tient 30 fps est appliqué à la fin (avec historique, donc réversible).
    public PlanTest PlanAuto(string runnerId)
    {
        var r = Runner(runnerId);
        var profils = FicheDe(r).Profils;
        if (profils.Count == 0) throw new InvalidOperationException($"Pas de profils prêts pour {r.Nom}.");
        return new PlanTest
        {
            Nom = "Meilleurs réglages pour ce PC", Type = "auto", Passages = 1, AppliquerMeilleur = true, Sauvegarde = r.Id,
            Variantes = profils.Select(x => new VarianteTest { Runner = r.Id, Preset = "profil:" + x.Id, Etiquette = x.Nom }).ToList(),
        };
    }
}
