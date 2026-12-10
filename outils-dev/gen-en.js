'use strict';
// Générateur de ui/en.js (dictionnaire exact + motifs). Usage : node gen-en.js <sortie>
const fs = require('fs');
const sortie = process.argv[2];

const dico = {};
const motifs = [];
const norm = s => s.replace(/\s+/g, ' ').trim();
function D(fr, en) {
  const k = norm(fr);
  if (dico[k] != null && dico[k] !== en) console.error('CONFLIT dico :', k, '|', dico[k], '|', en);
  dico[k] = en;
}
function M(rx, rep) {
  if (!(rx instanceof RegExp)) rx = new RegExp(rx);
  if (rx.flags) throw new Error('pas de drapeau : ' + rx);
  if (!rx.source.startsWith('^') || !rx.source.endsWith('$')) throw new Error('ancre manquante : ' + rx);
  motifs.push([rx, rep]);
}
const E = s => s.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
// Décale les {n} d'un fragment de remplacement en $<n+decalage>.
const decale = (rep, d) => rep.replace(/\{(\d+)\}/g, (_, n) => '$' + (Number(n) + d));
const NUM = '(\\d[\\d.,]*(?: \\d{3})*)';

/* ============================== DICTIONNAIRE ============================== */

// ---- fenêtre, dock (index.html)
D('Réduire', 'Minimize');
D('Fermer', 'Close');
D('Accueil', 'Home');
D('Réglages', 'Settings');

// ---- accueil (app.js)
D('Test automatique en cours', 'Automatic test running');
D('Prêt', 'Ready');
D('Démarrage', 'Starting');
D('Chargement', 'Loading');
D('Arrêt', 'Stopping');
D('En jeu', 'In game');
D('En direct', 'Live');
D('fps de base', 'base fps');
D('Puissance', 'Power');
D('de base (avant génération)', 'base (before frame generation)');
D("Aucune session pour l'instant", 'No session yet');
D('Session terminée', 'Session ended');
D('Durée', 'Duration');
D('Moyenne', 'Average');
D('5 % bas', '5% low');
D('Plantage', 'Crash');
D('Oui', 'Yes');
D('Non', 'No');
D('Voir le rapport', 'View report');
D('JOUER', 'PLAY');
D('ARRÊT…', 'STOPPING…');
D('ARRÊTER', 'STOP');
D('Ajouter un runner', 'Add a runner');

// ---- réglages
D('Par défaut', 'Default');
D('Revenir au réglage du jeu', "Back to the game's setting");
D('Vide', 'Empty');
D('Changement non appliqué', 'Change not applied');
D("Pas d'essentiels pour ce runner", 'No essentials for this runner');
D('Tous ses réglages sont dans Avancé.', 'All its settings are in Advanced.');
D('Lecture impossible', "Can't read it");
D("Ce fichier n'existe pas encore : lance le jeu une fois pour qu'il soit créé.", "This file doesn't exist yet: start the game once to create it.");
D('Rien à régler au lancement', 'Nothing to set at launch');
D('Ce runner ne déclare pas de réglages de lancement.', 'This runner has no launch settings.');
D('Chercher un réglage (ombres, eau, textures…)', 'Search a setting (shadows, water, textures…)');
D('Aucun réglage trouvé', 'No setting found');
D('Essaie un autre mot : ombre, reflet, eau, texture, distance…', 'Try another word: shadow, reflection, water, texture, distance…');
D("Lecture de l'historique…", 'Loading history…');
D("Aucun changement pour l'instant", 'No changes yet');
D("Chaque réglage appliqué, preset chargé ou retour arrière sera noté ici, avec une copie des fichiers d'avant.", 'Every applied setting, loaded preset or undo is logged here, with a copy of the files from before.');
D("Revenir à l'état d'avant", 'Go back to before');
D('Essentiels', 'Essentials');
D('Lancement', 'Launch');
D('Avancé', 'Advanced');
D('Historique', 'History');
D('Aucun runner', 'No runner');
D("Ajoute un runner dans l'onglet Runners.", 'Add a runner in the Runners tab.');
D('Lecture des réglages…', 'Loading settings…');
D("Le jeu tourne : les réglages sont en lecture seule jusqu'à sa fermeture.", 'The game is running: settings are read-only until it closes.');
D('Annuler', 'Cancel');
D('Appliquer', 'Apply');
D('Réglages du jeu', 'Game settings');
D('· Lancement', '· Launch');

// ---- presets
D('Profil prêt', 'Ready-made profile');
D('Ta config', 'Your config');
D('Chargé', 'Loaded');
D('Enregistrer la config actuelle', 'Save current config');
D('Importer…', 'Import…');
D('Profils prêts', 'Ready-made profiles');
D('Mes configs', 'My configs');
D('Aucune config enregistrée.', 'No saved config yet.');
D('Lecture…', 'Loading…');
D('Choisis un preset', 'Pick a preset');
D('Tu verras exactement ce qui change avant de le charger.', "You'll see exactly what changes before you load it.");
D('Comparaison avec tes réglages…', 'Comparing with your settings…');
D("Rien ne change : c'est déjà ta config actuelle.", 'Nothing changes: this is already your current config.');
D('Ce qui change si tu le charges', 'What changes if you load it');
D('Charger', 'Load');
D('Dupliquer', 'Duplicate');
D('Exporter…', 'Export…');
D('Renommer', 'Rename');
D('Remplacer par les réglages actuels', 'Replace with current settings');
D('Supprimer', 'Delete');
D('Ferme le jeu pour charger un preset.', 'Close the game to load a preset.');

// ---- runners
D('Introuvable', 'Not found');
D('Utilisé', 'In use');
D('Utiliser ce runner', 'Use this runner');
D('Ouvrir le dossier', 'Open folder');
D('Journal', 'Log');
D('Plantages', 'Crashes');
D('Retirer', 'Remove');
D('Carte graphique', 'Graphics card');
D('Mémoire vidéo', 'Video memory');
D('Processeur', 'CPU');
D('Mémoire vive', 'RAM');
D('Écran', 'Screen');
D('Fréquence', 'Refresh rate');
D('Vérifier les mises à jour', 'Check for updates');
D('Ajouter un runner…', 'Add a runner…');
D('Ajoute ton premier runner : choisis son programme, le launcher reconnaît le reste.', 'Add your first runner: pick its program, the launcher recognizes the rest.');
D('Langue', 'Language');
D('Vérifier les mises à jour du launcher', 'Check for launcher updates');
D('Ce PC', 'This PC');
D('Ancien launcher (mises à jour)', 'Old launcher (updates)');
D('Fenêtre de Causeway', 'Causeway window');

// ---- menus, dialogues, toasts (app.js)
D('· introuvable', '· not found');
D('Gérer les runners', 'Manage runners');
D('Arrêter le jeu ?', 'Stop the game?');
D("Le jeu se ferme tout de suite. Ce qui n'est pas sauvegardé est perdu.", 'The game closes right away. Anything not saved is lost.');
D('Arrêter le jeu', 'Stop the game');
D('Rien à changer.', 'Nothing to change.');
D("Revenir à l'état d'avant ?", 'Go back to before?');
D("Les fichiers reprennent les valeurs d'avant ce changement. Ce retour est lui-même noté dans l'historique.", 'The files get back their values from before this change. This undo is logged in the history too.');
D('Revenir', 'Go back');
D('Déjà dans cet état.', 'Already in that state.');
D('Une photo complète de tes réglages actuels, que tu pourras recharger plus tard.', 'A full snapshot of your current settings that you can load again later.');
D('Nom', 'Name');
D('Enregistrer', 'Save');
D('Config importée.', 'Config imported.');
D('Config exportée.', 'Config exported.');
D('Copie créée dans Mes configs.', 'Copy created in My configs.');
D('Renommer la config', 'Rename config');
D('La config prend la valeur de tous tes réglages actuels.', 'The config takes on all your current settings.');
D('Remplacer', 'Replace');
D("Le fichier part dans la corbeille du launcher (dossier donnees\\corbeille) : rien n'est effacé pour de bon.", "The file goes to the launcher's recycle bin (donnees\\corbeille folder): nothing is deleted for good.");
D('Le launcher est à jour.', 'The launcher is up to date.');
D('Tout est à jour.', 'Everything is up to date.');
D("Sa fiche part dans la corbeille du launcher. Rien n'est effacé dans le dossier du runner, ni ses réglages, ni ses sauvegardes.", "Its entry goes to the launcher's recycle bin. Nothing is deleted from the runner's folder: not its settings, not its saves.");
D("Le jeu a planté. Le rapport est sur l'accueil.", 'The game crashed. The report is on the Home tab.');
D("Le launcher n'a pas pu démarrer", "The launcher couldn't start");
D('Hors du launcher', 'Outside the launcher');
D('Erreur', 'Error');
D('Préparation', 'Preparing');

