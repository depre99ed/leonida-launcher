# Contrat réglages : launcher ⇄ menu en jeu de « T2's Daddy »

Le launcher et le menu du jeu (F10) montrent et modifient LES MÊMES réglages.
Ce fichier dit où ils vivent et comment chacun les lit. Tout changement se
fait ici d'abord.

## Deux familles de réglages

1. **Réglages du jeu** (image, DLSS, génération d'images, etc.) : ceux que LARP
   décrit dans son `settings.ini` et que le menu F10 change en direct. Ils
   restent où LARP les garde aujourd'hui (le launcher les lit et les écrit
   déjà, jeu fermé). Rien ne change pour eux, sauf l'apparence du menu.
2. **Options du runner** (nos interrupteurs `LARP_*` : barrières, mémoire,
   priorités, préréglage DLSS, sauvegardes…) : lues au démarrage seulement.
   Source unique : le fichier `launcher.ini` du runner (clés `LARP_*` =
   valeur), celui que le launcher transforme déjà en variables d'environnement
   (`EnvLarp` dans `src\Runners.cs`).

## Ce que le launcher passe au runner

| Variable | Sens |
|---|---|
| `LARP_LAUNCHER_INI` | chemin absolu du `launcher.ini` où le menu écrit les options du runner |
| `LARP_PROFILES_FILE` | chemin absolu d'un JSON des profils (Qualité / Équilibré / Performance) que le menu peut appliquer en direct |
| `LARP_LANGUAGE` | `fr` ou `en` : langue du launcher (variable existante du runner, pas de variable en plus) ; le launcher ne la pose pas si `launcher.ini` en définit une |
| `LARP_RUNNER_NAME` | nom affiché, « T2's Daddy » |

Posées seulement pour un runner « T2's Daddy » (manifeste `"moteur": "t2"`, ou
`BUILD.txt` / `larp.exe` / nom du runner qui commence par « T2's Daddy » ou
« tk2's dady » ; `"moteur": "larp"` force non). Les clés `LARP_SAVE_ASSIST`,
`LARP_SAVE_PROMPT_MIN` et `LARP_SAVE_KEY` vivent aussi dans `launcher.ini` (plus
dans `donnees\sauvegardes.json`).

Absentes = le menu se comporte comme avant (pas de section Options du runner
ni Profils).

## Écriture par le menu (`LARP_LAUNCHER_INI`)

- Format `clé = valeur`, une par ligne, comme aujourd'hui. Le menu remplace
  la ligne de la clé si elle existe, sinon l'ajoute à la fin ; il garde tout
  le reste (commentaires, ordre, autres clés) ; écriture atomique (`.tmp`
  puis remplacement) ; jamais de BOM ajouté.
- Valeur par défaut choisie = la ligne est retirée (le défaut du runner
  s'applique).
- Le launcher relit le fichier à chaque ouverture de l'onglet Réglages et au
  lancement : ce que le joueur a changé en jeu apparaît donc dans le launcher.

## Fichier des profils (`LARP_PROFILES_FILE`)

```json
{
  "version": 1,
  "profils": [
    {"id": "performance", "nom": "Performance", "reglages": {"<clé settings.ini>": "<valeur>", "…": "…"}},
    {"id": "equilibre",   "nom": "Équilibré",   "reglages": {}},
    {"id": "qualite",     "nom": "Qualité",     "reglages": {}}
  ]
}
```

Écrit par le launcher à partir de `fiches\larp.json` (profils prêts), dans la
langue du launcher. Le menu applique les clés en direct comme si le joueur les
avait changées une par une ; une clé inconnue est ignorée.

## Description des options du runner

Le launcher et le menu affichent les mêmes noms et explications : la liste
vit dans `fiches\t2.json` côté launcher (nom FR/EN, explication FR/EN, valeurs,
défaut, « au prochain lancement », catégorie). Le runner en garde une copie
compilée (même contenu) pour son menu ; un test vérifie qu'elles restent
identiques (clés et valeurs).

## Panneau F9 (réglages gardés dans `<données>\7952987A\menu_style.ini`)

Écrits par le menu F10 du runner, lus et modifiables aussi par le launcher
(onglet Réglages, jeu fermé). Format `clé = valeur`, une clé absente = défaut.

| Clé | Valeurs | Défaut |
|---|---|---|
| `perf_overlay` | `mini` (allumé) ou absent (éteint) | éteint |
| `panel_corner` | `top-left`, `top-center`, `top-right`, `middle-left`, `center`, `middle-right`, `bottom-left`, `bottom-center`, `bottom-right` | `top-left` |
| `panel_x`, `panel_y` | décalage en pixels à 1080p, entiers signés | `0` |
| `panel_scale` | `50` à `200` par pas de 10 | `100` |
| `panel_items` | liste séparée par des virgules, dans l'ordre d'affichage : `fps`, `fg`, `ms`, `low1`, `gpu`, `watts`, `vram`, `gpu_temp`, `cpu`, `ram`, `clock`, `session` | `fps,fg,ms,low1,gpu,watts,vram` |
| `panel_bg` | `none` ou une couleur `#RRGGBB` | `#16181d` |
| `panel_bg_opacity` | `0` à `100` | `85` |
| `panel_text` | une couleur `#RRGGBB` | `#f2f3f5` |

Palette proposée (mêmes couleurs dans le menu et le launcher) : blanc
`#f2f3f5`, gris `#9aa0a6`, noir `#0b0b0c`, gris foncé `#16181d`, rose
`#ff3d8b`, rouge `#f05d5e`, orange `#ff8a3d`, jaune `#e8b54a`, vert
`#4cc38a`, cyan `#3dd6e8`, bleu `#4c8dff`, violet `#a970ff` ; plus un code
libre `#RRGGBB`.

## Nom du programme du runner

À partir de T2's Daddy 1.2.3-t2.2, le programme s'appelle `bin\T2sDaddy.exe`
(plus `larp.exe`). Le launcher prend `T2sDaddy.exe` s'il existe, sinon
`larp.exe` (autres runners et anciennes versions), partout : lancement, suivi
du processus, tests, diagnostic, préparation des shaders.
