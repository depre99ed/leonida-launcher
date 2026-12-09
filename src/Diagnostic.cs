using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Leonida;

// Diagnostic d'un plantage : lit le code de sortie et les journaux du runner, reconnaît des causes
// connues et propose une explication claire avec le correctif. Rien n'est envoyé nulle part.
//
// Certitude de chaque cause :
//   code : le message ou le code vient du code source du runner (vérifié dans les sources LARP) ;
//   doc  : documenté par les mainteneurs du runner (docs\troubleshooting-and-crashes.md, tickets GitHub) ;
//   hypo : piste raisonnable, non vérifiée.

sealed class ActionDiag
{
    public string Id, Libelle, Param, Confirmation;
    public bool Admin;
}

sealed class CauseDiag
{
    public string Id, Titre, Explication, Solution, Certitude, Source;
    public int Score;
    public List<string> Preuves = new();
    public List<ActionDiag> Actions = new();
}

sealed class ResultatDiag
{
    public string Id, Runner, RunnerNom, CodeHex, CodeNom, GpuNom, Fabricant;
    public int? Code;
    public bool Plantage, SurSession;
    public List<CauseDiag> Causes = new();
    public List<string> Extrait = new();
}

// Ce qu'on garde d'une session qui a planté (les journaux sont écrasés au lancement suivant).
sealed class MetaDiag { public int? Code; public string Runner, Debut; }

sealed class ContexteDiag
{
    public Manifeste Runner;
    public int? Code;
    public string Journal = "", Plantages = "";
    public bool Plantage;
    public string Fabricant, GpuNom;
    public int? VramMo;
    string[] lignes;
    public string[] Lignes => lignes ??= (Journal + "\n" + Plantages).Split('\n').Select(x => x.TrimEnd('\r')).ToArray();
}

static class Diagnostic
{
    // Image du jeu pour laquelle les décalages « +0x… » de la documentation ont été établis.
    const string ImageConnue = "b99f876b74d4a77f";

    public static string Dossier => Path.Combine(Dossiers.Donnees, "diagnostics");

    // ------------------------------------------------------------------ code de sortie
    public static string Hex(int code) => $"0x{(uint)code:X8}";

    public static string NomCode(int code) => (uint)code switch
    {
        0x887A0005 => "DXGI_ERROR_DEVICE_REMOVED",
        0x887A0006 => "DXGI_ERROR_DEVICE_HUNG",
        0x887A0007 => "DXGI_ERROR_DEVICE_RESET",
        0x887E0003 => "DXGI_ERROR_UNSUPPORTED",
        0xC0000005 => "STATUS_ACCESS_VIOLATION",
        0xC0000409 => "STATUS_STACK_BUFFER_OVERRUN (abort)",
        0x80000003 => "STATUS_BREAKPOINT",
        0xC0000017 => "STATUS_NO_MEMORY",
        0xC000012D => "STATUS_COMMITMENT_LIMIT",
        0xC00000FD => "STATUS_STACK_OVERFLOW",
        _ => null,
    };

    // 0 : sortie normale ; 1 et -1 : arrêt demandé (Process.Kill) ; 0xC000013A : console fermée.
    public static bool CodeAnormal(int? c) => c is int v && v != 0 && v != 1 && v != -1 && (uint)v != 0xC000013A;

    // Le lanceur est « cmd /c larp.exe … > play.log » : son code est celui de larp.exe.
    public static int? CodeSortie(Process lanceur)
    {
        try
        {
            if (lanceur == null) return null;
            if (!lanceur.HasExited && !lanceur.WaitForExit(1500)) return null;
            return lanceur.ExitCode;
        }
        catch { return null; }
    }

    // ------------------------------------------------------------------ lecture des journaux
    public static string LireFin(string chemin, int octetsMax = 1_500_000, long? depuis = null)
    {
        try
        {
            if (string.IsNullOrEmpty(chemin) || !File.Exists(chemin)) return "";
            using var fs = new FileStream(chemin, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            long debut = depuis ?? Math.Max(0, fs.Length - octetsMax);
            if (debut > fs.Length) debut = 0;   // fichier recréé depuis
            if (fs.Length - debut > octetsMax) debut = fs.Length - octetsMax;
            fs.Seek(debut, SeekOrigin.Begin);
            var b = new byte[fs.Length - debut];
            int n = 0;
            while (n < b.Length)
            {
                int k = fs.Read(b, n, b.Length - n);
                if (k <= 0) break;
                n += k;
            }
            var t = Json.Utf8.GetString(b, 0, n);
            if (debut > 0 && depuis == null)
            {
                int i = t.IndexOf('\n');
                if (i >= 0) t = t[(i + 1)..];
            }
            return t;
        }
        catch { return ""; }
    }

    static string DernieresLignes(string t, int n)
    {
        var l = t.Split('\n');
        return l.Length <= n ? t : string.Join("\n", l.Skip(l.Length - n));
    }

    // Blocs de crashes.log : « unix time N, process P » puis le détail. On ne garde que les récents
    // quand on lit tout le fichier (il garde les plantages de toutes les sessions).
    static string PlantagesRecents(string texte, DateTime reference)
    {
        if (string.IsNullOrWhiteSpace(texte)) return "";
        var sb = new StringBuilder();
        bool garde = false;
        foreach (var l in texte.Split('\n'))
        {
            var m = Regex.Match(l, @"^unix time (\d+),");
            if (m.Success)
            {
                var quand = DateTimeOffset.FromUnixTimeSeconds(long.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture)).UtcDateTime;
                garde = Math.Abs((quand - reference.ToUniversalTime()).TotalHours) < 3;
            }
            if (garde) sb.Append(l).Append('\n');
        }
        return sb.ToString();
    }

    // ------------------------------------------------------------------ contexte
    public static ContexteDiag Construire(Manifeste r, int? code, long? crashDepuis, string journal = null, string plantages = null)
    {
        var c = new ContexteDiag { Runner = r, Code = code };
        if (journal != null) c.Journal = journal;
        else if (r != null) c.Journal = LireFin(r.X(r.CheminJournal));
        if (plantages != null) c.Plantages = plantages;
        else if (r != null)
        {
            var chemin = r.X(r.Plantages);
            if (crashDepuis != null) c.Plantages = LireFin(chemin, 400_000, crashDepuis);
            else
            {
                DateTime ref0;
                try { ref0 = File.GetLastWriteTime(r.X(r.CheminJournal)); } catch { ref0 = DateTime.Now; }
                c.Plantages = PlantagesRecents(LireFin(chemin, 400_000), ref0);
            }
        }
        c.Plantage = CodeAnormal(code) || !string.IsNullOrWhiteSpace(c.Plantages);

        var m = Regex.Match(c.Journal, @"selected high-performance adapter adapter=(.+?) vendor=0x([0-9a-fA-F]+)(?: vram_mb=(\d+))?");
        if (m.Success)
        {
            c.GpuNom = m.Groups[1].Value.Trim();
            c.Fabricant = m.Groups[2].Value.ToLowerInvariant() switch { "10de" => "nvidia", "1002" => "amd", "8086" => "intel", _ => null };
            if (int.TryParse(m.Groups[3].Value, out var mo)) c.VramMo = mo;
        }
        else
        {
            var (nom, octets) = Nvml.Carte();
            if (nom != null) { c.GpuNom = nom; c.Fabricant = "nvidia"; if (octets > 0) c.VramMo = (int)(octets / 1048576); }
        }
        return c;
    }