// ---- tests (tests.js)
D('Runner contre runner', 'Runner vs runner');
D('Mêmes réglages, deux runners ou plus', 'Same settings, two or more runners');
D('Config contre config', 'Config vs config');
D('Même runner, plusieurs configs', 'Same runner, several configs');
D('Un réglage A / B', 'One setting, A / B');
D('Une seule valeur change', 'Only one value changes');
D("Balayage d'un réglage", 'Setting sweep');
D("Toutes les valeurs d'un réglage", 'Every value of one setting');
D("Aucun test pour l'instant", 'No tests yet');
D("Un test lance le jeu tout seul, mesure chaque variante au même endroit, capture l'image et compare. Tu n'as rien à faire.", "A test starts the game by itself, measures each variant at the same spot, takes screenshots and compares. You don't have to do anything.");
D('Trouver les meilleurs réglages', 'Find the best settings');
D('Nouveau test', 'New test');
D('Tests précédents', 'Previous tests');
D('En cours', 'Running');
D('Annulé', 'Cancelled');
D('Échec', 'Failed');
D('Meilleurs réglages', 'Best settings');
D('Meilleurs réglages pour ce PC', 'Best settings for this PC');
D('de base', 'base');
D('Test en cours', 'Test running');
D('Annuler le test', 'Cancel test');
D("Le jeu n'est plus au premier plan : clique dans sa fenêtre pour que le test continue.", 'The game is no longer in front: click its window so the test can continue.');
D("Le jeu s'ouvre et se ferme tout seul. Ne touche ni au clavier ni à la souris jusqu'à la fin.", "The game opens and closes by itself. Don't touch the keyboard or mouse until it's done.");
D('Copie de ta sauvegarde', 'Copying your save');
D('Analyse des résultats', 'Analyzing results');
D('· moteur introuvable', '· engine not found');
D('Runners à comparer', 'Runners to compare');
D('Réglages du jeu et sauvegarde', 'Game settings and save');
D("Tous les runners jouent avec exactement les mêmes réglages du jeu, depuis une copie de cette sauvegarde. Ta vraie sauvegarde n'est jamais touchée.", 'Every runner plays with exactly the same game settings, from a copy of this save. Your real save is never touched.');
D('Réglages actuels', 'Current settings');
D("· tels qu'ils sont maintenant", '· as they are now');
D('· profil prêt', '· ready-made profile');
D('· ta config', '· your config');
D('Configs à comparer', 'Configs to compare');
D('Chaque config est posée sur une copie de tes réglages : les vrais ne changent pas.', "Each config is applied to a copy of your settings: the real ones don't change.");
D('Réglage', 'Setting');
D('Choisir…', 'Choose…');
D('Valeurs comparées', 'Values compared');
D('Valeurs testées', 'Values tested');
D('Les 8 premières valeurs seulement.', 'Only the first 8 values.');
D('Précision', 'Accuracy');
D('Passages', 'Passes');
D('1 passage · rapide', '1 pass · quick');
D('2 passages · fiable', '2 passes · reliable');
D('3 passages · très fiable', '3 passes · very reliable');
D("Au même endroit, deux mesures varient d'environ ±2 fps. Avec plusieurs passages, joués en alternance (A, B, A, B), un écart se distingue du hasard.", 'At the same spot, two measurements vary by about ±2 fps. With several passes played in turns (A, B, A, B), a real gap stands out from chance.');
D('Ferme le jeu avant de lancer un test.', 'Close the game before starting a test.');
D('Choisis au moins deux runners.', 'Pick at least two runners.');
D('Aucun runner testable.', 'No testable runner.');
D('Choisis au moins deux configs.', 'Pick at least two configs.');
D('Choisis un réglage.', 'Pick a setting.');
D('Choisis les deux valeurs.', 'Pick both values.');
D('Les deux valeurs sont identiques.', 'Both values are the same.');
D("Ce réglage n'a pas assez de valeurs.", "This setting doesn't have enough values.");
D('Lancer le test', 'Start test');
D('Aucun runner testable', 'No testable runner');
D("Les tests automatiques ont besoin d'un runner LARP (ou dérivé, comme Causeway) installé.", 'Automatic tests need an installed LARP runner (or one based on it, like Causeway).');
D('Résultat', 'Result');
D("Copier l'image récap", 'Copy summary image');
D('Test en cours : les résultats se remplissent au fil des essais.', 'Test running: results fill in run by run.');
D('Test annulé : résultats partiels.', 'Test cancelled: partial results.');
D("Le test n'a pas abouti.", "The test didn't finish.");
D("Images par seconde (de base, avant génération d'images)", 'Frames per second (base fps, before frame generation)');
D('Captures', 'Screenshots');
D('Charge des composants', 'Hardware load');
D('Pas encore de mesure.', 'No measurements yet.');
D('Variante', 'Variant');
D('Immobile', 'Standing still');
D('Sous 30', 'Below 30');
D('En marchant', 'Walking');
D('Images par seconde pendant chaque phase, une courbe par variante', 'Frames per second during each phase, one line per variant');
D('Une courbe par variante (moyenne des passages, seconde par seconde). Pointillés : 30 fps.', 'One line per variant (average of the passes, second by second). Dotted line: 30 fps.');
D('Gauche', 'Left');
D('Droite', 'Right');
D('Ajuster à la fenêtre', 'Fit to window');
D('Taille réelle', 'Actual size');
D('Pas de capture pour cette phase.', 'No screenshot for this phase.');
D('Pas de capture', 'No screenshot');
D("Fais glisser pour comparer. Même sauvegarde et même vue pour toutes les variantes ; les passants et la lumière peuvent bouger un peu d'un essai à l'autre.", 'Drag to compare. Same save and same view for every variant; passers-by and lighting can shift a little from one run to the next.');
D('Captures étiquetées (ce qui est testé et les fps en haut à gauche), prêtes à partager.', "Labeled screenshots (what's tested and the fps in the top left), ready to share.");
D('Charge (médiane)', 'Load (median)');
D('Mémoire vidéo (max)', 'Video memory (max)');
D('Puissance (médiane)', 'Power (median)');
D('Température (max)', 'Temperature (max)');
D('Fréquence (médiane)', 'Clock speed (median)');
D('Charge totale (médiane)', 'Total load (median)');
D('Part du jeu (médiane)', "Game's share (median)");
D('Cœur le plus chargé (moyenne)', 'Busiest core (average)');
D('Utilisée par le PC (max)', 'Used by the PC (max)');
D('Utilisée par le jeu (max)', 'Used by the game (max)');
D('Charge de chaque cœur logique (moyenne)', 'Load of each logical core (average)');
D('Charge de chaque cœur logique (moyenne) · P = cœur performance, E = cœur économe', 'Load of each logical core (average) · P = performance core, E = efficiency core');
D('Réglages de chaque variante', 'Settings of each variant');
D('Par rapport aux réglages copiés avec la sauvegarde.', 'Compared with the settings copied along with the save.');
D('Lancer le test ?', 'Start the test?');
D('Lancer', 'Start');
D('Annuler le test ?', 'Cancel the test?');
D('Le jeu se ferme. Les essais déjà finis restent dans les résultats.', 'The game closes. Runs already finished stay in the results.');
D('Continuer le test', 'Keep testing');
D('Pas de profils prêts pour ce runner.', 'No ready-made profiles for this runner.');
D('Trouver les meilleurs réglages ?', 'Find the best settings?');
D('Plus tard', 'Later');
D('Clic : taille réelle · Échap : fermer', 'Click: actual size · Esc: close');
D('Image récap copiée : colle-la dans Discord ou Reddit.', 'Summary image copied: paste it into Discord or Reddit.');
D("Le dossier du test part dans la corbeille du launcher : rien n'est effacé pour de bon.", "The test folder goes to the launcher's recycle bin: nothing is deleted for good.");
D("Test terminé : résultats dans l'onglet Tests.", 'Test finished: results are in the Tests tab.');
D("Aucune mesure n'a abouti.", 'No measurement succeeded.');

// ---- installation, dossier du jeu, bienvenue (installation.js)
D('Fichier', 'File');
D('· conseillé pour ce PC', '· recommended for this PC');
D('Installer ce runner', 'Install this runner');
D("· une vraie copie : l'original n'est pas touché", "· a real copy: the original isn't touched");
D('Utiliser ce runner pour jouer', 'Use this runner to play');
D('Installer', 'Install');
D('Ajouter un runner depuis un lien', 'Add a runner from a link');
D('Un lien GitHub (dépôt ou version), un partage GoFile ou un lien direct vers un .zip, .7z ou .exe.', 'A GitHub link (repo or release), a GoFile share, or a direct link to a .zip, .7z or .exe.');
D('Lien', 'Link');
D('https://github.com/… ou https://gofile.io/d/…', 'https://github.com/… or https://gofile.io/d/…');
D('Continuer', 'Continue');
D('Lecture du lien…', 'Reading the link…');
D("Partage GoFile. N'installe que des runners de sources que tu connais.", 'GoFile share. Only install runners from sources you know.');
D("Lien direct. N'installe que des runners de sources que tu connais.", 'Direct link. Only install runners from sources you know.');
D("L'archive est décompressée dans le dossier « installations » du launcher.", "The archive is extracted into the launcher's “installations” folder.");
D('Programme', 'Program');
D('lue dans BUILD.txt', 'read from BUILD.txt');
D('Ajouter', 'Add');
D('Recherche du jeu sur tes disques…', 'Searching your drives for the game…');
D('Jeu introuvable. Choisis son dossier à la main.', 'Game not found. Choose its folder yourself.');
D('Dossier du jeu enregistré.', 'Game folder saved.');
D('Jeu', 'Game');
D('Dossier du jeu', 'Game folder');
D('Jeu introuvable', 'Game not found');
D('Le dossier qui contient game_scarlett_master.exe (les fichiers du jeu ne sont pas fournis).', 'The folder that contains game_scarlett_master.exe (game files are not included).');
D('Rechercher', 'Search');
D('Choisir le dossier…', 'Choose folder…');
D('Mettre à jour et redémarrer', 'Update and restart');
D('Bienvenue', 'Welcome');
D('Trois étapes, puis tu joues.', 'Three steps, then you play.');
D('Le jeu', 'The game');
D('Chercher ailleurs', 'Search elsewhere');
D('Rechercher le jeu', 'Find the game');
D('Le runner', 'The runner');
D('Les réglages', 'The settings');
D("Un test automatique d'environ 10 min essaie plusieurs réglages sur ton PC et garde le plus beau qui tient 30 fps.", 'An automatic test of about 10 min tries several settings on your PC and keeps the best-looking one that holds 30 fps.');
D('Trouver mes réglages', 'Find my settings');
D('Depuis un lien', 'From a link');
D('· GitHub, GoFile, lien direct', '· GitHub, GoFile, direct link');
D('Depuis un fichier du PC', 'From a file on this PC');
D('· .zip, .7z, .rar ou programme', '· .zip, .7z, .rar or program');
D('Recherche de la dernière version', 'Looking for the latest version');
D("Runner mis à jour. L'ancienne version est gardée à côté.", 'Runner updated. The old version is kept alongside.');
D('Mettre à jour le launcher ?', 'Update the launcher?');
D("Le launcher télécharge la nouvelle version, se ferme et redémarre tout seul. Tes runners, configs, tests et sauvegardes ne sont pas touchés ; l'ancienne version reste dans « ancienne-version ».", "The launcher downloads the new version, closes and restarts by itself. Your runners, configs, tests and saves aren't touched; the old version stays in “ancienne-version”.");
D('Mettre à jour', 'Update');

