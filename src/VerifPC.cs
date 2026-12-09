using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Leonida;

// ---------------------------------------------------------------------------------------------
// « Ton PC » : ce que le PC sait faire, point par point (OK / limite / insuffisant), avant
// d'installer un runner. Tout est lu sans droits administrateur et sans lancer le jeu.
//
// Sources des seuils (dépôt larpcity/larp, lu le 2026-12-08) :
//   [PR2761]  PR #2761 : au démarrage le runner refuse un GPU dont D3D12 n'annonce pas
//             SV_Barycentrics (OPTIONS3.BarycentricsSupported) ou les mesh shaders
//             (OPTIONS7.MeshShaderTier != NOT_SUPPORTED) avec le modèle de shader 6.6 minimum
//             (FEATURE_SHADER_MODEL >= 6_6). Le périphérique est créé en niveau de fonctionnalités 12_0.
//   [FAQ2]    docs/faq.md §2 : la lancer de rayons (DXR) veut le palier 1.1 ; palier 1.0 = le jeu tourne sans
//             lancer de rayons (éclairage indirect sombre) ; aucun DXR = le runner s'arrête (code 78).
//   [SETUP4]  docs/setup-and-quickstart.md, étape 4 : tableau par VRAM (16 Go et plus : Series X ;
//             12 Go : Series S ; 8-10 Go : Series S + stream_budget 2500 ; 6 Go : « tight », stream_budget 1500).
//   [FAQ6]    docs/faq.md §6 : sur 8 Go, plantages au bout de 5-10 min sans réglage du tas de shaders
//             NVIDIA (nv-profile) ni stream_budget réduit ; sur 16 Go de RAM, fichier de pagination actif sur SSD.
//   [FAQ1]    docs/faq.md §1 : le runner utilise environ 10 Go de RAM ; garde-fou de 4 Gio de marge de
//             « commit » Windows sur les PC de 16 à 32 Go.
//   [TROUBLE] docs/troubleshooting-and-crashes.md : fichier de pagination d'au moins 2 x la RAM (ou
//             « géré par le système ») sur SSD ; un fichier trop petit ou désactivé est une cause connue
//             de plantage mémoire ; cartes sans DXR / SM 6.6 (GTX 10 et 16) non prises en charge.
//   [README]  README : Windows 10/11 x64 ; caches de pipelines d'environ 6 Go par version de pilote.
// Les seuils sans source publiée (CPU, Windows 11 24H2, espace disque) sont marqués « indicatif ».
// ---------------------------------------------------------------------------------------------

// Une ligne de la vérification.
sealed class PointPC
{
    public string Id, Groupe, Titre, Valeur, Verdict, Detail;
}

// Ce que Windows et Direct3D 12 disent d'une carte graphique.
sealed class CartePC
{
    public string Nom, Vendeur, Pilote, Erreur;
    public uint IdVendeur, IdPeripherique;
    public long VramOctets, PartageOctets;
    public bool PeripheriqueCree;
    public int? NiveauFonc;            // 0xC100 = 12_1
    public int? ModeleShader;          // 0x66 = 6.6
    public int? PalierRt;              // 0 aucun, 10 = 1.0, 11 = 1.1
    public int? PalierMesh;            // 0 aucun, 10 = palier 1
    public bool? Barycentriques;
    public bool? BarrieresAmeliorees;
}

static class VerifPC
{
    public const string Ok = "ok", Limite = "limite", Insuffisant = "insuffisant", Info = "info";
    const double Gio = 1073741824.0;

