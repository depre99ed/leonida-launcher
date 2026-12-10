using System.Text;

namespace Leonida;

sealed class PresetVue { public string Id, Nom, Type, Desc, Date; public int Nb; public bool Actif, Modifiable; }
sealed class ApercuPreset { public string Id, Nom, Type, Desc; public List<LigneHisto> Changements = new(); public int Ignores; }

// Deux sortes de presets, rangés par runner :
//   profil:<id>  profils prêts de la fiche (Qualité, Équilibré, Performance)
//   config:<nom> configs enregistrées par l'utilisateur (donnees\presets\<runner>\<nom>.ini)
static class Presets
{
    static (string type, string reste) Separer(string id)
    {
        int i = (id ?? "").IndexOf(':');
        return i < 0 ? ("", id ?? "") : (id[..i], id[(i + 1)..]);
    }

    static int Compter(Dictionary<string, Dictionary<string, string>> c) => c?.Values.Sum(v => v.Count) ?? 0;

    static Dictionary<string, Dictionary<string, string>> Copie(Dictionary<string, Dictionary<string, string>> c) =>
        (c ?? new()).ToDictionary(kv => kv.Key, kv => new Dictionary<string, string>(kv.Value ?? new()));

    static string CheminConfig(Manifeste m, string nom)
    {
        var chemin = Path.Combine(Dossiers.Presets(m.Id), Dossiers.Nom(nom) + ".ini");
        if (!File.Exists(chemin)) throw new FileNotFoundException("Config introuvable : " + nom);
        return chemin;
    }

    static string Unique(Manifeste m, string nom)
    {
        var dossier = Dossiers.Presets(m.Id);
        var baseNom = Dossiers.Nom(nom);
        var chemin = Path.Combine(dossier, baseNom + ".ini");
        for (int i = 2; File.Exists(chemin); i++) chemin = Path.Combine(dossier, $"{baseNom} ({i}).ini");
        return chemin;
    }

