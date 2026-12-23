# CU Emotes

Emotes for **Casualties: Unknown**, visible to the other players in co-op (with Casualties Together).

**Download on Nexus Mods:** https://www.nexusmods.com/scavprototype/mods/971

[Français](README_FR.md) · [简体中文](README_ZH.md)

## Requirements

- Casualties: Unknown 1.1.0 (full game) or the demo, on Windows.
- BepInEx 5.4.23.5 (Windows x64):  
  https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip
- CUCoreLib 1.1 or 1.2 (Together 5.5.7 needs 1.2):  
  https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll
- For co-op only, Casualties Together (the same version for all players):
  - demo, Together 5.4.1 LTS: https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip
  - full game, Together 5.5.7: https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
- In co-op, all players need the same version of CU Emotes.

Step-by-step help for these downloads (Assets, traps, Nexus Mods): appendix at
the end of this file.

## Installation

Game closed:

1. Find the game folder: in Steam, right-click the game > Manage > Browse local
   files. It is the folder that contains `CasualtiesUnknown.exe`.
2. Extract the BepInEx .zip file into the game folder, launch the game once,
   then close it.
3. Put `CUCoreLib.dll` in `BepInEx\plugins\`.
4. For co-op: open the Together .zip file and copy the contents of its `mod`
   folder into the game folder.
5. Open the CU Emotes .zip file and copy the `CUEmotes` folder into
   `BepInEx\plugins\`.

**Uninstall**: delete `BepInEx\plugins\CUEmotes\` and `BepInEx\config\heuryus.cuemotes.cfg`.

## Checking the installation

Launch the game through Steam, start a game, then quit. Compare with your
folder:

```
Casualties Unknown\                          (game folder)
├── CasualtiesUnknown.exe                    (game)
├── CasualtiesUnknown_Data\                  (game)
├── MonoBleedingEdge\                        (game)
├── UnityCrashHandler64.exe                  (game)
├── UnityPlayer.dll                          (game)
├── .doorstop_version                        (BepInEx)
├── changelog.txt                            (BepInEx)
├── doorstop_config.ini                      (BepInEx)
├── winhttp.dll                              (BepInEx)
└── BepInEx\
    ├── LogOutput.log                        (BepInEx, created at launch)
    ├── cache\                               (BepInEx + Together, created at launch)
    ├── config\
    │   ├── BepInEx.cfg                      (BepInEx, created at launch)
    │   ├── CasualtiesMP.cfg                 (Together, created at launch)
    │   ├── CUCoreLib\                       (CUCoreLib, created at launch)
    │   ├── CUCoreLib.cfg                    (CUCoreLib, created at launch)
    │   └── heuryus.cuemotes.cfg             (CU Emotes, created at launch)
    ├── core\                                (BepInEx, whole folder)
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
    │   └── CT_AutoUpdateApplier.dll         (Together 5.4.1, demo only)
    └── plugins\
        ├── CUCoreLib.dll                    (CUCoreLib)
        ├── Together\                        (Together, whole folder)
        │   ├── CasualtiesMP.dll
        │   ├── Dedicated\                   (Together 5.5.7, full game only)
        │   ├── K4os.Compression.LZ4.dll
        │   ├── LiteEntitySystem.dll
        │   ├── LiteNetLib.dll
        │   ├── Multiupdater.dll             (Together 5.4.1, demo only)
        │   ├── opus.dll
        │   ├── OpusSharp.Core.dll
        │   ├── RefMagic.dll
        │   ├── System.Runtime.CompilerServices.Unsafe.dll
        │   ├── TogetherSteamIo.dll          (Together 5.5.7, full game only)
        │   ├── com.rlabrecque.steamworks.net.dll  (Together 5.4.1, demo only)
        │   └── steam_api64.dll              (Together 5.4.1, demo only)
        └── CUEmotes\                        (CU Emotes, whole folder)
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

Without co-op, there is no `Together` folder, no `CT_AutoUpdateApplier.dll` and
no `CasualtiesMP.cfg`. With Together, an MP button also appears at the bottom of
the main menu.

## Usage

