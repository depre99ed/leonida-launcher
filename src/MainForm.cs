using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace Leonida;

// La fenêtre : sans bordure, l'interface (ui\) est affichée par WebView2.
sealed class MainForm : Form
{
    public static string Titre => Marque.Nom;

    readonly Hote hote = new();
    readonly WebView2 web = new();
    readonly bool debug;
    readonly string dossierCapture;
    bool demarre;

    public MainForm(bool debug, string dossierCapture)
    {
        this.debug = debug;
        this.dossierCapture = dossierCapture;
        Text = Titre;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Dpi;
        AutoScaleDimensions = new SizeF(96f, 96f);
        ClientSize = new Size(1280, 720);
        BackColor = Color.FromArgb(11, 11, 12);
        MaximizeBox = false;
        web.Dock = DockStyle.Fill;
        web.DefaultBackgroundColor = BackColor;
        Controls.Add(web);

        if (dossierCapture != null)
        {
            // Capture d'écran sans gêner : fenêtre hors de l'écran, jamais activée.
            StartPosition = FormStartPosition.Manual;
            Location = new Point(-4000, -4000);
            ShowInTaskbar = false;
        }

        hote.Emettre = Evenement;
        hote.SurFil = a => { if (IsDisposed) return; if (InvokeRequired) BeginInvoke(a); else a(); };
        ChargerIcone();
    }

    protected override bool ShowWithoutActivation => dossierCapture != null;

