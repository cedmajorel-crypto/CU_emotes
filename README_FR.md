# CU Emotes

Des emotes pour **Casualties: Unknown**, visibles par les autres joueurs en coop (avec Casualties Together).

**Télécharger sur Nexus Mods :** https://www.nexusmods.com/scavprototype/mods/971

[English](README.md) · [简体中文](README_ZH.md)

## Prérequis

- Casualties: Unknown 1.1.0 (jeu complet) ou la démo, sous Windows.
- BepInEx 5.4.23.5 (Windows x64) :  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- CUCoreLib 1.1 ou 1.2 (Together 5.5.7 demande la 1.2) :  
  https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll
- Pour la coop seulement, Casualties Together (la même version pour tous les
  joueurs) :
  - démo, Together 5.4.1 LTS : https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip
  - jeu complet, Together 5.5.7 : https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
- En coop, tous les joueurs doivent avoir la même version de CU Emotes.

Aide pas à pas pour ces téléchargements (Assets, pièges, Nexus Mods) : annexe
à la fin de ce fichier.

## Installation

Jeu fermé :

1. Trouve le dossier du jeu : dans Steam, clic droit sur le jeu > Gérer >
   Parcourir les fichiers locaux. C'est le dossier qui contient
   `CasualtiesUnknown.exe`.
2. Extrais le fichier .zip de BepInEx dans le dossier du jeu, lance le jeu une
   fois, puis ferme-le.
3. Mets `CUCoreLib.dll` dans `BepInEx\plugins\`.
4. Pour la coop : ouvre le fichier .zip de Together et copie le contenu de son
   dossier `mod` dans le dossier du jeu.
5. Ouvre le fichier .zip de CU Emotes et copie le dossier `CUEmotes` dans
   `BepInEx\plugins\`.

**Désinstaller** : supprime `BepInEx\plugins\CUEmotes\` et
`BepInEx\config\heuryus.cuemotes.cfg`.

## Vérification

Lance le jeu par Steam, lance une partie, puis quitte. Compare avec ton
dossier :

```
Casualties Unknown\                          (dossier du jeu)
├── CasualtiesUnknown.exe                    (jeu)
├── CasualtiesUnknown_Data\                  (jeu)
├── MonoBleedingEdge\                        (jeu)
├── UnityCrashHandler64.exe                  (jeu)
├── UnityPlayer.dll                          (jeu)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx, créé au lancement)
    ├── cache\                               (BepInEx + Together, créé au lancement)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx, créé au lancement)
    │   ├── CasualtiesMP.cfg                 (Together, créé au lancement)
    │   ├── CUCoreLib\                       (CUCoreLib, créé au lancement)
    │   ├── CUCoreLib.cfg                    (CUCoreLib, créé au lancement)
    │   └── heuryus.cuemotes.cfg             (CU Emotes, créé au lancement)
    ├── core\                                (BepInEx, tout le dossier)
    │   ├── 0Harmony.dll, 0Harmony20.dll
    │   ├── BepInEx.dll, BepInEx.Harmony.dll, BepInEx.Preloader.dll
    │   ├── HarmonyXInterop.dll
    │   ├── Mono.Cecil.dll, Mono.Cecil.Mdb.dll, Mono.Cecil.Pdb.dll,
    │   │   Mono.Cecil.Rocks.dll
    │   ├── MonoMod.RuntimeDetour.dll, MonoMod.Utils.dll
    │   └── 0Harmony.xml, BepInEx.xml, BepInEx.Harmony.xml,
    │       BepInEx.Preloader.xml, MonoMod.RuntimeDetour.xml,
    │       MonoMod.Utils.xml
    ├── patchers\
    │   └── CT_AutoUpdateApplier.dll         (Together 5.4.1, démo seulement)
    └── plugins\
        ├── CUCoreLib.dll                    (CUCoreLib)
        ├── Together\                        (Together, tout le dossier)
        │   ├── CasualtiesMP.dll
        │   ├── Dedicated\                   (Together 5.5.7, jeu complet seulement)
        │   ├── K4os.Compression.LZ4.dll
        │   ├── LiteEntitySystem.dll
        │   ├── LiteNetLib.dll
        │   ├── Multiupdater.dll             (Together 5.4.1, démo seulement)
        │   ├── opus.dll
        │   ├── OpusSharp.Core.dll
        │   ├── RefMagic.dll
        │   ├── System.Runtime.CompilerServices.Unsafe.dll
        │   ├── TogetherSteamIo.dll          (Together 5.5.7, jeu complet seulement)
        │   ├── com.rlabrecque.steamworks.net.dll  (Together 5.4.1, démo seulement)
        │   └── steam_api64.dll              (Together 5.4.1, démo seulement)
        └── CUEmotes\                        (CU Emotes, tout le dossier)
            ├── CUEmotes.dll
            ├── LICENSE.txt, README.txt, README_FR.txt, README_ZH.txt
            ├── emotes\
            │   ├── applaudir.json
            │   ├── asseoir.json
            │   ├── calin.json
            │   ├── caresser.json
            │   ├── danse.json
            │   ├── ebrouer.json
            │   ├── groove.json
            │   ├── haussement.json
            │   ├── pouce.json
            │   ├── saluer.json
            │   ├── tailwag.json
            │   └── tope.json
            └── Locales\
                ├── EN-heuryus.cuemotes.json
                ├── fr-FR-heuryus.cuemotes.json
                └── zh-CN-heuryus.cuemotes.json
