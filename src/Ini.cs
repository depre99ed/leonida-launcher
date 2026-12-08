using System.Text;
using System.Text.RegularExpressions;

namespace LauncherGTA6;

sealed class OptionValeur
{
    public string V;      // valeur écrite dans le fichier
    public string L;      // étiquette affichée
    public string Note;   // précision entre parenthèses, ex. « default (off) »
}

// Un réglage d'un settings.ini de la famille LARP, qui se décrit lui-même :
//   ; Nom. Explication.
//   ; Values: default, low, medium. Takes effect at once. LARP_XXX wins over it.
//   cle = valeur
sealed class ReglageIni
{
    public string Cle, Section, Nom, Desc, Variable, Valeur;
    public bool AuDemarrage, Libre;
    public List<OptionValeur> Options;
    public int? Min, Max;
}

static class FichierTexte
{
    public static (string texte, bool bom) Lire(string chemin)
    {
        var b = File.ReadAllBytes(chemin);
        bool bom = b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF;
        return (Json.Utf8.GetString(b, bom ? 3 : 0, b.Length - (bom ? 3 : 0)), bom);
    }

    // Écrit à côté puis remplace : le fichier n'est jamais à moitié écrit.
    public static void Ecrire(string chemin, string texte, bool bom)
    {
        var tmp = chemin + ".tmp-launcher";
        File.WriteAllText(tmp, texte, new UTF8Encoding(bom));
        File.Move(tmp, chemin, true);
    }
}

static class LarpIni
{
    static readonly Regex RxPlage = new(@"^(-?\d+) to (-?\d+)$");
    static readonly Regex RxNote = new(@"^(\S+) \((.+)\)$");
    static readonly Regex RxVariable = new(@"(LARP_[A-Z0-9_]+) wins");

    public static List<ReglageIni> Lire(string chemin)
    {
        var (texte, _) = FichierTexte.Lire(chemin);
        var res = new List<ReglageIni>();
        var commentaires = new List<string>();
        string section = "";
        foreach (var brute in texte.Split('\n'))
        {
            var l = brute.TrimEnd('\r').Trim();
            if (l.Length == 0) { commentaires.Clear(); continue; }
            if (l[0] == ';' || l[0] == '#') { commentaires.Add(l.TrimStart(';', '#').Trim()); continue; }
            if (l[0] == '[' && l.EndsWith("]")) { section = l[1..^1].Trim(); commentaires.Clear(); continue; }
            int eq = l.IndexOf('=');
            if (eq <= 0) { commentaires.Clear(); continue; }

            var r = new ReglageIni { Cle = l[..eq].Trim(), Valeur = l[(eq + 1)..].Trim(), Section = section };
            var desc = new List<string>();
            string valeurs = null;
            foreach (var c in commentaires)
            {
                if (c.StartsWith("Values:", StringComparison.Ordinal)) valeurs = c["Values:".Length..].Trim();
                else if (valeurs != null) valeurs += " " + c;
                else desc.Add(c);
            }
            var d = string.Join(" ", desc);
            int p = d.IndexOf(". ", StringComparison.Ordinal);
            r.Nom = p > 0 ? d[..p] : d.TrimEnd('.');
            r.Desc = p > 0 ? d[(p + 2)..] : "";
            if (valeurs != null) AnalyserValeurs(r, valeurs);
            res.Add(r);
            commentaires.Clear();
        }
        return res;
    }

    static void AnalyserValeurs(ReglageIni r, string s)
    {
        string reste = "";
        int k = s.IndexOf(". Takes effect", StringComparison.Ordinal);
        if (k < 0) k = s.IndexOf(". ", StringComparison.Ordinal);
        if (k >= 0) { reste = s[(k + 2)..]; s = s[..k]; }
        else s = s.TrimEnd('.');

        var m = RxVariable.Match(reste);
        if (m.Success) r.Variable = m.Groups[1].Value;
        r.AuDemarrage = reste.Contains("next start", StringComparison.Ordinal);

        var options = new List<OptionValeur>();
        foreach (var brut in s.Split(", "))
        {
            var v = brut.Trim();
            if (v.Length == 0) continue;
            var plage = RxPlage.Match(v);
            if (plage.Success)
            {
                r.Min = int.Parse(plage.Groups[1].Value);
                r.Max = int.Parse(plage.Groups[2].Value);
                continue;
            }
            if (v.StartsWith("a ", StringComparison.Ordinal) || v.Contains("path", StringComparison.Ordinal)) { r.Libre = true; continue; }
            var note = RxNote.Match(v);
            options.Add(note.Success
                ? new OptionValeur { V = note.Groups[1].Value, L = v, Note = note.Groups[2].Value }
                : new OptionValeur { V = v, L = v });
        }
        r.Options = options;
    }

