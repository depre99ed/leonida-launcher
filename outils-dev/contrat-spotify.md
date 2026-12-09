# Contrat : Radio Spotify de T2's Daddy

Le launcher n'écrit que des réglages. Il ne parle jamais à Spotify : tout le reste (lecture, liste des titres, remplacement de la station) est fait par le runner.

## Où c'est écrit
Dans le `launcher.ini` du runner, comme les autres options `LARP_*` (Réglages > catégorie « Radio Spotify »).
Une valeur vide retire la ligne : le runner retombe sur son défaut. Le runner lit ces clés au démarrage du jeu seulement (changement pris en compte au lancement suivant), puis les passe en variables d'environnement comme les autres `LARP_*` du `launcher.ini`.

## Clés

| Clé | Valeurs écrites | Signification |
|---|---|---|
| `LARP_SPOTIFY` | `` (ligne absente) = Non · `1` = Oui | Active la radio Spotify. Sans `1`, rien ne change dans le jeu. |
| `LARP_SPOTIFY_SOURCE` | `` = les titres likés de l'utilisateur · `spotify:playlist:ID` | Ce qui est joué. Le launcher accepte aussi un lien collé (`https://open.spotify.com/playlist/ID?si=…`, avec ou sans `intl-xx/`) et l'enregistre toujours sous la forme `spotify:playlist:ID` (ID = 10 à 40 lettres ou chiffres). Un texte qui n'est pas un lien de playlist est refusé par le launcher et n'est pas écrit. |
| `LARP_SPOTIFY_SHUFFLE` | `` = Non · `1` = Oui | Lecture aléatoire des titres. |
| `LARP_SPOTIFY_STATION` | `` = à choisir en jeu · un nombre entier (1 à 3 chiffres) | Numéro de la station de radio du jeu que Spotify remplace. Le launcher refuse tout ce qui n'est pas un nombre. |

## Hypothèses sur le runner (à confirmer par celui qui l'écrit)
- Spotify doit être installé et connecté sur le PC (aucun compte développeur, aucune clé : le runner passe par l'appli). Si l'appli est absente ou déconnectée, le runner l'écrit dans son journal et laisse la radio du jeu intacte.
- La numérotation des stations suit l'ordre de la radio du jeu, à partir de 1. Une valeur hors liste est ignorée.
- Une clé inconnue ou une valeur invalide ne doit jamais empêcher le jeu de démarrer.

## Côté launcher
- Fiches : `fiches\t2.json` (français) et `fiches\t2.en.json` (anglais), catégorie `radio`, après « Sauvegardes ».
- Validation et mise en forme à l'écriture : `src\Spotify.cs` (`Spotify.Normaliser`, appelé par `Reglages.Appliquer`).
- L'aide affichée (Spotify installé et connecté, aucun compte développeur) est la description de `LARP_SPOTIFY`.
