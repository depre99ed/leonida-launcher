using System.Globalization;

namespace Leonida;

sealed class FicheCle { public string Nom, Desc; public Dictionary<string, string> Valeurs; }
// Catégorie : id d'une section de la fiche (ex. « image »). ProchainLancement : lu au démarrage du jeu seulement.
// AConfirmer : nom ou valeurs pas encore confirmés avec le runner.
// Min / Max / Defaut : réglage en curseur (ex. volume 0-100, 70 par défaut). Dossier : champ de texte avec « Choisir le dossier » et « Ouvrir le dossier ».
sealed class DefinitionKv { public string Cle, Nom, Desc, Categorie; public List<OptionValeur> Options; public bool Libre, ProchainLancement, Experimental, AConfirmer, Dossier; public string Placeholder; public int? Min, Max, Defaut; }
sealed class RefReglage { public string Fichier, Cle; }
sealed class Groupe { public string Titre; public List<RefReglage> Reglages; }
// Onglets de T2's Daddy, comme dans le menu F10 du runner : chaque section liste ses réglages (« fichier|clé »).
// Special « f9 » : le panneau F9 du launcher (ui\panneau-f9.js) prend la place de ces sections.
sealed class SectionOngletFiche { public string Nom, Special; public List<string> Cles; }
sealed class OngletFiche { public string Id, Nom; public List<SectionOngletFiche> Sections; }
sealed class PresetFiche { public string Id, Nom, Desc; public Dictionary<string, Dictionary<string, string>> Valeurs; }

// Fiche d'une famille de runners (fiches\larp.json) : noms français, essentiels, réglages de lancement, presets.
sealed class Fiche
{
    public Dictionary<string, FicheCle> Cles = new();
    public Dictionary<string, string> Valeurs = new();
    public Dictionary<string, string> Sections = new();
    public List<Groupe> Essentiels = new();
    public Dictionary<string, List<DefinitionKv>> Kv = new();
    public List<PresetFiche> Profils = new();
    public Dictionary<string, List<string>> EssentielsPlus = new();   // t2.json : titre d'un groupe d'essentiels → clés à y ajouter
    public List<OngletFiche> Onglets;                                  // t2.json : les onglets du menu F10 (T2's Daddy seulement)

    // Surcouche anglaise (<nom>.en.json) : libellés des valeurs, sections, titres des groupes,
    // réglages de lancement et profils. Les noms des réglages du jeu viennent alors du settings.ini
    // lui-même (déjà en anglais).
    sealed class Surcouche
    {
        public Dictionary<string, string> Valeurs, Sections;
        public List<string> Essentiels;
        public Dictionary<string, List<DefinitionKv>> Kv;
        public Dictionary<string, PresetFiche> Profils;
        public Dictionary<string, FicheCle> Cles;      // libellés de valeurs propres à une clé (ex. upscaler « off »)
        public List<OngletFiche> Onglets;              // t2.en.json : noms anglais des onglets et de leurs sections (même ordre)
    }

    // Ordre des catégories des options de T2's Daddy dans Réglages.
    static readonly string[] CategoriesT2 = { "image", "performance", "stabilite", "sauvegardes", "musique", "avance" };
    // Réglages de lancement de LARP d'origine repris tels quels pour T2's Daddy, avec leur catégorie.
    static readonly Dictionary<string, string> CategorieLarp = new(StringComparer.OrdinalIgnoreCase)
    {
        ["LARP_RESOLUTION"] = "image", ["LARP_DISPLAY_MODE"] = "image", ["LARP_PROMPTS"] = "image", ["compile_threads"] = "performance",
    };

    // « t2 » = la fiche de LARP (profils, essentiels, réglages du jeu) + t2.json (options du runner, ses catégories, en plus dans les essentiels).
    public static Fiche Charger(string nom, string langue = "fr")
    {
        bool t2 = nom == "t2";
        if (t2) nom = "larp";
        var f = string.IsNullOrEmpty(nom) ? null : Json.Lire<Fiche>(Path.Combine(Dossiers.Fiches, nom + ".json"));
        f ??= new Fiche();
        f.Cles ??= new(); f.Valeurs ??= new(); f.Sections ??= new(); f.Essentiels ??= new(); f.Kv ??= new(); f.Profils ??= new(); f.EssentielsPlus ??= new();
        var fiT2 = t2 ? Json.Lire<Fiche>(Path.Combine(Dossiers.Fiches, "t2.json")) : null;
        if (fiT2?.EssentielsPlus != null)
            foreach (var (titre, cles) in fiT2.EssentielsPlus)
            {
                var g = f.Essentiels.FirstOrDefault(x => x.Titre == titre);
                if (g == null) continue;
                foreach (var c in cles) if (!g.Reglages.Any(x => x.Fichier == "lancement" && x.Cle == c)) g.Reglages.Add(new RefReglage { Fichier = "lancement", Cle = c });
            }
        f.ChargerLangue(nom, langue);
        if (t2) f.AjouterT2(fiT2, langue);
        return f;
    }

