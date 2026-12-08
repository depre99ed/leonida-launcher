using System.ComponentModel;
using System.Diagnostics;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Leonida;

// Commandes du diagnostic de plantage et de la préparation des shaders (diag.*, shaders.*).
sealed partial class Hote
{
    CancellationTokenSource preparation;

    public bool PreparationEnCours => preparation != null;

    async Task<object> ExecuterDiagnostic(string m, JsonNode p)
    {
        Manifeste R() => Runner(Json.S(p, "runner"));
        switch (m)
        {
            case "diag.lire":
                return await Task.Run(() => Diagnostic.Lire(this, Json.S(p, "runner"), Json.S(p, "id")));

            case "diag.rapport":
            {
                var info = await Task.Run(() => Rapport.Creer(this, Json.S(p, "runner"), Json.S(p, "id")));
                Rapport.MontrerDansExplorateur(info.Chemin);
                return info;
            }

            case "diag.action": return await ActionDiagnostic(R(), Json.S(p, "action"), Json.S(p, "param"));

            // Vérification sans fenêtre : --verifier diag.analyserFichier "{\"fichier\":\"play.log\",\"code\":-2005270523}" sortie.json
            case "diag.analyserFichier":
                return Diagnostic.AnalyserFichier(this, Json.S(p, "fichier"), Json.S(p, "plantages"),
                    p?["code"] != null ? Json.I(p, "code", 0) : null, Json.S(p, "runner"), Json.S(p, "fabricant"),
                    p?["vramMo"] != null ? Json.I(p, "vramMo", 0) : null);
            case "diag.anonymiser": return new { texte = Rapport.Anonymiser(Json.S(p, "texte")) };

            case "shaders.etat": { var r = R(); return await Task.Run(() => Shaders.Etat(this, r)); }
            case "shaders.preparer":
            {
                var r = R();
                if (preparation != null) throw new InvalidOperationException(Langue.T("Une préparation est déjà en cours.", "A preparation is already running."));
                preparation = new CancellationTokenSource();
                try { return await Shaders.Preparer(this, r, preparation.Token); }
                catch (OperationCanceledException) { return new { annule = true }; }
                finally { preparation.Dispose(); preparation = null; }
            }
            case "shaders.annuler": preparation?.Cancel(); return null;
        }
        throw new InvalidOperationException("Commande inconnue : " + m);
    }

    static void OuvrirLien(string cible)
    {
        Process.Start(new ProcessStartInfo(cible) { UseShellExecute = true });
    }

    // Dépôt GitHub du runner (« propriétaire/nom »), sinon celui du runner proposé par défaut.
    static string DepotDe(Manifeste r)
    {
        var d = r.Origine?.Depot ?? r.Github ?? "larpcity/larp";
        return Regex.IsMatch(d, @"^[\w.-]+/[\w.-]+$") ? d : "larpcity/larp";
    }

    // Actions proposées par un diagnostic. L'interface envoie seulement un identifiant : rien d'autre ne s'exécute.
    async Task<object> ActionDiagnostic(Manifeste r, string action, string param)
    {
        switch (action)
        {
            case "nvprofile":
            {
                if (Garde.JeuEnCours(Runners)) throw new InvalidOperationException(Langue.T("Ferme le jeu avant de régler la réserve de shaders.", "Close the game before setting the shader heap."));
                if (!int.TryParse(param, out var mb) || (mb != 1024 && mb != 2048)) throw new InvalidDataException("Valeur invalide (1024 ou 2048 attendu).");
                var exe = Diagnostic.ExeMoteur(r);
                if (string.IsNullOrEmpty(exe) || !File.Exists(exe)) throw new FileNotFoundException(Langue.T("Le programme du runner est introuvable : ", "The runner program was not found: ") + exe);
                var psi = new ProcessStartInfo(exe, $"nv-profile --mb {mb}")
                {
                    UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(exe), WindowStyle = ProcessWindowStyle.Minimized,
                };
                int code;
                try
                {
                    using var proc = Process.Start(psi);
                    if (proc == null) throw new InvalidOperationException(Langue.T("Le programme n'a pas démarré.", "The program did not start."));
                    code = await Task.Run(() => proc.WaitForExit(60000) ? proc.ExitCode : -1);
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
                {
                    return new { annule = true, message = Langue.T("Demande d'administrateur refusée : rien n'a été changé.", "Administrator request refused: nothing was changed.") };
                }
                // Contrôle : on relit le réglage (lecture seule, sans droits).
                var lu = await Task.Run(() => Diagnostic.RequeteTas(exe));
                bool ok = lu == mb;
                Journal.Ecrire($"nv-profile --mb {mb} : code {code}, réglage relu {lu?.ToString() ?? "?"} Mo");
                return new
                {
                    ok, tasMo = lu,
                    message = ok ? Langue.T($"Réserve de shaders réglée sur {mb} Mo. Relance le jeu.", $"Shader heap set to {mb} MB. Start the game again.")
                        : lu != null ? Langue.T($"Le réglage lu est {lu} Mo au lieu de {mb} Mo (code {code}). Lance larp.exe nv-profile à la main dans PowerShell administrateur pour voir le message.",
                                $"The setting read back is {lu} MB instead of {mb} MB (code {code}). Run larp.exe nv-profile by hand in an administrator PowerShell to see its message.")
                        : Langue.T($"La commande s'est terminée (code {code}) mais le réglage n'a pas pu être relu.", $"The command finished (code {code}) but the setting could not be read back."),
                };
            }

            case "vider-blobs": return await Task.Run(() => Shaders.ViderBlobs(this, r));

            case "tickets":
            {
                var n = Regex.IsMatch(param ?? "", @"^\d{1,6}$") ? "/" + param : "";
                OuvrirLien($"https://github.com/{DepotDe(r)}/issues{n}");
                return null;
            }
            case "versions": OuvrirLien($"https://github.com/{DepotDe(r)}/releases"); return null;
            case "securite": OuvrirLien("windowsdefender://threat/"); return null;
            case "graphiques": OuvrirLien("ms-settings:display-advancedgraphics"); return null;
            case "memoire-virtuelle": Process.Start(new ProcessStartInfo("SystemPropertiesPerformance.exe") { UseShellExecute = true }); return null;
            case "dossier-runner": Ouvrir(new JsonObject { ["quoi"] = "dossier", ["runner"] = r.Id }); return null;
            case "dossier-cache":
            {
                var c = Shaders.DossierCache(r);
                if (string.IsNullOrEmpty(c) || !Directory.Exists(c)) throw new DirectoryNotFoundException(Langue.T("Dossier du cache introuvable.", "Cache folder not found."));
                OuvrirLien(c);
                return null;
            }
            case "options": Ouvrir(new JsonObject { ["quoi"] = "fichier:options", ["runner"] = r.Id }); return null;
            case "reglages-jeu": Ouvrir(new JsonObject { ["quoi"] = "fichier:jeu", ["runner"] = r.Id }); return null;
        }
        throw new InvalidOperationException("Action inconnue : " + action);
    }
}
