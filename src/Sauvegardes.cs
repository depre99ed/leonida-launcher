using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Leonida;

// Sauvegardes du jeu : format lu comme le fait LARP (xgamesave.rs), coffre du launcher, restauration.
// Contrat avec le runner : outils-dev\contrat-sauvegardes.md.

// Une version complète d'un conteneur du jeu : <Nom>~<hash>\v<N>.
sealed class VersionJeu
{
    public string Conteneur;                 // dossier <Nom>~<hash>
    public string Dossier;                   // dossier de la version (…\v<N>)
    public long Numero, Max;                 // Max : plus haut numéro pris (même illisible)
    public string Nom, Affiche;              // nom exact du conteneur (SARC0015…), nom affiché
    public List<string> Blobs = new();
    public string Titre;                     // titre écrit par le jeu (en-tête)
    public DateTime? Heure;                  // heure de sauvegarde dans le jeu (UTC)
    public long Taille;
}

static class FormatSauv
{
    public const string Jeu = "7952987A";
    static readonly Regex RxConteneur = new(@"^(?<nom>.+)~(?<h>[0-9a-fA-F]{16})$", RegexOptions.Compiled);
    static readonly Regex RxVersion = new(@"^v([1-9][0-9]*)$", RegexOptions.Compiled);
    public const string BlobEntete = "Save Game Header";

    public static bool EstConteneur(string nomDossier) => RxConteneur.IsMatch(nomDossier ?? "");

    // FNV-1a 64 bits du nom exact (UTF-8), 16 chiffres hexadécimaux en minuscules.
    public static string Fnv(string nom)
    {
        ulong h = 0xcbf29ce484222325UL;
        foreach (var b in Encoding.UTF8.GetBytes(nom)) { h ^= b; h *= 0x100000001b3UL; }
        return h.ToString("x16", CultureInfo.InvariantCulture);
    }

    // Chaînes préfixées par un u32 petit-boutiste : nom, nom affiché, noms des blobs.
    public static List<string> LireManifeste(byte[] b)
    {
        var l = new List<string>();
        int i = 0;
        var utf8 = new UTF8Encoding(false, true);
        while (i < b.Length)
        {
            if (i + 4 > b.Length) return null;
            uint n = BitConverter.ToUInt32(b, i);
            i += 4;
            if (n > (uint)(b.Length - i)) return null;
            try { l.Add(utf8.GetString(b, i, (int)n)); } catch { return null; }
            i += (int)n;
        }
        return l.Count >= 2 ? l : null;
    }

