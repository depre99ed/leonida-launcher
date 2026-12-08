using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// Panneau F9 de « T2's Daddy » : le runner garde ses réglages dans <données>\7952987A\menu_style.ini
// (écrits par son menu F10, modifiables ici jeu fermé). Contrat : outils-dev\contrat-menu.md.
sealed class VuePanneau
{
    public bool Dispo, Verrou, Existe;
    public string Runner, Chemin, Raison;
    public bool Actif;
    public string Coin, Fond, Texte;
    public int X, Y, Echelle, Opacite;
    public List<string> Items = new();
}

static class PanneauF9
{
    public static readonly string[] Coins = { "top-left", "top-center", "top-right", "middle-left", "center", "middle-right", "bottom-left", "bottom-center", "bottom-right" };
    public static readonly string[] Tous = { "fps", "fg", "ms", "low1", "gpu", "watts", "vram", "gpu_temp", "cpu", "ram", "clock", "session" };
    const string ItemsDefaut = "fps,fg,ms,low1,gpu,watts,vram", FondDefaut = "#16181d", TexteDefaut = "#f2f3f5";
    static readonly Regex RxCouleur = new(@"^#[0-9a-fA-F]{6}$", RegexOptions.CultureInvariant);

    public static string Fichier(Manifeste m)
    {
        var d = Sauv.DossierDonnees(m);
        return string.IsNullOrEmpty(d) ? null : Path.Combine(d, FormatSauv.Jeu, "menu_style.ini");
    }