    // ------------------------------------------------------------------ évaluation
    static string Premiere(ContexteDiag c, string motif)
    {
        var rx = new Regex(motif, RegexOptions.IgnoreCase);
        foreach (var l in c.Lignes)
            if (rx.IsMatch(l)) return Court(l);
        return null;
    }

    static string Derniere(ContexteDiag c, string motif)
    {
        var rx = new Regex(motif, RegexOptions.IgnoreCase);
        string r = null;
        foreach (var l in c.Lignes)
            if (rx.IsMatch(l)) r = l;
        return r == null ? null : Court(r);
    }

    static string Court(string l) { if (l == null) return null; l = l.Trim(); return l.Length > 240 ? l[..240] + "…" : l; }

    static ActionDiag Act(string id, string fr, string en, string param = null, bool admin = false, string confFr = null, string confEn = null) =>
        new() { Id = id, Libelle = Langue.T(fr, en), Param = param, Admin = admin, Confirmation = confFr == null ? null : Langue.T(confFr, confEn ?? confFr) };

    static CauseDiag Cause(string id, int score, string certitude, string source, string titreFr, string titreEn, string explFr, string explEn,
        string solFr, string solEn, params string[] preuves)
    {
        var c = new CauseDiag
        {
            Id = id, Score = score, Certitude = certitude, Source = source,
            Titre = Langue.T(titreFr, titreEn), Explication = Langue.T(explFr, explEn), Solution = Langue.T(solFr, solEn),
        };
        c.Preuves.AddRange(preuves.Where(p => !string.IsNullOrEmpty(p)));
        return c;
    }

    public static ResultatDiag Evaluer(ContexteDiag c)
    {
        var res = new ResultatDiag
        {
            Runner = c.Runner?.Id, RunnerNom = c.Runner != null ? $"{c.Runner.Nom} {c.Runner.VersionLue()}".Trim() : null,
            Code = c.Code, CodeHex = c.Code is int k ? Hex(k) : null, CodeNom = c.Code is int k2 ? NomCode(k2) : null,
            GpuNom = c.GpuNom, Fabricant = c.Fabricant, Plantage = c.Plantage,
        };
        var l = new List<CauseDiag>();
        void Ajouter(CauseDiag x) { if (x != null) l.Add(x); }
        foreach (var f in new Func<ContexteDiag, CauseDiag>[]
        {
            Introuvable, Agility, GpuRetire, MemoireEngagement, MemoireEpuisee, WaterTarget, Decalage, AmdCompilateur,
            GpuNonSupporte, VramPleine, CacheShaders, SauvegardeMemoire,
        })
        {
            try { Ajouter(f(c)); } catch (Exception ex) { Journal.Ecrire(ex, "diagnostic " + f.Method.Name); }
        }
        res.Causes = l.OrderByDescending(x => x.Score).ToList();
        if (res.Causes.Count == 0 && (c.Plantage || c.Code is int))
            res.Causes.Add(Inconnue(c));
        res.Extrait = Extrait(c);
        return res;
    }

    // Quelques lignes utiles pour l'écran : fin du plantage, sinon dernières erreurs du journal.
    static List<string> Extrait(ContexteDiag c)
    {
        var l = new List<string>();
        var plantage = c.Plantages.Split('\n').Select(x => x.TrimEnd('\r')).Where(x => x.Trim().Length > 0).ToList();
        if (plantage.Count > 0)
        {
            int i = plantage.FindLastIndex(x => x.StartsWith("larp:", StringComparison.Ordinal));
            if (i < 0) i = Math.Max(0, plantage.Count - 8);
            l.AddRange(plantage.Skip(i).Take(8));
        }
        else
        {
            var err = c.Journal.Split('\n').Where(x => Regex.IsMatch(x, @"\b(ERROR|WARN)\b")).Select(x => x.TrimEnd('\r')).ToList();
            l.AddRange(err.Skip(Math.Max(0, err.Count - 6)));
        }
        return l.Select(x => Rapport.Anonymiser(Court(x))).ToList();
    }

    static CauseDiag Inconnue(ContexteDiag c)
    {
        var x = Cause("inconnue", 1, "hypo", null,
            "Cause non reconnue", "Cause not recognised",
            c.Code is int k ? $"Le jeu s'est arrêté avec le code {Hex(k)}{(NomCode(k) is string n ? $" ({n})" : "")}, mais rien dans les journaux ne correspond à une cause connue."
                : "Rien dans les journaux ne correspond à une cause connue.",
            c.Code is int k3 ? $"The game stopped with exit code {Hex(k3)}{(NomCode(k3) is string n3 ? $" ({n3})" : "")}, but nothing in the logs matches a known cause."
                : "Nothing in the logs matches a known cause.",
            "Relance le jeu une fois. Si ça recommence, crée un rapport (journaux nettoyés de tes données personnelles) et joins-le à un ticket du runner.",
            "Start the game once more. If it happens again, create a report (logs with your personal data removed) and attach it to a ticket for the runner.");
        x.Actions.Add(Act("tickets", "Ouvrir les tickets du runner", "Open the runner's issues"));
        return x;
    }

    // ------------------------------------------------------------------ règles
    public static string ExeMoteur(Manifeste r)
    {
        if (r == null) return null;
        var m = r.MoteurTest();
        if (m != null) return m.Value.exe;
        return r.EstLarp ? Programme.Choisir(Path.Combine(r.X(r.Installation) ?? "", "bin", "larp.exe")) : r.X(r.Exe);
    }

    // Programme absent : en général l'antivirus l'a mis en quarantaine (larp.exe est signalé à tort).
    static CauseDiag Introuvable(ContexteDiag c)
    {
        var r = c.Runner;
        if (r == null || r.Installe) return null;
        var x = Cause("introuvable", 9, "doc", "docs/troubleshooting-and-crashes.md (Windows Defender) ; Runners.cs : Installe",
            "Le programme du runner a disparu", "The runner's program is missing",
            $"{Path.GetFileName(r.X(r.Exe))} est introuvable. larp.exe est un programme non signé que les antivirus signalent à tort : il a probablement été mis en quarantaine.",
            $"{Path.GetFileName(r.X(r.Exe))} was not found. larp.exe is an unsigned program that antivirus tools flag by mistake: it was probably quarantined.",
            "Ouvre Sécurité Windows > Protection contre les virus > Historique de protection, restaure le fichier et ajoute le dossier du runner aux exclusions. Le dossier d'installation contient aussi 2b-Optional-Defender-Exclusion-RunAsAdmin.bat. Sinon, réinstalle le runner.",
            "Open Windows Security > Virus protection > Protection history, restore the file and add the runner's folder to the exclusions. The install folder also has 2b-Optional-Defender-Exclusion-RunAsAdmin.bat. Otherwise reinstall the runner.",
            Langue.T("Fichier absent : ", "Missing file: ") + Rapport.Anonymiser(r.X(r.Exe) ?? ""));
        x.Actions.Add(Act("securite", "Ouvrir Sécurité Windows", "Open Windows Security"));
        x.Actions.Add(Act("dossier-runner", "Ouvrir le dossier du runner", "Open the runner's folder"));
        return x;
    }