    // Options de T2's Daddy : kv « lancement-t2 » = réglages de lancement de LARP + options de t2.json (texte anglais de t2.en.json).
    void AjouterT2(Fiche t, string langue)
    {
        var larp = Kv.TryGetValue("lancement-larp", out var l) ? l : new List<DefinitionKv>();
        var propres = t?.Kv != null && t.Kv.TryGetValue("lancement-t2", out var p) ? p : new List<DefinitionKv>();
        var sections = t?.Sections ?? new();
        if (langue == "en" && Json.Lire<Surcouche>(Path.Combine(Dossiers.Fiches, "t2.en.json")) is Surcouche en)
        {
            if (en.Sections != null) sections = en.Sections;
            var textes = en.Kv != null && en.Kv.TryGetValue("lancement-t2", out var e) ? e.ToDictionary(x => x.Cle, StringComparer.OrdinalIgnoreCase) : new();
            foreach (var d in propres)
            {
                if (!textes.TryGetValue(d.Cle, out var x)) continue;
                d.Nom = x.Nom ?? d.Nom; d.Desc = x.Desc ?? d.Desc; d.Placeholder = x.Placeholder ?? d.Placeholder;
                if (x.Options != null)
                    foreach (var o in d.Options ?? new()) { var eo = x.Options.FirstOrDefault(y => y.V == o.V); if (eo != null) o.L = eo.L; }
            }
        }
        foreach (var (k, v) in sections) Sections[k] = v;
        Onglets = t?.Onglets;
        if (langue == "en" && Onglets != null && Json.Lire<Surcouche>(Path.Combine(Dossiers.Fiches, "t2.en.json"))?.Onglets is { } nomsEn)
            foreach (var o in Onglets)
            {
                var e = nomsEn.FirstOrDefault(x => x.Id == o.Id);
                if (e == null) continue;
                o.Nom = e.Nom ?? o.Nom;
                for (int i = 0; i < Math.Min(o.Sections?.Count ?? 0, e.Sections?.Count ?? 0); i++) o.Sections[i].Nom = e.Sections[i].Nom ?? o.Sections[i].Nom;
            }
        var tout = larp.Where(d => !propres.Any(q => string.Equals(q.Cle, d.Cle, StringComparison.OrdinalIgnoreCase))).ToList();
        foreach (var d in tout) d.Categorie ??= CategorieLarp.TryGetValue(d.Cle, out var c) ? c : "avance";
        tout.AddRange(propres);
        foreach (var d in tout) { d.ProchainLancement = true; d.Categorie ??= "avance"; }
        Kv["lancement-t2"] = tout.OrderBy(d => Math.Max(0, Array.IndexOf(CategoriesT2, d.Categorie))).ToList();
    }

    void ChargerLangue(string nom, string langue)
    {
        var f = this;
        if (langue == "en" && !string.IsNullOrEmpty(nom) && Json.Lire<Surcouche>(Path.Combine(Dossiers.Fiches, nom + ".en.json")) is Surcouche s)
        {
            f.Cles = s.Cles ?? new();
            if (s.Valeurs != null) f.Valeurs = s.Valeurs;
            if (s.Sections != null) f.Sections = s.Sections;
            if (s.Kv != null) foreach (var (k, v) in s.Kv) f.Kv[k] = v;
            if (s.Essentiels != null) for (int i = 0; i < Math.Min(s.Essentiels.Count, f.Essentiels.Count); i++) f.Essentiels[i].Titre = s.Essentiels[i];
            if (s.Profils != null) foreach (var p in f.Profils) if (s.Profils.TryGetValue(p.Id, out var t)) { p.Nom = t.Nom ?? p.Nom; p.Desc = t.Desc ?? p.Desc; }
        }
        else if (langue == "en") f.Cles = new();
    }