    // Lecture à part de KvIni : une valeur « #ff3d8b » ne doit pas être prise pour un commentaire.
    static Dictionary<string, string> Lire(string chemin)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (!File.Exists(chemin)) return d;
        var (texte, _) = FichierTexte.Lire(chemin);
        foreach (var brute in texte.Split('\n'))
        {
            var l = brute.Trim();
            if (l.Length == 0 || l[0] == ';' || l[0] == '#' || l[0] == '[') continue;
            int eq = l.IndexOf('=');
            if (eq <= 0) continue;
            var k = l[..eq].Trim();
            if (!d.ContainsKey(k)) d[k] = l[(eq + 1)..].Trim();
        }
        return d;
    }

    static int Entier(Dictionary<string, string> d, string cle, int defaut, int min, int max)
        => d.TryGetValue(cle, out var s) && int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? Math.Clamp(n, min, max) : defaut;

    static string Couleur(Dictionary<string, string> d, string cle, string defaut)
        => d.TryGetValue(cle, out var s) && RxCouleur.IsMatch(s) ? s.ToLowerInvariant() : defaut;

    static List<string> ListeItems(string s)
    {
        var l = new List<string>();
        foreach (var x in (s ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var id = x.ToLowerInvariant();
            if (Tous.Contains(id) && !l.Contains(id)) l.Add(id);
        }
        return l;
    }

    public static VuePanneau Vue(Manifeste m, List<Manifeste> tous)
    {
        var v = new VuePanneau { Runner = m.Id, Verrou = Garde.JeuEnCours(tous) };
        if (!m.EstT2) { v.Raison = Langue.T("Ce runner n'a pas de panneau F9.", "This runner has no F9 panel."); return v; }
        v.Chemin = Fichier(m);
        if (v.Chemin == null) { v.Raison = Langue.T("Le dossier de données du runner est introuvable.", "The runner's data folder was not found."); return v; }
        v.Dispo = true;
        v.Existe = File.Exists(v.Chemin);
        var d = Lire(v.Chemin);
        v.Actif = d.TryGetValue("perf_overlay", out var po) && po.Equals("mini", StringComparison.OrdinalIgnoreCase);
        v.Coin = d.TryGetValue("panel_corner", out var c) && Coins.Contains(c.ToLowerInvariant()) ? c.ToLowerInvariant() : "top-left";
        v.X = Entier(d, "panel_x", 0, -4000, 4000);
        v.Y = Entier(d, "panel_y", 0, -4000, 4000);
        v.Echelle = Math.Clamp((int)Math.Round(Entier(d, "panel_scale", 100, 50, 200) / 10.0) * 10, 50, 200);
        v.Items = d.TryGetValue("panel_items", out var it) ? ListeItems(it) : ListeItems(ItemsDefaut);
        v.Fond = d.TryGetValue("panel_bg", out var bg) && bg.Equals("none", StringComparison.OrdinalIgnoreCase) ? "none" : Couleur(d, "panel_bg", FondDefaut);
        v.Opacite = Entier(d, "panel_bg_opacity", 85, 0, 100);
        v.Texte = Couleur(d, "panel_text", TexteDefaut);
        return v;
    }

    // Écrit seulement ce qui change par rapport au fichier ; le reste (commentaires, ordre, autres clés,
    // fins de ligne, absence de BOM) est gardé tel quel. Une valeur par défaut retire la ligne.
    public static VuePanneau Ecrire(Manifeste m, JsonNode p, List<Manifeste> tous)
    {
        Garde.VerifierJeuFerme(tous);
        var av = Vue(m, tous);
        if (!av.Dispo) throw new InvalidOperationException(av.Raison);

        bool actif = p?["actif"] is JsonNode na ? na.GetValue<bool>() : av.Actif;
        var coin = (Json.S(p, "coin") ?? av.Coin).ToLowerInvariant();
        if (!Coins.Contains(coin)) throw new InvalidDataException("Position invalide : " + coin);
        int x = Math.Clamp(Json.I(p, "x", av.X), -4000, 4000), y = Math.Clamp(Json.I(p, "y", av.Y), -4000, 4000);
        int ech = Json.I(p, "echelle", av.Echelle);
        if (ech < 50 || ech > 200 || ech % 10 != 0) throw new InvalidDataException("Taille invalide : " + ech + " (50 à 200, par pas de 10).");
        int op = Json.I(p, "opacite", av.Opacite);
        if (op < 0 || op > 100) throw new InvalidDataException("Opacité invalide : " + op + " (0 à 100).");
        var fond = (Json.S(p, "fond") ?? av.Fond).Trim().ToLowerInvariant();
        if (fond != "none" && !RxCouleur.IsMatch(fond)) throw new InvalidDataException("Couleur de fond invalide : " + fond + " (#RRGGBB attendu).");
        var texte = (Json.S(p, "texte") ?? av.Texte).Trim().ToLowerInvariant();
        if (!RxCouleur.IsMatch(texte)) throw new InvalidDataException("Couleur du texte invalide : " + texte + " (#RRGGBB attendu).");
        var items = p?["items"] is JsonArray ja ? ListeItems(string.Join(",", ja.Select(n => n?.ToString()))) : av.Items;

        var kv = new List<KeyValuePair<string, string>>();
        void Poser(string cle, string val, string defaut, bool change)
        {
            if (change) kv.Add(new(cle, val == defaut ? "" : val));
        }
        Poser("perf_overlay", actif ? "mini" : "", "", actif != av.Actif);
        Poser("panel_corner", coin, "top-left", coin != av.Coin);
        Poser("panel_x", x.ToString(CultureInfo.InvariantCulture), "0", x != av.X);
        Poser("panel_y", y.ToString(CultureInfo.InvariantCulture), "0", y != av.Y);
        Poser("panel_scale", ech.ToString(CultureInfo.InvariantCulture), "100", ech != av.Echelle);
        Poser("panel_items", string.Join(",", items), ItemsDefaut, !items.SequenceEqual(av.Items));
        Poser("panel_bg", fond, FondDefaut, fond != av.Fond);
        Poser("panel_bg_opacity", op.ToString(CultureInfo.InvariantCulture), "85", op != av.Opacite);
        Poser("panel_text", texte, TexteDefaut, texte != av.Texte);
        // Liste vide voulue (aucune mesure) : « panel_items = » vide ne se distingue pas du défaut, on l'interdit.
        if (items.Count == 0) throw new InvalidDataException(Langue.T("Choisis au moins une mesure à afficher.", "Pick at least one item to show."));
        if (kv.Count > 0) KvIni.Ecrire(av.Chemin, kv);
        return Vue(m, tous);
    }
}
