using System.Diagnostics;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// Commandes longues (réseau, disque) : installation de runners, dossier du jeu, mises à jour.
sealed partial class Hote
{
    CancellationTokenSource installation;

    public async Task<object> ExecuterAsync(string m, JsonNode p)
    {
        if (CommandeVerifPC(m)) return await ExecuterVerifPC(m, p);   // HoteVerifPC.cs : pc.verifier, jeu.rechercher, jeu.annulerRecherche, jeu.verifierFichiers
        if (m.StartsWith("caches.", StringComparison.Ordinal)) return await ExecuterCaches(m, p);   // HoteCaches.cs : caches.mesurer, caches.supprimer
        if (m.StartsWith("diag.") || m.StartsWith("shaders.")) return await ExecuterDiagnostic(m, p);   // HoteDiagnostic.cs
        switch (m)
        {
            case "runners.resoudre":
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                return await Installation.Resoudre(Json.S(p, "lien"), cts.Token);
            }
            case "runners.installer": return await InstallerRunner(p);
            case "runners.annulerInstallation": installation?.Cancel(); return null;
            case "runners.mettreAJour": return await MettreAJourRunner(Json.S(p, "id"));
            case "jeu.chercher":
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(40));
                var connus = Runners.Select(r => r.DossierDuJeu()).Append(Etat.DossierJeu);
                return await Task.Run(() => Jeu.Chercher(connus, cts.Token));
            }
            case "launcher.verifier": await VerifierLauncher(true); return Init();
            case "launcher.mettreAJour": await MettreAJourLauncher(); return null;
        }
        if (m.StartsWith("sauvegardes.", StringComparison.Ordinal)) return await ExecuterSauvegardes(m, p);
        if (m.StartsWith("musique.", StringComparison.Ordinal)) return ExecuterMusique(m, p);
        return Executer(m, p);
    }

    public object ChoisirJeu(string chemin)
    {
        var d = Jeu.Normaliser(chemin) ?? throw new FileNotFoundException($"Pas de {Jeu.Exe} dans ce dossier.");
        Etat.DossierJeu = d;
        Manifeste.DossierJeuGlobal = d;
        Etat.Sauver();
        return Init();
    }

    void Progres(string etape, string texte, long lu = 0, long? total = null) =>
        Emettre("installation", new { enCours = etape != "fini", etape, texte, lu, total });

    static string IdUnique(string baseId, IEnumerable<Manifeste> existants)
    {
        // Sans accents (« optimisée » → « optimisee »), puis seulement lettres, chiffres et points.
        var sans = new string((baseId ?? "").Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());
        baseId = Regex.Replace(sans.ToLowerInvariant(), @"[^a-z0-9.]+", "-").Trim('-');
        if (baseId.Length == 0) baseId = "runner";
        var id = baseId;
        for (int i = 2; File.Exists(Path.Combine(Dossiers.Runners, id + ".json")) || Directory.Exists(Path.Combine(Installation.Dossier, id)) || existants.Any(r => r.Id == id); i++)
            id = $"{baseId}-{i}";
        return id;
    }

    // Installe un runner : fichier proposé par un lien (téléchargé) ou archive du PC (.zip, .7z, .rar).
    async Task<object> InstallerRunner(JsonNode p)
    {
        if (installation != null) throw new InvalidOperationException("Une installation est déjà en cours.");
        var t = p?["fichier"]?.Deserialize<Telechargeable>(Json.Options);
        var local = Json.S(p, "chemin");
        if (t == null && string.IsNullOrEmpty(local)) throw new InvalidDataException("Rien à installer.");
        var nom = (Json.S(p, "nom") ?? "").Trim();
        if (nom.Length == 0) nom = Path.GetFileNameWithoutExtension(t?.Nom ?? local);
        var version = t?.Version != null ? Regex.Match(t.Version, @"\d+(?:\.\d+)+").Value : null;
        var id = IdUnique($"{nom}-{version}".TrimEnd('-'), Runners);
        var cible = Path.Combine(Installation.Dossier, id);
        var temp = Path.Combine(Installation.Dossier, "_telechargement");
        installation = new CancellationTokenSource();
        var ct = installation.Token;
        try
        {
            string archive = local;
            if (t != null)
            {
                Progres("telechargement", $"Téléchargement de {t.Nom}", 0, t.Taille);
                archive = await Installation.Telecharger(t, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {t.Nom}", lu, total), ct);
            }
            else if (!File.Exists(local)) throw new FileNotFoundException("Fichier introuvable : " + local);
            ct.ThrowIfCancellationRequested();
            Progres("decompression", "Décompression");
            await Task.Run(() => Installation.Decompresser(archive, cible), ct);

            Progres("detection", "Reconnaissance du runner");
            var origine = t != null ? new Origine { Type = t.Type, Lien = t.Url, Depot = t.Depot, Version = t.Version, Fichier = t.Nom }
                : new Origine { Type = "fichier", Lien = local, Fichier = Path.GetFileName(local) };
            await Task.Run(() => Installation.DeballerArchivesInternes(cible), ct);
            if (!Installation.ContientProgramme(cible) && Installation.DepotDuSource(cible) is string depot)
            {
                // Le code source d'un dépôt GitHub : on installe le programme de sa dernière version publiée.
                var choix = (await Installation.Github(depot, null, ct)).First();
                Progres("telechargement", $"Code source de {depot} : téléchargement de {choix.Nom}", 0, choix.Taille);
                var a2 = await Installation.Telecharger(choix, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {choix.Nom}", lu, total), ct);
                Directory.Delete(cible, true);
                await Task.Run(() => Installation.Decompresser(a2, cible), ct);
                await Task.Run(() => Installation.DeballerArchivesInternes(cible), ct);
                origine = new Origine { Type = "github", Lien = choix.Url, Depot = depot, Version = choix.Version, Fichier = choix.Nom };
            }
            var (m, texte) = Installation.Reconnaitre(cible, nom, origine);
            m.Id = id;
            m.Nom = nom;
            if (m.EstLarp)
            {
                // game-dir.txt : comme le launcher LARP d'origine, pour ses propres scripts.
                var gd = Path.Combine(m.Installation, "game-dir.txt");
                if (!File.Exists(gd) && DossierJeu() is string dj) File.WriteAllText(gd, dj + Environment.NewLine, Json.Utf8);
            }
            Json.Ecrire(Path.Combine(Dossiers.Runners, id + ".json"), m);
            Recharger();

            var copierDe = Json.S(p, "copierDe");
            if (!string.IsNullOrEmpty(copierDe) && copierDe != id)
            {
                Progres("sauvegardes", "Copie de tes sauvegardes et réglages");
                try { await Task.Run(() => Installation.CopierSauvegardes(Runner(copierDe), Runner(id)), ct); }
                catch (Exception ex) { Journal.Ecrire(ex, "copie des sauvegardes"); }
            }
            if (Runners.Count == 1 || p?["utiliser"]?.GetValue<bool>() == true) { Etat.RunnerActif = id; Etat.Sauver(); }
            if (Etat.ImportDiffere?.Count > 0)
            {
                Progres("sauvegardes", "Import de tes sauvegardes");
                await Task.Run(() => AppliquerImportDiffere(Runner(id)));
            }
            Progres("fini", texte);
            return new { init = Init(), id, texte };
        }
        catch
        {
            try { if (Directory.Exists(cible)) Directory.Delete(cible, true); } catch { }
            Progres("fini", "");
            throw;
        }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            installation.Dispose();
            installation = null;
        }
    }

    // Mise à jour d'un runner installé par le launcher depuis GitHub : la nouvelle version remplace simplement l'ancienne
    // (l'ancienne n'est pas gardée). Sauvegardes et données (data, même si c'est une jonction), cache de shaders, launcher.ini,
    // options.ini, controls.ini et tout fichier du joueur absent de la nouvelle archive restent en place. L'archive est
    // décompressée à part et vérifiée avant l'échange ; si l'échange échoue, l'état d'avant est remis (Remplacement.Runner).
    async Task<object> MettreAJourRunner(string idRunner)
    {
        var r = Runner(idRunner);
        if (Garde.JeuEnCours(Runners)) throw new InvalidOperationException("Ferme le jeu avant de mettre à jour.");
        if (Banc.Actif) throw new InvalidOperationException("Un test automatique est en cours : attends sa fin ou annule-le.");
        var depot = r.Origine?.Depot ?? r.Github;
        bool generique = !r.EstLarp;
        if (!MajAutomatique(r) || string.IsNullOrEmpty(depot))
            throw new InvalidOperationException("Ce runner n'a pas été installé par le launcher : mets-le à jour avec son propre outil.");
        if (installation != null) throw new InvalidOperationException("Une installation est déjà en cours.");
        var inst = generique ? Path.GetDirectoryName(r.X(r.Exe)) : r.X(r.Installation);
        if (string.IsNullOrEmpty(inst) || !Directory.Exists(inst)) throw new DirectoryNotFoundException("Dossier du runner introuvable : " + inst);
        if (!generique && !string.IsNullOrEmpty(r.Dossier) && !string.Equals(Path.GetFullPath(r.X(r.Dossier)).TrimEnd('\\'), Path.GetFullPath(inst).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Ce runner range ses réglages à côté de son dossier de programme : mets-le à jour avec son propre outil.");
        installation = new CancellationTokenSource();
        var ct = installation.Token;
        var temp = Path.Combine(Installation.Dossier, "_telechargement");
        var neuf = Path.Combine(Installation.Dossier, "_nouvelle-version");
        try
        {
            Progres("recherche", "Recherche de la dernière version");
            var assets = await Installation.Github(depot, null, ct, t => new[] { Installation.NomPourTag(r.Origine?.Fichier, r.Origine?.Version, t) });
            var choix = generique
                ? assets.FirstOrDefault(x => string.Equals(x.Nom, r.Origine.Fichier, StringComparison.OrdinalIgnoreCase))
                    ?? throw new InvalidOperationException($"La dernière version ne contient pas « {r.Origine.Fichier} » : rien n'a été changé.")
                : assets.First();
            if (generique) await Installation.ChercherSomme(choix, ct);
            Progres("telechargement", $"Téléchargement de {choix.Nom}", 0, choix.Taille);
            var archive = await Installation.Telecharger(choix, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {choix.Nom}", lu, total), ct);
            Progres("decompression", "Décompression");
            if (Directory.Exists(neuf)) Directory.Delete(neuf, true);
            await Task.Run(() => Installation.Decompresser(archive, neuf), ct);
            string racine;
            if (generique)
            {
                // Racine = le dossier le moins profond qui contient le programme du runner. Rien n'est exécuté.
                var exe = Path.GetFileName(r.X(r.Exe));
                racine = Directory.EnumerateFiles(neuf, exe, SearchOption.AllDirectories).Select(Path.GetDirectoryName)
                    .OrderBy(d => d.Length).FirstOrDefault()
                    ?? throw new InvalidOperationException($"La nouvelle archive ne contient pas {exe} : rien n'a été changé.");
            }
            else
            {
                var (m2, _) = Installation.Reconnaitre(neuf, r.Nom, null);
                if (!m2.EstLarp) throw new InvalidOperationException("La nouvelle version n'est pas une installation LARP reconnue.");
                var verif = Registre.Copie(m2);
                verif.Completer();
                if (!verif.Installe) throw new InvalidOperationException("La nouvelle archive ne contient pas le programme du runner : rien n'a été changé.");
                racine = m2.Installation;
            }

            Progres("remplacement", "Installation de la nouvelle version");
            ct.ThrowIfCancellationRequested();
            await Task.Run(() => Remplacement.Runner(inst, racine, () => Garde.JeuEnCours(Runners), generique));
            r.Origine.Version = choix.Version;
            r.Origine.Fichier = choix.Nom;
            r.Origine.Lien = choix.Url;
            var copie = Json.Lire<Manifeste>(r.Source);
            copie.Origine = r.Origine;
            // Même id et même dossier ; seule la version affichée change (« VODKA 0.4.15 » → « VODKA 0.4.16 »).
            var ancienneV = Versions.Extraire(r.Nom);
            var nouvelleV = Versions.Extraire(choix.Version);
            if (generique && ancienneV != null && nouvelleV != null && !string.IsNullOrEmpty(copie.Nom)) copie.Nom = copie.Nom.Replace(ancienneV, nouvelleV);
            Json.Ecrire(r.Source, copie);
            Etat.MajDispo.Remove(r.Id);
            Majs.RemoveAll(m => m.Type == "runner" && m.Id == r.Id);
            Etat.Sauver();
            Journal.Ecrire($"Runner « {r.Nom} » mis à jour vers {choix.Version} ({choix.Nom}).");
            Recharger();
            Progres("fini", $"{r.Nom} est à jour ({choix.Version}). Tes sauvegardes, ton cache et tes réglages sont gardés.");
            return Init();
        }
        catch { Progres("fini", ""); throw; }
        finally
        {
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            try { if (Directory.Exists(neuf)) Directory.Delete(neuf, true); } catch { }
            installation.Dispose();
            installation = null;
        }
    }

    // ---------------------------------------------------------------- le launcher lui-même
    // Télécharge le zip portable de la release (somme SHA-256 vérifiée avec le « digest » de GitHub), le décompresse à part, puis un petit
    // script remplace les fichiers du programme une fois le launcher fermé et le relance (voir Remplacement.ScriptLauncher).
    // Jamais touchés : donnees, runners, installations, ni le marque.json local (la copie personnelle a son propre nom).
    // L'ancienne version reste dans « ancienne-version ».
    async Task MettreAJourLauncher()
    {
        var t = Etat.MajLauncher ?? throw new InvalidOperationException("Aucune mise à jour du launcher disponible.");
        if (Banc.Actif || Garde.JeuEnCours(Runners)) throw new InvalidOperationException("Ferme le jeu (ou attends la fin du test) avant de mettre à jour.");
        if (string.IsNullOrEmpty(t.Digest) || !t.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("GitHub n'annonce pas de somme de contrôle (SHA-256) pour ce fichier : mise à jour refusée par sécurité.");
        var temp = Path.Combine(Path.GetTempPath(), "maj-launcher-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            Progres("telechargement", $"Téléchargement de {t.Nom}", 0, t.Taille);
            var zip = await Installation.Telecharger(t, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {t.Nom}", lu, total), CancellationToken.None);
            Progres("decompression", "Vérification et décompression");
            var extrait = Path.Combine(temp, "fichiers");
            await Task.Run(() => Installation.Decompresser(zip, extrait));
            var racine = extrait;
            while (Directory.GetFiles(racine).Length == 0 && Directory.GetDirectories(racine).Length == 1) racine = Directory.GetDirectories(racine)[0];
            var exe = Path.GetFileName(Environment.ProcessPath ?? "Leonida.exe");
            if (!File.Exists(Path.Combine(racine, exe))) throw new InvalidOperationException("Le fichier téléchargé ne contient pas le launcher.");
            var app = Dossiers.App.TrimEnd('\\');
            // marque.json local gardé s'il existe avec un autre nom que celui de la release (copie personnelle), ou s'il n'existe pas.
            var local = Remplacement.NomDeMarque(app);
            // Le marque.json local n'est gardé que pour une copie personnelle (nom à elle) ; une copie
            // publique, même sous un ancien nom public, prend celui de la nouvelle version.
            string[] anciensNomsPublics = { "Leonida Launcher" };
            bool garderMarque = File.Exists(Path.Combine(app, "marque.json")) && local != null
                && !string.Equals(local, Remplacement.NomDeMarque(racine), StringComparison.Ordinal)
                && !anciensNomsPublics.Contains(local);
            var vieux = Path.GetFileNameWithoutExtension(Heritage.Exe);
            var heritage = new[] { Heritage.Exe, vieux + ".dll", vieux + ".pdb", vieux + ".deps.json", vieux + ".runtimeconfig.json" };
            var script = Path.Combine(temp, "maj.cmd");
            File.WriteAllText(script, Remplacement.ScriptLauncher(Environment.ProcessId, app, racine, exe, temp, garderMarque, heritage), System.Text.Encoding.Default);
            Etat.MajLauncher = null;
            Majs.RemoveAll(m => m.Type == "launcher");
            Etat.Sauver();
            Journal.Ecrire($"Mise à jour du launcher vers {t.Version} : remplacement des fichiers après la fermeture.");
            Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", $"/d /c \"\"{script}\"\"") { UseShellExecute = false, CreateNoWindow = true });
            Progres("fini", "Redémarrage du launcher…");
            SurFil(() => Application.Exit());
        }
        catch
        {
            Progres("fini", "");
            try { if (Directory.Exists(temp)) Directory.Delete(temp, true); } catch { }
            throw;
        }
    }
}