    // Fermer pendant un test : le test s'arrête proprement (jeu fermé, résultats partiels gardés).
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (hote.Banc.Actif)
        {
            hote.Banc.Annuler();
            try { hote.Banc.Tache?.Wait(TimeSpan.FromSeconds(30)); } catch { }
        }
        base.OnFormClosing(e);
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x20000;        // réduction depuis la barre des tâches (l'ombre vient de DWM, voir Natif)
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Natif.HabillerFenetre(Handle);
    }

    void ChargerIcone()
    {
        try
        {
            // Icône « VI » détourée (faite à l'installation à partir de l'écran titre du jeu, gardée en local).
            var vi = Marque.Icone;
            if (File.Exists(vi)) { Icon = new Icon(vi); return; }
            var d = hote.DossierJeu();
            var png = d == null ? null : Path.Combine(d, "xbs_logo_150.png");
            if (png == null || !File.Exists(png)) return;
            using var source = new Bitmap(png);
            using var petit = new Bitmap(source, new Size(64, 64));
            Icon = Icon.FromHandle(petit.GetHicon());
        }
        catch { }
    }

    protected override async void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        try { await InitialiserWeb(); }
        catch (Exception ex)
        {
            Journal.Ecrire(ex, "WebView2");
            if (dossierCapture == null)
                MessageBox.Show(this, Langue.T("L'affichage n'a pas pu démarrer (WebView2).", "The display could not start (WebView2).") + "\n\n" + ex.Message, Titre, MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    async Task InitialiserWeb()
    {
        var args = dossierCapture != null ? "--disable-features=CalculateNativeWinOcclusion --disable-backgrounding-occluded-windows" : null;
        var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(Dossiers.Donnees, "webview2"), new CoreWebView2EnvironmentOptions(args));
        await web.EnsureCoreWebView2Async(env);
        var cw = web.CoreWebView2;
        var s = cw.Settings;
        s.AreDefaultContextMenusEnabled = debug;
        s.AreDevToolsEnabled = debug;
        s.AreBrowserAcceleratorKeysEnabled = debug;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsSwipeNavigationEnabled = false;
        s.IsGeneralAutofillEnabled = false;
        s.IsPasswordAutosaveEnabled = false;
        s.IsNonClientRegionSupportEnabled = true;
        cw.SetVirtualHostNameToFolderMapping("app.launcher", Dossiers.Ui, CoreWebView2HostResourceAccessKind.Deny);
        cw.AddWebResourceRequestedFilter("https://media.launcher/*", CoreWebView2WebResourceContext.All);
        cw.WebResourceRequested += ServirMedia;
        cw.WebMessageReceived += RecevoirMessage;
        cw.NewWindowRequested += (_, a) => a.Handled = true;
        cw.NavigationStarting += (_, a) =>
        {
            if (!a.Uri.StartsWith("https://app.launcher/", StringComparison.OrdinalIgnoreCase)) a.Cancel = true;
        };
        cw.Navigate("https://app.launcher/index.html");
    }

    // Images du jeu lues dans le dossier du jeu de l'utilisateur, jamais copiées.
    void ServirMedia(object sender, CoreWebView2WebResourceRequestedEventArgs e)
    {
        var cw = web.CoreWebView2;
        try
        {
            var nom = Uri.UnescapeDataString(new Uri(e.Request.Uri).AbsolutePath.TrimStart('/'));
            // Images d'un test : tests/<id>/captures/<fichier>.jpg ou tests/<id>/recap.png
            var t = System.Text.RegularExpressions.Regex.Match(nom, @"^tests/(\d{8}-\d{6})/((?:captures/)?[\w.-]+\.(jpg|png))$");
            if (t.Success)
            {
                var f = Path.Combine(Banc.CheminTest(t.Groups[1].Value), t.Groups[2].Value.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(f))
                {
                    var flux = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                    var type = t.Groups[3].Value == "png" ? "png" : "jpeg";
                    e.Response = cw.Environment.CreateWebResourceResponse(flux, 200, "OK", "Content-Type: image/" + type + "\r\nCache-Control: no-cache");
                    return;
                }
            }
            if (nom.StartsWith("sauvegardes/", StringComparison.Ordinal) && hote.CheminVignette(nom) is string vignette && File.Exists(vignette))
            {
                var flux = new FileStream(vignette, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                e.Response = cw.Environment.CreateWebResourceResponse(flux, 200, "OK", "Content-Type: image/jpeg\r\nCache-Control: max-age=3600");
                return;
            }
            var dossier = hote.DossierJeu();
            string fichier = dossier == null ? null : nom switch
            {
                "fond.png" => Path.Combine(dossier, "xbs_splash.png"),
                "logo.png" => Path.Combine(dossier, "xbs_logo_480.png"),
                _ => null,
            };
            if (fichier != null && File.Exists(fichier))
            {
                var flux = new FileStream(fichier, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                e.Response = cw.Environment.CreateWebResourceResponse(flux, 200, "OK", "Content-Type: image/png\r\nCache-Control: max-age=86400");
                return;
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "media"); }
        e.Response = cw.Environment.CreateWebResourceResponse(null, 404, "Not Found", "");
    }

    void Envoyer(object o)
    {
        try { web.CoreWebView2?.PostWebMessageAsJson(JsonSerializer.Serialize(o, Json.Compact)); }
        catch (Exception ex) { Journal.Ecrire(ex, "envoi"); }
    }

    public void Evenement(string ev, object data)
    {
        if (IsDisposed) return;
        if (InvokeRequired) { BeginInvoke(() => Evenement(ev, data)); return; }
        Envoyer(new { ev, data });
    }

    async void RecevoirMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        JsonNode msg;
        try { msg = JsonNode.Parse(e.WebMessageAsJson); } catch { return; }
        int id = Json.I(msg, "id", 0);
        var m = Json.S(msg, "m");
        var p = msg?["p"];
        try
        {
            var r = await Executer(m, p);
            Envoyer(new { id, ok = true, r });
        }
        catch (Exception ex)
        {
            Journal.Ecrire(ex, m);
            Envoyer(new { id, ok = false, err = ex.Message });
        }
    }

    async Task<object> Executer(string m, JsonNode p)
    {
        switch (m)
        {
            case "init":
                if (!demarre)
                {
                    demarre = true;
                    hote.Suivi.Demarrer();
                    _ = hote.VerifierMaj(false);
                    _ = hote.VerifierLauncher(false);
                    if (dossierCapture != null) _ = Capturer();
                }
                return hote.Init();
            case "fenetre.reduire": WindowState = FormWindowState.Minimized; return null;
            case "fenetre.fermer": Close(); return null;
            case "fenetre.deplacer":
                Natif.ReleaseCapture();
                Natif.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
                return null;
            case "maj.verifier": await hote.VerifierMaj(true); return hote.Init();
            case "runners.detecter": return Detecter();
            case "runners.choisirFichier": return ChoisirFichierRunner();
            case "jeu.parcourir": return ParcourirJeu();
            case "presets.exporter": return Exporter(p);
            case "presets.importer": return Importer(p);
            case "tests.copierRecap":
            {
                var id = Json.S(p, "id");
                var dossierTest = Banc.CheminTest(id);
                var chemin = Path.Combine(dossierTest, Json.S(p, "quel") == "complet" ? "recap-complet.png" : "recap.png");
                // Test d'une version d'avant les deux images (en anglais) : on les refait depuis ses mesures.
                if (!File.Exists(Path.Combine(dossierTest, "recap-complet.png"))) Recap.Fabriquer(Banc.Lire(id), dossierTest);
                using var img = Image.FromFile(chemin);
                Clipboard.SetImage(img);
                return null;
            }
        }
        return await hote.ExecuterAsync(m, p);
    }

    // Fichier d'un runner : une archive (installée par le launcher) ou un programme (reconnu sur place).
    object ChoisirFichierRunner()
    {
        using var dlg = new OpenFileDialog
        {
            Title = Langue.T("Choisir le runner", "Choose the runner"),
            Filter = Langue.T("Runner (archive ou programme)|*.zip;*.7z;*.rar;*.exe|Tous les fichiers|*.*", "Runner (archive or program)|*.zip;*.7z;*.rar;*.exe|All files|*.*"),
            CheckFileExists = true,
            InitialDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        if (dlg.FileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return new { programme = DetecterExe(dlg.FileName) };
        return new { archive = dlg.FileName, nom = Path.GetFileNameWithoutExtension(dlg.FileName) };
    }

    object ParcourirJeu()
    {
        using var dlg = new FolderBrowserDialog { Description = Langue.T("Dossier du jeu (celui qui contient game_scarlett_master.exe)", "Game folder (the one that contains game_scarlett_master.exe)"), UseDescriptionForTitle = true };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        return hote.ChoisirJeu(dlg.SelectedPath);
    }

    object Detecter()
    {
        using var dlg = new OpenFileDialog
        {
            Title = Langue.T("Choisir le programme du runner", "Choose the runner program"),
            Filter = Langue.T("Programmes (*.exe)|*.exe", "Programs (*.exe)|*.exe"),
            CheckFileExists = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        return DetecterExe(dlg.FileName);
    }

    static object DetecterExe(string exe)
    {
        var (proposition, typeTexte) = Detection.Analyser(exe);
        var copie = Registre.Copie(proposition);
        copie.Completer();
        return new
        {
            proposition,
            typeTexte,
            nom = proposition.Nom,
            version = copie.VersionLue(),
            exe,
            arguments = proposition.Arguments,
            larp = proposition.EstLarp,
        };
    }

    object Exporter(JsonNode p)
    {
        var r = hote.Runner(Json.S(p, "runner"));
        var id = Json.S(p, "id");
        using var dlg = new SaveFileDialog
        {
            Title = Langue.T("Exporter la config", "Export the config"),
            Filter = Langue.T("Config de réglages (*.ini)|*.ini", "Settings config (*.ini)|*.ini"),
            FileName = Presets.NomPourFichier(r, hote.FicheDe(r), id),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        Presets.Exporter(r, hote.FicheDe(r), id, dlg.FileName);
        return dlg.FileName;
    }

    object Importer(JsonNode p)
    {
        var r = hote.Runner(Json.S(p, "runner"));
        using var dlg = new OpenFileDialog
        {
            Title = Langue.T("Importer une config", "Import a config"),
            Filter = Langue.T("Config de réglages (*.ini)|*.ini", "Settings config (*.ini)|*.ini"),
            CheckFileExists = true,
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return null;
        return Presets.Importer(r, dlg.FileName);
    }

    // --capture <dossier> : photographie chaque écran puis ferme (vérification visuelle).
    async Task Capturer()
    {
        try
        {
            Directory.CreateDirectory(dossierCapture);
            await Task.Delay(2500);
            foreach (var vue in new[] { "accueil", "reglages", "reglages:lancement", "reglages:avance", "reglages:historique", "presets", "tests", "runners" })
            {
                await web.CoreWebView2.ExecuteScriptAsync($"window.allerA && window.allerA('{vue}')");
                await Task.Delay(1200);
                using var fs = File.Create(Path.Combine(dossierCapture, vue.Replace(':', '-') + ".png"));
                await web.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, fs);
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "capture"); }
        Close();
    }
}