    public string Etiquette(string cle, string v)
    {
        if (v == null) return "";
        if (cle != null && Cles.TryGetValue(cle, out var c) && c.Valeurs != null && c.Valeurs.TryGetValue(v, out var l1)) return l1;
        return Valeurs.TryGetValue(v, out var l2) ? l2 : v;
    }

    public List<DefinitionKv> Defs(FichierReglages f) =>
        f.Definitions != null && Kv.TryGetValue(f.Definitions, out var d) ? d : new List<DefinitionKv>();
}

sealed class Impose { public string Variable, Valeur, Source; }
sealed class VueReglage { public string Cle, Nom, Desc, Valeur; public List<OptionValeur> Options; public int? Min, Max, Defaut; public bool Libre, Dossier, Prochain, Experimental, AConfirmer; public string Placeholder; public Impose Impose; }
sealed class VueSection { public string Id, Nom; public List<VueReglage> Reglages = new(); }
sealed class VueFichier { public string Id, Nom, Format, Chemin, Erreur; public bool Existe; public List<VueSection> Sections = new(); }
sealed class VueSectionOnglet { public string Nom, Special; public List<RefReglage> Reglages = new(); }
sealed class VueOnglet { public string Id, Nom; public List<VueSectionOnglet> Sections = new(); }
sealed class VueReglages { public string Runner; public bool Verrou, T2; public List<VueFichier> Fichiers = new(); public List<Groupe> Essentiels; public List<VueOnglet> Onglets; }
sealed class Changement { public string Fichier, Cle, Valeur; }
sealed class LigneHisto { public string Fichier, Cle, Nom, Avant, Apres, AvantL, ApresL; }
sealed class EntreeHisto { public string Id, Date, Source; public List<LigneHisto> Changements; }

static class Reglages
{
    public static VueReglages Vue(Manifeste m, Fiche fi, List<Manifeste> tous)
    {
        var vue = new VueReglages { Runner = m.Id, Verrou = Garde.JeuEnCours(tous), Essentiels = fi.Essentiels, T2 = m.EstT2 };
        if (vue.T2) { T2.MigrerSauvegardes(m); T2.MigrerMusique(m); }   // reprend les anciens réglages (sauvegardes, radio Spotify) dans le launcher.ini
        Dictionary<string, (string valeur, string source)> env;
        try { env = m.VariablesEffectives(); } catch { env = new(StringComparer.OrdinalIgnoreCase); }

        foreach (var f in m.Fichiers ?? new())
        {
            var chemin = m.X(f.Chemin);
            var vf = new VueFichier { Id = f.Id, Nom = f.Nom, Format = f.Format, Chemin = chemin, Existe = File.Exists(chemin) };
            vue.Fichiers.Add(vf);
            try
            {
                if (f.Format == "larp-ini")
                {
                    if (!vf.Existe) { vf.Erreur = "Ce fichier n'existe pas encore : lance le jeu une fois pour qu'il soit créé."; continue; }
                    foreach (var r in LarpIni.Lire(chemin))
                    {
                        var sec = vf.Sections.LastOrDefault();
                        if (sec == null || sec.Id != r.Section)
                        {
                            sec = new VueSection { Id = r.Section, Nom = fi.Sections.TryGetValue(r.Section, out var n) ? n : r.Section };
                            vf.Sections.Add(sec);
                        }
                        fi.Cles.TryGetValue(r.Cle, out var fc);
                        var vr = new VueReglage
                        {
                            Cle = r.Cle, Nom = fc?.Nom ?? r.Nom, Desc = fc?.Desc ?? r.Desc, Valeur = r.Valeur,
                            Min = r.Min, Max = r.Max, Libre = r.Libre,
                            Options = r.Options?.Select(o => new OptionValeur
                            {
                                V = o.V,
                                L = fi.Etiquette(r.Cle, o.V) + (o.Note != null ? " (" + fi.Etiquette(r.Cle, o.Note).ToLowerInvariant() + ")" : ""),
                            }).ToList(),
                        };
                        if (r.Variable != null && env.TryGetValue(r.Variable, out var e))
                            vr.Impose = new Impose { Variable = r.Variable, Valeur = e.valeur, Source = e.source };
                        sec.Reglages.Add(vr);
                    }
                }
                else
                {
                    var vals = KvIni.Lire(chemin);
                    // Réglages sans catégorie : une section au nom du fichier ; avec catégorie (T2's Daddy) : une section par catégorie.
                    VueSection Section(string cat)
                    {
                        var id = cat ?? f.Id;
                        var s = vf.Sections.FirstOrDefault(x => x.Id == id);
                        if (s == null) vf.Sections.Add(s = new VueSection { Id = id, Nom = cat == null ? f.Nom : fi.Sections.TryGetValue(cat, out var n) ? n : cat });
                        return s;
                    }
                    Section(null);
                    foreach (var def in fi.Defs(f))
                    {
                        vals.TryGetValue(def.Cle, out var v);
                        v ??= "";
                        // Clé absente = « default » quand le runner n'a pas d'option vide (ex. stream_budget).
                        if (v.Length == 0 && def.Options != null && !def.Options.Any(o => o.V == "") && def.Options.Any(o => o.V == "default")) v = "default";
                        var opt = def.Options?.FirstOrDefault(o => string.Equals(o.V, v, StringComparison.OrdinalIgnoreCase));
                        if (opt != null) v = opt.V;
                        Section(def.Categorie).Reglages.Add(new VueReglage
                        {
                            Cle = def.Cle, Nom = def.Nom, Desc = def.Desc, Valeur = v, Libre = def.Libre, Options = def.Options, Placeholder = def.Placeholder,
                            Prochain = def.ProchainLancement, Experimental = def.Experimental, AConfirmer = def.AConfirmer,
                            Min = def.Min, Max = def.Max, Defaut = def.Defaut, Dossier = def.Dossier,
                        });
                    }
                    vf.Sections.RemoveAll(x => x.Reglages.Count == 0);
                }
            }
            catch (Exception ex) { vf.Erreur = "Lecture impossible : " + ex.Message; }
        }
        if (vue.T2) vue.Onglets = Onglets(fi, vue);
        return vue;
    }

