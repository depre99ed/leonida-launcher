// Installateur du launcher. Écrit pour le compilateur C# 5 livré avec Windows
// (C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe) : aucun outil à télécharger.
// L'application à installer est une archive zip intégrée comme ressource « app.zip » ;
// « marque.txt » (ressource) donne le nom, la version et l'éditeur.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Setup
{
    static string Nom = "Launcher", Version = "1.0.0", Editeur = "", Exe = "Leonida.exe", Id = "Launcher";

    [STAThread]
    static void Main(string[] args)
    {
        LireMarque();
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Fenetre());
    }

    static void LireMarque()
    {
        var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("marque.txt");
        if (s == null) return;
        using (var r = new StreamReader(s))
        {
            string l;
            while ((l = r.ReadLine()) != null)
            {
                int i = l.IndexOf('=');
                if (i <= 0) continue;
                var k = l.Substring(0, i).Trim();
                var v = l.Substring(i + 1).Trim();
                if (k == "nom") Nom = v;
                else if (k == "version") Version = v;
                else if (k == "editeur") Editeur = v;
                else if (k == "exe") Exe = v;
                else if (k == "id") Id = v;
            }
        }
    }

    static bool Fr { get { return Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName == "fr"; } }
    static string T(string fr, string en) { return Fr ? fr : en; }

    sealed class Fenetre : Form
    {
        readonly TextBox dossier = new TextBox();
        readonly CheckBox bureau = new CheckBox();
        readonly Button installer = new Button(), parcourir = new Button();
        readonly ProgressBar barre = new ProgressBar();
        readonly Label etat = new Label();
        string cible;

        public Fenetre()
        {
            Text = T("Installer ", "Install ") + Nom;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(520, 250);
            Font = new Font("Segoe UI", 9.5f);
            BackColor = Color.FromArgb(18, 18, 20);
            ForeColor = Color.FromArgb(240, 240, 242);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            var titre = new Label { Text = Nom + " " + Version, Font = new Font("Segoe UI Semibold", 16f), AutoSize = true, Location = new Point(24, 20) };
            var sous = new Label
            {
                Text = T("Les fichiers du jeu ne sont pas fournis : le launcher cherche ceux que tu as déjà.",
                         "Game files are not included: the launcher finds the ones you already have."),
                AutoSize = false, Size = new Size(470, 20), Location = new Point(26, 58), ForeColor = Color.FromArgb(160, 160, 168),
            };
            var lib = new Label { Text = T("Dossier d'installation", "Install folder"), AutoSize = true, Location = new Point(24, 96) };
            dossier.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Nom);
            dossier.Location = new Point(26, 118);
            dossier.Size = new Size(376, 26);
            dossier.BackColor = Color.FromArgb(34, 34, 38);
            dossier.ForeColor = ForeColor;
            dossier.BorderStyle = BorderStyle.FixedSingle;
            parcourir.Text = T("Parcourir…", "Browse…");
            parcourir.Location = new Point(410, 116);
            parcourir.Size = new Size(86, 28);
            Bouton(parcourir, false);
            parcourir.Click += delegate
            {
                using (var d = new FolderBrowserDialog { SelectedPath = dossier.Text })
                    if (d.ShowDialog(this) == DialogResult.OK) dossier.Text = Path.Combine(d.SelectedPath, Nom);
            };
            bureau.Text = T("Raccourci sur le Bureau", "Desktop shortcut");
            bureau.Checked = true;
            bureau.AutoSize = true;
            bureau.Location = new Point(26, 156);
            barre.Location = new Point(26, 192);
            barre.Size = new Size(300, 8);
            barre.Visible = false;
            etat.AutoSize = false;
            etat.Size = new Size(320, 20);
            etat.Location = new Point(24, 204);
            etat.ForeColor = Color.FromArgb(160, 160, 168);
            installer.Text = T("Installer", "Install");
            installer.Location = new Point(376, 196);
            installer.Size = new Size(120, 34);
            Bouton(installer, true);
            installer.Click += delegate { Installer(); };
            AcceptButton = installer;
            Controls.AddRange(new Control[] { titre, sous, lib, dossier, parcourir, bureau, barre, etat, installer });
        }

        static void Bouton(Button b, bool principal)
        {
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = principal ? Color.FromArgb(255, 61, 139) : Color.FromArgb(45, 45, 50);
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
        }

        void Installer()
        {
            if (cible != null) { Lancer(); return; }
            var d = dossier.Text.Trim();
            if (d.Length == 0) return;
            installer.Enabled = parcourir.Enabled = dossier.Enabled = bureau.Enabled = false;
            barre.Visible = true;
            barre.Style = ProgressBarStyle.Marquee;
            etat.Text = T("Installation…", "Installing…");
            bool raccourci = bureau.Checked;
            var t = new Thread(delegate ()
            {
                string erreur = null;
                try { Copier(d, raccourci); }
                catch (Exception ex) { erreur = ex.Message; }
                BeginInvoke((MethodInvoker)delegate
                {
                    barre.Visible = false;
                    if (erreur != null)
                    {
                        etat.Text = "";
                        MessageBox.Show(this, T("L'installation a échoué :\n", "Installation failed:\n") + erreur, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
                        installer.Enabled = parcourir.Enabled = dossier.Enabled = bureau.Enabled = true;
                        return;
                    }
                    cible = d;
                    etat.Text = T("Installé.", "Installed.");
                    installer.Text = T("Lancer", "Launch");
                    installer.Enabled = true;
                });
            });
            t.IsBackground = true;
            t.Start();
        }

        void Lancer()
        {
            try { Process.Start(new ProcessStartInfo(Path.Combine(cible, Exe)) { WorkingDirectory = cible }); } catch { }
            Close();
        }

        static void Copier(string d, bool raccourci)
        {
            Directory.CreateDirectory(d);
            var zip = Path.Combine(Path.GetTempPath(), "installation-" + Guid.NewGuid().ToString("N") + ".zip");
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("app.zip"))
            using (var f = File.Create(zip)) s.CopyTo(f);
            try
            {
                using (var a = ZipFile.OpenRead(zip))
                    foreach (var e in a.Entries)
                    {
                        // Compress-Archive de PowerShell 5.1 écrit les chemins avec « \ » :
                        // « runtimes\win-x64\ » est un dossier, pas un fichier.
                        var nom = e.FullName.Replace('\\', '/');
                        var chemin = Path.GetFullPath(Path.Combine(d, nom.Replace('/', Path.DirectorySeparatorChar)));
                        if (!chemin.StartsWith(Path.GetFullPath(d), StringComparison.OrdinalIgnoreCase)) continue;
                        if (nom.EndsWith("/")) { Directory.CreateDirectory(chemin); continue; }
                        // Les données du joueur ne sont jamais remplacées par une réinstallation.
                        if (nom.StartsWith("donnees/", StringComparison.OrdinalIgnoreCase) && File.Exists(chemin)) continue;
                        Directory.CreateDirectory(Path.GetDirectoryName(chemin));
                        e.ExtractToFile(chemin, true);
                    }
            }
            finally { try { File.Delete(zip); } catch { } }

            var exe = Path.Combine(d, Exe);
            Raccourci(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Nom + ".lnk"), exe, d);
            if (raccourci) Raccourci(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Nom + ".lnk"), exe, d);

            // Désinstallation depuis Paramètres > Applications.
            using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + Id))
            {
                k.SetValue("DisplayName", Nom);
                k.SetValue("DisplayVersion", Version);
                k.SetValue("Publisher", Editeur);
                k.SetValue("InstallLocation", d);
                k.SetValue("DisplayIcon", exe);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                k.SetValue("UninstallString", "powershell.exe -NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + Path.Combine(d, "desinstaller.ps1") + "\"");
            }
        }

        static void Raccourci(string lnk, string cible, string dossierTravail)
        {
            var t = Type.GetTypeFromProgID("WScript.Shell");
            object sh = Activator.CreateInstance(t);
            object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk });
            var tl = l.GetType();
            tl.InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { cible });
            tl.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, l, new object[] { dossierTravail });
            tl.InvokeMember("IconLocation", BindingFlags.SetProperty, null, l, new object[] { cible + ",0" });
            tl.InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        }
    }
}