- **Emote wheel**: hold **Y**, point at an emote, release **Y**. Press **Esc**, or release in the centre, to cancel. With more than 12 emotes, the mouse wheel changes page. Optional **Quick replay**: a short press replays your last emote (see the settings).
- **12 emotes**: Wave, Thumbs up, Shrug, Clap, Dance, Groove, Tail wag, Sit down, Shake off, and three duo emotes: Head pat, Hug, High five.
- **Looping emotes** (Clap, Dance, Groove, Tail wag) run until you move or pick them again in the wheel.
- **Tail wag**: your character wags its tail, eyes closed, and barks twice at the start (no bark when out of breath). The tail also sways during the Groove.
- **Sit down** keeps you seated until you move; once seated, your stamina recovers twice as fast (`SitRest` setting, on by default). **Shake off** shakes the water off: when you are soaked it dries you a little and costs some stamina; a message tells you when you are already almost dry. For a character without fur (Dune), **Shake off** is greyed out in the wheel.
- **Duo emotes** (Head pat, Hug, High five). Choosing one makes an offer: an icon appears above your head for 8 seconds, for the players around you, and a message reminds you to wait. Another player accepts with a **right-click on the icon**, or the **U** key.
  - **Head pat**: you walk up to them and pat their head; they close their eyes.
  - **Hug**: you walk up to them and you hug; the taller one leans down a little. The hug lasts until one of you moves.
  - **High five**: you raise your hand as soon as you offer; the other player walks up to you, then you high five.
  - Either player can stop at any time by moving, jumping, attacking, throwing or opening the inventory.
  - By default, they only appear in the wheel when another player with CU Emotes is in your game (`HideCoopEmotes` setting). If you show them anyway and nobody can accept, the message "Needs another player (co-op)" is shown.
- **Phrases**: during Wave, Hug, High five, and when your head is patted, your character sometimes says a short random line ("Hi!", "Thanks."…), or nothing. Each player rolls their own: the line can differ from one screen to the other.
- **Co-op**: every emote is seen by the other players who have the mod. The duo emotes appear in the wheel when a friend with CU Emotes joins your game.
- **Languages**: English, French and Simplified Chinese, following the game's language (English by default).
- **Update notice**: when a newer CU Emotes is out on Nexus Mods, a short message appears at the bottom left of the main menu for 15 seconds, once per session, never during a run. The check uses CUCoreLib's public version list; offline, nothing is shown.

## Common problems