    // Groupe d'un réglage « non testé » du jeu, comme le menu F10 (untested_tab) : 0 ombres, 1 textures et distance, 2 eau, 3 autres.
    static int GroupeNonTeste(string cle)
    {
        var k = cle.ToLowerInvariant();
        if (k.Contains("shadow") || k.StartsWith("rt_")) return 0;
        if (k.StartsWith("tex_") || k.Contains("lod") || k.Contains("texture") || k.Contains("mip") || k.Contains("cull") || k.Contains("decoration")) return 1;
        if (k.StartsWith("water") || k.StartsWith("volumetrics")) return 2;
        return 3;
    }

    // Les onglets du menu F10 pour T2's Daddy : chaque réglage présent est à la place que la fiche lui donne, une seule fois.
    // Ce que la fiche ne nomme pas : réglages d'image du jeu → « Autres » (Image) ; non testés → Graphismes avancés (4 sections) ;
    // le reste → Runner > Avancé. Les sections et onglets vides disparaissent.
    static List<VueOnglet> Onglets(Fiche fi, VueReglages vue)
    {
        if (fi.Onglets == null || fi.Onglets.Count == 0) return null;
        var presents = new List<(string id, string section)>();   // « fichier|clé » dans l'ordre des fichiers, et section du settings.ini
        foreach (var f in vue.Fichiers)
            foreach (var sec in f.Sections)
                foreach (var r in sec.Reglages) presents.Add(($"{f.Id}|{r.Cle}", f.Format == "larp-ini" ? sec.Id : ""));
        var existe = new HashSet<string>(presents.Select(x => x.id), StringComparer.OrdinalIgnoreCase);
        var placees = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var res = new List<VueOnglet>();
        foreach (var o in fi.Onglets)
        {
            var vo = new VueOnglet { Id = o.Id, Nom = o.Nom };
            foreach (var s in o.Sections ?? new())
            {
                var vs = new VueSectionOnglet { Nom = s.Nom, Special = s.Special };
                foreach (var c in s.Cles ?? new())
                    if (existe.Contains(c) && placees.Add(c)) { var p = c.Split('|', 2); vs.Reglages.Add(new RefReglage { Fichier = p[0], Cle = p[1] }); }
                vo.Sections.Add(vs);
            }
            res.Add(vo);
        }
        var image = res.FirstOrDefault(x => x.Id == "image");
        var avance = res.FirstOrDefault(x => x.Id == "avance");
        var runner = res.FirstOrDefault(x => x.Id == "runner");
        var autresImage = new VueSectionOnglet { Nom = avance?.Sections.LastOrDefault()?.Nom ?? "Autres" };
        foreach (var (id, section) in presents)
        {
            if (placees.Contains(id)) continue;
            var p = id.Split('|', 2);
            var ref_ = new RefReglage { Fichier = p[0], Cle = p[1] };
            if (section == "picture" && image != null) autresImage.Reglages.Add(ref_);
            else if (section == "untested" && avance != null && avance.Sections.Count == 4) avance.Sections[GroupeNonTeste(p[1])].Reglages.Add(ref_);
            else if (runner != null && runner.Sections.Count > 0) runner.Sections[^1].Reglages.Add(ref_);
            else continue;
            placees.Add(id);
        }
        if (image != null && autresImage.Reglages.Count > 0) image.Sections.Insert(Math.Max(0, image.Sections.Count - 1), autresImage);
        foreach (var o in res) o.Sections.RemoveAll(s => s.Special == null && s.Reglages.Count == 0);
        res.RemoveAll(o => o.Sections.Count == 0);
        return res;
    }

