using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// Le banc de test : joue chaque variante depuis une copie fraîche de la sauvegarde du joueur,
// tourne la caméra, mesure immobile puis en marchant, capture l'image, ferme le jeu, recommence.
// Les vraies sauvegardes et les vrais réglages ne sont jamais touchés.
sealed class Banc
{
    // Parcours (secondes) : environ 3 min 15 par essai, chargement compris.
    public const int Pose = 15, Stabilisation = 25, DureeImmobile = 45, DureeMarche = 45, ChargementMax = 900;
    public const int SecondesParEssai = 60 + Pose + 2 + Stabilisation + DureeImmobile + DureeMarche + 20;
    const int TourCameraMs = 1500, DrawsEnJeu = 2000;

    static readonly Regex RxTitre = new(@"(\d+) fps ?([\d.]+) ms/frame (\d+) draws", RegexOptions.Compiled);
    static readonly Regex RxEcran = new(@"\| (\d+) fps à l'écran", RegexOptions.Compiled);

    readonly Hote h;
    CancellationTokenSource annul;
    Task tache;
    string dossier;
    public ResultatTest Courant;
    public object Progression;
    public int? PidJeu;

    public Banc(Hote h) { this.h = h; }

    public bool Actif => annul != null;
    public Task Tache => tache;

    // ---------------------------------------------------------------- démarrage
    public JsonNode Lancer(PlanTest plan)
    {
        if (Actif) throw new InvalidOperationException("Un test est déjà en cours.");
        if (Garde.JeuEnCours(h.Runners)) throw new InvalidOperationException("Le jeu tourne : ferme-le avant de lancer un test.");
        if (plan?.Variantes == null || plan.Variantes.Count == 0) throw new InvalidDataException("Rien à tester.");
        if (plan.Type != "auto" && plan.Variantes.Count < 2) throw new InvalidDataException("Il faut au moins deux choses à comparer.");
        if (plan.Variantes.Count > 26) throw new InvalidDataException("26 variantes au plus par test.");
        Manifeste.DossierJeuGlobal ??= h.DossierJeu();
        plan.Passages = Math.Clamp(plan.Passages, 1, 3);

        for (int i = 0; i < plan.Variantes.Count; i++)
        {
            var v = plan.Variantes[i];
            v.Id = ((char)('A' + i)).ToString();
            var r = h.Runner(v.Runner);
            if (r.MoteurTest() == null) throw new InvalidOperationException(Langue.T($"{r.Nom} ne peut pas être testé : ", $"{r.Nom} cannot be tested: ") + r.RaisonNonTestable());
            // Vérifié avant de commencer : un runner qui ne trouverait pas le jeu ferait perdre tout le test au lieu d'échouer au bout de 30 min.
            if (r.DossierDuJeu() == null) throw new InvalidOperationException(Langue.T($"{r.Nom} ne trouve pas le dossier du jeu : choisis-le dans l'onglet Runners.", $"{r.Nom} cannot find the game folder: pick it in the Runners tab."));
            v.Etiquette = string.IsNullOrWhiteSpace(v.Etiquette) ? r.Nom : v.Etiquette.Trim();
            v.Changements ??= new();
        }
        var sauve = h.Runner(string.IsNullOrEmpty(plan.Sauvegarde) ? plan.Variantes[0].Runner : plan.Sauvegarde);
        var donnees = sauve.MoteurTest()?.donnees;
        if (donnees == null || !File.Exists(Path.Combine(donnees, "7952987A", "settings.ini")))
            throw new FileNotFoundException($"Pas de sauvegarde ni de réglages à copier pour {sauve.Nom} : lance le jeu une fois avec ce runner.");
        if (h.DossierJeu() == null) throw new FileNotFoundException("Dossier du jeu introuvable.");
        // Sauvegarde de départ : vérifiée avant de commencer (elle doit exister et se lire).
        var departNom = Depart.Resoudre(donnees, plan.Depart)?.Nom;

        var debut = DateTime.Now;
        var nom = string.IsNullOrWhiteSpace(plan.Nom) ? string.Join(Langue.T(" contre ", " vs "), plan.Variantes.Select(v => v.Etiquette)) : plan.Nom.Trim();
        var id = $"{debut:yyyyMMdd-HHmmss}";
        dossier = Path.Combine(Dossiers.Tests, id);
        Directory.CreateDirectory(dossier);
        Json.Ecrire(Path.Combine(dossier, "plan.json"), plan);

        var (l, hh, _) = Natif.ModeEcran();
        Courant = new ResultatTest
        {
            Id = id, Nom = nom, Type = plan.Type, Date = debut.ToString("o"), Etat = "encours", Passages = plan.Passages,
            Pc = Pc.Infos(), TypesCoeurs = Capteurs.TypesCoeurs(), Sauvegarde = sauve.Id, SauvegardeNom = sauve.Nom, DepartNom = departNom,
            Affichage = l > 0 ? Langue.T($"{l}×{hh} sans bordure", $"{l}×{hh} borderless") : null,
            Variantes = plan.Variantes.Select(v =>
            {
                var r = h.Runner(v.Runner);
                return new ResultatVariante
                {
                    Id = v.Id, Etiquette = v.Etiquette, Detail = v.Detail, Runner = r.Id, RunnerNom = $"{r.Nom} {r.VersionLue()}".Trim(),
                    PresetNom = string.IsNullOrEmpty(v.Preset) ? null : Presets.Nom(r, h.FicheDe(r), v.Preset),
                };
            }).ToList(),
        };
        var instantane = Sauver();
        annul = new CancellationTokenSource();
        var ct = annul.Token;
        tache = Task.Run(() => Executer(plan, sauve, ct));
        return instantane;
    }

