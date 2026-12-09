using System.Diagnostics;
using System.Text.Json.Nodes;

namespace Leonida;

// Commandes « musique.* » de l'interface : choisir et ouvrir le dossier de musique de T2's Daddy.
// Le launcher ne lit jamais la musique : il choisit seulement un dossier, que le runner jouera (LARP_MUSIC_DIR).
sealed partial class Hote
{
    // Le dossier « musique » par défaut du runner : à la racine de l'installation, parent de bin\.
    static string DossierMusiqueDefaut(Manifeste r) => Path.Combine(r.X(r.Installation ?? r.Dossier) ?? "", "musique");

    object ExecuterMusique(string m, JsonNode p)
    {
        var r = string.IsNullOrEmpty(Json.S(p, "runner")) ? Actif : Runner(Json.S(p, "runner"));
        switch (m)
        {
            case "musique.choisirDossier":
            {
                using var d = new FolderBrowserDialog
                {
                    Description = Langue.T("Dossier de ta musique (MP3, FLAC, OGG, WAV, M4A ; sous-dossiers compris)", "The folder of your music (MP3, FLAC, OGG, WAV, M4A; sub-folders included)"),
                    UseDescriptionForTitle = true,
                };
                var actuel = (Json.S(p, "dossier") ?? "").Trim();
                if (actuel.Length > 0 && Directory.Exists(actuel)) d.InitialDirectory = actuel;
                return d.ShowDialog() == DialogResult.OK ? d.SelectedPath : null;
            }
            case "musique.ouvrirDossier":
            {
                var voulu = (Json.S(p, "dossier") ?? "").Trim();
                var chemin = voulu.Length > 0 ? voulu : DossierMusiqueDefaut(r);
                // Seul le dossier par défaut est créé s'il manque : un chemin choisi à la main qui n'existe plus est une erreur à montrer.
                if (voulu.Length == 0) Directory.CreateDirectory(chemin);
                else if (!Directory.Exists(chemin)) throw new DirectoryNotFoundException(Langue.T("Ce dossier n'existe pas : ", "This folder does not exist: ") + chemin);
                Process.Start(new ProcessStartInfo(chemin) { UseShellExecute = true });
                return chemin;
            }
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }
}