    // ================================================================ GPU (DXGI + Direct3D 12)
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct DescAdaptateur1
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        public uint IdVendeur, IdPeripherique, IdSousSysteme, Revision;
        public UIntPtr VideoDediee, SystemeDedie, SystemePartage;
        public long Luid;
        public uint Drapeaux;
    }

    // Les méthodes sont déclarées dans l'ordre exact de la table virtuelle ; celles qu'on n'appelle
    // pas sont des réservations de place.
    [ComImport, Guid("770aae78-f26f-4dba-a829-253c83d1b387"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGIFactory1
    {
        [PreserveSig] int SetPrivateData(IntPtr a, int b, IntPtr c);
        [PreserveSig] int SetPrivateDataInterface(IntPtr a, IntPtr b);
        [PreserveSig] int GetPrivateData(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);
        [PreserveSig] int EnumAdapters(uint i, out IntPtr adaptateur);
        [PreserveSig] int MakeWindowAssociation(IntPtr fenetre, uint drapeaux);
        [PreserveSig] int GetWindowAssociation(out IntPtr fenetre);
        [PreserveSig] int CreateSwapChain(IntPtr a, IntPtr b, out IntPtr c);
        [PreserveSig] int CreateSoftwareAdapter(IntPtr module, out IntPtr adaptateur);
        [PreserveSig] int EnumAdapters1(uint i, out IDXGIAdapter1 adaptateur);
        [PreserveSig] int IsCurrent();
    }

    [ComImport, Guid("29038f61-3839-4626-91fd-086879011a05"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IDXGIAdapter1
    {
        [PreserveSig] int SetPrivateData(IntPtr a, int b, IntPtr c);
        [PreserveSig] int SetPrivateDataInterface(IntPtr a, IntPtr b);
        [PreserveSig] int GetPrivateData(IntPtr a, IntPtr b, IntPtr c);
        [PreserveSig] int GetParent(ref Guid riid, out IntPtr parent);
        [PreserveSig] int EnumOutputs(uint i, out IntPtr sortie);
        [PreserveSig] int GetDesc(IntPtr desc);
        [PreserveSig] int CheckInterfaceSupport(ref Guid interfaceId, out long version);
        [PreserveSig] int GetDesc1(out DescAdaptateur1 desc);
    }

    [ComImport, Guid("189819f1-1db6-4b57-be54-1821339b85f7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface ID3D12Device
    {
        // ID3D12Object
        [PreserveSig] int R3(); [PreserveSig] int R4(); [PreserveSig] int R5(); [PreserveSig] int R6();
        // ID3D12Device : GetNodeCount ... CreateCommandList
        [PreserveSig] int R7(); [PreserveSig] int R8(); [PreserveSig] int R9(); [PreserveSig] int R10(); [PreserveSig] int R11(); [PreserveSig] int R12();
        [PreserveSig] int CheckFeatureSupport(int fonction, IntPtr donnees, uint taille);
    }

    [DllImport("dxgi.dll")] static extern int CreateDXGIFactory1(ref Guid riid, out IDXGIFactory1 fabrique);
    [DllImport("d3d12.dll")] static extern int D3D12CreateDevice(IntPtr adaptateur, int niveauMini, ref Guid riid, out IntPtr peripherique);

    // D3D12_FEATURE_* (d3d12.h)
    const int FonctNiveaux = 2, FonctModeleShader = 7, FonctOptions3 = 21, FonctOptions5 = 27, FonctOptions7 = 32, FonctOptions12 = 41;

    static string NomVendeur(uint id) => id switch
    {
        0x10DE => "NVIDIA",
        0x1002 or 0x1022 => "AMD",
        0x8086 => "Intel",
        _ => null,
    };

    public static List<CartePC> ListerCartes()
    {
        var liste = new List<CartePC>();
        IDXGIFactory1 fabrique = null;
        try
        {
            var iid = typeof(IDXGIFactory1).GUID;
            if (CreateDXGIFactory1(ref iid, out fabrique) != 0 || fabrique == null) return liste;
            for (uint i = 0; i < 16; i++)
            {
                if (fabrique.EnumAdapters1(i, out var a) != 0 || a == null) break;
                try { var c = Sonder(a); if (c != null) liste.Add(c); }
                catch (Exception ex) { Journal.Ecrire(ex, "sonde GPU"); }
                finally { Marshal.FinalReleaseComObject(a); }
            }
        }
        catch (Exception ex) { Journal.Ecrire(ex, "liste des GPU"); }
        finally { if (fabrique != null) Marshal.FinalReleaseComObject(fabrique); }
        return liste;
    }

    static CartePC Sonder(IDXGIAdapter1 a)
    {
        if (a.GetDesc1(out var d) != 0) return null;
        // Carte logicielle (WARP, « Microsoft Basic Render Driver ») : pas une vraie carte graphique.
        if ((d.Drapeaux & 2) != 0 || d.IdVendeur == 0x1414) return null;
        var c = new CartePC
        {
            Nom = (d.Description ?? "").Trim(),
            IdVendeur = d.IdVendeur,
            IdPeripherique = d.IdPeripherique,
            Vendeur = NomVendeur(d.IdVendeur),
            VramOctets = (long)d.VideoDediee.ToUInt64(),
            PartageOctets = (long)d.SystemePartage.ToUInt64(),
            Pilote = PiloteInstalle(d.IdVendeur, d.IdPeripherique),
        };

        var pa = Marshal.GetIUnknownForObject(a);
        try
        {
            var iid = typeof(ID3D12Device).GUID;
            // Niveau 11_0 au minimum : on veut savoir ce que la carte sait faire, pas seulement si elle passe 12_0.
            int hr = D3D12CreateDevice(pa, 0xB000, ref iid, out var pd);
            if (hr != 0 || pd == IntPtr.Zero) { c.Erreur = "0x" + hr.ToString("X8"); return c; }
            ID3D12Device dev;
            try { dev = (ID3D12Device)Marshal.GetObjectForIUnknown(pd); }
            finally { Marshal.Release(pd); }
            var tampon = Marshal.AllocHGlobal(64);
            var niveaux = Marshal.AllocHGlobal(32);
            try
            {
                c.PeripheriqueCree = true;
                LireFonctions(dev, tampon, niveaux, c);
            }
            finally
            {
                Marshal.FreeHGlobal(tampon);
                Marshal.FreeHGlobal(niveaux);
                Marshal.FinalReleaseComObject(dev);
            }
        }
        finally { Marshal.Release(pa); }
        return c;
    }

    static bool Demander(ID3D12Device dev, int fonction, IntPtr tampon, int taille)
    {
        for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(tampon, i, 0);
        return dev.CheckFeatureSupport(fonction, tampon, (uint)taille) == 0;
    }

    static void LireFonctions(ID3D12Device dev, IntPtr t, IntPtr niveaux, CartePC c)
    {
        try
        {
            // D3D12_FEATURE_DATA_FEATURE_LEVELS : UINT n ; (4 octets de remplissage) ; pointeur ; niveau maximal.
            int[] voulus = { 0xB000, 0xB100, 0xC000, 0xC100, 0xC200 };
            for (int i = 0; i < voulus.Length; i++) Marshal.WriteInt32(niveaux, i * 4, voulus[i]);
            for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(t, i, 0);
            Marshal.WriteInt32(t, 0, voulus.Length);
            Marshal.WriteIntPtr(t, 8, niveaux);
            if (dev.CheckFeatureSupport(FonctNiveaux, t, 24) == 0) c.NiveauFonc = Marshal.ReadInt32(t, 16);
        }
        catch { }

        // Modèle de shader : on demande du plus haut au plus bas ; le premier accepté est le maximum de la carte.
        try
        {
            foreach (var sm in new[] { 0x6A, 0x69, 0x68, 0x67, 0x66, 0x65, 0x64, 0x63, 0x62, 0x61, 0x60 })
            {
                for (int i = 0; i < 64; i += 4) Marshal.WriteInt32(t, i, 0);
                Marshal.WriteInt32(t, 0, sm);
                if (dev.CheckFeatureSupport(FonctModeleShader, t, 4) == 0) { c.ModeleShader = Marshal.ReadInt32(t, 0); break; }
            }
        }
        catch { }

        try { if (Demander(dev, FonctOptions3, t, 20)) c.Barycentriques = Marshal.ReadInt32(t, 16) != 0; } catch { }   // BarycentricsSupported
        try { if (Demander(dev, FonctOptions5, t, 12)) c.PalierRt = Marshal.ReadInt32(t, 8); } catch { }               // RaytracingTier
        try { if (Demander(dev, FonctOptions7, t, 8)) c.PalierMesh = Marshal.ReadInt32(t, 0); } catch { }              // MeshShaderTier
        try { if (Demander(dev, FonctOptions12, t, 12)) c.BarrieresAmeliorees = Marshal.ReadInt32(t, 4) != 0; } catch { }   // EnhancedBarriersSupported
    }

    // Version du pilote d'affichage installé (registre, classe « Display »).
    static string PiloteInstalle(uint vendeur, uint peripherique)
    {
        try
        {
            using var classe = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (classe == null) return null;
            var motif = $"ven_{vendeur:x4}&dev_{peripherique:x4}";
            foreach (var nom in classe.GetSubKeyNames())
            {
                if (nom.Length != 4 || !char.IsDigit(nom[0])) continue;
                using var k = classe.OpenSubKey(nom);
                var id = (k?.GetValue("MatchingDeviceId") as string) ?? "";
                if (!id.Contains(motif, StringComparison.OrdinalIgnoreCase)) continue;
                var v = k.GetValue("DriverVersion") as string;
                if (!string.IsNullOrWhiteSpace(v)) return v.Trim();
            }
        }
        catch { }
        return null;
    }

    // NVIDIA : 32.0.15.6636 s'affiche 566.36 dans le panneau de contrôle.
    static string PiloteAffiche(CartePC c)
    {
        if (string.IsNullOrEmpty(c.Pilote)) return null;
        if (c.IdVendeur == 0x10DE)
        {
            var p = c.Pilote.Split('.');
            if (p.Length == 4 && int.TryParse(p[2], out var p2) && int.TryParse(p[3], out var p3))
                return $"{((p2 % 10) * 100 + p3 / 100.0).ToString("0.00", CultureInfo.InvariantCulture)} ({c.Pilote})";
        }
        return c.Pilote;
    }

    // ================================================================ processeur, mémoire, Windows
    [StructLayout(LayoutKind.Sequential)]
    struct Memoire { public uint Longueur, Charge; public ulong Totale, Libre, EngagementTotal, EngagementLibre, VirtTotale, VirtLibre, VirtEtendue; }
    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memoire m);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool GetLogicalProcessorInformationEx(int relation, IntPtr tampon, ref int taille);

    static string NomCpu()
    {
        try
        {
            var n = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", null) as string)?.Trim();
            if (n != null) n = Regex.Replace(n, @"\(R\)|\(TM\)|\s+CPU\b", "").Replace("  ", " ").Trim();
            return n;
        }
        catch { return null; }
    }

    // Nombre de cœurs physiques (relation « processeur cœur »).
    static int CoeursPhysiques()
    {
        try
        {
            int taille = 0;
            GetLogicalProcessorInformationEx(0, IntPtr.Zero, ref taille);
            if (taille <= 0) return 0;
            var buf = Marshal.AllocHGlobal(taille);
            try
            {
                if (!GetLogicalProcessorInformationEx(0, buf, ref taille)) return 0;
                int pos = 0, n = 0;
                while (pos < taille)
                {
                    int relation = Marshal.ReadInt32(buf, pos);
                    int t = Marshal.ReadInt32(buf, pos + 4);
                    if (relation == 0) n++;
                    if (t <= 0) break;
                    pos += t;
                }
                return n;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }
        catch { return 0; }
    }

    // Fichier de pagination : (gere = géré par Windows, maxMo = plus grande taille maximale configurée, present).
    static (bool gere, long maxMo, bool present) Pagination()
    {
        try
        {
            if (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "PagingFiles", null) is not string[] l)
                return (false, 0, false);
            bool gere = false, present = false;
            long max = 0;
            foreach (var ligne in l.Where(x => !string.IsNullOrWhiteSpace(x)))
            {
                present = true;
                var parts = ligne.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (ligne.TrimStart().StartsWith("?:") || (parts.Length >= 3 && parts[^1] == "0" && parts[^2] == "0")) gere = true;
                else if (parts.Length >= 3 && long.TryParse(parts[^1], out var m)) max += m;
            }
            return (gere, max, present);
        }
        catch { return (false, 0, false); }
    }

    static (string nom, int build) VersionWindows()
    {
        int build = Environment.OSVersion.Version.Build;
        string affichee = null;
        try { affichee = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", null) as string; } catch { }
        var nom = build >= 22000 ? "Windows 11" : "Windows 10";
        return ($"{nom}{(string.IsNullOrEmpty(affichee) ? "" : " " + affichee)} (build {build})", build);
    }

    static (long libre, long total)? Disque(string chemin)
    {
        try
        {
            var racine = Path.GetPathRoot(chemin);
            if (string.IsNullOrEmpty(racine) || racine.StartsWith(@"\\")) return null;
            var d = new DriveInfo(racine);
            return d.IsReady ? (d.AvailableFreeSpace, d.TotalSize) : null;
        }
        catch { return null; }
    }

    static string Go(double octets, int decimales = 1) =>
        (octets / Gio).ToString(decimales == 0 ? "0" : "0." + new string('0', decimales), CultureInfo.InvariantCulture);

    static string Vers(int? v) => v == null ? "?" : $"{(v >> 4) & 0xF}.{v & 0xF}";

    static int Rang(string v) => v == Insuffisant ? 2 : v == Limite ? 1 : 0;

    // ================================================================ la vérification
    // dossierJeu : dossier du jeu (ou null) ; saveurActive : « NVIDIA » / « AMD » du runner utilisé (ou null).
    public static object Verifier(string dossierJeu, string saveurActive)
    {
        var pts = new List<PointPC>();
        void P(string id, string groupe, string titre, string valeur, string verdict, string detail) =>
            pts.Add(new PointPC { Id = id, Groupe = groupe, Titre = titre, Valeur = valeur, Verdict = verdict, Detail = detail });

        // ---------- carte graphique
        var cartes = ListerCartes();
        var carte = cartes.OrderByDescending(x => x.PeripheriqueCree).ThenByDescending(x => x.VramOctets).FirstOrDefault();
        double vramGo = carte == null ? 0 : carte.VramOctets / Gio;
        string gpu = Langue.T("Carte graphique", "Graphics card");
        string d3d = "Direct3D 12";

        if (carte == null)
        {
            P("gpu", gpu, gpu, Langue.T("Introuvable", "Not found"), Insuffisant,
                Langue.T("Windows ne signale aucune carte graphique utilisable (pilote absent ou carte trop ancienne).",
                         "Windows reports no usable graphics card (missing driver or card too old)."));
        }
        else
        {
            var autres = cartes.Where(x => x != carte).ToList();
            string detailGpu = !carte.PeripheriqueCree
                ? Langue.T($"Direct3D 12 refuse cette carte ({carte.Erreur}). Mets à jour le pilote ; une carte sans DirectX 12 ne peut pas faire tourner le runner.",
                           $"Direct3D 12 refuses this card ({carte.Erreur}). Update the driver; a card without DirectX 12 cannot run the runner.")
                : autres.Count > 0
                    ? Langue.T($"Autre carte présente : {string.Join(", ", autres.Select(x => x.Nom))}. Sur un portable, force le runner sur la carte performante (Paramètres Windows > Affichage > Graphiques).",
                               $"Another card is present: {string.Join(", ", autres.Select(x => x.Nom))}. On a laptop, force the runner onto the high-performance card (Windows Settings > Display > Graphics).")
                    : null;
            P("gpu", gpu, gpu, $"{carte.Nom}{(carte.Vendeur != null ? " · " + carte.Vendeur : "")}",
                carte.PeripheriqueCree ? Ok : Insuffisant, detailGpu);

            // ---------- mémoire vidéo [SETUP4] [FAQ6]
            string verdictVram = vramGo >= 7.5 ? Ok : vramGo >= 5.5 ? Limite : Insuffisant;
            string detailVram = vramGo >= 15 ? Langue.T("Assez pour les réglages hauts (Series X possible).", "Enough for high settings (Series X possible).")
                : vramGo >= 11.5 ? Langue.T("Series S conseillé ; Series X possible avec un budget de textures réduit.", "Series S advised; Series X possible with a reduced texture budget.")
                : vramGo >= 7.5 ? Langue.T("Marche avec des budgets réduits : Series S, stream_budget autour de 2500 (sinon plantage au bout de 5 à 10 minutes).",
                                           "Works with reduced budgets: Series S, stream_budget around 2500 (otherwise a crash after 5 to 10 minutes).")
                : vramGo >= 5.5 ? Langue.T("Très juste : blocages de chargement des textures possibles. Series S, stream_budget 1500, détail des textures au minimum.",
                                           "Very tight: texture streaming stalls are possible. Series S, stream_budget 1500, lowest texture detail.")
                : Langue.T("Trop peu de mémoire vidéo pour le runner.", "Not enough video memory for the runner.");
            P("vram", gpu, Langue.T("Mémoire vidéo", "Video memory"), $"{Go(carte.VramOctets)} {Langue.T("Go", "GB")}", verdictVram, detailVram);

            // ---------- pilote (aucun minimum publié)
            var pilote = PiloteAffiche(carte);
            P("pilote", gpu, Langue.T("Pilote", "Driver"), pilote ?? Langue.T("Inconnu", "Unknown"), Info,
                pilote == null ? Langue.T("Version non lisible.", "Version could not be read.")
                    : Langue.T("Pas de version minimale publiée ; garde un pilote récent.", "No minimum version is published; keep a recent driver."));

            // ---------- Direct3D 12 [PR2761] [FAQ2]
            if (carte.PeripheriqueCree)
            {
                int? fl = carte.NiveauFonc;
                string nomFl = fl == null ? "?" : fl >= 0xC200 ? "12_2" : fl >= 0xC100 ? "12_1" : fl >= 0xC000 ? "12_0" : fl >= 0xB100 ? "11_1" : "11_0";
                P("niveau", d3d, Langue.T("Niveau de fonctionnalités", "Feature level"), nomFl,
                    fl == null ? Limite : fl >= 0xC100 ? Ok : fl >= 0xC000 ? Limite : Insuffisant,
                    fl == null ? Langue.T("Non vérifiable.", "Could not be checked.")
                    : fl >= 0xC100 ? null
                    : fl >= 0xC000 ? Langue.T("12_0 : le runner démarre, mais 12_1 et plus est ce qu'ont les cartes testées. Indicatif.", "12_0: the runner starts, but 12_1 and above is what the tested cards have. Indicative.")
                    : Langue.T("Le runner crée son périphérique en 12_0 au minimum.", "The runner creates its device at 12_0 at least."));

                int? sm = carte.ModeleShader;
                P("sm", d3d, Langue.T("Modèle de shader", "Shader model"), Vers(sm),
                    sm == null ? Limite : sm >= 0x66 ? Ok : Insuffisant,
                    sm == null ? Langue.T("Non vérifiable.", "Could not be checked.")
                    : sm >= 0x66 ? null
                    : Langue.T("Le modèle 6.6 est obligatoire : le runner refuse cette carte.", "Model 6.6 is required: the runner refuses this card."));

                int? mesh = carte.PalierMesh;
                P("mesh", d3d, Langue.T("Mesh shaders", "Mesh shaders"), mesh == null ? "?" : mesh > 0 ? Langue.T("Pris en charge", "Supported") : Langue.T("Absents", "Missing"),
                    mesh == null ? Limite : mesh > 0 ? Ok : Insuffisant,
                    mesh == null ? Langue.T("Non vérifiable.", "Could not be checked.")
                    : mesh > 0 ? null
                    : Langue.T("Obligatoires : sans eux le monde ne s'affiche pas (la version du runner refuse de démarrer).", "Required: without them the world does not draw (the runner refuses to start)."));

                var bary = carte.Barycentriques;
                P("bary", d3d, Langue.T("Coordonnées barycentriques", "Barycentrics"), bary == null ? "?" : bary == true ? Langue.T("Pris en charge", "Supported") : Langue.T("Absentes", "Missing"),
                    bary == null ? Limite : bary == true ? Ok : Insuffisant,
                    bary == null ? Langue.T("Non vérifiable.", "Could not be checked.")
                    : bary == true ? null
                    : Langue.T("Obligatoires : le runner refuse les cartes qui ne les ont pas (GTX 10, RX 5000, Vega, beaucoup de puces intégrées).",
                               "Required: the runner refuses cards without them (GTX 10, RX 5000, Vega, many integrated chips)."));

                int? rt = carte.PalierRt;
                P("rt", d3d, Langue.T("Lancer de rayons (DXR)", "Ray tracing (DXR)"),
                    rt == null ? "?" : rt >= 11 ? "1.1" : rt >= 10 ? "1.0" : Langue.T("Absent", "None"),
                    rt == null ? Limite : rt >= 11 ? Ok : rt >= 10 ? Limite : Insuffisant,
                    rt == null ? Langue.T("Non vérifiable.", "Could not be checked.")
                    : rt >= 11 ? null
                    : rt >= 10 ? Langue.T("Palier 1.0 : le jeu tourne sans lancer de rayons, les zones éclairées indirectement sont sombres.", "Tier 1.0: the game runs without ray tracing; indirectly lit places are dark.")
                    : Langue.T("Aucun DXR : le runner s'arrête au démarrage.", "No DXR: the runner stops at startup."));

                P("barrieres", d3d, Langue.T("Barrières améliorées", "Enhanced barriers"),
                    carte.BarrieresAmeliorees == null ? "?" : carte.BarrieresAmeliorees == true ? Langue.T("Oui", "Yes") : Langue.T("Non", "No"), Info,
                    Langue.T("Information seulement : le runner n'en dépend pas.", "For information only: the runner does not depend on it."));
            }
        }

        // ---------- processeur [indicatif]
        string cpuG = Langue.T("Processeur", "Processor");
        int threads = Environment.ProcessorCount;
        int coeurs = CoeursPhysiques();
        var types = Capteurs.TypesCoeurs();
        string forme = coeurs > 0 ? Langue.T($"{coeurs} cœurs, {threads} threads", $"{coeurs} cores, {threads} threads") : Langue.T($"{threads} threads", $"{threads} threads");
        if (types != null)
            forme += Langue.T($" (hybride : {types.Count(x => x == "P")} threads P, {types.Count(x => x == "E")} E)", $" (hybrid: {types.Count(x => x == "P")} P threads, {types.Count(x => x == "E")} E)");
        P("cpu", cpuG, Langue.T("Processeur", "Processor"), NomCpu() ?? "?", Info, null);
        P("coeurs", cpuG, Langue.T("Cœurs et threads", "Cores and threads"), forme,
            threads >= 8 ? Ok : threads >= 6 ? Limite : Insuffisant,
            threads >= 12 ? null
            : threads >= 8 ? Langue.T("Le premier lancement (compilation des shaders) sera plus long qu'avec 12 threads ou plus.", "The first launch (shader compilation) will take longer than with 12 threads or more.")
            : Langue.T("Peu de threads : compilation des shaders très longue et jeu limité par le processeur. Indicatif.", "Few threads: very long shader compilation and a CPU-bound game. Indicative."));
        bool avx2 = System.Runtime.Intrinsics.X86.Avx2.IsSupported;
        P("avx2", cpuG, "AVX2", avx2 ? Langue.T("Pris en charge", "Supported") : Langue.T("Absent", "Missing"), avx2 ? Ok : Limite,
            avx2 ? null : Langue.T("Le runner utilise AVX2 pour certains calculs : sans lui, performances réduites.", "The runner uses AVX2 for some work: without it, performance drops."));

        // ---------- mémoire vive [FAQ1] [FAQ6]
        string memG = Langue.T("Mémoire", "Memory");
        var m = new Memoire { Longueur = (uint)Marshal.SizeOf<Memoire>() };
        bool memOk = GlobalMemoryStatusEx(ref m);
        double ramGo = memOk ? m.Totale / Gio : 0;
        if (memOk)
        {
            string verdictRam = ramGo >= 23.5 ? Ok : ramGo >= 15 ? Limite : Insuffisant;
            P("ram", memG, Langue.T("Mémoire vive", "System memory"), Langue.T($"{Go(m.Totale, 0)} Go · {Go(m.Libre)} Go libres", $"{Go(m.Totale, 0)} GB · {Go(m.Libre)} GB free"), verdictRam,
                ramGo >= 23.5 ? null
                : ramGo >= 15 ? Langue.T("Le runner utilise environ 10 Go : c'est juste. Ferme les autres programmes et garde un fichier de pagination actif.", "The runner uses about 10 GB: it is tight. Close other programs and keep a page file enabled.")
                : Langue.T("Le runner utilise environ 10 Go de mémoire vive : trop juste sous 16 Go.", "The runner uses about 10 GB of memory: too tight under 16 GB."));

            var (gere, maxMo, present) = Pagination();
            double engagementGo = m.EngagementTotal / Gio;
            string valPag = Langue.T($"Limite d'engagement {Go(m.EngagementTotal, 0)} Go · {Go(m.EngagementLibre)} Go libres", $"Commit limit {Go(m.EngagementTotal, 0)} GB · {Go(m.EngagementLibre)} GB free");
            string verdictPag;
            string detailPag;
            if (!present && engagementGo - ramGo < 1)
            {
                verdictPag = ramGo >= 48 ? Limite : Insuffisant;
                detailPag = Langue.T("Aucun fichier de pagination : cause connue de plantage mémoire et de blocages. Active « Taille gérée par le système » (SystemPropertiesPerformance.exe > Avancé > Mémoire virtuelle), sur un SSD.",
                                     "No page file: a known cause of out-of-memory crashes and freezes. Turn on \"System managed size\" (SystemPropertiesPerformance.exe > Advanced > Virtual memory), on an SSD.");
            }
            else if (gere) { verdictPag = Ok; detailPag = Langue.T("Taille gérée par Windows (recommandé).", "Size managed by Windows (recommended)."); }
            else if (present)
            {
                double maxGo = maxMo * 1048576.0 / Gio;
                verdictPag = maxGo >= 2 * ramGo - 1 ? Ok : maxGo >= ramGo - 1 ? Limite : Insuffisant;
                detailPag = verdictPag == Ok ? Langue.T($"Fichier de pagination personnalisé de {Go(maxMo * 1048576.0, 0)} Go.", $"Custom page file of {Go(maxMo * 1048576.0, 0)} GB.")
                    : Langue.T($"Fichier de pagination de {Go(maxMo * 1048576.0, 0)} Go : prévois au moins 2 fois la mémoire vive, ou la taille gérée par le système.",
                               $"Page file of {Go(maxMo * 1048576.0, 0)} GB: plan for at least 2 times your memory, or system managed size.");
            }
            else { verdictPag = Info; detailPag = Langue.T("Configuration du fichier de pagination non lisible.", "Page file configuration could not be read."); }
            P("pagination", memG, Langue.T("Fichier de pagination", "Page file"), valPag, verdictPag, detailPag);
        }

        // ---------- Windows [README] ; 24H2 : indicatif
        var (nomWin, build) = VersionWindows();
        P("windows", Langue.T("Système", "System"), "Windows", nomWin, build >= 26100 ? Ok : build >= 19041 ? Limite : Insuffisant,
            build >= 26100 ? null
            : build >= 19041 ? Langue.T("Windows 11 24H2 ou plus récent est conseillé (indicatif).", "Windows 11 24H2 or newer is advised (indicative).")
            : Langue.T("Windows 10 version 2004 minimum.", "Windows 10 version 2004 minimum."));

        // ---------- disque : espace libre (caches de pipelines ~6 Go par version de pilote [README]) ; seuils indicatifs
        void LigneDisque(string id, string titre, string chemin)
        {
            var dsk = Disque(chemin);
            if (dsk == null) { P(id, Langue.T("Stockage", "Storage"), titre, "?", Info, Langue.T("Disque non lisible.", "Drive could not be read.")); return; }
            double libre = dsk.Value.libre / Gio;
            P(id, Langue.T("Stockage", "Storage"), titre, Langue.T($"{Go(dsk.Value.libre, 0)} Go libres sur {Path.GetPathRoot(chemin)}", $"{Go(dsk.Value.libre, 0)} GB free on {Path.GetPathRoot(chemin)}"),
                libre >= 30 ? Ok : libre >= 10 ? Limite : Insuffisant,
                libre >= 30 ? null
                : Langue.T("Le runner et ses caches de shaders (environ 6 Go par version de pilote) ont besoin de place : libère au moins 30 Go. Indicatif.",
                           "The runner and its shader caches (about 6 GB per driver version) need room: free at least 30 GB. Indicative."));
        }
        var racineLauncher = Path.GetPathRoot(Dossiers.App);
        var racineJeu = string.IsNullOrEmpty(dossierJeu) ? null : Path.GetPathRoot(dossierJeu);
        if (racineJeu != null && !string.Equals(racineJeu, racineLauncher, StringComparison.OrdinalIgnoreCase))
        {
            LigneDisque("disque-jeu", Langue.T("Disque du jeu", "Game drive"), dossierJeu);
            LigneDisque("disque-runner", Langue.T("Disque des runners", "Runners drive"), Dossiers.App);
        }
        else LigneDisque("disque", Langue.T("Disque (jeu et runners)", "Drive (game and runners)"), Dossiers.App);

        // ---------- verdict global
        int pire = pts.Where(x => x.Verdict != Info).Select(x => Rang(x.Verdict)).DefaultIfEmpty(0).Max();
        string global = pire == 2 ? Insuffisant : pire == 1 ? Limite : Ok;
        string resume = global == Ok ? Langue.T("Ton PC remplit les conditions du runner.", "Your PC meets the runner's requirements.")
            : global == Limite ? Langue.T("Ton PC peut faire tourner le runner, avec des points à surveiller.", "Your PC can run the runner, with points to watch.")
            : Langue.T("Ton PC ne remplit pas toutes les conditions : le runner risque de ne pas démarrer ou de planter.", "Your PC does not meet every requirement: the runner may fail to start or crash.");

        return new
        {
            quand = DateTime.Now,
            global,
            resume,
            points = pts,
            recommandation = Recommander(carte, vramGo, ramGo, global, saveurActive),
            cartes = cartes.Select(x => new { nom = x.Nom, vendeur = x.Vendeur, vramGo = Math.Round(x.VramOctets / Gio, 1), principale = x == carte }).ToList(),
        };
    }

    // ================================================================ conseil : build du runner et profil
    static object Recommander(CartePC carte, double vramGo, double ramGo, string global, string saveurActive)
    {
        var notes = new List<string>();
        string build = null, texteBuild;
        if (carte == null || !carte.PeripheriqueCree)
            texteBuild = Langue.T("Pas de build adapté tant que Direct3D 12 ne fonctionne pas sur cette carte.", "No suitable build until Direct3D 12 works on this card.");
        else if (carte.IdVendeur == 0x10DE)
        {
            build = "NVIDIA";
            texteBuild = Langue.T("Build NVIDIA (l'archive sans « amd » dans son nom).", "NVIDIA build (the archive without \"amd\" in its name).");
            // Même seuil que le diagnostic : 2048 Mo au-delà de 8,5 Go de mémoire vidéo, 1024 Mo sinon.
            int mbConseil = vramGo > 8.5 ? 2048 : 1024;
            notes.Add(Langue.T(
                $"Exécute une fois « T2sDaddy.exe nv-profile --mb {mbConseil} » (ou larp.exe selon le runner) dans PowerShell administrateur, ou le bouton du diagnostic, pour agrandir la réserve de shaders. À refaire après chaque mise à jour du pilote NVIDIA, qui la remet à 512 Mo.",
                $"Run \"T2sDaddy.exe nv-profile --mb {mbConseil}\" once (or larp.exe depending on the runner) in an administrator PowerShell, or use the diagnosis button, to enlarge the shader heap. Do it again after each NVIDIA driver update, which resets it to 512 MB."));
        }
        else if (carte.IdVendeur is 0x1002 or 0x1022)
        {
            build = "AMD";
            texteBuild = Langue.T("Build AMD (l'archive avec « amd » dans son nom).", "AMD build (the archive with \"amd\" in its name).");
        }
        else
            texteBuild = Langue.T("Pas de build dédié connu pour cette carte : essaie le build NVIDIA ou AMD, non vérifié.", "No known dedicated build for this card: try the NVIDIA or AMD build, unverified.");

        if (build != null && !string.IsNullOrEmpty(saveurActive) && !string.Equals(saveurActive, build, StringComparison.OrdinalIgnoreCase))
            notes.Add(Langue.T($"Ton runner actif est un build {saveurActive} : le build {build} est conseillé pour cette carte.", $"Your active runner is a {saveurActive} build: the {build} build is advised for this card."));

        // Profil : selon la mémoire vidéo [SETUP4], un cran plus bas si la mémoire vive est juste.
        string profil = null, nomProfil = null, texteProfil;
        if (carte == null || !carte.PeripheriqueCree || global == Insuffisant)
            texteProfil = Langue.T("Corrige d'abord les points insuffisants, puis relance la vérification.", "Fix the insufficient points first, then check again.");
        else
        {
            int niveau = vramGo >= 15 ? 2 : vramGo >= 11.5 ? 1 : 0;
            if (ramGo < 23.5 && niveau > 0) niveau--;
            (profil, nomProfil) = niveau == 2 ? ("qualite", Langue.T("Qualité", "Quality")) : niveau == 1 ? ("equilibre", Langue.T("Équilibré", "Balanced")) : ("performance", "Performance");
            texteProfil = Langue.T($"Profil conseillé pour commencer : {nomProfil}. Le test automatique du launcher affine ensuite selon ton PC.", $"Profile advised to start with: {nomProfil}. The launcher's automatic test then fine-tunes it for your PC.");
        }
        if (vramGo > 0 && vramGo < 11.5 && carte != null && carte.PeripheriqueCree)
            notes.Add(Langue.T("Lance le runner en Series S (réglage « console » du runner).", "Launch the runner as Series S (the runner's \"console\" setting)."));
        return new { build, texteBuild, profil, nomProfil, texteProfil, notes };
    }
}
