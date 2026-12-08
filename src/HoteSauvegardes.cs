using System.Text.Json.Nodes;

namespace Leonida;

// Commandes « sauvegardes.* » de l'interface et liens avec le suivi du jeu.
sealed partial class Hote
{
    CoffreSauvegardes coffre;
    ApercuImport apercuImport;

    public CoffreSauvegardes Coffre => coffre ??= new CoffreSauvegardes(this);

    // Appelés par Suivi quand une partie commence / se termine.
    public void SauvegardesDebut(Manifeste r)
    {
        try { Coffre.DebutSession(r); Coffre.BalayerEnFond(r); }
        catch (Exception ex) { Journal.Ecrire(ex, "sauvegardes (début de partie)"); }
    }

    public void SauvegardesFin(Manifeste r)
    {
        try { Coffre.FinSession(r); }
        catch (Exception ex) { Journal.Ecrire(ex, "sauvegardes (fin de partie)"); }
    }

    // Fichier d'une vignette du coffre pour https://media.launcher/sauvegardes/…, ou null.
    public string CheminVignette(string nom) => Coffre.CheminVignette(nom);

    static string ChoisirChemin(bool zip)
    {
        if (zip)
        {
            using var f = new OpenFileDialog
            {
                Title = Langue.T("Choisir une archive de sauvegardes", "Choose a saves archive"),
                Filter = Langue.T("Archive (*.zip)|*.zip", "Archive (*.zip)|*.zip"),
                CheckFileExists = true,
                InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
            };
            return f.ShowDialog() == DialogResult.OK ? f.FileName : null;
        }
        using var d = new FolderBrowserDialog
        {
            Description = Langue.T("Dossier des données d'un runner (celui qui contient 7952987A) ou dossier du runner", "A runner's data folder (the one containing 7952987A) or the runner's folder"),
            UseDescriptionForTitle = true,
        };
        return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
    }

    object ReglagesSauvegardes(JsonNode p)
    {
        var r = string.IsNullOrEmpty(Json.S(p, "runner")) ? Actif : Runner(Json.S(p, "runner"));
        if (r != null && r.EstT2)
        {
            // T2's Daddy : une seule source, le launcher.ini du runner (même fichier que le menu du jeu et que l'onglet Réglages).
            var actuel = T2.LireSauvegardes(r);
            var ch = new List<Changement>();
            var f = r.Fichier("lancement");
            if (f != null)
            {
                if (p?["assistant"] != null) ch.Add(new Changement { Fichier = f.Id, Cle = T2.CleAssistant, Valeur = p["assistant"].GetValue<bool>() ? "1" : "" });
                if (p?["minutes"] != null) ch.Add(new Changement { Fichier = f.Id, Cle = T2.CleMinutes, Valeur = Math.Clamp(Json.I(p, "minutes", actuel.Minutes), 0, 240) == 15 ? "" : Math.Clamp(Json.I(p, "minutes", actuel.Minutes), 0, 240).ToString() });
                if (ch.Count > 0) Reglages.Appliquer(r, FicheDe(r), ch, Langue.T("Sauvegardes", "Saves"), Runners);
            }
            var maj = T2.LireSauvegardes(r);
            return new { assistant = maj.Assistant, minutes = maj.Minutes, touche = maj.Touche };
        }
        var reg = ReglagesSauv.Lire();
        if (p?["assistant"] != null) reg.Assistant = p["assistant"].GetValue<bool>();
        if (p?["minutes"] != null) reg.Minutes = Math.Clamp(Json.I(p, "minutes", reg.Minutes), 0, 240);
        reg.Sauver();
        return new { assistant = reg.Assistant, minutes = reg.Minutes, touche = reg.Touche };
    }

    ApercuImport NouvelApercu(Manifeste r, string chemin)
    {
        ImportSauv.EffacerTemp(apercuImport?.Temp);
        apercuImport = null;
        string temp = null;
        List<SourceSauv> sources;
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(20));
        if (chemin == null) sources = ImportSauv.Chercher(Runners, Sauv.DossierDonnees(r), cts.Token);
        else sources = ImportSauv.Depuis(chemin, out temp);
        var a = ImportSauv.Apercu(r, sources);
        a.Temp = temp;
        apercuImport = a;
        return a;
    }

    public async Task<object> ExecuterSauvegardes(string m, JsonNode p)
    {
        switch (m)
        {
            case "sauvegardes.lister":
            {
                var r = string.IsNullOrEmpty(Json.S(p, "runner")) ? Actif : Runner(Json.S(p, "runner"));
                if (r == null) return new { etat = "sans-runner" };
                return await Task.Run(() => Coffre.Lister(r));
            }
            case "sauvegardes.reglages": return ReglagesSauvegardes(p);
            case "sauvegardes.epingler":
                Coffre.Epingler(Runner(Json.S(p, "runner")), Json.S(p, "id"), p?["epingle"]?.GetValue<bool>() ?? false);
                return null;
            case "sauvegardes.restaurer":
            {
                var r = Runner(Json.S(p, "runner"));
                var id = Json.S(p, "id");
                return await Task.Run(() => Coffre.Restaurer(r, id));
            }
            case "sauvegardes.apercu":
            {
                var r = Runner(Json.S(p, "runner"));
                return await Task.Run(() => NouvelApercu(r, null));
            }
            case "sauvegardes.parcourir":
            {
                var r = Runner(Json.S(p, "runner"));
                var chemin = ChoisirChemin(Json.S(p, "mode") == "zip");     // boîte de dialogue : fil de l'interface
                if (chemin == null) return null;
                return await Task.Run(() => NouvelApercu(r, chemin));
            }
            case "sauvegardes.importer":
            {
                var r = Runner(Json.S(p, "runner"));
                var a = apercuImport;
                if (a == null || a.Id != Json.S(p, "apercu")) throw new InvalidOperationException("Cet aperçu n'est plus valable : relance la recherche.");
                var ids = new HashSet<string>((p?["ids"] as JsonArray ?? new JsonArray()).Select(x => x?.GetValue<string>() ?? ""));
                bool stockage = p?["stockage"]?.GetValue<bool>() ?? false;
                var res = await Task.Run(() => ImportSauv.Appliquer(this, r, a, ids, stockage));
                apercuImport = null;
                return res;
            }
            case "sauvegardes.premierLancement":
            {
                // Une seule fois : si des sauvegardes existent ailleurs et que ce runner n'en a pas, ou de plus anciennes.
                var r = Actif;
                if (Etat.ImportSauvegardesPropose || r == null || !Etat.Accueilli || Banc.Actif || Garde.JeuEnCours(Runners)) return null;
                if (Sauv.DossierDonnees(r) == null) return null;
                var a = await Task.Run(() => NouvelApercu(r, null));
                if (!a.Elements.Any(x => x.Coche)) { ImportSauv.EffacerTemp(a.Temp); apercuImport = null; return null; }
                Etat.ImportSauvegardesPropose = true;
                Etat.Sauver();
                return a;
            }
            case "sauvegardes.oublier":
                ImportSauv.EffacerTemp(apercuImport?.Temp);
                apercuImport = null;
                return null;
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }
}