    // D3D12\D3D12Core.dll (Agility SDK) absent à côté de larp.exe : le moteur retombe sur le D3D12 de Windows.
    static CauseDiag Agility(ContexteDiag c)
    {
        var r = c.Runner;
        var ligne = Premiere(c, @"D3D12 runtime: asking Windows for SDK version \d+ \((no D3D12|D3D12\\D3D12Core\.dll is no)");
        bool fichierAbsent = false;
        var exe = ExeMoteur(r);
        if (r != null && r.EstLarp && exe != null && File.Exists(exe))
            fichierAbsent = !File.Exists(Path.Combine(Path.GetDirectoryName(exe), "D3D12", "D3D12Core.dll"));
        if (ligne == null && !fichierAbsent) return null;
        bool arret = c.Plantage && (ligne != null || fichierAbsent);
        var x = Cause("agility", arret ? 7 : 3, "code", "apps/larp/src/agility.rs (choose) ; docs : D3D12 runtime",
            "Moteur graphique Agility SDK manquant", "Agility SDK graphics runtime missing",
            "Le dossier bin\\D3D12 (D3D12Core.dll, version 1.620) est absent ou n'est pas celui attendu : le jeu utilise alors le D3D12 de Windows, que larp.exe ne sait pas toujours piloter. Cela arrive avec une archive incomplète ou quand un antivirus a retiré le fichier.",
            "The bin\\D3D12 folder (D3D12Core.dll, version 1.620) is missing or is not the expected one: the game then uses Windows' own D3D12, which larp.exe cannot always drive. This happens with an incomplete archive or when an antivirus removed the file.",
            "Réinstalle le runner (ou remets son dossier bin\\D3D12 depuis l'archive d'origine) puis ajoute-le aux exclusions de l'antivirus.",
            "Reinstall the runner (or restore its bin\\D3D12 folder from the original archive) and add it to your antivirus exclusions.",
            ligne, fichierAbsent ? Langue.T("D3D12Core.dll absent à côté de larp.exe", "D3D12Core.dll is missing next to larp.exe") : null);
        x.Actions.Add(Act("dossier-runner", "Ouvrir le dossier du runner", "Open the runner's folder"));
        return x;
    }

    // Carte graphique réinitialisée : DXGI_ERROR_DEVICE_REMOVED (0x887A0005) / DEVICE_HUNG (0x887A0006).
    static CauseDiag GpuRetire(ContexteDiag c)
    {
        int score = 0;
        string codeLigne = null;
        if (c.Code is int k && ((uint)k == 0x887A0005 || (uint)k == 0x887A0006)) { score += 6; codeLigne = Langue.T("Code de sortie ", "Exit code ") + Hex(k) + " (" + NomCode(k) + ")"; }
        var ligne = Premiere(c, @"host GPU (device removed|failure)|; device removed:|device removal:");
        if (ligne != null) score += 5;
        if (score == 0) return null;

        bool nvidia = c.Fabricant == "nvidia";
        bool amd = c.Fabricant == "amd";
        int? tas = nvidia ? TasShaders(c) : null;
        int mb = c.VramMo is int v && v <= 8704 ? 1024 : 2048;

        CauseDiag x;
        // Seuil : 1024 Mo pour les cartes de 8 Go ou moins, 2048 Mo au-delà (docs §2A). Une valeur posée
        // mais sous ce seuil (1024 sur une carte de 12 Go) est aussi proposée à la hausse.
        if (nvidia && (tas == null || tas < mb))
        {
            x = Cause("gpu-retire-heap", score + 3, "doc", "docs/troubleshooting-and-crashes.md §2A ; apps/larp/src/advisor.rs ; ticket larpcity/larp#3281",
                "La carte NVIDIA a décroché : mémoire de shaders trop petite", "The NVIDIA card stopped responding: shader memory too small",
                tas > 0
                    ? $"Le jeu a perdu la carte graphique (DXGI_ERROR_DEVICE_REMOVED). La réserve de shaders du pilote NVIDIA est réglée à {tas} Mo, moins que les {mb} Mo conseillés pour une carte de cette taille : elle peut encore se remplir quand le jeu charge des milliers de pipelines."
                    : tas == 0
                    ? "Le jeu a perdu la carte graphique (DXGI_ERROR_DEVICE_REMOVED). Sur NVIDIA, la cause la plus fréquente est la réserve de shaders du pilote, laissée à 512 Mo par défaut : elle se remplit quand le jeu charge des milliers de pipelines juste après l'écran de chargement. Ici elle est bien à la valeur par défaut (une mise à jour du pilote remet ce réglage à zéro)."
                    : "Le jeu a perdu la carte graphique (DXGI_ERROR_DEVICE_REMOVED). Sur NVIDIA, la cause la plus fréquente est la réserve de shaders du pilote, laissée à 512 Mo par défaut. Le launcher n'a pas pu lire son réglage actuel : il est probablement encore à la valeur par défaut.",
                tas > 0
                    ? $"The game lost the graphics card (DXGI_ERROR_DEVICE_REMOVED). The NVIDIA driver's shader heap is set to {tas} MB, below the {mb} MB advised for a card this size: it can still fill up when the game loads thousands of pipelines."
                    : tas == 0
                    ? "The game lost the graphics card (DXGI_ERROR_DEVICE_REMOVED). On NVIDIA the most common cause is the driver's shader heap, left at 512 MB by default: it fills up when the game loads thousands of pipelines right after the loading screen. Here it is indeed at the default value (a driver update resets this setting)."
                    : "The game lost the graphics card (DXGI_ERROR_DEVICE_REMOVED). On NVIDIA the most common cause is the driver's shader heap, left at 512 MB by default. The launcher could not read its current setting: it is probably still at the default.",
                $"Une seule fois, applique {mb} Mo (bouton ci-dessous, il demande les droits administrateur), puis relance le jeu. Vérifie aussi que Resizable BAR (BIOS) et la planification GPU accélérée par le matériel (Windows) sont activés.",
                $"Apply {mb} MB once (button below, it asks for administrator rights), then start the game again. Also check that Resizable BAR (BIOS) and Hardware-accelerated GPU scheduling (Windows) are on.",
                codeLigne, ligne);
            x.Actions.Add(Act("nvprofile", $"Régler la réserve de shaders ({mb} Mo)", $"Set the shader heap ({mb} MB)", mb.ToString(), true,
                $"Cette commande lance larp.exe nv-profile --mb {mb} en administrateur : elle écrit un profil dans le pilote NVIDIA pour larp.exe (réglage 0x001ABC0F). Windows va demander ton accord. Tu peux annuler le profil plus tard avec larp.exe nv-profile --remove.",
                $"This runs larp.exe nv-profile --mb {mb} as administrator: it writes a profile in the NVIDIA driver for larp.exe (setting 0x001ABC0F). Windows will ask for your approval. You can remove the profile later with larp.exe nv-profile --remove."));
        }
        else if (amd)
        {
            x = Cause("gpu-retire-amd", score + 2, "doc", "docs/troubleshooting-and-crashes.md §2A et §4 (AMD Radeon 0x887A0006)",
                "La carte AMD a décroché (device removed)", "The AMD card stopped responding (device removed)",
                "Le jeu a perdu la carte graphique. Sur AMD, c'est souvent une saturation de la mémoire vidéo à l'entrée dans le monde, ou un cache de shaders resté d'une ancienne version du moteur ou du pilote.",
                "The game lost the graphics card. On AMD this is often video memory filling up on world entry, or a shader cache left over from an older engine or driver version.",
                "Lance en Series S, mets stream_budget = 2500 dans options.ini (cartes de 8 à 12 Go), supprime le dossier cache après une mise à jour du pilote ou du moteur, et utilise la dernière version « -amd » du runner.",
                "Start as Series S, set stream_budget = 2500 in options.ini (8 to 12 GB cards), delete the cache folder after a driver or engine update, and use the latest \"-amd\" build of the runner.",
                codeLigne, ligne);
            x.Actions.Add(Act("options", "Ouvrir options.ini", "Open options.ini"));
            x.Actions.Add(Act("dossier-cache", "Ouvrir le dossier du cache", "Open the cache folder"));
        }
        else
        {
            x = Cause("gpu-retire", score + 1, "doc", "docs/troubleshooting-and-crashes.md §2A ; ticket larpcity/larp#3281",
                "La carte graphique a décroché (device removed)", "The graphics card stopped responding (device removed)",
                nvidia
                    ? $"Le jeu a perdu la carte graphique (DXGI_ERROR_DEVICE_REMOVED) alors que la réserve de shaders NVIDIA est déjà réglée ({tas} Mo). La cause est donc ailleurs : pilote, charge trop forte pour la mémoire vidéo, ou un plantage du moteur que les développeurs suivent encore (ticket #3281, certains joueurs le voient même avec 2048 Mo)."
                    : "Le jeu a perdu la carte graphique (DXGI_ERROR_DEVICE_REMOVED). La cause exacte n'est pas déterminée par les journaux.",
                nvidia
                    ? $"The game lost the graphics card (DXGI_ERROR_DEVICE_REMOVED) although the NVIDIA shader heap is already set ({tas} MB). The cause lies elsewhere: driver, video memory overload, or an engine crash the developers are still tracking (issue #3281, some players see it even with 2048 MB)."
                    : "The game lost the graphics card (DXGI_ERROR_DEVICE_REMOVED). The logs do not tell the exact cause.",
                "Mets à jour le pilote graphique, active Resizable BAR et la planification GPU accélérée, baisse les réglages (DLSS Performance, détail des textures, génération d'images) et essaie le profil Series S. Pour aider les développeurs : ajoute larp_d3d12_dred = 1 dans launcher.ini, rejoue jusqu'au plantage puis crée un rapport.",
                "Update the graphics driver, enable Resizable BAR and hardware-accelerated GPU scheduling, lower settings (DLSS Performance, texture detail, frame generation) and try the Series S profile. To help the developers: add larp_d3d12_dred = 1 to launcher.ini, play until it crashes, then create a report.",
                codeLigne, ligne);
            x.Actions.Add(Act("tickets", "Voir le ticket de suivi", "See the tracking issue", "3281"));
        }
        return x;
    }

