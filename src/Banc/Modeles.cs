namespace Leonida;

// Ce qu'on demande au banc : plusieurs variantes (runner + preset + réglages en plus), jouées
// chacune « Passages » fois en alternance (A, B, A, B), depuis une copie de la sauvegarde du joueur.
sealed class PlanTest
{
    public string Nom, Type;                      // runners | configs | reglage | balayage | auto
    public int Passages = 2;
    public string Sauvegarde;                     // runner dont la sauvegarde et les réglages servent de base
    public string Depart;                         // sauvegarde de départ : vide = la plus récente · emp:<conteneur> · gardee:<id>
    public List<VarianteTest> Variantes = new();
    public bool AppliquerMeilleur;                // test du premier lancement : applique la meilleure config
}

sealed class VarianteTest
{
    public string Id, Etiquette, Detail, Runner, Preset;   // Preset : profil:… ou config:…, vide = réglages de base
    public List<Changement> Changements = new();          // par-dessus le preset
}

// Un relevé par seconde pendant une phase.
sealed class Echantillon
{
    public double T;
    public int? Fps, FpsEcran, Draws;
    public double? Ms;
    public int? Gpu, VramMo, Temp, Mhz;
    public double? Watts;
    public double Cpu, CpuJeu;
    public int RamMo, RamJeuMo;
    public float[] Coeurs;
    public bool Focus;
}

sealed class StatsPhase
{
    public int N, Med, P5, Min, Sous30;
    public double Moy;
    public int? EcranMed, GpuMed, VramMax, TempMax, MhzMed;
    public double? WattsMed;
    public double CpuMed, CpuJeuMed, CpuMax1;
    public int RamMax, RamJeuMax;
    public double[] Coeurs;
}

sealed class Passage
{
    public int N;
    public string Etat = "attente";               // attente | ok | echec | annule
    public string Erreur, Debut;
    public int? ChargementS;
    public bool Perturbe;
    public StatsPhase Immobile, Marche;
    public string CaptureImmobile, CaptureMarche, BrutImmobile, BrutMarche;
    public List<int> CourbeImmobile = new(), CourbeMarche = new();
}

sealed class ResultatVariante
{
    public string Id, Etiquette, Detail, Runner, RunnerNom, PresetNom;
    public List<LigneHisto> Reglages = new();     // ce qui diffère des réglages de base
    public List<Passage> Passages = new();
    public StatsPhase Immobile, Marche;
    public double? Score;                          // médiane immobile + marche, pour classer
}

sealed class Verdict
{
    public string Texte, Gagnant, Image;
    public List<string> Notes = new();
}

sealed class ResultatTest
{
    public string Id, Nom, Type, Date, Fin, Etat, Erreur, Sauvegarde, SauvegardeNom, DepartNom, Affichage;
    public int Passages;
    public object Pc;
    public string[] TypesCoeurs;                   // « P » ou « E » par cœur logique (processeurs hybrides)
    public List<ResultatVariante> Variantes = new();
    public Verdict Verdict;
    public bool Recap;
    public string Applique;                        // test auto : nom de la config appliquée
}

// Résumé pour la liste des tests.
sealed class ResumeTest
{
    public string Id, Nom, Type, Date, Etat, Verdict;
    public List<string> Variantes;
    public string Vignette;
}
