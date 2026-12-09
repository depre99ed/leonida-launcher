using System.Text.RegularExpressions;

namespace Leonida;

// Musique de T2's Daddy (radio du jeu) : réglages écrits dans le launcher.ini du runner (contrat : outils-dev\contrat-musique.md).
// Le launcher ne parle jamais à Spotify : il écrit seulement les clés, le runner s'occupe du reste.
static class Musique
{
    public const string CleSource = "LARP_SPOTIFY_SOURCE", CleDossier = "LARP_MUSIC_DIR";

    static readonly Regex RxLien = new(@"^(?:https?://)?open\.spotify\.com/(?:intl-[a-z]{2,3}/|embed/)?playlist/([A-Za-z0-9]{10,40})(?:[/?#].*)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex RxUri = new(@"^spotify:playlist:([A-Za-z0-9]{10,40})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    static readonly Regex RxUriUtilisateur = new(@"^spotify:user:[^:]+:playlist:([A-Za-z0-9]{10,40})$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    // Lien ou URI de playlist collé par le joueur → « spotify:playlist:ID » ; null si ce n'en est pas un.
    public static string VersUri(string saisie)
    {
        var s = (saisie ?? "").Trim().Trim('<', '>', '"');
        foreach (var rx in new[] { RxLien, RxUri, RxUriUtilisateur })
        {
            var m = rx.Match(s);
            if (m.Success) return "spotify:playlist:" + m.Groups[1].Value;
        }
        return null;
    }

    // Vérifie et met en forme la valeur d'une clé de la musique avant son écriture (les autres clés passent telles quelles).
    public static string Normaliser(string cle, string valeur)
    {
        if (string.Equals(cle, CleSource, StringComparison.OrdinalIgnoreCase))
        {
            if (valeur.Length == 0) return "";
            return VersUri(valeur) ?? throw new InvalidDataException(Langue.T(
                "Ce n'est pas un lien de playlist Spotify. Colle un lien du type https://open.spotify.com/playlist/… ou spotify:playlist:…",
                "That is not a Spotify playlist link. Paste a link like https://open.spotify.com/playlist/… or spotify:playlist:…"));
        }
        if (string.Equals(cle, CleDossier, StringComparison.OrdinalIgnoreCase))
        {
            if (valeur.Length == 0) return "";
            // Le launcher.ini se lit sans ce qui suit « ; » ou « # » : un chemin qui en contient serait coupé.
            if (valeur.IndexOfAny(new[] { ';', '#' }) >= 0) throw new InvalidDataException(Langue.T(
                "Le chemin ne peut pas contenir « ; » ni « # ».", "The path cannot contain « ; » or « # »."));
            if (!Path.IsPathRooted(valeur)) throw new InvalidDataException(Langue.T(
                "Donne le chemin complet du dossier (par exemple D:\\Musique), ou utilise « Choisir le dossier ».",
                "Give the folder's full path (for example D:\\Music), or use « Choose the folder »."));
            return Path.TrimEndingDirectorySeparator(valeur);
        }
        return valeur;
    }
}