    // Lecture de la réserve de shaders NVIDIA : ligne du journal (versions récentes), avertissement de
    // démarrage de larp.exe, sinon requête « larp.exe nv-profile » (lecture seule, sans droits).
    public static int? TasShaders(ContexteDiag c)
    {
        var m = Regex.Matches(c.Journal, @"shader heap:?\s+(\d+) MiB", RegexOptions.IgnoreCase);
        if (m.Count > 0 && int.TryParse(m[^1].Groups[1].Value, out var mo)) return mo;
        if (Premiere(c, @"\[advisor\] NVIDIA shader heap is at default") != null) return 0;
        return RequeteTas(ExeMoteur(c.Runner));
    }

    public static int? RequeteTas(string exe)
    {
        try
        {
            if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) return null;
            var psi = new ProcessStartInfo(exe, "nv-profile")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                WorkingDirectory = Path.GetDirectoryName(exe),
            };
            using var p = Process.Start(psi);
            if (p == null) return null;
            var sortie = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(5000)) { try { p.Kill(true); } catch { } return null; }
            var t = sortie.GetAwaiter().GetResult();
            var m = Regex.Match(t, @"shader heap (\d+) MiB");
            if (m.Success) return int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return t.Contains("not set", StringComparison.OrdinalIgnoreCase) ? 0 : null;
        }
        catch { return null; }
    }

    // « Windows commit limit reached » : écrit par larp.exe (xmem.rs) quand Windows refuse de réserver de la mémoire.
    static CauseDiag MemoireEngagement(ContexteDiag c)
    {
        var fort = Premiere(c, @"Windows commit limit reached");
        var faible = fort == null ? Derniere(c, @"commit headroom (fell below|is low)") : null;
        if (fort == null && faible == null) return null;
        if (fort == null && !c.Plantage) return null;
        var sys = Premiere(c, @"System commit: \d+ MiB of \d+ MiB");
        var x = Cause("memoire-engagement", fort != null ? 9 : 4, fort != null ? "code" : "doc",
            fort != null ? "crates/larp-hle/src/modules/xmem.rs (commit_limit_message)" : "crates/larp-gpu/src/pipeline/make.rs (commit headroom)",
            "Mémoire Windows saturée (fichier d'échange trop petit)", "Windows memory exhausted (page file too small)",
            "Windows a refusé de réserver de la mémoire au jeu : la limite d'engagement (RAM + fichier d'échange) est atteinte. Le jeu réserve bien plus que la RAM installée.",
            "Windows refused to give the game more memory: the commit limit (RAM + page file) was reached. The game reserves far more than the installed RAM.",
            "Dans Windows : Paramètres avancés du système > Performances > Avancé > Mémoire virtuelle : choisis « Gérer automatiquement » ou un fichier d'au moins 2 fois ta RAM, sur un SSD avec de la place. Ferme les navigateurs et autres programmes lourds avant de jouer.",
            "In Windows: Advanced system settings > Performance > Advanced > Virtual memory: choose \"System managed size\" or a file of at least twice your RAM, on an SSD with free space. Close browsers and other heavy programs before playing.",
            fort ?? faible, sys);
        x.Actions.Add(Act("memoire-virtuelle", "Ouvrir les options de performances", "Open performance options"));
        return x;
    }

    // Échec d'allocation Rust (« memory allocation of N bytes failed ») ou codes de mémoire insuffisante.
    static CauseDiag MemoireEpuisee(ContexteDiag c)
    {
        int score = 0;
        string codeLigne = null;
        if (c.Code is int k && ((uint)k == 0xC0000017 || (uint)k == 0xC000012D)) { score += 6; codeLigne = Langue.T("Code de sortie ", "Exit code ") + Hex(k) + " (" + NomCode(k) + ")"; }
        var ligne = Premiere(c, @"memory allocation of \d+ bytes failed|not enough (memory|storage)|E_OUTOFMEMORY|0x8007000E\b");
        if (ligne != null) score += 5;
        if (score == 0) return null;
        var x = Cause("memoire-epuisee", score + 1, ligne != null && ligne.Contains("memory allocation", StringComparison.OrdinalIgnoreCase) ? "code" : "hypo",
            "bibliothèque standard de Rust (alloc : « memory allocation of N bytes failed ») ; codes NTSTATUS",
            "Mémoire insuffisante", "Not enough memory",
            "Le jeu n'a pas pu obtenir de mémoire : la RAM et le fichier d'échange sont pleins. La compilation des shaders consomme environ 0,5 Go par fil de calcul.",
            "The game could not get memory: RAM and the page file are full. Shader compilation uses about 0.5 GB per worker thread.",
            "Agrandis le fichier d'échange Windows (au moins 2 fois la RAM, sur SSD), ferme les programmes lourds, et baisse « compile_threads » dans les réglages de lancement si la compilation des shaders sature la mémoire.",
            "Enlarge the Windows page file (at least twice the RAM, on an SSD), close heavy programs, and lower \"compile_threads\" in the launch settings if shader compilation saturates memory.",
            codeLigne, ligne);
        x.Actions.Add(Act("memoire-virtuelle", "Ouvrir les options de performances", "Open performance options"));
        return x;
    }

    // Arrêt volontaire du jeu : copie hôte de la texture WaterTarget impossible (iGPU choisi ou mémoire juste).
    static CauseDiag WaterTarget(ContexteDiag c)
    {
        int score = 0;
        string codeLigne = null;
        if (c.Code is int k && (uint)k == 0xC0000409) { score += 3; codeLigne = Langue.T("Code de sortie ", "Exit code ") + Hex(k) + " (" + NomCode(k) + ")"; }
        var ligne = Premiere(c, @"WaterTarget|no host copy of the texture");
        if (ligne != null) score += 6;
        if (score < 6) return null;
        var exe = ExeMoteur(c.Runner);
        var x = Cause("watertarget", score + 1, "doc", "docs/troubleshooting-and-crashes.md §1 et §2C ; crates/larp-gpu/src/copyback/buffers.rs",
            "Le jeu s'est arrêté : copie de la texture WaterTarget impossible", "The game stopped: WaterTarget texture copy impossible",
            "Le moteur n'a pas pu créer la copie d'une texture en mémoire. Dans 9 cas sur 10 (portables, ou processeur avec carte graphique intégrée), Windows a fait tourner larp.exe sur la carte intégrée au lieu de la carte dédiée. Sinon : mémoire vidéo juste (cartes de 6 à 8 Go) ou fichier d'échange trop petit.",
            "The engine could not create a copy of a texture in memory. In 9 cases out of 10 (laptops, or CPUs with integrated graphics) Windows ran larp.exe on the integrated GPU instead of the dedicated card. Otherwise: tight video memory (6 to 8 GB cards) or a page file that is too small.",
            "Dans Paramètres Windows > Système > Affichage > Graphiques, ajoute larp.exe (chemin ci-dessous) et choisis « Hautes performances ». Sinon : profil Series S, stream_budget = 2000 ou 2500 dans options.ini, fichier d'échange géré par Windows.",
            "In Windows Settings > System > Display > Graphics, add larp.exe (path below) and choose \"High performance\". Otherwise: Series S profile, stream_budget = 2000 or 2500 in options.ini, Windows-managed page file.",
            codeLigne, ligne, exe != null ? Langue.T("À ajouter : ", "To add: ") + Rapport.Anonymiser(exe) : null);
        x.Actions.Add(Act("graphiques", "Ouvrir les réglages graphiques de Windows", "Open Windows graphics settings"));
        x.Actions.Add(Act("options", "Ouvrir options.ini", "Open options.ini"));
        return x;
    }

    // Décalages d'un plantage dans l'image du jeu (« larp-image-<hash>.dll+0x… ») : table des mainteneurs.
    static readonly Regex RxDecalage = new(@"larp: (?:unhandled|first-chance) exception 0x([0-9a-f]+) at larp-image-([0-9a-f]+)\.dll\+0x([0-9a-f]+)", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static CauseDiag Decalage(ContexteDiag c)
    {
        Match m = null;
        foreach (Match mm in RxDecalage.Matches(c.Plantages)) m = mm;
        if (m == null) return null;
        var off = m.Groups[3].Value.ToLowerInvariant();
        var image = m.Groups[2].Value.ToLowerInvariant();
        string source = "docs/troubleshooting-and-crashes.md §3";
        int score = image == ImageConnue ? 8 : 5;
        var preuve = Court(m.Value);
        string notePortee = image == ImageConnue ? null : Langue.T($"Attention : l'image du jeu ({image}) n'est pas celle pour laquelle ces décalages ont été établis ({ImageConnue}).", $"Warning: the game image ({image}) is not the one these offsets were established for ({ImageConnue}).");
        CauseDiag x;
        switch (off)
        {
            case "3e42541":
            {
                var dir = c.Runner?.DossierDuJeu();
                var f = dir == null ? null : Path.Combine(dir, "data", "ttdb", "graphics", "ttdb_graphics.ttpf");
                string verif = f == null ? null : !File.Exists(f) ? Langue.T("Vérifié : fichier absent (", "Checked: file missing (") + Rapport.Anonymiser(f) + ")"
                    : new FileInfo(f).Length != 34_411_776 ? Langue.T($"Vérifié : le fichier existe mais pèse {new FileInfo(f).Length} octets au lieu de 34 411 776", $"Checked: the file exists but is {new FileInfo(f).Length} bytes instead of 34,411,776")
                    : Langue.T("Le fichier est présent et a la bonne taille : cette cause est peu probable.", "The file is present and has the right size: this cause is unlikely.");
                if (verif != null && verif.StartsWith(Langue.T("Le fichier est présent", "The file is present"), StringComparison.Ordinal)) score -= 4;
                x = Cause("decalage-3e42541", score, "doc", source,
                    "Fichier du jeu manquant : ttdb_graphics.ttpf", "Game file missing: ttdb_graphics.ttpf",
                    "Quelques secondes après l'écran titre, le jeu cherche une texture dans data\\ttdb\\graphics\\ttdb_graphics.ttpf (34 411 776 octets). Certaines copies incomplètes du jeu n'ont que ttdb_peds, ttdb_props et textures_loose, sans le sous-dossier graphics.",
                    "A few seconds after the title screen the game looks up a texture in data\\ttdb\\graphics\\ttdb_graphics.ttpf (34,411,776 bytes). Some incomplete game copies only have ttdb_peds, ttdb_props and textures_loose, without the graphics subfolder.",
                    "Remets ce fichier depuis une copie complète du jeu et vérifie que le dossier du jeu choisi dans le launcher est bien le bon.",
                    "Restore this file from a complete copy of the game and check that the game folder chosen in the launcher is the right one.",
                    preuve, verif, notePortee);
                break;
            }
            case "247af2d":
                x = Cause("decalage-247af2d", score, "doc", source,
                    "Plantage au démarrage : résolution personnalisée", "Startup crash: custom resolution",
                    "Sur les anciennes versions du moteur, changer la résolution de sortie par rapport à celle du profil console (3840x2160 en Series X, 1920x1080 en Series S) fait échouer une vérification interne au démarrage.",
                    "On older engine versions, changing the output resolution away from the console profile's (3840x2160 on Series X, 1920x1080 on Series S) fails an internal check at startup.",
                    "Mets le runner à jour (1440p, 1080p, 936p et 720p sont gérés), ou supprime la ligne resolution = … du fichier settings.ini du jeu pour revenir à la résolution du profil.",
                    "Update the runner (1440p, 1080p, 936p and 720p are supported), or delete the resolution = … line from the game's settings.ini to return to the profile's resolution.",
                    preuve, notePortee);
                x.Actions.Add(Act("reglages-jeu", "Ouvrir settings.ini du jeu", "Open the game's settings.ini"));
                break;
            case "2219650":
            {
                string verif = null;
                try
                {
                    var f = c.Runner?.Fichier("jeu");
                    var kv = f == null ? null : KvIni.Lire(c.Runner.X(f.Chemin));
                    if (kv != null && kv.TryGetValue("upscaler_mode", out var um)) verif = Langue.T("Dans settings.ini : upscaler_mode = ", "In settings.ini: upscaler_mode = ") + um;
                }
                catch { }
                x = Cause("decalage-2219650", score, "doc", source,
                    "Plantage pendant les écrans de démarrage en Series S", "Crash during the boot screens on Series S",
                    "Le profil Series S ne gère pas le mode « natif » (DLAA 1920x1080, upscaler_mode = native).",
                    "The Series S profile does not support the \"native\" mode (1920x1080 DLAA, upscaler_mode = native).",
                    "Dans settings.ini du jeu, mets upscaler_mode = quality (ou performance), ou joue en Series X.",
                    "In the game's settings.ini set upscaler_mode = quality (or performance), or play as Series X.",
                    preuve, verif, notePortee);
                x.Actions.Add(Act("reglages-jeu", "Ouvrir settings.ini du jeu", "Open the game's settings.ini"));
                break;
            }
            case "2237178":
            case "2237320":
                x = Cause("decalage-" + off, score, "doc", source,
                    "Archives du jeu introuvables ou abîmées (appdata0.rpf)", "Game archives missing or damaged (appdata0.rpf)",
                    "Le jeu plante moins d'une seconde après le début : le montage des archives a échoué. appdata0.rpf est absent, abîmé, renommé (par exemple « appdata0 (1).rpf »), ou game_scarlett_master.exe n'est pas dans le même dossier que les .rpf.",
                    "The game crashes within a second of starting: mounting the archives failed. appdata0.rpf is missing, damaged, renamed (for example \"appdata0 (1).rpf\"), or game_scarlett_master.exe is not in the same folder as the .rpf files.",
                    "Garde game_scarlett_master.exe dans le même dossier que appdata0.rpf et les autres .rpf, puis rechoisis le dossier du jeu dans le launcher.",
                    "Keep game_scarlett_master.exe in the same folder as appdata0.rpf and the other .rpf files, then choose the game folder again in the launcher.",
                    preuve, notePortee);
                break;
            case "1ce6e13":
            case "29defb1":
                x = Cause("decalage-" + off, score, "doc", source,
                    "Fichier du jeu tronqué ou vide (.rpf)", "Truncated or empty game file (.rpf)",
                    "Plantage au démarrage ou 1 à 4 minutes après le début du chargement : un fichier .rpf (souvent story000_restofworld.rpf ou levels.rpf) est tronqué ou rempli de zéros, souvent après une copie interrompue, même s'il affiche la bonne taille.",
                    "Crash at startup or 1 to 4 minutes into loading: a .rpf file (often story000_restofworld.rpf or levels.rpf) is truncated or zero-filled, often after an interrupted copy, even if it shows the expected size.",
                    "Vérifie l'intégrité des fichiers du jeu et recopie les .rpf abîmés depuis ta sauvegarde d'origine.",
                    "Verify the game files' integrity and copy the damaged .rpf files again from your original backup.",
                    preuve, notePortee);
                break;
            case "4dcbc9d":
                x = Cause("decalage-4dcbc9d", score, "doc", source,
                    "Plantage 15 secondes après le lancement : sortie audio", "Crash 15 seconds after launch: audio output",
                    "Le jeu n'a pas pu initialiser ta sortie audio par défaut (son spatial Windows) et un bug du jeu bloque alors son mixeur. Corrigé dans le moteur : le jeu continue sans son.",
                    "The game could not set up your default audio output (Windows spatial sound) and a game bug then blocks its mixer. Fixed in the engine: the game keeps running without sound.",
                    "Mets le runner à jour. Au besoin, dans Paramètres > Système > Son > ton appareil > Son spatial, choisis Windows Sonic pour casque une fois (tu peux le remettre sur Désactivé ensuite).",
                    "Update the runner. If needed, in Settings > System > Sound > your device > Spatial sound, pick Windows Sonic for Headphones once (you can set it back to Off afterwards).",
                    preuve, notePortee);
                break;
            case "2215c35":
            case "23cf683":
                x = Cause("decalage-" + off, score, "doc", source,
                    "Gel de 30 secondes puis plantage (chien de garde du jeu)", "30-second freeze then crash (game watchdog)",
                    "Le chien de garde du jeu s'est déclenché : la boucle principale est restée bloquée 30 secondes, en général pendant la première compilation des shaders ou un blocage du disque.",
                    "The game's watchdog fired: the main loop was stuck for 30 seconds, usually during the first shader compilation or a disk stall.",
                    "Relance simplement le jeu : les shaders déjà compilés sont gardés, la compilation reprend où elle en était. Tu peux aussi lancer « Préparer les shaders » depuis la page Runners avant de jouer.",
                    "Simply start the game again: shaders already compiled are kept and compilation resumes where it stopped. You can also run \"Prepare shaders\" from the Runners page before playing.",
                    preuve, notePortee);
                x.Actions.Add(Act("shaders", "Préparer les shaders", "Prepare shaders"));
                break;
            case "2279daa":
                x = Cause("decalage-2279daa", score - 1, "doc", "ticket larpcity/larp#1523 (ouvert au moment de l'écriture ; #1483 lié)",
                    "Arrêt du jeu par une vérification interne, cause encore inconnue", "Game stopped by an internal check, cause still unknown",
                    "Le jeu s'arrête sur une vérification interne (point d'arrêt 0x80000003) au même endroit, souvent 10 à 20 minutes après le début de la partie. Les mainteneurs ne l'ont pas encore expliqué : la piste suivie est une incohérence entre la copie en mémoire et celle de la carte graphique (avertissements « larp_gpu::regions » dans play.log). Ce n'est pas le chien de garde de 30 secondes.",
                    "The game stops on an internal check (breakpoint 0x80000003) at the same place, often 10 to 20 minutes into play. The maintainers have not explained it yet: the lead being followed is a mismatch between the in-memory copy and the graphics card's copy (\"larp_gpu::regions\" warnings in play.log). It is not the 30-second watchdog.",
                    "Aucun correctif connu. Mets le runner à jour, relance le jeu, et si ça se reproduit crée un rapport : les journaux complets aident les développeurs.",
                    "No known fix. Update the runner, start the game again, and if it happens again create a report: the full logs help the developers.",
                    preuve, Premiere(c, @"larp_gpu::regions"), notePortee);
                x.Actions.Add(Act("tickets", "Voir le ticket de suivi", "See the tracking issue", "1523"));
                break;
            default:
                return null;
        }
        return x;
    }

    // Le compilateur de pilote AMD (amdxc64.dll) plante pendant la compilation des shaders.
    static CauseDiag AmdCompilateur(ContexteDiag c)
    {
        var ligne = Premiere(c, @"amdxc64\.dll");
        if (ligne == null || !c.Plantage) return null;
        var x = Cause("amd-compilateur", 8, "doc", "docs/troubleshooting-and-crashes.md §2B",
            "Le compilateur du pilote AMD a planté", "The AMD driver's compiler crashed",
            "amdxc64.dll (le compilateur de shaders du pilote AMD) a eu une violation d'accès sur des cartes RDNA 3 ou 4 (RX 9060 XT, 9070, 9070 XT) pendant la compilation de shaders.",
            "amdxc64.dll (the AMD driver's shader compiler) hit an access violation on RDNA 3 or 4 cards (RX 9060 XT, 9070, 9070 XT) while compiling shaders.",
            "Installe la dernière version « AMD Radeon » (pré-version Test) du runner, supprime TOUT le dossier cache (sinon d'anciens shaders corrigés restent utilisés), puis relance en Series S.",
            "Install the latest \"AMD Radeon\" (Test pre-release) build of the runner, delete the WHOLE cache folder (otherwise old, fixed shaders are still used), then start as Series S.",
            ligne);
        x.Actions.Add(Act("dossier-cache", "Ouvrir le dossier du cache", "Open the cache folder"));
        x.Actions.Add(Act("versions", "Voir les versions du runner", "See the runner's releases"));
        return x;
    }

    // Carte sans mesh shaders / modèle de shader 6.6, ou aucune carte avec les barrières améliorées.
    static CauseDiag GpuNonSupporte(ContexteDiag c)
    {
        var mesh = Premiere(c, @"host device: mesh shaders supported=false|host GPU has no mesh shaders");
        var passe = Premiere(c, @"host device: skipping adapter");
        var choisi = Premiere(c, @"selected high-performance adapter");
        if (mesh == null && (passe == null || choisi != null)) return null;
        var x = Cause("gpu-non-supporte", c.Plantage ? 8 : 4, "code", "crates/larp-gpu/src/host.rs et pipeline/host.rs ; docs : GTX 10 / cartes sans DXR",
            "Carte graphique non prise en charge", "Unsupported graphics card",
            "Le moteur a besoin de DirectX 12 Ultimate : modèle de shader 6.6, mesh shaders, ray tracing et barrières améliorées. " + (mesh != null ? "Ta carte n'a pas les mesh shaders ou le modèle 6.6 (GTX 10 et 16, cartes plus anciennes) : la géométrie manque ou des zones restent noires." : "Aucune carte de l'ordinateur n'a pu être utilisée par le moteur."),
            "The engine needs DirectX 12 Ultimate: shader model 6.6, mesh shaders, ray tracing and enhanced barriers. " + (mesh != null ? "Your card has no mesh shaders or shader model 6.6 (GTX 10 and 16 series, older cards): geometry is missing or areas stay black." : "No card in the computer could be used by the engine."),
            "Ni la réinstallation du jeu ni la suppression du cache n'ajoutent ces fonctions. Mets à jour le pilote ; si la carte est trop ancienne, le jeu ne peut pas tourner correctement avec ce moteur.",
            "Neither reinstalling the game nor clearing the cache adds these features. Update the driver; if the card is too old, the game cannot run properly with this engine.",
            mesh ?? passe);
        return x;
    }

    // Mémoire vidéo presque pleine juste avant l'arrêt (dernière ligne « card memory » du journal).
    static CauseDiag VramPleine(ContexteDiag c)
    {
        if (!c.Plantage) return null;
        var m = Regex.Matches(c.Journal, @"the card's own in use (\d+) MB of a budget of (\d+) MB");
        if (m.Count == 0) return null;
        var d = m[^1];
        double utilisee = double.Parse(d.Groups[1].Value, CultureInfo.InvariantCulture), budget = double.Parse(d.Groups[2].Value, CultureInfo.InvariantCulture);
        if (budget <= 0 || utilisee / budget < 0.92) return null;
        int vram = c.VramMo is int v ? v : (int)budget;
        string conseil = vram <= 6800 ? "1500" : vram <= 8800 ? "2000" : "3000";
        var x = Cause("vram-pleine", 5, "hypo", "journal (lignes « card memory ») ; docs/setup-and-quickstart.md (valeurs stream_budget par taille de mémoire)",
            "Mémoire vidéo presque pleine avant l'arrêt", "Video memory almost full before the stop",
            $"La dernière mesure du journal montre la carte à {utilisee:0} Mo utilisés sur un budget de {budget:0} Mo ({utilisee / budget * 100:0} %). Une mémoire vidéo saturée provoque des blocages pendant le chargement du monde et peut finir par un arrêt. Ce lien de cause reste une hypothèse.",
            $"The log's last measurement shows the card at {utilisee:0} MB used out of a budget of {budget:0} MB ({utilisee / budget * 100:0}%). Saturated video memory causes stalls while the world streams in and can end in a stop. This cause-and-effect link remains a hypothesis.",
            $"Dans options.ini, mets stream_budget = {conseil} (valeur conseillée pour {vram / 1024.0:0.#} Go), baisse le détail des textures, joue en Series S et ferme les programmes qui utilisent la carte (navigateur, Wallpaper Engine, surcouches).",
            $"In options.ini set stream_budget = {conseil} (suggested for {vram / 1024.0:0.#} GB), lower texture detail, play as Series S and close programs that use the card (browser, Wallpaper Engine, overlays).",
            Court(Derniere(c, @"the card's own in use")));
        x.Actions.Add(Act("options", "Ouvrir options.ini", "Open options.ini"));
        return x;
    }

    // Le cache de shaders n'a pas pu être ouvert ou écrit (disque plein, antivirus, dossier abîmé).
    static CauseDiag CacheShaders(ContexteDiag c)
    {
        var ouvert = Premiere(c, @"shader cache: cannot be opened");
        var ecrit = Premiere(c, @"pipeline blobs: an entry was not written|pipeline creations: the list for the next start is not saved");
        if (ouvert == null && ecrit == null) return null;
        var x = Cause("cache-shaders", c.Plantage ? 6 : 3, ouvert != null || ecrit != null ? "code" : "hypo",
            "crates/larp-gpu/src/shader_cache.rs et pipeline/blobs.rs (avertissements)",
            "Le cache de shaders est illisible ou ne peut pas être écrit", "The shader cache is unreadable or cannot be written",
            "Le moteur n'a pas pu ouvrir ou écrire son cache de shaders : disque plein, dossier protégé par un antivirus, ou fichiers abîmés par un arrêt brutal. Sans cache, tous les shaders sont refaits à chaque lancement (long, avec des saccades).",
            "The engine could not open or write its shader cache: full disk, a folder protected by an antivirus, or files damaged by an abrupt stop. Without a cache, all shaders are rebuilt at every launch (long, with stutter).",
            "Libère de la place sur le disque du cache, ajoute le dossier du runner aux exclusions de l'antivirus, puis (si le problème persiste) vide les shaders compilés : ils sont refaits au prochain lancement. La liste des pipelines connus est conservée.",
            "Free space on the cache disk, add the runner's folder to your antivirus exclusions, then (if the problem persists) clear the compiled shaders: they are rebuilt at the next launch. The list of known pipelines is kept.",
            ouvert, ecrit);
        x.Actions.Add(Act("dossier-cache", "Ouvrir le dossier du cache", "Open the cache folder"));
        x.Actions.Add(Act("vider-blobs", "Vider les shaders compilés", "Clear the compiled shaders", null, false,
            "Supprime les shaders compilés du dossier cache\\pipelines (les dossiers blobs-*). Ils seront recompilés au prochain lancement (quelques minutes). Ta sauvegarde et tes réglages ne sont pas touchés.",
            "Deletes the compiled shaders from the cache\\pipelines folder (the blobs-* folders). They will be recompiled at the next launch (a few minutes). Your save and settings are not touched."));
        return x;
    }

    // « Impossible de sauvegarder : vérifie la mémoire de la console » : message du jeu, sans plantage (tickets #1224, #3797).
    static CauseDiag SauvegardeMemoire(ContexteDiag c)
    {
        var ligne = Premiere(c, @"game save: failed|title memory: the title asked how much it uses");
        if (ligne == null) return null;
        var x = Cause("sauvegarde-memoire", 3, "hypo", "tickets larpcity/larp#1224 (corrigé en 1.1.12) et #3797 (ouvert) ; ces lignes de journal viennent d'un commentaire du ticket, elles ne sont pas dans le code 1.2.3",
            "Sauvegarde impossible : « Vérifie la mémoire de la console »", "Save impossible: \"Check the console memory\"",
            "Le jeu affiche « Autosave failed / Could not save the game. Check the console memory » alors que le PC a de la mémoire libre : le moteur lui annonce une mémoire utilisée trop grande, donc il croit manquer de place pour sauvegarder. Corrigé une fois (ticket #1224), revenu avec la version 1.2.4 (ticket #3797, ouvert).",
            "The game shows \"Autosave failed / Could not save the game. Check the console memory\" although the PC has free memory: the engine tells it that too much memory is in use, so it thinks it has no room to save. Fixed once (issue #1224), back with version 1.2.4 (issue #3797, open).",
            "Mets le runner à jour. En attendant, redémarre le jeu avant une longue partie et sauvegarde manuellement dans un nouvel emplacement, en vérifiant qu'il apparaît encore après redémarrage.",
            "Update the runner. Meanwhile restart the game before a long session and save manually to a new slot, checking that it is still listed after a restart.",
            ligne);
        x.Actions.Add(Act("tickets", "Voir le ticket de suivi", "See the tracking issue", "3797"));
        return x;
    }

    // ------------------------------------------------------------------ session terminée
    static string IdSession(string debut, string runner)
    {
        DateTime.TryParse(debut, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var d);
        return $"{d:yyyyMMdd-HHmmss}-{Dossiers.Nom(runner)}";
    }

    // Appelé par Suivi à la fin d'une partie : code de sortie, cause probable, copie des journaux.
    public static void Annoter(Manifeste r, Session s, Process lanceur, long crashDepuis)
    {
        int? code = CodeSortie(lanceur);
        s.CodeSortie = code;
        if (!s.Plantage && CodeAnormal(code))
        {
            s.Plantage = true;
            s.PlantageExtrait ??= Langue.T($"Le jeu s'est arrêté avec le code {Hex(code.Value)}.", $"The game stopped with exit code {Hex(code.Value)}.");
        }
        if (!s.Plantage) return;

        var c = Construire(r, code, crashDepuis);
        var res = Evaluer(c);
        s.Cause = res.Causes.FirstOrDefault(x => x.Id != "inconnue")?.Titre;
        var id = IdSession(s.Debut, r.Id);
        s.Diagnostic = id;
        try
        {
            var d = Path.Combine(Dossier, id);
            Directory.CreateDirectory(d);
            File.WriteAllText(Path.Combine(d, "play.log"), DernieresLignes(c.Journal, 4000), Json.Utf8);
            File.WriteAllText(Path.Combine(d, "crashes.log"), DernieresLignes(c.Plantages, 600), Json.Utf8);
            Json.Ecrire(Path.Combine(d, "meta.json"), new MetaDiag { Code = code, Runner = r.Id, Debut = s.Debut });
            foreach (var vieux in new DirectoryInfo(Dossier).GetDirectories().OrderByDescending(x => x.LastWriteTimeUtc).Skip(8))
                try { vieux.Delete(true); } catch { }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "copie des journaux du diagnostic"); }
    }

    // Diagnostic à la demande : celui d'une session enregistrée (id), sinon les journaux actuels du runner.
    public static ResultatDiag Lire(Hote h, string runnerId, string id)
    {
        if (!string.IsNullOrEmpty(id))
        {
            var d = Path.Combine(Dossier, Dossiers.Nom(id));
            var meta = Json.Lire<MetaDiag>(Path.Combine(d, "meta.json"));
            if (meta != null && File.Exists(Path.Combine(d, "play.log")))
            {
                var r0 = h.Runners.FirstOrDefault(x => x.Id == meta.Runner) ?? h.Runner(runnerId);
                var c0 = Construire(r0, meta.Code, null, File.ReadAllText(Path.Combine(d, "play.log"), Json.Utf8),
                    File.Exists(Path.Combine(d, "crashes.log")) ? File.ReadAllText(Path.Combine(d, "crashes.log"), Json.Utf8) : "");
                var res0 = Evaluer(c0);
                res0.Id = id;
                res0.SurSession = true;
                return res0;
            }
        }
        var r = h.Runner(runnerId);
        int? code = null;
        var der = Sessions.Derniere();
        try
        {
            if (der != null && der.Runner == r.Id && DateTime.TryParse(der.Fin, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fin)
                && File.GetLastWriteTime(r.X(r.CheminJournal)) < fin.AddMinutes(5))
                code = der.CodeSortie;
        }
        catch { }
        var c = Construire(r, code, null);
        var res = Evaluer(c);
        res.Id = null;
        return res;
    }

    // Commande de vérification sans interface : analyse un fichier journal donné.
    public static ResultatDiag AnalyserFichier(Hote h, string journal, string plantages, int? code, string runnerId, string fabricant, int? vramMo)
    {
        Manifeste r = null;
        if (!string.IsNullOrEmpty(runnerId)) r = h.Runners.FirstOrDefault(x => x.Id == runnerId);
        var c = Construire(r, code, null,
            File.Exists(journal ?? "") ? File.ReadAllText(journal, Json.Utf8) : "",
            File.Exists(plantages ?? "") ? File.ReadAllText(plantages, Json.Utf8) : "");
        if (!string.IsNullOrEmpty(fabricant)) c.Fabricant = fabricant;
        if (vramMo != null) c.VramMo = vramMo;
        return Evaluer(c);
    }
}