    static long? NumeroVersion(string nom)
    {
        var m = RxVersion.Match(nom);
        return m.Success && long.TryParse(m.Groups[1].Value, NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : null;
    }

    // Plus haut numéro occupé (v<N> et v<N>.new) : la prochaine version s'écrit à Max + 1.
    public static long MaxVersion(string conteneur)
    {
        long max = 0;
        try
        {
            foreach (var d in Directory.EnumerateDirectories(conteneur))
            {
                var n = Path.GetFileName(d);
                if (n.EndsWith(".new", StringComparison.OrdinalIgnoreCase)) n = n[..^4];
                if (NumeroVersion(n) is long v) max = Math.Max(max, v);
            }
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return max;
    }

    // La version courante, comme current() de LARP : la plus haute version validée dont le manifeste se lit,
    // dont le nom donne le hash du dossier et dont tous les blobs existent. Rien n'est jamais supprimé ici.
    public static VersionJeu LireVersion(string conteneur)
    {
        if (!Directory.Exists(conteneur)) return null;
        var numeros = new List<long>();
        long max = 0;
        try
        {
            foreach (var d in Directory.EnumerateDirectories(conteneur))
            {
                var n = Path.GetFileName(d);
                if (n.EndsWith(".new", StringComparison.OrdinalIgnoreCase))
                {
                    if (NumeroVersion(n[..^4]) is long x) max = Math.Max(max, x);
                    continue;
                }
                if (NumeroVersion(n) is long v) { numeros.Add(v); max = Math.Max(max, v); }
            }
        }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }
        numeros.Sort((a, b) => b.CompareTo(a));
        var hash = RxConteneur.Match(Path.GetFileName(conteneur));
        foreach (var n in numeros)
        {
            var dir = Path.Combine(conteneur, "v" + n.ToString(CultureInfo.InvariantCulture));
            var chemin = Path.Combine(dir, "manifest");
            List<string> noms;
            try { noms = LireManifeste(File.ReadAllBytes(chemin)); } catch { continue; }
            if (noms == null) continue;
            if (!hash.Success || !string.Equals(Fnv(noms[0]), hash.Groups["h"].Value, StringComparison.OrdinalIgnoreCase)) continue;
            var blobs = noms.Skip(2).ToList();
            long taille = 0;
            bool complet = true;
            for (int i = 0; i < blobs.Count; i++)
            {
                var fi = new FileInfo(Path.Combine(dir, i.ToString(CultureInfo.InvariantCulture)));
                if (!fi.Exists) { complet = false; break; }
                taille += fi.Length;
            }
            if (!complet) continue;
            try { taille += new FileInfo(chemin).Length; } catch { continue; }
            var v = new VersionJeu { Conteneur = conteneur, Dossier = dir, Numero = n, Max = max, Nom = noms[0], Affiche = noms[1], Blobs = blobs, Taille = taille };
            LireEntete(v);
            return v;
        }
        return null;
    }

    // En-tête « Save Game Header » (296 octets) : heure unix u64 à 0x10, titre UTF-16LE de 0x24 à 0x124.
    static void LireEntete(VersionJeu v)
    {
        try
        {
            int i = v.Blobs.IndexOf(BlobEntete);
            if (i < 0) return;
            var b = File.ReadAllBytes(Path.Combine(v.Dossier, i.ToString(CultureInfo.InvariantCulture)));
            if (b.Length < 0x124) return;
            ulong t = BitConverter.ToUInt64(b, 0x10);
            if (t > 1577836800UL && t < 4102444800UL) v.Heure = DateTimeOffset.FromUnixTimeSeconds((long)t).UtcDateTime;
            var s = Encoding.Unicode.GetString(b, 0x24, 0x100);
            int z = s.IndexOf('\0');
            s = (z >= 0 ? s[..z] : s).Trim();
            if (s.Length > 0) v.Titre = s;
        }
        catch { }
    }

    // Conteneurs d'un dossier de données : <données>\7952987A\saves\<utilisateur>\<config>\<Nom>~<hash>.
    public static List<string> Conteneurs(string donnees)
    {
        var res = new List<string>();
        var saves = Path.Combine(donnees ?? "", Jeu, "saves");
        if (!Directory.Exists(saves)) return res;
        try
        {
            foreach (var u in Directory.EnumerateDirectories(saves))
                foreach (var c in Directory.EnumerateDirectories(u))
                    foreach (var x in Directory.EnumerateDirectories(c))
                        if (EstConteneur(Path.GetFileName(x))) res.Add(x);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return res;
    }

    public static bool ADesConteneurs(string donnees)
    {
        if (!Directory.Exists(Path.Combine(donnees ?? "", Jeu, "saves"))) return false;
        return Conteneurs(donnees).Count > 0;
    }

    // auto (SARC0015) · manuel (SARC0000 à 0014) · profil (Player) · reglages (Settings…) · autre
    public static string Genre(string nom)
    {
        if (nom == "SARC0015") return "auto";
        if (Regex.IsMatch(nom ?? "", @"^SARC\d{4}$")) return "manuel";
        if (nom == "Player") return "profil";
        if ((nom ?? "").StartsWith("Settings", StringComparison.Ordinal)) return "reglages";
        return "autre";
    }

    public static int OrdreGenre(string genre) => genre switch { "auto" => 0, "manuel" => 1, "profil" => 2, "reglages" => 3, _ => 4 };

    // Empreinte SHA-256 de la version (manifeste puis blobs, chacun précédé de sa longueur).
    public static string Empreinte(string dossierVersion)
    {
        var manifeste = Path.Combine(dossierVersion, "manifest");
        var noms = LireManifeste(File.ReadAllBytes(manifeste)) ?? throw new InvalidDataException("Manifeste illisible : " + manifeste);
        using var sha = SHA256.Create();
        void Ajouter(string f)
        {
            var b = File.ReadAllBytes(f);
            sha.TransformBlock(BitConverter.GetBytes((long)b.Length), 0, 8, null, 0);
            sha.TransformBlock(b, 0, b.Length, null, 0);
        }
        Ajouter(manifeste);
        for (int i = 0; i < noms.Count - 2; i++) Ajouter(Path.Combine(dossierVersion, i.ToString(CultureInfo.InvariantCulture)));
        sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
        return Convert.ToHexString(sha.Hash).ToLowerInvariant();
    }

    static void CopierFichier(string de, string vers)
    {
        using var entree = new FileStream(de, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var sortie = new FileStream(vers, FileMode.Create, FileAccess.Write, FileShare.None);
        entree.CopyTo(sortie);
        sortie.Flush(true);
    }

    // Copie octet pour octet : les blobs d'abord, le manifeste en dernier (une version sans manifeste n'existe pas).
    public static void CopierVersion(string de, string vers)
    {
        var noms = LireManifeste(File.ReadAllBytes(Path.Combine(de, "manifest"))) ?? throw new InvalidDataException("Manifeste illisible.");
        Directory.CreateDirectory(vers);
        for (int i = 0; i < noms.Count - 2; i++)
        {
            var n = i.ToString(CultureInfo.InvariantCulture);
            CopierFichier(Path.Combine(de, n), Path.Combine(vers, n));
        }
        CopierFichier(Path.Combine(de, "manifest"), Path.Combine(vers, "manifest"));
    }

    // Tailles et dates de tous les fichiers : sert à voir qu'une version a fini d'être écrite.
    public static string Signature(string dossierVersion)
    {
        var sb = new StringBuilder();
        foreach (var f in Directory.GetFiles(dossierVersion).OrderBy(x => x, StringComparer.Ordinal))
        {
            var fi = new FileInfo(f);
            sb.Append(fi.Name).Append(':').Append(fi.Length).Append(':').Append(fi.LastWriteTimeUtc.Ticks).Append(';');
        }
        return sb.ToString();
    }

    public static DateTime DerniereEcriture(string dossierVersion) =>
        Directory.GetFiles(dossierVersion).Select(f => File.GetLastWriteTimeUtc(f)).DefaultIfEmpty(DateTime.MinValue).Max();

    // Écrit v<max+1> dans le conteneur (via .new puis renommage), relit et vérifie. Retourne le numéro écrit.
    public static long EcrireNouvelleVersion(string conteneur, string source, string empreinteAttendue)
    {
        Directory.CreateDirectory(conteneur);
        long nouveau = MaxVersion(conteneur) + 1;
        var n = nouveau.ToString(CultureInfo.InvariantCulture);
        var provisoire = Path.Combine(conteneur, "v" + n + ".new");
        var final = Path.Combine(conteneur, "v" + n);
        try
        {
            if (Directory.Exists(provisoire)) Directory.Delete(provisoire, true);
            CopierVersion(source, provisoire);
            Directory.Move(provisoire, final);
            var lu = LireVersion(conteneur);
            if (lu == null || lu.Numero != nouveau) throw new IOException("La nouvelle version n'est pas relue comme version courante.");
            var e = Empreinte(lu.Dossier);
            if (empreinteAttendue != null && e != empreinteAttendue) throw new IOException("Les octets relus ne sont pas identiques à la copie.");
            return nouveau;
        }
        catch
        {
            try { if (Directory.Exists(provisoire)) Directory.Delete(provisoire, true); } catch { }
            try { if (Directory.Exists(final)) Directory.Delete(final, true); } catch { }
            throw;
        }
    }
}

// Ce qui est noté pour chaque version du coffre (infos.json).
sealed class InfosVersion
{
    public string Conteneur, Titre, EnregistreLe, Source, Vignette, Runner, Affiche, Relatif, Empreinte;
    public long Version, Taille;
    public bool Epingle, Provisoire;      // Provisoire : source en attente de l'événement du runner
    [JsonIgnore] public string Dossier;
    [JsonIgnore]
    public DateTime Date => DateTime.TryParse(EnregistreLe, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var d)
        ? d : DateTime.MinValue;
    [JsonIgnore] public string Id => Conteneur + "/" + Path.GetFileName(Dossier ?? "");
}

// Réglages des sauvegardes (donnees\sauvegardes.json).
sealed class ReglagesSauv
{
    public bool Assistant = true;            // combo + proposition dans le jeu (variables LARP_SAVE_*)
    public int Minutes = 15;                 // minutes sans sauvegarde avant la proposition ; 0 = jamais
    public string Touche = "F11";             // équivalent clavier du combo
    public List<string> MigreT2 = new();      // runners « T2's Daddy » dont les réglages ont déjà été repris dans leur launcher.ini

    static string Chemin => Path.Combine(Dossiers.Donnees, "sauvegardes.json");

    public static ReglagesSauv Lire()
    {
        var r = Json.Lire<ReglagesSauv>(Chemin) ?? new ReglagesSauv();
        r.Minutes = Math.Clamp(r.Minutes, 0, 240);
        r.MigreT2 ??= new();
        if (string.IsNullOrWhiteSpace(r.Touche) || !Regex.IsMatch(r.Touche, @"^[A-Za-z0-9_]{1,16}$")) r.Touche = "F11";
        return r;
    }

    public void Sauver()
    {
        try { Json.Ecrire(Chemin, this); } catch (Exception ex) { Journal.Ecrire(ex, "réglages des sauvegardes"); }
    }
}

static class Sauv
{
    public static string Racine => Path.Combine(Dossiers.Donnees, "sauvegardes");

    // Dossier de données du runner (celui qui contient 7952987A), ou null s'il n'est pas connu.
    public static string DossierDonnees(Manifeste r)
    {
        if (r == null) return null;
        try
        {
            if (r.EstLarp && !string.IsNullOrEmpty(r.Installation))
            {
                var ini = KvIni.Lire(Path.Combine(r.X(r.Dossier) ?? "", "launcher.ini"));
                if (ini.TryGetValue("larp_data_dir", out var d) && d.Length > 0) return Path.GetFullPath(Environment.ExpandEnvironmentVariables(d));
                return Path.GetFullPath(Path.Combine(r.X(r.Installation), "data"));
            }
            foreach (var c in new[] { r.Plantages, r.Fichier("jeu")?.Chemin })
            {
                var p = r.X(c);
                if (string.IsNullOrEmpty(p) || p.Contains('*')) continue;
                int i = p.IndexOf("\\" + FormatSauv.Jeu, StringComparison.OrdinalIgnoreCase);
                if (i > 0) return Path.GetFullPath(p[..i]);
            }
            var test = r.X(r.Test?.Donnees);
            if (!string.IsNullOrEmpty(test) && !test.Contains('*')) return Path.GetFullPath(test);
            var moteur = r.MoteurTest();
            if (moteur != null) return moteur.Value.donnees;
        }
        catch (Exception ex) { Journal.Ecrire(ex, "dossier de données de " + r.Id); }
        return null;
    }

    // Clé du coffre : une par dossier de données (deux runners qui partagent un dossier partagent le coffre).
    public static string Cle(string donnees)
    {
        var plein = Path.GetFullPath(donnees).TrimEnd('\\').ToLowerInvariant();
        var h = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(plein))).ToLowerInvariant()[..8];
        var d = new DirectoryInfo(plein);
        var nom = d.Name.Equals("data", StringComparison.OrdinalIgnoreCase) && d.Parent != null ? d.Parent.Name : d.Name;
        return Dossiers.Nom(nom) + "-" + h;
    }

    public static string FichierEvenements(Manifeste r) => Path.Combine(Dossiers.Donnees, "evenements", Dossiers.Nom(r.Id) + ".jsonl");

    // Variables du contrat posées au lancement d'un runner de type LARP (sans écraser ce que l'utilisateur a mis lui-même).
    public static void AjouterEnv(Dictionary<string, string> env, Manifeste r)
    {
        try
        {
            var fichier = FichierEvenements(r);
            Directory.CreateDirectory(Path.GetDirectoryName(fichier));
            try
            {
                var fi = new FileInfo(fichier);
                if (fi.Exists && fi.Length > 1024 * 1024) File.Move(fichier, Path.ChangeExtension(fichier, ".precedent.jsonl"), true);
            }
            catch { }
            env.TryAdd("LARP_EVENTS_FILE", fichier);
            // T2's Daddy : les réglages de l'assistant sont dans son launcher.ini (LARP_SAVE_*), déjà passés par EnvLarp.
            if (r.EstT2) return;
            var reg = ReglagesSauv.Lire();
            if (!reg.Assistant) return;
            env.TryAdd("LARP_SAVE_ASSIST", "1");
            env.TryAdd("LARP_SAVE_PROMPT_MIN", reg.Minutes.ToString(CultureInfo.InvariantCulture));
            env.TryAdd("LARP_SAVE_KEY", reg.Touche);
        }
        catch (Exception ex) { Journal.Ecrire(ex, "variables des sauvegardes"); }
    }
}

// Le coffre : copie de chaque version du jeu, retenue, restauration.
sealed class CoffreSauvegardes
{
    readonly Hote h;
    readonly object verrou = new();
    readonly Dictionary<string, List<InfosVersion>> index = new();
    readonly HashSet<string> vus = new();
    readonly Dictionary<string, string> importes = new();                          // « conteneur|version » -> libellé de la source
    readonly Dictionary<string, Dictionary<string, string>> evenements = new();    // runner -> « conteneur|version » -> source
    readonly Dictionary<string, long> positions = new();
    FileSystemWatcher surveillant;
    System.Threading.Timer minuterie;
    Manifeste runnerSession;

