# outils\ik : cinématique inverse des jambes (Groove 1.3)

Calcule les angles des jambes pour qu'un pied reste fixé au sol : pied à plat, ou sur la pointe avec la pointe immobile. Utilisé le 09/12/2026 pour la Groove (voir `JOURNAL.md`). Python 3 seul, sans bibliothèque à installer.

## Fichiers

| Fichier | Rôle |
|---|---|
| `cinematique_jambes.py` | le script |
| `mesure_jambes_2026-12-09.txt` | entrée : 47 lignes « Legs (standing, no emote) » de la mesure du 09/12 (SAW-01, debout, tourné à droite) |
| `sortie_reference.txt`, `resultats_reference.json` | ce que donne le script sur cette mesure (pour comparer après une modification) |

## Relancer

Depuis ce dossier (PowerShell) :

```
$env:PYTHONIOENCODING="utf-8"; python -I cinematique_jambes.py mesure_jambes_2026-12-09.txt resultats.json
```

- **Entrée** (1er argument) : un fichier texte avec les lignes « Legs (standing, no emote) » du journal.
- **Sortie** : le compte rendu à l'écran, et les angles dans le JSON (2e argument).

Le compte rendu donne, pour chaque jambe (F, B) :
- la pose debout mesurée ;
- les angles à mettre dans le JSON de l'emote (valeurs `absolu` cuisse / tibia / pied, puis leurs angles à l'écran) pour le pied à plat et pour la pointe à 35, 37,5 et 40° ;
- la hauteur de la pointe et du talon, et le point le plus bas ;
- le glissement maximal de la pointe pendant une transition ;
- les clés intermédiaires proposées (1 ou 2) et le glissement obtenu.

## Faire une nouvelle mesure

1. Jeu fermé : dans `BepInEx\config\heuryus.cuemotes.cfg`, `[Debug] LogAngles = true`.
2. En jeu, sans emote : rester debout immobile quelques secondes, tourné à droite.
3. Jeu fermé : garder les lignes immobiles, puis remettre `LogAngles = false`.
   `Select-String -Path "...\BepInEx\LogOutput.log" -Pattern "Legs \(standing" | Where-Object { $_.Line -match "vel=0,00" } | ForEach-Object { $_.Line } | Set-Content mesure.txt -Encoding utf8`
   Écarter les lignes avec `idle` au-delà de 12 s : le personnage commence alors à s'asseoir.

## Limites

- Les longueurs (`v1`, `v2`), l'ancre de la cheville et les coins du pied (`coins_pied` : 14 coins en pixels, contour et contacts au sol) sont ceux de **SAW-01** (Experiment). Ce sont des mesures notées à la main, pas des fichiers du jeu. Pour Milky ou Dune, il faudrait les relever à nouveau.
- La respiration fait bouger la hanche d'environ 1 px : le script travaille sur la moyenne.