```

Sans coop, il n'y a pas de dossier `Together`, ni `CT_AutoUpdateApplier.dll`, ni
`CasualtiesMP.cfg`. Avec Together, un bouton MP apparaît aussi en bas du menu
principal.

## Utilisation

- **Roue d'emotes** : maintiens **Y**, vise une emote, relâche **Y**. **Échap**, ou relâcher au centre, annule. Au-delà de 12 emotes, la molette change de page. En option, **rejouer d'un appui court** : un appui court rejoue ta dernière emote (voir les réglages).
- **12 emotes** : Saluer de la main, Pouce levé, Haussement d'épaules, Applaudir, Petite danse, Groove, Remuer la queue, S'asseoir, Se secouer, et trois emotes à deux : Caresser la tête, Câlin, Tope-là.
- **Emotes en boucle** (Applaudir, Petite danse, Groove, Remuer la queue) : elles durent jusqu'à ce que tu bouges ou que tu les choisisses de nouveau dans la roue.
- **Remuer la queue** : ton personnage remue la queue, les yeux fermés, et aboie deux fois au début (pas d'aboiement s'il est essoufflé). La queue se balance aussi pendant Groove.
- **S'asseoir** : tu restes assis jusqu'à ce que tu bouges ; une fois assis, ton endurance remonte deux fois plus vite (réglage `SitRest`, activé par défaut). **Se secouer** : chasse l'eau ; trempé, ça te sèche un peu et coûte de l'endurance ; un message te prévient quand tu es déjà presque sec. Pour un personnage sans fourrure (Dune), **Se secouer** est grisé dans la roue.
- **Emotes à deux** (Caresser la tête, Câlin, Tope-là). En choisir une fait une offre : une icône apparaît au-dessus de ta tête pendant 8 secondes, pour les joueurs autour de toi, et un message te rappelle qu'il faut attendre. Un autre joueur accepte d'un **clic droit sur l'icône**, ou avec la touche **U**.
  - **Caresser la tête** : tu viens te placer devant lui et tu lui caresses la tête ; il ferme les yeux.
  - **Câlin** : tu viens te placer contre lui et vous vous prenez dans les bras ; le plus grand des deux se baisse un peu. Le câlin dure jusqu'à ce que l'un de vous bouge.
  - **Tope-là** : tu lèves la main dès ton offre ; c'est l'autre joueur qui vient se placer devant toi, puis vous tapez dans la main.
  - Chacun peut arrêter à tout moment en bougeant, en sautant, en attaquant, en lançant un objet ou en ouvrant l'inventaire.
  - Par défaut, elles n'apparaissent dans la roue que si un autre joueur qui a CU Emotes est dans ta partie (réglage `HideCoopEmotes`). Si tu les affiches quand même et que personne ne peut accepter, le message « Il faut un autre joueur (coop) » s'affiche.
- **Phrases** : pendant Saluer de la main, Câlin, Tope-là, et quand on te caresse la tête, ton personnage dit parfois une petite phrase au hasard (« Salut ! », « Merci. »…), ou rien. Chaque joueur fait son propre tirage : la phrase peut être différente d'un écran à l'autre.
- **Coop** : chaque emote est vue par les autres joueurs qui ont le mod. Les emotes à deux apparaissent dans la roue quand un ami qui a CU Emotes rejoint ta partie.
- **Langues** : anglais, français et chinois simplifié, selon la langue du jeu (anglais par défaut).
- **Avis de nouvelle version** : quand une version plus récente de CU Emotes est sortie sur Nexus Mods, un court message s'affiche en bas à gauche du menu principal pendant 15 secondes, une fois par session, jamais en partie. La vérification passe par la liste publique des versions de CUCoreLib ; hors ligne, rien ne s'affiche.

## Problèmes courants

- **`heuryus.cuemotes.cfg` absent** de `BepInEx\config\` :
  - pas de dossier `BepInEx\config` du tout : BepInEx ne démarre pas. Vérifie
    que `winhttp.dll` est juste à côté de `CasualtiesUnknown.exe` (pas dans un
    sous-dossier).
  - sinon : vérifie que le dossier `CUEmotes` est directement dans
    `BepInEx\plugins\` (pas `BepInEx\plugins\CUEmotes\CUEmotes\`) et que
    `CUCoreLib.dll` est dans `BepInEx\plugins\`. `BepInEx\LogOutput.log` doit
    contenir `Loading [CU Emotes 1.4.0]`.
- **Pas de bouton MP** dans le menu principal :
  - vérifie que `BepInEx\plugins\Together\` existe et que le jeu a été lancé
    par Steam ;
  - Together est peut-être passé en solo : `Multiplayer Mod Self-Destruct
    activated` dans `BepInEx\LogOutput.log` veut dire qu'il est coupé. Clique
    sur le bouton à icône MP du menu principal pour le réactiver (le jeu
    redémarre).
- **« CU Emotes: different versions »** au début d'une partie : un joueur a
  une autre version de CU Emotes. Tout le monde installe le même fichier .zip
  de CU Emotes ; chaque `BepInEx\LogOutput.log` doit montrer
  `Loading [CU Emotes 1.4.0]`.

## Limites connues

- **La coop a été testée sur la démo** (Casualties Together 5.4.1, deux joueurs). **Le jeu complet a été testé en solo seulement** : la coop sur le jeu complet est en bêta.
- **Together 5.5.7 a été fait pour le jeu 1.0.2** : en 1.1.0, charger une partie coop sauvegardée peut échouer tant que Together n'est pas mis à jour (ce n'est pas un problème de CU Emotes).
- **Pas testé à 3 joueurs ou plus.**
- **Personnages** : testé avec le personnage de base, Milky et Dune (joués en solo). Le câlin n'a pas été testé entre Milky et Dune.
- Avec un skin qui remplace la main, le pouce n'est pas dessiné (le geste reste joué).
- **Prothèses** (jeu complet) : testé en solo pendant le développement (avant
  la 1.0), avec un bras avant en prothèse : les emotes marchaient ; un bras
  amputé aussi. Pas retesté depuis la 1.0, pas testé en coop.
- Une emote est refusée dans certains états (en l'air, au sol, inconscient, dans l'eau, en train de grimper, bras manquant…) ; la raison s'affiche en bas de l'écran. En l'air, l'emote attend l'atterrissage pendant 1 seconde au plus.

## Facultatif : réglages

Pas nécessaire pour jouer. En jeu : **Options > onglet « CU Emotes »** ; les changements s'appliquent tout de suite. Tu peux aussi modifier `BepInEx\config\heuryus.cuemotes.cfg` avec le Bloc-notes, même jeu lancé : il est relu quand tu l'enregistres. (Les noms ci-dessous sont ceux du fichier ; dans le menu, les libellés sont en anglais.)

| Section | Clé | Par défaut | Rôle |
|---|---|---|---|
| `[Wheel]` | `Key` | `Y` | Touche à maintenir pour ouvrir la roue (`None` = pas de roue) |
| `[Wheel]` | `QuickReplay` | `false` | `true` = un appui court sur la touche de la roue rejoue ta dernière emote ; maintiens la touche pour ouvrir la roue |
| `[Wheel]` | `HoldTime` | `0.5` | Avec `QuickReplay`, durée (en secondes, 0,15 à 1,5) pendant laquelle maintenir la touche avant que la roue s'ouvre |
| `[Wheel]` | `SlicesPerPage` | `12` | Nombre maximum d'emotes par page de la roue (4 à 12). Mise à jour depuis la 1.2 ou avant : ton fichier indique encore 10, car BepInEx garde les valeurs déjà écrites ; mets 12 pour voir les 12 emotes sur une seule page |
| `[Wheel]` | `HideCoopEmotes` | `WhenNoPartner` | Les emotes à deux ne sont dans la roue que si un autre joueur qui a CU Emotes est dans ta partie. `WithoutTogether` = cachées seulement sans Casualties Together. `Never` = toujours affichées |
| `[Duo]` | `AcceptKey` | `U` | Touche de secours pour accepter une offre d'emote à deux |
| `[Keys]` | `DirectKeys` | `true` | Autorise les touches directes des emotes |
| `[Gameplay]` | `SitRest` | `true` | Une fois assis, l'endurance remonte deux fois plus vite (en coop, le réglage de l'hôte vaut pour tous). Activé par défaut : le mettre à `false` pour le couper |
| `[Gameplay]` | `NoAutoSit` | `false` | Ton personnage ne s'assoit plus tout seul après 12 s sans bouger (l'emote S'asseoir marche toujours) |
| `[Gameplay]` | `EffectMessages` | `true` | `false` cache les petits messages de Se secouer et de S'asseoir ; les messages de refus restent affichés |
| `[Debug]` | `VerboseLog` | `false` | `true` écrit plus de détails dans `BepInEx\LogOutput.log` ; active-le pour signaler un bug |
| `[Keys]` | une clé par emote | `None` | Touche directe facultative, par exemple `saluer = J` |

Noms des emotes dans la section `[Keys]` : `saluer` (Saluer de la main), `pouce` (Pouce levé), `haussement` (Haussement d'épaules), `applaudir` (Applaudir), `danse` (Petite danse), `caresser` (Caresser la tête), `calin` (Câlin), `tope` (Tope-là), `asseoir` (S'asseoir), `ebrouer` (Se secouer), `groove` (Groove), `tailwag` (Remuer la queue).

À part `VerboseLog` et `HotReload`, les sections `[Debug]` et `[Network]` servent au développement (leur description commence par « (Developer) ») : laisse-les telles quelles.

## Facultatif : créer une emote

Pas nécessaire pour jouer. Copie un des fichiers de `emotes\`, donne-lui un nouvel `id`, puis modifie-le. Champs principaux :

- `id` : nom unique (sert aussi dans la section `[Keys]`).
- `nom` : nom affiché, un seul texte ou un par langue : `{ "EN": "Wave", "fr-FR": "Saluer de la main", "zh-CN": "挥手" }`.
- `duree` : durée en secondes. `boucle` : `true` pour une emote en boucle.
- `type` : `solo` (par défaut) ou `a_deux` (emote à deux, proposée à un joueur proche).
- `ordre` : place dans la roue. `icone` : PNG facultatif de 24×24 à côté du JSON.
- `chaines` : les parties du corps qui bougent (par exemple `UpArmF > DownArmF > HandF`), avec des clés `[temps, angle]`.
- `phrases` (facultatif) : phrases dites au hasard au début de l'emote, par langue : `{ "EN": ["Hi!", ""], "fr-FR": ["Salut !", ""] }` (`""` = rien).
- Nouveau en 1.4 (format 1.1) : le segment `Tail` anime la queue, `sons` joue des sons (`[{ "t": 0.1, "son": "bark" }]`), `"yeuxFermes": true` ferme les yeux. Voir `tailwag.json` et [docs/FORMAT.md](docs/FORMAT.md). CU Emotes 1.3 charge encore ces fichiers, sans la queue ni les sons.

**En coop, les deux joueurs doivent avoir le même fichier JSON.** Si l'autre joueur ne l'a pas, il ne voit simplement pas ton emote ; il n'y a pas d'erreur.

Tu peux partager tes emotes comme un mod à part (un **pack d'emotes**) : un zip qui ajoute seulement des fichiers JSON dans `BepInEx\plugins\CUEmotes\emotes\`, avec CU Emotes comme prérequis.

## Facultatif : retoucher une emote

Les emotes sont des fichiers JSON dans `BepInEx\plugins\CUEmotes\emotes\`. Les angles sont dans `cles` (clés `[temps, angle]`). Pour changer la durée, change `duree` **et** décale les temps des clés (`cles`, `enveloppe`) : ce sont eux qui font bouger le corps.
Pour voir le résultat sans relancer le jeu, mets `HotReload = true` dans la section `[Debug]` des réglages (avec `VerboseLog`, les seules clés `[Debug]` faites pour toi), puis appuie sur **F5** en jeu.
En coop, l'autre joueur a besoin du même fichier modifié.

## Crédits

- **CUCoreLib** par jimmyking9999999 (LGPL-3.0) : requis, non inclus. https://github.com/jimmyking9999999/CUCoreLib
- **Casualties Together** par creaturefeaturelarry (LGPL-2.1) : mod coop, non inclus ; CU Emotes ne contient aucun de son code. https://github.com/creaturefeaturelarry/casualties-together
- **CCLScavTemplate** par jimmyking9999999 : le modèle de projet de départ.
- Merci à **vorpalvoid** pour ses suggestions et ses signalements de bugs !
- **BepInEx** et **HarmonyX**.

## À propos de l'IA

Conçu, testé et réglé par heuryus ; code écrit avec l'aide de Claude (Anthropic). La traduction chinoise est automatique : corrections bienvenues (ouvre une « issue » ou laisse un commentaire sur la page du mod).

## Compiler depuis les sources

Il faut le SDK .NET et le jeu installé avec BepInEx et CUCoreLib. `mod\vars.targets` trouve le jeu dans les dossiers Steam habituels (sinon, renseigne `ManualBaseGamePath`). Puis, dans `mod\CUEmotes` : `dotnet build -c Release`. La compilation vérifie chaque JSON d'emote et copie le mod dans `BepInEx\plugins\CUEmotes` du jeu.

## Licence

MIT © heuryus. Voir [LICENSE](LICENSE).

## Annexe : aide au téléchargement des prérequis

### BepInEx 5.4.23.5

1. Ouvre la page officielle de la version 5.4.23.5 :  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. Descends jusqu'à la section « Assets » (clique sur « Assets » si elle est
   repliée).
3. Clique sur `BepInEx_win_x64_5.4.23.5.zip` pour le télécharger.  
   Lien direct : https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

Pièges :

- « Source code (zip) » et « Source code (tar.gz) » sont le code source, pas
  le programme : ne les prends pas.
- `BepInEx_win_x86_...` est la version 32 bits : le jeu a besoin de x64. Les
  fichiers linux, macos et Patcher ne sont pas pour Windows non plus.
- Le haut de la page des versions montre une version plus récente (5.4.23.6
  ou plus) : reste sur 5.4.23.5, la version avec laquelle ces mods ont été
  testés.
- BepInEx 6 (6.0.0-pre, versions « Bleeding Edge ») ne marche pas avec ces
  mods.

### CUCoreLib 1.1 ou 1.2

1. Ouvre la page officielle des versions de CUCoreLib :  
   https://github.com/jimmyking9999999/CUCoreLib/releases
2. Trouve la version « v1.2 » (nécessaire avec Together 5.5.7, jeu complet) :  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.2  
   Sur la démo, CU Emotes a été testé avec la « v1.1 » :  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.1
3. Dans sa section « Assets », clique sur `CUCoreLib.dll` (CUCoreLib.xml
   n'est pas nécessaire).  
   Lien direct (1.2) : https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll  
   Lien direct (1.1) : https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.1/CUCoreLib.dll

Pièges :

- « Nightly Build » (v1.2-alpha-nightly), en haut de la liste, est une
  version de test : ne la prends pas.
- Ne prends pas non plus la v1.0.7.2 « Demo LTS ».

Aussi sur Nexus Mods (compte gratuit) : https://www.nexusmods.com/scavprototype/mods/341

### Casualties Together (coop seulement)

1. Ouvre la page officielle des versions de Casualties Together (sans
   compte) :  
   https://github.com/creaturefeaturelarry/casualties-together/releases
2. Trouve la version de ton jeu :
   - démo : « Multiplayer mod 5.5.0 », qui contient le fichier de la démo (Together 5.4.1 LTS) :  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.0
   - jeu complet : « Multiplayer mod 5.5.7 » :  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.7
3. Dans sa section « Assets », clique sur le fichier de ton jeu :
   - démo (Together 5.4.1 LTS) : `MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip`  
     Lien direct : https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip  
   - jeu complet (Together 5.5.7) : `MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip`  
     Lien direct : https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
4. Ouvre le fichier .zip téléchargé et suis son INSTALLATION.txt.

Pièges :

- Le haut de la page montre une version plus récente (5.5.8 ou plus) : CU
  Emotes a été testé avec la 5.5.7, et tous les joueurs doivent avoir la
  même version.
- Il n'y a pas de version « 5.4.1 » à part : le fichier de la démo est dans
  la version 5.5.0.
- Ne prends pas les fichiers 5.4.0 (version plus ancienne), ni les vieux
  fichiers `krokosha-multiplayer-mod-5.4.1.xx.zip` : malgré « 5.4.1 » dans
  leur nom, ce sont des versions 1.x.
- « Source code (zip) » et « Source code (tar.gz) » ne sont pas le mod.
- Son INSTALLATION.txt cite `steam_appid.txt` et
  `patchers\autoupdater_patcher.dll` : le fichier .zip 5.4.1 ne contient
  aucun des deux, c'est normal (le patcher s'appelle
  `CT_AutoUpdateApplier.dll`).

Vérification : lance le jeu par Steam ; un bouton MP doit apparaître en bas
du menu principal.

Aussi sur Nexus Mods (compte gratuit) : https://www.nexusmods.com/scavprototype/mods/67

Dans l'onglet « Files », prends le fichier de ton jeu, clique sur « Manual
download » (pas « Mod manager download »), puis sur « Slow download ».
