using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// D'où vient un runner installé par le launcher (sert aux mises à jour).
sealed class Origine { public string Type, Lien, Depot, Version, Fichier; }

// Un fichier téléchargeable proposé à partir d'un lien.
sealed class Telechargeable
{
    public string Nom, Url, Version, Depot, Type;
    public string Corps;      // notes de la release GitHub (texte brut tel que publié)
    public string SommesUrl;  // fichier de sommes publié avec la release (SHA256SUMS.txt), si présent
    public string Digest;     // somme de contrôle annoncée par GitHub pour ce fichier : « sha256:… »
    public long? Taille;
    public Dictionary<string, string> Entetes = new();
}

// Installe un runner depuis un lien (GitHub, GoFile, lien direct) ou un fichier du PC :
// téléchargement, décompression (.zip, .7z, .rar), détection, fiche du runner, sauvegardes copiées.
static class Installation
{
    static readonly HttpClient http = Creer();

    static HttpClient Creer()
    {
        var h = new HttpClientHandler { AllowAutoRedirect = true, UseCookies = false };
        var c = new HttpClient(h) { Timeout = Timeout.InfiniteTimeSpan };
        c.DefaultRequestHeaders.UserAgent.ParseAdd($"{Regex.Replace(Marque.Nom, @"[^A-Za-z0-9]", "")}/{Hote.Version}");
        return c;
    }

    public static string Dossier => Directory.CreateDirectory(Path.Combine(Dossiers.App, "installations")).FullName;

