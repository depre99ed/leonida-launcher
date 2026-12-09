using System.Text.RegularExpressions;

namespace Leonida;

// Radio Spotify de T2's Daddy : réglages écrits dans le launcher.ini du runner (contrat : outils-dev\contrat-spotify.md).
// Le launcher ne parle jamais à Spotify : il écrit seulement les clés, le runner s'occupe du reste.
static class Spotify
{
    public const string CleSource = "LARP_SPOTIFY_SOURCE", CleStation = "LARP_SPOTIFY_STATION";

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

    // Vérifie et met en forme la valeur d'une clé Spotify avant son écriture (les autres clés passent telles quelles).
    public static string Normaliser(string cle, string valeur)
    {
        if (string.Equals(cle, CleSource, StringComparison.OrdinalIgnoreCase))
        {
            if (valeur.Length == 0) return "";
            return VersUri(valeur) ?? throw new InvalidDataException(Langue.T(
                "Ce n'est pas un lien de playlist Spotify. Colle un lien du type https://open.spotify.com/playlist/… ou spotify:playlist:…",
                "That is not a Spotify playlist link. Paste a link like https://open.spotify.com/playlist/… or spotify:playlist:…"));
        }
        if (string.Equals(cle, CleStation, StringComparison.OrdinalIgnoreCase))
        {
            if (valeur.Length == 0) return "";
            if (!Regex.IsMatch(valeur, @"^[0-9]{1,3}$")) throw new InvalidDataException(Langue.T(
                "Le numéro de station doit être un nombre (ou rester vide pour le choisir en jeu).",
                "The station number must be a number (or stay empty to pick it in game)."));
            return valeur.TrimStart('0').Length == 0 ? "0" : valeur.TrimStart('0');
        }
        return valeur;
    }
}