// ---- textes du programme (C#) : progression, détection, erreurs fixes
D('Décompression', 'Extracting');
D('Reconnaissance du runner', 'Detecting the runner');
D('Copie de tes sauvegardes et réglages', 'Copying your saves and settings');
D('Installation de la nouvelle version', 'Installing the new version');
D('Redémarrage du launcher…', 'Restarting the launcher…');
const DETECTION = [
  ['Installation LARP : lancement, réglages, presets et tests reconnus.', 'LARP install: launch, settings, presets and tests detected.'],
  ['Installation LARP Launcher : lancement, réglages et presets reconnus.', 'LARP Launcher install: launch, settings and presets detected.'],
  ['Installation LARP : lancement, réglages et presets reconnus.', 'LARP install: launch, settings and presets detected.'],
  ['Causeway : lancé en Series S sans sa fenêtre, réglages reconnus.', 'Causeway: started in Series S mode without its window, settings detected.'],
  ['Programme simple, avec des réglages de type LARP trouvés à côté.', 'Simple program, with LARP-style settings found next to it.'],
  ['Programme simple : il sera lancé tel quel, sans écran de réglages.', 'Simple program: it will start as is, with no settings screen.'],
];
for (const [fr, en] of DETECTION) D(fr, en);

D('Runner introuvable.', 'Runner not found.');
D("Aucun runner : ajoute-en un dans l'onglet Runners.", 'No runner: add one in the Runners tab.');
D('Un test automatique est en cours : attends sa fin ou annule-le.', 'An automatic test is running: wait for it to finish or cancel it.');
D('Le jeu tourne déjà.', 'The game is already running.');
D('Proposition manquante.', 'Missing runner details.');
D('Donne un nom au runner.', 'Give the runner a name.');
D('Plan de test manquant.', 'Missing test plan.');
D('Une installation est déjà en cours.', 'An installation is already running.');
D('Rien à installer.', 'Nothing to install.');
D('Ferme le jeu avant de mettre à jour.', 'Close the game before updating.');
D("Ce runner n'a pas été installé par le launcher : mets-le à jour avec son propre outil.", "This runner wasn't installed by the launcher: update it with its own tool.");
D("La nouvelle version n'est pas une installation LARP reconnue.", "The new version isn't a recognized LARP install.");
D('Aucune mise à jour du launcher disponible.', 'No launcher update available.');
D('Ferme le jeu (ou attends la fin du test) avant de mettre à jour.', 'Close the game (or wait for the test to finish) before updating.');
D('Le fichier téléchargé ne contient pas le launcher.', "The downloaded file doesn't contain the launcher.");
D('Colle un lien.', 'Paste a link.');
D("Ce lien n'est pas valide.", "This link isn't valid.");
D('Introuvable (lien mort ou dépôt privé).', 'Not found (dead link or private repo).');
D("Ce dépôt n'a publié aucune version.", "This repo hasn't published any release.");
D("GoFile n'a pas répondu.", "GoFile didn't answer.");
D('Ce partage GoFile est introuvable ou protégé par un mot de passe.', "This GoFile share can't be found or is password-protected.");
D('Ce partage GoFile ne contient aucun fichier.', 'This GoFile share has no files.');
D('Ce lien mène à une page web, pas à un fichier. Colle le lien de téléchargement direct.', 'This link leads to a web page, not a file. Paste the direct download link.');
D('Le site a renvoyé une page web au lieu du fichier (lien expiré ou protégé).', 'The site sent back a web page instead of the file (expired or protected link).');
D('Aucun programme trouvé dans ce fichier.', 'No program found in this file.');
D("Dossier du jeu introuvable : choisis-le dans l'onglet Runners.", 'Game folder not found: choose it in the Runners tab.');
D('Le jeu tourne : ferme-le avant de changer les réglages (le menu F10 réécrit ces fichiers).', 'The game is running: close it before changing settings (the F10 menu rewrites these files).');
D("Entrée d'historique introuvable.", 'History entry not found.');
D('Profil introuvable.', 'Profile not found.');
D('Donne un nom à la config.', 'Give the config a name.');
D('Seules tes configs peuvent être remplacées.', 'Only your configs can be replaced.');
D('Seules tes configs peuvent être renommées.', 'Only your configs can be renamed.');
D('Donne un nom.', 'Give it a name.');
D('Les profils prêts ne se suppriment pas.', "Ready-made profiles can't be deleted.");
D('Ce fichier ne contient aucun réglage.', 'This file has no settings.');
D('Un test est déjà en cours.', 'A test is already running.');
D('Le jeu tourne : ferme-le avant de lancer un test.', 'The game is running: close it before starting a test.');
D('Rien à tester.', 'Nothing to test.');
D('Il faut au moins deux choses à comparer.', 'You need at least two things to compare.');
D('8 variantes au plus par test.', '8 variants max per test.');
D('Dossier du jeu introuvable.', 'Game folder not found.');
D('Test introuvable.', 'Test not found.');
D('Test inconnu.', 'Unknown test.');
D('Ce test est en cours.', 'This test is running.');
D("Le jeu ne s'est pas lancé. Son journal en dit plus.", "The game didn't start. Its log has more details.");

// ---- libellés venant de fiches\larp.json (repli pour l'historique et les tests enregistrés en français)
// « Français » n'est volontairement PAS ici : c'est le bouton de choix de langue.
const VALEURS_FR = {
  'Bas': 'Low', 'Moyen': 'Medium', 'Élevé': 'High', 'Natif': 'Native', 'Ultra qualité': 'Ultra quality',
  'Qualité': 'Quality', 'Équilibré': 'Balanced', 'Complet': 'Full', '−1 niveau': '−1 level', '−2 niveaux': '−2 levels',
  'Centré': 'Centered', "Bords de l'écran": 'Screen edges', 'Anglais': 'English', 'Allemand': 'German', 'Polonais': 'Polish',
  'Turc': 'Turkish', 'Chinois simplifié': 'Chinese (Simplified)', 'Chinois traditionnel': 'Chinese (Traditional)',
  'Espagnol': 'Spanish', 'Portugais (Brésil)': 'Portuguese (Brazil)', 'Russe': 'Russian',
  'Par défaut (M)': 'Default (M)', 'Par défaut (60)': 'Default (60)', 'Sans bordure': 'Borderless', 'Fenêtré': 'Windowed',
  'Clavier': 'Keyboard', 'Celui du jeu': "Game's own", 'Celle du jeu': "Game's own", 'Natif (1)': 'Native (1)',
  'Qualité (0,667)': 'Quality (0.667)', 'Équilibré (0,58)': 'Balanced (0.58)', 'Performance (0,5)': 'Performance (0.5)',
  'Ultra perf. (0,33)': 'Ultra perf. (0.33)', 'Réduit': 'Reduced',
  'Image et affichage': 'Picture and display', 'Qualité graphique': 'Graphics quality',
  'Couche LARP (au démarrage)': 'LARP layer (at startup)', 'Affichage': 'Display',
  'Modèle DLSS': 'DLSS model', 'Résolution': 'Resolution', "Mode d'affichage": 'Display mode', 'Icônes des boutons': 'Button icons',
  'Fils de compilation': 'Compile threads', "Limite d'images": 'Frame limit', 'Budget de streaming': 'Streaming budget',
  'Échelle de rendu': 'Render scale', "Génération d'images": 'Frame generation', 'Gâchettes DualSense': 'DualSense triggers',
  "Qualité laissée au jeu (Series S), génération d'images 2x. Pour les cartes modestes.": 'Quality left to the game (Series S), 2x frame generation. For modest graphics cards.',
  "Lumière, ombres et reflets relevés, génération d'images 2x.": 'Lighting, shadows and reflections raised, 2x frame generation.',
  "Lumière, ombres, reflets, détail, végétation et netteté relevés, génération d'images 2x.": 'Lighting, shadows, reflections, detail, vegetation and sharpness raised, 2x frame generation.',
};
for (const [fr, en] of Object.entries(VALEURS_FR)) D(fr, en);
// Sous-titres du menu « Réglage » d'un nouveau test (section ou groupe d'essentiels).
for (const fr of ['Image et affichage', 'Qualité graphique', 'Couche LARP (au démarrage)', 'Qualité', 'Affichage']) D('· ' + fr, '· ' + VALEURS_FR[fr]);

/* ================================ MOTIFS ================================== */
// Ordre : du plus précis au plus général (le premier qui correspond gagne).

// ---- dates seules (quand() en français, au cas où une date arrive seule)
const MOIS = [['janv\\.', 'Jan'], ['févr\\.', 'Feb'], ['mars', 'Mar'], ['avr\\.', 'Apr'], ['mai', 'May'], ['juin', 'Jun'],
  ['juil\\.', 'Jul'], ['août', 'Aug'], ['sept\\.', 'Sep'], ['oct\\.', 'Oct'], ['nov\\.', 'Nov'], ['déc\\.', 'Dec']];