    public void Annuler() => annul?.Cancel();

    // Écrit le résultat et en renvoie une copie figée : l'interface ne lit jamais l'objet
    // pendant que le test le modifie.
    readonly object verrou = new();
    JsonNode Sauver()
    {
        lock (verrou)
        {
            try
            {
                var texte = JsonSerializer.Serialize(Courant, Json.Options);
                var chemin = Path.Combine(dossier, "resultat.json");
                File.WriteAllText(chemin + ".tmp", texte, Json.Utf8);
                File.Move(chemin + ".tmp", chemin, true);
                return JsonNode.Parse(texte);
            }
            catch (Exception ex) { Journal.Ecrire(ex, "banc"); return null; }
        }
    }

    void Etape(string texte, object plus = null)
    {
        Progression = new { id = Courant.Id, texte, plus };
        h.Emettre("banc", new { enCours = true, id = Courant.Id, texte, plus });
    }

    // ---------------------------------------------------------------- déroulé
    async Task Executer(PlanTest plan, Manifeste sauve, CancellationToken ct)
    {
        var echantillons = plan.Variantes.ToDictionary(v => v.Id, _ => (imm: new List<Echantillon>(), mar: new List<Echantillon>()));
        var reference = Path.Combine(dossier, "sauvegarde");
        var travail = Path.Combine(dossier, "travail");
        try
        {
            Etape("Copie de ta sauvegarde");
            CopierDossier(sauve.MoteurTest().Value.donnees, reference);
            // Même départ pour tous les essais : seul l'emplacement choisi reste dans la copie (les vraies sauvegardes ne sont pas touchées).
            if (!string.IsNullOrEmpty(plan.Depart)) Courant.DepartNom = Depart.Appliquer(reference, plan.Depart);
            var cadence = FrequenceDeBase(sauve);

            int total = plan.Passages * plan.Variantes.Count, numero = 0;
            for (int p = 1; p <= plan.Passages; p++)
                foreach (var v in plan.Variantes)
                {
                    ct.ThrowIfCancellationRequested();
                    numero++;
                    var rv = Courant.Variantes.First(x => x.Id == v.Id);
                    var passage = new Passage { N = p, Debut = DateTime.Now.ToString("o"), Etat = "encours" };
                    rv.Passages.Add(passage);
                    Sauver();
                    try
                    {
                        await Essai(v, rv, passage, reference, travail, cadence, numero, total, echantillons[v.Id], ct);
                        passage.Etat = "ok";
                    }
                    catch (OperationCanceledException) { passage.Etat = "annule"; throw; }
                    catch (Exception ex)
                    {
                        passage.Etat = "echec";
                        passage.Erreur = ex.Message;
                        Journal.Ecrire(ex, $"banc {v.Id}{p}");
                    }
                    finally { await FermerJeu(); }
                    rv.Immobile = Stats(echantillons[v.Id].imm);
                    rv.Marche = Stats(echantillons[v.Id].mar);
                    rv.Score = rv.Immobile != null || rv.Marche != null
                        ? Math.Round(((rv.Immobile?.Med ?? rv.Marche.Med) + (rv.Marche?.Med ?? rv.Immobile.Med)) / 2.0, 1) : null;
                    h.Emettre("test", Sauver());
                }

            Etape("Analyse des résultats");
            Courant.Verdict = Juger(plan);
            try { Recap.Fabriquer(Courant, dossier); Courant.Recap = true; }
            catch (Exception ex) { Journal.Ecrire(ex, "récap"); }
            Courant.Etat = Courant.Variantes.All(v => v.Passages.All(x => x.Etat == "echec")) ? "echec" : "fini";
            if (plan.AppliquerMeilleur && Courant.Verdict?.Gagnant != null) AppliquerMeilleur(plan);
        }
        catch (OperationCanceledException) { Courant.Etat = "annule"; }
        catch (Exception ex)
        {
            Courant.Etat = "echec";
            Courant.Erreur = ex.Message;
            Journal.Ecrire(ex, "banc");
        }
        finally
        {
            await FermerJeu();
            Courant.Fin = DateTime.Now.ToString("o");
            var fini = Sauver();
            SupprimerDossier(travail);
            SupprimerDossier(reference);
            annul?.Dispose();
            annul = null;
            Progression = null;
            h.Emettre("banc", new { enCours = false, id = Courant.Id });
            h.Emettre("test", fini);
        }
    }

    string FrequenceDeBase(Manifeste r)
    {
        try { if (r.VariablesEffectives().TryGetValue("LARP_FRAME_RATE", out var f) && f.valeur.Length > 0) return f.valeur; } catch { }
        return "60";
    }

    Process jeu, lanceur;
    IntPtr fenetre;

