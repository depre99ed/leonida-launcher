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

    // Mise à jour d'un runner installé par le launcher depuis GitHub : la nouvelle version
    // remplace l'ancienne, qui est gardée à côté ; sauvegardes, cache et réglages sont repris.
    async Task<object> MettreAJourRunner(string idRunner)
    {
        var r = Runner(idRunner);
        if (Garde.JeuEnCours(Runners)) throw new InvalidOperationException("Ferme le jeu avant de mettre à jour.");
        var depot = r.Origine?.Depot ?? r.Github;
        if (!r.EstLarp || r.Origine == null || string.IsNullOrEmpty(depot))
            throw new InvalidOperationException("Ce runner n'a pas été installé par le launcher : mets-le à jour avec son propre outil.");
        if (installation != null) throw new InvalidOperationException("Une installation est déjà en cours.");
        installation = new CancellationTokenSource();
        var ct = installation.Token;
        var temp = Path.Combine(Installation.Dossier, "_telechargement");
        var neuf = Path.Combine(Installation.Dossier, "_nouvelle-version");
        try
        {
            Progres("recherche", "Recherche de la dernière version");
            var choix = (await Installation.Github(depot, null, ct)).First();
            Progres("telechargement", $"Téléchargement de {choix.Nom}", 0, choix.Taille);
            var archive = await Installation.Telecharger(choix, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {choix.Nom}", lu, total), ct);
            Progres("decompression", "Décompression");
            if (Directory.Exists(neuf)) Directory.Delete(neuf, true);
            await Task.Run(() => Installation.Decompresser(archive, neuf), ct);
            var (m2, _) = Installation.Reconnaitre(neuf, r.Nom, null);
            if (!m2.EstLarp) throw new InvalidOperationException("La nouvelle version n'est pas une installation LARP reconnue.");

            Progres("remplacement", "Installation de la nouvelle version");
            var inst = r.X(r.Installation);
            var ancienne = $"{inst}.v{r.VersionLue() ?? "ancienne"}";
            for (int i = 2; Directory.Exists(ancienne); i++) ancienne = $"{inst}.v{r.VersionLue()}-{i}";
            Directory.Move(inst, ancienne);
            Directory.Move(m2.Installation, inst);
            foreach (var garde in new[] { "data", "cache", "logs", "options.ini", "controls.ini", "game-dir.txt" })
            {
                var a = Path.Combine(ancienne, garde);
                var b = Path.Combine(inst, garde);
                if (Directory.Exists(a)) { if (Directory.Exists(b)) Directory.Delete(b, true); Directory.Move(a, b); }
                else if (File.Exists(a)) File.Copy(a, b, true);
            }
            r.Origine.Version = choix.Version;
            r.Origine.Fichier = choix.Nom;
            r.Origine.Lien = choix.Url;
            var copie = Json.Lire<Manifeste>(r.Source);
            copie.Origine = r.Origine;
            Json.Ecrire(r.Source, copie);
            Etat.MajDispo.Remove(r.Id);
            Etat.Sauver();
            Recharger();
            Progres("fini", $"{r.Nom} est à jour ({choix.Version}). L'ancienne version est gardée dans {Path.GetFileName(ancienne)}.");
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
    public async Task VerifierLauncher(bool forcer)
    {
        if (string.IsNullOrEmpty(Marque.Depot)) return;
        if (!forcer && Etat.LauncherVerifieLe is DateTime d && (DateTime.Now - d).TotalHours < 6) return;
        try
        {
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            var l = await Installation.Github(Marque.Depot, null, cts.Token);
            var zip = l.FirstOrDefault(x => x.Nom.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && x.Nom.Contains("portable", StringComparison.OrdinalIgnoreCase))
                ?? l.FirstOrDefault(x => x.Nom.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
            var v = Regex.Match(zip?.Version ?? "", @"\d+(?:\.\d+)+").Value;
            Etat.MajLauncher = zip != null && v.Length > 0 && PlusRecente(v, Version) ? zip : null;
        }
        catch (Exception ex) { Journal.Ecrire("Vérification du launcher : " + ex.Message); }
        Etat.LauncherVerifieLe = DateTime.Now;
        Etat.Sauver();
    }

    // Télécharge la nouvelle version, puis un petit script remplace les fichiers une fois le
    // launcher fermé (données, runners et installations ne sont pas touchés) et le relance.
    // L'ancienne version reste dans « ancienne-version ».
    async Task MettreAJourLauncher()
    {
        var t = Etat.MajLauncher ?? throw new InvalidOperationException("Aucune mise à jour du launcher disponible.");
        if (Banc.Actif || Garde.JeuEnCours(Runners)) throw new InvalidOperationException("Ferme le jeu (ou attends la fin du test) avant de mettre à jour.");
        var temp = Path.Combine(Path.GetTempPath(), "maj-launcher-" + Guid.NewGuid().ToString("N")[..8]);
        Progres("telechargement", $"Téléchargement de {t.Nom}", 0, t.Taille);
        var zip = await Installation.Telecharger(t, temp, (lu, total) => Progres("telechargement", $"Téléchargement de {t.Nom}", lu, total), CancellationToken.None);
        var extrait = Path.Combine(temp, "fichiers");
        Installation.Decompresser(zip, extrait);
        var racine = extrait;
        while (Directory.GetFiles(racine).Length == 0 && Directory.GetDirectories(racine).Length == 1) racine = Directory.GetDirectories(racine)[0];
        var exe = Path.GetFileName(Environment.ProcessPath ?? "Leonida.exe");
        if (!File.Exists(Path.Combine(racine, exe))) throw new InvalidOperationException("Le fichier téléchargé ne contient pas le launcher.");
        var app = Dossiers.App.TrimEnd('\\');
        var exclus = "donnees runners installations ancienne-version source";
        var script = Path.Combine(temp, "maj.cmd");
        File.WriteAllText(script, string.Join("\r\n", new[]
        {
            "@echo off",
            ":attente",
            $"tasklist /FI \"PID eq {Environment.ProcessId}\" | find \"{Environment.ProcessId}\" >nul && (timeout /t 1 /nobreak >nul & goto attente)",
            $"robocopy \"{app}\" \"{app}\\ancienne-version\" /E /XD {exclus} /NFL /NDL /NJH /NJS /NP >nul",
            $"robocopy \"{racine}\" \"{app}\" /E /XD donnees runners installations /NFL /NDL /NJH /NJS /NP >nul",
            $"for %%F in (\"{Heritage.Exe}\" \"{Path.GetFileNameWithoutExtension(Heritage.Exe)}.dll\" \"{Path.GetFileNameWithoutExtension(Heritage.Exe)}.pdb\" \"{Path.GetFileNameWithoutExtension(Heritage.Exe)}.deps.json\" \"{Path.GetFileNameWithoutExtension(Heritage.Exe)}.runtimeconfig.json\") do del /q \"{app}\\%%~F\" >nul 2>&1",
            $"start \"\" \"{app}\\{exe}\"",
            "",
        }), System.Text.Encoding.Default);
        Process.Start(new ProcessStartInfo(Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe", $"/d /c \"\"{script}\"\"") { UseShellExecute = false, CreateNoWindow = true });
        Progres("fini", "Redémarrage du launcher…");
        SurFil(() => Application.Exit());
    }
}
