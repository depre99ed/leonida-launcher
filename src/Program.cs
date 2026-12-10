namespace Leonida;

static class Program
{
    [STAThread]
    static void Main(string[] args)
    {
        int i = Array.IndexOf(args, "--exporter");
        if (i >= 0 && i + 1 < args.Length)
        {
            new Hote().Exporter(args[i + 1]);
            return;
        }

        // --verifier <commande> <paramètre JSON> <fichier de sortie> : exécute une commande du launcher
        // sans fenêtre et écrit sa réponse (vérification : runners.resoudre, jeu.chercher…).
        int v = Array.IndexOf(args, "--verifier");
        if (v >= 0 && v + 3 < args.Length)
        {
            object r;
            try { r = new Hote().ExecuterAsync(args[v + 1], System.Text.Json.Nodes.JsonNode.Parse(args[v + 2])).GetAwaiter().GetResult(); }
            catch (Exception ex) { r = new { erreur = ex.Message }; }
            File.WriteAllText(args[v + 3], System.Text.Json.JsonSerializer.Serialize(r, Json.Options), Json.Utf8);
            return;
        }

        // --rejuger <id> : recalcule le verdict et l'image récap d'un test fini (mesures inchangées).
        int rj = Array.IndexOf(args, "--rejuger");
        if (rj >= 0 && rj + 1 < args.Length)
        {
            try { new Hote().Banc.Rejuger(args[rj + 1]); }
            catch (Exception ex) { Journal.Ecrire(ex, "rejuger"); }
            return;
        }

        // --preparer-sauvegarde <données source> <départ> <dossier de sortie> [racine des sauvegardes gardées] :
        // copie les données puis ne garde que la sauvegarde de départ choisie (vérification, sans lancer le jeu).
        int ps = Array.IndexOf(args, "--preparer-sauvegarde");
        if (ps >= 0 && ps + 3 < args.Length)
        {
            try
            {
                var sortie = args[ps + 3];
                var source = args[ps + 1];
                if (args[ps + 2].StartsWith("garder:", StringComparison.Ordinal))      // garder:<emp:…>|<nom>
                {
                    var morceaux = args[ps + 2][7..].Split('|', 2);
                    Directory.CreateDirectory(sortie);
                    var res = Depart.GarderEmplacement(source, morceaux[0], morceaux[1], "essai", ps + 4 < args.Length ? args[ps + 4] : null);
                    File.WriteAllText(Path.Combine(sortie, "depart.txt"), System.Text.Json.JsonSerializer.Serialize(res), Json.Utf8);
                    return;
                }
                foreach (var d in Directory.GetDirectories(source, "*", SearchOption.AllDirectories)) Directory.CreateDirectory(Path.Combine(sortie, Path.GetRelativePath(source, d)));
                Directory.CreateDirectory(sortie);
                foreach (var f in Directory.GetFiles(source, "*", SearchOption.AllDirectories)) File.Copy(f, Path.Combine(sortie, Path.GetRelativePath(source, f)), true);
                var nom = Depart.Appliquer(sortie, args[ps + 2], ps + 4 < args.Length ? args[ps + 4] : null);
                File.WriteAllText(Path.Combine(sortie, "depart.txt"), "départ : " + (nom ?? "la plus récente"), Json.Utf8);
            }
            catch (Exception ex) { File.WriteAllText(Path.Combine(args[ps + 3], "depart.txt"), "ERREUR : " + ex.Message, Json.Utf8); }
            return;
        }

        // --test <plan.json> : lance un test automatique sans fenêtre et attend sa fin (vérification).
        int t = Array.IndexOf(args, "--test");
        if (t >= 0 && t + 1 < args.Length)
        {
            TestSansFenetre(args[t + 1]);
            return;
        }

        // --remplacer-runner <installation> <nouveau> <sortie> : échange des fichiers d'un runner (vérification sur des dossiers factices).
        int rr = Array.IndexOf(args, "--remplacer-runner");
        if (rr >= 0 && rr + 3 < args.Length)
        {
            string resultat;
            try { resultat = "remplacés : " + Remplacement.Runner(args[rr + 1], args[rr + 2], null, rr + 4 < args.Length && args[rr + 4] == "generique"); }
            catch (Exception ex) { resultat = "ERREUR : " + ex.Message; Environment.ExitCode = 1; }
            File.WriteAllText(args[rr + 3], resultat, Json.Utf8);
            return;
        }

        // --detecter <dossier> <sortie> : archives internes, dépôt du code source et programme reconnus (vérification de l'import).
        int dt = Array.IndexOf(args, "--detecter");
        if (dt >= 0 && dt + 2 < args.Length)
        {
            string r;
            try
            {
                Installation.DeballerArchivesInternes(args[dt + 1]);
                var depot = Installation.DepotDuSource(args[dt + 1]);
                r = "dépôt du source : " + (depot ?? "aucun") + "\n";
                if (Installation.ContientProgramme(args[dt + 1])) { var (m, txt) = Installation.Reconnaitre(args[dt + 1], "essai", null); r += $"programme : {m.Exe ?? m.Installation} ({m.Type})\n{txt}"; }
                else r += "aucun programme";
            }
            catch (Exception ex) { r = "ERREUR : " + ex.Message; }
            File.WriteAllText(args[dt + 2], r, Json.Utf8);
            return;
        }

        // --versions <sortie> <a> <b> ... : pour chaque paire, « a » est-elle plus récente que « b » ? (vérification de Versions)
        int vs = Array.IndexOf(args, "--versions");
        if (vs >= 0 && vs + 1 < args.Length)
        {
            var lignes = new List<string>();
            for (int k = vs + 2; k + 1 < args.Length; k += 2)
                lignes.Add($"{args[k]} > {args[k + 1]} : {Versions.PlusRecente(Versions.Extraire(args[k]), Versions.Extraire(args[k + 1]))} (extrait : {Versions.Extraire(args[k])})");
            File.WriteAllLines(args[vs + 1], lignes, Json.Utf8);
            return;
        }

        // --script-maj <pid> <app> <racine> <exe> <temp> <garderMarque 0|1> <sortie> : écrit le script de mise à jour du launcher (vérification).
        int sm = Array.IndexOf(args, "--script-maj");
        if (sm >= 0 && sm + 7 < args.Length)
        {
            File.WriteAllText(args[sm + 7], Remplacement.ScriptLauncher(int.Parse(args[sm + 1]), args[sm + 2], args[sm + 3], args[sm + 4], args[sm + 5], args[sm + 6] == "1", new string[0]), System.Text.Encoding.Default);
            return;
        }

        // Lancé par une ancienne version sous l'ancien nom d'exe : on passe au nouveau.
        if (Heritage.RelancerSousNouveauNom()) return;

        int c = Array.IndexOf(args, "--capture");
        string capture = c >= 0 && c + 1 < args.Length ? args[c + 1] : null;

        using var instance = new Mutex(true, capture == null ? "Leonida-instance" : "Leonida-capture", out bool premier);
        if (!premier)
        {
            var h = Natif.FindWindow(null, MainForm.Titre);
            if (h != IntPtr.Zero)
            {
                if (Natif.IsIconic(h)) Natif.ShowWindow(h, 9);
                Natif.SetForegroundWindow(h);
            }
            return;
        }

        // Même bouton de barre des tâches que le jeu (voir BarreDesTaches) : avant toute fenêtre.
        BarreDesTaches.DefinirProcessus();
        if (capture == null) Task.Run(() => { BarreDesTaches.ReparerRaccourcis(); Heritage.NettoyerAnciens(); });
        Application.ThreadException += (_, e) => Journal.Ecrire(e.Exception, "interface");
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Journal.Ecrire(e.ExceptionObject as Exception, "fatal");
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm(args.Contains("--debug"), capture));
    }

    static void TestSansFenetre(string cheminPlan)
    {
        var suivi = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(cheminPlan)), "test-suivi.log");
        void Ecrire(string s) { try { File.AppendAllText(suivi, $"[{DateTime.Now:HH:mm:ss}] {s}{Environment.NewLine}", Json.Utf8); } catch { } }
        try
        {
            var h = new Hote();
            string derniere = null;
            h.Emettre = (ev, d) =>
            {
                if (ev != "banc") return;
                var texte = System.Text.Json.JsonSerializer.Serialize(d, Json.Compact);
                var cle = System.Text.RegularExpressions.Regex.Replace(texte, @"\(\d+ s\)|""plus"":\{.*\}", "");
                if (cle != derniere) { derniere = cle; Ecrire(texte); }
            };
            var plan = Json.Lire<PlanTest>(cheminPlan) ?? throw new InvalidDataException("Plan illisible.");
            if (plan.Type == "auto") plan = h.PlanAuto(plan.Sauvegarde);
            h.Banc.Lancer(plan);
            Ecrire("test " + h.Banc.Courant.Id + " lancé");
            h.Banc.Tache.GetAwaiter().GetResult();
            Ecrire("fin : " + h.Banc.Courant?.Etat + " · " + h.Banc.Courant?.Verdict?.Texte);
        }
        catch (Exception ex) { Ecrire("ERREUR " + ex); }
    }
}
