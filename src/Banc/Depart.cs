using System.Globalization;

namespace Leonida;

// Sauvegarde de départ du banc : « la plus récente » (rien à faire), un emplacement précis du runner source
// (« emp:<chemin relatif du conteneur> ») ou une sauvegarde gardée pour les bancs (« gardee:<id> »).
// Seule la COPIE du test est modifiée : les vraies sauvegardes ne sont jamais touchées.
static class Depart
{
    public static string RacineGardees => Path.Combine(Dossiers.Donnees, "bancs", "sauvegardes");

    sealed class InfosGardee
    {
        public string Nom, Date, Titre, Conteneur, Relatif, Enregistre, Runner;
    }

    public sealed class Choisi
    {
        public string Nom, Relatif, Version;       // Version : dossier v<N> à copier (lecture seule)
    }

    static string Local(string iso) =>
        DateTime.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)
            ? d.ToLocalTime().ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture) : "";

    static string Iso(DateTime utc) => utc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    static string Base(string dossier)
    {
        var n = Path.GetFileName(dossier);
        int i = n.LastIndexOf('~');
        return i > 0 ? n[..i] : n;
    }

    static string Saves(string donnees) => Path.GetFullPath(Path.Combine(donnees, FormatSauv.Jeu, "saves"));

    // Chemin relatif sûr d'un conteneur sous saves\ (jamais en dehors).
    static string Cible(string donnees, string relatif)
    {
        var saves = Saves(donnees);
        var c = Path.GetFullPath(Path.Combine(saves, (relatif ?? "").Replace('/', '\\')));
        if (string.IsNullOrEmpty(relatif) || !c.StartsWith(saves + "\\", StringComparison.OrdinalIgnoreCase) || !FormatSauv.EstConteneur(Path.GetFileName(c)))
            throw new InvalidOperationException(Langue.T("Emplacement de sauvegarde invalide.", "Invalid save slot."));
        return c;
    }

    static DateTime HeureVersion(VersionJeu v) => v.Heure ?? File.GetLastWriteTimeUtc(Path.Combine(v.Dossier, "manifest"));

    // Ce que la page Tests propose pour un runner source.
    public static object Lister(string donnees, string racine = null)
    {
        var emplacements = new List<(DateTime t, object o)>();
        if (donnees != null)
            foreach (var c in FormatSauv.Conteneurs(donnees))
            {
                var nom = Base(c);
                var genre = FormatSauv.Genre(nom);
                if (genre is not ("auto" or "manuel")) continue;
                VersionJeu v;
                try { v = FormatSauv.LireVersion(c); } catch { continue; }
                if (v == null) continue;
                var t = HeureVersion(v);
                emplacements.Add((t, new
                {
                    id = "emp:" + Path.GetRelativePath(Saves(donnees), c).Replace('\\', '/'),
                    conteneur = nom, genre, titre = v.Titre ?? v.Affiche ?? nom, enregistreLe = Iso(t),
                }));
            }
        var gardees = new List<(DateTime t, object o)>();
        racine ??= RacineGardees;
        try
        {
            if (Directory.Exists(racine))
                foreach (var d in Directory.EnumerateDirectories(racine))
                {
                    var i = Json.Lire<InfosGardee>(Path.Combine(d, "infos.json"));
                    if (i == null || !File.Exists(Path.Combine(d, "v", "manifest"))) continue;
                    DateTime.TryParse(i.Date, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t);
                    gardees.Add((t, new { id = "gardee:" + Path.GetFileName(d), nom = i.Nom, date = i.Date, titre = i.Titre, conteneur = i.Conteneur, enregistreLe = i.Enregistre }));
                }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "sauvegardes gardées pour les bancs"); }
        return new
        {
            emplacements = emplacements.OrderByDescending(x => x.t).Select(x => x.o).ToList(),
            gardees = gardees.OrderByDescending(x => x.t).Select(x => x.o).ToList(),
        };
    }

    // Retrouve la sauvegarde demandée ; lève une erreur claire si elle n'existe plus.
    public static Choisi Resoudre(string donnees, string depart, string racine = null)
    {
        racine ??= RacineGardees;
        if (string.IsNullOrEmpty(depart)) return null;
        if (depart.StartsWith("emp:", StringComparison.Ordinal))
        {
            var rel = depart[4..];
            var c = Cible(donnees, rel);
            var v = Directory.Exists(c) ? FormatSauv.LireVersion(c) : null;
            if (v == null) throw new InvalidOperationException(Langue.T("Cet emplacement de sauvegarde n'existe plus ou est illisible : choisis-en un autre.", "This save slot no longer exists or cannot be read: pick another one."));
            var nom = Base(c);
            return new Choisi { Relatif = rel.Replace('/', '\\'), Version = v.Dossier, Nom = $"{v.Titre ?? v.Affiche ?? nom} ({nom}, {Local(Iso(HeureVersion(v)))})" };
        }
        if (depart.StartsWith("gardee:", StringComparison.Ordinal))
        {
            var id = depart[7..];
            if (id.Length == 0 || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains(".."))
                throw new InvalidOperationException(Langue.T("Sauvegarde gardée invalide.", "Invalid kept save."));
            var d = Path.Combine(racine, id);
            var i = Json.Lire<InfosGardee>(Path.Combine(d, "infos.json"));
            if (i == null || !File.Exists(Path.Combine(d, "v", "manifest")))
                throw new InvalidOperationException(Langue.T("Cette sauvegarde gardée n'existe plus : choisis-en une autre.", "This kept save no longer exists: pick another one."));
            return new Choisi { Relatif = i.Relatif.Replace('/', '\\'), Version = Path.Combine(d, "v"), Nom = $"{i.Nom} ({Local(i.Date)})" };
        }
        throw new InvalidOperationException("Sauvegarde de départ inconnue : " + depart);
    }

    // Dans la COPIE des données du test : ne garde que l'emplacement choisi parmi les sauvegardes (auto et manuelles),
    // le jeu n'a plus que lui à charger. Profil, réglages, PlayerCrossSlot… ne sont pas touchés.
    public static string Appliquer(string copieDonnees, string depart, string racine = null)
    {
        var d = Resoudre(copieDonnees, depart, racine);
        if (d == null) return null;
        var tmp = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(copieDonnees).TrimEnd('\\')) ?? Path.GetTempPath(), "depart-" + Guid.NewGuid().ToString("N")[..8]);
        try
        {
            FormatSauv.CopierVersion(d.Version, tmp);
            foreach (var c in FormatSauv.Conteneurs(copieDonnees))
                if (FormatSauv.Genre(Base(c)) is "auto" or "manuel") Directory.Delete(c, true);
            var cible = Cible(copieDonnees, d.Relatif);
            if (Directory.Exists(cible)) Directory.Delete(cible, true);
            FormatSauv.EcrireNouvelleVersion(cible, tmp, null);
        }
        finally { try { if (Directory.Exists(tmp)) Directory.Delete(tmp, true); } catch { } }
        return d.Nom;
    }

    // Garde une copie d'une version (dossier v<N> lu en lecture seule) pour les bancs futurs.
    public static object Garder(string versionDossier, string relatif, string titre, string conteneur, string enregistreLe, string runner, string nom, string racine = null)
    {
        if (string.IsNullOrWhiteSpace(nom)) nom = titre ?? conteneur;
        nom = nom.Trim();
        if (nom.Length > 80) nom = nom[..80];
        racine ??= RacineGardees;
        Directory.CreateDirectory(racine);
        var id = $"{DateTime.Now:yyyyMMdd-HHmmss}-{Dossiers.Nom(nom)}";
        var final = Path.Combine(racine, id);
        var prov = final + ".tmp";
        try
        {
            if (Directory.Exists(prov)) Directory.Delete(prov, true);
            FormatSauv.CopierVersion(versionDossier, Path.Combine(prov, "v"));
            if (FormatSauv.Empreinte(Path.Combine(prov, "v")) != FormatSauv.Empreinte(versionDossier))
                throw new IOException(Langue.T("La copie n'est pas identique : la sauvegarde a changé pendant la copie, réessaie.", "The copy is not identical: the save changed while copying, try again."));
            Json.Ecrire(Path.Combine(prov, "infos.json"), new InfosGardee
            {
                Nom = nom, Date = Iso(DateTime.UtcNow), Titre = titre, Conteneur = conteneur, Relatif = relatif.Replace('\\', '/'), Enregistre = enregistreLe, Runner = runner,
            });
            Directory.Move(prov, final);
        }
        catch
        {
            try { if (Directory.Exists(prov)) Directory.Delete(prov, true); } catch { }
            throw;
        }
        return new { ok = true, id = "gardee:" + id, nom };
    }

    // Garde l'état actuel d'un emplacement du runner (jeu fermé).
    public static object GarderEmplacement(string donnees, string depart, string nom, string runner, string racine = null)
    {
        var d = Resoudre(donnees, depart) ?? throw new InvalidOperationException("Aucun emplacement choisi.");
        var v = FormatSauv.LireVersion(Cible(donnees, d.Relatif));
        return Garder(v.Dossier, d.Relatif, v.Titre ?? v.Affiche, v.Nom, Iso(HeureVersion(v)), runner, nom, racine);
    }

    public static void Oublier(string depart, string racine = null)
    {
        if (depart == null || !depart.StartsWith("gardee:", StringComparison.Ordinal)) return;
        var id = depart[7..];
        if (id.Length == 0 || id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..")) return;
        var d = Path.Combine(racine ?? RacineGardees, id);
        if (Directory.Exists(d)) Directory.Delete(d, true);
    }
}
