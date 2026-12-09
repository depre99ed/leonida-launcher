# Contrat : musique de T2's Daddy (radio du jeu)

Le launcher n'écrit que des réglages. Il ne parle jamais à Spotify et ne lit aucun fichier audio : tout le reste (lecture, liste des titres, pause, volume, remplacement de la radio du jeu) est fait par le runner.

## Où c'est écrit
Dans le `launcher.ini` du runner, comme les autres options `LARP_*` (Réglages > onglet Musique, le même que dans le menu F10 du jeu).
Une valeur vide retire la ligne : le runner retombe sur son défaut. Les clés sont lues au démarrage du jeu (changement pris en compte au lancement suivant).

## Clés

| Clé | Valeurs écrites | Signification |
|---|---|---|
| `LARP_RADIO_MUSIC` | `` = Non (défaut) · `1` = Oui | Active le mode musique (remplace la radio du jeu). |
| `LARP_RADIO_SOURCE` | `` = Auto (défaut) · `spotify` · `dossier` | Auto : Spotify s'il tourne, sinon le dossier. |
| `LARP_RADIO_VOLUME` | `` = 70 (défaut) · entier de 0 à 100 | Volume de base de la musique (curseur dans le launcher). |
| `LARP_RADIO_SHUFFLE` | `` = Non · `1` = Oui | Lecture aléatoire. |
| `LARP_RADIO_TITLE` | `` = oui (défaut) · `0` = non | Titre affiché à l'écran quand la musique change. |
| `LARP_SPOTIFY_SOURCE` | `` = titres likés · `spotify:playlist:ID` | Ce que joue Spotify. Le launcher accepte un lien collé (`https://open.spotify.com/playlist/ID?si=…`, avec ou sans `intl-xx/`, ou `spotify:playlist:ID`) et l'enregistre toujours sous la forme `spotify:playlist:ID` (ID = 10 à 40 lettres ou chiffres) ; autre chose est refusé et pas écrit. |
| `LARP_MUSIC_DIR` | `` = dossier `musique` à la racine du runner · chemin complet | Dossier des fichiers audio (sous-dossiers compris). Le launcher refuse un chemin relatif ou contenant `;` ou `#` (le `launcher.ini` se lit sans ce qui suit ces signes). |
| `LARP_RADIO_MODE_KEY` / `_NEXT_KEY` / `_PREV_KEY` | `` = F3 / F2 / F1 · `F1`…`F4` · `none` | Touches en voiture : activer ou couper le mode, titre suivant, titre précédent. F5 à F12 sont prises par le runner : le launcher ne les propose pas. |
| `LARP_RADIO_PAD_MODE` / `_PAD_NEXT` / `_PAD_PREV` | `` = `ddown-double` / `r3-single` / `r3-double` · `<bouton>-<single\|double\|long>` · `none` | Gestes manette. Boutons proposés : `dup`, `ddown`, `dleft`, `dright`, `a`, `b`, `x`, `y`, `l3`, `r3`, `view`, `menu` (pas LB / RB). Affichés « Croix bas, double appui », « R3, appui bref », « R3, appui long »… Marqués « À confirmer » (gestes à valider en jeu). |

Hors onglet Musique : `LARP_PIPELINE_PROGRESS` (Interface > Indicateurs à l'écran) = `` Discret (défaut) · `full` Affiché · `off` Caché.

## Reprise de l'ancienne radio Spotify
`LARP_SPOTIFY`, `LARP_SPOTIFY_SHUFFLE`, `LARP_SPOTIFY_VOLUME` et `LARP_SPOTIFY_STATION` n'existent plus côté runner (qui lit encore `LARP_SPOTIFY=1` comme `LARP_RADIO_MUSIC=1`). Quand l'onglet Réglages est ouvert, jeu fermé, `T2.MigrerMusique` les convertit dans le `launcher.ini` sans écraser une clé déjà présente : `LARP_SPOTIFY=1` donne `LARP_RADIO_MUSIC=1` + `LARP_RADIO_SOURCE=spotify` (l'ancienne radio ne jouait que Spotify), `LARP_SPOTIFY_SHUFFLE=1` donne `LARP_RADIO_SHUFFLE=1`, `LARP_SPOTIFY_VOLUME` donne `LARP_RADIO_VOLUME` ; les quatre anciennes lignes sont retirées. `LARP_SPOTIFY_SOURCE` reste telle quelle.

## Hypothèses sur le runner
- Spotify doit être installé et connecté (aucun compte développeur) ; sinon le runner le journalise et laisse la radio du jeu intacte.
- Le dossier par défaut est `<installation>\musique` (racine du runner, parent de `bin\`); le bouton « Ouvrir le dossier » le crée s'il manque (seulement lui, jamais un chemin choisi à la main).
- Une clé inconnue ou une valeur invalide ne doit jamais empêcher le jeu de démarrer.

## Côté launcher
- Fiches : `fiches\t2.json` (français) et `fiches\t2.en.json` (anglais) : réglages (catégorie `musique`) et table `onglets` (voir ci-dessous).
- Validation à l'écriture : `src\Musique.cs` (`Musique.Normaliser`, appelé par `Reglages.Appliquer`) et bornes des curseurs (`min` / `max`) dans `Reglages.Verifier`.
- Boutons du champ Dossier : `src\HoteMusique.cs` (`musique.choisirDossier`, `musique.ouvrirDossier`).

## Onglets de T2's Daddy (comme le menu F10)
Réglages > Essentiels, Image, Graphismes avancés (non testés), Commandes, Interface, Sauvegardes, Musique, Runner, Presets, Historique. Chaque réglage du jeu (`settings.ini`) ou du runner (`launcher.ini`, `options.ini`) est rangé à la même place qu'en jeu par la table `onglets` de `fiches\t2.json` (« fichier|clé » par section). Ce que la table ne nomme pas : réglages d'image du jeu → Image > Autres ; non testés → Graphismes avancés (Ombres, Textures et distance, Eau, Autres, même règle que `untested_tab` du runner) ; le reste → Runner > Avancé. Les sections du menu F10 sans réglage dans les fichiers du launcher (Profils, Souris et clavier, Touches, Menu, Maintenant) n'apparaissent pas. Le Panneau F9 du launcher remplace les trois sections « Panneau de performances », « Position et taille », « Panneau F9 » de l'onglet Interface.
