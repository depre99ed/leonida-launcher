'use strict';
// Rejoue traduireTexte() de ui/langue.js sur des textes tels qu'ils s'affichent.
global.window = {};
require(process.argv[2]);
const T = window.TRAD_EN;
const norm = s => s.replace(/\s+/g, ' ').trim();
function tr(s) {
  const t = norm(s);
  if (!t || !/[a-zà-ÿ]/i.test(t)) return s;
  let r = T.dico[t];
  let via = 'dico';
  if (r == null) for (const [rx, rep] of T.motifs) { if (rx.test(t)) { r = t.replace(rx, rep); via = String(rx).slice(0, 50); break; } }
  if (r == null || r === t) return null;
  return r;
}
const cas = [
  // accueil
  'En jeu · 23 min', 'En jeu · 1 h 05', '1 h 08', '68 min', 'de base · 104 à l\'écran', '/ 12 Go', '9.6',
  'Dernière session · today at 04:53 AM · Réglages d\'origine (8 déc.)', 'Dernière session · Dec 7 at 02:00 PM',
  'Session terminée · Qualité', 'Session terminée',
  'Le jeu a planté today at 04:53 AM, après 68 min.', 'Le jeu a planté Dec 7 at 02:00 PM, après 1 h 08.',
  'Le jeu a planté yesterday at 11:02 PM, après 1 h 08.',
  '· 1.2.4 disponible', '1.2.4 disponible', 'Mettre à jour (1.2.4)',
  // réglages
  'Remplacé au lancement par Lancement : LARP_RESOLUTION = 1920x1080', 'Remplacé au lancement par Options : LARP_FRAME_RATE = 50',
  'Remplacé au lancement par le launcher : LARP_PROMPTS = auto', 'Remplacé au lancement par Réglages Causeway : LARP_X = y',
  'Lecture impossible : Accès refusé.', 'today at 03:23 AM · 22 changements', 'Dec 7 at 03:23 AM · 1 changement',
  '1 changement non appliqué', '3 changements non appliqués', 'Preset « Réglages d\'origine (8 déc.) »',
  'Retour avant « Réglages » (08/12 à 03:30)', 'Retour avant « Preset « Qualité » » (08/12 à 03:30)',
  'Retour avant « Retour avant « Réglages » (08/12 à 03:30) » (08/12 à 03:31)',
  // presets
  'LARP optimisée 1.2.3 · rangés par runner', '· rangés par runner', 'Profil prêt · 13 réglages', 'Profil prêt · 1 réglage',
  'Ta config · 31 réglages · enregistrée le 2026-12-08 09:45', 'Ta config · 1 réglage',
  '1 réglage ignoré : ce runner ne les a pas.', '4 réglages ignorés : ce runner ne les a pas.',
  // toasts
  '3 réglages appliqués. Retour possible dans l\'historique.', '1 réglage appliqué. Retour possible dans l\'historique.',
  '2 réglages remis comme avant.', '« Qualité » chargé : 12 réglages changés.', '« Ma config » chargé : 1 réglage changé.',
  'Config « Ma config » enregistrée.', 'Remplacer « Ma config » ?', '« Ma config » mise à jour.', 'Supprimer « LARP optimisée contre Causeway » ?',
  '2 mises à jour disponibles.', '1 mise à jour disponible.', 'Leonida Launcher 1.1.0 est disponible.', 'Retirer LARP d\'origine 1.2.3 ?',
  'Runner : LARP optimisée 1.2.3.',
  // tests
  'RTX 4070 · 12 Go · Intel Core i7-13700K · 32 Go de RAM', 'RX 7800 XT · Ryzen 7 · 32 Go de RAM', '32 Go de RAM',
  'today at 12:31 PM · Runner contre runner', 'Dec 7 at 12:31 PM · Meilleurs réglages', 'yesterday at 09:00 AM · Balayage d\'un réglage',
  'Essai 2 sur 4 · B · Causeway · mesure immobile', 'Essai 1 sur 4 · A · LARP optimisée · chargement (37 s)',
  'Essai 3 sur 4 · C · Upscaler : DLSS · stabilisation (12 s)', 'Essai 4 sur 4 · D · Qualité · mesure en marchant',
  'Essai 1 sur 2 · A · X · préparation', 'Essai 1 sur 2 · A · X · lancement du jeu', 'Essai 1 sur 2 · A · X · en jeu',
  '4 essais · environ 14 min', '1 essai · environ 3 min',
  'Chaque essai : chargement, 45 s immobile caméra tournée vers le décor, 45 s en marchant, deux captures. Le PC doit rester libre.',
  'Valeur actuelle : High. Tout le reste reste identique.',
  'Environ 14 min. Le jeu va s\'ouvrir et se fermer 4 fois tout seul. Ne touche ni au clavier ni à la souris pendant ce temps : le test envoie lui-même les touches au jeu.',
  'Environ 3 min. Le jeu va s\'ouvrir et se fermer 1 fois tout seul. Ne touche ni au clavier ni à la souris pendant ce temps : le test envoie lui-même les touches au jeu.',
  'Le launcher essaie les profils Performance, Balanced, Quality avec LARP optimisée 1.2.3, depuis une copie de ta sauvegarde (environ 10 min), puis applique le plus beau qui tient 30 fps. Tes réglages actuels restent dans l\'historique. Ne touche pas au PC pendant le test.',
  'today at 12:31 PM · 1 passage par variante · 1920×1080 sans bordure · copie de la sauvegarde de LARP optimisée',
  'today at 12:31 PM · 2 passages par variante · 1920×1080 borderless · copie de la sauvegarde de LARP optimisée',
  'Dec 8 at 12:31 PM · 3 passages par variante · copie de la sauvegarde de LARP · test',
  'today at 12:31 PM · 2 passages par variante · 2560×1440 sans bordure', 'today at 12:31 PM · 1 passage par variante',
  '« Qualité » a été appliquée à tes réglages (retour possible dans Réglages › Historique).',
  'A « LARP optimisée » : +6 fps (+21 %) par rapport à B.',
  'A « LARP optimisée » : +6 fps (+21 %) par rapport à B. · Image identique, aux variations naturelles près (comparaison automatique, à vérifier à l\'œil).',
  '« Qualité » est la plus belle config qui tient 30 fps sur ton PC (41 fps immobile, 36 en marchant).',
  'Aucune config ne tient 30 fps partout ; « Performance » est la plus fluide (28 fps). · Légères différences d\'image (comparaison automatique, à vérifier à l\'œil).',
  'Seul « Causeway » a pu être mesuré (33 fps).', 'Le plus rapide : B « Causeway » (33 fps). A n\'a pas pu être mesuré.',
  'Pas de différence mesurable : 41 et 40 fps (écart sous le bruit de ±2 fps). · Image quasi identique (comparaison automatique, à vérifier à l\'œil).',
  'Les deux premiers se valent : A et C à moins de 2 fps (41 fps).', 'Aucune mesure n\'a abouti.',
  'B : 1 essai(s) raté(s) — Le jeu ne s\'est pas lancé. Dernière ligne du journal : error: device lost',
  'B : 2 essai(s) raté(s) — Toujours pas en jeu après 15 min.', 'B : 1 essai(s) raté(s) — Erreur bizarre du système',
  'B: 1 failed run(s) — Le jeu s\'est fermé pendant la mesure (marche).', 'C: 1 failed run(s) — Le jeu ne s\'est pas lancé.',
  'A : le jeu n\'était pas toujours au premier plan, ces secondes ont été écartées.',
  'A : les passages diffèrent beaucoup (31 et 41 fps immobile), le premier compilait peut-être encore des shaders.',
  'A : les passages diffèrent beaucoup (31 et 41 et 40 fps immobile), le premier compilait peut-être encore des shaders.',
  'Mémoire vidéo presque pleine pour A, C : des saccades peuvent venir de là.',
  'Immobile · 12 s', 'En marchant · 3 s', 'A1 · immobile', 'B2 · en marchant', 'Cœur 3 (P) : 45 %', 'Cœur 11 : 7 %',
  'Réglages actuels · 41 fps', 'A · Réglages actuels', 'Équilibré · 38 fps',
  'LARP optimisée contre Causeway', 'Performance contre Balanced contre Quality',
  '12.3 Go', '1,234 Mo', '9.6 Go',
  // installation
  'Téléchargement de LARP-1.2.4-FULL-NVIDIA.zip', '12 Mo sur 1.2 Go', '512 Mo sur 812 Mo', '· 1.2 Go', '· 812 Mo',
  'runner.zip · 812 Mo', 'Copier mes sauvegardes et réglages de LARP optimisée 1.2.3',
  '« LARP » installé. Installation LARP : lancement, réglages, presets et tests reconnus.', '« Causeway » installé.',
  '« Truc » installé. Programme simple : il sera lancé tel quel, sans écran de réglages.',
  'Dépôt GitHub larpcity/larp, version v1.2.4. Les mises à jour seront proposées en un clic. N\'installe que des runners de sources que tu connais.',
  'Runner « Causeway » ajouté.', 'LARP optimisée 1.2.3 et 2 autres', 'LARP 1.2.3 et 1 autre', 'Installer LARP optimisée (conseillé)',
  'LARP est à jour (v1.2.4). L\'ancienne version est gardée dans Larp.v1.2.3.',
  // erreurs C#
  'Introuvable : D:\\Games\\x.log', 'Commande inconnue : foo', 'Pas de game_scarlett_master.exe dans ce dossier.',
  'Fichier introuvable : C:\\a.zip', 'Le site a répondu 403.', 'La version v1.2 de a/b ne contient aucun fichier .zip, .7z ou .exe.',
  'Téléchargement refusé (404).', 'Décompression impossible : tar: Error', 'Format non pris en charge : .tar.xz (zip, 7z, rar ou exe).',
  'options.ini : frame_rate = 45 (30, 40, 50 ou 60 attendu).', 'larp.exe introuvable : D:\\x\\larp.exe', 'Programme introuvable : ',
  'Causeway ne peut pas être testé automatiquement (son moteur LARP est introuvable).', 'Causeway ne peut pas être testé automatiquement.',
  'Pas de sauvegarde ni de réglages à copier pour LARP : lance le jeu une fois avec ce runner.', 'Réglage inconnu : foo_bar',
  'Valeur refusée pour frame_rate : 45', 'Fichier de réglages inconnu : xyz', 'Réglages introuvables : D:\\settings.ini',
  'Valeur invalide pour foo', 'Config introuvable : Ma config', 'Preset inconnu : x:y',
  'settings.ini : « gamma » trouvée 2 fois, rien n\'a été écrit.', 'Pas de profils prêts pour Causeway.',
  'Le jeu s\'est fermé pendant le chargement. Dernière ligne du journal : panic', 'Le jeu ne s\'est pas lancé.',
  // dates seules en français
  "aujourd'hui à 12:31", 'hier à 09:05', 'le 7 déc. à 14:00', 'le 1 août à 08:00', 'le 12 mai à 08:00',
  // à NE PAS traduire
  'Français', 'English', 'LARP optimisée', 'Ma config', 'Series S', 'via LARP optimisée 1.2.3', 'preset Qualité perso',
];
let nonTraduits = 0;
for (const s of cas) {
  const r = tr(s);
  if (r == null) nonTraduits++;
  console.log((r == null ? '  ·  ' : '  →  ') + s + (r == null ? '' : '\n       ' + r));
}
console.log('\nnon traduits :', nonTraduits, '/', cas.length);
