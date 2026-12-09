using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Leonida;

// Un seul bouton dans la barre des tâches pour le launcher et le jeu : le même identifiant
// d'application (AppUserModelID) pour le processus du launcher, pour le jeu (LARP_APP_ID, lu par
// LARP 1.2.3 modifié) et pour les raccourcis qui ouvrent le launcher (Bureau, menu Démarrer, épinglés).
static class BarreDesTaches
{
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SetCurrentProcessExplicitAppUserModelID(string id);
    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PROPVARIANT pvar);

    // À appeler avant d'ouvrir la moindre fenêtre.
    public static void DefinirProcessus()
    {
        try { SetCurrentProcessExplicitAppUserModelID(Natif.AppId); }
        catch (Exception e) { Journal.Ecrire(e, "barre des tâches"); }
    }

    // Met l'identifiant sur les raccourcis qui ouvrent ce launcher (sans toucher aux autres).
    public static void ReparerRaccourcis()
    {
        string exe = Environment.ProcessPath ?? "";
        if (exe.Length == 0) return;
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        var dossiers = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
            Path.Combine(appData, @"Microsoft\Windows\Start Menu\Programs"),
            Path.Combine(appData, @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar"),
        };
        foreach (var d in dossiers)
        {
            if (!Directory.Exists(d)) continue;
            foreach (var lnk in Directory.EnumerateFiles(d, "*.lnk"))
            {
                try { Reparer(lnk, exe); }
                catch (Exception e) { Journal.Ecrire(e, "raccourci " + Path.GetFileName(lnk)); }
            }
        }
    }

    static void Reparer(string lnk, string exe)
    {
        var lien = (IShellLinkW)new CShellLink();
        try
        {
            var fichier = (IPersistFile)lien;
            fichier.Load(lnk, 2);                                   // STGM_READWRITE
            var cible = new StringBuilder(1024);
            lien.GetPath(cible, cible.Capacity, IntPtr.Zero, 0);
            string visee = Path.GetFullPath(cible.ToString().Length == 0 ? "." : cible.ToString());
            bool ancienne = string.Equals(visee, Path.Combine(Path.GetDirectoryName(Path.GetFullPath(exe)), Heritage.Exe), StringComparison.OrdinalIgnoreCase);
            if (!ancienne && !string.Equals(visee, Path.GetFullPath(exe), StringComparison.OrdinalIgnoreCase)) return;
            // Raccourci d'une version 1.0.x : il vise l'ancien exe, on le fait viser le nouveau.
            if (ancienne)
            {
                lien.SetPath(exe);
                var icone = new StringBuilder(1024);
                lien.GetIconLocation(icone, icone.Capacity, out int indice);
                if (icone.Length == 0 || icone.ToString().EndsWith(Heritage.Exe, StringComparison.OrdinalIgnoreCase)) lien.SetIconLocation(exe, 0);
                else lien.SetIconLocation(icone.ToString(), indice);
                fichier.Save(null, true);
                Journal.Ecrire($"Raccourci « {Path.GetFileName(lnk)} » : il vise maintenant {Path.GetFileName(exe)}.");
            }

            // Raccourci sans icône, ou dont le fichier d'icône n'existe plus : il prend celle de l'exe.
            bool iconeRepare = false;
            {
                var icone = new StringBuilder(1024);
                lien.GetIconLocation(icone, icone.Capacity, out _);
                var fichierIcone = Environment.ExpandEnvironmentVariables(icone.ToString());
                if (fichierIcone.Length == 0 || !File.Exists(fichierIcone))
                {
                    lien.SetIconLocation(exe, 0);
                    iconeRepare = true;
                }
            }

            var store = (IPropertyStore)lien;
            var cle = CleAppId;
            store.GetValue(ref cle, out var actuel);
            string valeur = actuel.vt == 31 ? Marshal.PtrToStringUni(actuel.p) : null;   // VT_LPWSTR
            PropVariantClear(ref actuel);
            if (valeur == Natif.AppId)
            {
                if (iconeRepare)
                {
                    fichier.Save(null, true);
                    Journal.Ecrire($"Raccourci « {Path.GetFileName(lnk)} » : icône du programme remise.");
                }
                return;
            }

            var nouveau = new PROPVARIANT { vt = 31, p = Marshal.StringToCoTaskMemUni(Natif.AppId) };
            try
            {
                store.SetValue(ref cle, ref nouveau);
                store.Commit();
            }
            finally { PropVariantClear(ref nouveau); }
            fichier.Save(null, true);
            Journal.Ecrire($"Raccourci « {Path.GetFileName(lnk)} » : identifiant de barre des tâches ajouté" + (iconeRepare ? " et icône du programme remise." : "."));
        }
        finally { Marshal.FinalReleaseComObject(lien); }
    }

    // System.AppUserModel.ID
    static PROPERTYKEY CleAppId => new() { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };

    [StructLayout(LayoutKind.Sequential)] struct PROPERTYKEY { public Guid fmtid; public uint pid; }
    [StructLayout(LayoutKind.Sequential)] struct PROPVARIANT { public ushort vt; ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046")] class CShellLink { }

    // Toutes les méthodes sont déclarées, dans l'ordre de l'interface Windows.
    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
    interface IShellLinkW
    {
        void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszFile, int cch, IntPtr pfd, uint fFlags);
        void GetIDList(out IntPtr ppidl);
        void SetIDList(IntPtr pidl);
        void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszName, int cch);
        void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszDir, int cch);
        void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string pszDir);
        void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszArgs, int cch);
        void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string pszArgs);
        void GetHotkey(out short pwHotkey);
        void SetHotkey(short wHotkey);
        void GetShowCmd(out int piShowCmd);
        void SetShowCmd(int iShowCmd);
        void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pszIconPath, int cch, out int piIcon);
        void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string pszIconPath, int iIcon);
        void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string pszPathRel, uint dwReserved);
        void Resolve(IntPtr hwnd, uint fFlags);
        void SetPath([MarshalAs(UnmanagedType.LPWStr)] string pszFile);
    }

    [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99")]
    interface IPropertyStore
    {
        void GetCount(out uint c);
        void GetAt(uint i, out PROPERTYKEY k);
        void GetValue(ref PROPERTYKEY k, out PROPVARIANT v);
        void SetValue(ref PROPERTYKEY k, ref PROPVARIANT v);
        void Commit();
    }
}