    public static Dictionary<string, string> Valeurs(FichierReglages f, string chemin)
    {
        if (f.Format == "larp-ini")
            return File.Exists(chemin)
                ? LarpIni.Lire(chemin).GroupBy(r => r.Cle).ToDictionary(g => g.Key, g => g.First().Valeur)
                : new Dictionary<string, string>();
        return KvIni.Lire(chemin);
    }

    public static string NomReglage(Fiche fi, Dictionary<string, ReglageIni> regs, List<DefinitionKv> defs, string cle)
    {
        if (fi.Cles.TryGetValue(cle, out var c) && c.Nom != null) return c.Nom;
        if (regs != null && regs.TryGetValue(cle, out var r)) return r.Nom;
        return defs?.FirstOrDefault(d => string.Equals(d.Cle, cle, StringComparison.OrdinalIgnoreCase))?.Nom ?? cle;
    }

    public static string Etiq(Fiche fi, List<DefinitionKv> defs, string cle, string v)
    {
        var d = defs?.FirstOrDefault(x => string.Equals(x.Cle, cle, StringComparison.OrdinalIgnoreCase));
        if (d != null) return d.Options?.FirstOrDefault(o => string.Equals(o.V, v, StringComparison.OrdinalIgnoreCase))?.L ?? (v.Length == 0 ? "Par défaut" : v);
        return fi.Etiquette(cle, v);
    }

