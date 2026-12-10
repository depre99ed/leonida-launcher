using System.Text.RegularExpressions;

namespace Leonida;

// Une mise à jour trouvée sur GitHub (le launcher ou un runner).
sealed class MajInfo
{
    public string Type, Id, Nom, Installee, Nouvelle, Notes;   // Type : « launcher » ou « runner »
    public long? Taille;
    public bool Auto;                                           // le launcher sait l'installer (runner installé par lui depuis GitHub)
}

// Recherche des mises à jour : au lancement (4 s au plus, sans bloquer si pas d'internet) et à la demande.
sealed partial class Hote
{
    public List<MajInfo> Majs = new();
    static readonly TimeSpan DelaiLancement = TimeSpan.FromSeconds(4);

    static bool PlusRecente(string a, string b) => Versions.PlusRecente(a, b);

    // Version installée d'un runner : BUILD.txt, ou la version de la release d'où il vient si elle est plus récente.
    static string VersionInstallee(Manifeste r)
    {
        var a = Versions.Extraire(r.VersionLue());
        var b = Versions.Extraire(r.Origine?.Version);
        return a == null ? b : b == null ? a : Versions.PlusRecente(b, a) ? b : a;
    }

    // Dernière release d'un runner qui a un dépôt GitHub : (info, null) si plus récente que l'installée, (null, null) si à jour,
    // (null, erreur) si la recherche a échoué (l'état connu n'est alors pas modifié).
    async Task<(MajInfo info, string erreur, string derniere)> ChercherRunner(Manifeste r, CancellationToken ct)
    {
        try
        {
            if (!Regex.IsMatch(r.Github, @"^[\w.-]+/[\w.-]+$")) return (null, null, null);
            var l = await Installation.Github(r.Github, null, ct, t => new[] { Installation.NomPourTag(r.Origine?.Fichier, r.Origine?.Version, t) });
            var nouvelle = Versions.Extraire(l[0].Version);
            var installee = VersionInstallee(r);
            if (nouvelle == null || installee == null || !PlusRecente(nouvelle, installee)) return (null, null, nouvelle);
            return (new MajInfo
            {
                Type = "runner", Id = r.Id, Nom = r.Nom, Installee = installee, Nouvelle = nouvelle, Notes = l[0].Corps, Taille = l[0].Taille,
                Auto = MajAutomatique(r),
            }, null, nouvelle);
        }
        catch (Exception ex) { return (null, ex.Message, null); }
    }

    // Dernier zip « portable » du launcher (celui qui se met à jour en un clic).
    async Task<(MajInfo info, string erreur)> ChercherLauncher(CancellationToken ct)
    {
        try
        {
            var l = await Installation.Github(Marque.Depot, null, ct, t => new[] { $"{Regex.Replace(Marque.Nom.Trim(), @"\s+", "-")}-{t.TrimStart('v', 'V')}-portable.zip" });
            var zip = l.FirstOrDefault(x => x.Nom.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) && x.Nom.Contains("portable", StringComparison.OrdinalIgnoreCase))
                ?? l.FirstOrDefault(x => x.Nom.EndsWith(".zip", StringComparison.OrdinalIgnoreCase));
            var v = Versions.Extraire(zip?.Version);
            if (zip == null || v == null || !PlusRecente(v, Version)) { Etat.MajLauncher = null; return (null, null); }
            Etat.MajLauncher = zip;
            return (new MajInfo { Type = "launcher", Id = "launcher", Nom = Marque.Nom, Installee = Version, Nouvelle = v, Notes = zip.Corps, Taille = zip.Taille, Auto = true }, null);
        }
        catch (Exception ex) { return (null, ex.Message); }
    }

    void MajRunnerTrouvee(Manifeste r, MajInfo info, string derniere)
    {
        Majs.RemoveAll(m => m.Type == "runner" && m.Id == r.Id);
        if (info != null) { Etat.MajDispo[r.Id] = info.Nouvelle; Majs.Add(info); }
        else Etat.MajDispo.Remove(r.Id);
    }

    // Bouton « Vérifier les mises à jour » des runners.
    public async Task VerifierMaj(bool forcer)
    {
        if (!forcer && Etat.MajVerifieLe is DateTime d && (DateTime.Now - d).TotalHours < 6) return;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        foreach (var r in Runners.Where(x => !string.IsNullOrEmpty(x.Github)).ToList())
        {
            var (info, erreur, derniere) = await ChercherRunner(r, cts.Token);
            if (erreur != null) Journal.Ecrire("Vérification de mise à jour " + r.Id + " : " + erreur);
            else MajRunnerTrouvee(r, info, derniere);
        }
        Etat.MajVerifieLe = DateTime.Now;
        Etat.Sauver();
        Emettre("runners", Init());
    }

    // Bouton « Vérifier les mises à jour du launcher ».
    public async Task VerifierLauncher(bool forcer)
    {
        if (string.IsNullOrEmpty(Marque.Depot)) return;
        if (!forcer && Etat.LauncherVerifieLe is DateTime d && (DateTime.Now - d).TotalHours < 6) return;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        var (info, erreur) = await ChercherLauncher(cts.Token);
        if (erreur != null) Journal.Ecrire("Vérification du launcher : " + erreur);
        else { Majs.RemoveAll(m => m.Type == "launcher"); if (info != null) Majs.Add(info); }
        Etat.LauncherVerifieLe = DateTime.Now;
        Etat.Sauver();
    }

    // Au lancement : le launcher et chaque runner qui a un dépôt GitHub, en parallèle, 4 secondes au plus au total.
    // Sans internet (ou si GitHub tarde), rien ne se passe et rien n'est affiché. L'interface propose ensuite chaque mise à jour.
    public async Task RechercherAuLancement()
    {
        try
        {
            using var cts = new CancellationTokenSource(DelaiLancement);
            var launcher = string.IsNullOrEmpty(Marque.Depot) ? Task.FromResult<(MajInfo, string)>((null, null)) : ChercherLauncher(cts.Token);
            var runners = Runners.Where(x => !string.IsNullOrEmpty(x.Github)).ToList();
            var taches = runners.Select(r => ChercherRunner(r, cts.Token)).ToList();
            try { await Task.WhenAll(taches.Cast<Task>().Append(launcher)); } catch { }

            if (launcher.IsCompletedSuccessfully)
            {
                var (info, erreur) = launcher.Result;
                if (erreur != null) Journal.Ecrire("Vérification du launcher : " + erreur);
                else { Majs.RemoveAll(m => m.Type == "launcher"); if (info != null) Majs.Add(info); Etat.LauncherVerifieLe = DateTime.Now; }
            }
            for (int i = 0; i < runners.Count; i++)
            {
                if (!taches[i].IsCompletedSuccessfully) continue;
                var (info, erreur, derniere) = taches[i].Result;
                if (erreur != null) Journal.Ecrire("Vérification de mise à jour " + runners[i].Id + " : " + erreur);
                else MajRunnerTrouvee(runners[i], info, derniere);
            }
            Etat.MajVerifieLe = DateTime.Now;
            Etat.Sauver();
        }
        catch (Exception ex) { Journal.Ecrire(ex, "recherche des mises à jour"); }
        Emettre("runners", Init());
        Emettre("majs", Majs.Select(VueMaj).ToList());
    }

    static object VueMaj(MajInfo m) => new { type = m.Type, id = m.Id, nom = m.Nom, installee = m.Installee, nouvelle = m.Nouvelle, notes = m.Notes, taille = m.Taille, auto = m.Auto };
}
