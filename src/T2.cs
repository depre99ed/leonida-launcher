using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Leonida;

// « T2's Daddy » : notre fork de LARP. Ses options (variables LARP_*) vivent dans le launcher.ini du runner :
// le launcher les montre dans Réglages, le menu du jeu (F10) les lit et les écrit au même endroit.
// Contrat : outils-dev\contrat-menu.md et outils-dev\contrat-sauvegardes.md.
static class T2
{
    // « T2's Daddy », « tk2's dady » (apostrophes droites ou courbes, majuscules ou non).
    static readonly Regex RxNom = new(@"^\s*(?:t2|tk2)\s*['’‘`]?\s*s\s+dad+y\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static bool NomT2(string s) => !string.IsNullOrEmpty(s) && RxNom.IsMatch(s);

    // Règle de reconnaissance (type « larp » seulement), dans l'ordre :
    //   1. champ « moteur » du manifeste : « t2 » force oui, « larp » (ou « original ») force non ;
    //   2. première ligne non vide de BUILD.txt de l'installation (« T2's Daddy v… ») ;
    //   3. description du larp.exe (nom du produit ou description du fichier) ;
    //   4. à défaut, le nom du runner dans le manifeste.
    // Le résultat est gardé tant que BUILD.txt et larp.exe ne changent pas.
    public static bool Reconnu(Manifeste m)
    {
        if (m == null || !m.EstLarp) return false;
        if (string.Equals(m.Moteur, "t2", StringComparison.OrdinalIgnoreCase)) return true;
        if (string.Equals(m.Moteur, "larp", StringComparison.OrdinalIgnoreCase) || string.Equals(m.Moteur, "original", StringComparison.OrdinalIgnoreCase)) return false;
        string build = null, exe = null;
        long cle = 0;
        try
        {
            build = m.X(@"{installation}\BUILD.txt");
            exe = m.X(@"{installation}\bin\larp.exe");
            cle = (File.Exists(build) ? File.GetLastWriteTimeUtc(build).Ticks : 0) ^ (File.Exists(exe) ? File.GetLastWriteTimeUtc(exe).Ticks * 31 : 0);
        }
        catch { }
        if (m.CacheT2 is (long k, bool r) && k == cle && cle != 0) return r;
        bool oui = false;
        try
        {
            if (!string.IsNullOrEmpty(build) && File.Exists(build))
            {
                var premiere = File.ReadLines(build).Select(l => l.Trim().TrimStart('﻿')).FirstOrDefault(l => l.Length > 0);
                oui = NomT2(premiere);
            }
            if (!oui && !string.IsNullOrEmpty(exe) && File.Exists(exe))
            {
                var v = FileVersionInfo.GetVersionInfo(exe);
                oui = NomT2(v.ProductName) || NomT2(v.FileDescription);
            }
        }
        catch { }
        if (!oui) oui = NomT2(m.Nom);
        m.CacheT2 = (cle, oui);
        return oui;
    }

    public static string FichierLancement(Manifeste m) => Path.Combine(m.X(m.Dossier) ?? "", "launcher.ini");

    // ------------------------------------------------------------------ variables posées au lancement
    // Les clés LARP_* de launcher.ini (options, sauvegardes) sont déjà passées par EnvLarp.
    public static void AjouterEnv(Dictionary<string, string> env, Manifeste m)
    {
        try
        {
            var ini = Path.GetFullPath(FichierLancement(m));
            try { if (!File.Exists(ini) && Directory.Exists(Path.GetDirectoryName(ini))) File.WriteAllText(ini, ""); } catch { }
            env["LARP_LAUNCHER_INI"] = ini;
            env["LARP_RUNNER_NAME"] = m.Nom ?? "T2's Daddy";
            env.TryAdd("LARP_LANGUAGE", Langue.Code == "en" ? "en" : "fr");
            var profils = EcrireProfils(m);
            if (profils != null) env["LARP_PROFILES_FILE"] = profils;
        }
        catch (Exception ex) { Journal.Ecrire(ex, "variables de T2's Daddy"); }
    }

    // donnees\profils-<runner>.json : les profils prêts (Qualité, Équilibré, Performance) pour le menu du jeu.
    static string EcrireProfils(Manifeste m)
    {
        var fi = Fiche.Charger(m.NomFiche ?? "t2", Langue.Code);
        if (fi.Profils.Count == 0 && Presets.ConfigsPourMenu(m).Count == 0) return null;
        var chemin = Path.GetFullPath(Path.Combine(Dossiers.Donnees, "profils-" + Dossiers.Nom(m.Id) + ".json"));
        var contenu = new
        {
            version = 1,
            // Les configs du joueur d'abord (« Mes réglages »), puis les profils prêts.
            profils = Presets.ConfigsPourMenu(m).Select(c => new { id = c.id, nom = c.nom, reglages = c.jeu })
                .Concat(fi.Profils.Select(p => new
                {
                    id = p.Id,
                    nom = p.Nom,
                    reglages = p.Valeurs != null && p.Valeurs.TryGetValue("jeu", out var j) ? j : new Dictionary<string, string>(),
                })).ToList(),
        };
        var texte = System.Text.Json.JsonSerializer.Serialize(contenu, Json.Options);
        try { if (File.Exists(chemin) && File.ReadAllText(chemin, Json.Utf8) == texte) return chemin; } catch { }
        Json.Ecrire(chemin, contenu);
        return chemin;
    }

    // ------------------------------------------------------------------ sauvegardes : launcher.ini = source unique
    public const string CleAssistant = "LARP_SAVE_ASSIST", CleMinutes = "LARP_SAVE_PROMPT_MIN", CleTouche = "LARP_SAVE_KEY";

    // Reprend UNE fois les anciens réglages (donnees\sauvegardes.json) dans le launcher.ini du runner,
    // sans écraser une clé déjà présente. Jeu en cours : reporté au prochain passage.
    public static void MigrerSauvegardes(Manifeste m)
    {
        try
        {
            var reg = ReglagesSauv.Lire();
            if (reg.MigreT2.Contains(m.Id, StringComparer.OrdinalIgnoreCase)) return;
            if (Garde.JeuEnCours(new[] { m })) return;
            var chemin = FichierLancement(m);
            var ini = KvIni.Lire(chemin);
            var kv = new List<KeyValuePair<string, string>>();
            bool Absente(string k) => !ini.TryGetValue(k, out var v) || v.Length == 0;
            if (reg.Assistant && Absente(CleAssistant)) kv.Add(new(CleAssistant, "1"));
            if (reg.Minutes != 15 && Absente(CleMinutes)) kv.Add(new(CleMinutes, reg.Minutes.ToString(CultureInfo.InvariantCulture)));
            if (!string.Equals(reg.Touche, "F11", StringComparison.OrdinalIgnoreCase) && Absente(CleTouche)) kv.Add(new(CleTouche, reg.Touche));
            if (kv.Count > 0) KvIni.Ecrire(chemin, kv);
            reg.MigreT2.Add(m.Id);
            reg.Sauver();
        }
        catch (Exception ex) { Journal.Ecrire(ex, "reprise des réglages de sauvegarde de " + m.Id); }
    }

    // Ancienne radio Spotify (LARP_SPOTIFY…) → clés de la musique (LARP_RADIO_*). Le runner lit encore LARP_SPOTIFY=1 comme
    // LARP_RADIO_MUSIC=1 ; on convertit pour que l'onglet Musique montre l'état réel, sans écraser une clé déjà présente.
    // LARP_SPOTIFY_STATION n'existe plus côté runner : retirée. Jeu en cours : reporté au prochain passage.
    public static void MigrerMusique(Manifeste m)
    {
        try
        {
            var chemin = FichierLancement(m);
            if (!File.Exists(chemin)) return;
            var ini = KvIni.Lire(chemin);
            string[] anciennes = { "LARP_SPOTIFY", "LARP_SPOTIFY_SHUFFLE", "LARP_SPOTIFY_VOLUME", "LARP_SPOTIFY_STATION" };
            if (!anciennes.Any(ini.ContainsKey) || Garde.JeuEnCours(new[] { m })) return;
            bool Absente(string k) => !ini.TryGetValue(k, out var v) || v.Length == 0;
            bool Oui(string k) => ini.TryGetValue(k, out var v) && (v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase) || v.Equals("on", StringComparison.OrdinalIgnoreCase) || v.Equals("yes", StringComparison.OrdinalIgnoreCase));
            var kv = new List<KeyValuePair<string, string>>();
            if (Oui("LARP_SPOTIFY"))
            {
                if (Absente("LARP_RADIO_MUSIC")) kv.Add(new("LARP_RADIO_MUSIC", "1"));
                if (Absente("LARP_RADIO_SOURCE")) kv.Add(new("LARP_RADIO_SOURCE", "spotify"));   // l'ancienne radio ne jouait que Spotify
            }
            if (Oui("LARP_SPOTIFY_SHUFFLE") && Absente("LARP_RADIO_SHUFFLE")) kv.Add(new("LARP_RADIO_SHUFFLE", "1"));
            if (ini.TryGetValue("LARP_SPOTIFY_VOLUME", out var vol) && int.TryParse(vol, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) && Absente("LARP_RADIO_VOLUME"))
                kv.Add(new("LARP_RADIO_VOLUME", Math.Clamp(n, 0, 100).ToString(CultureInfo.InvariantCulture)));
            foreach (var k in anciennes) if (ini.ContainsKey(k)) kv.Add(new(k, ""));
            KvIni.Ecrire(chemin, kv);
            Journal.Ecrire("Radio Spotify de " + m.Id + " reprise dans la musique : " + string.Join(", ", kv.Select(x => x.Key + (x.Value.Length == 0 ? " retirée" : " = " + x.Value))));
        }
        catch (Exception ex) { Journal.Ecrire(ex, "reprise de la radio Spotify de " + m.Id); }
    }

    // Réglages de l'assistant tels que le runner les lira (et comme le menu du jeu les a laissés).
    public static ReglagesSauv LireSauvegardes(Manifeste m)
    {
        MigrerSauvegardes(m);
        var ini = KvIni.Lire(FichierLancement(m));
        var r = new ReglagesSauv { Assistant = false, Minutes = 15, Touche = "F11" };
        if (ini.TryGetValue(CleAssistant, out var a)) r.Assistant = a == "1";
        if (ini.TryGetValue(CleMinutes, out var mn) && int.TryParse(mn, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n)) r.Minutes = Math.Clamp(n, 0, 240);
        if (ini.TryGetValue(CleTouche, out var t) && Regex.IsMatch(t, @"^[A-Za-z0-9_]{1,16}$")) r.Touche = t;
        return r;
    }
}
