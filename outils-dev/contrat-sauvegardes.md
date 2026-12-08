# Contrat sauvegardes : launcher ⇄ runner « tk2's dady »

Ce fichier fixe ce que le launcher et le runner se disent pour les sauvegardes.
Les deux côtés le suivent à la lettre ; tout changement se fait ici d'abord.

## Principes

- Le **runner** (notre fork de LARP) gère ce qui se passe PENDANT le jeu :
  combo manette, proposition à l'écran, minuterie, détection « le jeu permet
  de sauvegarder », demande de sauvegarde au jeu.
- Le **launcher** gère l'**historique** (coffre de sauvegardes), les vignettes,
  la restauration, l'import depuis d'autres runners. Le coffre marche avec
  N'IMPORTE QUEL runner (même s'il ignore les variables ci-dessous).
- Personne n'écrit dans le dossier `data\` d'un runner pendant que ce runner
  tourne, sauf le runner lui-même.
- On ne change jamais une sauvegarde d'emplacement (SARC0000 → SARC0003…) :
  la charge utile contient son nom d'emplacement et un sceau du jeu. Une
  restauration remet toujours les octets IDENTIQUES dans le MÊME conteneur.

## Variables d'environnement posées par le launcher

Absentes ou `0` = comportement d'origine de LARP (rien de nouveau).

| Variable | Valeur | Sens |
|---|---|---|
| `LARP_SAVE_ASSIST` | `1` | active le combo et la proposition |
| `LARP_SAVE_PROMPT_MIN` | entier, défaut `15` | minutes sans sauvegarde avant la proposition ; `0` = jamais de proposition (combo seul) |
| `LARP_SAVE_KEY` | nom de touche, défaut `F11` | équivalent clavier du combo (F8 est déjà pris par la caméra des véhicules ; une touche prise F5-F10 retombe sur F11 ; `none` = pas de touche) |
| `LARP_EVENTS_FILE` | chemin absolu | fichier JSON Lines où le runner AJOUTE des événements |

Combo manette (Xbox et PlayStation, via SDL3, boutons par position) :
**LB + RB + croix bas maintenus 1 seconde** (L1 + R1 + bas sur PS).
Le même combo accepte la proposition quand elle est affichée.

## Événements (`LARP_EVENTS_FILE`)

UTF-8, une ligne JSON par événement, ajout seulement, vidé sur disque à chaque
ligne. `t` = date ISO 8601 UTC. Champs inconnus : à ignorer.

```json
{"t":"2026-12-08T17:00:00Z","type":"session","state":"start"}
{"t":"…","type":"session","state":"in_game"}
{"t":"…","type":"session","state":"exit"}
{"t":"…","type":"save_prompt","state":"shown"}
{"t":"…","type":"save_prompt","state":"accepted"}
{"t":"…","type":"save_prompt","state":"expired"}
{"t":"…","type":"save_request","source":"combo","result":"queued"}
{"t":"…","type":"save_request","source":"prompt","result":"refused","reason":"mission"}
{"t":"…","type":"save_committed","container":"SARC0015","version":226,"source":"combo","title":"(Auto) BuckMe"}
{"t":"…","type":"save_failed","container":"SARC0015","hresult":"0x8007000E"}
```

- `source` de `save_committed` : `game` (le jeu a sauvegardé tout seul),
  `combo` ou `prompt` (écriture qui suit une demande du runner).
- `reason` possibles : `mission`, `wanted`, `combat`, `dead`, `cutscene`,
  `loading`, `in_progress`, `menu`, `unavailable`, `unknown`.
- Une écriture qui échoue (ex. « Check the console memory ») donne
  `save_failed` et JAMAIS `save_committed`.

## Format des sauvegardes (rappel, voir xgamesave.rs)

`<données>\7952987A\saves\<utilisateur>\<config>\<Nom>~<fnv1a64 hex>\v<N>\`
avec `manifest` (chaînes u32 LE préfixées : nom, nom affiché, noms des blobs)
et blobs `0`, `1`… Blob « Save Game Data » (`ASAV`, nom d'emplacement @0x128,
numéro @0x15C) et blob « Save Game Header » (296 o : heure unix u64 @0x10,
titre UTF-16LE @0x24..0x124). SARC0000–SARC0014 = manuelles, SARC0015 = auto,
`Player`, `SettingsProfileSettings` = profil/réglages.

## Coffre du launcher

- Dossier : `donnees\sauvegardes\<clé du dossier de données>\<Conteneur>\<AAAAMMJJ-HHMMSS>-v<N>\`
  (copie octet pour octet de `manifest`, `0`, `1`…) + `infos.json` :
  `{conteneur, titre, enregistreLe, version, source, epingle, vignette, runner, taille}`.
- Copie de chaque nouvelle version dès qu'elle apparaît (surveillance pendant
  la partie) + passage complet au lancement et à la fermeture du jeu.
- `epingle = true` si `source` vaut `combo` ou `prompt` (événement
  correspondant au conteneur et à la version), ou si le joueur l'épingle.
- Rétention par conteneur : 50 plus récentes + 1 par heure sur 7 jours + 1 par
  jour au-delà ; épinglées jamais effacées.
- Restauration jeu fermé : écrire `v<max+1>.new` puis renommer en `v<max+1>`
  dans le même conteneur, relire et vérifier ; la version remplacée est déjà
  dans le coffre.