M(/^aujourd'hui à (\d{1,2}:\d{2})$/, 'today at $1');
M(/^hier à (\d{1,2}:\d{2})$/, 'yesterday at $1');
for (const [fr, en] of MOIS) M(`^le (\\d{1,2}) ${fr} à (\\d{1,2}:\\d{2})$`, `${en} $1 at $2`);

// ---- accueil
M(/^En jeu · (\d+) h (\d{2})$/, 'In game · $1h $2');
M(/^En jeu · (.+)$/, 'In game · $1');
M(/^(\d+) h (\d{2})$/, '$1h $2');
M(/^de base · (\d+) à l'écran$/, 'base · $1 on screen');
M(/^Dernière session · (.+)$/, 'Last session · $1');
M(/^Session terminée · (.+)$/, 'Session ended · $1');
M(/^Le jeu a planté ((?:today|yesterday) at .+), après (\d+) h (\d{2})\.$/, 'The game crashed $1, after $2h $3.');
M(/^Le jeu a planté ((?:today|yesterday) at .+), après (.+)\.$/, 'The game crashed $1, after $2.');
M(/^Le jeu a planté (.+), après (\d+) h (\d{2})\.$/, 'The game crashed on $1, after $2h $3.');
M(/^Le jeu a planté (.+), après (.+)\.$/, 'The game crashed on $1, after $2.');
M(/^· (\S+) disponible$/, '· $1 available');
M(/^(\S+) disponible$/, '$1 available');
M(/^Mettre à jour \((.+)\)$/, 'Update ($1)');

// ---- réglages
M(/^Remplacé au lancement par Lancement : (\S+) = ?(.*)$/, 'Overridden at launch by Launch: $1 = $2');
M(/^Remplacé au lancement par Options : (\S+) = ?(.*)$/, 'Overridden at launch by Options: $1 = $2');
M(/^Remplacé au lancement par le launcher : (\S+) = ?(.*)$/, 'Overridden at launch by the launcher: $1 = $2');
M(/^Remplacé au lancement par le runner : (\S+) = ?(.*)$/, 'Overridden at launch by the runner: $1 = $2');
M(/^Remplacé au lancement par (.+?) : (\S+) = ?(.*)$/, 'Overridden at launch by $1: $2 = $3');
M(/^Lecture impossible : (.+)$/, "Can't read it: $1");
M(/^(.+) · 1 changement$/, '$1 · 1 change');
M(/^(.+) · (\d+) changements$/, '$1 · $2 changes');
M(/^1 changement non appliqué$/, '1 change not applied');
M(/^(\d+) changements non appliqués$/, '$1 changes not applied');
M(/^Preset « (.+) »$/, 'Preset “$1”');
M(/^Retour avant « Réglages » \((\d{2}\/\d{2}) à (\d{1,2}:\d{2})\)$/, 'Back to before “Settings” ($1 at $2)');
M(/^Retour avant « Preset « (.+) » » \((\d{2}\/\d{2}) à (\d{1,2}:\d{2})\)$/, 'Back to before “Preset “$1”” ($2 at $3)');
M(/^Retour avant « (.+) » \((\d{2}\/\d{2}) à (\d{1,2}:\d{2})\)$/, 'Back to before “$1” ($2 at $3)');
M(/^Retour avant « (.+) » \((.+)\)$/, 'Back to before “$1” ($2)');

// ---- presets
M(/^(.*)· rangés par runner$/, '$1· sorted by runner');
M(/^Profil prêt · (\d+) réglage(s?)$/, 'Ready-made profile · $1 setting$2');
M(/^Ta config · (\d+) réglage(s?) · enregistrée le (.+)$/, 'Your config · $1 setting$2 · saved $3');
M(/^Ta config · (\d+) réglage(s?)$/, 'Your config · $1 setting$2');
M(/^1 réglage ignoré : ce runner ne les a pas\.$/, "1 setting skipped: this runner doesn't have it.");
M(/^(\d+) réglages ignorés : ce runner ne les a pas\.$/, "$1 settings skipped: this runner doesn't have them.");

// ---- toasts et dialogues (app.js)
M(/^1 réglage appliqué\. Retour possible dans l'historique\.$/, '1 setting applied. You can undo it in History.');
M(/^(\d+) réglages appliqués\. Retour possible dans l'historique\.$/, '$1 settings applied. You can undo them in History.');
M(/^1 réglage remis comme avant\.$/, '1 setting put back as before.');
M(/^(\d+) réglages remis comme avant\.$/, '$1 settings put back as before.');
M(/^« (.+) » chargé : 1 réglage changé\.$/, '“$1” loaded: 1 setting changed.');
M(/^« (.+) » chargé : (\d+) réglages changés\.$/, '“$1” loaded: $2 settings changed.');
M(/^Config « (.+) » enregistrée\.$/, 'Config “$1” saved.');
M(/^Remplacer « (.+) » \?$/, 'Replace “$1”?');
M(/^« (.+) » mise à jour\.$/, '“$1” updated.');
M(/^Supprimer « (.+) » \?$/, 'Delete “$1”?');
M(/^1 mise à jour disponible\.$/, '1 update available.');
M(/^(\d+) mises à jour disponibles\.$/, '$1 updates available.');
M(/^(.+) est à jour \((.+)\)\. L'ancienne version est gardée dans (.+)\.$/, '$1 is up to date ($2). The old version is kept in $3.');
M(/^(.+) est disponible\.$/, '$1 is available.');
M(/^Retirer (.+) \?$/, 'Remove $1?');
M(/^Runner : (.+)\.$/, 'Runner: $1.');

// ---- tests : en-tête (PC), liste, progression
M(/^(.+) · (\d+) Go · (.+) · (\d+) Go de RAM$/, '$1 · $2 GB · $3 · $4 GB RAM');
M(/^(.+) · (\d+) Go · (\d+) Go de RAM$/, '$1 · $2 GB · $3 GB RAM');
M(/^(.+) · (\d+) Go de RAM$/, '$1 · $2 GB RAM');
M(/^(\d+) Go de RAM$/, '$1 GB RAM');
for (const [fr, en] of [['Runner contre runner', 'Runner vs runner'], ['Config contre config', 'Config vs config'],
  ['Un réglage A / B', 'One setting, A / B'], ["Balayage d'un réglage", 'Setting sweep'], ['Meilleurs réglages', 'Best settings']])
  M(`^(.+) · ${E(fr)}$`, `$1 · ${en}`);

const ETAPES = [['préparation', 'preparing'], ['lancement du jeu', 'starting the game'], ['en jeu', 'in game'],
  ['mesure immobile', 'measuring standing still'], ['mesure en marchant', 'measuring while walking']];
for (const [fr, en] of ETAPES) M(`^Essai (\\d+) sur (\\d+) · (.+) · ${E(fr)}$`, `Run $1 of $2 · $3 · ${en}`);
M(/^Essai (\d+) sur (\d+) · (.+) · chargement \((\d+) s\)$/, 'Run $1 of $2 · $3 · loading ($4 s)');
M(/^Essai (\d+) sur (\d+) · (.+) · stabilisation \((\d+) s\)$/, 'Run $1 of $2 · $3 · settling ($4 s)');

// ---- nouveau test
M(/^(\d+) essai(s?) · environ (\d+) min$/, '$1 run$2 · about $3 min');
M(/^Chaque essai : chargement, (\d+) s immobile caméra tournée vers le décor, (\d+) s en marchant, deux captures\. Le PC doit rester libre\.$/,
  'Each run: loading, $1 s standing still with the camera facing the scenery, $2 s walking, two screenshots. Leave the PC alone.');
M(/^Valeur actuelle : (.+)\. Tout le reste reste identique\.$/, 'Current value: $1. Everything else stays the same.');
M(/^Environ (\d+) min\. Le jeu va s'ouvrir et se fermer 1 fois tout seul\. Ne touche ni au clavier ni à la souris pendant ce temps : le test envoie lui-même les touches au jeu\.$/,
  "About $1 min. The game will open and close once by itself. Don't touch the keyboard or mouse in the meantime: the test sends the keys to the game itself.");
M(/^Environ (\d+) min\. Le jeu va s'ouvrir et se fermer (\d+) fois tout seul\. Ne touche ni au clavier ni à la souris pendant ce temps : le test envoie lui-même les touches au jeu\.$/,
  "About $1 min. The game will open and close $2 times by itself. Don't touch the keyboard or mouse in the meantime: the test sends the keys to the game itself.");
M(/^Le launcher essaie les profils (.+) avec (.+), depuis une copie de ta sauvegarde \(environ (\d+) min\), puis applique le plus beau qui tient 30 fps\. Tes réglages actuels restent dans l'historique\. Ne touche pas au PC pendant le test\.$/,
  "The launcher tries the profiles $1 with $2, from a copy of your save (about $3 min), then applies the best-looking one that holds 30 fps. Your current settings stay in the history. Don't touch the PC during the test.");
M(/^Pas de profils prêts pour (.+)\.$/, 'No ready-made profiles for $1.');

// ---- résultat d'un test : ligne d'infos (date · passages · affichage · sauvegarde)
{
  const P = [['1 passage par variante', '1 pass per variant', 0], ['(\\d+) passages par variante', '{1} passes per variant', 1]];
  const A = [[' · (\\d+×\\d+) sans bordure', ' · {1} borderless', 1], ['( · \\d+×\\d+ borderless)', '{1}', 1], ['', '', 0]];
  const S = [[' · copie de la sauvegarde de (.+)', ' · save copied from {1}', 1], ['', '', 0]];
  for (const [pf, pe, pn] of P)
    for (const [af, ae, an] of A)
      for (const [sf, se] of S)
        M(`^(.+?) · ${pf}${af}${sf}$`, `$1 · ${decale(pe, 1)}${decale(ae, 1 + pn)}${decale(se, 1 + pn + an)}`);
}
M(/^« (.+) » a été appliquée à tes réglages \(retour possible dans Réglages › Historique\)\.$/, '“$1” was applied to your settings (you can undo it in Settings › History).');

// ---- verdicts enregistrés en français (Banc.cs, Juger) : phrase principale × remarque sur l'image
{
  const V = [
    ['« (.+) » est la plus belle config qui tient 30 fps sur ton PC \\((\\d+) fps immobile, (\\d+) en marchant\\)\\.', '“{1}” is the best-looking config that holds 30 fps on your PC ({2} fps standing still, {3} walking).'],
    ['Aucune config ne tient 30 fps partout ; « (.+) » est la plus fluide \\((\\d+) fps\\)\\.', 'No config holds 30 fps everywhere; “{1}” is the smoothest ({2} fps).'],
    ['Seul « (.+) » a pu être mesuré \\((\\d+) fps\\)\\.', 'Only “{1}” could be measured ({2} fps).'],
    ["Le plus rapide : ([A-H]) « (.+) » \\((\\d+) fps\\)\\. A n'a pas pu être mesuré\\.", 'Fastest: {1} “{2}” ({3} fps). A could not be measured.'],
    ['Pas de différence mesurable : (\\d+) et (\\d+) fps \\(écart sous le bruit de ±2 fps\\)\\.', 'No measurable difference: {1} and {2} fps (gap within the ±2 fps noise).'],
    ['Les deux premiers se valent : ([A-H]) et ([A-H]) à moins de 2 fps \\((\\d+) fps\\)\\.', 'The top two are equal: {1} and {2} within 2 fps ({3} fps).'],
    ['([A-H]) « (.+) » : \\+(\\d+) fps \\(([+-]?\\d+) %\\) par rapport à ([A-H])\\.', '{1} “{2}”: +{3} fps ({4}%) compared with {5}.'],
  ];
  const fin = " \\(comparaison automatique, à vérifier à l'œil\\)\\.";
  const finEn = ' (automatic comparison, check with your own eyes).';
  const I = [
    ['Image identique, aux variations naturelles près', 'Same image, apart from natural variation'],
    ['Image différente : compare les captures', 'Different image: compare the screenshots'],
    ['Image quasi identique', 'Nearly identical image'],
    ["Légères différences d'image", 'Slight image differences'],
  ];
  for (const [vf, ve] of V) {
    for (const [imf, ime] of I) M(`^${vf} · ${E(imf)}${fin}$`, `${decale(ve, 0)} · ${ime}${finEn}`);
    M(`^${vf}$`, decale(ve, 0));
  }
}

// ---- remarques des verdicts (françaises, ou anglaises avec un message d'erreur resté en français)
const ERREURS = [
  ["Le jeu ne s'est pas lancé\\. Dernière ligne du journal : (.+)", "The game didn't start. Last line of the log: {1}", 1],
  ["Le jeu s'est fermé pendant le chargement\\. Dernière ligne du journal : (.+)", 'The game closed while loading. Last line of the log: {1}', 1],
  ["Le jeu ne s'est pas lancé\\.", "The game didn't start.", 0],
  ["Le jeu s'est fermé pendant le chargement\\.", 'The game closed while loading.', 0],
  ['Toujours pas en jeu après (\\d+) min\\.', 'Still not in game after {1} min.', 1],
  ["Le jeu s'est fermé pendant la mesure \\(immobile\\)\\.", 'The game closed during the standing-still measurement.', 0],
  ["Le jeu s'est fermé pendant la mesure \\(marche\\)\\.", 'The game closed during the walking measurement.', 0],
  ["Dossier du jeu introuvable : choisis-le dans l'onglet Runners\\.", 'Game folder not found: choose it in the Runners tab.', 0],
  ['options\\.ini : frame_rate = (.+) \\(30, 40, 50 ou 60 attendu\\)\\.', 'options.ini: frame_rate = {1} (30, 40, 50 or 60 expected).', 1],
  ['options\\.ini : stream_budget = (.+)\\.', 'options.ini: stream_budget = {1}.', 1],
  ['larp\\.exe introuvable : (.+)', 'larp.exe not found: {1}', 1],
  ['Programme introuvable : ?(.*)', 'Program not found: {1}', 1],
  ['(.+) ne peut pas être testé automatiquement \\(son moteur LARP est introuvable\\)\\.', "{1} can't be tested automatically (its LARP engine wasn't found).", 1],
  ['(.+) ne peut pas être testé automatiquement\\.', "{1} can't be tested automatically.", 1],
];
for (const [pf, pe] of [['([A-H]) : (\\d+) essai\\(s\\) raté\\(s\\) — ', '$1: $2 failed run(s) — '], ['([A-H]): (\\d+) failed run\\(s\\) — ', '$1: $2 failed run(s) — ']]) {
  for (const [ef, ee] of ERREURS) M(`^${pf}${ef}$`, pe + decale(ee, 2));
  if (pf.startsWith('([A-H]) :')) M(`^${pf}(.+)$`, pe + '$3');
}
M(/^([A-H]) : le jeu n'était pas toujours au premier plan, ces secondes ont été écartées\.$/, '$1: the game was not always in front; those seconds were left out.');
M(/^([A-H]) : les passages diffèrent beaucoup \((\d+) et (\d+) et (\d+) fps immobile\), le premier compilait peut-être encore des shaders\.$/, '$1: the passes differ a lot ($2 and $3 and $4 fps standing still); the first may still have been compiling shaders.');
M(/^([A-H]) : les passages diffèrent beaucoup \((\d+) et (\d+) fps immobile\), le premier compilait peut-être encore des shaders\.$/, '$1: the passes differ a lot ($2 and $3 fps standing still); the first may still have been compiling shaders.');
M(/^([A-H]) : les passages diffèrent beaucoup \((.+) fps immobile\), le premier compilait peut-être encore des shaders\.$/, '$1: the passes differ a lot ($2 fps standing still); the first may still have been compiling shaders.');
M(/^Mémoire vidéo presque pleine pour (.+) : des saccades peuvent venir de là\.$/, 'Video memory almost full for $1: stutter may come from that.');
// Mêmes erreurs, affichées seules (toast, bandeau d'échec).
for (const [ef, ee] of ERREURS) M(`^${ef}$`, decale(ee, 0));

// ---- graphe, comparateur, charge
M(/^Immobile · (\d+) s$/, 'Standing still · $1 s');
M(/^En marchant · (\d+) s$/, 'Walking · $1 s');
M(/^([A-H]\d+) · immobile$/, '$1 · standing still');
M(/^([A-H]\d+) · en marchant$/, '$1 · walking');
M(/^Cœur (\d+) \(([PE])\) : (\d+) %$/, 'Core $1 ($2): $3%');
M(/^Cœur (\d+) : (\d+) %$/, 'Core $1: $2%');
// Étiquettes de variantes enregistrées en français (« Réglages actuels », profils prêts).
for (const [fr, en] of [['Réglages actuels', 'Current settings'], ['Équilibré', 'Balanced'], ['Qualité', 'Quality']]) {
  M(`^${E(fr)} · (\\d+) fps$`, `${en} · $1 fps`);
  M(`^([A-H]) · ${E(fr)}$`, `$1 · ${en}`);
}

// ---- installation
M(/^Téléchargement de (.+)$/, 'Downloading $1');
for (const [a, ae] of [['Mo', 'MB'], ['Go', 'GB']])
  for (const [b, be] of [['Mo', 'MB'], ['Go', 'GB']])
    M(`^${NUM} ${a} sur ${NUM} ${b}$`, `$1 ${ae} of $2 ${be}`);
M(/^Copier mes sauvegardes et réglages de (.+)$/, 'Copy my saves and settings from $1');
for (const [fr, en] of DETECTION) M(`^« (.+) » installé\\. ${E(fr)}$`, `“$1” installed. ${en}`);
M(/^« (.+) » installé\.$/, '“$1” installed.');
M(/^« (.+) » installé\. (.+)$/, '“$1” installed. $2');
M(/^Dépôt GitHub (.+?), version (.+)\. Les mises à jour seront proposées en un clic\. N'installe que des runners de sources que tu connais\.$/,
  'GitHub repo $1, version $2. Updates will be offered in one click. Only install runners from sources you know.');
M(/^Runner « (.+) » ajouté\.$/, 'Runner “$1” added.');
M(/^(.+) et (\d+) autre(s?)$/, '$1 and $2 other$3');
M(/^Installer (.+) \(conseillé\)$/, 'Install $1 (recommended)');

// ---- erreurs du programme avec une partie variable
M(/^Introuvable : (.+)$/, 'Not found: $1');
M(/^Commande inconnue : (.+)$/, 'Unknown command: $1');
M(/^Pas de (\S+) dans ce dossier\.$/, 'No $1 in this folder.');
M(/^Fichier introuvable : (.+)$/, 'File not found: $1');
M(/^Le site a répondu (\d+)\.$/, 'The site replied with error $1.');
M(/^La version (.+) de (.+) ne contient aucun fichier \.zip, \.7z ou \.exe\.$/, 'Release $1 of $2 has no .zip, .7z or .exe file.');
M(/^Téléchargement refusé \((\d+)\)\.$/, 'Download refused ($1).');
M(/^Décompression impossible : ?(.*)$/, "Can't extract: $1");
M(/^Format non pris en charge : (.*?) ?\(zip, 7z, rar ou exe\)\.$/, 'Unsupported format: $1 (zip, 7z, rar or exe).');
M(/^Pas de sauvegarde ni de réglages à copier pour (.+) : lance le jeu une fois avec ce runner\.$/, 'No save or settings to copy for $1: start the game once with this runner.');
M(/^Réglage inconnu : (.+)$/, 'Unknown setting: $1');
M(/^Valeur refusée pour (.+?) : (.*)$/, 'Value refused for $1: $2');
M(/^Fichier de réglages inconnu : (.+)$/, 'Unknown settings file: $1');
M(/^Réglages introuvables : (.+)$/, 'Settings not found: $1');
M(/^Valeur invalide pour (.+)$/, 'Invalid value for $1');
M(/^Config introuvable : (.+)$/, 'Config not found: $1');
M(/^Preset inconnu : (.+)$/, 'Unknown preset: $1');
M(/^(.+) : « (.+) » trouvée (\d+) fois, rien n'a été écrit\.$/, '$1: “$2” found $3 times, nothing was written.');

// ---- tailles (Go / Mo) : seules, après « · », après un nom de fichier, après « / »
M(`^${NUM} Go$`, '$1 GB');
M(`^${NUM} Mo$`, '$1 MB');
M(`^· ${NUM} Go$`, '· $1 GB');
M(`^· ${NUM} Mo$`, '· $1 MB');
M(`^/ ${NUM} Go$`, '/ $1 GB');
M(`^(.+) · ${NUM} Go$`, '$1 · $2 GB');
M(`^(.+) · ${NUM} Mo$`, '$1 · $2 MB');
M(/^(.+) · (\d+) Go · (.+)$/, '$1 · $2 GB · $3');

// ---- nom d'un test créé par le banc : « A contre B contre C… » (en dernier : très général)
for (let n = 8; n >= 2; n--) {
  const src = '^' + Array.from({ length: n }, (_, i) => (i === n - 1 ? '(.+)' : '(.+?)')).join(' contre ') + '$';
  const rep = Array.from({ length: n }, (_, i) => '$' + (i + 1)).join(' vs ');
  M(src, rep);
}

/* ================================ SORTIE ================================== */
// Runners dont le moteur doit d'abord être installé par un premier lancement (Causeway).
M(/^(.+) ne peut pas être testé : lance (.+) une fois avec JOUER : il installe son moteur au premier lancement$/, '$1 cannot be tested: start $2 once with PLAY, it installs its engine on first launch');
M(/^lance (.+) une fois avec JOUER : il installe son moteur au premier lancement$/, 'start $1 once with PLAY, it installs its engine on first launch');
M(/^(.+) ne peut pas être testé : (.+)$/, '$1 cannot be tested: $2');
D('pas de moteur LARP à lancer directement', 'no LARP engine to start directly');

// Guide du premier lancement (étapes une à une, preuve du runner conseillé).
D('Trouve le jeu', 'Find the game');
D('Installe le runner', 'Install the runner');
D('Règle pour ton PC', 'Tune it for your PC');
D('Un autre runner…', 'Another runner…');
D('Plus tard, jouer', 'Later, play');
M(/^Installer (?!ce runner$)(.+)$/, 'Install $1');

// Guide du premier lancement refait : un écran à la fois, progression « Étape X sur N », retour possible.
M(/^Étape (\d+) sur (\d+)$/, 'Step $1 of $2');
D('Passer le guide', 'Skip the guide');
D('Retour', 'Back');
D('Le launcher cherche sur tes disques le dossier qui contient game_scarlett_master.exe. Les fichiers du jeu ne sont pas fournis.', 'The launcher looks on your drives for the folder that contains game_scarlett_master.exe. Game files are not included.');
D("La recherche a échoué. Tu pourras importer tes sauvegardes plus tard, dans l'onglet Sauvegardes.", 'The search failed. You can import your saves later, in the Saves tab.');
D("Le runner est le programme qui fait tourner le jeu sur PC. Trouve d'abord le jeu.", 'The runner is the program that runs the game on PC. Find the game first.');
D('Le runner est le programme qui fait tourner le jeu sur PC.', 'The runner is the program that runs the game on PC.');
M(/^Le runner est le programme qui fait tourner le jeu sur PC\. On te conseille (.+)\.$/, 'The runner is the program that runs the game on PC. We recommend $1.');
D('Tu pourras le lancer plus tard, dans Réglages, onglet Presets.', 'You can run it later, in Settings, Presets tab.');

// Page Runners : renommer, poids des caches, suppression.
D('Espace pris par les caches', 'Space used by caches');
D('Calcul…', 'Calculating…');
D('Recalculer', 'Recalculate');
D('dont', 'of which');
D('de shaders', 'of shaders');
D('Caches', 'Caches');
D('Autres caches', 'Other caches');
D('Supprimer…', 'Delete…');
D('Illisible', 'Unreadable');
D('Aucun cache', 'No cache');
D('Suppression…', 'Deleting…');
D('Ça peut prendre une minute pour plusieurs Go.', 'This can take a minute for several GB.');
D('Se recompile au prochain lancement : long, avec des saccades.', 'Is rebuilt on the next launch: slow, with stutter.');
D('Se recrée au prochain lancement.', 'Is recreated on the next launch.');
D('Le jeu tourne : ferme-le pour supprimer.', 'The game is running: close it to delete.');
D('Un test est en cours : attends sa fin.', 'A test is running: wait for it to finish.');
D("Seul l'affichage change. Vide : nom d'origine.", 'Only the display changes. Empty: original name.');
D("Nom d'origine :", 'Original name:');
D('Runner renommé.', 'Runner renamed.');
D("Nom d'origine rétabli.", 'Original name restored.');
M(/^(.+) libérés\.$/, '$1 freed.');
D("Certains fichiers n'ont pas pu être supprimés (utilisés par un autre programme).", 'Some files could not be deleted (in use by another program).');
D('Supprimer le cache des shaders ?', 'Delete the shader cache?');
D('Supprimer les autres caches ?', 'Delete the other caches?');
D('fichier', 'file');
D('Au prochain lancement, le jeu recompile ses shaders : compte 10 à 30 minutes, avec des saccades pendant ce temps.', 'On the next launch, the game rebuilds its shaders: allow 10 to 30 minutes, with stutter in the meantime.');
D('Le jeu les recrée au prochain lancement.', 'The game recreates them on the next launch.');
D('Tes sauvegardes, tes réglages et ta musique ne sont pas touchés.', 'Your saves, settings and music are not touched.');
D('Suppression définitive : ces fichiers sont trop volumineux pour la corbeille de Windows.', 'Permanent deletion: these files are too large for the Windows Recycle Bin.');
D('Supprimer définitivement', 'Delete permanently');

// ---- Ton PC, recherche du jeu, fichiers complets (verif-pc.js ; les textes du programme sont déjà traduits côté C#)
D('Ton PC', 'Your PC');
D('Limite', 'Borderline');
D('Insuffisant', 'Insufficient');
D('Revérifier', 'Check again');
D('Réessayer', 'Try again');
D('Impossible de vérifier ce PC.', 'Could not check this PC.');
D('Vérification en cours…', 'Checking…');
D('Vérification de ton PC…', 'Checking your PC…');
D('Conseil pour ce PC', 'Advice for this PC');
D('Build du runner', 'Runner build');
D('Profil de réglages', 'Settings profile');
D('Tout voir', 'Show everything');
D('Fichiers complets ?', 'Files complete?');
D('Fichiers du jeu', 'Game files');
D('Complets', 'Complete');
D('Incomplets', 'Incomplete');
D('fichiers', 'files');
D('Impossible de vérifier ce dossier.', 'Could not check this folder.');
D('Recherche du jeu', 'Searching for the game');
D('Endroits connus (choix précédents, runners, autres launchers)', 'Known places (previous choices, runners, other launchers)');
D('Dossiers habituels (Games, Téléchargements, Bureau, Documents)', 'Usual folders (Games, Downloads, Desktop, Documents)');
D('Parcours des disques', 'Scanning the drives');
D('dossiers parcourus', 'folders scanned');
D("Trouvé. La recherche continue quelques secondes pour repérer d'autres copies.", 'Found. The search goes on for a few seconds to spot other copies.');
D('Utiliser', 'Use');
D('Arrêter', 'Stop');
D('Plusieurs copies trouvées', 'Several copies found');
D('Choisis celle que tu veux utiliser.', 'Pick the one you want to use.');
D('Utiliser ce dossier', 'Use this folder');
D('choix actuel', 'current choice');

// ---- onglet Sauvegardes (sauvegardes.js)
D('Sauvegardes', 'Saves');
D('Importer depuis un autre runner', 'Import from another runner');
D('Impossible de lire les sauvegardes', "Can't read the saves");
D('Réessayer', 'Try again');
D('Ajoute un runner dans l\'onglet Runners : ses sauvegardes apparaîtront ici.', 'Add a runner in the Runners tab: its saves will show up here.');
D('Dossier de sauvegardes introuvable', 'Saves folder not found');
D('Ce runner n\'indique pas où il range les sauvegardes du jeu. Un runner de type LARP les range dans son dossier « data ».', 'This runner does not say where it keeps the game saves. A LARP-type runner keeps them in its “data” folder.');
D('Aucune sauvegarde dans le coffre pour l\'instant', 'No saves in the vault yet');
M(/^Dernière sauvegarde (.+)$/, 'Last save $1');
D('Le jeu tourne. Tu peux consulter le coffre, mais « Revenir ici » reste grisé jusqu\'à sa fermeture.', 'The game is running. You can browse the vault, but “Go back to this” stays greyed out until it closes.');
D('Aucune sauvegarde pour l\'instant', 'No saves yet');
D('Le coffre copie chaque sauvegarde du jeu dès qu\'elle apparaît, pendant ta partie et à sa fermeture. Tu peux aussi importer celles d\'un autre runner.', 'The vault copies every game save as soon as it appears, during your session and when the game closes. You can also import the ones from another runner.');
D('Assistant dans le jeu', 'In-game assistant');
D('Assistant de sauvegarde', 'Save assistant');
D('Un combo sur la manette ou une touche du clavier demande une sauvegarde au jeu, et il t\'en propose une si tu n\'en as pas fait depuis un moment. Pris en compte au prochain lancement du jeu.', 'A controller combo or a keyboard key asks the game to save, and it suggests a save if you have not made one for a while. Applied the next time the game starts.');
D('Activé', 'On');
D('Désactivé', 'Off');
D('Proposition de sauvegarde', 'Save suggestion');
D('Au bout de combien de temps sans sauvegarde le jeu te propose d\'en faire une.', 'How long without a save before the game suggests making one.');
D('Jamais', 'Never');
D('Combo manette : LB + RB + croix bas (1 s)', 'Controller combo: LB + RB + D-pad down (1 s)');
D('Clavier :', 'Keyboard:');
D('Mes sauvegardes', 'My saves');
D('Sauvegarde automatique', 'Autosave');
D('Profil', 'Profile');
D('Autre', 'Other');
M(/^(\d+) version(s?)$/, '$1 version$2');
M(/^Afficher les (\d+) autres versions$/, 'Show $1 more versions');
D('Réduire la liste', 'Show fewer');
D('Auto du jeu', 'Game autosave');
D('Combo', 'Combo');
D('Proposition', 'Suggestion');
D('Importée', 'Imported');
D('Dans le jeu', 'In the game');
D('Revenir ici', 'Go back to this');
D('C\'est déjà la version actuelle du jeu.', 'This is already the game\'s current version.');
D('Ferme le jeu pour revenir à cette sauvegarde.', 'Close the game to go back to this save.');
D('Épingler', 'Pin');
D('Désépingler', 'Unpin');
D('Épinglée : cette version ne sera jamais effacée du coffre.', 'Pinned: this version will never be deleted from the vault.');
D('Désépinglée.', 'Unpinned.');
D('Revenir à cette sauvegarde ?', 'Go back to this save?');
D('Elle remplace la sauvegarde actuelle de cet emplacement. La version actuelle est déjà gardée dans le coffre : tu pourras y revenir.', 'It replaces the current save in this slot. The current version is already kept in the vault, so you can come back to it.');
D('Le jeu doit rester fermé pendant l\'opération.', 'The game must stay closed during the operation.');
D('Sauvegarde restaurée. Lance le jeu pour reprendre à ce moment-là.', 'Save restored. Start the game to continue from that point.');
D('Importer des sauvegardes', 'Import saves');
D('Sauvegardes trouvées sur ce PC', 'Saves found on this PC');
D('Recherche des sauvegardes…', 'Looking for saves…');
D('Lecture seule : rien n\'est modifié dans les dossiers d\'origine.', 'Read-only: nothing is changed in the original folders.');
D('Import en cours…', 'Importing…');
D('Import impossible', 'Import failed');
D('Aucune sauvegarde trouvée', 'No saves found');
D('Le launcher a cherché dans les dossiers connus des runners et dans tes dossiers de jeux. Tu peux choisir toi-même un dossier ou un fichier .zip.', 'The launcher looked in the known runner folders and in your game folders. You can pick a folder or a .zip file yourself.');
D('Rien n\'a été importé.', 'Nothing was imported.');
M(/^1 sauvegarde importée$/, '1 save imported');
M(/^(\d+) sauvegardes importées$/, '$1 saves imported');
M(/^(\d+) fichiers? de stockage copiés?\.$/, '$1 storage file(s) copied.');
D('Avant l\'import, tes sauvegardes d\'avant ont été copiées dans le coffre. Lance le jeu pour reprendre.', 'Before the import, your previous saves were copied into the vault. Start the game to continue.');
D('Le launcher a trouvé des sauvegardes d\'autres runners sur ce PC. Rien n\'est modifié dans les dossiers d\'origine. Avant l\'import, tes sauvegardes actuelles sont copiées dans le coffre.', 'The launcher found saves from other runners on this PC. Nothing is changed in the original folders. Before the import, your current saves are copied into the vault.');
D('Rien n\'est modifié dans les dossiers d\'origine. Avant l\'import, tes sauvegardes actuelles sont copiées dans le coffre.', 'Nothing is changed in the original folders. Before the import, your current saves are copied into the vault.');
D('Copier aussi les fichiers de stockage manquants', 'Also copy the missing storage files');
D('· ceux qui existent déjà ne sont jamais remplacés', '· existing ones are never replaced');
D('Le jeu tourne : ferme-le pour importer.', 'The game is running: close it to import.');
D('Nouveau', 'New');
D('Plus récent', 'Newer');
D('Identique', 'Identical');
D('Plus ancien', 'Older');
D('Différent', 'Different');
D('Autre dossier…', 'Another folder…');
D('Fichier .zip…', '.zip file…');
D('Importer', 'Import');
D('Importer 1 sauvegarde', 'Import 1 save');
M(/^Importer (\d+) sauvegardes$/, 'Import $1 saves');
D('Terminé', 'Done');

// ---- diagnostic de plantage et préparation des shaders (diagnostic.js) : début
D('Voir le diagnostic', 'View diagnosis');
M(/^Cause probable : (.+)$/, 'Likely cause: $1');
D('Diagnostic', 'Diagnosis');
D('Shaders', 'Shaders');
D('À préparer', 'To prepare');
D('Diagnostic du plantage', 'Crash diagnosis');
D('Analyse des journaux…', 'Reading the logs…');
D('Vérifié dans le code du runner', "Checked in the runner's code");
D('Documenté par les mainteneurs du runner', "Documented by the runner's maintainers");
D('Hypothèse, non vérifiée', 'Hypothesis, not verified');
D('Que faire', 'What to do');
D('Code de sortie', 'Exit code');
D('Code de sortie inconnu', 'Exit code unknown');
D('Aucun plantage récent', 'No recent crash');
D('Les journaux de ce runner ne montrent ni arrêt anormal ni cause connue.', "This runner's logs show neither an abnormal stop nor a known cause.");
D('Dernières lignes du journal', 'Last lines of the log');
D('Créer un rapport', 'Create a report');
D('Rapport créé dans le dossier de données du launcher :', "Report created in the launcher's data folder:");
D("Il n'est envoyé nulle part : joins-le toi-même à ton ticket.", 'It is not sent anywhere: attach it to your issue yourself.');
D('Autorisation administrateur', 'Administrator permission');
D('Confirmer', 'Confirm');
M(/^(\d[\d.,]*(?: \d{3})*) Mo libérés\.$/, '$1 MB freed.');
D('Lecture du cache…', 'Reading the cache…');
D('Cache des shaders', 'Shader cache');
D('Plus de', 'More than');
D('Shaders compilés', 'Compiled shaders');
D('Dernière préparation', 'Last preparation');
D('Jamais depuis le launcher', 'Never from the launcher');
D('Dernière écriture du cache', 'Cache last written');
D('Liste des pipelines connus', 'Known pipelines list');
D("Caches d'anciennes versions du pilote", 'Caches of older driver versions');
D('Aucun', 'None');
D('Ferme le jeu pour préparer les shaders.', 'Close the game to prepare the shaders.');
D("Le moteur compile à l'avance les shaders que tes parties précédentes ont listés, puis se ferme tout seul. Une fenêtre du jeu s'ouvre un moment : ne la ferme pas. Compte de quelques minutes à plus de dix selon ton PC. Sans liste d'une partie précédente, la préparation couvre surtout le menu ; le reste est listé pendant ta première partie.",
  "The engine compiles ahead of time the shaders your previous sessions listed, then closes by itself. A game window opens for a while: do not close it. Count a few minutes to more than ten depending on your PC. Without a list from a previous session the preparation mostly covers the menu; the rest is listed during your first session.");
D('Ouvrir le dossier du cache', 'Open the cache folder');
D('Préparer les shaders', 'Prepare shaders');
D('Préparation des shaders', 'Preparing shaders');
D('Démarrage du moteur', 'Starting the engine');
D("Une fenêtre du jeu s'ouvre un moment et se ferme toute seule. Ne lance pas le jeu pendant ce temps.", 'A game window opens for a while and closes by itself. Do not start the game meanwhile.');
D('shaders écrits', 'shaders written');
D('pipelines à préparer', 'pipelines to prepare');
D('Préparation annulée. Ce qui est déjà écrit est gardé.', 'Preparation cancelled. What is already written is kept.');
D('La préparation a échoué', 'The preparation failed');
D('Préparer les shaders ?', 'Prepare the shaders?');
D('Préparer maintenant', 'Prepare now');
D('Les préparer maintenant évite des saccades à ton prochain lancement.', 'Preparing them now avoids stutter at your next launch.');
// ---- diagnostic de plantage et préparation des shaders : fin


// ---- réglages de T2's Daddy (pastilles, recherche, sauvegardes)
D('Expérimental', 'Experimental');
D('À confirmer', 'To be confirmed');
D('Au prochain lancement', 'At next launch');
D('Essaie un autre mot : lancement, sauvegarde, DLSS, mémoire…', 'Try another word: launch, save, DLSS, memory…');
D("Ces réglages sont les mêmes que dans l'onglet Réglages et dans le menu du jeu.", 'These settings are the same as in the Settings tab and in the in-game menu.');
D("Ces réglages sont les mêmes que dans l'onglet Réglages et dans le menu du jeu ; ils se changent jeu fermé.", 'These settings are the same as in the Settings tab and in the in-game menu; change them with the game closed.');

// ---- barre des presets en haut de Réglages + panneau F9 (panneau-f9.js)
D('Preset actuel', 'Current preset');
D('Personnalisé', 'Custom');
D('Appliquer un preset', 'Apply a preset');
D('Gérer', 'Manage');
M(/^Appliquer « (.+) » \?$/, 'Apply “$1”?');
M(/^1 réglage change\. Retour possible dans l'historique\.$/, '1 setting changes. You can go back from the history.');
M(/^(\d+) réglages changent\. Retour possible dans l'historique\.$/, '$1 settings change. You can go back from the history.');
D('Panneau F9', 'F9 panel');
D("Panneau éteint : il ne s'affiche pas en jeu.", 'Panel off: it is not shown in game.');
D('Aperçu du panneau', 'Panel preview');
D('Lecture du panneau…', 'Loading the panel…');
D('Pas de panneau F9', 'No F9 panel');
D("Ce runner n'a pas de panneau F9.", 'This runner has no F9 panel.');
D("Le dossier de données du runner est introuvable.", "The runner's data folder was not found.");
D("Le fichier de style n'existe pas encore : il sera créé à ta première modification.", "The style file does not exist yet: it will be created the first time you change something.");
D("Le jeu tourne : le panneau est en lecture seule jusqu'à sa fermeture.", 'The game is running: the panel is read-only until it closes.');
D('Éteint', 'Off');
D('Allumé', 'On');
D('Panneau en jeu', 'Panel in game');
D('Le bandeau de mesures que la touche F9 ouvre ou ferme en jeu.', 'The strip of measurements that the F9 key shows or hides in game.');
D('Position', 'Position');
D("Où le bandeau se place sur l'écran.", 'Where the strip sits on the screen.');
D('Haut gauche', 'Top left'); D('Haut centre', 'Top centre'); D('Haut droite', 'Top right');
D('Milieu gauche', 'Middle left'); D('Centre', 'Centre'); D('Milieu droite', 'Middle right');
D('Bas gauche', 'Bottom left'); D('Bas centre', 'Bottom centre'); D('Bas droite', 'Bottom right');
D('Décalage', 'Offset');
D("Pour l'éloigner du bord, en pixels à 1080p. Positif : vers la droite et vers le bas.", 'To move it away from the edge, in pixels at 1080p. Positive: towards the right and downwards.');
D('Horizontal', 'Horizontal');
D('Vertical', 'Vertical');
D('Taille', 'Size');
D('De 50 % à 200 %, par pas de 10.', 'From 50% to 200%, in steps of 10.');
D('Mesures affichées', 'Items shown');
D('Mesures et ordre', 'Items and order');
D("Coche ce que tu veux voir ; les flèches changent l'ordre, de gauche à droite.", 'Tick what you want to see; the arrows change the order, from left to right.');
D('Monter', 'Move up');
D('Descendre', 'Move down');
D('Choisis au moins une mesure.', 'Pick at least one item.');
D('Choisis au moins une mesure à afficher.', 'Pick at least one item to show.');
D('Couleurs', 'Colours');
D('Fond', 'Background');
D('Une couleur de la palette, un code libre, ou aucun fond.', 'A palette colour, a free code, or no background.');
D('Opacité du fond', 'Background opacity');
D('Sans effet : le fond est sur Aucun.', 'No effect: the background is set to None.');
D('De 0 % (transparent) à 100 %.', 'From 0% (transparent) to 100%.');
D('Texte', 'Text');
D('La couleur des chiffres et des libellés.', 'The colour of the numbers and labels.');
D('Code couleur (#RRGGBB)', 'Colour code (#RRGGBB)');
D('Code invalide : #RRGGBB (6 chiffres ou lettres de a à f).', 'Invalid code: #RRGGBB (6 digits or letters from a to f).');
D('Remettre les valeurs par défaut', 'Restore default values');
D("Panneau F9 enregistré. Il s'applique au prochain affichage en jeu.", 'F9 panel saved. It applies the next time it is shown in game.');
D('Le fichier de style est introuvable.', 'The style file was not found.');

// ---- v1.2 : mises à jour automatiques, étape « sauvegardes » du guide, presets (ui/installation.js)
D("Mise à jour disponible", "Update available");
D("Nouveautés", "What's new");
D("Pas de notes pour cette version.", "No notes for this version.");
D("Passer", "Skip");
D("Reprends tes sauvegardes", "Pick up your saves");
D("Import terminé.", "Import finished.");
D("Vérification et décompression", "Checking and extracting");
D("Import de tes sauvegardes", "Importing your saves");
D("Installation", "Installing");
D("Le launcher a trouvé des sauvegardes d'autres runners sur ce PC. Rien n'est modifié dans leurs dossiers et rien n'est écrasé chez toi.", "The launcher found saves from other runners on this PC. Nothing is changed in their folders and nothing is overwritten on your side.");
D("Le launcher a trouvé des sauvegardes d'autres runners sur ce PC. Rien n'est modifié dans leurs dossiers et rien n'est écrasé chez toi : elles seront copiées dès que le runner sera installé.", "The launcher found saves from other runners on this PC. Nothing is changed in their folders and nothing is overwritten on your side: they will be copied as soon as the runner is installed.");
D("Recherche des sauvegardes de tes autres runners…", "Looking for the saves of your other runners…");
D("Si tu jouais déjà avec un autre runner, ta progression peut être reprise. Trouve d'abord le jeu.", "If you already played with another runner, your progress can be picked up. Find the game first.");
D("Aucune sauvegarde d'un autre runner trouvée sur ce PC : rien à reprendre.", "No save from another runner found on this PC: nothing to pick up.");
D("Étape déjà traitée. Tu peux importer d'autres sauvegardes depuis l'onglet Sauvegardes.", "Step already done. You can import other saves from the Saves tab.");
D("Passé. Tu pourras les importer plus tard depuis l'onglet Sauvegardes.", "Skipped. You can import them later from the Saves tab.");
D("Elles seront copiées dès que le runner sera installé.", "They will be copied as soon as the runner is installed.");
D("Le launcher redémarre tout seul. Tes runners, réglages, tests et sauvegardes ne sont pas touchés.", "The launcher restarts by itself. Your runners, settings, tests and saves are not touched.");
D("Tes sauvegardes, ton cache de shaders et tes réglages sont gardés. L'ancienne version n'est pas gardée.", "Your saves, shader cache and settings are kept. The old version is not kept.");
D("Un test ou le jeu est en cours.", "A test or the game is running.");
D("Le launcher essaie les profils prêts sur ton PC et garde le plus beau qui tient 30 fps.", "The launcher tries the ready-made profiles on your PC and keeps the best-looking one that holds 30 fps.");
D("Runner mis à jour. Tes sauvegardes, ton cache et tes réglages sont gardés.", "Runner updated. Your saves, cache and settings are kept.");
D("GitHub n'annonce pas de somme de contrôle (SHA-256) pour ce fichier : mise à jour refusée par sécurité.", "GitHub does not publish a checksum (SHA-256) for this file: update refused for safety.");
D("Le fichier téléchargé est corrompu ou modifié (somme SHA-256 différente de celle de GitHub). Rien n'a été installé.", "The downloaded file is corrupted or modified (SHA-256 differs from GitHub's). Nothing was installed.");
D("La nouvelle archive ne contient pas le programme du runner : rien n'a été changé.", "The new archive does not contain the runner's program: nothing was changed.");
D("Ce runner range ses réglages à côté de son dossier de programme : mets-le à jour avec son propre outil.", "This runner keeps its settings next to its program folder: update it with its own tool.");
M(/^1 sauvegarde importée\.$/, "1 save imported.");
M(/^(\d+) sauvegardes importées\.$/, "$1 saves imported.");
M(/^(\d+) sauvegarde n'a pas pu être importée\.$/, "$1 save could not be imported.");
M(/^(\d+) sauvegardes n'ont pas pu être importées\.$/, "$1 saves could not be imported.");
M(/^(.+) est à jour \((.+)\)\. Tes sauvegardes, ton cache et tes réglages sont gardés\.$/, "$1 is up to date ($2). Your saves, cache and settings are kept.");
M(/^La recherche a échoué \((.+)\)\. Tu pourras importer tes sauvegardes plus tard, dans l'onglet Sauvegardes\.$/, "The search failed ($1). You can import your saves later, from the Saves tab.");

// Onglets de T2's Daddy (réglages rangés comme le menu F10) et musique
D("Choisir le dossier", "Choose the folder");
D("Par défaut (70)", "Default (70)");
D("Panneau de performances", "Performance panel");
D("Position et taille", "Position and size");
D("Onglet introuvable", "Tab not found");
D("Choisis un autre onglet.", "Pick another tab.");
D("Essaie un autre mot : ombre, reflet, eau, texture, volume, Spotify…", "Try another word: shadow, reflection, water, texture, volume, Spotify…");
D("Ce n'est pas un lien de playlist Spotify. Colle un lien du type https://open.spotify.com/playlist/… ou spotify:playlist:…", "That is not a Spotify playlist link. Paste a link like https://open.spotify.com/playlist/… or spotify:playlist:…");
D("Le panneau F9 n'est pas valide : un code couleur est faux, ou aucune mesure n'est cochée.", "The F9 panel is not valid: a colour code is wrong, or no measurement is ticked.");

D("Copier le récap complet", "Copy full summary");
D("Récap complet copié : colle-le dans Discord ou Reddit.", "Full summary copied: paste it into Discord or Reddit.");

// Fenêtre unique des mises à jour (installation.js)
D("Mises à jour disponibles", "Updates available");
D("Tout s'installe en une fois : les runners d'abord, puis le launcher, qui redémarre.", "Everything installs in one go: runners first, then the launcher, which restarts.");
D("Voici ce qui change.", "Here is what changes.");
D("Pas de notes pour cette version.", "No notes for this version.");
D("Voir moins", "Show less");
M(/^Voir les (\d+) autres$/, "Show $1 more");
D("Tes sauvegardes, ton cache de shaders et tes réglages sont gardés.", "Your saves, shader cache and settings are kept.");
D("Le launcher redémarre tout seul ; tes runners, tests et sauvegardes ne sont pas touchés.", "The launcher restarts by itself; your runners, tests and saves are not touched.");
D("Tout mettre à jour", "Update all");
D("Tout est à jour", "Everything is up to date");
D("Mise à jour en cours", "Update in progress");
D("Redémarrage du launcher", "Restarting the launcher");
D("Le launcher se ferme et se rouvre dans un instant.", "The launcher closes and reopens in a moment.");
D("Ne ferme pas le launcher.", "Do not close the launcher.");
M(/^Étape (\d+) sur (\d+) · Ne ferme pas le launcher\.$/, "Step $1 of $2 · Do not close the launcher.");
M(/^(\d+) éléments installés\.$/, "$1 items installed.");
D("Installé.", "Installed.");
D("Installé", "Installed");
D("Prêt", "Ready");
D("Interrompu", "Interrupted");
D("Pas encore commencé", "Not started yet");
D("En attente", "Waiting");
D("Redémarrage…", "Restarting…");
D("La mise à jour n'a pas abouti", "The update did not complete");
D("Impossible de lire l'erreur.", "Could not read the error.");
D("Vérifie ta connexion internet, puis réessaie.", "Check your internet connection, then try again.");
D("Termine ce qui est en cours, puis réessaie.", "Finish what is in progress, then try again.");
D("Rien n'est cassé : si un échange de fichiers échoue, l'ancienne version est remise. Tu peux réessayer, ou garder la version actuelle.", "Nothing is broken: if the file swap fails, the previous version is put back. You can try again, or keep the current version.");
D("Mise à jour annulée. Rien n'a été modifié.", "Update cancelled. Nothing was changed.");

const lignesDico = Object.entries(dico).map(([k, v]) => `    ${JSON.stringify(k)}: ${JSON.stringify(v)},`);
const lignesMotifs = motifs.map(([rx, rep]) => `    [${String(rx)}, ${JSON.stringify(rep)}],`);
const texte = `'use strict';
/* Interface en anglais : le code écrit en français, langue.js remplace chaque texte affiché.
   dico : texte exact d'un nœud (espaces réduits) ; motifs : textes avec une partie variable,
   essayés dans l'ordre (le premier qui correspond gagne). Fichier produit par un script. */
window.TRAD_EN = {
  dico: {
${lignesDico.join('\n')}
  },
  motifs: [
${lignesMotifs.join('\n')}
  ],
};
`;
fs.writeFileSync(sortie, texte, 'utf8');
console.log('dico :', Object.keys(dico).length, '· motifs :', motifs.length);