    public CoffreSauvegardes(Hote h) { this.h = h; }

    // ------------------------------------------------------------------ index du coffre
    List<InfosVersion> Index(string cle)
    {
        if (index.TryGetValue(cle, out var l)) return l;
        l = new List<InfosVersion>();
        var racine = Path.Combine(Sauv.Racine, cle);
        try
        {
            if (Directory.Exists(racine))
                foreach (var c in Directory.EnumerateDirectories(racine))
                {
                    if (Path.GetFileName(c).StartsWith('_')) continue;
                    foreach (var d in Directory.EnumerateDirectories(c))
                    {
                        if (d.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) { try { Directory.Delete(d, true); } catch { } continue; }
                        var i = Json.Lire<InfosVersion>(Path.Combine(d, "infos.json"));
                        if (i == null || string.IsNullOrEmpty(i.Conteneur)) continue;
                        i.Dossier = d;
                        l.Add(i);
                    }
                }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "lecture du coffre"); }
        index[cle] = l;
        return l;
    }

    static void Noter(InfosVersion i) => Json.Ecrire(Path.Combine(i.Dossier, "infos.json"), i);

    // ------------------------------------------------------------------ surveillance
    public void DebutSession(Manifeste r)
    {
        var donnees = Sauv.DossierDonnees(r);
        if (donnees == null) return;
        lock (verrou)
        {
            Arreter();
            runnerSession = r;
            minuterie = new System.Threading.Timer(_ => Tic(), null, 2000, 5000);
            try
            {
                var saves = Path.Combine(donnees, FormatSauv.Jeu, "saves");
                if (Directory.Exists(saves))
                {
                    surveillant = new FileSystemWatcher(saves)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
                    };
                    FileSystemEventHandler quand = (_, _) => { try { minuterie?.Change(700, 5000); } catch { } };
                    surveillant.Created += quand;
                    surveillant.Changed += quand;
                    surveillant.Renamed += (_, _) => { try { minuterie?.Change(700, 5000); } catch { } };
                    surveillant.EnableRaisingEvents = true;
                }
            }
            catch (Exception ex) { Journal.Ecrire(ex, "surveillance des sauvegardes"); surveillant = null; }
        }
    }

    void Tic()
    {
        var r = runnerSession;
        if (r == null || !Monitor.TryEnter(verrou)) return;
        try
        {
            // Le dossier peut n'apparaître qu'après le premier enregistrement : on rattache la surveillance à ce moment-là.
            if (surveillant == null)
            {
                var donnees = Sauv.DossierDonnees(r);
                var saves = donnees == null ? null : Path.Combine(donnees, FormatSauv.Jeu, "saves");
                if (saves != null && Directory.Exists(saves))
                {
                    try
                    {
                        surveillant = new FileSystemWatcher(saves) { IncludeSubdirectories = true, NotifyFilter = NotifyFilters.DirectoryName | NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size };
                        FileSystemEventHandler quand = (_, _) => { try { minuterie?.Change(700, 5000); } catch { } };
                        surveillant.Created += quand;
                        surveillant.Changed += quand;
                        surveillant.Renamed += (_, _) => { try { minuterie?.Change(700, 5000); } catch { } };
                        surveillant.EnableRaisingEvents = true;
                    }
                    catch { surveillant = null; }
                }
            }
            Balayer(r, true);
        }
        catch (Exception ex) { Journal.Ecrire(ex, "coffre"); }
        finally { Monitor.Exit(verrou); }
    }

    void Arreter()
    {
        try { minuterie?.Dispose(); } catch { }
        try { if (surveillant != null) { surveillant.EnableRaisingEvents = false; surveillant.Dispose(); } } catch { }
        minuterie = null;
        surveillant = null;
        runnerSession = null;
    }

    public void FinSession(Manifeste r)
    {
        lock (verrou) Arreter();
        Task.Run(async () =>
        {
            await Task.Delay(1500);
            try { Balayer(r, false); } catch (Exception ex) { Journal.Ecrire(ex, "coffre (fermeture)"); }
        });
    }

    // Première copie au lancement du jeu, sans bloquer le suivi.
    public void BalayerEnFond(Manifeste r)
    {
        Task.Run(() => { try { Balayer(r, true); } catch (Exception ex) { Journal.Ecrire(ex, "coffre (lancement)"); } });
    }

    // ------------------------------------------------------------------ copie
    // Copie dans le coffre chaque version du jeu qui n'y est pas encore. Retourne le nombre de copies.
    public int Balayer(Manifeste r, bool enSession)
    {
        var donnees = Sauv.DossierDonnees(r);
        if (donnees == null) return 0;
        int copies = 0;
        lock (verrou)
        {
            var cle = Sauv.Cle(donnees);
            var liste = Index(cle);
            var aVoir = new List<VersionJeu>();
            foreach (var c in FormatSauv.Conteneurs(donnees))
            {
                VersionJeu v;
                try { v = FormatSauv.LireVersion(c); } catch (Exception ex) { Journal.Ecrire(ex, "coffre : lecture de " + c); continue; }
                if (v == null) continue;
                var k = $"{cle}|{v.Nom}|{v.Numero}";
                if (vus.Contains(k)) continue;
                if (liste.Any(i => i.Conteneur == v.Nom && i.Version == v.Numero)) { vus.Add(k); continue; }
                aVoir.Add(v);
            }
            var touches = new HashSet<string>();
            foreach (var v in aVoir.OrderBy(x => x.Heure ?? DateTime.MinValue))
            {
                try { if (Ingerer(r, donnees, cle, v, enSession, liste)) { copies++; touches.Add(v.Nom); } }
                catch (Exception ex) { Journal.Ecrire(ex, "coffre : copie de " + v.Nom + " v" + v.Numero); }
            }
            try { Reconcilier(r, liste); } catch (Exception ex) { Journal.Ecrire(ex, "coffre : événements"); }
            foreach (var nom in touches) Retention(liste, nom);
        }
        if (copies > 0) h.Emettre("sauvegardes", new { type = "maj", nouvelles = copies });
        return copies;
    }

    // Vrai si la version est copiée ; faux si elle n'est pas prête (réessayée au prochain passage) ou déjà connue.
    bool Ingerer(Manifeste r, string donnees, string cle, VersionJeu v, bool enSession, List<InfosVersion> liste)
    {
        var k = $"{cle}|{v.Nom}|{v.Numero}";
        // Version encore en cours d'écriture : tailles et dates doivent rester les mêmes.
        var s1 = FormatSauv.Signature(v.Dossier);
        if ((DateTime.UtcNow - FormatSauv.DerniereEcriture(v.Dossier)).TotalSeconds < 2)
        {
            Thread.Sleep(900);
            if (FormatSauv.Signature(v.Dossier) != s1) return false;
        }
        var empreinte = FormatSauv.Empreinte(v.Dossier);
        if (liste.Any(i => i.Conteneur == v.Nom && i.Empreinte == empreinte)) { vus.Add(k); return false; }

        var heure = v.Heure ?? File.GetLastWriteTimeUtc(Path.Combine(v.Dossier, "manifest")).ToUniversalTime();
        bool recente = (DateTime.UtcNow - heure).TotalMinutes < 3;
        string vignette = enSession && recente ? Vignette(r) : null;

        string source = "game", runnerNom = $"{r.Nom} {r.VersionLue()}".Trim();
        bool epingle = false, provisoire = false;
        if (importes.TryGetValue($"{v.Nom}|{v.Numero}", out var libelle)) { source = "importee"; runnerNom = libelle; }
        else if (File.Exists(Sauv.FichierEvenements(r)))
        {
            var s = SourceEvenement(r, v.Nom, v.Numero);
            // L'événement du runner peut arriver juste après le dossier : on lui laisse un instant.
            for (int t = 0; s == null && enSession && recente && t < 4; t++) { Thread.Sleep(350); s = SourceEvenement(r, v.Nom, v.Numero); }
            if (s != null) { source = s; epingle = s is "combo" or "prompt"; }
            else provisoire = recente;
        }

        var racineConteneur = Path.Combine(Sauv.Racine, cle, Dossiers.Nom(v.Nom));
        var nom = $"{heure.ToLocalTime():yyyyMMdd-HHmmss}-v{v.Numero}";
        var final = Path.Combine(racineConteneur, nom);
        for (int n = 2; Directory.Exists(final); n++) final = Path.Combine(racineConteneur, nom + "-" + n);
        var provisoireDir = final + ".tmp";
        try
        {
            if (Directory.Exists(provisoireDir)) Directory.Delete(provisoireDir, true);
            FormatSauv.CopierVersion(v.Dossier, provisoireDir);
            // La copie doit être celle qu'on a mesurée : sinon le jeu écrivait encore, on recommencera.
            if (FormatSauv.Empreinte(provisoireDir) != empreinte) { Directory.Delete(provisoireDir, true); return false; }
            var infos = new InfosVersion
            {
                Conteneur = v.Nom, Titre = v.Titre ?? v.Affiche ?? v.Nom, Affiche = v.Affiche, EnregistreLe = heure.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture),
                Version = v.Numero, Source = source, Epingle = epingle, Provisoire = provisoire, Runner = runnerNom, Taille = v.Taille, Empreinte = empreinte,
                Relatif = Path.GetRelativePath(Path.Combine(donnees, FormatSauv.Jeu, "saves"), v.Conteneur),
            };
            if (vignette != null && File.Exists(vignette))
            {
                File.Move(vignette, Path.Combine(provisoireDir, "vignette.jpg"), true);
                infos.Vignette = "vignette.jpg";
                vignette = null;
            }
            Json.Ecrire(Path.Combine(provisoireDir, "infos.json"), infos);
            Directory.Move(provisoireDir, final);
            infos.Dossier = final;
            liste.Add(infos);
            vus.Add(k);
            return true;
        }
        catch
        {
            try { if (Directory.Exists(provisoireDir)) Directory.Delete(provisoireDir, true); } catch { }
            throw;
        }
        finally
        {
            try { if (vignette != null && File.Exists(vignette)) File.Delete(vignette); } catch { }
        }
    }

    // Vignette ~320 px de large si la fenêtre du jeu est devant ; chemin d'un JPEG temporaire, ou null.
    static string Vignette(Manifeste r)
    {
        Process p = null;
        try
        {
            p = r.TrouverJeu();
            if (p == null) return null;
            p.Refresh();
            var fenetre = p.MainWindowHandle;
            if (fenetre == IntPtr.Zero || Natif.IsIconic(fenetre) || Natif.GetForegroundWindow() != fenetre) return null;
            using var plein = Images.Capturer(fenetre);
            if (plein == null) return null;
            const int largeur = 320;
            int hauteur = Math.Max(1, plein.Height * largeur / plein.Width);
            using var petit = new Bitmap(largeur, hauteur, PixelFormat.Format24bppRgb);
            using (var g = Graphics.FromImage(petit))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(plein, 0, 0, largeur, hauteur);
            }
            var chemin = Path.Combine(Path.GetTempPath(), "vignette-" + Guid.NewGuid().ToString("N") + ".jpg");
            Images.SauverJpeg(petit, chemin, 78);
            return chemin;
        }
        catch { return null; }
        finally { p?.Dispose(); }
    }

    // ------------------------------------------------------------------ événements du runner
    string SourceEvenement(Manifeste r, string nom, long version)
    {
        LireEvenements(r.Id, Sauv.FichierEvenements(r));
        return evenements.TryGetValue(r.Id, out var d) && d.TryGetValue(nom + "|" + version.ToString(CultureInfo.InvariantCulture), out var s) ? s : null;
    }

    void LireEvenements(string runnerId, string fichier)
    {
        try
        {
            if (!File.Exists(fichier)) return;
            using var fs = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            positions.TryGetValue(fichier, out var pos);
            if (fs.Length < pos) { pos = 0; evenements.Remove(runnerId); }
            if (fs.Length == pos) return;
            fs.Seek(pos, SeekOrigin.Begin);
            var tampon = new byte[fs.Length - pos];
            int lu = 0;
            while (lu < tampon.Length)
            {
                int n = fs.Read(tampon, lu, tampon.Length - lu);
                if (n <= 0) break;
                lu += n;
            }
            if (lu == 0) return;
            int fin = Array.LastIndexOf(tampon, (byte)'\n', lu - 1);
            if (fin < 0) return;                       // ligne pas encore finie
            positions[fichier] = pos + fin + 1;
            if (!evenements.TryGetValue(runnerId, out var d)) evenements[runnerId] = d = new Dictionary<string, string>();
            if (d.Count > 4000) d.Clear();
            foreach (var ligne in Json.Utf8.GetString(tampon, 0, fin + 1).Split('\n'))
            {
                var t = ligne.Trim();
                if (t.Length == 0) continue;
                try
                {
                    using var doc = JsonDocument.Parse(t);
                    var e = doc.RootElement;
                    if (e.ValueKind != JsonValueKind.Object) continue;
                    if (!e.TryGetProperty("type", out var type) || type.GetString() != "save_committed") continue;
                    var conteneur = e.TryGetProperty("container", out var c) ? c.GetString() : null;
                    long version = e.TryGetProperty("version", out var vv) && vv.ValueKind == JsonValueKind.Number ? vv.GetInt64() : -1;
                    var source = e.TryGetProperty("source", out var so) ? so.GetString() : null;
                    if (conteneur != null && version >= 0 && source is "game" or "combo" or "prompt")
                        d[conteneur + "|" + version.ToString(CultureInfo.InvariantCulture)] = source;
                }
                catch (JsonException) { }
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "événements du runner"); }
    }

    // Une source encore « provisoire » est corrigée dès que l'événement du runner arrive.
    void Reconcilier(Manifeste r, List<InfosVersion> liste)
    {
        foreach (var i in liste.Where(x => x.Provisoire).ToList())
        {
            var s = SourceEvenement(r, i.Conteneur, i.Version);
            if (s != null)
            {
                i.Source = s;
                if (s is "combo" or "prompt") i.Epingle = true;
                i.Provisoire = false;
                Noter(i);
            }
            else if ((DateTime.UtcNow - i.Date).TotalMinutes > 10) { i.Provisoire = false; Noter(i); }
        }
    }

    // ------------------------------------------------------------------ retenue
    // Par conteneur : les 50 plus récentes + une par heure sur 7 jours + une par jour au-delà ; les épinglées restent.
    void Retention(List<InfosVersion> liste, string conteneur)
    {
        var l = liste.Where(i => i.Conteneur == conteneur).OrderByDescending(i => i.Date).ThenByDescending(i => i.Version).ToList();
        var garde = new HashSet<InfosVersion>();
        var maintenant = DateTime.UtcNow;
        var zero = new DateTime(2000, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var heures = new HashSet<long>();
        var jours = new HashSet<long>();
        for (int n = 0; n < l.Count; n++)
        {
            var i = l[n];
            if (n < 50 || i.Epingle) garde.Add(i);
            if ((maintenant - i.Date).TotalDays < 7)
            {
                if (heures.Add((long)Math.Floor((i.Date - zero).TotalHours))) garde.Add(i);
            }
            else if (jours.Add((long)Math.Floor((i.Date - zero).TotalDays))) garde.Add(i);
        }
        foreach (var i in l.Where(x => !garde.Contains(x)))
        {
            try { Directory.Delete(i.Dossier, true); liste.Remove(i); }
            catch (Exception ex) { Journal.Ecrire(ex, "retenue du coffre : " + i.Dossier); }
        }
    }

    // ------------------------------------------------------------------ vue pour l'interface
    public object Lister(Manifeste r)
    {
        var reg = r.EstT2 ? T2.LireSauvegardes(r) : ReglagesSauv.Lire();
        var enCours = Garde.JeuEnCours(h.Runners);
        var donnees = Sauv.DossierDonnees(r);
        if (donnees == null)
            return new { etat = "sans-donnees", runner = new { id = r.Id, nom = r.Nom }, jeuEnCours = enCours, reglages = new { assistant = reg.Assistant, minutes = reg.Minutes, touche = reg.Touche } };
        List<object> groupes;
        object derniere = null;
        string cle = Sauv.Cle(donnees);
        lock (verrou)
        {
            try { Balayer(r, false); } catch (Exception ex) { Journal.Ecrire(ex, "coffre (liste)"); }
            var liste = Index(cle);
            var actuelles = new Dictionary<string, string>();
            foreach (var c in FormatSauv.Conteneurs(donnees))
            {
                try
                {
                    var v = FormatSauv.LireVersion(c);
                    if (v != null) actuelles[v.Nom] = FormatSauv.Empreinte(v.Dossier);
                }
                catch { }
            }
            var plus = liste.Where(i => FormatSauv.Genre(i.Conteneur) is "auto" or "manuel").OrderByDescending(i => i.Date).FirstOrDefault();
            if (plus != null) derniere = new { enregistreLe = plus.EnregistreLe, titre = plus.Titre, conteneur = plus.Conteneur };
            groupes = liste.GroupBy(i => i.Conteneur).Select(g =>
            {
                var l = g.OrderByDescending(i => i.Date).ThenByDescending(i => i.Version).ToList();
                var genre = FormatSauv.Genre(g.Key);
                return (genre, titre: l[0].Titre ?? g.Key, o: (object)new
                {
                    conteneur = g.Key,
                    genre,
                    titre = l[0].Titre ?? g.Key,
                    versions = l.Select(i => new
                    {
                        id = i.Id,
                        titre = i.Titre,
                        enregistreLe = i.EnregistreLe,
                        version = i.Version,
                        source = i.Source,
                        epingle = i.Epingle,
                        vignette = i.Vignette != null ? $"sauvegardes/{cle}/{Dossiers.Nom(g.Key)}/{Path.GetFileName(i.Dossier)}/{i.Vignette}" : null,
                        taille = i.Taille,
                        actuelle = actuelles.TryGetValue(g.Key, out var e) && e == i.Empreinte,
                    }).ToList(),
                });
            }).OrderBy(x => FormatSauv.OrdreGenre(x.genre)).ThenBy(x => x.titre, StringComparer.CurrentCultureIgnoreCase).Select(x => x.o).ToList();
        }
        return new
        {
            etat = "ok",
            runner = new { id = r.Id, nom = r.Nom },
            cle,
            jeuEnCours = enCours,
            evenements = File.Exists(Sauv.FichierEvenements(r)),
            t2 = r.EstT2,
            reglages = new { assistant = reg.Assistant, minutes = reg.Minutes, touche = reg.Touche },
            derniere,
            emplacements = groupes,
        };
    }

    public void Epingler(Manifeste r, string id, bool epingle)
    {
        var donnees = Sauv.DossierDonnees(r) ?? throw new InvalidOperationException("Dossier de données introuvable.");
        lock (verrou)
        {
            var i = Trouver(Sauv.Cle(donnees), id);
            i.Epingle = epingle;
            Noter(i);
        }
    }

    InfosVersion Trouver(string cle, string id) =>
        Index(cle).FirstOrDefault(i => i.Id == id) ?? throw new InvalidOperationException("Cette sauvegarde n'est plus dans le coffre.");

    // ------------------------------------------------------------------ restauration
    // Jeu fermé seulement. La version écrite va dans le MÊME conteneur, jamais dans un autre emplacement.
    public object Restaurer(Manifeste r, string id)
    {
        if (Garde.JeuEnCours(h.Runners)) throw new InvalidOperationException("Le jeu tourne : ferme-le avant de revenir à une sauvegarde.");
        var donnees = Sauv.DossierDonnees(r) ?? throw new InvalidOperationException("Dossier de données introuvable.");
        long nouveau;
        string conteneurNom;
        lock (verrou)
        {
            var cle = Sauv.Cle(donnees);
            // L'état actuel du jeu entre dans le coffre avant d'être remplacé.
            Balayer(r, false);
            var e = Trouver(cle, id);
            var saves = Path.GetFullPath(Path.Combine(donnees, FormatSauv.Jeu, "saves"));
            var cible = Path.GetFullPath(Path.Combine(saves, e.Relatif ?? ""));
            if (string.IsNullOrEmpty(e.Relatif) || !cible.StartsWith(saves + "\\", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Emplacement de la sauvegarde invalide.");
            if (FormatSauv.Empreinte(e.Dossier) != e.Empreinte) throw new IOException("La copie du coffre est abîmée : elle n'est pas restaurée.");
            var noms = FormatSauv.LireManifeste(File.ReadAllBytes(Path.Combine(e.Dossier, "manifest")));
            var h16 = Path.GetFileName(cible);
            if (noms == null || !h16.EndsWith("~" + FormatSauv.Fnv(noms[0]), StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Cette sauvegarde ne correspond pas à son emplacement.");
            nouveau = FormatSauv.EcrireNouvelleVersion(cible, e.Dossier, e.Empreinte);
            vus.Add($"{cle}|{e.Conteneur}|{nouveau}");
            conteneurNom = e.Conteneur;
            Journal.Ecrire($"Sauvegarde restaurée : {e.Conteneur} v{e.Version} -> v{nouveau} ({r.Id})");
        }
        h.Emettre("sauvegardes", new { type = "maj", restauree = true });
        return new { ok = true, conteneur = conteneurNom, version = nouveau };
    }

    // Garde une version du coffre pour les bancs (copie octet pour octet, vérifiée ; la version du jeu n'est pas touchée).
    public object GarderPourBancs(Manifeste r, string id, string nom)
    {
        var donnees = Sauv.DossierDonnees(r) ?? throw new InvalidOperationException("Dossier de données introuvable.");
        lock (verrou)
        {
            var e = Trouver(Sauv.Cle(donnees), id);
            if (string.IsNullOrEmpty(e.Relatif)) throw new InvalidOperationException("Emplacement de la sauvegarde inconnu.");
            if (FormatSauv.Empreinte(e.Dossier) != e.Empreinte) throw new IOException("La copie du coffre est abîmée : elle n'est pas gardée.");
            return Depart.Garder(e.Dossier, e.Relatif, e.Titre, e.Conteneur, e.EnregistreLe, $"{r.Nom} {r.VersionLue()}".Trim(), nom);
        }
    }

    // ------------------------------------------------------------------ import (voir SauvegardesImport.cs)
    // Mémorise d'où vient une version écrite par un import, pour que le coffre la note « importée ».
    public void NoterImport(string conteneur, long version, string libelle)
    {
        lock (verrou) importes[$"{conteneur}|{version}"] = libelle;
    }

    public object SousVerrou(Func<object> f)
    {
        lock (verrou) return f();
    }

    public string CheminVignette(string nom)
    {
        var m = Regex.Match(nom ?? "", @"^sauvegardes/([^/\\]+)/([^/\\]+)/([^/\\]+)/vignette\.jpg$");
        if (!m.Success) return null;
        for (int i = 1; i <= 3; i++) if (m.Groups[i].Value is ".." or ".") return null;
        return Path.Combine(Sauv.Racine, m.Groups[1].Value, m.Groups[2].Value, m.Groups[3].Value, "vignette.jpg");
    }
}