    async Task Essai(VarianteTest v, ResultatVariante rv, Passage passage, string reference, string travail, string cadence,
        int numero, int total, (List<Echantillon> imm, List<Echantillon> mar) ech, CancellationToken ct)
    {
        string Prefixe() => $"Essai {numero} sur {total} · {v.Id} · {v.Etiquette}";
        var r = h.Runner(v.Runner);
        var fi = h.FicheDe(r);

        // 1. Copie fraîche de la sauvegarde, réglages de la variante posés dans la copie.
        Etape($"{Prefixe()} · préparation");
        SupprimerDossier(travail);
        CopierDossier(reference, travail);
        var (lancement, options, lignes) = Preparer(r, fi, v, travail);
        if (rv.Reglages.Count == 0) rv.Reglages = lignes;
        if (!options.ContainsKey("frame_rate")) options["frame_rate"] = cadence;

        // 2. Lancement : passe l'écran de profil avec A (script LARP), puis Entrée si besoin.
        var script = Path.Combine(dossier, "entree.txt");
        File.WriteAllText(script, "25s press A\n33s press A\n", Json.Utf8);
        var journal = Path.Combine(dossier, "journaux", $"{v.Id}{passage.N}.log");
        Directory.CreateDirectory(Path.GetDirectoryName(journal));
        var (l, hh, _) = Natif.ModeEcran();
        var plus = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["LARP_INPUT_SCRIPT"] = script,
            ["LARP_CONTROLS"] = "pad",
            ["LARP_DISPLAY_MODE"] = "borderless",
        };
        if (l > 0) plus["LARP_RESOLUTION"] = $"{l}x{hh}";
        Etape($"{Prefixe()} · lancement du jeu");
        (lanceur, var exe) = r.LancerTest(travail, lancement, options, plus, journal);
        var debut = DateTime.Now;