    static void Verifier(bool larp, Dictionary<string, ReglageIni> regs, List<DefinitionKv> defs, string cle, string val)
    {
        if (larp)
        {
            if (!regs.TryGetValue(cle, out var r)) throw new InvalidDataException($"Réglage inconnu : {cle}");
            if (r.Options != null && r.Options.Any(o => o.V == val)) return;
            if (r.Min != null && int.TryParse(val, out var n) && n >= r.Min && n <= r.Max) return;
            if (r.Libre && val.Length > 0 && val.IndexOfAny(new[] { ';', '#' }) < 0) return;
            throw new InvalidDataException($"Valeur refusée pour {cle} : {val}");
        }
        var d = defs.FirstOrDefault(x => string.Equals(x.Cle, cle, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException($"Réglage inconnu : {cle}");
        if (d.Min != null && d.Max != null)
        {
            if (val.Length == 0 || (int.TryParse(val, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && n >= d.Min && n <= d.Max)) return;
            throw new InvalidDataException($"Valeur refusée pour {cle} : {val} (de {d.Min} à {d.Max})");
        }
        if (d.Libre || d.Options == null || d.Options.Any(o => o.V == val)) return;
        throw new InvalidDataException($"Valeur refusée pour {cle} : {val}");
    }

    // Écrit des changements : jeu fermé, copie des fichiers avant, entrée datée dans l'historique.
    public static int Appliquer(Manifeste m, Fiche fi, List<Changement> changements, string source, List<Manifeste> tous, bool valider = true)
    {
        Garde.VerifierJeuFerme(tous);
        var lignes = new List<LigneHisto>();
        var aEcrire = new List<(FichierReglages f, string chemin, List<KeyValuePair<string, string>> kv)>();

        foreach (var g in (changements ?? new()).Where(c => c?.Fichier != null && c.Cle != null).GroupBy(c => c.Fichier))
        {
            var f = m.Fichier(g.Key) ?? throw new InvalidOperationException("Fichier de réglages inconnu : " + g.Key);
            var chemin = m.X(f.Chemin);
            bool larp = f.Format == "larp-ini";
            if (larp && !File.Exists(chemin)) throw new FileNotFoundException("Réglages introuvables : " + chemin);
            var regs = larp ? LarpIni.Lire(chemin).GroupBy(r => r.Cle).ToDictionary(x => x.Key, x => x.First()) : null;
            var defs = larp ? null : fi.Defs(f);
            var actuel = Valeurs(f, chemin);
            var kvs = new List<KeyValuePair<string, string>>();
            foreach (var c in g)
            {
                var val = (c.Valeur ?? "").Trim();
                if (val.Contains('\n') || val.Contains('\r')) throw new InvalidDataException("Valeur invalide pour " + c.Cle);
                if (!larp) val = Musique.Normaliser(c.Cle, val);
                if (valider) Verifier(larp, regs, defs, c.Cle, val);
                else if (larp && !regs.ContainsKey(c.Cle)) continue;
                actuel.TryGetValue(c.Cle, out var avant);
                avant ??= "";
                if (string.Equals(avant, val, StringComparison.Ordinal) || kvs.Any(k => k.Key == c.Cle)) continue;
                kvs.Add(new(c.Cle, val));
                lignes.Add(new LigneHisto
                {
                    Fichier = f.Id, Cle = c.Cle, Nom = NomReglage(fi, regs, defs, c.Cle),
                    Avant = avant, Apres = val, AvantL = Etiq(fi, defs, c.Cle, avant), ApresL = Etiq(fi, defs, c.Cle, val),
                });
            }
            if (kvs.Count > 0) aEcrire.Add((f, chemin, kvs));
        }
        if (lignes.Count == 0) return 0;

        var id = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
        var dossier = Path.Combine(Dossiers.Historique(m.Id), id);
        Directory.CreateDirectory(dossier);
        foreach (var (f, chemin, _) in aEcrire)
        {
            if (File.Exists(chemin)) File.Copy(chemin, Path.Combine(dossier, f.Id + ".ini"));
            else File.WriteAllText(Path.Combine(dossier, f.Id + ".absent"), "");
        }
        Json.Ecrire(Path.Combine(dossier, "entree.json"), new EntreeHisto { Id = id, Date = DateTime.Now.ToString("o"), Source = source, Changements = lignes });
        foreach (var (f, chemin, kvs) in aEcrire)
        {
            if (f.Format == "larp-ini") LarpIni.Ecrire(chemin, kvs);
            else KvIni.Ecrire(chemin, kvs);
        }
        return lignes.Count;
    }

    public static List<EntreeHisto> Historique(Manifeste m)
    {
        var l = new List<EntreeHisto>();
        foreach (var d in Directory.GetDirectories(Dossiers.Historique(m.Id)).OrderByDescending(x => x, StringComparer.Ordinal).Take(200))
        {
            var e = Json.Lire<EntreeHisto>(Path.Combine(d, "entree.json"));
            if (e != null) l.Add(e);
        }
        return l;
    }

    // Revient à l'état d'avant une entrée de l'historique (et note ce retour dans l'historique).
    public static int Restaurer(Manifeste m, Fiche fi, string id, List<Manifeste> tous)
    {
        var dossier = Path.Combine(Dossiers.Historique(m.Id), Dossiers.Nom(id));
        var entree = Json.Lire<EntreeHisto>(Path.Combine(dossier, "entree.json"))
            ?? throw new DirectoryNotFoundException("Entrée d'historique introuvable.");
        var ch = new List<Changement>();
        foreach (var f in m.Fichiers ?? new())
        {
            var sauve = Path.Combine(dossier, f.Id + ".ini");
            bool absent = File.Exists(Path.Combine(dossier, f.Id + ".absent"));
            if (!File.Exists(sauve) && !absent) continue;
            var cible = absent ? new Dictionary<string, string>() : Valeurs(f, sauve);
            var actuel = Valeurs(f, m.X(f.Chemin));
            foreach (var k in actuel.Keys.Union(cible.Keys, StringComparer.OrdinalIgnoreCase))
            {
                cible.TryGetValue(k, out var v); v ??= "";
                actuel.TryGetValue(k, out var a); a ??= "";
                if (v != a) ch.Add(new Changement { Fichier = f.Id, Cle = k, Valeur = v });
            }
        }
        var quand = DateTime.TryParse(entree.Date, out var dt) ? dt.ToString("dd/MM 'à' HH:mm") : entree.Date;
        return Appliquer(m, fi, ch, $"Retour avant « {entree.Source} » ({quand})", tous, valider: false);
    }
}