    // Remplace seulement la valeur des clés demandées : commentaires et ordre restent intacts.
    public static void Ecrire(string chemin, IEnumerable<KeyValuePair<string, string>> changements)
    {
        var (texte, bom) = FichierTexte.Lire(chemin);
        foreach (var (cle, val) in changements)
        {
            var rx = new Regex("(?m)^" + Regex.Escape(cle) + @"[ \t]*=[ \t]*[^\r\n]*");
            int n = rx.Matches(texte).Count;
            if (n != 1) throw new InvalidDataException($"{Path.GetFileName(chemin)} : « {cle} » trouvée {n} fois, rien n'a été écrit.");
            var ligne = cle + " = " + val;
            texte = rx.Replace(texte, _ => ligne, 1);
        }
        FichierTexte.Ecrire(chemin, texte, bom);
    }
}

// Fichiers « cle = valeur » simples (launcher.ini, options.ini, larp-settings.ini).
static class KvIni
{
    public static Dictionary<string, string> Lire(string chemin)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrEmpty(chemin) || !File.Exists(chemin)) return d;
        var (texte, _) = FichierTexte.Lire(chemin);
        foreach (var brute in texte.Split('\n'))
        {
            var l = brute.TrimEnd('\r').Trim();
            if (l.Length == 0 || l[0] == ';' || l[0] == '#' || l[0] == '[') continue;
            int eq = l.IndexOf('=');
            if (eq <= 0) continue;
            var k = l[..eq].Trim();
            var v = l[(eq + 1)..];
            int c = v.IndexOfAny(new[] { ';', '#' });
            if (c >= 0) v = v[..c];
            if (!d.ContainsKey(k)) d[k] = v.Trim();
        }
        return d;
    }

    // Valeur vide = la ligne est retirée (valeur par défaut du runner).
    public static void Ecrire(string chemin, IEnumerable<KeyValuePair<string, string>> changements)
    {
        string texte = "";
        bool bom = false;
        if (File.Exists(chemin)) (texte, bom) = FichierTexte.Lire(chemin);
        string fin = texte.Contains("\r\n") ? "\r\n" : texte.Contains('\n') ? "\n" : "\r\n";
        var lignes = texte.Length == 0 ? new List<string>() : texte.Replace("\r\n", "\n").Split('\n').ToList();
        if (lignes.Count > 0 && lignes[^1].Length == 0) lignes.RemoveAt(lignes.Count - 1);
        bool sansEspaces = lignes.Any(l => Regex.IsMatch(l, @"^\s*[A-Za-z0-9_]+=")) && !lignes.Any(l => Regex.IsMatch(l, @"^\s*[A-Za-z0-9_]+ = "));

        foreach (var (cle, val) in changements)
        {
            var rx = new Regex(@"^\s*" + Regex.Escape(cle) + @"\s*=", RegexOptions.IgnoreCase);
            if (string.IsNullOrEmpty(val)) { lignes.RemoveAll(rx.IsMatch); continue; }
            int i = lignes.FindIndex(rx.IsMatch);
            if (i >= 0)
            {
                var debut = Regex.Match(lignes[i], @"^\s*" + Regex.Escape(cle) + @"\s*=\s*", RegexOptions.IgnoreCase).Value;
                lignes[i] = debut + val;
            }
            else lignes.Add(sansEspaces ? $"{cle}={val}" : $"{cle} = {val}");
        }
        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
        FichierTexte.Ecrire(chemin, string.Join(fin, lignes) + fin, bom);
    }
}