        // 3. Attente du jeu, puis d'être en jeu (plus de 2000 objets dessinés par image).
        Clavier clavier = null;
        DateTime dernierAppui = debut;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            await Task.Delay(1000, ct);
            double s = (DateTime.Now - debut).TotalSeconds;
            if (jeu == null)
            {
                jeu = TrouverProcessus(exe);
                if (jeu != null) { PidJeu = jeu.Id; clavier = new Clavier(jeu.Id, () => fenetre); }
                else if (s > 90) throw new InvalidOperationException("Le jeu ne s'est pas lancé. " + DerniereLigne(journal));
                continue;
            }
            if (jeu.HasExited) throw new InvalidOperationException("Le jeu s'est fermé pendant le chargement. " + DerniereLigne(journal));
            var t = Titre();
            if (t.draws > DrawsEnJeu) break;
            if (s > ChargementMax) throw new TimeoutException($"Toujours pas en jeu après {ChargementMax / 60} min.");
            if (s > 45 && (DateTime.Now - dernierAppui).TotalSeconds >= 15)
            {
                dernierAppui = DateTime.Now;
                await clavier.Appui(Clavier.Entree, 120, ct);
            }
            Etape($"{Prefixe()} · chargement ({(int)s} s)");
        }
        passage.ChargementS = (int)(DateTime.Now - debut).TotalSeconds;
        using var clavierFin = clavier;
        using var capteurs = new Capteurs();

        // 4. Caméra tournée vers le décor, puis le temps que tout se pose.
        Etape($"{Prefixe()} · en jeu");
        await Task.Delay(Pose * 1000, ct);
        if (!await clavier.Appui(Clavier.L, TourCameraMs, ct)) passage.Perturbe = true;
        for (int i = Stabilisation; i > 0; i--)
        {
            Etape($"{Prefixe()} · stabilisation ({i} s)");
            await Task.Delay(1000, ct);
        }

        // 5. Immobile, puis capture (même vue pour toutes les variantes).
        var imm = await Phase(clavier, capteurs, DureeImmobile, "immobile", Prefixe(), null, passage, ct);
        ech.imm.AddRange(imm.Where(Valide));
        passage.Immobile = Stats(imm);
        passage.CourbeImmobile = imm.Where(Valide).Select(e => e.Fps.Value).ToList();
        (passage.CaptureImmobile, passage.BrutImmobile) = Capture(v, rv, passage, "immobile", passage.Immobile, clavier);

        // 6. En marchant : stick gauche en avant, petits coups de caméra pour tourner en rond.
        clavier.Enfoncer(Clavier.W);
        var mar = await Phase(clavier, capteurs, DureeMarche, "marche", Prefixe(), async (i) =>
        {
            if (!clavier.EstEnfoncee(Clavier.W)) clavier.Enfoncer(Clavier.W);
            if (i % 2 == 0) await clavier.Appui(Clavier.L, 150, ct);
        }, passage, ct);
        ech.mar.AddRange(mar.Where(Valide));
        passage.Marche = Stats(mar);
        passage.CourbeMarche = mar.Where(Valide).Select(e => e.Fps.Value).ToList();
        (passage.CaptureMarche, passage.BrutMarche) = Capture(v, rv, passage, "marche", passage.Marche, clavier);
        clavier.ToutRelacher();
        EcrireCsv(Path.Combine(dossier, "mesures", $"{v.Id}{passage.N}.csv"), imm, mar);
    }

    static bool Valide(Echantillon e) => e.Focus && e.Fps != null;

    (int fps, double ms, int draws, int? ecran) Titre()
    {
        try
        {
            jeu.Refresh();
            fenetre = jeu.MainWindowHandle;
            var t = jeu.MainWindowTitle ?? "";
            var m = RxTitre.Match(t);
            if (!m.Success) return (0, 0, 0, null);
            var e = RxEcran.Match(t);
            return (int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture),
                int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), e.Success ? int.Parse(e.Groups[1].Value, CultureInfo.InvariantCulture) : null);
        }
        catch { return (0, 0, 0, null); }
    }

    // Une phase de mesure : un relevé par seconde. Les secondes où le jeu n'est pas devant ne
    // comptent pas (la phase se prolonge, au plus du double).
    async Task<List<Echantillon>> Phase(Clavier clavier, Capteurs capteurs, int secondes, string nom, string prefixe,
        Func<int, Task> action, Passage passage, CancellationToken ct)
    {
        var l = new List<Echantillon>();
        var debut = DateTime.Now;
        int valides = 0, i = 0;
        while (valides < secondes && (DateTime.Now - debut).TotalSeconds < secondes * 2)
        {
            ct.ThrowIfCancellationRequested();
            var prochain = debut.AddSeconds(++i);
            var attente = prochain - DateTime.Now;
            if (attente > TimeSpan.Zero) await Task.Delay(attente, ct);
            if (jeu.HasExited) throw new InvalidOperationException($"Le jeu s'est fermé pendant la mesure ({nom}).");
            var t = Titre();
            // Jeu passé derrière une autre fenêtre : on le ramène devant avant de mesurer.
            if (!clavier.JeuDevant) clavier.Ramener();
            var e = new Echantillon { T = Math.Round((DateTime.Now - debut).TotalSeconds, 1), Focus = clavier.JeuDevant };
            if (t.draws > 0) { e.Fps = t.fps; e.Ms = t.ms; e.Draws = t.draws; e.FpsEcran = t.ecran; }
            capteurs.Lire(e, jeu);
            l.Add(e);
            if (Valide(e)) valides++;
            else if (!e.Focus) passage.Perturbe = true;
            Etape($"{prefixe} · {(nom == "immobile" ? "mesure immobile" : "mesure en marchant")}",
                new { fps = e.Fps, ecran = e.FpsEcran, gpu = e.Gpu, cpu = e.Cpu, reste = Math.Max(0, secondes - valides), total = secondes, devant = e.Focus });
            if (action != null) await action(i);
        }
        return l;
    }

    (string etiquetee, string brute) Capture(VarianteTest v, ResultatVariante rv, Passage p, string phase, StatsPhase st, Clavier clavier)
    {
        if (!clavier.JeuDevant || fenetre == IntPtr.Zero) return (null, null);
        try
        {
            using var bmp = Images.Capturer(fenetre);
            if (bmp == null) return (null, null);
            var nomBrut = $"captures/{v.Id}{p.N}-{phase}-brut.jpg";
            var nom = $"captures/{v.Id}{p.N}-{phase}.jpg";
            Images.SauverJpeg(bmp, Path.Combine(dossier, nomBrut));
            var titre = string.IsNullOrEmpty(v.Detail) ? v.Etiquette : $"{v.Etiquette} · {v.Detail}";
            var ecran = st?.EcranMed != null ? Langue.T($" · {st.EcranMed} à l'écran", $" · {st.EcranMed} on screen") : "";
            var quoi = phase == "immobile" ? Langue.T("immobile", "standing still") : Langue.T("en marchant", "walking");
            var ligne = st != null ? $"{rv.RunnerNom} · {st.Med} {Langue.T("fps de base", "base fps")}{ecran} · {quoi}" : rv.RunnerNom;
            using var et = Images.Etiqueter(bmp, v.Id, titre, ligne);
            Images.SauverJpeg(et, Path.Combine(dossier, nom));
            return (nom, nomBrut);
        }
        catch (Exception ex) { Journal.Ecrire(ex, "capture"); return (null, null); }
    }

    async Task FermerJeu()
    {
        var j = jeu;
        jeu = null;
        PidJeu = null;
        if (j != null)
        {
            try
            {
                if (!j.HasExited)
                {
                    j.Refresh();
                    Clavier.FermerFenetre(j.MainWindowHandle);
                    for (int i = 0; i < 20 && !j.HasExited; i++) await Task.Delay(1000);
                    if (!j.HasExited) j.Kill(true);
                }
            }
            catch (Exception ex) { Journal.Ecrire(ex, "fermeture du jeu (test)"); }
            j.Dispose();
            await Task.Delay(5000);
        }
        try { if (lanceur != null && !lanceur.HasExited) lanceur.Kill(true); } catch { }
        lanceur = null;
        fenetre = IntPtr.Zero;
    }

    static Process TrouverProcessus(string exe)
    {
        Process trouve = null;
        foreach (var p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(exe)))
        {
            var c = trouve == null ? Natif.CheminProcessus(p.Id) : null;
            if (c != null && string.Equals(Path.GetFullPath(c), Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) trouve = p;
            else p.Dispose();
        }
        return trouve;
    }

    static string DerniereLigne(string journal)
    {
        try
        {
            using var fs = new FileStream(journal, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs, Encoding.UTF8);
            var l = sr.ReadToEnd().Split('\n').Select(x => x.Trim()).Where(x => x.Length > 0).LastOrDefault();
            return l == null ? "" : "Dernière ligne du journal : " + (l.Length > 200 ? l[..200] + "…" : l);
        }
        catch { return ""; }
    }

    // ---------------------------------------------------------------- réglages de la variante
    // Base = réglages copiés avec la sauvegarde ; puis le preset ; puis les changements en plus.
    (Dictionary<string, string> lancement, Dictionary<string, string> options, List<LigneHisto> lignes) Preparer(Manifeste r, Fiche fi, VarianteTest v, string travail)
    {
        var contenu = new Dictionary<string, Dictionary<string, string>>();
        if (!string.IsNullOrEmpty(v.Preset))
            foreach (var (f, vals) in Presets.Contenu(r, fi, v.Preset, out _, out _, out _))
                contenu[f] = new Dictionary<string, string>(vals);
        foreach (var c in v.Changements.Where(c => c?.Fichier != null && c.Cle != null))
        {
            if (!contenu.TryGetValue(c.Fichier, out var d)) contenu[c.Fichier] = d = new();
            d[c.Cle] = c.Valeur ?? "";
        }

        var lignes = new List<LigneHisto>();
        var lancement = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var options = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (fic, vals) in contenu)
        {
            var f = r.Fichier(fic);
            if (fic == "jeu")
            {
                var ini = Path.Combine(travail, "7952987A", "settings.ini");
                var regs = LarpIni.Lire(ini).GroupBy(x => x.Cle).ToDictionary(g => g.Key, g => g.First());
                var kv = new List<KeyValuePair<string, string>>();
                foreach (var (k, val) in vals)
                {
                    if (!regs.TryGetValue(k, out var reg) || string.Equals(reg.Valeur, val, StringComparison.Ordinal)) continue;
                    kv.Add(new(k, val));
                    lignes.Add(new LigneHisto { Fichier = fic, Cle = k, Nom = Reglages.NomReglage(fi, regs, null, k), Avant = reg.Valeur, Apres = val,
                        AvantL = Reglages.Etiq(fi, null, k, reg.Valeur), ApresL = Reglages.Etiq(fi, null, k, val) });
                }
                EcrireTolerant(ini, kv);
            }
            else if (f != null)
            {
                var defs = fi.Defs(f);
                var actuel = KvIni.Lire(r.X(f.Chemin));
                var cible = fic == "options" ? options : lancement;
                foreach (var (k, val) in vals)
                {
                    actuel.TryGetValue(k, out var avant);
                    if (string.Equals(avant ?? "", val ?? "", StringComparison.Ordinal)) continue;
                    cible[k] = val ?? "";
                    lignes.Add(new LigneHisto { Fichier = fic, Cle = k, Nom = Reglages.NomReglage(fi, null, defs, k), Avant = avant ?? "", Apres = val ?? "",
                        AvantL = Reglages.Etiq(fi, defs, k, avant ?? ""), ApresL = Reglages.Etiq(fi, defs, k, val ?? "") });
                }
            }
        }
        return (lancement, options, lignes);
    }

    static void EcrireTolerant(string chemin, List<KeyValuePair<string, string>> kv)
    {
        if (kv.Count == 0) return;
        var (texte, bom) = FichierTexte.Lire(chemin);
        foreach (var (cle, val) in kv)
        {
            var rx = new Regex("(?m)^" + Regex.Escape(cle) + @"[ \t]*=[ \t]*[^\r\n]*");
            if (rx.Matches(texte).Count == 1) texte = rx.Replace(texte, _ => cle + " = " + val, 1);
        }
        FichierTexte.Ecrire(chemin, texte, bom);
    }

    // ---------------------------------------------------------------- calculs
    public static StatsPhase Stats(List<Echantillon> tous)
    {
        var l = tous.Where(Valide).ToList();
        if (l.Count < 5) return null;
        var fps = l.Select(e => e.Fps.Value).OrderBy(x => x).ToList();
        int n = fps.Count;
        static int? MedI(IEnumerable<int> s) { var t = s.OrderBy(x => x).ToList(); return t.Count > 0 ? t[(t.Count - 1) / 2] : null; }
        static double MedD(IEnumerable<double> s) { var t = s.OrderBy(x => x).ToList(); return t.Count > 0 ? t[(t.Count - 1) / 2] : 0; }
        var st = new StatsPhase
        {
            N = n, Med = fps[(n - 1) / 2], P5 = fps[(int)Math.Floor((n - 1) * 0.05)], Min = fps[0],
            Moy = Math.Round(fps.Average(), 1), Sous30 = (int)Math.Round(100.0 * fps.Count(x => x < 30) / n),
            EcranMed = MedI(l.Where(e => e.FpsEcran != null).Select(e => e.FpsEcran.Value)),
            GpuMed = MedI(l.Where(e => e.Gpu != null).Select(e => e.Gpu.Value)),
            VramMax = l.Max(e => e.VramMo),
            TempMax = l.Max(e => e.Temp),
            MhzMed = MedI(l.Where(e => e.Mhz != null).Select(e => e.Mhz.Value)),
            CpuMed = Math.Round(MedD(l.Select(e => e.Cpu)), 1),
            CpuJeuMed = Math.Round(MedD(l.Select(e => e.CpuJeu)), 1),
            RamMax = l.Max(e => e.RamMo),
            RamJeuMax = l.Max(e => e.RamJeuMo),
        };
        var w = l.Where(e => e.Watts != null).Select(e => e.Watts.Value).ToList();
        if (w.Count > 0) st.WattsMed = Math.Round(MedD(w), 0);
        var avecCoeurs = l.Where(e => e.Coeurs != null).ToList();
        if (avecCoeurs.Count > 0)
        {
            int nc = avecCoeurs[0].Coeurs.Length;
            st.Coeurs = Enumerable.Range(0, nc).Select(c => Math.Round(avecCoeurs.Average(e => (double)e.Coeurs[c]), 0)).ToArray();
            st.CpuMax1 = st.Coeurs.Max();
        }
        return st;
    }

    Verdict Juger(PlanTest plan)
    {
        var v = new Verdict();
        var ok = Courant.Variantes.Where(x => x.Score != null).ToList();
        if (ok.Count == 0) { v.Texte = Langue.T("Aucune mesure n'a abouti.", "No measurement succeeded."); return v; }

        if (plan.Type == "auto")
        {
            // Les profils vont du plus léger au plus beau : le plus beau qui tient 30 fps.
            bool Tient(ResultatVariante x) => x.Immobile != null && x.Marche != null && x.Immobile.Med >= 30 && x.Marche.Med >= 30
                && x.Immobile.Sous30 <= 10 && x.Marche.Sous30 <= 15;
            var tient = ok.Where(Tient).ToList();
            var choix = tient.LastOrDefault();
            if (choix != null)
            {
                v.Gagnant = choix.Id;
                v.Texte = Langue.T($"« {choix.Etiquette} » est la plus belle config qui tient 30 fps sur ton PC ({choix.Immobile.Med} fps immobile, {choix.Marche.Med} en marchant).",
                    $"“{choix.Etiquette}” is the best-looking config that holds 30 fps on your PC ({choix.Immobile.Med} fps standing still, {choix.Marche.Med} walking).");
            }
            else
            {
                var vite = ok.OrderByDescending(x => x.Score).First();
                v.Gagnant = vite.Id;
                v.Texte = Langue.T($"Aucune config ne tient 30 fps partout ; « {vite.Etiquette} » est la plus fluide ({vite.Score:0} fps).",
                    $"No config holds 30 fps everywhere; “{vite.Etiquette}” is the smoothest ({vite.Score:0} fps).");
            }
        }
        else
        {
            var a = Courant.Variantes[0];
            var classe = ok.OrderByDescending(x => x.Score).ToList();
            var premier = classe[0];
            if (ok.Count == 1) v.Texte = Langue.T($"Seul « {premier.Etiquette} » a pu être mesuré ({premier.Score:0} fps).", $"Only “{premier.Etiquette}” could be measured ({premier.Score:0} fps).");
            else if (a.Score == null)
            {
                v.Gagnant = premier.Id;
                v.Texte = Langue.T($"Le plus rapide : {premier.Id} « {premier.Etiquette} » ({premier.Score:0} fps). A n'a pas pu être mesuré.",
                    $"Fastest: {premier.Id} “{premier.Etiquette}” ({premier.Score:0} fps). A could not be measured.");
            }
            else
            {
                var second = classe[1];
                double ecart = premier.Score.Value - second.Score.Value;
                if (ecart < 2)
                    v.Texte = ok.Count == 2
                        ? Langue.T($"Pas de différence mesurable : {premier.Score:0} et {second.Score:0} fps (écart sous le bruit de ±2 fps).",
                            $"No measurable difference: {premier.Score:0} and {second.Score:0} fps (gap within the ±2 fps noise).")
                        : Langue.T($"Les deux premiers se valent : {premier.Id} et {second.Id} à moins de 2 fps ({premier.Score:0} fps).",
                            $"The top two are equal: {premier.Id} and {second.Id} within 2 fps ({premier.Score:0} fps).");
                else
                {
                    v.Gagnant = premier.Id;
                    var refe = premier == a ? second : a;
                    double d = premier.Score.Value - refe.Score.Value;
                    v.Texte = Langue.T($"{premier.Id} « {premier.Etiquette} » : +{d:0} fps ({d / refe.Score.Value * 100:+0} %) par rapport à {refe.Id}.",
                        $"{premier.Id} “{premier.Etiquette}”: +{d:0} fps ({d / refe.Score.Value * 100:+0}%) compared with {refe.Id}.");
                }
            }
        }

        // Image : écart entre variantes comparé à l'écart naturel entre deux passages d'une même variante.
        // On garde à chaque fois les deux captures qui se ressemblent le plus : un passage dont la
        // caméra s'est mal placée (vue différente) ne fausse pas la comparaison, il est signalé.
        List<string> Brutes(ResultatVariante x) => x.Passages.Where(p => p.BrutImmobile != null).Select(p => Path.Combine(dossier, p.BrutImmobile)).ToList();
        double? Min(IEnumerable<(string, string)> paires) => paires.Select(q => Images.Ecart(q.Item1, q.Item2)).Where(e => e != null).Select(e => e.Value).DefaultIfEmpty(double.NaN).Min() is double m && !double.IsNaN(m) ? m : null;
        var naturel = new List<double>();
        foreach (var x in ok)
        {
            var l = Brutes(x);
            var paires = l.SelectMany((p, i) => l.Skip(i + 1).Select(q => (p, q))).ToList();
            if (paires.Count == 0) continue;
            var ecarts = paires.Select(q => Images.Ecart(q.p, q.q)).Where(e => e != null).Select(e => e.Value).ToList();
            if (ecarts.Count == 0) continue;
            naturel.Add(ecarts.Min());
            if (ecarts.Max() > 25)
                v.Notes.Add(Langue.T($"{x.Id} : un passage n'a pas la même vue que les autres (caméra mal placée) ; la comparaison d'image utilise les captures qui se ressemblent.",
                    $"{x.Id}: one pass has a different view (camera misplaced); the image comparison uses the screenshots that match."));
        }
        var croises = new List<double>();
        for (int i = 1; i < ok.Count; i++)
        {
            var la = Brutes(ok[0]); var lb = Brutes(ok[i]);
            if (Min(la.SelectMany(p => lb.Select(q => (p, q)))) is double e) croises.Add(e);
        }
        if (croises.Count > 0)
        {
            double c = croises.Average();
            if (naturel.Count > 0)
            {
                double n = naturel.Min();
                v.Image = c <= n * 1.5 + 1.5 ? Langue.T("image identique, aux variations naturelles près", "same image, apart from natural variation")
                    : Langue.T("image différente : compare les captures", "different image: compare the screenshots");
            }
            else v.Image = c < 4 ? Langue.T("image quasi identique", "nearly identical image") : c < 10 ? Langue.T("légères différences d'image", "slight image differences")
                : Langue.T("image différente : compare les captures", "different image: compare the screenshots");
            v.Texte += " · " + char.ToUpper(v.Image[0]) + v.Image[1..] + Langue.T(" (comparaison automatique, à vérifier à l'œil).", " (automatic comparison, check with your own eyes).");
        }

        // Remarques honnêtes.
        foreach (var x in Courant.Variantes)
        {
            var echecs = x.Passages.Where(p => p.Etat == "echec").ToList();
            if (echecs.Count > 0) v.Notes.Add(Langue.T($"{x.Id} : {echecs.Count} essai(s) raté(s) — {echecs[0].Erreur}", $"{x.Id}: {echecs.Count} failed run(s) — {echecs[0].Erreur}"));
            if (x.Passages.Any(p => p.Perturbe)) v.Notes.Add(Langue.T($"{x.Id} : le jeu n'était pas toujours au premier plan, ces secondes ont été écartées.",
                $"{x.Id}: the game was not always in front; those seconds were left out."));
            var meds = x.Passages.Where(p => p.Immobile != null).Select(p => (double)p.Immobile.Med).ToList();
            if (meds.Count >= 2 && meds.Max() - meds.Min() > Math.Max(3, meds.Max() * 0.1))
                v.Notes.Add(Langue.T($"{x.Id} : les passages diffèrent beaucoup ({string.Join(" et ", meds)} fps immobile), le premier compilait peut-être encore des shaders.",
                    $"{x.Id}: the passes differ a lot ({string.Join(" and ", meds)} fps standing still); the first may still have been compiling shaders."));
            // Version réellement lancée (ligne « start: Nom vX » des dérivés comme Causeway) : la signaler si elle
            // ne correspond pas au runner choisi.
            var lancee = VersionLancee(Path.Combine(dossier, "journaux", $"{x.Id}1.log"));
            var attendue = Courant.Variantes.First(y => y.Id == x.Id).RunnerNom;
            var va = System.Text.RegularExpressions.Regex.Match(attendue ?? "", @"(\d+(?:\.\d+)+)\s*$").Groups[1].Value;
            if (lancee != null && va.Length > 0 && Trois(lancee) != Trois(va))
                v.Notes.Add(Langue.T($"{x.Id} : le moteur lancé est en version {lancee}, pas {va} (celui de {va} n'était pas installé).",
                    $"{x.Id}: the engine that ran is version {lancee}, not {va} (the {va} engine was not installed)."));
        }
        if (Courant.Pc != null && Courant.Variantes.Any(x => x.Immobile?.VramMax != null))
        {
            var (_, _, totale, _) = Nvml.Lire();
            var plein = Courant.Variantes.Where(x => totale != null && x.Immobile?.VramMax > totale * 0.95).Select(x => x.Id).ToList();
            if (plein.Count > 0) v.Notes.Add(Langue.T($"Mémoire vidéo presque pleine pour {string.Join(", ", plein)} : des saccades peuvent venir de là.",
                $"Video memory almost full for {string.Join(", ", plein)}: stutter may come from that."));
        }
        return v;
    }

    static string Trois(string v)
    {
        var n = v.Split('.').ToList();
        while (n.Count < 3) n.Add("0");
        return string.Join('.', n.Take(3));
    }

    static string VersionLancee(string journal)
    {
        try
        {
            using var fs = new FileStream(journal, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var b = new byte[16384];
            int n = fs.Read(b, 0, b.Length);
            var m = Regex.Match(Encoding.UTF8.GetString(b, 0, n), @"start: \S+\s+v(\d+(?:\.\d+)+)");
            return m.Success ? m.Groups[1].Value : null;
        }
        catch { return null; }
    }

    // Recalcule le verdict et l'image récap d'un test fini (après une correction du calcul, ou
    // dans l'autre langue). Les mesures ne changent pas.
    public void Rejuger(string id)
    {
        if (Actif) throw new InvalidOperationException("Un test est en cours.");
        dossier = CheminTest(id);
        Courant = Lire(id);
        var plan = Json.Lire<PlanTest>(Path.Combine(dossier, "plan.json")) ?? new PlanTest { Type = Courant.Type };
        Courant.Verdict = Juger(plan);
        try { Recap.Fabriquer(Courant, dossier); Courant.Recap = true; } catch (Exception ex) { Journal.Ecrire(ex, "récap"); }
        Sauver();
    }

    void AppliquerMeilleur(PlanTest plan)
    {
        var gagnant = plan.Variantes.FirstOrDefault(x => x.Id == Courant.Verdict.Gagnant);
        if (gagnant == null || string.IsNullOrEmpty(gagnant.Preset)) return;
        h.SurFil(() =>
        {
            try
            {
                var r = h.Runner(gagnant.Runner);
                Presets.Charger(r, h.FicheDe(r), gagnant.Preset, h.Etat, h.Runners);
                Courant.Applique = gagnant.Etiquette;
                Sauver();
                h.Emettre("runners", h.Init());
            }
            catch (Exception ex) { Journal.Ecrire(ex, "test auto : application"); }
        });
    }

    // ---------------------------------------------------------------- fichiers
    static void CopierDossier(string source, string cible)
    {
        Directory.CreateDirectory(cible);
        foreach (var d in Directory.GetDirectories(source, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(cible, Path.GetRelativePath(source, d)));
        foreach (var f in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
            File.Copy(f, Path.Combine(cible, Path.GetRelativePath(source, f)), true);
    }

    static void SupprimerDossier(string d)
    {
        for (int i = 0; i < 5; i++)
        {
            try { if (Directory.Exists(d)) Directory.Delete(d, true); return; }
            catch { Thread.Sleep(1000); }
        }
    }

    static void EcrireCsv(string chemin, List<Echantillon> imm, List<Echantillon> mar)
    {
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder("phase,t,fps,fps_ecran,ms,draws,gpu,vram_mo,watts,temp,mhz,cpu,cpu_jeu,ram_mo,ram_jeu_mo,devant,coeurs\n");
        void Lignes(string phase, List<Echantillon> l)
        {
            foreach (var e in l)
                sb.Append(phase).Append(',').Append(e.T.ToString(inv)).Append(',').Append(e.Fps).Append(',').Append(e.FpsEcran).Append(',')
                  .Append(e.Ms?.ToString(inv)).Append(',').Append(e.Draws).Append(',').Append(e.Gpu).Append(',').Append(e.VramMo).Append(',')
                  .Append(e.Watts?.ToString(inv)).Append(',').Append(e.Temp).Append(',').Append(e.Mhz).Append(',').Append(e.Cpu.ToString(inv)).Append(',')
                  .Append(e.CpuJeu.ToString(inv)).Append(',').Append(e.RamMo).Append(',').Append(e.RamJeuMo).Append(',').Append(e.Focus ? 1 : 0).Append(',')
                  .Append(e.Coeurs == null ? "" : string.Join('|', e.Coeurs.Select(c => c.ToString(inv)))).Append('\n');
        }
        Lignes("immobile", imm);
        Lignes("marche", mar);
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        File.WriteAllText(chemin, sb.ToString(), Json.Utf8);
    }

    // ---------------------------------------------------------------- liste
    public static List<ResumeTest> Lister()
    {
        var l = new List<ResumeTest>();
        foreach (var d in Directory.GetDirectories(Dossiers.Tests).OrderByDescending(x => x, StringComparer.Ordinal))
        {
            var t = Json.Lire<ResultatTest>(Path.Combine(d, "resultat.json"));
            if (t == null) continue;
            l.Add(new ResumeTest
            {
                Id = t.Id, Nom = t.Nom, Type = t.Type, Date = t.Date, Etat = t.Etat, Verdict = t.Verdict?.Texte,
                Variantes = t.Variantes.Select(v => v.Etiquette).ToList(),
                Vignette = t.Variantes.SelectMany(v => v.Passages).Select(p => p.CaptureImmobile).LastOrDefault(x => x != null),
            });
        }
        return l;
    }

    public static ResultatTest Lire(string id) =>
        Json.Lire<ResultatTest>(Path.Combine(CheminTest(id), "resultat.json")) ?? throw new FileNotFoundException("Test introuvable.");

    public static string CheminTest(string id)
    {
        if (string.IsNullOrEmpty(id) || !Regex.IsMatch(id, @"^\d{8}-\d{6}$")) throw new InvalidDataException("Test inconnu.");
        return Path.Combine(Dossiers.Tests, id);
    }

    public void Supprimer(string id)
    {
        if (Actif && Courant?.Id == id) throw new InvalidOperationException("Ce test est en cours.");
        var d = CheminTest(id);
        if (Directory.Exists(d)) Directory.Move(d, Path.Combine(Dossiers.Corbeille, $"{DateTime.Now:yyyyMMdd-HHmmss} test {id}"));
    }
}