    public static List<PresetVue> Lister(Manifeste m, Fiche fi, Etat etat)
    {
        etat.PresetActif.TryGetValue(m.Id, out var actif);
        var l = new List<PresetVue>();
        foreach (var p in fi.Profils)
            l.Add(new PresetVue { Id = "profil:" + p.Id, Nom = p.Nom, Type = "profil", Desc = p.Desc, Nb = Compter(p.Valeurs) });
        foreach (var f in Directory.GetFiles(Dossiers.Presets(m.Id), "*.ini").OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
        {
            try
            {
                var (nom, date, contenu) = LireFichier(f);
                l.Add(new PresetVue { Id = "config:" + Path.GetFileNameWithoutExtension(f), Nom = nom, Type = "config", Date = date, Nb = Compter(contenu), Modifiable = true });
            }
            catch (Exception ex) { Journal.Ecrire(ex, f); }
        }
        foreach (var p in l) p.Actif = p.Id == actif;
        return l;
    }

    public static Dictionary<string, Dictionary<string, string>> Contenu(Manifeste m, Fiche fi, string id, out string nom, out string type, out string desc)
    {
        var (t, x) = Separer(id);
        type = t;
        desc = null;
        switch (t)
        {
            case "profil":
                var p = fi.Profils.FirstOrDefault(q => q.Id == x) ?? throw new KeyNotFoundException("Profil introuvable.");
                nom = p.Nom; desc = p.Desc;
                return Copie(p.Valeurs);
            case "config":
                var (nm, _, c) = LireFichier(CheminConfig(m, x));
                nom = nm;
                return c;
        }
        throw new KeyNotFoundException("Preset inconnu : " + id);
    }

    public static string Nom(Manifeste m, Fiche fi, string id)
    {
        try { Contenu(m, fi, id, out var nom, out _, out _); return nom; } catch { return null; }
    }

    public static ApercuPreset Apercu(Manifeste m, Fiche fi, string id)
    {
        var contenu = Contenu(m, fi, id, out var nom, out var type, out var desc);
        var a = new ApercuPreset { Id = id, Nom = nom, Type = type, Desc = desc };
        foreach (var (fic, vals) in contenu)
        {
            var f = m.Fichier(fic);
            if (f == null) { a.Ignores += vals.Count; continue; }
            var chemin = m.X(f.Chemin);
            bool larp = f.Format == "larp-ini";
            var regs = larp && File.Exists(chemin) ? LarpIni.Lire(chemin).GroupBy(r => r.Cle).ToDictionary(g => g.Key, g => g.First()) : null;
            var defs = larp ? null : fi.Defs(f);
            var actuel = Reglages.Valeurs(f, chemin);
            foreach (var (k, v) in vals)
            {
                if (larp && (regs == null || !regs.ContainsKey(k))) { a.Ignores++; continue; }
                if (!larp && defs.Count > 0 && !defs.Any(d => string.Equals(d.Cle, k, StringComparison.OrdinalIgnoreCase))) { a.Ignores++; continue; }
                actuel.TryGetValue(k, out var av);
                av ??= "";
                var ap = v ?? "";
                if (string.Equals(av, ap, StringComparison.Ordinal)) continue;
                a.Changements.Add(new LigneHisto
                {
                    Fichier = fic, Cle = k, Nom = Reglages.NomReglage(fi, regs, defs, k),
                    Avant = av, Apres = ap, AvantL = Reglages.Etiq(fi, defs, k, av), ApresL = Reglages.Etiq(fi, defs, k, ap),
                });
            }
        }
        return a;
    }

    public static int Charger(Manifeste m, Fiche fi, string id, Etat etat, List<Manifeste> tous)
    {
        var a = Apercu(m, fi, id);
        var n = Reglages.Appliquer(m, fi, a.Changements.Select(c => new Changement { Fichier = c.Fichier, Cle = c.Cle, Valeur = c.Apres }).ToList(),
            $"Preset « {a.Nom} »", tous);
        etat.PresetActif[m.Id] = id;
        etat.Sauver();
        return n;
    }

    // Photo complète des réglages actuels : la recharger redonne exactement le même état.
    static Dictionary<string, Dictionary<string, string>> Photo(Manifeste m, Fiche fi)
    {
        var c = new Dictionary<string, Dictionary<string, string>>();
        foreach (var f in m.Fichiers ?? new())
        {
            var chemin = m.X(f.Chemin);
            if (f.Format == "larp-ini")
            {
                if (File.Exists(chemin)) c[f.Id] = Reglages.Valeurs(f, chemin);
            }
            else
            {
                var vals = KvIni.Lire(chemin);
                c[f.Id] = fi.Defs(f).ToDictionary(d => d.Cle, d => vals.TryGetValue(d.Cle, out var v) ? v : "");
            }
        }
        return c;
    }

    public static string Enregistrer(Manifeste m, Fiche fi, string nom)
    {
        nom = (nom ?? "").Trim();
        if (nom.Length == 0) throw new InvalidDataException("Donne un nom à la config.");
        var chemin = Unique(m, nom);
        EcrireFichier(chemin, nom, m, Photo(m, fi));
        return "config:" + Path.GetFileNameWithoutExtension(chemin);
    }

    public static void Remplacer(Manifeste m, Fiche fi, string id)
    {
        var (t, x) = Separer(id);
        if (t != "config") throw new InvalidOperationException("Seules tes configs peuvent être remplacées.");
        var chemin = CheminConfig(m, x);
        var (nom, _, _) = LireFichier(chemin);
        EcrireFichier(chemin, nom, m, Photo(m, fi));
    }

    public static string Renommer(Manifeste m, string id, string nouveau)
    {
        var (t, x) = Separer(id);
        if (t != "config") throw new InvalidOperationException("Seules tes configs peuvent être renommées.");
        nouveau = (nouveau ?? "").Trim();
        if (nouveau.Length == 0) throw new InvalidDataException("Donne un nom.");
        var ancien = CheminConfig(m, x);
        var (_, _, contenu) = LireFichier(ancien);
        var chemin = Unique(m, nouveau);
        EcrireFichier(chemin, nouveau, m, contenu);
        File.Delete(ancien);
        return "config:" + Path.GetFileNameWithoutExtension(chemin);
    }

    public static string Dupliquer(Manifeste m, Fiche fi, string id)
    {
        var contenu = Contenu(m, fi, id, out var nom, out _, out _);
        var nouveau = nom + " (copie)";
        var chemin = Unique(m, nouveau);
        EcrireFichier(chemin, nouveau, m, contenu);
        return "config:" + Path.GetFileNameWithoutExtension(chemin);
    }

    // Jamais d'effacement définitif : la config part dans donnees\corbeille.
    public static void Supprimer(Manifeste m, string id)
    {
        var (t, x) = Separer(id);
        if (t != "config") throw new InvalidOperationException("Les profils prêts ne se suppriment pas.");
        var chemin = CheminConfig(m, x);
        File.Move(chemin, Path.Combine(Dossiers.Corbeille, $"{DateTime.Now:yyyyMMdd-HHmmss} {Dossiers.Nom(m.Id)} {Path.GetFileName(chemin)}"));
    }

    public static string NomPourFichier(Manifeste m, Fiche fi, string id) => Dossiers.Nom(Nom(m, fi, id) ?? "config") + ".ini";

    public static void Exporter(Manifeste m, Fiche fi, string id, string chemin)
    {
        var contenu = Contenu(m, fi, id, out var nom, out _, out _);
        EcrireFichier(chemin, nom, m, contenu);
    }

    public static string Importer(Manifeste m, string chemin)
    {
        var (nom, _, contenu) = LireFichier(chemin);
        if (Compter(contenu) == 0) throw new InvalidDataException("Ce fichier ne contient aucun réglage.");
        var cible = Unique(m, nom);
        EcrireFichier(cible, nom, m, contenu);
        return "config:" + Path.GetFileNameWithoutExtension(cible);
    }

    // Les configs du joueur (donnees\presets\<runner>\*.ini) : leur nom et leurs réglages du jeu, pour le menu du jeu.
    public static List<(string id, string nom, Dictionary<string, string> jeu)> ConfigsPourMenu(Manifeste m)
    {
        var l = new List<(string, string, Dictionary<string, string>)>();
        try
        {
            foreach (var f in Directory.GetFiles(Dossiers.Presets(m.Id), "*.ini").OrderBy(x => x, StringComparer.CurrentCultureIgnoreCase))
            {
                try
                {
                    var (nom, _, contenu) = LireFichier(f);
                    if (contenu.TryGetValue("jeu", out var jeu) && jeu.Count > 0) l.Add(("perso-" + Path.GetFileNameWithoutExtension(f), nom, jeu));
                }
                catch (Exception ex) { Journal.Ecrire(ex, f); }
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "configs du joueur"); }
        return l;
    }

    static void EcrireFichier(string chemin, string nom, Manifeste m, Dictionary<string, Dictionary<string, string>> contenu)
    {
        var sb = new StringBuilder();
        sb.Append("; T2 Launcher : config de réglages\n");
        sb.Append("; nom = ").Append(nom.Replace('\n', ' ')).Append('\n');
        sb.Append("; runner = ").Append(m.Nom).Append(' ').Append(m.VersionLue()).Append(" (").Append(m.Id).Append(")\n");
        sb.Append("; date = ").Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).Append('\n');
        sb.Append("; Une valeur vide retire la ligne du fichier (valeur par défaut du runner).\n");
        foreach (var (fic, vals) in contenu)
        {
            sb.Append('\n').Append('[').Append(fic).Append("]\n");
            foreach (var (k, v) in vals) sb.Append(k).Append(" = ").Append(v).Append('\n');
        }
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        FichierTexte.Ecrire(chemin, sb.ToString(), false);
    }

    static (string nom, string date, Dictionary<string, Dictionary<string, string>> contenu) LireFichier(string chemin)
    {
        var (texte, _) = FichierTexte.Lire(chemin);
        string nom = null, date = null, section = null;
        var contenu = new Dictionary<string, Dictionary<string, string>>();
        foreach (var brute in texte.Split('\n'))
        {
            var l = brute.TrimEnd('\r').Trim();
            if (l.Length == 0) continue;
            if (l[0] == ';' || l[0] == '#')
            {
                var c = l.TrimStart(';', '#').Trim();
                if (c.StartsWith("nom =", StringComparison.Ordinal)) nom = c[5..].Trim();
                else if (c.StartsWith("date =", StringComparison.Ordinal)) date = c[6..].Trim();
                continue;
            }
            if (l[0] == '[' && l.EndsWith("]")) { section = l[1..^1].Trim(); contenu.TryAdd(section, new()); continue; }
            int eq = l.IndexOf('=');
            if (eq <= 0 || section == null) continue;
            contenu[section][l[..eq].Trim()] = l[(eq + 1)..].Trim();
        }
        return (string.IsNullOrWhiteSpace(nom) ? Path.GetFileNameWithoutExtension(chemin) : nom, date, contenu);
    }
}