    // ---------------------------------------------------------------- lecture du lien
    public static async Task<List<Telechargeable>> Resoudre(string lien, CancellationToken ct)
    {
        lien = (lien ?? "").Trim();
        if (lien.Length == 0) throw new InvalidDataException("Colle un lien.");
        if (!lien.StartsWith("http", StringComparison.OrdinalIgnoreCase)) lien = "https://" + lien;
        if (!Uri.TryCreate(lien, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http"))
            throw new InvalidDataException("Ce lien n'est pas valide.");

        var hote = u.Host.ToLowerInvariant();
        var morceaux = u.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (hote is "github.com" or "www.github.com" && morceaux.Length >= 2)
        {
            var depot = $"{morceaux[0]}/{morceaux[1].Replace(".git", "")}";
            // Lien direct vers un fichier d'une release.
            if (morceaux.Length >= 6 && morceaux[2] == "releases" && morceaux[3] == "download")
                return new() { new Telechargeable { Nom = Uri.UnescapeDataString(morceaux[^1]), Url = lien, Version = morceaux[4], Depot = depot, Type = "github" } };
            string tag = morceaux.Length >= 5 && morceaux[2] == "releases" && morceaux[3] == "tag" ? Uri.UnescapeDataString(morceaux[4]) : null;
            return await Github(depot, tag, ct);
        }
        if (hote.EndsWith("gofile.io") && morceaux.Length >= 2 && morceaux[0] == "d")
            return await GoFile(morceaux[1], ct);
        return new() { await Direct(lien, ct) };
    }

    static async Task<JsonNode> LireJson(HttpRequestMessage req, CancellationToken ct)
    {
        using var r = await http.SendAsync(req, ct);
        var texte = await r.Content.ReadAsStringAsync(ct);
        if (!r.IsSuccessStatusCode)
            throw new InvalidOperationException(r.StatusCode == System.Net.HttpStatusCode.NotFound ? "Introuvable (lien mort ou dépôt privé)."
                : (int)r.StatusCode is 403 or 429 && req.RequestUri?.Host == "api.github.com" ? $"Le site a répondu {(int)r.StatusCode} : GitHub limite les demandes (60 par heure sans compte), réessaie dans quelques minutes."
                : $"Le site a répondu {(int)r.StatusCode}.");
        return JsonNode.Parse(texte);
    }

    // Sans compte, l'API de GitHub limite chaque PC à 60 demandes par heure (réponse 403 ou 429). Plan B sans l'API :
    // la page « latest » redirige vers le tag, et un fichier connu se télécharge à son adresse directe (sa somme SHA-256
    // vient de SHA256SUMS.txt s'il est publié). nomsSansApi : les noms de fichiers attendus pour un tag donné.
    static async Task<List<Telechargeable>> GithubSansApi(string depot, string tag, Func<string, IEnumerable<string>> nomsSansApi, CancellationToken ct)
    {
        if (tag == null)
        {
            using var h = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { Timeout = TimeSpan.FromSeconds(30) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd($"{Regex.Replace(Marque.Nom, @"[^A-Za-z0-9]", "")}/{Hote.Version}");
            using var r = await h.GetAsync($"https://github.com/{depot}/releases/latest", ct);
            var m = Regex.Match(r.Headers.Location?.ToString() ?? "", @"/releases/tag/([^/?#]+)");
            if (!m.Success) throw new InvalidOperationException("GitHub limite les demandes pour le moment : réessaie dans quelques minutes.");
            tag = Uri.UnescapeDataString(m.Groups[1].Value);
        }
        var l = nomsSansApi(tag).Where(n => !string.IsNullOrWhiteSpace(n)).Distinct(StringComparer.OrdinalIgnoreCase).Select(n => new Telechargeable
        {
            Nom = n, Url = $"https://github.com/{depot}/releases/download/{Uri.EscapeDataString(tag)}/{Uri.EscapeDataString(n)}",
            Version = tag, Depot = depot, Type = "github", SommesUrl = $"https://github.com/{depot}/releases/download/{Uri.EscapeDataString(tag)}/SHA256SUMS.txt",
        }).ToList();
        if (l.Count == 0) throw new InvalidOperationException("GitHub limite les demandes pour le moment : réessaie dans quelques minutes.");
        return l;
    }

    // Nom du fichier d'une autre version : la version écrite dans l'ancien nom est remplacée par celle du nouveau tag
    // (« t2s-daddy-v1.6-windows-FULL.zip » → « t2s-daddy-v1.6.1-windows-FULL.zip » ; « vodka-win64.zip » reste tel quel).
    public static string NomPourTag(string ancienNom, string ancienneVersion, string tag)
    {
        if (string.IsNullOrEmpty(ancienNom)) return null;
        if (!string.IsNullOrEmpty(ancienneVersion) && ancienNom.Contains(ancienneVersion, StringComparison.OrdinalIgnoreCase))
            return Regex.Replace(ancienNom, Regex.Escape(ancienneVersion), tag.Replace("$", "$$"), RegexOptions.IgnoreCase);
        var sansV = ancienneVersion?.TrimStart('v', 'V');
        if (!string.IsNullOrEmpty(sansV) && ancienNom.Contains(sansV, StringComparison.OrdinalIgnoreCase))
            return Regex.Replace(ancienNom, Regex.Escape(sansV), tag.TrimStart('v', 'V').Replace("$", "$$"), RegexOptions.IgnoreCase);
        return ancienNom;
    }

    public static async Task<List<Telechargeable>> Github(string depot, string tag, CancellationToken ct, Func<string, IEnumerable<string>> nomsSansApi = null)
    {
        var url = tag == null ? $"https://api.github.com/repos/{depot}/releases/latest" : $"https://api.github.com/repos/{depot}/releases/tags/{Uri.EscapeDataString(tag)}";
        var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        JsonNode j;
        try { j = await LireJson(req, ct); }
        catch (InvalidOperationException ex) when (nomsSansApi != null && Regex.IsMatch(ex.Message, @"\b(403|429)\b"))
        {
            Journal.Ecrire($"GitHub limite l'API ({depot}) : téléchargement direct sans l'API.");
            return await GithubSansApi(depot, tag, nomsSansApi, ct);
        }
        catch (InvalidOperationException) when (tag == null)
        {
            // Pas de release « latest » (seulement des pré-versions) : la plus récente de la liste.
            var r2 = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{depot}/releases?per_page=5");
            r2.Headers.Accept.ParseAdd("application/vnd.github+json");
            j = (await LireJson(r2, ct)).AsArray().FirstOrDefault() ?? throw new InvalidOperationException("Ce dépôt n'a publié aucune version.");
        }
        var version = Json.S(j, "tag_name");
        var corps = Json.S(j, "body");
        var l = new List<Telechargeable>();
        string sommes = null;
        foreach (var a in j["assets"]?.AsArray() ?? new JsonArray())
            if (Regex.IsMatch(Json.S(a, "name") ?? "", @"^(sha256sums?(\.txt)?|checksums?\.txt|.*\.sha256)$", RegexOptions.IgnoreCase)) { sommes = Json.S(a, "browser_download_url"); break; }
        foreach (var a in j["assets"]?.AsArray() ?? new JsonArray())
        {
            var nom = Json.S(a, "name") ?? "";
            if (!Regex.IsMatch(nom, @"\.(zip|7z|rar|exe)$", RegexOptions.IgnoreCase)) continue;
            l.Add(new Telechargeable { Nom = nom, Url = Json.S(a, "browser_download_url"), Taille = a?["size"]?.GetValue<long>(), Version = version, Depot = depot, Type = "github", Corps = corps, Digest = Json.S(a, "digest"), SommesUrl = sommes });
        }
        if (l.Count == 0) throw new InvalidOperationException($"La version {version} de {depot} ne contient aucun fichier .zip, .7z ou .exe.");
        return Trier(l);
    }

    // Le fichier qui correspond le mieux à ce PC en premier (Windows, carte NVIDIA ou AMD).
    static List<Telechargeable> Trier(List<Telechargeable> l)
    {
        var carte = (Nvml.Carte().nom != null ? "nvidia" : "amd");
        int Score(Telechargeable t)
        {
            var n = t.Nom.ToLowerInvariant();
            int s = 0;
            if (Regex.IsMatch(n, @"win|windows|x64|x86_64")) s += 2;
            if (Regex.IsMatch(n, @"linux|mac|darwin|arm64|source|src|symbols|pdb|debug")) s -= 5;
            if (n.Contains(carte)) s += 4;
            else if (n.Contains(carte == "nvidia" ? "amd" : "nvidia")) s -= 4;
            if (n.EndsWith(".zip") || n.EndsWith(".7z")) s += 1;
            // LARP publie une archive complète (FULL) et une mise à jour partielle (UPDATE) : la complète d'abord.
            if (Regex.IsMatch(n, @"full|complet")) s += 3;
            if (Regex.IsMatch(n, @"update|patch|delta")) s -= 3;
            return s;
        }
        return l.OrderByDescending(Score).ToList();
    }

    // GoFile : compte invité, puis liste des fichiers du partage.
    static async Task<List<Telechargeable>> GoFile(string code, CancellationToken ct)
    {
        var compte = await LireJson(new HttpRequestMessage(HttpMethod.Post, "https://api.gofile.io/accounts"), ct);
        var jeton = Json.S(compte?["data"], "token") ?? throw new InvalidOperationException("GoFile n'a pas répondu.");
        string wt = "4fd6sg89d7s6";
        try
        {
            var js = await http.GetStringAsync("https://gofile.io/dist/js/global.js", ct);
            var m = Regex.Match(js, @"wt\s*[:=]\s*""([^""]+)""");
            if (m.Success) wt = m.Groups[1].Value;
        }
        catch { }
        var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.gofile.io/contents/{Uri.EscapeDataString(code)}?wt={wt}");
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", jeton);
        var j = await LireJson(req, ct);
        if (Json.S(j, "status") != "ok") throw new InvalidOperationException("Ce partage GoFile est introuvable ou protégé par un mot de passe.");
        var l = new List<Telechargeable>();
        foreach (var (_, f) in j["data"]?["children"]?.AsObject() ?? new JsonObject())
        {
            if (Json.S(f, "type") != "file") continue;
            var t = new Telechargeable { Nom = Json.S(f, "name"), Url = Json.S(f, "link"), Taille = f?["size"]?.GetValue<long>(), Type = "gofile" };
            t.Entetes["Cookie"] = "accountToken=" + jeton;
            l.Add(t);
        }
        if (l.Count == 0) throw new InvalidOperationException("Ce partage GoFile ne contient aucun fichier.");
        return Trier(l);
    }

    static async Task<Telechargeable> Direct(string lien, CancellationToken ct)
    {
        var t = new Telechargeable { Url = lien, Type = "lien", Nom = Path.GetFileName(Uri.UnescapeDataString(new Uri(lien).AbsolutePath)) };
        try
        {
            using var r = await http.SendAsync(new HttpRequestMessage(HttpMethod.Head, lien), ct);
            t.Taille = r.Content.Headers.ContentLength;
            var nom = r.Content.Headers.ContentDisposition?.FileNameStar ?? r.Content.Headers.ContentDisposition?.FileName;
            if (!string.IsNullOrWhiteSpace(nom)) t.Nom = nom.Trim('"');
            if ((r.Content.Headers.ContentType?.MediaType ?? "").StartsWith("text/html"))
                throw new InvalidOperationException("Ce lien mène à une page web, pas à un fichier. Colle le lien de téléchargement direct.");
        }
        catch (HttpRequestException) { }
        if (string.IsNullOrWhiteSpace(t.Nom)) t.Nom = "runner.zip";
        return t;
    }

    // Sans « digest » GitHub, cherche la somme du fichier dans le SHA256SUMS.txt de la release (lignes « somme  nom »).
    public static async Task ChercherSomme(Telechargeable t, CancellationToken ct)
    {
        if (t.Digest != null || string.IsNullOrEmpty(t.SommesUrl)) return;
        try
        {
            var texte = await http.GetStringAsync(t.SommesUrl, ct);
            foreach (var ligne in texte.Split('\n'))
            {
                var m = Regex.Match(ligne.Trim(), @"^([0-9a-fA-F]{64})\s+\*?(.+)$");
                if (m.Success && string.Equals(Path.GetFileName(m.Groups[2].Value.Trim()), t.Nom, StringComparison.OrdinalIgnoreCase)) { t.Digest = "sha256:" + m.Groups[1].Value; return; }
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex) { Journal.Ecrire(ex, "lecture de SHA256SUMS"); }
    }

    // ---------------------------------------------------------------- téléchargement
    public static async Task<string> Telecharger(Telechargeable t, string dossier, Action<long, long?> progression, CancellationToken ct)
    {
        Directory.CreateDirectory(dossier);
        var nom = Dossiers.Nom(t.Nom);
        var cible = Path.Combine(dossier, nom);
        var req = new HttpRequestMessage(HttpMethod.Get, t.Url);
        foreach (var (k, v) in t.Entetes) req.Headers.TryAddWithoutValidation(k, v);
        using var r = await http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!r.IsSuccessStatusCode) throw new InvalidOperationException($"Téléchargement refusé ({(int)r.StatusCode}).");
        if ((r.Content.Headers.ContentType?.MediaType ?? "").StartsWith("text/html"))
            throw new InvalidOperationException("Le site a renvoyé une page web au lieu du fichier (lien expiré ou protégé).");
        long? total = r.Content.Headers.ContentLength ?? t.Taille;
        using var somme = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        await using (var src = await r.Content.ReadAsStreamAsync(ct))
        await using (var dst = File.Create(cible))
        {
            var buf = new byte[1 << 20];
            long lu = 0;
            var dernier = DateTime.MinValue;
            int n;
            while ((n = await src.ReadAsync(buf, ct)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct);
                somme.AppendData(buf, 0, n);
                lu += n;
                if ((DateTime.Now - dernier).TotalMilliseconds > 250) { dernier = DateTime.Now; progression?.Invoke(lu, total); }
            }
            progression?.Invoke(lu, total);
        }
        // GitHub annonce la somme SHA-256 de chaque fichier d'une release (« digest ») : elle est vérifiée quand elle existe.
        var attendu = t.Digest != null && t.Digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) ? t.Digest[7..].Trim() : null;
        if (attendu != null)
        {
            var obtenu = Convert.ToHexString(somme.GetHashAndReset());
            if (!string.Equals(obtenu, attendu, StringComparison.OrdinalIgnoreCase))
            {
                try { File.Delete(cible); } catch { }
                throw new InvalidDataException("Le fichier téléchargé est corrompu ou modifié (somme SHA-256 différente de celle de GitHub). Rien n'a été installé.");
            }
        }
        return cible;
    }

    // ---------------------------------------------------------------- décompression
    public static void Decompresser(string archive, string cible)
    {
        Directory.CreateDirectory(cible);
        var ext = Path.GetExtension(archive).ToLowerInvariant();
        if (ext == ".zip")
        {
            ZipFile.ExtractToDirectory(archive, cible, true);
            return;
        }
        if (ext is ".7z" or ".rar" or ".tar" or ".gz")
        {
            // tar de Windows (libarchive) lit le 7z et le rar.
            var tar = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "tar.exe");
            var psi = new ProcessStartInfo(tar) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true };
            psi.ArgumentList.Add("-xf"); psi.ArgumentList.Add(archive); psi.ArgumentList.Add("-C"); psi.ArgumentList.Add(cible);
            using var p = Process.Start(psi);
            var err = p.StandardError.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode != 0) throw new InvalidOperationException("Décompression impossible : " + err.Trim());
            return;
        }
        if (ext == ".exe")
        {
            File.Copy(archive, Path.Combine(cible, Path.GetFileName(archive)), true);
            return;
        }
        throw new InvalidDataException($"Format non pris en charge : {ext} (zip, 7z, rar ou exe).");
    }

    // ---------------------------------------------------------------- archives dans l'archive, code source
    // Vrai si le dossier contient un programme (.exe hors installateurs).
    public static bool ContientProgramme(string dossier) =>
        Directory.Exists(dossier) && Directory.EnumerateFiles(dossier, "*.exe", SearchOption.AllDirectories)
            .Any(f => !Regex.IsMatch(Path.GetFileName(f), @"unins|setup|vc_?redist|crash|update", RegexOptions.IgnoreCase));

    // Une archive dans l'archive (ex. un zip qui contient vodka-win64.zip) : décompressée sur place, deux niveaux au plus.
    public static void DeballerArchivesInternes(string dossier)
    {
        for (int niveau = 0; niveau < 2 && !ContientProgramme(dossier); niveau++)
        {
            var archives = Directory.GetFiles(dossier, "*.*", SearchOption.AllDirectories)
                .Where(f => Regex.IsMatch(f, @"\.(zip|7z|rar)$", RegexOptions.IgnoreCase)).ToList();
            if (archives.Count == 0) return;
            foreach (var a in archives)
            {
                try { Decompresser(a, Path.Combine(Path.GetDirectoryName(a), Path.GetFileNameWithoutExtension(a))); }
                catch (Exception ex) { Journal.Ecrire(ex, "archive interne " + a); }
            }
        }
    }

    // Le code source d'un dépôt GitHub (sans programme) : « propriétaire/dépôt » lu dans .git/config, puis dans le README,
    // pour aller chercher le programme publié dans ses releases. Null si rien n'est reconnu.
    public static string DepotDuSource(string dossier)
    {
        if (!Directory.Exists(dossier) || ContientProgramme(dossier)) return null;
        var rx = new Regex(@"github\.com[/:]([A-Za-z0-9_.-]+)/([A-Za-z0-9_.-]+?)(?:\.git)?(?:[/\s)#?""']|$)", RegexOptions.IgnoreCase);
        // Nom du dossier de l'archive GitHub « vodka-main » → « vodka » : le dépôt de ce nom passe avant les autres liens.
        var racine = dossier;
        while (Directory.GetFiles(racine).Length == 0 && Directory.GetDirectories(racine).Length == 1) racine = Directory.GetDirectories(racine)[0];
        var nomDossier = Regex.Replace(Path.GetFileName(racine), @"-(main|master|[0-9a-f]{7,40})$", "", RegexOptions.IgnoreCase);
        // .git/config d'abord ; sinon un lien vers un dépôt du même nom que le dossier, dans les fichiers texte du source.
        // Pas de nom correspondant : null (mieux vaut un message clair qu'un mauvais dépôt).
        foreach (var f in Directory.GetFiles(dossier, "config", SearchOption.AllDirectories).Where(f => Path.GetFileName(Path.GetDirectoryName(f)) == ".git"))
        {
            string texte; try { texte = File.ReadAllText(f); } catch { continue; }
            var m = rx.Match(texte);
            if (m.Success) return $"{m.Groups[1].Value}/{m.Groups[2].Value}";
        }
        var fichiers = Directory.EnumerateFiles(dossier, "*.*", SearchOption.AllDirectories)
            .Where(f => Regex.IsMatch(f, @"\.(md|toml|json|rs|ts|js|txt|yml|yaml)$", RegexOptions.IgnoreCase) && !Regex.IsMatch(f, @"\\(node_modules|target|\.git)\\", RegexOptions.IgnoreCase))
            .OrderBy(f => f.Count(c => c == '\\')).Take(3000);
        foreach (var f in fichiers)
        {
            string texte; try { if (new FileInfo(f).Length > 2_000_000) continue; texte = File.ReadAllText(f); } catch { continue; }
            foreach (Match m in rx.Matches(texte))
                if (m.Groups[2].Value.Equals(nomDossier, StringComparison.OrdinalIgnoreCase)) return $"{m.Groups[1].Value}/{m.Groups[2].Value}";
        }
        return null;
    }

    // ---------------------------------------------------------------- détection
    // Trouve ce qui a été installé : une installation LARP (bin\T2sDaddy.exe ou bin\larp.exe) ou un programme.
    public static (Manifeste m, string texte) Reconnaitre(string dossier, string nomPropose, Origine o)
    {
        // Un seul dossier à la racine de l'archive : on descend dedans.
        var racine = dossier;
        while (Directory.GetFiles(racine).Length == 0 && Directory.GetDirectories(racine).Length == 1) racine = Directory.GetDirectories(racine)[0];

        var larp = Directory.GetFiles(racine, "*.exe", SearchOption.AllDirectories)
            .Where(f => (Path.GetFileName(f).Equals(Programme.Nouveau, StringComparison.OrdinalIgnoreCase) || Path.GetFileName(f).Equals(Programme.Ancien, StringComparison.OrdinalIgnoreCase))
                && Path.GetFileName(Path.GetDirectoryName(f)).Equals("bin", StringComparison.OrdinalIgnoreCase))
            .OrderBy(f => f.Length).FirstOrDefault();
        if (larp != null)
        {
            var inst = Path.GetDirectoryName(Path.GetDirectoryName(larp));
            var m = new Manifeste { Type = "larp", Nom = nomPropose, Dossier = inst, Installation = inst, Origine = o, Github = o?.Depot };
            return (m, "Installation LARP : lancement, réglages, presets et tests reconnus.");
        }
        var exe = Directory.GetFiles(racine, "*.exe", SearchOption.AllDirectories)
            .Where(f => !Regex.IsMatch(Path.GetFileName(f), @"unins|setup|vc_?redist|crash|update", RegexOptions.IgnoreCase))
            .OrderBy(f => f.Count(c => c == '\\')).ThenBy(f => Regex.IsMatch(Path.GetFileName(f), "launcher|gui", RegexOptions.IgnoreCase) ? 1 : 0).ThenByDescending(f => new FileInfo(f).Length).FirstOrDefault()
            ?? throw new InvalidOperationException("Aucun programme trouvé dans ce fichier. Si c'est le code source d'un runner, importe plutôt le fichier publié sur sa page Releases (ou colle le lien GitHub du dépôt).");
        var (prop, texte) = Detection.Analyser(exe);
        prop.Nom = string.IsNullOrWhiteSpace(nomPropose) ? prop.Nom : nomPropose;
        prop.Origine = o;
        prop.Github ??= o?.Depot;
        return (prop, texte);
    }

    // Copie les sauvegardes et les réglages du jeu d'un autre runner (jamais un lien : une vraie copie).
    public static void CopierSauvegardes(Manifeste depuis, Manifeste vers)
    {
        var src = depuis.MoteurTest()?.donnees;
        var dst = vers.MoteurTest()?.donnees ?? (vers.EstLarp ? Path.Combine(vers.X(vers.Installation), "data") : null);
        if (src == null || dst == null || !Directory.Exists(src)) return;
        if (Directory.Exists(dst) && Directory.EnumerateFileSystemEntries(dst).Any()) return;   // rien n'est écrasé
        foreach (var d in Directory.GetDirectories(src, "*", SearchOption.AllDirectories))
            Directory.CreateDirectory(Path.Combine(dst, Path.GetRelativePath(src, d)));
        foreach (var f in Directory.GetFiles(src, "*", SearchOption.AllDirectories))
        {
            if (f.EndsWith("crashes.log", StringComparison.OrdinalIgnoreCase)) continue;
            File.Copy(f, Path.Combine(dst, Path.GetRelativePath(src, f)), false);
        }
    }
}
