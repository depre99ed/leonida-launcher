using System.Text.Json.Nodes;

namespace Leonida;

// Commandes « Ton PC », recherche du jeu et contrôle de ses fichiers (logique dans VerifPC.cs,
// RechercheJeu.cs et VerifFichiers.cs). Branchées par une seule ligne dans ExecuterAsync.
sealed partial class Hote
{
    // Résultat de « pc.verifier » gardé pour la session (la clé change avec la langue, le dossier du jeu
    // ou le build du runner actif ; « forcer » refait la mesure). Volontairement pas dans Etat : rien à écrire sur le disque.
    object verifPcCache;
    string verifPcCle;
    CancellationTokenSource rechercheJeu;

    static bool CommandeVerifPC(string m) => m is "pc.verifier" or "jeu.rechercher" or "jeu.annulerRecherche" or "jeu.verifierFichiers";

    async Task<object> ExecuterVerifPC(string m, JsonNode p)
    {
        switch (m)
        {
            case "pc.verifier":
            {
                bool forcer = false;
                try { forcer = p?["forcer"]?.GetValue<bool>() == true; } catch { }
                var dossier = DossierJeu();
                var saveur = Actif?.Saveur();
                var cle = $"{Langue.Code}|{dossier}|{saveur}";
                if (!forcer && verifPcCache != null && verifPcCle == cle) return verifPcCache;
                var res = await Task.Run(() => VerifPC.Verifier(dossier, saveur));
                verifPcCache = res;
                verifPcCle = cle;
                return res;
            }
            case "jeu.verifierFichiers":
            {
                var dossier = Json.S(p, "dossier");
                if (string.IsNullOrWhiteSpace(dossier)) dossier = DossierJeu();
                return await Task.Run(() => VerifFichiers.Verifier(dossier));
            }
            case "jeu.annulerRecherche":
                try { rechercheJeu?.Cancel(); } catch (ObjectDisposedException) { }
                return null;
            case "jeu.rechercher":
                return await RechercherJeu();
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }

    // Annonce l'avancement par l'évènement « jeu.recherche » ; rend toutes les copies trouvées.
    async Task<object> RechercherJeu()
    {
        if (rechercheJeu != null) throw new InvalidOperationException(Langue.T("Une recherche est déjà en cours.", "A search is already running."));
        rechercheJeu = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var ct = rechercheJeu.Token;
        try
        {
            var connus = new List<(string chemin, string source)>();
            if (!string.IsNullOrEmpty(Etat.DossierJeu)) connus.Add((Etat.DossierJeu, Langue.T("Choix actuel", "Current choice")));
            foreach (var r in Runners)
                if (r.DossierDuJeu() is string d) connus.Add((d, r.Nom));
            var dossiersRunners = Runners.SelectMany(r => new[] { r.X(r.Dossier), r.X(r.Installation) })
                .Where(d => !string.IsNullOrEmpty(d)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var courant = DossierJeu();

            var liste = await Task.Run(() => RechercheJeu.Chercher(connus, dossiersRunners, courant, pr =>
                Emettre("jeu.recherche", new
                {
                    phase = pr.Phase,
                    lecteur = pr.Lecteur,
                    dossiers = pr.Dossiers,
                    fini = pr.Fini,
                    trouves = pr.Trouves.Select(t => new { chemin = t.Chemin, source = t.Source, courant = t.Courant }).ToList(),
                }), ct));

            return liste.Select(c => new
            {
                chemin = c.Chemin,
                octets = c.Octets,
                date = c.Date == default ? (DateTime?)null : c.Date,
                source = c.Source,
                courant = c.Courant,
            }).ToList();
        }
        finally
        {
            var cts = rechercheJeu;
            rechercheJeu = null;
            cts.Dispose();
        }
    }
}