- **`heuryus.cuemotes.cfg` is missing** from `BepInEx\config\`:
  - no `BepInEx\config` folder at all: BepInEx does not start. Check that
    `winhttp.dll` is right next to `CasualtiesUnknown.exe` (not in a subfolder).
  - otherwise: check that the `CUEmotes` folder is directly in
    `BepInEx\plugins\` (not `BepInEx\plugins\CUEmotes\CUEmotes\`) and that
    `CUCoreLib.dll` is in `BepInEx\plugins\`. `BepInEx\LogOutput.log` must
    contain `Loading [CU Emotes 1.4.0]`.
- **No MP button** in the main menu:
  - check that `BepInEx\plugins\Together\` exists and that the game was
    launched through Steam;
  - Together may be switched to solo: `Multiplayer Mod Self-Destruct activated`
    in `BepInEx\LogOutput.log` means it is off. Click the MP icon button of the
    main menu to turn it back on (the game restarts).
- **"CU Emotes: different versions"** at the start of a game: a player has
  another version of CU Emotes. Everyone installs the same CU Emotes .zip file;
  each `BepInEx\LogOutput.log` must show `Loading [CU Emotes 1.4.0]`.

## Known limitations

- **Co-op was tested on the demo** (Casualties Together 5.4.1, two players). **The full game was tested in solo only**: co-op on the full game is in beta.
- **Together 5.5.7 was made for game 1.0.2**: on 1.1.0, loading a saved co-op run may fail until Together updates (not a CU Emotes issue).
- **Not tested with 3 or more players.**
- **Characters**: tested with the base character, Milky and Dune (played in solo). The hug was not tested between Milky and Dune.
- With a skin that replaces the hand, the thumbs up is not drawn (the gesture is still played).
- **Prosthetics** (full game): tested in solo during development (before 1.0),
  with a prosthetic front arm: the emotes worked; an amputated arm too. Not
  retested since 1.0, not tested in co-op.
- An emote is refused in some states (in the air, on the ground, unconscious, in water, climbing, missing arm…); the reason is shown at the bottom of the screen. In the air, the emote waits up to 1 second for the landing.

## Optional: settings

Not needed to play. In game: **Options > "CU Emotes"** tab; changes apply right away. You can also edit `BepInEx\config\heuryus.cuemotes.cfg` with a text editor, even while the game runs: it is read again when you save it.

| Section | Key | Default | Meaning |
|---|---|---|---|
| `[Wheel]` | `Key` | `Y` | Key to hold to open the wheel (`None` = no wheel) |
| `[Wheel]` | `QuickReplay` | `false` | `true` = a short press of the wheel key replays your last emote; hold the key to open the wheel |
| `[Wheel]` | `HoldTime` | `0.5` | With `QuickReplay`, how long (in seconds, 0.15 to 1.5) to hold the key before the wheel opens |
| `[Wheel]` | `SlicesPerPage` | `12` | Maximum emotes per wheel page (4 to 12). Updating from 1.2 or older: your file still says 10, because BepInEx keeps existing values; set it to 12 to see all 12 emotes on one page |
| `[Wheel]` | `HideCoopEmotes` | `WhenNoPartner` | The duo emotes show in the wheel only when another player with CU Emotes is in your game. `WithoutTogether` = hidden only without Casualties Together. `Never` = always shown |
| `[Duo]` | `AcceptKey` | `U` | Backup key to accept a duo emote offer |
| `[Keys]` | `DirectKeys` | `true` | Allow direct keys for emotes |
| `[Gameplay]` | `SitRest` | `true` | Once sitting, stamina recovers twice as fast (in co-op, the host's setting applies to everyone). On by default: set it to `false` to turn it off |
| `[Gameplay]` | `NoAutoSit` | `false` | Your character no longer sits down by itself after 12 s without moving (the Sit down emote still works) |
| `[Gameplay]` | `EffectMessages` | `true` | `false` hides the small messages of Shake off and Sit down ("You feel drier"…); refusal messages are still shown |
| `[Debug]` | `VerboseLog` | `false` | `true` writes more details in `BepInEx\LogOutput.log`; turn it on to report a bug |
| `[Keys]` | one key per emote | `None` | Optional direct key, for example `saluer = J` |

Emote names in the `[Keys]` section: `saluer` (Wave), `pouce` (Thumbs up), `haussement` (Shrug), `applaudir` (Clap), `danse` (Dance), `caresser` (Head pat), `calin` (Hug), `tope` (High five), `asseoir` (Sit down), `ebrouer` (Shake off), `groove` (Groove), `tailwag` (Tail wag).

Apart from `VerboseLog` and `HotReload`, the `[Debug]` and `[Network]` sections are development tools (their description starts with "(Developer)"): leave them as they are.

## Optional: creating an emote

Not needed to play. Copy one of the files in `emotes\`, give it a new `id`, and change it. Main fields:

- `id`: unique name (also used in the `[Keys]` section).
- `nom`: displayed name, either one text or one per language: `{ "EN": "Wave", "fr-FR": "Saluer de la main", "zh-CN": "挥手" }`.
- `duree`: length in seconds. `boucle`: `true` for a looping emote.
- `type`: `solo` (default) or `a_deux` (duo emote, offered to a nearby player).
- `ordre`: position in the wheel. `icone`: optional 24×24 PNG next to the JSON.
- `chaines`: the moving body parts (for example `UpArmF > DownArmF > HandF`) with key frames `[time, angle]`.
- `phrases` (optional): lines said at random when the emote starts, per language: `{ "EN": ["Hi!", ""], "fr-FR": ["Salut !", ""] }` (`""` = nothing).
- New in 1.4 (format 1.1): the `Tail` segment animates the tail, `sons` plays sounds (`[{ "t": 0.1, "son": "bark" }]`), `"yeuxFermes": true` closes the eyes. See `tailwag.json` and [docs/FORMAT.md](docs/FORMAT.md). CU Emotes 1.3 still loads these files, without the tail and the sounds.

**In co-op, both players need the same JSON file.** If the other player does not have it, they simply do not see your emote; there is no error.

You can share your emotes as a separate mod (an **emote pack**): a zip that only adds JSON files to `BepInEx\plugins\CUEmotes\emotes\`, with CU Emotes as a requirement.

## Optional: tweaking an emote

Emotes are JSON files in `BepInEx\plugins\CUEmotes\emotes\`. The angles are in `cles` (key frames `[time, angle]`). To change the length, change `duree` **and** shift the key times (`cles`, `enveloppe`): they are what moves the body.
To see your changes without restarting the game, set `HotReload = true` in the `[Debug]` section of the settings (with `VerboseLog`, the only `[Debug]` keys meant for you), then press **F5** in game.
In co-op, the other player needs the same modified file.

## Credits

- **CUCoreLib** by jimmyking9999999 (LGPL-3.0): required, not included. https://github.com/jimmyking9999999/CUCoreLib
- **Casualties Together** by creaturefeaturelarry (LGPL-2.1): co-op mod, not included; CU Emotes contains none of its code. https://github.com/creaturefeaturelarry/casualties-together
- **CCLScavTemplate** by jimmyking9999999: the project template this mod was started from.
- Thanks to **vorpalvoid** for the suggestions and bug reports!
- **BepInEx** and **HarmonyX**.

## About AI

Designed, tested and tuned by heuryus; code written with the help of Claude (Anthropic). The Chinese translation is machine-made: corrections are welcome (open an issue or leave a comment on the mod page).

## Building from source

Requires the .NET SDK and the game installed with BepInEx and CUCoreLib. `mod\vars.targets` finds the game in the usual Steam folders (or set `ManualBaseGamePath`). Then, in `mod\CUEmotes`: `dotnet build -c Release`. The build checks every emote JSON and copies the mod into the game's `BepInEx\plugins\CUEmotes`.

## License

MIT © heuryus. See [LICENSE](LICENSE).

## Appendix: help with downloading the requirements

### BepInEx 5.4.23.5

1. Open the official page of version 5.4.23.5:  
   https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.5
2. Scroll down to the "Assets" section (click "Assets" if it is closed).
3. Click `BepInEx_win_x64_5.4.23.5.zip` to download it.  
   Direct link: https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.5/BepInEx_win_x64_5.4.23.5.zip

Traps:

- "Source code (zip)" and "Source code (tar.gz)" are the source code, not the
  program: do not take them.
- `BepInEx_win_x86_...` is the 32-bit version: the game needs x64. The linux,
  macos and Patcher files are not for Windows either.
- The top of the releases page shows a newer version (5.4.23.6 or later):
  stay on 5.4.23.5, the version these mods were tested with.
- BepInEx 6 (6.0.0-pre, "Bleeding Edge" builds) does not work with these mods.

### CUCoreLib 1.1 or 1.2

1. Open the official releases page of CUCoreLib:  
   https://github.com/jimmyking9999999/CUCoreLib/releases
2. Find the release "v1.2" (needed with Together 5.5.7, full game):  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.2  
   On the demo, CU Emotes was tested with "v1.1":  
   https://github.com/jimmyking9999999/CUCoreLib/releases/tag/v1.1
3. In its "Assets" section, click `CUCoreLib.dll` (CUCoreLib.xml is not needed).  
   Direct link (1.2): https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.2/CUCoreLib.dll  
   Direct link (1.1): https://github.com/jimmyking9999999/CUCoreLib/releases/download/v1.1/CUCoreLib.dll

Traps:

- "Nightly Build" (v1.2-alpha-nightly), at the top of the list, is a test
  version: do not take it.
- Do not take v1.0.7.2 "Demo LTS" either.

Also on Nexus Mods (free account): https://www.nexusmods.com/scavprototype/mods/341

### Casualties Together (co-op only)

1. Open the official releases page of Casualties Together (no account needed):  
   https://github.com/creaturefeaturelarry/casualties-together/releases
2. Find the release for your game:
   - demo: "Multiplayer mod 5.5.0", which holds the demo file (Together 5.4.1 LTS):  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.0
   - full game: "Multiplayer mod 5.5.7":  
     https://github.com/creaturefeaturelarry/casualties-together/releases/tag/v5.5.7
3. In its "Assets" section, click the file for your game:
   - demo (Together 5.4.1 LTS): `MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip`  
     Direct link: https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.0/MPMod_5.4.1_demo7.0.1_bepinex5.4.23.5.zip  
   - full game (Together 5.5.7): `MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip`  
     Direct link: https://github.com/creaturefeaturelarry/casualties-together/releases/download/v5.5.7/MPMod_5.5.7_fullgame1.0.2_bepinex5.4.23.5.zip
4. Open the downloaded .zip file and follow its INSTALLATION.txt.

Traps:

- The top of the page shows a newer version (5.5.8 or later): CU Emotes was
  tested with 5.5.7, and all players need the same version.
- There is no separate "5.4.1" release: the demo file is in the 5.5.0
  release.
- Do not take the 5.4.0 files (older release), nor the old
  `krokosha-multiplayer-mod-5.4.1.xx.zip` files: despite "5.4.1" in their name,
  they are version 1.x.
- "Source code (zip)" and "Source code (tar.gz)" are not the mod.
- Its INSTALLATION.txt lists `steam_appid.txt` and
  `patchers\autoupdater_patcher.dll`: the 5.4.1 .zip file has neither, that
  is normal (the patcher is called `CT_AutoUpdateApplier.dll`).

Check: launch the game through Steam; an MP button must appear at the bottom
of the main menu.

Also on Nexus Mods (free account): https://www.nexusmods.com/scavprototype/mods/67

In the "Files" tab, take the file for your game, click "Manual download" (not
"Mod manager download"), then "Slow download".
